using System.Diagnostics.Tracing;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>Checks which storage mode reaches the parser when running a script.</summary>
public class ExpressionStorageTests
{
    /// <summary>The option value, omitted for the default, and whether execution replays the expression.</summary>
    public static TheoryData<string?, bool> StorageOptions => new()
    {
        { null, true },
        { "Spans", true },
        { "Trees", false }
    };

    [Theory]
    [MemberData(nameof(StorageOptions))]
    public void OnlySpansReparseExpressions(string? storage, bool reparses)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "1 + 2");
            var app = new CommandAppTester(console: new TestConsole());
            app.Configure(config => config.AddCommand<RunCommand>("run"));
            string[] options = storage is null ? [] : ["--expression-storage", storage];

            using var events = new PhaseListener();
            var result = app.Run(["run", path, "--deterministic", "--no-welcome", .. options]);
            Assert.Equal(0, result.ExitCode);
            Assert.Contains(1L, events.Starts); // Initial parse
            Assert.Contains(3L, events.Starts); // Expression construction
            Assert.Equal(reparses, events.Starts.Contains(2L)); // Expression replay
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class PhaseListener : EventListener
    {
        private readonly int _thread = Environment.CurrentManagedThreadId;
        public List<long> Starts { get; } = new();

        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == "Nancy-Playground-Phases")
                EnableEvents(source, EventLevel.Informational);
        }

        protected override void OnEventWritten(EventWrittenEventArgs args)
        {
            if (args.EventId == 1 && Environment.CurrentManagedThreadId == _thread)
                Starts.Add((long)args.Payload![0]!);
        }
    }
}
