using Unipi.Nancy.Playground.MppgParser.Exceptions;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks source excerpts and code-point columns across parser entry points.</summary>
public class DiagnosticSourceCoordinatesTests
{
    /// <summary>Checks the quoted source after a supplementary character on an earlier line.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ParserQuotesTheOffendingName(DiagnosticParse diagnostics)
    {
        var error = Program.FromText("// 😀\ng := f + 1", null, diagnostics: diagnostics).Errors[0];
        Assert.Equal("no viable alternative at input 'f'", Assert.IsType<ParserError>(error.Source).ReadableMessage);
    }

    /// <summary>Pairs empty lines with their offsets and preceding lines.</summary>
    public static IEnumerable<object[]> EmptyLinePositions()
    {
        yield return ["\n", 0, null!];
        yield return ["\n\n", 1, ""];
        yield return ["x\n\nz", 2, "x"];
        yield return ["\r\nx", 0, null!];
    }

    /// <summary>Distinguishes an empty preceding line from an absent one.</summary>
    [Theory]
    [MemberData(nameof(EmptyLinePositions))]
    public void EmptyLineExcerptsPreserveThePreviousLine(string text, int index, string? previous)
    {
        var lines = SourceLineExtractor.ExtractLines(text, index);
        Assert.NotNull(lines);
        Assert.Equal("", lines.Value.Line);
        Assert.Equal(previous, lines.Value.Previous);
    }

    /// <summary>Supplies undeclared names after blank lines and Unicode comments.</summary>
    public static IEnumerable<object[]> ParserInputs()
    {
        yield return ["\nx := missing\n", 2, "x := missing", ""];
        yield return ["\n\nx := missing\n", 3, "x := missing", ""];
        var comment = "// " + string.Concat(Enumerable.Repeat("😀", 30));
        yield return [comment + "\nx := missing\n", 2, "x := missing", comment];
        yield return [comment + "\n\nx := missing\n", 3, "x := missing", ""];
    }

    /// <summary>Checks the location and surrounding lines of an undeclared name.</summary>
    [Theory]
    [MemberData(nameof(ParserInputsForEachParse))]
    public void ProgramErrorsPreserveTheirSourceLines(string text, int line, string source, string previous, DiagnosticParse diagnostics)
    {
        var error = Assert.Single(Program.FromText(text, null, diagnostics: diagnostics).Errors);
        Assert.Equal(line, error.Line);
        Assert.Equal(5, error.Column);
        Assert.Equal(source, error.SourceLine);
        Assert.Equal(previous, error.PreviousLine);
        Assert.Equal("missing", error.OffendingText);
    }

    /// <summary>Checks the source lines carried by a conversion exception.</summary>
    [Theory]
    [MemberData(nameof(ParserInputsForEachParse))]
    public void ConversionErrorsPreserveTheirSourceLines(string text, int line, string source, string previous, DiagnosticParse diagnostics)
    {
        var exception = Assert.Throws<SyntaxErrorException>(() => Program.ToNancyCode(text, diagnostics: diagnostics));
        var error = Assert.IsType<SyntaxErrorInfo>(exception.Error);
        Assert.Equal(line, error.Line);
        Assert.Equal(source, error.SourceLine);
        Assert.Equal(previous, error.PreviousLine);
        Assert.Equal("missing", error.OffendingText);
    }

    /// <summary>Pairs lexer failures with their code-point columns and complete characters.</summary>
    public static IEnumerable<object[]> LexerInputs()
    {
        yield return ["\n@", 2, 0, "@", "", "@"];
        yield return ["\n😀", 2, 0, "😀", "", "😀"];
        yield return ["print(\"😀😀\") @", 1, 12, "print(\"😀😀\") @", null!, "@"];
    }

    /// <summary>Checks the character and source lines reported by the lexer.</summary>
    [Theory]
    [MemberData(nameof(LexerInputsForEachParse))]
    public void LexerErrorsPreserveCompleteCharacters(string text, int line, int column, string source, string? previous, string character, DiagnosticParse diagnostics)
    {
        var error = Assert.Single(Program.FromText(text, null, diagnostics: diagnostics).Errors, e => e.Type == SyntaxErrorInfo.ErrorType.Lexer);
        Assert.Equal(line, error.Line);
        Assert.Equal(column, error.Column);
        Assert.Equal(source, error.SourceLine);
        Assert.Equal(previous, error.PreviousLine);
        Assert.Equal(character, error.OffendingText);
    }

    /// <summary>Checks the code-point column after two supplementary characters in a statement.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void StatementErrorsAfterSupplementaryCharactersKeepTheOffendingCharacter(DiagnosticParse diagnostics)
    {
        var exception = Assert.Throws<SyntaxErrorException>(() => Statement.FromLine("print(\"😀😀\") @", null, SyntaxVersion.Latest, diagnostics: diagnostics));
        Assert.Equal("@", exception.Error?.OffendingText);
        Assert.Equal(12, exception.Error?.Column);
    }

    /// <summary>Checks the source lines of an unusable directive after a Unicode comment.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void UnusableDirectiveAfterSupplementaryCharactersKeepsItsLine(DiagnosticParse diagnostics)
    {
        var comment = "#!note " + string.Concat(Enumerable.Repeat("😀", 30));
        var error = Assert.Single(Program.FromText(comment + "\n#!syntax version 99.0\nx := 1", null, diagnostics: diagnostics).Errors,
            e => e.Type == SyntaxErrorInfo.ErrorType.Directive);
        Assert.Equal("#!syntax version 99.0", error.SourceLine);
        Assert.Equal(comment, error.PreviousLine);
        Assert.Equal(2, error.Line);
    }

    /// <summary>Cases from <see cref="ParserInputs"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> ParserInputsForEachParse => DiagnosticParses.Cross(ParserInputs());
    /// <summary>Cases from <see cref="LexerInputs"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> LexerInputsForEachParse => DiagnosticParses.Cross(LexerInputs());

    /// <summary>Checks that a supplementary character inside a name is treated as one character.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ANameCanContainAnInvalidSupplementaryCharacter(DiagnosticParse diagnostics)
    {
        var error = Program.FromText("a😀b := 1", null, diagnostics: diagnostics).Errors[0];
        Assert.Equal("'😀' is not a valid name", error.Message);
    }
}
