using System.Diagnostics;
using JGlancer.Core.Tests.Support;
using JGlancer.Mpv;

namespace JGlancer.Platform.Tests;

/// <summary>The headless frame sampler behind the seek bar's preview and the tile's scrub (W-126, W-127).</summary>
public sealed class MpvFrameSamplerTests
{
    /// <summary>The last frame drawn after <paramref name="request"/>, once none came for a while.</summary>
    private static async Task<MpvFrame> FrameAsync(MpvFrameSampler sampler, Action request)
    {
        MpvFrame? last = null;
        void Take(MpvFrame frame) => Volatile.Write(ref last, frame);
        sampler.FrameReady += Take;
        try
        {
            request();
            var clock = Stopwatch.StartNew();
            MpvFrame? seen = null;
            var quietSince = clock.Elapsed;
            while (clock.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                var now = Volatile.Read(ref last);
                if (!ReferenceEquals(now, seen))
                {
                    seen = now;
                    quietSince = clock.Elapsed;
                }
                else if (seen is not null && clock.Elapsed - quietSince > TimeSpan.FromMilliseconds(400))
                {
                    return seen;
                }
            }
            throw new TimeoutException("no frame");
        }
        finally
        {
            sampler.FrameReady -= Take;
        }
    }

    [Fact]
    public async Task FramesComeSmallAtTheTimeAsked()
    {
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "clip_with_audio.mp4");
        var clock = Stopwatch.StartNew();
        using var sampler = await MpvFrameSampler.OpenAsync(folder.Full("clip_with_audio.mp4"), 160, 120, TestContext.Current.CancellationToken);
        var opened = clock.ElapsedMilliseconds;
        Assert.NotNull(sampler);
        Assert.True(sampler.Duration > 1);
        var (width, height) = sampler.FrameSize;
        Assert.True(width <= 160 && height <= 120 && (width == 160 || height == 120), $"{width} × {height}");

        clock.Restart();
        var target = sampler.Duration / 2;
        var frame = await FrameAsync(sampler, () => sampler.Request(target, exact: true));
        Assert.Equal(target, frame.Time, 0.05);
        TestContext.Current.SendDiagnosticMessage($"opened in {opened} ms, an exact frame in {clock.ElapsedMilliseconds} ms");
        Assert.Equal(width, frame.Width);
        Assert.Equal(height, frame.Height);
        Assert.Equal(width * 4 * height, frame.Pixels.Length);
        // Opaque, and a picture rather than one flat colour.
        Assert.All(Enumerable.Range(0, width * height), i => Assert.Equal(255, frame.Pixels[i * 4 + 3]));
        Assert.True(frame.Pixels.Where((_, i) => i % 4 == 1).Distinct().Count() > 8);

        var start = await FrameAsync(sampler, () => sampler.Request(0, exact: false));
        Assert.Equal(0, start.Time, 0.05);
        Assert.NotEqual(frame.Pixels, start.Pixels);
    }

    [Fact]
    public async Task ATurnedVideoStandsUp()
    {
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "portrait_rotated.mov");
        using var sampler = await MpvFrameSampler.OpenAsync(folder.Full("portrait_rotated.mov"), 200, 200, TestContext.Current.CancellationToken);
        Assert.NotNull(sampler);
        var (width, height) = sampler.FrameSize;
        Assert.Equal((150, 200), (width, height));
        var frame = await FrameAsync(sampler, () => sampler.Request(1, exact: true));
        Assert.Equal((150, 200), (frame.Width, frame.Height));
    }

    [Theory]
    [InlineData(0, 3, 2, new byte[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(90, 2, 3, new byte[] { 4, 1, 5, 2, 6, 3 })]
    [InlineData(180, 3, 2, new byte[] { 6, 5, 4, 3, 2, 1 })]
    [InlineData(270, 2, 3, new byte[] { 3, 6, 2, 5, 1, 4 })]
    public void PicturesAreTurnedClockwise(int rotation, int width, int height, byte[] expected)
    {
        // 3 × 2 pixels numbered 1…6 row by row (blue byte), rows padded to 16 bytes.
        var source = new byte[16 * 2];
        for (var i = 0; i < 6; i++)
        {
            source[i / 3 * 16 + i % 3 * 4] = (byte)(i + 1);
        }
        var target = new byte[width * height * 4];
        MpvFrameSampler.Upright(source, 3, 2, 16, rotation, target);
        Assert.Equal(expected, Enumerable.Range(0, 6).Select(i => target[i * 4]).ToArray());
        Assert.All(Enumerable.Range(0, 6), i => Assert.Equal(255, target[i * 4 + 3]));
    }

    [Theory]
    [InlineData("tone_440_mono.wav")]
    [InlineData("empty.mp4")]
    [InlineData("unsupported.mkv")]
    public async Task NoVideoGivesNoSampler(string name)
    {
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, name);
        var sampler = await MpvFrameSampler.OpenAsync(folder.Full(name), 160, 120, TestContext.Current.CancellationToken);
        Assert.Null(sampler);
    }
}
