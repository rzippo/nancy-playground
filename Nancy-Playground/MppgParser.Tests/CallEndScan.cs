using Antlr4.Runtime;
using GrammarMppgLexer = Unipi.MppgParser.Grammar.MppgLexer;
using GrammarMppgParser = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The predicates' search for the parenthesis that closes a call stays on the call's line.
/// </summary>
public class CallEndScan
{
    private const string Declarations = "f := ratency(2, 3)\ng := bucket(1, 4)\nx := 2\n";

    /// <summary>Checks that prediction at the call cannot use a closing parenthesis from the next line.</summary>
    [Fact]
    public void AnUnclosedCallStopsAtTheLineBreak()
    {
        var lexer = new GrammarMppgLexer(CharStreams.fromString(Declarations + "y := f(x + 1\n)\n"));
        var tokens = new RecordingStream(lexer);
        var parser = new GrammarMppgParser(tokens);
        parser.RemoveErrorListeners();
        parser.program();
        Assert.Contains(tokens.Requests, token => token.Type == GrammarMppgLexer.NEW_LINE);
        Assert.DoesNotContain(tokens.Requests, token => token.Line == 5);
    }

    private sealed class RecordingStream(ITokenSource source) : CommonTokenStream(source)
    {
        public List<IToken> Requests { get; } = [];

        public override IToken LT(int k)
        {
            var token = base.LT(k);
            if (k > 0 && base.LT(1) is { Line: 4, Text: "f" })
                Requests.Add(token);
            return token;
        }
    }
}
