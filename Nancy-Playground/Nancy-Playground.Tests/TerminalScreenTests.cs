namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// Pins the terminal behaviour the line editor's tests depend on: carriage return, line feed, wrap,
/// backspace, tab and scroll.
/// </summary>
public class TerminalScreenTests
{
    [Fact]
    public void CarriageReturnOverwritesTheRow()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("abc\rX");

        Assert.Equal("Xbc", screen.Rows[0]);
    }

    [Fact]
    public void LineFeedMovesToTheNextRow()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("a\nb");

        Assert.Equal(["a", "b"], screen.Rows.Take(2));
    }

    [Fact]
    public void ALineWiderThanTheScreenWraps()
    {
        var screen = new TerminalScreen(3, 3);

        screen.Feed("abcd");

        Assert.Equal(["abc", "d"], screen.Rows.Take(2));
    }

    [Fact]
    public void BackspaceMovesBackAndIsOverwritten()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("ab\bc");

        Assert.Equal("ac", screen.Rows[0]);
    }

    [Fact]
    public void TabMovesToTheNextTabStop()
    {
        var screen = new TerminalScreen(20, 3);

        screen.Feed("a\tb");

        Assert.Equal("a       b", screen.Rows[0]);
    }

    [Fact]
    public void FillingTheScreenScrolls()
    {
        var screen = new TerminalScreen(10, 2);

        screen.Feed("a\nb\nc");

        Assert.Equal(["b", "c"], screen.Rows);
    }

    [Fact]
    public void CursorUpMovesTheCursorBackKeepingTheColumn()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("a\nb\u001b[1AX");

        Assert.Equal(["aX", "b"], screen.Rows.Take(2));
    }

    [Fact]
    public void CursorForwardMovesWithinTheRow()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("\u001b[3CX");

        Assert.Equal("   X", screen.Rows[0]);
    }

    [Fact]
    public void EraseDisplayClearsFromTheCursorDown()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("abc\ndef\u001b[1A\r\u001b[J");

        Assert.Equal(["", "", ""], screen.Rows);
    }

    [Fact]
    public void TheCursorStartsAtTheOrigin()
    {
        var screen = new TerminalScreen(10, 3);

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(0, screen.CursorColumn);
    }

    [Fact]
    public void TheCursorFollowsWrittenCharacters()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("abc");

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(3, screen.CursorColumn);
    }

    [Fact]
    public void TheCursorFollowsCarriageReturnAndControlSequences()
    {
        var screen = new TerminalScreen(10, 3);

        screen.Feed("abc\r\u001b[2C\u001b[1B");

        Assert.Equal(1, screen.CursorRow);
        Assert.Equal(2, screen.CursorColumn);
    }
}
