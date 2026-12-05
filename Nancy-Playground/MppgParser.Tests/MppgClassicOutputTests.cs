namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The default notation writes a value as the syntax writes it, so that it can be read back, rather
/// than as the C# that builds it.
/// Read through the string output of a program, which is the text a formatter starts from.
/// </summary>
public class MppgClassicOutputTests
{
    /// <summary>
    /// The lines a program writes, the echo of each statement among them, prefixed with "&gt;&gt; ".
    /// </summary>
    private static List<string> Run(string programText)
    {
        var program = Program.FromText(programText);

        Assert.Empty(program.Errors.Select(error => error.ToString(verbose: true)));
        return program.ExecuteToStringOutput().ToList();
    }

    [Theory]
    // a curve with a named constructor is written with it, in the argument order of the syntax
    [InlineData("bucket(2, 5)", "bucket(2, 5)")]
    [InlineData("ratency(1, 3)", "ratency(1, 3)")]
    [InlineData("zero", "zero")]
    [InlineData("epsilon", "epsilon")]
    // a scalar is written as the syntax writes it too
    [InlineData("1/2", "1/2")]
    public void ValueIsWrittenAsTheSyntaxWritesIt(string expression, string expected)
    {
        var output = Run($"x := {expression}\nx");

        Assert.Contains(expected, output);
    }

    [Fact]
    public void SampledValueIsWrittenAsAScalar()
    {
        var output = Run("f := bucket(2, 5)\nf(10)");

        Assert.Contains("25", output);
    }

    /// <summary>
    /// A curve that no constructor names is written as the uaf or upp of its elements, which is the
    /// form the original console prints.
    /// </summary>
    [Fact]
    public void ComputedCurveIsWrittenAsItsElements()
    {
        var output = Run("f := bucket(2, 5)\ng := ratency(1, 3)\nh := f * g\nh");

        Assert.Contains("uaf([(0, 0)] ](0, 0) 0 (3, 0)[ [(3, 0)] ](3, 0) 1 (+inf, +inf)[)", output);
    }

    /// <summary>
    /// What is written parses back to the same value, which is what makes the form worth printing.
    /// </summary>
    [Fact]
    public void WhatIsWrittenParsesBackToTheSameValue()
    {
        var written = Run("h := bucket(2, 5) * ratency(1, 3)\nh")
            .Single(line => line.StartsWith("uaf("));

        var roundTrip = Run($"h := {written}\nassert( h = bucket(2, 5) * ratency(1, 3) )");

        Assert.Contains("true", roundTrip);
    }

    /// <summary>Pairs expressions with their printed spellings.</summary>
    public static TheoryData<string, string> PrintedSpellings => new()
    {
        { "subaddclosure(f * g)", "subaddclosure(f * g)" },
        { "f + g", "f + g" },
        { "hDev(f, g)", "hDev(f, g)" },
        { "f * g / f", "(f * g) / f" },
        { "f + delay(5)", "f + delay(5)" },
    };

    /// <summary>
    /// Checks the operator names and grouping in the printed expression.
    /// </summary>
    [Theory]
    [MemberData(nameof(PrintedSpellings))]
    public void PrintedExpressionUsesTheNamesOfTheSyntax(string expression, string expected)
    {
        var output = Run($"f := bucket(2, 5)\ng := ratency(1, 3)\nh := {expression}\nprintExpression(h)");

        Assert.Contains(expected, output);
    }

    /// <summary>Lists expressions to print and parse again.</summary>
    public static TheoryData<string> RoundTrips => new()
    {
        "f + g",
        "f + delay(5)",
        "f + affine(2, -inf)",
    };

    /// <summary>
    /// What printExpression writes is MPPG, so it parses back to the expression it came from, literal curves included.
    /// </summary>
    [Theory]
    [MemberData(nameof(RoundTrips))]
    public void PrintedExpressionParsesBack(string expression)
    {
        const string declarations = "f := bucket(2, 5)\ng := ratency(1, 3)\n";

        // the echo of each statement is prefixed, so the printed expression is the last bare line
        var printed = Run($"{declarations}h := {expression}\nprintExpression(h)")
            .Last(line => !line.StartsWith(">> ") && line.Length > 0);

        var roundTrip = Run($"{declarations}k := {printed}\nassert( k = {expression} )");

        Assert.Contains("true", roundTrip);
    }

    /// <summary>
    /// An assignment prints the name it assigned, as the original console does.
    /// </summary>
    [Fact]
    public void AssignmentIsWrittenAsTheNameItAssigned()
    {
        var output = Run("f := bucket(2, 5)");

        Assert.Contains("f", output);
    }
}
