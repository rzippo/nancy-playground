namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// Checks <see cref="TerminalScreen"/> against a terminal, rather than against a second reading of the
/// rules it was written from, by running the same sequence through tmux and comparing the two screens.
/// </summary>
/// <remarks>
/// <para>
/// These are the cases a model of a terminal is most likely to get wrong, the margin above all: a
/// terminal defers the wrap, leaving the cursor in the last column until the next character is written,
/// where a model that wraps as the column is filled is a row ahead of it from there on.
/// </para>
/// <para>
/// The oracle needs tmux, so these are skipped where it is absent, which includes Windows. The behaviour
/// pinned here is that of a terminal that implements <c>xenl</c>, which is every terminal the CLI is used
/// from on Unix; see the notes in <c>todos.md</c> for what Windows does.
/// </para>
/// </remarks>
public class TerminalScreenOracleTests
{
    public static bool TmuxIsAvailable => TmuxTerminal.IsAvailable;

    private const string SkipReason = "The oracle needs tmux, which this machine has not got.";

    private const int Width = 10;
    private const int Height = 6;

    /// <summary>
    /// The sequences run through both, named so that a failure says which one disagreed.
    /// </summary>
    /// <remarks>
    /// <c>\n</c> reaches the terminal through a terminal device, which turns it into a carriage return and
    /// a line feed, and so returns to the first column, as it does for the CLI itself.
    /// </remarks>
    public static List<(string name, string sequence)> Sequences =
    [
        ("a short line", "abc"),
        ("a carriage return over a row", "abcdefghij\rXY"),
        ("a line past the margin", "abcdefghijk"),
        ("a line filling a row exactly", "abcdefghij"),
        ("a row filled exactly, then a character", "abcdefghijk"),
        ("a row filled exactly, then a carriage return", "abcdefghij\r"),
        ("a row filled exactly, then a character after a carriage return", "abcdefghij\rZ"),
        ("a row filled exactly, then cursor up", "abcdefghij\u001b[1A"),
        ("a row filled exactly, then cursor down", "abcdefghij\u001b[1B"),
        ("a row filled exactly, then cursor forward", "abcdefghij\u001b[1C"),
        ("a row filled exactly, then cursor back", "abcdefghij\u001b[1D"),
        ("a row filled exactly, then erase to the end of the screen", "abcdefghij\u001b[J"),
        ("a row filled exactly, then a line feed", "abcdefghij\n"),
        ("two rows filled exactly", "abcdefghijklmnopqrst"),
        ("two rows filled exactly, then a carriage return", "abcdefghijklmnopqrst\r"),
        ("erase to the end of the screen", "abcdef\nghi\u001b[1A\r\u001b[J"),
        ("a cursor move past the margin", "ab\u001b[40CX"),
        ("a scroll past the last row", "a\nb\nc\nd\ne\nf\ng\nh"),
        // the repaint the line editor writes for a line that fills its rows exactly: it moves to the
        // first row of the previous paint, clears from there down and writes the line again
        ("the editor's repaint of an exactly filled line", "abcdefghijklmnopqrst\u001b[1A\r\u001b[J> xy"),
        ("the editor's repaint of a line past the margin", "abcdefghijklmnopqrstu\u001b[2A\r\u001b[J> xy"),
    ];

    public static IEnumerable<object[]> SequenceTestCases =>
        Sequences.Select(sequence => new object[] { sequence.name, sequence.sequence });

    [Theory(Skip = SkipReason, SkipUnless = nameof(TmuxIsAvailable))]
    [MemberData(nameof(SequenceTestCases))]
    public void TheScreenMatchesATerminal(string name, string sequence)
    {
        var terminal = TmuxTerminal.Run(sequence, Width, Height);

        var screen = new TerminalScreen(Width, Height);
        screen.Feed(sequence);
        var modelled = new TerminalState(
            TmuxTerminal.Trimmed(screen.Rows),
            screen.CursorColumn,
            screen.CursorRow);

        Assert.True(
            terminal == modelled,
            $"On {name}, the terminal made {terminal} and TerminalScreen made {modelled}.");
    }

    /// <summary>
    /// The one rule the rest turns on, stated on its own so that a failure of it is unmistakable: filling
    /// a row leaves the cursor on that row, and only the next character moves it on.
    /// </summary>
    [Fact(Skip = SkipReason, SkipUnless = nameof(TmuxIsAvailable))]
    public void FillingARowLeavesTheCursorOnIt()
    {
        var terminal = TmuxTerminal.Run(new string('x', Width), Width, Height);

        Assert.Equal(0, terminal.CursorRow);
        Assert.Equal(Width, terminal.CursorColumn);
    }
}
