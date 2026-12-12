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
    /// Skips past the error and keeps parsing, so that the statements after a bad one are parsed too.
    /// Collects every error of the input.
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
/// Records which recovery the parser is reporting, a token it had to invent or one it had to drop, which [Parr13] §9.3 calls single-token insertion and single-token deletion.
/// </summary>
/// <remarks>
/// Both are reported with no exception and through the same listener call, so the recovery is read here, where the parser tells the two apart itself, rather than from the wording of the message.
/// It holds only while the report is being made, which is when the listener reads it.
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
        }
        finally
        {
            Recovery = ParserRecovery.None;
        }
    }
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
        var lexer = new Unipi.MppgParser.Grammar.MppgLexer(inputStream);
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
