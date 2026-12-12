using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using JGlancer.Core.Localization;
using JGlancer.Core.Lyrics;
using JGlancer.Design;

namespace JGlancer.App.Viewer.Media.Lyrics;

/// <summary>
/// The text column of the audio player (W-137): the drawn lines, or what stands in their place (looking, nothing found,
/// the question about lrclib.net, lrclib.net unreachable, an instrumental), and a credit for where the text came from.
/// Everything crossfades.
/// </summary>
internal sealed class LyricsPane : Panel
{
    /// <summary>"Looking…" shows only when a search takes longer than this, so a quick one never flashes it.</summary>
    private static readonly TimeSpan SearchingDelay = TimeSpan.FromSeconds(0.35);

    private readonly StackPanel _status = new() { Spacing = JGSpacing.S, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _title = new() { Classes = { "heading" }, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _detail = new() { Classes = { "body" }, TextWrapping = TextWrapping.Wrap, MaxWidth = JGMetrics.ReadableTextWidth };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = JGSpacing.S, Margin = new Thickness(0, JGSpacing.Xs, 0, 0) };
    private readonly Button _primary = new() { Classes = { "primary" } };
    private readonly Button _secondary = new();
    private readonly DispatcherTimer _searching;
    private Action? _onPrimary;
    private Action? _onSecondary;
    private bool _statusShown;

    public LyricsPane()
    {
        View = new LyricsView { Opacity = 0 };
        _actions.Children.Add(_primary);
        _actions.Children.Add(_secondary);
        _status.Children.Add(_title);
        _status.Children.Add(_detail);
        _status.Children.Add(_actions);
        _status.Opacity = 0;
        _status.IsHitTestVisible = false;
        Children.Add(View);
        Children.Add(_status);
        _primary.Click += (_, _) => _onPrimary?.Invoke();
        _secondary.Click += (_, _) => _onSecondary?.Invoke();
        _searching = new DispatcherTimer(SearchingDelay, DispatcherPriority.Normal, (_, _) =>
        {
            _searching!.Stop();
            ShowStatus(L.T("Looking for the text…"), null);
        });
        _searching.Stop();
        ApplyColors();
        ActualThemeVariantChanged += (_, _) => ApplyColors();
    }

    /// <summary>The drawn lines.</summary>
    public LyricsView View { get; }

    /// <summary>Where the text shown came from ("Text from the .lrc file"), or null; the player shows it in a tooltip.</summary>
    public string? Credit { get; private set; }

    /// <summary><see cref="Credit"/> changed.</summary>
    public event Action? CreditChanged;

    /// <summary>The user answered the question about lrclib.net.</summary>
    public event Action<bool>? ConsentAnswered;

    /// <summary>Try Again after lrclib.net could not be reached.</summary>
    public event Action? RetryRequested;

    /// <summary>
    /// A search began: the old text goes, "Looking…" shows if it takes a while. A message shown stays until the answer
    /// (the next song's is mostly the same, "No text for this song": hidden and shown again it blinked on every song).
    /// </summary>
    public void ShowSearching()
    {
        View.Lyrics = null;
        Fade(View, 0);
        SetCredit(null);
        _searching.Stop();
        _searching.Start();
    }

    /// <summary>What a search found.</summary>
    public void Show(LyricsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        _searching.Stop();
        switch (result.State)
        {
            case LyricsState.Found when result.Lyrics is { IsInstrumental: true }:
                ShowText(null, result.Source);
                ShowStatus(L.T("Instrumental"), null);
                break;
            case LyricsState.Found when result.Lyrics is { } lyrics:
                HideStatus();
                ShowText(lyrics, result.Source);
                break;
            case LyricsState.NeedsConsent:
                ShowText(null, null);
                ShowStatus(L.T("Look for song texts online?"),
                    L.T("jGlancer can ask lrclib.net, a free database of song texts. Only the song's title, artist, album and length are sent."),
                    (L.T("Look Online"), () => ConsentAnswered?.Invoke(true)),
                    (L.T("Not Now"), () => ConsentAnswered?.Invoke(false)));
                break;
            case LyricsState.Unreachable:
                ShowText(null, null);
                ShowStatus(L.T("No text for this song"), L.T("lrclib.net could not be reached."), (L.T("Try Again"), () => RetryRequested?.Invoke()));
                break;
            default:
                ShowText(null, null);
                ShowStatus(L.T("No text for this song"),
                    Settings.SettingsStore.Current.Settings.LyricsOnline == true
                        ? L.T("Put a .lrc file of the same name beside the song to show its text.")
                        : L.T("Put a .lrc file of the same name beside the song, or turn on looking online in Settings → Playback."));
                break;
        }
    }

    /// <summary>Nothing: the player shows a video or no song.</summary>
    public void Clear()
    {
        _searching.Stop();
        View.Lyrics = null;
        View.Opacity = 0;
        SetCredit(null);
        _status.Opacity = 0;
        _status.IsHitTestVisible = false;
        _statusShown = false;
    }

    private void ShowText(SongLyrics? lyrics, LyricsSource? source)
    {
        View.Lyrics = lyrics is { Lines.Count: > 0 } ? lyrics : null;
        Fade(View, View.Lyrics is null ? 0 : 1);
        var credit = source switch
        {
            LyricsSource.LrcLib => L.T("Text: lrclib.net"),
            LyricsSource.File => L.T("Text from the .lrc file"),
            LyricsSource.Tags => L.T("Text from the song's tags"),
            _ => null,
        };
        if (lyrics is { IsSynced: false, IsInstrumental: false } && credit is not null)
        {
            credit += " · " + L.T("Not synced");
        }
        SetCredit(credit);
    }

    private void SetCredit(string? credit)
    {
        if (credit != Credit)
        {
            Credit = credit;
            CreditChanged?.Invoke();
        }
    }

    private void ShowStatus(string title, string? detail, params (string Label, Action Run)[] actions)
    {
        _title.Text = title;
        _detail.Text = detail;
        _detail.IsVisible = detail is not null;
        _actions.IsVisible = actions.Length > 0;
        _primary.IsVisible = actions.Length > 0;
        _secondary.IsVisible = actions.Length > 1;
        if (actions.Length > 0)
        {
            (_primary.Content, _onPrimary) = (actions[0].Label, actions[0].Run);
            Avalonia.Automation.AutomationProperties.SetName(_primary, actions[0].Label);
        }
        if (actions.Length > 1)
        {
            (_secondary.Content, _onSecondary) = (actions[1].Label, actions[1].Run);
            Avalonia.Automation.AutomationProperties.SetName(_secondary, actions[1].Label);
        }
        _status.IsHitTestVisible = actions.Length > 0;
        if (_statusShown)
        {
            // Already shown: only its words change.
            return;
        }
        _statusShown = true;
        Fade(_status, 1);
        if (Settings.Motion.Enabled)
        {
            Support.Animate.Appear(_status, dy: JGSpacing.S);
        }
    }

    private void HideStatus()
    {
        _statusShown = false;
        Fade(_status, 0);
        _status.IsHitTestVisible = false;
    }

    private static void Fade(Control control, double opacity)
    {
        if (Settings.Motion.Enabled)
        {
            control.Transitions ??= [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromSeconds(JGMetrics.FadeDuration * 1.5), Easing = new CubicEaseOut() }];
        }
        else
        {
            control.Transitions = null;
        }
        control.Opacity = opacity;
    }

    private void ApplyColors()
    {
        _title.Foreground = this.Brush(JGColor.TextSecondary);
        _detail.Foreground = this.Brush(JGColor.TextTertiary);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        // The status sits where the line sung would, starting where the lines do.
        var top = Math.Max(0, finalSize.Height * View.Anchor - JGMetrics.LyricsLineHeight);
        var left = LyricsView.Inset;
        var width = Math.Max(0, Math.Min(finalSize.Width - 2 * left, JGMetrics.LyricsColumnMaxWidth));
        _status.Arrange(new Rect(left, top, width, Math.Max(0, finalSize.Height - top)));
        return size;
    }
}
