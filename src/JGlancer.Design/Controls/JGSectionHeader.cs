using System.Globalization;
using Avalonia;
using Avalonia.Controls;

namespace JGlancer.Design;

/// <summary>
/// A section label such as FOLDERS or PREVIEW (DESIGN.md §6): the <c>label</c> style (mono, wide, W-138) in
/// <c>text.tertiary</c>, shown in capitals. Uppercasing is a display transform of the localized text, using the UI culture
/// so Russian stays correct. With a <see cref="Number"/> it reads like the fakom kickers: "01 — LOOK".
/// </summary>
public sealed class JGSectionHeader : TextBlock
{
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<JGSectionHeader, string?>(nameof(Label));

    public static readonly StyledProperty<int> NumberProperty =
        AvaloniaProperty.Register<JGSectionHeader, int>(nameof(Number));

    public JGSectionHeader()
    {
        Classes.Add(JGTypeScale.Label.ClassName);
        Classes.Add("section");
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>The section's place on its page, from 1; 0 for none.</summary>
    public int Number
    {
        get => GetValue(NumberProperty);
        set => SetValue(NumberProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelProperty || change.Property == NumberProperty)
        {
            var label = Label?.ToUpper(CultureInfo.CurrentUICulture);
            Text = Number > 0 && label is not null ? Number.ToString("00", CultureInfo.InvariantCulture) + " — " + label : label;
        }
    }
}
