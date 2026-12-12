namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// The retained program text, indexed by ANTLR code-point offsets.
/// </summary>
internal sealed class ProgramSource
{
    private readonly string text;
    /// <summary>The full text shared by the statement spans.</summary>
    public string Text => text;
    private readonly int[] supplementaryCharacters;

    /// <summary>Indexes program text whose line endings have been normalized to LF.</summary>
    public ProgramSource(string text)
    {
        this.text = text;
        var positions = new List<int>();
        for (int index = 0, point = 0; index < text.Length; index++, point++)
            if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                positions.Add(point);
                index++;
            }
        supplementaryCharacters = positions.ToArray();
    }

    /// <summary>Returns text from the inclusive start to the exclusive end, both valid code-point offsets.</summary>
    public string Slice(int start, int end)
    {
        var first = Utf16Offset(start);
        return text.Substring(first, Utf16Offset(end) - first);
    }

    private int Utf16Offset(int point)
    {
        var index = Array.BinarySearch(supplementaryCharacters, point);
        return point + (index >= 0 ? index : ~index);
    }
}
