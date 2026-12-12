using Unipi.Nancy.Playground.MppgParser.Exceptions;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The parses of one line, and of one expression, are anchored at the end of the input by their own
/// entry rules, so that what is left over is reported rather than dropped.
/// The rules they wrap cannot carry that anchor, being nested inside a program.
/// </summary>
public class EntryRuleAnchoring
{
    /// <summary>Inputs for <see cref="ExpressionRejectsWhatFollowsIt"/>.</summary>
    public static TheoryData<string> ExpressionSuffixesCases => new()
    {
        "1 + 2 junk",
        "1 + 2 )",
        "1 + 2 3",
    };

    /// <summary>Cases from <see cref="ExpressionSuffixesCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> ExpressionSuffixesCasesForEachParse => DiagnosticParses.Cross(ExpressionSuffixesCases);

    [Theory]
    [MemberData(nameof(ExpressionSuffixesCasesForEachParse))]
    public void ExpressionRejectsWhatFollowsIt(string expression, DiagnosticParse diagnostics)
    {
        Assert.Throws<SyntaxErrorException>(() => ExpressionParsing.Parse(expression, null, diagnostics: diagnostics));
    }

    [Theory]
    [InlineData("1 + 2")]
    [InlineData("bucket(2, 5)")]
    public void ExpressionTakesWhatIsWholeOnItsOwn(string expression)
    {
        Assert.NotNull(ExpressionParsing.Parse(expression, null));
    }

    /// <summary>Inputs for <see cref="StatementRejectsWhatFollowsIt"/>.</summary>
    public static TheoryData<string> StatementSuffixesCases => new()
    {
        "x := 1 2",
        "x := 1 )",
    };

    /// <summary>Cases from <see cref="StatementSuffixesCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> StatementSuffixesCasesForEachParse => DiagnosticParses.Cross(StatementSuffixesCases);

    [Theory]
    [MemberData(nameof(StatementSuffixesCasesForEachParse))]
    public void StatementRejectsWhatFollowsIt(string line, DiagnosticParse diagnostics)
    {
        Assert.Throws<SyntaxErrorException>(() => Statement.FromLine(line, null, SyntaxVersion.Latest, diagnostics: diagnostics));
    }

    /// <summary>
    /// An inline comment is part of the line, so it is not what is left over.
    /// </summary>
    [Theory]
    [InlineData("x := 1 // a comment")]
    [InlineData("x := 1 % a comment")]
    [InlineData("x := 1")]
    public void StatementTakesTheWholeLine(string line)
    {
        Assert.NotNull(Statement.FromLine(line));
    }
}
