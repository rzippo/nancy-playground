using Antlr4.Runtime;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// How the keywords of <see cref="VersionedKeywords.IntroducedIn"/> lex, to check that the list and the
/// grammar agree on what is a keyword.
/// </summary>
public static class KeywordLexing
{
    /// <summary>
    /// The identifier-shaped literals of the lexer's vocabulary.
    /// </summary>
    /// <remarks>
    /// Read from the grammar's vocabulary rather than from <see cref="VersionedKeywords.IntroducedIn"/>,
    /// which would be circular: a keyword the list is missing is exactly one of these, and enumerating
    /// from the list could never reveal it. Only identifier-shaped literals are of interest, a name being
    /// the only use a program can put a keyword to in place of the construct it spells.
    /// </remarks>
    public static IEnumerable<string> VocabularyLiterals()
    {
        var vocabulary = (Vocabulary)Unipi.MppgParser.Grammar.MppgLexer.DefaultVocabulary;
        for (var tokenType = 1; tokenType <= vocabulary.getMaxTokenType(); tokenType++)
        {
            if (vocabulary.GetLiteralName(tokenType) is not { Length: >= 2 } literal
                || literal[0] != '\''
                || literal[^1] != '\'')
                continue;

            var text = literal[1..^1];
            if (IsIdentifierShaped(text))
                yield return text;
        }
    }

    /// <summary>
    /// Type of the single token <paramref name="text"/> lexes to under <paramref name="version"/>, or null
    /// if it does not lex to exactly one.
    /// </summary>
    public static int? LexAsSingleToken(string text, SyntaxVersion version)
    {
        var lexer = new Unipi.MppgParser.Grammar.MppgLexer(CharStreams.fromString(text));
        lexer.RemoveErrorListeners();
        lexer.SetSyntaxVersion(version.Major, version.Minor);

        var token = lexer.NextToken();
        if (token.Type == TokenConstants.EOF || token.StopIndex != text.Length - 1)
            return null;

        return token.Type;
    }

    private static bool IsIdentifierShaped(string text)
    {
        if (text.Length == 0 || !IsIdentifierStart(text[0]))
            return false;

        for (var i = 1; i < text.Length; i++)
        {
            if (!IsIdentifierPart(text[i]))
                return false;
        }

        return true;
    }

    private static bool IsIdentifierStart(char c) =>
        c == '_' || c is >= 'a' and <= 'z' || c is >= 'A' and <= 'Z';

    private static bool IsIdentifierPart(char c) =>
        IsIdentifierStart(c) || c is >= '0' and <= '9';
}
