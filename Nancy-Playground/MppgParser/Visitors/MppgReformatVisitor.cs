using System.Text;
using Antlr4.Runtime.Tree;
using Unipi.MppgParser.Grammar;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

/// <summary>
/// Reformats an MPPG expression back to source text with explicit precedence and normalized spacing:
/// compound operands are parenthesized, call-shaped operators and rational literals are tight, and
/// binary operators are spaced.
/// </summary>
/// <remarks>
/// Operands are parenthesized only when they are themselves compound, i.e. they carry a binary
/// operator, so <c>x + y</c> stays bare while <c>x * y + z</c> becomes <c>(x * y) + z</c>.
/// A call-shaped operator is written as <c>bucket(2, 5)</c> and a fraction as <c>1/2</c>, while a
/// division of variables stays spaced, <c>x / y</c>.
/// A rule with no override of its own is written by joining its children with spaces.
///
/// Every visit appends to one buffer and returns what it wrote as a <see cref="Written"/>.
/// </remarks>
public sealed class MppgReformatVisitor : MppgBaseVisitor<MppgReformatVisitor.Written>
{
    /// <summary>
    /// What a visit wrote, from which the rule above decides on parentheses and spacing.
    /// </summary>
    public enum Written
    {
        /// <summary>
        /// No text, as for an error node.
        /// </summary>
        Nothing = 0,

        /// <summary>
        /// A number literal with its sign, if any, as in <c>2</c>, <c>-3</c> and <c>-inf</c>.
        /// </summary>
        NumberLiteral,

        /// <summary>
        /// An operation between numbers or curves with a binary operator at its top, as in <c>x + y</c>, <c>1/2</c> and <c>f comp g</c>.
        /// It is parenthesized where it is an operand.
        /// </summary>
        Compound,

        /// <summary>
        /// Any other text, such as a name, a call, a bracketed or negated expression, a segment or a command.
        /// </summary>
        Other
    }

    private readonly StringBuilder _buffer;

    private MppgReformatVisitor(StringBuilder buffer)
    {
        _buffer = buffer;
    }

    /// <summary>
    /// Reformats <paramref name="tree"/>, which is an expression, a command or a whole statement line.
    /// </summary>
    public static string Reformat(IParseTree tree)
    {
        var buffer = new StringBuilder();
        new MppgReformatVisitor(buffer).Visit(tree);
        return buffer.ToString();
    }

    /// <summary>
    /// Writes a token as it is in the source.
    /// </summary>
    public override Written VisitTerminal(ITerminalNode node)
    {
        _buffer.Append(node.GetText());
        return Written.Other;
    }

    /// <summary>
    /// Writes the children separated by spaces.
    /// </summary>
    /// <returns>
    /// What the child wrote, if only one wrote anything; <see cref="Written.Other"/> if several did.
    /// </returns>
    public override Written VisitChildren(IRuleNode node)
    {
        var written = Written.Nothing;
        for (var i = 0; i < node.ChildCount; i++)
        {
            if (written != Written.Nothing)
                _buffer.Append(' ');

            var child = Visit(node.GetChild(i));
            if (child != Written.Nothing)
                written = written == Written.Nothing ? child : Written.Other;
        }

        return written;
    }

    /// <summary>
    /// Writes a sum, a subtraction, a minimum or a maximum between numbers.
    /// </summary>
    public override Written VisitNumberSumSubMinMax(Grammar.NumberSumSubMinMaxContext context)
    {
        WriteOperand(context.numberExpression());
        _buffer.Append(' ').Append(context.op.Text).Append(' ');
        WriteOperand(context.numberProductExpression());
        return Written.Compound;
    }

    /// <summary>
    /// Writes a multiplication or a division between numbers.
    /// </summary>
    /// <remarks>
    /// Two literals divided with <c>/</c> are a fraction, so the operator is tight: <c>1/2</c>, <c>-3/2</c>.
    /// Any other operator is spaced, as in <c>7 div 2</c>.
    /// </remarks>
    public override Written VisitNumberProductMulDiv(Grammar.NumberProductMulDivContext context)
    {
        var left = WriteOperand(context.numberProductExpression());
        if (left == Written.NumberLiteral && context.op.Text == "/")
        {
            // The spacing of the operator depends on the divisor, so it is inserted once that is written.
            var operatorOffset = _buffer.Length;
            var right = WriteOperand(context.numberUnaryExpression());
            _buffer.Insert(operatorOffset, right == Written.NumberLiteral ? "/" : " / ");
        }
        else
        {
            _buffer.Append(' ').Append(context.op.Text).Append(' ');
            WriteOperand(context.numberUnaryExpression());
        }

        return Written.Compound;
    }

    /// <summary>
    /// Writes a number literal, whose sign is tight: <c>-3</c>, <c>+2</c>, <c>-inf</c>.
    /// </summary>
    public override Written VisitNumberLiteral(Grammar.NumberLiteralContext context)
    {
        WriteTight(context);
        return Written.NumberLiteral;
    }

    /// <summary>
    /// Writes a number with its sign, where the sign is a plus.
    /// </summary>
    public override Written VisitNumberPositive(Grammar.NumberPositiveContext context) => WriteTight(context);

    /// <summary>
    /// Writes a number with its sign, where the sign is a minus.
    /// </summary>
    public override Written VisitNumberNegative(Grammar.NumberNegativeContext context) => WriteTight(context);

    /// <summary>
    /// Writes a curve with its sign, where the sign is a plus.
    /// </summary>
    public override Written VisitFunctionPositive(Grammar.FunctionPositiveContext context) => WriteTight(context);

    /// <summary>
    /// Writes a curve with its sign, where the sign is a minus.
    /// </summary>
    public override Written VisitFunctionNegative(Grammar.FunctionNegativeContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>assert</c> command, either the two-sided comparison or the one-sided
    /// <c>is</c>/<c>is not</c> property form.
    /// </summary>
    public override Written VisitAssertion(Grammar.AssertionContext context)
    {
        _buffer.Append("assert(");
        Visit(context.expression());
        _buffer.Append(' ');
        Visit(context.assertionTail());
        _buffer.Append(')');
        return Written.Other;
    }

    /// <summary>
    /// Writes a <c>printExpression</c> command.
    /// </summary>
    public override Written VisitPrintExpressionCommand(Grammar.PrintExpressionCommandContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>plot</c> command.
    /// </summary>
    public override Written VisitPlotCommand(Grammar.PlotCommandContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>plotTikz</c> command.
    /// </summary>
    public override Written VisitPlotTikzCommand(Grammar.PlotTikzCommandContext context) => WriteTight(context);

    /// <summary>
    /// Writes one option of a plot command.
    /// </summary>
    public override Written VisitPlotOption(Grammar.PlotOptionContext context) => WriteTight(context);

    /// <summary>
    /// Writes the interval a plot is drawn over.
    /// </summary>
    public override Written VisitInterval(Grammar.IntervalContext context) => WriteTight(context);

    /// <summary>
    /// Writes a bracketed function expression.
    /// </summary>
    public override Written VisitFunctionBrackets(Grammar.FunctionBracketsContext context) => WriteTight(context);

    /// <summary>
    /// Writes a bracketed number expression.
    /// </summary>
    public override Written VisitEncNumberBrackets(Grammar.EncNumberBracketsContext context) => WriteTight(context);

    /// <summary>
    /// Writes a chain of sum-level operations, with the grouping made explicit.
    /// </summary>
    public override Written VisitFunctionSumChain(Grammar.FunctionSumChainContext context) =>
        WriteChain(context.functionSumStart(), context.functionSumSuffix());

    /// <summary>
    /// Writes a sum-level operation with the scalar written first, as in <c>1 + f</c>.
    /// </summary>
    public override Written VisitFunctionShiftMinMaxRev(Grammar.FunctionShiftMinMaxRevContext context)
    {
        WriteOperand(context.numberExpression());
        _buffer.Append(' ').Append(context.op.Text).Append(' ');
        WriteOperand(context.functionProductExpression());
        return Written.Compound;
    }

    /// <summary>
    /// Writes a chain of product-level operations, with the grouping made explicit.
    /// </summary>
    public override Written VisitFunctionProductChain(Grammar.FunctionProductChainContext context) =>
        WriteChain(context.functionProductStart(), context.functionProductSuffix());

    /// <summary>
    /// Writes the product chain that a scalar starts, where it starts a sum.
    /// </summary>
    public override Written VisitFunctionScalarFirstChain(Grammar.FunctionScalarFirstChainContext context) =>
        WriteChain(context.functionScalarFirstTail(), context.functionProductSuffix());

    /// <summary>
    /// Writes the product chain that a curve starts, where it starts a sum.
    /// </summary>
    public override Written VisitFunctionSumFunctionStart(Grammar.FunctionSumFunctionStartContext context) =>
        WriteChain(context.functionUnaryExpression(), context.functionProductSuffix());

    /// <summary>
    /// Writes the operation that a scalar starts, where it starts a sum.
    /// The tail writes the scalar too, as its left operand.
    /// </summary>
    public override Written VisitFunctionSumScalarStart(Grammar.FunctionSumScalarStartContext context) =>
        Visit(context.functionSumScalarTail());

    /// <summary>
    /// Writes a product-level operation with the scalar written first.
    /// The tail writes the scalar too, as its left operand.
    /// </summary>
    public override Written VisitFunctionScalarFirst(Grammar.FunctionScalarFirstContext context) =>
        Visit(context.functionScalarFirstTail());

    /// <summary>
    /// Writes a scalar multiplication with the scalar written first, as in <c>2 * f</c>.
    /// </summary>
    public override Written VisitFunctionScalarMulRev(Grammar.FunctionScalarMulRevContext context)
    {
        WriteOperand(context.numberProductExpression());
        _buffer.Append(" * ");
        WriteOperand(context.functionUnaryExpression());
        return Written.Compound;
    }

    /// <summary>
    /// Writes a deconvolution with a scalar written first.
    /// </summary>
    public override Written VisitFunctionScalarDeconvolutionRev(Grammar.FunctionScalarDeconvolutionRevContext context)
    {
        WriteOperand(context.numberProductExpression());
        _buffer.Append(" / ");
        WriteOperand(context.functionUnaryExpression());
        return Written.Compound;
    }

    /// <summary>
    /// Writes a composition between two scalars.
    /// </summary>
    public override Written VisitFunctionScalarScalarComposition(Grammar.FunctionScalarScalarCompositionContext context)
    {
        WriteOperand(context.numberProductExpression());
        _buffer.Append(" comp ");
        WriteOperand(context.numberUnaryExpression());
        return Written.Compound;
    }

    /// <summary>
    /// Writes a composition with the scalar written first.
    /// </summary>
    public override Written VisitFunctionScalarCompositionRev(Grammar.FunctionScalarCompositionRevContext context)
    {
        WriteOperand(context.numberProductExpression());
        _buffer.Append(" comp ");
        WriteOperand(context.functionUnaryExpression());
        return Written.Compound;
    }

    /// <summary>
    /// Writes a <c>ratency</c> call.
    /// </summary>
    public override Written VisitRateLatency(Grammar.RateLatencyContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>bucket</c> call.
    /// </summary>
    public override Written VisitTokenBucket(Grammar.TokenBucketContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>affine</c> call.
    /// </summary>
    public override Written VisitAffineFunction(Grammar.AffineFunctionContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>step</c> call.
    /// </summary>
    public override Written VisitStepFunction(Grammar.StepFunctionContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>stair</c> call.
    /// </summary>
    public override Written VisitStairFunction(Grammar.StairFunctionContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>delay</c> call.
    /// </summary>
    public override Written VisitDelayFunction(Grammar.DelayFunctionContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>star</c> call, which is also spelled <c>subaddclosure</c>.
    /// </summary>
    public override Written VisitFunctionSubadditiveClosure(Grammar.FunctionSubadditiveClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>superaddclosure</c> call.
    /// </summary>
    public override Written VisitFunctionSuperadditiveClosure(Grammar.FunctionSuperadditiveClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>hShift</c> call.
    /// </summary>
    public override Written VisitFunctionHShift(Grammar.FunctionHShiftContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>vShift</c> call.
    /// </summary>
    public override Written VisitFunctionVShift(Grammar.FunctionVShiftContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>inv</c> call, which is also spelled <c>low_inv</c>.
    /// </summary>
    public override Written VisitFunctionLowerPseudoInverse(Grammar.FunctionLowerPseudoInverseContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>up_inv</c> call.
    /// </summary>
    public override Written VisitFunctionUpperPseudoInverse(Grammar.FunctionUpperPseudoInverseContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>upclosure</c> call.
    /// </summary>
    public override Written VisitFunctionUpNonDecreasingClosure(Grammar.FunctionUpNonDecreasingClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>nnupclosure</c> call.
    /// </summary>
    public override Written VisitFunctionNonNegativeUpNonDecreasingClosure(Grammar.FunctionNonNegativeUpNonDecreasingClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>lowclosure</c> call.
    /// </summary>
    public override Written VisitFunctionLowNonDecreasingClosure(Grammar.FunctionLowNonDecreasingClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>nnlowclosure</c> call.
    /// </summary>
    public override Written VisitFunctionNonNegativeLowNonDecreasingClosure(Grammar.FunctionNonNegativeLowNonDecreasingClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>upnoninc</c>/<c>upnonincclosure</c> call.
    /// </summary>
    public override Written VisitFunctionUpNonIncreasingClosure(Grammar.FunctionUpNonIncreasingClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>lownoninc</c>/<c>lownonincclosure</c> call.
    /// </summary>
    public override Written VisitFunctionLowNonIncreasingClosure(Grammar.FunctionLowNonIncreasingClosureContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>left-ext</c> call.
    /// </summary>
    public override Written VisitFunctionLeftExt(Grammar.FunctionLeftExtContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>right-ext</c> call.
    /// </summary>
    public override Written VisitFunctionRightExt(Grammar.FunctionRightExtContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>floor</c> call applied to a curve.
    /// </summary>
    public override Written VisitFunctionFloor(Grammar.FunctionFloorContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>ceil</c> call applied to a curve.
    /// </summary>
    public override Written VisitFunctionCeil(Grammar.FunctionCeilContext context) => WriteTight(context);

    /// <summary>
    /// Writes a sample or a one-sided limit, as in f(3), f(3-) and f(3~+).
    /// </summary>
    public override Written VisitFunctionSample(Grammar.FunctionSampleContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>hDev</c> call.
    /// </summary>
    public override Written VisitFunctionHorizontalDeviation(Grammar.FunctionHorizontalDeviationContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>vDev</c> call.
    /// </summary>
    public override Written VisitFunctionVerticalDeviation(Grammar.FunctionVerticalDeviationContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>zDev</c> call.
    /// </summary>
    public override Written VisitFunctionZDeviation(Grammar.FunctionZDeviationContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>floor</c> call applied to a number.
    /// </summary>
    public override Written VisitEncNumberFloor(Grammar.EncNumberFloorContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>ceil</c> call applied to a number.
    /// </summary>
    public override Written VisitEncNumberCeil(Grammar.EncNumberCeilContext context) => WriteTight(context);

    /// <summary>
    /// Writes an <c>abs</c> call.
    /// </summary>
    public override Written VisitEncNumberAbs(Grammar.EncNumberAbsContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>pow</c> call.
    /// </summary>
    public override Written VisitEncNumberPow(Grammar.EncNumberPowContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>gcd</c> call.
    /// </summary>
    public override Written VisitEncNumberGcd(Grammar.EncNumberGcdContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>lcm</c> call.
    /// </summary>
    public override Written VisitEncNumberLcm(Grammar.EncNumberLcmContext context) => WriteTight(context);

    /// <summary>
    /// Writes a <c>uaf</c> call, i.e. the sequence it is given.
    /// </summary>
    public override Written VisitUltimatelyAffineFunction(Grammar.UltimatelyAffineFunctionContext context) => WriteTight(context);

    /// <summary>
    /// Writes an endpoint of a segment, as in <c>(0, -3)</c>.
    /// </summary>
    public override Written VisitEndpoint(Grammar.EndpointContext context) => WriteTight(context);

    /// <summary>
    /// Writes a point or a segment, with its brackets tight against its endpoints.
    /// </summary>
    public override Written VisitElement(Grammar.ElementContext context)
    {
        _buffer.Append(context.Start.Text);
        Visit(context.endpoint());
        if (context.segment() is { } segment)
        {
            _buffer.Append(' ');
            Visit(segment);
        }
        else
        {
            _buffer.Append(']');
        }

        return Written.Other;
    }

    /// <summary>
    /// Writes a <c>upp</c> call, i.e. the transient and periodic parts it is given.
    /// </summary>
    public override Written VisitUltimatelyPseudoPeriodicFunction(Grammar.UltimatelyPseudoPeriodicFunctionContext context) => WriteTight(context);

    /// <summary>
    /// Writes the transient sequence and its trailing comma.
    /// </summary>
    public override Written VisitUppTransientPart(Grammar.UppTransientPartContext context) => WriteTight(context);

    /// <summary>
    /// Writes the period of an <c>upp</c> call.
    /// </summary>
    public override Written VisitUppPeriodicPart(Grammar.UppPeriodicPartContext context) => WriteTight(context);

    /// <summary>
    /// Writes the increment and optional period length, with their leading commas.
    /// </summary>
    public override Written VisitIncrement(Grammar.IncrementContext context) => WriteTight(context);

    /// <summary>
    /// Writes the period length with its leading comma.
    /// </summary>
    public override Written VisitPeriodLenght(Grammar.PeriodLenghtContext context) => WriteTight(context);

    /// <summary>
    /// Writes what follows the first endpoint of a segment: its slope, if given, its second endpoint and its closing bracket.
    /// </summary>
    public override Written VisitSegment(Grammar.SegmentContext context)
    {
        if (context.numberExpression() is { } slope)
        {
            Visit(slope);
            _buffer.Append(' ');
        }

        Visit(context.endpoint());
        _buffer.Append(context.close.Text);
        return Written.Other;
    }

    /// <summary>
    /// Writes <paramref name="operand"/>, in parentheses if it is compound.
    /// </summary>
    /// <returns>
    /// What is in the buffer for the operand: <see cref="Written.Other"/> for a parenthesized one.
    /// </returns>
    private Written WriteOperand(IParseTree operand)
    {
        var operandOffset = _buffer.Length;
        var written = Visit(operand);
        if (written == Written.Compound)
        {
            _buffer.Insert(operandOffset, '(');
            _buffer.Append(')');
            return Written.Other;
        }
        else
        {
            return written;
        }
    }

    /// <summary>
    /// Writes a chain of operations that group from the left, as in <c>((f * g) * h) / x</c>.
    /// Without suffixes, it writes <paramref name="start"/> as it is.
    /// </summary>
    /// <param name="start">The first operand.</param>
    /// <param name="suffixes">The operations after it, each an operator followed by its right operand.</param>
    private Written WriteChain(IParseTree start, IReadOnlyList<IParseTree> suffixes)
    {
        if (suffixes.Count == 0)
        {
            return Visit(start);
        }
        else
        {
            // Every operation but the last is the left operand of the next one.
            _buffer.Append('(', suffixes.Count - 1);
            WriteOperand(start);
            for (var i = 0; i < suffixes.Count; i++)
            {
                _buffer.Append(' ').Append(suffixes[i].GetChild(0).GetText()).Append(' ');
                WriteOperand(suffixes[i].GetChild(1));
                if (i < suffixes.Count - 1)
                    _buffer.Append(')');
            }

            return Written.Compound;
        }
    }

    /// <summary>
    /// Writes the children of <paramref name="node"/> with no space between them, except after a comma:
    /// <c>bucket(2, 5)</c>, <c>(x + y)</c>, <c>-x</c>, <c>out="p.png"</c>.
    /// </summary>
    private Written WriteTight(IRuleNode node)
    {
        for (var i = 0; i < node.ChildCount; i++)
        {
            var child = node.GetChild(i);
            Visit(child);
            if (child is ITerminalNode { Symbol.Text: "," })
                _buffer.Append(' ');
        }

        return Written.Other;
    }
}
