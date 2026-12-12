namespace JGlancer.Core.Lyrics;

/// <summary>Where a song's synced text is at a moment (W-137): the line sung, and how far into its words.</summary>
public static class LyricsTiming
{
    /// <summary>A wait before the first line, or a break, shorter than this shows no dots (seconds).</summary>
    public const double ShortestPause = 3;

    /// <summary>The longest a last timed word is held when nothing says where it ends (seconds).</summary>
    public const double LastWordHold = 1.2;

    /// <summary>The index of the line sung at <paramref name="time"/>: the last one started; -1 before the first.</summary>
    public static int LineAt(IReadOnlyList<LyricLine> lines, double time)
    {
        ArgumentNullException.ThrowIfNull(lines);
        int low = 0, high = lines.Count - 1, found = -1;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (lines[middle].Start <= time)
            {
                found = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }
        return found;
    }

    /// <summary>Where line <paramref name="index"/> ends: the next line's start, else the song's end (or an hour on).</summary>
    public static double LineEnd(IReadOnlyList<LyricLine> lines, int index, double? duration)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (index + 1 < lines.Count)
        {
            return lines[index + 1].Start;
        }
        return duration is > 0 ? Math.Max(duration.Value, lines[index].Start) : lines[index].Start + 3600;
    }

    /// <summary>
    /// A pause shown as dots at <paramref name="time"/>: before the first line, or in a break, when it lasts at least
    /// <see cref="ShortestPause"/>; its start, end and how far it has gone (0 to 1). Null while words are sung.
    /// </summary>
    public static (int Line, double Start, double End, double Progress)? PauseAt(IReadOnlyList<LyricLine> lines, double time, double? duration)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            return null;
        }
        var index = LineAt(lines, time);
        double start, end;
        if (index < 0)
        {
            (start, end) = (0, lines[0].Start);
        }
        else if (lines[index].IsBreak)
        {
            (start, end) = (lines[index].Start, LineEnd(lines, index, duration));
        }
        else
        {
            return null;
        }
        if (end - start < ShortestPause)
        {
            return null;
        }
        return (index, start, end, Math.Clamp((time - start) / (end - start), 0, 1));
    }

    /// <summary>
    /// How much of a line's timed words is sung at <paramref name="time"/>: whole words sung, and the fraction of the
    /// word being sung (0 to 1). A line without timed words gives (0, 0) before it and (all, 0) once started.
    /// </summary>
    public static (int Sung, double Partial) WordsAt(LyricLine line, double time, double lineEnd)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Words is not { Count: > 0 } words)
        {
            return time >= line.Start ? (int.MaxValue, 0) : (0, 0);
        }
        for (var i = 0; i < words.Count; i++)
        {
            if (time < words[i].Start)
            {
                return (i, 0);
            }
            var end = i + 1 < words.Count
                ? words[i + 1].Start
                : Math.Min(line.WordsEnd ?? words[i].Start + LastWordHold, lineEnd);
            if (time < end)
            {
                return (i, end > words[i].Start ? (time - words[i].Start) / (end - words[i].Start) : 1);
            }
        }
        return (words.Count, 0);
    }
}
