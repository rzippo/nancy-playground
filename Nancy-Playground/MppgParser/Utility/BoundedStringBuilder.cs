// Adapted from .NET's ValueStringBuilder, whose source carries this notice:
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;

namespace Unipi.Nancy.Playground.MppgParser.Utility;

/// <summary>
/// An optimized StringBuilder for a series of <see cref="char"/>s or code points whose maximum length is known beforehand.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="StringBuilder"/> has no method that appends a code point, and the usual workaround, <c>Append(char.ConvertFromUtf32(codePoint))</c>, allocates a string for each one.
/// .NET's internal <see href="https://github.com/dotnet/runtime/blob/v10.0.11/src/libraries/Common/src/System/Text/ValueStringBuilder.cs">ValueStringBuilder</see> optimizes this case,
/// but it is still designed for callers that do not know how much text will come, so every append checks for room and may grow the buffer.
/// </para>
/// <para>
/// The builder reserves the maximum length at construction and never grows its buffer.
/// Only the first <see cref="Length"/> characters belong to the text.
/// A mutation or disposal invalidates all previously obtained spans and character references.
/// </para>
/// <para>
/// Appending or inserting past <see cref="Capacity"/> throws and leaves <see cref="Length"/> unchanged:
/// appending a single char, code point or <see cref="Rune"/> throws <see cref="IndexOutOfRangeException"/>, and any other append or insert throws <see cref="ArgumentException"/>.
/// </para>
/// <para>
/// The buffer is the caller's span when that is large enough, typically allocated on the stack, and otherwise an array borrowed from <see cref="ArrayPool{T}.Shared"/>.
/// Do not copy a builder that owns a rented array.
/// Each copy would return the same array on disposal.
/// <see cref="ToString"/> and <see cref="TryCopyTo"/> return the borrowed array and leave the builder empty, without a buffer.
/// A builder abandoned before either is called, as when an exception intervenes, returns its array through <see cref="Dispose"/>, which a <c>using</c> declaration calls.
/// </para>
/// </remarks>
internal ref struct BoundedStringBuilder
{
    private char[]? _arrayToReturnToPool;
    private readonly Span<char> _chars;
    private int _pos;

    /// <summary>Uses <paramref name="buffer"/> if it holds <paramref name="maxLength"/> chars, otherwise borrows an array of at least that length.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength"/> is negative.</exception>
    public BoundedStringBuilder(Span<char> buffer, int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        if (maxLength <= buffer.Length)
            _chars = buffer;
        else
            _chars = _arrayToReturnToPool = ArrayPool<char>.Shared.Rent(maxLength);
        _pos = 0;
    }

    /// <summary>Borrows an array of at least <paramref name="maxLength"/> chars from the shared pool.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength"/> is negative.</exception>
    public BoundedStringBuilder(int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        _chars = _arrayToReturnToPool = ArrayPool<char>.Shared.Rent(maxLength);
        _pos = 0;
    }

    /// <summary>The number of chars appended.</summary>
    /// <remarks>Setting the length to a value from zero through its current value discards the characters beyond it.</remarks>
    public int Length
    {
        get => _pos;
        set
        {
            if ((uint)value > (uint)_pos)
                throw new ArgumentOutOfRangeException(nameof(value));
            _pos = value;
        }
    }

    /// <summary>The number of chars the buffer holds, at least the maximum length given at construction.</summary>
    public int Capacity => _chars.Length;

    /// <summary>The char at <paramref name="index"/>, which must be less than <see cref="Length"/>.</summary>
    public ref char this[int index]
    {
        get
        {
            return ref _chars[.._pos][index];
        }
    }

    /// <summary>Returns the chars appended as a string, and returns the borrowed array to the pool.</summary>
    /// <remarks>The builder is left empty and without a buffer: a later <see cref="ToString"/> returns the empty string, and a later append throws.</remarks>
    public override string ToString()
    {
        string s = _chars.Slice(0, _pos).ToString();
        Dispose();
        return s;
    }

    /// <summary>The chars appended.</summary>
    public ReadOnlySpan<char> AsSpan() => _chars.Slice(0, _pos);

    /// <summary>The chars appended, from <paramref name="start"/> on.</summary>
    public ReadOnlySpan<char> AsSpan(int start) => _chars.Slice(start, _pos - start);

    /// <summary>The <paramref name="length"/> chars appended from <paramref name="start"/> on.</summary>
    public ReadOnlySpan<char> AsSpan(int start, int length) => AsSpan().Slice(start, length);

    /// <summary>Copies the chars appended to <paramref name="destination"/>, if it is long enough, and returns the borrowed array to the pool.</summary>
    /// <remarks>The builder is left empty and without a buffer, whether or not the copy succeeds.</remarks>
    public bool TryCopyTo(scoped Span<char> destination, out int charsWritten)
    {
        if (_chars.Slice(0, _pos).TryCopyTo(destination))
        {
            charsWritten = _pos;
            Dispose();
            return true;
        }
        else
        {
            charsWritten = 0;
            Dispose();
            return false;
        }
    }

    /// <summary>Inserts <paramref name="count"/> copies of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, char value, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        int remaining = _pos - index;
        _chars.Slice(index, remaining).CopyTo(_chars.Slice(index + count));
        _chars.Slice(index, count).Fill(value);
        _pos += count;
    }

    /// <summary>Inserts <paramref name="s"/> at <paramref name="index"/>; a null string inserts nothing.</summary>
    public void Insert(int index, string? s)
    {
        if (s == null)
        {
            return;
        }

        int count = s.Length;
        int remaining = _pos - index;
        _chars.Slice(index, remaining).CopyTo(_chars.Slice(index + count));
        s.CopyTo(_chars.Slice(index));
        _pos += count;
    }

    /// <summary>Appends <paramref name="c"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(char c)
    {
        int pos = _pos;
        _chars[pos] = c;
        _pos = pos + 1;
    }

    /// <summary>Appends <paramref name="s"/>; a null string appends nothing.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(string? s)
    {
        if (s == null)
        {
            return;
        }

        int pos = _pos;
        if (s.Length == 1 && (uint)pos < (uint)_chars.Length)
        {
            _chars[pos] = s[0];
            _pos = pos + 1;
        }
        else
        {
            s.CopyTo(_chars.Slice(pos));
            _pos += s.Length;
        }
    }

    /// <summary>Appends <paramref name="count"/> copies of <paramref name="c"/>.</summary>
    public void Append(char c, int count)
    {
        Span<char> dst = _chars.Slice(_pos, count);
        for (int i = 0; i < dst.Length; i++)
        {
            dst[i] = c;
        }
        _pos += count;
    }

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(scoped ReadOnlySpan<char> value)
    {
        value.CopyTo(_chars.Slice(_pos));
        _pos += value.Length;
    }

    /// <summary>Appends <paramref name="rune"/>, as one char or as a surrogate pair.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(Rune rune) => AppendCodePoint(rune.Value);

    /// <summary>Appends the character with the given Unicode code point, as one char or as a surrogate pair.</summary>
    /// <remarks>The code point is not validated: the caller passes a Unicode scalar value, or appends a <see cref="Rune"/>, whose constructor checks it.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendCodePoint(int codePoint)
    {
        int pos = _pos;
        Span<char> chars = _chars;
        uint value = (uint)codePoint;
        if (value <= 0xFFFF)
        {
            chars[pos] = (char)value;
            _pos = pos + 1;
        }
        else
        {
            // As in .NET's ValueStringBuilder.Append(Rune):
            // https://github.com/dotnet/runtime/blob/v10.0.11/src/libraries/System.Private.Uri/src/System/ValueStringBuilderExtensions.cs
            chars[pos] = (char)((value + ((0xD800u - 0x40u) << 10)) >> 10);
            chars[pos + 1] = (char)((value & 0x3FFu) + 0xDC00u);
            _pos = pos + 2;
        }
    }

    /// <summary>Returns the borrowed array to the pool, and leaves the builder empty and without a buffer.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        char[]? toReturn = _arrayToReturnToPool;
        this = default; // for safety, to avoid using pooled array if this instance is erroneously appended to again
        if (toReturn != null)
        {
            ArrayPool<char>.Shared.Return(toReturn);
        }
    }
}
