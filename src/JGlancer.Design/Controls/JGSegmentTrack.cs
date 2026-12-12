using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace JGlancer.Design;

/// <summary>
/// The inside of a segmented picker (W-138): its choices side by side over one filled pill that sits under the chosen
/// choice and glides to the next one with <see cref="JGMotion.Ease"/>. Pickers that are built anew when their value
/// changes (Settings rebuilds its page) give the same <see cref="Key"/>, and the pill glides on from where the previous
/// one stood.
/// </summary>
public sealed class JGSegmentTrack : Panel
{
    public static readonly StyledProperty<int> ChosenIndexProperty =
        AvaloniaProperty.Register<JGSegmentTrack, int>(nameof(ChosenIndex), -1);

    // Where each keyed picker's pill was last drawn, so its successor glides on from there.
    private static readonly Dictionary<string, Rect> LastShown = [];

    private readonly Border _pill = new() { CornerRadius = JGLayout.SegmentInner, IsHitTestVisible = false };
    private Rect _shown;
    private Rect _from;
    private Rect _target;
    private long _start;
    private bool _placed;
    private bool _gliding;

    static JGSegmentTrack() => AffectsArrange<JGSegmentTrack>(ChosenIndexProperty);

    public JGSegmentTrack()
    {
        _pill.Bind(Border.BackgroundProperty, _pill.GetResourceObservable(JGColor.TextPrimary.ResourceKey));
        Children.Add(_pill);
        Children.Add(Choices);
    }

    /// <summary>The choices; the pill sits under <see cref="ChosenIndex"/> of them.</summary>
    public StackPanel Choices { get; } = new() { Orientation = Orientation.Horizontal, Spacing = JGSpacing.Xxs };

    /// <summary>The chosen choice's index, or -1 for none.</summary>
    public int ChosenIndex
    {
        get => GetValue(ChosenIndexProperty);
        set => SetValue(ChosenIndexProperty, value);
    }

    /// <summary>Names the picker across rebuilds (null: a picker of its own).</summary>
    public string? Key { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        _pill.Measure(availableSize);
        Choices.Measure(availableSize);
        return Choices.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Choices.Arrange(new Rect(finalSize));
        var target = ChosenIndex >= 0 && ChosenIndex < Choices.Children.Count ? Choices.Children[ChosenIndex].Bounds : default;
        if (!_placed)
        {
            _placed = true;
            _target = target;
            _shown = target;
            if (Key is { } key && LastShown.TryGetValue(key, out var previous) && previous != target && target != default)
            {
                Glide(previous, target);
            }
        }
        else if (target != _target)
        {
            Glide(_shown, target);
        }
        if (Key is { } name && target != default)
        {
            LastShown[name] = target;
        }
        _pill.IsVisible = target != default;
        _pill.Arrange(_shown);
        return finalSize;
    }

    private void Glide(Rect from, Rect to)
    {
        _target = to;
        if (!JGMotion.Allowed() || from == default)
        {
            _shown = to;
            _gliding = false;
            return;
        }
        _from = from;
        _shown = from;
        _start = Stopwatch.GetTimestamp();
        if (!_gliding)
        {
            _gliding = true;
            RequestFrame();
        }
    }

    private void RequestFrame()
    {
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.RequestAnimationFrame(_ => Step());
        }
        else
        {
            // Not on screen yet: the first frame comes once it is.
            AttachedToVisualTree += OnAttached;
        }
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        AttachedToVisualTree -= OnAttached;
        _start = Stopwatch.GetTimestamp();
        RequestFrame();
    }

    private void Step()
    {
        var progress = Stopwatch.GetElapsedTime(_start).TotalSeconds / JGMetrics.GlideDuration;
        if (progress >= 1)
        {
            _shown = _target;
            _gliding = false;
        }
        else
        {
            var eased = JGMotion.Eased(progress);
            _shown = new Rect(
                _from.X + (_target.X - _from.X) * eased,
                _from.Y + (_target.Y - _from.Y) * eased,
                _from.Width + (_target.Width - _from.Width) * eased,
                _from.Height + (_target.Height - _from.Height) * eased);
            RequestFrame();
        }
        InvalidateArrange();
    }
}
