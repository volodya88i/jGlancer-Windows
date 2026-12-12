using Avalonia;

namespace JGlancer.Design;

/// <summary>Named paddings and margins built from <see cref="JGSpacing"/>, for XAML (<c>{x:Static d:JGInsets.…}</c>).</summary>
public static class JGInsets
{
    /// <summary>A 1-unit outline on every side (secondary buttons, fields, menus).</summary>
    public static Thickness Outline { get; } = new(JGMetrics.OutlineWidth);

    /// <summary>The viewer's file name between the back button and the position.</summary>
    public static Thickness ViewerName { get; } = new(JGSpacing.M, 0, JGSpacing.S, 0);

    /// <summary>The photo viewer's ‹ › from the window edges.</summary>
    public static Thickness PageButton { get; } = new(JGSpacing.M, 0);

    /// <summary>The players' scrubber and controls panel.</summary>
    public static Thickness PlayerControls { get; } = new(JGSpacing.M, JGSpacing.Xs);

    /// <summary>The audio player's waveform and controls (no panel behind them).</summary>
    public static Thickness AudioControls { get; } = new(JGSpacing.L, JGSpacing.S, JGSpacing.L, JGSpacing.M);

    /// <summary>The time label after the transport buttons.</summary>
    public static Thickness PlayerTime { get; } = new(JGSpacing.Xs, 0, 0, 0);

    /// <summary>A selection or drop-target edge.</summary>
    public static Thickness SelectionEdge { get; } = new(JGMetrics.SelectionEdgeWidth);

    /// <summary>Inside a drop-down menu, around its items.</summary>
    public static Thickness MenuPopup { get; } = new(JGSpacing.Xxs);

    /// <summary>The preview pane's extended details under its facts.</summary>
    public static Thickness PreviewDetails { get; } = new(0, JGSpacing.Xs, 0, 0);

    /// <summary>A flag star after a file name that may wrap (the preview pane).</summary>
    public static Thickness FlagBesideName { get; } = new(JGSpacing.Xs, JGSpacing.Xxs, 0, 0);

    /// <summary>Inside the top bar's search capsule.</summary>
    public static Thickness SearchField { get; } = new(JGSpacing.S, 0);

    /// <summary>The app icon in the title bar.</summary>
    public static Thickness TitleBarIcon { get; } = new(JGSpacing.S, 0, JGSpacing.Xs, 0);

    /// <summary>
    /// A sidebar section header row: label on the left, a compact button on the right. Rows are <see cref="JGMetrics.BarHeight"/>
    /// high, so the first header shares its centre line with the top bar and the preview pane's header (W-110).
    /// </summary>
    public static Thickness SidebarHeader { get; } = new(JGSpacing.M, 0, JGSpacing.Xs, 0);

    /// <summary>Rows inside the sidebar (folders, Trash).</summary>
    public static Thickness SidebarRow { get; } = new(JGSpacing.Xs, 0);

    /// <summary>Bars (top bar, status bar): horizontal padding.</summary>
    public static Thickness Bar { get; } = new(JGSpacing.M, 0);

    /// <summary>Large empty states.</summary>
    public static Thickness EmptyState { get; } = new(JGSpacing.Xxl);

    /// <summary>The actions row of an empty state sits a little lower than the text.</summary>
    public static Thickness EmptyStateActions { get; } = new(0, JGSpacing.Xs, 0, 0);

    /// <summary>Inside Quick Preview.</summary>
    public static Thickness Preview { get; } = new(JGSpacing.M);

    /// <summary>Inside the preview pane: no top, its header row is <see cref="JGMetrics.BarHeight"/> high like the top bar's.</summary>
    public static Thickness PreviewPane { get; } = new(JGSpacing.M, 0, JGSpacing.M, JGSpacing.M);

    /// <summary>Inside a Settings group's card (W-138).</summary>
    public static Thickness SettingsCard { get; } = new(JGSpacing.M);

    /// <summary>Inside the Get Info window (macOS: l around, m more on top).</summary>
    public static Thickness Info { get; } = new(JGSpacing.L, JGSpacing.L + JGSpacing.M, JGSpacing.L, JGSpacing.L);

    /// <summary>The pane's "PREVIEW" row above the player.</summary>
    public static Thickness PreviewHeader { get; } = new(0, 0, 0, JGSpacing.Xs);

    /// <summary>The file's name and facts under the pane's player.</summary>
    public static Thickness PreviewFacts { get; } = new(0, JGSpacing.M, 0, 0);

    /// <summary>Quick Preview's name row: the same room above and below, and at both sides (0.6.1).</summary>
    public static Thickness QuickPreviewName { get; } = new(JGSpacing.Xs, JGSpacing.Xxs);

    /// <summary>The name in that row, centred on the window: as far from both sides as the buttons take at the right.</summary>
    public static Thickness QuickPreviewTitle { get; } = new(JGMetrics.QuickPreviewButtonsWidth, 0);

    /// <summary>Compare: each photo's caption, inset from the corner of its half.</summary>
    public static Thickness CompareCaption { get; } = new(JGSpacing.M);

    /// <summary>A small label on a scrim over a picture.</summary>
    public static Thickness Badge { get; } = new(JGSpacing.Xs, JGSpacing.Xxs);

    /// <summary>Around the glyph of a round icon button: a compact-height circle.</summary>
    public static Thickness IconButton { get; } = new((JGMetrics.ControlHeightCompact - JGMetrics.IconSize) / 2);

    /// <summary>A pill button or chip: its label (and icon) clear of the round ends (W-138).</summary>
    public static Thickness Button { get; } = new(JGSpacing.M, 0);

    /// <summary>
    /// Mono text beside icons in the players' control rows: JetBrains Mono sits a pixel high in its line box, so its letters'
    /// centre falls a pixel above the icons' (measured); one pixel down lines them up.
    /// </summary>
    public static Thickness MonoBesideIcons { get; } = new(0, 1, 0, 0);

    /// <summary>Inside a tooltip.</summary>
    public static Thickness ToolTip { get; } = new(JGSpacing.Xs, JGSpacing.Xxs + 1);

    /// <summary>Quick Preview's bar over a video: around its buttons at the start and end, and around the timeline.</summary>
    public static Thickness QuickPreviewBarStart { get; } = new(JGSpacing.Xs, JGSpacing.Xxs, 0, JGSpacing.Xxs);

    public static Thickness QuickPreviewBarEnd { get; } = new(0, JGSpacing.Xxs, JGSpacing.Xs, JGSpacing.Xxs);

    public static Thickness QuickPreviewTimeline { get; } = new(JGSpacing.S, 0);

    /// <summary>Inside the volume bubble.</summary>
    public static Thickness VolumeBubble { get; } = new(JGSpacing.Xxs, JGSpacing.S);

    /// <summary>The status bubble from the pane's bottom edge (macOS MAC-025).</summary>
    public static Thickness StatusBubble { get; } = new(0, 0, 0, JGSpacing.Xs);

    /// <summary>Inside the status bubble, left and right of its text.</summary>
    public static Thickness StatusBubbleContent { get; } = new(JGSpacing.M, 0);

    /// <summary>The size map's header text between its label and its buttons (macOS D-127).</summary>
    public static Thickness SizeMapInfo { get; } = new(JGSpacing.Xs, 0);

    /// <summary>Round the size map under its header: a little at the sides and the bottom.</summary>
    public static Thickness SizeMapContent { get; } = new(JGSpacing.Xs, 0, JGSpacing.Xs, JGSpacing.Xs);

    /// <summary>The app's body under the title bar (W-141: the title bar lies over it).</summary>
    public static Thickness UnderTitleBar { get; } = new(0, JGMetrics.TitleBarHeight, 0, 0);

    /// <summary>The folded sidebar's Show Sidebar button: a round icon button centred in the strip's first row.</summary>
    public static Thickness SidebarShowButton { get; } = new(
        (JGMetrics.SidebarStripWidth - JGMetrics.ControlHeightCompact) / 2, (JGMetrics.BarHeight - JGMetrics.ControlHeightCompact) / 2, 0, 0);

    /// <summary>The sidebar's fold button at the right of its first header row (macOS D-128), centred in the row.</summary>
    public static Thickness SidebarFoldButton { get; } = new(0, (JGMetrics.BarHeight - JGMetrics.ControlHeightCompact) / 2, JGSpacing.Xs, 0);

    /// <summary>FOLDERS' + when the fold button stands beside it (no pinned folders above).</summary>
    public static Thickness SidebarAddBesideFold { get; } = new(0, 0, JGMetrics.ControlHeightCompact + JGSpacing.Xxs, 0);

    /// <summary>An album row of the sidebar: as wide as the folder rows, its cover and name one step further in.</summary>
    public static Thickness SidebarAlbumRow { get; } = new(JGSpacing.Xs + JGSpacing.M, 0, JGSpacing.Xs, 0);
}
