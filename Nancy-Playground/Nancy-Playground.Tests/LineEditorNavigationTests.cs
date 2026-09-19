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
