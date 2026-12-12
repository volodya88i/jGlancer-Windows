using JGlancer.Core.Lyrics;

namespace JGlancer.Core.Store;

/// <summary>
/// What LRCLIB answered for a song (W-137): its text (synced LRC and plain), that it is an instrumental, or that it had
/// nothing (<see cref="Found"/> false), when it was asked (Unix milliseconds) and by what (<see cref="LyricsQuery.Key"/>;
/// null for answers kept before the query was).
/// </summary>
public sealed record StoredLyrics(bool Found, bool Instrumental, string? Synced, string? Plain, long AskedAt, string? Query = null)
{
    /// <summary>The text, or null for a miss.</summary>
    public SongLyrics? Lyrics => !Found ? null
        : Instrumental ? SongLyrics.Instrumental
        : LrcParser.Parse(Synced) is { IsSynced: true } synced ? synced : LrcParser.Parse(Plain);
}

/// <summary>Song texts found online (W-137), by path and only while the file keeps its size and modification time.</summary>
public sealed partial class LibraryStore
{
    /// <summary>What was answered for this version of the file, or null when it was never asked.</summary>
    public Task<StoredLyrics?> LyricsAsync(string path, long size, long modifiedTicks)
    {
        ArgumentNullException.ThrowIfNull(path);
        return ReadAsync<StoredLyrics?>(connection => Sql.Rows(connection,
            "SELECT found, instrumental, synced, plain, asked_at, query FROM lyrics WHERE path = @path AND size = @size AND mtime = @mtime",
            r => new StoredLyrics(r.GetInt32(0) != 0, r.GetInt32(1) != 0, r.IsDBNull(2) ? null : r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3), r.GetInt64(4), r.IsDBNull(5) ? null : r.GetString(5)),
            [("@path", path), ("@size", size), ("@mtime", modifiedTicks)]).FirstOrDefault());
    }

    /// <summary>Keeps the answer for this version of the file, replacing any earlier one.</summary>
    public Task SaveLyricsAsync(string path, long size, long modifiedTicks, StoredLyrics lyrics)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(lyrics);
        return WriteAsync(connection => Sql.Execute(connection,
            """
            INSERT OR REPLACE INTO lyrics (path, size, mtime, found, instrumental, synced, plain, asked_at, query)
            VALUES (@path, @size, @mtime, @found, @instrumental, @synced, @plain, @asked, @query)
            """,
            ("@path", path), ("@size", size), ("@mtime", modifiedTicks),
            ("@found", lyrics.Found ? 1 : 0), ("@instrumental", lyrics.Instrumental ? 1 : 0),
            ("@synced", (object?)lyrics.Synced ?? DBNull.Value), ("@plain", (object?)lyrics.Plain ?? DBNull.Value),
            ("@asked", lyrics.AskedAt), ("@query", (object?)lyrics.Query ?? DBNull.Value)));
    }
}
