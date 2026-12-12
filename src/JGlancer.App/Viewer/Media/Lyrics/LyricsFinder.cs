using System.Net;
using System.Text;
using JGlancer.App.Shell;
using JGlancer.Core.Lyrics;
using JGlancer.Core.Store;

namespace JGlancer.App.Viewer.Media.Lyrics;

/// <summary>Where a song's text came from (the credit under it).</summary>
internal enum LyricsSource
{
    File,
    Tags,
    LrcLib,
}

/// <summary>What the search ended with.</summary>
internal enum LyricsState
{
    /// <summary>A text (or an instrumental) to show.</summary>
    Found,

    /// <summary>Nowhere: no file, no tags, nothing at LRCLIB (or looking there is off).</summary>
    NotFound,

    /// <summary>Nothing here, and the user has not said yet whether lrclib.net may be asked.</summary>
    NeedsConsent,

    /// <summary>LRCLIB could not be reached (offline, busy): nothing is remembered, the next song tries again.</summary>
    Unreachable,
}

/// <summary>What the player knows of a song: its tags as mpv read them (null when it has not opened it) and its length.</summary>
internal sealed record SongInfo(string? Title, string? Artist, string? Album, double? Duration);

/// <summary>A search's answer.</summary>
internal sealed record LyricsResult(LyricsState State, SongLyrics? Lyrics = null, LyricsSource? Source = null);

/// <summary>
/// Finds a song's text (W-137), first where it lies on this PC, then online: a <c>.lrc</c> file beside the song (same
/// name), the text in its tags, the library's memory of what LRCLIB answered for this version of the file, and LRCLIB
/// itself when the user allowed it. Synced text wins over plain text wherever that came from. A miss at LRCLIB is
/// asked again only after <see cref="RetryMissAfter"/>. File reads and requests run off the UI thread.
/// </summary>
internal static class LyricsFinder
{
    /// <summary>LRCLIB may learn a song later: a miss is asked again after this.</summary>
    private static readonly TimeSpan RetryMissAfter = TimeSpan.FromDays(7);

    private static readonly HttpClient Client = NewClient();

    /// <summary>
    /// Texts found this run, by path (with the file's version), so going back to a song shows its text at once. Misses
    /// are not kept: a <c>.lrc</c> put beside the song shows the next time it plays.
    /// </summary>
    private static readonly Dictionary<string, (long Size, long Ticks, LyricsResult Result)> Known = [];

    private static HttpClient NewClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", LrcLib.UserAgent(AboutWindow.Version));
        return client;
    }

    /// <summary>The library's store; set when the app starts.</summary>
    public static LibraryStore? Store { get; set; }

    /// <summary>The text found for this song earlier in this run, or null; no file is touched (it runs on the UI thread).</summary>
    public static LyricsResult? Remembered(string path)
    {
        lock (Known)
        {
            return Known.TryGetValue(path, out var known) ? known.Result : null;
        }
    }

    private static LyricsResult? Recall((string Path, long Size, long Ticks) key)
    {
        lock (Known)
        {
            return Known.TryGetValue(key.Path, out var known) && known.Size == key.Size && known.Ticks == key.Ticks ? known.Result : null;
        }
    }

    /// <summary>
    /// The text of the song at <paramref name="path"/>. It is looked up by the song's own tags, read here; the player's
    /// <paramref name="song"/> (its tags as mpv read them, and the length) fills what those lack, the file name what
    /// both lack. <paramref name="online"/> is the user's answer about lrclib.net (null: not asked yet). Never throws for
    /// a file or the network.
    /// </summary>
    public static async Task<LyricsResult> FindAsync(string path, SongInfo song, bool? online, CancellationToken cancellation)
    {
        if (await Task.Run(() => Version(path), cancellation).ConfigureAwait(false) is not { } version)
        {
            return new LyricsResult(LyricsState.NotFound);
        }
        var key = (path, version.Size, version.Ticks);
        if (Recall(key) is { } known)
        {
            return known;
        }
        var (local, query) = await Task.Run(() => (Local(path), Query(path, song)), cancellation).ConfigureAwait(false);
        if (local is { Lyrics.IsSynced: true })
        {
            return Keep(key, local);
        }
        LyricsResult? fromLrcLib = null;
        if (Store is { } store && await store.LyricsAsync(path, version.Size, version.Ticks).ConfigureAwait(false) is { } stored)
        {
            // A miss holds for a week, and only for the same query (better tags or a better lookup ask again).
            var fresh = stored.Found || (stored.Query == query?.Key
                && DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(stored.AskedAt) < RetryMissAfter);
            if (fresh)
            {
                fromLrcLib = stored.Lyrics is { } cached ? new LyricsResult(LyricsState.Found, cached, LyricsSource.LrcLib) : new LyricsResult(LyricsState.NotFound);
            }
        }
        if (fromLrcLib is null && query is not null)
        {
            if (online is null)
            {
                // Plain text found here shows; the question about lrclib.net waits for a song with none.
                return local ?? new LyricsResult(LyricsState.NeedsConsent);
            }
            if (online == true)
            {
                fromLrcLib = await AskAsync(path, version, query, cancellation).ConfigureAwait(false);
            }
        }
        // Synced text from LRCLIB beats plain text here; plain text here beats plain text from LRCLIB.
        var result = fromLrcLib is { Lyrics.IsSynced: true } or { Lyrics.IsInstrumental: true } ? fromLrcLib
            : local ?? (fromLrcLib is { State: LyricsState.Found } ? fromLrcLib : null);
        if (result is not null)
        {
            return Keep(key, result);
        }
        return fromLrcLib is { State: LyricsState.Unreachable } unreachable ? unreachable : new LyricsResult(LyricsState.NotFound);
    }

    private static LyricsResult Keep((string Path, long Size, long Ticks) key, LyricsResult result)
    {
        if (result.State == LyricsState.Found)
        {
            lock (Known)
            {
                Known[key.Path] = (key.Size, key.Ticks, result);
            }
        }
        return result;
    }

    /// <summary>The query from the song's tags, the player's, and its file name (blocking: off the UI thread).</summary>
    private static LyricsQuery? Query(string path, SongInfo song)
    {
        Platform.Windows.AudioTags.Tags? tags = null;
        try
        {
            tags = Platform.Windows.AudioTags.Read(path);
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            // Tags Windows cannot read: the player's, or the file name.
        }
        return LyricsQuery.For(tags?.Title ?? song.Title, tags?.Artist ?? song.Artist, tags?.Album ?? song.Album, song.Duration, path);
    }

    /// <summary>A <c>.lrc</c> beside the song, else the text in its tags (either may be synced or plain).</summary>
    private static LyricsResult? Local(string path)
    {
        LyricsResult? plain = null;
        var file = Path.ChangeExtension(path, ".lrc");
        if (File.Exists(file) && ReadText(file) is { } text && LrcParser.Parse(text) is { } fromFile)
        {
            if (fromFile.IsSynced)
            {
                return new LyricsResult(LyricsState.Found, fromFile, LyricsSource.File);
            }
            plain = new LyricsResult(LyricsState.Found, fromFile, LyricsSource.File);
        }
        try
        {
            if (Platform.Windows.AudioTags.ReadLyrics(path) is { } tagged && LrcParser.Parse(tagged) is { } fromTags && (fromTags.IsSynced || plain is null))
            {
                return new LyricsResult(LyricsState.Found, fromTags, LyricsSource.Tags);
            }
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            // A file Windows cannot read the tags of: no text there.
        }
        return plain;
    }

    /// <summary>A text file as UTF-8, or in Windows' own code page when it is not (older Russian LRC files are).</summary>
    private static string? ReadText(string file)
    {
        try
        {
            var info = new FileInfo(file);
            if (info.Length > 1 << 20)
            {
                return null;
            }
            var bytes = File.ReadAllBytes(file);
            try
            {
                return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿');
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(0).GetString(bytes);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The exact lookup, then a search, then a search by the first artist, then a free-text search; the answer (or the
    /// miss) is kept in the library.
    /// </summary>
    private static async Task<LyricsResult> AskAsync(string path, (long Size, long Ticks) version, LyricsQuery query, CancellationToken cancellation)
    {
        LrcLibRecord? record = null;
        try
        {
            if (LrcLib.GetUrl(query) is { } exact)
            {
                using var answer = await Client.GetAsync(exact, cancellation).ConfigureAwait(false);
                if (answer.IsSuccessStatusCode)
                {
                    record = LrcLib.ParseRecord(await answer.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false));
                }
                else if (answer.StatusCode != HttpStatusCode.NotFound)
                {
                    return new LyricsResult(LyricsState.Unreachable);
                }
            }
            if (record?.Lyrics is null)
            {
                using var answer = await Client.GetAsync(LrcLib.SearchUrl(query), cancellation).ConfigureAwait(false);
                if (!answer.IsSuccessStatusCode)
                {
                    return new LyricsResult(LyricsState.Unreachable);
                }
                record = LrcLib.Best(LrcLib.ParseSearch(await answer.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false)), query);
            }
            // Several artists in the tags, LRCLIB may list only the first.
            if (record?.Lyrics is null && query.WithFirstArtist is { } first)
            {
                using var answer = await Client.GetAsync(LrcLib.SearchUrl(first), cancellation).ConfigureAwait(false);
                if (!answer.IsSuccessStatusCode)
                {
                    return new LyricsResult(LyricsState.Unreachable);
                }
                record = LrcLib.Best(LrcLib.ParseSearch(await answer.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false)), first);
            }
            // Last, one free-text search by artist and title together; the same checks pick the record.
            if (record?.Lyrics is null && LrcLib.LooseSearchUrl(query) is { } loose)
            {
                using var answer = await Client.GetAsync(loose, cancellation).ConfigureAwait(false);
                if (!answer.IsSuccessStatusCode)
                {
                    return new LyricsResult(LyricsState.Unreachable);
                }
                record = LrcLib.Best(LrcLib.ParseSearch(await answer.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false)), query);
            }
        }
        catch (Exception error) when ((error is HttpRequestException or TaskCanceledException) && !cancellation.IsCancellationRequested)
        {
            return new LyricsResult(LyricsState.Unreachable);
        }
        var lyrics = record?.Lyrics;
        if (Store is { } store)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await store.SaveLyricsAsync(path, version.Size, version.Ticks, lyrics is null
                ? new StoredLyrics(false, false, null, null, now, query.Key)
                : new StoredLyrics(true, record!.Instrumental, record.SyncedLyrics, record.PlainLyrics, now, query.Key)).ConfigureAwait(false);
        }
        return lyrics is null ? new LyricsResult(LyricsState.NotFound) : new LyricsResult(LyricsState.Found, lyrics, LyricsSource.LrcLib);
    }

    private static (long Size, long Ticks)? Version(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? (file.Length, file.LastWriteTimeUtc.Ticks) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
