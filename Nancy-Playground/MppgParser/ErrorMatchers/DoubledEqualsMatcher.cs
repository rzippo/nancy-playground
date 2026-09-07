namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// Equality written <c>==</c>, as every mainstream language spells it and this syntax does not.
/// </summary>
/// <remarks>
/// One of the few mistypings worth naming: two equals signs in a row can be read as nothing else, where the parser reports only that an expression is missing after the first.
/// Naming it is not accepting it. Whether the spelling should be taken as well as recognised is a question about diverging from RTaW, tracked as W1 in the backlog, and is deliberately not answered here.
/// The guard is not held to an assertion: the mistake reads the same wherever the two signs are written, and the corpus check says whether that steals from another matcher.
/// </remarks>
internal sealed class DoubledEqualsMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "equality written with two equals signs";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => error.Tokens.Offending?.Text == "="
            && error.Tokens.Previous?.Text == "=";

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
        => new("'==' is not an operator", "Equality is written '=', and inequality '!='.");
}
