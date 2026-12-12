namespace JGlancer.Core.Playback;

/// <summary>
/// How much low end a song has moment by moment (W-139): the energy below <see cref="CutoffHz"/> (kick, bass) read
/// <see cref="FramesPerSecond"/> times a second, worked out once from the decoded samples, so the audio player's live
/// backdrop can follow it at any point of the song without listening to the output. Two curves, both 0…1 for the song
/// itself (quiet and loud songs move alike): <see cref="Level"/>, how strong the lows are, and <see cref="Punch"/>, how
/// sharply they just rose (a kick drum). A song with little low end for its loudness (a flute, a voice) stays low: the
/// lows are scaled to at least <see cref="LowShare"/> of the whole sound.
/// </summary>
public sealed class BassEnvelope
{
    /// <summary>Values per second of song.</summary>
    public const int FramesPerSecond = 50;

    /// <summary>The top of the band followed (Hz).</summary>
    public const double CutoffHz = 200;

    /// <summary>The share of frames under the value a curve is scaled to (the loudest few percent reach 1).</summary>
    private const double Reference = 0.95;

    /// <summary>The trailing average a rise is measured against (seconds).</summary>
    private const double RiseWindow = 0.35;

    /// <summary>
    /// The lows reach 1 only when they are this share of the whole sound's strength (RMS) at its loud moments: what
    /// leaks below the cutoff from a song without bass never reads as a full bass.
    /// </summary>
    public const double LowShare = 0.3;

    /// <summary>A song whose lows never get louder than this (of full scale) has none: every value is 0.</summary>
    private const double Silence = 1e-3;

    private BassEnvelope(float[] level, float[] punch)
    {
        Level = level;
        Punch = punch;
    }

    /// <summary>How strong the lows are, frame by frame (0…1).</summary>
    public IReadOnlyList<float> Level { get; }

    /// <summary>How sharply the lows just rose, frame by frame (0…1).</summary>
    public IReadOnlyList<float> Punch { get; }

    /// <summary>The song's length the curves cover (seconds).</summary>
    public double Duration => Level.Count / (double)FramesPerSecond;

    /// <summary>The curves of mono 16-bit <paramref name="samples"/> at <paramref name="sampleRate"/>; null for none.</summary>
    public static BassEnvelope? From(ReadOnlySpan<short> samples, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, (int)(CutoffHz * 4));
        var hop = sampleRate / FramesPerSecond;
        var frames = samples.Length / hop;
        if (frames == 0)
        {
            return null;
        }
        // Two passes of a Butterworth low-pass: 24 dB an octave above the cutoff.
        var first = new Biquad(sampleRate, CutoffHz);
        var second = new Biquad(sampleRate, CutoffHz);
        // Each value is the RMS of the last two frames (40 ms): whole cycles of the lowest notes, so a steady bass reads
        // steady.
        var energy = new double[frames];
        var whole = new double[frames];
        double previous = 0;
        for (var f = 0; f < frames; f++)
        {
            double sum = 0, all = 0;
            for (var i = f * hop; i < (f + 1) * hop; i++)
            {
                var sample = samples[i] / 32768.0;
                var low = second.Next(first.Next(sample));
                sum += low * low;
                all += sample * sample;
            }
            energy[f] = f == 0 ? Math.Sqrt(sum / hop) : Math.Sqrt((sum + previous) / (2 * hop));
            whole[f] = Math.Sqrt(all / hop);
            previous = sum;
        }
        var level = new float[frames];
        var punch = new float[frames];
        var lows = Percentile(energy, Reference);
        if (lows < Silence)
        {
            return new BassEnvelope(level, punch);
        }
        var top = Math.Max(lows, LowShare * Percentile(whole, Reference));
        // A rise over the trailing average (an exponential one: no window to keep).
        var rises = new double[frames];
        var keep = Math.Exp(-1.0 / (RiseWindow * FramesPerSecond));
        var average = energy[0];
        for (var f = 0; f < frames; f++)
        {
            rises[f] = Math.Max(0, energy[f] - average);
            average = average * keep + energy[f] * (1 - keep);
        }
        var riseTop = Math.Max(Percentile(rises, Reference), top * 0.05);
        for (var f = 0; f < frames; f++)
        {
            level[f] = (float)Math.Clamp(energy[f] / top, 0, 1);
            punch[f] = (float)Math.Clamp(rises[f] / riseTop, 0, 1);
        }
        return new BassEnvelope(level, punch);
    }

    /// <summary>Both curves at <paramref name="seconds"/> (between two frames, the mix of both; 0 outside the song).</summary>
    public (double Level, double Punch) At(double seconds)
    {
        var position = seconds * FramesPerSecond;
        if (!double.IsFinite(position) || position < 0 || Level.Count == 0)
        {
            return (0, 0);
        }
        var index = (int)position;
        if (index >= Level.Count - 1)
        {
            return index >= Level.Count ? (0, 0) : (Level[index], Punch[index]);
        }
        var t = position - index;
        return (Level[index] + (Level[index + 1] - Level[index]) * t, Punch[index] + (Punch[index + 1] - Punch[index]) * t);
    }

    private static double Percentile(double[] values, double share)
    {
        var sorted = (double[])values.Clone();
        Array.Sort(sorted);
        return sorted[Math.Clamp((int)(share * (sorted.Length - 1)), 0, sorted.Length - 1)];
    }

    /// <summary>A second-order Butterworth low-pass (RBJ cookbook), direct form I.</summary>
    private sealed class Biquad
    {
        private readonly double _b0, _b1, _b2, _a1, _a2;
        private double _x1, _x2, _y1, _y2;

        public Biquad(int sampleRate, double cutoff)
        {
            var w = 2 * Math.PI * cutoff / sampleRate;
            var alpha = Math.Sin(w) / (2 * Math.Sqrt(0.5));
            var cos = Math.Cos(w);
            var a0 = 1 + alpha;
            _b0 = (1 - cos) / 2 / a0;
            _b1 = (1 - cos) / a0;
            _b2 = _b0;
            _a1 = -2 * cos / a0;
            _a2 = (1 - alpha) / a0;
        }

        public double Next(double x)
        {
            var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            (_x2, _x1, _y2, _y1) = (_x1, x, _y1, y);
            return y;
        }
    }
}
