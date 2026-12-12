grammar Mppg;

tokens { NUMBER_VARIABLE, FUNCTION_VARIABLE }

@lexer::members {
    // Syntax versioning.
    // Keywords are matched here, before any parser rule is reached. 
    // Keywords are gated since older scripts may use them as variable names.
    private int _syntaxVersionMajor = Unipi.Nancy.Playground.MppgParser.SyntaxVersion.Latest.Major;
    private int _syntaxVersionMinor = Unipi.Nancy.Playground.MppgParser.SyntaxVersion.Latest.Minor;
    private bool _versionDirectiveApplied = false;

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
        _versionDirectiveApplied = true;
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
        if (_versionDirectiveApplied || !IsPrecededOnlyByBlanks())
            return;
        _versionDirectiveApplied = true;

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
    }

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

    private bool IsFunctionSampleStart() =>
            IsFunctionVariable(CurrentToken.Text) && TokenStream.LT(2).Text == "(";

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
            return IsFunctionOperandStart(lookaheadIndex + 1);

        if (IsName(token.Type) && IsFunctionVariableReferenceAt(lookaheadIndex))
            return true;

        var typePreservingArgument = TryGetTypePreservingCallArgumentStart(lookaheadIndex);
        if (typePreservingArgument > 0)
            return ExpressionSegmentContainsFunction(typePreservingArgument);

        // version-gated keywords can be used as variable names in older versions
        if (!IsName(token.Type) && FunctionExpressionStarters.Contains(text))
            return true;

        return false;
    }

    // True if the tokens from lookaheadIndex are a call of one of the given keywords.
    private bool IsCallOf(int lookaheadIndex, HashSet<string> starters)
    {
        var token = TokenStream.LT(lookaheadIndex);

        return !IsName(token.Type)
            && starters.Contains(token.Text)
            && TokenStream.LT(lookaheadIndex + 1).Text == "(";
    }

    // Index at which the argument of a type-preserving call, i.e. floor(...) or ceil(...), starts,
    // or -1 if the tokens from lookaheadIndex are not such a call.
    private int TryGetTypePreservingCallArgumentStart(int lookaheadIndex)
    {
        return IsCallOf(lookaheadIndex, TypePreservingFunctionStarters) ? lookaheadIndex + 2 : -1;
    }

    private bool IsFunctionProductExpressionStart(int lookaheadIndex) =>
        IsFunctionOperandStart(lookaheadIndex)
        || IsNumberFunctionOperationStart(lookaheadIndex, "*")
        || IsNumberFunctionOperationStart(lookaheadIndex, "/")
        || IsNumberFunctionOperationStart(lookaheadIndex, "comp")
        || IsNumberScalarCompositionStart(lookaheadIndex);

    private bool IsNumberFunctionOperationStart(int lookaheadIndex, string operation)
    {
        var numberEnd = TryGetNumberProductExpressionEnd(lookaheadIndex);
        return numberEnd > 0
            && TokenStream.LT(numberEnd).Text == operation
            && IsFunctionOperandStart(numberEnd + 1);
    }

    // A scalar over comp reads as the constant curve it names, so the composition between two of them is a curve.
    private bool IsNumberScalarCompositionStart(int lookaheadIndex)
    {
        var numberEnd = TryGetNumberProductExpressionEnd(lookaheadIndex);
        return numberEnd > 0
            && TokenStream.LT(numberEnd).Text == "comp"
            && !IsFunctionOperandStart(numberEnd + 1);
    }

    private bool IsNumberProductExpressionStart(int lookaheadIndex) =>
        TryGetNumberProductExpressionEnd(lookaheadIndex) > 0;

    // Index just past a chain of number operands joined by the product-level operators, matching numberProductExpression.
    // It stops at an operator whose right side is not a number, which is exactly where a mixed form like 1/2 * f or x * y * f hands over to the function side.
    private int TryGetNumberProductExpressionEnd(int lookaheadIndex)
    {
        var end = TryGetNumberUnaryExpressionEnd(lookaheadIndex);
        if (end < 0)
            return -1;

        while (IsNumberProductOperator(TokenStream.LT(end)))
        {
            var operandEnd = TryGetNumberUnaryExpressionEnd(end + 1);
            if (operandEnd < 0)
                return end;

            end = operandEnd;
        }

        return end;
    }

    // Index just past a number operand behind any number of signs, matching numberUnaryExpression.
    private int TryGetNumberUnaryExpressionEnd(int lookaheadIndex)
    {
        var index = lookaheadIndex;
        while (TokenStream.LT(index).Text is "+" or "-")
            index++;

        return TryGetNumberEnclosedExpressionEnd(index);
    }

    private bool IsNumberProductOperator(IToken token) =>
        token.Text == "*"
        || token.Text == "/"
        || (!IsName(token.Type) && token.Text == "div")
        || (!IsName(token.Type) && token.Text == "mod");

    private bool IsNumberEnclosedExpressionStart(int lookaheadIndex)
    {
        var token = TokenStream.LT(lookaheadIndex);
        var text = token.Text;

        if (token.Type == NUMBER_ABS_LITERAL)
            return true;

        if (IsSignedNumberLiteralStart(lookaheadIndex))
            return true;

        if (text == "(")
            return !ExpressionSegmentContainsFunction(lookaheadIndex + 1);

        var typePreservingArgument = TryGetTypePreservingCallArgumentStart(lookaheadIndex);
        if (typePreservingArgument > 0)
            return !ExpressionSegmentContainsFunction(typePreservingArgument);

        if (IsCallOf(lookaheadIndex, ScalarFunctionStarters))
            return true;

        if (!IsName(token.Type))
            return false;

        return IsNumberVariable(text)
            || IsFunctionVariable(text) && TokenStream.LT(lookaheadIndex + 1).Text == "("
            || NumberReturningFunctionStarters.Contains(text);
    }

    private int TryGetNumberEnclosedExpressionEnd(int lookaheadIndex)
    {
        if (!IsNumberEnclosedExpressionStart(lookaheadIndex))
            return -1;

        var token = TokenStream.LT(lookaheadIndex);
        var text = token.Text;

        if (token.Type == NUMBER_ABS_LITERAL)
            return lookaheadIndex + 1;

        if (IsSignedNumberLiteralStart(lookaheadIndex))
            return lookaheadIndex + 2;

        if (text == "(")
            return FindMatchingRightParenthesis(lookaheadIndex);

        var typePreservingArgument = TryGetTypePreservingCallArgumentStart(lookaheadIndex);
        if (typePreservingArgument > 0)
            return FindMatchingRightParenthesis(typePreservingArgument - 1);

        if (IsCallOf(lookaheadIndex, ScalarFunctionStarters))
            return FindMatchingRightParenthesis(lookaheadIndex + 1);

        var numberReturningCallEnd = TryGetNumberReturningFunctionCallEnd(lookaheadIndex);
        if (numberReturningCallEnd > 0)
            return numberReturningCallEnd;

        if (IsName(token.Type) && IsNumberVariable(text))
            return lookaheadIndex + 1;

        return -1;
    }

    private int FindMatchingRightParenthesis(int leftParenthesisIndex)
    {
        var depth = 0;

        for (var index = leftParenthesisIndex;; index++)
        {
            var token = TokenStream.LT(index);
            var text = token.Text;

            // a statement ends at its line, so an unclosed parenthesis has no match beyond it
            if (token.Type == TokenConstants.EOF || token.Type == NEW_LINE)
                return -1;

            if (text == "(")
                depth++;
            else if (text == ")")
            {
                depth--;
                if (depth == 0)
                    return index + 1;
            }
        }
    }

    private bool ExpressionSegmentContainsFunction(int startIndex)
    {
        return ExpressionSegmentContainsFunctionUntil(startIndex, IsExpressionDelimiter);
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
        var depth = 0;

        for (var index = startIndex;; index++)
        {
            var token = TokenStream.LT(index);
            var text = token.Text;

            if (token.Type == TokenConstants.EOF || token.Type == NEW_LINE)
                return false;

            if (depth == 0 && isDelimiter(token))
            {
                if (text != "+" && text != "-")
                    return false;
                if (index != startIndex)
                {
                    var previous = TokenStream.LT(index - 1);
                    if (!SignPrecursors.Contains(previous.Text) &&
                        (IsName(previous.Type) || previous.Text is not ("comp" or "div" or "mod")))
                        return false;
                }
            }

            var numberReturningCallEnd = TryGetNumberReturningFunctionCallEnd(index);
            if (numberReturningCallEnd > 0)
            {
                index = numberReturningCallEnd - 1;
                continue;
            }

            if (IsName(token.Type) && IsFunctionVariableReferenceAt(index))
                return true;

            if (!IsName(token.Type) && FunctionExpressionStarters.Contains(text))
                return true;

            // every composition returns a curve, including the one between two scalars
            if (!IsName(token.Type) && text == "comp")
                return true;

            if (text == "(")
                depth++;
            else if (text == ")")
            {
                if (depth == 0)
                    return false;

                depth--;
            }
        }
    }

    // The tokens after which an operand starts, rather than ends.
    private static readonly HashSet<string> SignPrecursors = new()
    {
        "(", ",", "+", "-", "*", "/", "/\\", "\\/", "*_", "*^", "/_", "/^", "=", "!=", "<", "<=", ">", ">=",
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
            return -1;

        return FindMatchingRightParenthesis(lookaheadIndex + 1);
    }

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
program : preamble? statementLine (NEW_LINE statementLine)* NEW_LINE? EOF;

// Entry points for parsing one line, or one expression, in isolation.
// Needed to anchor those parses at EOF, so that input left over is reported rather than silently dropped.
statementEntry : statementLine EOF;
expressionEntry : expression EOF;

preamble : preambleStatement (NEW_LINE preambleStatement)* NEW_LINE?;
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
    : {IsFunctionProductExpressionStart(1)}? functionProductExpression #functionSumFunctionStart
    | {IsNumberProductExpressionStart(1)}? numberExpression op=(PLUS|MINUS|WEDGE|VEE) functionProductExpression #functionShiftMinMaxRev
    ;

functionSumSuffix
    : {SumOperandContainsFunction(2)}? op=(PLUS|MINUS|WEDGE|VEE) functionProductExpression #functionSumSubMinMaxSuffix
    | op=(PLUS|MINUS|WEDGE|VEE) numberProductExpression #functionShiftMinMaxSuffix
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
    | {IsNumberFunctionOperationStart(1, "*")}? numberProductExpression '*' functionUnaryExpression #functionScalarMulRev
    | {IsNumberFunctionOperationStart(1, "/")}? numberProductExpression '/' functionUnaryExpression #functionScalarDeconvolutionRev
    | {IsNumberFunctionOperationStart(1, "comp")}? numberProductExpression 'comp' functionUnaryExpression #functionScalarCompositionRev
    | {IsNumberScalarCompositionStart(1)}? numberProductExpression 'comp' numberUnaryExpression #functionScalarScalarComposition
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
    : PLUS functionUnaryExpression #functionPositive
    | MINUS functionUnaryExpression #functionNegative
    | functionEnclosedExpression #functionEnclosedExpressionExp
    ;

functionEnclosedExpression
    : {ExpressionSegmentContainsFunction(2)}? '(' functionExpression ')' #functionBrackets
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
    | FLOOR '(' functionExpression ')' #functionFloor
    | CEIL '(' functionExpression ')' #functionCeil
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
    : numberExpression {!SumOperandContainsFunction(2)}? op=(PLUS|MINUS|WEDGE|VEE) numberProductExpression #numberSumSubMinMax
    | numberProductExpression #numberSumAtom
    ;

numberEnclosedExpression
    : numberReturningfunctionOperation #encNumberReturningfunctionOperationExp
    | FLOOR '(' numberExpression ')' #encNumberFloor
    | CEIL '(' numberExpression ')' #encNumberCeil
    | ABS '(' numberExpression ')' #encNumberAbs
    | POW '(' numberExpression ',' numberExpression ')' #encNumberPow
    | GCD '(' numberExpression ',' numberExpression ')' #encNumberGcd
    | LCM '(' numberExpression ',' numberExpression ')' #encNumberLcm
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
// The atom comes first so that a signed literal stays one literal: -3 is the literal -3.
// -x, -(x + y) and -f(3), which no literal can spell, take the sign alternatives.
numberUnaryExpression
    : numberEnclosedExpression #numberUnaryAtom
    | PLUS numberUnaryExpression #numberPositive
    | MINUS numberUnaryExpression #numberNegative
    ;

numberLiteral: (PLUS|MINUS)? NUMBER_ABS_LITERAL;

// Number-returning function operations
numberReturningfunctionOperation
    : functionValueAt
    | functionLeftLimitAt
    | functionRightLimitAt
    | functionHorizontalDeviation
    | functionVerticalDeviation
    | functionZDeviation;
functionValueAt: {IsFunctionSampleStart()}? functionName '(' numberExpression ')';
functionLeftLimitAt: {IsFunctionSampleStart()}? functionName '(' numberExpression '~'? MINUS ')';
functionRightLimitAt: {IsFunctionSampleStart()}? functionName '(' numberExpression '~'? PLUS ')';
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
    : stringExpression '+' stringExpression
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
