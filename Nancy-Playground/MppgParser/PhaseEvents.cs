using System.Diagnostics.Tracing;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>Stable phase identifiers in the Nancy-Playground-Phases event payload.</summary>
/// <remarks>
/// Parse covers initial script parsing in Program.FromText.
/// Replay reparses an expression from its source during construction.
/// Construction builds the expression in Expression.ParseTree, including visitor calls.
/// Computation surrounds each runtime Compute call, including scalar constructor arguments.
/// Output covers FormatStatementOutput only. Expression values can be rendered earlier.
/// The consumer follows one script thread and charges nested work to the innermost
/// interval. Work between intervals, including unscoped formatting, falls in gaps.
/// The preamble and console writes are outside the output scope.
/// </remarks>
internal enum Phase : long { Parse = 1, Replay = 2, Construction = 3, Computation = 4, Output = 5 }

/// <summary>Marks script phase boundaries with the approximate process allocation total.</summary>
/// <remarks>Intervals may nest. A consumer charges each delta to the innermost open phase.</remarks>
[EventSource(Name = "Nancy-Playground-Phases")]
internal sealed class PhaseEvents : EventSource
{
    internal static readonly PhaseEvents Log = new();

    /// <summary>Opens a phase with the process allocation reading at entry.</summary>
    [Event(1, Opcode = EventOpcode.Start, Task = (EventTask)1, ActivityOptions = EventActivityOptions.Disable)]
    public void PhaseStart(long phase, long bytes) => WriteEvent(1, phase, bytes);

    /// <summary>Closes the most recently opened phase, including on exceptional exit.</summary>
    [Event(2, Opcode = EventOpcode.Stop, Task = (EventTask)1, ActivityOptions = EventActivityOptions.Disable)]
    public void PhaseStop(long phase, long bytes) => WriteEvent(2, phase, bytes);

    internal readonly struct Scope : IDisposable
    {
        private readonly long phase;

        public Scope(Phase kind)
        {
            phase = Log.IsEnabled() ? (long)kind : 0;
            if (phase != 0)
                Log.PhaseStart(phase, GC.GetTotalAllocatedBytes());
        }

        public void Dispose()
        {
            if (phase != 0)
                Log.PhaseStop(phase, GC.GetTotalAllocatedBytes());
        }
    }
}
