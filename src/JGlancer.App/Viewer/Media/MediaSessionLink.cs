using System.Diagnostics;
using Avalonia.Threading;
using JGlancer.App.Services;
using JGlancer.Core.Model;
using JGlancer.Core.Playback;
using JGlancer.Media.Thumbnails;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Viewer.Media;

/// <summary>
/// The song that plays, in Windows' media controls (W-130): the volume flyout, the lock screen and the taskbar widgets
/// that list what plays show its title, artist, album and cover, where it is, and Play/Pause, Next, Previous and a
/// seek bar that control it. Whichever song player started last (the audio player, the mini player, a preview) is
/// shown until it closes; a video starting pauses it and the controls say so. Videos stay out.
/// The session is made when the first song plays, so a launch that plays nothing costs nothing; developer runs
/// and tests (silent players) never make one.
/// </summary>
internal sealed class MediaSessionLink : IDisposable
{
    /// <summary>Where Windows thinks the song is may drift this far (seconds) before it is told again.</summary>
    private const double Drift = 1;

    private readonly AppServices _services;
    private MediaSession? _session;
    private MediaPlayback? _playback;
    private MediaSessionSong? _shown;
    private PlaybackItem? _coverItem;
    private byte[]? _cover;
    private CancellationTokenSource? _coverLoad;
    private (MediaSessionStatus Status, double Position, double Duration, double Rate, long Stamp)? _reported;

    public MediaSessionLink(AppServices services)
    {
        _services = services;
        MediaPlayback.AnyStarted += Follow;
    }

    private void Follow(MediaPlayback playback)
    {
        if (playback.Kind != MediaKind.Audio || ReferenceEquals(playback, _playback) || Mpv.MpvPlayer.IsSilent)
        {
            return;
        }
        if (_session is null)
        {
            // Returns at once: Windows opens the controls on the session's own thread (W-136).
            _session = MediaSession.Create();
            _session.ButtonPressed += button => Dispatcher.UIThread.Post(() => Press(button));
            _session.SeekRequested += seconds => Dispatcher.UIThread.Post(() => _playback?.Seek(seconds, exact: true));
        }
        Unfollow();
        _playback = playback;
        playback.Changed += OnChanged;
        playback.TimeChanged += OnTime;
        playback.Closed += OnClosed;
        Update();
    }

    private void Unfollow()
    {
        if (_playback is { } old)
        {
            old.Changed -= OnChanged;
            old.TimeChanged -= OnTime;
            old.Closed -= OnClosed;
        }
        _playback = null;
        _shown = null;
        _reported = null;
    }

    private void OnChanged(object? sender, EventArgs e) => Update();

    private void OnClosed(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, _playback))
        {
            Unfollow();
            _coverLoad?.Cancel();
            (_coverItem, _cover) = (null, null);
            _session?.Hide();
        }
    }

    private void Update()
    {
        if (_playback is not { } playback || _session is not { } session)
        {
            return;
        }
        // A stopped player (a preview closed) is no song any more.
        if (playback.Queue.Current is not { } item || playback.IsStopped)
        {
            if (_shown is not null)
            {
                _shown = null;
                _reported = null;
                session.Hide();
            }
            return;
        }
        if (!ReferenceEquals(item, _coverItem))
        {
            _coverItem = item;
            _cover = null;
            _ = LoadCoverAsync(item);
        }
        // Previous always does something: back to the start, or the song before in the first seconds.
        var song = new MediaSessionSong(
            string.IsNullOrWhiteSpace(playback.Title) ? Path.GetFileNameWithoutExtension(item.Path) : playback.Title,
            playback.Artist, playback.Album, _cover, HasPrevious: true, playback.Queue.HasNext);
        if (_shown is null || !SameSong(_shown, song))
        {
            _shown = song;
            _reported = null;
            session.Show(song);
        }
        Report(playback, playback.CurrentTime);
    }

    private static bool SameSong(MediaSessionSong a, MediaSessionSong b) =>
        a.Title == b.Title && a.Artist == b.Artist && a.Album == b.Album && ReferenceEquals(a.Cover, b.Cover) && a.HasNext == b.HasNext;

    private void OnTime(object? sender, double seconds)
    {
        if (_playback is { } playback && ReferenceEquals(sender, playback))
        {
            Report(playback, seconds);
        }
    }

    /// <summary>Tells Windows what the song does when that changed, or when Windows' own reckoning drifted (a seek).</summary>
    private void Report(MediaPlayback playback, double position)
    {
        if (_session is not { } session || _shown is null)
        {
            return;
        }
        var status = playback.Status switch
        {
            PlaybackStatus.Loading => MediaSessionStatus.Changing,
            PlaybackStatus.Failed or PlaybackStatus.Idle => MediaSessionStatus.Stopped,
            _ => playback.IsPlaying ? MediaSessionStatus.Playing : MediaSessionStatus.Paused,
        };
        var duration = playback.Duration ?? 0;
        var now = Stopwatch.GetTimestamp();
        if (_reported is { } last && last.Status == status && last.Duration.Equals(duration) && last.Rate.Equals(playback.Rate))
        {
            var expected = last.Position + (status == MediaSessionStatus.Playing ? Stopwatch.GetElapsedTime(last.Stamp, now).TotalSeconds * last.Rate : 0);
            if (Math.Abs(position - expected) < Drift)
            {
                return;
            }
        }
        _reported = (status, position, duration, playback.Rate, now);
        session.SetState(status, position, duration, playback.Rate);
    }

    private void Press(MediaSessionButton button)
    {
        if (_playback is not { } playback)
        {
            return;
        }
        switch (button)
        {
            case MediaSessionButton.Play:
                playback.Play();
                break;
            case MediaSessionButton.Pause:
            case MediaSessionButton.Stop:
                playback.Pause();
                break;
            case MediaSessionButton.Next:
                if (playback.Queue.HasNext)
                {
                    playback.Next();
                }
                break;
            case MediaSessionButton.Previous:
                playback.Previous();
                break;
        }
    }

    /// <summary>The song's cover (its embedded picture, as the players show it) as a PNG for Windows.</summary>
    private async Task LoadCoverAsync(PlaybackItem item)
    {
        _coverLoad?.Cancel();
        var cancel = new CancellationTokenSource();
        _coverLoad = cancel;
        try
        {
            var image = await _services.Thumbnails.GetAsync(MediaViewerModel.Thumbnail(item, ThumbnailBucket.Medium), ThumbnailPriority.Visible, cancel.Token);
            if (image is null || cancel.IsCancellationRequested)
            {
                return;
            }
            var png = await Task.Run(() =>
            {
                using var bitmap = Library.ThumbnailCache.ToBitmap(image);
                using var stream = new MemoryStream();
                bitmap.Save(stream, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                return stream.ToArray();
            }, cancel.Token);
            if (!cancel.IsCancellationRequested && ReferenceEquals(item, _coverItem))
            {
                _cover = png;
                Update();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        MediaPlayback.AnyStarted -= Follow;
        _coverLoad?.Cancel();
        Unfollow();
        _session?.Dispose();
        _session = null;
    }
}
