namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// How a parsed program keeps the expressions of its statements for execution.
/// </summary>
public enum ExpressionStorage
{
    /// <summary>
    /// Keep each expression's source span and variable types and parse it again when needed.
    /// This is the default and saves memory on large scripts.
    /// </summary>
    Spans,

    /// <summary>
    /// Keep each expression's syntax tree, detached from the surrounding program, and reuse it during execution.
    /// </summary>
    Trees
}
