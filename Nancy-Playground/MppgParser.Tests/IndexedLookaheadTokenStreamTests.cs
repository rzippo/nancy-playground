using Antlr4.Runtime;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// <see cref="IndexedLookaheadTokenStream"/> answers every lookahead as <see cref="CommonTokenStream"/> does, with tokens off the channel or without.
/// </summary>
public class IndexedLookaheadTokenStreamTests
{
    /// <summary>
    /// Random token sequences of up to 30 tokens, by seed, with every token on the default channel or with about one in four on another.
    /// </summary>
    public static IEnumerable<(int seed, bool withHiddenTokens)> Sequences =>
        from withHiddenTokens in new[] { false, true }
        from seed in Enumerable.Range(0, 100)
        select (seed, withHiddenTokens);

    public static IEnumerable<object[]> SequenceTestCases =>
        Sequences.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(SequenceTestCases))]
    public void EveryLookaheadAtEveryPositionIsTheTokenOfCommonTokenStream(int seed, bool withHiddenTokens)
    {
        var tokens = RandomTokens(new Random(seed), withHiddenTokens);
        var expected = new CommonTokenStream(new ListTokenSource(tokens));
        var actual = new IndexedLookaheadTokenStream(new ListTokenSource(tokens));
        expected.Fill();
        actual.Fill();
        expected.Seek(0);
        actual.Seek(0);

        while (true)
        {
            for (var k = -2; k <= 35; k++)
            {
                if (k == 0)
                    continue;
                Assert.Equal(Key(expected.LT(k)), Key(actual.LT(k)));
            }
            if (expected.LA(1) == TokenConstants.EOF)
                break;
            expected.Consume();
            actual.Consume();
        }
    }

    [Theory]
    [MemberData(nameof(SequenceTestCases))]
    public void LookaheadsBetweenConsumesAreTheTokensOfCommonTokenStream(int seed, bool withHiddenTokens)
    {
        var random = new Random(seed);
        var tokens = RandomTokens(random, withHiddenTokens);
        var expected = new CommonTokenStream(new ListTokenSource(tokens));
        var actual = new IndexedLookaheadTokenStream(new ListTokenSource(tokens));

        for (var step = 0; step < 40; step++)
        {
            var k = random.Next(1, 12);
            Assert.Equal(Key(expected.LT(k)), Key(actual.LT(k)));
            if (expected.LA(1) != TokenConstants.EOF && random.Next(2) == 0)
            {
                expected.Consume();
                actual.Consume();
            }
        }
    }

    [Fact]
    public void AHiddenTokenFetchedByALookaheadIsSkipped()
    {
        List<IToken> tokens =
        [
            new CommonToken(1),
            new CommonToken(2),
            new CommonToken(3) { Channel = 1 },
            new CommonToken(4),
        ];
        var stream = new IndexedLookaheadTokenStream(new ListTokenSource(tokens));

        Assert.Equal(1, stream.LT(1).Type);
        Assert.Equal(4, stream.LT(3).Type);
    }

    [Fact]
    public void EveryMppgTokenIsOnTheDefaultChannel()
    {
        const string mppg = "#!syntax version 1.3\nf := ratency(2, 3) # comment\n  > a line comment\nassert(f(1) <= 2)\nplot(f, title = \"f\")\n";
        var lexer = new Unipi.MppgParser.Grammar.MppgLexer(CharStreams.fromString(mppg));
        lexer.RemoveErrorListeners();

        Assert.All(lexer.GetAllTokens(), token => Assert.Equal(TokenConstants.DefaultChannel, token.Channel));
    }

    private static List<IToken> RandomTokens(Random random, bool withHiddenTokens)
    {
        var tokens = new List<IToken>();
        var count = random.Next(0, 31);
        for (var i = 0; i < count; i++)
            tokens.Add(new CommonToken(1 + random.Next(3)) { Channel = withHiddenTokens && random.Next(4) == 0 ? 1 : 0 });
        return tokens;
    }

    // ListTokenSource makes a new EOF token for each stream, so tokens are compared by type, index and channel
    private static string Key(IToken? token) =>
        token is null ? "null" : $"{token.Type}/{token.TokenIndex}/{token.Channel}";
}
