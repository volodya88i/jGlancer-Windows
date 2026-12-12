namespace JGlancer.Core.Lyrics;

/// <summary>A word of a line with its own start (an enhanced LRC <c>&lt;mm:ss.xx&gt;</c> tag), in seconds.</summary>
public sealed record LyricWord(double Start, string Text);

/// <summary>
/// A line of a song's text (W-137): where it starts (seconds; 0 for text without timing), its text (empty for a break
/// between verses), and its words when they are timed one by one, with <paramref name="WordsEnd"/> where the last word
/// ends when the file says so.
/// </summary>
public sealed record LyricLine(double Start, string Text, IReadOnlyList<LyricWord>? Words = null, double? WordsEnd = null)
{
    /// <summary>A break between verses: nothing is sung until the next line.</summary>
    public bool IsBreak => Text.Length == 0;
}

/// <summary>
/// A song's text (W-137): lines in the order they are sung. Synced text has a start for every line (sorted by it);
/// unsynced text is lines only. An instrumental has no lines.
/// </summary>
public sealed record SongLyrics(IReadOnlyList<LyricLine> Lines, bool IsSynced, bool IsInstrumental = false)
{
    /// <summary>A song without words (LRCLIB says so).</summary>
    public static SongLyrics Instrumental { get; } = new([], IsSynced: false, IsInstrumental: true);

    /// <summary>Whether any line has its words timed one by one.</summary>
    public bool HasWordTiming => Lines.Any(line => line.Words is { Count: > 1 });

    /// <summary>The text as plain lines (for copying).</summary>
    public string Text => string.Join(Environment.NewLine, Lines.Select(line => line.Text));
}
