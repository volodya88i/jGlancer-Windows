namespace JGlancer.Design;

/// <summary>Windows-only sizes that have no macOS counterpart (W-04).</summary>
public static partial class JGMetrics
{
    /// <summary>Height of the window's own title bar with the menu bar (Windows 11 caption height).</summary>
    public const double TitleBarHeight = 32;

    /// <summary>Width of the minimize / maximize / close buttons, as in native Windows title bars.</summary>
    public const double CaptionButtonWidth = 46;

    /// <summary>Size of the caption glyphs (Segoe Fluent Icons).</summary>
    public const double CaptionGlyphSize = 10;

    /// <summary>Minimum width of a drop-down menu.</summary>
    public const double MenuMinWidth = 200;

    /// <summary>Background of the close button under the pointer: the Windows system red, not a design token.</summary>
    public const uint CaptionCloseHover = 0xFFC42B1C;

    /// <summary>Thumbnail size range (macOS JGMetrics.tileSideRange, not in the exported tokens).</summary>
    public const double TileSideMin = 80;

    public const double TileSideMax = 320;

    /// <summary>Corner radius of the duration badge on a tile (half of the small radius, as on macOS).</summary>
    public const double BadgeRadius = 3;

    /// <summary>Opacity of the light color on the part of an audio waveform not played yet (W-71).</summary>
    public const double WaveformUnplayedOpacity = 0.35;

    /// <summary>Seconds one column of an audio waveform takes to flow into its new shape (W-82)…</summary>
    public const double WaveformRevealDuration = 0.45;

    /// <summary>… and how much later the last column starts than the first, as a share of that.</summary>
    public const double WaveformRevealSpread = 0.6;

    /// <summary>Degrees the cards under a folded image sequence are turned (W-81).</summary>
    public const double SequenceCardAngle = 3;

    /// <summary>How far each card shows beyond the one in front, as a share of the tile's side.</summary>
    public const double SequenceCardOffset = 0.035;

    /// <summary>Seconds between one frame and the next leaving or entering a sequence's stack.</summary>
    public const double SequenceFrameStagger = 0.012;

    /// <summary>The latest a frame starts moving (long sequences).</summary>
    public const double SequenceStaggerLimit = 0.25;

    /// <summary>Frames a second a folded sequence plays at in the previews (W-86).</summary>
    public const double SequencePreviewRate = 24;

    /// <summary>Seconds the grid's tiles take to glide to their new places and sizes (resize, names, sort; W-69).</summary>
    public const double TileReflowDuration = 0.3;

    /// <summary>
    /// Line heights of the audio stage's title (heading) and "artist · album" (body): fixed, so the text box under the
    /// cover always has the same height (two title lines and one subtitle line) and the cover never moves.
    /// </summary>
    public const double StageTitleLineHeight = 24;

    public const double StageSubtitleLineHeight = 18;

    /// <summary>The audio stage's text box: two title lines, the gap, the subtitle line.</summary>
    public const double StageTextHeight = 2 * StageTitleLineHeight + JGSpacing.Xxs + StageSubtitleLineHeight;

    /// <summary>Seconds the audio player's blurred backdrop takes to flow from one song's cover to the next.</summary>
    public const double BackdropCrossfadeDuration = 0.8;

    /// <summary>How much of the overlay scrim the viewers' filmstrip keeps (lighter than the top bar and controls).</summary>
    public const double FilmstripScrimOpacity = 0.5;

    /// <summary>The folder sidebar's width range when dragged by its edge (default <see cref="SidebarWidth"/>).</summary>
    public const double SidebarMinWidth = 180;

    public const double SidebarMaxWidth = 440;

    /// <summary>Quick Preview's four buttons at the right of its name row (Keep on Top, Open in Viewer, Get Info, ×) with their gaps.</summary>
    public const double QuickPreviewButtonsWidth = 4 * ControlHeightCompact + 3 * JGSpacing.Xxs + JGSpacing.Xs;

    /// <summary>Quick Preview's bar over a video: how much of the scrim shows, and seconds before it fades once the pointer left.</summary>
    public const double QuickPreviewBarOpacity = 0.6;

    public const double QuickPreviewBarHideDelay = 2;

    /// <summary>The volume bubble's upright slider: its width (the capsule's, less padding) and its track's length.</summary>
    public const double VolumeBubbleWidth = 20;

    public const double VolumeBubbleTrackHeight = 88;

    /// <summary>Seconds the volume bubble waits for the pointer to come back before it closes.</summary>
    public const double VolumeBubbleCloseDelay = 0.35;

    /// <summary>Seconds a photo may take to decode before the grid's thumbnail stands in for it in the viewer.</summary>
    public const double PhotoStandInDelay = 0.15;

    /// <summary>How much of <c>bg.media</c> lies over the desktop in the see-through photo viewer (macOS MAC-024).</summary>
    public const double SeeThroughTintOpacity = 0.25;

    /// <summary>The list view's Name column never gets narrower than this (MAC-041).</summary>
    public const double ListNameMinWidth = 160;

    /// <summary>The narrowest the library's panes get before the sidebar and the preview give way (macOS MAC-020).</summary>
    public const double LibraryPaneMinWidth = 400;

    /// <summary>A light frost behind the viewers' filmstrip and bottom controls (standard deviation, effective pixels).</summary>
    public const double BackdropBlurRadius = 6;

    /// <summary>How far (effective pixels) a press moves before it becomes a drag.</summary>
    public const double DragThreshold = 4;

    /// <summary>Seconds of pause in typing before a search runs (macOS JGMetrics.searchDelayMilliseconds).</summary>
    public const double SearchDelay = 0.15;

    /// <summary>Seconds after the flag key in which a digit picks the color (macOS FlagChord, W-05).</summary>
    public const double FlagChordWindow = 0.7;

    /// <summary>Small inline glyphs: breadcrumb separators, dismiss buttons (macOS uses 10–12 pt symbols there).</summary>
    public const double IconSizeSmall = 12;

    /// <summary>The audio glyph on a song without cover art (macOS: twice the tile glyph).</summary>
    public const double CoverGlyphSize = TileGlyphSize * 2;

/// <summary>Segment brackets on the scrubber (macOS JGMetrics, D-73): the horizontal ends of [ ] …</summary>
    public const double SegmentBracketSerif = 6;

    /// <summary>… the accent tint between them …</summary>
    public const double SegmentTintOpacity = 0.16;

    /// <summary>… how near an end a press has to be to drag it …</summary>
    public const double SegmentEdgeReach = 6;

    /// <summary>… and how much the timeline outside the segment is dimmed (bg.media over it).</summary>
    public const double SegmentOutsideOpacity = 0.65;

    /// <summary>Zooming a scrubber: points per wheel notch, and zoom per point (e^(points × this)).</summary>
    public const double WheelLinePoints = 10;

    public const double ZoomPerPoint = 0.01;

    /// <summary>The plain slider (W-98): thickness of its track.</summary>
    public const double SliderThickness = 4;

    /// <summary>Width of confirmation dialogs.</summary>
    public const double DialogWidth = 420;

    /// <summary>The fields for a typed target pitch and tempo.</summary>
    public const double MusicShiftFieldWidth = 56;

    /// <summary>
    /// The bottom rows of the library window, the sidebar's Trash and the status bar, one height so their top lines meet
    /// (W-110; the status bar was 24 and the Trash row 37).
    /// </summary>
    public const double FooterHeight = 36;

    /// <summary>How much of the popup color tints frosted menus and panels (W-111): enough to read text over any backdrop.</summary>
    public const double PopupGlassTintOpacity = 0.8;

    /// <summary>How much of their own color tints frosted panels inside a window (toasts, progress).</summary>
    public const double WindowGlassTintOpacity = 0.62;

    /// <summary>The blur of frosted menus and panels, in effective pixels (standard deviation).</summary>
    public const double PopupGlassBlur = 32;

    /// <summary>
    /// How much of <c>bg.base</c> tints the library's frosted top bar over the files (macOS MAC-023/024: the thinnest system
    /// material under <c>bg.base</c> at 30 %; the app's own blur has no material of its own, so more of the color).
    /// </summary>
    public const double BarGlassTintOpacity = 0.55;

    /// <summary>The floating status bubble: its height, and how much of <c>bg.raised</c> covers what lies beneath (MAC-037).</summary>
    public const double StatusBubbleHeight = 28;

    public const double StatusBubbleTintOpacity = 0.9;

    /// <summary>A problem in the status bubble is cut with "…" past this width (its tooltip tells more).</summary>
    public const double StatusProblemMaxWidth = 560;

    /// <summary>Room the grid keeps below its last row for the status bubble (macOS: 28 + 16).</summary>
    public const double StatusBubbleClearance = StatusBubbleHeight + JGSpacing.M;

    /// <summary>The blur of frosted panels inside a window, in effective pixels (standard deviation).</summary>
    public const double WindowGlassBlur = 18;

    /// <summary>The chosen row of a menu over glass: the accent, this much of it, so the glass stays visible (W-111).</summary>
    public const double AccentWashOpacity = 0.28;

    /// <summary>Tooltips wrap at this width.</summary>
    public const double ToolTipMaxWidth = 320;

    /// <summary>The gap between a control and its tooltip, which sits under it (JGStyles).</summary>
    public const double ToolTipGap = 4;

    /// <summary>The frame over the seek bar where the pointer rests (W-126) fits this box.</summary>
    public const double ScrubFrameMaxWidth = 200;

    /// <inheritdoc cref="ScrubFrameMaxWidth"/>
    public const double ScrubFrameMaxHeight = 140;

    /// <summary>Seconds the pointer rests on the seek bar before the exact frame replaces the keyframe before it.</summary>
    public const double ScrubFrameExactDelay = 0.12;

    /// <summary>Seconds the frame reader stays open after the pointer left the seek bar, for its return.</summary>
    public const double ScrubFrameKeepOpen = 2;

    /// <summary>Seconds the pointer stays on a video's tile before its frames are read (W-127): passing over costs nothing.</summary>
    public const double TileScrubDelay = 0.2;

    /// <summary>The bar along a scrubbed tile's bottom that shows where in the video the frame is.</summary>
    public const double TileScrubLineHeight = 5;

    /// <summary>
    /// The text on a photo (W-128): every word under a faint accent wash, the selected ones under a stronger one; each
    /// box grows by this share of its height on every side and rounds its corners as much.
    /// </summary>
    public const double PhotoTextWashOpacity = 0.16;

    /// <inheritdoc cref="PhotoTextWashOpacity"/>
    public const double PhotoTextSelectionOpacity = 0.45;

    /// <inheritdoc cref="PhotoTextWashOpacity"/>
    public const double PhotoTextPadding = 0.15;

    /// <summary>The width of the photo viewer's text card (W-128).</summary>
    public const double PhotoTextPanelWidth = 360;

    /// <summary>The key and tempo panel's − and + buttons; Reset below them is as wide as both ("Сбросить" fits).</summary>
    public const double MusicStepWidth = 40;

    /// <summary>The size map (macOS D-127): a folder's name band, the room inside a folder round its contents …</summary>
    public const double SizeMapHeaderHeight = 16;

    public const double SizeMapPadding = 2;

    /// <summary>… nothing is laid out inside rectangles smaller than this …</summary>
    public const double SizeMapMinSide = 6;

    /// <summary>… a file shows its name from this width (and the band's height) on …</summary>
    public const double SizeMapFileLabelMinWidth = 64;

    /// <summary>… and the size of the names (macOS: system 11).</summary>
    public const double SizeMapTextSize = 11;

    /// <summary>The place under the files (D-127): its height range when dragged, and its default.</summary>
    public const double BottomModuleMinHeight = 160;

    public const double BottomModuleMaxHeight = 720;

    public const double BottomModuleDefaultHeight = 280;

    /// <summary>The box of a sidebar row's icon: a folder's own symbol, emoji or picture fills it (macOS D-129).</summary>
    public const double SidebarIconBox = 20;

    /// <summary>The folder icon picker's symbol buttons and its header icon (macOS: the control height).</summary>
    public const double FolderIconButtonSide = ControlHeight;

    /// <summary>The folded sidebar (macOS D-128): the strip's width …</summary>
    public const double SidebarStripWidth = 44;

    /// <summary>… a window narrower than this folds the sidebar by itself (the old minimum width) …</summary>
    public const double SidebarAutoCollapseWidth = WindowMinWidth;

    /// <summary>… so the library window's minimum drops by what the strip saves (960 − (180 − 44) = 824).</summary>
    public const double LibraryWindowMinWidth = SidebarAutoCollapseWidth - (SidebarMinWidth - SidebarStripWidth);

    /// <summary>Seconds the pointer rests on the strip before the sidebar comes out over the files, and after it left before it goes.</summary>
    public const double SidebarPeekOpenDelay = 0.2;

    public const double SidebarPeekCloseDelay = 0.3;

    /// <summary>The shadow of the sidebar over the files: black at this opacity, this blur.</summary>
    public const double SidebarPeekShadowOpacity = 0.24;

    public const double SidebarPeekShadowRadius = 16;

    /// <summary>The fold's spring (SwiftUI's response and damping fraction): a hint of overshoot.</summary>
    public const double SidebarSpringResponse = 0.34;

    public const double SidebarSpringDamping = 0.84;

    /// <summary>Names fade in this long, starting a third of it after the panel starts to open; they fade out in half of it.</summary>
    public const double SidebarLabelFade = 0.18;

    /// <summary>Buttons, chips and rows fade to their hover and chosen colors this fast (DESIGN.md §9).</summary>
    public static readonly TimeSpan HoverFade = TimeSpan.FromSeconds(0.12);
}
