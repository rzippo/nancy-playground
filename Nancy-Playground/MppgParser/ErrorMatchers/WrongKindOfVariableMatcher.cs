namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A variable used where the other kind belongs, as a number given to <c>plot</c> is, or a number sampled as <c>x(3)</c>.
/// </summary>
/// <remarks>
/// The grammar tells the kinds apart with a predicate, which prunes the alternative rather than failing in it, so the parser can only say that no alternative fitted.
/// What it cannot say is read from the variables declared so far, which name the kind the variable was given.
/// Where the parser knows the name for a number, it fails at the bracket of the sample instead, which is <see cref="ParserError.NumberGivenBrackets"/>.
/// </remarks>
internal sealed class WrongKindOfVariableMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "variable of the wrong kind";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => (KindOf(error) is not null || error.NumberGivenBrackets is not null)
            // a bracket between a name and its ':=' is written where nothing belongs, not a sample
            && error.WrittenBeforeAnAssignment is null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
    {
        if (error.NumberGivenBrackets is { } sampled)
            return new($"'{sampled.Text}' is a number, and only a function can be sampled", Position: sampled);

        var name = error.Tokens.Offending!.Text;
        if (KindOf(error) == Unipi.MppgParser.Grammar.MppgParser.VariableType.Function)
            return new($"'{name}' is a function, which cannot stand here");

        if (error.Tokens.Next?.Text == "(")
            return new($"'{name}' is a number, and only a function can be sampled");

        // the command it was given to says what it takes, where the rule stack names one
        var command = error.Rule.IsInside("plotTikzCommand") ? "plotTikz"
            : error.Rule.IsInside("plotCommand") ? "plot"
            : null;

        return command is null
            ? new($"'{name}' is a number, which cannot stand here")
            : new($"'{name}' is a number, and '{command}' takes functions");
    }

    /// <summary>
    /// The kind the offending name was declared with, where it is a name that was declared and the parser had no alternative for it.
    /// </summary>
    private static Unipi.MppgParser.Grammar.MppgParser.VariableType? KindOf(ParserError error)
    {
        if (error.Recovery != ParserRecovery.None
            || error.Tokens.Offending is not { } token
            || token.Type != Unipi.MppgParser.Grammar.MppgLexer.IDENTIFIER
            || !error.DeclaredVariables.TryGetValue(token.Text, out var kind))
            return null;

        return kind;
    }
}
