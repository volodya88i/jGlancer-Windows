using System.Globalization;
using JGlancer.Core.Localization;

namespace JGlancer.App.Viewer.Media;

/// <summary>How a video's tracks are named in the player's menus and in Export Audio… (W-88, W-121).</summary>
internal static class TrackTitles
{
    /// <summary>"Track 2 · eng · Commentary · aac 5.1 · file".</summary>
    public static string Title(int number, string? language, string? title, string? codec, int channels, bool isExternal = false)
    {
        var parts = new List<string> { L.T("Track {0}", number.ToString(CultureInfo.CurrentCulture)) };
        if (language is { } code)
        {
            parts.Add(code);
        }
        if (title is { } name)
        {
            parts.Add(name);
        }
        if (codec is { } format)
        {
            parts.Add(channels > 2 ? $"{format} {channels - 1}.1" : format);
        }
        if (isExternal)
        {
            parts.Add(L.T("file|subtitle"));
        }
        return string.Join(" · ", parts);
    }
}
