using System.Globalization;
using JGlancer.Core.Model;

namespace JGlancer.Core.Tests.Model;

/// <summary>The column view's columns and keys (W-135), and its names shortened in the middle.</summary>
public sealed class ColumnPathTests
{
    private static Folder Folder(long id, string name, long? parent) => new(id, 1, parent, name, name, AssetState.Present);

    /// <summary>Music ▸ Album A ▸ Disc 2, Music ▸ Album B, Music ▸ Empty (no files of the query).</summary>
    private static readonly FolderNode Tree = new(Folder(1, "Music", null),
    [
        new FolderNode(Folder(2, "Album A", 1), [new FolderNode(Folder(4, "Disc 2", 2), null)]),
        new FolderNode(Folder(3, "Album B", 1), null),
        new FolderNode(Folder(5, "Empty", 1), null),
    ]);

    private static readonly AssetRef[] Refs =
    [
        new(10, MediaKind.Audio, 1),
        new(11, MediaKind.Audio, 2),
        new(12, MediaKind.Audio, 4),
        new(13, MediaKind.Audio, 3),
        new(14, MediaKind.Audio, 2),
    ];

    private static ListRow F(long id) => new(true, id);

    private static ListRow A(long id) => new(false, id);

    private static ColumnPath Path() => new(new ListOutline(Refs, Tree));

    [Fact]
    public void TheFirstColumnListsTheFolderShown()
    {
        var path = Path();
        Assert.Equal((1, 0), (path.Count, path.Active));
        Assert.Equal([F(2), F(3), A(10)], path.Rows(0));
        Assert.Null(path.FolderOf(0));
        Assert.Empty(path.Rows(1));
    }

    [Fact]
    public void AFolderChosenOpensTheNextColumnAndClosesTheDeeperOnes()
    {
        var path = Path();
        path.Open(0, 2);
        Assert.Equal((2, 0), (path.Count, path.Active));
        Assert.Equal([F(4), A(11), A(14)], path.Rows(1));
        Assert.Equal(2, path.FolderOf(1));
        path.Open(1, 4);
        Assert.Equal([A(12)], path.Rows(2));
        Assert.Equal((3, 1), (path.Count, path.Active));
        path.Open(0, 3);
        Assert.Equal([3L], path.Opened);
        Assert.Equal([A(13)], path.Rows(1));
    }

    [Fact]
    public void OnlyAFolderRowOfTheColumnOpens()
    {
        var path = Path();
        path.Open(0, 4);
        path.Open(0, 5);
        path.Open(3, 2);
        Assert.Empty(path.Opened);
    }

    [Fact]
    public void AFileChosenClosesTheColumnsAfterIts()
    {
        var path = Path();
        path.Open(0, 2);
        path.Open(1, 4);
        path.Choose(1);
        Assert.Equal([2L], path.Opened);
        Assert.Equal(1, path.Active);
        Assert.Equal([11L, 14L], path.Files(1).Ids);
    }

    [Fact]
    public void RevealOpensTheFoldersDownToAFile()
    {
        var path = Path();
        Assert.True(path.Reveal(12));
        Assert.Equal([2L, 4L], path.Opened);
        Assert.Equal(2, path.Active);
        Assert.Equal((2, 1, 0), (path.ColumnOf(12), path.ColumnOf(11), path.ColumnOf(10)));
        Assert.Null(path.ColumnOf(13));
        Assert.False(path.Reveal(99));
        Assert.True(path.Reveal(10));
        Assert.Empty(path.Opened);
        Assert.Equal(0, path.Active);
    }

    [Fact]
    public void ArrowsMoveWithinAColumnAndBetweenColumns()
    {
        var path = Path();
        // Nothing chosen: ↓ takes the first row, a folder, which opens.
        var first = path.Step(GridMove.Down, null, 10);
        Assert.Equal(new ColumnCursor(0, 0), first);
        Assert.Equal(F(2), path.Go(first!.Value));
        Assert.Equal([2L], path.Opened);
        Assert.Equal(new ColumnCursor(0, 1), path.Step(GridMove.Down, null, 10));
        Assert.Equal(new ColumnCursor(0, 0), path.Step(GridMove.Up, null, 10));
        Assert.Equal(new ColumnCursor(0, 2), path.Step(GridMove.End, null, 10));
        Assert.Equal(new ColumnCursor(0, 2), path.Step(GridMove.PageDown, null, 10));
        // → into the folder's column: its first row, another folder, opens a third column.
        var inner = path.Step(GridMove.Right, null, 10)!.Value;
        Assert.Equal(new ColumnCursor(1, 0), inner);
        path.Go(inner);
        Assert.Equal([2L, 4L], path.Opened);
        Assert.Equal(1, path.Active);
        // → onto a file: chosen, its column active.
        var file = path.Step(GridMove.Right, null, 10)!.Value;
        Assert.Equal(A(12), path.Go(file));
        Assert.Equal([2L, 4L], path.Opened);
        Assert.Equal(2, path.Active);
        Assert.Null(path.Step(GridMove.Right, 12, 10));
        // ← back to the folder chosen before it; the columns stay open.
        var back = path.Step(GridMove.Left, 12, 10)!.Value;
        Assert.Equal(new ColumnCursor(1, 0), back);
        path.Go(back);
        Assert.Equal([2L, 4L], path.Opened);
        Assert.Equal(1, path.Active);
        path.Go(path.Step(GridMove.Left, null, 10)!.Value);
        Assert.Equal(0, path.Active);
        Assert.Null(path.Step(GridMove.Left, null, 10));
        // → again: to the folder still chosen in the next column.
        Assert.Equal(new ColumnCursor(1, 0), path.Step(GridMove.Right, null, 10));
        // ↓ in the second column from Disc 2 to the first file.
        path.Go(new ColumnCursor(1, 0));
        var down = path.Step(GridMove.Down, null, 10)!.Value;
        Assert.Equal(A(11), path.Go(down));
        Assert.Equal([2L], path.Opened);
        Assert.Equal(1, path.Active);
    }

    [Fact]
    public void NewRowsKeepTheFoldersThatAreStillThere()
    {
        var path = Path();
        path.Reveal(12);
        // Disc 2 lost its file: the columns stop at Album A.
        var fewer = path.With(new ListOutline(Refs.Where(r => r.Id != 12).ToList(), Tree));
        Assert.Equal([2L], fewer.Opened);
        Assert.Equal(1, fewer.Active);
        var flat = path.With(new ListOutline(Refs, null));
        Assert.Equal((1, 0), (flat.Count, flat.Active));
        Assert.Equal(Refs.Select(r => A(r.Id)), flat.Rows(0));
        Assert.Null(flat.Step(GridMove.Right, 10, 10));
    }

    [Fact]
    public void TheColumnViewAndItsWidthAreRestored()
    {
        var state = new LibraryViewState { ViewMode = LibraryViewMode.Columns, ColumnWidth = 300 };
        var decoded = LibraryViewState.FromJson(state.ToJson());
        Assert.Equal((LibraryViewMode.Columns, 300.0), (decoded.ViewMode, decoded.ColumnWidth));
        Assert.Equal(ColumnLayout.DefaultWidth, LibraryViewState.FromJson("""{"viewMode":"List"}""").ColumnWidth);
    }

    [Fact]
    public void ANameThatFitsStaysWhole() =>
        Assert.Equal("short.png", MiddleEllipsis.Fit("short.png", 9, s => s.Length));

    [Fact]
    public void ALongNameLosesItsMiddle()
    {
        var shortened = MiddleEllipsis.Fit("com.apple.desktop.admin.png", 20, s => s.Length);
        Assert.Equal("com.apple.…admin.png", shortened);
        Assert.Equal("…", MiddleEllipsis.Fit("abc", 0.5, s => s.Length));
        Assert.Equal("", MiddleEllipsis.Fit("", 0, s => s.Length));
    }

    [Fact]
    public void ANameIsCutBetweenWholeCharacters()
    {
        static double Elements(string s) => new StringInfo(s).LengthInTextElements;
        var shortened = MiddleEllipsis.Fit("😀😀😀😀😀😀", 4, Elements);
        Assert.Equal("😀😀…😀", shortened);
        Assert.True(Utf16Text.IsWellFormed(shortened));
    }
}
