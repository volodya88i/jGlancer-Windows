namespace JGlancer.Core.Model;

/// <summary>A row of the column view: its column, and its place in that column.</summary>
public readonly record struct ColumnCursor(int Column, int Row);

/// <summary>
/// The columns of the library's column view (W-135), as Finder's: the first lists the folder shown, a folder chosen in
/// a column opens the next column with that folder's rows, a file chosen closes the columns after its own. Built on the
/// list's <see cref="ListOutline"/>, so a column holds the rows a folder row of the list unfolds to: the subfolders
/// holding files of the query first, then the files in the query's order. One column is active: the keyboard moves in
/// it and its chosen row shows in the accent.
/// </summary>
public sealed class ColumnPath
{
    private readonly List<long> _opened = [];

    /// <summary>One empty column.</summary>
    public ColumnPath()
        : this(new ListOutline())
    {
    }

    public ColumnPath(ListOutline outline)
    {
        ArgumentNullException.ThrowIfNull(outline);
        Outline = outline;
    }

    /// <summary>The rows every column is taken from.</summary>
    public ListOutline Outline { get; }

    /// <summary>The folder opened from each column but the last: column <c>i</c> opens <c>Opened[i]</c>, listed by column <c>i + 1</c>.</summary>
    public IReadOnlyList<long> Opened => _opened;

    /// <summary>How many columns show: the first, and one more for each folder opened.</summary>
    public int Count => _opened.Count + 1;

    /// <summary>The column with the keyboard.</summary>
    public int Active { get; private set; }

    /// <summary>The rows of a column: the top level for the first, the opened folder's rows for the others.</summary>
    public IReadOnlyList<ListRow> Rows(int column) =>
        column == 0 ? Outline.Children(null)
        : column > 0 && column <= _opened.Count ? Outline.Children(_opened[column - 1])
        : [];

    /// <summary>The folder a column opened (its chosen folder row), or null.</summary>
    public long? OpenedFrom(int column) => column >= 0 && column < _opened.Count ? _opened[column] : null;

    /// <summary>The folder a column lists; null for the first, which lists the folder shown.</summary>
    public long? FolderOf(int column) => column > 0 && column <= _opened.Count ? _opened[column - 1] : null;

    /// <summary>A folder chosen in <paramref name="column"/>: the columns after it close, the folder's column opens next to it.</summary>
    public void Open(int column, long folderId)
    {
        if (column < 0 || column >= Count || IndexOf(column, new ListRow(true, folderId)) is null)
        {
            return;
        }
        Close(column);
        _opened.Add(folderId);
        Active = column;
    }

    /// <summary>A file chosen in <paramref name="column"/>, or a click on its blank space: it becomes active, the columns after it close.</summary>
    public void Choose(int column)
    {
        if (column < 0 || column >= Count)
        {
            return;
        }
        Close(column);
        Active = column;
    }

    /// <summary>Another column takes the keyboard (← and →); nothing opens or closes.</summary>
    public void Activate(int column)
    {
        if (column >= 0 && column < Count)
        {
            Active = column;
        }
    }

    /// <summary>
    /// Goes to a row: a folder opens (one already open from its column stays open, with the columns after it), a file
    /// is chosen. Returns the row.
    /// </summary>
    public ListRow Go(ColumnCursor cursor)
    {
        var row = Rows(cursor.Column)[cursor.Row];
        if (row.IsFolder && OpenedFrom(cursor.Column) == row.Id)
        {
            Activate(cursor.Column);
        }
        else if (row.IsFolder)
        {
            Open(cursor.Column, row.Id);
        }
        else
        {
            Choose(cursor.Column);
        }
        return row;
    }

    /// <summary>Opens the folders down to the one listing <paramref name="assetId"/>, whose column becomes active; false when no row lists it.</summary>
    public bool Reveal(long assetId)
    {
        if (!Outline.Lists(assetId))
        {
            return false;
        }
        _opened.Clear();
        _opened.AddRange(Outline.FolderPath(assetId));
        Active = _opened.Count;
        return true;
    }

    /// <summary>The column listing <paramref name="assetId"/> among those shown, or null.</summary>
    public int? ColumnOf(long assetId)
    {
        if (!Outline.Lists(assetId))
        {
            return null;
        }
        var path = Outline.FolderPath(assetId);
        if (path.Count > _opened.Count)
        {
            return null;
        }
        for (var i = 0; i < path.Count; i++)
        {
            if (_opened[i] != path[i])
            {
                return null;
            }
        }
        return path.Count;
    }

    /// <summary>The same columns over new rows (the query changed), as far as their folders are still there.</summary>
    public ColumnPath With(ListOutline outline)
    {
        var next = new ColumnPath(outline);
        foreach (var folder in _opened)
        {
            if (next.IndexOf(next.Count - 1, new ListRow(true, folder)) is null)
            {
                break;
            }
            next._opened.Add(folder);
        }
        next.Active = Math.Min(Active, next.Count - 1);
        return next;
    }

    /// <summary>The active column's row with the keyboard: the folder opened from it, else the focused file in it.</summary>
    public ColumnCursor? Cursor(long? focusFile)
    {
        if (OpenedFrom(Active) is { } folder)
        {
            return IndexOf(Active, new ListRow(true, folder)) is { } at ? new ColumnCursor(Active, at) : null;
        }
        return focusFile is { } file && IndexOf(Active, new ListRow(false, file)) is { } row ? new ColumnCursor(Active, row) : null;
    }

    /// <summary>
    /// Where a key takes the keyboard from the cursor: ↑ ↓, Page Up / Down, Home and End within the active column; ←
    /// to the folder chosen in the column before; → into the column the chosen folder opened (to its chosen folder, else
    /// its first row). Null when the key goes nowhere.
    /// </summary>
    public ColumnCursor? Step(GridMove move, long? focusFile, int page)
    {
        var cursor = Cursor(focusFile);
        if (move == GridMove.Left)
        {
            return Active > 0 && OpenedFrom(Active - 1) is { } parent && IndexOf(Active - 1, new ListRow(true, parent)) is { } at
                ? new ColumnCursor(Active - 1, at)
                : null;
        }
        if (move == GridMove.Right)
        {
            if (cursor is null || !Rows(Active)[cursor.Value.Row].IsFolder || Rows(Active + 1).Count == 0)
            {
                return null;
            }
            var chosen = OpenedFrom(Active + 1) is { } inner ? IndexOf(Active + 1, new ListRow(true, inner)) : null;
            return new ColumnCursor(Active + 1, chosen ?? 0);
        }
        var count = Rows(Active).Count;
        if (count == 0)
        {
            return null;
        }
        var current = cursor?.Row;
        var target = move switch
        {
            GridMove.Up => (current ?? 1) - 1,
            GridMove.Down => current is { } below ? below + 1 : 0,
            GridMove.PageUp => (current ?? 0) - Math.Max(1, page),
            GridMove.PageDown => (current ?? 0) + Math.Max(1, page),
            GridMove.Home => 0,
            _ => count - 1,
        };
        return new ColumnCursor(Active, Math.Clamp(target, 0, count - 1));
    }

    /// <summary>The files of a column in its order (Shift extends and Ctrl+A selects within it).</summary>
    public OrderedIds Files(int column) => new([.. Rows(column).Where(r => !r.IsFolder).Select(r => r.Id)]);

    /// <summary>Where <paramref name="row"/> is in <paramref name="column"/>, or null.</summary>
    public int? IndexOf(int column, ListRow row)
    {
        var rows = Rows(column);
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i] == row)
            {
                return i;
            }
            if (row.IsFolder && !rows[i].IsFolder)
            {
                // Folders come first: no folder after the first file.
                return null;
            }
        }
        return null;
    }

    private void Close(int column) => _opened.RemoveRange(column, _opened.Count - column);
}

/// <summary>The column view's sizes (W-135).</summary>
public static class ColumnLayout
{
    /// <summary>A new column's width, as Finder's.</summary>
    public const double DefaultWidth = 240;

    /// <summary>The narrowest and widest a column gets when dragged by its right edge.</summary>
    public const double MinWidth = 140;

    public const double MaxWidth = 640;
}
