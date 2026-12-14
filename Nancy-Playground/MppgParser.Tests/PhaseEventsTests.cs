using System.Diagnostics.Tracing;
using Unipi.Nancy.Playground.MppgParser.Statements.Formatters;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks the payload contract without using a clock.</summary>
public class PhaseEventsTests
{
    [Theory]
    [InlineData("1 + 2", false)]
    [InlineData("a := bucket(1, 2)", true)]
    public void StatementEmitsPairedPhases(string text, bool constructor)
    {
        using var listener = new Listener();
        var program = Program.FromText(text);
        Assert.Empty(program.Errors);
        program.ExecuteNextStatement(new PlainConsoleStatementFormatter(), true);

        var expected = new List<(int, long)> { (1, 1), (2, 1), (1, 3) };
        expected.AddRange([(1, 2), (2, 2)]);
        if (constructor)
            expected.AddRange([(1, 4), (2, 4), (1, 4), (2, 4)]);
        expected.AddRange([(2, 3), (1, 4), (2, 4), (1, 5), (2, 5)]);
        Assert.Equal(expected, listener.Events);
    }

    private sealed class Listener : EventListener
    {
        private readonly int _thread = Environment.CurrentManagedThreadId;
        public List<(int, long)> Events { get; } = new();

        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == "Nancy-Playground-Phases")
                EnableEvents(source, EventLevel.Informational);
        }

        protected override void OnEventWritten(EventWrittenEventArgs args)
        {
            if (Environment.CurrentManagedThreadId != _thread)
                return;
            long phase = (long)args.Payload![0]!;
            Events.Add((args.EventId, phase));
        }
    }
}
