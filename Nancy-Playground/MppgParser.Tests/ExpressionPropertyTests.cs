using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks expression getters and value fallbacks for property assertions.</summary>
public class ExpressionPropertyTests
{
    /// <summary>Pairs each property spelling with operands of every applicable kind.</summary>
    public static TheoryData<string, string> Properties
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var (name, property) in AssertProperties.ByName)
            {
                if (property.Applicability != AssertProperties.Applicability.Scalar)
                    cases.Add("bucket(2, 3)", name);
                if (property.Applicability != AssertProperties.Applicability.Function)
                    cases.Add("7/2", name);
            }
            return cases;
        }
    }

    /// <summary>Checks the positive text and negated formatted verdict against the property of the computed value.</summary>
    [Theory]
    [MemberData(nameof(Properties))]
    public void BothOutputsAgreeWithTheValueAndItsNegation(string operand, string name)
    {
        var program = Program.FromText($"assert({operand} is {name})\nassert({operand} is not {name})");
        Assert.Empty(program.Errors);
        var state = new State();
        var positive = Assert.IsType<PropertyAssertion>(program.Statements[0]);
        var negative = Assert.IsType<PropertyAssertion>(program.Statements[1]);
        var actual = positive.Execute(state);
        var output = Assert.IsType<PropertyAssertionOutput>(negative.ExecuteToFormattable(state));
        var (curve, number) = positive.Operand.Compute(state);
        object value = (object?)curve ?? number!.Value;
        var member = positive.Property.NancyMember;
        var expected = (bool)value.GetType().GetProperty(member)!.GetValue(value)!;
        Assert.Equal(expected ? "true" : "false", actual);
        Assert.Equal(!expected, output.Result);
        Assert.Equal(expected ? "false" : "true", output.OutputText);
        if (curve is not null)
            Assert.Equal(typeof(CurveExpression).GetProperty(member) is not null, positive.Property.CurvePredicate is not null);
        else
            Assert.False(positive.Property.CanReadExpression(ExpressionType.Number, false));
    }

    /// <summary>Session policies that allow direct property access on the convolution.</summary>
    public static TheoryData<bool> GetterPolicies => new()
    {
        true,
        false
    };

    /// <summary>Checks that subadditivity leaves the convolution unevaluated and finiteness computes it.</summary>
    [Theory]
    [MemberData(nameof(GetterPolicies))]
    public void BothOutputsLeaveASubadditiveConvolutionUncomputed(bool explicitPolicy)
    {
        var program = Program.FromText("""
            h := bucket(2, 3) * bucket(3, 5)
            assert(h is subadditive)
            assert(h is not subadditive)
            assert(h is finite)
            """);
        Assert.Empty(program.Errors);
        var state = new State { CacheSettings = explicitPolicy ? new CacheSettings { ClearOperandsWhenComputed = false } : null };
        program.Statements[0].Execute(state);
        var h = state.GetFunctionVariable("h");
        Assert.False(h.IsComputed);
        Assert.Equal("true", program.Statements[1].Execute(state));
        Assert.False(h.IsComputed);
        var output = Assert.IsType<PropertyAssertionOutput>(program.Statements[2].ExecuteToFormattable(state));
        Assert.Same(h, output.Operand);
        Assert.False(output.Result);
        Assert.False(h.IsComputed);
        Assert.Equal("true", program.Statements[3].Execute(state));
        Assert.True(h.IsComputed);
    }

    /// <summary>Checks that an arithmetic failure reaches the caller without a reflection wrapper.</summary>
    [Fact]
    public void AComputationInsideAGetterReportsTheArithmeticError()
    {
        var assertion = Assert.Single(Program.FromText("assert(epsilon + affine(0, -inf) is concave)").Statements);
        Assert.Throws<UndeterminedResultException>(() => assertion.Execute(new State()));
    }

    /// <summary>Lists properties with and without a curve expression getter.</summary>
    public static TheoryData<string> NestedPolicyProperties => new()
    {
        "subadditive",
        "finite",
    };

    /// <summary>Checks that an explicit keep-all session retains an intermediate below a node that requests clearing.</summary>
    [Theory]
    [MemberData(nameof(NestedPolicyProperties))]
    public void TheSessionOverridesANestedClearingPolicy(string name)
    {
        var leaf = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "");
        var intermediate = leaf.Negate();
        var nested = intermediate.Negate(settings: new ExpressionSettings
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = true, CheapCacheElementThreshold = 0 }
        });
        var root = nested.Negate();
        var assertion = new PropertyAssertion(new Expression(root), AssertProperties.ByName[name], false);
        assertion.Execute(new State { CacheSettings = new CacheSettings() });
        Assert.True(root.IsComputed);
        Assert.True(intermediate.IsComputed);
    }
}
