namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A word written where <c>assert</c> expects a property, which is not one of the properties it can check.
/// </summary>
/// <remarks>
/// The properties are long words and arrived with 1.4, so a misspelling is a likely mistake and one that reads as nothing else: <c>is</c> or <c>is not</c> is already written, and only a property may follow it.
/// Which property was meant is not guessed: the hint says where the list is, and naming a nearest match would be inventing the reading rather than recognising it.
/// </remarks>
internal sealed class PropertyNameMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "not a property of an assertion";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => error.Rule.IsInside("assertionTail")
            && error.Tokens.Offending is { } token
            && token.Type == Unipi.MppgParser.Grammar.MppgLexer.IDENTIFIER
            && !AssertProperties.IsPropertyName(token.Text)
            // what stands before it is what says a property was expected here
            && error.Tokens.Previous?.Text is "is" or "not";

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
        => new(
            $"'{error.Tokens.Offending!.Text}' is not a property 'assert' can check",
            "The properties are listed by 'manual assert'.");
}
