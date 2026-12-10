using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using JGlancer.Core.Localization;
using JGlancer.Design;

namespace JGlancer.App.Support;

/// <summary>Work the window runs in the background with a card of its own: stem splits (W-85), conversions (W-125).</summary>
internal interface IBackgroundJobs
{
    /// <summary>What runs ("Splitting “Song.mp3”…"); null while nothing does.</summary>
    string? Title { get; }

    /// <summary>The file being worked on, in full (the title's tooltip).</summary>
    string? Subject { get; }

    /// <summary>The percent, the time left, what waits.</summary>
    string Detail { get; }

    /// <summary>0…1.</summary>
    double Progress { get; }

    /// <summary>The Stop button's name and tooltip ("Stop Splitting").</summary>
    string StopName { get; }

    void Stop();

    /// <summary>A job started, moved on or ended.</summary>
    event EventHandler? Changed;
}

/// <summary>
/// The card at the bottom of the window while background work runs (W-85, like the card of a folder being added):
/// what is being done, the percent and the time left, what waits, a bar and Stop.
/// </summary>
internal sealed class JobProgressView : Border
{
    private readonly TextBlock _title = new() { Classes = { "body" }, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _detail = new() { Classes = { "mono" } };
    private readonly ProgressBar _bar = new() { Minimum = 0, Maximum = 1, Height = JGMetrics.OutlineWidth * 2, MinHeight = 0 };
    private readonly Button _stop = new() { Classes = { "tertiary" }, Content = L.T("Stop"), VerticalAlignment = VerticalAlignment.Center };
    private IBackgroundJobs? _jobs;

    public JobProgressView()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Bottom;
        Margin = new Thickness(JGSpacing.M, 0, JGSpacing.M, JGSpacing.L + JGMetrics.FooterHeight);
        MinWidth = JGMetrics.DialogWidth;
        MaxWidth = JGMetrics.ReadableTextWidth;
        CornerRadius = new CornerRadius(JGMetrics.RadiusLarge);
        BorderThickness = new Thickness(JGMetrics.OutlineWidth);
        ClipToBounds = true;
        BoxShadow = new BoxShadows(new BoxShadow { Blur = JGMetrics.ToastShadowRadius, Color = Color.FromArgb((byte)(255 * JGMetrics.ToastShadowOpacity), 0, 0, 0) });
        this[!BackgroundProperty] = this.GetResourceObservable(JGColor.BgRaised.ResourceKey).ToBinding();
        this[!BorderBrushProperty] = this.GetResourceObservable(JGColor.LineStrong.ResourceKey).ToBinding();
        _title[!TextBlock.ForegroundProperty] = this.GetResourceObservable(JGColor.TextPrimary.ResourceKey).ToBinding();
        _detail[!TextBlock.ForegroundProperty] = this.GetResourceObservable(JGColor.TextSecondary.ResourceKey).ToBinding();
        _bar[!ProgressBar.ForegroundProperty] = this.GetResourceObservable(JGColor.Accent.ResourceKey).ToBinding();
        _bar[!ProgressBar.BackgroundProperty] = this.GetResourceObservable(JGColor.LineHair.ResourceKey).ToBinding();
        var stop = _stop;
        stop.Click += (_, _) => _jobs?.Stop();
        var grid = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = JGSpacing.S };
        grid.Children.Add(new StackPanel { Spacing = JGSpacing.Xxs, Children = { _title, _detail } });
        Avalonia.Controls.Grid.SetColumn(stop, 1);
        grid.Children.Add(stop);
        Child = new StackPanel { Spacing = JGSpacing.Xs, Margin = new Thickness(JGSpacing.M, JGSpacing.S), Children = { grid, _bar } };
        Support.WindowGlass.Frost(this, JGColor.BgRaised);
        IsVisible = false;
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
    }

    public IBackgroundJobs? Jobs
    {
        get => _jobs;
        set
        {
            if (_jobs is not null)
            {
                _jobs.Changed -= OnChanged;
            }
            _jobs = value;
            if (_jobs is not null)
            {
                _jobs.Changed += OnChanged;
            }
            Update();
        }
    }

    private void OnChanged(object? sender, EventArgs e) => Update();

    private void Update()
    {
        if (_jobs?.Title is not { } title)
        {
            IsVisible = false;
            return;
        }
        IsVisible = true;
        _title.Text = title;
        ToolTip.SetTip(_title, _jobs.Subject);
        AutomationProperties.SetName(this, title);
        AutomationProperties.SetName(_stop, _jobs.StopName);
        ToolTip.SetTip(_stop, _jobs.StopName);
        _detail.Text = _jobs.Detail;
        _bar.Value = _jobs.Progress;
    }
}
