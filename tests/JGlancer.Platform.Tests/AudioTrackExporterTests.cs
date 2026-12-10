using System.Buffers.Binary;
using System.Text;
using JGlancer.Core.Playback;
using JGlancer.Core.Tests.Support;
using JGlancer.Mpv;
using JGlancer.Platform.Windows;

namespace JGlancer.Platform.Tests;

/// <summary>Export Audio… (W-121) on a Matroska file with two audio tracks of different lengths, written here.</summary>
public sealed class AudioTrackExporterTests
{
    private static async Task<double> DurationOf(string path)
    {
        using var player = new MpvPlayer(video: false);
        var loaded = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        player.FileLoaded += () => loaded.TrySetResult(player.Duration ?? 0);
        player.Ended += _ => loaded.TrySetResult(-1);
        player.Load(path, paused: true);
        return await loaded.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static async Task<List<AudioTrackInfo>> TracksOf(string path)
    {
        var listed = await MpvTrackProbe.AudioTracksAsync(path, TestContext.Current.CancellationToken);
        return [.. listed.Select((t, i) => new AudioTrackInfo(t.Id, i + 1, t.Title, t.Language, t.Codec, t.Channels, t.IsDefault))];
    }

    [Fact]
    public async Task EveryAudioTrackIsListed()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        var video = folder.Full("two tracks.mkv");
        TwoTrackMatroska.Write(video);
        var tracks = await TracksOf(video);
        Assert.Equal(2, tracks.Count);
        Assert.Equal(("Main", "eng", true), (tracks[0].Title, tracks[0].Language, tracks[0].IsDefault));
        Assert.Equal(("Commentary", "rus", false), (tracks[1].Title, tracks[1].Language, tracks[1].IsDefault));
        Assert.Equal(new HashSet<long> { tracks[0].Id }, AudioExports.FirstChoice(tracks));
        Assert.Empty(await MpvTrackProbe.AudioTracksAsync(folder.Full("missing.mkv"), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(AudioExportFormat.M4a, 0, 1.0)]
    [InlineData(AudioExportFormat.Wav, 1, 2.0)]
    [InlineData(AudioExportFormat.Flac, 1, 2.0)]
    public async Task TheChosenTrackIsSavedWhole(AudioExportFormat format, int index, double seconds)
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        var video = folder.Full("two tracks.mkv");
        TwoTrackMatroska.Write(video);
        var tracks = await TracksOf(video);
        var target = folder.Full(AudioExports.FileName(video, tracks[index], tracks.Count, format));
        var saved = await AudioTrackExporter.SaveAsync(video, tracks[index], format, target, TestContext.Current.CancellationToken);
        Assert.Equal(target, saved);
        Assert.Equal(seconds, await DurationOf(saved), 1);
        // Never replaced: a second export goes beside the first.
        var again = await AudioTrackExporter.SaveAsync(video, tracks[index], format, target, TestContext.Current.CancellationToken);
        Assert.NotEqual(saved, again);
        Assert.True(File.Exists(saved) && File.Exists(again));
    }

    /// <summary>
    /// A minimal Matroska file: two mono 16-bit PCM tracks at 8 kHz, "Main" (English, default, 1 s of 440 Hz) and
    /// "Commentary" (Russian, 2 s of 880 Hz), in one cluster of 0.1 s blocks.
    /// </summary>
    private static class TwoTrackMatroska
    {
        private const int Rate = 8000;

        public static void Write(string path)
        {
            var header = Element(0x1A45DFA3, Uint(0x4286, 1), Uint(0x42F7, 1), Uint(0x42F2, 4), Uint(0x42F3, 8),
                Text(0x4282, "matroska"), Uint(0x4287, 4), Uint(0x4285, 2));
            var info = Element(0x1549A966, Uint(0x2AD7B1, 1_000_000), Text(0x4D80, "test"), Text(0x5741, "test"), Float(0x4489, 2000));
            var tracks = Element(0x1654AE6B, Track(1, "Main", "eng", isDefault: true), Track(2, "Commentary", "rus", isDefault: false));
            var blocks = new List<byte[]> { Uint(0xE7, 0) };
            for (var at = 0; at < 2 * Rate; at += Rate / 10)
            {
                var milliseconds = at * 1000 / Rate;
                if (at < Rate)
                {
                    blocks.Add(Block(1, milliseconds, Tone(440, at, Rate / 10)));
                }
                blocks.Add(Block(2, milliseconds, Tone(880, at, Rate / 10)));
            }
            var segment = Element(0x18538067, info, tracks, Element(0x1F43B675, [.. blocks]));
            File.WriteAllBytes(path, [.. header, .. segment]);
        }

        private static byte[] Track(int number, string name, string language, bool isDefault) =>
            Element(0xAE, Uint(0xD7, number), Uint(0x73C5, number), Uint(0x83, 2), Uint(0x88, isDefault ? 1 : 0),
                Text(0x86, "A_PCM/INT/LIT"), Text(0x22B59C, language), Text(0x536E, name),
                Element(0xE1, Float(0xB5, Rate), Uint(0x9F, 1), Uint(0x6264, 16)));

        private static byte[] Tone(double hertz, int first, int count)
        {
            var bytes = new byte[count * 2];
            for (var i = 0; i < count; i++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), (short)(Math.Sin((first + i) * hertz * 2 * Math.PI / Rate) * 8000));
            }
            return bytes;
        }

        /// <summary>A SimpleBlock: the track, its time from the cluster's, a keyframe flag, the samples.</summary>
        private static byte[] Block(int track, int milliseconds, byte[] samples) =>
            Element(0xA3, [(byte)(0x80 | track), (byte)(milliseconds >> 8), (byte)milliseconds, 0x80, .. samples]);

        private static byte[] Element(uint id, params byte[][] children)
        {
            var body = children.SelectMany(c => c).ToArray();
            var size = new byte[8];
            BinaryPrimitives.WriteUInt64BigEndian(size, (ulong)body.Length);
            // An 8-byte size: 0x01 then seven bytes.
            size[0] = 0x01;
            return [.. Id(id), .. size, .. body];
        }

        private static byte[] Id(uint id)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, id);
            return [.. bytes.SkipWhile(b => b == 0)];
        }

        private static byte[] Uint(uint id, long value)
        {
            var bytes = new byte[8];
            BinaryPrimitives.WriteInt64BigEndian(bytes, value);
            var trimmed = bytes.SkipWhile(b => b == 0).ToArray();
            return Element(id, trimmed.Length == 0 ? [0] : trimmed);
        }

        private static byte[] Float(uint id, double value)
        {
            var bytes = new byte[8];
            BinaryPrimitives.WriteDoubleBigEndian(bytes, value);
            return Element(id, bytes);
        }

        private static byte[] Text(uint id, string value) => Element(id, Encoding.UTF8.GetBytes(value));
    }
}
