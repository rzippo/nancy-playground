namespace Unipi.MppgParser.Grammar;

// The scalar belongs to the product start or, for a product opening a sum, to the enclosing sum start.
public partial class MppgParser
{
    private static NumberProductExpressionContext ScalarSide(Antlr4.Runtime.ParserRuleContext tail) => tail.Parent switch
    {
        FunctionScalarFirstContext first => first.numberProductExpression(),
        FunctionScalarFirstChainContext { Parent: FunctionSumScalarStartContext { } start }
            when start.numberExpression() is NumberSumAtomContext atom => atom.numberProductExpression(),
        _ => throw new InvalidOperationException($"Unexpected scalar side of a scalar-first operation under {tail.Parent?.GetType().Name}")
    };

    public partial class FunctionShiftMinMaxRevContext
    {
        /// <summary>The number before the shift operator.</summary>
        public NumberExpressionContext numberExpression() => ((FunctionSumScalarStartContext)Parent).numberExpression();
    }

    public partial class FunctionScalarMulRevContext
    {
        /// <summary>The scalar operand that precedes the operator.</summary>
        public NumberProductExpressionContext numberProductExpression() => ScalarSide(this);
    }

    public partial class FunctionScalarDeconvolutionRevContext
    {
        /// <summary>The scalar operand that precedes the operator.</summary>
        public NumberProductExpressionContext numberProductExpression() => ScalarSide(this);
    }

    public partial class FunctionScalarCompositionRevContext
    {
        /// <summary>The scalar operand that precedes the operator.</summary>
        public NumberProductExpressionContext numberProductExpression() => ScalarSide(this);
    }

    public partial class FunctionScalarScalarCompositionContext
    {
        /// <summary>The scalar operand that precedes the operator.</summary>
        public NumberProductExpressionContext numberProductExpression() => ScalarSide(this);
    }
}
