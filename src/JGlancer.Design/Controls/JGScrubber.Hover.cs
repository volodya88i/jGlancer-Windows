using Avalonia.Input;

namespace JGlancer.Design;

/// <summary>The time and x (in the scrubber) under a pointer that rests over it with no button down.</summary>
public readonly record struct JGScrubberHover(double Time, double X);

public sealed partial class JGScrubber
{
    /// <summary>
    /// Where the pointer rests over the strip with no button down (the players show the frame there, W-126); null while
    /// it is elsewhere or drags.
    /// </summary>
    public JGScrubberHover? Hover { get; private set; }

    /// <summary><see cref="Hover"/> changed.</summary>
    public event EventHandler? HoverChanged;

    private void SetHover(JGScrubberHover? hover)
    {
        if (hover == Hover)
        {
            return;
        }
        Hover = hover;
        HoverChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HoverAt(double x) =>
        SetHover(Duration > 0 && Bounds.Width > 0
            ? new JGScrubberHover(Math.Clamp(TimeAt(x), 0, Duration), Math.Clamp(x, 0, Bounds.Width))
            : null);

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHover(null);
    }
}
