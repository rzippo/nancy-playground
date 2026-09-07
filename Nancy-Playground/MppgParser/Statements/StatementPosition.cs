namespace Unipi.Nancy.Playground.MppgParser.Statements;

/// <summary>
/// How a formatter says where a statement is, so that the ones that report a failure all say it the same way.
/// </summary>
public static class StatementPosition
{
    /// <summary>
    /// <c>, line 4</c> for a statement of a program, and nothing for one parsed on its own.
    /// </summary>
    /// <remarks>
    /// Written to be appended to what the formatter already says, so that a message reads <c>Execution error, line 4: ...</c> and keeps its wording where there is no line to name.
    /// The line is where execution failed, which in the lazy run mode is where a value was first needed rather than where it was written: an assignment is accepted without computing anything.
    /// </remarks>
    public static string Where(this Statement statement)
        => statement.Line is { } line ? $", line {line}" : string.Empty;
}
