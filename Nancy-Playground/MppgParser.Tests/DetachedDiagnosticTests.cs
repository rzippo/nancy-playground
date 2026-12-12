namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks that diagnostics retain the reported facts without retaining token sources.</summary>
public class DetachedDiagnosticTests
{
    /// <summary>Supplies undeclared names and missing or extra delimiters.</summary>
    public static TheoryData<string> InvalidLines => new()
    {
        "bad := missing + 1", "f := bucket(2, 5", "f := bucket(2, 5))"
    };

    /// <summary>Checks all token slots retained by a parser diagnostic.</summary>
    [Theory]
    [MemberData(nameof(InvalidLines))]
    public void ParserDiagnosticDetachesItsTokens(string invalidLine)
    {
        var parse = MppgParsing.Create(invalidLine, ErrorRecovery.CollectAll);
        parse.Parser.program();
        var error = parse.Errors[0];
        Assert.NotEmpty(error.Message);
        var source = Assert.IsType<ParserError>(error.Source);
        Assert.NotNull(source.Tokens.Offending);
        foreach (var token in new[] { source.Tokens.Offending, source.Tokens.Previous,
            source.Tokens.Next, source.Rule.StartToken }.Concat(source.LineTokens ?? []))
        {
            if (token is null) continue;
            Assert.Null(token.InputStream);
            Assert.Null(token.TokenSource);
        }
    }

    /// <summary>Checks that an unrecognized character is reported by the lexer.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void UnknownCharacterProducesALexerError(DiagnosticParse diagnostics)
    {
        Assert.IsType<LexerError>(Program.FromText("x := 1 @ 2", null, diagnostics: diagnostics).Errors[0].Source);
    }

    /// <summary>Checks that reports share a snapshot until a declaration changes the type of a name.</summary>
    [Fact]
    public void DiagnosticsShareTheDeclarationsInEffectAtTheError()
    {
        var parse = MppgParsing.Create("x := 1\nmissing + 1\nmissing + 1\nx := bucket(1, 2)\nmissing + 1", ErrorRecovery.CollectAll);
        parse.Parser.program();

        var reports = parse.Errors.Select(error => Assert.IsType<ParserError>(error.Source)).ToArray();
        Assert.Equal(3, reports.Length);
        Assert.Same(reports[0].DeclaredVariables, reports[1].DeclaredVariables);
        Assert.Equal(Unipi.MppgParser.Grammar.MppgParser.VariableType.Number, reports[0].DeclaredVariables["x"]);
        Assert.Equal(Unipi.MppgParser.Grammar.MppgParser.VariableType.Function, reports[2].DeclaredVariables["x"]);
    }

    /// <summary>Checks the declaration table at the point of failure.</summary>
    [Fact]
    public void DiagnosticExcludesLaterDeclarations()
    {
        var parse = MppgParsing.Create("x := 1\nbad := missing + 1\ny := 2", ErrorRecovery.CollectAll);
        parse.Parser.program();
        Assert.Contains("y", parse.Parser.VariableTypes.Keys);
        var facts = Assert.IsType<ParserError>(parse.Errors[0].Source);
        Assert.True(facts.IsDeclared("x"));
        Assert.False(facts.IsDeclared("y"));
    }

    /// <summary>Checks the original lines and column.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void DiagnosticKeepsRawExcerptsAndColumn(DiagnosticParse diagnostics)
    {
        var error = Assert.Single(Program.FromText("  x := 1\n\tbad := missing + 1", null, diagnostics: diagnostics).Errors);
        Assert.Equal("\tbad := missing + 1", error.SourceLine);
        Assert.Equal("  x := 1", error.PreviousLine);
        Assert.Equal(8, error.Column);
        Assert.Equal("missing", error.OffendingText);
    }

    /// <summary>Checks that syntax exceptions carry diagnostic facts without the original exception.</summary>
    [Fact]
    public void SyntaxExceptionKeepsOnlyErrorFacts()
    {
        var parse = MppgParsing.Create("bad := missing + 1", ErrorRecovery.FirstError);
        var exception = Assert.Throws<Exceptions.SyntaxErrorException>(
            () => parse.ParseOrThrow(parser => parser.statementEntry()));
        Assert.Null(exception.InnerException);
        Assert.NotNull(exception.Error);
        Assert.Contains("missing", exception.Message);
        Assert.NotNull(Assert.IsType<ParserError>(exception.Error.Source).Exception);
    }
}
