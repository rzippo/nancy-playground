using System.Text;
using Spectre.Console;
using Unipi.Nancy.Playground.MppgParser;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Renders a <see cref="SyntaxErrorInfo"/> in the error color of the CLI: the offending line with the offending token highlighted, and a caret underneath.
/// </summary>
internal static class SyntaxErrorPrinter
{
    /// <param name="console">Where to write.</param>
    /// <param name="error">The error to render.</param>
    /// <param name="color">The colour of the message and of the caret.</param>
    /// <param name="verbose">
    /// True for verbose output, meant for debugging.
    /// </param>
    public static void PrintError(IAnsiConsole console, SyntaxErrorInfo error, string color, bool verbose = false)
    {
        console.MarkupLineInterpolated($"[{color}]\t - line {error.Line}:{error.Column} {error.Message}[/]");
        if (error.Hint is not null)
            console.MarkupLineInterpolated($"[{color}]\t   {error.Hint}[/]");
        PrintSourceExcerpt(console, error, color);
        if (verbose)
            PrintDiagnostics(console, error);
    }

    /// <summary>
    /// What the parser said, and the matcher that reworded it, for a message that has to be traced back to what produced it.
    /// </summary>
    private static void PrintDiagnostics(IAnsiConsole console, SyntaxErrorInfo error)
    {
        const string indent = "\t   ";
        if (error.AntlrMessage is { } antlr)
            console.MarkupLineInterpolated($"[grey]{indent}parser: {antlr}[/]");
        if (error.RewrittenBy is { } matcher)
            console.MarkupLineInterpolated($"[grey]{indent}reworded by: {matcher}[/]");
        if (error.RuleStack is { Count: > 0 } stack)
            console.MarkupLineInterpolated($"[grey]{indent}rule: {string.Join(" < ", stack)}[/]");
        else if (error.RuleName is { } rule)
            console.MarkupLineInterpolated($"[grey]{indent}rule: {rule}[/]");
        if (error.Expected is { Count: > 0 } expected)
            console.MarkupLineInterpolated($"[grey]{indent}expected: {string.Join(", ", expected)}[/]");
    }

    public static void PrintSourceExcerpt(IAnsiConsole console, SyntaxErrorInfo error, string color)
    {
        if (error.SourceLine is null)
            return;

        const string indent = "\t   ";
        var column = 0;
        var codePoints = 0;
        foreach (var rune in error.SourceLine.EnumerateRunes())
        {
            if (codePoints++ >= error.Column)
                break;
            column += rune.Utf16SequenceLength;
        }
        var length = Math.Clamp(error.HighlightLength ?? error.OffendingText?.Length ?? 1, 0, error.SourceLine.Length - column);

        // The line before only helps when the error is at the start of its line, where what the message is about may have begun earlier.
        // Whether it helps at all is the matcher's to say, through RewrittenMessage.ShowPreviousLine: a message naming a token on the offending line stands on its own, and the extra line then reads as an error spanning two, the message having named one line number.
        if (error.PreviousLine is not null && error.Column == 0 && error.ShowPreviousLine)
            console.MarkupLine($"[gray]{indent}{EscapeMarkup(error.PreviousLine)}[/]");

        var before = error.SourceLine[..column].Replace("\t", "    ");
        var offending = error.SourceLine.Substring(column, length).Replace("\t", "    ");
        var after = error.SourceLine[(column + length)..].Replace("\t", "    ");

        console.MarkupLine($"[gray]{indent}{EscapeMarkup(before)}[/][{color}]{EscapeMarkup(offending)}[/][gray]{EscapeMarkup(after)}[/]");

        var caret = new string(' ', before.GetCellWidth()) + new string('^', Math.Max(1, offending.GetCellWidth()));
        console.MarkupLine($"[{color}]{indent}{caret}[/]");
    }

    private static string EscapeMarkup(string text) =>
        text.Replace("[", "[[").Replace("]", "]]");
}
