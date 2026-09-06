namespace Unipi.Nancy.Playground.MppgParser.Statements;

/// <summary>
/// The options of a plot command, i.e. what to draw it over and where to write it.
/// </summary>
public record PlotSettings
{
    /// <summary>
    /// The graph title.
    /// </summary>
    public ComputableString Title { get; init; } = new();

    /// <summary>
    /// Range for the x-axis, resolved against the state when the plot is executed: either bound can be a variable, not only a literal.
    /// </summary>
    public (Expression Left, Expression Right)? XLimit { get; init; } = null;

    /// <summary>
    /// Range for the y-axis, resolved against the state when the plot is executed: either bound can be a variable, not only a literal.
    /// </summary>
    public (Expression Left, Expression Right)? YLimit { get; init; } = null;

    /// <summary>
    /// Label for the x-axis.
    /// </summary>
    public ComputableString XLabel { get; init; } = new();

    /// <summary>
    /// Label for the y-axis.
    /// </summary>
    public ComputableString YLabel { get; init; } = new();

    /// <summary>
    /// Name of the file to save the plot to.
    /// Its extension depends on the plot command used, i.e. .png for <c>plot</c> and .tikz for <c>plotTikz</c>.
    /// </summary>
    public string OutPath { get; init; } = string.Empty;

    /// <summary>
    /// If false, removes the grid from the plot.
    /// </summary>
    public bool ShowGrid { get; init; } = true;

    /// <summary>
    /// If false, remove the background from the plot.
    /// </summary>
    public bool ShowBackground { get; init; } = true;

    /// <summary>
    /// If false, the plot is NOT shown in a GUI.
    /// If true, the GUI used depends on the plot rendering used.
    /// </summary>
    public bool? ShowInGui { get; init; } = null;

    /// <summary>
    /// If false, every curve is drawn solid, instead of cycling a line style alongside the colour.
    /// </summary>
    public bool UseLineStyles { get; init; } = true;

    /// <summary>
    /// The line styles to cycle, or null to keep the default cycle of the backend.
    /// </summary>
    public IReadOnlyList<Nancy.Plots.PlotLineStyle>? LineStyles { get; init; } = null;
}