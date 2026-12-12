using Antlr4.Runtime;
using Unipi.Nancy.Playground.MppgParser.Exceptions;
using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

public class SyntaxVersioning
{
    [Fact]
    public void NoShebang_AllowsPrintExpression()
    {
        const string programText = """
        a := 1
        printExpression(a)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is PrintExpressionCommand { VariableName: "a" });
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV1_0_RejectsPrintExpression(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 1.0
        a := 1
        printExpression(a)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.DoesNotContain(program.Statements, s => s is PrintExpressionCommand);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Fact]
    public void PreambleShebangV1_1_AllowsPrintExpression()
    {
        const string programText = """
        #!syntax version 1.1
        a := 1
        printExpression(a)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 1), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is PrintExpressionCommand { VariableName: "a" });
    }

    [Fact]
    public void NoShebang_AllowsPlotTikz()
    {
        const string programText = """
        f := ratency(1, 3)
        plotTikz(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is PlotTikzCommand);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV1_0_RejectsPlotTikz(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 3)
        plotTikz(f)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.DoesNotContain(program.Statements, s => s is PlotTikzCommand);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Theory]
    [InlineData("=")]
    [InlineData("!=")]
    [InlineData("<=")]
    [InlineData(">=")]
    public void PreambleShebangV1_0_AllowsRTaWAssertionOperators(string op)
    {
        var programText = $"""
        #!syntax version 1.0
        a := 1
        assert(a {op} 3)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is Assertion);
    }

    /// <summary>Inputs for <see cref="PreambleShebangV1_0_RejectsStrictInequalityAssertions"/>.</summary>
    public static TheoryData<string> StrictComparisonsCases => new()
    {
        "<",
        ">",
    };

    /// <summary>Cases from <see cref="StrictComparisonsCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> StrictComparisonsCasesForEachParse => DiagnosticParses.Cross(StrictComparisonsCases);

    [Theory]
    [MemberData(nameof(StrictComparisonsCasesForEachParse))]
    public void PreambleShebangV1_0_RejectsStrictInequalityAssertions(string op, DiagnosticParse diagnostics)
    {
        var programText = $"""
        #!syntax version 1.0
        a := 1
        assert(a {op} 3)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.DoesNotContain(program.Statements, s => s is Assertion);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Theory]
    [InlineData("<")]
    [InlineData(">")]
    public void PreambleShebangV1_1_AllowsStrictInequalityAssertions(string op)
    {
        var programText = $"""
        #!syntax version 1.1
        a := 1
        assert(a {op} 3)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 1), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is Assertion);
    }

    [Fact]
    public void PreambleShebangV1_0_StillAllowsGreaterThanLineComment()
    {
        // '>' is shared between the strict-inequality assertion operator and the line-comment marker,
        // gated only in the former position: the latter must stay available at every syntax version.
        const string programText = """
        #!syntax version 1.0
        > this is a comment
        a := 1
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is Comment);
    }

    [Fact]
    public void PreambleShebangV1_0_AllowsPlot()
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 3)
        plot(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Contains(program.Statements, s => s is PlotCommand and not PlotTikzCommand);
    }

    [Fact]
    public void PreambleShebangV1_1_AllowsPlotTikz()
    {
        const string programText = """
        #!syntax version 1.1
        f := ratency(1, 3)
        plotTikz(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 1), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is PlotTikzCommand);
    }

    [Fact]
    public void InteractiveMode_VersionV1_1_AllowsPlotTikz()
    {
        var state = new State();
        state.Add("f", Unipi.Nancy.Expressions.Expressions.FromCurve(
            new Unipi.Nancy.NetworkCalculus.RateLatencyServiceCurve(1, 3), "f"));

        var statement = Statement.FromLine("plotTikz(f)", state, SyntaxVersion.V1_1);
        Assert.IsType<PlotTikzCommand>(statement);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void InteractiveMode_VersionV1_0_RejectsPlotTikz(DiagnosticParse diagnostics)
    {
        var state = new State();
        state.Add("f", Unipi.Nancy.Expressions.Expressions.FromCurve(
            new Unipi.Nancy.NetworkCalculus.RateLatencyServiceCurve(1, 3), "f"));

        Assert.Throws<SyntaxErrorException>(() => Statement.FromLine("plotTikz(f)", state, SyntaxVersion.V1_0, diagnostics: diagnostics));
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV2_0_IsReported_AndStillParsesAsTheLatest(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 2.0
        a := 1
        printExpression(a)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        var error = Assert.Single(program.Errors);
        Assert.Contains("is not supported by this build", error.Message);
        // the gating is unaffected, so what the script says about the constructs of this build stands
        Assert.Equal(new SyntaxVersion(2, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is PrintExpressionCommand { VariableName: "a" });
    }

    [Fact]
    public void PreambleShebangV1_0_AllowsCoreConstructs()
    {
        const string programText = """
        #!syntax version 1.0
        a := 1 + 2
        b := ratency(1, 3)
        plot(b, xlim=[0, 10])
        a
        assert(a = 3)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
    }

    [Fact]
    public void ShebangInStatementPosition_ProducesWarning()
    {
        const string programText = """
        a := 1
        #!syntax version 1.0
        printExpression(a)
        """;

        var program = Program.FromText(programText);

        // No preamble → defaults to Latest, all constructs work
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        // Shebang on line 2 is in statement position → VersionDirectiveStatement with IsDuplicate
        var vds = program.Statements.OfType<VersionDirectiveStatement>().Single();
        Assert.True(vds.IsDuplicate);
        Assert.Contains(program.Statements, s => s is PrintExpressionCommand { VariableName: "a" });
    }

    [Fact]
    public void PreambleShebangV1_0_FullProgramWorks()
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 3)
        g := affine(1, 0)
        h := f + g
        h(5)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Equal(3, program.Statements.OfType<Assignment>().Count());
        Assert.Single(program.Statements.OfType<ExpressionCommand>());
    }

    [Fact]
    public void SyntaxVersionFromParts()
    {
        var v1_0 = SyntaxVersion.FromParts(1, 0);
        var v1_1 = SyntaxVersion.FromParts(1, 1);
        var v2_0 = SyntaxVersion.FromParts(2, 0);

        Assert.True(v1_0 < v1_1);
        Assert.True(v1_1 > v1_0);
        Assert.True(v1_1 >= v1_0);
        Assert.True(v2_0 >= v1_1);
        Assert.Equal("1.0", v1_0.ToString());
        Assert.Equal("1.1", v1_1.ToString());
    }

    [Fact]
    public void TryParseShebang_ValidFormats()
    {
        Assert.True(SyntaxVersion.TryParseShebang("#!syntax version 1.0", out var v1));
        Assert.Equal(new SyntaxVersion(1, 0), v1);

        Assert.True(SyntaxVersion.TryParseShebang("#!syntax  version  2.5", out var v2));
        Assert.Equal(new SyntaxVersion(2, 5), v2);

        Assert.True(SyntaxVersion.TryParseShebang("#!syntax version 1.1 extra trailing text", out var v3));
        Assert.Equal(new SyntaxVersion(1, 1), v3);
    }

    [Fact]
    public void TryParseShebang_InvalidFormats()
    {
        Assert.False(SyntaxVersion.TryParseShebang("# not a shebang", out _));
        Assert.False(SyntaxVersion.TryParseShebang("#!syntax 1.0", out _));
        Assert.False(SyntaxVersion.TryParseShebang("#!syntax version 1", out _));
        Assert.False(SyntaxVersion.TryParseShebang("", out _));
    }

    [Theory]
    [InlineData("1.0", 1, 0)]
    [InlineData("2.5", 2, 5)]
    [InlineData("latest", 1, 4)]
    [InlineData("Latest", 1, 4)]
    [InlineData("LATEST", 1, 4)]
    public void TryParse_ValidFormats(string text, int major, int minor)
    {
        Assert.True(SyntaxVersion.TryParse(text, out var version));
        Assert.Equal(new SyntaxVersion(major, minor), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1.0.0")]
    [InlineData("a.b")]
    [InlineData("#!syntax version 1.0")]
    public void TryParse_InvalidFormats(string text)
    {
        Assert.False(SyntaxVersion.TryParse(text, out _));
    }

    /// <summary>
    /// 'latest' is a CLI option value, not a directive: a script cannot declare itself as it.
    /// </summary>
    [Fact]
    public void TryParseShebang_DoesNotAcceptLatest()
    {
        Assert.False(SyntaxVersion.TryParseShebang("#!syntax version latest", out _));
    }

    [Theory]
    [InlineData(
        """
        #!syntax version 1.0
        x := 1
        """,
        "1.0")]
    [InlineData(
        """
        x := 1
        """,
        "1.4")]
    public void ProgramSyntaxVersion_MatchesDeclaredVersion(string programText, string expectedVersion)
    {
        var program = Program.FromText(programText);
        Assert.Equal(expectedVersion, program.SyntaxVersion.ToString());
    }

    [Fact]
    public void MultipleShebangs_PreambleThenStatement_SecondIsWarning()
    {
        const string programText = """
        #!syntax version 1.0
        a := 1
        #!syntax version 1.1
        b := 2
        """;

        var program = Program.FromText(programText);

        // Preamble shebang sets version to 1.0
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        // Statement-level shebang produces warning
        var vds = program.Statements.OfType<VersionDirectiveStatement>().Single();
        Assert.True(vds.IsDuplicate);
        Assert.Equal(2, program.Statements.OfType<Assignment>().Count());
    }

    /// <summary>
    /// A second directive at the top of the file is as ineffective as one written after a statement, and is reported the same way.
    /// </summary>
    [Fact]
    public void SecondShebangOfThePreamble_ProducesWarning()
    {
        const string programText = """
        #!syntax version 1.0
        #!syntax version 1.1
        a := 1
        """;

        var program = Program.FromText(programText);

        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        var vds = Assert.Single(program.Statements.OfType<VersionDirectiveStatement>());
        Assert.True(vds.IsDuplicate);
        Assert.Equal(new SyntaxVersion(1, 1), vds.Version);
    }

    /// <summary>
    /// The warning names the version the program is read with, which is not the one the directive declares.
    /// </summary>
    [Theory]
    // the version of the directive that opens the program
    [InlineData("#!syntax version 1.0\n#!syntax version 1.1\na := 1", "1.0")]
    // the default, no directive having been applied
    [InlineData("a := 1\n#!syntax version 1.0", "1.4")]
    public void ShebangNotApplied_WarningNamesTheVersionInForce(string programText, string inForce)
    {
        var program = Program.FromText(programText);

        var vds = Assert.Single(program.Statements.OfType<VersionDirectiveStatement>());
        var warning = vds.Execute(new State());

        Assert.Contains("is not applied", warning);
        Assert.Contains($"Active version: {inForce}.", warning);
    }

    [Fact]
    public void MultipleShebangs_AllInStatementPosition_AllAreWarnings()
    {
        const string programText = """
        a := 1
        #!syntax version 1.0
        #!syntax version 1.1
        b := 2
        """;

        var program = Program.FromText(programText);

        // No preamble → version defaults to Latest
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        // All statement-level version directives are duplicates (only preamble is valid)
        var vdsList = program.Statements.OfType<VersionDirectiveStatement>().ToList();
        Assert.Equal(2, vdsList.Count);
        Assert.All(vdsList, v => Assert.True(v.IsDuplicate));
        Assert.Equal(2, program.Statements.OfType<Assignment>().Count());
    }

    [Fact]
    public void InteractiveMode_FirstVersionDirective_IsNotDuplicate()
    {
        var statement = Statement.FromLine("#!syntax version 1.0");

        var vds = Assert.IsType<VersionDirectiveStatement>(statement);
        Assert.False(vds.IsDuplicate);
        Assert.Equal(new SyntaxVersion(1, 0), vds.Version);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void InteractiveMode_VersionDirective_SetsParserVersion(DiagnosticParse diagnostics)
    {
        // Simulate interactive mode: first line sets version, next line uses it
        var state = new State();

        // Line 1: set version to 1.0
        var vds = Statement.FromLine("#!syntax version 1.0", null, SyntaxVersion.Latest, diagnostics: diagnostics);
        var version = Assert.IsType<VersionDirectiveStatement>(vds).Version!.Value;

        // Line 2: with version 1.0, printExpression should throw (predicate fails)
        Assert.Throws<SyntaxErrorException>(() => Statement.FromLine("printExpression(x)", state, version, diagnostics: diagnostics));
    }

    [Fact]
    public void InteractiveMode_VersionV1_1_AllowsPrintExpression()
    {
        var state = new State();
        state.Add("x", Unipi.Nancy.Expressions.Expressions.FromRational(1, "x"));

        var statement = Statement.FromLine("printExpression(x)", state, SyntaxVersion.V1_1);
        Assert.IsType<PrintExpressionCommand>(statement);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void InteractiveMode_VersionV1_0_RejectsPrintExpression(DiagnosticParse diagnostics)
    {
        var state = new State();
        state.Add("x", Unipi.Nancy.Expressions.Expressions.FromRational(1, "x"));

        Assert.Throws<SyntaxErrorException>(() => Statement.FromLine("printExpression(x)", state, SyntaxVersion.V1_0, diagnostics: diagnostics));
    }

    // div is a legacy RTaW operator, which their 1.5.0 removed.
    // It is kept, but from 1.1 on, so a 1.0 session reads it as a name and the error names the version that has it.
    [Fact]
    public void InteractiveMode_VersionV1_1_AllowsDiv()
    {
        var statement = Statement.FromLine("x := 4 div 2", new State(), SyntaxVersion.V1_1);

        Assert.IsAssignableFrom<Assignment>(statement);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void InteractiveMode_VersionV1_0_RejectsDiv(DiagnosticParse diagnostics)
    {
        var exception = Assert.Throws<SyntaxErrorException>(
            () => Statement.FromLine("x := 4 div 2", new State(), SyntaxVersion.V1_0, diagnostics: diagnostics));

        Assert.Contains("'div' is not an operation of syntax version 1.0", exception.Message);
    }

    // zDev is ours, from 1.2 like the other additions of that version.
    [Fact]
    public void InteractiveMode_VersionV1_2_AllowsZDev()
    {
        var state = new State();
        state.Add("f", Unipi.Nancy.Expressions.Expressions.FromCurve(
            new Unipi.Nancy.NetworkCalculus.RateLatencyServiceCurve(1, 3), "f"));
        state.Add("g", Unipi.Nancy.Expressions.Expressions.FromCurve(
            new Unipi.Nancy.NetworkCalculus.RateLatencyServiceCurve(1, 3), "g"));

        Assert.IsAssignableFrom<ExpressionCommand>(
            Statement.FromLine("zDev(f, g)", state, SyntaxVersion.V1_2));
    }

    /// <summary>Inputs for <see cref="InteractiveMode_VersionV1_0_RejectsZDev"/>.</summary>
    public static TheoryData<string, string> ZDevCases => new()
    {
        { "zDev(f, g)", "'zDev' is not an operation of syntax version 1.0" },
        { "zdev(f, g)", "'zdev' is not an operation of syntax version 1.0" },
    };

    /// <summary>Cases from <see cref="ZDevCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> ZDevCasesForEachParse => DiagnosticParses.Cross(ZDevCases);

    [Theory]
    [MemberData(nameof(ZDevCasesForEachParse))]
    public void InteractiveMode_VersionV1_0_RejectsZDev(string line, string expectedMessage, DiagnosticParse diagnostics)
    {
        var state = new State();
        state.Add("f", Unipi.Nancy.Expressions.Expressions.FromCurve(
            new Unipi.Nancy.NetworkCalculus.RateLatencyServiceCurve(1, 3), "f"));
        state.Add("g", Unipi.Nancy.Expressions.Expressions.FromCurve(
            new Unipi.Nancy.NetworkCalculus.RateLatencyServiceCurve(1, 3), "g"));

        var exception = Assert.Throws<SyntaxErrorException>(() => Statement.FromLine(line, state, SyntaxVersion.V1_0, diagnostics: diagnostics));

        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public void NoShebang_AllowsSubaddClosure()
    {
        const string programText = """
        f := ratency(1, 2)
        subaddclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV1_0_RejectsSubaddClosure(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 2)
        subaddclosure(f)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Fact]
    public void PreambleShebangV1_2_AllowsSubaddClosure()
    {
        const string programText = """
        #!syntax version 1.2
        f := ratency(1, 2)
        subaddclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 2), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Fact]
    public void NoShebang_AllowsSuperaddClosure()
    {
        const string programText = """
        f := ratency(1, 2)
        superaddclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV1_0_RejectsSuperaddClosure(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 2)
        superaddclosure(f)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Fact]
    public void PreambleShebangV1_2_AllowsSuperaddClosure()
    {
        const string programText = """
        #!syntax version 1.2
        f := ratency(1, 2)
        superaddclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 2), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Fact]
    public void NoShebang_AllowsLowClosure()
    {
        const string programText = """
        f := ratency(1, 2)
        lowclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV1_0_RejectsLowClosure(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 2)
        lowclosure(f)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Fact]
    public void PreambleShebangV1_2_AllowsLowClosure()
    {
        const string programText = """
        #!syntax version 1.2
        f := ratency(1, 2)
        lowclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 2), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Fact]
    public void NoShebang_AllowsNnLowClosure()
    {
        const string programText = """
        f := ratency(1, 2)
        nnlowclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PreambleShebangV1_0_RejectsNnLowClosure(DiagnosticParse diagnostics)
    {
        const string programText = """
        #!syntax version 1.0
        f := ratency(1, 2)
        nnlowclosure(f)
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is SyntaxErrorStatement);
    }

    [Fact]
    public void PreambleShebangV1_2_AllowsNnLowClosure()
    {
        const string programText = """
        #!syntax version 1.2
        f := ratency(1, 2)
        nnlowclosure(f)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 2), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is ExpressionCommand);
    }
    // Keywords introduced after 1.0 must not act as keywords in scripts declaring an earlier version,
    // otherwise adding one to the syntax breaks existing scripts using that name as a variable.
    // Driven by VersionedKeywords.IntroducedIn, so keywords added later are covered without editing tests.

    public static IEnumerable<object[]> VersionedKeywordCases =>
        VersionedKeywords.IntroducedIn.Keys.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(VersionedKeywordCases))]
    public void VersionV1_0_AllowsLaterKeywordAsNumberVariable(string keyword)
    {
        var programText = $"""
        #!syntax version 1.0
        {keyword} := 3
        {keyword} + 1
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        var output = program.ExecuteToStringOutput().ToList();
        Assert.Contains("4", output);
    }

    [Theory]
    [MemberData(nameof(VersionedKeywordCases))]
    public void VersionV1_0_AllowsLaterKeywordAsCurveVariable(string keyword)
    {
        // exercises the lookahead that routes function expressions, which matches on token text
        var programText = $"""
        #!syntax version 1.0
        {keyword} := ratency(1, 2)
        h := {keyword} * {keyword}
        h(10)
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        var output = program.ExecuteToStringOutput().ToList();
        Assert.Contains("6", output);
    }

    [Theory]
    [MemberData(nameof(VersionedKeywordCasesForEachParse))]
    public void VersionThatIntroducedIt_RejectsKeywordAsVariable(string keyword, DiagnosticParse diagnostics)
    {
        var introducedIn = VersionedKeywords.IntroducedIn[keyword];
        var programText = $"""
        #!syntax version {introducedIn}
        {keyword} := 3
        """;

        var program = Program.FromText(programText, null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
    }

    // A script written before a keyword existed fails on a name it was free to use, so the error has to
    // say which name that is and how to keep it, rather than only where the parse gave up.
    [Theory]
    [MemberData(nameof(VersionedKeywordCasesForEachParse))]
    public void KeywordUsedAsVariable_ErrorNamesItAndTheDirectiveToDeclare(string keyword, DiagnosticParse diagnostics)
    {
        var introducedIn = VersionedKeywords.IntroducedIn[keyword];
        var keepsIt = introducedIn.Previous();
        Assert.NotNull(keepsIt);

        var program = Program.FromText($"{keyword} := 3", null, diagnostics: diagnostics);

        var error = Assert.Single(program.Errors, e => e.Hint is not null);
        Assert.Contains($"'{keyword}'", error.Hint!);
        Assert.Contains($"version {introducedIn}", error.Hint!);
        Assert.Contains($"#!syntax version {keepsIt}", error.Hint!);
        // and following the hint makes the program parse
        Assert.Empty(Program.FromText($"#!syntax version {keepsIt}\n{keyword} := 3", null, diagnostics: diagnostics).Errors);
    }

    [Theory]
    [MemberData(nameof(VersionedKeywordCasesForEachParse))]
    public void KeywordUsedAsVariable_InteractiveErrorCarriesTheSameHint(string keyword, DiagnosticParse diagnostics)
    {
        var introducedIn = VersionedKeywords.IntroducedIn[keyword];

        var exception = Assert.Throws<SyntaxErrorException>(
            () => Statement.FromLine($"{keyword} := 3", new State(), introducedIn, diagnostics: diagnostics));

        var error = exception.Error;
        Assert.NotNull(error);
        Assert.Contains($"'{keyword}'", error.Hint!);
        Assert.Contains($"#!syntax version {introducedIn.Previous()}", error.Hint!);
    }

    // A line that starts with something no statement can start with used to be read as an empty
    // statement, because the empty alternative matches without consuming anything.
    /// <summary>Inputs for <see cref="InteractiveMode_LineThatNoStatementStartsWith_IsRejected"/>.</summary>
    public static TheoryData<string> InvalidStartsCases => new()
    {
        "mod := 3",
        "mod 3",
        ") := 3",
    };

    /// <summary>Cases from <see cref="InvalidStartsCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> InvalidStartsCasesForEachParse => DiagnosticParses.Cross(InvalidStartsCases);

    [Theory]
    [MemberData(nameof(InvalidStartsCasesForEachParse))]
    public void InteractiveMode_LineThatNoStatementStartsWith_IsRejected(string line, DiagnosticParse diagnostics)
    {
        Assert.Throws<SyntaxErrorException>(() => Statement.FromLine(line, new State(), SyntaxVersion.Latest, diagnostics: diagnostics));
    }

    [Fact]
    public void InteractiveMode_InlineCommentIsStillAccepted()
    {
        var statement = Statement.FromLine("x := 1 // a comment", new State(), SyntaxVersion.Latest);

        Assert.IsType<Assignment>(statement);
    }

    // The hint is about a name used where the syntax expects an operator or a command: a call of the
    // keyword that fails to parse for another reason is not that case.
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void KeywordUsedAsOperator_ErrorCarriesNoHint(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("f := affine(1, 0)\nfloor(f", null, diagnostics: diagnostics);

        Assert.NotEmpty(program.Errors);
        Assert.All(program.Errors, error => Assert.Null(error.Hint));
    }

    // The gating is written as predicates on the lexer rules of Mppg.g4, which ANTLR compiles in a way
    // that hides which literal each one is about. The question the guard actually cares about is asked
    // by behaviour instead: an identifier-shaped literal is gated exactly when lexing it differs between
    // the first version and the latest, and it is introduced exactly at the first version that makes it
    // lex otherwise. That needs no exception, and it does not care how the gating is written.
    [Fact]
    public void VersionGatedKeywords_AreExactlyTheListedOnes()
    {
        var gated = KeywordLexing.VocabularyLiterals()
            .Distinct(StringComparer.Ordinal)
            .Select(keyword => (keyword, introducedIn: LexedIntroducedIn(keyword)))
            .Where(entry => entry.introducedIn is not null)
            .ToDictionary(
                entry => entry.keyword,
                entry => entry.introducedIn!.Value,
                StringComparer.Ordinal);

        Assert.Equal(
            VersionedKeywords.IntroducedIn.Keys.OrderBy(keyword => keyword, StringComparer.Ordinal),
            gated.Keys.OrderBy(keyword => keyword, StringComparer.Ordinal));

        Assert.All(gated, entry =>
            Assert.Equal(entry.Value, VersionedKeywords.IntroducedIn[entry.Key]));
    }

    /// <summary>
    /// The first version at which <paramref name="keyword"/> lexes other than it does at the first version,
    /// or null if it lexes the same under every version.
    /// </summary>
    private static SyntaxVersion? LexedIntroducedIn(string keyword)
    {
        var asName = KeywordLexing.LexAsSingleToken(keyword, SyntaxVersion.V1_0);
        foreach (var version in SyntaxVersion.All)
        {
            if (KeywordLexing.LexAsSingleToken(keyword, version) != asName)
                return version;
        }

        return null;
    }
    // Prediction results are cached in a DFA, of [Parr13] §13.1, and the generated lexer holds the array of them in a static field, so every lexer of the process shares it.
    // The version is read by a predicate, and ANTLR does not cache a state it reached by traversing one, so the gating is never answered from that shared cache, which PredicateIsEvaluatedOnEveryLex pins.
    // What this holds is the version state staying on the instance, which is what would leak if it were made static.
    [Theory]
    [MemberData(nameof(VersionedKeywordCasesForEachParse))]
    public void GatingIsNotLeakedBetweenParsesOfDifferentVersions(string keyword, DiagnosticParse diagnostics)
    {
        var introducedIn = VersionedKeywords.IntroducedIn[keyword];

        var asKeyword = $"""
        #!syntax version {introducedIn}
        {keyword} := 3
        """;
        var asVariable = $"""
        #!syntax version 1.0
        {keyword} := 3
        """;

        // keyword first, then variable
        Assert.NotEmpty(Program.FromText(asKeyword, null, diagnostics: diagnostics).Errors);
        Assert.Empty(Program.FromText(asVariable, null, diagnostics: diagnostics).Errors);

        // and the other way round
        Assert.Empty(Program.FromText(asVariable, null, diagnostics: diagnostics).Errors);
        Assert.NotEmpty(Program.FromText(asKeyword, null, diagnostics: diagnostics).Errors);
    }

    /// <summary>
    /// Counts the predicate evaluations of a lexer, which is how the DFA cache is caught answering for one.
    /// </summary>
    private sealed class CountingLexer : Unipi.MppgParser.Grammar.MppgLexer
    {
        public CountingLexer(ICharStream input) : base(input) { }

        public int Evaluations { get; private set; }

        public override bool Sempred(RuleContext _localctx, int ruleIndex, int predIndex)
        {
            Evaluations++;
            return base.Sempred(_localctx, ruleIndex, predIndex);
        }
    }

    // The gating above rests on the predicate being read for every token matched, and not once into the DFA that every lexer of the process shares, where a cached answer would carry the version of whichever parse filled it in.
    // ANTLR does not cache a state it reached by traversing a predicate, and this is what says so.
    [Fact]
    public void PredicateIsEvaluatedOnEveryLex()
    {
        int Evaluations(SyntaxVersion version)
        {
            var lexer = new CountingLexer(CharStreams.fromString("floor := 3"));
            lexer.SetSyntaxVersion(version.Major, version.Minor);
            lexer.RemoveErrorListeners();

            new CommonTokenStream(lexer).Fill();
            return lexer.Evaluations;
        }

        var first = Evaluations(SyntaxVersion.V1_3);
        Assert.NotEqual(0, first);

        // the same lex, after the shared DFA has had every chance to fill in, and under the other version
        foreach (var version in new[] { SyntaxVersion.V1_0, SyntaxVersion.V1_3, SyntaxVersion.V1_0 })
            Assert.Equal(first, Evaluations(version));
    }

    // Interactive mode parses one line per lexer, so the directive typed earlier in the session is not in
    // the input being lexed: the version has to be passed in.
    [Theory]
    [MemberData(nameof(VersionedKeywordCases))]
    public void InteractiveMode_VersionV1_0_AllowsLaterKeywordAsVariable(string keyword)
    {
        var statement = Statement.FromLine($"{keyword} := 3", new State(), SyntaxVersion.V1_0);

        Assert.IsType<Assignment>(statement);
    }

    [Theory]
    [MemberData(nameof(VersionedKeywordCasesForEachParse))]
    public void InteractiveMode_VersionThatIntroducedIt_RejectsKeywordAsVariable(string keyword, DiagnosticParse diagnostics)
    {
        var introducedIn = VersionedKeywords.IntroducedIn[keyword];

        Assert.Throws<SyntaxErrorException>(
            () => Statement.FromLine($"{keyword} := 3", new State(), introducedIn, diagnostics: diagnostics));
    }

    // Applying a directive does not execute a statement, so it is not in the statement history:
    // without putting it back, an exported session would run again at a different version.
    [Fact]
    public void SessionProgramLines_KeepTheAppliedVersionDirective()
    {
        var programContext = new ProgramContext
        {
            SyntaxVersion = SyntaxVersion.V1_0,
            SyntaxVersionDirectiveApplied = true
        };
        programContext.StatementHistory.Add(
            Statement.FromLine("lowclosure := 3", programContext.State, SyntaxVersion.V1_0));

        var lines = programContext.ToProgramLines().ToList();

        Assert.Equal("#!syntax version 1.0", lines[0]);
        // and the exported program parses back the same way
        var reparsed = Program.FromText(string.Join("\n", lines));
        Assert.Empty(reparsed.Errors);
        Assert.Equal(SyntaxVersion.V1_0, reparsed.SyntaxVersion);
    }

    [Fact]
    public void SessionProgramLines_OmitTheDirectiveWhenNoneWasApplied()
    {
        var programContext = new ProgramContext();
        programContext.StatementHistory.Add(
            Statement.FromLine("a := 3", programContext.State));

        var lines = programContext.ToProgramLines().ToList();

        Assert.Equal(["a := 3"], lines);
    }
    // Built by concatenation on purpose: a raw string literal would have its indentation stripped by the
    // compiler, putting the directive back at column 0 and hiding what these cover.

    [Fact]
    public void IndentedPreambleDirective_IsApplied()
    {
        var programText = "  #!syntax version 1.0\n  lowclosure := 3\n  lowclosure + 1";

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.V1_0, program.SyntaxVersion);
        Assert.Contains("4", program.ExecuteToStringOutput().ToList());
    }

    [Fact]
    public void IndentedPreambleDirective_WithTrailingBlanks_IsApplied()
    {
        // the directive's own trailing blanks used to be what the check read, making it intermittent
        var programText = "  #!syntax version 1.0   \n  lowclosure := 3";

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.V1_0, program.SyntaxVersion);
    }

    [Fact]
    public void DirectiveAfterABlankLine_IsNotApplied()
    {
        // only the preamble counts, and a blank line is already a statement
        var programText = "\n#!syntax version 1.0\na := 1";

        var program = Program.FromText(programText);

        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.True(program.Statements.OfType<VersionDirectiveStatement>().Single().IsDuplicate);
    }

    // Regression test: the shebang and a following plain comment used to lex as the same token
    // type (INLINABLE_COMMENT), so the parser needed a content-dependent predicate to tell them
    // apart when deciding whether to keep parsing the preamble.
    // Prediction may evaluate a predicate out of order or several times, as [Parr13] §15.7 warns, and that one was evaluated against the wrong lookahead position during the adaptive prediction of the preamble's loop, so it optimistically kept parsing the preamble, then failed for real on the comment, throwing "rule versionDirective failed predicate".
    // Giving '#!' its own token type (DIRECTIVE_START / VERSION_DIRECTIVE_START) removes the need for that predicate entirely.
    [Fact]
    public void ShebangImmediatelyFollowedByComment_ParsesWithoutError()
    {
        const string programText = """
        #!syntax version 1.2
        // a comment
        x := 5
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(new SyntaxVersion(1, 2), program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is Comment);
        Assert.Contains(program.Statements, s => s is Assignment { VariableName: "x" });
    }

    [Fact]
    public void UnknownDirective_InPreamblePosition_DoesNotAffectVersionOrError()
    {
        const string programText = """
        #!some-future-directive
        a := 1
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        Assert.Equal(SyntaxVersion.Latest, program.SyntaxVersion);
        Assert.Contains(program.Statements, s => s is Assignment { VariableName: "a" });
    }

    [Fact]
    public void UnknownDirective_InStatementPosition_ProducesDirectiveStatement()
    {
        const string programText = """
        a := 1
        #!some-future-directive
        """;

        var program = Program.FromText(programText);

        Assert.Empty(program.Errors);
        var directive = program.Statements.OfType<DirectiveStatement>().Single();
        Assert.Equal("#!some-future-directive", directive.Text);
    }

    /// <summary>
    /// A version later than the latest gates the syntax as the latest, every predicate of the grammar
    /// being an "or later" one, so a script that declares one and parses needs nothing beyond it.
    /// </summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void VersionLaterThanLatest_IsReported_AndSaysTheLatestWouldDo(DiagnosticParse diagnostics)
    {
        var program = Program.FromText($"#!syntax version 1.{SyntaxVersion.Latest.Minor + 1}\na := 1", null, diagnostics: diagnostics);

        var error = Assert.Single(program.Errors);
        Assert.Equal(1, error.Line);
        Assert.Contains("is not supported by this build", error.Message);
        Assert.Contains($"can declare '#!syntax version {SyntaxVersion.Latest}'", error.Hint);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void VersionLaterThanLatest_WithOtherErrors_SaysTheyMayBeItsConstructs(DiagnosticParse diagnostics)
    {
        var program = Program.FromText($"#!syntax version 1.{SyntaxVersion.Latest.Minor + 1}\na := 1\nb := ]", null, diagnostics: diagnostics);

        // the version comes first, being the cause of the errors a wrong gating produces
        Assert.Contains("is not supported by this build", program.Errors[0].Message);
        Assert.Contains("may be constructs of", program.Errors[0].Hint);
        Assert.True(program.Errors.Count > 1);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void VersionThatNeverExisted_IsReportedWithTheKnownOnes(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("#!syntax version 0.9\na := 1", null, diagnostics: diagnostics);

        var error = program.Errors[0];
        Assert.Contains("0.9 is not a known version", error.Message);
        Assert.Contains(SyntaxVersion.Latest.ToString(), error.Message);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void MalformedVersionDirective_IsReportedRatherThanIgnored(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("#!syntax version 1.x\na := 1", null, diagnostics: diagnostics);

        var error = Assert.Single(program.Errors);
        Assert.Contains("is not a version directive", error.Message);
    }

    [Fact]
    public void MalformedVersionDirective_DeclaresNoVersionToApply()
    {
        var statement = Assert.IsType<VersionDirectiveStatement>(Statement.FromLine("#!syntax version 1.x"));

        Assert.Null(statement.Version);
        Assert.NotNull(statement.Error);
    }

    // Program.FromText(text, syntaxVersion, force), what a --syntax-version/--syntax-version-forced
    // CLI option resolves to, without editing the file.

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void PassedVersion_FillsInWhereTheFileDeclaresNone(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("a := 1\nprintExpression(a)", new SyntaxVersion(1, 0), diagnostics: diagnostics);

        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.NotEmpty(program.Errors);
    }

    [Fact]
    public void PassedVersion_LosesToTheFilesOwnDirectiveWhenNotForced()
    {
        const string programText = """
            #!syntax version 1.1
            a := 1
            printExpression(a)
            """;

        var program = Program.FromText(programText, new SyntaxVersion(1, 0));

        Assert.Equal(new SyntaxVersion(1, 1), program.SyntaxVersion);
        Assert.Empty(program.Errors);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ForcedVersion_WinsOverTheFilesOwnDirective(DiagnosticParse diagnostics)
    {
        const string programText = """
            #!syntax version 1.1
            a := 1
            printExpression(a)
            """;

        var program = Program.FromText(programText, new SyntaxVersion(1, 0), force: true, diagnostics: diagnostics);

        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.NotEmpty(program.Errors);
    }

    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void ForcedVersion_AppliesJustAsWellWhereTheFileDeclaresNone(DiagnosticParse diagnostics)
    {
        var program = Program.FromText("a := 1\nprintExpression(a)", new SyntaxVersion(1, 0), force: true, diagnostics: diagnostics);

        Assert.Equal(new SyntaxVersion(1, 0), program.SyntaxVersion);
        Assert.NotEmpty(program.Errors);
    }

    /// <summary>Cases from <see cref="VersionedKeywordCases"/> for each diagnostic parse.</summary>
    public static IEnumerable<object?[]> VersionedKeywordCasesForEachParse => DiagnosticParses.Cross(VersionedKeywordCases);
}
