using Spectre.Console;
using System.Text;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// Tests which errors show the line before the offending one, and which show only their own.
/// </summary>
/// <remarks>
/// The excerpt prints the previous line for an error at the start of its line, where the message may be about something that opened earlier.
/// A message that names what is wrong on its own line does not need it, and printing it there reads as an error spanning two lines, since the message names one line number while two are shown in the same colour.
/// The choice belongs to the matcher that wrote the message, which is the only thing that knows whether its wording stands alone.
/// </remarks>
public class SyntaxErrorExcerptTests
{
    /// <summary>
    /// A message naming a token on its own line is shown with that line alone.
    /// </summary>
    [Theory]
    // 'zzz' is not a declared variable, written by the unknown-variable matcher
    [InlineData("a := 1\nb := 2\nzzz", "b := 2", "zzz")]
    // an operation of a later version, written by the keyword-of-a-later-version matcher
    [InlineData(
        "#!syntax version 1.0\nf := bucket(2, 5)\nprintExpression(f)",
        "f := bucket(2, 5)",
        "printExpression(f)")]
    // an assignment written with '=', which lands on the name where it is undeclared and on the '='
    // where it is not, so the same mistake was shown two ways before this
    [InlineData("a := 1\nb = 2", "a := 1", "b = 2")]
    [InlineData("f := bucket(2, 5)\nf = 3", "f := bucket(2, 5)", "f = 3")]
    public void AMessageThatNamesItsOwnLineShowsOnlyThatLine(
        string program, string previousLine, string offendingLine)
    {
        var output = Run(program);

        Assert.Contains(offendingLine, output);
        Assert.DoesNotContain(previousLine, output);
    }

    /// <summary>
    /// A message about a token that cannot open a statement keeps the line before, which is where whatever it was meant to continue was written.
    /// </summary>
    /// <remarks>
    /// This is the default, so it also guards the change above from being widened into every message.
    /// </remarks>
    [Fact]
    public void AMessageAboutHowAStatementOpensKeepsTheLineBefore()
    {
        var output = Run("f := bucket(2, 5)\n)");

        Assert.Contains("a statement cannot start with ')'", output);
        Assert.Contains("f := bucket(2, 5)", output);
    }

    /// <summary>
    /// The printer's own rule, without a parse behind it: the flag alone decides, and nothing else about the error does.
    /// </summary>
    /// <remarks>
    /// The two cases differ in <c>ShowPreviousLine</c> and in nothing else, so neither can pass for another reason.
    /// </remarks>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ThePrinterKeepsTheLineBeforeOnlyWhenTheMessageAsksForIt(
        bool showPreviousLine, bool expectPreviousLine)
    {
        var console = new TestConsole();
        console.Profile.Capabilities.Ansi = false;
        console.Profile.Width = int.MaxValue;

        var error = new MppgParser.SyntaxErrorInfo(
            Line: 2,
            Column: 0,
            Message: "something is wrong",
            Type: MppgParser.SyntaxErrorInfo.ErrorType.Parser,
            OffendingText: "zzz",
            OffendingTokenType: null,
            RuleName: null,
            RuleStack: null,
            Expected: null,
            SourceLine: "zzz",
            PreviousLine: "a := 1",
            ShowPreviousLine: showPreviousLine);

        SyntaxErrorPrinter.PrintSourceExcerpt(console, error, "red");

        Assert.Contains("zzz", console.Output);
        Assert.Equal(expectPreviousLine, console.Output.Contains("a := 1"));
    }

    /// <summary>Pairs text with its width in terminal cells.</summary>
    public static TheoryData<string, int> Widths => new()
    {
        { "😀😀", 4 }, { "𝄞", "𝄞".GetCellWidth() }, { "e\u0301", 1 }, { "\t", 4 }
    };

    /// <summary>Checks that the caret under the invalid character follows the displayed prefix.</summary>
    [Theory]
    [MemberData(nameof(Widths))]
    public void CaretFollowsTheDisplayedText(string text, int width)
    {
        var output = Run($"print(\"{text}\") @");
        var lines = output.ReplaceLineEndings("\n").Split('\n');
        var index = Array.FindIndex(lines, line => line.Contains($"print(\"{text.Replace("\t", "    ")}\") @"));
        Assert.True(index >= 0);
        Assert.Equal("\t   " + new string(' ', 10 + width) + "^", lines[index + 1]);
    }

    private static string Run(string program)
    {
        using var script = TemporaryScript.Create(program);

        var console = new TestConsole();
        console.Profile.Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        console.Profile.Capabilities.Ansi = false;
        console.Profile.Width = int.MaxValue;

        var app = new CommandAppTester(console: console);
        app.Configure(config => config.AddCommand<RunCommand>("run"));
        app.Run(["run", script.Path, "--deterministic", "--no-welcome"]);

        return console.Output;
    }

    private sealed class TemporaryScript : IDisposable
    {
        public string Path { get; }

        private TemporaryScript(string path) => Path = path;

        public static TemporaryScript Create(string text)
        {
            var path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"nancy-playground-excerpt-{Guid.NewGuid():N}.mppg");
            File.WriteAllText(path, text, Encoding.UTF8);
            return new TemporaryScript(path);
        }

        public void Dispose()
        {
            if (File.Exists(Path))
                File.Delete(Path);
        }
    }
}
