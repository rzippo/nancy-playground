using Unipi.Nancy.Expressions;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

public partial class ExpressionVisitor
{
    /// <summary>Builds a sample at a point or its one-sided limit.</summary>
    public override IExpression VisitFunctionSample(Unipi.MppgParser.Grammar.MppgParser.FunctionSampleContext context)
    {
        var curve = State.GetFunctionVariable(context.functionName().GetText());
        if (context.numberExpression().Accept(this) is not RationalExpression time)
            throw new Exception($"Invalid expression \"{context.GetJoinedText()}\"");

        return context.side?.Type switch
        {
            null => curve.ValueAt(time),
            Unipi.MppgParser.Grammar.MppgParser.MINUS => curve.LeftLimitAt(time),
            Unipi.MppgParser.Grammar.MppgParser.PLUS => curve.RightLimitAt(time),
            _ => throw new InvalidOperationException("Unknown sample side")
        };
    }

    /// <summary>
    /// Builds the expression of <c>hDev</c>, the horizontal deviation between two curves.
    /// </summary>
    public override IExpression VisitFunctionHorizontalDeviation(
        Unipi.MppgParser.Grammar.MppgParser.FunctionHorizontalDeviationContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var ilE = context.GetChild(2).Accept(this);
        var irE = context.GetChild(4).Accept(this);

        if (ilE is CurveExpression lCE && irE is CurveExpression rCE)
        {
            var rationalExp = Expressions.Expressions.HorizontalDeviation(lCE, rCE);
            return rationalExp;
        }
        else
        {
            throw new Exception($"Invalid expression \"{context.GetJoinedText()}\"");
        }
    }

    /// <summary>
    /// Builds the expression of <c>vDev</c>, the vertical deviation between two curves.
    /// </summary>
    public override IExpression VisitFunctionVerticalDeviation(
        Unipi.MppgParser.Grammar.MppgParser.FunctionVerticalDeviationContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var ilE = context.GetChild(2).Accept(this);
        var irE = context.GetChild(4).Accept(this);

        if (ilE is CurveExpression lCE && irE is CurveExpression rCE)
        {
            var rationalExp = Expressions.Expressions.VerticalDeviation(lCE, rCE);
            return rationalExp;
        }
        else
        {
            throw new Exception($"Invalid expression \"{context.GetJoinedText()}\"");
        }
    }

    /// <summary>
    /// Builds the expression of <c>zDev</c>, the z-deviation between two curves.
    /// </summary>
    public override IExpression VisitFunctionZDeviation(
        Unipi.MppgParser.Grammar.MppgParser.FunctionZDeviationContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var ilE = context.GetChild(2).Accept(this);
        var irE = context.GetChild(4).Accept(this);

        if (ilE is CurveExpression lCE && irE is CurveExpression rCE)
        {
            var rationalExp = Expressions.Expressions.ZDeviation(lCE, rCE);
            return rationalExp;
        }
        else
        {
            throw new Exception($"Invalid expression \"{context.GetJoinedText()}\"");
        }
    }
}