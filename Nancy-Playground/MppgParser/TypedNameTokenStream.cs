using Antlr4.Runtime;

namespace Unipi.MppgParser.Grammar;

public partial class MppgParser
{
    internal NameView? Names => TokenStream as NameView;

    // Lookahead classifies names and punctuation using this parser's declarations.
    // Consuming a name fixes its kind for this parse.
    internal void SetTypedNameStream(ITokenStream input)
        => TokenStream = new NameView(input, _variableTypes, this);

    // The tokens as the lexer wrote them: under the typed view, where there is one, a declared name has its kind instead.
    internal ITokenStream WrittenTokenStream => Names?.Input ?? TokenStream;

    /// <inheritdoc/>
    public override IToken Consume()
    {
        // Only parser consumption fixes a name’s kind because prediction can seek and consume speculatively.
        Names?.CommitCurrent();
        return base.Consume();
    }

    /// <summary>
    /// Matches <paramref name="ttype"/>, a typed kind of the token ahead included, and returns the token as written.
    /// </summary>
    /// <remarks>
    /// A typed kind is seen by lookahead alone: the token matched, and kept in the tree, is the one written.
    /// </remarks>
    public override IToken Match(int ttype)
    {
        if (IsLookaheadOnlyKind(ttype) && TokenStream.LA(1) == ttype)
        {
            var token = CurrentToken;
            ErrorHandler.ReportMatch(this);
            Consume();
            return token;
        }
        return base.Match(ttype);
    }

    // The kinds the typed view gives brackets, sum operators, floor and ceil: no lexer rule produces them, and lookahead alone sees them.
    internal static bool IsLookaheadOnlyKind(int type) =>
        type is NUMBER_BRACKET or FUNCTION_BRACKET
            or NUMBER_PLUS or FUNCTION_PLUS or NUMBER_MINUS or FUNCTION_MINUS
            or NUMBER_WEDGE or FUNCTION_WEDGE or NUMBER_VEE or FUNCTION_VEE
            or NUMBER_FLOOR or FUNCTION_FLOOR or NUMBER_CEIL or FUNCTION_CEIL;

    // The type of '(', a literal of the grammar with no token name of its own.
    private static readonly Lazy<int> LeftParenthesisKind = new(() => Array.IndexOf(_LiteralNames, "'('"));
    internal static int LeftParenthesis => LeftParenthesisKind.Value;

    internal sealed class NameView(ITokenStream input, IReadOnlyDictionary<string, VariableType> declarations, MppgParser parser) : ITokenStream
    {
        private readonly Dictionary<int, IToken> names = new();
        // the kinds lookahead sees for brackets and operators, with the declarations they were worked out under
        private readonly Dictionary<int, (int Kind, int Generation)> kinds = new();
        private int consumedThrough = -1;
        internal ITokenStream Input => input;
        internal IEnumerable<CommonToken> Copies =>
            names.Values.OfType<CommonToken>().Where(t => t.Type != IDENTIFIER);

        internal void CommitCurrent()
        {
            LT(1);
            consumedThrough = Index;
        }

        // Whether an operand starts at the token, so that a '(' there can only open a grouping bracket and a + or - is a sign: at a line start, or where the grammar's scans start one.
        private bool IsOperandStart(IToken raw)
        {
            if (raw.TokenIndex == 0)
                return true;
            var previous = input.Get(raw.TokenIndex - 1);
            return previous.Type == NEW_LINE || IsOperandStartAfter(previous);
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
        public int LA(int k)
        {
            var raw = input.LT(k);
            if (raw == null)
                return 0;
            var type = raw.Type;
            if (type == IDENTIFIER)
                return Project(raw)!.Type;
            var isBracket = type == LeftParenthesis;
            var isSum = type is PLUS or MINUS or WEDGE or VEE;
            var isTypePreserving = type is FLOOR or CEIL;
            if (!isBracket && !isSum && !isTypePreserving)
                return type;

            var index = raw.TokenIndex;
            if (kinds.TryGetValue(index, out var known)
                && (index <= consumedThrough || known.Generation == parser.DeclarationGeneration))
                return known.Kind;
            // a token behind the current one, not typed when it was ahead, keeps its own type
            if (k < 1)
                return type;

            int kind;
            if (isBracket && IsOperandStart(raw))
                kind = parser.BracketContainsFunction(index) ? FUNCTION_BRACKET : NUMBER_BRACKET;
            // a sign, where an operand starts: every place that takes a sign takes it as written, and no choice depends on its kind
            else if (isSum && IsOperandStart(raw))
                kind = type;
            // floor and ceil return the kind of their argument
            else if (isTypePreserving && input.LT(k + 1)?.Type == LeftParenthesis)
            {
                var function = parser.TypePreservingCallContainsFunction(index);
                kind = type == FLOOR
                    ? function ? FUNCTION_FLOOR : NUMBER_FLOOR
                    : function ? FUNCTION_CEIL : NUMBER_CEIL;
            }
            else if (isSum)
            {
                // The right operand determines which sum alternative can take the operator.
                var function = parser.SumOperandAfterContainsFunction(index);
                kind = type switch
                {
                    PLUS => function ? FUNCTION_PLUS : NUMBER_PLUS,
                    MINUS => function ? FUNCTION_MINUS : NUMBER_MINUS,
                    WEDGE => function ? FUNCTION_WEDGE : NUMBER_WEDGE,
                    _ => function ? FUNCTION_VEE : NUMBER_VEE,
                };
            }
            else
                kind = type;

            kinds[index] = (kind, parser.DeclarationGeneration);
            return kind;
        }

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
