using Unipi.Nancy.Playground.MppgParser.Exceptions;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

public class SyntaxErrorInfoTests
{
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ErrorAtLineStartCarriesTheLineBeforeIt(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("f := bucket(2, 5)\n)", null, diagnostics: diagnostics);

        var error = Assert.Single(program.Errors);
        Assert.Equal("f := bucket(2, 5)", error.PreviousLine);
        Assert.Equal(")", error.SourceLine);
        Assert.Equal(0, error.Column);
        Assert.Equal(")", error.OffendingText);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ErrorMidLineCarriesTheOffendingLine(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("f := bucket(2, 5)\ng := f + missing", null, diagnostics: diagnostics);

        var error = Assert.Single(program.Errors);
        Assert.Equal("f := bucket(2, 5)", error.PreviousLine);
        Assert.Equal("g := f + missing", error.SourceLine);
        Assert.Equal(9, error.Column);
        Assert.Equal("missing", error.OffendingText);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void StatementErrorCarriesItsLine(DiagnosticParse diagnostics)
    {
        var exception = Assert.Throws<SyntaxErrorException>(() => Statement.FromLine("f := bucket(2, 5))", null, SyntaxVersion.Latest, diagnostics: diagnostics));

        var error = exception.Error;
        Assert.NotNull(error);
        Assert.Equal("f := bucket(2, 5))", error.SourceLine);
        Assert.Equal(")", error.OffendingText);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ConversionErrorCarriesItsLine(DiagnosticParse diagnostics)
    {
        var exception = Assert.Throws<SyntaxErrorException>(
            () => Program.ToNancyCode("f := bucket(2, 5)\ng := f + missing", diagnostics: diagnostics));

        var error = exception.Error;
        Assert.NotNull(error);
        Assert.Equal(2, error.Line);
        Assert.Equal(9, error.Column);
        Assert.Equal("g := f + missing", error.SourceLine);
        Assert.Equal("missing", error.OffendingText);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ConversionReportsTheEarliestFailure(DiagnosticParse diagnostics)
    {
        const string text = "f := bucket(2, 5\ng := ]";

        var exception = Assert.Throws<SyntaxErrorException>(() => Program.ToNancyCode(text, diagnostics: diagnostics));

        Assert.Equal(1, exception.Error?.Line);
        // the same text, parsed to be run, collects the errors of both lines
        Assert.Equal([1, 2], Program.FromText(text, null, diagnostics: diagnostics).Errors.Select(e => e.Line).Distinct());
    }
}
