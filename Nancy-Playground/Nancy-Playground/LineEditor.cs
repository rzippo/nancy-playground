using System.Text;
using Spectre.Console;

namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Handles user input, with a navigable history of previous commands.
/// Uses IAnsiConsole for I/O so it can be tested with Spectre's TestConsole.
/// </summary>
public class LineEditor : ILineReader
{
    private readonly IAnsiConsole _console;

    /// <summary>
    /// History of entered commands.
    /// </summary>
    private readonly List<string> _history = new List<string>();
    /// <summary>
    /// Current index in the history for navigation.
    /// </summary>
    private int _historyIndex = -1;

    /// <summary>
    /// List of keywords for autocomplete.
    /// </summary>
    private readonly List<string> _keywords = [];
    /// <summary>
    /// Contextual keywords for autocomplete.
    /// </summary>
    private readonly List<ContextualKeywords> _contextualKeywords = [];
    /// <summary>
    /// List of session keywords for autocomplete.
    /// </summary>
    private readonly List<string> _sessionKeywords = [];

    /// <summary>
    /// The cursor and navigation behaviour chosen for this editor.
    /// </summary>
    private readonly LineEditorNavigation _navigation;

    /// <summary>
    /// An editor with no keyword to complete, writing to <paramref name="console"/> or to the default one.
    /// </summary>
    public LineEditor(IAnsiConsole? console = null, LineEditorNavigation? navigation = null)
    {
        _console = console ?? AnsiConsole.Console;
        _navigation = navigation ?? new LineEditorNavigation();
    }

    /// <summary>
    /// An editor completing <paramref name="keywords"/>, and <paramref name="contextualKeywords"/> where the line enables them.
    /// </summary>
    public LineEditor(
        IEnumerable<string> keywords,
        IEnumerable<ContextualKeywords>? contextualKeywords = null,
        IAnsiConsole? console = null,
        LineEditorNavigation? navigation = null)
    {
        _console = console ?? AnsiConsole.Console;
        _navigation = navigation ?? new LineEditorNavigation();
        _keywords.AddRange(keywords.Distinct());
        if (contextualKeywords != null)
            _contextualKeywords.AddRange(contextualKeywords.Distinct());
    }

    /// <summary>
    /// Replace the current keyword list with the given sequence.
    /// </summary>
    public void SetKeywords(IEnumerable<string> keywords)
    {
        _keywords.Clear();
        _keywords.AddRange(keywords.Distinct());
    }

    /// <summary>
    /// Replace the current contextual keyword list with the given sequence.
    /// </summary>
    public void SetContextualKeywords(IEnumerable<ContextualKeywords> contextualKeywords)
    {
        _contextualKeywords.Clear();
        _contextualKeywords.AddRange(contextualKeywords.Distinct());
    }

    /// <summary>
    /// Add a single keyword to the autocomplete list.
    /// </summary>
    public void AddKeyword(string keyword)
    {
        if (!string.IsNullOrEmpty(keyword) && !_keywords.Contains(keyword))
            _keywords.Add(keyword);
    }

    /// <summary>
    /// Add contextual keywords to the autocomplete list.
    /// </summary>
    public void AddContextualKeywords(ContextualKeywords contextualKeywords)
    {
        _contextualKeywords.Add(contextualKeywords);
    }

    /// <summary>
    /// Add multiple keywords to the autocomplete list.
    /// </summary>
    public void AddKeywords(IEnumerable<string> keywords)
    {
        foreach (var k in keywords)
        {
            if (!string.IsNullOrEmpty(k) && !_keywords.Contains(k))
                _keywords.Add(k);
        }
    }

    /// <summary>
    /// Add multiple contextual keywords to the autocomplete list.
    /// </summary>
    public void AddContextualKeywords(IEnumerable<ContextualKeywords> contextualKeywords)
    {
        foreach (var ck in contextualKeywords)
            _contextualKeywords.Add(ck);
    }

    /// <summary>
    /// Replace the current session keyword list with the given sequence.
    /// </summary>
    public void SetSessionKeywords(IEnumerable<string> sessionKeywords)
    {
        _sessionKeywords.Clear();
        _sessionKeywords.AddRange(sessionKeywords.Distinct());
    }

    /// <summary>
    /// Reads a line from the console with command history support.
    /// Supports Up/Down arrow, Left/Right, Home/End, Backspace/Delete,
    /// Ctrl+Left/Ctrl+Right, Tab autocomplete.
    /// Uses carriage-return-based line editing — no absolute cursor positioning.
    /// </summary>
    /// <returns>The line that was read, or <c>null</c> if the input ended (EOF).</returns>
    public string? ReadLine()
    {
        var buffer = new StringBuilder();
        int cursor = 0;

        const string linePreamble = "> ";

        // A line wider than the terminal wraps, so the repaint tracks the offset the cursor is at rather
        // than assuming the whole line is one row.
        int width = Math.Max(1, _console.Profile.Width);
        int renderedCursorOffset = 0;
        bool previousKeyWasEscape = false;

        List<string> completionMatches = [];
        int completionIndex = -1;
        int completionWordStart = 0;
        int completionWordLength = 0;

        Render();

        while (true)
        {
            ConsoleKeyInfo? nullableKey;
            try
            {
                nullableKey = _console.Input.ReadKey(intercept: true);
            }
            catch (InvalidOperationException)
            {
                // no more input available (redirected stdin, or exhausted test input)
                return null;
            }
            if (nullableKey == null)
                return null;

            var keyInfo = nullableKey.Value;

            var wasEscape = previousKeyWasEscape;
            previousKeyWasEscape = keyInfo.Key == ConsoleKey.Escape;

            bool ctrl = (keyInfo.Modifiers & ConsoleModifiers.Control) != 0;
            bool isTab = keyInfo.Key == ConsoleKey.Tab;

            if (!isTab)
            {
                completionMatches = [];
                completionIndex = -1;
            }

            switch (keyInfo.Key)
            {
                case ConsoleKey.Escape:
                    if (_navigation.Escape == EscapeBehavior.ClearLineOnDoubleEscape && wasEscape)
                    {
                        buffer.Clear();
                        cursor = 0;
                        Render();
                    }
                    break;

                case ConsoleKey.Enter:
                    GoToEndOfLine();
                    RawWrite(Environment.NewLine);
                    Flush();

                    string line = buffer.ToString();

                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        _history.Add(line);
                        _historyIndex = _history.Count;
                    }

                    return line;

                case ConsoleKey.Backspace:
                    if (cursor > 0)
                    {
                        buffer.Remove(cursor - 1, 1);
                        cursor--;
                        Render();
                    }
                    break;

                case ConsoleKey.Delete:
                    if (cursor < buffer.Length)
                    {
                        buffer.Remove(cursor, 1);
                        Render();
                    }
                    break;

                case ConsoleKey.LeftArrow:
                    if (ctrl)
                    {
                        int newPos = FindPreviousWordStart(cursor);
                        if (newPos != cursor)
                        {
                            cursor = newPos;
                            SetCursor();
                        }
                    }
                    else
                    {
                        if (cursor > 0)
                        {
                            cursor--;
                            SetCursor();
                        }
                    }
                    break;

                case ConsoleKey.RightArrow:
                    if (ctrl)
                    {
                        int newPos = FindNextWordEnd(cursor);
                        if (newPos != cursor)
                        {
                            cursor = newPos;
                            SetCursor();
                        }
                    }
                    else
                    {
                        if (cursor < buffer.Length)
                        {
                            cursor++;
                            SetCursor();
                        }
                    }
                    break;

                case ConsoleKey.Home:
                    cursor = _navigation.HomeEnd == HomeEndBehavior.Visual ? VisualHome(cursor) : 0;
                    SetCursor();
                    break;

                case ConsoleKey.End:
                    cursor = _navigation.HomeEnd == HomeEndBehavior.Visual ? VisualEnd(cursor) : buffer.Length;
                    SetCursor();
                    break;

                case ConsoleKey.UpArrow:
                    if (_navigation.UpDown == UpDownBehavior.History)
                        RecallPreviousHistory();
                    else if (Row(linePreamble.Length + cursor) > 0)
                    {
                        cursor = VisualUp(cursor);
                        SetCursor();
                    }
                    else if (_navigation.UpDown == UpDownBehavior.VisualRowsThenHistory)
                        RecallPreviousHistory();
                    break;

                case ConsoleKey.DownArrow:
                    if (_navigation.UpDown == UpDownBehavior.History)
                        RecallNextHistory();
                    else if (Row(linePreamble.Length + cursor) < LastRow())
                    {
                        cursor = VisualDown(cursor);
                        SetCursor();
                    }
                    else if (_navigation.UpDown == UpDownBehavior.VisualRowsThenHistory)
                        RecallNextHistory();
                    break;

                case ConsoleKey.Tab:
                    {
                        if (completionMatches is { Count: > 0 })
                        {
                            completionIndex = (completionIndex + 1) % completionMatches.Count;
                        }
                        else
                        {
                            int wordStart = FindPreviousWordStart(cursor);
                            int wordLen = cursor - wordStart;

                            if (wordLen <= 0)
                                break;
                            var activeKeywords = GetActiveKeywords(buffer.ToString(0, wordStart));

                            if (activeKeywords.Count == 0)
                                break;

                            string currentWord = buffer.ToString(wordStart, wordLen);

                            var matches = new List<string>();
                            foreach (var kw in activeKeywords)
                            {
                                if (kw.StartsWith(currentWord, StringComparison.OrdinalIgnoreCase))
                                    matches.Add(kw);
                            }

                            if (matches.Count == 0)
                                break;

                            completionMatches = matches;
                            completionIndex = 0;
                            completionWordStart = wordStart;
                            completionWordLength = wordLen;
                        }

                        string completion = completionMatches[completionIndex];

                        buffer.Remove(completionWordStart, completionWordLength);
                        buffer.Insert(completionWordStart, completion);
                        completionWordLength = completion.Length;

                        cursor = completionWordStart + completionWordLength;
                        Render();
                    }
                    break;

                default:
                    char c = keyInfo.KeyChar;
                    if (c != '\0' && !char.IsControl(c))
                    {
                        buffer.Insert(cursor, c);
                        cursor++;
                        Render();
                    }
                    break;
            }
        }

        // Repaints the whole input line, clearing the rows it occupied before, then puts the cursor back
        // where it belongs.
        void Render()
        {
            string text = buffer.ToString();

            // Move to the first row of the previous repaint and clear from there down.
            var currentRow = Row(renderedCursorOffset);
            if (currentRow > 0)
                RawWrite($"\u001b[{currentRow}A");
            RawWrite("\r\u001b[J");

            RawWrite(linePreamble);
            RawWrite(text);

            var endOffset = linePreamble.Length + text.Length;
            var targetOffset = linePreamble.Length + cursor;
            MoveCursor(RowAfterWriting(endOffset), targetOffset);
            renderedCursorOffset = targetOffset;
            Flush();
        }

        // Moves the cursor from the row it is on to an offset of the rendered line, by row and column.
        void MoveCursor(int fromRow, int toOffset)
        {
            var toRow = Row(toOffset);
            if (fromRow > toRow)
                RawWrite($"\u001b[{fromRow - toRow}A");
            else if (toRow > fromRow)
                RawWrite($"\u001b[{toRow - fromRow}B");
            RawWrite("\r");
            var toColumn = Col(toOffset);
            if (toColumn > 0)
                RawWrite($"\u001b[{toColumn}C");
        }

        // Moves the cursor to the insertion point without repainting the line.
        void SetCursor()
        {
            var targetOffset = linePreamble.Length + cursor;
            MoveCursor(Row(renderedCursorOffset), targetOffset);
            renderedCursorOffset = targetOffset;
            Flush();
        }

        void GoToEndOfLine()
        {
            var endOffset = linePreamble.Length + buffer.Length;
            MoveCursor(Row(renderedCursorOffset), endOffset);
            renderedCursorOffset = endOffset;
        }

        int Row(int offset) => Math.DivRem(offset, width, out _);

        // The row the cursor is left on by writing that many characters from the start of the line.
        // A write that fills a row exactly leaves it in that row's last column, the wrap pending until
        // the next character, so it is the row the last character landed in and not the one after it.
        // Every other position here is reached through MoveCursor, which ends with a carriage return and
        // so settles the cursor on a real column, which is why only this one needs saying.
        int RowAfterWriting(int offset) => offset == 0 ? 0 : Row(offset - 1);

        int Col(int offset)
        {
            Math.DivRem(offset, width, out var remainder);
            return remainder;
        }

        int LastRow() => Row(linePreamble.Length + buffer.Length);

        int VisualHome(int cursor)
        {
            var rendered = linePreamble.Length + cursor;
            var start = Math.Max(0, Row(rendered) * width - linePreamble.Length);
            return cursor > start ? start : 0;
        }

        int VisualEnd(int cursor)
        {
            var rendered = linePreamble.Length + cursor;
            var row = Row(rendered);
            var end = row == LastRow()
                ? buffer.Length
                : Math.Max(0, (row + 1) * width - 1 - linePreamble.Length);
            return cursor < end ? end : buffer.Length;
        }

        int VisualUp(int cursor)
        {
            var rendered = linePreamble.Length + cursor;
            var target = (Row(rendered) - 1) * width + Col(rendered);
            return Math.Clamp(target - linePreamble.Length, 0, buffer.Length);
        }

        int VisualDown(int cursor)
        {
            var rendered = linePreamble.Length + cursor;
            var target = (Row(rendered) + 1) * width + Col(rendered);
            return Math.Clamp(target - linePreamble.Length, 0, buffer.Length);
        }

        void RecallPreviousHistory()
        {
            if (_history.Count == 0)
                return;

            _historyIndex = _historyIndex > 0 ? _historyIndex - 1 : 0;
            buffer.Clear();
            buffer.Append(_history[_historyIndex]);
            cursor = buffer.Length;
            Render();
        }

        void RecallNextHistory()
        {
            if (_history.Count == 0)
                return;

            if (_historyIndex < _history.Count - 1)
            {
                _historyIndex++;
                buffer.Clear();
                buffer.Append(_history[_historyIndex]);
            }
            else
            {
                _historyIndex = _history.Count;
                buffer.Clear();
            }

            cursor = buffer.Length;
            Render();
        }

        int FindPreviousWordStart(int position)
        {
            if (position <= 0 || buffer.Length == 0)
                return 0;

            int i = position - 1;

            while (i >= 0 && !IsWordChar(buffer[i]))
                i--;

            while (i >= 0 && IsWordChar(buffer[i]))
                i--;

            return Math.Max(i + 1, 0);
        }

        int FindNextWordEnd(int position)
        {
            int len = buffer.Length;
            if (position >= len || len == 0)
                return len;

            int i = position;

            while (i < len && !IsWordChar(buffer[i]))
                i++;

            while (i < len && IsWordChar(buffer[i]))
                i++;

            return i;
        }

        bool IsWordChar(char c)
        {
            char[] punctuation = ['.', ',', ';', ':', '?', '-', '(', ')', '[', ']', '{', '}', '<', '>', '/', '\\', '\'', '\"', '='];
            return !char.IsWhiteSpace(c) && !punctuation.Contains(c);
        }
    }

    /// <summary>
    /// Writes text straight to the console's underlying writer.
    /// <see cref="AnsiConsoleExtensions.Write(IAnsiConsole, string)"/> cannot be used for line
    /// editing, as it normalizes control characters — a lone '\r' becomes a line break.
    /// </summary>
    private void RawWrite(string text)
        => _console.Profile.Out.Writer.Write(text);

    private void Flush()
        => _console.Profile.Out.Writer.Flush();

    /// <summary>
    /// Removes a history entry at the given index.
    /// Returns true if removed, false if index was invalid.
    /// </summary>
    public bool RemoveHistoryAt(int index)
    {
        if (index < 0 || index >= _history.Count)
            return false;

        _history.RemoveAt(index);
        _historyIndex = _history.Count;
        return true;
    }

    /// <summary>
    /// Removes a history entry by value.
    /// If removeAll is false, removes only the first match.
    /// Returns true if at least one entry was removed.
    /// </summary>
    public bool RemoveHistory(string value, bool removeAll = false)
    {
        bool removed = false;
        if (removeAll)
        {
            for (int i = _history.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_history[i], value, StringComparison.Ordinal))
                {
                    _history.RemoveAt(i);
                    removed = true;
                }
            }
        }
        else
        {
            int idx = _history.FindIndex(h => string.Equals(h, value, StringComparison.Ordinal));
            if (idx >= 0)
            {
                _history.RemoveAt(idx);
                removed = true;
            }
        }

        if (removed)
        {
            _historyIndex = _history.Count;
        }

        return removed;
    }

    /// <summary>
    /// Adds one or more lines to the history.
    /// </summary>
    /// <param name="lines">The lines to add to history</param>
    public void AddToHistory(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                _history.Add(line);
            }
        }
        _historyIndex = _history.Count;
    }

    /// <summary>
    /// Clears all command history.
    /// </summary>
    public void ClearHistory()
    {
        _history.Clear();
        _historyIndex = 0;
    }

    /// <summary>
    /// Gets the list of active keywords for autocomplete, given the current line before the cursor.
    /// </summary>
    private List<string> GetActiveKeywords(string currentLineBeforeCursor)
    {
        var result = new List<string>();
        result.AddRange(_keywords);
        result.AddRange(_sessionKeywords);

        if (_contextualKeywords.Count == 0 || string.IsNullOrWhiteSpace(currentLineBeforeCursor))
            return result;

        foreach (var ck in _contextualKeywords)
        {
            bool enabled = false;

            foreach (var enabler in ck.Enablers)
            {
                if (currentLineBeforeCursor.Contains(enabler, StringComparison.OrdinalIgnoreCase))
                {
                    enabled = true;
                    break;
                }
                if (enabled) break;
            }

            if (enabled)
            {
                result.AddRange(ck.Keywords);
            }
        }

        return result;
    }
}

/// <summary>
/// Keywords that are completed only after one of the words that enable them, e.g. the options of a plot command.
/// </summary>
public record ContextualKeywords
{
    /// <summary>
    /// The words that enable the completion.
    /// </summary>
    public List<string> Enablers { get; init; } = [];
    /// <summary>
    /// The words completed once it is enabled.
    /// </summary>
    public List<string> Keywords { get; init; } = [];
}
