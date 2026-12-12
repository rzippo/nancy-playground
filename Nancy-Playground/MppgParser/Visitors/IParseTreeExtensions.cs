using Antlr4.Runtime.Tree;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

/// <summary>
/// Reads the text back out of a parse tree.
/// </summary>
public static class IParseTreeExtensions
{
    /// <summary>
    /// The text of each leaf under <paramref name="tree"/>, in order, so a rule contributes its tokens one by one.
    /// </summary>
    public static List<string> GetChildText(this IParseTree tree)
    {
        var result = new List<string>();
        AddLeafText(tree, result);
        return result;
    }

    /// <summary>
    /// Appends the text of each leaf under <paramref name="tree"/> to <paramref name="result"/>, in order.
    /// </summary>
    /// <remarks>
    /// Each leaf is appended once, to the one list, so the cost is linear in the size of the tree however deep its leaves are.
    /// </remarks>
    private static void AddLeafText(IParseTree tree, List<string> result)
    {
        if (tree.ChildCount == 0)
            result.Add(tree.GetText());
        else
            for (var i = 0; i < tree.ChildCount; i++)
                AddLeafText(tree.GetChild(i), result);
    }

    /// <summary>
    /// The text of the leaves under <paramref name="tree"/>, joined by <paramref name="separator"/>.
    /// </summary>
    public static string GetJoinedText(this IParseTree tree, string separator = " ")
    {
        return string.Join(separator, GetChildText(tree));
    }

    /// <summary>
    /// True if any of the given statement lines is a <c>plotTikz</c> command,
    /// i.e. the program needs Nancy.Plots.Tikz.
    /// </summary>
    public static bool UsesTikzPlots(
        this IEnumerable<Unipi.MppgParser.Grammar.MppgParser.StatementLineContext> statementLineContexts
    )
    {
        return statementLineContexts
            .Select(line => line.GetChild<Unipi.MppgParser.Grammar.MppgParser.StatementContext>(0))
            .Where(statement => statement is not null)
            .Any(statement => statement.GetChild<Unipi.MppgParser.Grammar.MppgParser.PlotTikzCommandContext>(0) is not null);
    }

    /// <summary>
    /// True if any of the given statement lines is a <c>plot</c> command,
    /// i.e. the program needs Nancy.Plots.ScottPlot.
    /// </summary>
    public static bool UsesImagePlots(
        this IEnumerable<Unipi.MppgParser.Grammar.MppgParser.StatementLineContext> statementLineContexts
    )
    {
        return statementLineContexts
            .Select(line => line.GetChild<Unipi.MppgParser.Grammar.MppgParser.StatementContext>(0))
            .Where(statement => statement is not null)
            .Any(statement => statement.GetChild<Unipi.MppgParser.Grammar.MppgParser.PlotCommandContext>(0) is not null);
    }

    /// <summary>
    /// True if any of the given statement lines is a <c>plot</c> or <c>plotTikz</c> command,
    /// i.e. the program writes plot output and needs file I/O.
    /// </summary>
    public static bool UsesPlots(
        this IEnumerable<Unipi.MppgParser.Grammar.MppgParser.StatementLineContext> statementLineContexts
    )
    {
        return statementLineContexts
            .Select(line => line.GetChild<Unipi.MppgParser.Grammar.MppgParser.StatementContext>(0))
            .Where(statement => statement is not null)
            .Any(statement =>
                statement.GetChild<Unipi.MppgParser.Grammar.MppgParser.PlotCommandContext>(0) is not null ||
                statement.GetChild<Unipi.MppgParser.Grammar.MppgParser.PlotTikzCommandContext>(0) is not null);
    }
}