using System.Text;
using CliWrap.Buffered;

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// What a terminal made of a sequence of writes: its rows and where it left the cursor.
/// </summary>
/// <param name="Rows">The rows of the screen, trailing blanks trimmed, trailing empty rows dropped.</param>
/// <param name="CursorColumn">
/// The column the cursor is on, counted from zero, which is the width when a wrap is pending.
/// </param>
/// <param name="CursorRow">The row the cursor is on, counted from zero.</param>
internal readonly record struct TerminalState(
    IReadOnlyList<string> Rows,
    int CursorColumn,
    int CursorRow)
{
    // the generated equality compares Rows by reference, every list here being a fresh one
    public bool Equals(TerminalState other)
        => CursorColumn == other.CursorColumn
           && CursorRow == other.CursorRow
           && Rows.SequenceEqual(other.Rows);

    public override int GetHashCode()
        => HashCode.Combine(CursorColumn, CursorRow, Rows.Count);

    public override string ToString()
        => $"cursor ({CursorColumn}, {CursorRow}), rows [{string.Join(" | ", Rows)}]";
}

/// <summary>
/// Runs a sequence of writes through tmux and reads back the screen it produced, so that a test can check
/// <see cref="TerminalScreen"/> against a terminal rather than against a second reading of the same rules.
/// </summary>
/// <remarks>
/// tmux is a terminal emulator, not a model of one: what it does with a sequence is what a terminal does
/// with it. It runs on its own socket and with no configuration file, so the session it opens is
/// unaffected by, and invisible to, whatever tmux the developer is running.
/// </remarks>
internal static class TmuxTerminal
{
    /// <summary>
    /// Whether the oracle can run at all, tmux being a Unix program and absent from most Windows machines.
    /// </summary>
    public static bool IsAvailable { get; } = FindTmux() is not null;

    private static string? FindTmux()
    {
        if (OperatingSystem.IsWindows())
            return null;

        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        return paths
            .Select(directory => Path.Combine(directory, "tmux"))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Writes <paramref name="sequence"/> into a pane of the given size and reads back what it looks like.
    /// </summary>
    /// <remarks>
    /// The sequence is written by a program inside the pane, rather than pushed in with 'send-keys', so
    /// that it reaches the terminal as the line editor's own writes would, through a terminal device.
    /// </remarks>
    public static TerminalState Run(string sequence, int width, int height)
    {
        var socket = $"nancy-oracle-{Guid.NewGuid():N}";
        var sequenceFile = Path.Combine(Path.GetTempPath(), $"{socket}.bin");
        File.WriteAllBytes(sequenceFile, Encoding.UTF8.GetBytes(sequence));

        try
        {
            // '$0' carries the path, so that no quoting of it is needed inside the shell command
            Tmux(socket,
                "new-session", "-d", "-x", width.ToString(), "-y", height.ToString(),
                "--", "sh", "-c", "cat -- \"$0\"; sleep 30", sequenceFile);

            var rows = SettledRows(socket);
            var cursor = Tmux(socket, "display-message", "-p", "#{cursor_x},#{cursor_y}")
                .Trim()
                .Split(',');

            return new TerminalState(rows, int.Parse(cursor[0]), int.Parse(cursor[1]));
        }
        finally
        {
            try
            {
                Tmux(socket, "kill-server");
            }
            catch (Exception)
            {
                // the server exits with the session, and a test failing on the teardown of its oracle
                // would say nothing about the code under test
            }

            File.Delete(sequenceFile);
        }
    }

    /// <summary>
    /// The screen once it stops changing, the writes inside the pane not being finished when the session
    /// is created.
    /// </summary>
    private static IReadOnlyList<string> SettledRows(string socket)
    {
        var previous = Capture(socket);
        for (var attempt = 0; attempt < 30; attempt++)
        {
            Thread.Sleep(100);
            var current = Capture(socket);
            if (current.SequenceEqual(previous))
                return current;

            previous = current;
        }

        throw new TimeoutException("The tmux pane kept changing, so its screen could not be read.");
    }

    private static IReadOnlyList<string> Capture(string socket)
        => Trimmed(Tmux(socket, "capture-pane", "-p").Split('\n'));

    /// <summary>
    /// Trailing blanks trimmed off every row, and trailing empty rows dropped, which is how
    /// <c>capture-pane</c> reports a screen and how <see cref="TerminalScreen.Rows"/> is compared to it.
    /// </summary>
    public static IReadOnlyList<string> Trimmed(IEnumerable<string> rows)
    {
        var trimmed = rows.Select(row => row.TrimEnd()).ToList();
        while (trimmed.Count > 0 && trimmed[^1].Length == 0)
            trimmed.RemoveAt(trimmed.Count - 1);

        return trimmed;
    }

    private static string Tmux(string socket, params string[] arguments)
    {
        var result = CliWrap.Cli.Wrap("tmux")
            .WithArguments(["-L", socket, "-f", "/dev/null", .. arguments])
            .WithValidation(CliWrap.CommandResultValidation.None)
            .ExecuteBufferedAsync(Encoding.UTF8, Encoding.UTF8)
            .GetAwaiter()
            .GetResult();

        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"tmux {string.Join(" ", arguments)} failed with {result.ExitCode}: {result.StandardError}");

        return result.StandardOutput;
    }
}
