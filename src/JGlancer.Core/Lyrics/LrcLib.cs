using System.Globalization;
using System.Text.Json;

namespace JGlancer.Core.Lyrics;

/// <summary>A song's record at LRCLIB: its tags, length, and text (synced LRC, plain, or neither for an instrumental).</summary>
public sealed record LrcLibRecord(long Id, string? TrackName, string? ArtistName, string? AlbumName, double? Duration, bool Instrumental, string? PlainLyrics, string? SyncedLyrics)
{
    /// <summary>The text this record gives: synced first, else plain; null when it has none.</summary>
    public SongLyrics? Lyrics => Instrumental
        ? SongLyrics.Instrumental
        : LrcParser.Parse(SyncedLyrics) is { IsSynced: true } synced ? synced : LrcParser.Parse(PlainLyrics);
}

/// <summary>
/// LRCLIB (lrclib.net, W-137), a free open database of song texts: the addresses asked, the answers read, and the
/// choice among search results. Asked only for the song being played, with the user's consent; the app identifies
/// itself as its guide asks (<see cref="UserAgent"/>).
/// </summary>
public static class LrcLib
{
    /// <summary>The site, as the credit under the text names it.</summary>
    public const string Site = "lrclib.net";

    private const string Api = "https://lrclib.net/api/";

    /// <summary>A record's length may differ from the song's by this much and still be the song (seconds).</summary>
    public const double DurationSlack = 3;

    /// <summary>The User-Agent LRCLIB asks clients for: the app's name, version and page.</summary>
    public static string UserAgent(string version) => $"jGlancer {version} (https://github.com/volodya88i/jGlancer-Windows)";

    /// <summary>
    /// The exact lookup (artist, title, album, length), or null without an artist or for a file name (which half is
    /// the artist is not known).
    /// </summary>
    public static Uri? GetUrl(LyricsQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Artist is not { } artist || query.FromFileName)
        {
            return null;
        }
        var parts = new List<string> { "artist_name=" + Escape(artist), "track_name=" + Escape(query.Title) };
        if (query.Album is { } album)
        {
            parts.Add("album_name=" + Escape(album));
        }
        if (query.Duration is { } duration)
        {
            parts.Add("duration=" + Math.Round(duration).ToString(CultureInfo.InvariantCulture));
        }
        return new Uri(Api + "get?" + string.Join('&', parts));
    }

    /// <summary>
    /// A search by title and artist; by both halves of a file name in one query (either may be the artist); or by the
    /// title alone (up to 20 records).
    /// </summary>
    public static Uri SearchUrl(LyricsQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.Artist is { } artist
            ? query.FromFileName
                ? new Uri(Api + "search?q=" + Escape(artist + " " + query.BareTitle))
                : new Uri(Api + "search?track_name=" + Escape(query.BareTitle) + "&artist_name=" + Escape(artist))
            : new Uri(Api + "search?q=" + Escape(query.BareTitle));
    }

    /// <summary>
    /// The last try for a song with tags (W-138): one free-text search by artist and title together, which finds records
    /// whose fields are written a little differently ("A & B" for "A, B", a title with its version in the artist field).
    /// Null for a file name (its search is already free text) or without an artist.
    /// </summary>
    public static Uri? LooseSearchUrl(LyricsQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.Artist is { } artist && !query.FromFileName
            ? new Uri(Api + "search?q=" + Escape(artist + " " + query.BareTitle))
            : null;
    }

    /// <summary>One record (the exact lookup's answer), or null for anything else.</summary>
    public static LrcLibRecord? ParseRecord(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return Record(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The records of a search's answer (none for anything else).</summary>
    public static IReadOnlyList<LrcLibRecord> ParseSearch(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }
            return document.RootElement.EnumerateArray().Select(Record).OfType<LrcLibRecord>().ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// The search result that is this song: as long as it (when both lengths are known), of the same title and artist
    /// (for a file name, the halves either way round), synced text first, then the closest length; null when none fits.
    /// </summary>
    public static LrcLibRecord? Best(IReadOnlyList<LrcLibRecord> records, LyricsQuery query)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(query);
        var title = LyricsQuery.Normalize(query.BareTitle);
        var artist = LyricsQuery.Normalize(query.Artist);
        return records
            .Where(r => r.Instrumental || !string.IsNullOrWhiteSpace(r.SyncedLyrics) || !string.IsNullOrWhiteSpace(r.PlainLyrics))
            .Where(r => query.Duration is not { } d || r.Duration is not { } rd || Math.Abs(rd - d) <= DurationSlack)
            .Where(r => IsThisSong(LyricsQuery.Normalize(r.TrackName), LyricsQuery.Normalize(r.ArtistName), title, artist, query.FromFileName))
            // Without a length to compare, a search by title alone could be any song of that name.
            .Where(_ => query.Duration is not null || artist.Length > 0)
            .OrderByDescending(r => !string.IsNullOrWhiteSpace(r.SyncedLyrics))
            .ThenBy(r => query.Duration is { } d && r.Duration is { } rd ? Math.Abs(rd - d) : 0)
            .FirstOrDefault();
    }

    /// <summary>One holds the other ("Song" and "Song (feat. X)", "Artist" and "Artist, Other").</summary>
    private static bool IsThisSong(string foundTitle, string foundArtist, string title, string artist, bool eitherWay) =>
        (SameText(foundTitle, title) && (artist.Length == 0 || SameText(foundArtist, artist)))
        || (eitherWay && artist.Length > 0 && SameText(foundTitle, artist) && SameText(foundArtist, title));

    private static bool SameText(string found, string wanted) =>
        found.Length > 0 && wanted.Length > 0 && (found.Contains(wanted, StringComparison.Ordinal) || wanted.Contains(found, StringComparison.Ordinal));

    private static LrcLibRecord? Record(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number)
        {
            return null;
        }
        static string? Text(JsonElement e, string name) =>
            e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        double? duration = element.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : null;
        var instrumental = element.TryGetProperty("instrumental", out var i) && i.ValueKind == JsonValueKind.True;
        return new LrcLibRecord(id.GetInt64(), Text(element, "trackName") ?? Text(element, "name"), Text(element, "artistName"),
            Text(element, "albumName"), duration, instrumental, Text(element, "plainLyrics"), Text(element, "syncedLyrics"));
    }

    private static string Escape(string text) => Uri.EscapeDataString(text);
}
