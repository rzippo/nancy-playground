using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Checks how session settings affect retention of unnamed intermediate curve values.
/// </summary>
public class IntermediateValueClearing
{
    private const string Declarations = "f := (bucket(1, 2) + bucket(3, 4)) * ratency(2, 3)\ng := ratency(10, 1)";

    private static Program Run(string program, bool clearing, bool immediateComputeValue)
    {
        var p = Program.FromText(program) with
        {
            ProgramContext = new() { State = new() { CacheSettings = new CacheSettings { ClearOperandsWhenComputed = clearing, CheapCacheElementThreshold = 0 } } }
        };
        Assert.Empty(p.Errors);
        foreach (var statement in p.Statements)
        {
            if (statement is Assignment assignment)
                assignment.ExecuteToFormattable(p.ProgramContext.State, immediateComputeValue);
            else
                statement.ExecuteToFormattable(p.ProgramContext.State);
        }
        return p;
    }

    /// <summary>
    /// The sum that <c>f</c> convolves, an unnamed operand of the variable.
    /// </summary>
    private static CurveExpression SumOperandOfF(Program p)
    {
        var f = Assert.IsAssignableFrom<CurveNAryExpression>(p.ProgramContext.State.GetVariable("f"));
        Assert.True(f.IsComputed);
        return f.Operands.OfType<AdditionExpression>().Single();
    }

    /// <summary>Pairs each clearing policy with the expected cache state of the sum.</summary>
    public static TheoryData<bool, bool> AssignmentCases => new()
    {
        { true, false },
        { false, true }
    };

    /// <summary>Checks retention of the sum when the assignment computes immediately.</summary>
    [Theory]
    [MemberData(nameof(AssignmentCases))]
    public void AnAssignmentComputedAtOnceKeepsItsIntermediateOnlyWithoutClearing(bool clearing, bool intermediateComputed)
    {
        var p = Run(Declarations, clearing, immediateComputeValue: true);

        Assert.Equal(intermediateComputed, SumOperandOfF(p).IsComputed);
    }

    /// <summary>Pairs statements that consume a deferred assignment with the policy and expected cache state.</summary>
    public static TheoryData<string, bool, bool> StatementsComputingALazyVariable => new()
    {
        { "d := hdev(f, g)\nh := g /\\ d", true, false },
        { "d := hdev(f, g)\nh := g /\\ d", false, true },
        { "d := hdev(f, g)\nh := g \\/ d", true, false },
        { "d := hdev(f, g)\nh := g \\/ d", false, true },
        { "d := hdev(f, g)\nh := d /\\ g", true, false },
        { "d := hdev(f, g)\nh := d /\\ g", false, true },
        { "d := hdev(f, g)\nh := d \\/ g", true, false },
        { "d := hdev(f, g)\nh := d \\/ g", false, true },
        // the parse computes the rate, a number over a curve tree
        { "h := ratency(hdev(f, g), 1)", true, false },
        { "h := ratency(hdev(f, g), 1)", false, true },
        { "assert(f >= g)", true, false },
        { "assert(f >= g)", false, true },
        { "plot(f, gui = \"no\")", true, false },
        { "plot(f, gui = \"no\")", false, true },
        { "d := hdev(f, g)\nplot(g, main = \"d=\" + d, gui = \"no\")", true, false },
        { "d := hdev(f, g)\nplot(g, main = \"d=\" + d, gui = \"no\")", false, true },
        { "d := hdev(f, g)\nplot(g, xlim = [0, d], gui = \"no\")", true, false },
        { "d := hdev(f, g)\nplot(g, xlim = [0, d], gui = \"no\")", false, true },
        { "assert(f is finite)", true, false },
        { "assert(f is finite)", false, true },
        { "assert(f is concave)", true, false },
        { "hdev(f, g)", true, false },
        { "hdev(f, g)", false, true },
    };

    /// <summary>Checks retention of the sum after a later statement computes the assignment.</summary>
    [Theory]
    [MemberData(nameof(StatementsComputingALazyVariable))]
    public void ALazyVariableComputedByALaterStatementKeepsItsIntermediateOnlyWithoutClearing(
        string statement, bool clearing, bool intermediateComputed)
    {
        var p = Run($"{Declarations}\n{statement}", clearing, immediateComputeValue: false);

        Assert.Equal(intermediateComputed, SumOperandOfF(p).IsComputed);
    }
}
