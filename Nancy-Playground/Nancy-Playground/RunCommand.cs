using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Spectre.Console;
using Spectre.Console.Cli;
using Unipi.Nancy.Playground.Cli.Plots;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Statements.Formatters;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Specifies where plot output files should be saved.
/// </summary>
public enum PlotRootMode
{
    /// <summary>Save plots in the same directory as the MPPG script file.</summary>
    ScriptDirectory,

    /// <summary>Save plots in the current working directory.</summary>
    CurrentDirectory,

    /// <summary>Save plots in a manually specified directory.</summary>
    Custom,
}

/// <summary>
/// The <c>run</c> command, which runs an MPPG program from start to end.
/// </summary>
public class RunCommand : Command<RunCommand.Settings>
{
    private IAnsiConsole Console {get; init;} = AnsiConsole.Console;

    /// <summary>
    /// The options of the <c>run</c> command.
    /// </summary>
    public sealed class Settings : EvaluationCommandSettings
    {
        /// <summary>
        /// The program to run.
        /// </summary>
        [Description("Path to the .mppg file to run")]
        [CommandArgument(0, "<file>")]
        public string MppgFile { get; init; } = string.Empty;

        /// <summary>How the parser keeps expressions until the statement is executed.</summary>
        [CommandOption("--expression-storage")]
        [Description("Use Spans (default) to reparse expressions when needed or Trees to keep their syntax trees in memory.")]
        public MppgParser.ExpressionStorage ExpressionStorage { get; init; } = MppgParser.ExpressionStorage.Spans;

        /// <summary>
        /// True to make the output repeatable, which leaves out the preamble and the timings.
        /// </summary>
        [Description("If enabled, makes the output deterministic, removing preamble and time measurements. Useful to implement tests.")]
        [CommandOption("--deterministic")]
        public bool Deterministic { get; init; } = false;

        /// <summary>
        /// Where the plots of the program are written, chosen among the modes rather than as a path.
        /// </summary>
        [Description("Where to save plot output files. Options: ScriptDirectory (default), CurrentDirectory, or Custom. If --plots-root is specified, this defaults to Custom and must not be anything else.")]
        [CommandOption("--plots-root-mode")]
        public PlotRootMode? PlotsRootMode { get; init; }

        /// <summary>
        /// The directory the plots are written to, where the mode calls for one.
        /// </summary>
        [Description("Explicit directory for saving plot files. If specified, --plots-root-mode is assumed to be Custom.")]
        [CommandOption("--plots-root")]
        public string? PlotsRoot { get; init; }

        /// <summary>
        /// Whether the run also writes a trace of its computations, and where; without a path, the trace is written next to the script.
        /// </summary>
        [Description("Also writes the computations of the run as a JSON Lines trace, to the given path, relative to the current directory, or, without one, to <script>.trace.jsonl in the script's directory. Give it after the script, or as --output-trace=<path>. Implies --run-mode PerStatement. See docs/json-trace.md.")]
        [CommandOption("--output-trace [path]")]
        public FlagValue<string> OutputTrace { get; init; } = new();
    }

    /// <summary>
    /// A command writing to <paramref name="console"/>.
    /// </summary>
    public RunCommand(IAnsiConsole console)
    {
        Console = console;
    }

    /// <summary>Rejects undefined numeric values accepted by the enum converter.</summary>
    protected override ValidationResult Validate(CommandContext context, Settings settings)
        => Enum.IsDefined(settings.ExpressionStorage)
            ? base.Validate(context, settings)
            : ValidationResult.Error("The --expression-storage option requires Spans or Trees.");

    /// <summary>
    /// Runs the program and writes its output, returning the exit code of the command.
    /// </summary>
    protected override int Execute(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        if (settings.Version)
        {
            Console.MarkupLine(Program.CliVersionLine);
            return 0;
        }

        // A trace records the result of each operation at its statement, which ExpressionsBased does not compute.
        if (settings.OutputTrace.IsSet && settings.RunMode == RunMode.ExpressionsBased)
        {
            Console.MarkupLine("[red]--output-trace computes each statement as it runs, and cannot be combined with --run-mode ExpressionsBased.[/]");
            return 1;
        }

        if (!settings.MuteWelcomeMessage)
            foreach (var cliWelcomeLine in Program.CliWelcomeMessage)
                Console.MarkupLine(cliWelcomeLine);

        if (string.IsNullOrWhiteSpace(settings.MppgFile))
        {
            Console.MarkupLine($"[red]No input file specified.[/]");
            Console.MarkupLine($"[red]Did you want to run the interactive command?[/]");
            return 1;
        }

        var mppgFile = new FileInfo(settings.MppgFile);
        if (!mppgFile.Exists)
        {
            Console.MarkupLine($"[red]{mppgFile.FullName}: file not found.[/]");
            return 1;
        }

        if (!settings.TryResolveSyntaxVersion(out var syntaxVersion, out var forceSyntaxVersion, out var syntaxVersionError))
        {
            Console.MarkupLineInterpolated($"[red]{syntaxVersionError}[/]");
            return 1;
        }

        // in interactive mode, the default is not to echo each command
        var echoInput = settings.EchoInput ?? true;

        var plotsRoot = ExportRoot.ForRun(settings.PlotsRoot, settings.PlotsRootMode, mppgFile.Directory?.FullName);
        if (plotsRoot.Validate() is { } plotsRootError)
        {
            Console.MarkupLineInterpolated($"[red]{plotsRootError}[/]");
            return 1;
        }

        if(!settings.Deterministic)
            Console.MarkupLineInterpolated($"[yellow]Plots with the out option will be saved in: {plotsRoot}[/]");

        var parsingStopwatch = Stopwatch.StartNew();
        var programText = File.ReadAllText(mppgFile.FullName, Encoding.UTF8);
        var program = MppgParser.Program.FromText(
            programText, syntaxVersion, forceSyntaxVersion, settings.SyntaxErrors, settings.ExpressionStorage) with
        {
            ProgramContext = new() { State = new() { CacheSettings = settings.ToCacheSettings() } }
        };
        parsingStopwatch.Stop();

        if (settings.Verbose)
            Console.MarkupLine($"[gray]Parsing completed in {parsingStopwatch.Elapsed.TotalMilliseconds} ms.[/]");

        if (!settings.OutputTrace.IsSet)
            return RunStatements(null, null);

        var tracePath = settings.OutputTrace.Value
            ?? Path.Combine(mppgFile.DirectoryName ?? ".", Path.GetFileNameWithoutExtension(mppgFile.Name) + ".trace.jsonl");
        TraceWriter? writer = null;
        var executing = false;
        try
        {
            var fullPath = Path.GetFullPath(tracePath);
            if (fullPath == mppgFile.FullName)
            {
                Console.MarkupLineInterpolated($"[red]{tracePath}: the trace would overwrite the script.[/]");
                return 1;
            }
            using var output = new TraceWriter(fullPath);
            writer = output;
            var trace = new JsonTraceStatementFormatter(output, program.ProgramContext.State);
            trace.WriteSyntaxVersion(program.SyntaxVersion);
            foreach (var parseError in program.Errors)
                trace.WriteDiagnostic(parseError.SourceLine ?? string.Empty,
                    $"line {parseError.Line}:{parseError.Column} {parseError.Message}");
            if (output.Failure is { } failure)
                throw failure;
            executing = true;
            var result = RunStatements(trace, output);
            executing = false;
            return result;
        }
        catch (Exception exception) when ((!executing || writer?.Failure is not null) &&
            exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Console.MarkupLineInterpolated($"[red]{tracePath}: cannot write the trace: {exception.Message}[/]");
            return 1;
        }

        int RunStatements(JsonTraceStatementFormatter? trace, TraceWriter? traceWriter)
        {
            if (program.Errors.Count > 0)
            {
                if (settings.OnErrorMode == OnErrorMode.Stop)
                {
                    Console.MarkupLine("[red]ERROR! Syntax errors, run aborted:[/]");
                    foreach(var error in program.Errors)
                    {
                        SyntaxErrorPrinter.PrintError(Console, error, "red", settings.Verbose);
                    }
                    return 1;
                }
                else
                {
                    Console.MarkupLine("[darkorange]WARNING! Syntax errors:[/]");
                    foreach(var error in program.Errors)
                    {
                        SyntaxErrorPrinter.PrintError(Console, error, "darkorange", settings.Verbose);
                    }
                }
            }

            var plotFormatter = settings.Deterministic ? null :
                new ScottPlotFormatter(plotsRoot)
                {
                    Console = Console,
                    AutoOpenPlots = !settings.NoGui
                };
            // add option to use XPlotPlotFormatter?

            // TikZ plots are code, not images: their output is deterministic, hence they are not disabled by --deterministic
            var tikzPlotFormatter = new TikzPlotFormatter(plotsRoot)
            {
                Console = Console
            };

            IStatementFormatter ordinary = settings.OutputMode switch
            {
                OutputMode.ConvertReferencePrints => new OutputOnlyFormatter()
                {
                    Console = Console,
                    PlotFormatter = plotFormatter,
                    TikzPlotFormatter = tikzPlotFormatter,
                },
                OutputMode.MppgClassic => new MppgClassicStatementFormatter { Console = Console, Verbose = settings.Verbose },
                OutputMode.NancyNew => new AnsiConsoleStatementFormatter()
                {
                    Console = Console,
                    PlotFormatter = plotFormatter,
                    TikzPlotFormatter = tikzPlotFormatter,
                    PrintTimePerStatement = !settings.Deterministic,
                    PrintInputAsConfirmation = false,
                    EchoInput = echoInput,
                    Verbose = settings.Verbose
                },
                _ => new MppgClassicStatementFormatter { Console = Console, Verbose = settings.Verbose }
            };

            IStatementFormatter formatter = trace is null ? ordinary : new TracedStatementFormatter(trace, ordinary);
            var immediateComputeValue = settings.RunMode == RunMode.PerStatement || trace is not null;

            var totalComputationTime = TimeSpan.Zero;
            var abandoned = false;
            while (!program.IsEndOfProgram)
            {
                var output = program.ExecuteNextStatement(formatter, immediateComputeValue);
                if (traceWriter?.Failure is { } failure)
                    throw failure;
                if(output is ExpressionOutput expressionOutput)
                    totalComputationTime += expressionOutput.Time;
                if (settings.OnErrorMode == OnErrorMode.Stop &&
                    output is ErrorOutput)
                {
                    abandoned = true;
                    break;
                }
            }

            // use formatter?
            if(!settings.Deterministic)
                Console.WriteLine($"Total computation time: {totalComputationTime}");

            // the run was abandoned partway, which is what a syntax error under Stop already reports this way.
            // Continue keeps its exit code at zero: it is the mode that carries on through failures, and the run does reach the end.
            return abandoned ? 1 : 0;
        }
    }

    // ProgramContext treats formatter exceptions as script failures in Release.
    // Report a failed write to the command at the statement boundary in both builds.
    private sealed class TraceWriter(string path) : StreamWriter(path, append: false, new UTF8Encoding(false))
    {
        public IOException? Failure { get; private set; }

        public override void WriteLine(string? value)
        {
            if (Failure is not null)
                return;
            try
            {
                base.WriteLine(value);
            }
            catch (IOException error)
            {
                Failure = error;
            }
        }
    }
}
