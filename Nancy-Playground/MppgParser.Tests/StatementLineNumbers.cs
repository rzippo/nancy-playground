namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// Every statement of a program knows the line it was written on, so that what goes wrong while it runs can be reported against the script.
/// </summary>
/// <remarks>
/// A syntax error has carried its position from the start, the parser reporting one; an execution error happens after parsing, and had nothing to name the statement by.
/// The number is counted from one, as the parser counts and as an editor shows.
/// </remarks>
public class StatementLineNumbers
{
    [Fact]
    public void EachStatementCarriesTheLineItWasWrittenOn()
    {
        var program = Program.FromText("a := 1\nb := 2\nc := a + b");

        Assert.Equal([1, 2, 3], program.Statements.Select(statement => statement.Line));
    }

    /// <summary>
    /// Blank lines and comments are lines too, so what follows them is not shifted up.
    /// </summary>
    [Fact]
    public void BlankLinesAndCommentsAreCounted()
    {
        var program = Program.FromText("a := 1\n\n// a comment\nb := 2");

        var assignments = program.Statements.Where(statement => statement is Statements.Assignment).ToList();
        Assert.Equal([1, 4], assignments.Select(statement => statement.Line));
    }

    /// <summary>
    /// A statement parsed on its own has no line to name, interactive mode having no script around it.
    /// </summary>
    [Fact]
    public void AStatementParsedOnItsOwnHasNoLine()
    {
        var statement = Statements.Statement.FromLine("a := 1");

        Assert.Null(statement.Line);
    }
}
