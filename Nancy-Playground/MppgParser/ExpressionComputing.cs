using Unipi.Nancy.Expressions;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Computes an expression under the cache policy of the session it belongs to.
/// </summary>
internal static class ExpressionComputing
{
    /// <summary>
    /// Computes <paramref name="expression"/> under <see cref="State.CacheSettings"/> of <paramref name="state"/>, or under each node's own cache settings where no session policy is supplied.
    /// </summary>
    public static Curve ComputeIn(this CurveExpression expression, State? state)
    {
        using var phase = new PhaseEvents.Scope(Phase.Computation);
        return expression.Compute(state?.EvaluationSettings);
    }

    /// <inheritdoc cref="ComputeIn(CurveExpression, State?)"/>
    public static Rational ComputeIn(this RationalExpression expression, State? state)
    {
        using var phase = new PhaseEvents.Scope(Phase.Computation);
        return expression.Compute(state?.EvaluationSettings);
    }
}
