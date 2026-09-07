namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// A name given to a plot that it cannot take there: neither one of its options nor a function it can draw, or one of its options written with a value of a kind it does not take.
/// </summary>
/// <remarks>
/// An argument of a plot is an option or a function, so a name that is neither cannot be reported as an unknown variable without guessing which was meant.
/// The name is what this is about: a token after the equals sign stands in the option's value, where a name is one candidate spelling among others and what is wrong is the value.
/// The equals sign after it is what says: with one, the name was written as an option, and without one, as a function.
/// Written as an option, the name may still be a real one, each alternative of <c>plotOption</c> being gated on it: a value of the wrong kind leaves no alternative to enter and so fails at the name, which would read as the option not existing when what is wrong is the value.
/// <see cref="PlotOptions"/> is what tells the two apart, and what says which kind each option takes.
/// </remarks>
internal sealed class PlotArgumentMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "name a plot cannot take";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => error.Rule.IsInside("plotArg")
            && error.Tokens.Offending is { } token
            && token.Type == Unipi.MppgParser.Grammar.MppgLexer.IDENTIFIER
            && !error.IsDeclared(token.Text)
            // an equals sign before it puts the token in the value of an option, not in the name of an argument,
            // which is PlotOptionValueMatcher's to answer: it reads the same position positively
            && error.Tokens.Previous?.Text != "=";

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
    {
        var name = error.Tokens.Offending!.Text;

        if (error.Tokens.Next?.Text != "=")
            return new($"'{name}' is neither a declared function nor an option of a plot");

        return PlotOptions.KindOf(name) switch
        {
            PlotOptions.ValueKind.YesNo => new($"'{name}' takes \"yes\" or \"no\""),
            PlotOptions.ValueKind.Interval => new(
                $"'{name}' takes an interval",
                $"An interval is written between square brackets, as '{name}=[0, 10]'."),
            PlotOptions.ValueKind.String => new($"'{name}' takes a string"),
            _ => new($"'{name}' is not an option of a plot")
        };
    }
}
