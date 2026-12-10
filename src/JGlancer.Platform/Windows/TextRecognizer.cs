using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using JGlancer.Core.TextRecognition;
using JGlancer.Platform.Windows.Com;

namespace JGlancer.Platform.Windows;

/// <summary>
/// Reads the text in a photo with Windows' own text recognition (Windows.Media.Ocr, W-128), offline. Windows installs a
/// recognizer with a language's "Optical character recognition" feature (English nearly always). Each recognizer reads
/// the photo once, the user's first language first, and the reading that looks most like words wins
/// (<see cref="TextPlausibility"/>): one recognizer reads one script, so Cyrillic read as English is noise. The photo
/// is decoded as the viewer decodes it (HEIC, RAW, turned upright), at most the recognizer's largest size, on a thread
/// of its own joined to the Windows Runtime.
/// </summary>
[SupportedOSPlatform("windows")]
public static unsafe class TextRecognizer
{
    private const int Bgra8 = 87;
    private const int AsyncStarted = 0;
    private const int AsyncCompleted = 1;
    private const int MaxLanguages = 4;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    /// <summary>The text in <paramref name="path"/>; no lines when it has none; null when Windows has no recognizer
    /// or the photo cannot be read.</summary>
    public static Task<RecognizedText?> RecognizeAsync(string path, CancellationToken cancellation)
    {
        var done = new TaskCompletionSource<RecognizedText?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var joined = WinRt.Enter();
            try
            {
                done.TrySetResult(Recognize(path, cancellation));
            }
            catch (OperationCanceledException)
            {
                done.TrySetCanceled(cancellation);
            }
            catch (Exception error) when (error is COMException or InvalidCastException or IOException or UnauthorizedAccessException
                or OutOfMemoryException or ArgumentException)
            {
                Trace.TraceWarning($"Text recognition of {path} failed: {error}");
                done.TrySetResult(null);
            }
            finally
            {
                if (joined)
                {
                    WinRt.Leave();
                }
            }
        })
        {
            IsBackground = true,
            Name = "text recognition",
        };
        thread.Start();
        return done.Task;
    }

    /// <summary>Whether Windows has a recognizer installed (for any language).</summary>
    public static Task<bool> IsAvailableAsync() => Task.Run(() =>
    {
        var joined = WinRt.Enter();
        try
        {
            var engines = Engines();
            foreach (var engine in engines)
            {
                ComInterop.Release(engine);
            }
            return engines.Count > 0;
        }
        catch (COMException)
        {
            return false;
        }
        finally
        {
            if (joined)
            {
                WinRt.Leave();
            }
        }
    });

    private static IOcrEngine? Engine()
    {
        var statics = WinRt.Factory<IOcrEngineStatics>("Windows.Media.Ocr.OcrEngine");
        if (statics is null)
        {
            return null;
        }
        try
        {
            nint engine;
            return statics.TryCreateFromUserProfileLanguages(&engine) < 0 ? null : WinRt.As<IOcrEngine>(engine);
        }
        finally
        {
            ComInterop.Release(statics);
        }
    }

    /// <summary>
    /// A recognizer per installed language: the one for the user's first language that has one, then one for each other
    /// language (en-GB beside en-US counts once). Windows' own choice reads only the first, and Cyrillic read as English
    /// is noise.
    /// </summary>
    private static List<IOcrEngine> Engines()
    {
        var engines = new List<IOcrEngine>();
        var languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Engine() is { } preferred)
        {
            engines.Add(preferred);
            languages.Add(Primary(Language(preferred)));
        }
        var statics = WinRt.Factory<IOcrEngineStatics>("Windows.Media.Ocr.OcrEngine");
        if (statics is null)
        {
            return engines;
        }
        try
        {
            nint view;
            if (statics.GetAvailableRecognizerLanguages(&view) < 0 || WinRt.As<IVectorViewOfLanguage>(view) is not { } available)
            {
                return engines;
            }
            try
            {
                uint count;
                if (available.GetSize(&count) < 0)
                {
                    return engines;
                }
                for (uint i = 0; i < count && engines.Count < MaxLanguages; i++)
                {
                    nint language;
                    if (available.GetAt(i, &language) < 0 || language == 0)
                    {
                        continue;
                    }
                    try
                    {
                        nint created;
                        // As takes over one reference; the loop keeps its own for TryCreateFromLanguage.
                        _ = Marshal.AddRef(language);
                        if (WinRt.As<ILanguage>(language) is { } named)
                        {
                            nint tag;
                            var primary = named.GetLanguageTag(&tag) < 0 ? "" : Primary(WinRt.Take(tag));
                            ComInterop.Release(named);
                            if (primary.Length > 0 && languages.Add(primary)
                                && statics.TryCreateFromLanguage(language, &created) >= 0 && WinRt.As<IOcrEngine>(created) is { } engine)
                            {
                                engines.Add(engine);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.Release(language);
                    }
                }
            }
            finally
            {
                ComInterop.Release(available);
            }
        }
        finally
        {
            ComInterop.Release(statics);
        }
        return engines;
    }

    /// <summary>"en-US" → "en".</summary>
    private static string Primary(string tag) => tag.Split('-')[0];

    private static uint MaxDimension()
    {
        var statics = WinRt.Factory<IOcrEngineStatics>("Windows.Media.Ocr.OcrEngine");
        if (statics is null)
        {
            return 0;
        }
        try
        {
            uint side;
            return statics.GetMaxImageDimension(&side) < 0 ? 0 : side;
        }
        finally
        {
            ComInterop.Release(statics);
        }
    }

    private static RecognizedText? Recognize(string path, CancellationToken cancellation)
    {
        var engines = Engines();
        if (engines.Count == 0)
        {
            return null;
        }
        try
        {
            var side = (int)Math.Min(MaxDimension() is > 0 and var max ? max : 4096, 8192);
            if (WicPhotoDecoder.DecodeFile(path, side, side) is not { } decoded)
            {
                return null;
            }
            cancellation.ThrowIfCancellationRequested();
            var image = decoded.Image;
            var pixels = OnWhite(image.Pixels);
            // Each language reads the picture; the reading with the most plausible words wins (the first on a tie).
            RecognizedText? best = null;
            var bestScore = -1;
            foreach (var engine in engines)
            {
                if (Recognize(engine, pixels, image.Width, image.Height, cancellation) is not { } reading)
                {
                    continue;
                }
                var score = TextPlausibility.Score(reading.Lines.Select(line => line.Text));
                if (score > bestScore)
                {
                    (best, bestScore) = (reading, score);
                }
            }
            return best;
        }
        finally
        {
            foreach (var engine in engines)
            {
                ComInterop.Release(engine);
            }
        }
    }

    /// <summary>Premultiplied BGRA laid on white: transparent parts read as paper, not as black ink.</summary>
    internal static byte[] OnWhite(byte[] premultiplied)
    {
        var pixels = new byte[premultiplied.Length];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var clear = 255 - premultiplied[i + 3];
            pixels[i] = (byte)Math.Min(255, premultiplied[i] + clear);
            pixels[i + 1] = (byte)Math.Min(255, premultiplied[i + 1] + clear);
            pixels[i + 2] = (byte)Math.Min(255, premultiplied[i + 2] + clear);
            pixels[i + 3] = 255;
        }
        return pixels;
    }

    private static RecognizedText? Recognize(IOcrEngine engine, byte[] pixels, int width, int height, CancellationToken cancellation)
    {
        var bitmap = SoftwareBitmap(pixels, width, height);
        if (bitmap == 0)
        {
            return null;
        }
        nint started;
        var result = engine.RecognizeAsync(bitmap, &started);
        Marshal.Release(bitmap);
        if (result < 0 || WinRt.As<IAsyncOperationOfOcrResult>(started) is not { } operation)
        {
            return null;
        }
        try
        {
            if (!Wait(operation, cancellation))
            {
                return null;
            }
            nint found;
            if (operation.GetResults(&found) < 0 || WinRt.As<IOcrResult>(found) is not { } ocr)
            {
                return null;
            }
            try
            {
                return new RecognizedText(Language(engine), Lines(ocr, width, height), Angle(ocr));
            }
            finally
            {
                ComInterop.Release(ocr);
            }
        }
        finally
        {
            ComInterop.Release(operation);
        }
    }

    /// <summary>A Bgra8 SoftwareBitmap holding a copy of the pixels (0 on failure).</summary>
    private static nint SoftwareBitmap(byte[] pixels, int width, int height)
    {
        var buffers = WinRt.Factory<ICryptographicBufferStatics>("Windows.Security.Cryptography.CryptographicBuffer");
        var bitmaps = WinRt.Factory<ISoftwareBitmapStatics>("Windows.Graphics.Imaging.SoftwareBitmap");
        try
        {
            if (buffers is null || bitmaps is null)
            {
                return 0;
            }
            nint buffer;
            fixed (byte* bytes = pixels)
            {
                if (buffers.CreateFromByteArray((uint)pixels.Length, bytes, &buffer) < 0 || buffer == 0)
                {
                    return 0;
                }
            }
            nint bitmap;
            var result = bitmaps.CreateCopyFromBuffer(buffer, Bgra8, width, height, &bitmap);
            Marshal.Release(buffer);
            return result < 0 ? 0 : bitmap;
        }
        finally
        {
            ComInterop.Release(buffers);
            ComInterop.Release(bitmaps);
        }
    }

    /// <summary>
    /// Waits for the recognition: its status is looked at every few milliseconds on this thread, which exists only for
    /// this one recognition (a completion handler would be a WinRT delegate of our own). False when it failed or was stopped.
    /// </summary>
    private static bool Wait(IAsyncOperationOfOcrResult operation, CancellationToken cancellation)
    {
        var info = (IAsyncInfo)operation;
        var clock = Stopwatch.StartNew();
        while (true)
        {
            int status;
            if (info.GetStatus(&status) < 0)
            {
                return false;
            }
            if (status != AsyncStarted)
            {
                return status == AsyncCompleted;
            }
            if (cancellation.IsCancellationRequested || clock.Elapsed > Limit)
            {
                info.Cancel();
                cancellation.ThrowIfCancellationRequested();
                return false;
            }
            Thread.Sleep(10);
        }
    }

    /// <summary>The degrees the text lies turned (0 for level text).</summary>
    private static double Angle(IOcrResult ocr)
    {
        nint pointer;
        if (ocr.GetTextAngle(&pointer) < 0 || WinRt.As<IReferenceOfDouble>(pointer) is not { } reference)
        {
            return 0;
        }
        try
        {
            double angle;
            return reference.GetValue(&angle) < 0 || !double.IsFinite(angle) ? 0 : angle;
        }
        finally
        {
            ComInterop.Release(reference);
        }
    }

    /// <summary>The words of a line, their boxes as fractions of the picture read.</summary>
    private static List<RecognizedWord> Words(IOcrLine line, int width, int height)
    {
        var words = new List<RecognizedWord>();
        nint view;
        if (line.GetWords(&view) < 0 || WinRt.As<IVectorViewOfOcrWord>(view) is not { } vector)
        {
            return words;
        }
        try
        {
            uint count;
            if (vector.GetSize(&count) < 0)
            {
                return words;
            }
            for (uint i = 0; i < count; i++)
            {
                nint item;
                if (vector.GetAt(i, &item) < 0 || WinRt.As<IOcrWord>(item) is not { } word)
                {
                    continue;
                }
                try
                {
                    WinRtRect box;
                    nint text;
                    if (word.GetBoundingRect(&box) >= 0 && word.GetText(&text) >= 0 && WinRt.Take(text) is { Length: > 0 } said)
                    {
                        words.Add(new RecognizedWord(said, (double)box.X / width, (double)box.Y / height, (double)box.Width / width, (double)box.Height / height));
                    }
                }
                finally
                {
                    ComInterop.Release(word);
                }
            }
        }
        finally
        {
            ComInterop.Release(vector);
        }
        return words;
    }

    private static List<RecognizedLine> Lines(IOcrResult ocr, int width, int height)
    {
        var lines = new List<RecognizedLine>();
        nint view;
        if (ocr.GetLines(&view) < 0 || WinRt.As<IVectorViewOfOcrLine>(view) is not { } vector)
        {
            return lines;
        }
        try
        {
            uint count;
            if (vector.GetSize(&count) < 0)
            {
                return lines;
            }
            for (uint i = 0; i < count; i++)
            {
                nint item;
                if (vector.GetAt(i, &item) < 0 || WinRt.As<IOcrLine>(item) is not { } line)
                {
                    continue;
                }
                try
                {
                    nint text;
                    if (line.GetText(&text) >= 0 && WinRt.Take(text) is { Length: > 0 } said)
                    {
                        lines.Add(new RecognizedLine(said, Words(line, width, height)));
                    }
                }
                finally
                {
                    ComInterop.Release(line);
                }
            }
        }
        finally
        {
            ComInterop.Release(vector);
        }
        return lines;
    }

    private static string Language(IOcrEngine engine)
    {
        nint pointer;
        if (engine.GetRecognizerLanguage(&pointer) < 0 || WinRt.As<ILanguage>(pointer) is not { } language)
        {
            return "";
        }
        try
        {
            nint tag;
            return language.GetLanguageTag(&tag) < 0 ? "" : WinRt.Take(tag);
        }
        finally
        {
            ComInterop.Release(language);
        }
    }
}
