using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

public class ParseRecovery
{
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void RecoveredMalformedStatementIsRepresentedAsSyntaxErrorStatement(DiagnosticParse diagnostics)
    {
        const string programText = """
        a := 1
        1 = 2
        b := 2
        printExpression(b)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
        Assert.Contains(program.Statements, s => s is Assignment { VariableName: "b" });
        Assert.Contains(program.Statements, s => s is PrintExpressionCommand { VariableName: "b" });
    }

    /// <summary>Malformed statements paired with each diagnostic parse.</summary>
    public static IEnumerable<object?[]> MalformedLines => DiagnosticParses.Cross(new TheoryData<string>
    {
        "y := hShift(- - - , 1) )",
        "f := bucket(2 5) )",
        "f := bucket(2, 5 7) )",
        "f := bucket(2,",
        "f := bucket(",
        "x := 2 3 4",
        "x := 2 3"
    });

    /// <summary>Checks that each malformed line produces one error and leaves the next assignment intact.</summary>
    [Theory]
    [MemberData(nameof(MalformedLines))]
    public void TheFirstParserErrorEndsOnlyItsOwnLine(string line, DiagnosticParse diagnostics)
    {
        var program = Program.FromText($"{line}\nb := 2\nc := 1 +\nd := 3", null, diagnostics: diagnostics);

        Assert.Equal([1, 3], program.Errors.Select(e => e.Line));
        Assert.Collection(program.Statements,
            s => Assert.IsType<SyntaxErrorStatement>(s),
            s => Assert.Equal("b", Assert.IsType<Assignment>(s).VariableName),
            s => Assert.IsType<SyntaxErrorStatement>(s),
            s => Assert.Equal("d", Assert.IsType<Assignment>(s).VariableName));
    }

    /// <summary>Checks that a lone exclamation mark leaves the following assignment on its own line.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void AnIncompleteTokenLeavesTheLineBreakForParserRecovery(DiagnosticParse diagnostics)
    {
        var program = Program.FromText(") !\nnext := 3", null, diagnostics: diagnostics);

        Assert.Contains(program.Errors, e => e.Line == 1 && e.Type == SyntaxErrorInfo.ErrorType.Lexer);
        Assert.Contains(program.Errors, e => e.Line == 1 && e.Type == SyntaxErrorInfo.ErrorType.Parser);
        Assert.Contains(program.Statements, s => s is Assignment { VariableName: "next", Line: 2 });
    }
}
