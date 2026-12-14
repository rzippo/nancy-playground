using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Source coordinates and the original name types needed to parse one expression again.
/// Contains no syntax nodes or execution values.
/// </summary>
internal sealed class ExpressionSource
{
    private readonly ProgramSource source;
    private readonly SyntaxVersion version;
    private readonly int start, end, line, column, tokenIndex, invokingState;
    private readonly KeyValuePair<string, Grammar.VariableType>[] variableTypes;

    /// <summary>Records the span and variable types of a complete expression parsed from the supplied source with the given version.</summary>
    public ExpressionSource(ProgramSource source, Grammar.ExpressionContext context, SyntaxVersion version)
    {
        this.source = source;
        this.version = version;
        start = context.Start.StartIndex;
        end = context.Stop.StopIndex + 1;
        line = context.Start.Line;
        column = context.Start.Column;
        tokenIndex = context.Start.TokenIndex;
        invokingState = context.invokingState;

        // Read the types ANTLR actually recognized, before a later assignment changes its table.
        var names = new Dictionary<string, Grammar.VariableType>(StringComparer.Ordinal);
        var pending = new Stack<IParseTree>();
        pending.Push(context);
        while (pending.TryPop(out var node))
        {
            if (node is Grammar.FunctionVariableExpContext or Grammar.FunctionNameContext)
                names[node.GetText()] = Grammar.VariableType.Function;
            else if (node is Grammar.EncNumberVariableExpContext)
                names[node.GetText()] = Grammar.VariableType.Number;
            for (var i = 0; i < node.ChildCount; i++) pending.Push(node.GetChild(i));
        }
        variableTypes = names.ToArray();
    }

    /// <summary>Reparses the expression with its original name types and restores absolute token and character positions.</summary>
    public Grammar.ExpressionContext Parse()
    {
        using var phase = new PhaseEvents.Scope(Phase.Replay);
        var (parse, entry) = MppgParsing.Read(
            DiagnosticParse.UntypedReparse,
            typedNames =>
            {
                var created = MppgParsing.Create(source.Slice(start, end), ErrorRecovery.FirstError, version, typedNames: typedNames);
                created.Parser.SetVariableTypes(variableTypes);
                created.Lexer.Line = line;
                created.Lexer.Column = column;
                return created;
            },
            static parse => (parse, parse.ParseOrThrow(static parser => parser.expressionEntry())));
        var result = entry.expression();

        // The local parse has the original line/column; restore absolute character and token indices.
        foreach (var token in (parse.Parser.Names?.Copies ?? []).Concat(parse.Tokens.GetTokens().OfType<CommonToken>()))
        {
            token.Text = token.Text;
            token.StartIndex += start;
            token.StopIndex += start;
            token.TokenIndex += tokenIndex;
        }
        result.Parent = null;
        result.invokingState = invokingState;
        return result;
    }
}
