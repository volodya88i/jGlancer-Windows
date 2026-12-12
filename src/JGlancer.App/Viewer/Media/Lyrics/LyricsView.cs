using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using JGlancer.Core.Lyrics;
using JGlancer.Design;

namespace JGlancer.App.Viewer.Media.Lyrics;

/// <summary>
/// A song's text, drawn (W-137): one column of bold lines. Synced text follows the song: the line sung sits at
/// <see cref="JGMetrics.LyricsAnchor"/> of the height, bright and full size, the others dimmed and a little smaller;
/// moving to the next line the lines glide up as a wave, each a moment after the one above; timed words fill one by
/// one; a long pause shows three dots that fill as it passes. A click on a line plays from it; the wheel scrolls, and
/// the text returns to the line sung a few seconds later. Unsynced text is lines to scroll through.
/// </summary>
internal sealed partial class LyricsView : Control
{
    private static readonly Typeface Face = new(JGFonts.Text, FontStyle.Normal, FontWeight.Bold);

    /// <summary>Room left of the lines for the wash under a hovered one (the pane's status and credit start there too).</summary>
    internal const double Inset = JGSpacing.S;

    /// <summary>Where the line sung sits, as a share of the height (<see cref="JGMetrics.LyricsAnchor"/>; lower in perspective, W-145).</summary>
    public double Anchor
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                InvalidateVisual();
                // The pane places its messages at the anchor too.
                (Parent as Avalonia.Layout.Layoutable)?.InvalidateArrange();
            }
        }
    } = JGMetrics.LyricsAnchor;

    /// <summary>The line sung starts (its top) at <see cref="Anchor"/> instead of being centered on it (in perspective, W-145).</summary>
    public bool AnchorsTop
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                InvalidateVisual();
            }
        }
    }

    /// <summary>
    /// The lines fade out toward the column's top and bottom; off in perspective, where the fade is drawn over the
    /// window instead (the column's own edges are turned, W-145).
    /// </summary>
    public bool FadesEdges
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                OpacityMask = value ? EdgeFade(Bounds.Height) : null;
            }
        }
    } = true;

    /// <summary>One thing in the column: a line, a pause's dots, or the room of a short break.</summary>
    private sealed class Slot
    {
        public required int Line { get; init; }
        public required bool IsDots { get; init; }
        public FormattedText? Text { get; init; }
        public IReadOnlyList<(int Start, int Length)>? Words { get; init; }
        public double Top { get; set; }
        public double Height { get; set; }

        // Motion: where the column is scrolled for this slot (each follows on its own), its speed, the goal it follows,
        // how bright it is (0 dim, 1 sung) and how far it has appeared.
        public double Scroll;
        public double Velocity;
        public double Goal;
        public double Emphasis;
        public double Appear = 1;
    }

    private SongLyrics? _lyrics;
    private List<Slot> _slots = [];
    private double _layoutWidth = -1;
    private ThemeVariant? _layoutTheme;
    private int _hovered = -1;
    private Point? _pressed;

    public LyricsView()
    {
        ClipToBounds = true;
        Cursor = Cursor.Default;
        Avalonia.Automation.AutomationProperties.SetName(this, Core.Localization.L.T("Song Text"));
        // The lines carry the theme's text color: measured again for a new theme, before the next frame is drawn.
        ActualThemeVariantChanged += (_, _) => EnsureLayout();
    }

    /// <summary>A line was clicked: play from its start (seconds).</summary>
    public event Action<double>? LineChosen;

    /// <summary>The text shown, or null for none. A new text rises in line by line.</summary>
    public SongLyrics? Lyrics
    {
        get => _lyrics;
        set
        {
            if (ReferenceEquals(value, _lyrics))
            {
                return;
            }
            _lyrics = value;
            _layoutWidth = -1;
            _slots = [];
            _manualUntil = 0;
            _hovered = -1;
            EnsureLayout();
            Snap();
        }
    }

    /// <summary>The song's length (seconds), for its last line and pause.</summary>
    public double? Duration { get; set; }

    private bool IsSynced => _lyrics is { IsSynced: true };

        protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        OpacityMask = FadesEdges ? EdgeFade(e.NewSize.Height) : null;
        EnsureLayout();
        Snap();
    }

    /// <summary>Lines fade out toward the top and the bottom.</summary>
    private static LinearGradientBrush? EdgeFade(double height)
    {
        if (height <= 2 * JGMetrics.LyricsEdgeFade)
        {
            return null;
        }
        var edge = JGMetrics.LyricsEdgeFade / height;
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Colors.Transparent, 0),
                new GradientStop(Colors.Black, edge),
                new GradientStop(Colors.Black, 1 - edge),
                new GradientStop(Colors.Transparent, 1),
            },
        };
    }

    /// <summary>The column's lines measured for its width (again after a resize or a theme change).</summary>
    private void EnsureLayout()
    {
        var width = Math.Min(Bounds.Width - 2 * Inset, JGMetrics.LyricsColumnMaxWidth);
        if (_lyrics is null || width <= 0)
        {
            return;
        }
        if (Math.Abs(width - _layoutWidth) < 0.5 && _layoutTheme == ActualThemeVariant && _slots.Count > 0)
        {
            return;
        }
        var old = _slots;
        _layoutWidth = width;
        _layoutTheme = ActualThemeVariant;
        var brush = this.Brush(JGColor.TextPrimary);
        var slots = new List<Slot>();
        var lines = _lyrics.Lines;
        var dotsHeight = JGMetrics.LyricsDotSize;
        if (_lyrics.IsSynced && lines.Count > 0 && lines[0].Start >= LyricsTiming.ShortestPause)
        {
            slots.Add(new Slot { Line = -1, IsDots = true, Height = dotsHeight });
        }
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.IsBreak)
            {
                var pause = _lyrics.IsSynced && LyricsTiming.LineEnd(lines, i, Duration) - line.Start >= LyricsTiming.ShortestPause;
                slots.Add(new Slot { Line = i, IsDots = pause, Height = pause ? dotsHeight : JGMetrics.LyricsLineGap });
                continue;
            }
            var text = new FormattedText(line.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, JGMetrics.LyricsTextSize, brush)
            {
                MaxTextWidth = width,
                LineHeight = JGMetrics.LyricsLineHeight,
                TextAlignment = TextAlignment.Left,
            };
            slots.Add(new Slot { Line = i, IsDots = false, Text = text, Words = WordRanges(line), Height = text.Height });
        }
        var top = 0.0;
        foreach (var slot in slots)
        {
            slot.Top = top;
            top += slot.Height + (slot.Text is not null || slot.IsDots ? JGMetrics.LyricsLineGap : 0);
        }
        // A new layout of the same text keeps where each slot is in its motion; a new text rises in line by line.
        if (old.Count == slots.Count)
        {
            for (var i = 0; i < slots.Count; i++)
            {
                (slots[i].Scroll, slots[i].Velocity, slots[i].Goal, slots[i].Emphasis, slots[i].Appear) =
                    (old[i].Scroll, old[i].Velocity, old[i].Goal, old[i].Emphasis, old[i].Appear);
            }
        }
        else if (old.Count == 0 && Motion)
        {
            _appearStart = Clock;
            foreach (var slot in slots)
            {
                slot.Appear = 0;
            }
        }
        _slots = slots;
        _slotOfLine = new int[lines.Count];
        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i].Line >= 0)
            {
                _slotOfLine[slots[i].Line] = i;
            }
        }
        InvalidateVisual();
        RequestFrame();
    }

    /// <summary>Where each timed word lies in its line's text, or null when they cannot all be found.</summary>
    private static List<(int Start, int Length)>? WordRanges(LyricLine line)
    {
        if (line.Words is not { Count: > 0 } words)
        {
            return null;
        }
        var ranges = new List<(int, int)>(words.Count);
        var cursor = 0;
        foreach (var word in words)
        {
            var at = line.Text.IndexOf(word.Text, cursor, StringComparison.Ordinal);
            if (at < 0)
            {
                return null;
            }
            ranges.Add((at, word.Text.Length));
            cursor = at + word.Text.Length;
        }
        return ranges;
    }

    private int[] _slotOfLine = [];

    public override void Render(DrawingContext context)
    {
        // Never measured again here: that invalidates the control in the middle of the render pass, which Avalonia
        // refuses (it crashed the app when the theme changed while a text was shown). A new theme is met below.
        if (_lyrics is null || _slots.Count == 0)
        {
            return;
        }
        // The whole column takes the pointer (between lines too): clicks there never reach the player under it.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        using var inset = context.PushTransform(Matrix.CreateTranslation(Inset, 0));
        var time = Now;
        var height = Bounds.Height;
        var active = ActiveSlot(time);
        var wash = this.Brush(JGColor.TextPrimary);
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var y = slot.Top - slot.Scroll + (1 - slot.Appear) * JGMetrics.LyricsAppearRise;
            if (y > height || y + slot.Height < 0 || slot.Appear <= 0)
            {
                continue;
            }
            if (slot.IsDots)
            {
                DrawDots(context, slot, y, i == active, time);
                continue;
            }
            if (slot.Text is not { } text)
            {
                continue;
            }
            var dim = IsSynced ? JGMetrics.LyricsDimOpacity : JGMetrics.LyricsPlainOpacity;
            var hovered = i == _hovered && IsSynced;
            var bright = Lerp(dim, 1, slot.Emphasis);
            if (hovered)
            {
                bright = Math.Max(bright, JGMetrics.LyricsHoverOpacity);
            }
            // Far lines fade a little more, so the eye stays near the one sung.
            var distance = active >= 0 ? Math.Abs(i - active) : 0;
            var far = IsSynced && distance > 3 ? Math.Max(0.45, 1 - (distance - 3) * 0.12) : 1;
            var scale = IsSynced ? Lerp(JGMetrics.LyricsDimScale, 1, slot.Emphasis) : 1;
            var origin = new Point(0, y + slot.Height / 2);
            using var transform = context.PushTransform(
                Matrix.CreateTranslation(-origin.X, -origin.Y) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin.X, origin.Y));
            using var appear = context.PushOpacity(slot.Appear * far);
            if (hovered)
            {
                var pad = JGSpacing.S;
                using (context.PushOpacity(JGMetrics.LyricsHoverWashOpacity))
                {
                    context.DrawRectangle(wash, null, new Rect(-pad, y - pad / 2, text.WidthIncludingTrailingWhitespace + 2 * pad, slot.Height + pad),
                        JGMetrics.RadiusMedium, JGMetrics.RadiusMedium);
                }
            }
            if (i == active && slot.Words is { } words && _lyrics.Lines[slot.Line] is var line)
            {
                DrawWords(context, slot, text, words, line, y, time, dim);
            }
            else
            {
                using (context.PushOpacity(bright))
                {
                    context.DrawText(text, new Point(0, y));
                }
            }
        }
    }

    /// <summary>The line being sung: dim, with its sung words (and the part of the word being sung) bright over it.</summary>
    private void DrawWords(DrawingContext context, Slot slot, FormattedText text, IReadOnlyList<(int Start, int Length)> words, LyricLine line, double y, double time, double dim)
    {
        var origin = new Point(0, y);
        var baseOpacity = Lerp(dim, Math.Max(dim, 0.42), slot.Emphasis);
        using (context.PushOpacity(baseOpacity))
        {
            context.DrawText(text, origin);
        }
        var (sung, partial) = LyricsTiming.WordsAt(line, time, LyricsTiming.LineEnd(_lyrics!.Lines, slot.Line, Duration));
        sung = Math.Min(sung, words.Count);
        var group = new GeometryGroup();
        if (sung > 0)
        {
            var end = words[sung - 1].Start + words[sung - 1].Length;
            if (text.BuildHighlightGeometry(origin, 0, end) is { } done)
            {
                group.Children.Add(done);
            }
        }
        if (sung < words.Count && partial > 0 && text.BuildHighlightGeometry(origin, words[sung].Start, words[sung].Length) is { } word)
        {
            var box = word.Bounds;
            group.Children.Add(new RectangleGeometry(new Rect(box.X, box.Y, box.Width * partial, box.Height)));
        }
        if (group.Children.Count == 0)
        {
            return;
        }
        using (context.PushGeometryClip(group))
        using (context.PushOpacity(slot.Emphasis))
        {
            context.DrawText(text, origin);
        }
    }

    /// <summary>Three dots filling one by one as the pause passes; breathing while it lasts, fading as it ends.</summary>
    private void DrawDots(DrawingContext context, Slot slot, double y, bool isActive, double time)
    {
        var brush = this.Brush(JGColor.TextPrimary);
        var size = JGMetrics.LyricsDotSize;
        var center = y + size / 2;
        double progress = 0, fadeOut = 1, breath = 1;
        if (isActive && LyricsTiming.PauseAt(_lyrics!.Lines, time, Duration) is { } pause)
        {
            progress = pause.Progress;
            fadeOut = Math.Clamp((pause.End - time) / 0.35, 0, 1);
            breath = Motion ? 1 + 0.14 * Math.Sin(time * Math.PI * 2 / 1.8) : 1;
        }
        for (var k = 0; k < 3; k++)
        {
            var fill = Math.Clamp(progress * 3 - k, 0, 1);
            var opacity = Lerp(JGMetrics.LyricsDimOpacity, 1, isActive ? fill : 0) * slot.Appear * (isActive ? fadeOut : 1);
            var radius = size / 2 * (isActive ? breath * Lerp(0.6, 1, fadeOut) : 0.85);
            var x = size / 2 + k * (size + JGMetrics.LyricsDotGap);
            using (context.PushOpacity(opacity))
            {
                context.DrawEllipse(brush, null, new Point(x, center), radius, radius);
            }
        }
    }

    /// <summary>The slot of the line sung at <paramref name="time"/> (the intro's dots before the first), or -1.</summary>
    private int ActiveSlot(double time)
    {
        if (!IsSynced || _slots.Count == 0)
        {
            return -1;
        }
        var line = LyricsTiming.LineAt(_lyrics!.Lines, time);
        if (line < 0)
        {
            return _slots[0].Line == -1 ? 0 : -1;
        }
        return line < _slotOfLine.Length ? _slotOfLine[line] : -1;
    }

    // MARK: Pointer

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hovered = IsSynced ? SlotAt(e.GetPosition(this).Y) : -1;
        if (hovered != _hovered)
        {
            _hovered = hovered;
            Cursor = hovered >= 0 ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
            InvalidateVisual();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hovered >= 0)
        {
            _hovered = -1;
            InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        // The player under the text neither pages nor pauses for presses here.
        _pressed = e.GetPosition(this);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var position = e.GetPosition(this);
        if (_pressed is { } start && Vector.Distance(start, position) < JGMetrics.DragThreshold && e.InitialPressMouseButton == MouseButton.Left
            && IsSynced && SlotAt(position.Y) is var index and >= 0 && _slots[index].Line >= 0)
        {
            _manualUntil = 0;
            LineChosen?.Invoke(_lyrics!.Lines[_slots[index].Line].Start);
        }
        _pressed = null;
        e.Handled = true;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_slots.Count == 0)
        {
            return;
        }
        ScrollBy(-e.Delta.Y * JGMetrics.LyricsLineHeight * 2);
        e.Handled = true;
    }

    /// <summary>The line slot under <paramref name="y"/>, or -1.</summary>
    private int SlotAt(double y)
    {
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var top = slot.Top - slot.Scroll;
            if (slot.Text is not null && y >= top - JGMetrics.LyricsLineGap / 2 && y < top + slot.Height + JGMetrics.LyricsLineGap / 2)
            {
                return i;
            }
        }
        return -1;
    }

    private static double Lerp(double from, double to, double t) => from + (to - from) * t;
}
