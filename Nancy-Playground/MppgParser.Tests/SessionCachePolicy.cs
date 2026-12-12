using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Checks the session's cache policy against node policies, release eligibility and existing caches.
/// </summary>
public class SessionCachePolicy
{
    /// <summary>Combines session and node clearing policies.</summary>
    public static TheoryData<bool, bool> SessionAndNodePolicies => new()
    {
        { false, false },
        { false, true },
        { true, false },
        { true, true }
    };

    /// <summary>Checks that session settings control retention and leave node settings intact.</summary>
    [Theory]
    [MemberData(nameof(SessionAndNodePolicies))]
    public void SessionPolicyControlsRetentionWithoutChangingNodeSettings(bool sessionClears, bool nodeClears)
    {
        var computationSettings = new ComputationSettings { UseParallelism = false };
        var originalComputationSettings = computationSettings with { };
        var nodeSettings = new ExpressionSettings
        {
            ComputationSettings = computationSettings,
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = nodeClears, CheapCacheElementThreshold = 0 }
        };
        var originalNodeSettings = nodeSettings with { };
        var leaf = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "", nodeSettings);
        var intermediate = leaf.Negate(settings: nodeSettings);
        var root = intermediate.Negate(settings: nodeSettings);
        var state = new State
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = sessionClears, CheapCacheElementThreshold = 0 }
        };

        var result = new Expression(root).Compute(state);

        Assert.True(Curve.Equivalent(leaf.Value, Assert.IsAssignableFrom<Curve>(result.function)));
        Assert.Equal(!sessionClears, intermediate.IsComputed);
        Assert.True(root.IsComputed);
        Assert.True(leaf.IsComputed);
        Assert.Same(nodeSettings, leaf.Settings);
        Assert.Same(nodeSettings, intermediate.Settings);
        Assert.Same(nodeSettings, root.Settings);
        Assert.Equal(originalNodeSettings, nodeSettings);
        Assert.Same(computationSettings, root.Settings!.ComputationSettings);
        Assert.Equal(originalComputationSettings, computationSettings);
    }

    /// <summary>Supplies names, thresholds and expected retention for intermediate curves.</summary>
    public static TheoryData<string, int, bool> ProtectedOperands => new()
    {
        { "", 0, false },
        { "variable", 0, true },
        { "", 40, true }
    };

    /// <summary>Checks that naming a curve or making it cheap protects its cached value.</summary>
    [Theory]
    [MemberData(nameof(ProtectedOperands))]
    public void ClearingRetainsNamedAndCheapCurveOperands(string name, int cheapThreshold, bool retained)
    {
        var curve = new RateLatencyServiceCurve(2, 3);
        var leaf = new ConcreteCurveExpression(curve, "");
        var intermediate = leaf.Negate(expressionName: name);
        Assert.InRange(curve.Negate().BaseSequence.Elements.Count, 1, 40);
        var root = intermediate.Negate();
        var state = new State
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = true, CheapCacheElementThreshold = cheapThreshold }
        };

        var result = new Expression(root).Compute(state);

        Assert.True(Curve.Equivalent(curve, Assert.IsAssignableFrom<Curve>(result.function)));
        Assert.Equal(retained, intermediate.IsComputed);
        Assert.True(leaf.IsComputed);
    }

    /// <summary>Checks that clearing preserves intermediate numbers.</summary>
    [Fact]
    public void ClearingRetainsRationalOperandValues()
    {
        var leaf = new RationalNumberExpression(3, "");
        var intermediate = leaf.Negate();
        var root = intermediate.Negate();
        var state = new State
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = true, CheapCacheElementThreshold = 0 }
        };

        var result = new Expression(root).Compute(state);

        Assert.Equal(new Rational(3), result.number);
        Assert.True(intermediate.IsComputed);
        Assert.True(leaf.IsComputed);
    }

    /// <summary>Checks that a cache hit preserves the result and the cached operand.</summary>
    [Fact]
    public void ClearingPolicyReusesAnAlreadyCachedRootWithoutVisitingItsOperands()
    {
        var leaf = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "");
        var intermediate = leaf.Negate();
        var root = intermediate.Negate();
        var cached = root.Compute();
        Assert.True(intermediate.IsComputed);
        var state = new State
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = true, CheapCacheElementThreshold = 0 }
        };

        var result = new Expression(root).Compute(state);

        Assert.Same(cached, result.function);
        Assert.True(intermediate.IsComputed);
    }

    /// <summary>Supplies both node clearing policies.</summary>
    public static TheoryData<bool> NodePolicies => new() { false, true };

    /// <summary>Checks that an unconfigured session follows the node policy.</summary>
    [Theory]
    [MemberData(nameof(NodePolicies))]
    public void AnUnconfiguredSessionUsesTheNodePolicy(bool nodeClears)
    {
        var leaf = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "");
        var intermediate = leaf.Negate();
        var root = intermediate.Negate(settings: new ExpressionSettings
        {
            CacheSettings = new CacheSettings { ClearOperandsWhenComputed = nodeClears, CheapCacheElementThreshold = 0 }
        });

        new Expression(root).Compute(new State());

        Assert.Equal(!nodeClears, intermediate.IsComputed);
    }
}
