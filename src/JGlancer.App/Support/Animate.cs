using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using JGlancer.Design;

namespace JGlancer.App.Support;

/// <summary>
/// Short entrances (DESIGN.md §9): what appears fades in over <see cref="JGMetrics.FadeDuration"/> with the design's easing
/// (<see cref="JGMotion.Ease"/>, W-138),
/// sliding the last few pixels into place or growing to its width. Nothing moves while Windows' animation effects are
/// off or Settings → Reduce motion is on. Each control runs one entrance at a time: a new one replaces it.
/// </summary>
internal static class Animate
{
    private static readonly ConditionalWeakTable<Visual, CancellationTokenSource> Running = [];

    private static TimeSpan Duration => TimeSpan.FromSeconds(JGMetrics.FadeDuration);

    /// <summary>Fades <paramref name="target"/> in, sliding from (<paramref name="dx"/>, <paramref name="dy"/>) to its place.</summary>
    public static void Appear(Visual target, double dx = 0, double dy = 0)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Start(target) is not { } cancel)
        {
            return;
        }
        _ = Run(target, Visual.OpacityProperty, 0d, 1d, cancel.Token);
        if ((dx != 0 || dy != 0) && CanSlide(target))
        {
            // Avalonia animates a transform's property through the control that owns the transform (started on the
            // transform itself it throws).
            if (dx != 0)
            {
                _ = Run(target, TranslateTransform.XProperty, dx, 0d, cancel.Token);
            }
            if (dy != 0)
            {
                _ = Run(target, TranslateTransform.YProperty, dy, 0d, cancel.Token);
            }
        }
    }

    /// <summary>
    /// A wave (W-138): each of <paramref name="items"/> fades in rising from a little below, each a step later than the
    /// one before (up to <see cref="JGMetrics.RevealMaxSteps"/> steps), with the design's easing.
    /// </summary>
    public static void Wave(IEnumerable<Visual> items, double dy = JGSpacing.S)
    {
        ArgumentNullException.ThrowIfNull(items);
        var step = 0;
        foreach (var item in items)
        {
            if (Start(item) is not { } cancel)
            {
                return;
            }
            var delay = TimeSpan.FromSeconds(JGMetrics.RevealStagger * Math.Min(step++, JGMetrics.RevealMaxSteps));
            var duration = TimeSpan.FromSeconds(JGMetrics.RevealDuration);
            _ = Run(item, Visual.OpacityProperty, 0d, 1d, cancel.Token, duration, delay);
            if (CanSlide(item))
            {
                _ = Run(item, TranslateTransform.YProperty, dy, 0d, cancel.Token, duration, delay);
            }
        }
    }

    /// <summary>Fades <paramref name="target"/> in while it grows from <paramref name="fromWidth"/> to its own width.</summary>
    public static void Grow(Layoutable target, double fromWidth)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (double.IsNaN(target.Width) || Start(target) is not { } cancel)
        {
            return;
        }
        _ = Run(target, Visual.OpacityProperty, 0d, 1d, cancel.Token);
        _ = Run(target, Layoutable.WidthProperty, Math.Min(fromWidth, target.Width), target.Width, cancel.Token);
    }

    /// <summary>
    /// Menus, context menus, drop-down panels and tooltips just fade in (W-142; they grew from 97 % before, which jerked):
    /// each opens in a popup window made for that opening. Their content is hidden as soon as it is given to the popup,
    /// before the popup's first frame, and the fade starts once their frosted glass is made (<see cref="PopupGlass"/>,
    /// queued before it), so the work of the glass never eats its first frames. The fade sets the opacity itself on each
    /// frame: an animation started from hidden content showed it whole for a frame first (cleared, then animated from
    /// the next frame on), which looked like opening, closing and opening again (owner, 2026-12-12).
    /// </summary>
    public static void InstallPopups()
    {
        // A new popup window may draw its first frame before its Loaded (rendering goes first): hidden from the start.
        Avalonia.Controls.ContentControl.ContentProperty.Changed.AddClassHandler<Avalonia.Controls.Primitives.PopupRoot>((root, e) =>
        {
            if (e.NewValue is Visual content && Settings.Motion.Enabled)
            {
                content.Opacity = 0;
                if (root.IsLoaded)
                {
                    // Content given to a popup already open: no Loaded comes.
                    FadeIn(root, content);
                }
            }
        });
        Avalonia.Controls.Control.LoadedEvent.AddClassHandler<Avalonia.Controls.Primitives.PopupRoot>((root, _) =>
        {
            if (root.Content is not Visual content)
            {
                return;
            }
            if (!Settings.Motion.Enabled)
            {
                content.Opacity = 1;
                return;
            }
            content.Opacity = 0;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => FadeIn(root, content), Avalonia.Threading.DispatcherPriority.Loaded);
        });
    }

    /// <summary>Fades a popup's content in, evenly (<see cref="JGMotion.FadeEase"/>), from its first frame on.</summary>
    private static void FadeIn(Avalonia.Controls.TopLevel root, Visual content)
    {
        long start = 0;
        void Frame(TimeSpan _)
        {
            if (start == 0)
            {
                start = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            var t = Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds / JGMetrics.FadeDuration, 0, 1);
            content.Opacity = JGMotion.FadeEase.Ease(t);
            if (t < 1 && root.IsVisible)
            {
                root.RequestAnimationFrame(Frame);
            }
            else
            {
                content.Opacity = 1;
            }
        }
        root.RequestAnimationFrame(Frame);
    }

    /// <summary>A token for a new entrance of <paramref name="target"/> (the one running stops); null when nothing moves.</summary>
    private static CancellationTokenSource? Start(Visual target)
    {
        if (Running.TryGetValue(target, out var previous))
        {
            previous.Cancel();
            Running.Remove(target);
        }
        if (!Settings.Motion.Enabled)
        {
            return null;
        }
        var cancel = new CancellationTokenSource();
        Running.Add(target, cancel);
        return cancel;
    }

    /// <summary>
    /// True when the control's transform is a translation for the slide to move; one is set when it has none. A control
    /// with another transform does not slide.
    /// </summary>
    private static bool CanSlide(Visual target)
    {
        if (target.RenderTransform is null)
        {
            target.RenderTransform = new TranslateTransform();
        }
        return target.RenderTransform is TranslateTransform;
    }

    private static Task Run(Animatable target, AvaloniaProperty property, double from, double to, CancellationToken cancellation,
        TimeSpan? duration = null, TimeSpan delay = default, Easing? easing = null) =>
        new Animation
        {
            Duration = duration ?? Duration,
            Delay = delay,
            Easing = easing ?? JGMotion.Ease,
            // While it waits its turn it holds the first frame (hidden), so a wave does not flash in before it rises.
            FillMode = delay > TimeSpan.Zero ? FillMode.Backward : FillMode.None,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(property, from) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(property, to) } },
            },
        }.RunAsync(target, cancellation);
}
