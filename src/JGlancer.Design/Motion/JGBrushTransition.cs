using System.Diagnostics;
using Avalonia.Animation;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace JGlancer.Design;

/// <summary>
/// A cross-fade between two brushes (hover and on/off colors, DESIGN.md §9) that mixes premultiplied colors: a fade
/// from transparent toward a color only gains that color's opacity. Avalonia's <c>BrushTransition</c> mixes the channels
/// as they are, and "Transparent" is white at zero opacity, so a dark hover color faded in through light gray: hovered
/// controls flashed white and then dimmed. Brushes other than solid colors switch at once.
/// </summary>
public sealed class JGBrushTransition : InterpolatingTransitionBase<IBrush?>
{
    private static long _snapUntil;

    /// <summary>
    /// Colors switch at once for a moment (twice <see cref="JGMetrics.HoverFade"/>): call it right before a theme or accent
    /// change, so every control takes its new colors in the same frame instead of the ones with a fade trailing the rest.
    /// </summary>
    public static void SnapNow() =>
        Volatile.Write(ref _snapUntil, Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * JGMetrics.HoverFade.TotalSeconds * 2));

    /// <inheritdoc />
    protected override IBrush? Interpolate(double progress, IBrush? from, IBrush? to)
    {
        if (progress >= 1 || Stopwatch.GetTimestamp() < Volatile.Read(ref _snapUntil))
        {
            return to;
        }
        if (progress <= 0)
        {
            return from;
        }
        if (!TryColor(from, out var start) || !TryColor(to, out var end) || (start is null && end is null))
        {
            return to;
        }
        // No brush counts as the other color, transparent.
        return new ImmutableSolidColorBrush(Mix(start ?? Transparent(end!.Value), end ?? Transparent(start!.Value), progress));
    }

    /// <summary>
    /// <paramref name="from"/> mixed with <paramref name="to"/> at <paramref name="progress"/> (0 → 1) with premultiplied
    /// alpha: a fully transparent end lends no color, only its transparency.
    /// </summary>
    internal static Color Mix(Color from, Color to, double progress)
    {
        double fromAlpha = from.A / 255.0, toAlpha = to.A / 255.0;
        var alpha = fromAlpha + (toAlpha - fromAlpha) * progress;
        if (alpha <= 0)
        {
            return Transparent(to);
        }
        byte Channel(byte start, byte end)
        {
            var premultiplied = start * fromAlpha + (end * toAlpha - start * fromAlpha) * progress;
            return (byte)Math.Clamp(Math.Round(premultiplied / alpha), 0, 255);
        }
        return Color.FromArgb((byte)Math.Round(alpha * 255), Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
    }

    private static Color Transparent(Color color) => Color.FromArgb(0, color.R, color.G, color.B);

    /// <summary>A solid brush's color with its opacity, or null for no brush; false for any other brush.</summary>
    private static bool TryColor(IBrush? brush, out Color? color)
    {
        switch (brush)
        {
            case null:
                color = null;
                return true;
            case ISolidColorBrush solid:
                var c = solid.Color;
                color = Color.FromArgb((byte)Math.Round(c.A * Math.Clamp(solid.Opacity, 0, 1)), c.R, c.G, c.B);
                return true;
            default:
                color = null;
                return false;
        }
    }
}
