namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A hyphenated operator written with spaces around its hyphen, as <c>right - ext</c> is.
/// </summary>
/// <remarks>
/// The reading is on the error as <see cref="ParserError.SplitHyphenatedOperator"/>, which <see cref="UnknownVariableMatcher"/> reads negatively: without that, a line whose first undeclared name is the one before the hyphen would be reported as an unknown variable, which is true of the token and wrong about the mistake.
/// </remarks>
internal sealed class SplitHyphenatedOperatorMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "hyphenated operator split by spaces";

    /// <inheritdoc/>
    public bool Recognises(ParserError error) => error.SplitHyphenatedOperator is not null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
    {
        var (at, name) = error.SplitHyphenatedOperator!.Value;

        return new(
            $"'{name}' is written as one word, without spaces around the hyphen",
            "Copying from a PDF often inserts them; the operators are 'left-ext' and 'right-ext'.",
            Position: at,
            // the message names the operator on this line, so the line before is not part of it
            ShowPreviousLine: false);
    }
}
