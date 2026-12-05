using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Playground.MppgParser.Visitors;

/// <summary>
/// Builds a curve whose value is the given number at every time, including zero.
/// </summary>
/// <remarks>
/// It builds a <see cref="Curve"/> rather than a subclass of it: Nancy's JSON converters write a subclass they do not know without its type, and cannot read it back.
/// </remarks>
internal static class PureConstantCurve
{
    /// <summary>
    /// The curve whose value is <paramref name="value"/> for any t.
    /// </summary>
    public static Curve Of(Rational value)
        => new(
            baseSequence: BuildSequence(value),
            pseudoPeriodStart: 0,
            pseudoPeriodLength: DefaultPeriodLength,
            pseudoPeriodHeight: 0
        );

    /// <summary>
    /// Builds the sequence of the curve
    /// </summary>
    internal static Sequence BuildSequence(Rational value)
    {
        if (value.IsFinite)
        {
            return new Sequence(
                new Element[]
                {
                    new Point(0, value),
                    Segment.Constant(0,
                        DefaultPeriodLength, value),
                });
        }
        else if (value.IsPlusInfinite)
        {
            return new Sequence(
                new Element[]
                {
                    Point.PlusInfinite(0),
                    Segment.PlusInfinite(
                        0,
                        DefaultPeriodLength)
                });
        }
        else
        {
            return new Sequence(
                new Element[]
                {
                    Point.MinusInfinite(0),
                    Segment.MinusInfinite(
                        0,
                        DefaultPeriodLength)
                });
        }
    }

    internal static readonly Rational DefaultPeriodLength = 1;
}
