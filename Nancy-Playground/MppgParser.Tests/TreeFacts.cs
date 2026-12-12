using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>Describes a parse tree by its contexts, tokens and positions.</summary>
internal static class TreeFacts
{
    internal static IEnumerable<string> Fingerprint(IParseTree root)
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
}
