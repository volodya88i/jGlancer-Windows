using System.Globalization;

namespace JGlancer.Core.Model;

/// <summary>
/// Shortens a name in its middle, as Finder's column view does ("com.apple.de…p.admin.png"): the start and the end,
/// with the extension, stay readable. Cuts only between whole characters (a surrogate pair or a letter with its marks
/// stays whole).
/// </summary>
public static class MiddleEllipsis
{
    public const string Ellipsis = "…";

    /// <summary>
    /// <paramref name="text"/> as it is when <paramref name="measure"/> says it fits <paramref name="width"/>, else the
    /// longest "start…end" that fits (the start one character longer than the end when the count is odd); just the
    /// ellipsis when nothing more fits.
    /// </summary>
    public static string Fit(string text, double width, Func<string, double> measure)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(measure);
        if (text.Length == 0 || measure(text) <= width)
        {
            return text;
        }
        var starts = StringInfo.ParseCombiningCharacters(text);
        var count = starts.Length;
        // The largest number of characters kept whose shortened text fits (the width grows with the count).
        var (low, high) = (0, count - 1);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (measure(Shortened(text, starts, middle)) <= width)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }
        return Shortened(text, starts, low);
    }

    /// <summary>The first ⌈kept / 2⌉ and the last ⌊kept / 2⌋ characters around the ellipsis.</summary>
    private static string Shortened(string text, int[] starts, int kept)
    {
        var head = (kept + 1) / 2;
        var tail = kept / 2;
        var headEnd = head < starts.Length ? starts[head] : text.Length;
        var tailStart = tail == 0 ? text.Length : starts[starts.Length - tail];
        return string.Concat(text.AsSpan(0, headEnd), Ellipsis, text.AsSpan(tailStart));
    }
}
