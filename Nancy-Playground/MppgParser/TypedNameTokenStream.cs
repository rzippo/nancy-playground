using Antlr4.Runtime;

namespace Unipi.MppgParser.Grammar;

public partial class MppgParser
{
    internal NameView? Names => TokenStream as NameView;

    // The view reads this parser's declarations and fixes each name as this parser consumes it,
    // so it serves one parse by this parser.
    internal void SetTypedNameStream(ITokenStream input)
        => TokenStream = new NameView(input, _variableTypes);

    /// <inheritdoc/>
    public override IToken Consume()
    {
        // Only parser consumption fixes a name’s kind because prediction can seek and consume speculatively.
        Names?.CommitCurrent();
        return base.Consume();
    }

    internal sealed class NameView(ITokenStream input, IReadOnlyDictionary<string, VariableType> declarations) : ITokenStream
    {
        private readonly Dictionary<int, IToken> names = new();
        private int consumedThrough = -1;
        internal ITokenStream Input => input;
        internal IEnumerable<CommonToken> Copies =>
            names.Values.OfType<CommonToken>().Where(t => t.Type != IDENTIFIER);

        internal void CommitCurrent()
        {
            LT(1);
            consumedThrough = Index;
        }

        private IToken? Project(IToken? raw)
        {
            if (raw == null || raw.Type != IDENTIFIER)
                return raw;

            var index = raw.TokenIndex;
            names.TryGetValue(index, out var saved);
            if (saved != null && index <= consumedThrough)
                return saved;

            var text = saved?.Text ?? raw.Text;
            int kind;
            if (declarations.TryGetValue(text, out var declaration))
                kind = declaration == VariableType.Number ? NUMBER_VARIABLE : FUNCTION_VARIABLE;
            else
                kind = IDENTIFIER;
            if (saved != null && saved.Type == kind)
                return saved;

            return names[index] = kind == IDENTIFIER ? raw : new CommonToken(raw) { Type = kind, Text = text };
        }

        /// <inheritdoc/>
        public IToken? LT(int k) => Project(input.LT(k));
        /// <inheritdoc/>
        public int LA(int k) => LT(k)?.Type ?? 0;
        /// <inheritdoc/>
        public IToken Get(int i) => Project(input.Get(i))!;
        /// <inheritdoc/>
        public void Consume() => input.Consume();
        /// <inheritdoc/>
        public void Seek(int index) => input.Seek(index);
        /// <inheritdoc/>
        public int Mark() => input.Mark();
        /// <inheritdoc/>
        public void Release(int marker) => input.Release(marker);
        /// <inheritdoc/>
        public int Index => input.Index;
        /// <inheritdoc/>
        public int Size => input.Size;
        /// <inheritdoc/>
        public string SourceName => input.SourceName;
        /// <inheritdoc/>
        public ITokenSource TokenSource => input.TokenSource;
        /// <inheritdoc/>
        public string GetText() => input.GetText();
        /// <inheritdoc/>
        public string GetText(Antlr4.Runtime.Misc.Interval interval) => input.GetText(interval);
        /// <inheritdoc/>
        public string GetText(RuleContext context) => input.GetText(context);
        /// <inheritdoc/>
        public string GetText(IToken start, IToken stop) => input.GetText(start, stop);
    }
}
