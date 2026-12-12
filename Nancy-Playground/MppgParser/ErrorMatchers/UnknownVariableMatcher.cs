using Antlr4.Runtime;

namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A name used where an expression is expected, which was never declared: a typo, or a use before the declaration, which this syntax does not allow.
/// </summary>
/// <remarks>
/// Scoped to an expression: the argument of a plot names an option as well as a variable, so a name unknown there is not necessarily a variable, and stays with the message of ANTLR.
/// A name opening a statement is one too, where the parser fails at it before entering the expression, as it does where it knows the kinds of the names.
/// Where the parser reads ahead past such a name before finding no alternative, the error is at a later token, and the name is read from <see cref="ParserError.UndeclaredNameReadAhead"/>.
/// </remarks>
internal sealed class UnknownVariableMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "unknown variable";

    /// <inheritdoc/>
    public bool Recognises(ParserError error) => UnknownName(error) is not null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
    {
        var name = UnknownName(error)!;
        // the name is on the offending line, so the line before it is not part of the mistake
        return new($"'{name.Text}' is not a declared variable", Position: name, ShowPreviousLine: false);
    }

    /// <summary>
    /// The name never declared, as the offending token or read ahead over before it, or null where there is none.
    /// </summary>
    private static IToken? UnknownName(ParserError error)
    {
        if (error.Tokens.Offending is { } token
            && token.Type == Unipi.MppgParser.Grammar.MppgLexer.IDENTIFIER
            && (error.Rule.IsInside("expression")
                // a statement opening with a name and no ':=' after it is an expression
                || error.Rule.Name == "statement"
                    && (error.Tokens.Previous is null || TokenFacts.EndsTheLine(error.Tokens.Previous))
                    && error.Tokens.Next?.Type != Unipi.MppgParser.Grammar.MppgLexer.ASSIGN)
            && !error.IsDeclared(token.Text)
            && IsOnlyAnUnknownName(error))
            return token;
        else if (error.UndeclaredNameReadAhead is { } name
                 // the same scope as for the offending token: an option of a plot is a name too
                 && (error.Rule.IsInside("expression") || error.Rule.Name == "statement")
                 && IsOnlyAnUnknownName(error))
            return name;
        else
            return null;
    }

    /// <summary>
    /// True where nothing else the error carries explains it better than a name that was never declared.
    /// </summary>
    private static bool IsOnlyAnUnknownName(ParserError error)
        // a name the line opens an assignment with is not unknown, it is the name being assigned
        => !error.IsAssignmentWrittenWithAnEquals
            // nor is one standing before an assignment, where what stands before it is the mistake
            && error.WrittenBeforeAnAssignment is null
            // a word the version in force does not have is an operation the program cannot use, not a name it forgot to declare
            && error.KeywordOfALaterVersion is null
            // 'is' opening a property assertion the version does not have is that form, not a name
            && error.PropertyAssertionOfALaterVersion is null
            // a name beside the hyphen of a split operator is that operator, not a name the program forgot
            && error.SplitHyphenatedOperator is null;
}
