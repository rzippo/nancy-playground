# MPPG Syntax

Here are the supported constructs by the _MPPG_ syntax.

I aim to support as many constructs as possible, to run all existing code, but also extend it when useful.

> The extensions are optional, through the syntax version directives.

This syntax is re-organized, compared to the source material [[1]](https://www.realtimeatwork.com/minplus-quickref-syntax/)[[2]](https://www.realtimeatwork.com/minplus-console/RTaW-MinplusConsole-UserManual.pdf), to better guide implementation.
To add to the syntax, see [Extending the syntax](/docs/extending-the-syntax.md).

Spaces and tabs are ignored.
A newline terminates a statement, so there is one statement per line.

## Comments ✅

### Line comments

Lines that start with `//`, `%`, `#` or `>` are comments and are ignored.

```
// This is a comment
% This is also a comment
# This is a comment as well
> This is a comment as well
```

> Fun thing, `%`, `#` and `>` are not documented.
> They are used heavily, for example, in the PhD Thesis of Guidolin--Pina.

### Inline comments

Statements may end with comments that start with `//`, `%` or `#`.
Inline comments cannot start with `>`.

```
f := ... // This is a comment
g := ... % This is also a comment
h := ... # This is a comment as well
```

## Types ✅

The syntax supports _function_ and _scalar_ values.

> _Function_ is how MPPG names _curves_.

## Variable declaration ✅

Functions and scalars can be given a name and recalled later using the `:=` syntax.

```
f := ...
```

Variable references must point to variables that were already declared in the current script or interactive session.
Forward references and unknown names are rejected by the parser instead of being guessed as either scalars or functions.

## Function constructors

### Known functions

Here is the information in a markdown table format:

| Expression | Description | Implemented |
|----|----|----|
| ratency(a,b) | Constructs a rate-latency service function with rate $a \geq 0$ and latency $b \geq 0$. | ✅ |
| bucket(a,b)| Constructs a leaky bucket arrival function with slope $a \geq 0$ and constant $b \geq 0$. | ✅ |
| affine(a,b)| Constructs an affine function with slope $a$ and constant $b$. The function is right-continuous at $x=0$, i.e., $f(0+)=f(0)$. Also spelled `Affine`, which the original console takes. | ✅ |
| step(o,h) | Constructs a step function with the step occurring at time $o$ and height $h$. The step is left-continuous. | ✅ |
| stair(o,l,h)| Constructs a staircase function with the first step at time $o$, length $l$, and height $h$. It is left continuous. | ✅ |
| delay(o) | Constructs a burst-delay function that occurs at time $o$. | ✅ |
| zero | Constructs a function that has zero as its value everywhere: $f(x)=0$ for $x \geq 0$. | ✅ |
| epsilon | Constructs the "epsilon" function: $f(x)=+\infty$ for $x \geq 0$. | ✅ |

### Arbitrarily-shaped functions ✅

A more general syntax is available to define functions that do not fit in the shapes above.
One can use `uaf` to define Ultimately Affine functions, and `upp` to define Ultimately Pseudo-Periodic functions.

Both are built using _segments_.

#### Segments 🟨

> Despite the name, they sound more like _elements_ of Nancy.

| Expression | Description | Implemented |
|----|----|----|
| [(x, y)] | A _spot_ in $(x, y)$ | ✅ |
| [(x1, y1)slope(x1, y1)] | A segment from $(x1, y1)$ to $(x2, y2)$, with the given slope. The right spot is included. | ✅ |
| [(x1, y1)slope(x1, y1)[ | A segment from $(x1, y1)$ to $(x2, y2)$, with the given slope. The right spot is not included. | ✅ |
| ](x1, y1)slope(x1, y1)] | A segment from $(x1, y1)$ to $(x2, y2)$, with the given slope. The left spot is not included, but right one is. | ✅ |
| [(x1, y1)(x1, y1)[ | A segment from $(x1, y1)$ to $(x2, y2)$. The slope is automatically computed. | ✅ |

The docs claim "x and y could be any number, or +inf, +infinity, -inf,
-infinity", which opens to _a lot_ of edge cases and uncertainty.

The end value of a segment is used for consistency checks, even for a right-open segment.

#### Ultimately Affine functions ✅

```
uaf(SEGMENT+) 
```

At least one segment is required, and the last segment must extend to $+\infty$.
Example:

```markdown
uaf( [(0,-3)1(1,-2)[ [(1,-2)2(7,10)[ [(7,10)0(+inf,10)[ )
```

> The following does not work and I don't know why:
> ```
> uaf( [(0,-3)1(1,-2)[ [(1,-2)2(7,10)[ [(7,10)1(+inf,+inf)[ )
> ```

#### Ultimately Pseudo-Periodic functions ✅

```
upp([SEGMENT*,] period(SEGMENT*) [, incr[,period]])
```

> Construct an ultimately pseudo-periodic function.
> The * means optional. "period" is a mandatory field. 
> First segment list is the finite part. 
> The second part is the pseudo-periodic part. 
> Both `incr` and `period` are optional.

`incr` is authoritative:
giving a height other than the one the periodic part implies produces a different function.
`period` is informational, and a length other than the one the periodic part implies is ignored.

Both `incr` and `period` take a [number expression](#number-syntax), as the endpoints and slopes of the segments do:
an integer, a decimal, an infinity, a fraction, a variable, or a compound of these.
A declared `period` that does not match the sequence draws a warning, and is ignored either way:
the sequence is what the curve uses.
RTaW takes a variable as the declared `period` but not as `incr`, and refuses a signed numerator (`+1/2`) in both, which `nancy-playground` accepts.

##### Examples

```
upp( period( [(0, 0) 0 (2, 0)[ [(2, 0) 1 (7, 5)] ](7, 5) 0 (12, 5)[ ))
```

```
upp( [(0, +Infinity) 0 (6, +Infinity)], period (](6, 0) 0 (10.5, 0)[ [(10.5, +Infinity) 0 (18, +Infinity)]), 0, 12)
```

```
upp( period( [(0, 0)] ](0, 0) 0 (1, 0)[ ), 1/2, 1)
```

## Scalar values ✅

### Number syntax

Numbers are rationals.

> There is an implementation using floats, we will ignore that

They can be written in 4 notations:
    - as integers (`0`, `1`, `-3`)
    - as rationals (`3/2`, `-2/3`)
    - as decimals (`0.25`)
    - $\pm\infty$ (`+inf`, `-inf`, `+infinity`, `-infinity`)

The infinity literal is also written with a capital first letter, as `+Inf` and `+Infinity`, which the original console takes and which is therefore part of the `1.0` baseline.
All upper case is not: `+INF` and `+INFINITY` are refused, there as here, and so is a mixed `+iNf`.
`Inf` and `Infinity` are keywords, so they cannot be variable names, while `INF` and `INFINITY` can.

## Function-returning operations

These operations return a _function_.

| Expression | Description | Implemented |
|----|----|----|
| f1 ∧ f2 | Minimum of $f_1$ and $f_2$. | ✅ |
| f1 ∨ f2 | Maximum of $f_1$ and $f_2$. | ✅ |
| f1 + f2 | Sum of $f_1$ and $f_2$. | ✅ |
| f1 - f2 | Subtraction of $f_2$ from $f_1$. | ✅ |
| f1 * f2 | (min,+) convolution of $f_1$ and $f_2$. | ✅ |
| f1 *_ f2 | (min,+) convolution of $f_1$ and $f_2$. | ✅ |
| f1 *^ f2 | (max,+) convolution of $f_1$ and $f_2$. | ✅ |
| f1 / f2 | (min,+) deconvolution of  $f_1$ and $f_2$. | ✅ |
| f1 /_ f2 | (min,+) deconvolution of  $f_1$ and $f_2$. | ✅ |
| f1 /^ f2 | (max,+) deconvolution of  $f_1$ and $f_2$. | ✅ |
| star(f) | Subadditive closure of $f$. | ✅ |
| subaddclosure(f) | Subadditive closure of $f$. Requires syntax version 1.2 or later. | ✅ |
| superaddclosure(f) | Superadditive closure of $f$. Requires syntax version 1.2 or later. | ✅ |
| hShift(f, n) | Compute the function identical to $f$ but horizontally shifted by $n$. | ✅ |
| hshift(f, n) | Compute the function identical to $f$ but horizontally shifted by $n$. | ✅ |
| vShift(f, n) | Compute the function which is identical to $f$ but vertically shifted by $n$. | ✅ |
| vshift(f, n) | Compute the function which is identical to $f$ but vertically shifted by $n$. | ✅ |
| inv(f) | Compute the _lower_ pseudo-inverse of $f$. | ✅ |
| low_inv(f) | Compute the _lower_ pseudo-inverse of $f$. | ✅ |
| up_inv(f) | Compute the _upper_ pseudo-inverse of $f$. | ✅ |
| upclosure(f) | Compute the _upper_ non-decreasing closure of $f$. From version 1.4 on, also `upnondec(f)`/`upnondecclosure(f)`. | ✅ |
| nnupclosure(f) | Compute the non-negative _upper_ non-decreasing closure of $f$. From version 1.4 on, also `nnupnondec(f)`/`nnupnondecclosure(f)`. | ✅ |
| lowclosure(f) | Compute the _lower_ non-decreasing closure of $f$. Requires syntax version 1.2 or later. From version 1.4 on, also `lownondec(f)`/`lownondecclosure(f)`. | ✅ |
| nnlowclosure(f) | Compute the non-negative _lower_ non-decreasing closure of $f$. Requires syntax version 1.2 or later. From version 1.4 on, also `nnlownondec(f)`/`nnlownondecclosure(f)`. | ✅ |
| upnoninc(f) | Compute the _upper_ non-increasing closure of $f$, the least wide-sense non-increasing curve $g \ge f$. Also `upnonincclosure(f)`. Requires syntax version 1.4 or later. | ✅ |
| lownoninc(f) | Compute the _lower_ non-increasing closure of $f$, the greatest wide-sense non-increasing curve $g \le f$. Also `lownonincclosure(f)`. Requires syntax version 1.4 or later. | ✅ |
| floor(f) | Compute the function $g$ such that $g(x) = \lfloor f(x) \rfloor$. Requires syntax version 1.3 or later. | ✅ |
| ceil(f) | Compute the function $g$ such that $g(x) = \lceil f(x) \rceil$. Requires syntax version 1.3 or later. | ✅ |
| f comp g | Compute the composition of $f$ and $g$, i.e. $f(g(x))$ | ✅ |
| left-ext(f) | Left-continuous projection, i.e., the function $g$ such that for all $x$, $g(x) = f(x^-)$. | ✅ |
| right-ext(f) | Right-continuous projection, i.e., the function $g$ such that for all $x$, $g(x) = f(x^+)$. | ✅ |
| scalar * f | Function multiplication by a scalar value. | ✅ |
| f * scalar | Function multiplication by a scalar value. | ✅ |
| f / scalar | Function division by a scalar value. | ✅ |
| scalar / f | (min,+) deconvolution of the constant the scalar stands for and $f$. | ✅ |
| scalar1 comp scalar2 | Composition of the constants the two scalars stand for, i.e. the constant $scalar_1$. | ✅ |

> `hShift` and `hshift` are both fine, like `vShift` and `vshift`.
> Fun thing: this is not documented, but used heavily in the PhD Thesis of Guidolin--Pina.

### Function operator precedence

Operators are parsed by the type of the expression they return.
Mixed scalar/function operators therefore parse as function expressions when their result is a function.
For example, `x + f`, `f(x) * g`, and `f comp x` are function expressions, while `f(x)` and `f(x) + x` are scalar expressions.

The supported precedence order is:

1. Function sampling and unary operators.
2. Product/composition operators: `*`, `/`, `*_`, `*^`, `/_`, `/^`, and `comp`, evaluated left-to-right.
3. Sum/min/max operators: `+`, `-`, `/\`, and `\/`, evaluated left-to-right.

Thus `f comp g * x` is parsed as `(f comp g) * x`, and `f * x comp g` is parsed as `(f * x) comp g`.

#### Scalar operands of the mixed operators

The scalar side of `+`, `-`, `/\` and `\/` is a whole product of scalars, so `f + 1/2` shifts by one half and `f + x * y` shifts by the product.
It stops short of the sum operators, so `f - x + y` is `(f - x) + y`, not `f - (x + y)`.

The scalar side of `*`, `/` and `comp` is one value at a time, and a chain of them folds left to right, exactly as it does between scalars.
So `f / 1/2` is `(f / 1) / 2`, the same grouping that `a / 1/2` has when `a` is a scalar.

A scalar written in front of a curve takes as much of the scalar side as its own tier allows, so `1 + 2 + f` shifts by three and `2 * 3 * f` scales by six.
A scalar over a curve, `scalar / f`, is the deconvolution of the constant that scalar stands for, not a division of the curve.
A scalar on each side of `comp` composes the two constants they stand for, so `5 comp 3` is the constant 5, and the grouping it takes is the one the precedence above gives it.

Some mixed scalar/function forms are Nancy extensions beyond the subset that RTaW computes successfully.
For example, `f(x) comp g` is accepted as a mixed scalar/function composition and returns a function.
For syntax that RTaW computes successfully, the implementation is expected to match RTaW behavior.

##### Division edge cases and divergence from RTaW

RTaW groups divisions differently based on the type of the dividend:
- a divisor that *starts with a number* is read as one whole value, e.g. it reads `f / 1/2` as `f / (1/2)`
- a divisor that instead starts with a variable, sampled value, etc. is folded left, e.g. it reads `f / x/y` as `(f / x) / y`.

`nancy-playground` instead will always fold left.
This is internally coherent but may lead to unexpected different results w.r.t. RTaW.
For this reason, a `WARNING` recommending explicit parentheses will be printed whenever an expression like `f / 1 / 2` is used.

## Scalar-returning operations

These operations work on functions, but return scalars.

| Expression | Description | Implemented |
|----|----|----|
| f(x) | Value of f at x | ✅ |
| f(x+) | Value of f at the right of x. A nancy-playground short form of `f(x~+)`. | ✅ |
| f(x-) | Value of f at the left of x. A nancy-playground short form of `f(x~-)`. | ✅ |
| f(x~+) | Value of f at the right of x | ✅ |
| f(x~-) | Value of f at the left of x | ✅ |
| hDev(f, g) | Horizontal deviation between $f$ and $g$. | ✅ |
| hdev(f, g) | Horizontal deviation between $f$ and $g$. | ✅ |
| vDev(f, g) | Vertical deviation between $f$ and $g$. | ✅ |
| vdev(f, g) | Vertical deviation between $f$ and $g$. | ✅ |
| zDev(f, g) | Z-deviation between $f$ and $g$, for delay bounds with negative service curves. Also `zdev(f, g)`. Requires syntax version 1.2. | ✅ |
| maxBacklogPeriod(f, g) | Max backlog period length between $f$ and $g$. | ❌ |

> The [syntax quick reference](https://www.realtimeatwork.com/minplus-quickref-syntax/), 
> mentions the syntax `f(x+)` and `f(x-)` that do not work in the [online playground](https://www.realtimeatwork.com/minplus-playground).
> It is instead `f(x~+)` and `f(x~-)`.
> `nancy-playground`, for good measure, supports both.

> `hDev` and `hdev` are both fine, like `vDev` and `vdev`.
> Fun thing: this is not documented, but used heavily in the PhD Thesis of Guidolin--Pina.

## Operations _between_ scalars

These operations work between scalars, and return scalars.

| Expression | Description | Implemented |
|----|----|----|
| v1 /\ v2 | Minimum of v1 and v2. | ✅ |
| v1 \/ v2 | Maximum of v1 and v2. | ✅ |
| v1 + v2 | Sum of v1 and v2. | ✅ |
| v1 - v2 | Substraction of v1 and v2. | ✅ |
| v1 * v2 | Multiplication of v1 and v2. | ✅ |
| v1 / v2 | Division of v1 and v2. | ✅ |
| v1 div v2 | Division of v1 by v2. Requires syntax version 1.1 or later. A legacy RTaW operator, which RTaW's own 1.5.0 removed: kept so older scripts run, but not part of the 1.0 baseline. | ✅ |
| v1 mod v2 | Remainder of v1 divided by v2, which takes the sign of v1. Requires syntax version 1.3 or later. | ✅ |
| floor(v) | Largest integer not above $v$, i.e. $\lfloor v \rfloor$. Requires syntax version 1.3 or later. | ✅ |
| ceil(v) | Smallest integer not below $v$, i.e. $\lceil v \rceil$. Requires syntax version 1.3 or later. | ✅ |
| abs(v) | Absolute value of $v$. Requires syntax version 1.3 or later. | ✅ |
| pow(v, n) | $v$ raised to $n$, which must be an integer. Requires syntax version 1.3 or later. | ✅ |
| gcd(v1, v2) | Greatest common divisor of $v_1$ and $v_2$. Requires syntax version 1.3 or later. | ✅ |
| lcm(v1, v2) | Least common multiple of $v_1$ and $v_2$. Requires syntax version 1.3 or later. | ✅ |

> `floor` and `ceil` return the kind of their argument: `floor(f)` is a function, `floor(3/2)` is a scalar.
> Which one it is is decided by the argument, so `f * floor(2)` scales `f` by 2, while `f * floor(g)` is a
> convolution.


### Scalar operator precedence

The supported precedence order is:

1. Values, calls and unary signs, i.e. `3`, `x`, `f(2)`, `abs(x)` and `-x`.
2. Product operators: `*`, `/`, `div` and `mod`, evaluated left-to-right.
3. Sum/min/max operators: `+`, `-`, `/\` and `\/`, evaluated left-to-right.

Thus `2 + 3 * 4` is `2 + (3 * 4)`, and `8 / 4 / 2` is `(8 / 4) / 2`.
The min and max operators sit with the sums, so `4 /\ 2 + 3` is `(4 /\ 2) + 3`.
A sign binds tighter than any operator, so `-x + 1` is `(-x) + 1`.


## Output ✅

Any operation that does not assign to a variable, prints its value to the console.

An assignment operation prints the name of the assigned variable to the console.

By typing the name of a variable, one can have its content printed to the console.
The value of a _function_ variable is its definition as `uaf` or `upp`, regardless of the constructor used.

`printExpression(f)` prints the _expression_ of `f`, instead. 
Requires syntax version 1.1 or later.

## Plots 🟨

> Limited support. Can be parsed completely, but not all options actually affect the output.

`plot(f1, ..., args)`

Plot a graph displaying the functions `f1, f2, ...`
`args` contains parameters for the drawing.
Valid `args` are the following.

| Arg | Description | Implemented |
|----|----|----|
| `main` | The graph title. | ✅ |
| `title` | Custom option, alias for `main`. | ✅ |
| `xlim` | Range for x-axis. | ✅ |
| `ylim` | Range for y-axis. | ✅ |
| `xlab` | Label for x axis. | ✅ |
| `ylab` | Label for y axis. | ✅ |
| `out` | Name of png file to save plot to. The `.png` extension is enforced, so it can be omitted. | ✅ |
| `grid ="no"` | Remove grid from plot. | ❌ |
| `bg ="no"` | Use white background instead of default grey. | ❌ |
| `gui ="no"` | Custom option, skips showing the plot in a GUI window. Default: `"yes"`. | ✅ |
| `styles ="no"` | Custom option, draws every curve solid instead of cycling a line style alongside the colour. Default: `"yes"`. A cycle can be named instead. | ✅ |

Notes:
- functions must be variables, they cannot be expressions (e.g., sum of two functions);
- args can be numbers, intervals, string, or string with sum
of numbers, variables and strings for labels
- the `styles` option takes `"yes"`, `"no"`, or a comma-separated cycle of `solid`, `dashed`, `dotted`, `dashdotted`, `denselydashed` and `denselydotted`, matched without regard to case.
  `"no"` is `PlotSettings.UseLineStyles = false`, and a named cycle is `PlotSettings.LineStyles`; both carry through `convert`, unlike `grid` and `bg`, which parse and do nothing.
  The default cycle is solid, dashed, dotted, densely dashed, which keeps curves apart in black-and-white print; naming a cycle shorter than the number of curves repeats it.
- the bounds of the `xlim` and `ylim` intervals take a scalar expression, e.g. `xlim=[v, 10]` or `xlim=[1+1, 10]`: an integer, a decimal, an infinity, a fraction of two of these, a variable (optionally signed), or a compound expression of these.
  RTaW takes a bare or signed variable there, including one carrying a fraction, but not a fraction literal (`xlim=[1/3, 10]`) or a compound expression (`xlim=[1+1, 10]`); `nancy-playground` accepts all of these, a superset of RTaW rather than a divergence from it.
- *not documented*: args and function names can appear in any order
- the `gui` option applies per plot, while the `--no-gui` option of the command line applies to the
whole run, overriding it. The image is written either way, and its path printed. `plotTikz` renders code rather than an image, so neither has any effect there.

### Examples
- `plot(f1)`
- `plot(f1, f2)`
- `plot(service2,service1,xlim=[-0.3,15],ylim=[-0.3,15])`
- `plot(f1, main="f1 for J=" +J +"Jitter", xlim=[-0.5, 5], xlab="time", ylab="packets", out = "image.png")`
- `plot(xlim=[-0.3,15], ylim=[-0.3,15], service2, service1)`

## TikZ plots ✅

> Custom addition, requires syntax version 1.1 or later.

`plotTikz(f1, ..., args)`

Plot the functions `f1, f2, ...` as [TikZ](https://tikz.dev/) code, to be compiled with LaTeX, instead of an image.
The code is printed to the console, unless the `out` option is used to write it to file.

The `args` are the same as `plot`, with these differences.

| Arg | Description | Implemented |
|----|----|----|
| `main`, `title` | The graph title. Not supported by Nancy.Plots.Tikz. | ❌ |
| `xlab`, `ylab` | Labels for the axes. Nancy.Plots.Tikz always uses _time_ and _data_. | ❌ |
| `out` | Name of the file to save the TikZ code to. The `.tikz` extension is enforced, so it can be omitted, while `.tex` is also accepted. | ✅ |
| `gui ="no"` | No effect, as no GUI is used. | ❌ |
| `styles ="no"` | As in `plot`: every curve solid, or a named cycle. | ✅ |

### Examples
- `plotTikz(f1)`
- `plotTikz(f1, f2)`
- `plotTikz(service2,service1,xlim=[-0.3,15],ylim=[-0.3,15])`
- `plotTikz(f1, main="f1 for J=" +J +"Jitter", xlab="time", ylab="packets", out = "plot.tikz")`

## Asserts

> This feature is not mentioned on the publicly available documentation.
> The behavior is therefore not well specified, I poked around.

The general form is `assert( f OP g )`, which tests relation `OP` between `f` and `g`.
If successful, outputs `true`.
Otherwise, it outputs `assertion failed` followed by an explanation.

> If the assertion syntax is not supported, or "too complex to be understood", it outputs `-1`

Both sides can be either variable names, or expressions, which can evaluate to both function or number.
When comparing two functions, the relation is true if $f(t) OP g(t)$ is true for all $t$.
When comparing a function and a number, the relation is true if $f(t) OP g$ for all $t$ (i.e., as if $g$ was a constant function of that value).

The operators supported are `=`, `!=`, `<=`, and `>=`.

There seems _not_ to be any support for complex logic like `and`, `or` and `not`, or strict inequalities `<` and `>`.

`nancy-playground` accepts the strict inequalities `<` and `>` as well, so its operators are `=`, `!=`, `<`, `<=`, `>` and `>=`.
`<` and `>` require `#!syntax version 1.1` or later; the rest are available from `1.0`.

### What `<` and `>` mean between functions

A curve's ordering is partial, so `f < g` is not simply $f(t) < g(t)$ for every $t$, unlike the other operators, whose meaning is the general rule above.
`f < g` is true when $f(t) \le g(t)$ for every $t$ and $f$ is not the same curve as $g$; the two may still meet at some $t$, just not everywhere.
$f(t) < g(t)$ strictly at every $t$ is a stronger, different condition that this syntax does not expose.
Because the ordering is partial, `!(f < g)` does not imply `f >= g`: two curves that cross bound each other in neither direction, so both can be false at once.
The same holds for `f > g` and for a function compared against a number, which this syntax reads as a constant function of that value.
Between two numbers, `<` and `>` are the ordinary comparison, with no such caveat.

> Note: some of the above restrictions may not be matched by `nancy-playground`, as detecting "too complex" expressions may be harder than just computing them.

### Property assertions

`assert( f is subadditive )` tests one property of one expression, rather than a relation between two.
`assert( f is not subadditive )` tests its negation.
Requires `#!syntax version 1.4` or later.

`is`, `not` and a property name are not reserved keywords: all three stay usable as variable names outside this position, like a `plot` option name does.

Most properties are function-only:

| Property | Meaning |
| ---- | ---- |
| `subadditive` | $f(t+s) \le f(t) + f(s)$ |
| `superadditive` | $f(t+s) \ge f(t) + f(s)$ |
| `concave` | continuous (or continuous except at the origin, with $f(0) \le f(0^+)$), made of segments of decreasing slope |
| `convex` | continuous (or continuous except at the origin, with $f(0) \ge f(0^+)$), made of segments of increasing slope |
| `nondecreasing` | $t > s \Rightarrow f(t) \ge f(s)$ |
| `increasing` | $t > s \Rightarrow f(t) > f(s)$ |
| `plain` | always finite, or always one-signed infinite, or finite up to some $T$ then always one-signed infinite |
| `ultimatelyplain` | `plain` restricted to $t \ge$ the pseudo-period start |
| `ultimatelyaffine` (`ua`) | affine from the pseudo-period start on |
| `ultimatelyconstant` (`uc`) | constant from the pseudo-period start on |
| `continuous` | no discontinuity anywhere |
| `leftcontinuous` | no left-discontinuity anywhere |
| `rightcontinuous` | no right-discontinuity anywhere |
| `continuousexceptorigin` | `continuous`, the origin excepted |
| `passingthroughorigin` | $f(0) = 0$ |
| `nonnegative` | $f(t) \ge 0$ for every $t$ |
| `ultimatelyfinite` | finite from the pseudo-period start on |
| `ultimatelyplusinfinite` / `ultimatelyminusinfinite` | one-signed-infinite from the pseudo-period start on |
| `ultimatelyinfinite` (`ui`) | either of the above two |

`finite`, `zero`, `plusinfinite` and `minusinfinite` apply to either a function or a number, under the same keyword: for a function they mean finite/zero/infinite everywhere, for a number they mean not-infinite/equal-to-zero/equal-to-infinity.

`integer` applies to a number only: true where it has no fractional part.

Using a property with the wrong kind of operand, e.g. `subadditive` on a number or `integer` on a function, is an error rather than a silent `false`.

## Syntax version

`#!syntax version X.Y`

Selects the syntax version used for the program, defaulting to the latest.
It is applied only as the first line of the program, and only once:
any other directive is ignored, and says so where it stands.

In interactive mode the same rule holds for the session, so that an exported session behaves the same when run again.
Use `!clear` to start a new session, and with it select a new version.

A keyword only acts as one from the version that introduced it: `floor := 3` is an assignment under `#!syntax version 1.2`, and the floor operator from 1.3 on.
Declaring a version therefore keeps a program working as later versions add keywords.

| Version | Keywords introduced |
| ---- | ---- |
| 1.1 | `printExpression`, `plotTikz`, `div` |
| 1.2 | `subaddclosure`, `superaddclosure`, `lowclosure`, `nnlowclosure`, `zDev`, `zdev` |
| 1.3 | `floor`, `ceil`, `abs`, `pow`, `mod`, `gcd`, `lcm` |
| 1.4 | `upnoninc`, `upnonincclosure`, `lownoninc`, `lownonincclosure`, `upnondec`, `upnondecclosure`, `lownondec`, `lownondecclosure`, `nnupnondec`, `nnupnondecclosure`, `nnlownondec`, `nnlownondecclosure` |

Scripts that name a variable `floor`, as the ones that spell the `floor` function `right-ext(stair(1, 1, 1))` do, therefore need `#!syntax version 1.2` from 1.3 on.
A program that uses one of these names without declaring a version is told which name it is and which directive keeps it.

Not every version-gated addition is a keyword: an addition can also be an operator symbol, which cannot collide with a variable name and so is gated without a name-collision hint.
`is`, `not` and a property name are gated the same way, despite reading as words: they are recognised only in the one position `assert`'s property form uses, from 1.4 on, and stay ordinary variable names everywhere else, so they are absent from the table above too.
The `<` and `>` [assertion operators](#asserts) are the only case so far, gated to `1.1` alongside that version's keywords.
