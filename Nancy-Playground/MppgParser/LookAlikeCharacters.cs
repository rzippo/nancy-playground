namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Characters that look like ones the syntax uses, and what to type instead of each.
/// </summary>
/// <remarks>
/// These arrive by copying: a paper or a PDF spells a minus as U+2212 and a quote as a curly pair, and a word processor turns a typed quote into one.
/// The scripts under <c>Examples/</c> are transcriptions of published models, so this is how a script gets written rather than an oddity.
/// Only substitutions that are unambiguous are listed: the character is named for what it is, and what it is confused with is one thing.
/// </remarks>
public static class LookAlikeCharacters
{
    /// <summary>
    /// What a look-alike is, and what the syntax uses in its place.
    /// </summary>
    /// <param name="Name">The Unicode name of the character, as its standard spells it.</param>
    /// <param name="Instead">What to type, written as the syntax writes it.</param>
    public readonly record struct Substitution(string Name, string Instead);

    private static readonly IReadOnlyDictionary<char, Substitution> ByCharacter =
        new Dictionary<char, Substitution>
        {
            ['−'] = new("MINUS SIGN", "-"),
            ['‐'] = new("HYPHEN", "-"),
            ['‑'] = new("NON-BREAKING HYPHEN", "-"),
            ['–'] = new("EN DASH", "-"),
            ['—'] = new("EM DASH", "-"),
            ['×'] = new("MULTIPLICATION SIGN", "*"),
            ['÷'] = new("DIVISION SIGN", "/"),
            ['⁄'] = new("FRACTION SLASH", "/"),
            ['“'] = new("LEFT DOUBLE QUOTATION MARK", "\""),
            ['”'] = new("RIGHT DOUBLE QUOTATION MARK", "\""),
            ['≤'] = new("LESS-THAN OR EQUAL TO", "<="),
            ['≥'] = new("GREATER-THAN OR EQUAL TO", ">="),
            ['≠'] = new("NOT EQUAL TO", "!="),
            ['∞'] = new("INFINITY", "+inf"),
            [' '] = new("NO-BREAK SPACE", "a space"),
            ['′'] = new("PRIME", "'"),
        };

    /// <summary>
    /// What <paramref name="character"/> is confused with, or null where it is not a look-alike this knows.
    /// </summary>
    public static Substitution? For(char character) =>
        ByCharacter.TryGetValue(character, out var substitution) ? substitution : null;

    /// <summary>
    /// The same for a one-character string, which is how a lexer error carries the character it stopped at.
    /// </summary>
    public static Substitution? For(string? text) =>
        text is { Length: 1 } ? For(text[0]) : null;

    /// <summary>
    /// The sentence to add beside the message, or null where the character is not a look-alike.
    /// </summary>
    /// <remarks>
    /// The code point is spelled out because that is what makes the character identifiable: on screen it is the thing that already looked right.
    /// </remarks>
    public static string? HintFor(string? text)
    {
        if (For(text) is not { } substitution)
            return null;

        var instead = substitution.Instead == "a space" ? "a space" : $"'{substitution.Instead}'";
        return $"'{text}' is U+{(int)text![0]:X4} {substitution.Name}, which often comes from copied text; "
            + $"the syntax uses {instead} here.";
    }
}
