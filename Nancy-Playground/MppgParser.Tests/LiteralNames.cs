using Unipi.Nancy.Expressions;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Checks that the parser names only variables: a constructor, a number standing for a constant curve and a negated number literal build unnamed expressions.
/// </summary>
public class LiteralNames
{
    /// <summary>
    /// Right-hand sides with a literal below the root, which the assignment names.
    /// <c>f</c> is a function variable and <c>n</c> a number variable.
    /// </summary>
    public static TheoryData<string> RightHandSides => new()
    {
        // curves, from each constructor and from a number standing for a constant curve
        "f + ratency(2, 3)",
        "f + ratency(2, inf)",
        "f + bucket(1, 2)",
        "f + affine(2, 3)",
        "f + affine(2, -inf)",
        "f + step(1, 4)",
        "f + stair(1, 2, 3)",
        "f + delay(5)",
        "f + zero",
        "f + epsilon",
        "f + uaf([(0, 3)] ](0, 3) 2 (+inf, +inf)[)",
        "f + upp([(0, 0)] ](0, 0) 0 (1, 0)[, period([(1, 0)] ](1, 3) 0 (3, 3)[), 3, 2)",
        "f /\\ 3",
        "3 /\\ f",
        "f \\/ 3",
        "3 \\/ f",
        "2 / f",
        "f + (2 comp f)",
        "2 comp 3",
        "f + (f comp 3)",
        "-(-(3)) + f",
        // numbers, with a negated number literal below the root
        "n + -(3)",
        "n + -(-(3))"
    };

    /// <summary>
    /// Checks that only the assigned variable and the variables it reads carry a name: after <c>f</c> and <c>n</c> are assigned, every named node below <c>x</c> in <c>x := rightHandSide</c> is one of them, at its first generation.
    /// </summary>
    [Theory]
    [MemberData(nameof(RightHandSides))]
    public void AssignmentNamesOnlyVariables(string rightHandSide)
    {
        var program = Program.FromText($"f := ratency(1, 1)\nn := 2\nx := {rightHandSide}");
        Assert.Empty(program.Errors);
        var state = new State();
        foreach (var statement in program.Statements)
            statement.ExecuteToFormattable(state);

        var x = state.GetVariable("x");
        Assert.Equal("x", x.Name);
        Assert.Equal(1, x.Generation);

        var variables = new HashSet<string> { "f", "n" };
        var pending = new Stack<IExpression>(x.Children);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (!string.IsNullOrEmpty(node.Name))
            {
                Assert.Contains(node.Name, variables);
                Assert.Equal(1, node.Generation);
            }
            foreach (var child in node.Children)
                pending.Push(child);
        }
    }
}
