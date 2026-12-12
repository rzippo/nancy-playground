using Unipi.Nancy.Expressions;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.MinPlusAlgebra;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks sequence elements in curve literals.</summary>
public class SequenceElementParsing
{
    /// <summary>Endpoint brackets and optional slope spellings.</summary>
    public static IEnumerable<object[]> SegmentSpellings =>
        from left in new[] { "[", "]" }
        from right in new[] { "[", "]" }
        from slope in new[] { "", "2", "(2)", "((2))", "(1)+1", "hDev(zero,zero)+2", "(hDev(zero,zero)+2)" }
        select new object[] { left, slope, right };

    /// <summary>Checks that each spelling builds the same rate-latency curve.</summary>
    [Theory]
    [MemberData(nameof(SegmentSpellings))]
    public void SegmentEndsAndSlopesBuildTheCurve(string left, string slope, string right)
    {
        var start = left == "]" ? "[(0,0)]" : "";
        var end = right == "[" ? "[(1,2)]" : "";
        var input = $"uaf({start}{left}(0,0){slope}(1,2){right}{end}](1,2)2(+inf,+inf)[)";

        var actual = Assert.IsAssignableFrom<CurveExpression>(ExpressionParsing.Parse(input, new State()));

        Assert.True(Curve.Equivalent(new RateLatencyServiceCurve(2, 0), actual.Value));
    }

    /// <summary>Checks the values and formatting of computed coordinates and slopes.</summary>
    [Fact]
    public void PointsAndExpressionEndpointsBuildTheCurve()
    {
        const string input = "uaf([(hDev(zero,zero),0)]](0,0)(1+hDev(zero,zero),2)[[(1,2)]](1,2)(2)(+inf,+inf)[)";
        var program = Program.FromText("f := " + input);
        Assert.Empty(program.Errors);

        var actual = Assert.IsAssignableFrom<CurveExpression>(ExpressionParsing.Parse(input, new State()));
        Assert.True(Curve.Equivalent(new RateLatencyServiceCurve(2, 0), actual.Value));
        Assert.Contains("[(hDev(zero, zero), 0)]", program.Statements.Single().Text);
        Assert.Contains("](0, 0) (1 + hDev(zero, zero), 2)[", program.Statements.Single().Text);
        Assert.Contains("](1, 2) (2) (+inf, +inf)[", program.Statements.Single().Text);
    }

    /// <summary>Checks that the diagnostic points at the closing parenthesis after the operator.</summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void AnUnfinishedSlopeNamesTheMissingOperand(DiagnosticParse diagnostics)
    {
        const string source = "f := uaf([(0,0)(1+)(1,2)[)";
        var error = Program.FromText(source, null, diagnostics: diagnostics).Errors.First();
        Assert.Equal("unexpected ')', an expression was expected after '+'", error.Message);
        Assert.Equal(source.IndexOf("+)", StringComparison.Ordinal) + 1, error.Column);
    }

    /// <summary>Sequences ending after the first endpoint.</summary>
    public static IEnumerable<object?[]> UnfinishedElements => DiagnosticParses.Cross(
        new[] { "f := uaf([(0,0)", "f := upp(period([(0,0)" }
            .Select(input => new object[] { input }));

    /// <summary>Checks the diagnostic for a missing element continuation.</summary>
    [Theory]
    [MemberData(nameof(UnfinishedElements))]
    public void AnUnfinishedElementReportsAnIncompleteExpression(string input, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(input, null, diagnostics: diagnostics);
        Assert.Equal("the expression is incomplete", program.Errors.First().Message);
    }

    /// <summary>Malformed segment brackets, coordinates and slopes.</summary>
    public static IEnumerable<object?[]> InvalidSegments => DiagnosticParses.Cross(
        new[]
        {
            "f := uaf([(0,0)2(1,2))",
            "f := uaf([(0,0)2(1 2)[)",
            "f := uaf([(0,0)(2(1,2)[)",
            "f := uaf(](0,0)])",
            "f := uaf([(0,)2(1,2)[)",
            "f := uaf([(0,0)2(1,)[)",
        }.Select(input => new object[] { input }));

    /// <summary>Checks that each malformed segment produces a diagnostic.</summary>
    [Theory]
    [MemberData(nameof(InvalidSegments))]
    public void MalformedSegmentsReportAnError(string input, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(input, null, diagnostics: diagnostics);
        Assert.NotEmpty(program.Errors);
    }
}
