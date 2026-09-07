namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A constant of the syntax written with the brackets of a call, as <c>zero()</c> is.
/// </summary>
/// <remarks>
/// <c>zero</c> and <c>epsilon</c> are spelled without brackets, and every other constructor takes a pair, so writing one here is a habit rather than a slip.
/// The reading is on the error as <see cref="ParserError.NullaryConstantGivenBrackets"/>, which <see cref="AfterTheEndOfTheStatementMatcher"/> reads negatively.
/// </remarks>
internal sealed class NullaryConstantMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "constant written with brackets";

    /// <inheritdoc/>
    public bool Recognises(ParserError error) => error.NullaryConstantGivenBrackets is not null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
        => new(
            $"'{error.NullaryConstantGivenBrackets!.Text}' takes no arguments",
            Position: error.NullaryConstantGivenBrackets,
            // the constant is named on the offending line, so the line before is not part of it
            ShowPreviousLine: false);
}
