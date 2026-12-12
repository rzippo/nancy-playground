using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;
using Unipi.Nancy.Expressions;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Playground.MppgParser;
using Unipi.Nancy.Playground.MppgParser.Statements;
using MppgProgram = Unipi.Nancy.Playground.MppgParser.Program;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// Checks JSON trace records: assignments of literals, references and operations, assertions, prints and diagnostics.
/// The tests read the expressions of a trace back with the Nancy.Expressions reader, in the order of the records, as a checker does.
/// A reference names a variable, and resolves to the assignment of that name most recent before the record; the tests identify an assignment by the variable's name and its generation, the count of its successful assignments.
/// </summary>
public class JsonTraceTests
{
    /// <summary>
    /// Run modes and cache policies accepted with a trace: no run mode, which the trace makes PerStatement, or PerStatement given.
    /// </summary>
    public static TheoryData<RunMode?, CacheMode> ExecutionOptions => new()
    {
        { null, CacheMode.ClearIntermediates },
        { null, CacheMode.KeepAll },
        { RunMode.PerStatement, CacheMode.ClearIntermediates },
        { RunMode.PerStatement, CacheMode.KeepAll }
    };

    /// <summary>
    /// Comparison operators and the expected truth of comparing one with two.
    /// </summary>
    public static TheoryData<string, bool> Relations => new()
    {
        { "<", true }, { "<=", true }, { "=", false },
        { "!=", true }, { ">", false }, { ">=", false }
    };

    /// <summary>
    /// Whether operand caches are cleared and whether the unnamed sum must retain its computed value.
    /// </summary>
    public static TheoryData<bool, bool> CacheRetention => new()
    {
        { false, true }, { true, false }
    };

    /// <summary>
    /// Fraction spellings and their exact reduced numerator and denominator.
    /// Signs may occur outside the fraction or on its denominator, and a denominator may itself be a fraction.
    /// </summary>
    public static TheoryData<string, int, int> FractionLiterals => new()
    {
        { "3988/25", 3988, 25 },
        { "-3988/25", -3988, 25 },
        { "-(3988/25)", -3988, 25 },
        { "3988/(-25)", -3988, 25 },
        { "6/4", 3, 2 },
        { "1/(3/2)", 2, 3 }
    };

    /// <summary>
    /// Statements assigning y one operation, after f := bucket(1, 2) and x := 2, with the Nancy.Expressions node that computes it and its operands.
    /// Each operand is a variable's name, or a literal number written as text.
    /// </summary>
    public static TheoryData<string, string, string[]> SingleOperations => new()
    {
        { "y := f + f", "AdditionExpression", ["f", "f"] },
        { "y := f * 2", "ScaleExpression", ["f", "2"] },
        { "y := f / 2", "ScaleExpression", ["f", "1/2"] },
        { "y := upclosure(f)", "ToUpperNonDecreasingExpression", ["f"] },
        { "y := hDev(f, f)", "HorizontalDeviationExpression", ["f", "f"] },
        { "y := x / 3", "RationalDivisionExpression", ["x", "3"] },
        { "y := -x", "NegateRationalExpression", ["x"] },
        { "y := floor(3/2)", "RationalFloorExpression", ["3/2"] }
    };

    /// <summary>
    /// Runs a temporary MPPG file with a trace, and parses each line of the trace as a schema-version-one record.
    /// </summary>
    /// <returns>The records after the first, which gives the syntax version the script is read with.</returns>
    private static (int ExitCode, JObject[] Records) RunTrace(string script,
        RunMode? mode = null, CacheMode cache = CacheMode.ClearIntermediates,
        OnErrorMode onError = OnErrorMode.Stop, params string[] options)
    {
        var (exitCode, records) = RunTraceRecords(script, mode, cache, onError, options);
        Assert.Equal("syntaxVersion", (string?)records[0]["kind"]);
        return (exitCode, records[1..]);
    }

    /// <summary>
    /// Runs a temporary MPPG file with a trace, and parses each line of the trace as a schema-version-one record.
    /// </summary>
    private static (int ExitCode, JObject[] Records) RunTraceRecords(string script,
        RunMode? mode = null, CacheMode cache = CacheMode.ClearIntermediates,
        OnErrorMode onError = OnErrorMode.Stop, params string[] options)
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "script.mppg");
            var tracePath = Path.Combine(directory.FullName, "script.trace.jsonl");
            File.WriteAllText(path, script);
            string[] runMode = mode is null ? [] : ["--run-mode", mode.ToString()!];
            var (exitCode, _) = Run(["run", path, "--output-trace", tracePath, "--deterministic",
                "--cache", cache.ToString(), "--on-error", onError.ToString(), ..runMode, ..options]);
            var records = File.ReadAllLines(tracePath)
                .Select(JObject.Parse)
                .ToArray();
            Assert.All(records, record => Assert.Equal(1, (int)record["schemaVersion"]!));
            return (exitCode, records);
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>
    /// Runs the run command with <paramref name="arguments"/>, returning its exit code and its ordinary output.
    /// </summary>
    private static (int ExitCode, string Output) Run(string[] arguments)
    {
        var console = new TestConsole();
        console.Profile.Capabilities.Ansi = false;
        // Wide enough that no message is wrapped.
        console.Profile.Width = 1000;
        var app = new CommandAppTester(console: console);
        app.Configure(config => config.AddCommand<RunCommand>("run"));
        var result = app.Run(arguments);
        return (result.ExitCode, console.Output);
    }

    /// <summary>
    /// The expressions of one record, read back with the Nancy.Expressions reader; null where the record has no such field.
    /// </summary>
    private sealed record Replayed(
        JObject Record, IExpression? Expression, IExpression? Result, IExpression? Left, IExpression? Right, IExpression? Value,
        IExpression? Operand, IReadOnlyList<IExpression> Values);

    /// <summary>
    /// The records of a trace, read in order with the Nancy.Expressions reader: a reference resolves to the expression most recently assigned to its name.
    /// Each operation's result must equal the value of the operation read back, so every test also checks the results it does not name.
    /// </summary>
    private sealed class Replay
    {
        private readonly Dictionary<(string Variable, int Generation), IExpression> _assignments = new();

        public Replayed[] Records { get; }

        public Replay(JObject[] records)
        {
            var names = new Dictionary<string, IExpression>();
            var reader = JsonSerializer.Create(new JsonSerializerSettings
            {
                Converters = { new ExpressionNewtonsoftJsonConverter().WithReferences(names) }
            });
            IExpression? Read(JToken? token) => token?.ToObject<IExpression>(reader);

            Records = records.Select(record =>
            {
                var replayed = new Replayed(record,
                    Read(record["expression"]), Read(record["result"]), Read(record["left"]), Read(record["right"]), Read(record["value"]),
                    Read(record["operand"]), (record["values"] ?? new JArray()).Select(value => Read(value)!).ToList());
                if ((string?)record["kind"] == "assignment")
                {
                    var variable = (string)record["variable"]!;
                    names[variable] = replayed.Expression!;
                    _assignments[(variable, (int)record["generation"]!)] = replayed.Expression!;
                    if (replayed.Result is not null)
                        AssertSameValue(replayed.Result, replayed.Expression!);
                }
                return replayed;
            }).ToArray();
        }

        public Replayed this[int index] => Records[index];

        /// <summary>
        /// The expression read for the assignment of <paramref name="variable"/> with the given generation.
        /// </summary>
        public IExpression Assignment(string variable, int generation) => _assignments[(variable, generation)];
    }

    private static void AssertSameValue(IExpression expected, IExpression actual)
    {
        switch (expected, actual)
        {
            case (CurveExpression e, CurveExpression a):
                Assert.True(Curve.Equivalent(e.Compute(), a.Compute()));
                break;
            case (RationalExpression e, RationalExpression a):
                Assert.Equal(e.Compute(), a.Compute());
                break;
            default:
                Assert.Fail($"{expected.GetType().Name} and {actual.GetType().Name} compute different kinds of value.");
                break;
        }
    }

    /// <summary>
    /// The curve that an expression read from the trace computes.
    /// </summary>
    private static Curve ReadCurve(IExpression? expression)
        => Assert.IsAssignableFrom<CurveExpression>(expression).Compute();

    /// <summary>
    /// The number that an expression read from the trace computes.
    /// </summary>
    private static Rational ReadNumber(IExpression? expression)
        => Assert.IsAssignableFrom<RationalExpression>(expression).Compute();

    /// <summary>
    /// Checks that <paramref name="value"/> was read as the very expression of the assignment of <paramref name="variable"/> with the given generation, so that it was written as a reference to it.
    /// </summary>
    private static void AssertReference(Replay replay, IExpression? value, string variable, int generation)
        => Assert.Same(replay.Assignment(variable, generation), value);

    /// <summary>
    /// Checks that a record assigns an operation computed by the Nancy.Expressions node <paramref name="operation"/> to the given variable and generation, with a result.
    /// </summary>
    private static void AssertOperationAssignment(Replayed record, string variable, int generation, string operation)
    {
        Assert.Equal("assignment", (string?)record.Record["kind"]);
        Assert.Equal(variable, (string?)record.Record["variable"]);
        Assert.Equal(generation, (int)record.Record["generation"]!);
        Assert.Equal(operation, record.Expression!.GetType().Name);
        Assert.NotNull(record.Result);
    }

    /// <summary>
    /// Checks that a record assigns a literal or a reference: it holds an expression and no result.
    /// </summary>
    private static void AssertValueAssignment(Replayed record, string variable, int generation)
    {
        Assert.Equal("assignment", (string?)record.Record["kind"]);
        Assert.Equal(variable, (string?)record.Record["variable"]);
        Assert.Equal(generation, (int)record.Record["generation"]!);
        Assert.NotNull(record.Expression);
        Assert.Null(record.Result);
    }

    /// <summary>Checks the written names of references that resolve to the same number.</summary>
    [Fact]
    public void EqualOperandsRetainTheirOwnNames()
    {
        var (exit, records) = RunTrace("x := 1\ny := x\nassert(y = x)");
        Assert.Equal(0, exit);
        Assert.Equal("reference", (string?)records[2]["left"]?["type"]);
        Assert.Equal("y", (string?)records[2]["left"]?["name"]);
        Assert.Equal("reference", (string?)records[2]["right"]?["type"]);
        Assert.Equal("x", (string?)records[2]["right"]?["name"]);
    }

    /// <summary>
    /// Checks that y := x refers to the first assignment of x and later reassignment gives x generation two.
    /// The sum and equality assertion must identify y generation one and x generation two even though their curve values are equal.
    /// </summary>
    [Theory]
    [MemberData(nameof(ExecutionOptions))]
    public void AliasesAndEqualReassignmentsKeepTheirBindings(RunMode? mode, CacheMode cache)
    {
        var (exit, records) = RunTrace("x := bucket(1, 2)\ny := x\nx := bucket(1, 2)\nz := y + x\nassert(y = x)", mode, cache);
        Assert.Equal(0, exit);
        Assert.Equal(5, records.Length);
        Assert.Equal("y", (string?)records[4]["left"]?["name"]);
        Assert.Equal("x", (string?)records[4]["right"]?["name"]);
        var replay = new Replay(records);
        AssertValueAssignment(replay[0], "x", 1);
        AssertValueAssignment(replay[1], "y", 1);
        AssertReference(replay, replay[1].Expression, "x", 1);
        AssertValueAssignment(replay[2], "x", 2);
        AssertOperationAssignment(replay[3], "z", 1, "AdditionExpression");
        AssertReference(replay, replay[3].Expression!.Children[0], "y", 1);
        AssertReference(replay, replay[3].Expression!.Children[1], "x", 2);
        AssertReference(replay, replay[4].Left, "y", 1);
        AssertReference(replay, replay[4].Right, "x", 2);
        Assert.True((bool)records[4]["holds"]!);
    }

    /// <summary>
    /// Checks that y := x + bucket(3, 4) records the computed curve bucket(4, 6) and a reference to x's first assignment.
    /// Reassigning x must retain that reference, and a false snapshot assertion must retain its different literal as a separate record.
    /// The expected curves are constructed directly so the test checks serialized values independently of the script's assertion outcome.
    /// </summary>
    [Fact]
    public void ComputedCurveAndFalseSnapshotAssertionRemainSeparate()
    {
        var (exit, records) = RunTrace("x := bucket(1, 2)\ny := x + bucket(3, 4)\nx := bucket(9, 10)\nassert(y = bucket(99, 100))");
        Assert.Equal(0, exit);
        Assert.Equal(4, records.Length);

        var replay = new Replay(records);
        var assignment = replay[1];
        AssertOperationAssignment(assignment, "y", 1, "AdditionExpression");
        AssertReference(replay, assignment.Expression!.Children[0], "x", 1);
        Assert.True(Curve.Equivalent(new SigmaRhoArrivalCurve(4, 3), ReadCurve(assignment.Expression!.Children[1])));
        var computedSum = ReadCurve(assignment.Result);
        Assert.True(Curve.Equivalent(new SigmaRhoArrivalCurve(6, 4), computedSum));

        AssertValueAssignment(replay[0], "x", 1);
        Assert.True(Curve.Equivalent(new SigmaRhoArrivalCurve(2, 1), ReadCurve(replay[0].Expression)));
        AssertValueAssignment(replay[2], "x", 2);
        Assert.True(Curve.Equivalent(new SigmaRhoArrivalCurve(10, 9), ReadCurve(replay[2].Expression)));

        var assertion = replay[3];
        Assert.Equal("assertion", (string?)assertion.Record["kind"]);
        Assert.Equal("=", (string?)assertion.Record["relation"]);
        AssertReference(replay, assertion.Left, "y", 1);
        var snapshot = ReadCurve(assertion.Right);
        Assert.True(Curve.Equivalent(new SigmaRhoArrivalCurve(100, 99), snapshot));
        Assert.False(Curve.Equivalent(computedSum, snapshot));
        Assert.False((bool)assertion.Record["holds"]!);
    }

    /// <summary>
    /// Checks that each x := x + a record refers to the preceding assignment of x and the first assignment of a.
    /// </summary>
    [Fact]
    public void RepeatedAccumulationRefersToThePreviousBinding()
    {
        var (exit, records) = RunTrace("a := bucket(1, 2)\nx := zero\nx := x + a\nx := x + a\nx := x + a");
        Assert.Equal(0, exit);
        Assert.Equal(5, records.Length);
        var replay = new Replay(records);
        for (var i = 2; i < records.Length; i++)
        {
            AssertOperationAssignment(replay[i], "x", i, "AdditionExpression");
            AssertReference(replay, replay[i].Expression!.Children[0], "x", i - 1);
            AssertReference(replay, replay[i].Expression!.Children[1], "a", 1);
        }
    }

    /// <summary>
    /// Checks that <c>assert(d &lt;= 14/3)</c> refers to the deviation computed before <c>f</c> is reassigned.
    /// Checks the recorded deviation, comparison and verdict.
    /// </summary>
    [Fact]
    public void DeviationAssertionRefersToTheAssignmentBeforeReassignment()
    {
        var (exit, records) = RunTrace("f := bucket(1, 2)\ng := ratency(3, 4)\nd := hDev(f, g)\nf := bucket(10, 20)\nassert(d <= 14/3)");
        Assert.Equal(0, exit);
        Assert.Equal(5, records.Length);
        var replay = new Replay(records);
        var deviation = replay[2];
        AssertOperationAssignment(deviation, "d", 1, "HorizontalDeviationExpression");
        AssertReference(replay, deviation.Expression!.Children[0], "f", 1);
        AssertReference(replay, deviation.Expression!.Children[1], "g", 1);
        Assert.Equal(new Rational(14, 3), ReadNumber(deviation.Result));
        var assertion = replay[4];
        AssertReference(replay, assertion.Left, "d", 1);
        Assert.Equal("<=", (string?)assertion.Record["relation"]);
        Assert.Equal(new Rational(14, 3), ReadNumber(assertion.Right));
        Assert.True((bool)assertion.Record["holds"]!);
    }

    /// <summary>
    /// Assertions between <c>f := bucket(1, 2)</c> and a number, after <c>n := 1</c>: whether the curve is on the left, the constant the number stands for, and whether the assertion holds.
    /// <c>f</c> is 0 at 0 and 2 + t after it, so <c>f &gt;= 1</c> fails at 0 only, where a constant curve that is 0 at 0 would let it hold.
    /// </summary>
    public static TheoryData<string, bool, int, bool> CurveNumberAssertions => new()
    {
        { "assert(f <= 3)", true, 3, false },
        { "assert(0 <= f)", false, 0, true },
        { "assert(f >= n)", true, 1, false },
        { "assert(f <= n + 1)", true, 2, false },
    };

    /// <summary>
    /// Checks that a number compared with a curve, a literal, a variable or an operation on either side, is recorded as the constant curve of its value, which the assertion compares with, and that no other record is written for it.
    /// </summary>
    [Theory]
    [MemberData(nameof(CurveNumberAssertions))]
    public void NumberComparedWithACurveIsRecordedAsItsConstantCurve(string assertion, bool curveOnLeft, int constant, bool holds)
    {
        var (exit, records) = RunTrace($"f := bucket(1, 2)\nn := 1\n{assertion}");
        Assert.Equal(0, exit);
        Assert.Equal(3, records.Length);
        var replay = new Replay(records);
        var record = replay[2];
        var (curveSide, numberSide) = curveOnLeft ? (record.Left, record.Right) : (record.Right, record.Left);
        AssertReference(replay, curveSide, "f", 1);
        var expected = new Curve(new Sequence([new Point(0, constant), Segment.Constant(0, 1, constant)]), 0, 1, 0);
        Assert.True(Curve.Equivalent(expected, ReadCurve(numberSide)));
        Assert.Equal(holds, (bool)record.Record["holds"]!);
    }

    /// <summary>
    /// Checks that each comparison records its operator and truth value.
    /// A false assertion is represented by holds = false; it does not make this CLI run return a nonzero exit code.
    /// </summary>
    [Theory]
    [MemberData(nameof(Relations))]
    public void AssertionsPreserveTheirRelationAndOutcome(string relation, bool holds)
    {
        var (exit, records) = RunTrace($"assert(1 {relation} 2)");
        Assert.Equal(0, exit);
        var record = Assert.Single(records);
        Assert.Equal("assertion", (string?)record["kind"]);
        Assert.Equal(relation, (string?)record["relation"]);
        Assert.Equal(holds, (bool)record["holds"]!);
    }

    /// <summary>
    /// Run modes accepted with a trace when continuing after an execution error.
    /// </summary>
    public static TheoryData<RunMode?> RunModes => new(new RunMode?[] { null, RunMode.PerStatement });

    /// <summary>
    /// Checks that --on-error Continue records a failed assignment and lets the next statement use the previous value of x.
    /// The command returns zero despite the error record, so consumers must inspect the records to detect this failure.
    /// </summary>
    /// <remarks>
    /// Release only: a Debug build rethrows execution errors in <c>ProgramContext.ExecuteStatement</c>, so no error record is written.
    /// </remarks>
    [Theory]
    [MemberData(nameof(RunModes))]
    public void ContinuingAfterAFailurePreservesThePreviousBinding(RunMode? mode)
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows execution errors.");
#endif
        var (exit, records) = RunTrace("f := bucket(1, 2)\nx := 1\nx := f(-1)\ny := x\nassert(x = 1)", mode, onError: OnErrorMode.Continue);
        Assert.Equal(0, exit);
        Assert.Equal(5, records.Length);
        Assert.Equal("error", (string?)records[2]["kind"]);
        Assert.False(string.IsNullOrEmpty((string?)records[2]["message"]));
        var replay = new Replay(records);
        Assert.Equal(Rational.One, ReadNumber(replay[1].Expression));
        AssertReference(replay, replay[3].Expression, "x", 1);
        Assert.Equal("assertion", (string?)records[4]["kind"]);
        Assert.True((bool)records[4]["holds"]!);
    }

    /// <summary>
    /// Checks that <c>--on-error Stop</c> records the execution error and exits with code one before the next assignment.
    /// </summary>
    /// <remarks>
    /// Release only: a Debug build rethrows execution errors in <c>ProgramContext.ExecuteStatement</c>, so no error record is written.
    /// </remarks>
    [Fact]
    public void StopReportsTheErrorAndDoesNotExecuteLaterStatements()
    {
#if DEBUG
        Assert.Skip("Release only: a Debug build rethrows execution errors.");
#endif
        var (exit, records) = RunTrace("f := bucket(1, 2)\nx := f(-1)\ny := 1");
        Assert.Equal(1, exit);
        Assert.Equal(2, records.Length);
        Assert.Equal("error", (string?)records[^1]["kind"]);
    }

    /// <summary>
    /// Checks that a comment and blank input add no records beside the single assignment.
    /// </summary>
    [Fact]
    public void CommentsAndEmptyStatementsProduceNoRecords()
    {
        var (exit, records) = RunTrace("// comment\nx := 1\n\n");
        Assert.Equal(0, exit);
        Assert.Equal("assignment", (string?)Assert.Single(records)["kind"]);
    }

    /// <summary>Checks that omitting --syntax-errors selects the typed trace when the two parses disagree.</summary>
    [Fact]
    public void TheDefaultTraceReportsTheTypedError()
    {
        const string script = "f := bucket(2, 5)\ng := (f (f))";
        var (exit, records) = RunTraceRecords(script);
        var (typedExit, typed) = RunTraceRecords(script, options: ["--syntax-errors", "TypedParse"]);
        var (ordinaryExit, ordinary) = RunTraceRecords(script, options: ["--syntax-errors", "UntypedReparse"]);

        Assert.Equal(1, exit);
        Assert.Equal(1, typedExit);
        Assert.Equal(1, ordinaryExit);
        Assert.Equal("error", (string?)records[1]["kind"]);
        Assert.False(JToken.DeepEquals(typed[1], ordinary[1]));
        Assert.True(JToken.DeepEquals(new JArray(typed), new JArray(records)));
    }

    /// <summary>
    /// Checks that an incomplete assignment produces JSON error records and exit code one.
    /// </summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void SyntaxErrorsAreJsonDiagnostics(DiagnosticParse diagnostics)
    {
        var (exit, records) = RunTrace("x :=", options: ["--syntax-errors", diagnostics.ToString()]);
        Assert.Equal(1, exit);
        Assert.NotEmpty(records);
        Assert.All(records, r => Assert.Equal("error", (string?)r["kind"]));
    }

    /// <summary>
    /// Checks that a statement assigning one operation is a single record naming the Nancy.Expressions node that computed it, with its operands in the node's order.
    /// Curve and number operations alike are recorded, and a number divisor of a curve is the literal of its inverse.
    /// </summary>
    [Theory]
    [MemberData(nameof(SingleOperations))]
    public void OperationsAreRecordedWithTheirNodeAndOperands(string statement, string operation, string[] operands)
    {
        var (exit, records) = RunTrace($"f := bucket(1, 2)\nx := 2\n{statement}");
        Assert.Equal(0, exit);
        Assert.Equal(3, records.Length);
        var replay = new Replay(records);
        var record = replay[2];
        AssertOperationAssignment(record, "y", 1, operation);
        var recorded = record.Expression!.Children;
        Assert.Equal(operands.Length, recorded.Count);
        for (var i = 0; i < operands.Length; i++)
        {
            if (operands[i] is "f" or "x")
                AssertReference(replay, recorded[i], operands[i], 1);
            else
            {
                var parts = operands[i].Split('/');
                var expected = parts.Length == 1
                    ? new Rational(int.Parse(parts[0]))
                    : new Rational(int.Parse(parts[0]), int.Parse(parts[1]));
                Assert.Equal(expected, ReadNumber(recorded[i]));
            }
        }
    }

    /// <summary>
    /// Checks that a property assertion records its operand, the property, whether it is negated, and whether it holds, with an operation as operand recorded under a reserved name.
    /// </summary>
    [Fact]
    public void PropertyAssertionsRecordTheirOperandAndProperty()
    {
        var (exit, records) = RunTrace("x := floor(3/2)\nassert(x is integer)\nassert(x + 1/2 is not integer)");
        Assert.Equal(0, exit);
        Assert.Equal(["assignment", "propertyAssertion", "assignment", "propertyAssertion"], records.Select(r => (string?)r["kind"]));

        Assert.Equal("integer", (string?)records[1]["property"]);
        Assert.False((bool)records[1]["negated"]!);
        Assert.True((bool)records[1]["holds"]!);
        var replay = new Replay(records);
        AssertReference(replay, replay[1].Operand, "x", 1);

        AssertOperationAssignment(replay[2], "$1", 1, "RationalAdditionExpression");
        Assert.True((bool)records[3]["negated"]!);
        Assert.True((bool)records[3]["holds"]!);
        AssertReference(replay, replay[3].Operand, "$1", 1);
    }

    /// <summary>Checks that tracing records the convolution and its result even when the negated property assertion can be answered without computing the convolution.</summary>
    [Theory]
    [MemberData(nameof(ExecutionOptions))]
    public void ATracedPropertyRefersToTheComputedConvolution(RunMode? mode, CacheMode cache)
    {
        var (exit, records) = RunTrace("assert(bucket(2, 3) * bucket(3, 5) is not subadditive)", mode, cache);
        Assert.Equal(0, exit);
        Assert.Equal(["assignment", "propertyAssertion"], records.Select(r => (string?)r["kind"]));
        var replay = new Replay(records);
        AssertOperationAssignment(replay[0], "$1", 1, "ConvolutionExpression");
        AssertReference(replay, replay[1].Operand, "$1", 1);
        Assert.Equal("subadditive", (string?)records[1]["property"]);
        Assert.True((bool)records[1]["negated"]!);
        Assert.False((bool)records[1]["holds"]!);
    }

    /// <summary>
    /// Checks that a plot records the curves it draws as references to their assignments, and that printing a variable, or how it was written, refers to its assignment.
    /// </summary>
    [Fact]
    public void PlotsAndPrintsReferToTheirValues()
    {
        var (exit, records) = RunTrace("#!syntax version 1.1\nf := bucket(1, 2)\ng := bucket(3, 4)\nplot(f, g, gui = \"no\")\nf\nprintExpression(g)");
        Assert.Equal(0, exit);
        Assert.Equal(["assignment", "assignment", "plot", "print", "printExpression"], records.Select(r => (string?)r["kind"]));

        var replay = new Replay(records);
        Assert.Equal(2, replay[2].Values.Count);
        AssertReference(replay, replay[2].Values[0], "f", 1);
        AssertReference(replay, replay[2].Values[1], "g", 1);
        AssertReference(replay, replay[3].Value, "f", 1);
        AssertReference(replay, replay[4].Value, "g", 1);
    }

    /// <summary>Pairs script directives and command options with the expected version.</summary>
    public static TheoryData<string, string[], string> SyntaxVersions => new()
    {
        { "#!syntax version 1.1\nx := 1", new string[0], "1.1" },
        { "#!syntax version 1.1\nx := 1", new[] { "--syntax-version-forced", "1.2" }, "1.2" },
        { "x := 1", new[] { "--syntax-version", "1.2" }, "1.2" },
        { "x := 1", new string[0], SyntaxVersion.Latest.ToString() },
    };

    /// <summary>
    /// Checks version precedence from the forced version through the directive and fallback to the latest version.
    /// </summary>
    [Theory]
    [MemberData(nameof(SyntaxVersions))]
    public void TheTraceOpensWithTheSyntaxVersion(string script, string[] options, string version)
    {
        var (exit, records) = RunTraceRecords(script, options: options);
        Assert.Equal(0, exit);
        Assert.Equal(["syntaxVersion", "assignment"], records.Select(r => (string?)r["kind"]));
        Assert.Equal(version, (string?)records[0]["version"]);
        Assert.Equal("", (string?)records[0]["statement"]);
    }

    /// <summary>
    /// Checks that a directive among the statements is recorded with its text as the statement, and, for a version directive, which is not applied there, the reason.
    /// The opening version declaration supplies the syntax version record.
    /// </summary>
    [Fact]
    public void DirectivesAmongTheStatementsAreRecorded()
    {
        var (exit, records) = RunTrace("#!syntax version 1.1\nx := 1\n#!other\n#!syntax version 1.0");
        Assert.Equal(0, exit);
        Assert.Equal(["assignment", "directive", "directive"], records.Select(r => (string?)r["kind"]));
        Assert.Equal("#!other", (string?)records[1]["statement"]);
        Assert.Null(records[1]["message"]);
        Assert.Contains("not applied", (string?)records[2]["message"]);
    }

    /// <summary>
    /// Checks that assignments, assertions and direct prints record signed and nested fractions as number literals with the expected reduced value.
    /// The literal gives the value, so the assignment and print records carry no operation and no result.
    /// </summary>
    [Theory]
    [MemberData(nameof(FractionLiterals))]
    public void FractionLiteralsAreExactNumbers(string literal, int numerator, int denominator)
    {
        var (exit, records) = RunTrace($"x := {literal}\nassert(x = {literal})\n{literal}");
        Assert.Equal(0, exit);
        Assert.Equal(3, records.Length);
        var expected = new Rational(numerator, denominator);
        var replay = new Replay(records);
        AssertValueAssignment(replay[0], "x", 1);
        Assert.IsType<RationalNumberExpression>(replay[0].Expression);
        Assert.Equal(expected, ReadNumber(replay[0].Expression));
        Assert.Equal("assertion", (string?)records[1]["kind"]);
        AssertReference(replay, replay[1].Left, "x", 1);
        Assert.IsType<RationalNumberExpression>(replay[1].Right);
        Assert.Equal(expected, ReadNumber(replay[1].Right));
        Assert.True((bool)records[1]["holds"]!);
        Assert.Equal("print", (string?)records[2]["kind"]);
        Assert.IsType<RationalNumberExpression>(replay[2].Value);
        Assert.Equal(expected, ReadNumber(replay[2].Value));
    }

    /// <summary>
    /// Checks that x := (old / s) /\ delay(0) records the inner deconvolution first, as the reserved name $1, and the minimum over a reference to it.
    /// The deconvolution keeps the first assignment of a, aliased as old, and its result equals that of d := old / s, which computes the same deconvolution on its own.
    /// </summary>
    [Theory]
    [MemberData(nameof(ExecutionOptions))]
    public void NestedOperationsAreRecordedFirstUnderReservedNames(RunMode? mode, CacheMode cache)
    {
        var (exit, records) = RunTrace("a := bucket(2, 2)\ns := ratency(3, 1)\nold := a\na := bucket(20, 20)\nx := (old / s) /\\ delay(0)\nd := old / s", mode, cache);
        Assert.Equal(0, exit);
        Assert.Equal(7, records.Length);
        var replay = new Replay(records);
        var nested = replay[4];
        AssertOperationAssignment(nested, "$1", 1, "DeconvolutionExpression");
        AssertReference(replay, nested.Expression!.Children[0], "old", 1);
        AssertReference(replay, nested.Expression!.Children[1], "s", 1);
        var minimum = replay[5];
        AssertOperationAssignment(minimum, "x", 1, "MinimumExpression");
        Assert.Equal((string?)minimum.Record["statement"], (string?)nested.Record["statement"]);
        AssertReference(replay, minimum.Expression!.Children[0], "$1", 1);
        Assert.True(Curve.Equivalent(ReadCurve(replay[6].Result), ReadCurve(nested.Result)));
        Assert.False(Curve.Equivalent(ReadCurve(minimum.Result), ReadCurve(nested.Result)));
    }

    /// <summary>
    /// Checks that a number in a minimum with a curve is recorded as the constant curve of its value, which has that value at every t, 0 included.
    /// </summary>
    [Fact]
    public void NumberInAMinimumWithACurveIsAConstantCurveLiteral()
    {
        var (exit, records) = RunTrace("f := bucket(1, 2)\ny := f /\\ 3");
        Assert.Equal(0, exit);
        Assert.Equal(2, records.Length);
        var replay = new Replay(records);
        AssertOperationAssignment(replay[1], "y", 1, "MinimumExpression");
        AssertReference(replay, replay[1].Expression!.Children[0], "f", 1);
        var constant = Assert.IsType<ConcreteCurveExpression>(replay[1].Expression!.Children[1]);
        var three = new Curve(new Sequence([new Point(0, 3), Segment.Constant(0, 1, 3)]), 0, 1, 0);
        Assert.True(Curve.Equivalent(three, constant.Value));
    }

    /// <summary>Checks that scaling by the reciprocal of a variable refers to the recorded inverse.</summary>
    [Fact]
    public void CurveDivisionRecordsTheInverseOfANamedDivisor()
    {
        var (exit, records) = RunTrace("f := bucket(1, 2)\nx := 2\ny := f / x");
        Assert.Equal(0, exit);
        Assert.Equal(4, records.Length);
        var replay = new Replay(records);
        AssertOperationAssignment(replay[2], "$1", 1, "InvertRationalExpression");
        AssertReference(replay, replay[2].Expression!.Children[0], "x", 1);
        Assert.Equal(new Rational(1, 2), ReadNumber(replay[2].Result));
        AssertOperationAssignment(replay[3], "y", 1, "ScaleExpression");
        AssertReference(replay, replay[3].Expression!.Children[0], "f", 1);
        AssertReference(replay, replay[3].Expression!.Children[1], "$1", 1);
    }

    /// <summary>
    /// Checks that a number operation over a curve operation, d := hDev(f + f, f), records the sum first under a reserved name and the deviation over a reference to it.
    /// </summary>
    [Fact]
    public void NumberOperationOverACurveOperationRefersToItsReservedName()
    {
        var (exit, records) = RunTrace("f := bucket(1, 2)\nd := hDev(f + f, f)");
        Assert.Equal(0, exit);
        Assert.Equal(3, records.Length);
        var replay = new Replay(records);
        AssertOperationAssignment(replay[1], "$1", 1, "AdditionExpression");
        AssertOperationAssignment(replay[2], "d", 1, "HorizontalDeviationExpression");
        AssertReference(replay, replay[2].Expression!.Children[0], "$1", 1);
        AssertReference(replay, replay[2].Expression!.Children[1], "f", 1);
    }

    /// <summary>
    /// Checks that the operations of a statement take reserved names in the order they are written, inner ones first, and that the numbering continues across statements.
    /// Operations inside an assertion or a print are recorded the same way, so that the assertion and the print refer to them.
    /// </summary>
    [Fact]
    public void ReservedNamesFollowTheTraceOrder()
    {
        var (exit, records) = RunTrace("x := 1\ny := ((x + 1) * (x + 2)) - 3\nassert(x + 1 <= 5)\nx * 4");
        Assert.Equal(0, exit);
        Assert.Equal(9, records.Length);
        var replay = new Replay(records);
        AssertOperationAssignment(replay[1], "$1", 1, "RationalAdditionExpression");
        AssertOperationAssignment(replay[2], "$2", 1, "RationalAdditionExpression");
        AssertOperationAssignment(replay[3], "$3", 1, "RationalProductExpression");
        AssertReference(replay, replay[3].Expression!.Children[0], "$1", 1);
        AssertReference(replay, replay[3].Expression!.Children[1], "$2", 1);
        AssertOperationAssignment(replay[4], "y", 1, "RationalSubtractionExpression");
        AssertReference(replay, replay[4].Expression!.Children[0], "$3", 1);
        AssertOperationAssignment(replay[5], "$4", 1, "RationalAdditionExpression");
        Assert.Equal("assertion", (string?)records[6]["kind"]);
        AssertReference(replay, replay[6].Left, "$4", 1);
        AssertOperationAssignment(replay[7], "$5", 1, "RationalProductExpression");
        Assert.Equal("print", (string?)records[8]["kind"]);
        AssertReference(replay, replay[8].Value, "$5", 1);
        Assert.Equal(new Rational(4), ReadNumber(replay[7].Result));
    }

    /// <summary>
    /// Checks that a record carries a computed result only when it assigns an operation.
    /// A literal or a reference already gives the value, so its record has a value and no result.
    /// </summary>
    [Fact]
    public void OnlyOperationsCarryAComputedResult()
    {
        var (exit, records) = RunTrace("f := bucket(1, 2)\ng := f\nh := f + f\nf\nh\nf + f\nx := 1/3\nx");
        Assert.Equal(0, exit);
        Assert.Equal(9, records.Length);
        var carriesResult = records.Select(record => record["result"] is not null);
        // the assignment of h and the print of f + f, recorded as $1, are the only operations
        Assert.Equal([false, false, true, false, false, true, false, false, false], carriesResult);
    }

    /// <summary>
    /// Checks that y := x records a reference to x's first assignment when x holds a fraction.
    /// Reassigning x to another fraction must leave y equal to the earlier value.
    /// </summary>
    [Fact]
    public void FractionAliasRetainsTheOriginalAssignmentReference()
    {
        var (exit, records) = RunTrace("x := 1/3\ny := x\nx := 2/3\nassert(y = 1/3)");
        Assert.Equal(0, exit);
        Assert.Equal(4, records.Length);
        var replay = new Replay(records);
        AssertValueAssignment(replay[1], "y", 1);
        AssertReference(replay, replay[1].Expression, "x", 1);
        AssertValueAssignment(replay[2], "x", 2);
        Assert.Equal(new Rational(2, 3), ReadNumber(replay[2].Expression));
        AssertReference(replay, replay[3].Left, "y", 1);
        Assert.Equal(new Rational(1, 3), ReadNumber(replay[3].Right));
        Assert.True((bool)records[3]["holds"]!);
    }

    /// <summary>
    /// Checks whether formatting an unevaluated assignment retains or clears its unnamed sum according to the session cache policy.
    /// The sum starts uncomputed, and the cheap-cache threshold is zero so it is eligible for clearing after convolution.
    /// </summary>
    [Theory]
    [MemberData(nameof(CacheRetention))]
    public void TraceComputationUsesTheSessionsCacheSettings(bool clearing, bool retained)
    {
        var program = MppgProgram.FromText("f := (bucket(1, 2) + bucket(3, 4)) * ratency(2, 3)");
        Assert.Empty(program.Errors);
        var state = new State
        {
            CacheSettings = new CacheSettings
            {
                ClearOperandsWhenComputed = clearing,
                CheapCacheElementThreshold = 0
            }
        };
        var statement = Assert.IsType<Assignment>(Assert.Single(program.Statements));
        var output = statement.ExecuteToFormattable(state, false);
        var expression = Assert.IsType<ConvolutionExpression>(output.Expression);
        var sum = Assert.Single(expression.Operands.OfType<AdditionExpression>());
        Assert.False(sum.IsComputed);
        using var writer = new StringWriter();
        new JsonTraceStatementFormatter(writer, state).FormatStatementOutput(statement, output);
        Assert.Equal(retained, sum.IsComputed);
        var lines = writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.NotNull(JObject.Parse(lines[^1])["result"]);
    }

    /// <summary>
    /// Checks that, without a path, the trace is written beside the script, named after it, and that the run still writes its ordinary output.
    /// </summary>
    [Fact]
    public void TraceWithoutAPathIsWrittenBesideTheScript()
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "hdev.mppg");
            File.WriteAllText(path, "alpha := bucket(1, 2)\nbeta := ratency(3, 4)\nhDev(alpha, beta)");

            var (exit, output) = Run(["run", path, "--output-trace", "--deterministic"]);

            Assert.Equal(0, exit);
            Assert.Contains("14/3", output);
            var records = File.ReadAllLines(Path.Combine(directory.FullName, "hdev.trace.jsonl"))
                .Select(JObject.Parse)
                .ToArray();
            Assert.Equal(["syntaxVersion", "assignment", "assignment", "assignment", "print"], records.Select(r => (string?)r["kind"]));
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>
    /// Checks that a trace with an explicit ExpressionsBased run mode is refused before the script is read, and writes no trace.
    /// </summary>
    [Fact]
    public void TraceIsRefusedWithExpressionsBasedRunMode()
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "script.mppg");
            var tracePath = Path.Combine(directory.FullName, "script.trace.jsonl");

            var (exit, output) = Run(["run", path, "--output-trace", tracePath, "--run-mode", "ExpressionsBased"]);

            Assert.Equal(1, exit);
            Assert.Contains("cannot be combined with --run-mode ExpressionsBased", output);
            Assert.False(File.Exists(tracePath));
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>
    /// Checks that a trace path in a directory that does not exist gives exit code one before the script runs.
    /// </summary>
    [Fact]
    public void AnUnwritableTracePathIsRefused()
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "script.mppg");
            File.WriteAllText(path, "x := 1\nx");

            var (exit, output) = Run(["run", path, "--output-trace", Path.Combine(directory.FullName, "missing", "t.jsonl")]);

            Assert.Equal(1, exit);
            Assert.Contains("cannot write the trace", output);
            Assert.DoesNotContain("x = 1", output);
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>Checks that an explicit path replaces its old contents and leaves the default destination unused.</summary>
    [Fact]
    public void TheTraceReplacesTheSelectedFile()
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "script.mppg");
            var tracePath = Path.Combine(directory.FullName, "custom.jsonl");
            File.WriteAllText(path, "x := 1");
            File.WriteAllText(tracePath, new string('!', 4096));

            var (exit, _) = Run(["run", path, "--output-trace", tracePath, "--deterministic"]);

            Assert.Equal(0, exit);
            Assert.False(File.Exists(Path.Combine(directory.FullName, "script.trace.jsonl")));
            var records = File.ReadAllLines(tracePath).Select(JObject.Parse).ToArray();
            Assert.Equal(["syntaxVersion", "assignment"], records.Select(r => (string?)r["kind"]));
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>
    /// Checks that a trace path naming the script itself is refused, and the script is left as it was.
    /// </summary>
    [Fact]
    public void ATracePathNamingTheScriptIsRefused()
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "script.mppg");
            File.WriteAllText(path, "x := 1");

            var (exit, output) = Run(["run", path, "--output-trace", Path.Combine(directory.FullName, ".", "script.mppg")]);

            Assert.Equal(1, exit);
            Assert.Contains("would overwrite the script", output);
            Assert.Equal("x := 1", File.ReadAllText(path));
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>
    /// Checks that a missing input file gives exit code one and writes no trace.
    /// </summary>
    [Fact]
    public void MissingInputFileWritesNoTrace()
    {
        var directory = Directory.CreateTempSubdirectory("trace-");
        try
        {
            var path = Path.Combine(directory.FullName, "missing.mppg");
            var tracePath = Path.Combine(directory.FullName, "missing.trace.jsonl");

            var (exit, output) = Run(["run", path, "--output-trace", tracePath]);

            Assert.Equal(1, exit);
            Assert.Contains("file not found", output);
            Assert.False(File.Exists(tracePath));
        }
        finally { directory.Delete(recursive: true); }
    }

    /// <summary>
    /// Checks that an ambiguous scalar-division warning is emitted before the records of its statement.
    /// The warning identifies the affected statement and leaves the successful execution outcome intact.
    /// </summary>
    [Fact]
    public void ScalarDivisionGroupingWarningPrecedesTheAssignment()
    {
        var (exit, records) = RunTrace("f := bucket(1, 2)\na := f / 1/2");

        Assert.Equal(0, exit);
        Assert.Equal(4, records.Length);
        var warning = records[1];
        Assert.Equal("warning", (string?)warning["kind"]);
        Assert.Contains("Parenthesise the divisor", (string?)warning["message"]);
        Assert.Contains("f / 1 / 2", (string?)warning["message"]);
        // Statement text makes the parsed left-associative division explicit.
        Assert.Equal("a := (f / 1) / 2", (string?)warning["statement"]);
        Assert.All(records[2..], record => Assert.Equal((string?)warning["statement"], (string?)record["statement"]));
        AssertOperationAssignment(new Replay(records)[3], "a", 1, "ScaleExpression");
    }

    /// <summary>
    /// Checks that a declared period length of 99 for a sequence of length one produces a warning before the assignment of the curve.
    /// This warning arises during expression evaluation and must retain the statement that caused it.
    /// </summary>
    [Fact]
    public void PeriodLengthMismatchWarningPrecedesTheAssignment()
    {
        const string statement = "x := upp(period([(0, 0)] ](0, 0) 0 (1, 0)[), 1, 99)";
        var (exit, records) = RunTrace(statement);

        Assert.Equal(0, exit);
        Assert.Equal(2, records.Length);
        var warning = records[0];
        Assert.Equal("warning", (string?)warning["kind"]);
        Assert.Contains("declared period length 99", (string?)warning["message"]);
        Assert.Contains("length is 1", (string?)warning["message"]);
        Assert.Equal(statement, (string?)warning["statement"]);
        AssertValueAssignment(new Replay(records)[1], "x", 1);
    }
}
