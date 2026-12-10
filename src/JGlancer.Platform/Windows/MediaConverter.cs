using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.Versioning;
using JGlancer.Core.Conversion;
using JGlancer.Core.FileOps;
using JGlancer.Core.Model;
using JGlancer.Mpv;

namespace JGlancer.Platform.Windows;

/// <summary>
/// Convert… (W-125): one file into a new one, the original only read. Photos go through WIC
/// (<see cref="WicPhotoConverter"/>; WebP and AVIF are encoded by FFmpeg inside libmpv from an upright PNG), videos and
/// songs through mpv's encoding mode (videos: an MP4 with H.264, HEVC or AV1 made by the graphics card when it can,
/// else by Windows or SVT-AV1, with the first sound track as AAC; subtitles are left out). The file is written as a
/// hidden ".name.partial" beside its target and renamed into place at the end; a failure or Stop removes it.
/// </summary>
[SupportedOSPlatform("windows")]
public static class MediaConverter
{
    // Tags the containers add that mean nothing in the new file.
    private const string DroppedTags = "major_brand,minor_version,compatible_brands,handler_name,encoder,iTunSMPB";

    // The encoder that worked for each codec on this PC, tried first next time.
    private static readonly ConcurrentDictionary<VideoTarget, string> s_working = new();

    /// <summary>
    /// Converts <paramref name="source"/> of <paramref name="kind"/> as <paramref name="choice"/> says into
    /// <paramref name="target"/>, or "Name 2.ext" … when that is taken by then. Returns the file made.
    /// </summary>
    /// <param name="progress">0…1 while it works (any thread).</param>
    public static async Task<string> ConvertAsync(string source, MediaKind kind, ConvertChoice choice, string target,
        Action<double>? progress, CancellationToken cancellation)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentException.ThrowIfNullOrEmpty(target);
        var folder = Path.GetDirectoryName(target) ?? throw new ArgumentException("no folder", nameof(target));
        Directory.CreateDirectory(folder);
        var partial = Path.Combine(folder, "." + Path.GetFileName(target) + ".partial");
        try
        {
            TryDelete(partial);
            switch (kind)
            {
                case MediaKind.Photo:
                    await PhotoAsync(source, choice, partial, cancellation).ConfigureAwait(false);
                    break;
                case MediaKind.Video when choice.Video != VideoTarget.SoundOnly:
                    await VideoAsync(source, choice, partial, progress, cancellation).ConfigureAwait(false);
                    break;
                default:
                    await AudioAsync(source, choice, partial, progress, cancellation).ConfigureAwait(false);
                    break;
            }
            cancellation.ThrowIfCancellationRequested();
            var destination = FileNames.Vacant(target, path => File.Exists(path) || Directory.Exists(path));
            File.Move(partial, destination);
            progress?.Invoke(1);
            return destination;
        }
        finally
        {
            TryDelete(partial);
        }
    }

    private static async Task PhotoAsync(string source, ConvertChoice choice, string partial, CancellationToken cancellation)
    {
        if (choice.Photo is PhotoTarget.Jpeg or PhotoTarget.Png or PhotoTarget.Tiff)
        {
            await Task.Run(() => WicPhotoConverter.Convert(source, partial, choice.Photo, choice.PhotoQuality, choice.PhotoMaxSide,
                choice.PhotoRemovesLocation), cancellation).ConfigureAwait(false);
            return;
        }
        // WebP and AVIF: the upright, sRGB, scaled photo as a lossless PNG first, which FFmpeg then encodes.
        var temporary = SegmentExporter.TemporaryFolder();
        try
        {
            var png = Path.Combine(temporary, "photo.png");
            await Task.Run(() => WicPhotoConverter.Convert(source, png, PhotoTarget.Png, choice.PhotoQuality, choice.PhotoMaxSide, true),
                cancellation).ConfigureAwait(false);
            if (!await MpvEncoder.EncodeAsync(png, partial, StillOptions(choice), cancellation).ConfigureAwait(false))
            {
                cancellation.ThrowIfCancellationRequested();
                throw new IOException($"the {choice.Photo} encoder failed");
            }
        }
        finally
        {
            SegmentExporter.RemoveTemporaryFolder(temporary);
        }
    }

    /// <summary>mpv's options for one still picture as WebP or AVIF.</summary>
    internal static List<(string Name, string Value)> StillOptions(ConvertChoice choice) => choice.Photo == PhotoTarget.Avif
        ?
        [
            ("frames", "1"),
            ("ovc", "libaom-av1"),
            ("ovcopts", Invariant($"crf={Conversions.AvifCrf(choice.PhotoQuality)},cpu-used=6,still-picture=1")),
            ("of", "avif"),
        ]
        :
        [
            ("frames", "1"),
            ("ovc", "libwebp"),
            ("ovcopts", Invariant($"quality={Conversions.WebpQuality(choice.PhotoQuality)}")),
            ("of", "webp"),
        ];

    private static async Task AudioAsync(string source, ConvertChoice choice, string partial, Action<double>? progress, CancellationToken cancellation)
    {
        var facts = await MpvAudioDecoder.ProbeAsync(source, cancellation).ConfigureAwait(false)
            ?? throw new NotSupportedException("the file has no sound that can be decoded");
        cancellation.ThrowIfCancellationRequested();
        if (!await MpvEncoder.EncodeAsync(source, partial, AudioOptions(choice, facts), cancellation, progress).ConfigureAwait(false))
        {
            cancellation.ThrowIfCancellationRequested();
            throw new IOException("the sound could not be encoded");
        }
    }

    /// <summary>mpv's options for the sound alone in <paramref name="choice"/>'s audio format.</summary>
    internal static List<(string Name, string Value)> AudioOptions(ConvertChoice choice, MpvAudioDecoder.AudioFacts facts)
    {
        var options = new List<(string, string)> { ("vid", "no"), ("sid", "no"), ("oremove-metadata", DroppedTags) };
        var kilobits = Conversions.AudioKilobits(choice.Audio, choice.AudioQuality, facts.Channels);
        var (codec, container) = choice.Audio switch
        {
            AudioTarget.M4a => ("aac", "ipod"),
            AudioTarget.Opus => ("libopus", "opus"),
            AudioTarget.Flac => ("flac", "flac"),
            AudioTarget.Wav => (SegmentExporter.PcmCodec(facts, SegmentExporter.SourceBits(facts)), "wav"),
            _ => ("libmp3lame", "mp3"),
        };
        options.Add(("oac", codec));
        options.Add(("of", container));
        if (kilobits is { } rate)
        {
            options.Add(("oacopts", Invariant($"b={rate}k")));
        }
        return options;
    }

    private static async Task VideoAsync(string source, ConvertChoice choice, string partial, Action<double>? progress, CancellationToken cancellation)
    {
        var shape = await MpvDetailsProbe.VideoShapeAsync(source, cancellation).ConfigureAwait(false)
            ?? throw new NotSupportedException("the file has no video that can be decoded");
        cancellation.ThrowIfCancellationRequested();
        var sourceKilobits = shape.Duration > 0 ? new FileInfo(source).Length * 8 / shape.Duration / 1000 : (double?)null;
        var encoders = Conversions.VideoEncoders(choice.Video).ToList();
        if (s_working.TryGetValue(choice.Video, out var known))
        {
            encoders.Remove(known);
            encoders.Insert(0, known);
        }
        foreach (var encoder in encoders)
        {
            var options = VideoOptions(choice, shape, sourceKilobits, encoder);
            if (await MpvEncoder.EncodeAsync(source, partial, options, cancellation, progress).ConfigureAwait(false))
            {
                s_working[choice.Video] = encoder;
                return;
            }
            cancellation.ThrowIfCancellationRequested();
            if (File.Exists(partial))
            {
                // It started and failed on the way: the video itself is the trouble, not the encoder.
                throw new IOException($"{encoder} stopped part way");
            }
        }
        throw new NotSupportedException($"no {choice.Video} encoder works on this PC");
    }

    /// <summary>mpv's options for an MP4 through <paramref name="encoder"/>: the frame size, the bit rates, the first sound track.</summary>
    internal static List<(string Name, string Value)> VideoOptions(ConvertChoice choice, VideoShape shape, double? sourceKilobits, string encoder)
    {
        var (width, height) = Conversions.VideoSize(shape.Width, shape.Height, choice.VideoMaxShortSide);
        var kilobits = Conversions.VideoKilobits(choice.Video, choice.VideoQuality, width, height, shape.FrameRate, sourceKilobits);
        var options = new List<(string, string)>
        {
            ("sid", "no"),
            ("ovc", encoder),
            ("ovcopts", Invariant($"b={kilobits}k")),
            ("oac", "aac"),
            ("oacopts", Invariant($"b={Conversions.VideoAudioKilobits(choice.VideoQuality)}k")),
            ("of", "mp4"),
            // The index at the start, so the file plays while it streams or downloads.
            ("ofopts", "movflags=+faststart"),
            ("oremove-metadata", DroppedTags),
        };
        if (width != shape.Width || height != shape.Height)
        {
            // The stored frame; mpv turns a rotated video upright after its filters.
            options.Add(("vf", Invariant($"scale=w={width}:h={height}")));
        }
        return options;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
