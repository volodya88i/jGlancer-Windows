using Avalonia.Animation.Easings;

namespace JGlancer.Design;

/// <summary>
/// The design's motion curves and the app's motion switch (W-138): every entrance, glide and wave eases with the same
/// quick-start, long-settle curve (CSS <c>cubic-bezier(0.2, 0.7, 0.2, 1)</c>, the fakom.art easing); a pure fade of
/// something that pops up uses <see cref="FadeEase"/>.
/// </summary>
public static class JGMotion
{
    /// <summary>The design's easing, for Avalonia animations and transitions.</summary>
    public static Easing Ease { get; } = new SplineEasing(0.2, 0.7, 0.2, 1);

    /// <summary>
    /// The curve of a fade alone (menus, tooltips; W-142): even, slow at both ends (CSS <c>cubic-bezier(0.4, 0, 0.4, 1)</c>).
    /// <see cref="Ease"/> puts 70 % of the change into the first quarter, which suits a move but made a menu's fade read
    /// as a jump in two or three frames.
    /// </summary>
    public static Easing FadeEase { get; } = new SplineEasing(0.4, 0, 0.4, 1);

    /// <summary>Whether the app allows motion (Settings → Reduce motion, Windows' animation setting); set by the app.</summary>
    public static Func<bool> Allowed { get; set; } = () => true;

    /// <summary><see cref="Ease"/> at <paramref name="progress"/> (0 → 1, clamped), for self-drawn animations.</summary>
    public static double Eased(double progress) => Ease.Ease(Math.Clamp(progress, 0, 1));
}
