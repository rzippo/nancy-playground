using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Comparison assertions, run-mode evaluation and the positions a comparison is refused in.
/// Version gating lives in <see cref="SyntaxVersioning"/> and the emitted code in <see cref="CodeConversion"/>.
/// </summary>
/// <remarks>
/// The fixtures are equal, ordered and crossing: <c>f</c> and <c>e</c> are the same curve, <c>g</c> is strictly above <c>f</c>, and <c>c</c> crosses <c>f</c>.
/// </remarks>
public class ComparisonAssertionTests
{
    private const string Declarations = """
        f := affine(1, 0)
        e := affine(1, 0)
        g := affine(1, 1)
        c := affine(0, 1)
        """;

    public static List<(string assertion, string expected)> ComparisonAssertionCases =
    [
        ("1 > 2", "false"),
        ("1 < 2", "true"),
        ("1 >= 2", "false"),
        ("1 <= 2", "true"),
        ("1 = 2", "false"),
        ("1 != 2", "true"),
        ("f = e", "true"),
        ("f != e", "false"),
        ("f < e", "false"),
        ("f <= e", "true"),
        ("f > e", "false"),
        ("f >= e", "true"),
        ("f < g", "true"),
        ("f <= g", "true"),
        ("f > g", "false"),
        ("f >= g", "false"),
        ("g > f", "true"),
        ("g >= f", "true"),
        ("g < f", "false"),
        ("g <= f", "false"),
        ("f < c", "false"),
        ("f > c", "false"),
        ("f <= c", "false"),
        ("f >= c", "false"),
        ("f = c", "false"),
        ("f != c", "true"),
    ];

    public static IEnumerable<object[]> ComparisonAssertionTestCases =>
        ComparisonAssertionCases.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(ComparisonAssertionTestCases))]
    public void ComparisonAssertionEvaluatesCorrectly(string assertion, string expected)
    {
        var program = Program.FromText($"{Declarations}\nassert({assertion})");

        Assert.Empty(program.Errors);
        Assert.Equal(expected, program.ExecuteToStringOutput().Last());
    }

    /// <summary>Inputs for <see cref="AComparisonIsNotAnExpressionOutsideAssert"/>.</summary>
    public static TheoryData<string> ComparisonOperatorsCases => new()
    {
        "=",
        "!=",
        "<",
        "<=",
        ">",
        ">=",
    };

    /// <summary>Cases from <see cref="ComparisonOperatorsCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> ComparisonOperatorsCasesForEachParse => DiagnosticParses.Cross(ComparisonOperatorsCases);

    /// <summary>
    /// A comparison is an assertion operand, not an expression: outside <c>assert</c> all six are refused, as they are in RTaW.
    /// </summary>
    [Theory]
    [MemberData(nameof(ComparisonOperatorsCasesForEachParse))]
    public void AComparisonIsNotAnExpressionOutsideAssert(string op, DiagnosticParse diagnostics)
    {
        var program = Program.FromText($"x := 1 {op} 2", null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
        Assert.DoesNotContain(program.Statements, s => s is Assignment);
    }
}
