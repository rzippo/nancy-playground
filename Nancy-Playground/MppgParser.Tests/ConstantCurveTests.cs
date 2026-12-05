namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Checks the constant curve that a number stands for beside a curve: it has the number's value at every t, 0 included, infinities alike.
/// </summary>
/// <remarks>
/// <c>f := bucket(1, 2)</c>, so <c>f(1) = 3</c>.
/// </remarks>
public class ConstantCurveTests
{
    /// <summary>
    /// Statements after the declaration of <c>f</c>, whose last one is an assertion that holds.
    /// </summary>
    public static TheoryData<string> HoldingAssertions => new()
    {
        "assert(f >= -inf)",
        "assert(-inf <= f)",
        "assert(f <= +inf)",
        "g := f /\\ -inf\nassert(g(1) = -inf)",
        "g := f \\/ -inf\nassert(g(1) = 3)",
        "g := f /\\ +inf\nassert(g(1) = 3)",
        "g := f \\/ +inf\nassert(g(1) = +inf)"
    };

    /// <summary>
    /// Checks that an assertion comparing <c>f</c> with an infinite number, or sampling a minimum or a maximum of <c>f</c> with one, holds.
    /// </summary>
    [Theory]
    [MemberData(nameof(HoldingAssertions))]
    public void InfiniteNumbersStandForInfiniteConstantCurves(string statements)
    {
        var program = Program.FromText($"f := bucket(1, 2)\n{statements}");

        Assert.Empty(program.Errors);
        Assert.Equal("true", program.ExecuteToStringOutput().Last());
    }
}
