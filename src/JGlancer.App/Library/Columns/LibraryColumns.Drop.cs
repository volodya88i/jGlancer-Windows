using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using JGlancer.Design;

namespace JGlancer.App.Library.Columns;

/// <summary>
/// Files dropped on a folder row (rows or tiles dragged out of a pane, files from Explorer): moved or copied into that
/// folder through the file operations, as on the list's folder rows (Ctrl copies, Shift moves). The row under the
/// pointer gets the sidebar's drop ring; a folder row held under a drag opens its column, as Finder's spring-loaded
/// folders, so deeper folders can be reached. Anywhere else the pane's own drop applies.
/// </summary>
internal sealed partial class LibraryColumns
{
    private static readonly TimeSpan SpringDelay = TimeSpan.FromMilliseconds(700);

    private long? _dropFolder;
    private int _dropColumn;
    private DispatcherTimer? _spring;

    /// <summary>Moves (<c>false</c>) or copies (<c>true</c>) files into a folder (set by the window: file operations).</summary>
    public Func<IReadOnlyList<string>, string, bool, Task>? DropFiles { get; set; }

    private void AttachDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDropOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => SetDropFolder(null, 0));
        AddHandler(DragDrop.DropEvent, OnDropped);
    }

    /// <summary>The folder row under the pointer, its column, where it is on disk and the files dragged; null when it cannot take them.</summary>
    private (long Folder, int Column, string Path, List<string> Files)? DropTarget(DragEventArgs e)
    {
        var point = e.GetPosition(this);
        if (DropFiles is null || _model is not { } model || ColumnAt(point.X) is not { } column
            || RowAt(column, point.Y) is not { } index || _path.Rows(column)[index] is not { IsFolder: true } row
            || model.FolderOnDisk(row.Id) is not { } path)
        {
            return null;
        }
        var files = FileDrops.Files(e);
        return files.Count == 0 ? null : (row.Id, column, path, files);
    }

    private void OnDropOver(object? sender, DragEventArgs e)
    {
        if (DropTarget(e) is not { } target)
        {
            SetDropFolder(null, 0);
            return;
        }
        e.DragEffects = FileDrops.Copies(e, target.Files, target.Path) ? DragDropEffects.Copy : DragDropEffects.Move;
        e.Handled = true;
        SetDropFolder(target.Folder, target.Column);
    }

    private async void OnDropped(object? sender, DragEventArgs e)
    {
        var target = DropTarget(e);
        SetDropFolder(null, 0);
        if (target is not { } place || DropFiles is not { } drop)
        {
            return;
        }
        e.Handled = true;
        var copying = FileDrops.Copies(e, place.Files, place.Path);
        e.DragEffects = copying ? DragDropEffects.Copy : DragDropEffects.Move;
        await drop(place.Files, place.Path, copying);
    }

    private void SetDropFolder(long? folder, int column)
    {
        if (_dropFolder == folder)
        {
            return;
        }
        _dropFolder = folder;
        _dropColumn = column;
        _spring?.Stop();
        if (folder is { } id && _path.OpenedFrom(column) != id)
        {
            _spring ??= new DispatcherTimer(SpringDelay, DispatcherPriority.Input, (_, _) =>
            {
                _spring!.Stop();
                if (_dropFolder is { } held && _path.OpenedFrom(_dropColumn) != held)
                {
                    // Opened as a click would, without touching the selection being dragged.
                    _path.Open(_dropColumn, held);
                    PathChanged(reveal: true);
                }
            });
            _spring.Start();
        }
        InvalidateVisual();
    }

    /// <summary>The drop ring of the sidebar's rows, over a folder row taking a drop.</summary>
    private void DrawDropMark(DrawingContext context, double x, double width, double y, double height)
    {
        var wash = this.TryFindResource("JG.accent.wash", ActualThemeVariant, out var value) && value is IBrush brush ? brush : null;
        var inset = JGSpacing.Xxs;
        context.DrawRectangle(wash, new Pen(this.Brush(JGColor.Accent), JGMetrics.SelectionEdgeWidth),
            new Rect(x + inset + 1, y + 1, width - 2 * inset - 2, height - 2), JGMetrics.RadiusSmall, JGMetrics.RadiusSmall);
    }
}
