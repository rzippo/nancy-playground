using Antlr4.Runtime;
using Unipi.Nancy.Playground.MppgParser.Statements;
using GrammarMppgLexer = Unipi.MppgParser.Grammar.MppgLexer;
using GrammarMppgParser = Unipi.MppgParser.Grammar.MppgParser;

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

    /// <summary>
    /// "This is a translated comment test" in a few non-Latin scripts, again in every comment kind.
    /// </summary>
    /// <remarks>
    /// The Hindi and Thai lines carry combining marks; the others are letters alone.
    /// </remarks>
    public static readonly string[] NonLatinCommentTexts =
    [
        "αυτό είναι ένα μεταφρασμένο σχόλιο δοκιμής", // Greek
        "это переведённый тестовый комментарий", // Russian
        "これは翻訳されたテストコメントです", // Japanese
        "这是一条翻译的测试评论", // Chinese
        "이것은 번역된 테스트 주석입니다", // Korean
        "هذا تعليق اختباري مترجم", // Arabic
        "זו הערת בדיקה מתורגמת", // Hebrew
        "यह एक अनुवादित परीक्षण टिप्पणी है", // Hindi
        "นี่คือความคิดเห็นการทดสอบที่แปลแล้ว", // Thai
    ];

    public static IEnumerable<string> OutOfClassCommentLines =>
        CommentMarkers
            .SelectMany(marker => CharactersOutsideTheCommentClass
                .Select(c => $"{marker} a{c}b"));

    public static IEnumerable<string> NonLatinCommentLines =>
        NonLatinCommentTexts
            .SelectMany(text => CommentMarkers
                .Select(marker => $"{marker} {text}"));

    public static IEnumerable<object[]> CommentLineTestCases =>
        CommentLines
            .Concat(OutOfClassCommentLines)
            .Concat(NonLatinCommentLines)
            .ToXUnitTestCases();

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

    /// <summary>
    /// Script comment lines paired with their text after indentation is removed.
    /// </summary>
    public static IEnumerable<object[]> ScriptCommentLineTestCases =>
        new List<(string commentLine, string expectedText)>
        {
            ("# c", "# c"), ("// c", "// c"), ("% c", "% c"),
            ("#", "#"), ("//", "//"), ("%", "%"), ("##", "##"), ("// c # d", "// c # d"),
            ("   # c", "# c"), ("\t// c", "// c"),
        }.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(ScriptCommentLineTestCases))]
    public void ACommentLineOfAScriptIsAComment(string commentLine, string expectedText)
    {
        foreach (var lineBreak in new[] { "\n", "\r\n" })
        {
            foreach (var text in new[]
                     {
                         $"x := 1{lineBreak}{commentLine}{lineBreak}y := 2",
                         $"#!syntax version 1.3{lineBreak}{commentLine}",
                         $"x := 1{lineBreak}{commentLine}",
                     })
            {
                var program = Program.FromText(text);

                Assert.Empty(program.Errors);
                var comment = Assert.IsType<Comment>(program.Statements.Single(statement => statement.Line == 2));
                Assert.Equal(expectedText, comment.Text);
                Assert.Empty(comment.InlineComment);
            }
        }
    }

    /// <summary>Supplies lines containing only spaces or tabs.</summary>
    public static TheoryData<string> BlankLines => new() { "   ", "\t" };

    [Theory]
    [MemberData(nameof(BlankLines))]
    public void ABlankLineOfAScriptIsAnEmptyStatement(string blankLine)
    {
        var program = Program.FromText($"x := 1\n{blankLine}\ny := 2");

        Assert.Empty(program.Errors);
        var empty = Assert.IsType<EmptyStatement>(program.Statements.Single(statement => statement.Line == 2));
        Assert.Empty(empty.InlineComment);
    }

    [Fact]
    public void ChoosingBetweenCommentAndEmptyStatementsNeedsNoFullContextPrediction()
    {
        const string text = "# c\n// c\n% c\n  # c\n\nx := 1 # c\n> c\n\t\n";
        var lexer = new GrammarMppgLexer(CharStreams.fromString(text));
        lexer.RemoveErrorListeners();
        var parser = new GrammarMppgParser(new CommonTokenStream(lexer));
        parser.RemoveErrorListeners();
        parser.Profile = true;

        parser.program();

        Assert.Equal(0, parser.NumberOfSyntaxErrors);
        var statementDecisions = parser.ParseInfo.getDecisionInfo()
            .Where(decision => parser.Atn.decisionToState[decision.decision].ruleIndex == GrammarMppgParser.RULE_statement)
            .ToList();
        Assert.Contains(statementDecisions, d => d.invocations > 0);
        Assert.All(statementDecisions, decision => Assert.Equal(0, decision.LL_Fallback));
    }
}
