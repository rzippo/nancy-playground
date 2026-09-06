using Unipi.Nancy.Plots;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// The values the <c>styles</c> option of a plot takes, and the line-style cycle each one asks for.
/// </summary>
/// <remarks>
/// One list serves the run-mode visitor and every convert visitor, so a spelling added here needs no other registration.
/// The option is a string rather than a yes/no one because it takes a cycle as well as the two words: <c>styles="yes"</c> and <c>styles="no"</c> are the common cases, and <c>styles="solid,dashed"</c> names the cycle outright.
/// </remarks>
public static class PlotLineStyles
{
    /// <summary>
    /// What a <c>styles</c> value asks for: whether to cycle at all, and the cycle to use where it is named.
    /// </summary>
    /// <param name="UseLineStyles">False for <c>"no"</c>, which draws every curve solid.</param>
    /// <param name="Cycle">The styles to cycle, or null to keep the default cycle of the backend.</param>
    public readonly record struct Choice(bool UseLineStyles, IReadOnlyList<PlotLineStyle>? Cycle);

    private static readonly IReadOnlyDictionary<string, PlotLineStyle> ByName =
        new Dictionary<string, PlotLineStyle>(StringComparer.OrdinalIgnoreCase)
        {
            ["solid"] = PlotLineStyle.Solid,
            ["dashed"] = PlotLineStyle.Dashed,
            ["dotted"] = PlotLineStyle.Dotted,
            ["dashdotted"] = PlotLineStyle.DashDotted,
            ["denselydashed"] = PlotLineStyle.DenselyDashed,
            ["denselydotted"] = PlotLineStyle.DenselyDotted
        };

    /// <summary>
    /// The style names a cycle can be built from, in the order they are documented.
    /// </summary>
    public static IEnumerable<string> Names => ByName.Keys;

    /// <summary>
    /// Reads a <c>styles</c> value, which is <c>"yes"</c>, <c>"no"</c>, or a comma-separated cycle of style names.
    /// </summary>
    /// <returns>True where <paramref name="value"/> is one of those, with <paramref name="choice"/> set.</returns>
    public static bool TryParse(string value, out Choice choice)
    {
        if (string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase))
        {
            choice = new Choice(true, null);
            return true;
        }

        if (string.Equals(value, "no", StringComparison.OrdinalIgnoreCase))
        {
            choice = new Choice(false, null);
            return true;
        }

        var names = value.Split(',', StringSplitOptions.TrimEntries);
        var cycle = new List<PlotLineStyle>(names.Length);
        foreach (var name in names)
        {
            if (name.Length == 0 || !ByName.TryGetValue(name, out var style))
            {
                choice = default;
                return false;
            }
            cycle.Add(style);
        }

        choice = new Choice(true, cycle);
        return true;
    }

    /// <summary>
    /// What to say about a <c>styles</c> value that <see cref="TryParse"/> refused.
    /// </summary>
    public static string Rejects(string value) =>
        $"Invalid value \"{value}\" for the styles option of a plot: "
        + $"it takes \"yes\", \"no\", or a comma-separated cycle of {string.Join(", ", Names)}";
}
