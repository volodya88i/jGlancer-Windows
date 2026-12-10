using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using JGlancer.Core.Localization;
using JGlancer.Core.TextRecognition;
using JGlancer.Design;

namespace JGlancer.App.Viewer;

/// <summary>
/// The card of the photo viewer's text mode (W-128), at the top right under the text button: what the mode is doing
/// ("Reading the text…", how to select, why there is no text), Copy (the selection, or all of it), a close button, and
/// a note that unusual fonts and handwriting may be read wrong.
/// </summary>
internal sealed class PhotoTextBar
{
    private readonly TextBlock _status = Line("JG.text.primary");
    private readonly ProgressBar _working = new()
    {
        IsIndeterminate = true,
        Height = JGMetrics.SliderThickness,
        MinHeight = 0,
        MinWidth = 0,
    };
    private readonly Button _copy = Compact();
    private readonly Button _close = Compact();
    private TextSelection? _text;

    public PhotoTextBar()
    {
        var hint = Line("JG.text.tertiary");
        hint.Text = L.T("Windows reads printed text best: unusual fonts, handwriting and small or blurry text may come out wrong.");
        _copy.Click += (_, _) => CopyRequested?.Invoke(this, EventArgs.Empty);
        _close.Content = new JGIcon
        {
            Data = JGGlyphs.X,
            Width = JGMetrics.IconSizeSmall,
            Height = JGMetrics.IconSizeSmall,
        };
        ToolTip.SetTip(_close, L.T("Hide the Text"));
        Avalonia.Automation.AutomationProperties.SetName(_close, L.T("Hide the Text"));
        _close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = JGSpacing.Xxs };
        Grid.SetColumn(_copy, 1);
        Grid.SetColumn(_close, 2);
        top.Children.AddRange([_status, _copy, _close]);
        View = new Border
        {
            Width = JGMetrics.PhotoTextPanelWidth,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(JGSpacing.M),
            IsVisible = false,
            Child = new StackPanel
            {
                Spacing = JGSpacing.Xs,
                Margin = new Thickness(JGSpacing.Xs),
                Children = { top, _working, hint },
            },
        };
        if (Application.Current?.TryFindResource("JG.menuPopup", out var theme) == true && theme is ControlTheme popup)
        {
            View.Theme = popup;
        }
        Avalonia.Automation.AutomationProperties.SetName(View, L.T("Text in the Photo"));
    }

    /// <summary>The card; the viewer places it over the photo.</summary>
    public Border View { get; }

    /// <summary>Copy: the viewer copies the selection, or all the text.</summary>
    public event EventHandler? CopyRequested;

    /// <summary>The close button: the viewer leaves text mode.</summary>
    public event EventHandler? CloseRequested;

    public void ShowReading()
    {
        Follow(null);
        _status.Text = L.T("Reading the text…");
        _working.IsVisible = true;
        _copy.IsVisible = false;
    }

    /// <summary>Text was found: how to select it, and Copy for the selection or all of it.</summary>
    public void ShowText(TextSelection text)
    {
        Follow(text);
        _working.IsVisible = false;
        _copy.IsVisible = true;
        Update();
    }

    /// <summary>No text: why.</summary>
    public void ShowNothing(string why)
    {
        Follow(null);
        _status.Text = why;
        _working.IsVisible = false;
        _copy.IsVisible = false;
    }

    /// <summary>After Copy: "Copied" until the selection changes.</summary>
    public void ShowCopied() => _status.Text = L.T("Copied");

    private void Follow(TextSelection? text)
    {
        if (_text is not null)
        {
            _text.Changed -= OnSelectionChanged;
        }
        _text = text;
        if (_text is not null)
        {
            _text.Changed += OnSelectionChanged;
        }
    }

    private void OnSelectionChanged(object? sender, EventArgs e) => Update();

    private void Update()
    {
        var selected = _text?.HasSelection == true;
        _status.Text = selected ? L.T("Ctrl+C copies what is selected") : L.T("Drag across the text to select it");
        _copy.Content = selected ? L.T("Copy") : L.T("Copy All");
        Avalonia.Automation.AutomationProperties.SetName(_copy, (string)_copy.Content);
    }

    private static TextBlock Line(string brush)
    {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        block.Classes.Add("body");
        block.Bind(Avalonia.Controls.Documents.TextElement.ForegroundProperty, block.GetResourceObservable(brush));
        return block;
    }

    private static Button Compact() => new()
    {
        MinHeight = JGMetrics.ControlHeightCompact,
        Height = JGMetrics.ControlHeightCompact,
        MinWidth = JGMetrics.ControlHeightCompact,
        Padding = new Thickness(JGSpacing.S, 0),
        VerticalAlignment = VerticalAlignment.Top,
    };
}
