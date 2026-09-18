using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

public class CommentParsing
{
    private readonly ITestOutputHelper _testOutputHelper;

    public CommentParsing(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
    }

    /// <summary>
    /// Comment lines whose text is the line itself.
    /// </summary>
    public static List<string> CommentLines =
    [
        "// This is a comment",
        "// comment",
        "// comment # recomment",
        "# This is a comment",
        "# comment",
        "## This is a comment",
        "### This is a comment",
        "% This is a comment",
        "% comment",
        "// a: b",
        "# a: b",
        "% a: b",
        "> This is a comment",
        "> comment",
        "> a b c",
        ">",
        "> Eq (7): note the colon",
        "> a:b",
        "> a : b",
        "> a:",
        "> a @ b ; c ? d",
        "> at line start @ ; ? : % $ & [ ]",
        "> v := 3",
        "> f > g and 1 > 2 inside a comment",
        "# This ' is a : comment with ! weird < chars > inside '",
        "// This ' is a : comment with ! weird < chars > inside '",
        "# This ' is a : comment with ! weird < chars > inside ’",
        "// This ' is a : comment with ! weird < chars > inside ’",
    ];

    /// <summary>
    /// Comment lines whose text is not the line itself, the blanks before the marker not being part of it.
    /// </summary>
    public static List<(string commentLine, string expectedText)> IndentedCommentLines =
    [
        ("   // indented", "// indented"),
        ("   # indented", "# indented"),
        ("\t% indented", "% indented"),
        ("   > indented", "> indented"),
    ];

    public static IEnumerable<object[]> CommentLineTestCases =>
        CommentLines.ToXUnitTestCases();

    public static IEnumerable<object[]> IndentedCommentLineTestCases =>
        IndentedCommentLines.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(CommentLineTestCases))]
    public void ACommentLineReadsBackAsItself(string commentLine)
    {
        var statement = Statement.FromLine(commentLine);
        Assert.IsAssignableFrom<Comment>(statement);
        var comment = (Comment)statement;
        Assert.Equal(commentLine, comment.Text);
    }

    [Theory]
    [MemberData(nameof(IndentedCommentLineTestCases))]
    public void IndentationBeforeACommentIsNotPartOfItsText(string commentLine, string expectedText)
    {
        var statement = Statement.FromLine(commentLine);
        Assert.IsAssignableFrom<Comment>(statement);
        var comment = (Comment)statement;
        Assert.Equal(expectedText, comment.Text);
    }
}
