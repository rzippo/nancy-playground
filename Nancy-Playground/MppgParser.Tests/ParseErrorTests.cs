namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The facts an error carries, which are what the matchers read.
/// </summary>
/// <remarks>
/// Held apart from what is written about them: a fact read wrongly makes every matcher above it wrong.
/// </remarks>
public class ParseErrorTests
{
    private static ParseError FirstError(string programText, DiagnosticParse diagnostics)
        => Assert.IsAssignableFrom<ParseError>(Program.FromText(programText, null, diagnostics: diagnostics).Errors[0].Source);

    /// <summary>Inputs for <see cref="TheRecoveryOfTheParserIsRecorded"/>.</summary>
    public static TheoryData<string, string> RecoveryCases => new()
    {
        { "f := bucket(2, 5", nameof(ParserRecovery.MissingToken) },
        { "f := bucket(2 5)", nameof(ParserRecovery.MissingToken) },
        { "f := bucket(2, 5))", nameof(ParserRecovery.UnwantedToken) },
    };

    /// <summary>Cases from <see cref="RecoveryCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> RecoveryCasesForEachParse => DiagnosticParses.Cross(RecoveryCases);

    /// <summary>
    /// A token the parser invents and one it drops are reported the same way, with no exception, so the recovery it recorded is the only thing that tells them apart.
    /// </summary>
    [Theory]
    [MemberData(nameof(RecoveryCasesForEachParse))]
    public void TheRecoveryOfTheParserIsRecorded(string programText, string expected, DiagnosticParse diagnostics)
    {
        var error = Assert.IsType<ParserError>(FirstError(programText, diagnostics));

        Assert.Equal(expected, error.Recovery.ToString());
    }

    /// <summary>
    /// An error the parser raises is not a recovery, so it carries the exception instead.
    /// </summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void AnErrorThatIsRaisedRecordsNoRecovery(DiagnosticParse diagnostics)
    {
        var error = Assert.IsType<ParserError>(FirstError("g := f + 1", diagnostics));

        Assert.Equal(ParserRecovery.None, error.Recovery);
        Assert.NotNull(error.Exception);
    }

    /// <summary>Inputs for <see cref="EachErrorIsOfTheKindThatReportedIt"/>.</summary>
    public static TheoryData<string, Type> ReportKindsCases => new()
    {
        { "x := 1 @ 2", typeof(LexerError) },
        { "g := f + 1", typeof(ParserError) },
        { "#!syntax version 9.9", typeof(UnusableVersionDirectiveError) },
    };

    /// <summary>Cases from <see cref="ReportKindsCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> ReportKindsCasesForEachParse => DiagnosticParses.Cross(ReportKindsCases);

    /// <summary>
    /// The kinds are told apart by their type rather than by a field saying which one they are.
    /// </summary>
    [Theory]
    [MemberData(nameof(ReportKindsCasesForEachParse))]
    public void EachErrorIsOfTheKindThatReportedIt(string programText, Type kind, DiagnosticParse diagnostics)
    {
        Assert.IsType(kind, FirstError(programText, diagnostics));
    }
}
