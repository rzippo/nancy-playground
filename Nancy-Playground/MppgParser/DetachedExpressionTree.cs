using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Grammar = Unipi.MppgParser.Grammar.MppgParser;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// Releases the surrounding program and token sources while retaining the original ANTLR contexts.
/// </summary>
internal static class DetachedExpressionTree
{
    /// <summary>Severs the root parent link and replaces token references throughout the supplied expression tree.</summary>
    public static void Detach(ParserRuleContext root)
    {
        root.Parent = null;
        var tokens = new Dictionary<IToken, IToken>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<IParseTree>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (node is ParserRuleContext context)
            {
                context.exception = null;
                context.Start = Copy(context.Start);
                context.Stop = Copy(context.Stop);
                // Labels and terminal nodes must share the same detached token.
                switch (context)
                {
                    case Grammar.FunctionShiftMinMaxRevContext reverse:
                        reverse.op = Copy(reverse.op);
                        break;
                    case Grammar.FunctionShiftMinMaxSuffixContext shift:
                        shift.op = Copy(shift.op);
                        break;
                    case Grammar.FunctionSumSubMinMaxSuffixContext sum:
                        sum.op = Copy(sum.op);
                        break;
                    case Grammar.NumberSumSubMinMaxContext numberSum:
                        numberSum.op = Copy(numberSum.op);
                        break;
                    case Grammar.NumberProductMulDivContext product:
                        product.op = Copy(product.op);
                        break;
                    case Grammar.FunctionSampleContext sample:
                        sample.tilde = Copy(sample.tilde);
                        sample.side = Copy(sample.side);
                        break;
                    case Grammar.SegmentContext segment:
                        segment.close = Copy(segment.close);
                        break;
                }
                for (var i = 0; i < context.ChildCount; i++)
                    if (context.GetChild(i) is ITerminalNode terminal)
                    {
                        TerminalNodeImpl detached = terminal is IErrorNode
                            ? new ErrorNodeImpl(Copy(terminal.Symbol)!)
                            : new TerminalNodeImpl(Copy(terminal.Symbol)!);
                        detached.Parent = context;
                        context.children[i] = detached;
                    }
            }

            for (var i = 0; i < node.ChildCount; i++)
                pending.Push(node.GetChild(i));
        }

        IToken? Copy(IToken? token)
        {
            if (token is null) return null;
            if (tokens.TryGetValue(token, out var copy)) return copy;
            copy = DetachedToken.Copy(token)!;
            tokens.Add(token, copy);
            return copy;
        }
    }
}
