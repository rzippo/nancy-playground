using Unipi.Nancy.Expressions;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

public partial class ExpressionVisitor
{
    /// <summary>
    /// Builds the expression of <c>ratency</c>, a rate-latency curve.
    /// </summary>
    public override IExpression VisitRateLatency(Unipi.MppgParser.Grammar.MppgParser.RateLatencyContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var irateExp = context.GetChild(2).Accept(this);
        var ilatencyExp = context.GetChild(4).Accept(this);

        if (irateExp is not RationalExpression rateExp || ilatencyExp is not RationalExpression latencyExp)
            throw new Exception("Expected rate and latency expressions");

        var rate = rateExp.ComputeIn(State);
        var latency = latencyExp.ComputeIn(State);

        if (latency.IsPlusInfinite)
            return Expressions.Expressions.FromCurve(Curve.PlusInfinite(), name: "epsilon");

        ConstructorArgument.Finite("ratency", "rate", rate);
        ConstructorArgument.NonNegative("ratency", "rate", rate);
        ConstructorArgument.NonNegative("ratency", "latency", latency);

        var curve = new RateLatencyServiceCurve(rate, latency);
        var curveExp = Expressions.Expressions.FromCurve(curve, name: $"ratency_{{{rate}, {latency}}}");

        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>bucket</c>, a token-bucket curve.
    /// </summary>
    public override IExpression VisitTokenBucket(Unipi.MppgParser.Grammar.MppgParser.TokenBucketContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var iaExp = context.GetChild(2).Accept(this);
        var ibExp = context.GetChild(4).Accept(this);

        if (iaExp is not RationalExpression aExp || ibExp is not RationalExpression bExp)
            throw new Exception("Expected a and b expressions");

        var a = aExp.ComputeIn(State);
        var b = bExp.ComputeIn(State);

        ConstructorArgument.Finite("bucket", "slope", a);
        ConstructorArgument.Finite("bucket", "constant", b);

        var curve = new SigmaRhoArrivalCurve(b, a);
        var curveExp = Expressions.Expressions.FromCurve(curve, name: $"bucket_{{{a}, {b}}}");

        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>affine</c>, an affine curve.
    /// </summary>
    public override IExpression VisitAffineFunction(
        Unipi.MppgParser.Grammar.MppgParser.AffineFunctionContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var islopeExp = context.GetChild(2).Accept(this);
        var iconstantExp = context.GetChild(4).Accept(this);

        if (islopeExp is not RationalExpression slopeExp || iconstantExp is not RationalExpression constantExp)
            throw new Exception("Expected slope and constant expressions");

        var slope = slopeExp.ComputeIn(State);
        var constant = constantExp.ComputeIn(State);

        if (slope.IsPlusInfinite)
            throw new InvalidOperationException("Only finite slopes allowed");

        if (constant.IsPlusInfinite)
            throw new InvalidOperationException("Only finite constants allowed");

        if (constant.IsMinusInfinite || (slope.IsMinusInfinite && !constant.IsPlusInfinite))
            return Expressions.Expressions.FromCurve(new Curve(
                new Sequence([
                    new Point(0, Rational.MinusInfinity),
                    new Segment(0, 1, Rational.MinusInfinity, 0)
                ]),
                0, 1, 0
            ), name: "minus_epsilon");

        var curve = new Curve(
            new Sequence([
                new Point(0, constant),
                new Segment(0, 1, constant, slope)
            ]),
            0, 1, slope
        );
        var curveExp = Expressions.Expressions.FromCurve(curve, name: $"affine_{{{slope}, {constant}}}");

        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>step</c>, a step curve.
    /// </summary>
    public override IExpression VisitStepFunction(
        Unipi.MppgParser.Grammar.MppgParser.StepFunctionContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var ioExp = context.GetChild(2).Accept(this);
        var ihExp = context.GetChild(4).Accept(this);

        if (ioExp is not RationalExpression oExp || ihExp is not RationalExpression hExp)
            throw new Exception("Expected expressions for o and h");

        var o = oExp.ComputeIn(State);
        var h = hExp.ComputeIn(State);

        ConstructorArgument.Finite("step", "time", o);
        ConstructorArgument.NonNegative("step", "time", o);

        var curve = new StepCurve(h, o);
        var curveExp = Expressions.Expressions.FromCurve(curve, name: $"step_{{{o}, {h}}}");

        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>stair</c>, a staircase curve.
    /// </summary>
    public override IExpression VisitStairFunction(
        Unipi.MppgParser.Grammar.MppgParser.StairFunctionContext context)
    {
        if (context.ChildCount != 8)
            throw new Exception("Expected 8 child expression");

        var ioExp = context.GetChild(2).Accept(this);
        var ilExp = context.GetChild(4).Accept(this);
        var ihExp = context.GetChild(6).Accept(this);

        if (ioExp is not RationalExpression oExp || ilExp is not RationalExpression lExp || ihExp is not RationalExpression hExp)
            throw new Exception("Expected expressions for o, l and h");

        var o = oExp.ComputeIn(State);
        var l = lExp.ComputeIn(State);
        var h = hExp.ComputeIn(State);

        ConstructorArgument.Finite("stair", "length", l);
        ConstructorArgument.Positive("stair", "length", l);
        ConstructorArgument.NonNegative("stair", "offset", o);

        var curve = new StairCurve(h, l).DelayBy(o);
        var curveExp = Expressions.Expressions.FromCurve(curve, name: $"stair_{{{o}, {l}, {h}}}");

        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>delay</c>, a curve that is zero until the given delay and infinite after it.
    /// </summary>
    public override IExpression VisitDelayFunction(
        Unipi.MppgParser.Grammar.MppgParser.DelayFunctionContext context)
    {
        if (context.ChildCount != 4)
            throw new Exception("Expected 4 child expression");

        var idExp = context.GetChild(2).Accept(this);

        if (idExp is not RationalExpression dExp)
            throw new Exception("Expected expression for d");

        var d = dExp.ComputeIn(State);

        ConstructorArgument.Finite("delay", "offset", d);
        ConstructorArgument.NonNegative("delay", "offset", d);

        var curve = new DelayServiceCurve(d);
        var curveExp = curve.ToExpression();

        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>zero</c>, the curve that is zero everywhere.
    /// </summary>
    public override IExpression VisitZeroFunction(
        Unipi.MppgParser.Grammar.MppgParser.ZeroFunctionContext context)
    {
        var curveExp = Expressions.Expressions.FromCurve(Curve.Zero());
        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>epsilon</c>, the curve that is infinite everywhere but the origin.
    /// </summary>
    public override IExpression VisitEpsilonFunction(
        Unipi.MppgParser.Grammar.MppgParser.EpsilonFunctionContext context)
    {
        var curveExp = Expressions.Expressions.FromCurve(Curve.PlusInfinite());
        return curveExp;
    }

    /// <summary>
    /// Builds the expression of <c>upp</c>, a curve given as an ultimately pseudo-periodic sequence.
    /// </summary>
    public override IExpression VisitUltimatelyPseudoPeriodicFunction(Unipi.MppgParser.Grammar.MppgParser.UltimatelyPseudoPeriodicFunctionContext context)
    {
        var uppText = context.GetJoinedText();

        var transientElements = Enumerable.Empty<Element>();
        var transientElementsVisitor = new ElementsVisitor(State);
        var periodElementsVisitor = new ElementsVisitor(State, normalizeInfiniteRightEndpoint: true);

        var transientContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.UppTransientPartContext>(0);
        if (transientContext is not null)
        {
            var transientSequenceContext = transientContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.SequenceContext>(0);
            var parsedTransientElements = transientSequenceContext.Accept(transientElementsVisitor);
            transientElements = transientElements.Concat(parsedTransientElements);
        }
        var transientElementsList = transientElements.ToList();
        if(transientElementsList.Any(e => e.StartTime.IsInfinite || e.EndTime.IsInfinite))
            throw new InvalidOperationException($"Elements with infinite time are not supported in UPP functions: {uppText}");

        var periodContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.UppPeriodicPartContext>(0);
        var periodSequenceContext = periodContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.SequenceContext>(0);
        var periodElements = periodSequenceContext.Accept(periodElementsVisitor);
        var periodElementsList = periodElements.ToList();
        if(periodElementsList.Any(e => e.StartTime.IsInfinite || e.EndTime.IsInfinite))
            throw new InvalidOperationException($"Elements with infinite time are not supported in UPP functions: {uppText}");

        var periodSequence = new Sequence(periodElements);

        var t = periodSequence.DefinedFrom;
        var d = periodSequence.DefinedUntil - periodSequence.DefinedFrom;

        Rational c = 0;
        var incrementContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.IncrementContext>(0);
        if (incrementContext is not null)
        {
            var incrementExpressionContext = incrementContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
            c = ResolveNumberExpression(incrementExpressionContext, "increment", uppText);
        }
        else
        {
            if (periodSequence.IsFinite)
            {
                var periodStartValue = periodSequence.IsLeftOpen
                    ? ((Segment) periodSequence.Elements[0]).RightLimitAtStartTime
                    : periodSequence.ValueAt(periodSequence.DefinedFrom);
                c = periodSequence.LeftLimitAt(periodSequence.DefinedUntil) - periodStartValue;
            }
        }

        var periodLenghtContext = incrementContext?.periodLenght();
        if (periodLenghtContext is not null)
        {
            var lengthExpressionContext = periodLenghtContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
            var declaredLength = ResolveNumberExpression(lengthExpressionContext, "period length", uppText);
            if (declaredLength != d)
                Warnings.Add($"WARNING: the declared period length {declaredLength} does not match the sequence, whose length is {d}");
        }

        IEnumerable<Element> allElements;
        if (periodSequence is { IsLeftOpen: true, IsRightClosed: true })
        {
            // problem: period must be nudged so that it is actually left-closed, right-open
            // we do it using the first segment
            var firstSegment = (Segment) periodSequence.Elements[0];
            var firstSegmentShifted = firstSegment
                .HorizontalShift(d)
                .VerticalShift(c);
            allElements = transientElementsList
                .Concat(periodSequence.Elements)
                .Append(firstSegmentShifted);
            t += firstSegment.Length;
        }
        else if (periodSequence is { IsLeftClosed: true, IsRightOpen: true })
        {
            allElements = transientElementsList
                .Concat(periodSequence.Elements);
        }
        else
        {
            // defensive check
            throw new InvalidOperationException($"This period sequence cannot work: {uppText}");
        }

        var sequence = new Sequence(allElements);
        var curve = new Curve(
            sequence,
            t, d, c
        );
        return curve
            .ToExpression("");
    }

    /// <summary>
    /// Computes the value of a position that takes a number expression, e.g. the fields of <c>upp</c>.
    /// </summary>
    private Rational ResolveNumberExpression(
        Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext context, string fieldName, string statementText)
    {
        var expression = context.Accept(this);
        if (expression is not RationalExpression rationalExpression)
            throw new InvalidOperationException($"The {fieldName} takes a number, not a function: {statementText}");
        return rationalExpression.ComputeIn(State);
    }

    /// <summary>
    /// Builds the expression of <c>uaf</c>, a curve given as an ultimately affine sequence.
    /// </summary>
    public override IExpression VisitUltimatelyAffineFunction(Unipi.MppgParser.Grammar.MppgParser.UltimatelyAffineFunctionContext context)
    {
        var elementsVisitor = new ElementsVisitor(State);

        var sequenceContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.SequenceContext>(0);
        var elements = sequenceContext.Accept(elementsVisitor);
        var sequence = new Sequence(elements);

        Rational t, d, c;
        if (sequence is not { Elements: { Count: >= 2 }})
            throw new InvalidOperationException("This UAF sequence cannot work");

        if (sequence is { IsRightOpen: true })
        {
            var lastPoint = (Point)sequence.Elements[^2];
            var lastSegment = (Segment)sequence.Elements[^1];
            var isPointAffine = lastPoint.Value == lastSegment.RightLimitAtStartTime;

            // normalize last segment length
            lastSegment = new Segment(
                lastSegment.StartTime,
                lastSegment.StartTime + (isPointAffine ? 1 : 2),
                lastSegment.RightLimitAtStartTime,
                lastSegment.Slope
            );

            var normalizedElements = sequence.Elements.ToList();
            normalizedElements[^1] = lastSegment;
            sequence = new Sequence(normalizedElements);

            t = isPointAffine ? lastPoint.Time : lastPoint.Time + 1;
            d = 1;
            // The final segment may be longer than one period.
            c = lastSegment.IsInfinite ? 0 : lastSegment.Slope * d;
        }
        else // right-closed
        {
            // the actual last point is ignored because unneeded
            var lastSegment = (Segment)sequence.Elements[^2];
            var lastPoint = (Point)sequence.Elements[^3];
            var isPointAffine = lastPoint.Value == lastSegment.RightLimitAtStartTime;

            // normalize last segment length
            lastSegment = new Segment(
                lastSegment.StartTime,
                lastSegment.StartTime + (isPointAffine ? 1 : 2),
                lastSegment.RightLimitAtStartTime,
                lastSegment.Slope
            );

            var normalizedElements = sequence.Elements.SkipLast(1).ToList();
            normalizedElements[^1] = lastSegment;
            sequence = new Sequence(normalizedElements);

            t = isPointAffine ? lastPoint.Time : lastPoint.Time + 1;
            d = 1;
            // The final segment may be longer than one period.
            c = lastSegment.IsInfinite ? 0 : lastSegment.Slope * d;
        }

        var curve = new Curve(
            sequence,
            t, d, c
        );

        // Nancy does not consider UI curves to be UA as well, but MPPG syntax does.
        if(curve is {IsUltimatelyInfinite: false} and not {IsUltimatelyAffine: true})
            throw new InvalidOperationException("This curve is not UA");

        return curve
            .ToExpression("");
    }
}
