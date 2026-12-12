# JSON computation traces

Use `nancy-playground run input.mppg --output-trace` to write the computations of a script as JSON Lines, one JSON object per line, to `input.trace.jsonl` in the script's directory.
Use `--output-trace trace.jsonl` after the script to write them to `trace.jsonl` instead, relative to the current directory.
The command refuses a trace path whose full path equals the input script's full path.
An existing trace file is overwritten without prompting.
The run is otherwise an ordinary run: it writes its usual output, prints, assertions and plots included, and the trace beside it.
The first record gives the effective syntax version.
A valid opening version declaration, non-version preamble directives, comments and empty lines have no statement records.
A later valid version declaration in the preamble produces a `directive` record explaining why it was ignored.
An unusable version in the preamble produces an `error` record and can produce a second one under `Continue`.

The trace is written for a checker: a program that verifies, independently of Nancy, the results Nancy computed.
The trace records operations in the expressions passed to the writer, with the exceptions in [Values and references](#values-and-references).

## Records

Every record has `schemaVersion` (1), `kind`, and `statement`, the statement that produced it.
For executed statements, `statement` is the parser's formatted text, which may add parentheses to show how an expression was parsed.
Fields that do not apply are omitted.

| `kind` | Fields |
| --- | --- |
| `syntaxVersion` | `version`, as `1.4`; its `statement` is empty |
| `assignment` | `variable`, `generation` and `expression`; `result` when the expression is an operation |
| `assertion` | `left`, `relation`, `right` and `holds` |
| `propertyAssertion` | `operand`; `property`, the property's name in MPPG, such as `subadditive`; `negated`, true for `is not`; and `holds` |
| `print` | `value` |
| `printExpression` | `value`, the variable whose expression the statement shows |
| `plot` | `values`, the input curves of `plot` or `plotTikz`, in order |
| `directive` | for a version directive, which is not applied among the statements, `message`, the reason |
| `warning` | `message`, a parsing or execution warning |
| `error` | `message`, a parse or execution failure |

`expression`, `result`, `left`, `right`, `operand`, `value` and each of `values` are expressions in the JSON format of Nancy.Expressions, which its `ExpressionNewtonsoftJsonConverter` reads and writes.

For example, `out := (ac / sc) /\ delay(0)`, with `ac` and `sc` assigned before it, produces these two records (curves shortened):

```json
{"schemaVersion":1,"kind":"assignment","statement":"out := (ac / sc) /\\ delay(0)","variable":"$1","generation":1,"expression":{"type":"deconvolution","left":{"type":"reference","name":"ac"},"right":{"type":"reference","name":"sc"}},"result":{"type":"concreteCurve","value":{…}}}
{"schemaVersion":1,"kind":"assignment","statement":"out := (ac / sc) /\\ delay(0)","variable":"out","generation":1,"expression":{"type":"minimum","operands":[{"type":"reference","name":"$1"},{"type":"concreteCurve","value":{…}}]},"result":{"type":"concreteCurve","value":{…}}}
```

## Values and references

An expression in a record is one of:

- a literal: a curve, as `{"type":"concreteCurve","value":…}` with the curve in Nancy's JSON format for curves, or a number, as `{"type":"rationalNumber","value":…}` with the number in Nancy's JSON format for rationals;
- a reference, `{"type":"reference","name":"x"}`, to the value of an earlier assignment;
- in an assignment, an operation whose operands are literals and references.

A `result` is always a literal.
A number is written as `{"num":-3988,"den":25}`, reduced, or as a bare integer when the denominator is one.
An integer outside the range of a 64-bit signed integer, as a bare integer, a `num`, a `den` or a field of a curve, is written as a string of decimal digits.
Plus and minus infinity are written with denominator zero, as `{"num":1,"den":0}` and `{"num":-1,"den":0}`.

Signed numeric literals and fractions of finite literals with a nonzero denominator, including `1/(3/2)`, are written as literals.
`f / 2` scales by the literal `1/2`.
For `f / x`, the inverse of the variable is an operation recorded before the scaling.
`x / 3` and `(1 + 2) / 3` are also operations.

The playground computes some numbers before recording them, and the trace records the literal that stands for each, with no record of the computation and no reference to the variables the number came from:

- the arguments of a constructor, as `x` in `ratency(x, 1)`;
- a number in a minimum, a maximum or a deconvolution beside a curve, as `n` in `f /\ n` or in `f /\ (n + 1)`, written as the constant curve of its value;
- a number compared with a curve in an assertion, as `3` in `assert(f <= 3)`, written as the constant curve the assertion compares the curve with;
- each number of a composition, as in `2 comp 3`, written as its constant curve; a number composed with a curve, `n comp f`, is recorded as the constant curve of `n`, and a curve composed with a number, `f comp n`, as the constant curve of the value of `f` at `n`.

Plot options appear only in `statement`, even when evaluating a bound such as `xlim = [0, 1 + 2]` requires a computation.

The constant curve of a number has that value at every t, 0 included.

The `generation` of an assignment counts the successful assignments to its variable, from 1.
A name and a generation identify one assignment, so that two assignments of equal values stay apart.
A reference names a variable, and stands for the assignment of that name most recent before its record: after `x := 1`, `y := x`, `x := 1`, the assignment of `y` refers to `x` generation 1, and `x` has generation 2.
In an error-free trace, resolve each reference against the latest earlier assignment of that name, then update the lookup for the current assignment.
`ExpressionNewtonsoftJsonConverter.WithReferences` reads expressions with that lookup.
If writing an assignment fails after the session stores it, later references can name a binding absent from the trace, even when an older binding has the same name.

## Operations

An assignment record holds at most one operation.
An operation inside another one is recorded first, as an assignment to a reserved name `$1`, `$2`, …, with generation 1, and the enclosing operation refers to it.
No script variable can take such a name, since MPPG names start with a letter or an underscore.
The reserved names increase in the order they are written, and each is assigned once in a trace; a statement whose computation fails leaves its numbers unused.
An operation in an assertion, a property assertion or a print is recorded the same way, so that these records hold only literals and references.

The `type` of an operation names the Nancy.Expressions node that computed the result, whose documentation defines the operation.
It is the name of the node's class without `Expression`, starting with a lower-case letter, as `deconvolution` for `DeconvolutionExpression`.
The node's other fields follow the format of Nancy.Expressions: `operand` for a unary operation, `left` and `right` for a binary one, `operands` for an n-ary one such as a sum or a minimum, in the order of the node.

## Execution

Tracing computes each statement as it executes, to record its result at that statement: `--output-trace` implies `--run-mode PerStatement`, and is refused with an explicit `--run-mode ExpressionsBased`.
It uses the session's cache policy without changing the expressions' computation settings.
Since each operation is recorded with its result, tracing computes every operation it records, whether or not the statement itself needs its value.
The records of a statement are written once its computations succeed; a failed computation writes an `error` record instead and leaves the previous assignment of the variable in place.
Building the records can compute again the value of an operation nested in the statement, which `--cache ClearIntermediates` does not keep; if that fails, the statement has an `error` record although its assignment was made.
Warnings appear as separate records before the records of their statement and do not change the exit code.
Syntax errors are recorded as `error` records before any statement runs.
`--on-error Stop` (the default) returns a nonzero exit code on syntax or execution errors; `Continue` emits the error records and continues, returning zero at the end as in ordinary execution.
A false assertion is recorded with `holds: false` and does not itself change the exit code.
With `Continue`, a syntax error can give two `error` records: one for the parse, and one for the statement it leaves invalid.

The trace does not retain a separate history of expression objects.
The interpreter's existing statement history and live expression operands can still retain old expressions.
The script is parsed in full before execution; tracing is not an incremental parser.

## Checking a trace

An operation record supplies the operation, its operands and the result computed by Nancy.
A checker in .NET can read the operation back as a Nancy.Expressions expression and compute it again.
A checker can verify that result against the operation, by equality or by an upper bound as its own capabilities allow.
An `assertion` or `propertyAssertion` record instead preserves a condition written in the script; `holds` is nancy-playground's evaluation of that condition, not a proof.
For example, `s := f + g` records Nancy's sum, while a following `assert(s = bucket(99, 100))` records a separate comparison with the literal curve, kept even when the comparison is false.
When executing enhanced benchmark scripts that contain results recorded by another tool, report the checks of those snapshot assertions separately from the checks of Nancy's computations.
A trace is input to a checker, not evidence that any operation in it has been verified: report the operations a checker skipped, and the error records, when reporting coverage.
