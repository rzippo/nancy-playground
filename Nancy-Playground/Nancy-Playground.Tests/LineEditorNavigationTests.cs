using Spectre.Console;
using Spectre.Console.Testing;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// The alternatives <see cref="LineEditorNavigation"/> leaves open, each pinned by the cursor position and
/// the screen the editor leaves behind.
/// </summary>
/// <remarks>
/// The editor returns when its input is exhausted, so a test pushes keys without ENTER and reads the
/// output, which is the state after the last key.
/// </remarks>
public class LineEditorNavigationTests
{
    private const int Width = 80;

    // "> " + 200 characters is 202 columns, three rows: ends at row 2, column 42.
    private static readonly string LongLine = new('x', 200);

    private static TerminalScreen ScreenAfter(LineEditorNavigation navigation, Action<TestConsoleInput> keys)
    {
        var testConsole = new TestConsole();
        testConsole.Profile.Width = Width;
        keys(testConsole.Input);
        var editor = new LineEditor(console: testConsole, navigation: navigation);
        editor.ReadLine();

        var screen = new TerminalScreen(Width, 24);
        screen.Feed(testConsole.Output);
        return screen;
    }

    [Fact]
    public void HomeLogicalGoesToTheLogicalStart()
    {
        var screen = ScreenAfter(new LineEditorNavigation(HomeEnd: HomeEndBehavior.Logical), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.Home);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(2, screen.CursorColumn);
    }

    [Fact]
    public void EndLogicalGoesToTheLogicalEnd()
    {
        var screen = ScreenAfter(new LineEditorNavigation(HomeEnd: HomeEndBehavior.Logical), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.Home);
            input.PushEditingKey(ConsoleKey.End);
        });

        Assert.Equal(2, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    [Fact]
    public void HomeVisualGoesToTheStartOfTheRow()
    {
        var screen = ScreenAfter(new LineEditorNavigation(HomeEnd: HomeEndBehavior.Visual), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.Home);
        });

        Assert.Equal(2, screen.CursorRow);
        Assert.Equal(0, screen.CursorColumn);
    }

    [Fact]
    public void HomeVisualFromTheRowStartGoesToTheLogicalStart()
    {
        var screen = ScreenAfter(new LineEditorNavigation(HomeEnd: HomeEndBehavior.Visual), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.Home);
            input.PushEditingKey(ConsoleKey.Home);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(2, screen.CursorColumn);
    }

    [Fact]
    public void EndVisualGoesToTheEndOfTheRow()
    {
        var screen = ScreenAfter(new LineEditorNavigation(HomeEnd: HomeEndBehavior.Visual), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.Home);
            input.PushEditingKey(ConsoleKey.Home);
            input.PushEditingKey(ConsoleKey.End);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(79, screen.CursorColumn);
    }

    [Fact]
    public void EndVisualFromTheRowEndGoesToTheLogicalEnd()
    {
        var screen = ScreenAfter(new LineEditorNavigation(HomeEnd: HomeEndBehavior.Visual), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.Home);
            input.PushEditingKey(ConsoleKey.Home);
            input.PushEditingKey(ConsoleKey.End);
            input.PushEditingKey(ConsoleKey.End);
        });

        Assert.Equal(2, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    [Fact]
    public void UpVisualRowsMovesARow()
    {
        var screen = ScreenAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRows), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.UpArrow);
        });

        Assert.Equal(1, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    [Fact]
    public void UpVisualRowsAtTheFirstRowStays()
    {
        var screen = ScreenAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRows), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.UpArrow);
            input.PushEditingKey(ConsoleKey.UpArrow);
            input.PushEditingKey(ConsoleKey.UpArrow);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    [Fact]
    public void DownVisualRowsMovesARow()
    {
        var screen = ScreenAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRows), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.UpArrow);
            input.PushEditingKey(ConsoleKey.DownArrow);
        });

        Assert.Equal(2, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    [Fact]
    public void EscapeIgnoredLeavesTheLine()
    {
        var screen = ScreenAfter(new LineEditorNavigation(Escape: EscapeBehavior.Ignore), input =>
        {
            input.PushTypedText("abc");
            input.PushEditingKey(ConsoleKey.Escape);
            input.PushEditingKey(ConsoleKey.Escape);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(5, screen.CursorColumn);
    }

    [Fact]
    public void DoubleEscapeClearsTheLine()
    {
        var screen = ScreenAfter(new LineEditorNavigation(Escape: EscapeBehavior.ClearLineOnDoubleEscape), input =>
        {
            input.PushTypedText("abc");
            input.PushEditingKey(ConsoleKey.Escape);
            input.PushEditingKey(ConsoleKey.Escape);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(2, screen.CursorColumn);
    }

    [Fact]
    public void UpHistoryRecallsHistoryAtAnyRow()
    {
        var screen = RecallAfter(new LineEditorNavigation(UpDown: UpDownBehavior.History), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.UpArrow);
        });

        Assert.Equal("> echo one", screen.Rows.Last(row => row.Length > 0));
    }

    [Fact]
    public void UpVisualRowsThenHistoryMovesRowsThenRecalls()
    {
        var screen = RecallAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRowsThenHistory), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.UpArrow);
            input.PushEditingKey(ConsoleKey.UpArrow);
            input.PushEditingKey(ConsoleKey.UpArrow);
        });

        Assert.Equal("> echo one", screen.Rows.Last(row => row.Length > 0));
    }

    [Fact]
    public void DownVisualRowsAtTheLastRowStays()
    {
        var screen = ScreenAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRows), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.DownArrow);
            input.PushEditingKey(ConsoleKey.DownArrow);
        });

        Assert.Equal(2, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    /// <summary>
    /// With no history to move on to, recalling the next entry leaves an empty line, which is a single row.
    /// </summary>
    /// <remarks>
    /// The recalled line sits a row below the one <see cref="RecallAfter"/> ran into history, so the rows
    /// here are the ones of <see cref="UpVisualRowsThenHistoryMovesRowsThenRecalls"/> plus one.
    /// </remarks>
    [Fact]
    public void DownVisualRowsThenHistoryAtTheLastRowRecalls()
    {
        var screen = RecallAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRowsThenHistory), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.DownArrow);
        });

        Assert.Equal(1, screen.CursorRow);
        Assert.Equal(2, screen.CursorColumn);
        Assert.DoesNotContain("xxx", string.Concat(screen.Rows.Skip(1)));
    }

    /// <summary>
    /// With the same navigation, UP moves a row rather than recalling, which is what separates the two.
    /// </summary>
    [Fact]
    public void DownVisualRowsThenHistoryAboveTheLastRowMovesARow()
    {
        var screen = RecallAfter(new LineEditorNavigation(UpDown: UpDownBehavior.VisualRowsThenHistory), input =>
        {
            input.PushTypedText(LongLine);
            input.PushEditingKey(ConsoleKey.UpArrow);
            input.PushEditingKey(ConsoleKey.DownArrow);
        });

        Assert.Equal(3, screen.CursorRow);
        Assert.Equal(42, screen.CursorColumn);
    }

    [Fact]
    public void ASingleEscapeDoesNotClearTheLine()
    {
        var screen = ScreenAfter(new LineEditorNavigation(Escape: EscapeBehavior.ClearLineOnDoubleEscape), input =>
        {
            input.PushTypedText("abc");
            input.PushEditingKey(ConsoleKey.Escape);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(5, screen.CursorColumn);
    }

    /// <summary>
    /// Only two ESC in a row clear: a key between them ends the pair.
    /// </summary>
    [Fact]
    public void AKeyBetweenTwoEscapesDoesNotClearTheLine()
    {
        var screen = ScreenAfter(new LineEditorNavigation(Escape: EscapeBehavior.ClearLineOnDoubleEscape), input =>
        {
            input.PushTypedText("abc");
            input.PushEditingKey(ConsoleKey.Escape);
            input.PushTypedText("x");
            input.PushEditingKey(ConsoleKey.Escape);
        });

        Assert.Equal(0, screen.CursorRow);
        Assert.Equal(6, screen.CursorColumn);
    }

    /// <summary>
    /// A line that fills its last row exactly is repainted over its own rows and no others, so what was
    /// on the screen before the prompt survives.
    /// </summary>
    /// <remarks>
    /// A terminal defers the wrap, so filling a row leaves the cursor in that row rather than the next.
    /// A repaint that counted the row as already turned would move one row too far up and erase from
    /// there, taking the line above the prompt with it. Only a fixture with something above the prompt
    /// can see this, the move up being clamped at the top of the screen.
    /// </remarks>
    [Theory]
    // one character past the point where "> " and the line fill one row exactly, and two: the repaint
    // that carries the damage is the one after the row was filled, so the fill has to be typed through
    [InlineData(Width - 1)]
    [InlineData(Width * 2 - 1)]
    public void ALineFillingItsRowExactlyDoesNotEraseWhatIsAboveThePrompt(int length)
    {
        var screen = RecallAfter(new LineEditorNavigation(), input =>
            input.PushTypedText(new string('x', length)));

        Assert.Equal("> echo one", screen.Rows[0]);
        Assert.Equal($"> {new string('x', Math.Min(length, Width - 2))}", screen.Rows[1]);
    }

    /// <summary>
    /// Runs a line into history, then runs the keys on a fresh long line, and returns the screen.
    /// </summary>
    private static TerminalScreen RecallAfter(LineEditorNavigation navigation, Action<TestConsoleInput> keys)
    {
        var testConsole = new TestConsole();
        testConsole.Profile.Width = Width;
        var editor = new LineEditor(console: testConsole, navigation: navigation);

        testConsole.Input.PushTypedLine("echo one");
        editor.ReadLine();

        keys(testConsole.Input);
        editor.ReadLine();

        var screen = new TerminalScreen(Width, 24);
        screen.Feed(testConsole.Output);
        return screen;
    }
}
