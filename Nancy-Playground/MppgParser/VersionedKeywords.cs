using Antlr4.Runtime;
using Unipi.MppgParser.Grammar;
using Unipi.Nancy.Playground.MppgParser.Exceptions;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Adds the hint about a versioned keyword to an exception raised parsing one.
/// </summary>
public static class VersionedKeywordExceptionExtensions
{
    /// <summary>
    /// The exception to report for a parse that failed, with the hint of <see cref="VersionedKeywords"/>
    /// if the input used a keyword of a later version as a name.
    /// Used by the parse entry points that bail on the first error, which have no error listener.
    /// </summary>
    public static Exception WithVersionedKeywordHint(this Exception exception, ITokenStream tokenStream)
    {
        if (tokenStream is BufferedTokenStream buffered)
        {
            buffered.Fill();
            if (VersionedKeywords.TryGetUsedAsNameHint(buffered.GetTokens()) is { } hint)
                return new SyntaxErrorException(hint, exception);
        }

        return exception;
    }
}

/// <summary>
/// Keywords that were not part of the syntax from the start, and the version that introduced each.
/// </summary>
/// <remarks>
/// The gating itself is defined by the predicated lexer rules of Mppg.g4, which this list mirrors,
/// so that a program using one of these names as a variable can be told why it no longer parses.
/// Adding a gated keyword to the grammar without listing it here fails a test of MppgParser.Tests.
/// Kept by hand on purpose: a parse reads the grammar's predicates, and this list is consulted only
/// for the error hints and the interactive keyword completion.
/// </remarks>
public static class VersionedKeywords
{
    /// <summary>
    /// Keyword text mapped to the first version in which it is a keyword.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SyntaxVersion> IntroducedIn =
        new Dictionary<string, SyntaxVersion>(StringComparer.Ordinal)
        {
            ["plotTikz"] = SyntaxVersion.V1_1,
            ["printExpression"] = SyntaxVersion.V1_1,
            ["div"] = SyntaxVersion.V1_1,
            ["subaddclosure"] = SyntaxVersion.V1_2,
            ["superaddclosure"] = SyntaxVersion.V1_2,
            ["lowclosure"] = SyntaxVersion.V1_2,
            ["nnlowclosure"] = SyntaxVersion.V1_2,
            ["zDev"] = SyntaxVersion.V1_2,
            ["zdev"] = SyntaxVersion.V1_2,
            ["floor"] = SyntaxVersion.V1_3,
            ["ceil"] = SyntaxVersion.V1_3,
            ["abs"] = SyntaxVersion.V1_3,
            ["pow"] = SyntaxVersion.V1_3,
            ["mod"] = SyntaxVersion.V1_3,
            ["gcd"] = SyntaxVersion.V1_3,
            ["lcm"] = SyntaxVersion.V1_3,
            ["upnoninc"] = SyntaxVersion.V1_4,
            ["upnonincclosure"] = SyntaxVersion.V1_4,
            ["lownoninc"] = SyntaxVersion.V1_4,
            ["lownonincclosure"] = SyntaxVersion.V1_4,
            ["upnondec"] = SyntaxVersion.V1_4,
            ["upnondecclosure"] = SyntaxVersion.V1_4,
            ["lownondec"] = SyntaxVersion.V1_4,
            ["lownondecclosure"] = SyntaxVersion.V1_4,
            ["nnupnondec"] = SyntaxVersion.V1_4,
            ["nnupnondecclosure"] = SyntaxVersion.V1_4,
            ["nnlownondec"] = SyntaxVersion.V1_4,
            ["nnlownondecclosure"] = SyntaxVersion.V1_4,
        };

    /// <summary>
    /// The hint to add to a syntax error, if the tokens contain a versioned keyword used as a name.
    /// </summary>
    /// <param name="tokens">The tokens of the statement that failed to parse.</param>
    public static string? TryGetUsedAsNameHint(IEnumerable<IToken> tokens)
    {
        var (keyword, introducedIn) = FindUsedAsName(tokens);
        return keyword is null ? null : UsedAsNameHint(keyword, introducedIn);
    }

    /// <summary>
    /// The tokens of the line of <paramref name="offendingToken"/>, which is the statement that failed
    /// to parse: a program is parsed as a whole, so the rest of it is not what the error is about.
    /// </summary>
    public static IEnumerable<IToken> TokensOfLine(ITokenStream? tokenStream, IToken? offendingToken)
    {
        if (tokenStream is not BufferedTokenStream buffered || offendingToken is null)
            return [];

        for (var k = 1; ; k++)
        {
            if (buffered.Size > 0)
            {
                var last = buffered.Get(buffered.Size - 1);
                if (last.Type == TokenConstants.EOF || last.Line > offendingToken.Line
                    || last.Line == offendingToken.Line && last.Type == MppgLexer.NEW_LINE)
                    break;
            }
            buffered.LT(k);
        }

        return buffered.GetTokens().Where(token => token.Line == offendingToken.Line);
    }

    /// <summary>
    /// The first versioned keyword among <paramref name="tokens"/> that is used as a name rather than
    /// as the operator or command it spells, or (null, default) if there is none.
    /// </summary>
    private static (string? Keyword, SyntaxVersion IntroducedIn) FindUsedAsName(IEnumerable<IToken> tokens)
    {
        IToken? before = null;
        IToken? previous = null;
        foreach (var token in tokens)
        {
            if (previous is not null && IsUsedAsName(before, previous, token))
                return (previous.Text, IntroducedIn[previous.Text]);

            before = previous;
            previous = token;
        }

        return previous is not null && IsUsedAsName(before, previous, null)
            ? (previous.Text, IntroducedIn[previous.Text])
            : (null, default);
    }

    /// <summary>
    /// True when the keyword stands in a name position instead of denoting a call or infix operator.
    /// </summary>
    private static bool IsUsedAsName(IToken? before, IToken token, IToken? next)
    {
        if (token.Type is MppgLexer.DIV_OP or MppgLexer.MOD_OP
            && (before?.Type is MppgLexer.NUMBER_ABS_LITERAL or MppgLexer.IDENTIFIER || before?.Text == ")"))
            return false;

        // an IDENTIFIER is a name the declared version allows, so it is no misuse:
        // the hint is for a word that lexed as the keyword it spells
        return token.Type != MppgLexer.IDENTIFIER
            && IntroducedIn.ContainsKey(token.Text)
            && next?.Text != "(";
    }

    private static string UsedAsNameHint(string keyword, SyntaxVersion introducedIn)
    {
        var lastVersionWithoutIt = introducedIn.Previous();
        var directive = lastVersionWithoutIt is null
            ? "an earlier syntax version"
            : $"'#!syntax version {lastVersionWithoutIt}', or earlier,";

        return $"'{keyword}' is a keyword from version {introducedIn} on: "
            + $"to keep using it as a name, use {directive} before any other statement.";
    }
}
