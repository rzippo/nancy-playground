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

    // Programs where a bracket, a sum operator, floor or ceil takes a typed kind, or keeps its own where an operand starts.
    public static TheoryData<string> TypedPunctuationPrograms() =>
    [
        "f := uaf([(0,0)1+hDev(uaf([(0,0)1+hDev(zero,zero)(+inf,+inf)[),zero)(+inf,+inf)[)",
        "f := uaf([(hDev(zero,zero),0)]](0,0)(1+hDev(zero,zero),2)[[(1,2)]](1,2)(2)(+inf,+inf)[)",
        "f := ratency(1, 2)\nx := 3\ny := (f) + (x) - f",
        "f := ratency(1, 2)\nx := 3\ny := x * -(x + f) + -x",
        "f := ratency(1, 2)\nx := 3\ny := floor(f) + floor(x) * ceil(x) - ceil(f)",
        "f := ratency(1, 2)\nx := 3\ny := hShift(f, (x)) /\\ (f) \\/ (x) - - x",
        "f := ratency(1, 2)\nx := 3\nassert(-(x) < (x) + 1)",
        "f := ratency(1, 2)\nplot(f, main = \"a\" + 1 + \"b\", xlim = [-1, +2])",
        "f := ratency(1, 2)\nx := 3\nplot(f, xlim = [-x, +x])",
        "f := uaf( [(0, 0)]](0, 0) - 1 (1, -1)]](1, -1) + 1 (+Infinity, +Infinity)[ )",
        "f := ratency(1, 2)\ng := f comp (f) + 4 div (2)",
    ];

    [Theory]
    [MemberData(nameof(TypedPunctuationPrograms))]
    public void TypedPunctuationKeepsTheOrdinaryTree(string source)
    {
        var ordinary = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: false);
        var typed = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: true);

        var expected = ordinary.Parser.program();
        var actual = typed.Parser.program();

        Assert.Empty(ordinary.Errors);
        Assert.Empty(typed.Errors);
        Assert.Equal(Nodes(expected).Select(Describe), Nodes(actual).Select(Describe));
        Assert.DoesNotContain(Nodes(actual).OfType<ITerminalNode>(), t => Parser.IsLookaheadOnlyKind(t.Symbol.Type));
    }

    /// <summary>Cases for <see cref="LookaheadSeesTheKindOfEachToken"/>.</summary>
    public static TheoryData<string, int, int> LookaheadKinds => new()
    {
        { "(f) + 1", 0, Parser.FUNCTION_BRACKET },
        { "(x) + f", 0, Parser.NUMBER_BRACKET },
        { "(x) + f", 3, Parser.FUNCTION_PLUS },
        { "f + (x)", 1, Parser.NUMBER_PLUS },
        { "f - x", 1, Parser.NUMBER_MINUS },
        { "x /\\ f", 1, Parser.FUNCTION_WEDGE },
        { "f \\/ x", 1, Parser.NUMBER_VEE },
        { "x * - f", 2, Parser.MINUS },
        { "x - - f", 1, Parser.FUNCTION_MINUS },
        { "x - - f", 2, Parser.MINUS },
        { "-x", 0, Parser.MINUS },
        { "floor(f)", 0, Parser.FUNCTION_FLOOR },
        { "ceil(x)", 0, Parser.NUMBER_CEIL },
        // A parenthesis after a first endpoint opens another endpoint or a grouped slope.
        { "[(0,0)(1,2)]", 6, Parser.ENDPOINT_BRACKET },
        { "[(0,0)(hDev(zero,zero)+2)(1,2)]", 6, Parser.NUMBER_BRACKET },
        { "f(x)", 1, Parser.LeftParenthesis },
        { "hShift(f, (x))", 1, Parser.LeftParenthesis },
        { "hShift(f, (x))", 4, Parser.NUMBER_BRACKET },
        { "(x) (f)", 3, Parser.LeftParenthesis },
        { "[(x)", 1, Parser.LeftParenthesis },
    };

    // The kind lookahead sees for the token at the given position, with f a function and x a number: a '(' or a + or - where an operand starts is a grouping bracket or a sign.
    [Theory]
    [MemberData(nameof(LookaheadKinds))]
    public void LookaheadSeesTheKindOfEachToken(string source, int position, int kind)
    {
        var parse = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: true);
        parse.Parser.SetVariableType("f", Parser.VariableType.Function);
        parse.Parser.SetVariableType("x", Parser.VariableType.Number);

        Assert.Equal(kind, parse.Parser.TokenStream.LA(position + 1));
    }

    // A kind lookahead saw is worked out again once a declaration changes, until the parser consumes its token.
    [Fact]
    public void LookaheadSeesTheKindUnderTheCurrentDeclarations()
    {
        var parse = MppgParsing.Create("(x) + 1", ErrorRecovery.CollectAll, typedNames: true);
        parse.Parser.SetVariableType("x", Parser.VariableType.Number);
        Assert.Equal(Parser.NUMBER_BRACKET, parse.Parser.TokenStream.LA(1));

        parse.Parser.SetVariableType("x", Parser.VariableType.Function);

        Assert.Equal(Parser.FUNCTION_BRACKET, parse.Parser.TokenStream.LA(1));
    }

    // A word that is a name in the version of the script does not start an operand after it: the '(' after it opens its sample.
    [Fact]
    public void ABracketAfterAWordUsedAsANameDoesNotGroup()
    {
        var parse = MppgParsing.Create("#!syntax version 1.2\nx := mod (x)", ErrorRecovery.CollectAll, typedNames: true);
        parse.Parser.SetVariableType("x", Parser.VariableType.Number);
        parse.Tokens.Fill();
        var bracket = parse.Tokens.GetTokens().Last(t => t.Text == "(").TokenIndex;

        Assert.Equal(Parser.LeftParenthesis, parse.Parser.TokenStream.LA(bracket + 1));
    }

    /// <summary>Cases for <see cref="ABracketAfterAnOperatorGroups"/>.</summary>
    public static TheoryData<string> OperandPrecursors => new()
    {
        ":=",
        "+",
        "-",
        "*",
        "/",
        "*_",
        "*^",
        "/_",
        "/^",
        "/\\",
        "\\/",
        "(",
        ",",
        "=",
        "!=",
        "<",
        "<=",
        ">",
        ">=",
        "comp",
        "div",
        "mod",
        "\n",
    };

    // Every token after which an operand starts makes the '(' after it a grouping bracket, and a word among them does only as an operator, not as a name.
    [Theory]
    [MemberData(nameof(OperandPrecursors))]
    public void ABracketAfterAnOperatorGroups(string precursor)
    {
        var parse = MppgParsing.Create($"x {precursor} (x)", ErrorRecovery.CollectAll, typedNames: true);
        parse.Parser.SetVariableType("x", Parser.VariableType.Number);
        parse.Tokens.Fill();
        var bracket = parse.Tokens.GetTokens().Last(t => t.Text == "(").TokenIndex;

        Assert.Equal(Parser.NUMBER_BRACKET, parse.Parser.TokenStream.LA(bracket + 1));
        Assert.Equal("(", parse.Parser.TokenStream.Get(bracket).Text);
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

    [Fact]
    public void UntypedReparseStopsTheTypedPassAtTheFirstParserError()
    {
        const string source = "x := 1 +\ny := 2 *\n";
        var parses = new Dictionary<bool, MppgParse>();

        MppgParsing.Read(
            DiagnosticParse.UntypedReparse,
            typedNames => parses[typedNames] = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: typedNames),
            parse => parse.Parser.program());

        Assert.Equal(1, Assert.Single(parses[true].Errors).Line);
        Assert.Equal([1, 2], parses[false].Errors.Select(e => e.Line).Distinct());
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void UntypedReparseReportsAProgramsErrors(string source)
    {
        var ordinary = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: false);
        ordinary.Parser.program();

        var program = Program.FromText(source, null, diagnostics: DiagnosticParse.UntypedReparse);

        Assert.NotEmpty(ordinary.Errors);
        Assert.Equal(ordinary.Errors.Select(Display), program.Errors.Select(Display));
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void TypedParseReportsAProgramsErrors(string source)
    {
        var typed = MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: true);
        typed.Parser.program();

        var program = Program.FromText(source, null, diagnostics: DiagnosticParse.TypedParse);

        Assert.NotEmpty(typed.Errors);
        Assert.Equal(typed.Errors.Select(Display), program.Errors.Select(Display));
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void UntypedReparseReportsAConversionsFirstError(string source)
    {
        var ordinary = MppgParsing.Create(source, ErrorRecovery.FirstError, typedNames: false);
        Assert.Throws<Antlr4.Runtime.Misc.ParseCanceledException>(() => ordinary.Parser.program());

        var error = Assert.Throws<SyntaxErrorException>(() => Program.ToNancyCode(source, diagnostics: DiagnosticParse.UntypedReparse));

        Assert.Equal(Display(ordinary.Errors[0]), Display(error.Error!));
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void TypedParseReportsAConversionsFirstError(string source)
    {
        var typed = MppgParsing.Create(source, ErrorRecovery.FirstError, typedNames: true);
        Assert.Throws<Antlr4.Runtime.Misc.ParseCanceledException>(() => typed.Parser.program());

        var error = Assert.Throws<SyntaxErrorException>(() => Program.ToNancyCode(source, diagnostics: DiagnosticParse.TypedParse));

        Assert.Equal(Display(typed.Errors[0]), Display(error.Error!));
    }

    // Only the typed parse reads an invalid input, and it keeps recovering to collect every error.
    [Fact]
    public void TypedParseReportsItsOwnErrors()
    {
        const string source = "x := 1 +\ny := 2 *\n";
        var passes = new List<bool>();

        var program = MppgParsing.Read(
            DiagnosticParse.TypedParse,
            typedNames =>
            {
                passes.Add(typedNames);
                return MppgParsing.Create(source, ErrorRecovery.CollectAll, typedNames: typedNames);
            },
            parse =>
            {
                parse.Parser.program();
                return parse;
            });

        Assert.Equal([true], passes);
        Assert.Equal([1, 2], program.Errors.Select(e => e.Line).Distinct());
    }

    /// <summary>Checks the default against an input on which the two parses disagree.</summary>
    [Fact]
    public void TheDefaultReportsTheTypedError()
    {
        const string source = "f := bucket(2, 5)\ng := (f (f))";
        var typed = Program.FromText(source, null, diagnostics: DiagnosticParse.TypedParse).Errors.Select(Display).ToArray();
        var ordinary = Program.FromText(source, null, diagnostics: DiagnosticParse.UntypedReparse).Errors.Select(Display).ToArray();
        Assert.NotEmpty(typed);
        Assert.NotEqual(typed, ordinary);
        Assert.Equal(typed, Program.FromText(source).Errors.Select(Display));
    }

    /// <summary>Checks each public overload that supplies a default diagnostic parse.</summary>
    [Fact]
    public void PublicEntryPointsUseTypedDiagnosticsByDefault()
    {
        (Type Type, string Method)[] entries =
        [
            (typeof(Program), "FromText"), (typeof(Program), "ToNancyCode"), (typeof(Program), "ToNancyCodeTree"),
            (typeof(Statements.Statement), "FromLine"), (typeof(ExpressionParsing), "Parse")
        ];
        foreach (var (type, method) in entries)
        {
            var parameters = type.GetMethods().Where(m => m.Name == method)
                .SelectMany(m => m.GetParameters()).Where(p => p.Name == "diagnostics" && p.IsOptional).ToList();
            Assert.NotEmpty(parameters);
            Assert.All(parameters, p => Assert.Equal(DiagnosticParse.TypedParse, p.DefaultValue));
        }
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
