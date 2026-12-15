# Command-line guide

`nancy-playground` runs MPPG programs interactively or from a file, and converts them to C# programs using Nancy.
See the [syntax manual](syntax.md) for the MPPG language.

## Commands

```sh
nancy-playground interactive
nancy-playground run input.mppg
nancy-playground convert input.mppg --output-file output.cs
nancy-playground manual convolution
```

With no command, the CLI starts an interactive session.
Use `nancy-playground --help` for the command list.
For the options of a particular command, append `--help` to its name.

```sh
nancy-playground interactive --help
nancy-playground run --help
nancy-playground convert --help
```

`--version` prints the build's version and commit identifier.

## Interactive sessions

```sh
nancy-playground
```

Enter one MPPG statement per line.
Each line is parsed against the current session state.

```text
x := 1
x + 2
```

The first line assigns `1` to `x`.
The second prints `3`.

| Session command | Effect |
| --- | --- |
| `!help` or `!manual` | Shows the syntax manual; a following query searches it. |
| `!clihelp` | Shows CLI help. |
| `!quit` or `!exit` | Ends the session. |
| `!clear` | Resets variables and executed statements, retaining command history and the startup syntax-version policy. |
| `!clear --history` | Also clears editor history. |
| `!load input.mppg` | Trims each line, skips blanks and `//` comments, and executes the remaining lines in the current session. |
| `!load input.mppg --history` | Adds the trimmed, non-skipped lines to editor history. |
| `!export session.mppg` or `!save session.mppg` | Writes the session's recorded program as MPPG. |
| `!convert session.cs` | Writes the recorded program as C# using the direct Nancy profile. |

The session records each statement before executing it, so a saved program can include statements that failed during execution.
Lines rejected by the parser can appear in the editor history but are omitted from the saved program.

`!load` reads one statement per line without validating the whole file first.
Earlier lines can execute before a later line fails.
The session reports syntax and execution errors and continues, even with `--on-error Stop`.
This applies to both typed input and `!load`.
Use [`run`](#failures-and-exit-status) to validate the whole script before execution and choose whether to stop on errors.

Use paths without spaces because session commands split arguments on spaces.
`--export-root PATH` selects the root for interactive plot files and relative `!export`, `!save` and `!convert` destinations.
It defaults to the working directory.
`!load` resolves its input path against the working directory, not the export root.
Session exports overwrite an existing destination; choose the filename accordingly.

A terminal uses the line editor by default.
`--line-input` reads whole lines instead; redirected input selects it automatically.
With `NancyNew`, typed input is not echoed by default, while line input is; `--echo` overrides the choice.
`!load` enables echo for loaded statements with `NancyNew`, even with `--echo false`.
End of input closes the session.

## Run a script

For example, save this program as `input.mppg`:

```text
x := 1
y := x + 2
x := 9
y
assert(y = 3)
```

```sh
nancy-playground run input.mppg --no-gui
```

The assignment to `y` uses the value of `x` at that point, so reassigning `x` leaves `y` unchanged.
The program prints `3`, and its assertion succeeds.
The default output also echoes statements and reports assignments.

### Failures and exit status

`run` reads and validates the whole script before executing its statements.
With the default `--on-error Stop`, any syntax error aborts the run before execution begins.
`--on-error Continue` prints syntax diagnostics and executes the recovered statements.

For `run`, `Stop` returns a nonzero exit status on syntax errors or an execution error that aborts the run.
`Continue` returns zero if execution reaches the end, even after a failure.
Check the reported errors and which statements ran, since recovery can skip statements after an invalid line.
A false assertion reports `false` and leaves the exit status unchanged.
Missing input files and invalid command options are failures independently of the statement error policy.

`--verbose` adds diagnostic details such as the original parser message, the matching diagnostic rule and expected tokens.
See [error messages](error-messages.md) for the diagnostic model.

## Convert to C#

```sh
nancy-playground convert input.mppg --output-file output.cs
nancy-playground convert input.mppg --use-expressions --output-file expressions.cs
```

The default profile emits calls to Nancy's direct API.
`--use-expressions` emits Nancy.Expressions code.
Conversion writes the C# file; it does not execute the input or run the generated program.

The default output filename is the source path with `.cs` appended, for example `input.mppg.cs`.
An existing destination requires `--overwrite`.
The generated header names only the input filename unless `--full-source-path` is selected.

The output is a file-based C# application, with package directives derived from the Playground build's dependency catalog.
Running the generated file requires .NET SDK 10 or later.

```sh
dotnet run output.cs
```

A successful conversion does not establish that the generated application builds or executes successfully.
Building it can require restoring its declared packages.
Check both generated-program execution and interpreter results when comparing the two paths.

With `--use-expressions`, choose the [cache policy](#caching) for the generated code using `--cache KeepAll` or `--cache ClearIntermediates`.
Omitting `--cache` leaves the expression defaults in effect.
The direct Nancy profile rejects `--cache`.

By default, `convert` builds a Roslyn syntax tree.
`--legacy-string-conversion` selects the older string-based generator.

## Output and plots

Select the formatter with `-o MODE` or `--output-mode MODE`.

| Output mode | Use |
| --- | --- |
| `NancyNew` (default) | Formatted statement, assignment and result output. |
| `MppgClassic` | Output following the style of the RTaW console. |
| `ConvertReferencePrints` | In `run`, prints explicit expression results in Nancy notation for comparison with generated C# output. |

`ConvertReferencePrints` prints assertion results but suppresses execution errors on the console.
Use `NancyNew` or a [trace](#record-a-trace) to inspect those failures, especially with `Continue`.
`MppgClassic` renders neither raster nor TikZ plots.
Interactive mode uses the classic formatter if you select `ConvertReferencePrints`.

### Console and plot output

`--no-welcome` suppresses the build and attribution banner.
With `NancyNew`, `run` echoes input by default; `--echo false` disables it.
`--no-gui` prevents plot windows from opening while allowing plot files to be written.

For script execution, plots default to the script's directory.
Use `--plots-root-mode CurrentDirectory` for the working directory, or `--plots-root PATH` for an explicit directory.
An explicit path implies `Custom`; do not combine it with a different root mode.

## Syntax versions

A program can declare its language version at the beginning:

```text
#!syntax version 1.2
x := 1
```

For `run` and `convert`, put the version declaration first, before comments or blank lines.
In an interactive session, including `!load`, a declaration can apply until the session executes a statement or fixes a version.
The fallback is `latest` unless specified.
`--syntax-version 1.2` supplies a fallback where no declaration applies; an applicable declaration wins.
`--syntax-version-forced 1.2` overrides the declared version and takes precedence over the fallback option.
Both options accept `latest`.
They control MPPG syntax, not Nancy package versions.

## Advanced topics

### When values are computed

| Option | Assignment behavior |
| --- | --- |
| `--run-mode ExpressionsBased` (default) | Builds a Nancy expression and computes its value when needed. |
| `--run-mode PerStatement` | Builds the expression and computes its value at the assignment. |

Prints of values, assertions and plots can require computation in either mode.
Expression construction itself can fail before a numerical value is requested.
An error in a deferred computation may first appear when a later statement uses its result.
A property assertion can sometimes be decided directly from the expression, without computing the curve.
In either mode, `run` parses the whole script before execution.

### Caching

| Option | Computed values retained |
| --- | --- |
| `--cache KeepAll` (default) | Keeps computed intermediate values. |
| `--cache ClearIntermediates` | Releases eligible unnamed curve values after use. |

Clearing preserves named values, input leaves, numbers and curves below the library's cheap-cache threshold.
A cache hit reuses the value without clearing previously computed operands.
The cache policy is independent of when assignments are evaluated.
For example, the following command computes each assignment immediately and releases eligible intermediate values.

```sh
nancy-playground run input.mppg --run-mode PerStatement --cache ClearIntermediates
```

Both `--run-mode` and `--cache` also apply to interactive sessions.

```sh
nancy-playground interactive --run-mode ExpressionsBased --cache ClearIntermediates
```

### How expressions are stored

With the default `--expression-storage Spans`, `run` keeps the source text and records the source span of each expression and the types of its variables.
Each time a statement needs an expression, ANTLR parses it again from that span.
With `--expression-storage Trees`, the parser keeps the syntax tree of each expression and the execution visitor uses it directly.
This avoids parsing expressions twice but can exhaust memory on large scripts.
Both options validate the whole script before execution and work with either run mode.

`convert` always parses the full source and does not use `--expression-storage`.

### Choosing the syntax error reporting mode

Both `--syntax-errors` modes use declared types to distinguish numbers from functions.
The default `--syntax-errors TypedParse` reports errors from the first parse, which classifies names and punctuation during lookahead.
With `--syntax-errors UntypedReparse`, the parser retries invalid input with the original lexer tokens and reports errors from that pass.
The two parses can point to different tokens and give different messages.
The choice applies to `run`, `interactive` and `convert`.

### Record a trace

```sh
nancy-playground run input.mppg --output-trace trace.jsonl
```

The command writes [JSON Lines](json-trace.md) to `trace.jsonl` in the working directory and keeps the ordinary console output.
Omit the path after `--output-trace` to write `input.trace.jsonl` beside the script.
The command refuses a trace path whose full path equals the input script's full path.
An existing trace file is overwritten without prompting.
A trace includes computed results, so the option implies `PerStatement` and conflicts with an explicit `--run-mode ExpressionsBased`.
Check the error records even if the command exits successfully.

### Deterministic output and timings

`run --deterministic` removes ordinary run timings and disables raster plot generation.
`NancyNew` and `ConvertReferencePrints` still render TikZ plots in deterministic runs.
Combining it with `--verbose` still prints the initial parsing duration; omit `--verbose` when comparing repeatable text output.

The verbose parsing duration includes reading the file, parsing the whole script and constructing statements.
`Total computation time` sums the timers for successful assignments and value prints.
It excludes assertions, plots, initial parsing and output formatting.
The timers include local parsing and expression construction.
Use an external elapsed-time measurement for complete invocation time.
