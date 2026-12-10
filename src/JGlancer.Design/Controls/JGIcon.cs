using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace JGlancer.Design;

/// <summary>
/// One of the app's icons (W-122): a <see cref="JGGlyphs"/> outline on the 24-unit canvas, filled in the inherited
/// foreground and scaled to the control's size (default 16, the size of the adjacent 13 px text, DESIGN.md §10).
/// </summary>
public sealed class JGIcon : Control
{
    public static readonly StyledProperty<string?> DataProperty =
        AvaloniaProperty.Register<JGIcon, string?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextBlock.ForegroundProperty.AddOwner<JGIcon>();

    private static readonly Dictionary<string, Geometry> Cache = new(StringComparer.Ordinal);

    static JGIcon()
    {
        AffectsRender<JGIcon>(DataProperty, ForegroundProperty);
        WidthProperty.OverrideDefaultValue<JGIcon>(JGMetrics.IconSize);
        HeightProperty.OverrideDefaultValue<JGIcon>(JGMetrics.IconSize);
        IsHitTestVisibleProperty.OverrideDefaultValue<JGIcon>(false);
    }

    /// <summary>Path data: a <see cref="JGGlyphs"/> constant.</summary>
    public string? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (string.IsNullOrEmpty(Data) || Foreground is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }
        var scale = Math.Min(Bounds.Width, Bounds.Height) / 24;
        var offset = new Vector((Bounds.Width - 24 * scale) / 2, (Bounds.Height - 24 * scale) / 2);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset)))
        {
            Fill(context, Geometry(Data), Foreground);
        }
    }

    /// <summary>
    /// Draws an icon's geometry on the 24-unit canvas (the caller sets the transform): filled, with no edge of its own,
    /// so its straight sides stay as sharp as the pixels allow.
    /// </summary>
    public static void Fill(DrawingContext context, Geometry geometry, IBrush brush)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.DrawGeometry(brush, null, geometry);
    }

    /// <summary>The parsed geometry of path data, kept for every later use.</summary>
    public static Geometry Geometry(string data)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(data, out var geometry))
            {
                geometry = StreamGeometry.Parse(data);
                Cache[data] = geometry;
            }
            return geometry;
        }
    }
}
