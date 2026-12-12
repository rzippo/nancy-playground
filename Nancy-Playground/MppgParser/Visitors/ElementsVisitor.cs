using Unipi.MppgParser.Grammar;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

/// <summary>
/// In MPPG, each end of a segment may be either inclusive or exclusive.
/// So, rather than just a <see cref="Segment"/>, they are a sequence of <see cref="Element"/>s, including <see cref="Point"/>s as well.
/// </summary>
public class ElementsVisitor : MppgBaseVisitor<IEnumerable<Element>>
{
    private readonly State _state;
    private readonly bool _normalizeInfiniteRightEndpoint;

    /// <summary>
    /// A visitor resolving coordinates against <paramref name="state"/>.
    /// <paramref name="normalizeInfiniteRightEndpoint"/> closes a segment that runs to infinity, which Nancy needs to build the curve.
    /// </summary>
    public ElementsVisitor(State? state = null, bool normalizeInfiniteRightEndpoint = false)
    {
        _state = state ?? new State();
        _normalizeInfiniteRightEndpoint = normalizeInfiniteRightEndpoint;
    }

    /// <summary>
    /// Reads a sequence, i.e. the elements it is written as.
    /// </summary>
    public override IEnumerable<Element> VisitSequence(Unipi.MppgParser.Grammar.MppgParser.SequenceContext context)
    {
        var elements = Enumerable.Empty<Element>();
        for (int i = 0; i < context.ChildCount; i++)
        {
            var elementContext = context.GetChild(i);
            var elementsParsed = elementContext.Accept(this);
            elements = elements.Concat(elementsParsed);
        }
        return elements;
    }

    /// <summary>
    /// Reads one element, which is a point or a segment.
    /// </summary>
    public override IEnumerable<Element> VisitElement(Unipi.MppgParser.Grammar.MppgParser.ElementContext context)
    {
        var pointVisitor = new PointVisitor(_state);
        var leftPoint = context.endpoint().Accept(pointVisitor);
        var segment = context.segment();
        if (segment is null)
        {
            yield return leftPoint;
        }
        else
        {
            var segmentText = context.GetJoinedText();
            var rightPoint = segment.endpoint().Accept(pointVisitor);
            if (leftPoint.Time.IsInfinite)
                throw new InvalidOperationException($"Left endpoint cannot be infinite: {segmentText}");

            var slopeFromContext = EvaluateOptionalNumberExpression(segment.numberExpression());
            var slope = GetSlope(leftPoint, rightPoint, slopeFromContext, segmentText);
            var effectiveRightPoint = NormalizeRightPointIfNeeded(leftPoint, rightPoint, slope);

            if (context.Start.Text == "[")
                yield return leftPoint;
            if (leftPoint.Time < effectiveRightPoint.Time)
            {
                yield return new Segment(leftPoint.Time, effectiveRightPoint.Time, leftPoint.Value, slope);
                if (segment.close.Text == "]" && !effectiveRightPoint.Time.IsPlusInfinite)
                    yield return effectiveRightPoint;
            }
        }
    }

    private Rational? EvaluateOptionalNumberExpression(
        Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext? context)
    {
        if (context is null)
            return null;

        var expressionVisitor = new ExpressionVisitor(_state);
        var expression = context.Accept(expressionVisitor);
        if (expression is not RationalExpression rationalExpression)
            throw new InvalidOperationException("Expected a numeric expression in segment slope.");

        return rationalExpression.ComputeIn(_state);
    }

    private Point NormalizeRightPointIfNeeded(Point leftPoint, Point rightPoint, Rational slope)
    {
        if (!_normalizeInfiniteRightEndpoint || !rightPoint.Time.IsPlusInfinite)
            return rightPoint;

        return new Point(leftPoint.Time + 1, leftPoint.Value + slope);
    }

    private Rational GetSlope(Point leftPoint, Point rightPoint, Rational? slopeFromContext, string segmentText)
    {
        if (leftPoint.Time == rightPoint.Time)
        {
            if (leftPoint.Value != rightPoint.Value)
                throw new InvalidOperationException($"Invalid segment with zero length and different values: {segmentText}");
            return slopeFromContext ?? 0;
        }

        if (rightPoint.Time.IsPlusInfinite)
        {
            if (slopeFromContext is null)
            {
                if (leftPoint.Value != rightPoint.Value)
                    throw new InvalidOperationException($"Cannot infer slope for segment with infinite right endpoint and different values at endpoints: {segmentText}");
                return 0;
            }

            var s = slopeFromContext.Value;
            if (s < 0 && rightPoint.Value != Rational.MinusInfinity)
                throw new InvalidOperationException($"Specified slope should lead to a minus infinite value at infinite time: {segmentText}");
            if (s > 0 && rightPoint.Value != Rational.PlusInfinity)
                throw new InvalidOperationException($"Specified slope should lead to a plus infinite value at infinite time: {segmentText}");
            if (s == 0 && rightPoint.Value != leftPoint.Value)
                throw new InvalidOperationException($"Specified slope should lead to a constant value at infinite time: {segmentText}");

            return s;
        }

        Rational computedSlope;
        if (leftPoint.Value.IsInfinite || rightPoint.Value.IsInfinite)
        {
            if (leftPoint.Value == rightPoint.Value)
                computedSlope = 0;
            else
                throw new InvalidOperationException($"Invalid segment between {leftPoint} and {rightPoint}: {segmentText}");
        }
        else
            computedSlope = (rightPoint.Value - leftPoint.Value) / (rightPoint.Time - leftPoint.Time);

        if (slopeFromContext is not null && slopeFromContext.Value != computedSlope)
            throw new InvalidOperationException($"Specified slope does not match the slope computed from the endpoints: {segmentText}");

        return slopeFromContext ?? computedSlope;
    }
}
