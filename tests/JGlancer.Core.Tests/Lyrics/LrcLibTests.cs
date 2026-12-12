using JGlancer.Core.Lyrics;

namespace JGlancer.Core.Tests.Lyrics;

/// <summary>Looking songs up at LRCLIB and choosing among its answers (W-137).</summary>
public sealed class LrcLibTests
{
    [Fact]
    public void TagsMakeTheQuery()
    {
        var query = LyricsQuery.For(" Если честно ", "OG Buda", "Альбом", 200.4, @"C:\Music\x.mp3");
        Assert.Equal(new LyricsQuery("Если честно", "OG Buda", "Альбом", 200.4), query);
    }

    [Theory]
    [InlineData(@"C:\Music\OG Buda - Если честно.mp3", "OG Buda", "Если честно")]
    [InlineData(@"C:\Music\03. Artist – Song Name (Official Video).m4a", "Artist", "Song Name (Official Video)")]
    [InlineData(@"C:\Music\07 Song_Without_Artist.flac", null, "Song Without Artist")]
    [InlineData(@"C:\Music\1999 - Prince.mp3", "1999", "Prince")]
    // Download sites put their name in: it goes.
    [InlineData(@"C:\Audio\spotifydown.com - promise.mp3", null, "promise")]
    [InlineData(@"C:\Audio\SpotiDownloader.com - Aeon - shortomi.mp3", "Aeon", "shortomi")]
    [InlineData(@"C:\Audio\High_spotdown.org.mp3", null, "High")]
    [InlineData(@"C:\Audio\Song - Artist [www.site.ru].mp3", "Song", "Artist")]
    public void WithoutTagsTheFileNameIsRead(string path, string? artist, string title)
    {
        var query = LyricsQuery.For(null, null, null, 180, path);
        Assert.Equal(artist, query!.Artist);
        Assert.Equal(title, query.Title);
        Assert.True(query.FromFileName);
    }

    [Theory]
    [InlineData("shortomi, STOPBAN", "shortomi")]
    [InlineData("Zion & Lennox", "Zion")]
    [InlineData("Artist feat. Other", "Artist")]
    [InlineData("Баста и Гуф", "Баста")]
    [InlineData("AC/DC", null)]
    [InlineData("MAYOT", null)]
    public void SeveralArtistsCanBeAskedByTheFirst(string artist, string? first)
    {
        Assert.Equal(first, new LyricsQuery("Song", artist, null, 100).WithFirstArtist?.Artist);
    }

    [Fact]
    public void TheKeyTellsQueriesApart()
    {
        var tags = LyricsQuery.For("promise", "2hollis", "boy", 147.4, @"C:\Audio\spotifydown.com - promise.mp3")!;
        var file = LyricsQuery.For(null, null, null, 147.4, @"C:\Audio\spotifydown.com - promise.mp3")!;
        Assert.NotEqual(tags.Key, file.Key);
        Assert.Equal(tags.Key, LyricsQuery.For("Promise", "2HOLLIS", "boy", 147, @"C:\x.mp3")!.Key);
    }

    [Fact]
    public void TheBareTitleDropsWhatVideoSitesAdd()
    {
        Assert.Equal("Song Name", new LyricsQuery("Song Name (Official Video) [HD]", null, null, null).BareTitle);
        Assert.Equal("Song", new LyricsQuery("Song (feat. Someone)", null, null, null).BareTitle);
        Assert.Equal("Песня", new LyricsQuery("Песня (Премьера клипа, 2024)", null, null, null).BareTitle);
    }

    [Fact]
    public void TheExactLookupAsksForArtistTitleAlbumAndLength()
    {
        var url = LrcLib.GetUrl(new LyricsQuery("Если честно", "OG Buda", "A & B", 200.4))!.AbsoluteUri;
        Assert.StartsWith("https://lrclib.net/api/get?", url, StringComparison.Ordinal);
        Assert.Contains("artist_name=OG%20Buda", url, StringComparison.Ordinal);
        Assert.Contains("album_name=A%20%26%20B", url, StringComparison.Ordinal);
        Assert.Contains("duration=200", url, StringComparison.Ordinal);
        Assert.Null(LrcLib.GetUrl(new LyricsQuery("Title", null, null, 100)));
        Assert.Equal("https://lrclib.net/api/search?q=Title", LrcLib.SearchUrl(new LyricsQuery("Title (Lyrics)", null, null, 100)).AbsoluteUri);
        // A file name's halves: no exact lookup (which is the artist is not known), one search by both.
        var file = new LyricsQuery("shortomi", "Aeon", null, 100, FromFileName: true);
        Assert.Null(LrcLib.GetUrl(file));
        Assert.Equal("https://lrclib.net/api/search?q=Aeon%20shortomi", LrcLib.SearchUrl(file).AbsoluteUri);
    }

    [Fact]
    public void TheLastTryIsOneFreeTextSearchForSongsWithTags()
    {
        Assert.Equal("https://lrclib.net/api/search?q=OG%20Buda%20%D0%95%D1%81%D0%BB%D0%B8%20%D1%87%D0%B5%D1%81%D1%82%D0%BD%D0%BE",
            LrcLib.LooseSearchUrl(new LyricsQuery("Если честно (Official Audio)", "OG Buda", null, 200))!.AbsoluteUri);
        Assert.Null(LrcLib.LooseSearchUrl(new LyricsQuery("Title", null, null, 100)));
        Assert.Null(LrcLib.LooseSearchUrl(new LyricsQuery("shortomi", "Aeon", null, 100, FromFileName: true)));
    }

    [Fact]
    public void AFileNameMatchesEitherWayRound()
    {
        var records = LrcLib.ParseSearch("""
            [{"id":7,"trackName":"Aeon","artistName":"shortomi","duration":180,"plainLyrics":"a","syncedLyrics":"[00:01.00]a"}]
            """);
        // "SpotiDownloader.com - Aeon - shortomi": the title first.
        Assert.Equal(7, LrcLib.Best(records, new LyricsQuery("shortomi", "Aeon", null, 181, FromFileName: true))!.Id);
        // From tags the artist is the artist.
        Assert.Null(LrcLib.Best(records, new LyricsQuery("shortomi", "Aeon", null, 181)));
    }

    [Fact]
    public void ARecordIsRead()
    {
        var record = LrcLib.ParseRecord("""
            {"id":3396226,"trackName":"I Want to Live","artistName":"Borislav Slavov","albumName":"Baldur's Gate 3",
             "duration":233,"instrumental":false,"plainLyrics":"I feel","syncedLyrics":"[00:17.12] I feel"}
            """);
        Assert.NotNull(record);
        Assert.Equal(3396226, record.Id);
        Assert.Equal(233, record.Duration);
        Assert.True(record.Lyrics!.IsSynced);
        Assert.Null(LrcLib.ParseRecord("""{"name":"TrackNotFound","statusCode":404}"""));
        Assert.Null(LrcLib.ParseRecord("not json"));
        Assert.Empty(LrcLib.ParseSearch("{}"));
    }

    [Fact]
    public void AnInstrumentalHasNoLines()
    {
        var record = LrcLib.ParseRecord("""{"id":1,"trackName":"T","instrumental":true,"plainLyrics":null,"syncedLyrics":null}""");
        Assert.True(record!.Lyrics!.IsInstrumental);
    }

    [Fact]
    public void TheBestResultIsThisSongWithSyncedTextFirst()
    {
        var records = LrcLib.ParseSearch("""
            [{"id":1,"trackName":"Song","artistName":"Artist","duration":300,"plainLyrics":"a","syncedLyrics":"[00:01.00]a"},
             {"id":2,"trackName":"Song","artistName":"Artist","duration":201,"plainLyrics":"b","syncedLyrics":null},
             {"id":3,"trackName":"Song (Remix)","artistName":"Artist","duration":199,"plainLyrics":"c","syncedLyrics":"[00:01.00]c"},
             {"id":4,"trackName":"Other","artistName":"Artist","duration":200,"plainLyrics":"d","syncedLyrics":"[00:01.00]d"},
             {"id":5,"trackName":"Song","artistName":"Someone Else","duration":200,"plainLyrics":"e","syncedLyrics":"[00:01.00]e"}]
            """);
        Assert.Equal(3, LrcLib.Best(records, new LyricsQuery("Song", "Artist", null, 200))!.Id);
        Assert.Equal(1, LrcLib.Best(records, new LyricsQuery("Song", "Artist", null, 299))!.Id);
        Assert.Null(LrcLib.Best(records, new LyricsQuery("Song", "Artist", null, 250)));
        // A title alone, with no length to compare, could be any song of that name.
        Assert.Null(LrcLib.Best(records, new LyricsQuery("Song", null, null, null)));
    }

    [Fact]
    public void NamesAreComparedWithoutCasePunctuationAndYo()
    {
        Assert.Equal("ёлка".Replace('ё', 'е'), LyricsQuery.Normalize("Ёлка!"));
        Assert.Equal("ac dc back in black", LyricsQuery.Normalize("AC/DC — Back in Black"));
        Assert.Equal("beyonce", LyricsQuery.Normalize("Beyoncé"));
    }
}
