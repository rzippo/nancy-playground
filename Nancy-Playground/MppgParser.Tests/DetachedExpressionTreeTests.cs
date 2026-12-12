using System.Reflection;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Statements.Formatters;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Checks which contexts and token data survive detachment and execution.</summary>
public class DetachedExpressionTreeTests
{
    /// <summary>Checks detachment of the original assignment context.</summary>
    [Fact]
    public void ProgramDetachesItsAssignment()
    {
        var parse = MppgParsing.Create("x := 1", ErrorRecovery.CollectAll);
        var tree = parse.Parser.program();
        var original = tree.statementLine(0).statement().assignment().value;
        Assert.NotNull(original.Parent);
        var program = Program.FromTree(tree, parse.Errors);
        var assignment = Assert.IsType<Assignment>(Assert.Single(program.Statements));
        Assert.Same(original, assignment.Expression.ExpressionContext);
        Assert.Null(original.Parent);
        Assert.Equal("x", assignment.Execute(new State()));
    }

    /// <summary>Checks that a recovered expression discards its recognition exceptions.</summary>
    [Fact]
    public void RecoveredContextsDiscardRecognitionExceptions()
    {
        var parse = MppgParsing.Create("missing + 1", ErrorRecovery.CollectAll);
        var tree = parse.Parser.expression();
        var contexts = Contexts(tree).ToArray();
        Assert.Contains(contexts, c => c.exception is not null);
        _ = new Expression(tree);
        Assert.All(contexts, c => Assert.Null(c.exception));
    }

    /// <summary>Checks that executing a standalone statement preserves the expression context.</summary>
    [Fact]
    public void ExecutionRetainsTheSameAntlrContext()
    {
        var statement = Assert.IsType<Assignment>(Statement.FromLine("x := 1 + 2"));
        var tree = statement.Expression.ExpressionContext;
        statement.ExecuteToFormattable(new State());
        Assert.Same(tree, statement.Expression.ExpressionContext);
        Assert.Equal("3", statement.Expression.Compute(null).number!.ToString());
    }

    /// <summary>Checks that a reused assignment reads the latest value of its operand.</summary>
    [Fact]
    public void ReusedStatementResolvesCurrentBindings()
    {
        var program = Program.FromText("x := 1\ny := x + 1");
        var state = new State();
        program.Statements[0].ExecuteToFormattable(state);
        var assignment = Assert.IsType<Assignment>(program.Statements[1]);
        assignment.ExecuteToFormattable(state);
        Assert.Equal(2, state.GetNumberVariable("y").Compute());
        Statement.FromLine("x := 10", state).ExecuteToFormattable(state);
        assignment.ExecuteToFormattable(state);
        Assert.Equal(11, state.GetNumberVariable("y").Compute());
    }

    /// <summary>Checks that the identity cases exercise every generated expression token label.</summary>
    [Fact]
    public void GeneratedTokenLabelsAreAccountedFor()
    {
        const BindingFlags declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
        var labels = new List<string>();
        foreach (var type in typeof(Grammar).GetNestedTypes().Where(typeof(ParserRuleContext).IsAssignableFrom))
        {
            foreach (var field in type.GetFields(declared).Where(f => ContainsTokens(f.FieldType)))
                labels.Add($"{type.Name}.{field.Name}");
            foreach (var property in type.GetProperties(declared).Where(p => ContainsTokens(p.PropertyType)))
                labels.Add($"{type.Name}.{property.Name}");
        }

        // The assignment owns its name outside the expression subtree.
        Assert.True(labels.Remove("AssignmentContext.name"));
        var handled = new HashSet<string>();
        foreach (var source in Inputs)
        {
            var root = new Expression(ParseExpression(source)).ExpressionContext!;
            var tokens = AssertDetachedTokens(root);
            foreach (var context in Contexts(root))
            {
                foreach (var field in context.GetType().GetFields(declared))
                {
                    if (field.GetValue(context) is IToken token)
                    {
                        Assert.Same(tokens[token.TokenIndex], token);
                        handled.Add($"{context.GetType().Name}.{field.Name}");
                    }
                }
            }
        }
        Assert.Equal(labels.Order(StringComparer.Ordinal), handled.Order(StringComparer.Ordinal));

        static bool ContainsTokens(Type type) =>
            typeof(IToken).IsAssignableFrom(type) || typeof(IEnumerable<IToken>).IsAssignableFrom(type);
    }



    private static readonly string[] Inputs =
    {
        "1 + 2 * 3 - 4 / 2",
        "ratency(1, 2) + bucket(3, 4)",
        "bucket(1, 2) /\\ bucket(3, 4)",
        "floor(3/2)",
        "2 + bucket(3, 4)",
        "bucket(3, 4) + 2",
        "f(5~-)",
        "uaf([(0,0)]](0,5)2(+inf,+inf)])",
    };

    /// <summary>Supplies expression contexts and token identities.</summary>
    public static TheoryData<string> Expressions => new(Inputs);

    private static Grammar.ExpressionContext ParseExpression(string source)
    {
        var parse = MppgParsing.Create(source, ErrorRecovery.FirstError);
        parse.Parser.SetVariableType("f", Grammar.VariableType.Function);
        var original = parse.Parser.expression();
        Assert.Empty(parse.Errors);
        return original;
    }

    /// <summary>Checks expression contexts and token identities.</summary>
    [Theory]
    [MemberData(nameof(Expressions))]
    public void DetachmentPreservesContextsTokensAndShape(string source)
    {
        var original = ParseExpression(source);
        var expectedText = original.GetText();
        var expected = Fingerprint(original).ToArray();
        var originalContexts = Contexts(original).ToArray();
        var saved = new Expression(original);
        var reconstructed = saved.ExpressionContext!;
        Assert.Same(original, reconstructed);
        Assert.Equal(originalContexts.Length, Contexts(reconstructed).Count());
        foreach (var (before, after) in originalContexts.Zip(Contexts(reconstructed)))
            Assert.Same(before, after);
        Assert.Null(reconstructed.Parent);
        Assert.Equal(expected, Fingerprint(reconstructed));
        Assert.Equal(expectedText, reconstructed.GetText());
        AssertDetachedTokens(reconstructed);
    }

    /// <summary>Checks that bounds share the source-free tokens of the terminal nodes.</summary>
    internal static Dictionary<int, IToken> AssertDetachedTokens(ParserRuleContext root)
    {
        var tokens = new Dictionary<int, IToken>();
        var nodes = new Stack<IParseTree>();
        nodes.Push(root);
        while (nodes.TryPop(out var node))
        {
            if (node is ITerminalNode terminal)
            {
                tokens.Add(terminal.Symbol.TokenIndex, terminal.Symbol);
                Assert.Null(terminal.Symbol.InputStream);
                Assert.Null(terminal.Symbol.TokenSource);
            }
            for (var i = 0; i < node.ChildCount; i++)
            {
                var child = node.GetChild(i);
                Assert.Same(node, child.Parent);
                nodes.Push(child);
            }
        }
        foreach (var context in Contexts(root))
        {
            if (context.Start is { } start)
                Assert.Same(tokens[start.TokenIndex], start);
            if (context.Stop is { } stop)
                Assert.Same(tokens[stop.TokenIndex], stop);
        }
        return tokens;
    }

    private static IEnumerable<ParserRuleContext> Contexts(IParseTree root)
    {
        var nodes = new Stack<IParseTree>();
        nodes.Push(root);
        while (nodes.TryPop(out var node))
        {
            if (node is ParserRuleContext context) yield return context;
            for (var i = node.ChildCount - 1; i >= 0; i--) nodes.Push(node.GetChild(i));
        }
    }

    private static IEnumerable<string> Fingerprint(IParseTree root)
    {
        var nodes = new Stack<IParseTree>();
        nodes.Push(root);
        while (nodes.TryPop(out var node))
        {
            if (node is ITerminalNode terminal)
                yield return Token(terminal.Symbol);
            else if (node is ParserRuleContext context)
            {
                yield return $"{context.GetType().Name}:{context.ChildCount}:{context.invokingState}:{Token(context.Start)}:{Token(context.Stop)}";
                foreach (var field in context.GetType().GetFields().Where(field => field.FieldType == typeof(IToken)))
                    yield return field.Name + ":" + Token(field.GetValue(context) as IToken);
            }
            for (var i = node.ChildCount - 1; i >= 0; i--) nodes.Push(node.GetChild(i));
        }
    }

    private static string Token(IToken? token) => token is null ? "null"
        : $"{token.Text}:{token.Type}:{token.Line}:{token.Column}:{token.Channel}:{token.StartIndex}:{token.StopIndex}:{token.TokenIndex}";

    /// <summary>Pairs assignment evaluation modes with their expected failure lines.</summary>
    public static TheoryData<bool, int> ExecutionLines => new()
    {
        { true, 2 },
        { false, 3 },
    };

    /// <summary>Checks the line reported for arithmetic failures.</summary>
    /// <remarks>
    /// Release only: <c>ProgramContext.ExecuteStatement</c> rethrows under <c>#if DEBUG</c>, so the failure never becomes an <c>ErrorOutput</c>.
    /// </remarks>
    [Theory]
    [MemberData(nameof(ExecutionLines))]
    public void ArithmeticErrorsKeepTheirExecutionLocation(bool eager, int expectedLine)
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows an execution error instead of reporting it.");
#endif
        var program = Program.FromText("x := 1\ny := x / 0\ny");
        Assert.Empty(program.Errors);
        var sink = new Errors();
        while (!program.IsEndOfProgram) program.ExecuteNextStatement(sink, eager);
        var failure = Assert.Single(sink.Failures, error => error.Exception is DivideByZeroException);
        Assert.Equal(expectedLine, failure.Line);
    }

    /// <summary>Checks that a negative rate fails when the assignment executes.</summary>
    [Fact]
    public void InvalidConstructorFailsDuringExecution()
    {
        var program = Program.FromText("f := ratency(-1, 2)");
        Assert.Empty(program.Errors);
        var assignment = Assert.IsType<Assignment>(Assert.Single(program.Statements));
        var exception = Assert.Throws<InvalidOperationException>(() => assignment.ExecuteToFormattable(new State()));
        Assert.Equal("'ratency' takes a non-negative rate, but it is -1", exception.Message);
    }

    private sealed class Errors : IStatementFormatter
    {
        public List<(int? Line, Exception Exception)> Failures { get; } = [];
        public void FormatStatementPreamble(Statement statement) { }
        public void FormatStatementOutput(Statement statement, StatementOutput output) { }
        public void FormatError(Statement statement, ErrorOutput error) => Failures.Add((statement.Line, error.Exception));
        public void FormatEndOfProgram() { }
    }

}
