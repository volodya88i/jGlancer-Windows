using JGlancer.Core.Playback;

namespace JGlancer.Core.Tests.Playback;

/// <summary>The live backdrop's inputs (W-139): the song's low end and the cover's colors.</summary>
public sealed class LiveBackdropMathTests
{
    private const int Rate = 8000;

    private static short[] Tone(double hz, double seconds, double amplitude = 0.5) =>
        [.. Enumerable.Range(0, (int)(seconds * Rate)).Select(i => (short)(Math.Sin(2 * Math.PI * hz * i / Rate) * amplitude * short.MaxValue))];

    [Fact]
    public void LowsAreFollowedAndHighsAreNot()
    {
        // One second of a 60 Hz bass, then one of a 2 kHz tone just as loud.
        var song = Tone(60, 1).Concat(Tone(2000, 1)).ToArray();
        var envelope = BassEnvelope.From(song, Rate)!;
        Assert.Equal(2, envelope.Duration, 2);
        Assert.True(envelope.At(0.5).Level > 0.85);
        Assert.True(envelope.At(1.5).Level < 0.05);
    }

    [Fact]
    public void AKickIsAPunchAndASteadyBassIsNot()
    {
        // Silence, then a bass that starts at once and holds.
        var song = new short[Rate].Concat(Tone(50, 2)).ToArray();
        var envelope = BassEnvelope.From(song, Rate)!;
        Assert.True(envelope.At(1.05).Punch > 0.5);
        Assert.True(envelope.At(2.8).Punch < 0.1);
        Assert.Equal(0, envelope.At(0.5).Level, 2);
    }

    [Fact]
    public void ASongWithoutLowsStaysStillAndOutsideIsZero()
    {
        var envelope = BassEnvelope.From(Tone(3000, 1), Rate)!;
        Assert.All(envelope.Level, value => Assert.Equal(0, value));
        Assert.Equal((0.0, 0.0), envelope.At(-1));
        Assert.Equal((0.0, 0.0), envelope.At(99));
        Assert.Null(BassEnvelope.From([], Rate));
    }

    [Fact]
    public void WhatLeaksFromASongWithoutBassStaysLow()
    {
        // A 440 Hz tone: a little of it passes below 200 Hz, but it is no bass.
        var envelope = BassEnvelope.From(Tone(440, 2), Rate)!;
        Assert.InRange(envelope.At(1).Level, 0.01, 0.3);
        // A bass alone still reaches the top.
        Assert.True(BassEnvelope.From(Tone(60, 2), Rate)!.At(1).Level > 0.85);
    }

        private static byte[] Picture(params uint[] colors) =>
        [.. colors.SelectMany(c => new[] { (byte)c, (byte)(c >> 8), (byte)(c >> 16), (byte)255 })];

    [Fact]
    public void TheCoversMainHuesComeFirst()
    {
        // Mostly red, some blue, a little grey.
        var pixels = Enumerable.Repeat(0xD02020u, 60).Concat(Enumerable.Repeat(0x2040E0u, 30)).Concat(Enumerable.Repeat(0x808080u, 10)).ToArray();
        var palette = CoverPalette.From(Picture(pixels))!;
        Assert.Equal(CoverPalette.Count, palette.Length);
        Assert.Equal(0xFFD02020u, palette[0]);
        Assert.Equal(0xFF2040E0u, palette[1]);
    }

    [Fact]
    public void AGreyCoverGivesGreysAndNoPixelsGiveNone()
    {
        var palette = CoverPalette.From(Picture([.. Enumerable.Repeat(0x606060u, 16)]))!;
        Assert.All(palette, c => Assert.True(((c >> 16) & 0xFF) == (c & 0xFF)));
        Assert.Null(CoverPalette.From([]));
    }
}
