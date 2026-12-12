using Antlr4.Runtime;
using Antlr4.Runtime.Misc;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// <see cref="FastTextCodePointCharStream"/> gives the same text as ANTLR's <see cref="CodePointCharStream"/>.
/// </summary>
public class FastTextCodePointCharStreamTests
{
    /// <summary>
    /// Inputs of plain, accented and astral characters, short and longer than the 256 chars of the stack buffer.
    /// </summary>
    public static List<(string name, string input)> Inputs =
    [
        ("empty", ""),
        ("ascii", "f := ratency(2, 3)"),
        ("accented and Greek", "è := 1 # αβγ àé"),
        ("astral", "\U0001F600\U0001F680\U00010000\U0010FFFF"),
        ("mixed", "a\U0001F600béc\U0001F680"),
        ("long ascii", string.Concat(Enumerable.Repeat("f := 1\n", 30))),
        ("long astral", string.Concat(Enumerable.Repeat("x\U0001F600 é", 40))),
        ("only astral, long", string.Concat(Enumerable.Repeat("\U0001F600", 300))),
    ];

    /// <summary>Supplies named Unicode inputs for stream comparisons.</summary>
    public static IEnumerable<object[]> InputTestCases =>
        Inputs.ToXUnitTestCases();

    /// <summary>Compares empty, complete and clipped intervals with the ANTLR stream.</summary>
    [Theory]
    [MemberData(nameof(InputTestCases))]
    public void EveryRangeHasTheTextOfTheStockStream(string name, string input)
    {
        var stock = CharStreams.fromString(input);
        var fast = new FastTextCodePointCharStream(input);
        Assert.Equal(stock.Size, fast.Size);

        for (var start = 0; start <= stock.Size; start++)
        for (var stop = start - 1; stop <= stock.Size; stop++)
        {
            var interval = new Interval(start, stop);
            Assert.True(
                stock.GetText(interval) == fast.GetText(interval),
                $"{name}: the texts of [{start}, {stop}] differ");
        }
    }

    /// <summary>Compares the token texts produced by both streams.</summary>
    [Theory]
    [MemberData(nameof(InputTestCases))]
    public void TheLexerReadsTheTokenTextsOfTheStockStream(string name, string input)
    {
        Assert.True(
            TokenTexts(CharStreams.fromString(input)).SequenceEqual(TokenTexts(new FastTextCodePointCharStream(input))),
            $"{name}: the token texts differ");
    }

    /// <summary>Checks that both streams reject a negative interval length.</summary>
    [Fact]
    public void ARangeEndingTwoBeforeItsStartThrowsAsInTheStockStream()
    {
        var interval = new Interval(3, 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => CharStreams.fromString("abcdef").GetText(interval));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FastTextCodePointCharStream("abcdef").GetText(interval));
    }

    private static List<string> TokenTexts(ICharStream stream)
    {
        var lexer = new Unipi.MppgParser.Grammar.MppgLexer(stream);
        lexer.RemoveErrorListeners();
        return lexer.GetAllTokens().Select(token => token.Text).ToList();
    }
}
