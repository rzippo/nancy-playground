using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// What a constructor says about an argument it cannot take, in the terms the syntax uses rather than the ones the library does.
/// </summary>
/// <remarks>
/// These constraints are enforced either way: what changes is who explains them.
/// Left to the library, <c>stair(1, 0, 3)</c> reads <c>b must be > 0</c> — <c>b</c> being a parameter name inside Nancy, not a name in this syntax, so a reader with a variable called <c>b</c> goes and stares at it.
/// The checks are on the arguments only. Whether a sequence is a valid one stays the library's to answer, since restating that here would be duplicating its structure rules, and the two would drift apart the moment either changed.
/// </remarks>
public class ConstructorArgumentMessages
{
    private static string MessageOf(string line)
    {
        var state = new State();
        var statement = Statement.FromLine(line, state);
        var error = Assert.ThrowsAny<Exception>(() => statement.Execute(state));
        return error.Message;
    }

    [Theory]
    // the step length, which the library calls 'b' and refuses at zero or below
    [InlineData("f := stair(1, 0, 3)", "'stair' takes a positive length, but it is 0")]
    [InlineData("f := stair(1, -2, 3)", "'stair' takes a positive length, but it is -2")]
    // the rate and the latency, which the library refuses through the shape of the curve they build
    [InlineData("f := ratency(-1, 2)", "'ratency' takes a non-negative rate, but it is -1")]
    [InlineData("f := ratency(2, -1)", "'ratency' takes a non-negative latency, but it is -1")]
    // the offset of a burst-delay curve
    [InlineData("f := delay(-1)", "'delay' takes a non-negative offset, but it is -1")]
    public void AnArgumentOutsideItsRangeIsNamed(string line, string expected)
        => Assert.Equal(expected, MessageOf(line));

    /// <summary>
    /// An infinite argument was already refused here rather than by the library, but without saying which call or which argument.
    /// </summary>
    [Theory]
    [InlineData("f := ratency(+inf, 2)", "'ratency' takes a finite rate")]
    [InlineData("f := stair(1, +inf, 3)", "'stair' takes a finite length")]
    [InlineData("f := delay(+inf)", "'delay' takes a finite offset")]
    // 'slope' and 'constant' are what syntax.md calls them; the todos item to rename them
    // rate and burst is a documentation change, and the messages follow the documentation
    [InlineData("f := bucket(2, +inf)", "'bucket' takes a finite constant")]
    [InlineData("f := bucket(+inf, 5)", "'bucket' takes a finite slope")]
    [InlineData("f := affine(+inf, 0)", "'affine' takes a finite slope")]
    public void AnInfiniteArgumentIsNamed(string line, string expected)
        => Assert.Equal(expected, MessageOf(line));

    /// <summary>
    /// A latency of infinity is the epsilon curve rather than a mistake, and stays one.
    /// </summary>
    [Fact]
    public void AnInfiniteLatencyIsStillTheEpsilonCurve()
    {
        var state = new State();
        Statement.FromLine("f := ratency(2, +inf)", state).Execute(state);
        Statement.FromLine("g := epsilon", state).Execute(state);

        Assert.Equal("true", Statement.FromLine("assert(f = g)", state).Execute(state));
    }

    /// <summary>
    /// The arguments a constructor does take are unaffected, including the edges of each range.
    /// </summary>
    [Theory]
    [InlineData("f := stair(1, 1/1000, 3)")]
    [InlineData("f := ratency(0, 0)")]
    [InlineData("f := delay(0)")]
    [InlineData("f := bucket(0, 0)")]
    [InlineData("f := affine(-1, 3)")]
    public void AnArgumentInsideItsRangeIsAccepted(string line)
    {
        var state = new State();
        Statement.FromLine(line, state).Execute(state);
    }
}
