using Avalonia;
using Avalonia.Input;
using JGlancer.Core.Model;
using JGlancer.Design;

namespace JGlancer.App.Library.Columns;

/// <summary>
/// The columns' input (W-135), as Finder's column view and our list: a click on a folder opens it in the next column,
/// on a file chooses it (Ctrl toggles and Shift extends within its column), on a column's blank space closes the
/// columns after it; a double-click on a folder shows that folder, on a file opens it (Alt: a song in the mini player).
/// ↑ ↓ move within the active column, ← → between columns; typing selects the next row of the active column whose name
/// starts so; Space, Enter and Esc as in the list. A column's right edge sizes it (a double-click fits its names), its
/// thumb and the wheel scroll it, Shift+wheel scrolls sideways, Ctrl+wheel sets the row height.
/// </summary>
internal sealed partial class LibraryColumns
{
    private const double EdgeReach = 4;
    private static readonly TimeSpan TypingPause = TimeSpan.FromSeconds(1);

    private PointerPressedEventArgs? _dragPress;
    private Point _pressPoint;
    private long? _clickSelects;
    private (int Column, double StartWidth, double StartX)? _resizing;
    private (int Column, double StartY, double StartScroll)? _thumbDrag;
    private string _typed = "";
    private DateTime _typedAt;

    /// <summary>The column under a point (control coordinates), or null right of the last.</summary>
    private int? ColumnAt(double x)
    {
        var left = -_offsetX;
        for (var i = 0; i < _path.Count; i++)
        {
            var width = ColumnWidth(i);
            if (x >= left && x < left + width)
            {
                return i;
            }
            left += width;
        }
        return null;
    }

    private int? RowAt(int column, double y)
    {
        var index = (int)Math.Floor((y + Scroll(column) - RowsTop) / RowHeight);
        return y >= _insets.Top && index >= 0 && index < _path.Rows(column).Count ? index : null;
    }

    /// <summary>The column whose right edge is under the pointer.</summary>
    private int? EdgeAt(double x)
    {
        var right = -_offsetX;
        for (var i = 0; i < _path.Count; i++)
        {
            right += ColumnWidth(i);
            if (Math.Abs(x - right) <= EdgeReach)
            {
                return i;
            }
        }
        return null;
    }

    /// <summary>Whether a point is on the strip of a column's scroll thumb (when it has one).</summary>
    private bool OnThumbStrip(int column, Point point)
    {
        var x = Left(column) - _offsetX;
        return Thumb(column, x, ColumnWidth(column)) is { } thumb && point.X >= thumb.X - JGSpacing.Xxs && point.Y >= RowsTop;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_model is not { } model)
        {
            return;
        }
        Focus();
        var point = e.GetPosition(this);
        var properties = e.GetCurrentPoint(this).Properties;
        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (properties.IsLeftButtonPressed && point.Y >= _insets.Top && EdgeAt(point.X) is { } edge)
        {
            if (e.ClickCount == 2)
            {
                FitColumn(edge);
            }
            else
            {
                _resizing = (edge, ColumnWidth(edge), point.X);
                e.Pointer.Capture(this);
            }
            e.Handled = true;
            return;
        }
        if (ColumnAt(point.X) is not { } column)
        {
            return;
        }
        if (properties.IsLeftButtonPressed && OnThumbStrip(column, point))
        {
            if (Thumb(column, Left(column) - _offsetX, ColumnWidth(column)) is { } thumb && !thumb.Contains(point))
            {
                // A click beside the thumb pages towards the pointer.
                var page = Bounds.Height - RowsTop - _insets.Bottom;
                SetScroll(column, Scroll(column) + (point.Y < thumb.Y ? -page : page));
            }
            _thumbDrag = (column, point.Y, Scroll(column));
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        if (RowAt(column, point.Y) is not { } index)
        {
            // Blank space: the column becomes active, the columns after it close, nothing is chosen.
            if (properties.IsLeftButtonPressed && !control && !shift)
            {
                _path.Choose(column);
                Select(model.Selection.Clear);
                PathChanged(reveal: true);
                InvalidateVisual();
            }
            e.Handled = true;
            return;
        }
        var row = _path.Rows(column)[index];
        if (row.IsFolder)
        {
            GoTo(new ColumnCursor(column, index), extending: false);
            if (properties.IsRightButtonPressed)
            {
                FolderMenuRequested?.Invoke(this, row.Id);
            }
            else if (properties.IsLeftButtonPressed && e.ClickCount == 2)
            {
                // As the sidebar and the list: that folder shows.
                model.SelectFolder(row.Id);
            }
            e.Handled = true;
            return;
        }
        PressFile(e, model, column, row.Id, point, control, shift);
    }

    private void PressFile(PointerPressedEventArgs e, LibraryModel model, int column, long id, Point point, bool control, bool shift)
    {
        var properties = e.GetCurrentPoint(this).Properties;
        var selection = model.Selection;
        // Ctrl and Shift add to a selection in the same column; in another column a click starts anew.
        var sameColumn = selection.Focus is { } focus && _path.ColumnOf(focus) == column;
        if (properties.IsRightButtonPressed)
        {
            if (!selection.Contains(id))
            {
                _path.Choose(column);
                Select(() => selection.Select(id));
                PathChanged(reveal: true);
            }
            e.Handled = true;
            ContextMenuRequested?.Invoke(this, id);
            return;
        }
        if (!properties.IsLeftButtonPressed)
        {
            return;
        }
        var opening = e.ClickCount == 2 && !control && !shift;
        _path.Choose(column);
        Select(() =>
        {
            if (opening)
            {
                selection.Select(id);
            }
            else if (control && sameColumn)
            {
                selection.Toggle(id);
            }
            else if (shift && sameColumn)
            {
                selection.Extend(id, _path.Files(column));
            }
            else if (selection.Contains(id) && selection.Count > 1 && sameColumn)
            {
                _clickSelects = id;
            }
            else
            {
                selection.Select(id);
            }
        });
        PathChanged(reveal: true);
        if (opening)
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
            {
                model.PlayInMiniPlayer(id);
            }
            else
            {
                model.Open(id);
            }
        }
        else if (!control && !shift && e.ClickCount == 1)
        {
            _dragPress = e;
            _pressPoint = point;
        }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        if (_resizing is { } resize)
        {
            _widths[resize.Column] = Math.Clamp(resize.StartWidth + point.X - resize.StartX, ColumnLayout.MinWidth, ColumnLayout.MaxWidth);
            _texts.Clear();
            Relayout();
            return;
        }
        if (_thumbDrag is { } drag)
        {
            var track = Bounds.Height - _insets.Bottom - RowsTop;
            var thumb = Thumb(drag.Column, 0, ColumnWidth(drag.Column));
            var travel = track - (thumb?.Height ?? 0);
            if (travel > 0)
            {
                SetScroll(drag.Column, drag.StartScroll + (point.Y - drag.StartY) / travel * MaxScroll(drag.Column));
            }
            return;
        }
        if (_dragPress is { } press && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && Vector.Distance(point, _pressPoint) >= JGMetrics.DragThreshold)
        {
            _dragPress = null;
            _clickSelects = null;
            DragRequested?.Invoke(this, press);
            return;
        }
        Cursor = point.Y >= _insets.Top && EdgeAt(point.X) is not null ? new Cursor(StandardCursorType.SizeWestEast) : null;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragPress = null;
        if (_clickSelects is { } clicked)
        {
            _clickSelects = null;
            Select(() => _model?.Selection.Select(clicked));
        }
        if (_resizing is { } resize)
        {
            // The width chosen is the width of the columns opened from now on (saved).
            _resizing = null;
            _model?.SetColumnWidth(_widths[resize.Column]);
        }
        _thumbDrag = null;
        e.Pointer.Capture(null);
    }

    /// <summary>A double-click on a column's edge: as wide as its longest name shown so far (Finder's).</summary>
    private void FitColumn(int column)
    {
        var brush = this.Brush(JGColor.TextPrimary);
        var widest = 0.0;
        foreach (var row in _path.Rows(column))
        {
            var name = RowName(row);
            if (name.Length > 0)
            {
                widest = Math.Max(widest, Formatted(name, brush).WidthIncludingTrailingWhitespace
                    + (row.IsFolder ? ChevronSide + JGSpacing.Xxs : 0)
                    + (!row.IsFolder && _rows.Get(row.Id)?.Flag is { } flag && flag != AssetFlag.None ? JGMetrics.FlagStarSize + JGSpacing.Xs : 0));
            }
        }
        if (widest > 0)
        {
            _widths[column] = Math.Clamp(Padding + IconSide + IconGap + widest + RightReserve, ColumnLayout.MinWidth, ColumnLayout.MaxWidth);
            _texts.Clear();
            Relayout();
        }
    }

    // MARK: Keys

    /// <summary>Goes to a row: a folder opens in the next column, a file is selected (or the selection extended to it).</summary>
    private void GoTo(ColumnCursor cursor, bool extending)
    {
        if (_model is not { } model)
        {
            return;
        }
        var row = _path.Go(cursor);
        Select(() =>
        {
            if (row.IsFolder)
            {
                model.Selection.Clear();
            }
            else if (extending)
            {
                model.Selection.Extend(row.Id, _path.Files(cursor.Column));
            }
            else
            {
                model.Selection.Select(row.Id);
            }
        });
        PathChanged(reveal: true);
        ScrollRowIntoView(cursor.Column, cursor.Row);
        InvalidateVisual();
    }

    private int Page => Math.Max(1, (int)((Bounds.Height - RowsTop - _insets.Bottom) / RowHeight));

    /// <summary>Ctrl+A, Edit ▸ Select All: the files of the active column (a folder chosen there closes its column).</summary>
    public void SelectAll()
    {
        if (_model is not { } model)
        {
            return;
        }
        _path.Choose(_path.Active);
        Select(() => model.Selection.SelectAll(_path.Files(_path.Active)));
        PathChanged(reveal: true);
        InvalidateVisual();
    }

    /// <summary>Moves the selection as an arrow key does (Quick Preview passes its arrows here: within the active column).</summary>
    public void MoveSelection(GridMove move)
    {
        var within = move switch
        {
            GridMove.Left => GridMove.Up,
            GridMove.Right => GridMove.Down,
            _ => move,
        };
        if (_path.Step(within, _model?.Selection.Focus, Page) is { } cursor)
        {
            GoTo(cursor, extending: false);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_model is not { } model || e.Handled)
        {
            return;
        }
        GridMove? move = e.Key switch
        {
            Key.Up => GridMove.Up,
            Key.Down => GridMove.Down,
            Key.Left => GridMove.Left,
            Key.Right => GridMove.Right,
            Key.PageUp => GridMove.PageUp,
            Key.PageDown => GridMove.PageDown,
            Key.Home => GridMove.Home,
            Key.End => GridMove.End,
            _ => null,
        };
        if (move is { } step && (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None)
        {
            var extending = e.KeyModifiers == KeyModifiers.Shift && step is not (GridMove.Left or GridMove.Right);
            if (_path.Step(step, model.Selection.Focus, Page) is { } cursor)
            {
                GoTo(cursor, extending);
            }
            e.Handled = true;
            return;
        }
        var opened = _path.OpenedFrom(_path.Active);
        if (e.Key == Key.Apps || (e.Key == Key.F10 && e.KeyModifiers == KeyModifiers.Shift))
        {
            if (opened is { } folder)
            {
                FolderMenuRequested?.Invoke(this, folder);
                e.Handled = true;
            }
            else if (model.Selection.Focus is { } file && model.Selection.Contains(file))
            {
                ContextMenuRequested?.Invoke(this, file);
                e.Handled = true;
            }
        }
        else if (e.Key == Key.A && e.KeyModifiers == KeyModifiers.Control)
        {
            SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && opened is { } shown)
        {
            // As the list: that folder shows.
            model.SelectFolder(shown);
            e.Handled = true;
        }
        else if (e.KeyModifiers == KeyModifiers.None && QuickPreviewKeyOf(e.Key) is { } key && model.OfferQuickPreviewKey(key))
        {
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && !model.Selection.IsEmpty)
        {
            model.Selection.Clear();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && model.Selection.Focus is { } focus)
        {
            model.Open(focus);
            e.Handled = true;
        }
    }

    private static QuickPreviewKey? QuickPreviewKeyOf(Key key) => key switch
    {
        Key.Space => QuickPreviewKey.Space,
        Key.Escape => QuickPreviewKey.Escape,
        Key.Enter => QuickPreviewKey.Enter,
        Key.F11 => QuickPreviewKey.FullScreen,
        _ => null,
    };

    /// <summary>Typing selects the next row of the active column whose name starts with what was typed (a pause starts over).</summary>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        var rows = _path.Rows(_path.Active);
        if (e.Handled || string.IsNullOrWhiteSpace(e.Text) || rows.Count == 0)
        {
            return;
        }
        var now = DateTime.UtcNow;
        _typed = now - _typedAt > TypingPause ? e.Text : _typed + e.Text;
        _typedAt = now;
        var current = _path.Cursor(_model?.Selection.Focus)?.Row;
        var start = _typed.Length == 1 ? (current ?? -1) + 1 : current ?? 0;
        for (var step = 0; step < rows.Count; step++)
        {
            var index = (start + step) % rows.Count;
            if (RowName(rows[index]).StartsWith(_typed, StringComparison.CurrentCultureIgnoreCase))
            {
                GoTo(new ColumnCursor(_path.Active, index), extending: false);
                e.Handled = true;
                return;
            }
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_model is not { } model)
        {
            return;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            // Ctrl+wheel sets the row height, as the size ruler does while the columns show.
            if (e.Delta.Y != 0)
            {
                model.SetListRowHeight(model.State.ListRowHeight + Math.Sign(e.Delta.Y) * JGSpacing.Xxs);
            }
            e.Handled = true;
            return;
        }
        var sideways = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? e.Delta.Y : e.Delta.X;
        if (sideways != 0)
        {
            Offset = new Vector(_offsetX - sideways * WheelStep, 0);
            RaiseScrollInvalidated(EventArgs.Empty);
        }
        else if (ColumnAt(e.GetPosition(this).X) is { } column)
        {
            SetScroll(column, Scroll(column) - e.Delta.Y * WheelStep);
        }
        e.Handled = true;
    }
}
