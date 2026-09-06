using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Tests that a string option of a plot takes the two words the yes/no options are written with.
/// </summary>
/// <remarks>
/// <c>plotOption</c> spells the yes/no values as the literals <c>"no"</c> and <c>"yes"</c>, so ANTLR mints an implicit token for each, and those two texts stopped reaching <c>STRING_LITERAL</c> anywhere in the grammar.
/// They are ordinary strings in every other position, so a file named <c>yes</c> and a title of <c>no</c> have to parse.
/// </remarks>
public class PlotStringOptionParsing
{
    private static State StateWithFunction()
    {
        var state = new State();
        state.Add("f", Unipi.Nancy.Expressions.Expressions.FromCurve(new RateLatencyServiceCurve(1, 3), "f"));
        return state;
    }

    [Theory]
    [InlineData("plot(f, out = \"yes\")", "yes.png")]
    [InlineData("plot(f, out = \"no\")", "no.png")]
    [InlineData("plotTikz(f, out = \"yes\")", "yes.tikz")]
    public void OutOptionTakesTheYesNoWordsAsAName(string line, string expectedOutPath)
    {
        var statement = Statement.FromLine(line, StateWithFunction());

        var plot = Assert.IsAssignableFrom<PlotCommand>(statement);
        Assert.Equal(expectedOutPath, plot.Settings.OutPath);
    }

    [Theory]
    [InlineData("plot(f, title = \"yes\")", "yes")]
    [InlineData("plot(f, title = \"no\")", "no")]
    [InlineData("plot(f, main = \"no\")", "no")]
    public void TitleOptionTakesTheYesNoWordsAsText(string line, string expectedTitle)
    {
        var statement = Statement.FromLine(line, StateWithFunction());

        var plot = Assert.IsAssignableFrom<PlotCommand>(statement);
        Assert.Equal(expectedTitle, plot.Settings.Title.Compute(StateWithFunction()));
    }

    /// <summary>
    /// The yes/no options keep their own two values, which is what mints the tokens in the first place.
    /// </summary>
    [Theory]
    [InlineData("plot(f, gui = \"no\")", false)]
    [InlineData("plot(f, gui = \"yes\")", true)]
    public void YesNoOptionStillTakesItsOwnValues(string line, bool expected)
    {
        var statement = Statement.FromLine(line, StateWithFunction());

        var plot = Assert.IsAssignableFrom<PlotCommand>(statement);
        Assert.Equal(expected, plot.Settings.ShowInGui);
    }
}
