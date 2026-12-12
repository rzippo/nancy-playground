using System.Text;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;
using Unipi.Nancy.Playground.MppgParser;

namespace Unipi.Nancy.Playground.Cli.Tests;

public class ReleaseErrorHandlingTests
{
    private const string RecoveredSyntaxErrorProgram = """
        a := 1
        1 = 2
        b := 2
        printExpression(b)
        """;

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void StopAbortsBeforeExecutingRecoveredSyntaxErrorStatements(DiagnosticParse diagnostics)
    {
        using var script = TemporaryScript.Create(RecoveredSyntaxErrorProgram);
        var (exitCode, output) = Run(script.Path, "Stop", diagnostics);

        Assert.Equal(1, exitCode);
        Assert.Contains("ERROR! Syntax errors, run aborted:", output);
        Assert.DoesNotContain("printExpression", output);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ContinueFormatsRecoveredSyntaxErrorStatementsInRelease(DiagnosticParse diagnostics)
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        using var script = TemporaryScript.Create(RecoveredSyntaxErrorProgram);
        var (exitCode, output) = Run(script.Path, "Continue", diagnostics);

        Assert.Equal(0, exitCode);
        Assert.Contains("WARNING! Syntax errors:", output);
        Assert.Contains("Syntax error:", output);
        // the offending line is shown twice: among the errors of the program, and again at the statement
        Assert.Equal(2, output.Split("1 = 2").Length - 1);
        // the statements after the bad one are executed
        Assert.Contains("b = 2", output);
    }

    /// <summary>
    /// A program whose second statement fails while it runs, rather than while it parses: <c>stair</c> is given a step length of zero.
    /// </summary>
    private const string ExecutionErrorProgram = """
        a := 1
        f := stair(1, 0, 3)
        printExpression(a)
        """;

    /// <summary>
    /// An execution error under <c>Stop</c> abandons the run, so the exit code has to say the script did not run, as it already does for a syntax error.
    /// </summary>
    [Fact]
    public void StopExitsNonZeroOnAnExecutionError()
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        using var script = TemporaryScript.Create(ExecutionErrorProgram);
        var (exitCode, output) = Run(script.Path, "Stop");

        Assert.Equal(1, exitCode);
        Assert.Contains("Execution error", output);
        // the run was abandoned at the failing statement, so what follows it never ran
        Assert.DoesNotContain("printExpression", output);
    }

    /// <summary>
    /// <c>Continue</c> keeps the exit code at zero, as it already does for a recovered syntax error: it is the mode that says to carry on through failures, and the run does complete.
    /// </summary>
    /// <remarks>
    /// Pinned so that the fix for <c>Stop</c> is not quietly widened into a change of what <c>Continue</c> reports.
    /// </remarks>
    [Fact]
    public void ContinueKeepsExitZeroOnAnExecutionError()
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        using var script = TemporaryScript.Create(ExecutionErrorProgram);
        var (exitCode, output) = Run(script.Path, "Continue");

        Assert.Equal(0, exitCode);
        Assert.Contains("Execution error", output);
        // the statements after the failing one are executed
        Assert.Contains("printExpression", output);
    }

    /// <summary>
    /// An execution error names the line it happened on, as a syntax error has always done.
    /// </summary>
    /// <remarks>
    /// Without it the message floats free of the script: the statement echo above it is what ties the two together, and the echo is absent in two of the three output modes and under <c>--echo false</c>.
    /// It matters more now that an abandoned run exits nonzero, since what fails in a long script has to be findable.
    /// Release only, <c>ProgramContext.ExecuteNextStatement</c> rethrowing under <c>#if DEBUG</c> so no failure becomes an <c>ErrorOutput</c> at all.
    /// </remarks>
    [Fact]
    public void AnExecutionErrorNamesItsLine()
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        using var script = TemporaryScript.Create(ExecutionErrorProgram);
        var (_, output) = Run(script.Path, "Stop");

        // the failing statement is the second of the three
        Assert.Contains("Execution error, line 2:", output);
    }

    private static (int ExitCode, string Output) Run(string path, string onError, DiagnosticParse? syntaxErrors = null)
    {
        var console = new TestConsole();
        console.Profile.Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        console.Profile.Capabilities.Ansi = false;
        console.Profile.Width = int.MaxValue;

        var app = new CommandAppTester(console: console);
        app.Configure(config =>
        {
            config.AddCommand<RunCommand>("run");
        });

        string[] parse = syntaxErrors is { } chosen ? ["--syntax-errors", chosen.ToString()] : [];
        var result = app.Run([
            "run",
            path,
            "--deterministic",
            "--no-welcome",
            "--output-mode",
            "NancyNew",
            "--run-mode",
            "PerStatement",
            "--on-error",
            onError,
            .. parse
        ]);

        return (result.ExitCode, console.Output);
    }

    private sealed class TemporaryScript : IDisposable
    {
        public string Path { get; }

        private TemporaryScript(string path)
        {
            Path = path;
        }

        public static TemporaryScript Create(string text)
        {
            var path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"nancy-playground-{Guid.NewGuid():N}.mppg");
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
