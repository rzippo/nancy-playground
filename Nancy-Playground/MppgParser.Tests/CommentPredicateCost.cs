using Antlr4.Runtime;
using Unipi.MppgParser.Grammar;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Checks that ordinary tokens do not trigger scans of the preceding line text.
/// </summary>
public class CommentPredicateCost
{
    /// <summary>Checks that arithmetic tokens never trigger a line-start check.</summary>
    [Fact]
    public void LongArithmeticLineDoesNotCheckCommentPosition()
    {
        var text = "x := " + string.Join(" + ", Enumerable.Repeat("1", 1000));
        var lexer = new RecordingLexer(CharStreams.fromString(text));
        var tokens = new CommonTokenStream(lexer);
        tokens.Fill();

        Assert.True(tokens.Size > 1000);
        Assert.Empty(lexer.CommentChecks);
    }

    /// <summary>Checks the token kinds of comments and comparisons and where the lexer checks for a comment.</summary>
    [Fact]
    public void CommentPositionChecksBelongOnlyToGreaterThanTokens()
    {
        const string text = "  > comment\nx := 2\nassert(x > 1)\nassert(x >= 2)\n>";
        var lexer = new RecordingLexer(CharStreams.fromString(text));
        var tokens = new CommonTokenStream(lexer);
        tokens.Fill();

        Assert.NotEmpty(lexer.CommentChecks);
        Assert.All(lexer.CommentChecks, index => Assert.Equal('>', text[index]));
        Assert.Contains(tokens.GetTokens(), token => token.Type == MppgLexer.GT_LINE_COMMENT && token.Text == "> comment");
        Assert.Contains(tokens.GetTokens(), token => lexer.Vocabulary.GetLiteralName(token.Type) == "'>'" && token.Line == 3);
        Assert.Contains(tokens.GetTokens(), token => lexer.Vocabulary.GetLiteralName(token.Type) == "'>='" && token.Line == 4);
        Assert.Contains(tokens.GetTokens(), token => lexer.Vocabulary.GetLiteralName(token.Type) == "'>'" && token.Line == 5);
    }

    private sealed class RecordingLexer(ICharStream input) : MppgLexer(input)
    {
        public List<int> CommentChecks { get; } = [];

        public override bool Sempred(RuleContext context, int ruleIndex, int predicateIndex)
        {
            if (RuleNames[ruleIndex] == "GT_LINE_COMMENT")
                CommentChecks.Add(TokenStartCharIndex);
            return base.Sempred(context, ruleIndex, predicateIndex);
        }
    }
}
