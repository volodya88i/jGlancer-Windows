using Avalonia;
using Avalonia.Media;
using JGlancer.App.Viewer.Media.Lyrics;
using JGlancer.Core.Playback;
using JGlancer.Design;

namespace JGlancer.App.Viewer.Media;

/// <summary>
/// The song's text in perspective (W-145, Settings → Appearance → Effects): with the text shown in a wide enough window,
/// the cover (with its title) in the left half and the text column in the right each turn about their own edge nearer
/// the window's middle, the outer edges toward the viewer, in a strong perspective: toward the window's middle they are
/// further away and smaller, letters too, toward its sides nearer and larger. Both grow with the window (W-145); both
/// glide into their places and turn with the text's own glide.
/// </summary>
internal sealed partial class MediaViewerView
{
    private bool _perspectiveShown;

    private static bool PerspectiveChosen => Settings.SettingsStore.Current.Settings.LyricsInPerspective;

    /// <summary>The cover turns with the text, or stays flat beside it (Settings: "Text" or "Text and cover").</summary>
    private static bool CoverTurns => Settings.SettingsStore.Current.Settings.CoverInPerspective;

    private (double Top, double Bottom, double Fade) _lyricsMask;

    /// <summary>
    /// How large the cover and the text are with the text shown: the stage area's height or the window's width (whichever
    /// is less) over the sizes today's look was made for, never smaller than that look.
    /// </summary>
    private static double LyricsZoom(double width, double height) =>
        Math.Clamp(Math.Min(height / JGMetrics.LyricsZoomHeight, width / JGMetrics.LyricsZoomWidth), 1, JGMetrics.LyricsZoomMax);

    /// <summary>
    /// In perspective the stage's title wraps under the cover (a title wider than the cover would reach toward the
    /// vanishing line), and a swipe changes the song without sliding (the stage would slide through it).
    /// </summary>
    private void SetPerspectiveShown(bool shown)
    {
        if (_perspectiveShown == shown)
        {
            return;
        }
        _perspectiveShown = shown;
        var width = shown ? JGMetrics.CoverArtSide : JGMetrics.ReadableTextWidth;
        StageTextBox.Width = width;
        NeighborTextBox.Width = width;
        UpdatePagerAnimation();
        ShowSwipe();
    }

    /// <summary>The cover and the text at the text mode's progress <paramref name="m"/> (0: the cover alone, flat).</summary>
    private void ApplyPerspectiveLayout(double width, double top, double bottom, double m)
    {
        var (rowTop, rowHeight) = (StageHost.Bounds.Y, StageHost.Bounds.Height);
        var zoom = LyricsZoom(width, rowHeight);
        var angle = JGMetrics.PerspectiveAngle;
        var cos = Math.Cos(angle);
        var ratio = JGMetrics.PerspectiveRatio;
        var half = width / 2;
        var room = half - 2 * JGSpacing.Xl;
        var turned = angle * m;
        // The text's turning edge runs from the window's top to the stage area's bottom (under the top bar and the
        // filmstrip); its outer side reaches past the window's edges. Both blocks share that span's eye line.
        var span = rowTop + rowHeight;
        var eye = span / 2;

        // The text, turned about its left edge, in the middle of the right half; its column narrows to fit the half
        // (the text shrinks instead below the narrowest column), its turning edge as tall as the window's span. Sizes
        // are given halfway across a block; its turning edge is that much smaller.
        var textScale = zoom / PerspectiveTurn.MiddleGain(ratio);
        var column = Math.Min(JGMetrics.LyricsColumnMaxWidth + 2 * LyricsView.Inset, room / (textScale * cos * ratio));
        if (column < JGMetrics.LyricsColumnMinWidth)
        {
            column = JGMetrics.LyricsColumnMinWidth;
            textScale = room / (column * cos * ratio);
        }
        // Its turning edge reaches from the window's top to the controls' top (the outer edge goes past both); the
        // window's mask fades the lines where the flat text fades, never the column's own (turned) edges.
        var above = eye / textScale;
        var height = above + (span - eye) / textScale;
        var drawnWidth = PerspectiveTurn.Width(angle, ratio, column, textScale);
        var left = half + (half - drawnWidth) / 2;
        // The pane itself stays flat at the size of the lines' turning edge (its questions and notes read plainly, never
        // smaller than today's); only the lines turn: their transform is the turn undone by the pane's.
        var flat = Math.Max(1, textScale);
        PlaceLyricsPane(left, eye - above, column, height);
        // The lines fade out where the flat text's do, at the same places in the window whatever line is there.
        _lyricsPane.View.FadesEdges = false;
        FadeLyricsBetween(rowTop + top, rowTop + bottom, JGMetrics.LyricsEdgeFade * zoom);
        var slide = (1 - m) * JGMetrics.LyricsSlide;
        var pane = Projection.Translation(0, -above) * Projection.Scale(flat) * Projection.Translation(slide, above);
        var paneBack = Projection.Translation(-slide, -above) * Projection.Scale(1 / flat) * Projection.Translation(0, above);
        ((MatrixTransform)_lyricsPane.RenderTransform!).Matrix = ToMatrix(pane);
        var lines = PerspectiveTurn.Turn(turned, 1 + (ratio - 1) * m, column, 1, textScale, 0, above, slide, above);
        ((MatrixTransform)_lyricsPane.View.RenderTransform!).Matrix = ToMatrix(lines * paneBack);

        // The cover and its title, turned about the cover's right edge alike (the same convergence as the text, so
        // its edges slope as the lines do), in the middle of the left half: as large as the window asks, its outer
        // edge within the stage area, its width within the half.
        var convergence = PerspectiveTurn.Convergence(ratio, column, textScale);
        var reach = CoverFrame.Bounds.Width > 0 ? CoverFrame.Bounds.Width : JGMetrics.CoverArtSide;
        var stageHeight = AudioStage.Bounds.Height > 0 ? AudioStage.Bounds.Height : reach;
        var wanted = zoom * JGMetrics.LyricsStageScale * JGMetrics.PerspectiveCoverShare;
        var coverRatio = ratio;
        var coverScale = 1.0;
        for (var i = 0; i < 8; i++)
        {
            coverScale = wanted / PerspectiveTurn.MiddleGain(coverRatio);
            coverRatio = PerspectiveTurn.RatioFor(convergence, reach, coverScale);
        }
        var eyeInRow = eye - rowTop;
        var (axisX, axisY) = (StageHost.Bounds.Width / 2 + reach / 2, rowHeight / 2);
        // The line sung is centered (at the text's turning edge) on the cover picture's middle.
        var coverMiddle = CoverFrame.TranslatePoint(new Point(0, CoverFrame.Bounds.Height / 2), StageHost)?.Y ?? axisY;
        if (!CoverTurns)
        {
            // Flat, in the middle of the left half, as large as the window asks within the stage area and the half.
            var flatScale = Math.Min(wanted, Math.Min(2 * Math.Min(eyeInRow - top, bottom - eyeInRow) / stageHeight, room / reach));
            var scale = 1 + (flatScale - 1) * m;
            var (cx, cy) = (StageHost.Bounds.Width / 2, rowHeight / 2);
            SetStageTransform(Projection.Translation(-cx, -cy) * Projection.Scale(scale)
                * Projection.Translation(cx + (half / 2 - cx) * m, cy + (eyeInRow - cy) * m));
            AnchorLineAt(rowTop + eyeInRow + (coverMiddle - cy) * flatScale, eye, above, height, textScale);
            StageHost.Opacity = 1;
            StageHost.IsHitTestVisible = true;
            return;
        }
        var fit = Math.Min(2 * Math.Min(eyeInRow - top, bottom - eyeInRow) / (stageHeight * coverRatio), room / (reach * cos * coverRatio));
        if (coverScale > fit)
        {
            coverScale = fit;
            coverRatio = PerspectiveTurn.RatioFor(convergence, reach, coverScale);
        }
        var coverTo = half / 2 + PerspectiveTurn.Width(angle, coverRatio, reach, coverScale) / 2;
        AnchorLineAt(rowTop + eyeInRow + (coverMiddle - axisY) * coverScale, eye, above, height, textScale);
        SetStageTransform(PerspectiveTurn.Turn(turned, 1 + (coverRatio - 1) * m, reach, -1, 1 + (coverScale - 1) * m,
            axisX, axisY, axisX + (coverTo - axisX) * m, axisY + (eyeInRow - axisY) * m));
        StageHost.Opacity = 1;
        StageHost.IsHitTestVisible = true;
    }

    /// <summary>The line sung is centered on <paramref name="y"/> in the chrome (at the text's turning edge).</summary>
    private void AnchorLineAt(double y, double eye, double above, double height, double textScale)
    {
        _lyricsPane.View.AnchorsTop = false;
        _lyricsPane.View.Anchor = Math.Clamp((above + (y - eye) / textScale) / height, 0.1, 0.9);
    }

    /// <summary>The text fades in over <paramref name="fade"/> below <paramref name="top"/> and out above <paramref name="bottom"/> (chrome coordinates).</summary>
    private void FadeLyricsBetween(double top, double bottom, double fade)
    {
        if (_lyricsMask == (top, bottom, fade) && _lyricsHost.OpacityMask is not null)
        {
            return;
        }
        _lyricsMask = (top, bottom, fade);
        var edge = Math.Clamp(fade / Math.Max(1, bottom - top), 0, 0.5);
        _lyricsHost.OpacityMask = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, top, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(0, bottom, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Colors.Transparent, 0),
                new GradientStop(Colors.Black, edge),
                new GradientStop(Colors.Black, 1 - edge),
                new GradientStop(Colors.Transparent, 1),
            },
        };
    }

    private void SetStageTransform(Projection transform) =>
        ((MatrixTransform)StageHost.RenderTransform!).Matrix = ToMatrix(transform);

    /// <summary>The text pane at (<paramref name="x"/>, <paramref name="y"/>) in the player's chrome, this large in its own units.</summary>
    private void PlaceLyricsPane(double x, double y, double width, double height)
    {
        _lyricsPane.Margin = new Thickness(x, y, 0, 0);
        _lyricsPane.Width = Math.Max(0, width);
        _lyricsPane.Height = Math.Max(0, height);
    }

    private static Matrix ToMatrix(Projection p) => new(p.M11, p.M12, p.M13, p.M21, p.M22, p.M23, p.M31, p.M32, p.M33);
}
