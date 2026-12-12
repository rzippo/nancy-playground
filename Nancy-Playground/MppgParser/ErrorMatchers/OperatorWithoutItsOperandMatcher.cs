namespace Unipi.Nancy.Playground.MppgParser.ErrorMatchers;

/// <summary>
/// An infix operator followed by a token that cannot begin its operand, as <c>=</c> in <c>assert ( f * = g )</c>.
/// </summary>
/// <remarks>
/// The reading is on the error as <see cref="ParserError.OperatorWithoutItsOperand"/>.
/// </remarks>
internal sealed class OperatorWithoutItsOperandMatcher : IErrorMatcher<ParserError>
{
    /// <inheritdoc/>
    public string Name => "operator without its operand";

    /// <inheritdoc/>
    public bool Recognises(ParserError error)
        => error.OperatorWithoutItsOperand is not null
            // an operator before the ':=' of an assignment is no operand short, it is written where nothing belongs
            && error.WrittenBeforeAnAssignment is null;

    /// <inheritdoc/>
    public RewrittenMessage Write(ParserError error)
    {
        var op = error.OperatorWithoutItsOperand!;
        var operand = op.TokenIndex == error.Tokens.Offending!.TokenIndex ? error.Tokens.Next! : error.Tokens.Offending;
        return new($"unexpected '{operand.Text}', an expression was expected after '{op.Text}'", Position: operand);
    }
}
