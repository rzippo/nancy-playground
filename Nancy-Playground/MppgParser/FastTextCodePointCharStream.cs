using System.Text;
using Antlr4.Runtime;
using Unipi.Nancy.Playground.MppgParser.Utility;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// An optimized <see cref="CodePointCharStream"/> that avoids allocating a temporary string for each code point.
/// </summary>
/// <remarks>
/// <see cref="CodePointCharStream"/> turns each code point into a string of its own before appending it to a <see cref="StringBuilder"/>, so reading a token's text allocates once per character.
/// This, instead, uses a <see cref="BoundedStringBuilder"/>, which takes the code point and appends it directly to the string buffer without intermediate allocations.
/// A code point takes at most two UTF-16 chars, so a range of count code points needs at most 2 * count chars, and the buffer is reserved once at that size.
/// The buffer is on the stack when 2 * count is at most 256, and otherwise borrowed from the shared array pool.
/// </remarks>
internal sealed class FastTextCodePointCharStream(string input) : CodePointCharStream(input)
{
    protected override string ConvertDataToString(int start, int count)
    {
        using var sb = new BoundedStringBuilder(stackalloc char[256], 2 * count);
        for (var i = start; i < start + count; i++)
            sb.AppendCodePoint(ValueAt(i));
        return sb.ToString();
    }
}
