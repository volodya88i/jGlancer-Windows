using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using JGlancer.Platform.Windows;

namespace JGlancer.Tools;

/// <summary>
/// <c>thumbbench &lt;folder&gt; [n]</c>: for up to n photos of each type in a folder (read-only), the time of a 320-pixel
/// thumbnail through WIC (decode at size) and through the Windows thumbnail system (its cache when Explorer has one).
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ThumbBench
{
    /// <summary>One file through each WIC interpolation mode.</summary>
    public static void Modes(string file)
    {
        foreach (var (mode, name) in new[] { (0, "nearest"), (1, "linear"), (2, "cubic"), (3, "fant"), (4, "high quality cubic") })
        {
            WicPhotoDecoder.Interpolation = mode;
            var clock = Stopwatch.StartNew();
            var image = WicPhotoDecoder.DecodeFile(file, 320, 320);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name,-20} {clock.Elapsed.TotalMilliseconds,8:0.0} ms {image?.Image.Width}x{image?.Image.Height}"));
        }
        WicPhotoDecoder.Interpolation = 3;
    }

    /// <summary>
    /// <c>viewerbench &lt;file|folder&gt; [width height] [n]</c>: up to n photos (read-only) decoded as the photo viewer
    /// decodes them, to fit the screen, each twice: the first time pays for the codec, the second is the decode alone.
    /// </summary>
    public static void Viewer(string target, int width, int height, int count)
    {
        var files = Directory.Exists(target)
            ? Directory.EnumerateFiles(target).Where(f => Core.Scanning.MediaClassifier.Classify(f)?.Kind == Core.Model.MediaKind.Photo).Take(count).ToList()
            : [target];
        foreach (var file in files)
        {
            var clock = Stopwatch.StartNew();
            var image = WicPhotoDecoder.DecodeFile(file, width, height);
            var first = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            WicPhotoDecoder.DecodeFile(file, width, height);
            var second = clock.Elapsed.TotalMilliseconds;
            WicPhotoDecoder.ConvertsColor = false;
            clock.Restart();
            WicPhotoDecoder.DecodeFile(file, width, height);
            var plain = clock.Elapsed.TotalMilliseconds;
            WicPhotoDecoder.ConvertsColor = true;
            WicPhotoDecoder.Interpolation = 1;
            clock.Restart();
            WicPhotoDecoder.DecodeFile(file, width, height);
            var linear = clock.Elapsed.TotalMilliseconds;
            WicPhotoDecoder.Interpolation = 3;
            clock.Restart();
            WicPhotoDecoder.DecodeFile(file, 64, 64);
            var tiny = clock.Elapsed.TotalMilliseconds;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{first,8:0.0} ms {second,8:0.0} ms  no color {plain,6:0.0}  linear {linear,6:0.0}  64px {tiny,6:0.0}  {image?.Image.Width}x{image?.Image.Height} of {image?.FullWidth}x{image?.FullHeight}  {Path.GetFileName(file)}"));
        }
        if (files.Count >= 2)
        {
            // The first photo with the second decoding beside it, as the viewer's two slots did.
            var clock = Stopwatch.StartNew();
            var beside = Task.Run(() => WicPhotoDecoder.DecodeFile(files[1], width, height));
            WicPhotoDecoder.DecodeFile(files[0], width, height);
            var shared = clock.Elapsed.TotalMilliseconds;
            beside.Wait();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{shared,8:0.0} ms  {Path.GetFileName(files[0])} with {Path.GetFileName(files[1])} beside it"));
        }
    }

    /// <summary><c>thumbsizes &lt;files…|folder&gt; [size]</c>: what Windows' thumbnail cache gives for a request of that size.</summary>
    public static void Sizes(string target, int size)
    {
        var files = Directory.Exists(target)
            ? Directory.EnumerateFiles(target).Where(f => Core.Scanning.MediaClassifier.Classify(f) is not null).Take(40)
            : [target];
        foreach (var file in files)
        {
            var cached = WindowsThumbnailGenerator.Shell(file, size, cacheOnly: true);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{(cached is null ? "miss" : $"{cached.Width}x{cached.Height}"),-10} {Path.GetFileName(file)}"));
        }
    }

    public static void Run(string folder, int count)
    {
        foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".heic" })
        {
            var files = Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories).Take(count).ToList();
            if (files.Count == 0)
            {
                continue;
            }
            double wic = 0, shell = 0, cached = 0, worst = 0;
            var worstFile = "";
            var cacheHits = 0;
            int wicHits = 0, shellHits = 0;
            foreach (var file in files)
            {
                var clock = Stopwatch.StartNew();
                if (WindowsThumbnailGenerator.Shell(file, 320, cacheOnly: true) is not null)
                {
                    cacheHits++;
                }
                cached += clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                if (extension is ".jpg" or ".png" or ".heic" && WindowsThumbnailGenerator.Photo(file, 320) is not null)
                {
                    wicHits++;
                }
                wic += clock.Elapsed.TotalMilliseconds;
                if (clock.Elapsed.TotalMilliseconds > worst)
                {
                    worst = clock.Elapsed.TotalMilliseconds;
                    worstFile = Path.GetFileName(file);
                }
                clock.Restart();
                if (WindowsThumbnailGenerator.Shell(file, 320) is not null)
                {
                    shellHits++;
                }
                shell += clock.Elapsed.TotalMilliseconds;
            }
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{extension,-6} {files.Count,3} files | WIC {wic / files.Count,7:0.0} ms ({wicHits} ok) | Shell {shell / files.Count,7:0.0} ms ({shellHits} ok) | Windows cache {cached / files.Count,6:0.0} ms ({cacheHits} hits) | WIC worst {worst:0} ms {worstFile}"));
        }
    }
}
