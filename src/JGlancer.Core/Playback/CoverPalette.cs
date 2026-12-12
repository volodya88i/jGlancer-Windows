namespace JGlancer.Core.Playback;

/// <summary>
/// Three colors of a song's cover for the live backdrop (W-139): its most present vivid hues, at least
/// <see cref="HueGap"/> apart, each the average of the pixels of its hue; a cover with fewer vivid hues fills up with
/// lighter and darker kin of what it has, and a grey cover gives greys.
/// </summary>
public static class CoverPalette
{
    /// <summary>How many colors <see cref="From"/> returns.</summary>
    public const int Count = 3;

    /// <summary>Two chosen hues are at least this far apart (degrees).</summary>
    private const double HueGap = 40;

    private const int Bins = 24;

    /// <summary>A pixel duller than this (saturation × value) counts for the average only.</summary>
    private const double Vivid = 0.12;

    /// <summary>
    /// The palette of a picture given as 8-bit BGRA pixels (premultiplied or not), as opaque 0xAARRGGBB colors, the
    /// most present first; null for a picture with no visible pixel.
    /// </summary>
    public static uint[]? From(ReadOnlySpan<byte> bgra)
    {
        var weights = new double[Bins];
        var sums = new (double R, double G, double B)[Bins];
        double allR = 0, allG = 0, allB = 0, all = 0;
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            var a = bgra[i + 3] / 255.0;
            if (a < 0.5)
            {
                continue;
            }
            // Premultiplied pixels of a nearly opaque picture: undo it (a no-op for opaque ones).
            var (r, g, b) = (Math.Min(1, bgra[i + 2] / 255.0 / a), Math.Min(1, bgra[i + 1] / 255.0 / a), Math.Min(1, bgra[i] / 255.0 / a));
            allR += r;
            allG += g;
            allB += b;
            all++;
            var (hue, saturation, value) = Hsv(r, g, b);
            var vividness = saturation * value;
            if (vividness < Vivid)
            {
                continue;
            }
            var bin = (int)(hue / 360 * Bins) % Bins;
            weights[bin] += vividness;
            sums[bin] = (sums[bin].R + r * vividness, sums[bin].G + g * vividness, sums[bin].B + b * vividness);
        }
        if (all == 0)
        {
            return null;
        }
        var chosen = new List<(double R, double G, double B)>();
        var hues = new List<double>();
        foreach (var bin in Enumerable.Range(0, Bins).Where(b => weights[b] > 0).OrderByDescending(b => weights[b]))
        {
            var hue = (bin + 0.5) * 360 / Bins;
            if (hues.Any(h => HueDistance(h, hue) < HueGap))
            {
                continue;
            }
            hues.Add(hue);
            chosen.Add((sums[bin].R / weights[bin], sums[bin].G / weights[bin], sums[bin].B / weights[bin]));
            if (chosen.Count == Count)
            {
                break;
            }
        }
        if (chosen.Count == 0)
        {
            // No vivid hue: the cover's average.
            chosen.Add((allR / all, allG / all, allB / all));
        }
        var seed = chosen[0];
        // Fewer vivid hues than wanted: the first one lighter, then darker.
        if (chosen.Count < Count)
        {
            chosen.Add(Mix(seed, (1, 1, 1), 0.35));
        }
        if (chosen.Count < Count)
        {
            chosen.Add(Mix(seed, (0, 0, 0), 0.45));
        }
        return [.. chosen.Select(Argb)];
    }

    private static (double Hue, double Saturation, double Value) Hsv(double r, double g, double b)
    {
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        double hue = 0;
        if (delta > 0)
        {
            hue = max == r ? 60 * ((g - b) / delta % 6) : max == g ? 60 * ((b - r) / delta + 2) : 60 * ((r - g) / delta + 4);
        }
        return (hue < 0 ? hue + 360 : hue, max == 0 ? 0 : delta / max, max);
    }

    private static double HueDistance(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    private static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
        (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    private static uint Argb((double R, double G, double B) c) =>
        0xFF000000u | ((uint)Math.Round(Math.Clamp(c.R, 0, 1) * 255) << 16) | ((uint)Math.Round(Math.Clamp(c.G, 0, 1) * 255) << 8)
        | (uint)Math.Round(Math.Clamp(c.B, 0, 1) * 255);
}
