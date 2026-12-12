namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The matchers as a set, rather than one by one: what they recognise must not overlap, none of them may be unreachable, and what they write must read as a fragment.
/// </summary>
/// <remarks>
/// <see cref="UntypedReparseSyntaxErrorMessagesTests"/> pins what each one says.
/// These hold the registry itself, which is what a matcher written with too loose a guard breaks.
/// </remarks>
public class ErrorMatcherTests
{
    /// <summary>
    /// Programs that fail to parse, one per shape met so far, which the checks below are run over.
    /// </summary>
    public static TheoryData<string> Corpus =>
    [
        "f := bucket(1, 2)\ng := f comp ]",
        "f := bucket(1, 2)\nh := bucket(1, 2)\nh2 := f /\\ /\\ h",
        "f := ratency(1, 3)\ng := f\nassert ( f * = g )",
        "1 x := 2",
        "x = := 3",
        "1 x := right - ext(f)",
        "#!syntax version 1.2\n1 floor := 2",
        "assert(1 = 2 + )",
        "x := pow(2, 1 + )",
        "x := 1 div )",
        "x := 1 mod )",
        "y + := 3",
        "f := bucket(1, 2)\n2 * g := f",
        "x := 1\ny x := 3",
        "h := bucket(1, 2)\ng := h comp f ( h + 1 )",
        "h := bucket(1, 2)\nf ( h + 1 ) * ( h - 1 )",
        "f + x comp g",
        "f + 1",
        "f := ratency(1, 2)\ny := vShift(star(bucket(-1 f(0.5))), 1)",
        "f := ratency(1, 2)\nx := 3\nplot(f, xlim = [1, star(+Infinity f(x -))])",
        // something written before the ':=' of an assignment besides the name it assigns to
        "( f := affine(7/4, 2)",
        "n := 0\nn ( := 1",
        // an operator followed by a token that cannot begin its operand
        "x := 1 + )",
        "f := uaf([(0,0)(1+)(1,2)[)",
        // An element ending after its first endpoint.
        "f := uaf([(0,0)",
        // a name that was never declared, in the places an expression can stand
        "g := f + 1",
        "g := f(2)",
        "f",
        "assert( f = 1 )",
        "g := 1 + f",
        // a keyword written where a name belongs, reported at either side of the assignment
        "div := 3",
        // an assignment written with the operator of a comparison
        "T4 = 60",
        "f := bucket(2, 5)\nassert(nosuch = 1)",
        "comp := 3",
        "star := 3",
        "inv := 3",
        "#!syntax version 1.3\nfloor := 3",
        // equality written with two signs, inside an assertion and outside one
        "f := bucket(2, 5)\ng := bucket(2, 5)\nassert(f == g)",
        "assert(1 == 2)",
        // a property assertion: a word that is not a property, and the form itself under a version without it
        "assert(bucket(2,5) is subbadditive)",
        "assert(bucket(2,5) is not subbadditive)",
        "#!syntax version 1.3\nassert(bucket(2,5) is subadditive)",
        "#!syntax version 1.3\nassert(bucket(2,5) is not concave)",
        // an operation of a version later than the one declared, which reads as a name
        "#!syntax version 1.0\na := 1\nprintExpression(a)",
        "#!syntax version 1.2\nx := abs(2)",
        "#!syntax version 1.2\nx := 5 mod 2",
        "#!syntax version 1.2\nx := pow(2, 3)",
        "#!syntax version 1.2\nfloor := 3\nx := floor(2)",
        // a bracket or a separator left out
        "f := bucket(2, 5",
        "f := bucket(2, 5\ng := 1",
        "f := uaf( [(0,0)1(1,1)[ ",
        "f := bucket(2 5)",
        // an argument list closed too early, or carried on too long
        "f := bucket(2)",
        "f := stair(1, 2)",
        "f := bucket(2, 5)\ng := hShift(f)",
        "f := bucket(2, 5, 7)",
        "f := delay(1, 2)",
        "x := pow(2)",
        "f := stair(1)",
        "f := bucket(2, 5)\nplot(f, xlim=[,2])",
        "x := abs(2, 3)",
        // something after a statement that was read whole
        "f := bucket(2, 5))",
        "x := 1 2",
        "x := 1 = 2",
        // an expression that runs out
        "g := 1 +",
        "f := bucket(2, 5)\ng := f *",
        "g := (1 + 2",
        "f := bucket(2, 5)\ng := f comp",
        // characters the lexer cannot read, written as a name and not
        "x := 1\ny := x ÷ 2",
        "x := 1 @ 2",
        "f := bucket(2, @)",
        "@ := 1",
        "ab@ := 1",
        "a@b := 1",
        "a😀b := 1",
        "f := bucket(2, 5)\nplot(f, out=\"x)",
        // a constant of the syntax written with the brackets every other constructor takes
        "f := zero()",
        "f := epsilon()",
        // an operator whose hyphen a copied space split, as a PDF transcription writes it
        "g := right - ext ( stair (1 ,1 ,1))",
        "f := bucket(2, 5)\ng := left - ext(f)",
        // characters that look like ones the syntax uses, which arrive by copying
        "x := 5 \u2212 3",
        "f := bucket(2, 5)\nplot(f, out=\u201cp.png\u201d)",
        "a\u2260b := 1",
        // a token that could not stand where it did, where what was expected is named or spelled
        "x := ]",
        "x := * 2",
        "f := bucket(2, 5)\nplot(f, xlim=[1,])",
        "f := bucket(2, 5)\nassert(f)",
        // a token that could open what was expected, so naming it would read as a contradiction
        "f := bucket(2, 5)\ng := ((f + 1) (f - 1))",
        // shapes met while reviewing, claimed or not, which the checks above hold either way
        "f := bucket(2, 5)\n)",
        "f := bucket(2, 5)\ng := f ]",
        "x := 1\nplot(x)",
        "x := 1\ny := x(3)",
        "f := bucket(2, 5)\nplot(f, out=)",
        "f := bucket(2, 5)\ng := f(3, 4)",
        "assert(1, 2)",
        "f := bucket(2, 5)\nplot(f, nosuch=\"x\")",
        "plot(nosuch)",
        // an option of a plot given a value of a kind it does not take
        "f := bucket(2, 5)\nplot(f, gui=false)",
        "f := bucket(2, 5)\nplot(f, gui=\"No\")",
        "f := bucket(2, 5)\nplot(f, grid=\"sometimes\")",
        "f := bucket(2, 5)\nplot(f, bg=\"white\")",
        "f := bucket(2, 5)\nplot(f, xlim=10)",
        "f := bucket(2, 5)\nplot(f, ylim=\"tall\")",
        "f := bucket(2, 5)\nplot(f, title=[0, 10])",
        "f := bucket(2, 5)\nplotTikz(f, xlim=10)",
        "#!syntax version 9.9",
        "#!syntax version 0.9",
        "#!syntax version banana"
    ];

    /// <summary>
    /// The corpus once for each parse, since each matcher reads the errors of both.
    /// </summary>
    public static IEnumerable<object?[]> CorpusForEachParse => DiagnosticParses.Cross(Corpus);

    private static IEnumerable<SyntaxErrorInfo> ReportsOf(string programText, DiagnosticParse diagnostics)
        => Program.FromText(programText, null, diagnostics: diagnostics).Errors;

    private static IEnumerable<ParseError> ErrorsOf(string programText, DiagnosticParse diagnostics)
        => ReportsOf(programText, diagnostics)
            .Select(error => error.Source)
            .OfType<ParseError>();

    private static IReadOnlyList<string> MatchersRecognising(ParseError error) => error switch
    {
        ParserError parserError => SyntaxErrorMessages.ParserMatchers
            .Where(matcher => matcher.Recognises(parserError))
            .Select(matcher => matcher.Name)
            .ToList(),
        LexerError lexerError => SyntaxErrorMessages.LexerMatchers
            .Where(matcher => matcher.Recognises(lexerError))
            .Select(matcher => matcher.Name)
            .ToList(),
        _ => []
    };

    /// <summary>
    /// Two matchers recognising one error is a defect: which of them answers would then depend on the order of the registry, and the one that wins is not necessarily the one that understands it.
    /// </summary>
    [Theory]
    [MemberData(nameof(CorpusForEachParse))]
    public void AtMostOneMatcherRecognisesAnError(string programText, DiagnosticParse diagnostics)
    {
        foreach (var error in ErrorsOf(programText, diagnostics))
        {
            var claiming = MatchersRecognising(error);

            Assert.True(
                claiming.Count <= 1,
                $"'{programText}' at line {error.Position.Line}:{error.Position.Column} is recognised by "
                    + $"{claiming.Count} matchers: {string.Join(", ", claiming)}");
        }
    }

    /// <summary>
    /// A matcher nothing reaches is one whose guard is wrong, or whose case the parser no longer reports that way.
    /// </summary>
    [Fact]
    public void EveryMatcherRecognisesSomethingInTheCorpus()
    {
        var reached = Corpus
            .SelectMany(row => DiagnosticParses.Both.SelectMany(parse => ErrorsOf(row.Data, parse)))
            .SelectMany(MatchersRecognising)
            .ToHashSet();

        // the naming is a stage of its own, reached where no matcher recognised the error
        foreach (var report in Corpus.SelectMany(row => DiagnosticParses.Both.SelectMany(parse => ReportsOf(row.Data, parse))))
        {
            if (report.RewrittenBy is { } name)
                reached.Add(name);
        }

        var declared = SyntaxErrorMessages.ParserMatchers.Select(matcher => matcher.Name)
            .Concat(SyntaxErrorMessages.LexerMatchers.Select(matcher => matcher.Name))
            .Append(SyntaxErrorMessages.ExpectedInWords.Name);

        Assert.All(declared, name => Assert.Contains(name, reached));
    }

    /// <summary>
    /// The message is printed after the position, so it is a fragment: no capital opening it, no period closing it.
    /// The hint is the sentence.
    /// </summary>
    /// <remarks>
    /// Held of every message rather than of the rewritten ones alone, the ones the playground raises itself having been sentences for as long as nothing looked.
    /// </remarks>
    [Theory]
    [MemberData(nameof(CorpusForEachParse))]
    public void EveryMessageIsAFragment(string programText, DiagnosticParse diagnostics)
    {
        Assert.All(ReportsOf(programText, diagnostics), error =>
        {
            Assert.False(char.IsUpper(error.Message[0]), $"'{error.Message}' opens with a capital");
            Assert.False(error.Message.EndsWith('.'), $"'{error.Message}' closes with a period");
        });
    }

    /// <summary>
    /// A hint is the sentence the message is not, so it is written as one.
    /// </summary>
    [Theory]
    [MemberData(nameof(CorpusForEachParse))]
    public void EveryHintIsASentence(string programText, DiagnosticParse diagnostics)
    {
        var hinted = ReportsOf(programText, diagnostics).Where(error => error.Hint is not null);

        Assert.All(hinted, error =>
        {
            // a sentence whose subject is a quoted token opens with it, spelled as the script spells it
            Assert.True(
                error.Hint![0] == '\'' || char.IsUpper(error.Hint[0]),
                $"'{error.Hint}' opens with neither a capital nor a quoted token");
            Assert.EndsWith(".", error.Hint);
        });
    }

    /// <summary>
    /// A rewritten message names what recognised it, so that a report can be traced back to a matcher, and one that was not rewritten names nothing.
    /// </summary>
    [Theory]
    [MemberData(nameof(DiagnosticParses.Each), MemberType = typeof(DiagnosticParses))]
    public void OnlyARewrittenMessageNamesItsMatcher(DiagnosticParse diagnostics)
    {
        var rewritten = Assert.Single(ReportsOf("g := f + 1", diagnostics));
        Assert.Equal("unknown variable", rewritten.RewrittenBy);

        var error = Assert.IsAssignableFrom<ParseError>(rewritten.Source);
        var kept = SyntaxErrorInfo.From(error, rewrite: false);
        Assert.Null(kept.RewrittenBy);
    }

    /// <summary>Checks that an unmatched error keeps its message with rewriting enabled.</summary>
    [Fact]
    public void WhatIsNotRecognisedKeepsItsMessage()
    {
        var error = new ParserError(new SourcePosition(1, 0, null, null), new ErrorTokens(null, null, null),
            ParsedRule.None, ExpectedTokens.None, null, ParserError.NoVariables, "unrecognised input");

        var kept = SyntaxErrorInfo.From(error);

        Assert.Null(kept.RewrittenBy);
        Assert.Equal(error.DefaultMessage, kept.Message);
    }
}
