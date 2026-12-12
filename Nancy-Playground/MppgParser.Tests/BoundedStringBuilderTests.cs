using System.Text;
using Unipi.Nancy.Playground.MppgParser.Utility;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// <see cref="BoundedStringBuilder"/> builds the text <see cref="StringBuilder"/> would, and throws when it runs out of room.
/// </summary>
public class BoundedStringBuilderTests
{
    private delegate void BuilderAction(ref BoundedStringBuilder builder);

    /// <summary>
    /// Code points of one UTF-16 char and of two, at the ends of their ranges.
    /// </summary>
    public static List<int> CodePoints = [0x0, 0x41, 0xE9, 0xD7FF, 0xE000, 0xFFFF, 0x10000, 0x1F600, 0x10FFFF];

    /// <summary>Supplies one row per Unicode scalar value in the sample.</summary>
    public static IEnumerable<object[]> CodePointTestCases =>
        CodePoints.ToXUnitTestCases();

    /// <summary>
    /// Lengths of the caller's buffer that hold the text and that do not, so that the builder borrows an array.
    /// </summary>
    public static List<int> BufferLengths = [0, 4, 64];

    /// <summary>Supplies caller buffer sizes for both storage paths.</summary>
    public static IEnumerable<object[]> BufferLengthTestCases =>
        BufferLengths.ToXUnitTestCases();

    /// <summary>Checks the UTF-16 encoding of an appended code point.</summary>
    [Theory]
    [MemberData(nameof(CodePointTestCases))]
    public void ACodePointIsAppendedAsItsUtf16Chars(int codePoint)
    {
        var builder = new BoundedStringBuilder(stackalloc char[2], 2);
        builder.AppendCodePoint(codePoint);

        Assert.Equal(char.ConvertFromUtf32(codePoint), builder.ToString());
    }

    /// <summary>Checks that appending a supplementary rune writes its surrogate pair.</summary>
    [Fact]
    public void ARuneIsAppendedAsItsUtf16Chars()
    {
        var builder = new BoundedStringBuilder(2);
        builder.Append(new Rune(0x1F600));

        Assert.Equal("😀", builder.ToString());
    }

    /// <summary>Compares mixed writes and slices against StringBuilder.</summary>
    [Theory]
    [MemberData(nameof(BufferLengthTestCases))]
    public void EveryAppendAndInsertBuildsTheTextOfStringBuilder(int bufferLength)
    {
        var builder = new BoundedStringBuilder(stackalloc char[bufferLength], 40);
        builder.Append('a');
        builder.Append("bc");
        builder.Append((string?)null);
        builder.Append('d', 3);
        builder.Append("ef".AsSpan());
        builder.AppendCodePoint(0x1F600);
        builder.Insert(1, 'x', 2);
        builder.Insert(0, "yz");

        var expected = new StringBuilder()
            .Append('a')
            .Append("bc")
            .Append('d', 3)
            .Append("ef")
            .Append(char.ConvertFromUtf32(0x1F600))
            .Insert(1, "xx")
            .Insert(0, "yz")
            .ToString();
        Assert.Equal(expected.Length, builder.Length);
        Assert.Equal(expected, builder.AsSpan().ToString());
        Assert.Equal(expected[3..], builder.AsSpan(3).ToString());
        Assert.Equal(expected.Substring(3, 4), builder.AsSpan(3, 4).ToString());
        Assert.Equal(expected[5], builder[5]);
        Assert.Equal(expected, builder.ToString());
    }

    /// <summary>Checks the readable range after truncation.</summary>
    [Fact]
    public void AShorterLengthDiscardsTheCharsBeyond()
    {
        var builder = new BoundedStringBuilder(8);
        builder.Append("abcdef");
        builder.Length = 2;
        AssertThrowsAndKeepsLength<ArgumentOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => _ = b.AsSpan(1, 2));
        AssertThrowsAndKeepsLength<ArgumentOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => b.Length = 3);
        AssertThrowsAndKeepsLength<IndexOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => _ = b[2]);
        builder.Append('x');

        Assert.Equal("abx", builder.ToString());
    }

    /// <summary>Checks writes to a caller buffer of exactly the requested size.</summary>
    [Fact]
    public void TheCallersBufferIsUsedWhenItHoldsTheMaximumLength()
    {
        Span<char> buffer = stackalloc char[8];
        var builder = new BoundedStringBuilder(buffer, 8);
        builder.Append("abc");

        Assert.Equal(8, builder.Capacity);
        Assert.Equal("abc", buffer[..3].ToString());
        Assert.Equal("abc", builder.ToString());
    }

    /// <summary>Checks the minimum capacity of both rental paths.</summary>
    [Fact]
    public void TheCapacityIsAtLeastTheMaximumLength()
    {
        var withShortBuffer = new BoundedStringBuilder(stackalloc char[4], 100);
        var withoutBuffer = new BoundedStringBuilder(100);

        Assert.True(withShortBuffer.Capacity >= 100);
        Assert.True(withoutBuffer.Capacity >= 100);
        withShortBuffer.Dispose();
        withoutBuffer.Dispose();
    }

    /// <summary>Checks that both constructors reject a negative bound.</summary>
    [Fact]
    public void ANegativeMaximumLengthIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = new BoundedStringBuilder(stackalloc char[4], -1); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = new BoundedStringBuilder(-1); });
    }

    /// <summary>Checks that conversion to a string releases the buffer.</summary>
    [Fact]
    public void ToStringLeavesTheBuilderEmptyAndWithoutABuffer()
    {
        var builder = new BoundedStringBuilder(stackalloc char[4], 100);
        builder.Append("abc");

        Assert.Equal("abc", builder.ToString());
        Assert.Equal(0, builder.Capacity);
        Assert.Equal("", builder.ToString());
        AssertThrowsAndKeepsLength<IndexOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => b.Append('x'));
    }

    /// <summary>Checks the written count and buffer release after a successful copy.</summary>
    [Fact]
    public void TryCopyToCopiesWhenTheDestinationIsLongEnough()
    {
        var builder = new BoundedStringBuilder(8);
        builder.Append("abc");
        Span<char> destination = stackalloc char[3];

        Assert.True(builder.TryCopyTo(destination, out var charsWritten));
        Assert.Equal(3, charsWritten);
        Assert.Equal("abc", destination.ToString());
        Assert.Equal(0, builder.Capacity);
    }

    /// <summary>Checks that a failed copy reports zero and releases the buffer.</summary>
    [Fact]
    public void TryCopyToFailsWhenTheDestinationIsShort()
    {
        var builder = new BoundedStringBuilder(8);
        builder.Append("abc");

        Assert.False(builder.TryCopyTo(stackalloc char[2], out var charsWritten));
        Assert.Equal(0, charsWritten);
        Assert.Equal(0, builder.Capacity);
    }

    /// <summary>Checks that appending a character to a full buffer preserves its text.</summary>
    [Fact]
    public void ACharPastTheCapacityThrows()
    {
        var builder = Full();
        AssertThrowsAndKeepsLength<IndexOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => b.Append('x'));
    }

    /// <summary>Checks that a partial surrogate pair stays outside the written text.</summary>
    [Fact]
    public void ASurrogatePairWithRoomForOneCharThrows()
    {
        var builder = new BoundedStringBuilder(stackalloc char[3], 3);
        builder.Append("ab");
        AssertThrowsAndKeepsLength<IndexOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => b.AppendCodePoint(0x1F600));
    }

    /// <summary>Checks that a string cannot extend a full buffer.</summary>
    [Fact]
    public void AStringPastTheCapacityThrows()
    {
        var builder = Full();
        AssertThrowsAndKeepsLength<ArgumentException>(ref builder, (ref BoundedStringBuilder b) => b.Append("x"));
    }

    /// <summary>Checks that a span cannot extend a full buffer.</summary>
    [Fact]
    public void ASpanPastTheCapacityThrows()
    {
        var builder = Full();
        AssertThrowsAndKeepsLength<ArgumentException>(ref builder, (ref BoundedStringBuilder b) => b.Append("xy".AsSpan()));
    }

    /// <summary>Checks that repeated characters cannot extend a full buffer.</summary>
    [Fact]
    public void ARepeatedCharPastTheCapacityThrows()
    {
        var builder = Full();
        AssertThrowsAndKeepsLength<ArgumentException>(ref builder, (ref BoundedStringBuilder b) => b.Append('x', 2));
    }

    /// <summary>Checks that inserting a string into a full buffer preserves its text.</summary>
    [Fact]
    public void AnInsertPastTheCapacityThrows()
    {
        var builder = Full();
        AssertThrowsAndKeepsLength<ArgumentException>(ref builder, (ref BoundedStringBuilder b) => b.Insert(1, "x"));
    }

    /// <summary>Checks that rejecting a negative repetition count leaves the suffix intact.</summary>
    [Fact]
    public void ANegativeCountCannotMoveTheSuffix()
    {
        var builder = Full();
        AssertThrowsAndKeepsLength<ArgumentOutOfRangeException>(ref builder, (ref BoundedStringBuilder b) => b.Insert(2, 'x', -1));
    }

    /// <summary>A builder whose four chars of capacity are all appended.</summary>
    private static BoundedStringBuilder Full()
    {
        var builder = new BoundedStringBuilder(new char[4], 4);
        builder.Append("abcd");
        return builder;
    }

    private static void AssertThrowsAndKeepsLength<TException>(ref BoundedStringBuilder builder, BuilderAction action)
        where TException : Exception
    {
        var length = builder.Length;
        var text = builder.AsSpan().ToString();
        Exception? thrown = null;
        try
        {
            action(ref builder);
        }
        catch (Exception e)
        {
            thrown = e;
        }

        Assert.IsAssignableFrom<TException>(thrown);
        Assert.Equal(length, builder.Length);
        Assert.Equal(text, builder.AsSpan().ToString());
    }
}
