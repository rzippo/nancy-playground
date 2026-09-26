using System.Text;

#pragma warning disable NANCY0005 // Terminal geometry is whole columns and rows; integer division is meant here.

namespace Unipi.Nancy.Playground.Cli.Tests;

/// <summary>
/// A minimal terminal screen, applying carriage return, line feed, wrap, scroll and the few control
/// sequences the line editor writes, so that a test can read what the output would look like rather than
/// the sequence of writes that produced it.
/// </summary>
/// <remarks>
/// The line editor repaints with control sequences, which are invisible in the raw output and only become
/// visible once a terminal has applied them.
/// What it does with a sequence is checked against a terminal by <c>TerminalScreenOracleTests</c>, the
/// deferred wrap at the right margin being the rule a model of a terminal most easily gets wrong.
/// </remarks>
internal sealed class TerminalScreen
{
    private readonly int _width;
    private readonly int _height;
    private readonly List<char[]> _rows;
    private int _row;
    private int _col;

    private int _escapeState;
    private readonly StringBuilder _escapeParameters = new();

    public TerminalScreen(int width, int height)
    {
        _width = width;
        _height = height;
        _rows = Enumerable.Range(0, height).Select(_ => Blank()).ToList();
    }

    public void Feed(string text)
    {
        foreach (var ch in text)
            Put(ch);
    }

    /// <summary>
    /// The screen's rows, trailing blanks trimmed.
    /// </summary>
    public IReadOnlyList<string> Rows => _rows.Select(row => new string(row).TrimEnd()).ToList();

    /// <summary>
    /// The row the cursor is on, counted from zero.
    /// </summary>
    public int CursorRow => _row;

    /// <summary>
    /// The column the cursor is on, counted from zero, which is the width when a wrap is pending.
    /// </summary>
    public int CursorColumn => _col;

    private char[] Blank()
    {
        var row = new char[_width];
        Array.Fill(row, ' ');
        return row;
    }

    private void Put(char ch)
    {
        switch (_escapeState)
        {
            case 1:
                // just after ESC: a '[' opens a control sequence, anything else is dropped
                if (ch == '[')
                {
                    _escapeState = 2;
                    _escapeParameters.Clear();
                }
                else
                {
                    _escapeState = 0;
                }
                return;

            case 2:
                if (ch is >= '\u0040' and <= '\u007e')
                {
                    ApplyControlSequence(_escapeParameters.ToString(), ch);
                    _escapeState = 0;
                }
                else
                {
                    _escapeParameters.Append(ch);
                }
                return;
        }

        if (ch == '\u001b')
        {
            _escapeState = 1;
            return;
        }

        switch (ch)
        {
            case '\r':
                _col = 0;
                return;
            case '\n':
                NewLine();
                return;
            case '\b':
                if (_col > 0)
                    _col--;
                return;
            case '\t':
                _col = Math.Min(_width - 1, (_col / 8 + 1) * 8);
                return;
        }

        if (ch < ' ')
            return;

        // the wrap is deferred: filling a row leaves the cursor in its last column, with the wrap
        // pending, and it is this next character that carries it out
        if (_col >= _width)
            NewLine();

        _rows[_row][_col] = ch;
        _col++;
    }

    private void ApplyControlSequence(string parameters, char final)
    {
        var n = 0;
        if (parameters.Length > 0)
            int.TryParse(parameters, out n);

        switch (final)
        {
            case 'A':
                _row = Math.Max(0, _row - Math.Max(1, n));
                ResolvePendingWrap();
                break;
            case 'B':
                _row = Math.Min(_height - 1, _row + Math.Max(1, n));
                ResolvePendingWrap();
                break;
            case 'C':
                _col = Math.Min(_width - 1, _col + Math.Max(1, n));
                break;
            case 'D':
                _col = Math.Max(0, _col - Math.Max(1, n));
                ResolvePendingWrap();
                break;
            case 'J':
                if (n == 2)
                    ClearAll();
                else
                    ClearToEndOfScreen();
                break;
            case 'K':
                if (n == 0)
                    ClearToEndOfLine();
                break;
        }
    }

    private void ClearAll()
    {
        for (var r = 0; r < _height; r++)
            _rows[r] = Blank();
    }

    private void ClearToEndOfScreen()
    {
        ClearToEndOfLine();
        for (var r = _row + 1; r < _height; r++)
            _rows[r] = Blank();
    }

    private void ClearToEndOfLine()
    {
        for (var c = _col; c < _width; c++)
            _rows[_row][c] = ' ';
    }

    /// <summary>
    /// Moving the cursor cancels a pending wrap, leaving it in the last column of the row it is on rather
    /// than carrying it to the next one.
    /// </summary>
    private void ResolvePendingWrap()
        => _col = Math.Min(_col, _width - 1);

    private void NewLine()
    {
        _col = 0;
        _row++;
        if (_row >= _height)
        {
            _rows.RemoveAt(0);
            _rows.Add(Blank());
            _row = _height - 1;
        }
    }
}
