using System.Diagnostics;
using JGlancer.Core.Model;
using JGlancer.Core.Store;
using JGlancer.Core.Tests.Support;

namespace JGlancer.Platform.Tests;

/// <summary>
/// Folders like a video editor's (owner, 2026-12-10): many branches, media only three or four folders down (camera
/// cards: PRIVATE/M4ROOT/CLIP, CONTENTS/CLIPS001/AA0001), thousands of folders.
/// </summary>
public sealed class DeepTreeTests
{
    private static readonly string[] CardClips =
    [
        "Client A/Shoot 1/Card 1/PRIVATE/M4ROOT/CLIP/C0001.MP4",
        "Client A/Shoot 1/Card 2/PRIVATE/AVCHD/BDMV/STREAM/00000.MTS",
        "Client A/Shoot 2/Card 1/CONTENTS/CLIPS001/AA0001/AA000101.MXF",
        "Client B/2024/Day 1/Audio/Zoom/ZOOM0001.WAV",
        "Client B/2024/Day 1/Stills/DCIM/100CANON/IMG_0001.CR3",
    ];

    [Fact]
    public async Task MediaSeveralFoldersDownIsIndexedAndShownWithItsParents()
    {
        using var folder = new TemporaryDirectory();
        foreach (var clip in CardClips)
        {
            folder.Write(clip);
        }
        // Branches with no media at all, and project files beside the footage.
        Directory.CreateDirectory(folder.Full("Client A/Shoot 1/Card 1/PRIVATE/M4ROOT/THMBNL"));
        folder.Write("Client A/Shoot 1/Card 1/PRIVATE/M4ROOT/MEDIAPRO.XML");
        Directory.CreateDirectory(folder.Full("Client B/2024/Day 2/Empty/Still Empty"));
        folder.Write("Client B/Project.prproj");
        using var store = LibraryStore.InMemory();
        var scanner = Fixtures.Scanner(store);
        var (root, report) = await scanner.AddRootAsync(folder.Path);

        Assert.Equal(CardClips.Length, report.Added);
        Assert.Equal(0, report.UnreadableDirectories);
        var sidebar = await SidebarFoldersAsync(store, root.Id);
        var tree = FolderNode.Tree(sidebar)!;
        foreach (var clip in CardClips)
        {
            var path = LibraryPaths.ParentOf(clip);
            var shown = sidebar.Single(f => f.RelativePath == path);
            // Every folder on the way down is in the tree, so the sidebar can open down to the clip.
            Assert.Equal(path.Split('/').Length + 1, tree.PathTo(shown.Id)!.Count);
            Assert.Single(await store.AssetRefsAsync(new AssetQuery { Scope = QueryScope.InFolder(shown.Id, false) }));
        }
        Assert.DoesNotContain(sidebar, f => f.RelativePath.EndsWith("THMBNL", StringComparison.Ordinal) || f.RelativePath.Contains("Day 2", StringComparison.Ordinal));
        // The root with subfolders included holds every clip.
        Assert.Equal(CardClips.Length, (await store.AssetRefsAsync(new AssetQuery { Scope = QueryScope.InFolder(tree.Id, true) })).Count);
    }

    [Fact]
    public async Task ThousandsOfFoldersWithMediaOnlyAtTheBottom()
    {
        using var folder = new TemporaryDirectory();
        // 8 × 8 × 8 = 512 leaves, each four folders down with a clip, beside an empty twin: 1,609 folders.
        var leaves = 0;
        for (var a = 0; a < 8; a++)
        {
            for (var b = 0; b < 8; b++)
            {
                for (var c = 0; c < 8; c++)
                {
                    var branch = $"Project {a}/Reel {b}/Card {c}";
                    folder.Write($"{branch}/CLIP/clip {a}{b}{c}.mov");
                    Directory.CreateDirectory(folder.Full($"{branch}/THMBNL"));
                    leaves++;
                }
            }
        }
        using var store = LibraryStore.InMemory();
        var scanner = Fixtures.Scanner(store);
        var clock = Stopwatch.StartNew();
        var (root, report) = await scanner.AddRootAsync(folder.Path);
        clock.Stop();

        Assert.Equal(leaves, report.Added);
        Assert.Equal(1 + 8 + 64 + 512 * 3, report.Directories);
        var sidebar = await SidebarFoldersAsync(store, root.Id);
        // The root, 8 projects, 64 reels, 512 cards and their 512 CLIP folders; no THMBNL.
        Assert.Equal(1 + 8 + 64 + 512 + 512, sidebar.Count);
        Assert.Equal(leaves, (await store.AssetRefsAsync(new AssetQuery { Scope = QueryScope.InFolder(FolderNode.Tree(sidebar)!.Id, true) })).Count);
        TestContext.Current.SendDiagnosticMessage($"{report.Directories} folders scanned in {clock.ElapsedMilliseconds} ms");
    }

    /// <summary>
    /// A folder with the System attribute alone (a custom folder icon often sets it) shows in Explorer, but it and
    /// everything below it were left out; Hidden, alone or with System, still hides (W-132).
    /// </summary>
    [Fact]
    public async Task FoldersExplorerShowsAreScannedWhateverTheirSystemAttribute()
    {
        using var folder = new TemporaryDirectory();
        folder.Write("Client A/Shoot 1/Card 1/CLIP/shown.mov");
        folder.Write("Client A/Hidden/CLIP/hidden.mov");
        folder.Write("Client A/Protected/CLIP/protected.mov");
        folder.Write("Client A/Shoot 1/system file.mov");
        File.SetAttributes(folder.Full("Client A"), FileAttributes.Directory | FileAttributes.System);
        File.SetAttributes(folder.Full("Client A/Shoot 1/Card 1"), FileAttributes.Directory | FileAttributes.System);
        File.SetAttributes(folder.Full("Client A/Hidden"), FileAttributes.Directory | FileAttributes.Hidden);
        File.SetAttributes(folder.Full("Client A/Protected"), FileAttributes.Directory | FileAttributes.Hidden | FileAttributes.System);
        File.SetAttributes(folder.Full("Client A/Shoot 1/system file.mov"), FileAttributes.System);
        using var store = LibraryStore.InMemory();
        var scanner = Fixtures.Scanner(store);
        await scanner.AddRootAsync(folder.Path);

        Assert.Equal(["shown.mov", "system file.mov"], await NamesAsync(store));
    }

    /// <summary>
    /// Names that end with a dot or a space (a Mac or a NAS can make them): Windows trims them from a path that lacks
    /// \\?\, so such a folder could not be listed and everything in it was left out. Paths over 260 characters too.
    /// </summary>
    [Fact]
    public async Task FoldersWhoseNamesEndWithADotOrASpaceAndLongPathsAreScanned()
    {
        using var folder = new TemporaryDirectory();
        var odd = folder.Full("Shoot 1 /Card./PRIVATE /CLIP");
        Directory.CreateDirectory(@"\\?\" + odd);
        File.WriteAllText(@"\\?\" + odd + @"\clip.mov", "content");
        var longBranch = string.Join('/', Enumerable.Range(1, 5).Select(i => $"2024-05-1{i} Wedding of a long named couple - Camera {i} footage card"));
        folder.Write(longBranch + "/CLIP/long.mov");
        Assert.True(folder.Full(longBranch).Length > 260);
        using var store = LibraryStore.InMemory();
        var scanner = Fixtures.Scanner(store);
        var (root, report) = await scanner.AddRootAsync(folder.Path);
        try
        {
            Assert.Equal(0, report.UnreadableDirectories);
            Assert.Equal(["clip.mov", "long.mov"], await NamesAsync(store));
            Assert.Contains(await SidebarFoldersAsync(store, root.Id), f => f.RelativePath == "Shoot 1 /Card./PRIVATE /CLIP");
            // Identity matching and stage 2 read the file too.
            Assert.NotNull(Core.Scanning.QuickHash.Compute(odd + @"\clip.mov"));
            Assert.False((await scanner.ScanAsync(root.Id)).HasChanges);
        }
        finally
        {
            Directory.Delete(@"\\?\" + folder.Full("Shoot 1 "), recursive: true);
        }
    }

    /// <summary>
    /// A folder this user may not list (a drive from another PC whose folders only their old owner may open): it is
    /// left out, the rest is scanned, and the scan a watch starts with reports where it is, for the status bar.
    /// </summary>
    [Fact]
    public async Task FoldersWithoutAccessAreReportedAndTheRestIsScanned()
    {
        using var folder = new TemporaryDirectory();
        folder.Write("Client A/Card 1/CLIP/a.mov");
        folder.Write("Client A/Card 2/CLIP/b.mov");
        folder.Write("Client B/Card 1/CLIP/c.mov");
        var locked = folder.Full("Client A/Card 2");
        var user = "*" + System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
        Run("icacls.exe", locked, "/deny", user + ":(RD)");
        try
        {
            using var store = LibraryStore.InMemory();
            var scanner = Fixtures.Scanner(store);
            var root = await scanner.RegisterRootAsync(folder.Path);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var first = new TaskCompletionSource<Core.Scanning.WatchUpdate>();
            var watch = scanner.WatchAsync(root.Id, update => first.TrySetResult(update), stop.Token);
            var update = await first.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            await stop.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => watch);

            Assert.True(update.IsInitial);
            Assert.Equal(1, update.Report.UnreadableDirectories);
            Assert.Equal(["Client A/Card 2"], update.Report.Unreadable);
            Assert.Equal(["a.mov", "c.mov"], await NamesAsync(store));
        }
        finally
        {
            Run("icacls.exe", locked, "/remove:d", user);
        }
    }

    private static void Run(string file, params string[] arguments)
    {
        var start = new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        using var process = System.Diagnostics.Process.Start(start)!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    /// <summary>
    /// The friend added one card folder, then could not add the project above it (W-134): now the project is added and
    /// the card folder becomes part of it; its files keep their ids, and only the files beside it are new.
    /// </summary>
    [Fact]
    public async Task AddingTheFolderAboveALibraryFolderTakesItIn()
    {
        using var folder = new TemporaryDirectory();
        foreach (var clip in CardClips)
        {
            folder.Write(clip);
        }
        using var store = LibraryStore.InMemory();
        var scanner = Fixtures.Scanner(store);
        var (card, _) = await scanner.AddRootAsync(folder.Full("Client A/Shoot 1/Card 1"));
        var before = (await store.AssetsAsync((await store.AssetRefsAsync(new AssetQuery())).Select(r => r.Id).ToList())).Single();

        await Assert.ThrowsAsync<RootOverlapsException>(() => scanner.RegisterRootAsync(folder.Path));
        var root = await scanner.RegisterRootAsync(folder.Path, absorbContained: true);
        var report = await scanner.ScanAsync(root.Id);

        Assert.Equal([root.Id], (await store.RootsAsync()).Select(r => r.Id));
        Assert.Equal(CardClips.Length - 1, report.Added);
        Assert.Equal(1, report.Unchanged);
        Assert.Equal(0, report.Missing);
        Assert.Equal(before.Id, (await store.AssetsAsync((await store.AssetRefsAsync(new AssetQuery { Search = "C0001" })).Select(r => r.Id).ToList())).Single().Id);
        Assert.Equal(folder.Full(CardClips[0]), await store.FilePathAsync(before.Id), ignoreCase: true);
        Assert.Contains(await SidebarFoldersAsync(store, root.Id), f => f.RelativePath == "Client A/Shoot 1/Card 1/PRIVATE/M4ROOT/CLIP");
        Assert.DoesNotContain(await store.FoldersAsync(card.Id), _ => true);
    }

    [Fact]
    public void PathsWithNamesEndingWithADotOrASpaceKeepThem()
    {
        Assert.Equal(@"\\?\D:\Shoot 1 \Card.\a.mov", LibraryPaths.ForFileSystem(@"D:\Shoot 1 \Card.\a.mov"));
        Assert.Equal(@"\\?\UNC\nas\share\Card.\a.mov", LibraryPaths.ForFileSystem(@"\\nas\share\Card.\a.mov"));
        Assert.Equal(@"D:\Shoot 1\Card\a.mov", LibraryPaths.ForFileSystem(@"D:\Shoot 1\Card\a.mov"));
        Assert.Equal(@"D:\Shoot\..\Card.\a.mov", LibraryPaths.ForFileSystem(@"D:\Shoot\..\Card.\a.mov"));
        Assert.Equal(@"\\?\D:\Card.", LibraryPaths.ForFileSystem(@"\\?\D:\Card."));
        Assert.Equal(@"relative\Card.", LibraryPaths.ForFileSystem(@"relative\Card."));
    }

    /// <summary>
    /// A name with half an emoji (a program cut it short) made the whole scan fail: a folder being added never showed,
    /// and in a folder already added everything after it was left out.
    /// </summary>
    [Fact]
    public async Task NamesThatAreNoValidTextAreReportedAndTheRestIsScanned()
    {
        using var folder = new TemporaryDirectory();
        folder.Write("A Before/Deep/Deeper/a.mov");
        folder.Write("Broken \uD83C folder/Inside/b.mov");
        folder.Write("Zed/Card/CLIP/clip \uDC00.mov");
        folder.Write("Zed/Card/CLIP/c.mov");
        folder.Write("Zed/notes \uD800.txt");
        using var store = LibraryStore.InMemory();
        var scanner = Fixtures.Scanner(store);
        var (root, report) = await scanner.AddRootAsync(folder.Path);

        Assert.Equal(["a.mov", "c.mov"], await NamesAsync(store));
        Assert.Equal(2, report.UnusableNames);
        Assert.Equal(["Broken � folder", "Zed/Card/CLIP/clip �.mov"], report.Unreadable.Order(StringComparer.Ordinal));
        Assert.Equal(["", "A Before", "A Before/Deep", "A Before/Deep/Deeper", "Zed", "Zed/Card", "Zed/Card/CLIP"],
            (await SidebarFoldersAsync(store, root.Id)).Select(f => f.RelativePath).Order(StringComparer.Ordinal));
        Assert.False((await scanner.ScanAsync(root.Id)).HasChanges);
    }

    private static async Task<List<string>> NamesAsync(LibraryStore store) =>
        [.. (await store.AssetsAsync((await store.AssetRefsAsync(new AssetQuery())).Select(r => r.Id).ToList())).Select(a => a.Name).Order(StringComparer.Ordinal)];

    /// <summary>The folders the sidebar shows for a root (its first observed value).</summary>
    private static async Task<IReadOnlyList<Folder>> SidebarFoldersAsync(LibraryStore store, long rootId)
    {
        await foreach (var folders in store.ObserveFolders(rootId, TestContext.Current.CancellationToken))
        {
            return folders;
        }
        throw new InvalidOperationException("no folders");
    }
}
