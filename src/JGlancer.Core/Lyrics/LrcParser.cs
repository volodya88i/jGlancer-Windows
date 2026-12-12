using System.Globalization;
using System.Text.RegularExpressions;

namespace JGlancer.Core.Lyrics;

/// <summary>
/// Reads LRC text (W-137): <c>[mm:ss.xx]</c> line starts (several on one line repeat it), <c>[offset:±ms]</c>, enhanced
/// <c>&lt;mm:ss.xx&gt;</c> word starts, other <c>[tag:value]</c> lines ignored. Text without any line start is unsynced
/// text, line by line. Tolerant: what it does not understand is left out, never an error.
/// </summary>
public static partial class LrcParser
{
    /// <summary>The text of <paramref name="lrc"/>, or null when it holds no words.</summary>
    public static SongLyrics? Parse(string? lrc)
    {
        if (string.IsNullOrWhiteSpace(lrc))
        {
            return null;
        }
        var rows = lrc.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var offset = 0.0;
        var timed = new List<(double Start, int Order, string Body)>();
        var untimed = new List<string>();
        foreach (var raw in rows)
        {
            var row = raw.Trim();
            var starts = new List<double>();
            var rest = row;
            while (rest.StartsWith('['))
            {
                var close = rest.IndexOf(']', StringComparison.Ordinal);
                if (close < 0)
                {
                    break;
                }
                var tag = rest[1..close];
                if (Time(tag) is { } start)
                {
                    starts.Add(start);
                }
                else if (MetaTag().Match(tag) is { Success: true } meta)
                {
                    if (meta.Groups[1].Value.Equals("offset", StringComparison.OrdinalIgnoreCase)
                        && double.TryParse(meta.Groups[2].Value.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var ms))
                    {
                        // A positive offset shows the text sooner.
                        offset = ms / 1000;
                    }
                }
                else
                {
                    // Not a tag: the line's text starts with a bracket.
                    break;
                }
                rest = rest[(close + 1)..].TrimStart();
            }
            if (starts.Count > 0)
            {
                foreach (var start in starts)
                {
                    timed.Add((start, timed.Count, rest));
                }
            }
            else if (rest.Length > 0 || row.Length == 0)
            {
                // A metadata-only row leaves nothing; an empty row is a paragraph break in unsynced text.
                if (!(row.Length > 0 && rest.Length == 0))
                {
                    untimed.Add(rest);
                }
            }
        }
        if (timed.Count > 0)
        {
            var lines = new List<LyricLine>();
            foreach (var (start, _, body) in timed.OrderBy(t => t.Start).ThenBy(t => t.Order))
            {
                var line = Line(Math.Max(0, start - offset), body, offset);
                // One break between verses is enough.
                if (line.IsBreak && (lines.Count == 0 || lines[^1].IsBreak))
                {
                    continue;
                }
                lines.Add(line);
            }
            return lines.Any(line => !line.IsBreak) ? new SongLyrics(lines, IsSynced: true) : null;
        }
        var plain = untimed.SkipWhile(string.IsNullOrWhiteSpace).Reverse().SkipWhile(string.IsNullOrWhiteSpace).Reverse()
            .Select(text => text.Trim()).ToList();
        var collapsed = new List<LyricLine>();
        foreach (var text in plain)
        {
            if (text.Length == 0 && collapsed.Count > 0 && collapsed[^1].IsBreak)
            {
                continue;
            }
            collapsed.Add(new LyricLine(0, WordTag().Replace(text, "").Trim()));
        }
        return collapsed.Any(line => !line.IsBreak) ? new SongLyrics(collapsed, IsSynced: false) : null;
    }

    /// <summary>A line's text and, with enhanced tags, its words.</summary>
    private static LyricLine Line(double start, string body, double offset)
    {
        var marks = WordTag().Matches(body);
        if (marks.Count == 0)
        {
            return new LyricLine(start, CollapseSpaces(body));
        }
        var words = new List<LyricWord>();
        double? end = null;
        // The line's text is the pieces between the tags as they stand (their spaces included); each word is its
        // piece trimmed, found again in the line in order.
        var pieces = new List<string>();
        var lead = body[..marks[0].Index];
        if (!string.IsNullOrWhiteSpace(lead))
        {
            words.Add(new LyricWord(start, CollapseSpaces(lead)));
            pieces.Add(lead);
        }
        for (var i = 0; i < marks.Count; i++)
        {
            var from = marks[i].Index + marks[i].Length;
            var to = i + 1 < marks.Count ? marks[i + 1].Index : body.Length;
            var text = body[from..to];
            var at = Time(marks[i].Groups[1].Value) is { } t ? Math.Max(0, t - offset) : start;
            pieces.Add(text);
            if (string.IsNullOrWhiteSpace(text))
            {
                // A last tag with nothing after it: where the last word ends.
                if (i == marks.Count - 1)
                {
                    end = at;
                }
                continue;
            }
            words.Add(new LyricWord(at, CollapseSpaces(text)));
        }
        if (words.Count == 0)
        {
            return new LyricLine(start, "");
        }
        return new LyricLine(start, CollapseSpaces(string.Concat(pieces)), words, end);
    }

    private static string CollapseSpaces(string text) => Spaces().Replace(text, " ").Trim();

    /// <summary>Seconds of <c>mm:ss</c>, <c>mm:ss.x</c>, <c>mm:ss.xx</c>, <c>mm:ss.xxx</c> or <c>mm:ss:xx</c>.</summary>
    internal static double? Time(string text)
    {
        var match = TimeTag().Match(text.Trim());
        if (!match.Success)
        {
            return null;
        }
        var minutes = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var seconds = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var fraction = match.Groups[3].Success
            ? double.Parse("0." + match.Groups[3].Value, CultureInfo.InvariantCulture)
            : 0;
        return seconds >= 60 ? null : minutes * 60 + seconds + fraction;
    }

    [GeneratedRegex(@"^(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?$")]
    private static partial Regex TimeTag();

    [GeneratedRegex(@"^([A-Za-z#]+):(.*)$")]
    private static partial Regex MetaTag();

    [GeneratedRegex(@"<(\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?)>")]
    private static partial Regex WordTag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
