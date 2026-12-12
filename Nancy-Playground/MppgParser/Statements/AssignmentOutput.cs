namespace Unipi.Nancy.Playground.MppgParser.Statements;

/// <summary>
/// The output of an assignment, i.e. the value the name now holds.
/// </summary>
public class AssignmentOutput : ExpressionOutput
{
    /// <summary>
    /// The variable that was assigned.
    /// </summary>
    public required string AssignedVariable { get; init; }

    /// <summary>
    /// The assignment counter for <see cref="AssignedVariable"/> after this assignment succeeds.
    /// The first assignment to a name has generation one; each reassignment increments it.
    /// </summary>
    /// <remarks>
    /// For <c>y := x</c>, this property counts assignments to <c>y</c>.
    /// <see cref="ExpressionOutput.Expression"/> describes the right-hand side <c>x</c> and retains the generation of <c>x</c>.
    /// </remarks>
    public required int Generation { get; init; }
}
