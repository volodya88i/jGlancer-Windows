using JGlancer.Core.Store;

namespace JGlancer.Core.Tests.Store;

/// <summary>Song texts found online, kept by path for one version of the file (W-137).</summary>
public sealed class LyricsCacheTests
{
    [Fact]
    public async Task AnAnswerIsKeptForThatVersionOfTheFile()
    {
        using var store = LibraryStore.InMemory();
        Assert.Null(await store.LyricsAsync(@"C:\m\song.mp3", 10, 20));
        await store.SaveLyricsAsync(@"C:\m\song.mp3", 10, 20, new StoredLyrics(true, false, "[00:01.00]Hi", "Hi", 5));
        var kept = await store.LyricsAsync(@"C:\m\song.mp3", 10, 20);
        Assert.Equal(new StoredLyrics(true, false, "[00:01.00]Hi", "Hi", 5), kept);
        Assert.True(kept!.Lyrics!.IsSynced);
        // The file changed: the answer is for another version.
        Assert.Null(await store.LyricsAsync(@"C:\m\song.mp3", 11, 20));
    }

    [Fact]
    public async Task AMissAndAnInstrumentalAreKeptToo()
    {
        using var store = LibraryStore.InMemory();
        await store.SaveLyricsAsync(@"C:\m\a.mp3", 1, 1, new StoredLyrics(false, false, null, null, 7));
        await store.SaveLyricsAsync(@"C:\m\b.mp3", 1, 1, new StoredLyrics(true, true, null, null, 8));
        var miss = await store.LyricsAsync(@"C:\m\a.mp3", 1, 1);
        Assert.False(miss!.Found);
        Assert.Null(miss.Lyrics);
        Assert.True((await store.LyricsAsync(@"C:\m\b.mp3", 1, 1))!.Lyrics!.IsInstrumental);
        // What a miss was asked by is kept with it.
        await store.SaveLyricsAsync(@"C:\m\c.mp3", 1, 1, new StoredLyrics(false, false, null, null, 9, "2|t|a||100|tags"));
        Assert.Equal("2|t|a||100|tags", (await store.LyricsAsync(@"C:\m\c.mp3", 1, 1))!.Query);
        // Asked again: the new answer replaces the old.
        await store.SaveLyricsAsync(@"C:\m\a.mp3", 1, 1, new StoredLyrics(true, false, null, "Words", 9));
        Assert.Equal("Words", (await store.LyricsAsync(@"C:\m\a.mp3", 1, 1))!.Lyrics!.Lines[0].Text);
    }
}
