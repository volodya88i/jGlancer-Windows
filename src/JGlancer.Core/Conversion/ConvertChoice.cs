namespace JGlancer.Core.Conversion;

/// <summary>What photos become (W-125).</summary>
public enum PhotoTarget
{
    Jpeg,
    Png,
    Webp,
    Avif,
    Tiff,
}

/// <summary>What videos become (W-125): an MP4 with the codec, or only their sound (in the audio choice's format).</summary>
public enum VideoTarget
{
    H264,
    Hevc,
    Av1,
    SoundOnly,
}

/// <summary>What songs (and the sound of videos, with <see cref="VideoTarget.SoundOnly"/>) become (W-125).</summary>
public enum AudioTarget
{
    Mp3,
    M4a,
    Opus,
    Flac,
    Wav,
}

/// <summary>How hard a lossy format squeezes (W-125): the best looking or sounding, a balance, or small files.</summary>
public enum ConvertQuality
{
    High,
    Medium,
    Small,
}

/// <summary>
/// Convert…'s choices (W-125), one set per kind, remembered between runs. Where the files go is chosen per run and not
/// kept here.
/// </summary>
public sealed record ConvertChoice
{
    public PhotoTarget Photo { get; init; } = PhotoTarget.Jpeg;

    public ConvertQuality PhotoQuality { get; init; } = ConvertQuality.High;

    /// <summary>The longest side at most, in pixels; 0 keeps the size. Photos are never made larger.</summary>
    public int PhotoMaxSide { get; init; }

    /// <summary>Leave out where the photo was taken (its GPS) when the camera facts are copied.</summary>
    public bool PhotoRemovesLocation { get; init; }

    public VideoTarget Video { get; init; } = VideoTarget.H264;

    public ConvertQuality VideoQuality { get; init; } = ConvertQuality.High;

    /// <summary>The shorter side at most (1080 is "1080p", for portrait videos too); 0 keeps the size.</summary>
    public int VideoMaxShortSide { get; init; }

    public AudioTarget Audio { get; init; } = AudioTarget.Mp3;

    public ConvertQuality AudioQuality { get; init; } = ConvertQuality.High;
}
