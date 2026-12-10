using System.Diagnostics;
using System.Runtime.Versioning;
using JGlancer.Core.Playback;
using JGlancer.Platform.Windows;

namespace JGlancer.Tools;

/// <summary>
/// <c>audio-export &lt;video&gt; &lt;folder&gt; [m4a|wav|flac] [all|list]</c>: lists the video's audio tracks and saves the
/// first choice (or every track; list: none) as Export Audio… does (W-121), with the time each took. Reads the video only.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class AudioExportBench
{
    public static async Task<int> RunAsync(string video, string folder, IReadOnlyList<string> rest)
    {
        var format = rest.Select(r => Enum.TryParse<AudioExportFormat>(r, ignoreCase: true, out var f) ? f : (AudioExportFormat?)null)
            .FirstOrDefault(f => f is not null) ?? AudioExportFormat.M4a;
        var clock = Stopwatch.StartNew();
        var listed = await JGlancer.Mpv.MpvTrackProbe.AudioTracksAsync(video, CancellationToken.None);
        var tracks = listed.Select((t, i) => new AudioTrackInfo(t.Id, i + 1, t.Title, t.Language, t.Codec, t.Channels, t.IsDefault)).ToList();
        Console.WriteLine($"{tracks.Count} audio track(s) in {clock.ElapsedMilliseconds} ms");
        foreach (var track in tracks)
        {
            Console.WriteLine($"  {track.Number}: id {track.Id}, {track.Language ?? "-"}, {track.Title ?? "-"}, {track.Codec}, {track.Channels} ch{(track.IsDefault ? ", default" : "")}");
        }
        if (rest.Contains("list"))
        {
            return 0;
        }
        var chosen = rest.Contains("all") ? tracks.Select(t => t.Id).ToHashSet() : AudioExports.FirstChoice(tracks);
        Directory.CreateDirectory(folder);
        foreach (var track in tracks.Where(t => chosen.Contains(t.Id)))
        {
            clock.Restart();
            var target = Path.Combine(folder, AudioExports.FileName(video, track, tracks.Count, format));
            var saved = await AudioTrackExporter.SaveAsync(video, track, format, target, CancellationToken.None);
            Console.WriteLine($"saved {Path.GetFileName(saved)} ({new FileInfo(saved).Length} bytes) in {clock.Elapsed.TotalSeconds:0.0} s");
        }
        return 0;
    }
}
