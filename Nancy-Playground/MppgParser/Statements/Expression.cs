using Unipi.Nancy.Expressions;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Playground.MppgParser;
using Unipi.Nancy.Playground.MppgParser.Visitors;

namespace Unipi.Nancy.Playground.MppgParser.Statements;

/// <summary>
/// One expression of a statement, from the parse tree it was written as to the value it computes.
/// </summary>
public class Expression
{
    private enum ExpressionSourceType
    {
        ExpressionContext,
        NancyExpression,
        VariableName
    }

    private ExpressionSourceType SourceType { get; init; }

    /// <summary>
    /// The kind the expression resolves to, undetermined until it is parsed.
    /// </summary>
    public ExpressionType ExpressionType =>
        NancyExpression switch
        {
            CurveExpression => ExpressionType.Function,
            RationalExpression => ExpressionType.Number,
            _ => ExpressionType.Undetermined
        };

    /// <summary>
    /// The expression as Nancy builds it, once the parse tree has been visited.
    /// </summary>
    public IExpression? NancyExpression { get; internal set; }

    /// <summary>
    /// With <see cref="ExpressionStorage.Spans"/>, each access reparses the source span and returns a fresh detached tree.
    /// With <see cref="ExpressionStorage.Trees"/> or an explicitly supplied context, each access returns the same detached context.
    /// Expressions constructed from a name or a Nancy value return null.
    /// </summary>
    public Unipi.MppgParser.Grammar.MppgParser.ExpressionContext? ExpressionContext
    {
        get
        {
            if (source is null) return context;
            var parsed = source.Parse();
            DetachedExpressionTree.Detach(parsed);
            return parsed;
        }
    }

    private readonly Unipi.MppgParser.Grammar.MppgParser.ExpressionContext? context;
    private readonly ExpressionSource? source;

    internal Expression(ExpressionSource source)
    {
        this.source = source;
        SourceType = ExpressionSourceType.ExpressionContext;
    }

    /// <summary>
    /// The warnings raised while the expression was resolved, e.g. a mismatch between a declared value and the one the value actually takes.
    /// </summary>
    public IReadOnlyList<string> ExecutionWarnings { get; private set; } = [];

    /// <summary>
    /// The name, where the expression is a reference to a variable.
    /// </summary>
    public string? VariableName { get; private set; }

    /// <summary>
    /// An expression already built with Nancy.
    /// </summary>
    public Expression(IExpression expression)
    {
        NancyExpression = expression;
        SourceType = ExpressionSourceType.NancyExpression;
    }

    /// <summary>
    /// An expression still to be visited, retaining its original ANTLR contexts.
    /// </summary>
    /// <remarks>
    /// Takes ownership of the supplied tree and detaches it in place.
    /// This clears the root's parent link, replaces terminal nodes and tokens and discards recognition exceptions.
    /// Read any recognition exceptions and diagnostics before passing the tree to this constructor.
    /// Afterwards the caller must no longer treat the original tree as intact.
    /// </remarks>
    public Expression(Unipi.MppgParser.Grammar.MppgParser.ExpressionContext context)
    {
        DetachedExpressionTree.Detach(context);
        this.context = context;
        SourceType = ExpressionSourceType.ExpressionContext;
    }

    /// <summary>
    /// An expression that is a reference to the variable of the given name.
    /// </summary>
    public Expression(string variableName)
    {
        VariableName = variableName;
        SourceType = ExpressionSourceType.VariableName;
    }

    /// <summary>
    /// The expression <paramref name="context"/> builds, wrapped to be used as a statement operand.
    /// </summary>
    public static Expression FromTree(Unipi.MppgParser.Grammar.MppgParser.ExpressionContext context, State? state)
    {
        var expression = ParseTree(context, state);
        return new Expression(expression);
    }

    /// <summary>
    /// Visits <paramref name="context"/> and returns the expression it builds.
    /// </summary>
    public static IExpression ParseTree(Unipi.MppgParser.Grammar.MppgParser.ExpressionContext context, State? state)
    {
        var visitor = new ExpressionVisitor(state);
        var expression = visitor.Visit(context);
        return expression;
    }

    /// <summary>
    /// Resolves the expression against <paramref name="state"/>, which a tree or a variable name needs before it can be computed.
    /// </summary>
    public void ParseTree(State state)
    {
        using var phase = new PhaseEvents.Scope(Phase.Construction);
        switch (SourceType)
        {
            case ExpressionSourceType.ExpressionContext:
            {
                var tree = source?.Parse() ?? context
                    ?? throw new InvalidOperationException("Invalid state: no expression context");
                var visitor = new Visitors.ExpressionVisitor(state);
                NancyExpression = visitor.Visit(tree);
                ExecutionWarnings = visitor.Warnings;
                break;
            }
            case ExpressionSourceType.NancyExpression:
            {
                // do nothing
                break;
            }
            case ExpressionSourceType.VariableName:
            {
                if(string.IsNullOrWhiteSpace(VariableName))
                    throw new InvalidOperationException("Invalid state: no variable name");
                var expression = state.GetVariable(VariableName);
                NancyExpression = expression;
                break;
            }
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    /// <summary>
    /// Computes the value using each expression node's own settings.
    /// </summary>
    public (Curve? function, Rational? number) Compute() => Compute(null);

    /// <summary>
    /// Computes the value, as a curve or as a number depending on which kind it resolves to,
    /// under the settings of <paramref name="state"/>.
    /// </summary>
    public (Curve? function, Rational? number) Compute(State? state)
    {
        if (NancyExpression is CurveExpression ce)
            return (ce.ComputeIn(state), null);
        else if (NancyExpression is RationalExpression re)
            return (null, re.ComputeIn(state));
        else
            throw new InvalidOperationException("No expression was parsed!");
    }
}
