using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Plots;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Tests the <c>styles</c> option of a plot, which says whether to cycle a line style alongside the colour, and which cycle to use.
/// </summary>
public class PlotStylesParsing
{
    private static State StateWithFunction()
    {
        var state = new State();
        state.Add("f", Unipi.Nancy.Expressions.Expressions.FromCurve(new RateLatencyServiceCurve(1, 3), "f"));
        return state;
    }

    private static Statements.PlotSettings SettingsOf(string line)
    {
        var statement = Statement.FromLine(line, StateWithFunction());
        return Assert.IsAssignableFrom<PlotCommand>(statement).Settings;
    }

    /// <summary>
    /// Cycling is on unless asked otherwise, which is the default of both backends.
    /// </summary>
    [Fact]
    public void WithoutStylesOption_CyclingIsOnWithTheDefaultCycle()
    {
        var settings = SettingsOf("plot(f)");

        Assert.True(settings.UseLineStyles);
        Assert.Null(settings.LineStyles);
    }

    [Theory]
    [InlineData("plot(f, styles = \"yes\")")]
    [InlineData("plotTikz(f, styles = \"yes\")")]
    public void StylesYes_KeepsTheDefaultCycle(string line)
    {
        var settings = SettingsOf(line);

        Assert.True(settings.UseLineStyles);
        Assert.Null(settings.LineStyles);
    }

    [Theory]
    [InlineData("plot(f, styles = \"no\")")]
    [InlineData("plotTikz(f, styles = \"no\")")]
    public void StylesNo_DrawsEveryCurveSolid(string line)
    {
        var settings = SettingsOf(line);

        Assert.False(settings.UseLineStyles);
        Assert.Null(settings.LineStyles);
    }

    [Theory]
    // the six spellings, and that a cycle of one is a cycle
    [InlineData("solid", new[] { PlotLineStyle.Solid })]
    [InlineData("solid,dashed", new[] { PlotLineStyle.Solid, PlotLineStyle.Dashed })]
    [InlineData("dotted,dashdotted", new[] { PlotLineStyle.Dotted, PlotLineStyle.DashDotted })]
    [InlineData("denselydashed,denselydotted", new[] { PlotLineStyle.DenselyDashed, PlotLineStyle.DenselyDotted })]
    // case and the spaces around a comma are not part of the name
    [InlineData("Solid, DASHED", new[] { PlotLineStyle.Solid, PlotLineStyle.Dashed })]
    public void StylesNamesACycle(string value, PlotLineStyle[] expected)
    {
        var settings = SettingsOf($"plot(f, styles = \"{value}\")");

        Assert.True(settings.UseLineStyles);
        Assert.Equal(expected, settings.LineStyles);
    }

    /// <summary>
    /// A value that is neither of the two words nor a cycle is refused, naming what it could have been.
    /// </summary>
    [Theory]
    [InlineData("wobbly")]
    [InlineData("solid,wobbly")]
    [InlineData("solid,")]
    [InlineData("")]
    public void StylesRefusesAValueThatNamesNoCycle(string value)
    {
        var error = Assert.ThrowsAny<Exception>(
            () => SettingsOf($"plot(f, styles = \"{value}\")"));

        Assert.Contains("styles", error.Message);
        Assert.Contains("solid", error.Message);
    }
}
