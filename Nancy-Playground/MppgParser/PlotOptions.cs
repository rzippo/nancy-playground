namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// The options <c>plot</c> and <c>plotTikz</c> take, and the kind of value each one is written with.
/// </summary>
/// <remarks>
/// One list drives the grammar's contextual keyword check and the message written for an option given
/// the wrong kind of value, so an option added here needs no other registration.
/// They are contextual keywords: recognized as options only inside a plot argument list, and lexed as
/// IDENTIFIER everywhere else, so they stay available as variable names.
/// </remarks>
public static class PlotOptions
{
    /// <summary>
    /// The kind of value an option is written with, which is what each alternative of <c>plotOption</c> matches.
    /// </summary>
    public enum ValueKind
    {
        /// <summary>A string, or an expression that builds one.</summary>
        String,
        /// <summary>An interval between square brackets, as <c>[0, 10]</c>.</summary>
        Interval,
        /// <summary>One of the two literals <c>"yes"</c> and <c>"no"</c>.</summary>
        YesNo
    }

    private static readonly IReadOnlyDictionary<string, ValueKind> ByName =
        new Dictionary<string, ValueKind>(StringComparer.Ordinal)
        {
            ["main"] = ValueKind.String,
            ["title"] = ValueKind.String,
            ["xlab"] = ValueKind.String,
            ["ylab"] = ValueKind.String,
            ["out"] = ValueKind.String,
            // a string rather than a yes/no option: it takes a cycle of style names as well as the two words
            ["styles"] = ValueKind.String,
            ["xlim"] = ValueKind.Interval,
            ["ylim"] = ValueKind.Interval,
            ["grid"] = ValueKind.YesNo,
            ["bg"] = ValueKind.YesNo,
            ["gui"] = ValueKind.YesNo
        };

    /// <summary>
    /// The kind of value <paramref name="name"/> is written with, or null where it is not an option of a plot.
    /// </summary>
    public static ValueKind? KindOf(string name) => ByName.TryGetValue(name, out var kind) ? kind : null;

    /// <summary>
    /// Whether <paramref name="name"/> is an option of a plot, of any kind.
    /// </summary>
    public static bool IsOptionName(string name) => ByName.ContainsKey(name);

    /// <summary>
    /// Whether <paramref name="name"/> is an option written with a string.
    /// </summary>
    public static bool IsStringOption(string name) => KindOf(name) == ValueKind.String;

    /// <summary>
    /// Whether <paramref name="name"/> is an option written with an interval.
    /// </summary>
    public static bool IsIntervalOption(string name) => KindOf(name) == ValueKind.Interval;

    /// <summary>
    /// Whether <paramref name="name"/> is an option written with <c>"yes"</c> or <c>"no"</c>.
    /// </summary>
    public static bool IsYesNoOption(string name) => KindOf(name) == ValueKind.YesNo;
}
