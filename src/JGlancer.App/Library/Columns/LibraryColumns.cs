using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using JGlancer.Core.Model;
using JGlancer.Design;

namespace JGlancer.App.Library.Columns;

/// <summary>
/// The library's column view (W-135), as Finder's: the first column lists the folder shown (an album or a search of the
/// whole library: one column of its files), a folder chosen in a column opens its rows in the next one, a file chosen
/// shows in the preview pane. Each column scrolls on its own; the columns scroll sideways under the frosted top bar,
/// keeping the active one and the newest in view; a column's right edge sizes it. The rows are those of the list
/// (<see cref="ColumnPath"/> over <see cref="ListOutline"/>): subfolders holding files of the query, then the files.
/// One control draws the visible rows of the visible columns (never a control per row).
/// </summary>
internal sealed partial class LibraryColumns : Control, ILogicalScrollable
{
    private const double WheelStep = 64;

    private readonly AssetRowCache _rows;
    private readonly List<double> _widths = [];
    private readonly List<double> _scrolls = [];
    private readonly List<long?> _shownFolders = [];
    private LibraryModel? _model;
    private ColumnPath _path = new();
    private double _offsetX;
    private (double Top, double Bottom) _insets;
    private (long? Root, long? Folder, long? Album, bool Everywhere)? _place;
    private bool _selecting;

    // The columns are built only while they show (W-135): hidden, a change of the files only marks them stale.
    private bool _stale = true;

    public LibraryColumns()
    {
        Focusable = true;
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        _rows = new AssetRowCache(() =>
        {
            InvalidateVisual();
            UpdateWindow();
        })
        {
            Shown = WindowAssetIds,
        };
        AttachDrop();
    }

    /// <summary>A right click on a file row (its asset id; the selection already holds it): the window shows the actions.</summary>
    public event EventHandler<long>? ContextMenuRequested;

    /// <summary>A right click on a folder row (its folder id): Open, Show in Explorer.</summary>
    public event EventHandler<long>? FolderMenuRequested;

    /// <summary>A row was dragged: the selection's files leave as a file drag (the press starts it).</summary>
    public event EventHandler<PointerPressedEventArgs>? DragRequested;

    public LibraryModel? Model
    {
        get => _model;
        set
        {
            if (_model is not null)
            {
                _model.RefsChanged -= OnRefsChanged;
                _model.TreesChanged -= OnRefsChanged;
                _model.StateChanged -= OnStateChanged;
                _model.Selection.Changed -= OnSelectionChanged;
            }
            _model = value;
            _rows.Model = value;
            if (_model is not null)
            {
                _model.RefsChanged += OnRefsChanged;
                _model.TreesChanged += OnRefsChanged;
                _model.StateChanged += OnStateChanged;
                _model.Selection.Changed += OnSelectionChanged;
            }
            _place = null;
            _stale = true;
            if (Shows)
            {
                Rebuild();
            }
        }
    }

    private bool Shows => _model?.ShowsColumns == true;

    /// <summary>What lies over the columns at their top (the frosted bar) and bottom (the status bubble).</summary>
    public (double Top, double Bottom) Insets
    {
        get => _insets;
        set
        {
            if (_insets != value)
            {
                _insets = value;
                Relayout();
            }
        }
    }

    /// <summary>The columns' row height: the list's (the size ruler and Ctrl+wheel set it while the columns show).</summary>
    private double RowHeight => _model?.State.ListRowHeight ?? ListLayout.DefaultRowHeight;

    /// <summary>Where the first row of a column starts, before it scrolls.</summary>
    private double RowsTop => _insets.Top + JGSpacing.Xxs;

    // MARK: Geometry

    private double ColumnWidth(int column) => column < _widths.Count ? _widths[column] : _model?.State.ColumnWidth ?? ColumnLayout.DefaultWidth;

    /// <summary>A column's left edge in content coordinates (before the sideways scroll).</summary>
    private double Left(int column)
    {
        var x = 0.0;
        for (var i = 0; i < column; i++)
        {
            x += ColumnWidth(i);
        }
        return x;
    }

    private double ContentWidth => Left(_path.Count);

    private double Scroll(int column) => column < _scrolls.Count ? _scrolls[column] : 0;

    private double MaxScroll(int column) =>
        Math.Max(0, RowsTop + _path.Rows(column).Count * RowHeight + _insets.Bottom - Bounds.Height);

    private void SetScroll(int column, double value)
    {
        if (column < _scrolls.Count)
        {
            _scrolls[column] = Math.Clamp(value, 0, MaxScroll(column));
            InvalidateVisual();
            UpdateWindow();
        }
    }

    /// <summary>Visible rows of a column: start inclusive, end exclusive.</summary>
    private (int Start, int End) VisibleRows(int column)
    {
        var count = _path.Rows(column).Count;
        var height = RowHeight;
        var scroll = Scroll(column);
        var start = Math.Max(0, (int)Math.Floor((scroll - RowsTop) / height));
        var end = Math.Min(count, (int)Math.Ceiling((scroll + Bounds.Height - RowsTop) / height) + 1);
        return (Math.Min(start, count), Math.Max(Math.Min(start, count), end));
    }

    /// <summary>The columns on screen, start inclusive, end exclusive.</summary>
    private (int Start, int End) VisibleColumns()
    {
        var (start, end, x) = (-1, 0, -_offsetX);
        for (var i = 0; i < _path.Count && x < Bounds.Width; i++)
        {
            var width = ColumnWidth(i);
            if (x + width > 0 && start < 0)
            {
                start = i;
            }
            x += width;
            end = i + 1;
        }
        return start < 0 ? (0, 0) : (start, end);
    }

    // MARK: ILogicalScrollable (sideways; each column scrolls up and down on its own)

    public bool CanHorizontallyScroll { get; set; } = true;

    public bool CanVerticallyScroll { get; set; }

    public bool IsLogicalScrollEnabled => true;

    public Size ScrollSize => new(WheelStep, 0);

    public Size PageScrollSize => new(Math.Max(WheelStep, Bounds.Width - WheelStep), 0);

    public Size Extent => new(Math.Max(ContentWidth, Bounds.Width), Bounds.Height);

    public Size Viewport => Bounds.Size;

    public Vector Offset
    {
        get => new(_offsetX, 0);
        set
        {
            var clamped = Math.Clamp(value.X, 0, Math.Max(0, ContentWidth - Bounds.Width));
            if (clamped == _offsetX)
            {
                return;
            }
            _offsetX = clamped;
            InvalidateVisual();
            UpdateWindow();
        }
    }

    public event EventHandler? ScrollInvalidated;

    public bool BringIntoView(Control target, Rect targetRect) => false;

    public Control? GetControlInDirection(NavigationDirection direction, Control? from) => null;

    public void RaiseScrollInvalidated(EventArgs e) => ScrollInvalidated?.Invoke(this, e);

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height);

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (Shows && !_stale)
        {
            // A narrower or wider pane (the preview shown, the window sized): the newest column stays in view.
            PathChanged(reveal: true);
        }
        else
        {
            Relayout();
        }
    }

    /// <summary>The scroll positions kept within their columns after a size, row height or width changed.</summary>
    private void Relayout()
    {
        _offsetX = Math.Clamp(_offsetX, 0, Math.Max(0, ContentWidth - Bounds.Width));
        for (var i = 0; i < _scrolls.Count; i++)
        {
            _scrolls[i] = Math.Clamp(_scrolls[i], 0, MaxScroll(i));
        }
        RaiseScrollInvalidated(EventArgs.Empty);
        InvalidateVisual();
        UpdateWindow();
    }

    // MARK: Columns

    /// <summary>The columns again over the current files: the same folders as far as they are still there.</summary>
    private void Rebuild()
    {
        _stale = false;
        if (_model is not { } model)
        {
            _path = new ColumnPath();
            PathChanged(reveal: false);
            return;
        }
        var outline = new ListOutline(model.Refs, model.ColumnTree, foldersDescending: model.State.Sort == AssetSort.Name && !model.State.Ascending);
        var place = (model.State.RootId, model.State.FolderId, model.State.AlbumId, model.IsSearching && model.SearchEverywhere);
        if (place != _place)
        {
            // Another folder or album: its columns start afresh, the old ones' thumbnails are no longer wanted.
            _rows.CancelThumbnails();
            _place = place;
            _path = new ColumnPath(outline);
            _widths.Clear();
            _scrolls.Clear();
            _shownFolders.Clear();
            _offsetX = 0;
        }
        else
        {
            _path = _path.With(outline);
        }
        var followed = FollowSelection();
        PathChanged(reveal: followed);
        if (followed)
        {
            ScrollToFocus();
        }
    }

    private void OnRefsChanged(object? sender, EventArgs e)
    {
        if (Shows)
        {
            Rebuild();
        }
        else
        {
            _stale = true;
            _rows.CancelThumbnails();
        }
    }

    private (double RowHeight, double Width) _shownSizes;

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (!Shows)
        {
            // Hidden: built again, following the selection, when they show next.
            _stale = true;
            return;
        }
        if (_stale)
        {
            // The column view was chosen: built now.
            _shownSizes = (_model!.State.ListRowHeight, _model.State.ColumnWidth);
            _texts.Clear();
            Rebuild();
            return;
        }
        if (_model is not { } model || (model.State.ListRowHeight, model.State.ColumnWidth) == _shownSizes)
        {
            return;
        }
        _shownSizes = (model.State.ListRowHeight, model.State.ColumnWidth);
        _texts.Clear();
        Relayout();
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        if (!Shows)
        {
            return;
        }
        InvalidateVisual();
        if (!_selecting && FollowSelection())
        {
            PathChanged(reveal: true);
            ScrollToFocus();
        }
    }

    /// <summary>Runs a change of the selection made here: the columns do not follow it, they made it.</summary>
    private void Select(Action change)
    {
        _selecting = true;
        try
        {
            change();
        }
        finally
        {
            _selecting = false;
        }
    }

    /// <summary>
    /// A file selected elsewhere (back from the viewer, the saved selection, Quick Preview's arrows): its column opens
    /// and becomes active. True when the columns changed.
    /// </summary>
    private bool FollowSelection()
    {
        if (_model?.Selection is not { Focus: { } focus } selection || !selection.Contains(focus))
        {
            return false;
        }
        switch (_path.ColumnOf(focus))
        {
            case null:
                return _path.Reveal(focus);
            case { } column when column != _path.Active:
                _path.Choose(column);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// The columns opened or closed: their widths and scroll positions follow (a column listing another folder starts at
    /// its top), and, when <paramref name="reveal"/>, the view scrolls sideways to the newest column without losing the
    /// active one.
    /// </summary>
    private void PathChanged(bool reveal)
    {
        for (var i = 0; i < _path.Count; i++)
        {
            var folder = _path.FolderOf(i);
            if (i >= _widths.Count)
            {
                _widths.Add(_model?.State.ColumnWidth ?? ColumnLayout.DefaultWidth);
                _scrolls.Add(0);
                _shownFolders.Add(folder);
            }
            else if (_shownFolders[i] != folder)
            {
                _scrolls[i] = 0;
                _shownFolders[i] = folder;
            }
        }
        var extra = _widths.Count - _path.Count;
        if (extra > 0)
        {
            _widths.RemoveRange(_path.Count, extra);
            _scrolls.RemoveRange(_path.Count, extra);
            _shownFolders.RemoveRange(_path.Count, extra);
        }
        var max = Math.Max(0, ContentWidth - Bounds.Width);
        var offset = Math.Min(_offsetX, max);
        if (reveal)
        {
            offset = Math.Max(offset, ContentWidth - Bounds.Width);
            offset = Math.Min(offset, Left(_path.Active));
        }
        _offsetX = Math.Clamp(offset, 0, max);
        Relayout();
    }

    /// <summary>Scrolls the focused file's row into view in its column.</summary>
    private void ScrollToFocus()
    {
        if (_model?.Selection.Focus is { } focus && _path.ColumnOf(focus) is { } column
            && _path.IndexOf(column, new ListRow(false, focus)) is { } row)
        {
            ScrollRowIntoView(column, row);
        }
    }

    private void ScrollRowIntoView(int column, int row)
    {
        var top = RowsTop + row * RowHeight;
        var scroll = Scroll(column);
        if (top - scroll < RowsTop)
        {
            SetScroll(column, top - RowsTop);
        }
        else if (top + RowHeight - scroll > Bounds.Height - _insets.Bottom)
        {
            SetScroll(column, top + RowHeight + _insets.Bottom - Bounds.Height);
        }
    }

    // MARK: Rows

    /// <summary>The file ids of the visible columns, on screen and half a screen around it.</summary>
    private IEnumerable<long> WindowAssetIds()
    {
        var (first, last) = VisibleColumns();
        for (var column = first; column < last; column++)
        {
            var rows = _path.Rows(column);
            var (start, end) = VisibleRows(column);
            var margin = (end - start) / 2 + 1;
            for (var i = Math.Max(0, start - margin); i < Math.Min(rows.Count, end + margin); i++)
            {
                if (!rows[i].IsFolder)
                {
                    yield return rows[i].Id;
                }
            }
        }
    }

    /// <summary>Fetches the rows of the window that are not here yet, and the small thumbnails of the visible ones.</summary>
    private void UpdateWindow()
    {
        if (_model is null)
        {
            return;
        }
        _rows.Want(WindowAssetIds());
        var (first, last) = VisibleColumns();
        for (var column = first; column < last; column++)
        {
            var rows = _path.Rows(column);
            var (start, end) = VisibleRows(column);
            for (var i = start; i < end; i++)
            {
                if (!rows[i].IsFolder && _rows.Get(rows[i].Id) is { } asset)
                {
                    _rows.WantThumbnail(asset);
                }
            }
        }
    }

    // MARK: Showing a file

    /// <summary>Opens the columns down to a file and scrolls its row into view.</summary>
    public void ScrollToAsset(long assetId)
    {
        if (_path.ColumnOf(assetId) is null && _path.Reveal(assetId))
        {
            PathChanged(reveal: true);
        }
        if (_path.ColumnOf(assetId) is { } column && _path.IndexOf(column, new ListRow(false, assetId)) is { } row)
        {
            ScrollRowIntoView(column, row);
        }
    }

    /// <summary>The name's place in a file's row, in this control's coordinates (renaming in place), or null.</summary>
    public Rect? NameRect(long assetId)
    {
        ScrollToAsset(assetId);
        if (_path.ColumnOf(assetId) is not { } column || _path.IndexOf(column, new ListRow(false, assetId)) is not { } row)
        {
            return null;
        }
        var x = Left(column) - _offsetX;
        var (textX, width) = NameSpan(x, ColumnWidth(column), isFolder: false, starred: false);
        return new Rect(textX, RowsTop + row * RowHeight - Scroll(column), width, RowHeight);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Settings.SettingsStore.Current.Changed += OnSettingsChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Settings.SettingsStore.Current.Changed -= OnSettingsChanged;
        _rows.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnSettingsChanged(object? sender, (Core.Settings.AppSettings Old, Core.Settings.AppSettings New) change)
    {
        _texts.Clear();
        InvalidateVisual();
    }
}
