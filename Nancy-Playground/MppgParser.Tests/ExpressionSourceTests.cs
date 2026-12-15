using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Compares reparsed expressions with the original trees and source positions.</summary>
public class ExpressionSourceTests
{
    /// <summary>Supplies local expression trees and absolute positions.</summary>
    public static TheoryData<string> ReplayInputs => new()
    {
        "// header\nx := 3\ny := x * 2 + 1\n",
        "// 😀 header\nx := 3\ny := x * 2 + 1\n",
        "// 😀 header\u2028\tx := 3\u2029\ty := x * 2 + 1\n",
        "#!syntax version 1.2\nfloor := 3\ny := floor + 1\n",
        "x := 3\nx := bucket(x, 2)\n",
        "f := bucket(1, 2)\ny := f(3) + f(4-)\n",
    };

    /// <summary>Checks local expression trees and absolute positions.</summary>
    [Theory]
    [MemberData(nameof(ReplayInputs))]
    public void LocalReparsePreservesTreeShapeAndAbsoluteCoordinates(string source)
    {
        var parse = MppgParsing.Create(source, ErrorRecovery.CollectAll);
        var original = Program.FromTree(parse.Parser.program(), parse.Errors, parse.DeclaredSyntaxVersion);
        Assert.Empty(parse.Errors);
        var saved = Program.FromText(source, null, false, DiagnosticParse.TypedParse, ExpressionStorage.Spans);
        Assert.Empty(saved.Errors);
        var expected = original.Statements.OfType<Assignment>().Last().Expression.ExpressionContext!;
        var actual = saved.Statements.OfType<Assignment>().Last().Expression.ExpressionContext!;
        Assert.Equal(TreeFacts.Fingerprint(expected), TreeFacts.Fingerprint(actual));
        Assert.Null(actual.Parent);
        DetachedExpressionTreeTests.AssertDetachedTokens(actual);
    }

    /// <summary>Checks that each representation uses the original scalar type of x and its current value before reassigning it as a curve.</summary>
    [Theory]
    [MemberData(nameof(SourceSpanProgramTests.Modes), MemberType = typeof(SourceSpanProgramTests))]
    public void AssignmentKeepsOriginalNameTypesAndUsesCurrentValues(ExpressionStorage storage)
    {
        var program = Program.FromText("x := 3\nx := bucket(x, 2)\n", null, false, DiagnosticParse.TypedParse, storage);
        Assert.Empty(program.Errors);
        var assignment = program.Statements.OfType<Assignment>().Last();
        var state = new State();
        Statement.FromLine("x := 10").ExecuteToFormattable(state);
        assignment.ExecuteToFormattable(state);
        Assert.Equal(12, state.GetFunctionVariable("x").Compute().ValueAt(1));
    }

    /// <summary>Checks each access before and after evaluating the assignment.</summary>
    [Fact]
    public void ExpressionReparsesEachTime()
    {
        var program = Program.FromText("x := 1 + 2", null, false, DiagnosticParse.TypedParse, ExpressionStorage.Spans);
        var assignment = Assert.IsType<Assignment>(Assert.Single(program.Statements));
        var expression = assignment.Expression;
        var first = expression.ExpressionContext;
        var second = expression.ExpressionContext;
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        var state = new State();
        assignment.ExecuteToFormattable(state);
        Assert.Equal(3, state.GetNumberVariable("x").Compute());
        var third = expression.ExpressionContext;
        Assert.NotNull(third);
        Assert.NotSame(first, third);
        Assert.NotSame(second, third);
    }
}
