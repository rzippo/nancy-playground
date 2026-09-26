using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Every Unicode mandatory break is read as a newline, whatever the source wrote.
/// </summary>
public class LineTerminators
{
    /// <summary>
    /// The mandatory breaks of Unicode, which UAX #14 ends a line at: LF, CR, CRLF, VT, FF, NEL, LS and PS.
    /// </summary>
    public static List<(string name, string terminator)> MandatoryBreaks =
    [
        ("LF", "\n"),
        ("CR", "\r"),
        ("CRLF", "\r\n"),
        ("VT", "\v"),
        ("FF", "\f"),
        ("NEL", "\u0085"),
        ("LS", "\u2028"),
        ("PS", "\u2029"),
    ];

    public static IEnumerable<object[]> MandatoryBreakTestCases =>
        MandatoryBreaks.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(MandatoryBreakTestCases))]
    public void EveryMandatoryBreakCountsAsALine(string name, string terminator)
    {
        var program = Program.FromText($"a := 1{terminator}b := 2{terminator}c := a + b");

        Assert.True(
            program.Errors.Count == 0,
            $"{name} should be a line break, but the parse reported: "
            + string.Join("; ", program.Errors.Select(error => error.ToString(verbose: true))));
        Assert.Equal([1, 2, 3], program.Statements.Select(statement => statement.Line));
    }

    [Theory]
    [MemberData(nameof(MandatoryBreakTestCases))]
    public void ACommentEndsAtEveryMandatoryBreak(string name, string terminator)
    {
        var program = Program.FromText($"# comment{terminator}x := 1");

        Assert.True(
            program.Errors.Count == 0,
            $"{name} should end the comment, but the parse reported: "
            + string.Join("; ", program.Errors.Select(error => error.ToString(verbose: true))));
        var comment = Assert.Single(program.Statements.OfType<Comment>());
        Assert.Equal("# comment", comment.Text);
    }

    [Theory]
    [MemberData(nameof(MandatoryBreakTestCases))]
    public void AGreaterThanCommentOpensAfterEveryMandatoryBreak(string name, string terminator)
    {
        var program = Program.FromText($"x := 1{terminator}> comment{terminator}x");

        Assert.True(
            program.Errors.Count == 0,
            $"{name} should open a line, but the parse reported: "
            + string.Join("; ", program.Errors.Select(error => error.ToString(verbose: true))));
        Assert.Single(program.Statements.OfType<Comment>());
    }

    [Theory]
    [MemberData(nameof(MandatoryBreakTestCases))]
    public void TheProgramTextIsNormalizedToLf(string name, string terminator)
    {
        // the cases name the break for the tests that report it; this one reads the terminator alone
        _ = name;
        var program = Program.FromText($"a := 1{terminator}b := 2");

        Assert.Equal("a := 1\nb := 2", program.Text);
    }
}
