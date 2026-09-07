using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// The constraints a constructor puts on its arguments, refused in the terms the syntax uses.
/// </summary>
/// <remarks>
/// Each of these is enforced either way: what this changes is who explains it.
/// Left to the library the message names the library's own parameters — <c>stair(1, 0, 3)</c> reads <c>b must be > 0</c>, and <c>b</c> is not a name this syntax has — or the shape of the curve that could not be built, as a negative rate does in <c>The curve constructed is not actually convex with f(0) = 0</c>.
///
/// Only arguments are checked here, never structures.
/// Whether a sequence of segments is a valid one stays the library's to answer: restating that would duplicate its rules, and the two would drift apart the moment either changed.
/// The argument constraints are stable by comparison, being what <c>docs/syntax.md</c> states of each constructor, and the names used are the ones that document names.
/// </remarks>
internal static class ConstructorArgument
{
    /// <summary>
    /// Refuses an infinite argument, naming the call and the argument.
    /// </summary>
    public static void Finite(string call, string argument, Rational value)
    {
        if (value.IsInfinite)
            throw new InvalidOperationException($"'{call}' takes a finite {argument}");
    }

    /// <summary>
    /// Refuses an argument below zero, naming the call, the argument and what was written.
    /// </summary>
    public static void NonNegative(string call, string argument, Rational value)
    {
        if (value < 0)
            throw new InvalidOperationException(
                $"'{call}' takes a non-negative {argument}, but it is {value}");
    }

    /// <summary>
    /// Refuses an argument at or below zero, naming the call, the argument and what was written.
    /// </summary>
    public static void Positive(string call, string argument, Rational value)
    {
        if (value <= 0)
            throw new InvalidOperationException(
                $"'{call}' takes a positive {argument}, but it is {value}");
    }
}
