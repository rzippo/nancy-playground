using Antlr4.Runtime;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Playground.MppgParser.Visitors;
using Grammar = Unipi.MppgParser.Grammar;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

public class FunctionSamplingTests
{
    /// <summary>Pairs each sampling spelling with its value at the jump and the corresponding curve method.</summary>
    public static (string Sample, int Expected, string Method)[] Samples =>
    [
        ("f(5)", 4, "ValueAt"),
        ("f(5-)", 2, "LeftLimitAt"),
        ("f(5~-)", 2, "LeftLimitAt"),
        ("f(5+)", 9, "RightLimitAt"),
        ("f(5~+)", 9, "RightLimitAt")
    ];

    /// <summary>Supplies sample expressions and their expected values.</summary>
    public static IEnumerable<object[]> EvaluationCases => Samples.Select(s => (s.Sample, s.Expected)).ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(EvaluationCases))]
    public void SampleAtJumpSelectsPointOrOneSidedLimit(string sample, int expected)
    {
        var curve = new Curve(new Sequence([
            new Point(0, 2),
            Segment.Constant(0, 5, 2),
            new Point(5, 4),
            Segment.Constant(5, 6, 9)
        ]), 5, 1, 0);
        var state = new State([("f", Expressions.Expressions.FromCurve(curve, "f"))], []);

        var expression = Assert.IsAssignableFrom<RationalExpression>(ExpressionParsing.Parse(sample, state));

        Assert.Equal(new Rational(expected), expression.Compute());

        var typed = MppgParsing.Create(sample, ErrorRecovery.FirstError, state: state, typedNames: true);
        var entry = typed.ParseOrThrow(parser => parser.expressionEntry());
        Assert.Equal(Grammar.MppgParser.FUNCTION_VARIABLE, entry.Start.Type);
        var value = Assert.IsAssignableFrom<RationalExpression>(entry.expression().Accept(new ExpressionVisitor(state)));
        Assert.Equal(new Rational(expected), value.Compute());

        var lexer = new Grammar.MppgLexer(CharStreams.fromString(sample));
        var stock = new Grammar.MppgParser(new CommonTokenStream(lexer));
        stock.SeedVariableTypes(state);
        var tree = stock.expressionEntry();
        Assert.Equal(0, stock.NumberOfSyntaxErrors);
        var ordinary = Assert.IsAssignableFrom<RationalExpression>(tree.expression().Accept(new ExpressionVisitor(state)));
        Assert.Equal(new Rational(expected), ordinary.Compute());
    }

    public static IEnumerable<object[]> ConversionCases()
    {
        foreach (var (sample, _, method) in Samples)
        foreach (var useExpressions in new[] { false, true })
        foreach (var useCodeTrees in new[] { false, true })
            yield return [sample, method, useExpressions, useCodeTrees];
    }

    [Theory]
    [MemberData(nameof(ConversionCases))]
    public void ConversionEmitsTheRequestedSampleMethod(
        string sample, string method, bool useExpressions, bool useCodeTrees)
    {
        var code = Program.ToNancyCode($"f := step(5, 10)\ny := {sample}", useExpressions, useCodeTrees);
        var assignment = Assert.Single(code, line => line.Contains(" y = "));

        Assert.Contains($"f.{method}(", assignment);
    }
}
