# Extending the syntax

To add an operator to MPPG, give it a rule in the grammar and specify how to evaluate it and how to translate it to C# for each of the two Nancy APIs.
The lower non-increasing closure, written `lownonincclosure(f)` or `lownoninc(f)` since syntax 1.4, illustrates each change.
Both spellings denote the greatest wide-sense non-increasing function below `f`.

## An operator can combine existing operations

The lower non-increasing closure of `f` can also be written as `f * zero`.
At time `t`, the min-plus convolution with the zero curve takes the infimum of `f` over the interval from 0 to `t`.
This gives a way to implement the operator even if Nancy has no method of its own for it.

In this case Nancy already provides `ToLowerNonIncreasing()`.
Calling it on a `CurveExpression` builds an expression, so that `printExpression` can show the operation before the curve is computed.
When implementing an operator by composing other operations, build the composition symbolically for the same reason.
Check the domain of each operation, including the cases of zero, negative and infinite arguments, and reject inputs for which the result would be incorrect.

## The grammar determines the type of the result

The parser uses the right-hand side of an assignment to decide whether the variable names a number or a function.
In [Mppg.g4](../Nancy-Playground/MppgParser/Grammar/Mppg.g4), the two spellings of the closure have separate lexer rules and share one alternative of `functionEnclosedExpression`.

```antlr
LOWNONINC : 'lownoninc' {IsVersion1_4OrLater()}?;
LOWNONINCCLOSURE : 'lownonincclosure' {IsVersion1_4OrLater()}?;
```

```antlr
| (LOWNONINC | LOWNONINCCLOSURE) '(' functionExpression ')' #functionLowNonIncreasingClosure
```

The argument and the result are both functions.
The label after `#` gives the visitors their method name, `VisitFunctionLowNonIncreasingClosure`.

The parser also looks ahead to distinguish, for example, multiplication of two numbers from multiplication of a function by a number.
In `2 * lownonincclosure(f)`, it must recognise the start of a function on the right of `*`.
Include **each spelling** in the appropriate set in `@parser::members`.

| Kind of call | Example | Grammar rule | Set used for lookahead |
|---|---|---|---|
| Returns a function | `lownoninc(f)` | `functionEnclosedExpression` | `FunctionExpressionStarters` |
| Takes functions and returns a number | `hDev(f, g)` | `numberReturningfunctionOperation` | `NumberReturningFunctionStarters` |
| Takes numbers and returns a number | `abs(x)` | `numberEnclosedExpression` | `ScalarFunctionStarters` |
| Preserves the type of its argument | `floor(x)`, `floor(f)` | Both enclosed expression rules | `TypePreservingFunctionStarters` |

For a constructor, see `functionConstructor` and the entry for `stair` in `FunctionExpressionStarters`.
For a command, start with the statement that invokes it.

### A new keyword can hide a variable name

A script written before syntax 1.3 could use `floor` as a variable name.
With `#!syntax version 1.2` on its first line, the lexer still reads `floor` as an identifier.

Put the new keyword's lexer rule before `IDENTIFIER` and gate it with the predicate for the version that introduces it.
When adding a version, define it in `SyntaxVersion`, update `Latest` and `All`, and add the corresponding lexer predicate.
Record each new spelling in `VersionedKeywords.IntroducedIn` so that the parser can suggest an earlier version when a script uses the word as a name.
Check the examples and test scripts for such names and give affected scripts the appropriate version directive.

An operator symbol such as `>` cannot be a variable name.
The predicate on the `>` alternative of `assertionOperator` enables strict inequality from syntax 1.1 onwards while leaving `>` available as a line-comment marker in every version.

### Regenerate the parser from the grammar

Run the following command from the root of the repository after editing `Mppg.g4`.

```powershell
pwsh ./Nancy-Playground/MppgParser/Grammar/regen-grammar.ps1
```

The script generates the C# parser and visitor methods under `Grammar/`.
Make any corrections in the grammar and regenerate the files.

## Execution and conversion visit the same grammar alternative

Override the generated method in each of the following [visitors](../Nancy-Playground/MppgParser/Visitors).
For the closure, both spellings reach the same override in each visitor.

| Command | Visitor | What the override builds |
|---|---|---|
| `run` and `interactive` | `ExpressionVisitor` | A Nancy expression for the result |
| `convert` | `ToNancyCodeTreeVisitor` | A Roslyn syntax tree for C# using Nancy directly |
| `convert --use-expressions` | `ToNancyExpressionsCodeTreeVisitor` | A Roslyn syntax tree for C# using Nancy.Expressions |

The two Roslyn visitors are in `Visitors/CodeGeneration/`.
Check the return type of each API call, since the generated expression must also type-check as an operand of the enclosing operation.
The option `--legacy-string-conversion` selects the older visitors that emit C# as strings.
Implement the same operation in `ToNancyCodeVisitor` and `ToNancyExpressionsCodeVisitor` for that option.

ANTLR's default visitor traverses the children of an alternative.
A missing override can therefore go unnoticed until a converted program omits the operation or gives the wrong result.

## Printing, diagnostics and help

- **Printing.** Implement the corresponding method in `MppgReformatVisitor` to write the statement back in MPPG.
  The closure uses `WriteTight(context)` to keep the opening parenthesis next to the name, as in `lownoninc(f)`.
  See [MPPG Formatting Style](formatting-style.md).
- **Argument counts.** For a call with a fixed number of arguments, enter each spelling and its count in `CallArity`.
  Both names of the closure take one argument.
  This table lets the parser report `'stair' takes 3 arguments` for `f := stair(1)`.
  See [Error messages](error-messages.md).
- **Completion and help.** Add each spelling to `InteractiveCommand.Keywords.cs` and document the operation in `HelpDocument.cs` for `!help` and `manual`.
- **Syntax reference.** Update the operator and version tables in [MPPG Syntax](syntax.md).

## Check the same script in the interpreter and both conversions

Choose a case where omitting the operation changes the answer.
For the closure, compare the result with `f * zero` on a curve that increases somewhere.
A non-increasing input would already equal its closure.

- Check the grammar alternative in `SemanticPredicateParsing`, including a mixed expression such as `2 * lownonincclosure(f)`.
- Check values and domain boundaries in `CurveParsing` or `RationalParsing`.
- Check the generated C# in `CodeConversion`.
  Add cases to `run-testcases/` and `convert-testcases/` and compare the interpreter's result with the results of compiling and running both generated programs.
- Check the printed statement in `MppgReformatVisitorTests`.
  For each entry in `CallArity`, supply a valid argument list in `CallArityTests` so that the tests can also try one argument too many.
- Check that the keyword works in its new version and remains available as a name in the preceding version.
  The keyword tests use `VersionedKeywords.IntroducedIn`.
  For symbols, add explicit cases like those for `<` and `>` in `SyntaxVersioning.cs`.
