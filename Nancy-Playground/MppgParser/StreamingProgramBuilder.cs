using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Visitors;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Builds statements as the parser reads them and removes completed statement trees from the program.
/// </summary>
internal sealed class StreamingProgramBuilder(
    MppgParse parse,
    ProgramSource source,
    ExpressionStorage storage = ExpressionStorage.Spans) : IParseTreeListener
{
    private readonly List<Statement> statements = [];
    private Grammar.StatementLineContext? pending;
    private readonly List<Grammar.StatementLineContext> preambleStatements = [];

    /// <inheritdoc/>
    public void VisitTerminal(ITerminalNode node) { }
    /// <inheritdoc/>
    public void VisitErrorNode(IErrorNode node) { }
    /// <inheritdoc/>
    public void EnterEveryRule(ParserRuleContext context) { }

    /// <inheritdoc/>
    public void ExitEveryRule(ParserRuleContext context)
    {
        if (context is not Grammar.StatementLineContext line || line.Parent is not Grammar.ProgramContext)
            return;

        // The enclosing program rule may report trailing tokens after statementLine exits.
        // Delay construction until the following statement has been read, or parsing has finished.
        FlushPending();
        pending = line;
    }

    /// <summary>Builds the program after parsing and reporting unusable version directives.</summary>
    public Program Complete(Grammar.ProgramContext context)
    {
        FlushPending();
        var visitor = CreateVisitor();
        statements.InsertRange(0, preambleStatements.Select(visitor.BuildStatement));
        preambleStatements.Clear();
        if (context.preamble() is { } preamble)
            statements.InsertRange(0, visitor.DirectivesNotApplied(preamble));
        return new Program(statements, source.Text) { SyntaxVersion = parse.DeclaredSyntaxVersion };
    }

    private ProgramVisitor CreateVisitor() => new(parse.Errors, parse.DeclaredSyntaxVersion)
    {
        ExpressionFactory = storage == ExpressionStorage.Trees
            ? null
            : context => new Expression(new ExpressionSource(source, context, parse.DeclaredSyntaxVersion))
    };

    private void FlushPending()
    {
        if (pending is not { } line)
            return;
        if (line.Parent is Grammar.ProgramContext parent)
        {
            // Unusable-version diagnostics are finalized after parsing, with their final hints.
            // Recovery may leave an empty statement on that same preamble line.
            if (parent.preamble()?.Stop?.Line is int lastPreambleLine && line.Start.Line <= lastPreambleLine)
                preambleStatements.Add(line);
            else
                statements.Add(CreateVisitor().BuildStatement(line));
            for (var i = parent.children.Count - 1; i >= 0; i--)
                if (ReferenceEquals(parent.children[i], line) || parent.children[i] is ITerminalNode)
                    parent.children.RemoveAt(i);
        }
        pending = null;
    }
}
