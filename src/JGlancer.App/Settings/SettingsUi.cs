using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using JGlancer.Design;

namespace JGlancer.App.Settings;

/// <summary>
/// The pieces Settings is built from (macOS SettingsGroup, SettingsToggle, segmented pickers): a labelled group, a
/// switch in the app's accent, a segmented choice, text in the design's styles.
/// </summary>
internal static class SettingsUi
{
    public static TextBlock Text(string text, string style = "body", JGColorToken? color = null, bool wraps = false)
    {
        var block = new TextBlock
        {
            Text = text,
            Classes = { style },
            TextWrapping = wraps ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wraps ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        block.Bind(TextBlock.ForegroundProperty, block.GetResourceObservable((color ?? JGColor.TextPrimary).ResourceKey));
        return block;
    }

    /// <summary>A group in a hairline card: its kicker (numbered on the page), then its controls (W-138).</summary>
    public static SettingsGroup Group(string title, params Control[] children)
    {
        var group = new SettingsGroup(title, boxed: true);
        group.Children.AddRange(children);
        return group;
    }

    /// <summary>A group without a card, for controls that are cards themselves (the looks).</summary>
    public static SettingsGroup PlainGroup(string title, params Control[] children)
    {
        var group = new SettingsGroup(title, boxed: false);
        group.Children.AddRange(children);
        return group;
    }

    /// <summary>Numbers the groups of a page from 01, in order, the way fakom numbers its sections.</summary>
    public static void Number(IEnumerable<Control> page)
    {
        var number = 0;
        foreach (var group in page.SelectMany(control => control.GetSelfAndLogicalDescendants().OfType<SettingsGroup>()))
        {
            group.Number = ++number;
        }
    }

    /// <summary>A switch with its label on the left.</summary>
    public static Control Toggle(string title, bool isOn, Action<bool> set)
    {
        var toggle = new ToggleSwitch { IsChecked = isOn, OnContent = null, OffContent = null, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, title);
        toggle.IsCheckedChanged += (_, _) => set(toggle.IsChecked == true);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = JGMetrics.ControlHeight };
        var label = Text(title, wraps: true);
        row.Children.Add(label);
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        return row;
    }

    /// <summary>A setting's name on the left and its control on the right, as the toggles' rows.</summary>
    public static Control Labeled(string title, Control control)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = JGMetrics.ControlHeight };
        row.Children.Add(Text(title, wraps: true));
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        row.Children.Add(control);
        return row;
    }

    /// <summary>
    /// A segmented choice (macOS .segmented picker): the options side by side in a hairline pill, the chosen one on a
    /// filled pill that glides to the next choice (W-138).
    /// </summary>
    public static Control Segmented<T>(string name, IReadOnlyList<(string Label, T Value)> options, T current, Action<T> set)
    {
        var track = new JGSegmentTrack { Key = name };
        var index = 0;
        foreach (var (label, value) in options)
        {
            var button = new Button { Content = label, Classes = { "segment", "slides" } };
            var chosen = EqualityComparer<T>.Default.Equals(value, current);
            button.Classes.Set("on", chosen);
            if (chosen)
            {
                track.ChosenIndex = index;
            }
            AutomationProperties.SetName(button, label);
            var position = index++;
            button.Click += (_, _) =>
            {
                foreach (var other in track.Choices.Children)
                {
                    other.Classes.Set("on", other == button);
                }
                track.ChosenIndex = position;
                set(value);
            };
            track.Choices.Children.Add(button);
        }
        var border = new Border
        {
            Child = track,
            Padding = new Thickness(JGSpacing.Xxs / 2),
            CornerRadius = JGLayout.RadiusSmall,
            BorderThickness = new Thickness(JGMetrics.OutlineWidth),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        border.Bind(Border.BorderBrushProperty, border.GetResourceObservable(JGColor.LineStrong.ResourceKey));
        AutomationProperties.SetName(border, name);
        return border;
    }

    /// <summary>A hairline between rows.</summary>
    public static Border Hairline()
    {
        var line = new Border { Height = JGMetrics.OutlineWidth };
        line.Bind(Border.BackgroundProperty, line.GetResourceObservable(JGColor.LineHair.ResourceKey));
        return line;
    }

    /// <summary>A card with a hairline edge (a kind in Edit With).</summary>
    public static Border Card(Control content)
    {
        var card = new Border
        {
            Child = content,
            Padding = new Thickness(JGSpacing.M),
            CornerRadius = JGLayout.RadiusMedium,
            BorderThickness = new Thickness(JGMetrics.OutlineWidth),
        };
        card.Bind(Border.BackgroundProperty, card.GetResourceObservable(JGColor.BgPanel.ResourceKey));
        card.Bind(Border.BorderBrushProperty, card.GetResourceObservable(JGColor.LineHair.ResourceKey));
        return card;
    }

    public static Button IconButton(string icon, string label, Action click, JGColorToken? color = null)
    {
        var glyph = new JGIcon { Data = icon };
        if (color is { } tint)
        {
            glyph.Bind(JGIcon.ForegroundProperty, glyph.GetResourceObservable(tint.ResourceKey));
        }
        var button = new Button { Content = glyph, Classes = { "icon" }, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(button, label);
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => click();
        return button;
    }
}

/// <summary>
/// A Settings group (W-138): its kicker ("01 — LOOK") over its rows, in a hairline card like fakom's. <see cref="Children"/>
/// are the rows, so a page can add rows after making the group.
/// </summary>
internal sealed class SettingsGroup : Border
{
    private readonly StackPanel _rows = new() { Spacing = JGSpacing.Xs };
    private readonly JGSectionHeader _header;

    public SettingsGroup(string title, bool boxed)
    {
        _header = new JGSectionHeader { Label = title };
        Child = new StackPanel { Spacing = JGSpacing.S, Children = { _header, _rows } };
        if (boxed)
        {
            Padding = JGInsets.SettingsCard;
            CornerRadius = JGLayout.RadiusMedium;
            BorderThickness = JGInsets.Outline;
            this.Bind(BackgroundProperty, this.GetResourceObservable(JGColor.BgPanel.ResourceKey));
            this.Bind(BorderBrushProperty, this.GetResourceObservable(JGColor.LineHair.ResourceKey));
        }
    }

    /// <summary>The group's rows.</summary>
    public Avalonia.Controls.Controls Children => _rows.Children;

    /// <summary>The group's place on its page (see <see cref="SettingsUi.Number"/>).</summary>
    public int Number
    {
        get => _header.Number;
        set => _header.Number = value;
    }
}
