using System.Globalization;
using System.Runtime.Versioning;
using JGlancer.Core.Playback;
using JGlancer.Mpv;

namespace JGlancer.Platform.Windows;

/// <summary>
/// Export Audio… (W-121): one audio track of a video, the whole of it, into its own file through mpv's encoding mode,
/// streamed (a film's sound never sits in memory). WAV keeps the track's depth; FLAC is lossless; M4A is AAC
/// (256 kbit/s, 64 a channel for surround) or ALAC when the track is lossless.
/// </summary>
[SupportedOSPlatform("windows")]
public static class AudioTrackExporter
{
    /// <summary>
    /// Exports into a temporary folder, then moves the file to <paramref name="target"/>, or to "Name 2.ext" … when
    /// something is already there (nothing is replaced). Returns where the file went.
    /// </summary>
    public static async Task<string> SaveAsync(string video, AudioTrackInfo track, AudioExportFormat format, string target, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(target);
        var folder = SegmentExporter.TemporaryFolder();
        try
        {
            var temporary = Path.Combine(folder, Path.GetFileName(target));
            await ExportAsync(video, track, format, temporary, cancellation).ConfigureAwait(false);
            var destination = Segments.Vacant(target, path => File.Exists(path) || Directory.Exists(path));
            File.Move(temporary, destination);
            return destination;
        }
        finally
        {
            SegmentExporter.RemoveTemporaryFolder(folder);
        }
    }

    /// <summary>Writes the track to <paramref name="target"/> (which must not exist yet).</summary>
    public static async Task ExportAsync(string video, AudioTrackInfo track, AudioExportFormat format, string target, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(video);
        ArgumentNullException.ThrowIfNull(track);
        var facts = await MpvAudioDecoder.ProbeAsync(video, cancellation, track.Id).ConfigureAwait(false)
            ?? throw new NotSupportedException("the track has no audio that can be decoded");
        cancellation.ThrowIfCancellationRequested();
        if (!await MpvEncoder.EncodeAsync(video, target, Options(track, format, facts), cancellation).ConfigureAwait(false))
        {
            cancellation.ThrowIfCancellationRequested();
            throw new IOException("the audio could not be encoded");
        }
    }

    /// <summary>mpv's options for the track and the format.</summary>
    internal static List<(string Name, string Value)> Options(AudioTrackInfo track, AudioExportFormat format, MpvAudioDecoder.AudioFacts facts)
    {
        var options = new List<(string, string)>
        {
            ("aid", track.Id.ToString(CultureInfo.InvariantCulture)),
            ("vid", "no"),
            ("sid", "no"),
        };
        var lossless = facts.Codec.StartsWith("pcm_", StringComparison.Ordinal) || SegmentExporter.LosslessCodecs.Contains(facts.Codec);
        switch (format)
        {
            case AudioExportFormat.Wav:
                options.Add(("of", "wav"));
                options.Add(("oac", SegmentExporter.PcmCodec(facts, SegmentExporter.SourceBits(facts))));
                break;
            case AudioExportFormat.Flac:
                options.Add(("of", "flac"));
                options.Add(("oac", "flac"));
                break;
            case AudioExportFormat.M4a when lossless:
                options.Add(("of", "ipod"));
                options.Add(("oac", "alac"));
                break;
            default:
                options.Add(("of", "ipod"));
                options.Add(("oac", "aac"));
                options.Add(("oacopts", string.Create(CultureInfo.InvariantCulture, $"b={AudioExports.AacKilobits(facts.Channels)}k")));
                break;
        }
        return options;
    }
}
