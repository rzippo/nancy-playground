namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A missing token, such as a closing bracket or the comma between two arguments.
/// </summary>
/// <remarks>
/// The proposed repair distinguishes a missing token from an extra one.
/// What was expected is read from its own expected set.
/// </remarks>
internal sealed class MissingTokenMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "token missing";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => error.Recovery == ParserRecovery.MissingToken
            && error.Expected.Count == 1
            && error.OperatorWithoutItsOperand is null;

    /// <summary>
    /// Where the token it stopped at ends the line, saying so reads better than quoting a newline, which is what the message of ANTLR does.
    /// ANTLR proposes a single-token insertion [Parr13] §9.3.
    /// </summary>
    public RewrittenMessage Write(ParserError error)
        => new(TokenFacts.EndsTheLine(error.Tokens.Offending)
            ? $"a '{error.Expected.Only}' is missing at the end of the line"
            : $"a '{error.Expected.Only}' is missing before '{error.Tokens.Offending?.Text}'");
}
