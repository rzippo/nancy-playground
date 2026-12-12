using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Unipi.Nancy.Playground.MppgParser.Exceptions;
using Lexer = Unipi.MppgParser.Grammar.MppgLexer;
using Parser = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

public class OptionalTypedNamesTests
{
    // The right side of the second assignment uses the number and the third line uses the function.
    private const string Reassignment = "x := 3\nx := bucket(x, 2)\nf := x * x\n";
    private static readonly int[] TypedKinds =
        [Parser.IDENTIFIER, Parser.NUMBER_VARIABLE, Parser.NUMBER_VARIABLE, Parser.FUNCTION_VARIABLE, Parser.FUNCTION_VARIABLE];

    [Fact]
    public void ReassignmentTypesNamesAsTheParserConsumesThem()
    {
        var plainTokens = new CommonTokenStream(new Lexer(CharStreams.fromString(Reassignment)));
        var plain = new Parser(plainTokens);
        var optimized = MppgParsing.Create(Reassignment, ErrorRecovery.CollectAll);
        CheckReassignment(plain, optimized);
    }

    [Fact]
    public void LookingAheadAcrossReassignmentDoesNotFixTheLaterType()
    {
        var plainTokens = new CommonTokenStream(new Lexer(CharStreams.fromString(Reassignment)));
        var plain = new Parser(plainTokens);
        var optimized = MppgParsing.Create(Reassignment, ErrorRecovery.CollectAll);
        plainTokens.Fill();
        optimized.Tokens.Fill();
        // Predict across the reassignment before the parser has committed any declaration.
        var lastName = optimized.Tokens.GetTokens().Last(t => t.Text == "x");
        Assert.Equal(Parser.IDENTIFIER, optimized.Parser.TokenStream.Get(lastName.TokenIndex).Type);
        CheckReassignment(plain, optimized);
    }

    private static void CheckReassignment(Parser plain, MppgParse optimized)
    {
        var expected = plain.program();
        var actual = optimized.Parser.program();
        Assert.Equal(0, plain.NumberOfSyntaxErrors);
        Assert.Empty(optimized.Errors);
        Assert.Equal(Parser.VariableType.Function, plain.VariableTypes["f"]);
        Assert.Equal(Parser.VariableType.Function, optimized.Parser.VariableTypes["f"]);
        Assert.Equal(Nodes(expected).Select(Describe), Nodes(actual).Select(Describe));
        Assert.All(Names(expected), t => Assert.Equal(Parser.IDENTIFIER, t.Type));
        Assert.Equal(TypedKinds, Names(actual).Select(t => t.Type));
        Assert.All(Names(actual), t => Assert.Equal(Parser.IDENTIFIER, optimized.Tokens.Get(t.TokenIndex).Type));
        Assert.All(Names(actual), t => Assert.Equal(t.Type, optimized.Parser.TokenStream.Get(t.TokenIndex).Type));

        optimized.Tokens.Seek(0);
        var next = new Parser(optimized.Tokens);
        Assert.Empty(next.VariableTypes);
        Assert.All(Names(next.program()), t => Assert.Equal(Parser.IDENTIFIER, t.Type));
        Assert.Equal(0, next.NumberOfSyntaxErrors);
        Assert.Equal(TypedKinds, Names(actual).Select(t => t.Type));
    }

    [Theory]
    [MemberData(nameof(SemanticPredicateParsing.AmbiguousExpressionParseCases), MemberType = typeof(SemanticPredicateParsing))]
    public void SeededExpressionsChooseTheSameGrammarAlternatives(string source)
    {
        var stock = new Parser(new CommonTokenStream(new Lexer(CharStreams.fromString(source))));
        var optimized = MppgParsing.Create(source, ErrorRecovery.CollectAll);
        foreach (var parser in new[] { stock, optimized.Parser })
        {
            foreach (var name in new[] { "f", "g", "h" })
                parser.SetVariableType(name, Parser.VariableType.Function);
            foreach (var name in new[] { "x", "y" })
                parser.SetVariableType(name, Parser.VariableType.Number);
        }

        var expected = stock.expressionEntry();
        var actual = optimized.Parser.expressionEntry();
        Assert.Equal(0, stock.NumberOfSyntaxErrors);
        Assert.Empty(optimized.Errors);
        Assert.Equal(Nodes(expected).Select(Describe), Nodes(actual).Select(Describe));
    }

    [Fact]
    public void TypedAndOrdinaryOperandsMayShareAnExpression()
    {
        var parser = new Parser(new OneTypedOperand(new Lexer(CharStreams.fromString(Reassignment))));
        int[] expected = [Parser.IDENTIFIER, Parser.IDENTIFIER, Parser.IDENTIFIER, Parser.FUNCTION_VARIABLE, Parser.IDENTIFIER];
        Assert.Equal(expected, Names(parser.program()).Select(t => t.Type));
        Assert.Equal(0, parser.NumberOfSyntaxErrors);
        Assert.Equal(Parser.VariableType.Function, parser.VariableTypes["f"]);
    }

    // Invalid scripts for comparing reported errors with the ordinary parser’s errors.
    public static TheoryData<string> InvalidInputs() =>
    [
        "x := 1\ny := x(2)",
        "f",
        "#!syntax version 1.0\na := 1\nprintExpression(a)",
        "f := bucket(2, 5)\ng := ((f + 1) (f - 1))",
        "f := ratency(1, 3)\nassert ( f * = f )",
        "f := bucket(2, 5)\no ( f + f )",
        "f := bucket(2, 5)\ng := (f (f))",
        "f := bucket(2, 5)\ng := f ]",
        "n := 0\nn ( := 1"
    ];

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void ProgramReportsTheOrdinaryParsersErrors(string source)
    {
        var ordinary = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: false);
        ordinary.Parser.program();

        var program = Program.FromText(source, null);

        Assert.NotEmpty(ordinary.Errors);
        Assert.Equal(ordinary.Errors.Select(Display), program.Errors.Select(Display));
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void ConversionReportsTheOrdinaryParsersFirstError(string source)
    {
        var ordinary = MppgParsing.Create(source, ErrorRecovery.FirstError, typedNames: false);
        Assert.Throws<Antlr4.Runtime.Misc.ParseCanceledException>(() => ordinary.Parser.program());

        var error = Assert.Throws<SyntaxErrorException>(() => Program.ToNancyCode(source));

        Assert.Equal(Display(ordinary.Errors[0]), Display(error.Error!));
    }

    private static object Display(SyntaxErrorInfo e) =>
        (e.Line, e.Column, e.SourceLine, e.PreviousLine, e.ShowPreviousLine, e.Message, e.Hint);

    private sealed class OneTypedOperand(ITokenSource source) : CommonTokenStream(source)
    {
        public override IToken LT(int k)
        {
            var token = base.LT(k);
            return token is { Type: Parser.IDENTIFIER, Line: 3, Column: 5 }
                ? new CommonToken(token) { Type = Parser.FUNCTION_VARIABLE }
                : token;
        }
    }

    private static IEnumerable<IParseTree> Nodes(IParseTree tree)
    {
        yield return tree;
        for (var i = 0; i < tree.ChildCount; i++)
            foreach (var child in Nodes(tree.GetChild(i)))
                yield return child;
    }

    private static IEnumerable<IToken> Names(IParseTree tree) =>
        Nodes(tree).OfType<ITerminalNode>().Select(t => t.Symbol).Where(t => t.Text == "x");

    private static object Describe(IParseTree node)
    {
        if (node is not ITerminalNode leaf)
            return (node.GetType().Name, node.ChildCount);
        var t = leaf.Symbol;
        var kind = t.Type is Parser.NUMBER_VARIABLE or Parser.FUNCTION_VARIABLE ? Parser.IDENTIFIER : t.Type;
        return (kind, t.Text, t.Line, t.Column, t.StartIndex, t.StopIndex, t.TokenIndex, t.Channel);
    }
}
