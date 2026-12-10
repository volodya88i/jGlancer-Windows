using System.Globalization;
using JGlancer.Core.Stems;

namespace JGlancer.Core.Playback;

/// <summary>The file Export Audio… writes (W-121): M4A (AAC, or ALAC from a lossless track), WAV or FLAC.</summary>
public enum AudioExportFormat
{
    M4a,
    Wav,
    Flac,
}

/// <summary>
/// One audio track of a video as Export Audio… lists it: mpv's track id, its place among the file's audio tracks
/// (from 1), and what the file says of it.
/// </summary>
public sealed record AudioTrackInfo(long Id, int Number, string? Title, string? Language, string? Codec, int Channels, bool IsDefault);

/// <summary>The rules of Export Audio… that do not depend on the platform (W-121).</summary>
public static class AudioExports
{
    /// <summary>The extension of <paramref name="format"/>, without the dot.</summary>
    public static string Extension(AudioExportFormat format) => format switch
    {
        AudioExportFormat.Wav => "wav",
        AudioExportFormat.Flac => "flac",
        _ => "m4a",
    };

    /// <summary>
    /// The tracks ticked when the window opens: the one the file marks as its default, else the first (what a player
    /// plays when nobody chooses).
    /// </summary>
    public static IReadOnlySet<long> FirstChoice(IReadOnlyList<AudioTrackInfo> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        var chosen = tracks.FirstOrDefault(t => t.IsDefault) ?? (tracks.Count > 0 ? tracks[0] : null);
        return chosen is null ? new HashSet<long>() : new HashSet<long> { chosen.Id };
    }

    /// <summary>
    /// The saved file's name: "Movie.m4a" when the video has one audio track; with several, "Movie - Audio 2 (eng,
    /// Commentary).m4a", the track's number, language and title, so the files of one export never collide.
    /// </summary>
    public static string FileName(string video, AudioTrackInfo track, int trackCount, AudioExportFormat format)
    {
        ArgumentNullException.ThrowIfNull(video);
        ArgumentNullException.ThrowIfNull(track);
        var name = Path.GetFileNameWithoutExtension(video);
        if (trackCount > 1)
        {
            name += string.Create(CultureInfo.InvariantCulture, $" - Audio {track.Number}");
            var details = new[] { track.Language, track.Title }.Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
            if (details.Count > 0)
            {
                name += $" ({string.Join(", ", details)})";
            }
        }
        return StemNaming.Safe(name) + "." + Extension(format);
    }

    /// <summary>
    /// The AAC bit rate in kbit/s: 256 for mono and stereo, 64 a channel above that (5.1: 384), so surround keeps the
    /// stereo's quality per pair of channels.
    /// </summary>
    public static int AacKilobits(int channels) => Math.Max(256, 64 * channels);
}
