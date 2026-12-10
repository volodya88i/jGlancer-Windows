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
/// Short entrances (DESIGN.md §9): what appears fades in over <see cref="JGMetrics.FadeDuration"/> with an ease-out,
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
    /// Menus, context menus, drop-down panels and tooltips fade in: each opens in a popup window made for that opening.
    /// They do not slide, which would cut their edge at the window's border.
    /// </summary>
    public static void InstallPopups() =>
        Avalonia.Controls.Control.LoadedEvent.AddClassHandler<Avalonia.Controls.Primitives.PopupRoot>((root, _) =>
        {
            if (root.Content is Visual content)
            {
                Appear(content);
            }
        });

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

    private static Task Run(Animatable target, AvaloniaProperty property, double from, double to, CancellationToken cancellation) =>
        new Animation
        {
            Duration = Duration,
            Easing = new CubicEaseOut(),
            FillMode = FillMode.None,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(property, from) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(property, to) } },
            },
        }.RunAsync(target, cancellation);
}
