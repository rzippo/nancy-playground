using System.Diagnostics;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser.Statements;

/// <summary>
/// Assertions of one property of one expression, e.g. <c>assert(f is subadditive)</c>.
/// </summary>
public record class PropertyAssertion : Statement
{
    /// <summary>
    /// The expression the property is tested against.
    /// </summary>
    public Expression Operand { get; set; }

    /// <summary>
    /// The property tested.
    /// </summary>
    public AssertProperties.Definition Property { get; set; }

    /// <summary>
    /// True for <c>is not</c>, which negates the property.
    /// </summary>
    public bool Negated { get; set; }

    /// <summary>
    /// An assertion of one property of one expression.
    /// </summary>
    public PropertyAssertion(Expression operand, AssertProperties.Definition property, bool negated)
    {
        Operand = operand;
        Property = property;
        Negated = negated;
    }

    private bool Evaluate(State state)
    {
        Operand.ParseTree(state);
        var expression = Operand.NancyExpression as CurveExpression;
        var getter = expression is not null &&
            Property.CanReadExpression(Operand.ExpressionType, state.CacheSettings?.ClearOperandsWhenComputed == true)
            ? Property.CurvePredicate : null;
        if (getter is not null && state.CacheSettings is not null)
        {
            // An explicit KeepAll overrides clearing even on a descendant computed by a property visitor.
            var visited = new HashSet<IExpression>(ReferenceEqualityComparer.Instance);
            var pending = new Stack<IExpression>();
            pending.Push(expression!);
            while (pending.TryPop(out var node))
            {
                if (!visited.Add(node))
                    continue;
                if (node is CurveExpression { Settings.CacheSettings.ClearOperandsWhenComputed: true } or
                    RationalExpression { Settings.CacheSettings.ClearOperandsWhenComputed: true })
                {
                    getter = null;
                    break;
                }
                foreach (var child in node.Children)
                    pending.Push(child);
            }
        }

        bool raw;
        if (getter is not null)
        {
            raw = getter(expression!);
        }
        else
        {
            var (curve, rational) = Operand.Compute(state);
            raw = curve is not null
                ? (bool)typeof(Curve).GetProperty(Property.NancyMember)!.GetValue(curve)!
                : (bool)typeof(Rational).GetProperty(Property.NancyMember)!.GetValue(rational!)!;
        }
        return raw != Negated;
    }

    /// <summary>
    /// Tests the property and reports whether the assertion holds.
    /// </summary>
    /// <remarks>
    /// A curve expression can answer directly when it exposes the property and its evaluation respects the session cache policy.
    /// Other cases compute the operand and read the property from its value.
    /// </remarks>
    public override string Execute(State state)
        => Evaluate(state) ? "true" : "false";

    /// <summary>
    /// Tests the property and returns the verdict and operand for formatting.
    /// </summary>
    /// <remarks>
    /// A curve expression can answer directly when it exposes the property and its evaluation respects the session cache policy.
    /// Other cases compute the operand and read the property from its value.
    /// </remarks>
    public override StatementOutput ExecuteToFormattable(State state)
    {
        var sw = Stopwatch.StartNew();
        var result = Evaluate(state);
        sw.Stop();

        return new PropertyAssertionOutput
        {
            StatementText = Text,
            OutputText = result ? "true" : "false",
            Result = result,
            Operand = Operand.NancyExpression!,
            Time = sw.Elapsed,
            Warnings = Operand.ExecutionWarnings,
        };
    }
}
