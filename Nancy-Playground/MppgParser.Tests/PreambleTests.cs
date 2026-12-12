using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks the boundary between the preamble and statement lines.</summary>
public class PreambleTests
{
    /// <summary>Opening directives and the effective syntax version.</summary>
    public static IEnumerable<object?[]> OpeningDirectives => DiagnosticParses.Cross(new TheoryData<string, SyntaxVersion>
    {
        { "#!syntax version 1.0\n#!syntax version 1.1\nx := 1", SyntaxVersion.V1_0 },
        { "#!syntax version 1.0\n#!abc\n#!syntax version 1.1\nx := 1", SyntaxVersion.V1_0 },
        { "#!abc\n#!syntax version 1.0\nx := 1", SyntaxVersion.Latest },
        { "\n#!syntax version 1.0\nx := 1", SyntaxVersion.Latest },
        { "// opening comment\n#!syntax version 1.0\nx := 1", SyntaxVersion.Latest }
    });

    /// <summary>Checks which declaration applies and which issues a warning.</summary>
    [Theory]
    [MemberData(nameof(OpeningDirectives))]
    public void OnlyTheOpeningSyntaxDirectiveTakesEffect(string text, SyntaxVersion expected, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(text, null, diagnostics: diagnostics);
        Assert.Empty(program.Errors);
        Assert.Equal(expected, program.SyntaxVersion);
        var later = Assert.Single(program.Statements.OfType<VersionDirectiveStatement>());
        Assert.True(later.IsDuplicate);
        Assert.Contains("is not applied", later.Execute(new State()));
        Assert.Equal("x", Assert.Single(program.Statements.OfType<Assignment>()).VariableName);
    }

    /// <summary>Unusable versions without a final newline.</summary>
    public static IEnumerable<object?[]> UnusableDirectives => DiagnosticParses.Cross(new TheoryData<string>
    {
        "#!syntax version 9.9",
        "#!syntax version 1.x",
        "#!abc\n#!syntax version 1.x"
    });

    /// <summary>Checks that the empty line at EOF carries the directive error once.</summary>
    [Theory]
    [MemberData(nameof(UnusableDirectives))]
    public void AnUnusableDirectiveAtEndOfFileReportsItsLineOnce(string text, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(text, null, diagnostics: diagnostics);
        var error = Assert.Single(program.Errors);
        var statement = Assert.Single(program.Statements.OfType<SyntaxErrorStatement>());
        Assert.Equal(error.Line, statement.Line);
        Assert.Same(error, statement.SyntaxError);
        Assert.Equal(text.Split('\n')[^1], statement.Text);
    }

    /// <summary>Separators and the expected comment count.</summary>
    public static IEnumerable<object?[]> Separators => DiagnosticParses.Cross(new TheoryData<string, int>
    {
        { "#!syntax version 1.0\n// between\n#!abc\nx := 1\n// after", 2 },
        { "// before\n#!syntax version 1.0\n// between\n#!abc\nx := 1\n// after", 3 },
        { "#!syntax version 1.0\n \n#!abc\nx := 1\n \n", 0 },
        { "\n#!syntax version 1.0\n \n#!abc\nx := 1\n", 0 }
    });

    /// <summary>Checks that a separated directive becomes a statement.</summary>
    [Theory]
    [MemberData(nameof(Separators))]
    public void CommentsAndBlankLinesLeaveLaterDirectivesAsStatements(string text, int comments, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(text, null, diagnostics: diagnostics);
        Assert.Empty(program.Errors);
        Assert.Equal(comments, program.Statements.OfType<Comment>().Count());
        Assert.Equal("#!abc", Assert.Single(program.Statements.OfType<DirectiveStatement>()).Text);
        Assert.Equal("x", Assert.Single(program.Statements.OfType<Assignment>()).VariableName);
    }

    /// <summary>Pairs scripts with their preambles and remaining line counts.</summary>
    public static TheoryData<string, string, int> Boundaries => new()
    {
        { "#!abc", "#!abc", 1 },
        { "#!abc\n", "#!abc\n", 1 },
        { "#!abc\n#!def\nx := 1", "#!abc\n#!def\n", 1 },
        { "#!abc\n\n#!def\nx := 1", "#!abc\n\n#!def\n", 1 },
        { "#!abc\n \n#!def\nx := 1", "#!abc\n", 3 },
        { "#!abc\n \nx := 1", "#!abc\n", 2 },
        { "#!abc\n// comment\nx := 1\n", "#!abc\n", 3 },
    };

    /// <summary>Checks the preamble text and the number of following statement lines.</summary>
    [Theory]
    [MemberData(nameof(Boundaries))]
    public void LeadingDirectivesKeepTheirPreambleAndFollowingLines(string text, string preamble, int lines)
    {
        var parse = MppgParsing.Create(text, ErrorRecovery.CollectAll);
        var tree = parse.Parser.program();
        Assert.Equal(preamble, tree.preamble().GetText());
        Assert.Equal(lines, tree.statementLine().Length);
    }

    /// <summary>Pairs unusable versions before assignments with the line that declares them.</summary>
    public static IEnumerable<object?[]> InvalidVersions => DiagnosticParses.Cross(new TheoryData<string, int>
    {
        { "#!syntax version 1.x\nx := 1", 1 },
        { "#!abc\n#!syntax version 9.9\nx := 1", 2 }
    });

    /// <summary>Checks that the directive keeps its diagnostic and the next assignment survives.</summary>
    [Theory]
    [MemberData(nameof(InvalidVersions))]
    public void UnusableVersionPrecedesAssignment(string text, int line, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(text, null, diagnostics: diagnostics);
        var error = Assert.Single(program.Errors);
        Assert.Equal(SyntaxErrorInfo.ErrorType.Directive, error.Type);
        Assert.Equal(line, error.Line);
        Assert.Collection(program.Statements, first =>
        {
            var statement = Assert.IsType<SyntaxErrorStatement>(first);
            Assert.Same(error, statement.SyntaxError);
            Assert.Equal(line, statement.Line);
            Assert.Equal(text.Split('\n')[line - 1], statement.Text);
        }, second => Assert.Equal("x", Assert.IsType<Assignment>(second).VariableName));
    }
}
