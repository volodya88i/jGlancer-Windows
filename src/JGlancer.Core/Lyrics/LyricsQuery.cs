using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JGlancer.Core.Lyrics;

/// <summary>
/// What a song's text is looked up by (W-137): its title, artist and album from the tags, or the two halves of
/// "A - B" read from the file name (<see cref="FromFileName"/>: download sites name files "Artist - Title" as well as
/// "Title - Artist", so either order may match), and its length in seconds.
/// </summary>
public sealed partial record LyricsQuery(string Title, string? Artist, string? Album, double? Duration, bool FromFileName = false)
{
    /// <summary>Raised when the lookup or the matching changes, so misses of the old one are asked again.</summary>
    private const int KeyVersion = 2;

    /// <summary>The query for a song, or null when not even a title can be told.</summary>
    public static LyricsQuery? For(string? title, string? artist, string? album, double? duration, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var length = duration is > 0 ? duration : null;
        if (Clean(title) is { } tagged)
        {
            return new LyricsQuery(tagged, Clean(artist), Clean(album), length);
        }
        var name = Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
        // "spotifydown.com - promise", "SpotiDownloader.com - Title - Artist", "High_spotdown.org": the site goes.
        name = EmptyBrackets().Replace(Site().Replace(name, " "), " ");
        name = Dash().Replace(" " + name + " ", " - ").Trim(' ', '-', '–', '—');
        name = TrackNumber().Replace(name, "");
        var parts = Dash().Split(name, 2);
        if (parts.Length == 2 && Clean(parts[0]) is { } first && Clean(parts[1]) is { } second)
        {
            return new LyricsQuery(second, first, Clean(album), length, FromFileName: true);
        }
        return Clean(name) is { } found ? new LyricsQuery(found, Clean(artist), Clean(album), length, FromFileName: true) : null;
    }

    /// <summary>The title without what video sites and featurings add (official video, lyrics, HD, feat. …), for searching.</summary>
    public string BareTitle
    {
        get
        {
            var bare = Decoration().Replace(Title, "");
            bare = Spaces().Replace(bare, " ").Trim();
            return bare.Length > 0 ? bare : Title;
        }
    }

    /// <summary>
    /// The same query by the first of several artists ("shortomi, STOPBAN", "A & B", "A feat. B"), which LRCLIB often
    /// lists alone; null with one artist.
    /// </summary>
    public LyricsQuery? WithFirstArtist =>
        Artist is { } artist && Artists().Split(artist, 2) is [var first, _] && Clean(first) is { } one ? this with { Artist = one } : null;

    /// <summary>What the query asks, compared to tell whether a miss kept in the library was asked by the same query.</summary>
    public string Key => string.Join('|', KeyVersion.ToString(CultureInfo.InvariantCulture), Normalize(Title), Normalize(Artist),
        Normalize(Album), Duration is { } d ? Math.Round(d).ToString(CultureInfo.InvariantCulture) : "", FromFileName ? "file" : "tags");

    /// <summary>Text compared without case, punctuation, accents and the difference between ё and е.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c) is var lower && lower == 'ё' ? 'е' : lower);
            }
            else if (builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }
        }
        return builder.ToString().Trim();
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : Spaces().Replace(text, " ").Trim();

    [GeneratedRegex(@"^\s*\d{1,3}(\s*[-._)]\s*|\s+)(?=\D)")]
    private static partial Regex TrackNumber();

    [GeneratedRegex(@"\s+[-–—]\s+")]
    private static partial Regex Dash();

    /// <summary>A web address in a file name ("spotifydown.com", "www.site.ru"), with the dash beside it.</summary>
    [GeneratedRegex(@"(?<![\w.])(?:www\.)?[a-z0-9-]+(?:\.[a-z0-9-]+)*\.(?:com|net|org|ru|io|me|cc|to|co|info|xyz|app|site|online|fm|su|biz|top|pro|club|live|tv|link|space|store|fun)(?![\w.])", RegexOptions.IgnoreCase)]
    private static partial Regex Site();

    [GeneratedRegex(@"\s*(?:[,;&]|\s(?:feat\.?|ft\.?|featuring|x|and|и)\s)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Artists();

    [GeneratedRegex(@"[\(\[\{]\s*[\)\]\}]")]
    private static partial Regex EmptyBrackets();

    [GeneratedRegex(@"\s*[\(\[][^\)\]]*\b(official|video|audio|lyrics?|visuali[sz]er|remaster(ed)?|hd|hq|4k|mv|clip|клип|текст|премьера|music video|feat|ft|featuring|prod)\b[^\)\]]*[\)\]]", RegexOptions.IgnoreCase)]
    private static partial Regex Decoration();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
