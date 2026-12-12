using JGlancer.Core.Lyrics;

namespace JGlancer.Core.Tests.Lyrics;

/// <summary>Reading LRC text (W-137).</summary>
public sealed class LrcParserTests
{
    [Fact]
    public void LinesGetTheirStartsInOrder()
    {
        var lyrics = LrcParser.Parse("[ar:Someone]\n[ti:Song]\n[00:17.12] Первая строка\r\n[00:20.5]Second   line\n[01:02.345]Third");
        Assert.NotNull(lyrics);
        Assert.True(lyrics.IsSynced);
        Assert.Equal(["Первая строка", "Second line", "Third"], lyrics.Lines.Select(l => l.Text));
        Assert.Equal([17.12, 20.5, 62.345], lyrics.Lines.Select(l => Math.Round(l.Start, 3)));
    }

    [Fact]
    public void SeveralStartsRepeatALineAndTheLinesAreSorted()
    {
        var lyrics = LrcParser.Parse("[00:30.00][00:10.00]Chorus\n[00:20.00]Verse");
        Assert.Equal(["Chorus", "Verse", "Chorus"], lyrics!.Lines.Select(l => l.Text));
        Assert.Equal([10.0, 20.0, 30.0], lyrics.Lines.Select(l => l.Start));
    }

    [Fact]
    public void AnOffsetShowsTheTextSooner()
    {
        var lyrics = LrcParser.Parse("[offset:+500]\n[00:10.00]Line");
        Assert.Equal(9.5, lyrics!.Lines[0].Start, 3);
    }

    [Fact]
    public void EmptyTimedLinesAreBreaksAndRepeatedBreaksCollapse()
    {
        var lyrics = LrcParser.Parse("[00:00.00]\n[00:05.00]One\n[00:10.00]\n[00:11.00]\n[00:20.00]Two");
        Assert.Equal(["One", "", "Two"], lyrics!.Lines.Select(l => l.Text));
        Assert.True(lyrics.Lines[1].IsBreak);
    }

    [Fact]
    public void TextWithoutStartsIsUnsyncedWithParagraphBreaks()
    {
        var lyrics = LrcParser.Parse("\n\nFirst line\nSecond line\n\n\nThird line\n\n");
        Assert.NotNull(lyrics);
        Assert.False(lyrics.IsSynced);
        Assert.Equal(["First line", "Second line", "", "Third line"], lyrics.Lines.Select(l => l.Text));
    }

    [Fact]
    public void EnhancedTagsTimeEachWordAndKeepTheSpaces()
    {
        var line = LrcParser.Parse("[00:01.00]<00:01.00>Hello <00:01.50>big <00:02.00>world<00:03.00>")!.Lines[0];
        Assert.Equal("Hello big world", line.Text);
        Assert.Equal(["Hello", "big", "world"], line.Words!.Select(w => w.Text));
        Assert.Equal([1.0, 1.5, 2.0], line.Words!.Select(w => w.Start));
        Assert.Equal(3.0, line.WordsEnd);
        var spaced = LrcParser.Parse("[00:01.00]<00:01.00> Hello<00:01.50> world")!.Lines[0];
        Assert.Equal("Hello world", spaced.Text);
    }

    [Theory]
    [InlineData("01:02", 62.0)]
    [InlineData("01:02.5", 62.5)]
    [InlineData("01:02.50", 62.5)]
    [InlineData("01:02.500", 62.5)]
    [InlineData("01:02:50", 62.5)]
    [InlineData("100:00.00", 6000.0)]
    public void TimesComeInEveryCommonForm(string text, double seconds) => Assert.Equal(seconds, LrcParser.Time(text)!.Value, 3);

    [Theory]
    [InlineData("")]
    [InlineData("   \n  ")]
    [InlineData("[ar:Only tags]\n[ti:Nothing sung]")]
    [InlineData("[00:01.00]\n[00:02.00]")]
    public void TextWithoutWordsGivesNothing(string text) => Assert.Null(LrcParser.Parse(text));

    [Fact]
    public void ALineMayStartWithABracketOfItsOwn()
    {
        var lyrics = LrcParser.Parse("[00:01.00][Chorus] la la");
        Assert.Equal("[Chorus] la la", lyrics!.Lines[0].Text);
    }
}
