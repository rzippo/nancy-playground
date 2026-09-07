namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// The property form of <c>assert</c> written under a version of the syntax that does not have it, where <c>is</c> reads as a name.
/// </summary>
/// <remarks>
/// The counterpart of <see cref="KeywordOfALaterVersionMatcher"/> for a form whose words are contextual: <c>is</c> stays an ordinary name outside this one position, so <see cref="VersionedKeywords"/> cannot carry it without telling a program of an earlier version that its variable named <c>is</c> collides with a keyword.
/// The reading is on the error as <see cref="ParserError.PropertyAssertionOfALaterVersion"/>, which <see cref="UnknownVariableMatcher"/> reads negatively.
/// </remarks>
internal sealed class PropertyAssertionOfALaterVersionMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "property assertion of a later syntax version";

    /// <inheritdoc/>
    public bool Recognises(ParserError error) => error.PropertyAssertionOfALaterVersion is not null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
        => new(
            $"'assert' has no property form in syntax version {error.PropertyAssertionOfALaterVersion}",
            $"The property form is from version {SyntaxVersion.V1_4} on: to use it, "
                + $"declare '#!syntax version {SyntaxVersion.V1_4}', or later, before any other statement.");
}
