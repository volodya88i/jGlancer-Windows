using JGlancer.Core.FileOps;
using JGlancer.Core.Model;

namespace JGlancer.Core.Conversion;

/// <summary>The rules of Convert… that do not depend on the platform (W-125): names, sizes, quality settings.</summary>
public static class Conversions
{
    /// <summary>Longest sides offered for photos (0: as it is).</summary>
    public static IReadOnlyList<int> PhotoSides { get; } = [0, 3840, 2560, 1920, 1280];

    /// <summary>Shorter sides offered for videos (0: as it is; 1080 is "1080p").</summary>
    public static IReadOnlyList<int> VideoSides { get; } = [0, 2160, 1440, 1080, 720, 480];

    /// <summary>The extension a file of <paramref name="kind"/> gets, without the dot.</summary>
    public static string Extension(MediaKind kind, ConvertChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return kind switch
        {
            MediaKind.Photo => Extension(choice.Photo),
            MediaKind.Video when choice.Video != VideoTarget.SoundOnly => "mp4",
            _ => Extension(choice.Audio),
        };
    }

    public static string Extension(PhotoTarget target) => target switch
    {
        PhotoTarget.Png => "png",
        PhotoTarget.Webp => "webp",
        PhotoTarget.Avif => "avif",
        PhotoTarget.Tiff => "tif",
        _ => "jpg",
    };

    public static string Extension(AudioTarget target) => target switch
    {
        AudioTarget.M4a => "m4a",
        AudioTarget.Opus => "opus",
        AudioTarget.Flac => "flac",
        AudioTarget.Wav => "wav",
        _ => "mp3",
    };

    /// <summary>Lossless formats have no quality to choose.</summary>
    public static bool IsLossless(PhotoTarget target) => target is PhotoTarget.Png or PhotoTarget.Tiff;

    public static bool IsLossless(AudioTarget target) => target is AudioTarget.Flac or AudioTarget.Wav;

    /// <summary>
    /// Where the converted copy of <paramref name="source"/> goes: the same name with the new extension in
    /// <paramref name="folder"/> (null: beside the original), or "Name 2.ext", "Name 3.ext" … when that is taken, the
    /// original itself included. Nothing is ever replaced.
    /// </summary>
    public static string Target(string source, MediaKind kind, ConvertChoice choice, string? folder, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(exists);
        var place = folder ?? Path.GetDirectoryName(source) ?? "";
        var path = Path.Combine(place, Path.GetFileNameWithoutExtension(source) + "." + Extension(kind, choice));
        return FileNames.Vacant(path, candidate => exists(candidate) || FileNames.Same(candidate, source));
    }

    /// <summary>
    /// A photo's size after Convert…: scaled down so its longest side is at most <paramref name="maxSide"/> (0: as it
    /// is), the proportions kept, never larger than it was.
    /// </summary>
    public static (int Width, int Height) PhotoSize(int width, int height, int maxSide)
    {
        var longest = Math.Max(width, height);
        if (maxSide <= 0 || longest <= maxSide)
        {
            return (width, height);
        }
        var scale = (double)maxSide / longest;
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }

    /// <summary>
    /// A video's frame size after Convert…: scaled down so its shorter side is at most <paramref name="maxShortSide"/>
    /// (0: as it is), never larger, both sides even (what the encoders need).
    /// </summary>
    public static (int Width, int Height) VideoSize(int width, int height, int maxShortSide)
    {
        var shorter = Math.Min(width, height);
        var scale = maxShortSide > 0 && shorter > maxShortSide ? (double)maxShortSide / shorter : 1;
        return (Even(width * scale), Even(height * scale));
    }

    private static int Even(double side) => Math.Max(2, (int)Math.Round(side / 2, MidpointRounding.AwayFromZero) * 2);

    /// <summary>JPEG's quality, 0…1.</summary>
    public static float JpegQuality(ConvertQuality quality) => quality switch
    {
        ConvertQuality.Small => 0.75f,
        ConvertQuality.Medium => 0.85f,
        _ => 0.93f,
    };

    /// <summary>WebP's quality, 0…100.</summary>
    public static int WebpQuality(ConvertQuality quality) => quality switch
    {
        ConvertQuality.Small => 70,
        ConvertQuality.Medium => 80,
        _ => 90,
    };

    /// <summary>AVIF's constant rate factor (libaom, 0 best … 63).</summary>
    public static int AvifCrf(ConvertQuality quality) => quality switch
    {
        ConvertQuality.Small => 36,
        ConvertQuality.Medium => 28,
        _ => 20,
    };

    /// <summary>
    /// The audio bit rate in kbit/s of a lossy format (null for lossless ones): MP3 320 / 224 / 128, AAC 256 / 192 /
    /// 128 (High keeps 64 a channel above stereo, as Export Audio does), Opus 192 / 128 / 96.
    /// </summary>
    public static int? AudioKilobits(AudioTarget target, ConvertQuality quality, int channels) => target switch
    {
        AudioTarget.Mp3 => quality switch { ConvertQuality.Small => 128, ConvertQuality.Medium => 224, _ => 320 },
        AudioTarget.M4a => quality switch
        {
            ConvertQuality.Small => 128,
            ConvertQuality.Medium => 192,
            _ => Playback.AudioExports.AacKilobits(channels),
        },
        AudioTarget.Opus => quality switch { ConvertQuality.Small => 96, ConvertQuality.Medium => 128, _ => 192 },
        _ => null,
    };

    /// <summary>The AAC bit rate of a converted video's sound.</summary>
    public static int VideoAudioKilobits(ConvertQuality quality) => quality switch
    {
        ConvertQuality.Small => 128,
        ConvertQuality.Medium => 160,
        _ => 192,
    };

    /// <summary>
    /// The video bit rate in kbit/s: bits per pixel of each frame by quality (H.264 0.10 / 0.065 / 0.04; HEVC 60 % of
    /// that, AV1 50 %), so 1080p at 30 fps in H.264 is about 6.2, 4 or 2.5 Mbit/s; never above
    /// <paramref name="sourceKilobits"/> (the original's own rate, when known), so a converted copy is not bigger
    /// than it needs to be; at least 200.
    /// </summary>
    public static int VideoKilobits(VideoTarget target, ConvertQuality quality, int width, int height, double frameRate, double? sourceKilobits)
    {
        var bitsPerPixel = quality switch
        {
            ConvertQuality.Small => 0.04,
            ConvertQuality.Medium => 0.065,
            _ => 0.10,
        };
        bitsPerPixel *= target switch
        {
            VideoTarget.Hevc => 0.6,
            VideoTarget.Av1 => 0.5,
            _ => 1,
        };
        var fps = frameRate is > 0 and < 241 ? frameRate : 30;
        var kilobits = bitsPerPixel * width * height * fps / 1000;
        if (sourceKilobits is > 0 and var source)
        {
            kilobits = Math.Min(kilobits, source);
        }
        return Math.Max(200, (int)Math.Round(kilobits));
    }

    /// <summary>
    /// The encoders tried for a video codec, first to last: the graphics card's (NVIDIA, Intel, AMD), then Windows'
    /// own (Media Foundation) or, for AV1, the software SVT-AV1. The first that starts is used.
    /// </summary>
    public static IReadOnlyList<string> VideoEncoders(VideoTarget target) => target switch
    {
        VideoTarget.Hevc => ["hevc_nvenc", "hevc_qsv", "hevc_amf", "hevc_mf"],
        VideoTarget.Av1 => ["av1_nvenc", "av1_qsv", "av1_amf", "libsvtav1"],
        _ => ["h264_nvenc", "h264_qsv", "h264_amf", "h264_mf"],
    };
}
