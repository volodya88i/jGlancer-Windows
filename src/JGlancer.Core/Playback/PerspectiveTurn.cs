namespace JGlancer.Core.Playback;

/// <summary>
/// A 3 × 3 projective transform for row vectors (x, y, 1), laid out as Avalonia's <c>Matrix</c> (M13, M23 the
/// perspective terms): a point maps to ((x·M11 + y·M21 + M31) / w, (x·M12 + y·M22 + M32) / w) with
/// w = x·M13 + y·M23 + M33. <c>a * b</c> applies <c>a</c> first.
/// </summary>
public readonly record struct Projection(
    double M11, double M12, double M13,
    double M21, double M22, double M23,
    double M31, double M32, double M33)
{
    /// <summary>Changes nothing.</summary>
    public static Projection Identity => new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    /// <summary>Moves points by (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static Projection Translation(double x, double y) => new(1, 0, 0, 0, 1, 0, x, y, 1);

    /// <summary>Scales points by <paramref name="scale"/> about the origin.</summary>
    public static Projection Scale(double scale) => new(scale, 0, 0, 0, scale, 0, 0, 0, 1);

    /// <summary>Where (<paramref name="x"/>, <paramref name="y"/>) lands.</summary>
    public (double X, double Y) Apply(double x, double y)
    {
        var w = x * M13 + y * M23 + M33;
        return ((x * M11 + y * M21 + M31) / w, (x * M12 + y * M22 + M32) / w);
    }

    /// <summary><paramref name="a"/>, then <paramref name="b"/>.</summary>
    public static Projection operator *(Projection a, Projection b) => new(
        a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31,
        a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32,
        a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33,
        a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31,
        a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32,
        a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33,
        a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31,
        a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32,
        a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33);
}

/// <summary>
/// A flat block turned about one of its vertical edges, the opposite (outer) edge toward the viewer, seen in a strong
/// perspective (W-145): the outer edge looks <c>ratio</c> times as tall as the turning edge, and along a line the
/// letters grow from the turning edge outward, in height and in width.
/// </summary>
public static class PerspectiveTurn
{
    /// <summary>The block's transform, from its own coordinates to where it is drawn.</summary>
    /// <param name="angle">How far the block turns (radians); 0 is flat.</param>
    /// <param name="ratio">How much taller the outer edge looks than the turning edge (1: as tall).</param>
    /// <param name="reach">From the turning edge to the outer edge, in the block's own units.</param>
    /// <param name="side">-1: the outer edge is left of the turning edge; 1: right of it.</param>
    /// <param name="scale">The block's scale at its turning edge.</param>
    /// <param name="axisX">The turning edge, in the block's own coordinates.</param>
    /// <param name="axisY">The eye's height in the block's own coordinates: the block's lines converge toward it.</param>
    /// <param name="toX">Where the turning edge lands.</param>
    /// <param name="toY">Where the eye's height lands.</param>
    public static Projection Turn(double angle, double ratio, double reach, int side, double scale,
        double axisX, double axisY, double toX, double toY)
    {
        // A point u from the turning edge comes toward the viewer with u; seen in perspective it divides by
        // w = 1 - side·k·u, which is 1 / ratio at the outer edge.
        var k = ratio > 1 && reach > 0 ? (1 - 1 / ratio) / reach : 0;
        var turn = new Projection(scale * Math.Cos(angle), 0, -side * k, 0, scale, 0, 0, 0, 1);
        return Projection.Translation(-axisX, -axisY) * turn * Projection.Translation(toX, toY);
    }

    /// <summary>How wide a turned block looks, from its turning edge to its outer edge.</summary>
    public static double Width(double angle, double ratio, double reach, double scale) =>
        reach * scale * Math.Cos(angle) * ratio;

    /// <summary>A turned block's scale halfway to its outer edge over its scale at the turning edge.</summary>
    public static double MiddleGain(double ratio) => 2 * ratio / (ratio + 1);

    /// <summary>
    /// How fast a turned block's lines converge, per unit drawn at its turning edge: two blocks turned by the same
    /// angle with the same convergence look turned alike (their lines slope alike at the same height from the eye).
    /// </summary>
    public static double Convergence(double ratio, double reach, double scale) =>
        ratio > 1 && reach > 0 && scale > 0 ? (1 - 1 / ratio) / (reach * scale) : 0;

    /// <summary>The ratio a block <paramref name="reach"/> wide at <paramref name="scale"/> gets from a convergence (at most 4).</summary>
    public static double RatioFor(double convergence, double reach, double scale) =>
        Math.Min(MaxRatio, 1 / Math.Max(1 / MaxRatio, 1 - convergence * reach * scale));

    private const double MaxRatio = 4;
}
