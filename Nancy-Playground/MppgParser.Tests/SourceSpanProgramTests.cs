using System.Text.Json;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Compares statements and diagnostics built during parsing with those built from a complete tree.</summary>
public class SourceSpanProgramTests
{
    /// <summary>The two ways of storing an expression for execution.</summary>
    public static TheoryData<ExpressionStorage> Modes => new() { ExpressionStorage.Spans, ExpressionStorage.Trees };

    [Fact]
    public void ExplicitStorageRequiresAllArguments()
    {
        var overload = Assert.Single(typeof(Program).GetMethods(), method =>
            method.Name == nameof(Program.FromText) &&
            method.GetParameters().Any(parameter => parameter.ParameterType == typeof(ExpressionStorage)));
        Assert.All(overload.GetParameters(), parameter => Assert.False(parameter.IsOptional));
    }

    [Fact]
    public void ExistingOverloadsUseSourceSpans()
    {
        const string text = "x := 1";
        foreach (var program in new[] { Program.FromText(text), Program.FromText(text, null) })
        {
            var expression = Assert.IsType<Assignment>(Assert.Single(program.Statements)).Expression;
            var first = expression.ExpressionContext;
            var second = expression.ExpressionContext;
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.NotSame(first, second);
        }
    }

    [Fact]
    public void UnknownStorageIsRejectedEvenForAnEmptyProgram()
    {
        Assert.Throws<ArgumentOutOfRangeException>("storage", () =>
            Program.FromText("", null, false, DiagnosticParse.TypedParse, (ExpressionStorage)42));
    }

    /// <summary>Checks that the builder releases each completed statement from the program tree.</summary>
    [Theory]
    [MemberData(nameof(Modes))]
    public void CompletedTreesLeaveTheProgram(ExpressionStorage storage)
    {
        const string text = "x := 1\ny := 2\nz := 3";
        var parse = MppgParsing.Create(text, ErrorRecovery.CollectAll);
        var builder = new StreamingProgramBuilder(parse, new ProgramSource(text), storage);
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

    /// <summary>Checks context identity and detachment for assignments, commands, assertions and plot limits.</summary>
    [Theory]
    [MemberData(nameof(Modes))]
    public void AllStatementOperandsUseTheSelectedStorage(ExpressionStorage storage)
    {
        const string source = "f := bucket(1, 2)\nf\nassert(f = f)\nassert(f is subadditive)\nplot(f, xlim = [0, 10], ylim = [0, 20])";
        var program = Program.FromText(source, null, false, DiagnosticParse.TypedParse, storage);
        Assert.Empty(program.Errors);
        var assignment = Assert.IsType<Assignment>(program.Statements[0]);
        var command = Assert.IsType<ExpressionCommand>(program.Statements[1]);
        var comparison = Assert.IsType<Assertion>(program.Statements[2]);
        var property = Assert.IsType<PropertyAssertion>(program.Statements[3]);
        var settings = Assert.IsType<PlotCommand>(program.Statements[4]).Settings;
        var x = settings.XLimit!.Value;
        var y = settings.YLimit!.Value;
        foreach (var operand in new[] { assignment.Expression, command.Expression, comparison.LeftExpression, comparison.RightExpression,
                     property.Operand, x.Left, x.Right, y.Left, y.Right })
        {
            var first = operand.ExpressionContext;
            var second = operand.ExpressionContext;
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.Null(first.Parent);
            DetachedExpressionTreeTests.AssertDetachedTokens(first);
            if (storage == ExpressionStorage.Trees)
                Assert.Same(first, second);
            else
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
        var streamed = Program.FromText(source, null, false, diagnostics, ExpressionStorage.Spans);
        var trees = Program.FromText(source, null, false, diagnostics, ExpressionStorage.Trees);
        Assert.Equal(Snapshot(streamed), Snapshot(trees));
        Assert.Equal(streamed.Text, trees.Text);
        var parse = MppgParsing.Create(source, ErrorRecovery.CollectAll,
            typedNames: streamed.Errors.Count == 0 || diagnostics == DiagnosticParse.TypedParse);
        var root = parse.Parser.program();
        var whole = Program.FromTree(root, parse.Errors, parse.DeclaredSyntaxVersion) with { Errors = parse.Errors };
        Assert.Equal(Snapshot(whole), Snapshot(streamed));
        Assert.Equal(MppgParsing.NormalizeLineEndings(source), streamed.Text);
        Assert.Equal(0, streamed.ProgramCounter);
        Assert.Empty(streamed.ProgramContext.StatementHistory);
    }

    /// <summary>Each combination of diagnostic parse and expression storage.</summary>
    public static IEnumerable<TheoryDataRow<DiagnosticParse, ExpressionStorage>> ParseAndStorage =>
        from diagnostics in DiagnosticParses.Both
        from storage in new[] { ExpressionStorage.Spans, ExpressionStorage.Trees }
        select new TheoryDataRow<DiagnosticParse, ExpressionStorage>(diagnostics, storage);

    [Theory]
    [MemberData(nameof(ParseAndStorage))]
    public void StatementsAfterAnErrorKeepTheirWarningsAndValues(DiagnosticParse diagnostics, ExpressionStorage storage)
    {
        const string source = "bad := 1 2\nf := ratency(2, 1)\ng := 2 * f / 1/2\ng(3)";
        var program = Program.FromText(source, null, false, diagnostics, storage);
        Assert.NotEmpty(program.Errors);
        Assert.IsType<SyntaxErrorStatement>(program.Statements[0]);
        var state = new State();
        program.Statements[1].Execute(state);
        var assignment = Assert.IsType<Assignment>(program.Statements[2]);
        Assert.Contains("2 * f / 1 / 2", Assert.Single(assignment.Warnings));
        var tree = assignment.Expression.ExpressionContext;
        assignment.Execute(state);
        Assert.Equal("4", program.Statements[3].Execute(state));
        if (storage == ExpressionStorage.Trees)
            Assert.Same(tree, assignment.Expression.ExpressionContext);
        else
            Assert.NotSame(tree, assignment.Expression.ExpressionContext);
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
