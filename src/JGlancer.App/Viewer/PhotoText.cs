using JGlancer.Core.Localization;
using JGlancer.Core.TextRecognition;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Viewer;

/// <summary>
/// The text on a photo (W-128), read by Windows once: the viewer's text panel and Copy Text share the last reading, so
/// copying after looking costs nothing. A reading is never cancelled (it takes well under a second on a photo; a
/// panoramic scan a few). UI thread only.
/// </summary>
internal static class PhotoText
{
    private static (string Path, DateTime Written, Task<RecognizedText?> Reading)? _last;

    /// <summary>The reading of <paramref name="path"/>: the last one while the file is unchanged.</summary>
    public static Task<RecognizedText?> ReadAsync(string path)
    {
        var written = File.GetLastWriteTimeUtc(path);
        if (_last is { } last && string.Equals(last.Path, path, StringComparison.OrdinalIgnoreCase) && last.Written == written
            && !last.Reading.IsCanceled)
        {
            return last.Reading;
        }
        var reading = TextRecognizer.RecognizeAsync(path, CancellationToken.None);
        _last = (path, written, reading);
        return reading;
    }

    /// <summary>Why a reading has no lines: none in the photo, a photo that can't be read, or no recognizer in Windows.</summary>
    /// <param name="brief">A toast's words; the panel says where Windows adds a recognizer.</param>
    public static async Task<string> NothingAsync(RecognizedText? text, bool brief)
    {
        if (text is not null)
        {
            return L.T("No text found in this photo");
        }
        if (await TextRecognizer.IsAvailableAsync())
        {
            return L.T("Can't read this photo");
        }
        return brief
            ? L.T("Windows has no text recognition for your languages")
            : L.T("Windows has no text recognition for your languages. It comes with a language's Optical character recognition feature: Settings → Time & language → Language & region.");
    }
}
