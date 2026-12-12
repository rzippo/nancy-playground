using System.Text;
using System.Text.RegularExpressions;
using Unipi.MppgParser.Grammar;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Utility;
using Unipi.Nancy.Playground.MppgParser.Visitors.CodeGeneration;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

class ToNancyExpressionsCodeVisitor : MppgBaseVisitor<List<string>>
{
    private readonly HashSet<string> DeclaredVariables = [];
    private readonly SyntaxVersion _syntaxVersion;
    private readonly string _evaluationSettingsCode;
    private readonly bool _clearOperands;

    public ToNancyExpressionsCodeVisitor(SyntaxVersion syntaxVersion = default, CacheSettings? cacheSettings = null)
    {
        _syntaxVersion = syntaxVersion == default ? SyntaxVersion.Latest : syntaxVersion;
        _clearOperands = cacheSettings?.ClearOperandsWhenComputed == true;
        _evaluationSettingsCode = cacheSettings is null ? "" : CachePolicyCode.ExpressionSettings(cacheSettings);
    }

    public override List<string> VisitExpression(Unipi.MppgParser.Grammar.MppgParser.ExpressionContext context) =>
        context.GetChild(0).Accept(this);

    public override List<string> VisitFunctionEnclosedExpressionExp(
        Unipi.MppgParser.Grammar.MppgParser.FunctionEnclosedExpressionExpContext context) =>
        context.GetChild(0).Accept(this);

    
    public override List<string> VisitProgram(Unipi.MppgParser.Grammar.MppgParser.ProgramContext context)
    {
        var statementLineContexts = context.GetRuleContexts<Unipi.MppgParser.Grammar.MppgParser.StatementLineContext>();

        List<string> code = [
            $"#:package Unipi.Nancy.Expressions@{PackageVersions.NancyExpressions}",
            $"#:package Unipi.Nancy.Plots.ScottPlot@{PackageVersions.ScottPlot}",
        ];
        if (statementLineContexts.UsesTikzPlots())
            code.Add($"#:package Unipi.Nancy.Plots.Tikz@{PackageVersions.Tikz}");
        code.AddRange([
            string.Empty,
            "using System.Globalization;",
            "using System.IO;",
            "using Unipi.Nancy.Expressions;",
            "using Unipi.Nancy.NetworkCalculus;",
            "using Unipi.Nancy.MinPlusAlgebra;",
            "using Unipi.Nancy.Numerics;",
            "using Unipi.Nancy.Plots.ScottPlot;",
        ]);
        if (statementLineContexts.UsesTikzPlots())
            code.Add("using Unipi.Nancy.Plots.Tikz;");
        code.AddRange([
            string.Empty,
            "CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;",
        ]);

        foreach (var statementLineContext in statementLineContexts)
        {
            var statementLineCode = statementLineContext.Accept(this);
            if (statementLineCode.Count <= 0) continue;
            code.Add(string.Empty);
            code.AddRange(statementLineCode);
        }

        code.Add(string.Empty);
        code.Add("// END OF PROGRAM");

        code = CleanupReassignments(code);
        
        return code;
    }

    public override List<string> VisitStatementLine(Unipi.MppgParser.Grammar.MppgParser.StatementLineContext context)
    {
        var statementContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.StatementContext>(0);
        var inlineCommentContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.InlineCommentContext>(0);

        if (statementContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.EmptyContext>(0) is not null)
        {
            return [];
        }
        if (statementContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.VersionDirectiveContext>(0) is not null)
        {
            return [$"// {context.GetJoinedText()}"];
        }
        if (statementContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.CommentContext>(0) is not null)
        {
            var comment = statementContext.Accept(this).Single();
            if (inlineCommentContext != null)
            {
                var inlineComment = inlineCommentContext.GetJoinedText();
                comment = $"{comment} {inlineComment}";
            }
            return [comment];
        }
        else
        {
            List<string> code = [
                $"// code for: {MppgReformatVisitor.Reformat(context)}"
            ];
            
            var statementCode = statementContext.Accept(this);
            if(statementCode != null)
            {
                if (inlineCommentContext != null)
                {
                    var inlineComment = inlineCommentContext.GetJoinedText();
                    statementCode[^1] = $"{statementCode[^1]} // {inlineComment}";
                }
                code.AddRange(statementCode);
            }
            else
            {
                code.Add("// NOT IMPLEMENTED");
            }
            
            return code;
        }
    }

    public override List<string> VisitAssignment(Unipi.MppgParser.Grammar.MppgParser.AssignmentContext context)
    {
        var name = context.GetChild(0).GetText();
        var expressionContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.ExpressionContext>(0);
        
        var expressionCode = expressionContext.Accept(this);
        var lhs = DeclaredVariables.Contains(name)
            ? $"{name}"
            : $"{GetDeclarationType(expressionContext)} {name}";
        List<string> result;
        if (expressionCode is null || expressionCode.Count == 0)
            // throw new InvalidOperationException("Expression code empty");
            result = [$"// {lhs} = ...;"];
        else if (expressionCode.Count == 1)
            result = [$"{lhs} = {NameAssignedExpression(expressionCode.Single(), name)};"];
        else
        {
            expressionCode[^1] = $"{lhs} = {NameAssignedExpression(expressionCode[^1], name)};";
            result = expressionCode;
        }

        DeclaredVariables.Add(name);
        return result;
    }

    private string NameAssignedExpression(string expressionCode, string name)
        => _evaluationSettingsCode.Length == 0
            ? expressionCode
            : $"({expressionCode}).WithName({Microsoft.CodeAnalysis.CSharp.SyntaxFactory.Literal(name).ToFullString()})";

    private static string GetDeclarationType(
        Unipi.MppgParser.Grammar.MppgParser.ExpressionContext expressionContext) =>
        expressionContext.GetExpressionType() switch
        {
            ExpressionType.Function => "CurveExpression",
            ExpressionType.Number => "RationalExpression",
            _ => "var"
        };

    /// <summary>
    /// The number expression of one bound of a plot interval, checked to be a number: <c>xlim</c>/<c>ylim</c>
    /// take a scalar expression, e.g. a variable, not only a literal.
    /// </summary>
    private static Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext GetIntervalBound(
        Unipi.MppgParser.Grammar.MppgParser.IntervalContext intervalContext, int index, string optionName)
    {
        var boundContext = intervalContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.ExpressionContext>(index);
        if (boundContext.GetExpressionType() != ExpressionType.Number)
            throw new Exception($"'{optionName}' takes numbers, not functions.");
        return boundContext.numberExpression();
    }

    public override List<string> VisitExpressionCommand(Unipi.MppgParser.Grammar.MppgParser.ExpressionCommandContext context)
    {
        var expressionContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.ExpressionContext>(0);
        var expression = expressionContext.Accept(this).Single();

        if (expressionContext.GetExpressionType() == ExpressionType.Function)
            return [$"Console.WriteLine(({expression}).Compute({_evaluationSettingsCode}).ToCodeString());"];
        else
            return [$"Console.WriteLine(({expression}).Compute({_evaluationSettingsCode}));"];
    }

    public override List<string> VisitPlotCommand(Unipi.MppgParser.Grammar.MppgParser.PlotCommandContext context)
    {
        var (functionsToPlot, argsDict, outPath) = ParsePlotArgs(
            context.GetRuleContexts<Unipi.MppgParser.Grammar.MppgParser.PlotArgContext>(),
            PlotOutputKind.Image);

        var lines = new List<string>();
        // Need to extract Curve objects from CurveExpression for plotting
        lines.Add("var plotBytes = ScottPlots.ToScottPlotImage(");
        lines.Add($"\t[{functionsToPlot.Select(f => $"{f}.Compute({_evaluationSettingsCode})").JoinText(", ")}],");
        lines.Add("\tsettings: new ScottPlotSettings(){");

        // now print the parsed arguments for ScottPlotSettings
        lines.AddRange(
            argsDict
                .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                .Select(kv => $"\t\t{kv.Key} = {kv.Value},")
        );

        lines.Add("\t}");
        lines.Add(");");

        if (!string.IsNullOrWhiteSpace(outPath))
        {
            lines.Add($"Console.WriteLine(Path.GetFullPath(\"{outPath}\"));");
            lines.Add($"File.WriteAllBytes(\"{outPath}\", plotBytes);");
        }
        else
        {
            lines.Add($"var plotTmpPath = Path.GetTempPath() + Guid.NewGuid().ToString() + \".png\";");
            lines.Add($"Console.WriteLine(plotTmpPath);");
            lines.Add($"File.WriteAllBytes(plotTmpPath, plotBytes);");
        }

        return lines;
    }

    public override List<string> VisitPlotTikzCommand(Unipi.MppgParser.Grammar.MppgParser.PlotTikzCommandContext context)
    {
        var (functionsToPlot, argsDict, outPath) = ParsePlotArgs(
            context.GetRuleContexts<Unipi.MppgParser.Grammar.MppgParser.PlotArgContext>(),
            PlotOutputKind.Tikz);

        var lines = new List<string>();
        // Need to extract Curve objects from CurveExpression for plotting
        lines.Add("var plotTikzCode = TikzPlots.ToTikzPlotCode(");
        lines.Add($"\t[{functionsToPlot.Select(f => $"{f}.Compute({_evaluationSettingsCode})").JoinText(", ")}],");
        lines.Add($"\t[{functionsToPlot.Select(f => $"\"{f}\"").JoinText(", ")}],");
        lines.Add("\tsettings: new TikzPlotSettings(){");

        // now print the parsed arguments for TikzPlotSettings
        lines.AddRange(
            argsDict
                .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                .Select(kv => $"\t\t{kv.Key} = {kv.Value},")
        );

        lines.Add("\t}");
        lines.Add(");");

        if (!string.IsNullOrWhiteSpace(outPath))
        {
            lines.Add($"Console.WriteLine(Path.GetFullPath(\"{outPath}\"));");
            lines.Add($"File.WriteAllText(\"{outPath}\", plotTikzCode);");
        }
        else
        {
            // the TikZ code is the output of the command
            lines.Add($"Console.WriteLine(plotTikzCode);");
        }

        return lines;
    }

    /// <summary>
    /// Parses the arguments shared by <c>plot</c> and <c>plotTikz</c>,
    /// i.e. the functions to plot and the plot settings, the latter as C# code for each property.
    /// </summary>
    /// <param name="args">The argument contexts of the plot command.</param>
    /// <param name="outputKind">The kind of output of the plot command, which determines the extension of the <c>out</c> option.</param>
    private (List<string> FunctionsToPlot, Dictionary<string, string> Settings, string OutPath) ParsePlotArgs(
        Unipi.MppgParser.Grammar.MppgParser.PlotArgContext[] args,
        PlotOutputKind outputKind)
    {
        var functionNameContexts = args
            .Select(arg => arg.GetChild<Unipi.MppgParser.Grammar.MppgParser.FunctionNameContext>(0))
            .Where(ctx => ctx != null);
        var plotOptionContexts = args
            .Select(arg => arg.GetChild<Unipi.MppgParser.Grammar.MppgParser.PlotOptionContext>(0))
            .Where(ctx => ctx != null);

        var functionsToPlot = functionNameContexts
            .Select(ctx => ctx.GetText())
            .ToList();

        var outPath = string.Empty;

        var argsDict = new Dictionary<string, string>();
        if (outputKind == PlotOutputKind.Image)
        {
            // populate then print dictionary, to mimic default values of PlotSettings
            // this is skipped for TikZ plots, as Nancy.Plots.Tikz has its own defaults for these
            argsDict["Title"] = "string.Empty";
            argsDict["XLabel"] = "string.Empty";
            argsDict["YLabel"] = "string.Empty";
        }

        foreach (var plotArgContext in plotOptionContexts)
        {
            var argName = plotArgContext.GetChild(0).GetText();
            var argString = plotArgContext.GetChild(2).GetText()
                .TrimQuotes();

            switch (argName)
            {
                case "main":
                case "title":
                {
                    var stringContext = plotArgContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.StringExpressionContext>(0);
                    var formattableString = stringContext.Accept(this);
                    if (formattableString is not null && formattableString.Count == 1)
                        argsDict["Title"] = formattableString.Single();
                    break;
                }

                case "xlim":
                {
                    var intervalContext = plotArgContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.IntervalContext>(0);
                    var leftLimit = WrapRationalExpressionIfNeeded(GetIntervalBound(intervalContext, 0, "xlim"));
                    var rightLimit = WrapRationalExpressionIfNeeded(GetIntervalBound(intervalContext, 1, "xlim"));
                    argsDict["XLimit"] = $"new Interval({leftLimit}, {rightLimit})";
                    break;
                }

                case "ylim":
                {
                    var intervalContext = plotArgContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.IntervalContext>(0);
                    var leftLimit = WrapRationalExpressionIfNeeded(GetIntervalBound(intervalContext, 0, "ylim"));
                    var rightLimit = WrapRationalExpressionIfNeeded(GetIntervalBound(intervalContext, 1, "ylim"));
                    argsDict["YLimit"] = $"new Interval({leftLimit}, {rightLimit})";
                    break;
                }

                case "xlab":
                {
                    var stringContext = plotArgContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.StringExpressionContext>(0);
                    var formattableString = stringContext.Accept(this);
                    if (formattableString is not null && formattableString.Count == 1)
                        argsDict["XLabel"] = formattableString.Single();
                    break;
                }

                case "ylab":
                {
                    var stringContext = plotArgContext.GetChild<Unipi.MppgParser.Grammar.MppgParser.StringExpressionContext>(0);
                    var formattableString = stringContext.Accept(this);
                    if (formattableString is not null && formattableString.Count == 1)
                        argsDict["YLabel"] = formattableString.Single();
                    break;
                }

                case "out":
                {
                    outPath = PlotOutPath.Resolve(argString, outputKind);
                    break;
                }

                case "styles":
                {
                    if (!PlotLineStyles.TryParse(argString, out var choice))
                        throw new InvalidOperationException(PlotLineStyles.Rejects(argString));
                    if (!choice.UseLineStyles)
                        argsDict["UseLineStyles"] = "false";
                    if (choice.Cycle is { } cycle)
                        argsDict["LineStyles"] = CodeGeneration.NancyCodeTreeBuilder.LineStylesCode(cycle);
                    break;
                }

                case "grid":
                {
                    // option not implemented in Nancy.Plots
                    break;
                }

                case "bg":
                {
                    // option not implemented in Nancy.Plots
                    break;
                }

                case "gui":
                {
                    // option not meaningful in convert
                    break;
                }

                default:
                    // do nothing
                    break;
            }
        }

        return (functionsToPlot, argsDict, outPath);
    }

    public override List<string> VisitAssertion(Unipi.MppgParser.Grammar.MppgParser.AssertionContext context)
    {
        var tail = context.assertionTail();

        if (tail.propertyName() is { } propertyNameContext)
        {
            var operandContext = context.expression();
            var operandExpr = operandContext.Accept(this).Single();
            var type = operandContext.GetExpressionType();
            var property = AssertProperties.Resolve(propertyNameContext.GetText(), type);
            if (!property.CanReadExpression(type, _clearOperands))
                operandExpr = ComputeExpression(operandExpr);
            var access = $"({operandExpr}).{property.NancyMember}";
            if (tail.notKeyword() is not null)
                access = $"(!{access})";

            return [$"Console.WriteLine(({access}).ToString().ToLower());"];
        }

        var leftExpressionContext = context.expression();
        var rightExpressionContext = tail.expression();
        var operatorContext = tail.assertionOperator();

        var leftExpressionCode = leftExpressionContext.Accept(this);
        var rightExpressionCode = rightExpressionContext.Accept(this);
        var operatorText = operatorContext.GetText();

        if (leftExpressionCode is null || leftExpressionCode.Count == 0 ||
            rightExpressionCode is null || rightExpressionCode.Count == 0)
        {
            return [$"// INNER EXPRESSION NOT IMPLEMENTED"];
        }

        var leftExpr = leftExpressionCode.Single();
        var rightExpr = rightExpressionCode.Single();
        var leftType = leftExpressionContext.GetExpressionType();
        var rightType = rightExpressionContext.GetExpressionType();

        // Map assertion operators to C# comparison operators
        var csharpOperator = operatorText switch
        {
            "=" => "==",
            "!=" => "!=",
            "<" => "<",
            "<=" => "<=",
            ">" => ">",
            ">=" => ">=",
            _ => "=="
        };

        if (leftType == ExpressionType.Function && rightType == ExpressionType.Number)
        {
            leftExpr = ComputeExpression(leftExpr);
            rightExpr = ToConstantCurveCode(ComputeExpression(rightExpr));
            rightType = ExpressionType.Function;
        }
        else if (leftType == ExpressionType.Number && rightType == ExpressionType.Function)
        {
            leftExpr = ToConstantCurveCode(ComputeExpression(leftExpr));
            rightExpr = ComputeExpression(rightExpr);
            leftType = ExpressionType.Function;
        }
        else
        {
            leftExpr = ComputeExpression(leftExpr);
            rightExpr = ComputeExpression(rightExpr);
        }

        if (leftType == ExpressionType.Function && rightType == ExpressionType.Function)
        {
            // For function equality, use Nancy's equivalence to treat different representations of the same curve as equal.
            if (csharpOperator == "==")
                return [$"Console.WriteLine(Curve.Equivalent({leftExpr}, {rightExpr}).ToString().ToLower());"];
            if (csharpOperator == "!=")
                return [$"Console.WriteLine((!Curve.Equivalent({leftExpr}, {rightExpr})).ToString().ToLower());"];
        }

        // In all other cases, C# operators will do the job
        return [
            $"Console.WriteLine(({leftExpr} {csharpOperator} {rightExpr}).ToString().ToLower());"
        ];
    }

    public override List<string> VisitStringExpression(Unipi.MppgParser.Grammar.MppgParser.StringExpressionContext context)
    {
        var visitor = new ComputableStringVisitor();
        var cs = context.Accept(visitor);
        if (cs is null)
            return [];
        else
        {
            var sb = new StringBuilder("$\"");
            foreach (var piece in cs.Pieces)
            {
                if (piece is string text)
                    sb.Append(CodeGeneration.GeneratedCode.InterpolatedText(text));
                else if (piece is Expression e)
                    sb.Append('{').Append(ComputeExpression(e.VariableName!)).Append('}');
                else
                    sb.Append($"{{{piece}}}");
            }
            sb.Append("\"");
            return [sb.ToString()];
        }
    }

    public override List<string> VisitEncNumberVariableExp(Unipi.MppgParser.Grammar.MppgParser.EncNumberVariableExpContext context)
    {
        var name = context.GetChild(0).GetText();
        return [name];
    }

    public override List<string> VisitComment(Unipi.MppgParser.Grammar.MppgParser.CommentContext context)
    {
        var text = context.GetJoinedText();
        return [$"// {text}"];
    }

    public override List<string> VisitFunctionVariableExp(Unipi.MppgParser.Grammar.MppgParser.FunctionVariableExpContext context)
    {
        var name = context.GetChild(0).GetText();
        return [name];
    }
    
    public override List<string> VisitFunctionName(Unipi.MppgParser.Grammar.MppgParser.FunctionNameContext context)
    {
        var name = context.GetChild(0).GetText();
        return [name];
    }

    public override List<string> VisitNumberLiteral(Unipi.MppgParser.Grammar.MppgParser.NumberLiteralContext context)
    {
        var visitor = new NumberLiteralVisitor();
        var number = context.Accept(visitor);
        // todo: this may be simplifiable in many cases
        return [$"Expressions.FromRational({number.ToExplicitCodeString()})"];
    }

    public override List<string> VisitFunctionBrackets(Unipi.MppgParser.Grammar.MppgParser.FunctionBracketsContext context)
    {
        var innerCode = context.GetChild(1).Accept(this).Single();
        return [$"( {innerCode} )"];
    }

    public override List<string> VisitEncNumberBrackets(Unipi.MppgParser.Grammar.MppgParser.EncNumberBracketsContext context)
    {
        var innerCode = context.numberExpression().Accept(this).Single();
        return [$"( {innerCode} )"];
    }

    #region Function binary operators

    public override List<string> VisitFunctionScalarMulRev(
        Unipi.MppgParser.Grammar.MppgParser.FunctionScalarMulRevContext context)
    {
        var first = context.numberProductExpression().Accept(this).Single();
        var second = context.functionUnaryExpression().Accept(this).Single();

        return [$"{second} * {first}"];
    }

    public override List<string> VisitFunctionScalarCompositionRev(
        Unipi.MppgParser.Grammar.MppgParser.FunctionScalarCompositionRevContext context)
    {
        var first = context.numberProductExpression().Accept(this).Single();
        _ = context.functionUnaryExpression().Accept(this).Single();

        return [ConstantCurveExpressionCode(first)];
    }

    public override List<string> VisitFunctionScalarDeconvolutionRev(
        Unipi.MppgParser.Grammar.MppgParser.FunctionScalarDeconvolutionRevContext context)
    {
        var first = context.numberProductExpression().Accept(this).Single();
        var second = context.functionUnaryExpression().Accept(this).Single();

        return [$"Expressions.Deconvolution({ConstantCurveExpressionCode(first)}, {second})"];
    }

    public override List<string> VisitFunctionScalarScalarComposition(
        Unipi.MppgParser.Grammar.MppgParser.FunctionScalarScalarCompositionContext context)
    {
        var first = context.numberProductExpression().Accept(this).Single();
        var second = context.numberUnaryExpression().Accept(this).Single();

        return [$"Expressions.Composition({ConstantCurveExpressionCode(first)}, {ConstantCurveExpressionCode(second)})"];
    }

    public override List<string> VisitFunctionSumChain(
        Unipi.MppgParser.Grammar.MppgParser.FunctionSumChainContext context)
    {
        var result = context.functionSumStart().Accept(this).Single();

        foreach (var suffix in context.functionSumSuffix())
        {
            result = suffix switch
            {
                Unipi.MppgParser.Grammar.MppgParser.FunctionSumSubMinMaxSuffixContext sum =>
                    ApplyFunctionFunctionSumCode(result, sum.op.Type, sum.functionProductExpression().Accept(this).Single()),
                Unipi.MppgParser.Grammar.MppgParser.FunctionShiftMinMaxSuffixContext shift =>
                    ApplyFunctionNumberSumCode(result, shift.op.Type, shift.numberProductExpression().Accept(this).Single()),
                _ => throw new InvalidOperationException($"Unexpected function sum suffix: {suffix.GetType().Name}")
            };
        }

        return [result];
    }

    public override List<string> VisitFunctionShiftMinMaxRev(
        Unipi.MppgParser.Grammar.MppgParser.FunctionShiftMinMaxRevContext context)
    {
        var first = context.numberExpression().Accept(this).Single();
        var second = context.functionProductExpression().Accept(this).Single();

        return [ApplyNumberFunctionSumCode(first, context.op.Type, second)];
    }

    public override List<string> VisitFunctionProductChain(Unipi.MppgParser.Grammar.MppgParser.FunctionProductChainContext context) =>
        ProductChain(context.functionProductStart(), context.functionProductSuffix());

    /// <summary>
    /// A scalar-first product chain that starts a curve sum; its scalar is a child of the sum start.
    /// </summary>
    public override List<string> VisitFunctionScalarFirstChain(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarFirstChainContext context) =>
        ProductChain(context.functionScalarFirstTail(), context.functionProductSuffix());

    /// <summary>
    /// A curve sum that starts with a curve: the product chain the curve starts.
    /// </summary>
    public override List<string> VisitFunctionSumFunctionStart(Unipi.MppgParser.Grammar.MppgParser.FunctionSumFunctionStartContext context) =>
        ProductChain(context.functionUnaryExpression(), context.functionProductSuffix());

    /// <summary>
    /// A curve sum that starts with a scalar: the tail after the scalar holds the operation.
    /// </summary>
    public override List<string> VisitFunctionSumScalarStart(Unipi.MppgParser.Grammar.MppgParser.FunctionSumScalarStartContext context) =>
        context.functionSumScalarTail().Accept(this);

    /// <summary>
    /// A scalar-first product: the tail after the scalar holds the operation.
    /// </summary>
    public override List<string> VisitFunctionScalarFirst(Unipi.MppgParser.Grammar.MppgParser.FunctionScalarFirstContext context) =>
        context.functionScalarFirstTail().Accept(this);

    /// <summary>
    /// A product chain given its first operand and its suffixes, folded left to right.
    /// </summary>
    private List<string> ProductChain(Antlr4.Runtime.Tree.IParseTree start, Unipi.MppgParser.Grammar.MppgParser.FunctionProductSuffixContext[] suffixes)
    {
        var result = start.Accept(this).Single();

        foreach (var suffix in suffixes)
        {
            result = suffix switch
            {
                Unipi.MppgParser.Grammar.MppgParser.FunctionMinPlusConvolutionSuffixContext convolution =>
                    $"{result}.Convolution({convolution.functionUnaryExpression().Accept(this).Single()})",
                Unipi.MppgParser.Grammar.MppgParser.FunctionScalarMulSuffixContext scalarMul =>
                    $"{result} * {scalarMul.numberUnaryExpression().Accept(this).Single()}",
                Unipi.MppgParser.Grammar.MppgParser.FunctionMaxPlusConvolutionSuffixContext convolution =>
                    $"{result}.MaxPlusConvolution({convolution.functionUnaryExpression().Accept(this).Single()})",
                Unipi.MppgParser.Grammar.MppgParser.FunctionMinPlusDeconvolutionSuffixContext deconvolution =>
                    $"{result}.Deconvolution({deconvolution.functionUnaryExpression().Accept(this).Single()})",
                Unipi.MppgParser.Grammar.MppgParser.FunctionScalarDivSuffixContext scalarDiv =>
                    $"{result} / {scalarDiv.numberUnaryExpression().Accept(this).Single()}",
                Unipi.MppgParser.Grammar.MppgParser.FunctionMaxPlusDeconvolutionSuffixContext deconvolution =>
                    $"{result}.MaxPlusDeconvolution({deconvolution.functionUnaryExpression().Accept(this).Single()})",
                Unipi.MppgParser.Grammar.MppgParser.FunctionCompositionContext composition =>
                    $"{result}.Composition({composition.functionUnaryExpression().Accept(this).Single()})",
                Unipi.MppgParser.Grammar.MppgParser.FunctionScalarCompositionSuffixContext scalarComposition =>
                    ConstantCurveExpressionCode($"{result}.ValueAt({scalarComposition.numberUnaryExpression().Accept(this).Single()})"),
                _ => throw new InvalidOperationException($"Unexpected function product suffix: {suffix.GetType().Name}")
            };
        }

        return [result];
    }

    private string ApplyFunctionFunctionSumCode(string left, int operationType, string right) =>
        operationType switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PLUS => $"{left} + {right}",
            Unipi.MppgParser.Grammar.MppgParser.MINUS => $"{left} - {right}",
            Unipi.MppgParser.Grammar.MppgParser.WEDGE => $"{left}.Minimum({right})",
            Unipi.MppgParser.Grammar.MppgParser.VEE => $"{left}.Maximum({right})",
            _ => throw new InvalidOperationException($"Unexpected operation type: {operationType}")
        };

    private string ApplyFunctionNumberSumCode(string left, int operationType, string right) =>
        operationType switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PLUS => $"({left}).VerticalShift({right})",
            Unipi.MppgParser.Grammar.MppgParser.MINUS => $"({left}).VerticalShift(-({right}))",
            Unipi.MppgParser.Grammar.MppgParser.WEDGE => $"{left}.Minimum({ConstantCurveExpressionCode(right)})",
            Unipi.MppgParser.Grammar.MppgParser.VEE => $"{left}.Maximum({ConstantCurveExpressionCode(right)})",
            _ => throw new InvalidOperationException($"Unexpected operation type: {operationType}")
        };

    private string ApplyNumberFunctionSumCode(string left, int operationType, string right) =>
        operationType switch
        {
            Unipi.MppgParser.Grammar.MppgParser.PLUS => $"({right}).VerticalShift({left})",
            Unipi.MppgParser.Grammar.MppgParser.MINUS => $"({right}).Negate().VerticalShift({left})",
            Unipi.MppgParser.Grammar.MppgParser.WEDGE => $"{right}.Minimum({ConstantCurveExpressionCode(left)})",
            Unipi.MppgParser.Grammar.MppgParser.VEE => $"{right}.Maximum({ConstantCurveExpressionCode(left)})",
            _ => throw new InvalidOperationException($"Unexpected operation type: {operationType}")
        };

    private string ConstantCurveExpressionCode(string value)
    {
        var wrappedValue = ComputeExpression(value);
        return $"Expressions.FromCurve({ToConstantCurveCode(wrappedValue)})";
    }

    #endregion

    #region Function unary operators

    public override List<string> VisitFunctionPositive(Unipi.MppgParser.Grammar.MppgParser.FunctionPositiveContext context)
    {
        var curve = context.functionUnaryExpression().Accept(this).Single();

        return [curve];
    }

    public override List<string> VisitFunctionNegative(Unipi.MppgParser.Grammar.MppgParser.FunctionNegativeContext context)
    {
        var curve = context.functionUnaryExpression().Accept(this).Single();

        return [$"({curve}).Negate()"];
    }

    public override List<string> VisitFunctionSubadditiveClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionSubadditiveClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).SubAdditiveClosure()"];
    }

    public override List<string> VisitFunctionSuperadditiveClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionSuperadditiveClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).SuperAdditiveClosure()"];
    }

    public override List<string> VisitFunctionHShift(Unipi.MppgParser.Grammar.MppgParser.FunctionHShiftContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();
        var shift = context.GetChild(4).Accept(this).Single();

        return [$"({curve}).HorizontalShift({shift})"];
    }

    public override List<string> VisitFunctionVShift(Unipi.MppgParser.Grammar.MppgParser.FunctionVShiftContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();
        var shift = context.GetChild(4).Accept(this).Single();

        return [$"({curve}).VerticalShift({shift})"];
    }

    public override List<string> VisitFunctionLowerPseudoInverse(Unipi.MppgParser.Grammar.MppgParser.FunctionLowerPseudoInverseContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).LowerPseudoInverse()"];
    }

    public override List<string> VisitFunctionUpperPseudoInverse(Unipi.MppgParser.Grammar.MppgParser.FunctionUpperPseudoInverseContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).UpperPseudoInverse()"];
    }

    public override List<string> VisitFunctionUpNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionUpNonDecreasingClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();
        
        return [$"({curve}).ToUpperNonDecreasing()"];
    }

    public override List<string> VisitFunctionNonNegativeUpNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionNonNegativeUpNonDecreasingClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();
        
        return [$"({curve}).ToNonNegative().ToUpperNonDecreasing()"];
    }

    public override List<string> VisitFunctionLowNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionLowNonDecreasingClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).ToLowerNonDecreasing()"];
    }

    public override List<string> VisitFunctionNonNegativeLowNonDecreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionNonNegativeLowNonDecreasingClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).ToNonNegative().ToLowerNonDecreasing()"];
    }

    public override List<string> VisitFunctionUpNonIncreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionUpNonIncreasingClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).ToUpperNonIncreasing()"];
    }

    public override List<string> VisitFunctionLowNonIncreasingClosure(Unipi.MppgParser.Grammar.MppgParser.FunctionLowNonIncreasingClosureContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).ToLowerNonIncreasing()"];
    }

    public override List<string> VisitFunctionLeftExt(Unipi.MppgParser.Grammar.MppgParser.FunctionLeftExtContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();
        
        return [$"({curve}).ToLeftContinuous()"];
    }

    public override List<string> VisitFunctionRightExt(Unipi.MppgParser.Grammar.MppgParser.FunctionRightExtContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();
        
        return [$"({curve}).ToRightContinuous()"];
    }

    public override List<string> VisitFunctionFloor(Unipi.MppgParser.Grammar.MppgParser.FunctionFloorContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).Floor()"];
    }

    public override List<string> VisitFunctionCeil(Unipi.MppgParser.Grammar.MppgParser.FunctionCeilContext context)
    {
        var curve = context.GetChild(2).Accept(this).Single();

        return [$"({curve}).Ceil()"];
    }

    #endregion Function unary operators
    
    #region Function constructors

    /// <summary>
    /// Determines if a context expression is a literal rational or a variable reference / computed value that resolves to a RationalExpression.
    /// In the latter case, the generated code computes the expression.
    /// </summary>
    private string WrapRationalExpressionIfNeeded(Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext context)
    {
        // todo: simplify code by omitting parentheses when not needed
        var expressionCode = context.Accept(this).Single(); 
        
        try {
            // Try to determine the actual type via ExpressionVisitor
            var expressionVisitor = new ExpressionVisitor(null);
            var expression = context.Accept(expressionVisitor);

            if(expression is RationalNumberExpression re)
                return re.Value.ToExplicitCodeString();
            else
                return ComputeExpression(expressionCode);
        }
        catch
        {
            // Fallback: if any error occurs, assume we need to wrap with .Compute()
            // Example: variable reference that is not known at this time
            return ComputeExpression(expressionCode);
        }
    }

    /// <summary>
    /// Emits the code that computes an expression.
    /// The expression is parenthesized so that Compute applies to all of it.
    /// </summary>
    private string ComputeExpression(string expressionCode)
    {
        return $"({expressionCode}).Compute({_evaluationSettingsCode})";
    }

    public override List<string> VisitRateLatency(Unipi.MppgParser.Grammar.MppgParser.RateLatencyContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var rateContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
        var latencyContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(1);
        
        var rate = WrapRationalExpressionIfNeeded(rateContext ?? throw new Exception("Expected rate expression"));
        var latency = WrapRationalExpressionIfNeeded(latencyContext ?? throw new Exception("Expected latency expression"));

        return [$"Expressions.FromCurve(new RateLatencyServiceCurve({rate}, {latency}), name: \"ratency\")"];
    }

    public override List<string> VisitTokenBucket(Unipi.MppgParser.Grammar.MppgParser.TokenBucketContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var aContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
        var bContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(1);
        
        var a = WrapRationalExpressionIfNeeded(aContext ?? throw new Exception("Expected a expression"));
        var b = WrapRationalExpressionIfNeeded(bContext ?? throw new Exception("Expected b expression"));

        return [$"Expressions.FromCurve(new SigmaRhoArrivalCurve({b}, {a}), name: \"bucket\")"];
    }

    public override List<string> VisitAffineFunction(
        Unipi.MppgParser.Grammar.MppgParser.AffineFunctionContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var slopeContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
        var constantContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(1);
        
        var slope = WrapRationalExpressionIfNeeded(slopeContext ?? throw new Exception("Expected slope expression"));
        var constant = WrapRationalExpressionIfNeeded(constantContext ?? throw new Exception("Expected constant expression"));

        return [$"Expressions.FromCurve(new Curve(new Sequence([new Point(0, {constant}), new Segment(0, 1, {constant}, {slope}) ]), 0, 1, {slope}), name: \"affine\")"];
    }
    
    public override List<string> VisitStepFunction(
        Unipi.MppgParser.Grammar.MppgParser.StepFunctionContext context)
    {
        if (context.ChildCount != 6)
            throw new Exception("Expected 6 child expression");

        var oContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
        var hContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(1);
        
        var o = WrapRationalExpressionIfNeeded(oContext ?? throw new Exception("Expected o expression"));
        var h = WrapRationalExpressionIfNeeded(hContext ?? throw new Exception("Expected h expression"));

        return [$"Expressions.FromCurve(new StepCurve({h}, {o}), name: \"step\")"];
    }

    public override List<string> VisitStairFunction(Unipi.MppgParser.Grammar.MppgParser.StairFunctionContext context)
    {
        if (context.ChildCount != 8)
            throw new Exception("Expected 8 child expression");

        var oContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
        var lContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(1);
        var hContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(2);
        
        var o = WrapRationalExpressionIfNeeded(oContext ?? throw new Exception("Expected o expression"));
        var l = WrapRationalExpressionIfNeeded(lContext ?? throw new Exception("Expected l expression"));
        var h = WrapRationalExpressionIfNeeded(hContext ?? throw new Exception("Expected h expression"));

        return [$"Expressions.FromCurve(new StairCurve({h}, {l}).DelayBy({o}), name: \"stair\")"];
    }
    
    public override List<string> VisitDelayFunction(
        Unipi.MppgParser.Grammar.MppgParser.DelayFunctionContext context)
    {
        if (context.ChildCount != 4)
            throw new Exception("Expected 4 child expression");

        var dContext = context.GetChild<Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext>(0);
        var d = WrapRationalExpressionIfNeeded(dContext ?? throw new Exception("Expected d expression"));

        return [$"Expressions.FromCurve(new DelayServiceCurve({d}), name: \"delay\")"];
    }

    public override List<string> VisitZeroFunction(
        Unipi.MppgParser.Grammar.MppgParser.ZeroFunctionContext context)
    {
        return ["Expressions.FromCurve(Curve.Zero(), name: \"zero\")"];
    }

    public override List<string> VisitEpsilonFunction(
        Unipi.MppgParser.Grammar.MppgParser.EpsilonFunctionContext context)
    {
        return ["Expressions.FromCurve(Curve.PlusInfinite(), name: \"epsilon\")"];
    }

    public override List<string> VisitUltimatelyAffineFunction(Unipi.MppgParser.Grammar.MppgParser.UltimatelyAffineFunctionContext context)
    {
        // reuse the actual parsing + ToCodeString()
        var expressionVisitor = new ExpressionVisitor(null);
        var expression = context.Accept(expressionVisitor);

        if (expression is ConcreteCurveExpression ce)
        {
            var curve = ce.Value;
            return [$"Expressions.FromCurve({curve.ToCodeString().UseNamedInfinityConstants()}, name: \"uaf\")"];
        }
        else
        {
            throw new InvalidOperationException("Expected ConcreteCurveExpression");
        }
    }

    public override List<string> VisitUltimatelyPseudoPeriodicFunction(Unipi.MppgParser.Grammar.MppgParser.UltimatelyPseudoPeriodicFunctionContext context)
    {
        // reuse the actual parsing + ToCodeString()
        var expressionVisitor = new ExpressionVisitor(null);
        var expression = context.Accept(expressionVisitor);

        if (expression is ConcreteCurveExpression ce)
        {
            var curve = ce.Value;
            return [$"Expressions.FromCurve({curve.ToCodeString().UseNamedInfinityConstants()}, name: \"upp\")"];
        }
        else
        {
            throw new InvalidOperationException("Expected ConcreteCurveExpression");
        }
    }

    #endregion Function constructors

    #region Number-returning function operators

    public override List<string> VisitFunctionValueAt(Unipi.MppgParser.Grammar.MppgParser.FunctionValueAtContext context)
    {
        var curve = context.GetChild(0).Accept(this).Single();
        var time = context.GetChild(2).Accept(this).Single();

        return [$"{curve}.ValueAt({time})"];
    }

    public override List<string> VisitFunctionLeftLimitAt(Unipi.MppgParser.Grammar.MppgParser.FunctionLeftLimitAtContext context)
    {
        var curve = context.GetChild(0).Accept(this).Single();
        var time = context.GetChild(2).Accept(this).Single();

        return [$"{curve}.LeftLimitAt({time})"];
    }

    public override List<string> VisitFunctionRightLimitAt(Unipi.MppgParser.Grammar.MppgParser.FunctionRightLimitAtContext context)
    {
        var curve = context.GetChild(0).Accept(this).Single();
        var time = context.GetChild(2).Accept(this).Single();

        return [$"{curve}.RightLimitAt({time})"];
    }

    public override List<string> VisitFunctionHorizontalDeviation(Unipi.MppgParser.Grammar.MppgParser.FunctionHorizontalDeviationContext context)
    {
        var l = context.GetChild(2).Accept(this).Single();
        var r = context.GetChild(4).Accept(this).Single();

        return [$"Expressions.HorizontalDeviation({l}, {r})"];
    }

    public override List<string> VisitFunctionVerticalDeviation(Unipi.MppgParser.Grammar.MppgParser.FunctionVerticalDeviationContext context)
    {
        var l = context.GetChild(2).Accept(this).Single();
        var r = context.GetChild(4).Accept(this).Single();

        return [$"Expressions.VerticalDeviation({l}, {r})"];
    }

    public override List<string> VisitFunctionZDeviation(Unipi.MppgParser.Grammar.MppgParser.FunctionZDeviationContext context)
    {
        var l = context.GetChild(2).Accept(this).Single();
        var r = context.GetChild(4).Accept(this).Single();

        return [$"Expressions.ZDeviation({l}, {r})"];
    }

    #endregion
    
    #region Number binary operators

    public override List<string> VisitNumberPositive(Unipi.MppgParser.Grammar.MppgParser.NumberPositiveContext context)
    {
        var value = context.numberUnaryExpression().Accept(this).Single();

        return [value];
    }

    public override List<string> VisitNumberNegative(Unipi.MppgParser.Grammar.MppgParser.NumberNegativeContext context)
    {
        var value = context.numberUnaryExpression().Accept(this).Single();

        return value switch
        {
            "Expressions.FromRational(Rational.PlusInfinity)" => ["Expressions.FromRational(Rational.MinusInfinity)"],
            "Expressions.FromRational(Rational.MinusInfinity)" => ["Expressions.FromRational(Rational.PlusInfinity)"],
            _ => [$"({value}).Negate()"]
        };
    }

    public override List<string> VisitEncNumberFloor(Unipi.MppgParser.Grammar.MppgParser.EncNumberFloorContext context) =>
        [$"({context.numberExpression().Accept(this).Single()}).Floor()"];

    public override List<string> VisitEncNumberCeil(Unipi.MppgParser.Grammar.MppgParser.EncNumberCeilContext context) =>
        [$"({context.numberExpression().Accept(this).Single()}).Ceil()"];

    public override List<string> VisitEncNumberAbs(Unipi.MppgParser.Grammar.MppgParser.EncNumberAbsContext context) =>
        [$"({context.numberExpression().Accept(this).Single()}).AbsoluteValue()"];

    public override List<string> VisitEncNumberPow(Unipi.MppgParser.Grammar.MppgParser.EncNumberPowContext context) =>
        [BinaryRationalCode("Pow", Operands(context.numberExpression()))];

    public override List<string> VisitEncNumberGcd(Unipi.MppgParser.Grammar.MppgParser.EncNumberGcdContext context) =>
        [BinaryRationalCode("GreatestCommonDivisor", Operands(context.numberExpression()))];

    public override List<string> VisitEncNumberLcm(Unipi.MppgParser.Grammar.MppgParser.EncNumberLcmContext context) =>
        [BinaryRationalCode("LeastCommonMultiple", Operands(context.numberExpression()))];

    private (string Left, string Right) Operands(
        Unipi.MppgParser.Grammar.MppgParser.NumberExpressionContext[] operands) =>
        (operands[0].Accept(this).Single(), operands[1].Accept(this).Single());

    private static string BinaryRationalCode(string method, (string Left, string Right) operands) =>
        $"({operands.Left}).{method}({operands.Right})";

    public override List<string> VisitNumberSumAtom(Unipi.MppgParser.Grammar.MppgParser.NumberSumAtomContext context) =>
        context.numberProductExpression().Accept(this);

    public override List<string> VisitNumberUnaryAtom(Unipi.MppgParser.Grammar.MppgParser.NumberUnaryAtomContext context) =>
        context.numberEnclosedExpression().Accept(this);

    public override List<string> VisitNumberProductAtom(Unipi.MppgParser.Grammar.MppgParser.NumberProductAtomContext context) =>
        context.numberUnaryExpression().Accept(this);

    public override List<string> VisitNumberProductMulDiv(Unipi.MppgParser.Grammar.MppgParser.NumberProductMulDivContext context)
    {
        var first = context.numberProductExpression().Accept(this).Single();
        var second = context.numberUnaryExpression().Accept(this).Single();
        var operation = context.op;

        switch (operation.Type)
        {
            case Unipi.MppgParser.Grammar.MppgParser.PROD_SIGN:
                return [$"{first} * {second}"];

            case Unipi.MppgParser.Grammar.MppgParser.DIV_SIGN:
            case Unipi.MppgParser.Grammar.MppgParser.DIV_OP:
                return [$"{first} / {second}"];

            case Unipi.MppgParser.Grammar.MppgParser.MOD_OP:
                return [$"({first}).Remainder({second})"];

            default:
                throw new InvalidOperationException($"Unexpected operation: {operation.Text}");
        }
    }

    public override List<string> VisitNumberSumSubMinMax(
        Unipi.MppgParser.Grammar.MppgParser.NumberSumSubMinMaxContext context)
    {
        var first = context.GetChild(0).Accept(this).Single();
        var second = context.GetChild(2).Accept(this).Single();
        var operation = context.op;

        switch (operation.Type)
        {
            case Unipi.MppgParser.Grammar.MppgParser.PLUS:
                return [$"{first} + {second}"];

            case Unipi.MppgParser.Grammar.MppgParser.MINUS:
                return [$"{first} - {second}"];

            case Unipi.MppgParser.Grammar.MppgParser.WEDGE:
                return [$"RationalExpression.Min({first}, {second})"];

            case Unipi.MppgParser.Grammar.MppgParser.VEE:
                return [$"RationalExpression.Max({first}, {second})"];

            default: throw new InvalidOperationException($"Unexpected operation: {operation.Text}");
        }
    }

    #endregion

    #region Utility

    private static string ToConstantCurveCode(string value)
    {
        if (value == "0")
            return "Curve.Zero()";

        return $"new Curve(new Sequence([ new Point(0, {value}), Segment.Constant(0, 1, {value})]), 0, 1, 0)";
    }

    private static List<string> CleanupReassignments(List<string> code)
    {
        var variableNames = code
            .Where(l => l.StartsWith("var "))
            .Select(l =>
            {
                var match = Regex.Match(l, @"^var (.+?) =");
                return match.Groups[1].Value;
            })
            .Distinct();

        var newCode = new List<string>(code);
        foreach (var name in variableNames)
        {
            var assignments = code
                .WithIndex()
                .Where(l => l.Item1.StartsWith($"var {name} ="))
                .ToList();
            if (assignments.Count > 1)
            {
                foreach (var (line, index) in assignments.Skip(1))
                {
                    newCode[index] = line.Replace($"var {name} = ", $"{name} = ");
                }
            }
        }

        return newCode;
    }

    #endregion
}
