using Antlr4.Runtime.Tree;
using Unipi.MppgParser.Grammar;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Utility;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;
using static Unipi.Nancy.Playground.MppgParser.Visitors.CodeGeneration.NancyCodeTreeBuilder;

namespace Unipi.Nancy.Playground.MppgParser.Visitors.CodeGeneration;

internal sealed class ToNancyExpressionsCodeTreeVisitor : MppgBaseVisitor<GeneratedCode>
{
    private readonly HashSet<string> _declaredVariables = [];
    private readonly SyntaxVersion _syntaxVersion;
    private readonly ExpressionSyntax? _evaluationSettings;
    private readonly bool _clearOperands;

    public ToNancyExpressionsCodeTreeVisitor(SyntaxVersion syntaxVersion, CacheSettings? cacheSettings = null)
    {
        _syntaxVersion = syntaxVersion == default ? SyntaxVersion.Latest : syntaxVersion;
        _clearOperands = cacheSettings?.ClearOperandsWhenComputed == true;
        _evaluationSettings = cacheSettings is null ? null : ParseExpression(CachePolicyCode.ExpressionSettings(cacheSettings));
    }

    /// <summary>
    /// Any grammar rule without a dedicated Visit override reaches here instead of silently
    /// aggregating away its children's results. A rule with a single child is a pass-through
    /// wrapper (e.g. an unlabeled alternative like <c>functionExpression: functionSumExpression;</c>)
    /// and is forwarded as-is; anything else is a genuinely unported construct, and fails loudly
    /// so it is reported as NOT IMPLEMENTED at the statement level, rather than as a null downstream.
    /// </summary>
    public override GeneratedCode VisitChildren(IRuleNode node) =>
        node.ChildCount == 1
            ? node.GetChild(0).Accept(this)
            : throw new NotImplementedCodeGenerationException(node.GetText());

    protected override GeneratedCode DefaultResult =>
        throw new NotImplementedCodeGenerationException("<no code>");

    public CompilationUnitSyntax ToCompilationUnit(
        Unipi.MppgParser.Grammar.MppgParser.ProgramContext context)
    {
        var statementLines = context.GetRuleContexts<Unipi.MppgParser.Grammar.MppgParser.StatementLineContext>();
        var usesPlots = statementLines.UsesPlots();
        var usesImagePlots = statementLines.UsesImagePlots();
        var usesTikzPlots = statementLines.UsesTikzPlots();
        return NancyCodeTreeBuilder.ToCompilationUnit(
            context,
            this,
            GetPackageDirectives(usesImagePlots, usesTikzPlots),
            GetUsingNames(usesPlots, usesImagePlots, usesTikzPlots));
    }

    public override GeneratedCode VisitExpression(Unipi.MppgParser.Grammar.MppgParser.ExpressionContext context) =>
        context.GetChild(0).Accept(this);

    public override GeneratedCode VisitFunctionEnclosedExpressionExp(
        Unipi.MppgParser.Grammar.MppgParser.FunctionEnclosedExpressionExpContext context) =>
        context.GetChild(0).Accept(this);

    public override GeneratedCode VisitStatementLine(
        Unipi.MppgParser.Grammar.MppgParser.StatementLineContext context) =>
        NancyCodeTreeBuilder.VisitStatementLine(context, this);

    public override GeneratedCode VisitAssignment(Unipi.MppgParser.Grammar.MppgParser.AssignmentContext context) =>
        NancyCodeTreeBuilder.VisitAssignment(context, this, _declaredVariables, GetDeclarationType,
            nameExpression: _evaluationSettings is not null);

    public override GeneratedCode VisitExpressionCommand(
        Unipi.MppgParser.Grammar.MppgParser.ExpressionCommandContext context) =>
        NancyCodeTreeBuilder.VisitExpressionCommand(context, this, PrintedExpression);

    public override GeneratedCode VisitPrintExpressionCommand(
        Unipi.MppgParser.Grammar.MppgParser.PrintExpressionCommandContext context) =>
        NancyCodeTreeBuilder.VisitPrintExpressionCommand(context);

    public override GeneratedCode VisitComment(Unipi.MppgParser.Grammar.MppgParser.CommentContext context) =>
        NancyCodeTreeBuilder.VisitComment(context);

    private static string GetDeclarationType(
        Unipi.MppgParser.Grammar.MppgParser.ExpressionContext expressionContext) =>
        expressionContext.GetExpressionType() switch
        {
            ExpressionType.Function => "CurveExpression",
            ExpressionType.Number => "RationalExpression",
            _ => "var"
        };

    private ExpressionSyntax PrintedExpression(ExpressionSyntax expression, ExpressionType expressionType) =>
        expressionType == ExpressionType.Function
            ? CallMember(ComputeExpression(expression), "ToCodeString")
            : ComputeExpression(expression);

    public override GeneratedCode VisitEncNumberVariableExp(
        Unipi.MppgParser.Grammar.MppgParser.EncNumberVariableExpContext context) =>
        GeneratedCode.Expression(IdentifierName(context.GetChild(0).GetText()));

    public override GeneratedCode VisitFunctionVariableExp(
        Unipi.MppgParser.Grammar.MppgParser.FunctionVariableExpContext context) =>
        GeneratedCode.Expression(IdentifierName(context.GetChild(0).GetText()));

    public override GeneratedCode VisitNumberLiteral(
        Unipi.MppgParser.Grammar.MppgParser.NumberLiteralContext context)
    {
        var visitor = new NumberLiteralVisitor();
        var number = context.Accept(visitor);
        // Expressions.FromRational takes a Rational, so a whole number converts implicitly as a bare
        // argument. RationalExpression itself has no such conversion, so unlike the direct API profile
        // this stays scoped to the one FromRational argument: nothing past it is ever bare.
        var argument = number.ToBareIntCodeStringOrNull() ?? number.ToExplicitCodeString();
        return GeneratedCode.Expression(Invoke(
            Member(IdentifierName("Expressions"), "FromRational"),
            ParseExpression(argument)));
    }

    public override GeneratedCode VisitEncNumberBrackets(
        Unipi.MppgParser.Grammar.MppgParser.EncNumberBracketsContext context) =>
        GeneratedCode.Expression(ParenthesizedExpression(context.numberExpression().Accept(this).SingleExpression()));

    public override GeneratedCode VisitNumberPositive(
        Unipi.MppgParser.Grammar.MppgParser.NumberPositiveContext context) =>
        context.numberUnaryExpression().Accept(this);

    public override GeneratedCode VisitNumberNegative(
        Unipi.MppgParser.Grammar.MppgParser.NumberNegativeContext context) =>
        GeneratedCode.Expression(CallMember(
            context.numberUnaryExpression().Accept(this).SingleExpression(),
            "Negate"));

    public override GeneratedCode VisitNumberSumAtom(
        Unipi.MppgParser.Grammar.MppgParser.NumberSumAtomContext context) =>
        context.numberProductExpression().Accept(this);

    public override GeneratedCode VisitNumberProductAtom(
        Unipi.MppgParser.Grammar.MppgParser.NumberProductAtomContext context) =>
        context.numberUnaryExpression().Accept(this);

    public override GeneratedCode VisitNumberUnaryAtom(
        Unipi.MppgParser.Grammar.MppgParser.NumberUnaryAtomContext context) =>
        context.numberEnclosedExpression().Accept(this);

    public override GeneratedCode VisitNumberProductMulDiv(
        Unipi.MppgParser.Grammar.MppgParser.NumberProductMulDivContext context)
    {
        var left = context.numberProductExpression().Accept(this).SingleExpression();
        var right = context.numberUnaryExpression().Accept(this).SingleExpression();
        return GeneratedCode.Expression(context.op.Type switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PROD_SIGN =>
                BinaryExpression(SyntaxKind.MultiplyExpression, left, right),
            Unipi.MppgParser.Grammar.MppgParser.DIV_SIGN or Unipi.MppgParser.Grammar.MppgParser.DIV_OP =>
                BinaryExpression(SyntaxKind.DivideExpression, left, right),
            Unipi.MppgParser.Grammar.MppgParser.MOD_OP =>
                CallMember(left, "Remainder", right),
            _ => throw new InvalidOperationException($"Unexpected operation: {context.op.Text}")
        });
    }

    public override GeneratedCode VisitNumberSumSubMinMax(
        Unipi.MppgParser.Grammar.MppgParser.NumberSumSubMinMaxContext context)
    {
        var left = context.GetChild(0).Accept(this).SingleExpression();
        var right = context.GetChild(2).Accept(this).SingleExpression();
        return GeneratedCode.Expression(context.op.Type switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PLUS =>
                BinaryExpression(SyntaxKind.AddExpression, left, right),
            Unipi.MppgParser.Grammar.MppgParser.MINUS =>
                BinaryExpression(SyntaxKind.SubtractExpression, left, right),
            Unipi.MppgParser.Grammar.MppgParser.WEDGE =>
                Invoke(Member(IdentifierName("RationalExpression"), "Min"), left, right),
            Unipi.MppgParser.Grammar.MppgParser.VEE =>
                Invoke(Member(IdentifierName("RationalExpression"), "Max"), left, right),
            _ => throw new InvalidOperationException($"Unexpected operation: {context.op.Text}")
        });
    }

    public override GeneratedCode VisitEncNumberFloor(Unipi.MppgParser.Grammar.MppgParser.EncNumberFloorContext context) =>
        GeneratedCode.Expression(CallMember(
            context.numberExpression().Accept(this).SingleExpression(), "Floor"));

    public override GeneratedCode VisitEncNumberCeil(Unipi.MppgParser.Grammar.MppgParser.EncNumberCeilContext context) =>
        GeneratedCode.Expression(CallMember(
            context.numberExpression().Accept(this).SingleExpression(), "Ceil"));

    public override GeneratedCode VisitEncNumberAbs(Unipi.MppgParser.Grammar.MppgParser.EncNumberAbsContext context) =>
        GeneratedCode.Expression(CallMember(
            context.numberExpression().Accept(this).SingleExpression(), "AbsoluteValue"));

    public override GeneratedCode VisitEncNumberPow(Unipi.MppgParser.Grammar.MppgParser.EncNumberPowContext context) =>
        GeneratedCode.Expression(BinaryRationalCode("Pow", Operands(context.numberExpression())));

    public override GeneratedCode VisitEncNumberGcd(Unipi.MppgParser.Grammar.MppgParser.EncNumberGcdContext context) =>
        GeneratedCode.Expression(BinaryRationalCode("GreatestCommonDivisor", Operands(context.numberExpression())));

    public override GeneratedCode VisitEncNumberLcm(Unipi.MppgParser.Grammar.MppgParser.EncNumberLcmContext context) =>
        GeneratedCode.Expression(BinaryRationalCode("LeastCommonMultiple", Operands(context.numberExpression())));

    private (ExpressionSyntax Left, ExpressionSyntax Right) Operands(
        Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext[] operands) =>
        (operands[0].Accept(this).SingleExpression(), operands[1].Accept(this).SingleExpression());

    private static ExpressionSyntax BinaryRationalCode(string method, (ExpressionSyntax Left, ExpressionSyntax Right) operands) =>
        CallMember(operands.Left, method, operands.Right);

    public override GeneratedCode VisitRateLatency(Unipi.MppgParser.Grammar.MppgParser.RateLatencyContext context)
    {
        var rate = ComputeExpression(context.GetChild(2).Accept(this).SingleExpression());
        var latency = ComputeExpression(context.GetChild(4).Accept(this).SingleExpression());
        return CurveExpression("ratency", ObjectCreate("RateLatencyServiceCurve", rate, latency));
    }

    public override GeneratedCode VisitTokenBucket(Unipi.MppgParser.Grammar.MppgParser.TokenBucketContext context)
    {
        var rate = ComputeExpression(context.GetChild(2).Accept(this).SingleExpression());
        var burst = ComputeExpression(context.GetChild(4).Accept(this).SingleExpression());
        return CurveExpression("bucket", ObjectCreate("SigmaRhoArrivalCurve", burst, rate));
    }

    public override GeneratedCode VisitDelayFunction(Unipi.MppgParser.Grammar.MppgParser.DelayFunctionContext context)
    {
        var delay = ComputeExpression(context.GetChild(2).Accept(this).SingleExpression());
        return CurveExpression("delay", ObjectCreate("DelayServiceCurve", delay));
    }

    public override GeneratedCode VisitZeroFunction(Unipi.MppgParser.Grammar.MppgParser.ZeroFunctionContext context) =>
        CurveExpression("zero", Invoke(Member(IdentifierName("Curve"), "Zero")));

    public override GeneratedCode VisitEpsilonFunction(Unipi.MppgParser.Grammar.MppgParser.EpsilonFunctionContext context) =>
        CurveExpression("epsilon", Invoke(Member(IdentifierName("Curve"), "PlusInfinite")));

    public override GeneratedCode VisitAffineFunction(Unipi.MppgParser.Grammar.MppgParser.AffineFunctionContext context)
    {
        var slope = ComputeExpression(context.GetChild(2).Accept(this).SingleExpression());
        var constant = ComputeExpression(context.GetChild(4).Accept(this).SingleExpression());
        return CurveExpression("affine", ObjectCreate("Curve",
            ObjectCreate("Sequence", CollectionOf(
                ObjectCreate("Point", IntLiteral(0), constant),
                ObjectCreate("Segment", IntLiteral(0), IntLiteral(1), constant, slope))),
            IntLiteral(0), IntLiteral(1), slope));
    }

    public override GeneratedCode VisitStepFunction(Unipi.MppgParser.Grammar.MppgParser.StepFunctionContext context)
    {
        var o = ComputeExpression(context.GetChild(2).Accept(this).SingleExpression());
        var h = ComputeExpression(context.GetChild(4).Accept(this).SingleExpression());
        return CurveExpression("step", ObjectCreate("StepCurve", h, o));
    }

    public override GeneratedCode VisitStairFunction(Unipi.MppgParser.Grammar.MppgParser.StairFunctionContext context)
    {
        var o = ComputeExpression(context.GetChild(2).Accept(this).SingleExpression());
        var l = ComputeExpression(context.GetChild(4).Accept(this).SingleExpression());
        var h = ComputeExpression(context.GetChild(6).Accept(this).SingleExpression());
        return CurveExpression("stair", CallMember(ObjectCreate("StairCurve", h, l), "DelayBy", o));
    }

    // Ultimately-affine/periodic function literals are themselves a full sub-grammar (breakpoints and
    // periods); rather than walk it again here, this reuses the existing parser that already turns
    // it into a Curve value, and splices its ToCodeString() rendering in as a parsed expression.
    public override GeneratedCode VisitUltimatelyAffineFunction(Unipi.MppgParser.Grammar.MppgParser.UltimatelyAffineFunctionContext context) =>
        CurveExpression("uaf", ParseExpression(ConcreteCurveCode(context.Accept(new ExpressionVisitor(null)))));

    public override GeneratedCode VisitUltimatelyPseudoPeriodicFunction(Unipi.MppgParser.Grammar.MppgParser.UltimatelyPseudoPeriodicFunctionContext context) =>
        CurveExpression("upp", ParseExpression(ConcreteCurveCode(context.Accept(new ExpressionVisitor(null)))));

    private static string ConcreteCurveCode(IExpression expression) =>
        expression is ConcreteCurveExpression concreteCurve
            ? concreteCurve.Value.ToCodeString().UseNamedInfinityConstants()
            : throw new InvalidOperationException("Expected ConcreteCurveExpression");

    public override GeneratedCode VisitFunctionPositive(Unipi.MppgParser.Grammar.MppgParser.FunctionPositiveContext context) =>
        context.functionUnaryExpression().Accept(this);

    public override GeneratedCode VisitFunctionNegative(Unipi.MppgParser.Grammar.MppgParser.FunctionNegativeContext context) =>
        GeneratedCode.Expression(CallMember(context.functionUnaryExpression().Accept(this).SingleExpression(), "Negate"));

    public override GeneratedCode VisitFunctionBrackets(Unipi.MppgParser.Grammar.MppgParser.FunctionBracketsContext context) =>
        GeneratedCode.Expression(ParenthesizedExpression(context.GetChild(1).Accept(this).SingleExpression()));

    public override GeneratedCode VisitFunctionSubadditiveClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionSubadditiveClosureContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "SubAdditiveClosure"));

    public override GeneratedCode VisitFunctionSuperadditiveClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionSuperadditiveClosureContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "SuperAdditiveClosure"));

    public override GeneratedCode VisitFunctionHShift(Unipi.MppgParser.Grammar.MppgParser.FunctionHShiftContext context)
    {
        var curve = context.GetChild(2).Accept(this).SingleExpression();
        var shift = context.GetChild(4).Accept(this).SingleExpression();
        return GeneratedCode.Expression(CallMember(curve, "HorizontalShift", shift));
    }

    public override GeneratedCode VisitFunctionVShift(Unipi.MppgParser.Grammar.MppgParser.FunctionVShiftContext context)
    {
        var curve = context.GetChild(2).Accept(this).SingleExpression();
        var shift = context.GetChild(4).Accept(this).SingleExpression();
        return GeneratedCode.Expression(CallMember(curve, "VerticalShift", shift));
    }

    public override GeneratedCode VisitFunctionLowerPseudoInverse(Unipi.MppgParser.Grammar.MppgParser.FunctionLowerPseudoInverseContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "LowerPseudoInverse"));

    public override GeneratedCode VisitFunctionUpperPseudoInverse(Unipi.MppgParser.Grammar.MppgParser.FunctionUpperPseudoInverseContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "UpperPseudoInverse"));

    public override GeneratedCode VisitFunctionUpNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionUpNonDecreasingClosureContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToUpperNonDecreasing"));

    public override GeneratedCode VisitFunctionNonNegativeUpNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionNonNegativeUpNonDecreasingClosureContext context) =>
        GeneratedCode.Expression(CallMember(
            CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToNonNegative"),
            "ToUpperNonDecreasing"));

    public override GeneratedCode VisitFunctionLowNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionLowNonDecreasingClosureContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToLowerNonDecreasing"));

    public override GeneratedCode VisitFunctionNonNegativeLowNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionNonNegativeLowNonDecreasingClosureContext context) =>
        GeneratedCode.Expression(CallMember(
            CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToNonNegative"),
            "ToLowerNonDecreasing"));

    public override GeneratedCode VisitFunctionUpNonIncreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionUpNonIncreasingClosureContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToUpperNonIncreasing"));

    public override GeneratedCode VisitFunctionLowNonIncreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionLowNonIncreasingClosureContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToLowerNonIncreasing"));

    public override GeneratedCode VisitFunctionLeftExt(Unipi.MppgParser.Grammar.MppgParser.FunctionLeftExtContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToLeftContinuous"));

    public override GeneratedCode VisitFunctionRightExt(Unipi.MppgParser.Grammar.MppgParser.FunctionRightExtContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "ToRightContinuous"));

    public override GeneratedCode VisitFunctionFloor(Unipi.MppgParser.Grammar.MppgParser.FunctionFloorContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "Floor"));

    public override GeneratedCode VisitFunctionCeil(Unipi.MppgParser.Grammar.MppgParser.FunctionCeilContext context) =>
        GeneratedCode.Expression(CallMember(context.GetChild(2).Accept(this).SingleExpression(), "Ceil"));

    public override GeneratedCode VisitFunctionName(Unipi.MppgParser.Grammar.MppgParser.FunctionNameContext context) =>
        GeneratedCode.Expression(IdentifierName(context.GetChild(0).GetText()));

    public override GeneratedCode VisitFunctionValueAt(Unipi.MppgParser.Grammar.MppgParser.FunctionValueAtContext context)
    {
        var curve = context.GetChild(0).Accept(this).SingleExpression();
        var time = context.GetChild(2).Accept(this).SingleExpression();
        return GeneratedCode.Expression(CallMember(curve, "ValueAt", time));
    }

    public override GeneratedCode VisitFunctionLeftLimitAt(Unipi.MppgParser.Grammar.MppgParser.FunctionLeftLimitAtContext context)
    {
        var curve = context.GetChild(0).Accept(this).SingleExpression();
        var time = context.GetChild(2).Accept(this).SingleExpression();
        return GeneratedCode.Expression(CallMember(curve, "LeftLimitAt", time));
    }

    public override GeneratedCode VisitFunctionRightLimitAt(Unipi.MppgParser.Grammar.MppgParser.FunctionRightLimitAtContext context)
    {
        var curve = context.GetChild(0).Accept(this).SingleExpression();
        var time = context.GetChild(2).Accept(this).SingleExpression();
        return GeneratedCode.Expression(CallMember(curve, "RightLimitAt", time));
    }

    public override GeneratedCode VisitFunctionHorizontalDeviation(Unipi.MppgParser.Grammar.MppgParser.FunctionHorizontalDeviationContext context) =>
        GeneratedCode.Expression(Invoke(Member(IdentifierName("Expressions"), "HorizontalDeviation"),
            context.GetChild(2).Accept(this).SingleExpression(), context.GetChild(4).Accept(this).SingleExpression()));

    public override GeneratedCode VisitFunctionVerticalDeviation(Unipi.MppgParser.Grammar.MppgParser.FunctionVerticalDeviationContext context) =>
        GeneratedCode.Expression(Invoke(Member(IdentifierName("Expressions"), "VerticalDeviation"),
            context.GetChild(2).Accept(this).SingleExpression(), context.GetChild(4).Accept(this).SingleExpression()));

    public override GeneratedCode VisitFunctionZDeviation(Unipi.MppgParser.Grammar.MppgParser.FunctionZDeviationContext context) =>
        GeneratedCode.Expression(Invoke(Member(IdentifierName("Expressions"), "ZDeviation"),
            context.GetChild(2).Accept(this).SingleExpression(), context.GetChild(4).Accept(this).SingleExpression()));

    public override GeneratedCode VisitFunctionSumChain(Unipi.MppgParser.Grammar.MppgParser.FunctionSumChainContext context)
    {
        var result = context.functionSumStart().Accept(this).SingleExpression();
        foreach (var suffix in context.functionSumSuffix())
        {
            switch (suffix)
            {
                case Unipi.MppgParser.Grammar.MppgParser.FunctionSumSubMinMaxSuffixContext sum:
                    result = ApplyFunctionFunctionSum(result, sum.op.Type, sum.functionProductExpression().Accept(this).SingleExpression());
                    break;
                case Unipi.MppgParser.Grammar.MppgParser.FunctionShiftMinMaxSuffixContext shift:
                    var right = shift.numberProductExpression().Accept(this).SingleExpression();
                    result = shift.op.Type switch
                    {
                        Unipi.MppgParser.Grammar.MppgParser.PLUS => CallMember(result, "VerticalShift", right),
                        Unipi.MppgParser.Grammar.MppgParser.MINUS => CallMember(result, "VerticalShift",
                            PrefixUnaryExpression(SyntaxKind.UnaryMinusExpression, ParenthesizedExpression(right))),
                        Unipi.MppgParser.Grammar.MppgParser.WEDGE => CallMember(result, "Minimum", ConstantCurveExpression(right)),
                        Unipi.MppgParser.Grammar.MppgParser.VEE => CallMember(result, "Maximum", ConstantCurveExpression(right)),
                        _ => throw new InvalidOperationException($"Unexpected operation type: {shift.op.Type}")
                    };
                    break;
                default:
                    throw new InvalidOperationException($"Unexpected function sum suffix: {suffix.GetType().Name}");
            }
        }
        return GeneratedCode.Expression(result);
    }

    public override GeneratedCode VisitFunctionShiftMinMaxRev(Unipi.MppgParser.Grammar.MppgParser.FunctionShiftMinMaxRevContext context)
    {
        var first = context.numberExpression().Accept(this).SingleExpression();
        var second = context.functionProductExpression().Accept(this).SingleExpression();
        return GeneratedCode.Expression(context.op.Type switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PLUS => CallMember(second, "VerticalShift", first),
            Unipi.MppgParser.Grammar.MppgParser.MINUS => CallMember(CallMember(second, "Negate"), "VerticalShift", first),
            Unipi.MppgParser.Grammar.MppgParser.WEDGE => CallMember(second, "Minimum", ConstantCurveExpression(first)),
            Unipi.MppgParser.Grammar.MppgParser.VEE => CallMember(second, "Maximum", ConstantCurveExpression(first)),
            _ => throw new InvalidOperationException($"Unexpected operation type: {context.op.Type}")
        });
    }

    public override GeneratedCode VisitFunctionProductChain(Unipi.MppgParser.Grammar.MppgParser.FunctionProductChainContext context) =>
        ProductChain(context.functionProductStart(), context.functionProductSuffix());

    /// <summary>
    /// A scalar-first product chain that starts a curve sum; its scalar is a child of the sum start.
    /// </summary>
    public override GeneratedCode VisitFunctionScalarFirstChain(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarFirstChainContext context) =>
        ProductChain(context.functionScalarFirstTail(), context.functionProductSuffix());

    /// <summary>
    /// A curve sum that starts with a curve: the product chain the curve starts.
    /// </summary>
    public override GeneratedCode VisitFunctionSumFunctionStart(Unipi.MppgParser.Grammar.MppgParser.FunctionSumFunctionStartContext context) =>
        ProductChain(context.functionUnaryExpression(), context.functionProductSuffix());

    /// <summary>
    /// A curve sum that starts with a scalar: the tail after the scalar holds the operation.
    /// </summary>
    public override GeneratedCode VisitFunctionSumScalarStart(Unipi.MppgParser.Grammar.MppgParser.FunctionSumScalarStartContext context) =>
        context.functionSumScalarTail().Accept(this);

    /// <summary>
    /// A scalar-first product: the tail after the scalar holds the operation.
    /// </summary>
    public override GeneratedCode VisitFunctionScalarFirst(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarFirstContext context) =>
        context.functionScalarFirstTail().Accept(this);

    /// <summary>
    /// A product chain given its first operand and its suffixes, folded left to right.
    /// </summary>
    private GeneratedCode ProductChain(Antlr4.Runtime.Tree.IParseTree start, Unipi.MppgParser.Grammar.MppgParser.FunctionProductSuffixContext[] suffixes)
    {
        var result = start.Accept(this).SingleExpression();
        foreach (var suffix in suffixes)
        {
            result = suffix switch
            {
                Unipi.MppgParser.Grammar.MppgParser.FunctionMinPlusConvolutionSuffixContext convolution =>
                    CallMember(result, "Convolution", convolution.functionUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionScalarMulSuffixContext scalarMul =>
                    BinaryExpression(SyntaxKind.MultiplyExpression, result, scalarMul.numberUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionMaxPlusConvolutionSuffixContext maxConvolution =>
                    CallMember(result, "MaxPlusConvolution", maxConvolution.functionUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionMinPlusDeconvolutionSuffixContext deconvolution =>
                    CallMember(result, "Deconvolution", deconvolution.functionUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionScalarDivSuffixContext scalarDiv =>
                    BinaryExpression(SyntaxKind.DivideExpression, result, scalarDiv.numberUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionMaxPlusDeconvolutionSuffixContext maxDeconvolution =>
                    CallMember(result, "MaxPlusDeconvolution", maxDeconvolution.functionUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionCompositionContext composition =>
                    CallMember(result, "Composition", composition.functionUnaryExpression().Accept(this).SingleExpression()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionScalarCompositionSuffixContext scalarComposition =>
                    ConstantCurveExpression(CallMember(result, "ValueAt", scalarComposition.numberUnaryExpression().Accept(this).SingleExpression())),
                _ => throw new InvalidOperationException($"Unexpected function product suffix: {suffix.GetType().Name}")
            };
        }
        return GeneratedCode.Expression(result);
    }

    public override GeneratedCode VisitFunctionScalarMulRev(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarMulRevContext context)
    {
        var first = context.numberProductExpression().Accept(this).SingleExpression();
        var second = context.functionUnaryExpression().Accept(this).SingleExpression();
        return GeneratedCode.Expression(BinaryExpression(SyntaxKind.MultiplyExpression, second, first));
    }

    public override GeneratedCode VisitFunctionScalarCompositionRev(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarCompositionRevContext context)
    {
        var first = context.numberProductExpression().Accept(this).SingleExpression();
        _ = context.functionUnaryExpression().Accept(this).SingleExpression();
        return GeneratedCode.Expression(ConstantCurveExpression(first));
    }

    public override GeneratedCode VisitFunctionScalarDeconvolutionRev(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarDeconvolutionRevContext context)
    {
        var first = context.numberProductExpression().Accept(this).SingleExpression();
        var second = context.functionUnaryExpression().Accept(this).SingleExpression();
        return GeneratedCode.Expression(CallMember(ConstantCurveExpression(first), "Deconvolution", second));
    }

    public override GeneratedCode VisitFunctionScalarScalarComposition(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarScalarCompositionContext context)
    {
        var first = context.numberProductExpression().Accept(this).SingleExpression();
        var second = context.numberUnaryExpression().Accept(this).SingleExpression();
        return GeneratedCode.Expression(
            CallMember(ConstantCurveExpression(first), "Composition", ConstantCurveExpression(second)));
    }

    private static ExpressionSyntax ApplyFunctionFunctionSum(ExpressionSyntax left, int operationType, ExpressionSyntax right) =>
        operationType switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PLUS => BinaryExpression(SyntaxKind.AddExpression, left, right),
            Unipi.MppgParser.Grammar.MppgParser.MINUS => BinaryExpression(SyntaxKind.SubtractExpression, left, right),
            Unipi.MppgParser.Grammar.MppgParser.WEDGE => CallMember(left, "Minimum", right),
            Unipi.MppgParser.Grammar.MppgParser.VEE => CallMember(left, "Maximum", right),
            _ => throw new InvalidOperationException($"Unexpected operation type: {operationType}")
        };

    public override GeneratedCode VisitAssertion(Unipi.MppgParser.Grammar.MppgParser.AssertionContext context) =>
        NancyCodeTreeBuilder.VisitAssertion(context, this, materialize: ComputeExpression, clearOperands: _clearOperands);

    public override GeneratedCode VisitStringExpression(Unipi.MppgParser.Grammar.MppgParser.StringExpressionContext context) =>
        NancyCodeTreeBuilder.VisitStringExpression(context, ComputeExpression);

    public override GeneratedCode VisitPlotCommand(Unipi.MppgParser.Grammar.MppgParser.PlotCommandContext context) =>
        NancyCodeTreeBuilder.VisitPlotCommand(context, this, materialize: ComputeExpression, _declaredVariables);

    public override GeneratedCode VisitPlotTikzCommand(Unipi.MppgParser.Grammar.MppgParser.PlotTikzCommandContext context) =>
        NancyCodeTreeBuilder.VisitPlotTikzCommand(context, this, materialize: ComputeExpression, _declaredVariables);

    private ExpressionSyntax ComputeExpression(ExpressionSyntax expression) =>
        _evaluationSettings is null
            ? CallMember(expression, "Compute")
            : CallMember(expression, "Compute", _evaluationSettings);

    private ExpressionSyntax ConstantCurveExpression(ExpressionSyntax value) =>
        Invoke(Member(IdentifierName("Expressions"), "FromCurve"), ConstantCurveCode(ComputeExpression(value)));

    private static GeneratedCode CurveExpression(string name, ExpressionSyntax curve) =>
        GeneratedCode.Expression(Invoke(
            Member(IdentifierName("Expressions"), "FromCurve"),
            Argument(curve),
            NamedArgument("name", LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(name)))));

    private static IEnumerable<string> GetPackageDirectives(bool usesImagePlots, bool usesTikzPlots)
    {
        yield return $"#:package Unipi.Nancy.Expressions@{PackageVersions.NancyExpressions}";
        if (usesImagePlots)
            yield return $"#:package Unipi.Nancy.Plots.ScottPlot@{PackageVersions.ScottPlot}";
        if (usesTikzPlots)
            yield return $"#:package Unipi.Nancy.Plots.Tikz@{PackageVersions.Tikz}";
    }

    private static IEnumerable<string> GetUsingNames(bool usesPlots, bool usesImagePlots, bool usesTikzPlots)
    {
        yield return "System.Globalization";
        if (usesPlots)
            yield return "System.IO";
        yield return "Unipi.Nancy.Expressions";
        yield return "Unipi.Nancy.MinPlusAlgebra";
        yield return "Unipi.Nancy.NetworkCalculus";
        yield return "Unipi.Nancy.Numerics";
        if (usesImagePlots)
            yield return "Unipi.Nancy.Plots.ScottPlot";
        if (usesTikzPlots)
            yield return "Unipi.Nancy.Plots.Tikz";
    }
}
