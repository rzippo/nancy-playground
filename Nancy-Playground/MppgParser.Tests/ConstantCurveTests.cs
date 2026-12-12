using Newtonsoft.Json;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Playground.MppgParser.Statements;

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

    /// <summary>Each comparison gives the script, whether the number is on the left, its value and the expected verdict.</summary>
    public static TheoryData<string, bool, Rational, bool> Comparisons => new()
    {
        { "assert(bucket(1, 2) >= 1)", false, 1, false },
        { "assert(0 <= bucket(1, 2))", true, 0, true },
        { "assert(bucket(1, 2) <= +inf)", false, Rational.PlusInfinity, true },
        { "assert(-inf <= bucket(1, 2))", true, Rational.MinusInfinity, true }
    };

    /// <summary>Checks the verdict and the constant curve at zero and one after a JSON round trip.</summary>
    [Theory]
    [MemberData(nameof(Comparisons))]
    public void TheComparedConstantSurvivesJsonAtZeroAndAfterIt(
        string script, bool numberOnLeft, Rational expected, bool holds)
    {
        var program = Program.FromText(script);
        Assert.Empty(program.Errors);
        var assertion = Assert.IsType<Assertion>(Assert.Single(program.Statements));
        var output = Assert.IsType<AssertionOutput>(assertion.ExecuteToFormattable(new State()));
        Assert.Equal(holds, output.Result);
        var operand = numberOnLeft ? output.LeftExpression : output.RightExpression;
        var converter = new ExpressionNewtonsoftJsonConverter();
        var json = JsonConvert.SerializeObject(operand, converter);
        var restored = JsonConvert.DeserializeObject<IExpression>(json, converter);
        var copy = Assert.IsAssignableFrom<CurveExpression>(restored).Compute();
        Assert.Equal(expected, copy.ValueAt(0));
        Assert.Equal(expected, copy.ValueAt(1));
    }
}
