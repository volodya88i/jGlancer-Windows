using System.Net;
using System.Runtime.Versioning;
using JGlancer.Core.Lyrics;
using JGlancer.Platform.Windows;

namespace JGlancer.Tools;

/// <summary>
/// `lyrics <files…>`: for each song, the query the app builds from its tags (or file name) and what lrclib.net answers
/// to the app's lookup (exact, then search), to see why a text is or is not found (W-137). Sends the songs' title,
/// artist, album and length to lrclib.net, as the app does.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class LyricsLookup
{
    public static async Task<int> RunAsync(IEnumerable<string> files)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", LrcLib.UserAgent("tools"));
        foreach (var file in files.Select(Path.GetFullPath))
        {
            var tags = AudioTags.Read(file);
            var duration = ShellMediaReader.Read(file)?.Duration;
            var query = LyricsQuery.For(tags?.Title, tags?.Artist, tags?.Album, duration, file);
            Console.WriteLine(Path.GetFileName(file));
            Console.WriteLine($"  tags: {tags?.Title ?? "-"} | {tags?.Artist ?? "-"} | {tags?.Album ?? "-"} | {duration:0.0} s");
            if (query is null)
            {
                Console.WriteLine("  no query");
                continue;
            }
            Console.WriteLine($"  query: {query.Title} | {query.Artist ?? "-"} | {query.Album ?? "-"}{(query.FromFileName ? " (file name)" : "")}");
            LrcLibRecord? record = null;
            if (LrcLib.GetUrl(query) is { } exact)
            {
                using var answer = await client.GetAsync(exact);
                Console.WriteLine($"  get: {(int)answer.StatusCode}");
                if (answer.IsSuccessStatusCode)
                {
                    record = LrcLib.ParseRecord(await answer.Content.ReadAsStringAsync());
                }
            }
            foreach (var search in new[] { query, query.WithFirstArtist }.OfType<LyricsQuery>())
            {
                if (record?.Lyrics is not null)
                {
                    break;
                }
                using var answer = await client.GetAsync(LrcLib.SearchUrl(search));
                var records = answer.StatusCode == HttpStatusCode.OK ? LrcLib.ParseSearch(await answer.Content.ReadAsStringAsync()) : [];
                record = LrcLib.Best(records, search);
                Console.WriteLine($"  search by {search.Artist ?? "title"}: {(int)answer.StatusCode}, {records.Count} records");
                foreach (var r in records.Take(5))
                {
                    Console.WriteLine($"    {r.Id}: {r.TrackName} | {r.ArtistName} | {r.Duration:0} s{(string.IsNullOrEmpty(r.SyncedLyrics) ? "" : " synced")}");
                }
            }
            if (record?.Lyrics is null && LrcLib.LooseSearchUrl(query) is { } loose)
            {
                using var answer = await client.GetAsync(loose);
                var records = answer.StatusCode == HttpStatusCode.OK ? LrcLib.ParseSearch(await answer.Content.ReadAsStringAsync()) : [];
                record = LrcLib.Best(records, query);
                Console.WriteLine($"  free-text search: {(int)answer.StatusCode}, {records.Count} records");
            }
            Console.WriteLine(record?.Lyrics is { } lyrics
                ? $"  FOUND {record.Id}: {record.TrackName} | {record.ArtistName} ({(lyrics.IsSynced ? "synced" : lyrics.IsInstrumental ? "instrumental" : "plain")}, {lyrics.Lines.Count} lines)"
                : "  not found");
        }
        return 0;
    }
}
