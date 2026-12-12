using System.Text.Json;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Compares statements and diagnostics built during parsing with those built from a complete tree.</summary>
public class SourceSpanProgramTests
{
    /// <summary>Checks that the builder releases each completed statement from the program tree.</summary>
    [Fact]
    public void CompletedTreesLeaveTheProgram()
    {
        const string text = "x := 1\ny := 2\nz := 3";
        var parse = MppgParsing.Create(text, ErrorRecovery.CollectAll);
        var builder = new StreamingProgramBuilder(parse, new ProgramSource(text));
        // Exit listeners run in reverse registration order.
        var observer = new Observer();
        parse.Parser.AddParseListener(observer);
        parse.Parser.AddParseListener(builder);
        var root = parse.Parser.program();
        var program = builder.Complete(root);
        Assert.True(observer.Checked);
        Assert.Empty(root.statementLine());
        Assert.Empty(parse.Errors);
        Assert.Equal(text.Split('\n'), program.Statements.Select(s => Assert.IsType<Assignment>(s).Text));
    }

    private sealed class Observer : IParseTreeListener
    {
        private Grammar.StatementLineContext? first;
        public bool Checked { get; private set; }
        public void VisitTerminal(ITerminalNode node) { }
        public void VisitErrorNode(IErrorNode node) { }
        public void EnterEveryRule(ParserRuleContext context) { }
        public void ExitEveryRule(ParserRuleContext context)
        {
            if (context is not Grammar.StatementLineContext line) return;
            if (first is null)
                first = line;
            else if (!Checked)
            {
                var parent = Assert.IsType<Grammar.ProgramContext>(line.Parent);
                Assert.DoesNotContain(parent.children, child => ReferenceEquals(child, first));
                Checked = true;
            }
        }
    }

    /// <summary>Checks fresh expression contexts for commands, assertions and plot limits.</summary>
    [Fact]
    public void AllStatementOperandsUseSourceSpans()
    {
        var program = Program.FromText("f := bucket(1, 2)\nf\nassert(f = f)\nassert(f is subadditive)\nplot(f, xlim = [0, 10], ylim = [0, 20])");
        Assert.Empty(program.Errors);
        var command = Assert.IsType<ExpressionCommand>(program.Statements[1]);
        var comparison = Assert.IsType<Assertion>(program.Statements[2]);
        var property = Assert.IsType<PropertyAssertion>(program.Statements[3]);
        var settings = Assert.IsType<PlotCommand>(program.Statements[4]).Settings;
        var x = settings.XLimit!.Value;
        var y = settings.YLimit!.Value;
        foreach (var operand in new[] { command.Expression, comparison.LeftExpression, comparison.RightExpression,
                     property.Operand, x.Left, x.Right, y.Left, y.Right })
        {
            var first = operand.ExpressionContext;
            var second = operand.ExpressionContext;
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.NotSame(first, second);
            Assert.Equal(TreeFacts.Fingerprint(first), TreeFacts.Fingerprint(second));
        }
    }

    /// <summary>Supplies whole and streaming parses of the same program.</summary>
    public static TheoryData<string> Programs => new()
    {
        "x := 1 2\ny := 3",
        "x := 1 2",
        "f := bucket(1,\n2)\nx := 1",
        "x := 1\nf := bucket(2 5)\ny := x + 1",
        "x := 1/0\ny := x + 1",
        "#!syntax version 1.2\nfloor := 1\nfloor",
        "x := 1\n#!syntax version 1.0\ny := x + 1",
        "x := 1\u2028\tbad := missing + 1\u2029y := x + 2",
        "> comment\nx := 1\nx",
        "f := bucket(2, 5)\ng := (f (f))",
    };

    /// <summary>Cases from <see cref="Programs"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> ProgramsForEachParse => DiagnosticParses.Cross(Programs);

    /// <summary>Checks whole and streaming parses of the same program.</summary>
    [Theory]
    [MemberData(nameof(ProgramsForEachParse))]
    public void StreamingMatchesWholeTreeConstruction(string source, DiagnosticParse diagnostics)
    {
        var streamed = Program.FromText(source, null, diagnostics: diagnostics);
        var parse = MppgParsing.Create(source, ErrorRecovery.CollectAll,
            typedNames: streamed.Errors.Count == 0 || diagnostics == DiagnosticParse.TypedParse);
        var root = parse.Parser.program();
        var whole = Program.FromTree(root, parse.Errors, parse.DeclaredSyntaxVersion) with { Errors = parse.Errors };
        Assert.Equal(Snapshot(whole), Snapshot(streamed));
        Assert.Equal(MppgParsing.NormalizeLineEndings(source), streamed.Text);
        Assert.Equal(0, streamed.ProgramCounter);
        Assert.Empty(streamed.ProgramContext.StatementHistory);
    }

    /// <summary>Supplies directive errors on recovered preamble statements.</summary>
    public static TheoryData<string> Directives => new()
    {
        "#!syntax version 1.2>\nfloor := 1\nfloor",
        "#!syntax version@ \"1.2\nfloor := 1\nfloor",
    };

    /// <summary>Cases from <see cref="Directives"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> DirectivesForEachParse => DiagnosticParses.Cross(Directives);

    /// <summary>Checks directive errors on recovered preamble statements.</summary>
    [Theory]
    [MemberData(nameof(DirectivesForEachParse))]
    public void LateDirectiveErrorsApplyToRecoveredPreambleStatements(string source, DiagnosticParse diagnostics)
    {
        var program = Program.FromText(source, null, diagnostics: diagnostics);
        var statement = Assert.IsType<SyntaxErrorStatement>(program.Statements[0]);
        Assert.Equal(1, statement.Line);
        Assert.Same(program.Errors[0], statement.SyntaxError);
    }

    private static string Snapshot(Program program) => JsonSerializer.Serialize(new
    {
        program.SyntaxVersion, program.Errors,
        Statements = program.Statements.Select(statement => new
        {
            Type = statement.GetType().Name, statement.Text, statement.Line,
            statement.InlineComment, statement.Warnings,
            Error = (statement as SyntaxErrorStatement)?.SyntaxError
        })
    });

}
