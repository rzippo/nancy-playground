grammar Mppg;

tokens { NUMBER_VARIABLE, FUNCTION_VARIABLE, NUMBER_BRACKET, FUNCTION_BRACKET, NUMBER_PLUS, FUNCTION_PLUS, NUMBER_MINUS, FUNCTION_MINUS, NUMBER_WEDGE, FUNCTION_WEDGE, NUMBER_VEE, FUNCTION_VEE, NUMBER_FLOOR, FUNCTION_FLOOR, NUMBER_CEIL, FUNCTION_CEIL }

@lexer::members {
    // Syntax versioning.
    // Keywords are matched here, before any parser rule is reached. 
    // Keywords are gated since older scripts may use them as variable names.
    private int _syntaxVersionMajor = Unipi.Nancy.Playground.MppgParser.SyntaxVersion.Latest.Major;
    private int _syntaxVersionMinor = Unipi.Nancy.Playground.MppgParser.SyntaxVersion.Latest.Minor;
    // True after SetSyntaxVersion or the first '#!syntax' token, even if that token is late or malformed.
    private bool _versionDirectiveSettled = false;

    // The index of the last character of the last line break consumed, or -1 before the first.
    // IsAtStartOfLine reads back only to it, rather than over the whole input, which would be quadratic.
    private int _lastLineBreakCharIndex = -1;

    public (int Major, int Minor) SyntaxVersion => (_syntaxVersionMajor, _syntaxVersionMinor);

    /// Programmatically sets the syntax version, locking out any '#!syntax version' directive the
    /// input has: interactive mode uses this for the version already decided for the session, and a
    /// forced CLI version uses it to override whatever the script itself declares.
    public void SetSyntaxVersion(int major, int minor)
    {
        _syntaxVersionMajor = major;
        _syntaxVersionMinor = minor;
        _versionDirectiveSettled = true;
    }

    /// Sets the syntax version to assume where the input declares none, leaving a
    /// '#!syntax version' directive of its own free to still apply and override it.
    public void SetDefaultSyntaxVersion(int major, int minor)
    {
        _syntaxVersionMajor = major;
        _syntaxVersionMinor = minor;
    }

    /// Applies a '#!syntax version X.Y' directive as it is lexed.
    /// Must be done early so that the keywords of the rest of the input are those of the declared version.
    /// Only the first directive of the program applies, and only if nothing but blanks precedes it, matching the preamble rule.
    private void TryApplyVersionDirective(string text)
    {
        if (_versionDirectiveSettled)
            return;
        _versionDirectiveSettled = true;
        if (!IsPrecededOnlyByBlanks())
            return;

        if (Unipi.Nancy.Playground.MppgParser.SyntaxVersion.TryParseShebang(text, out var version))
        {
            _syntaxVersionMajor = version.Major;
            _syntaxVersionMinor = version.Minor;
        }
    }

    /// True if nothing but spaces and tabs comes before the token being matched, i.e. it opens the
    /// input. A version directive is applied only there, which is where the preamble rule accepts it.
    private bool IsPrecededOnlyByBlanks()
    {
        if (TokenStartCharIndex == 0)
            return true;

        var before = ((ICharStream)InputStream)
            .GetText(Antlr4.Runtime.Misc.Interval.Of(0, TokenStartCharIndex - 1));

        foreach (var c in before)
        {
            if (c != ' ' && c != '\t')
                return false;
        }
        return true;
    }

    /// True if nothing but spaces and tabs comes between the token being matched and the line break before it, i.e. it opens its line.
    /// A '>' opens a comment there, and is the assertion operator anywhere else.
    private bool IsAtStartOfLine()
    {
        var lineStart = _lastLineBreakCharIndex + 1;
        if (lineStart >= TokenStartCharIndex)
            return true;

        var before = ((ICharStream)InputStream)
            .GetText(Antlr4.Runtime.Misc.Interval.Of(lineStart, TokenStartCharIndex - 1));

        foreach (var c in before)
        {
            if (c != ' ' && c != '\t')
                return false;
        }
        return true;
    }

    private bool IsVersionOrLater(int major, int minor)
    {
        return _syntaxVersionMajor > major
            || (_syntaxVersionMajor == major && _syntaxVersionMinor >= minor);
    }

    private bool IsVersion1_1OrLater() => IsVersionOrLater(1, 1);

    private bool IsVersion1_2OrLater() => IsVersionOrLater(1, 2);

    private bool IsVersion1_3OrLater() => IsVersionOrLater(1, 3);

    private bool IsVersion1_4OrLater() => IsVersionOrLater(1, 4);
}

@parser::members {
    public enum VariableType
    {
        Number,
        Function
    }

    private readonly Dictionary<string, VariableType> _variableTypes = new();
    // The keyword sets below are matched against the text of a token, so every lookup is paired with a
    // check that the token is not an IDENTIFIER: a gated keyword lexes as one where the declared
    // version has no such keyword, e.g. 'lowclosure' under 1.1, and is a variable there.
    private static readonly HashSet<string> FunctionExpressionStarters = new()
    {
        "ratency",
        "bucket",
        "affine",
        // the second spelling the original console takes, which the lookahead must know as well as the rule
        "Affine",
        "step",
        "stair",
        "delay",
        "zero",
        "epsilon",
        "uaf",
        "upp",
        "star",
        "subaddclosure",
        "superaddclosure",
        "hShift",
        "hshift",
        "vShift",
        "vshift",
        "inv",
        "low_inv",
        "up_inv",
        "upclosure",
        "nnupclosure",
        "lowclosure",
        "nnlowclosure",
        "upnoninc",
        "upnonincclosure",
        "lownoninc",
        "lownonincclosure",
        "upnondec",
        "upnondecclosure",
        "lownondec",
        "lownondecclosure",
        "nnupnondec",
        "nnupnondecclosure",
        "nnlownondec",
        "nnlownondecclosure",
        "left-ext",
        "right-ext"
    };
    private static readonly HashSet<string> NumberReturningFunctionStarters = new()
    {
        "hDev",
        "hdev",
        "vDev",
        "vdev",
        "zDev",
        "zdev"
    };
    // Operators that return whatever kind their argument is, so their call site is classified by
    // scanning the argument rather than by the keyword alone.
    private static readonly HashSet<string> TypePreservingFunctionStarters = new()
    {
        "floor",
        "ceil"
    };
    // Operators that take scalars and return a scalar, so their call site is one wherever it appears.
    private static readonly HashSet<string> ScalarFunctionStarters = new()
    {
        "abs",
        "pow",
        "gcd",
        "lcm"
    };
    public IReadOnlyDictionary<string, VariableType> VariableTypes => _variableTypes;

    private System.Collections.Immutable.ImmutableDictionary<string, VariableType> _diagnosticTypes;
    internal IReadOnlyDictionary<string, VariableType> DiagnosticTypes =>
        _diagnosticTypes ??= System.Collections.Immutable.ImmutableDictionary.CreateRange(_variableTypes);

    public void SetVariableType(string name, VariableType type)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;

        _variableTypes[name] = type;
        if (_diagnosticTypes != null)
            _diagnosticTypes = _diagnosticTypes.SetItem(name, type);
        // Matching parentheses and runs of signs are independent of declarations.
        _functionBrackets = new();
        _functionFreeBrackets = new();
        _functionFreeToLineEnd = new();
        _segments = new();
        DeclarationGeneration++;
    }

    // Changes whenever a declaration does, so that the typed view works out again a kind it gave under older declarations.
    internal int DeclarationGeneration { get; private set; }

    // Scan results are keyed by absolute token index.
    // Where each bracket closes, or Unclosed where it does not close on its line: this depends on the tokens alone.
    private readonly Dictionary<int, int> _closingParenthesis = new();
    private const int Unclosed = -1;
    // Brackets whose content, scanned as a segment, names a function.
    private HashSet<int> _functionBrackets = new();
    // Brackets whose content names no function.
    private HashSet<int> _functionFreeBrackets = new();
    // Brackets a scan left open at the end of their line without meeting a function: no function follows them on the line.
    private HashSet<int> _functionFreeToLineEnd = new();
    // Answers of the expression-segment scan, by the index it starts at.
    private Dictionary<int, bool> _segments = new();
    // Where the run of signs at each index ends: this depends on the tokens alone.
    private readonly Dictionary<int, int> _signRunEnd = new();

    private int AbsoluteIndex(int lookaheadIndex) => TokenStream.Index + lookaheadIndex - 1;
    private int LookaheadIndex(int absoluteIndex) => absoluteIndex - TokenStream.Index + 1;

    /// <summary>Resets the parser and clears cached scan results while retaining variable declarations.</summary>
    public override void Reset()
    {
        base.Reset();
        _closingParenthesis.Clear();
        _functionBrackets.Clear();
        _functionFreeBrackets.Clear();
        _functionFreeToLineEnd.Clear();
        _segments.Clear();
        _signRunEnd.Clear();
    }

    // The scans the typed view asks for, each at the absolute index of the token it types.
    // Whether the bracket opens a segment that names a function, as #functionBrackets decides it.
    internal bool BracketContainsFunction(int absoluteIndex) =>
        ExpressionSegmentContainsFunction(LookaheadIndex(absoluteIndex) + 1);

    // Whether the argument of the floor or ceil call names a function, so that the call returns one.
    internal bool TypePreservingCallContainsFunction(int absoluteIndex) =>
        ExpressionSegmentContainsFunction(LookaheadIndex(absoluteIndex) + 2);

    // Whether the sum operand after the operator names a function, as #functionSumSubMinMaxSuffix decides it.
    internal bool SumOperandAfterContainsFunction(int absoluteIndex) =>
        SumOperandContainsFunction(LookaheadIndex(absoluteIndex) + 1);

    public void SetVariableTypes(IEnumerable<KeyValuePair<string, VariableType>> variableTypes)
    {
        foreach (var pair in variableTypes)
            SetVariableType(pair.Key, pair.Value);
    }

    internal static bool IsName(int type) =>
        type == IDENTIFIER || type == NUMBER_VARIABLE || type == FUNCTION_VARIABLE;

    private bool IsFunctionVariable(string name) =>
        _variableTypes.TryGetValue(name, out var type) && type == VariableType.Function;

    private bool IsNumberVariable(string name) =>
        _variableTypes.TryGetValue(name, out var type) && type == VariableType.Number;

    private bool IsKnownVariable(string name) =>
        _variableTypes.ContainsKey(name);

    // The option names live in PlotOptions, one list serving the alternatives below and the message
    // written for an option given a value of a kind it does not take.
    private bool IsPlotStringOption(string name) =>
        Unipi.Nancy.Playground.MppgParser.PlotOptions.IsStringOption(name);

    private bool IsPlotIntervalOption(string name) =>
        Unipi.Nancy.Playground.MppgParser.PlotOptions.IsIntervalOption(name);

    private bool IsPlotYesNoOption(string name) =>
        Unipi.Nancy.Playground.MppgParser.PlotOptions.IsYesNoOption(name);

    // A word keyword is gated in the lexer (see @lexer::members), since it must be told apart from a
    // variable name before the parser ever sees it.
    // An operator symbol can never be a variable name, so it is gated here instead, on the alternative
    // that matches it.
    // The version is read live off the lexer, since the preamble already set it by the time this
    // alternative is reached.
    private Unipi.Nancy.Playground.MppgParser.SyntaxVersion CurrentSyntaxVersion
    {
        get
        {
            var (major, minor) = ((Unipi.MppgParser.Grammar.MppgLexer)TokenStream.TokenSource).SyntaxVersion;
            return Unipi.Nancy.Playground.MppgParser.SyntaxVersion.FromParts(major, minor);
        }
    }

    private bool IsVersion1_1OrLater() =>
        CurrentSyntaxVersion >= Unipi.Nancy.Playground.MppgParser.SyntaxVersion.V1_1;

    private bool IsVersion1_4OrLater() =>
        CurrentSyntaxVersion >= Unipi.Nancy.Playground.MppgParser.SyntaxVersion.V1_4;

    private bool IsIsKeyword(string name) => name == "is";

    private bool IsNotKeyword(string name) => name == "not";

    private bool IsFunctionVariableReferenceAt(int lookaheadIndex)
    {
        var token = TokenStream.LT(lookaheadIndex);
        return IsName(token.Type)
            && IsFunctionVariable(token.Text)
            && TokenStream.LT(lookaheadIndex + 1).Text != "(";
    }

    private bool IsSignedNumberLiteralStart(int lookaheadIndex)
    {
        var text = TokenStream.LT(lookaheadIndex).Text;
        return (text == "+" || text == "-")
            && TokenStream.LT(lookaheadIndex + 1).Type == NUMBER_ABS_LITERAL;
    }

    private bool IsFunctionOperandStart(int lookaheadIndex)
    {
        var token = TokenStream.LT(lookaheadIndex);
        var text = token.Text;

        if (token.Type == TokenConstants.EOF || token.Type == NEW_LINE)
            return false;

        if (text == "(")
            return ExpressionSegmentContainsFunction(lookaheadIndex + 1);

        if (text == "+" || text == "-")
            return IsFunctionOperandStart(AfterSigns(lookaheadIndex));

        if (IsName(token.Type) && IsFunctionVariableReferenceAt(lookaheadIndex))
            return true;

        var typePreservingArgument = TryGetTypePreservingCallArgumentStart(lookaheadIndex);
        if (typePreservingArgument != NotFound)
            return ExpressionSegmentContainsFunction(typePreservingArgument);

        // version-gated keywords can be used as variable names in older versions
        if (!IsName(token.Type) && FunctionExpressionStarters.Contains(text))
            return true;

        return false;
    }

    // What a scan returns where the tokens from its index are not what it looks for.
    private const int NotFound = -1;

    // True if the tokens from lookaheadIndex are a call of one of the given keywords.
    private bool IsCallOf(int lookaheadIndex, HashSet<string> starters)
    {
        var token = TokenStream.LT(lookaheadIndex);

        return !IsName(token.Type)
            && starters.Contains(token.Text)
            && TokenStream.LT(lookaheadIndex + 1).Text == "(";
    }

    // Index at which the argument of a type-preserving call, i.e. floor(...) or ceil(...), starts,
    // or NotFound if the tokens from lookaheadIndex are not such a call.
    private int TryGetTypePreservingCallArgumentStart(int lookaheadIndex)
    {
        return IsCallOf(lookaheadIndex, TypePreservingFunctionStarters) ? lookaheadIndex + 2 : NotFound;
    }

    private bool IsScalarFirstProductStart(int index)
    {
        var end = TryGetNumberProductExpressionEnd(index);
        if (end == NotFound)
            return false;
        var op = TokenStream.LT(end).Text;
        return op == "comp" || (op is "*" or "/") && IsFunctionOperandStart(end + 1);
    }

    private bool IsNumberProductExpressionStart(int lookaheadIndex) =>
        TryGetNumberProductExpressionEnd(lookaheadIndex) != NotFound;

    // Index just past a chain of number operands joined by the product-level operators, matching numberProductExpression.
    // It stops at an operator whose right side is not a number, which is exactly where a mixed form like 1/2 * f or x * y * f hands over to the function side.
    private int TryGetNumberProductExpressionEnd(int lookaheadIndex)
    {
        var end = TryGetNumberUnaryExpressionEnd(lookaheadIndex);
        if (end == NotFound)
            return NotFound;

        while (IsNumberProductOperator(TokenStream.LT(end)))
        {
            var operandEnd = TryGetNumberUnaryExpressionEnd(end + 1);
            if (operandEnd == NotFound)
                return end;

            end = operandEnd;
        }

        return end;
    }

    // Index just past a number operand behind any number of signs, matching numberUnaryExpression.
    private int TryGetNumberUnaryExpressionEnd(int lookaheadIndex)
    {
        return TryGetNumberEnclosedExpressionEnd(AfterSigns(lookaheadIndex));
    }

    private bool IsNumberProductOperator(IToken token) =>
        token.Text == "*"
        || token.Text == "/"
        || (!IsName(token.Type) && token.Text == "div")
        || (!IsName(token.Type) && token.Text == "mod");

    private int TryGetNumberEnclosedExpressionEnd(int lookaheadIndex)
    {
        var token = TokenStream.LT(lookaheadIndex);
        var text = token.Text;

        if (token.Type == NUMBER_ABS_LITERAL)
            return lookaheadIndex + 1;

        if (text == "(")
            return ExpressionSegmentContainsFunction(lookaheadIndex + 1) ? NotFound : FindMatchingRightParenthesis(lookaheadIndex);

        var typePreservingArgument = TryGetTypePreservingCallArgumentStart(lookaheadIndex);
        if (typePreservingArgument != NotFound)
            return ExpressionSegmentContainsFunction(typePreservingArgument) ? NotFound : FindMatchingRightParenthesis(typePreservingArgument - 1);

        if (IsCallOf(lookaheadIndex, ScalarFunctionStarters))
            return FindMatchingRightParenthesis(lookaheadIndex + 1);

        var numberReturningCallEnd = TryGetNumberReturningFunctionCallEnd(lookaheadIndex);
        if (numberReturningCallEnd != NotFound)
            return numberReturningCallEnd;

        if (IsName(token.Type) && IsNumberVariable(text))
            return lookaheadIndex + 1;

        return NotFound;
    }

    private int FindMatchingRightParenthesis(int leftParenthesisIndex)
    {
        if (_closingParenthesis.TryGetValue(AbsoluteIndex(leftParenthesisIndex), out var known))
            return known == Unclosed ? NotFound : LookaheadIndex(known) + 1;

        var open = new Stack<int>();

        for (var index = leftParenthesisIndex;; index++)
        {
            var token = TokenStream.LT(index);
            var text = token.Text;

            // a statement ends at its line, so an unclosed parenthesis has no match beyond it,
            // nor has any bracket around it
            if (token.Type == TokenConstants.EOF || token.Type == NEW_LINE)
            {
                foreach (var left in open)
                    _closingParenthesis[left] = Unclosed;
                return NotFound;
            }

            if (text == "(")
            {
                // an inner bracket whose match is known is skipped whole
                if (open.Count > 0 && _closingParenthesis.TryGetValue(AbsoluteIndex(index), out var inner))
                {
                    if (inner == Unclosed)
                    {
                        foreach (var left in open)
                            _closingParenthesis[left] = Unclosed;
                        return NotFound;
                    }
                    index = LookaheadIndex(inner);
                    continue;
                }
                open.Push(AbsoluteIndex(index));
            }
            else if (text == ")")
            {
                _closingParenthesis[open.Pop()] = AbsoluteIndex(index);
                if (open.Count == 0)
                    return index + 1;
            }
        }
    }

    private bool ExpressionSegmentContainsFunction(int startIndex)
    {
        // the content of a bracket an earlier scan crossed
        var bracket = AbsoluteIndex(startIndex) - 1;
        if (_functionFreeBrackets.Contains(bracket))
            return false;
        if (_functionBrackets.Contains(bracket))
            return true;
        if (_functionFreeToLineEnd.Contains(bracket))
            return false;
        var start = AbsoluteIndex(startIndex);
        if (_segments.TryGetValue(start, out var known))
            return known;

        return _segments[start] = ExpressionSegmentContainsFunctionUntil(startIndex, IsExpressionDelimiter);
    }

    private bool SumOperandContainsFunction(int startIndex)
    {
        return ExpressionSegmentContainsFunctionUntil(startIndex, IsSumExpressionDelimiter);
    }

    private bool ProductOperandContainsFunction(int startIndex)
    {
        return ExpressionSegmentContainsFunctionUntil(startIndex, IsProductExpressionDelimiter);
    }

    // Scans only the current expression segment or operand. 
    // Number-returning calls are skipped so f(x) and hDev(f, g) stay scalar at their call site.
    private bool ExpressionSegmentContainsFunctionUntil(int startIndex, Func<IToken, bool> isDelimiter)
    {
        // the brackets this scan is inside, each with whether a delimiter at its own level was met, which would end its own scan
        var open = new Stack<(int Index, bool Delimited)>();

        // the signs the operand starts with are part of it, and the scan goes on after them
        for (var index = AfterSigns(startIndex);; index++)
        {
            var token = TokenStream.LT(index);
            var text = token.Text;

            if (text == "(" && _functionFreeBrackets.Contains(AbsoluteIndex(index))
                && _closingParenthesis.TryGetValue(AbsoluteIndex(index), out var close))
            {
                index = LookaheadIndex(close);
                continue;
            }

            // a bracket after which no function follows on the line
            if (text == "(" && _functionFreeToLineEnd.Contains(AbsoluteIndex(index)))
            {
                foreach (var (left, _) in open)
                    _functionFreeToLineEnd.Add(left);
                return false;
            }

            // a bracket an earlier scan found a function in, at its own level
            if (text == "(" && _functionBrackets.Contains(AbsoluteIndex(index)))
            {
                foreach (var (left, delimited) in open)
                    if (!delimited)
                        _functionBrackets.Add(left);
                return true;
            }

            if (token.Type == TokenConstants.EOF || token.Type == NEW_LINE)
            {
                foreach (var (left, _) in open)
                    _functionFreeToLineEnd.Add(left);
                return false;
            }

            if (open.Count == 0 && isDelimiter(token)
                && !(text is "+" or "-" && IsOperandStartAfter(TokenStream.LT(index - 1))))
                return false;

            if (open.Count > 0 && text != ")" && IsExpressionDelimiter(token) && !open.Peek().Delimited)
                open.Push((open.Pop().Index, true));

            var numberReturningCallEnd = TryGetNumberReturningFunctionCallEnd(index);
            if (numberReturningCallEnd != NotFound)
            {
                index = numberReturningCallEnd - 1;
                continue;
            }

            if (IsName(token.Type) && IsFunctionVariableReferenceAt(index)
                || !IsName(token.Type) && FunctionExpressionStarters.Contains(text)
                // every composition returns a curve, including the one between two scalars
                || !IsName(token.Type) && text == "comp")
            {
                foreach (var (left, delimited) in open)
                    if (!delimited)
                        _functionBrackets.Add(left);
                return true;
            }

            if (text == "(")
            {
                open.Push((AbsoluteIndex(index), false));
            }
            else if (text == ")")
            {
                if (open.Count == 0)
                    return false;

                var (left, _) = open.Pop();
                _closingParenthesis[left] = AbsoluteIndex(index);
                _functionFreeBrackets.Add(left);
            }
        }
    }

    // The lookahead index of the first token after the run of signs at startIndex, or startIndex where there is none.
    private int AfterSigns(int startIndex)
    {
        var first = AbsoluteIndex(startIndex);
        var end = first;
        while (true)
        {
            if (_signRunEnd.TryGetValue(end, out var known))
            {
                end = known;
                break;
            }
            var text = TokenStream.LT(LookaheadIndex(end)).Text;
            if (text != "+" && text != "-")
                break;
            end++;
        }
        for (var index = first; index < end && !_signRunEnd.ContainsKey(index); index++)
            _signRunEnd[index] = end;
        return LookaheadIndex(end);
    }

    // Whether an operand starts after the given token, rather than ends: after an operator, an opening bracket, a comma or a comparison.
    // A '[' is not among them: after it a '(' opens the first point of a sequence.
    internal static bool IsOperandStartAfter(IToken previous) =>
        OperandPrecursors.Contains(previous.Text)
        || !IsName(previous.Type) && (previous.Text == "comp" || previous.Text == "div" || previous.Text == "mod");

    private static readonly HashSet<string> OperandPrecursors = new()
    {
        ":=", "(", ",", "+", "-", "*", "/", "/\\", "\\/", "*_", "*^", "/_", "/^", "=", "!=", "<", "<=", ">", ">=",
    };

    private bool IsExpressionDelimiter(IToken token) =>
        token.Text == ","
        || token.Text == ")"
        || token.Text == "="
        || token.Text == "!="
        || token.Text == "<"
        || token.Text == "<="
        || token.Text == ">"
        || token.Text == ">=";

    private bool IsSumExpressionDelimiter(IToken token) =>
        token.Text == "+"
        || token.Text == "-"
        || token.Text == "/\\"
        || token.Text == "\\/"
        || IsExpressionDelimiter(token);

    private bool IsProductExpressionDelimiter(IToken token) =>
        token.Text == "comp"
        || token.Text == "*"
        || token.Text == "*_"
        || token.Text == "*^"
        || token.Text == "/"
        || token.Text == "/_"
        || token.Text == "/^"
        || (!IsName(token.Type) && token.Text == "div")
        || (!IsName(token.Type) && token.Text == "mod")
        || IsSumExpressionDelimiter(token);

    private int TryGetNumberReturningFunctionCallEnd(int lookaheadIndex)
    {
        var token = TokenStream.LT(lookaheadIndex);
        var text = token.Text;

        var isNumberReturningFunctionCall =
            IsName(token.Type) && IsFunctionVariable(text)
            || !IsName(token.Type) && NumberReturningFunctionStarters.Contains(text);

        if (!isNumberReturningFunctionCall || TokenStream.LT(lookaheadIndex + 1).Text != "(")
            return NotFound;

        return FindMatchingRightParenthesis(lookaheadIndex + 1);
    }

    private bool IsDirectiveStart(int k) => TokenStream.LA(k) is VERSION_DIRECTIVE_START or DIRECTIVE_START;

    private bool IsPreambleContinuation() => TokenStream.LA(1) == NEW_LINE && IsDirectiveStart(2);

    private void DeclareVariable(string name, ExpressionContext expression)
    {
        var type = TryGetExpressionType(expression);
        if (type is not null)
            SetVariableType(name, type.Value);
    }

    private VariableType? TryGetExpressionType(ExpressionContext expression)
    {
        if (expression.functionExpression() is not null)
            return VariableType.Function;

        if (expression.numberExpression() is not null)
            return VariableType.Number;

        return null;
    }

}

// lexer rules
// The line breaks are tracked so that IsAtStartOfLine reads back to the start of the current line only.
NEW_LINE : [\r\n]+ { _lastLineBreakCharIndex = TokenStartCharIndex + Text.Length - 1; };
WHITE_SPACE : [ \t]+ -> skip;

NUMBER_ABS_LITERAL : INTEGER_LITERAL | DECIMAL_NUMBER_ABS_LITERAL | INFINITE_NUMBER_ABS_LITERAL;
INTEGER_LITERAL : [0-9]+;
DECIMAL_NUMBER_ABS_LITERAL : [0-9]+('.'[0-9]+)?;
// The spellings the original console takes, hence the 1.0 baseline: lower case or a capital first
// letter. 'INF' and the mixed 'iNf' are refused there and stay refused here (RTaW probe round 8).
INFINITE_NUMBER_ABS_LITERAL : 'inf'|'Inf'|'infinity'|'Infinity';

ASSIGN : ':=';
PLUS : '+';
MINUS : '-';
WEDGE : '/\\';
VEE : '\\/';
PROD_SIGN: '*';
DIV_SIGN: '/';
// A legacy RTaW operator, which their 1.5.0 removed: kept for older scripts, but not part of the 1.0 baseline.
DIV_OP: 'div' {IsVersion1_1OrLater()}?;
STRING_LITERAL : '"' ~([\r\n"])*? '"';
VERSION_DIRECTIVE_START: '#!syntax' ~[\r\n]* { TryApplyVersionDirective(Text); };
DIRECTIVE_START: '#!' ~[\r\n]*;
// A comment runs to the end of its line, whatever it holds.
INLINABLE_COMMENT: ('//'|'%'|'#') ~[\r\n]*;

// Keywords introduced after version 1.0.
// Each is a keyword only from the version that introduced it, and lexes as IDENTIFIER before that.
// A false predicate prunes the rule wherever it sits, which is what lets the name fall through: [Parr13] §15.7.
PRINT_EXPRESSION : 'printExpression' {IsVersion1_1OrLater()}?;
PLOT_TIKZ : 'plotTikz' {IsVersion1_1OrLater()}?;
SUBADD_CLOSURE : 'subaddclosure' {IsVersion1_2OrLater()}?;
SUPERADD_CLOSURE : 'superaddclosure' {IsVersion1_2OrLater()}?;
LOWCLOSURE : 'lowclosure' {IsVersion1_2OrLater()}?;
NNLOWCLOSURE : 'nnlowclosure' {IsVersion1_2OrLater()}?;
Z_DEV : 'zDev' {IsVersion1_2OrLater()}?;
Z_DEV_LOWER : 'zdev' {IsVersion1_2OrLater()}?;
FLOOR : 'floor' {IsVersion1_3OrLater()}?;
CEIL : 'ceil' {IsVersion1_3OrLater()}?;
ABS : 'abs' {IsVersion1_3OrLater()}?;
POW : 'pow' {IsVersion1_3OrLater()}?;
MOD_OP : 'mod' {IsVersion1_3OrLater()}?;
GCD : 'gcd' {IsVersion1_3OrLater()}?;
LCM : 'lcm' {IsVersion1_3OrLater()}?;
UPNONINC : 'upnoninc' {IsVersion1_4OrLater()}?;
UPNONINCCLOSURE : 'upnonincclosure' {IsVersion1_4OrLater()}?;
LOWNONINC : 'lownoninc' {IsVersion1_4OrLater()}?;
LOWNONINCCLOSURE : 'lownonincclosure' {IsVersion1_4OrLater()}?;
UPNONDEC : 'upnondec' {IsVersion1_4OrLater()}?;
UPNONDECCLOSURE : 'upnondecclosure' {IsVersion1_4OrLater()}?;
LOWNONDEC : 'lownondec' {IsVersion1_4OrLater()}?;
LOWNONDECCLOSURE : 'lownondecclosure' {IsVersion1_4OrLater()}?;
NNUPNONDEC : 'nnupnondec' {IsVersion1_4OrLater()}?;
NNUPNONDECCLOSURE : 'nnupnondecclosure' {IsVersion1_4OrLater()}?;
NNLOWNONDEC : 'nnlownondec' {IsVersion1_4OrLater()}?;
NNLOWNONDECCLOSURE : 'nnlownondecclosure' {IsVersion1_4OrLater()}?;

IDENTIFIER : [a-zA-Z_][a-zA-Z_0-9]*;

// '>' opens a comment only where it opens a line, since it is otherwise the assertion comparison operator.
// The body is consumed whole, to the end of the line, as INLINABLE_COMMENT's is.
// A lone '>' still lexes as the assertion operator, which the comment rule accepts on its own.
GT_LINE_COMMENT: '>' {IsAtStartOfLine()}? ~[\r\n]*;

// Parser rules

// Entry point for parsing a self-contained script
program
    : ({IsDirectiveStart(1)}? preamble | {!IsDirectiveStart(1)}?)
      statementLine (NEW_LINE statementLine)* NEW_LINE? EOF
    ;

// Entry points for parsing one line, or one expression, in isolation.
// Needed to anchor those parses at EOF, so that input left over is reported rather than silently dropped.
statementEntry : statementLine EOF;
expressionEntry : expression EOF;

// The preamble takes every consecutive directive and its final newline, if present.
preamble
    : preambleStatement
      ({IsPreambleContinuation()}? NEW_LINE preambleStatement)*
      {!IsPreambleContinuation()}?
      ({TokenStream.LA(1) == NEW_LINE}? NEW_LINE | {TokenStream.LA(1) != NEW_LINE}?)
    ;
preambleStatement : versionDirective | directive;
versionDirective : VERSION_DIRECTIVE_START;
directive : DIRECTIVE_START;
statementLine: statement inlineComment? ;
statement
    : assignment
    | expressionCommand
    | plotCommand
    | plotTikzCommand
    | assertion
    | printExpressionCommand
    | versionDirective
    | directive
    | comment
    | empty;
assignment : name=(IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE) ASSIGN value=expression { DeclareVariable($name.text, $value.ctx); } ;
expressionCommand : expression;
expression : {ExpressionSegmentContainsFunction(1)}? functionExpression | numberExpression;
comment
    : INLINABLE_COMMENT
    | GT_LINE_COMMENT
    | '>';
inlineComment: INLINABLE_COMMENT;
empty: {TokenStream.LA(1) != INLINABLE_COMMENT}? ;

// Functions
functionExpression
    : functionSumExpression;

functionSumExpression
    : functionSumStart functionSumSuffix* #functionSumChain
    ;

// The start/suffix split preserves left-to-right folding while letting predicates
// classify mixed scalar/function operands before ANTLR commits to an alternative.
// A predicate steers a choice only where prediction meets it first, i.e. at the left edge: [Parr13] §15.7.
// The scalar side takes the sum tier, so a chain of scalars can stand in front of a curve: 1 + 2 + f.
functionSumStart
    : {IsFunctionOperandStart(1)}? functionUnaryExpression functionProductSuffix* #functionSumFunctionStart
    | {IsNumberProductExpressionStart(1)}? numberExpression functionSumScalarTail #functionSumScalarStart
    ;

functionSumScalarTail
    : op=(PLUS|MINUS|WEDGE|VEE|FUNCTION_PLUS|FUNCTION_MINUS|FUNCTION_WEDGE|FUNCTION_VEE) functionProductExpression #functionShiftMinMaxRev
    | functionScalarFirstTail functionProductSuffix* #functionScalarFirstChain
    ;

functionSumSuffix
    : {SumOperandContainsFunction(2)}? op=(PLUS|MINUS|WEDGE|VEE|FUNCTION_PLUS|FUNCTION_MINUS|FUNCTION_WEDGE|FUNCTION_VEE) functionProductExpression #functionSumSubMinMaxSuffix
    | op=(PLUS|MINUS|WEDGE|VEE|NUMBER_PLUS|NUMBER_MINUS|NUMBER_WEDGE|NUMBER_VEE) numberProductExpression #functionShiftMinMaxSuffix
    ;

functionProductExpression
    : functionProductStart functionProductSuffix* #functionProductChain
    ;

// Product-level predicates distinguish convolution/composition from scalar multiplication, division, and sampling forms that share the same tokens.
// A scalar over a curve is the deconvolution of the constant it stands for, as k / f, the shape the scalar-first alternatives share.
// The scalar on the left of a product operator binds at the product tier: 1/2 * f groups as (1/2) * f, and x/y * f as (x/y) * f.
// The scalar side ends at the first operator whose right side is not a number: in x * y * f it is x * y.
functionProductStart
    : {IsFunctionOperandStart(1)}? functionUnaryExpression #functionProductFunctionStart
    | {IsScalarFirstProductStart(1)}? numberProductExpression functionScalarFirstTail #functionScalarFirst
    ;

functionScalarFirstTail
    : {IsFunctionOperandStart(2)}? '*' functionUnaryExpression #functionScalarMulRev
    | {IsFunctionOperandStart(2)}? '/' functionUnaryExpression #functionScalarDeconvolutionRev
    | {IsFunctionOperandStart(2)}? 'comp' functionUnaryExpression #functionScalarCompositionRev
    | 'comp' numberUnaryExpression #functionScalarScalarComposition
    ;

// The scalar on the right of a product operator binds at the unary tier, one operand at a time, so that a chain keeps folding left to right.
// f / 1/2 groups as (f / 1) / 2, as a / 1/2 does between scalars.
// The unary tier is what lets that operand carry a sign: f * -x.
functionProductSuffix
    : {ProductOperandContainsFunction(2)}? '*' functionUnaryExpression #functionMinPlusConvolutionSuffix
    | '*' numberUnaryExpression #functionScalarMulSuffix
    | '*_' functionUnaryExpression #functionMinPlusConvolutionSuffix
    | '*^' functionUnaryExpression #functionMaxPlusConvolutionSuffix
    | {ProductOperandContainsFunction(2)}? '/' functionUnaryExpression #functionMinPlusDeconvolutionSuffix
    | '/' numberUnaryExpression #functionScalarDivSuffix
    | '/_' functionUnaryExpression #functionMinPlusDeconvolutionSuffix
    | '/^' functionUnaryExpression #functionMaxPlusDeconvolutionSuffix
    | {IsFunctionOperandStart(2)}? 'comp' functionUnaryExpression #functionComposition
    | 'comp' numberUnaryExpression #functionScalarCompositionSuffix
    ;

functionUnaryExpression
    : (PLUS|NUMBER_PLUS|FUNCTION_PLUS) functionUnaryExpression #functionPositive
    | (MINUS|NUMBER_MINUS|FUNCTION_MINUS) functionUnaryExpression #functionNegative
    | functionEnclosedExpression #functionEnclosedExpressionExp
    ;

functionEnclosedExpression
    : FUNCTION_BRACKET functionExpression ')' #functionBrackets
    | {ExpressionSegmentContainsFunction(2)}? '(' functionExpression ')' #functionBrackets
    | 'star' '(' functionExpression ')' #functionSubadditiveClosure
    | SUBADD_CLOSURE '(' functionExpression ')' #functionSubadditiveClosure
    | SUPERADD_CLOSURE '(' functionExpression ')' #functionSuperadditiveClosure
    | ('hShift'|'hshift') '(' functionExpression ',' numberExpression ')' #functionHShift
    | ('vShift'|'vshift') '(' functionExpression ',' numberExpression ')' #functionVShift
    | ('inv'|'low_inv') '(' functionExpression ')' #functionLowerPseudoInverse
    | 'up_inv' '(' functionExpression ')' #functionUpperPseudoInverse
    | ('upclosure' | UPNONDEC | UPNONDECCLOSURE) '(' functionExpression ')' #functionUpNonDecreasingClosure
    | ('nnupclosure' | NNUPNONDEC | NNUPNONDECCLOSURE) '(' functionExpression ')' #functionNonNegativeUpNonDecreasingClosure
    | (LOWCLOSURE | LOWNONDEC | LOWNONDECCLOSURE) '(' functionExpression ')' #functionLowNonDecreasingClosure
    | (NNLOWCLOSURE | NNLOWNONDEC | NNLOWNONDECCLOSURE) '(' functionExpression ')' #functionNonNegativeLowNonDecreasingClosure
    | (UPNONINC | UPNONINCCLOSURE) '(' functionExpression ')' #functionUpNonIncreasingClosure
    | (LOWNONINC | LOWNONINCCLOSURE) '(' functionExpression ')' #functionLowNonIncreasingClosure
    | 'left-ext' '(' functionExpression ')' #functionLeftExt
    | 'right-ext' '(' functionExpression ')' #functionRightExt
    // floor and ceil return the kind of their argument: these take a curve, and the scalar forms are alternatives of numberExpression.
    | (FLOOR|FUNCTION_FLOOR) '(' functionExpression ')' #functionFloor
    | (CEIL|FUNCTION_CEIL) '(' functionExpression ')' #functionCeil
    | functionConstructor #functionConstructorExp
    | (FUNCTION_VARIABLE | {IsFunctionVariable(CurrentToken.Text)}? IDENTIFIER) #functionVariableExp
    ;

functionConstructor
    : rateLatency
    | tokenBucket
    | affineFunction
    | stepFunction
    | stairFunction
    | delayFunction
    | zeroFunction
    | epsilonFunction
    | ultimatelyPseudoPeriodicFunction
    | ultimatelyAffineFunction
    ;

rateLatency : 'ratency' '(' numberExpression ',' numberExpression ')';
tokenBucket : 'bucket' '(' numberExpression ',' numberExpression ')';
// 'Affine' is a second spelling the original console takes, alone among the constructors: 'Bucket',
// 'Stair', 'Ratency' and 'Delay' are ordinary names there (RTaW probe round 8).
affineFunction : ('affine'|'Affine') '(' numberExpression ',' numberExpression ')';
stepFunction : 'step' '(' numberExpression ',' numberExpression ')';
stairFunction : 'stair' '(' numberExpression ',' numberExpression ',' numberExpression ')';
delayFunction : 'delay' '(' numberExpression ')';
zeroFunction : 'zero' ;
epsilonFunction : 'epsilon' ;

// Ultimately Affine
ultimatelyAffineFunction: 'uaf' '(' sequence ')';

// Ultimately Pseudo-Periodic
ultimatelyPseudoPeriodicFunction: 'upp' '(' uppTransientPart?  uppPeriodicPart increment? ')';
uppTransientPart: sequence ',';
uppPeriodicPart: 'period' '(' sequence ')';
// The increment and the period length take a number expression, as every constructor argument and endpoint does.
// The increment is authoritative, the length informational: it is checked against the sequence and a mismatch warns.
increment: ',' numberExpression periodLenght?;
periodLenght: ',' numberExpression;

// Segments, the elements uaf and upp are built from.
sequence: element+;
element: point | segment;
point: '[' endpoint ']';
segment
    : segmentLeftOpenRightOpen
    | segmentLeftOpenRightClosed
    | segmentLeftClosedRightOpen
    | segmentLeftClosedRightClosed
    ;
// A segment runs between two endpoints, with the slope between them optional.
// The brackets say which endpoints it includes: '[' and ']' closed, ']' and '[' open.
endpoint: '(' numberExpression ',' numberExpression ')';
segmentLeftOpenRightOpen: ']' endpoint numberExpression? endpoint '[';
segmentLeftOpenRightClosed: ']' endpoint numberExpression? endpoint ']';
segmentLeftClosedRightOpen: '[' endpoint numberExpression? endpoint '[';
segmentLeftClosedRightClosed: '[' endpoint numberExpression? endpoint ']';

// Numbers
// One hierarchy of tiers, sum -> product -> unary -> atom, so that the atoms are spelled once and every construct takes the operand granularity it needs.
// A mixed scalar/function operator binds its scalar side at the product tier: f + 1/2 takes the whole fraction, and f - x + y groups as (f - x) + y.
// The same left edge as the product tier, so the scalar side of 1 + 2 + f is 1 + 2.
// The sum stops before an operand that holds a curve, so the scalar side of 1 + 2 * f + g is 1.
numberExpression
    : numberExpression {!SumOperandContainsFunction(2)}? op=(PLUS|MINUS|WEDGE|VEE|NUMBER_PLUS|NUMBER_MINUS|NUMBER_WEDGE|NUMBER_VEE) numberProductExpression #numberSumSubMinMax
    | numberProductExpression #numberSumAtom
    ;

numberEnclosedExpression
    : numberReturningfunctionOperation #encNumberReturningfunctionOperationExp
    | (FLOOR|NUMBER_FLOOR) '(' numberExpression ')' #encNumberFloor
    | (CEIL|NUMBER_CEIL) '(' numberExpression ')' #encNumberCeil
    | ABS '(' numberExpression ')' #encNumberAbs
    | POW '(' numberExpression ',' numberExpression ')' #encNumberPow
    | GCD '(' numberExpression ',' numberExpression ')' #encNumberGcd
    | LCM '(' numberExpression ',' numberExpression ')' #encNumberLcm
    | NUMBER_BRACKET numberExpression ')' #encNumberBrackets
    | {!(ExpressionSegmentContainsFunction(2))}? '(' numberExpression ')' #encNumberBrackets
    | (NUMBER_VARIABLE | {IsNumberVariable(CurrentToken.Text)}? IDENTIFIER) #encNumberVariableExp
    | numberLiteral #encNumberLiteralExp
    ;

// The product tier, and the scalar operand of a mixed sum operator (f + 1/2): a chain of number atoms joined by the product-level operators.
// It excludes +, -, /\ and \/: in f - x + y the scalar side is x alone, and the sum folds as (f - x) + y.
// It is left-recursive, so a chain folds left to right: 1/2/3 groups as (1/2)/3.
// The chain stops where the operand belongs to the function side, decided at the left edge: left to the operand's own {IsNumberVariable(...)}?, it swallowed the operator of 10 * b.
numberProductExpression
    : numberUnaryExpression #numberProductAtom
    | numberProductExpression {!IsFunctionOperandStart(2)}? op=(PROD_SIGN|DIV_SIGN|DIV_OP|MOD_OP) numberUnaryExpression #numberProductMulDiv
    ;

// The unary tier.
// A signed literal is one literal, -3; -x, -(x + y) and -f(3) take the sign alternatives.
numberUnaryExpression
    : numberEnclosedExpression #numberUnaryAtom
    | {!IsSignedNumberLiteralStart(1)}? (PLUS|NUMBER_PLUS|FUNCTION_PLUS) numberUnaryExpression #numberPositive
    | {!IsSignedNumberLiteralStart(1)}? (MINUS|NUMBER_MINUS|FUNCTION_MINUS) numberUnaryExpression #numberNegative
    ;

numberLiteral: (PLUS|MINUS|NUMBER_PLUS|FUNCTION_PLUS|NUMBER_MINUS|FUNCTION_MINUS)? NUMBER_ABS_LITERAL;

// Number-returning function operations
numberReturningfunctionOperation
    : functionSample
    | functionHorizontalDeviation
    | functionVerticalDeviation
    | functionZDeviation;
functionSample
    : {IsFunctionVariable(CurrentToken.Text) && TokenStream.LT(2).Text == "("}? functionName '(' numberExpression (tilde='~'? side=(MINUS|PLUS|NUMBER_MINUS|FUNCTION_MINUS|NUMBER_PLUS|FUNCTION_PLUS))? ')'
    ;
functionHorizontalDeviation : ('hDev'|'hdev') '(' functionExpression ',' functionExpression ')';
functionVerticalDeviation : ('vDev'|'vdev') '(' functionExpression ',' functionExpression ')';
functionZDeviation : (Z_DEV|Z_DEV_LOWER) '(' functionExpression ',' functionExpression ')';

// Plots
plotCommand: 'plot' '(' plotArg (',' plotArg)* ')';
plotTikzCommand: PLOT_TIKZ '(' plotArg (',' plotArg)* ')';
plotArg: functionName | plotOption;
functionName: FUNCTION_VARIABLE | {IsFunctionVariable(CurrentToken.Text)}? IDENTIFIER;
plotOption
    : {IsPlotStringOption(CurrentToken.Text)}? (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE) '=' stringExpression
    | {IsPlotIntervalOption(CurrentToken.Text)}? (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE) '=' interval
    | {IsPlotYesNoOption(CurrentToken.Text)}? (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE) '=' ('"no"'|'"yes"')
    ;

stringExpression
    : stringExpression (PLUS|NUMBER_PLUS|FUNCTION_PLUS) stringExpression
    | stringLiteral
    | stringVariable
    | numberLiteral;
// The yes/no alternative above spells its two values as literals, so ANTLR mints an implicit token for
// each and they never reach STRING_LITERAL. They are strings everywhere else, so they are named here:
// without this, out="yes" and title="no" fail to parse.
stringLiteral: STRING_LITERAL | '"no"' | '"yes"';
stringVariable: NUMBER_VARIABLE | FUNCTION_VARIABLE | {IsKnownVariable(CurrentToken.Text)}? IDENTIFIER;

// A bound takes the full scalar expression grammar, not just a literal, as every numeric position does.
interval: '[' expression ',' expression ']';

// Assertions
assertion
    : 'assert' '(' expression assertionTail ')'
    ;
// The shared prefix is factored out so a mistake after it is reported against one decision, between
// a comparison and 'is', rather than against the two full alternatives of assertion.
assertionTail
    : assertionOperator expression
    | {IsVersion1_4OrLater()}? isKeyword notKeyword? propertyName
    ;
// '=', '!=', '<=' and '>=' are RTaW's own.
// '<' and '>' are a nancy-playground addition, gated to 1.1 like plotTikz and printExpression.
assertionOperator
    : '='
    | '!='
    | {IsVersion1_1OrLater()}? '<'
    | '<='
    | {IsVersion1_1OrLater()}? '>'
    | '>='
    ;
// 'is' and 'not' are contextual keywords too, matched by text like propertyName below.
isKeyword: {IsIsKeyword(CurrentToken.Text)}? (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE);
notKeyword: {IsNotKeyword(CurrentToken.Text)}? (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE);
// A property is a contextual keyword, like a plotArg option name: it must stay usable as a variable
// name outside this position, so it is never a reserved token, only recognised here by its text.
propertyName
    : {Unipi.Nancy.Playground.MppgParser.AssertProperties.IsPropertyName(CurrentToken.Text)}? (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE)
    // 'zero' is also the constant-zero curve constructor, so it never lexes as IDENTIFIER: matched here directly.
    | 'zero'
    ;

printExpressionCommand
    : PRINT_EXPRESSION '(' (IDENTIFIER|NUMBER_VARIABLE|FUNCTION_VARIABLE) ')';
