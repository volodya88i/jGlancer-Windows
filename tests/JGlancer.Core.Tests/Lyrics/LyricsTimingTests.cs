using JGlancer.Core.Lyrics;

namespace JGlancer.Core.Tests.Lyrics;

/// <summary>Which line is sung when, pauses, and timed words (W-137).</summary>
public sealed class LyricsTimingTests
{
    private static readonly IReadOnlyList<LyricLine> Lines = LrcParser.Parse(
        "[00:08.00]One\n[00:10.00]Two\n[00:12.00]\n[00:20.00]Three")!.Lines;

    [Theory]
    [InlineData(0, -1)]
    [InlineData(7.99, -1)]
    [InlineData(8, 0)]
    [InlineData(11, 1)]
    [InlineData(15, 2)]
    [InlineData(99, 3)]
    public void TheLineSungIsTheLastStarted(double time, int line) => Assert.Equal(line, LyricsTiming.LineAt(Lines, time));

    [Fact]
    public void ALongWaitBeforeTheFirstLineAndALongBreakShowAsPauses()
    {
        var intro = LyricsTiming.PauseAt(Lines, 4, 60);
        Assert.NotNull(intro);
        Assert.Equal((-1, 0.0, 8.0, 0.5), intro.Value);
        var pause = LyricsTiming.PauseAt(Lines, 16, 60);
        Assert.Equal((2, 12.0, 20.0, 0.5), pause!.Value);
        Assert.Null(LyricsTiming.PauseAt(Lines, 9, 60));
    }

    [Fact]
    public void AShortWaitIsNoPause()
    {
        var lines = LrcParser.Parse("[00:01.00]Soon\n[00:02.00]After")!.Lines;
        Assert.Null(LyricsTiming.PauseAt(lines, 0.5, 10));
    }

    [Fact]
    public void TheLastLineEndsWithTheSong()
    {
        Assert.Equal(10, LyricsTiming.LineEnd(Lines, 0, 60));
        Assert.Equal(60, LyricsTiming.LineEnd(Lines, 3, 60));
    }

    [Fact]
    public void TimedWordsFillOneByOne()
    {
        var line = LrcParser.Parse("[00:01.00]<00:01.00>Hello <00:02.00>world<00:04.00>")!.Lines[0];
        Assert.Equal((0, 0.0), LyricsTiming.WordsAt(line, 0.5, 10));
        Assert.Equal((0, 0.5), LyricsTiming.WordsAt(line, 1.5, 10));
        Assert.Equal((1, 0.5), LyricsTiming.WordsAt(line, 3, 10));
        Assert.Equal((2, 0.0), LyricsTiming.WordsAt(line, 5, 10));
    }

    [Fact]
    public void ALastWordWithoutAnEndIsHeldBriefly()
    {
        var line = LrcParser.Parse("[00:01.00]<00:01.00>Hey")!.Lines[0];
        var (sung, partial) = LyricsTiming.WordsAt(line, 1 + LyricsTiming.LastWordHold / 2, 30);
        Assert.Equal(0, sung);
        Assert.Equal(0.5, partial, 3);
        Assert.Equal(1, LyricsTiming.WordsAt(line, 5, 30).Sung);
    }
}
