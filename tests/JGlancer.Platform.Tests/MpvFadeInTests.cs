using System.Buffers.Binary;
using JGlancer.Core.Playback;
using JGlancer.Core.Tests.Support;
using JGlancer.Mpv;

namespace JGlancer.Platform.Tests;

/// <summary>The players' fade-in (no click when a song starts): the sound rises over 15 ms from where it starts.</summary>
public sealed class MpvFadeInTests
{
    private const int Rate = 48000;
    private const short Level = 16000;

    [Fact]
    public async Task SoundRisesFromSilenceAtTheStart()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        var pcm = await FadedAsync(start: 0);
        AssertRises(pcm);
    }

    /// <summary>A file opened in its middle (or an exact seek): mpv drops what lies before the start after the filters (W-129).</summary>
    [Fact]
    public async Task SoundRisesFromSilenceWhereAFileOpensInItsMiddle()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        var pcm = await FadedAsync(start: 0.4);
        AssertRises(pcm);
    }

    private static async Task<PcmAudio> FadedAsync(double start)
    {
        using var folder = new TemporaryDirectory();
        // One second of a steady stereo level: it starts at full level, as a song cut in mid-wave.
        var frames = Rate;
        var data = new byte[frames * 4];
        for (var i = 0; i < frames * 2; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), Level);
        }
        var source = folder.Full("level.wav");
        await File.WriteAllBytesAsync(source, PcmFiles.WriteWave(new PcmAudio(Rate, 2, 16, false, data)), TestContext.Current.CancellationToken);
        var output = folder.Full("out.wav");
        List<(string, string)> options =
        [
            ("of", "wav"),
            ("oac", "pcm_s16le"),
            ("af", MpvPlayer.FadeInFrom(start)),
        ];
        if (start > 0)
        {
            options.Add(("start", start.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        Assert.True(await MpvEncoder.EncodeAsync(source, output, [.. options], TestContext.Current.CancellationToken));
        return PcmFiles.ReadWave(await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken))!;
    }

    private static void AssertRises(PcmAudio pcm)
    {
        Assert.Equal(2, pcm.Channels);
        short Sample(int frame, int channel) => BinaryPrimitives.ReadInt16LittleEndian(pcm.Data.AsSpan((frame * 2 + channel) * 2));
        // Silent at the first sample, halfway at 7.5 ms, full from 15 ms on, in both channels.
        var half = pcm.SampleRate * 75 / 10000;
        var full = pcm.SampleRate * 15 / 1000;
        for (var channel = 0; channel < 2; channel++)
        {
            Assert.InRange(Sample(0, channel), -200, 200);
            Assert.InRange(Sample(half, channel), Level / 2 - 800, Level / 2 + 800);
            Assert.InRange(Sample(full + 10, channel), Level - 50, Level + 50);
            Assert.InRange(Sample(pcm.SampleRate / 4, channel), Level - 50, Level + 50);
        }
    }
}
