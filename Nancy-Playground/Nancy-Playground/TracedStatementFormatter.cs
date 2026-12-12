using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Statements.Formatters;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Writes each statement to a trace, then to the ordinary output of the run.
/// </summary>
/// <remarks>
/// The trace goes first because building its records can compute again the value of an operation nested in the statement, which <c>--cache ClearIntermediates</c> does not keep.
/// If that fails, both are given the error, and the ordinary output has not shown the statement as successful.
/// </remarks>
/// <param name="trace">The trace of the run.</param>
/// <param name="ordinary">The output the run writes without a trace.</param>
public sealed class TracedStatementFormatter(JsonTraceStatementFormatter trace, IStatementFormatter ordinary) : IStatementFormatter
{
    /// <inheritdoc />
    public void FormatStatementPreamble(Statement statement)
    {
        trace.FormatStatementPreamble(statement);
        ordinary.FormatStatementPreamble(statement);
    }

    /// <inheritdoc />
    public void FormatStatementOutput(Statement statement, StatementOutput output)
    {
        trace.FormatStatementOutput(statement, output);
        ordinary.FormatStatementOutput(statement, output);
    }

    /// <inheritdoc />
    public void FormatError(Statement statement, ErrorOutput error)
    {
        trace.FormatError(statement, error);
        ordinary.FormatError(statement, error);
    }

    /// <inheritdoc />
    public void FormatEndOfProgram()
    {
        trace.FormatEndOfProgram();
        ordinary.FormatEndOfProgram();
    }
}
