using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using JGlancer.App.Viewer.Media.Lyrics;
using JGlancer.Core.Localization;
using JGlancer.Core.Lyrics;
using JGlancer.Core.Model;
using JGlancer.Core.Playback;
using JGlancer.Design;

namespace JGlancer.App.Viewer.Media;

/// <summary>
/// The song's text in the audio player (W-137). L or the button beside Key and Tempo shows it: the cover and its
/// title glide to the left and shrink while the text column fades in from the right (in a narrow window the cover
/// fades away and the text takes the middle); the choice is remembered. The text is looked for once the player has
/// opened the song (its tags and length known), again for every song; a known answer shows at once.
/// </summary>
internal sealed partial class MediaViewerView
{
    private LyricsPane _lyricsPane = null!;

    /// <summary>Holds the text pane over the window's rows; in perspective its mask fades the text where the flat text fades.</summary>
    private Panel _lyricsHost = null!;
    private double _lyricsMode;
    private double _lyricsModeFrom;
    private double _lyricsModeTo;
    private long _lyricsModeStart;
    private bool _lyricsFrameRequested;
    private string? _lyricsFor;
    private string? _lyricsWaitingFor;
    private CancellationTokenSource? _lyricsSearch;

    private static bool LyricsChosen => Settings.SettingsStore.Current.Settings.ShowsLyrics;

    private void SetUpLyrics()
    {
        _lyricsPane = new LyricsPane
        {
            IsVisible = false,
            Opacity = 0,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            RenderTransformOrigin = RelativePoint.TopLeft,
            RenderTransform = new MatrixTransform(),
        };
        // Over the whole window's height and under the top bar: in perspective the text runs up to the window's top.
        _lyricsHost = new Panel { Children = { _lyricsPane } };
        Grid.SetRowSpan(_lyricsHost, 2);
        Chrome.Children.Insert(0, _lyricsHost);
        _lyricsPane.View.RenderTransformOrigin = RelativePoint.TopLeft;
        _lyricsPane.View.RenderTransform = new MatrixTransform();
        StageHost.RenderTransformOrigin = RelativePoint.TopLeft;
        StageHost.RenderTransform = new MatrixTransform();
        _lyricsPane.View.LineChosen += seconds => _model?.Playback.Seek(seconds, exact: true);
        // Allowed: the settings change looks again (OnLyricsSettingsChanged); not now: the hint about .lrc files shows.
        _lyricsPane.ConsentAnswered += allowed =>
        {
            Settings.SettingsStore.Current.Update(s => s with { LyricsOnline = allowed });
            if (!allowed)
            {
                SearchLyricsAgain();
            }
        };
        _lyricsPane.RetryRequested += SearchLyricsAgain;
        LyricsButton.Click += (_, _) => ToggleLyrics();
        var label = L.T("Song Text");
        ToolTip.SetTip(LyricsButton, $"{label} (L)");
        // Where the text came from shows in the button's tooltip, not under the text.
        _lyricsPane.CreditChanged += () => ToolTip.SetTip(LyricsButton,
            _lyricsPane.Credit is { } credit ? $"{label} (L)\n{credit}" : $"{label} (L)");
        Avalonia.Automation.AutomationProperties.SetName(LyricsButton, label);
        Chrome.SizeChanged += (_, _) => ApplyLyricsLayout();
    }

    /// <summary>Shows or hides the song's text (L).</summary>
    public void ToggleLyrics()
    {
        if (_model is { Kind: MediaKind.Audio })
        {
            Settings.SettingsStore.Current.Update(s => s with { ShowsLyrics = !s.ShowsLyrics });
        }
    }

    /// <summary>Settings changed: the text shown or hidden, or lrclib.net allowed or not.</summary>
    private void OnLyricsSettingsChanged(Core.Settings.AppSettings old, Core.Settings.AppSettings now)
    {
        if (old.ShowsLyrics != now.ShowsLyrics)
        {
            UpdateLyrics();
        }
        if (old.LyricsOnline != now.LyricsOnline && now.LyricsOnline == true)
        {
            SearchLyricsAgain();
        }
    }

    private bool IsAudioShown => _model is { Kind: MediaKind.Audio, IsFailed: false };

    private void SearchLyricsAgain()
    {
        _lyricsFor = null;
        _lyricsWaitingFor = null;
        UpdateLyrics();
    }

    /// <summary>The button, the mode, and the text of the song shown (looked for when it is new).</summary>
    private void UpdateLyrics()
    {
        var audio = _model?.Kind == MediaKind.Audio;
        LyricsButton.IsVisible = audio;
        LyricsButton.Classes.Set("on", audio && LyricsChosen);
        var wanted = LyricsChosen && IsAudioShown;
        if (wanted != (_lyricsModeTo > 0))
        {
            AnimateLyricsMode(wanted);
        }
        if (!wanted || _model is not { Current: { } item } model)
        {
            return;
        }
        var playback = model.Playback;
        _lyricsPane.View.Duration = playback.Duration;
        if (item.Path == _lyricsFor)
        {
            return;
        }
        if (LyricsFinder.Remembered(item.Path) is { } known)
        {
            _lyricsSearch?.Cancel();
            _lyricsFor = item.Path;
            _lyricsPane.Show(known);
            ReportLyricsTime();
            return;
        }
        // The query needs the song's tags and length, known once the player opened it (the library may know the length
        // sooner; the tags are read when the file opens).
        if (playback.Status == PlaybackStatus.Loading || (playback.Duration is null && playback.Status != PlaybackStatus.Failed))
        {
            if (_lyricsWaitingFor != item.Path)
            {
                _lyricsWaitingFor = item.Path;
                _lyricsSearch?.Cancel();
                _lyricsPane.ShowSearching();
            }
            return;
        }
        _lyricsFor = item.Path;
        _ = SearchLyricsAsync(model, item);
    }

    private async Task SearchLyricsAsync(MediaViewerModel model, PlaybackItem item)
    {
        _lyricsSearch?.Cancel();
        var cancel = new CancellationTokenSource();
        _lyricsSearch = cancel;
        var playback = model.Playback;
        var song = new SongInfo(playback.Title, playback.Artist, playback.Album, playback.Duration);
        if (_lyricsWaitingFor != item.Path)
        {
            _lyricsPane.ShowSearching();
        }
        _lyricsWaitingFor = null;
        try
        {
            var result = await LyricsFinder.FindAsync(item.Path, song, Settings.SettingsStore.Current.Settings.LyricsOnline, cancel.Token);
            if (cancel.IsCancellationRequested || !ReferenceEquals(_model, model) || model.Current?.Path != item.Path)
            {
                return;
            }
            _lyricsPane.View.Duration = playback.Duration;
            _lyricsPane.Show(result);
            ReportLyricsTime();
        }
        catch (OperationCanceledException)
        {
            // Another song came.
        }
    }

    /// <summary>The player's time to the text while it shows.</summary>
    private void ReportLyricsTime()
    {
        if (_lyricsModeTo > 0 && _model is { } model)
        {
            _lyricsPane.View.Report(model.Playback.CurrentTime, model.Playback.MovingRate);
        }
    }

    // MARK: Mode

    /// <summary>Glides between the cover alone (0) and the cover beside the text (1).</summary>
    private void AnimateLyricsMode(bool show)
    {
        var target = show ? 1.0 : 0.0;
        if (target.Equals(_lyricsModeTo) && (_lyricsFrameRequested || _lyricsMode.Equals(target)))
        {
            return;
        }
        _lyricsModeFrom = _lyricsMode;
        _lyricsModeTo = target;
        _lyricsModeStart = Stopwatch.GetTimestamp();
        if (show)
        {
            // The text starts at the line sung now, not where it was when last shown.
            _lyricsPane.IsVisible = true;
            ReportLyricsTime();
            _lyricsPane.View.Settle();
        }
        if (!Settings.Motion.Enabled || !IsEffectivelyVisible)
        {
            _lyricsMode = target;
            FinishLyricsMode();
            return;
        }
        RequestLyricsFrame();
    }

    private void RequestLyricsFrame()
    {
        if (_lyricsFrameRequested)
        {
            return;
        }
        if (TopLevel.GetTopLevel(this) is not { } top)
        {
            _lyricsMode = _lyricsModeTo;
            FinishLyricsMode();
            return;
        }
        _lyricsFrameRequested = true;
        top.RequestAnimationFrame(_ =>
        {
            _lyricsFrameRequested = false;
            var t = Math.Clamp(Stopwatch.GetElapsedTime(_lyricsModeStart).TotalSeconds / JGMetrics.LyricsModeDuration, 0, 1);
            // Ease in and out: the cover leaves gently and settles gently.
            var eased = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
            _lyricsMode = _lyricsModeFrom + (_lyricsModeTo - _lyricsModeFrom) * eased;
            ApplyLyricsLayout();
            if (t < 1)
            {
                RequestLyricsFrame();
            }
            else
            {
                FinishLyricsMode();
            }
        });
    }

    private void FinishLyricsMode()
    {
        ApplyLyricsLayout();
        _lyricsPane.IsVisible = _lyricsMode > 0;
        if (_lyricsMode > 0)
        {
            ReportLyricsTime();
        }
    }

    /// <summary>The stage and the text column for the mode's progress and the stage area's size.</summary>
    private void ApplyLyricsLayout()
    {
        var width = Chrome.Bounds.Width;
        var rowHeight = StageHost.Bounds.Height;
        if (width <= 0 || rowHeight <= 0)
        {
            return;
        }
        var m = _lyricsMode;
        var narrow = width < JGMetrics.LyricsNarrowWidth;
        // The text's opacity follows the glide in every layout: in on its second half, out on its first.
        var appear = Math.Clamp((m - 0.25) / 0.75, 0, 1);
        _lyricsPane.Opacity = appear * appear * (3 - 2 * appear);
        _lyricsPane.IsHitTestVisible = m > 0.5;
        var (top, bottom) = (JGSpacing.M, rowHeight - JGSpacing.Xxl);
        var perspective = !narrow && PerspectiveChosen;
        SetPerspectiveShown(perspective && (m > 0 || _lyricsModeTo > 0));
        if (perspective)
        {
            ApplyPerspectiveLayout(width, top, bottom, m);
            return;
        }
        ((MatrixTransform)_lyricsPane.View.RenderTransform!).Matrix = Matrix.Identity;
        _lyricsPane.View.Anchor = JGMetrics.LyricsAnchor;
        _lyricsPane.View.AnchorsTop = false;
        _lyricsPane.View.FadesEdges = true;
        _lyricsHost.OpacityMask = null;
        // Flat: the cover glides left, the text beside it, both as large as the window asks (W-145); narrow: the cover
        // fades away and the text takes the middle at today's size.
        var zoom = narrow ? 1 : LyricsZoom(width, rowHeight);
        var stageHeight = AudioStage.Bounds.Height;
        var coverScale = narrow ? 1
            : Math.Min(zoom * JGMetrics.LyricsStageScale, stageHeight > 0 ? (bottom - top) / stageHeight : zoom);
        var scale = 1 + (coverScale - 1) * m;
        var shift = narrow ? 0 : -width * JGMetrics.LyricsStageShift * m;
        // Scaled about its middle (the transforms work from the top left corner, for the perspective).
        var (cx, cy) = (StageHost.Bounds.Width / 2, rowHeight / 2);
        SetStageTransform(Projection.Translation(-cx, -cy) * Projection.Scale(scale) * Projection.Translation(cx + shift, cy));
        StageHost.Opacity = narrow ? 1 - m : 1;
        StageHost.IsHitTestVisible = !(narrow && m > 0.5);
        var column = Math.Min(JGMetrics.LyricsColumnMaxWidth, width - 2 * JGSpacing.Xl);
        var left = narrow ? Math.Max(JGSpacing.Xl, (width - column) / 2) : width * JGMetrics.LyricsColumnStart;
        PlaceLyricsPane(left, StageHost.Bounds.Y + top, (width - left - JGSpacing.Xl) / zoom, (bottom - top) / zoom);
        ((MatrixTransform)_lyricsPane.RenderTransform!).Matrix =
            Matrix.CreateScale(zoom, zoom) * Matrix.CreateTranslation((1 - m) * JGMetrics.LyricsSlide, 0);
    }
}
