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

    /// <summary>
    /// Characters a comment may hold that the comment rules do not list, each fed to every comment kind.
    /// </summary>
    /// <remarks>
    /// A no-break space (Zs), a combining accent (Mn), a zero-width space and a soft hyphen (both Cf).
    /// </remarks>
    public static readonly string[] CharactersOutsideTheCommentClass =
    [
        "\u00A0", // no-break space
        "\u0301", // combining acute accent
        "\u200B", // zero-width space
        "\u00AD", // soft hyphen
    ];

    public static readonly string[] CommentMarkers = ["#", "//", "%", ">"];

    public static IEnumerable<string> OutOfClassCommentLines =>
        CommentMarkers
            .SelectMany(marker => CharactersOutsideTheCommentClass
                .Select(c => $"{marker} a{c}b"));

    public static IEnumerable<object[]> CommentLineTestCases =>
        CommentLines.Concat(OutOfClassCommentLines).ToXUnitTestCases();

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
