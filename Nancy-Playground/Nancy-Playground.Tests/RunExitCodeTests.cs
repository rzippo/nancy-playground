using System.Text;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;
using Unipi.Nancy.Playground.MppgParser;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// The exit code of <c>run</c>, as the contract a caller scripts against: zero when the script ran to its end, one when it did not.
/// </summary>
/// <remarks>
/// Stated here in one place, rather than left to be inferred from the golden cases, which pin it alongside the whole output and are about what a run prints.
/// The two <c>Continue</c> rows are the ones worth reading twice: that mode carries on through failures, so the run does reach its end and the exit code says so, which is what the mode is for.
/// </remarks>
public class RunExitCodeTests
{
    private const string CleanProgram = """
        a := 1
        b := a + 1
        """;

    /// <summary>A statement that cannot be parsed, which recovery steps over.</summary>
    private const string SyntaxErrorProgram = """
        a := 1
        1 = 2
        b := 2
        """;

    /// <summary>A statement that parses and then fails as it runs: <c>stair</c> is given a step length of zero.</summary>
    private const string ExecutionErrorProgram = """
        a := 1
        f := stair(1, 0, 3)
        b := 2
        """;

    [Theory]
    [InlineData("Stop")]
    [InlineData("Continue")]
    public void AScriptThatRunsToItsEndExitsZero(string onError)
        => Assert.Equal(0, RunScript(CleanProgram, onError));

    /// <summary>
    /// A syntax error under <c>Stop</c> abandons the run before anything is executed.
    /// </summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ASyntaxErrorUnderStopExitsOne(DiagnosticParse diagnostics)
        => Assert.Equal(1, RunScript(SyntaxErrorProgram, "Stop", diagnostics));

    /// <summary>
    /// Under <c>Continue</c> the same errors are warnings, and the run reaches its end.
    /// </summary>
    /// <remarks>
    /// Release only: <c>ProgramContext.ExecuteNextStatement</c> rethrows under <c>#if DEBUG</c>, so the failure never becomes an <c>ErrorOutput</c> and the run does not reach this path at all.
    /// </remarks>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ASyntaxErrorUnderContinueExitsZero(DiagnosticParse diagnostics)
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        Assert.Equal(0, RunScript(SyntaxErrorProgram, "Continue", diagnostics));
    }

    /// <summary>
    /// An execution error under <c>Stop</c> abandons the run partway, which used to be reported as success.
    /// </summary>
    /// <remarks>
    /// Release only: <c>ProgramContext.ExecuteNextStatement</c> rethrows under <c>#if DEBUG</c>, so the failure never becomes an <c>ErrorOutput</c> and the run does not reach this path at all.
    /// Both CI workflows build and test in Release, so this is covered there.
    /// </remarks>
    [Fact]
    public void AnExecutionErrorUnderStopExitsOne()
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        Assert.Equal(1, RunScript(ExecutionErrorProgram, "Stop"));
    }

    /// <inheritdoc cref="ASyntaxErrorUnderContinueExitsZero"/>
    [Fact]
    public void AnExecutionErrorUnderContinueExitsZero()
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        Assert.Equal(0, RunScript(ExecutionErrorProgram, "Continue"));
    }

    /// <summary>
    /// The failures that stop a run before it starts share the same exit code, being the same answer to "did the script run".
    /// </summary>
    [Fact]
    public void AMissingInputFileExitsOne()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"nancy-playground-absent-{Guid.NewGuid():N}.mppg");

        Assert.Equal(1, Run(["run", missing, "--deterministic", "--no-welcome"]));
    }

    [Fact]
    public void NoInputFileExitsOne()
        => Assert.Equal(1, Run(["run", string.Empty, "--deterministic", "--no-welcome"]));

    [Fact]
    public void AnUnusableSyntaxVersionOptionExitsOne()
    {
        using var script = TemporaryScript.Create(CleanProgram);

        Assert.Equal(1, Run(
            ["run", script.Path, "--deterministic", "--no-welcome", "--syntax-version", "banana"]));
    }

    /// <summary>An unknown name and a number outside the enum.</summary>
    public static TheoryData<string> InvalidStorageValues => new() { "unknown", "42" };

    [Theory]
    [MemberData(nameof(InvalidStorageValues))]
    public void InvalidExpressionStorageFails(string storage)
    {
        using var script = TemporaryScript.Create(CleanProgram);
        Assert.NotEqual(0, Run(["run", script.Path, "--expression-storage", storage]));
    }

    private static int RunScript(string program, string onError, DiagnosticParse? syntaxErrors = null)
    {
        using var script = TemporaryScript.Create(program);
        string[] parse = syntaxErrors is { } chosen ? ["--syntax-errors", chosen.ToString()] : [];
        return Run(["run", script.Path, "--deterministic", "--no-welcome", "--on-error", onError, .. parse]);
    }

    private static int Run(string[] args)
    {
        var console = new TestConsole();
        console.Profile.Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        console.Profile.Capabilities.Ansi = false;
        console.Profile.Width = int.MaxValue;

        var app = new CommandAppTester(console: console);
        app.Configure(config => config.AddCommand<RunCommand>("run"));

        return app.Run(args).ExitCode;
    }

    private sealed class TemporaryScript : IDisposable
    {
        public string Path { get; }

        private TemporaryScript(string path) => Path = path;

        public static TemporaryScript Create(string text)
        {
            var path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"nancy-playground-exitcode-{Guid.NewGuid():N}.mppg");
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
