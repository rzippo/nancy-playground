using Unipi.Nancy.Playground.MppgParser.Statements;

namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The messages of the parser, rewritten into sentences addressed to whoever wrote the script, where the errors are the untyped reparse's.
/// What no pattern recognises keeps what ANTLR said, which is what these pin as much as the rewrites.
/// </summary>
public class UntypedReparseSyntaxErrorMessagesTests
{
    private const DiagnosticParse Diagnostics = DiagnosticParse.UntypedReparse;

    private static Program Read(string programText) =>
        Program.FromText(programText, null, diagnostics: Diagnostics);

    private static Statement ReadLine(string line) =>
        Statement.FromLine(line, null, SyntaxVersion.Latest, Diagnostics);

    private static SyntaxErrorInfo FirstError(string programText)
    {
        var program = Read(programText);
        Assert.NotEmpty(program.Errors);
        return program.Errors[0];
    }

    [Theory]
    // a name never declared, wherever an expression is what the syntax expects
    [InlineData("g := f + 1")]
    [InlineData("g := f(2)")]
    [InlineData("f")]
    [InlineData("assert( f = 1 )")]
    [InlineData("g := 1 + f")]
    // and where the name opens an expression written as a statement of its own
    [InlineData("f + 1")]
    [InlineData("f + x comp g")]
    // and where the parser reads past the name before finding that nothing fits
    [InlineData("h := bucket(1, 2)\nf ( h + 1 ) * ( h - 1 )")]
    [InlineData("h := bucket(1, 2)\ng := h comp f ( h + 1 )")]
    public void UnknownVariableIsNamed(string programText)
    {
        var error = FirstError(programText);

        Assert.Equal("'f' is not a declared variable", error.Message);
        if (programText.EndsWith("f ( h + 1 ) * ( h - 1 )", StringComparison.Ordinal))
            Assert.Equal(0, error.Column);
        else if (programText.EndsWith("g := h comp f ( h + 1 )", StringComparison.Ordinal))
            Assert.Equal(12, error.Column);
    }

    /// <summary>
    /// An assignment opens its line with the name it assigns to and the <c>:=</c> after it, so what else stands before the <c>:=</c> is the mistake, and the name is not an unknown variable.
    /// </summary>
    [Theory]
    [MemberData(nameof(TypedParseSyntaxErrorMessagesTests.AssignmentCases), MemberType = typeof(TypedParseSyntaxErrorMessagesTests))]
    public void WhatStandsBeforeAnAssignmentIsNamed(string programText, string expected, int column)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
        Assert.Equal(column, error.Column);
    }

    /// <summary>
    /// The message names the operator when the next token cannot start an expression.
    /// </summary>
    [Theory]
    [MemberData(nameof(TypedParseSyntaxErrorMessagesTests.OperandCases), MemberType = typeof(TypedParseSyntaxErrorMessagesTests))]
    public void AnOperatorWithoutItsOperandIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    [Fact]
    public void UnknownVariableKeepsWhatAntlrSaid()
    {
        var error = FirstError("g := f + 1");

        Assert.Equal("'f' is not a declared variable", error.Message);
        Assert.Equal("no viable alternative at input 'f'", error.AntlrMessage);
    }

    [Theory]
    // the keyword is the offending token, and the assignment follows it
    [InlineData("div := 3", "div")]
    [InlineData("comp := 3", "comp")]
    // the parser read past the keyword and stopped at the assignment
    [InlineData("star := 3", "star")]
    [InlineData("inv := 3", "inv")]
    // the two spellings the original console owns, taken as part of the 1.0 baseline
    [InlineData("Affine := 3", "Affine")]
    [InlineData("Inf := 3", "Inf")]
    public void KeywordUsedAsNameIsNamed(string programText, string keyword)
    {
        var error = FirstError(programText);

        Assert.Equal($"'{keyword}' is a keyword, so it cannot be a name", error.Message);
    }

    /// <summary>Cases for <see cref="AKeywordUsedAsANameLaterInTheLineIsHinted"/>.</summary>
    public static TheoryData<string, string> LaterKeywordCases => new()
    {
        { "x := 2\ny := -2 f lcm div 3", "lcm" },
        { "x := 2\ny := 2 g + mod", "mod" },
        { "x := 2\ny := 2 g + 10 mod 3 + floor", "floor" },
        { "x := 2\ny := 2 g + 10 div 3 + floor", "floor" },
    };

    /// <summary>
    /// The hint is read from the whole line of the error, however far the parser had read into it when it stopped.
    /// </summary>
    [Theory]
    [MemberData(nameof(LaterKeywordCases))]
    public void AKeywordUsedAsANameLaterInTheLineIsHinted(string programText, string keyword)
    {
        var error = FirstError(programText);

        Assert.Equal(
            $"'{keyword}' is a keyword from version 1.3 on: to keep using it as a name, "
                + "use '#!syntax version 1.2', or earlier, before any other statement.",
            error.Hint);
    }

    /// <summary>
    /// An error of the lexer later in the line, read in to describe the parser's error, comes after it.
    /// </summary>
    [Fact]
    public void ParserErrorPrecedesTheLaterLexerError()
    {
        var errors = Read("x := 3\ny := -2 g + 1 . 5").Errors;
        Assert.Equal("'g' is not a declared variable", errors[0].Message);
        Assert.Contains(errors.Skip(1), e => e.Type == SyntaxErrorInfo.ErrorType.Lexer
            && e.Line == errors[0].Line && e.Column > errors[0].Column);
    }

    /// <summary>Checks line extraction before the first lookahead.</summary>
    [Fact]
    public void FreshStreamReportsOnlyTheRequestedLine()
    {
        var lexer = new Unipi.MppgParser.Grammar.MppgLexer(Antlr4.Runtime.CharStreams.fromString("x\ny"));
        var tokens = VersionedKeywords.TokensOfLine(new Antlr4.Runtime.CommonTokenStream(lexer),
            new Antlr4.Runtime.CommonToken(0) { Line = 1 }).ToList();
        Assert.Contains(tokens, token => token.Text == "x");
        Assert.All(tokens, token => Assert.Equal(1, token.Line));
    }

    /// <summary>Cases for <see cref="AVariableOfTheWrongKindIsNamedWithItsKind"/>.</summary>
    public static TheoryData<string, string> MisplacedSampleCases => new()
    {
        // the name is followed by a bracket, as a sample is
        { "f := ratency(1, 2)\ny := vShift(star(bucket(-1 f(0.5))), 1)", "'f' is a function, which cannot stand here" },
        { "f := ratency(1, 2)\nx := 3\nplot(f, xlim = [1, star(+Infinity f(x -))])", "'f' is a function, which cannot stand here" },
    };

    /// <summary>Checks that a misplaced function is identified by its type.</summary>
    [Theory]
    [MemberData(nameof(MisplacedSampleCases))]
    public void AVariableOfTheWrongKindIsNamedWithItsKind(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// The message says that it is a keyword, the hint says since when, so that the two do not repeat each other.
    /// </summary>
    [Fact]
    public void VersionedKeywordUsedAsNameKeepsItsHint()
    {
        var error = FirstError("#!syntax version 1.3\nfloor := 3");

        Assert.Equal("'floor' is a keyword, so it cannot be a name", error.Message);
        Assert.Equal(
            "'floor' is a keyword from version 1.3 on: to keep using it as a name, "
                + "use '#!syntax version 1.2', or earlier, before any other statement.",
            error.Hint);
    }

    [Theory]
    // the word opens the statement, or stands where an expression does
    [InlineData("#!syntax version 1.0\na := 1\nprintExpression(a)", "printExpression", "1.0", "1.1", 0)]
    [InlineData("#!syntax version 1.2\nx := abs(2)", "abs", "1.2", "1.3", 5)]
    // an infix operation, which reads as a name after a statement that was read whole
    [InlineData("#!syntax version 1.2\nx := 5 mod 2", "mod", "1.2", "1.3", 7)]
    // The parser stops at the comma, but the caret points to the operation named in the message.
    [InlineData("#!syntax version 1.2\nx := pow(2, 3)", "pow", "1.2", "1.3", 5)]
    public void OperationOfALaterVersionIsNamed(string programText, string keyword, string inForce, string introducedIn, int column)
    {
        var error = FirstError(programText);

        Assert.Equal($"'{keyword}' is not an operation of syntax version {inForce}", error.Message);
        Assert.Equal(
            $"'{keyword}' is an operation from version {introducedIn} on: to use it, "
                + $"declare '#!syntax version {introducedIn}', or later, before any other statement.",
            error.Hint);
        Assert.Equal(column, error.Column);
    }

    /// <summary>
    /// A name the program declares is its own, whatever it spells, so the error is about the use and not about the version.
    /// </summary>
    [Fact]
    public void NameDeclaredUnderAnOlderVersionIsNotClaimed()
    {
        var error = FirstError("#!syntax version 1.2\nfloor := 3\nx := floor(2)");

        Assert.NotEqual("operation of a later syntax version", error.RewrittenBy);
        Assert.Equal("'floor' is a number, and only a function can be sampled", error.Message);
    }

    /// <summary>
    /// A name that spells nothing of a later version stays an unknown variable, whatever the declared version is.
    /// </summary>
    [Fact]
    public void UnknownNameUnderAnOlderVersionIsNotClaimed()
    {
        var error = FirstError("#!syntax version 1.2\ny := nosuch + 1");

        Assert.Equal("'nosuch' is not a declared variable", error.Message);
    }

    /// <summary>
    /// A keyword that is wrong where it stands, but is not being named, is not claimed: in <c>( floor comp (C / 2) )</c> under 1.3 the error lands on <c>comp</c>, which is the operator it spells and is used correctly, the mistake being the <c>floor</c> before it.
    /// </summary>
    [Fact]
    public void KeywordThatIsNotBeingNamedIsNotClaimed()
    {
        var program = Read("#!syntax version 1.3\nC := bucket(2, 5)\nA := ( floor comp (C / 2) ) * 4");

        var error = Assert.Single(program.Errors);
        Assert.NotEqual("keyword used as a name", error.RewrittenBy);
        Assert.DoesNotContain("is a keyword, so it cannot be a name", error.Message);
        // the hint still points at the keyword that is the cause, which the message is not about
        Assert.Contains("'floor' is a keyword from version 1.3 on", error.Hint);
    }

    /// <summary>
    /// A name of the syntax used where it belongs is no mistake, so nothing is reported at all.
    /// </summary>
    [Theory]
    [InlineData("x := 1\ny := x + zero")]
    // the plot options are contextual keywords, so they are names as well
    [InlineData("f := bucket(2, 5)\nout := f")]
    // 'is', 'not' and the property names are contextual too, so they stay names outside an assertion,
    // under the version that has the property form as much as under one that does not
    [InlineData("is := 3\nassert(is = 3)")]
    [InlineData("not := 5\nassert(not = 5)")]
    [InlineData("subadditive := 7\nassert(subadditive = 7)")]
    [InlineData("#!syntax version 1.3\nis := 3\nassert(is = 3)")]
    // BUCKET, INF, INFINITY and Bucket can be variable names.
    [InlineData("BUCKET := 5\nassert(BUCKET = 5)")]
    [InlineData("INF := 6\nassert(INF = 6)")]
    [InlineData("INFINITY := 7\nassert(INFINITY = 7)")]
    [InlineData("Bucket := 8\nassert(Bucket = 8)")]
    public void KeywordInItsPlaceIsNoError(string programText)
    {
        Assert.Empty(Read(programText).Errors);
    }

    [Theory]
    // a bracket left open, where the parser reaches the end of the line looking for it
    [InlineData("f := bucket(2, 5", "a ')' is missing at the end of the line")]
    [InlineData("f := bucket(2, 5\ng := 1", "a ')' is missing at the end of the line")]
    [InlineData("f := uaf( [(0,0)1(1,1)[ ", "a ')' is missing at the end of the line")]
    // a separator left out, where the parser stops at the token that should have followed it
    [InlineData("f := bucket(2 5)", "a ',' is missing before '5'")]
    public void MissingTokenIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// A token too many comes the same way as one too few, with no exception to tell them apart, so it must not be read as something left out.
    /// </summary>
    [Fact]
    public void ExtraneousTokenIsNotClaimedAsMissing()
    {
        var error = FirstError("f := bucket(2, 5))");

        Assert.DoesNotContain("is missing", error.Message);
    }

    /// <summary>
    /// A declared name is not the cause, so whatever the error is, it is not about an unknown one.
    /// </summary>
    [Fact]
    public void DeclaredVariableIsNotClaimed()
    {
        var error = FirstError("f := bucket(2, 5)\ng := f ]");

        Assert.DoesNotContain("is not a declared variable", error.Message);
    }

    /// <summary>
    /// The argument of a plot names an option as well as a function, so a name that is neither is told which of the two it failed to be, by the equals sign that says how it was written.
    /// </summary>
    [Theory]
    [InlineData("f := bucket(2, 5)\nplot(f, nosuch=\"x\")", "'nosuch' is not an option of a plot")]
    [InlineData("plot(nosuch)", "'nosuch' is neither a declared function nor an option of a plot")]
    public void NameAPlotCannotTakeIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// A property <c>assert</c> cannot check is named, rather than left with what ANTLR said about a token it could not use.
    /// </summary>
    /// <remarks>
    /// The properties are long words and were new in 1.4, so a misspelling is a likely mistake; the hint sends the reader to the list rather than guessing which was meant, nothing being invented.
    /// </remarks>
    [Theory]
    [InlineData("assert(bucket(2,5) is subbadditive)", "subbadditive")]
    [InlineData("assert(bucket(2,5) is not subbadditive)", "subbadditive")]
    [InlineData("assert(bucket(2,5) is nosuchproperty)", "nosuchproperty")]
    public void APropertyThatAssertCannotCheckIsNamed(string programText, string property)
    {
        var error = FirstError(programText);

        Assert.Equal($"'{property}' is not a property 'assert' can check", error.Message);
        Assert.Equal("The properties are listed by 'manual assert'.", error.Hint);
    }

    /// <summary>
    /// <c>==</c> is named for what it is, rather than reported as an expression missing after the first sign.
    /// </summary>
    [Theory]
    [InlineData("f := bucket(2, 5)\ng := bucket(2, 5)\nassert(f == g)")]
    [InlineData("assert(1 == 2)")]
    [InlineData("x := 1\ny := 2\nassert(x == y)")]
    public void DoubledEqualsIsNamed(string programText)
    {
        var error = FirstError(programText);

        Assert.Equal("'==' is not an operator", error.Message);
        Assert.Equal("Equality is written '=', and inequality '!='.", error.Hint);
    }

    /// <summary>
    /// A constant written with the brackets of a call is told it takes none, rather than that the statement had ended.
    /// </summary>
    /// <remarks>
    /// <c>zero</c> and <c>epsilon</c> are the two the syntax spells without brackets, and writing them with a pair is an ordinary habit from every other constructor.
    /// </remarks>
    [Theory]
    [InlineData("f := zero()", "zero")]
    [InlineData("f := epsilon()", "epsilon")]
    [InlineData("f := bucket(2, 5)\ng := f + zero()", "zero")]
    public void ANullaryConstantWrittenWithBracketsIsToldSo(string programText, string constant)
    {
        var error = FirstError(programText);

        Assert.Equal($"'{constant}' takes no arguments", error.Message);
    }

    /// <summary>
    /// A single equals sign is the operator, so nothing is claimed about it.
    /// </summary>
    [Fact]
    public void ASingleEqualsIsNoError()
    {
        Assert.Empty(Read("f := bucket(2, 5)\ng := bucket(2, 5)\nassert(f = g)").Errors);
    }

    /// <summary>
    /// A character chosen to look like one of the syntax is named for what it is, and for what to type instead.
    /// </summary>
    /// <remarks>
    /// The message alone cannot help here: on screen the character is the thing that already looked right, so the hint spells the code point out.
    /// These arrive by copying out of a paper or a PDF, which is how the scripts under <c>Examples/</c> were written.
    /// </remarks>
    [Theory]
    [InlineData("x := 5 \u2212 3", "\u2212", "U+2212 MINUS SIGN", "'-'")]
    [InlineData("x := 1\ny := x \u00f7 2", "\u00f7", "U+00F7 DIVISION SIGN", "'/'")]
    [InlineData("x := 2 \u00d7 3", "\u00d7", "U+00D7 MULTIPLICATION SIGN", "'*'")]
    [InlineData("f := bucket(2, 5)\nplot(f, out=\u201cp.png\u201d)", "\u201c", "U+201C LEFT DOUBLE QUOTATION MARK", "'\"'")]
    [InlineData("x := 5\ny := x \u2264 3", "\u2264", "U+2264 LESS-THAN OR EQUAL TO", "'<='")]
    public void ALookAlikeCharacterIsNamedWithWhatToTypeInstead(
        string programText, string character, string codePoint, string instead)
    {
        var error = FirstError(programText);

        Assert.Equal($"'{character}' is not a supported character", error.Message);
        Assert.Equal(
            $"'{character}' is U+{codePoint[2..6]} {codePoint[7..]}, which often comes from copied text; "
                + $"the syntax uses {instead} here.",
            error.Hint);
    }

    /// <summary>
    /// The same sentence is used where the character is written inside a name, in place of the one saying only that it is unsupported.
    /// </summary>
    [Fact]
    public void ALookAlikeInsideANameIsNamedTheSameWay()
    {
        var error = FirstError("a\u2260b := 1");

        Assert.Equal("'\u2260' is not a valid name", error.Message);
        Assert.Equal(
            "'\u2260' is U+2260 NOT EQUAL TO, which often comes from copied text; the syntax uses '!=' here.",
            error.Hint);
    }

    /// <summary>
    /// A character that is not a look-alike is not given one, nothing being invented about what was meant.
    /// </summary>
    [Theory]
    [InlineData("x := 1 @ 2")]
    [InlineData("f := bucket(2, @)")]
    public void ACharacterThatIsNotALookAlikeGetsNoSubstitution(string programText)
    {
        var error = FirstError(programText);

        Assert.Equal("'@' is not a supported character", error.Message);
        Assert.DoesNotContain("the syntax uses", error.Hint ?? string.Empty);
    }

    /// <summary>
    /// A hyphenated operator written with spaces around its hyphen is named, where the parser read a subtraction of two names.
    /// </summary>
    [Theory]
    // the shape as the transcription carries it, where the parser stops several tokens later
    [InlineData("g := right - ext ( stair (1 ,1 ,1))", "right-ext")]
    [InlineData("f := bucket(2, 5)\ng := right - ext(f)", "right-ext")]
    [InlineData("f := bucket(2, 5)\ng := left - ext(f)", "left-ext")]
    // one space is enough to split it
    [InlineData("f := bucket(2, 5)\ng := right -ext(f)", "right-ext")]
    [InlineData("f := bucket(2, 5)\ng := right- ext(f)", "right-ext")]
    // one side declared is still the operator, the other name being nothing the program has
    [InlineData("right := 5\ng := right - ext(bucket(2,5))", "right-ext")]
    public void AHyphenatedOperatorSplitBySpacesIsNamed(string programText, string operatorName)
    {
        var error = FirstError(programText);

        Assert.Equal($"'{operatorName}' is written as one word, without spaces around the hyphen", error.Message);
        Assert.Equal(
            "Copying from a PDF often inserts them; the operators are 'left-ext' and 'right-ext'.",
            error.Hint);
    }

    /// <summary>
    /// Two declared names either side of a minus are a subtraction, and stay one.
    /// </summary>
    /// <remarks>
    /// The names of the operator are ordinary names outside it, so the reading is only offered where the program does not have them.
    /// </remarks>
    [Fact]
    public void ASubtractionOfTwoDeclaredNamesIsNoError()
    {
        Assert.Empty(Read("right := 5\next := 2\ng := right - ext").Errors);
    }

    /// <summary>
    /// The property form of <c>assert</c> under a version that does not have it is told so, where it read as a variable named 'is'.
    /// </summary>
    /// <remarks>
    /// 'is' is contextual, so it is not in <see cref="VersionedKeywords"/> and the hint written for a keyword of a later version does not reach it: a program of 1.3 may still name a variable 'is', and saying it is reserved would be wrong.
    /// </remarks>
    [Theory]
    [InlineData("#!syntax version 1.3\nassert(bucket(2,5) is subadditive)", "1.3")]
    [InlineData("#!syntax version 1.0\nassert(bucket(2,5) is not concave)", "1.0")]
    public void ThePropertyFormOfAssertIsNotInAnEarlierVersion(string programText, string version)
    {
        var error = FirstError(programText);

        Assert.Equal($"'assert' has no property form in syntax version {version}", error.Message);
        Assert.Equal(
            "The property form is from version 1.4 on: to use it, declare '#!syntax version 1.4', or later, before any other statement.",
            error.Hint);
    }

    /// <summary>
    /// An option of a plot given a value of the wrong kind is told what its own option takes, rather than that the option does not exist.
    /// </summary>
    /// <remarks>
    /// Each alternative of <c>plotOption</c> is gated on the option name, so a value that does not fit the alternative the name selected fails at the name, which reads as the name being unknown when it is not.
    /// </remarks>
    [Theory]
    // a yes/no option, whose two values are the whole of what it takes
    [InlineData("f := bucket(2, 5)\nplot(f, gui=false)", "'gui' takes \"yes\" or \"no\"")]
    [InlineData("f := bucket(2, 5)\nplot(f, gui=\"No\")", "'gui' takes \"yes\" or \"no\"")]
    [InlineData("f := bucket(2, 5)\nplot(f, grid=\"sometimes\")", "'grid' takes \"yes\" or \"no\"")]
    [InlineData("f := bucket(2, 5)\nplot(f, bg=\"white\")", "'bg' takes \"yes\" or \"no\"")]
    // an interval option given a single bound
    [InlineData("f := bucket(2, 5)\nplot(f, xlim=10)", "'xlim' takes an interval")]
    [InlineData("f := bucket(2, 5)\nplot(f, ylim=\"tall\")", "'ylim' takes an interval")]
    // a string option given an interval
    [InlineData("f := bucket(2, 5)\nplot(f, title=[0, 10])", "'title' takes a string")]
    // the same, on the other plot command, which shares the argument list
    [InlineData("f := bucket(2, 5)\nplotTikz(f, xlim=10)", "'xlim' takes an interval")]
    public void PlotOptionGivenTheWrongKindOfValueIsToldWhatItTakes(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// The interval one carries how an interval is written, the two bounds being what the reader has to supply.
    /// </summary>
    [Fact]
    public void PlotIntervalOptionHintsHowAnIntervalIsWritten()
    {
        var error = FirstError("f := bucket(2, 5)\nplot(f, xlim=10)");

        Assert.Equal("An interval is written between square brackets, as 'xlim=[0, 10]'.", error.Hint);
    }

    [Theory]
    // a constructor, and a function operation, closed too early or carried on too long
    [InlineData("f := bucket(2)", "'bucket' takes 2 arguments")]
    [InlineData("f := stair(1, 2)", "'stair' takes 3 arguments")]
    [InlineData("f := stair(1)", "'stair' takes 3 arguments")]
    [InlineData("f := bucket(2, 5)\ng := hShift(f)", "'hShift' takes 2 arguments")]
    [InlineData("f := bucket(2, 5, 7)", "'bucket' takes 2 arguments")]
    [InlineData("f := delay(1, 2)", "'delay' takes 1 argument")]
    public void WrongNumberOfArgumentsIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// The diagnostic names the scalar operation and gives the number of arguments it takes.
    /// </summary>
    [Theory]
    [InlineData("x := pow(2)", "'pow' takes 2 arguments")]
    [InlineData("x := abs(2, 3)", "'abs' takes 1 argument")]
    public void WrongNumberOfScalarArgumentsIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// What a construct needs is said in its own terms, where the rule being parsed says which construct it is.
    /// </summary>
    [Theory]
    [InlineData("f := bucket(2, 5)\nplot(f, xlim=[1,])", "the interval is missing its right extreme")]
    [InlineData("f := bucket(2, 5)\nplot(f, xlim=[,2])", "the interval is missing its left extreme")]
    [InlineData("f := bucket(2, 5)\nassert(f)", "'assert' takes a comparison between two expressions, or a property check with 'is'")]
    [InlineData("f := bucket(2, 5)\nassert(f is)", "'assert' takes a comparison between two expressions, or a property check with 'is'")]
    [InlineData("x := 1\nplot(x)", "'x' is a number, and 'plot' takes functions")]
    [InlineData("x := 3\ny := step(-3 x(1), 2)", "'x' is a number, and only a function can be sampled")]
    [InlineData("x := 1\ny := x(3)", "'x' is a number, and only a function can be sampled")]
    [InlineData("f := bucket(2, 5)\n)", "a statement cannot start with ')'")]
    [InlineData("f := bucket(2, 5)\nplot(f, out=)", "'out' needs a value")]
    [InlineData("f := bucket(2, 5)\ng := f(3, 4)", "'f' is sampled at one point, so it takes one argument")]
    [InlineData("f := bucket(2, 5)\ng := ((f + 1) (f - 1))", "an operator is missing between the two expressions")]
    [InlineData("assert(1, 2)", "unexpected ',', a comparison or 'is' was expected instead")]
    public void WhatTheConstructNeedsIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// A set of forty-odd tokens is named after the construct it opens, and a set of two or three is spelled, which is where listing still reads.
    /// </summary>
    [Theory]
    // the start set of an expression, which is what most of the grammar expects
    [InlineData("x := ]", "unexpected ']', an expression was expected instead")]
    // the same, reached by a token the parser dropped rather than one it could not use
    [InlineData("x := * 2", "unexpected '*', an expression was expected instead")]
    // and a set small enough to say
    public void WhatWasExpectedIsNamedOrSpelled(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    [Theory]
    [InlineData("x := 1\ny := x ÷ 2", "'÷' is not a supported character")]
    [InlineData("x := 1 @ 2", "'@' is not a supported character")]
    [InlineData("f := bucket(2, @)", "'@' is not a supported character")]
    // the lexer stops at the quote that opens a string it never finds the end of
    [InlineData("f := bucket(2, 5)\nplot(f, out=\"x)", "a string is not closed")]
    public void CharacterTheLexerCannotReadIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(SyntaxErrorInfo.ErrorType.Lexer, error.Type);
        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// Where the line says what the character was being written as, the message says that, and the character it could not read becomes the detail behind it.
    /// </summary>
    [Theory]
    // the character is the whole of what was being named
    [InlineData("@ := 1")]
    // and where it is one character of a name, wherever in it that character stands
    [InlineData("ab@ := 1")]
    [InlineData("@ab := 1")]
    [InlineData("a@b := 1")]
    [InlineData("my@var := 1")]
    public void CharacterWrittenAsANameIsNamedAsOne(string programText)
    {
        var error = FirstError(programText);

        Assert.Equal("'@' is not a valid name", error.Message);
        Assert.Equal("'@' is not a supported character.", error.Hint);
    }

    /// <summary>
    /// A ':=' inside a string is text, not an assignment, so a character before it is not a name being written.
    /// </summary>
    /// <remarks>
    /// The line is read rather than its tokens, the lexer having stopped before making any, so the quotes are what say which ':=' is one.
    /// </remarks>
    [Theory]
    // the only ':=' of the line is inside a string, so the character stands before no assignment
    [InlineData("f := bucket(2, 5)\nplot(f, out=@ + \"a := b\")")]
    // and where there is an assignment, what stands before it is not a name, so the character is not part of one
    [InlineData("f(2) @ := 3")]
    public void CharacterThatIsNotInANameIsNotNamedAsOne(string programText)
    {
        var error = FirstError(programText);

        Assert.Equal("'@' is not a supported character", error.Message);
        Assert.Null(error.Hint);
    }

    /// <summary>
    /// A lexer reports its errors with no offending symbol, passing zero, so the character comes from the input at the position of the error rather than from what it was given.
    /// </summary>
    [Fact]
    public void CharacterTheLexerCannotReadIsTheOneInTheInput()
    {
        var error = FirstError("x := 1 @ 2");

        Assert.Equal("@", error.OffendingText);
    }

    /// <summary>
    /// A line parsed on its own is anchored at the end of the input, where a program is anchored at the end of the line, so the two report what follows a statement the same way.
    /// </summary>
    [Fact]
    public void SomethingAfterTheStatementReadsTheSameOnASingleLine()
    {
        var statement = Assert.Throws<Exceptions.SyntaxErrorException>(() => ReadLine("x := 1 2"));

        Assert.Equal("unexpected '2' after the end of the statement", statement.Error?.Message);
        Assert.Equal("unexpected '2' after the end of the statement", FirstError("x := 1 2").Message);
    }

    /// <summary>
    /// With nothing before it on the line, no statement was read, so nothing can follow one: the error keeps its message rather than say that it does.
    /// </summary>
    [Fact]
    public void TokenOpeningALineIsNotAfterAStatement()
    {
        var statement = Assert.Throws<Exceptions.SyntaxErrorException>(() => ReadLine(")"));

        Assert.DoesNotContain("after the end of the statement", statement.Error?.Message);
    }

    [Theory]
    // a bracket too many, reported as an extraneous token
    [InlineData("f := bucket(2, 5))", "unexpected ')' after the end of the statement")]
    // and a second statement on the same line, reported as a mismatched one
    [InlineData("x := 1 2", "unexpected '2' after the end of the statement")]
    [InlineData("x := 1 = 2", "unexpected '=' after the end of the statement")]
    public void SomethingAfterTheStatementIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    [Theory]
    // an operand still to come
    [InlineData("g := 1 +")]
    [InlineData("f := bucket(2, 5)\ng := f *")]
    // and a bracket still to close, which the parser reports the same way, from the expression
    [InlineData("g := (1 + 2")]
    public void IncompleteExpressionIsNamed(string programText)
    {
        var error = FirstError(programText);

        Assert.Equal("the expression is incomplete", error.Message);
    }

    /// <summary>
    /// A line that opens with a name and an equals sign is an assignment written with the wrong operator, which is one of the few mistypings sure enough to name.
    /// </summary>
    [Theory]
    [InlineData("T4 = 60", "an assignment to 'T4' is written with ':=', not with '='")]
    [InlineData("f := bucket(2, 5)\ng = f + 1", "an assignment to 'g' is written with ':=', not with '='")]
    // where the lines after it give the parser somewhere else to go, it stops at the '=' rather than at the name
    [InlineData("T4 = 60\nA := stair(0, T4, 12)", "an assignment to 'T4' is written with ':=', not with '='")]
    public void AssignmentWrittenWithAnEqualsIsNamed(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// An equals sign after a name is a comparison inside an assertion and an option inside a plot, so neither is read as an assignment.
    /// </summary>
    [Theory]
    [InlineData("f := bucket(2, 5)\nassert(nosuch = 1)", "'nosuch' is not a declared variable")]
    [InlineData("f := bucket(2, 5)\nplot(f, nosuch=\"x\")", "'nosuch' is not an option of a plot")]
    public void AnEqualsElsewhereIsNotAnAssignment(string programText, string expected)
    {
        var error = FirstError(programText);

        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    /// A bracket left out is reported wherever the parser gives up, which is rarely where it was left out, so the count of the line is suggested whatever the message says.
    /// </summary>
    [Fact]
    public void UnbalancedBracketsAreSuggested()
    {
        var error = FirstError("f := bucket(2, 5)\ns := bucket(1, 1)\nb := ( f * s ) comp f) * ( s comp f)");

        Assert.Equal("The brackets of this line are not balanced: 2 opened and 3 closed.", error.Hint);
    }

    /// <summary>
    /// A segment says with a square bracket which of its ends it includes, so <c>](0, 1) 1 (1, 2)[</c> is written with two that do not match and round ones that do.
    /// </summary>
    [Fact]
    public void TheBracketsOfASegmentAreNotCounted()
    {
        Assert.Empty(Read("f := uaf([(0, 0)] ](0, 1) 1 (1, 2)[ [(1, 3)] ](1, 3) 0 (+inf, 3)[)").Errors);
    }

    /// <summary>
    /// A bracket inside a string is text, and one after a comment is not on the line at all.
    /// </summary>
    [Fact]
    public void BracketsInAStringOrACommentAreNotCounted()
    {
        var error = FirstError("f := bucket(2, 5)\nplot(f, out=\"a)b\") ]");

        Assert.DoesNotContain("are not balanced", error.Hint ?? string.Empty);
    }

    [Fact]
    public void EveryErrorCarriesWhatAntlrSaid()
    {
        var program = Read("g := f + 1\nx := 1 = 2\ny := 1 ÷ 2");

        Assert.NotEmpty(program.Errors);
        Assert.All(program.Errors, error => Assert.False(string.IsNullOrEmpty(error.AntlrMessage)));
    }
}
