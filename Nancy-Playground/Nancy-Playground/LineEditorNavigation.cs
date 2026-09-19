namespace Unipi.Nancy.Playground.Cli;

/// <summary>
/// Where HOME and END put the cursor on a line that wraps across more than one row.
/// </summary>
public enum HomeEndBehavior
{
    /// <summary>
    /// The ends of the whole line, whatever row they are on. What a shell does.
    /// </summary>
    Logical,

    /// <summary>
    /// The ends of the row the cursor is on, and the ends of the whole line only when already there.
    /// What a visual editor does.
    /// </summary>
    Visual
}

/// <summary>
/// What UP and DOWN do on a line that wraps across more than one row.
/// </summary>
public enum UpDownBehavior
{
    /// <summary>
    /// Recall history, whatever row the cursor is on. What a shell does.
    /// </summary>
    History,

    /// <summary>
    /// Move the cursor a row, keeping the column, and do nothing at the first and last row.
    /// </summary>
    VisualRows,

    /// <summary>
    /// Move the cursor a row, keeping the column, and recall history at the first and last row.
    /// </summary>
    VisualRowsThenHistory
}

/// <summary>
/// What a lone ESC does.
/// </summary>
public enum EscapeBehavior
{
    /// <summary>
    /// Nothing.
    /// </summary>
    Ignore,

    /// <summary>
    /// Two ESC in a row clear the line.
    /// </summary>
    ClearLineOnDoubleEscape
}

/// <summary>
/// The cursor and navigation behaviour of <see cref="LineEditor"/>, so that the choices it leaves open
/// are alternatives to pick between rather than behaviour baked into the editor.
/// </summary>
public record LineEditorNavigation(
    HomeEndBehavior HomeEnd = HomeEndBehavior.Logical,
    UpDownBehavior UpDown = UpDownBehavior.History,
    EscapeBehavior Escape = EscapeBehavior.Ignore);
