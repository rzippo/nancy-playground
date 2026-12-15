using Microsoft.CodeAnalysis.CSharp.Syntax;
using Unipi.Nancy.Expressions;
using Unipi.MppgParser.Grammar;
using Unipi.Nancy.Playground.MppgParser.Statements;
using Unipi.Nancy.Playground.MppgParser.Statements.Formatters;
using Unipi.Nancy.Playground.MppgParser.Utility;
using Unipi.Nancy.Playground.MppgParser.Visitors;
using Unipi.Nancy.Playground.MppgParser.Visitors.CodeGeneration;

namespace Unipi.Nancy.Playground.MppgParser;

/// <summary>
/// An MPPG program, i.e. its statements, the errors found parsing them, and the session they run against.
/// </summary>
public record class Program
{
    /// <summary>
    /// The original text of the program.
    /// </summary>
    public string Text { get; init; }

    /// <summary>
    /// The list of statements in the program.
    /// </summary>
    public List<Statement> Statements { get; init; }

    /// <summary>
    /// Errors collected by ANTLR during parsing of this program.
    /// </summary>
    public List<SyntaxErrorInfo> Errors { get; init; }

    /// <summary>
    /// The syntax version declared by the program (via #!syntax shebang) or Latest if unspecified.
    /// </summary>
    public SyntaxVersion SyntaxVersion { get; init; } = SyntaxVersion.Latest;

    /// <summary>
    /// The current program counter.
    /// </summary>
    public int ProgramCounter { get; private set; } = 0;

    /// <summary>
    /// The program execution context.
    /// </summary>
    public ProgramContext ProgramContext { get; init; } =  new ();

    /// <summary>
    /// True if there are no more program statements to execute.
    /// </summary>
    public bool IsEndOfProgram 
        => ProgramCounter >= Statements.Count;

    /// <summary>
    /// A program made of the given statements.
    /// </summary>
    public Program(List<Statement> statements) : this(statements, null) { }

    internal Program(List<Statement> statements, string? sourceText)
    {
        if (statements.Any(static s => s is null))
            throw new ArgumentException("Program statements cannot contain null.", nameof(statements));

        Statements = statements;
        Text = sourceText ?? statements.Select(s => s.Text).JoinText("\n");
        Errors = [];
    }

    /// <summary>
    /// Parses the MPPG program from its parse tree and returns the corresponding Program object.
    /// </summary>
    /// <param name="context">The parse tree of the program.</param>
    /// <param name="syntaxErrors">The errors collected while parsing, which the program carries to be reported.</param>
    /// <param name="syntaxVersion">The version the program was parsed with, or the default for the latest.</param>
    /// <remarks>
    /// This method takes ownership of the supplied tree and detaches saved expressions in place.
    /// It clears each expression root's parent link, replaces terminal nodes and tokens and discards recognition exceptions.
    /// Read any recognition exceptions and diagnostics before transferring ownership.
    /// Afterwards the caller must no longer treat the original tree as intact.
    /// </remarks>
    public static Program FromTree(
        Unipi.MppgParser.Grammar.MppgParser.ProgramContext context,
        IReadOnlyList<SyntaxErrorInfo>? syntaxErrors = null,
        SyntaxVersion syntaxVersion = default)
    {
        if (syntaxVersion == default)
            syntaxVersion = SyntaxVersion.Latest;

        var visitor = new ProgramVisitor(syntaxErrors, syntaxVersion);
        var program = visitor.Visit(context);
        return program with
        {
            Text = context.GetJoinedText(),
            SyntaxVersion = syntaxVersion
        };
    }

    /// <summary>
    /// Parses MPPG program text using <see cref="ExpressionStorage.Spans"/>.
    /// </summary>
    public static Program FromText(string text)
        => FromText(text, syntaxVersion: null);

    /// <summary>
    /// Parses MPPG program text with <paramref name="syntaxVersion"/> in play, either as what the text
    /// is read with where it declares no version of its own, or, with <paramref name="force"/>, instead
    /// of whatever version it does declare.
    /// Expressions are stored using <see cref="ExpressionStorage.Spans"/>.
    /// </summary>
    /// <param name="text">The program to parse.</param>
    /// <param name="syntaxVersion">The version to read the text with.</param>
    /// <param name="force">True to override a '#!syntax version' directive the text has with <paramref name="syntaxVersion"/>.</param>
    /// <param name="diagnostics">Which parse reports the errors of an invalid program.</param>
    public static Program FromText(
        string text,
        SyntaxVersion? syntaxVersion,
        bool force = false,
        DiagnosticParse diagnostics = DiagnosticParse.TypedParse)
        => FromText(text, syntaxVersion, force, diagnostics, ExpressionStorage.Spans);

    /// <summary>
    /// Parses the program and keeps its expressions in the requested form for execution.
    /// </summary>
    /// <param name="text">The program to parse.</param>
    /// <param name="syntaxVersion">The version to use if the text declares none.</param>
    /// <param name="force">True to override the declared version with <paramref name="syntaxVersion"/>.</param>
    /// <param name="diagnostics">Which parse reports the errors of an invalid program.</param>
    /// <param name="storage">Whether to keep source spans or expression trees.</param>
    /// <exception cref="ArgumentOutOfRangeException">The expression storage mode is unknown.</exception>
    public static Program FromText(
        string text,
        SyntaxVersion? syntaxVersion,
        bool force,
        DiagnosticParse diagnostics,
        ExpressionStorage storage)
    {
        if (storage is not (ExpressionStorage.Spans or ExpressionStorage.Trees))
            throw new ArgumentOutOfRangeException(nameof(storage), storage, "Unknown expression storage mode.");

        using var phase = new PhaseEvents.Scope(Phase.Parse);
        // normalized here as well as in the parse, so the text the program carries and the text it was read
        // from are the same: convert and export write it back out.
        text = MppgParsing.NormalizeLineEndings(text);

        return MppgParsing.Read(
            diagnostics,
            typedNames => MppgParsing.Create(text, ErrorRecovery.CollectAll, syntaxVersion, force: force, typedNames: typedNames),
            parse =>
            {
                var builder = new StreamingProgramBuilder(parse, new ProgramSource(text), storage);
                parse.Parser.AddParseListener(builder);
                var context = parse.Parser.program();
                ReportUnusableVersionDirectives(context, text, parse.Errors);
                var program = builder.Complete(context);
                return program with
                {
                    Errors = parse.Errors
                };
            });
    }

    /// <summary>
    /// Reports the version directives that declare a version this build cannot apply.
    /// They come first among the errors, being the cause of the ones the gating of a wrong version produces.
    /// </summary>
    private static void ReportUnusableVersionDirectives(
        Unipi.MppgParser.Grammar.MppgParser.ProgramContext context,
        string text,
        List<SyntaxErrorInfo> errors
    )
    {
        var directives = context.preamble()?.preambleStatement()
            .Select(statement => statement.versionDirective())
            .Where(directive => directive is not null)
            .ToList();
        if (directives is null || directives.Count == 0)
            return;

        var directiveErrors = new List<SyntaxErrorInfo>();
        foreach (var directive in directives)
        {
            var directiveText = directive!.GetText();
            if (VersionDirective.Read(directiveText, out var error) is not null)
                continue;

            var token = directive.Start;
            var charIndex = SourceLineExtractor.CharIndexOfLine(text, token.Line, token.Column);
            var lines = charIndex is int index
                ? SourceLineExtractor.ExtractLines(text, index)
                : null;

            var declaresAVersion = SyntaxVersion.TryParseShebang(directiveText, out var version);
            var hint = declaresAVersion && version > SyntaxVersion.Latest
                ? VersionDirective.TooRecentHint(version, hasOtherErrors: errors.Count > 0)
                : null;

            var unusableVersionError = new UnusableVersionDirectiveError(
                Position: new SourcePosition(token.Line, token.Column, lines?.Line, lines?.Previous),
                DirectiveText: directiveText,
                DeclaredVersion: declaresAVersion ? version : null,
                Reason: error!,
                DefaultHint: hint);

            var report = SyntaxErrorInfo.From(unusableVersionError);
            directiveErrors.Add(report);
        }

        errors.InsertRange(0, directiveErrors);
    }

    /// <summary>
    /// Executes the entire program and returns its string output.
    /// </summary>
    public IEnumerable<string> ExecuteToStringOutput()
    {
        while (ProgramCounter < Statements.Count)
        {
            var statementOutput = ExecuteNextStatementToStringOutput();
            foreach (var line in statementOutput)
                yield return line;
        }
    }

    /// <summary>
    /// Executes the next statement in the program and returns its string output.
    /// </summary>
    public IEnumerable<string> ExecuteNextStatementToStringOutput()
    {
        if(IsEndOfProgram)
            yield return $">> end of program";

        var statement = Statements[ProgramCounter++];
        if (statement is not Comment)
            yield return $">> {statement.Text}";

        // over the same path the formatters use, so that the two cannot write a value differently
        string text;
        try
        {
            text = statement.ExecuteToFormattable(ProgramContext.State).OutputText;
        }
        catch (Exception e)
        {
            text = e.Message;
        }
        yield return text;
    }

    /// <summary>
    /// Executes the next statement in the program.
    /// </summary>
    /// <param name="formatter">Where to write what the statement produced.</param>
    /// <param name="immediateComputeValue">True to compute the value of the statement as it runs, false to build the expression and leave it to be evaluated when required.</param>
    /// <returns>The output of the statement, or null at the end of the program.</returns>
    public StatementOutput? ExecuteNextStatement(
        IStatementFormatter formatter,
        bool immediateComputeValue
    )
    {
        if (IsEndOfProgram)
        {
            formatter.FormatEndOfProgram();
            return null;
        }
        else
        {
            var statement = Statements[ProgramCounter++];
            return ProgramContext.ExecuteStatement(
                statement, formatter, immediateComputeValue);
        }
    }

    /// <summary>
    /// Converts the MPPG program to Nancy code.
    /// </summary>
    /// <param name="useNancyExpressions">True to emit code that builds expressions with Unipi.Nancy.Expressions, false for the Nancy API, which computes values.</param>
    /// <param name="useCodeTrees">True to emit through the provisional Roslyn syntax-tree generator.</param>
    /// <returns>The lines of the generated program.</returns>
    /// <exception cref="InvalidOperationException">The program was built from a parse tree, so it has no source text to convert.</exception>
    public List<string> ToNancyCode(
        bool useNancyExpressions = false,
        bool useCodeTrees = false)
    {
        if (Text.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Program text not available!");

        return ToNancyCode(Text, useNancyExpressions, useCodeTrees, syntaxVersion: SyntaxVersion, force: true);
    }

    /// <summary>
    /// Converts this MPPG program to a Roslyn syntax tree for the corresponding Nancy code.
    /// </summary>
    /// <param name="useNancyExpressions">True to emit code that builds expressions with Unipi.Nancy.Expressions, false for the Nancy API, which computes values.</param>
    /// <returns>The generated C# program as a Roslyn compilation unit.</returns>
    /// <exception cref="InvalidOperationException">The program was built from a parse tree, so it has no source text to convert.</exception>
    public CompilationUnitSyntax ToNancyCodeTree(bool useNancyExpressions = false)
    {
        if (Text.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Program text not available!");

        return ToNancyCodeTree(Text, useNancyExpressions, syntaxVersion: SyntaxVersion, force: true);
    }

    /// <summary>
    /// Converts this program to code with a cache policy for generated Nancy.Expressions evaluations.
    /// </summary>
    /// <param name="useNancyExpressions">True to emit Nancy.Expressions code; required when a cache policy is supplied.</param>
    /// <param name="useCodeTrees">True to emit through the Roslyn syntax-tree generator.</param>
    /// <param name="cacheSettings">The policy passed to generated evaluations, or null to keep each expression's own settings.</param>
    /// <exception cref="Exceptions.SyntaxErrorException">The text does not parse.</exception>
    /// <exception cref="InvalidOperationException">The program has no source text to convert.</exception>
    /// <exception cref="ArgumentException">A cache policy is supplied for the plain Nancy target.</exception>
    public List<string> ToNancyCode(bool useNancyExpressions, bool useCodeTrees, CacheSettings? cacheSettings)
    {
        if (Text.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Program text not available!");

        return ToNancyCode(Text, useNancyExpressions, useCodeTrees, syntaxVersion: SyntaxVersion, force: true, cacheSettings);
    }

    /// <summary>
    /// Converts this program to a C# syntax tree with a cache policy for generated Nancy.Expressions evaluations.
    /// </summary>
    /// <param name="useNancyExpressions">True to emit Nancy.Expressions code; required when a cache policy is supplied.</param>
    /// <param name="cacheSettings">The policy passed to generated evaluations, or null to keep each expression's own settings.</param>
    /// <exception cref="Exceptions.SyntaxErrorException">The text does not parse.</exception>
    /// <exception cref="InvalidOperationException">The program has no source text to convert.</exception>
    /// <exception cref="ArgumentException">A cache policy is supplied for the plain Nancy target.</exception>
    public CompilationUnitSyntax ToNancyCodeTree(bool useNancyExpressions, CacheSettings? cacheSettings)
    {
        if (Text.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Program text not available!");

        return ToNancyCodeTree(Text, useNancyExpressions, syntaxVersion: SyntaxVersion, force: true, cacheSettings);
    }

    /// <summary>
    /// Converts MPPG program text to Nancy code.
    /// </summary>
    /// <param name="text">The program to convert.</param>
    /// <param name="useNancyExpressions">True to emit code that builds expressions with Unipi.Nancy.Expressions, false for the Nancy API, which computes values.</param>
    /// <param name="useCodeTrees">True to emit through the provisional Roslyn syntax-tree generator.</param>
    /// <param name="syntaxVersion">The version to read the text with, either as what it is read with where it declares none of its own, or, with <paramref name="force"/>, instead of whatever it does declare.</param>
    /// <param name="force">True to override a '#!syntax version' directive the text has with <paramref name="syntaxVersion"/>, rather than only filling in where it has none.</param>
    /// <param name="diagnostics">Which parse reports errors in an invalid program.</param>
    /// <returns>The lines of the generated program.</returns>
    /// <exception cref="Exceptions.SyntaxErrorException">The text does not parse.</exception>
    public static List<string> ToNancyCode(
        string text,
        bool useNancyExpressions = false,
        bool useCodeTrees = false,
        SyntaxVersion? syntaxVersion = null,
        bool force = false,
        DiagnosticParse diagnostics = DiagnosticParse.TypedParse
    )
        => ToNancyCode(text, useNancyExpressions, useCodeTrees, syntaxVersion, force, cacheSettings: null, diagnostics);

    /// <summary>
    /// Converts MPPG program text to code with a cache policy for generated Nancy.Expressions evaluations.
    /// </summary>
    /// <param name="text">The program to convert.</param>
    /// <param name="useNancyExpressions">True to emit Nancy.Expressions code; required when a cache policy is supplied.</param>
    /// <param name="useCodeTrees">True to emit through the Roslyn syntax-tree generator.</param>
    /// <param name="syntaxVersion">The syntax version used when none is declared, or forced when requested.</param>
    /// <param name="force">True to override the declared syntax version.</param>
    /// <param name="cacheSettings">The policy passed to generated evaluations, or null to keep each expression's own settings.</param>
    /// <param name="diagnostics">Which parse reports errors in an invalid program.</param>
    /// <exception cref="ArgumentException">A cache policy is supplied for the plain Nancy target.</exception>
    /// <exception cref="Exceptions.SyntaxErrorException">The text does not parse.</exception>
    public static List<string> ToNancyCode(
        string text,
        bool useNancyExpressions,
        bool useCodeTrees,
        SyntaxVersion? syntaxVersion,
        bool force,
        CacheSettings? cacheSettings,
        DiagnosticParse diagnostics = DiagnosticParse.TypedParse)
    {
        if (cacheSettings is not null && !useNancyExpressions)
            throw new ArgumentException("A cache policy requires the Nancy.Expressions target.", nameof(cacheSettings));
        if (useCodeTrees)
        {
            return NancyCodeTreeRenderer.RenderLines(ToNancyCodeTree(text, useNancyExpressions, syntaxVersion, force, cacheSettings, diagnostics));
        }
        else
        {
            var (parse, programContext) = MppgParsing.Read(
                diagnostics,
                typedNames => MppgParsing.Create(text, ErrorRecovery.FirstError, syntaxVersion, force: force, typedNames: typedNames),
                static parse => (parse, parse.ParseOrThrow(static parser => parser.program())));
            MppgBaseVisitor<List<string>> visitor = useNancyExpressions
                ? new ToNancyExpressionsCodeVisitor(parse.DeclaredSyntaxVersion, cacheSettings)
                : new ToNancyCodeVisitor(parse.DeclaredSyntaxVersion);
            var code = programContext.Accept(visitor);

            return code;
        }
    }

    /// <summary>
    /// Converts MPPG program text to a Roslyn syntax tree for the corresponding Nancy code.
    /// </summary>
    /// <param name="text">The program to convert.</param>
    /// <param name="useNancyExpressions">True to emit code that builds expressions with Unipi.Nancy.Expressions, false for the Nancy API, which computes values.</param>
    /// <param name="syntaxVersion">The version to read the text with, either as what it is read with where it declares none of its own, or, with <paramref name="force"/>, instead of whatever it does declare.</param>
    /// <param name="force">True to override a '#!syntax version' directive the text has with <paramref name="syntaxVersion"/>, rather than only filling in where it has none.</param>
    /// <param name="diagnostics">Which parse reports errors in an invalid program.</param>
    /// <returns>The generated C# program as a Roslyn compilation unit.</returns>
    /// <exception cref="Exceptions.SyntaxErrorException">The text does not parse.</exception>
    public static CompilationUnitSyntax ToNancyCodeTree(
        string text,
        bool useNancyExpressions = false,
        SyntaxVersion? syntaxVersion = null,
        bool force = false,
        DiagnosticParse diagnostics = DiagnosticParse.TypedParse
    )
        => ToNancyCodeTree(text, useNancyExpressions, syntaxVersion, force, cacheSettings: null, diagnostics);

    /// <summary>
    /// Converts MPPG program text to a C# syntax tree with a cache policy for generated Nancy.Expressions evaluations.
    /// </summary>
    /// <param name="text">The program to convert.</param>
    /// <param name="useNancyExpressions">True to emit Nancy.Expressions code; required when a cache policy is supplied.</param>
    /// <param name="syntaxVersion">The syntax version used when none is declared, or forced when requested.</param>
    /// <param name="force">True to override the declared syntax version.</param>
    /// <param name="cacheSettings">The policy passed to generated evaluations, or null to keep each expression's own settings.</param>
    /// <param name="diagnostics">Which parse reports errors in an invalid program.</param>
    /// <exception cref="ArgumentException">A cache policy is supplied for the plain Nancy target.</exception>
    /// <exception cref="Exceptions.SyntaxErrorException">The text does not parse.</exception>
    public static CompilationUnitSyntax ToNancyCodeTree(
        string text,
        bool useNancyExpressions,
        SyntaxVersion? syntaxVersion,
        bool force,
        CacheSettings? cacheSettings,
        DiagnosticParse diagnostics = DiagnosticParse.TypedParse)
    {
        if (cacheSettings is not null && !useNancyExpressions)
            throw new ArgumentException("A cache policy requires the Nancy.Expressions target.", nameof(cacheSettings));
        var (parse, programContext) = MppgParsing.Read(
            diagnostics,
            typedNames => MppgParsing.Create(text, ErrorRecovery.FirstError, syntaxVersion, force: force, typedNames: typedNames),
            static parse => (parse, parse.ParseOrThrow(static parser => parser.program())));
        var compilationUnit = useNancyExpressions
            ? new ToNancyExpressionsCodeTreeVisitor(parse.DeclaredSyntaxVersion, cacheSettings).ToCompilationUnit(programContext)
            : new ToNancyCodeTreeVisitor(parse.DeclaredSyntaxVersion).ToCompilationUnit(programContext);
        return NancyCodeTreeCleanup.RemoveRedundantParentheses(compilationUnit);
    }
}
