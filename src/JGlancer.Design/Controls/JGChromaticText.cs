using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace JGlancer.Design;

/// <summary>
/// A title with the fakom logo's chromatic offset (W-138): the text in <c>text.primary</c> over a copy in the accent
/// shifted left and a copy in <c>live</c> shifted right, by <see cref="JGMetrics.ChromaticOffset"/>. Flat copies, no blur
/// or glow. Under Increase Contrast only the text itself shows.
/// </summary>
public sealed class JGChromaticText : Panel
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<JGChromaticText, string?>(nameof(Text));

    private readonly TextBlock _cold = Layer(JGColor.Accent, -JGMetrics.ChromaticOffset);
    private readonly TextBlock _warm = Layer(JGColor.Live, JGMetrics.ChromaticOffset);
    private readonly TextBlock _face = Layer(JGColor.TextPrimary, 0);

    public JGChromaticText()
    {
        Children.Add(_cold);
        Children.Add(_warm);
        Children.Add(_face);
        Style = JGTypeScale.Display.ClassName;
        // Screen readers read the title once, from the panel.
        AutomationProperties.SetAccessibilityView(_cold, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(_warm, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(_face, AccessibilityView.Raw);
    }

    /// <summary>The title.</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>The text style class of the title (<c>display</c> by default).</summary>
    public string Style
    {
        get;
        set
        {
            foreach (var layer in new[] { _cold, _warm, _face })
            {
                layer.Classes.Remove(field ?? "");
                layer.Classes.Add(value);
            }
            field = value;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _cold.IsVisible = _warm.IsVisible = !JGTheme.IsContrastTheme;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            _cold.Text = _warm.Text = _face.Text = Text;
            AutomationProperties.SetName(this, Text ?? "");
        }
    }

    private static TextBlock Layer(JGColorToken color, double offset)
    {
        var layer = new TextBlock { RenderTransform = offset == 0 ? null : new TranslateTransform(offset, 0) };
        layer.Bind(TextBlock.ForegroundProperty, layer.GetResourceObservable(color.ResourceKey));
        return layer;
    }
}
