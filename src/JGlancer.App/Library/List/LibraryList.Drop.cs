using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using JGlancer.Design;

namespace JGlancer.App.Library.List;

/// <summary>
/// Files dropped on a folder row (rows or tiles dragged out of a pane, files from Explorer): moved or copied into that
/// folder through the file operations, as on the sidebar's rows (Ctrl copies, Shift moves). The row under the pointer
/// gets the sidebar's drop ring; a folded folder row held under a drag unfolds, so its subfolders can be reached.
/// Anywhere else the pane's own drop applies.
/// </summary>
internal sealed partial class LibraryList
{
    private static readonly TimeSpan UnfoldDelay = TimeSpan.FromMilliseconds(700);

    private long? _dropFolder;
    private DispatcherTimer? _unfold;

    /// <summary>Moves (<c>false</c>) or copies (<c>true</c>) files into a folder (set by the window: file operations).</summary>
    public Func<IReadOnlyList<string>, string, bool, Task>? DropFiles { get; set; }

    private void AttachDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDropOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => SetDropFolder(null));
        AddHandler(DragDrop.DropEvent, OnDropped);
    }

    /// <summary>The folder row under the pointer, where it is on disk and the files dragged; null when it cannot take them.</summary>
    private (long Folder, string Path, List<string> Files)? DropTarget(DragEventArgs e)
    {
        if (DropFiles is null || _model is not { } model || RowAt(e.GetPosition(this)) is not { } index
            || _visible[index].Row is not { IsFolder: true } row || model.FolderOnDisk(row.Id) is not { } path)
        {
            return null;
        }
        var files = FileDrops.Files(e);
        return files.Count == 0 ? null : (row.Id, path, files);
    }

    private void OnDropOver(object? sender, DragEventArgs e)
    {
        if (DropTarget(e) is not { } target)
        {
            SetDropFolder(null);
            return;
        }
        e.DragEffects = FileDrops.Copies(e, target.Files, target.Path) ? DragDropEffects.Copy : DragDropEffects.Move;
        e.Handled = true;
        SetDropFolder(target.Folder);
    }

    private async void OnDropped(object? sender, DragEventArgs e)
    {
        var target = DropTarget(e);
        SetDropFolder(null);
        if (target is not { } place || DropFiles is not { } drop)
        {
            return;
        }
        e.Handled = true;
        var copying = FileDrops.Copies(e, place.Files, place.Path);
        e.DragEffects = copying ? DragDropEffects.Copy : DragDropEffects.Move;
        await drop(place.Files, place.Path, copying);
    }

    private void SetDropFolder(long? folder)
    {
        if (_dropFolder == folder)
        {
            return;
        }
        _dropFolder = folder;
        _unfold?.Stop();
        if (folder is { } id && _model is { } model && !model.ListExpanded.Contains(id))
        {
            _unfold ??= new DispatcherTimer(UnfoldDelay, DispatcherPriority.Input, (_, _) =>
            {
                _unfold!.Stop();
                if (_dropFolder is { } held && _model?.ListExpanded.Contains(held) == false)
                {
                    Toggle(held);
                }
            });
            _unfold.Start();
        }
        InvalidateVisual();
    }

    /// <summary>The drop ring of the sidebar's rows, over a folder row taking a drop.</summary>
    private void DrawDropMark(DrawingContext context, double y, double height)
    {
        var wash = this.TryFindResource("JG.accent.wash", ActualThemeVariant, out var value) && value is IBrush brush ? brush : null;
        var inset = JGSpacing.Xxs;
        context.DrawRectangle(wash, new Pen(this.Brush(JGColor.Accent), 2),
            new Rect(inset + 1, y + 1, Bounds.Width - 2 * inset - 2, height - 2), JGMetrics.RadiusSmall, JGMetrics.RadiusSmall);
    }
}
