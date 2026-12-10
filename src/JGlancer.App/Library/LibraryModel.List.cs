using JGlancer.Core.Model;

namespace JGlancer.App.Library;

/// <summary>
/// The list and column views' state (macOS D-125, MAC-041; W-135): grid, list or columns, the row height, the list's
/// columns, the column view's width.
/// </summary>
internal sealed partial class LibraryModel
{
    /// <summary>Folders unfolded in the list, for the session (by folder id).</summary>
    public HashSet<long> ListExpanded { get; } = [];

    public bool ShowsList => State.ViewMode == LibraryViewMode.List;

    /// <summary>The column view (W-135).</summary>
    public bool ShowsColumns => State.ViewMode == LibraryViewMode.Columns;

    /// <summary>Rows rather than tiles: the size ruler and Ctrl+wheel set the row height.</summary>
    public bool ShowsRows => State.ViewMode is LibraryViewMode.List or LibraryViewMode.Columns;

    /// <summary>
    /// A folder's files with those of its subfolders: Include Subfolders, or the column view, whose columns always lead
    /// into the subfolders (W-135).
    /// </summary>
    private bool QueriesSubfolders => State.IncludeSubfolders || ShowsColumns;

    public void SetViewMode(LibraryViewMode mode)
    {
        if (State.ViewMode == mode)
        {
            return;
        }
        var subfolders = QueriesSubfolders;
        UpdateState(s => s.ViewMode = mode);
        if (subfolders != QueriesSubfolders)
        {
            ReloadQuery();
        }
    }

    /// <summary>The size ruler while the list or the columns show.</summary>
    public void SetListRowHeight(double height) =>
        UpdateState(s => s.ListRowHeight = Math.Clamp(height, ListLayout.MinRowHeight, ListLayout.MaxRowHeight));

    public void SetListColumns(IReadOnlyList<ListColumnWidth> columns) => UpdateState(s => s.ListColumns = columns);

    /// <summary>The width new columns of the column view get (a column's edge dragged).</summary>
    public void SetColumnWidth(double width)
    {
        var clamped = Math.Clamp(width, ColumnLayout.MinWidth, ColumnLayout.MaxWidth);
        if (clamped != State.ColumnWidth)
        {
            UpdateState(s => s.ColumnWidth = clamped);
        }
    }

    /// <summary>
    /// The folder shown with its subfolders, when the list nests them: subfolders included, not an album, not a search
    /// of the whole library; null for a flat list.
    /// </summary>
    public FolderNode? ListTree => State.IncludeSubfolders ? ShownTree : null;

    /// <summary>The folder the column view starts at: the one shown; null in an album or a search of the whole library (one column).</summary>
    public FolderNode? ColumnTree => ShownTree;

    private FolderNode? ShownTree =>
        State.AlbumId is null && !(IsSearching && SearchEverywhere) && State.FolderId is { } folder
            ? Trees.Values.Select(tree => tree.Find(folder)).FirstOrDefault(node => node is not null)
            : null;
}
