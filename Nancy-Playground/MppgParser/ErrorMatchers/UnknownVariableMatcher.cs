namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A name used where an expression is expected, which was never declared: a typo, or a use before the declaration, which this syntax does not allow.
/// </summary>
/// <remarks>
/// Scoped to an expression: the argument of a plot names an option as well as a variable, so a name unknown there is not necessarily a variable, and stays with the message of ANTLR.
/// </remarks>
internal sealed class UnknownVariableMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "unknown variable";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => error.Tokens.Offending is { } token
            && token.Type == Unipi.MppgParser.Grammar.MppgLexer.IDENTIFIER
            && error.Rule.IsInside("expression")
            && !error.IsDeclared(token.Text)
            // a name the line opens an assignment with is not unknown, it is the name being assigned
            && !error.IsAssignmentWrittenWithAnEquals
            // a word the version in force does not have is an operation the program cannot use, not a name it forgot to declare
            && error.KeywordOfALaterVersion is null
            // 'is' opening a property assertion the version does not have is that form, not a name
            && error.PropertyAssertionOfALaterVersion is null
            // a name beside the hyphen of a split operator is that operator, not a name the program forgot
            && error.SplitHyphenatedOperator is null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
        // the name is on the offending line, so the line before it is not part of the mistake
        => new($"'{error.Tokens.Offending!.Text}' is not a declared variable", ShowPreviousLine: false);
}
