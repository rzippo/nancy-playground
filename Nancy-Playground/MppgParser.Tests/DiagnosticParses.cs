namespace Unipi.Nancy.Playground.MppgParser.Tests;

/// <summary>
/// The parses that can report the syntax errors of an invalid input, for a test that reads them to run on each.
/// </summary>
/// <remarks>
/// A test that reads errors names its parse, so that a change of default never changes what it checks.
/// </remarks>
public static class DiagnosticParses
{
    /// <summary>The diagnostic parses used to expand a set of test cases.</summary>
    public static readonly DiagnosticParse[] Both = [DiagnosticParse.UntypedReparse, DiagnosticParse.TypedParse];

    /// <summary>
    /// Each parse, as the only argument of a test.
    /// </summary>
    public static TheoryData<DiagnosticParse> Each => new(Both);

    /// <summary>
    /// Each row of <paramref name="rows"/> once for each parse, which is appended as the last argument.
    /// </summary>
    public static IEnumerable<object?[]> Cross(IEnumerable<object?[]> rows)
        => rows.SelectMany(row => Both.Select(parse => row.Append(parse).ToArray()));

    /// <inheritdoc cref="Cross(IEnumerable{object[]})"/>
    public static IEnumerable<object?[]> Cross(IEnumerable<ITheoryDataRow> rows)
        => Cross(rows.Select(row => row.GetData()));
}
