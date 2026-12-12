using Antlr4.Runtime;
using Antlr4.Runtime.Misc;
using Unipi.Nancy.Playground.MppgParser.Exceptions;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// What a parse does when it reaches a syntax error.
/// </summary>
internal enum ErrorRecovery
{
    /// <summary>
    /// Skips the rest of a statement after a parser error and collects errors on subsequent lines.
    /// </summary>
    CollectAll,

    /// <summary>
    /// Stops at the first error, which is then the earliest failure of the input.
    /// </summary>
    FirstError
}

/// <summary>
/// Which parse reports the syntax errors of an invalid input.
/// </summary>
/// <remarks>
/// An input is parsed first with typed names, which let prediction rule alternatives out earlier, and a valid one is parsed only once.
/// The typed parse can fail at another token and in another rule than the ordinary one, so for some invalid inputs the two give different messages.
/// </remarks>
public enum DiagnosticParse
{
    /// <summary>
    /// An invalid input is parsed again without typed names, and the errors are that parse's.
    /// The typed pass stops at the first parser error.
    /// Lexer errors are collected separately and also trigger a reparse.
    /// </summary>
    UntypedReparse,

    /// <summary>
    /// The errors are the typed parse's, which recovers from them as the caller asks; an invalid input is parsed once.
    /// </summary>
    TypedParse
}

/// <summary>
/// Records whether ANTLR proposes a single-token insertion or deletion [Parr13] §9.3 and skips the rest of the statement after reporting the error.
/// </summary>
/// <remarks>
/// ANTLR reports both through the same listener call without an exception.
/// The listener reads the proposed recovery during that call.
/// Throwing a mismatch after the report leaves the rule through its error handler before ANTLR can delete a newline or continue parsing the same line.
/// The parser is already recovering, so it skips to the end of the line without reporting the mismatch again.
/// </remarks>
internal class RecordingErrorStrategy : DefaultErrorStrategy
{
    /// <summary>
    /// The recovery being reported, or <see cref="ParserRecovery.None"/> outside a report of one.
    /// </summary>
    public ParserRecovery Recovery { get; private set; } = ParserRecovery.None;

    /// <inheritdoc/>
    protected override void ReportMissingToken(Parser recognizer)
    {
        Recovery = ParserRecovery.MissingToken;
        try
        {
            base.ReportMissingToken(recognizer);
            throw new InputMismatchException(recognizer);
        }
        finally
        {
            Recovery = ParserRecovery.None;
        }
    }

    /// <inheritdoc/>
    protected override void ReportUnwantedToken(Parser recognizer)
    {
        Recovery = ParserRecovery.UnwantedToken;
        try
        {
            base.ReportUnwantedToken(recognizer);
            throw new InputMismatchException(recognizer);
        }
        finally
        {
            Recovery = ParserRecovery.None;
        }
    }

    /// <summary>
    /// The tokens that end a statement: a line break always does, since no statement continues past one.
    /// </summary>
    private static readonly IntervalSet StatementEnd = new(Unipi.MppgParser.Grammar.MppgLexer.NEW_LINE, TokenConstants.EOF);

    /// <summary>
    /// While recovering from an error, supplies a token missing at the end of the statement rather than failing on it.
    /// </summary>
    /// <remarks>
    /// Each rule left open at the end of a line still expects its closing token, and the default fails for each, recovering by a walk of every open rule: the cost grows with the square of the nesting.
    /// The failures would not be reported, since a report waits until a token matches, so the statement ends as it would, with its rules closed at once.
    /// </remarks>
    public override IToken RecoverInline(Parser recognizer)
    {
        if (InErrorRecoveryMode(recognizer) && StatementEnd.Contains(recognizer.InputStream.LA(1)))
            return GetMissingSymbol(recognizer);
        else
            return base.RecoverInline(recognizer);
    }

    /// <summary>
    /// Resumes the program at the next line even when ANTLR detects a mismatch between statements.
    /// </summary>
    /// <remarks>
    /// The error handler of the program rule would return from the whole program, losing the statements that follow.
    /// </remarks>
    public override void Sync(Parser recognizer)
    {
        try
        {
            base.Sync(recognizer);
        }
        catch (InputMismatchException e) when (recognizer.Context is Unipi.MppgParser.Grammar.MppgParser.ProgramContext)
        {
            ReportError(recognizer, e);
            Recover(recognizer, e);
        }
    }

    /// <summary>
    /// Skips to the end of the statement, leaving the newline for the program rule.
    /// </summary>
    /// <remarks>
    /// Recovering at a token inside a nest can make each open rule read the rest of the line again.
    /// Two missing arguments can fail in the same parser state at the same newline.
    /// Each failure exits its rule, and only the enclosing program or preamble consumes the newline.
    /// </remarks>
    public override void Recover(Parser recognizer, RecognitionException e)
        => ConsumeUntil(recognizer, StatementEnd);
}

/// <summary>
/// Stops at the first syntax error, after reporting it to the error listeners.
/// Not <see cref="BailErrorStrategy"/>, of [Parr13] §9.5, which throws before notifying them, leaving no <see cref="SyntaxErrorInfo"/>.
/// </summary>
internal sealed class ReportingBailErrorStrategy : RecordingErrorStrategy
{
    public override void Recover(Parser recognizer, RecognitionException e)
        => throw new ParseCanceledException(e);

    public override IToken RecoverInline(Parser recognizer)
    {
        var e = new InputMismatchException(recognizer);
        ReportError(recognizer, e);
        throw new ParseCanceledException(e);
    }

    public override void Sync(Parser recognizer)
    {
    }
}

/// <summary>
/// The lexer and parser of one MPPG parse, and the errors its listeners collect.
/// </summary>
internal readonly record struct MppgParse(
    Unipi.MppgParser.Grammar.MppgLexer Lexer,
    CommonTokenStream Tokens,
    Unipi.MppgParser.Grammar.MppgParser Parser,
    List<SyntaxErrorInfo> Errors
)
{
    /// <summary>
    /// The version declared by a <c>#!syntax version</c> directive, or the default if there is none.
    /// Reads as the default until the input is parsed.
    /// </summary>
    public SyntaxVersion DeclaredSyntaxVersion
    {
        get
        {
            var (major, minor) = Lexer.SyntaxVersion;
            return SyntaxVersion.FromParts(major, minor);
        }
    }

    /// <summary>
    /// Applies <paramref name="rule"/> and reports the first error as a <see cref="SyntaxErrorException"/>.
    /// </summary>
    public T ParseOrThrow<T>(Func<Unipi.MppgParser.Grammar.MppgParser, T> rule)
    {
        try
        {
            var context = rule(Parser);
            ThrowIfErrors();
            return context;
        }
        catch (Exception ex) when (ex is not SyntaxErrorException)
        {
            throw Errors.Count > 0
                ? new SyntaxErrorException(Errors[0].Message) { Error = Errors[0] }
                : ex.WithVersionedKeywordHint(Tokens);
        }
    }

    /// <summary>
    /// Throws the first collected error, if there is one.
    /// </summary>
    public void ThrowIfErrors()
    {
        if (Errors.Count > 0)
            throw new SyntaxErrorException(Errors[0].Message) { Error = Errors[0] };
    }
}

/// <summary>
/// Builds the lexer and parser of an MPPG input.
/// The default error listeners are removed, so an error is collected as a <see cref="SyntaxErrorInfo"/> rather than written to stderr.
/// </summary>
internal static class MppgParsing
{
    /// <summary>
    /// Reads every Unicode mandatory break as LF, so that the grammar's CR/LF newline, the LF-only line
    /// counting of ANTLR and the source excerpts all agree whatever the source wrote.
    /// </summary>
    /// <remarks>
    /// UAX #14 ends a line at LF, CR, CRLF, VT, FF, NEL, LS and PS.
    /// </remarks>
    public static string NormalizeLineEndings(string text)
        => text.ReplaceLineEndings("\n").Replace('\v', '\n');

    /// <summary>
    /// Preserves statement boundaries during lexical recovery.
    /// </summary>
    private sealed class StatementLexer(ICharStream input) : Unipi.MppgParser.Grammar.MppgLexer(input)
    {
        /// <summary>Leaves the line break for the parser when the lexer reaches it inside an invalid token.</summary>
        public override void Recover(LexerNoViableAltException e)
        {
            if (InputStream.Index == e.StartIndex || InputStream.LA(1) != '\n')
                base.Recover(e);
        }
    }

    /// <param name="text">The input to parse.</param>
    /// <param name="recovery">What to do at the first error.</param>
    /// <param name="syntaxVersion">The version to lex with, or null to take the one the input declares.</param>
    /// <param name="state">The variables whose types seed the parser, when parsing against a session.</param>
    /// <param name="force">
    /// True to lock <paramref name="syntaxVersion"/> in regardless of a '#!syntax version' directive the
    /// input has, false to let it only fill in where the input declares none. Defaults to true, which is
    /// what every caller before this parameter existed relied on: interactive mode's already-decided,
    /// per-line session version must not be re-opened by a stray directive.
    /// </param>
    /// <param name="typedNames">
    /// True to classify declared names, grouping brackets, sum operators, floor and ceil during lookahead.
    /// False for the ordinary token stream used by <see cref="DiagnosticParse.UntypedReparse"/>.
    /// </param>
    public static MppgParse Create(
        string text,
        ErrorRecovery recovery,
        SyntaxVersion? syntaxVersion = null,
        State? state = null,
        bool force = true,
        bool typedNames = true
    )
    {
        var errors = new List<SyntaxErrorInfo>();

        var inputStream = new FastTextCodePointCharStream(NormalizeLineEndings(text));
        var lexer = new StatementLexer(inputStream);
        if (syntaxVersion is { } version)
        {
            if (force)
                lexer.SetSyntaxVersion(version.Major, version.Minor);
            else
                lexer.SetDefaultSyntaxVersion(version.Major, version.Minor);
        }
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(new DiagnosticLexerErrorListener(errors, inputStream));

        var tokens = new IndexedLookaheadTokenStream(lexer);
        var parser = new Unipi.MppgParser.Grammar.MppgParser(tokens);
        if (typedNames)
            parser.SetTypedNameStream(tokens);
        parser.RemoveErrorListeners();
        parser.AddErrorListener(new DiagnosticParserErrorListener(errors));
        // both strategies record the recovery they report, which is how a missing token is told from an extraneous one
        parser.ErrorHandler = recovery == ErrorRecovery.FirstError
            ? new ReportingBailErrorStrategy()
            : new RecordingErrorStrategy();
        parser.SeedVariableTypes(state);

        return new MppgParse(lexer, tokens, parser, errors);
    }

    /// <summary>
    /// Applies <paramref name="read"/> to a parse with typed names and, where that parse reports a syntax error or fails and <paramref name="diagnostics"/> asks for the ordinary parse's errors, to an ordinary parse of the same input, whose result it returns.
    /// </summary>
    /// <param name="diagnostics">Which parse reports errors in an invalid program.</param>
    /// <param name="create">Builds a parse with or without typed names.</param>
    /// <param name="read">Parses and builds the result, throwing or collecting errors as the caller's recovery does.</param>
    /// <remarks>
    /// Matchers read the tokens as written for either parse.
    /// Typed names can change where prediction fails and which error it reports.
    /// </remarks>
    public static T Read<T>(DiagnosticParse diagnostics, Func<bool, MppgParse> create, Func<MppgParse, T> read)
    {
        if (diagnostics == DiagnosticParse.TypedParse)
        {
            return read(create(true));
        }
        else
        {
            var typed = create(true);
            typed.Parser.ErrorHandler = new ReportingBailErrorStrategy();
            try
            {
                var result = read(typed);
                if (typed.Errors.Count == 0)
                    return result;
            }
            catch (Exception)
            {
                // the ordinary parse below decides what the input's error is
            }

            return read(create(false));
        }
    }
}
