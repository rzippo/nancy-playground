using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Expressions.Utility;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Playground.MppgParser;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Statements.Formatters;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Writes a script's statements and computations as JSON Lines: one record per assignment, assertion, print, plot, directive and diagnostic.
/// </summary>
/// <remarks>
/// Expressions are written in the JSON format of Nancy.Expressions, with an operand that has a name written as a reference to it.
/// An assignment record holds at most one operation.
/// An operation inside another one is recorded first, as an assignment to a reserved name <c>$1</c>, <c>$2</c>, …, which no script variable can take.
/// Operands are literals or references to an earlier assignment, so that each operation is written once.
/// Every operation is recorded with its computed result, except the numbers computed before the trace sees them, which it writes as literals; a downstream checker decides which ones it can verify.
/// </remarks>
public sealed class JsonTraceStatementFormatter : IStatementFormatter
{
    private readonly TextWriter _writer;
    private readonly ExpressionSettings? _evaluationSettings;
    private readonly JsonSerializerSettings _json = new() { NullValueHandling = NullValueHandling.Ignore };

    /// <summary>
    /// Writes an expression in the format of Nancy.Expressions, with a named operand written as a reference to its name.
    /// </summary>
    private readonly JsonSerializer _expressions = JsonSerializer.Create(new JsonSerializerSettings
    {
        Converters = { new ExpressionNewtonsoftJsonConverter { NamedOperandsAsReferences = true } }
    });

    /// <summary>
    /// The number of reserved names given so far; the next intermediate assignment is named after its successor.
    /// </summary>
    private int _intermediates;

    /// <summary>
    /// Creates a trace writer using the cache policy of <paramref name="state"/>.
    /// </summary>
    /// <param name="writer">The destination for the JSON Lines records.</param>
    /// <param name="state">The state in which the statements execute.</param>
    public JsonTraceStatementFormatter(TextWriter writer, State state)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(state);
        _writer = writer;
        _evaluationSettings = state.CacheSettings is null
            ? null
            : new ExpressionSettings { CacheSettings = state.CacheSettings };
    }

    /// <inheritdoc />
    public void FormatStatementPreamble(Statement statement)
    {
        foreach (var warning in statement.Warnings)
            Write(new TraceRecordOut { Kind = "warning", Statement = statement.Text, Message = warning });
    }

    /// <inheritdoc />
    /// <remarks>
    /// Warnings are written immediately.
    /// The formatter writes intermediate assignments and the statement result only after all computations for the statement succeed.
    /// </remarks>
    public void FormatStatementOutput(Statement statement, StatementOutput output)
    {
        foreach (var warning in output.Warnings)
            Write(new TraceRecordOut { Kind = "warning", Statement = output.StatementText, Message = warning });

        var records = new List<TraceRecordOut>();
        switch (output)
        {
            case AssignmentOutput assignment:
            {
                var direct = ReferenceOrLiteral(assignment.Expression);
                if (direct is not null)
                    records.Add(new TraceRecordOut
                    {
                        Kind = "assignment", Statement = assignment.StatementText, Variable = assignment.AssignedVariable,
                        Generation = assignment.Generation, Expression = direct
                    });
                else
                    records.Add(OperationAssignment(assignment.StatementText, assignment.AssignedVariable,
                        assignment.Generation, assignment.Expression, OverOperands(assignment.Expression, assignment.StatementText, records)));
                break;
            }
            case AssertionOutput assertion when statement is Assertion comparison:
            {
                var left = Value(assertion.LeftExpression, assertion.StatementText, records);
                var right = Value(assertion.RightExpression, assertion.StatementText, records);
                records.Add(new TraceRecordOut
                {
                    Kind = "assertion", Statement = assertion.StatementText,
                    Relation = comparison.Operator switch
                    {
                        Assertion.AssertionOperator.LessOrEqual => "<=",
                        Assertion.AssertionOperator.GreaterOrEqual => ">=",
                        Assertion.AssertionOperator.Equal => "=",
                        Assertion.AssertionOperator.NotEqual => "!=",
                        Assertion.AssertionOperator.Less => "<",
                        Assertion.AssertionOperator.Greater => ">",
                        _ => throw new ArgumentOutOfRangeException(nameof(statement))
                    },
                    Left = left, Right = right, Holds = assertion.Result
                });
                break;
            }
            case ExpressionOutput print:
            {
                var value = Value(print.Expression, print.StatementText, records);
                records.Add(new TraceRecordOut { Kind = "print", Statement = print.StatementText, Value = value });
                break;
            }
            case PropertyAssertionOutput assertion when statement is PropertyAssertion property:
            {
                var operand = Value(assertion.Operand, assertion.StatementText, records);
                records.Add(new TraceRecordOut
                {
                    Kind = "propertyAssertion", Statement = assertion.StatementText,
                    Operand = operand, Property = property.Property.CanonicalName, Negated = property.Negated, Holds = assertion.Result
                });
                break;
            }
            case PlotOutput when statement is PlotCommand plot:
            {
                var values = plot.FunctionsToPlot.Select(function => Value(function.NancyExpression!, output.StatementText, records)).ToList();
                records.Add(new TraceRecordOut { Kind = "plot", Statement = output.StatementText, Values = new JArray(values) });
                break;
            }
            case PrintExpressionOutput printed:
            {
                var value = Value(printed.Expression, printed.StatementText, records);
                records.Add(new TraceRecordOut { Kind = "printExpression", Statement = printed.StatementText, Value = value });
                break;
            }
            case not null when statement is VersionDirectiveStatement or DirectiveStatement:
            {
                // A version directive's output says why it was not applied; one that was applied, and any other directive, has nothing to add.
                var message = statement is VersionDirectiveStatement && output.OutputText.Length > 0 ? output.OutputText : null;
                records.Add(new TraceRecordOut { Kind = "directive", Statement = output.StatementText, Message = message });
                break;
            }
            case not null when statement is Comment or EmptyStatement:
                break;
            default:
                throw new InvalidOperationException($"The trace has no record for {statement.GetType().Name}.");
        }
        foreach (var record in records)
            Write(record);
    }

    /// <inheritdoc />
    public void FormatError(Statement statement, ErrorOutput error)
        => WriteDiagnostic(error.StatementText, error.Exception.Message);

    /// <inheritdoc />
    public void FormatEndOfProgram() { }

    /// <summary>
    /// Writes the record of the syntax version the script is read with, which no statement produces.
    /// </summary>
    internal void WriteSyntaxVersion(SyntaxVersion version)
        => Write(new TraceRecordOut { Kind = "syntaxVersion", Statement = "", Version = version.ToString() });

    internal void WriteDiagnostic(string statement, string message)
        => Write(new TraceRecordOut { Kind = "error", Statement = statement, Message = message });

    /// <summary>
    /// Builds the record that assigns <paramref name="expression"/>, written as <paramref name="operation"/> over literals and references, with its computed result.
    /// </summary>
    private TraceRecordOut OperationAssignment(
        string statement, string variable, int generation, IExpression expression, IExpression operation)
        => new()
        {
            Kind = "assignment", Statement = statement, Variable = variable, Generation = generation,
            Expression = Document(operation),
            Result = Document(expression switch
            {
                CurveExpression curve => Expressions.Expressions.FromCurve(curve.Compute(_evaluationSettings), name: ""),
                RationalExpression number => Expressions.Expressions.FromRational(number.Compute(_evaluationSettings), name: ""),
                _ => throw new InvalidOperationException($"{expression.GetType().Name} computes neither a curve nor a number.")
            })
        };

    /// <summary>
    /// Represents <paramref name="expression"/> as a value of an assertion or a print: a literal, or a reference.
    /// An operation is recorded in <paramref name="records"/> as an assignment to the next reserved name, and the value refers to it.
    /// </summary>
    private JToken Value(IExpression expression, string statement, List<TraceRecordOut> records)
        => ReferenceOrLiteral(expression) ?? Reference(Intermediate(expression, statement, records));

    /// <summary>
    /// Records the operation <paramref name="expression"/> in <paramref name="records"/>, after the operations nested in it, as an assignment to the next reserved name.
    /// </summary>
    /// <returns>The reserved name.</returns>
    private string Intermediate(IExpression expression, string statement, List<TraceRecordOut> records)
    {
        var operation = OverOperands(expression, statement, records);
        var name = $"${++_intermediates}";
        records.Add(OperationAssignment(statement, name, 1, expression, operation));
        return name;
    }

    /// <summary>
    /// The operation <paramref name="operation"/> over operands that are written as literals or references:
    /// an operand that is an operation is recorded first under a reserved name and replaced by a copy carrying that name, and a literal number written as an expression is replaced by its value.
    /// </summary>
    private IExpression OverOperands(IExpression operation, string statement, List<TraceRecordOut> records)
    {
        var operands = operation.Children;
        var result = operation;
        for (var i = 0; i < operands.Count; i++)
        {
            var operand = operands[i];
            IExpression written;
            if (IsAssignedVariable(operand) || operand is ConcreteCurveExpression)
                written = operand;
            else if (TryGetLiteralNumber(operand, out var number))
                written = Expressions.Expressions.FromRational(number, name: "");
            else
            {
                var name = Intermediate(operand, statement, records);
                written = operand switch
                {
                    CurveExpression curve => curve.WithName(name),
                    RationalExpression rational => rational.WithName(name),
                    _ => throw new InvalidOperationException($"{operand.GetType().Name} computes neither a curve nor a number.")
                };
            }

            if (!ReferenceEquals(written, operand))
            {
                var root = new ExpressionPosition();
                ExpressionPosition position;
                if (operation is IGenericNAryExpression<Curve, Curve> or IGenericNAryExpression<Rational, Rational>)
                    position = root.IndexedOperand(i);
                else if (operation.Children.Count == 1)
                    position = root.InnerOperand();
                else if (i == 0)
                    position = root.LeftOperand();
                else
                    position = root.RightOperand();
                result = (result, written) switch
                {
                    (CurveExpression p, CurveExpression o) => p.ReplaceByPosition(position, o),
                    (CurveExpression p, RationalExpression o) => p.ReplaceByPosition(position, o),
                    (RationalExpression p, CurveExpression o) => p.ReplaceByPosition(position, o),
                    (RationalExpression p, RationalExpression o) => p.ReplaceByPosition(position, o),
                    _ => throw new InvalidOperationException($"{result.GetType().Name} computes neither a curve nor a number.")
                };
            }
        }
        return result;
    }

    /// <summary>
    /// Writes <paramref name="expression"/> as a literal or a reference to a variable's assignment.
    /// </summary>
    /// <returns>The document, or null when the expression is an operation.</returns>
    private JToken? ReferenceOrLiteral(IExpression expression)
    {
        if (IsAssignedVariable(expression))
            return Reference(expression.Name);
        if (expression is ConcreteCurveExpression)
            return Document(expression);
        if (TryGetLiteralNumber(expression, out var number))
            return Document(Expressions.Expressions.FromRational(number, name: ""));
        return null;
    }

    /// <summary>
    /// Writes <paramref name="expression"/> in the format of Nancy.Expressions; its operands that have a name are written as references.
    /// </summary>
    private JToken Document(IExpression expression)
        => JToken.FromObject(expression, _expressions);

    /// <summary>
    /// The reference to <paramref name="name"/>, as Nancy.Expressions writes a named operand.
    /// </summary>
    private static JToken Reference(string name)
        => new JObject { ["type"] = "reference", ["name"] = name };

    /// <summary>
    /// Whether <paramref name="expression"/> is the value of a variable's assignment.
    /// </summary>
    private static bool IsAssignedVariable(IExpression expression)
        => expression.Generation > 0 && !string.IsNullOrEmpty(expression.Name);

    /// <summary>
    /// Reads a number written in the script: a number, its negation, its inverse, or a division of two such numbers.
    /// The parser writes the divisor of a curve as the inverse of the number, so the inverse of a literal is a literal too.
    /// </summary>
    /// <returns>
    /// True with the exact value in <paramref name="value"/> when the expression is such a literal.
    /// A variable's value, or an inverse or a division with an infinite operand or a zero divisor, returns false.
    /// </returns>
    private static bool TryGetLiteralNumber(IExpression expression, out Rational value)
    {
        value = default;
        if (IsAssignedVariable(expression))
            return false;

        switch (expression)
        {
            case RationalNumberExpression number:
                value = number.Value;
                return true;
            case NegateRationalExpression negate when TryGetLiteralNumber(negate.Operand, out var operand):
                value = -operand;
                return true;
            case InvertRationalExpression invert
                when TryGetLiteralNumber(invert.Operand, out var divisor) && divisor.IsFinite && divisor != Rational.Zero:
                value = Rational.One / divisor;
                return true;
            case RationalDivisionExpression division
                when TryGetLiteralNumber(division.LeftOperand, out var numerator)
                     && TryGetLiteralNumber(division.RightOperand, out var denominator)
                     && numerator.IsFinite && denominator.IsFinite && denominator != Rational.Zero:
                value = numerator / denominator;
                return true;
            default:
                return false;
        }
    }

    private void Write(TraceRecordOut record)
        => _writer.WriteLine(JsonConvert.SerializeObject(record, _json));
}

internal sealed class TraceRecordOut
{
    [JsonProperty("schemaVersion")] public int SchemaVersion { get; init; } = 1;
    [JsonProperty("kind")] public required string Kind { get; init; }
    [JsonProperty("statement")] public required string Statement { get; init; }
    [JsonProperty("variable")] public string? Variable { get; init; }
    [JsonProperty("generation")] public int? Generation { get; init; }
    [JsonProperty("expression")] public JToken? Expression { get; init; }
    [JsonProperty("result")] public JToken? Result { get; init; }
    [JsonProperty("relation")] public string? Relation { get; init; }
    [JsonProperty("left")] public JToken? Left { get; init; }
    [JsonProperty("right")] public JToken? Right { get; init; }
    [JsonProperty("value")] public JToken? Value { get; init; }
    [JsonProperty("values")] public JArray? Values { get; init; }
    [JsonProperty("operand")] public JToken? Operand { get; init; }
    [JsonProperty("property")] public string? Property { get; init; }
    [JsonProperty("negated")] public bool? Negated { get; init; }
    [JsonProperty("version")] public string? Version { get; init; }
    [JsonProperty("holds")] public bool? Holds { get; init; }
    [JsonProperty("message")] public string? Message { get; init; }
}
