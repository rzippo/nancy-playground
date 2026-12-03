using Antlr4.Runtime;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// A <see cref="CommonTokenStream"/> whose <see cref="LT"/> reads the k-th token ahead by its index in the buffer, rather than walking the k tokens before it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CommonTokenStream"/> walks k tokens to answer <c>LT(k)</c>, because tokens off its channel do not count, so the semantic predicates' scans, which read <c>LT(index)</c> for growing indexes, cost the square of the tokens they scan.
/// When every token is on the channel, the k-th token ahead is the one at index p + k − 1, and this stream reads it there.
/// The MPPG lexer puts every token on the default channel, skipping whitespace instead of hiding it, so a parse takes that path throughout.
/// </para>
/// <para>
/// The stream records, as tokens enter its buffer, whether any is off the channel; from the first such token on, it answers as <see cref="CommonTokenStream"/> does.
/// A lexer rule sending tokens to another channel would therefore cost the speed, not the result.
/// This relies on every token entering the buffer through <see cref="BufferedTokenStream.Fetch"/>, as it does in the ANTLR runtime 4.13.1.
/// </para>
/// </remarks>
internal sealed class IndexedLookaheadTokenStream(ITokenSource tokenSource) : CommonTokenStream(tokenSource)
{
    private bool _allOnChannel = true;

    /// <inheritdoc/>
    protected override int Fetch(int n)
    {
        var start = tokens.Count;
        var fetched = base.Fetch(n);
        for (var i = start; i < tokens.Count; i++)
            _allOnChannel &= tokens[i].Channel == channel;
        return fetched;
    }

    /// <inheritdoc/>
    public override IToken LT(int k)
    {
        if (k <= 1 || !_allOnChannel)
            return base.LT(k);

        LazyInit();
        var i = p + k - 1;
        Sync(i);
        // the tokens Sync has just fetched may include one off the channel
        if (!_allOnChannel)
            return base.LT(k);
        // past the end, LT answers the last token, which is EOF
        return tokens[Math.Min(i, tokens.Count - 1)];
    }
}
