using Avalonia;
using Avalonia.Controls;

namespace JGlancer.Design;

/// <summary>
/// Grid lengths and corner radii built from <see cref="JGMetrics"/>, for XAML and code.
/// Corners follow one system (W-140, after the menus): surfaces 12 (<see cref="RadiusMedium"/>), the controls and the
/// items in them 8 (<see cref="RadiusSmall"/>), small marks and covers 4 (<see cref="Badge"/>); anything nested inside a
/// rounded shape takes the outer radius less the gap between them (<see cref="Inside"/>), so the curves run parallel.
/// Circles only for square icon buttons and swatches; capsules only for the selection count, switches and sliders.
/// </summary>
public static class JGLayout
{
    /// <summary>The sidebar column (220).</summary>
    public static GridLength SidebarColumn { get; } = new(JGMetrics.SidebarWidth);

    /// <summary>The photo viewer's round page buttons.</summary>
    public static CornerRadius PageButtonRadius { get; } = new(JGMetrics.PageButtonSide / 2);

    /// <summary>Controls and the items in surfaces: buttons, chips, fields, menu items, sidebar rows, tiles (8, W-140).</summary>
    public static CornerRadius RadiusSmall { get; } = new(JGMetrics.RadiusSmall);

    /// <summary>Surfaces: menus, popups, cards, Settings' groups, toasts, large covers (12, W-140).</summary>
    public static CornerRadius RadiusMedium { get; } = new(JGMetrics.RadiusMedium);

    /// <summary>Small square marks: check boxes, badges.</summary>
    public static CornerRadius Badge { get; } = new(JGMetrics.BadgeRadius);

    /// <summary>Capsules and circles: fully round ends whatever their height (the selection count, square icon buttons).</summary>
    public static CornerRadius Pill { get; } = new(JGMetrics.RadiusPill);

    /// <summary>A segmented picker's chosen choice, inside its 8-radius track (<see cref="SegmentTrackInset"/> in).</summary>
    public static CornerRadius SegmentInner { get; } = Inside(JGMetrics.RadiusSmall, SegmentTrackInset);

    /// <summary>The gap between a segmented picker's track and its choices: its padding and its hairline.</summary>
    public const double SegmentTrackInset = JGSpacing.Xxs / 2 + JGMetrics.OutlineWidth;

    /// <summary>
    /// The radius of a shape nested <paramref name="inset"/> inside one of radius <paramref name="outer"/>: the outer less
    /// the gap (never below 0), so both curves share a centre (W-140).
    /// </summary>
    public static CornerRadius Inside(double outer, double inset) => new(Math.Max(0, outer - inset));

    /// <summary>A selected row's corners (<see cref="JGMetrics.RowRadius"/>).</summary>
    public static CornerRadius Row { get; } = new(JGMetrics.RowRadius);

    /// <summary>A hairline column between panes.</summary>
    public static GridLength Hairline { get; } = new(JGMetrics.OutlineWidth);

    /// <summary>The top bar's thumbnail-size slider: half a sidebar wide (macOS).</summary>
    public const double SliderWidth = JGMetrics.SidebarWidth / 2;
}
