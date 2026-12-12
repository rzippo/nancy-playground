using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using ExpressionFactory = Unipi.Nancy.Expressions.Expressions;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Checks that each variable name counts its successful assignments from generation one.
/// Expressions that use an earlier assignment must retain that assignment's generation and value.
/// </summary>
public class BindingGenerations
{
    /// <summary>
    /// Numbers assigned twice to the same variable.
    /// </summary>
    public static TheoryData<int> NumberValues => new() { 1, 7 };

    /// <summary>
    /// Rate and latency pairs for curves assigned twice to the same variable.
    /// </summary>
    public static TheoryData<int, int> RateLatencyParameters => new()
    {
        { 2, 3 },
        { 4, 5 }
    };

    /// <summary>
    /// Whether assignments compute immediately and whether evaluation clears eligible operand caches.
    /// </summary>
    public static TheoryData<bool, bool> EvaluationAndCachePolicies => new()
    {
        { false, false },
        { false, true },
        { true, false },
        { true, true }
    };

    /// <summary>
    /// Checks that assigning the same number twice produces generations one and two for the destination variable.
    /// The supplied expression keeps its own generation, which does not determine the destination's count.
    /// </summary>
    [Theory]
    [MemberData(nameof(NumberValues))]
    public void EqualNumberAssignmentsHaveDistinctGenerations(int value)
    {
        var state = new State();
        var input = ExpressionFactory.FromRational(value).WithGeneration(73);
        state.StoreVariable("x", input);
        var first = state.GetNumberVariable("x");
        state.StoreVariable("x", input);
        var second = state.GetNumberVariable("x");

        Assert.Equal(1, first.Generation);
        Assert.Equal(2, second.Generation);
        Assert.Equal(first.Compute(), second.Compute());
        Assert.Equal(73, input.Generation);
        Assert.Single(state.GetVariableNames());
    }

    /// <summary>
    /// Checks that assigning the same curve twice produces generations one and two without discarding its cached value.
    /// The supplied expression keeps its own generation, which does not determine the destination's count.
    /// </summary>
    [Theory]
    [MemberData(nameof(RateLatencyParameters))]
    public void EqualFunctionAssignmentsHaveDistinctGenerations(int rate, int latency)
    {
        var state = new State();
        var input = ExpressionFactory.FromCurve(new RateLatencyServiceCurve(rate, latency)).WithGeneration(73);
        var computed = input.Compute();
        state.StoreVariable("f", input);
        var first = state.GetFunctionVariable("f");
        state.StoreVariable("f", input);
        var second = state.GetFunctionVariable("f");

        Assert.Equal(1, first.Generation);
        Assert.Equal(2, second.Generation);
        Assert.True(second.IsComputed);
        Assert.Same(computed, second.Compute());
        Assert.Equal(73, input.Generation);
        Assert.Single(state.GetVariableNames());
    }

    /// <summary>
    /// Checks that a rejected duplicate number declaration leaves the original assignment intact.
    /// The next successful assignment must receive generation two, without a gap.
    /// </summary>
    [Fact]
    public void RejectedNumberStoreDoesNotAdvanceTheGeneration()
    {
        var state = new State();
        var value = ExpressionFactory.FromRational(1);
        state.Add("x", value);
        var first = state.GetNumberVariable("x");
        Assert.Throws<InvalidOperationException>(() => state.Add("x", value));
        Assert.Same(first, state.GetNumberVariable("x"));
        state.StoreVariable("x", value);
        Assert.Equal(2, state.GetNumberVariable("x").Generation);
    }

    /// <summary>
    /// Checks that a rejected duplicate function declaration leaves the original assignment intact.
    /// The next successful assignment must receive generation two, without a gap.
    /// </summary>
    [Fact]
    public void RejectedFunctionStoreDoesNotAdvanceTheGeneration()
    {
        var state = new State();
        var value = ExpressionFactory.FromCurve(Curve.Zero());
        state.Add("f", value);
        var first = state.GetFunctionVariable("f");
        Assert.Throws<InvalidOperationException>(() => state.Add("f", value));
        Assert.Same(first, state.GetFunctionVariable("f"));
        state.StoreVariable("f", value);
        Assert.Equal(2, state.GetFunctionVariable("f").Generation);
    }

    /// <summary>Lists the flags that allow a binding to change type.</summary>
    public static TheoryData<bool, bool> TypeChanges => new() { { false, true }, { true, false } };

    /// <summary>
    /// Checks that replacing a number with a function and then a number counts assignments to the same name.
    /// Changing the variable's type must not restart its generation count.
    /// </summary>
    [Theory]
    [MemberData(nameof(TypeChanges))]
    public void ChangingTypeContinuesTheNamesGeneration(bool overwrite, bool changeType)
    {
        var state = new State();
        state.StoreVariable("x", ExpressionFactory.FromRational(1));
        var originalNumber = state.GetNumberVariable("x");
        Assert.Throws<InvalidOperationException>(() => state.StoreVariable("x", ExpressionFactory.FromCurve(Curve.Zero()), false, false));
        Assert.Same(originalNumber, state.GetNumberVariable("x"));
        Assert.Equal(1, originalNumber.Generation);
        state.StoreVariable("x", ExpressionFactory.FromCurve(Curve.Zero()), overwrite, changeType);
        Assert.Equal(2, state.GetFunctionVariable("x").Generation);
        var originalFunction = state.GetFunctionVariable("x");
        Assert.Throws<InvalidOperationException>(() => state.StoreVariable("x", ExpressionFactory.FromRational(1), false, false));
        Assert.Same(originalFunction, state.GetFunctionVariable("x"));
        Assert.Equal(2, originalFunction.Generation);
        state.StoreVariable("x", ExpressionFactory.FromRational(1), overwrite, changeType);
        Assert.Equal(3, state.GetNumberVariable("x").Generation);
        Assert.Single(state.GetVariableNames());
    }

    /// <summary>
    /// Checks that y := x + 1 retains x's first assignment after x changes from 1 to 9.
    /// The final assertion must still obtain y = 2, whether assignments compute immediately or wait until the assertion.
    /// Both explicit cache policies must preserve the operand's generation and value.
    /// </summary>
    [Theory]
    [MemberData(nameof(EvaluationAndCachePolicies))]
    public void NumberDependencyKeepsTheOriginalOperandGeneration(bool immediate, bool clearing)
    {
        var program = Program.FromText("x := 1\ny := x + 1\nx := 9\nassert(y = 2)");
        Assert.Empty(program.Errors);
        var state = new State
        {
            CacheSettings = new CacheSettings
            {
                ClearOperandsWhenComputed = clearing,
                CheapCacheElementThreshold = 0
            }
        };
        var first = ((Assignment)program.Statements[0]).ExecuteToFormattable(state, immediate);
        var original = state.GetNumberVariable("x");
        ((Assignment)program.Statements[1]).ExecuteToFormattable(state, immediate);
        var next = ((Assignment)program.Statements[2]).ExecuteToFormattable(state, immediate);
        var result = (AssertionOutput)program.Statements[3].ExecuteToFormattable(state);

        Assert.Equal(1, first.Generation);
        Assert.Equal(2, next.Generation);
        var sum = Assert.IsType<RationalAdditionExpression>(state.GetNumberVariable("y"));
        Assert.Contains(sum.Operands, operand => ReferenceEquals(operand, original));
        Assert.Equal(1, original.Generation);
        Assert.Equal(2, state.GetNumberVariable("x").Generation);
        Assert.True(result.Result);
    }

    /// <summary>
    /// Checks that y := -x keeps x's first assignment as the operand of the negation after x changes from 2 to 3.
    /// The final assertion must still obtain y = -2, whether assignments compute immediately or wait until the assertion.
    /// Both explicit cache policies must preserve the operand's generation and value.
    /// </summary>
    [Theory]
    [MemberData(nameof(EvaluationAndCachePolicies))]
    public void NumberNegationKeepsTheOriginalOperandGeneration(bool immediate, bool clearing)
    {
        var program = Program.FromText("x := 2\ny := -x\nx := 3\nassert(y = -2)");
        Assert.Empty(program.Errors);
        var state = new State
        {
            CacheSettings = new CacheSettings
            {
                ClearOperandsWhenComputed = clearing,
                CheapCacheElementThreshold = 0
            }
        };
        var first = ((Assignment)program.Statements[0]).ExecuteToFormattable(state, immediate);
        var original = state.GetNumberVariable("x");
        ((Assignment)program.Statements[1]).ExecuteToFormattable(state, immediate);
        var next = ((Assignment)program.Statements[2]).ExecuteToFormattable(state, immediate);
        var result = (AssertionOutput)program.Statements[3].ExecuteToFormattable(state);

        Assert.Equal(1, first.Generation);
        Assert.Equal(2, next.Generation);
        var negation = Assert.IsType<NegateRationalExpression>(state.GetNumberVariable("y"));
        Assert.Same(original, negation.Operand);
        Assert.Equal(1, original.Generation);
        Assert.Equal(2, state.GetNumberVariable("x").Generation);
        Assert.True(result.Result);
    }

    /// <summary>
    /// Checks that g := f + bucket(3, 4) retains f's first assignment after f changes to a different curve.
    /// The final assertion must still obtain g = bucket(4, 6), whether assignments compute immediately or wait until the assertion.
    /// Both explicit cache policies must preserve the operand's generation and value.
    /// </summary>
    [Theory]
    [MemberData(nameof(EvaluationAndCachePolicies))]
    public void FunctionDependencyKeepsTheOriginalOperandGeneration(bool immediate, bool clearing)
    {
        var program = Program.FromText("f := bucket(1, 2)\ng := f + bucket(3, 4)\nf := bucket(9, 10)\nassert(g = bucket(4, 6))");
        Assert.Empty(program.Errors);
        var state = new State
        {
            CacheSettings = new CacheSettings
            {
                ClearOperandsWhenComputed = clearing,
                CheapCacheElementThreshold = 0
            }
        };
        var first = ((Assignment)program.Statements[0]).ExecuteToFormattable(state, immediate);
        var original = state.GetFunctionVariable("f");
        ((Assignment)program.Statements[1]).ExecuteToFormattable(state, immediate);
        var next = ((Assignment)program.Statements[2]).ExecuteToFormattable(state, immediate);
        var result = (AssertionOutput)program.Statements[3].ExecuteToFormattable(state);

        Assert.Equal(1, first.Generation);
        Assert.Equal(2, next.Generation);
        var sum = Assert.IsType<AdditionExpression>(state.GetFunctionVariable("g"));
        Assert.Contains(sum.Operands, operand => ReferenceEquals(operand, original));
        Assert.Equal(1, original.Generation);
        Assert.Equal(2, state.GetFunctionVariable("f").Generation);
        Assert.True(result.Result);
    }

    /// <summary>
    /// Checks that y := x reports generation one for y while its right-hand-side expression identifies generation two of x.
    /// Assigning x to y starts y's own count without renaming the expression that the output records as its source.
    /// </summary>
    [Fact]
    public void AliasOutputDistinguishesItsBindingFromItsRightHandSide()
    {
        var program = Program.FromText("x := 1\nx := 2\ny := x");
        Assert.Empty(program.Errors);
        var state = program.ProgramContext.State;
        ((Assignment)program.Statements[0]).ExecuteToFormattable(state, false);
        ((Assignment)program.Statements[1]).ExecuteToFormattable(state, false);
        var original = state.GetNumberVariable("x");
        var output = ((Assignment)program.Statements[2]).ExecuteToFormattable(state, false);

        Assert.Equal("y", output.AssignedVariable);
        Assert.Equal(1, output.Generation);
        Assert.Same(original, output.Expression);
        Assert.Equal("x", output.Expression.Name);
        Assert.Equal(2, output.Expression.Generation);
        Assert.Equal("y", state.GetNumberVariable("y").Name);
        Assert.Equal(1, state.GetNumberVariable("y").Generation);
    }

    /// <summary>
    /// Checks that g := f reports generation one for g while its right-hand-side expression identifies generation two of f.
    /// Assigning f to g starts g's own count without renaming the expression that the output records as its source.
    /// </summary>
    [Fact]
    public void FunctionAliasOutputDistinguishesItsBindingFromItsRightHandSide()
    {
        var program = Program.FromText("f := bucket(1, 2)\nf := bucket(3, 4)\ng := f");
        Assert.Empty(program.Errors);
        var state = program.ProgramContext.State;
        ((Assignment)program.Statements[0]).ExecuteToFormattable(state, false);
        ((Assignment)program.Statements[1]).ExecuteToFormattable(state, false);
        var original = state.GetFunctionVariable("f");
        var output = ((Assignment)program.Statements[2]).ExecuteToFormattable(state, false);

        Assert.Equal("g", output.AssignedVariable);
        Assert.Equal(1, output.Generation);
        Assert.Same(original, output.Expression);
        Assert.Equal("f", output.Expression.Name);
        Assert.Equal(2, output.Expression.Generation);
        Assert.Equal("g", state.GetFunctionVariable("g").Name);
        Assert.Equal(1, state.GetFunctionVariable("g").Generation);
    }

    /// <summary>Checks that a failed curve assignment leaves the original number bound through negation.</summary>
    [Fact]
    public void NegationKeepsTheNumberAfterAFailedCurveAssignment()
    {
        var program = Program.FromText("x := 2\nx := delay(-1)\ny := -x");
        Assert.Empty(program.Errors);
        var state = new State();
        ((Assignment)program.Statements[0]).ExecuteToFormattable(state, false);
        var original = state.GetNumberVariable("x");
        Assert.Throws<InvalidOperationException>(() =>
            ((Assignment)program.Statements[1]).ExecuteToFormattable(state, false));
        ((Assignment)program.Statements[2]).ExecuteToFormattable(state, false);

        var negation = Assert.IsType<NegateRationalExpression>(state.GetNumberVariable("y"));
        Assert.Same(original, negation.Operand);
        Assert.Equal(1, original.Generation);
    }
}
