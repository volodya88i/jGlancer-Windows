using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using JGlancer.App.Settings;
using JGlancer.Core.Model;
using JGlancer.Design;
using JGlancer.Mpv;

namespace JGlancer.App.Viewer.Media;

/// <summary>
/// The frame over the seek bar (W-126): while the pointer rests on a video's seek bar, a small card above it shows the
/// frame at that time and the time. A frame reader of its own (<see cref="MpvFrameSampler"/>) opens on the first hover
/// and shows the keyframe before the time while the pointer moves, the exact frame once it rests; it closes a moment
/// after the pointer left, so the file is held only then. The card is drawn over the player (a layer added to
/// <c>host</c>), not in a window of its own. It lives as long as the player; a seek bar taken out of the window lets go.
/// </summary>
internal sealed class ScrubFramePreview
{
    private readonly JGScrubber _scrubber;
    private readonly Canvas _layer = new() { IsHitTestVisible = false };
    private readonly Border _card;
    private readonly Image _image = new() { Stretch = Stretch.Fill, IsVisible = false };
    private readonly TextBlock _time;
    private readonly DispatcherTimer _exact = new() { Interval = TimeSpan.FromSeconds(JGMetrics.ScrubFrameExactDelay) };
    private readonly DispatcherTimer _release = new() { Interval = TimeSpan.FromSeconds(JGMetrics.ScrubFrameKeepOpen) };
    private string? _path;
    private string? _unreadable;
    private MpvFrameSampler? _sampler;
    private CancellationTokenSource? _opening;
    private WriteableBitmap? _bitmap;
    private MpvFrame? _pending;
    private double _wanted;

    public ScrubFramePreview(JGScrubber scrubber, Panel host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _scrubber = scrubber;
        RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.HighQuality);
        _time = SettingsUi.Text("", "mono", JGColor.TextPrimary);
        _time.HorizontalAlignment = HorizontalAlignment.Center;
        _card = new Border
        {
            IsVisible = false,
            MinWidth = 0,
            Padding = new Thickness(JGSpacing.Xxs),
            Child = new StackPanel
            {
                Spacing = JGSpacing.Xxs,
                Children =
                {
                    new Border { CornerRadius = new CornerRadius(JGMetrics.RadiusSmall), ClipToBounds = true, Child = _image },
                    _time,
                },
            },
        };
        if (Application.Current?.TryFindResource("JG.menuPopup", out var theme) == true && theme is ControlTheme popup)
        {
            _card.Theme = popup;
            _card.MinWidth = 0;
        }
        _layer.Children.Add(_card);
        if (host is Grid grid)
        {
            Grid.SetRowSpan(_layer, Math.Max(1, grid.RowDefinitions.Count));
            Grid.SetColumnSpan(_layer, Math.Max(1, grid.ColumnDefinitions.Count));
        }
        host.Children.Add(_layer);
        _exact.Tick += (_, _) =>
        {
            _exact.Stop();
            Ask(exact: true);
        };
        _release.Tick += (_, _) =>
        {
            _release.Stop();
            Close();
        };
        scrubber.HoverChanged += OnHoverChanged;
        // Only while shown: a seek bar that left the window lets go of its file and of the list below.
        scrubber.AttachedToVisualTree += (_, _) => FrameReaders.Releasing += Release;
        scrubber.DetachedFromVisualTree += (_, _) =>
        {
            FrameReaders.Releasing -= Release;
            Release();
        };
        if (TopLevel.GetTopLevel(scrubber) is not null)
        {
            FrameReaders.Releasing += Release;
        }
    }

    /// <summary>The video the seek bar belongs to; null (photos, songs, sequences) shows nothing.</summary>
    public string? Path
    {
        get => _path;
        set
        {
            if (string.Equals(value, _path, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            _path = value;
            Close();
            Hide();
        }
    }

    /// <summary>Lets go of the file now (it is about to be moved, renamed or deleted).</summary>
    public void Release()
    {
        Hide();
        Close();
    }

    private void OnHoverChanged(object? sender, EventArgs e)
    {
        if (_scrubber.Hover is not { } hover || _path is null || _path == _unreadable)
        {
            Hide();
            return;
        }
        _release.Stop();
        _wanted = hover.Time;
        _time.Text = DurationFormat.Positional(hover.Time) ?? "";
        _card.IsVisible = true;
        Place();
        Ask(exact: false);
        _exact.Stop();
        _exact.Start();
    }

    /// <summary>Centered over the pointer, kept inside the player.</summary>
    private void Place()
    {
        if (_scrubber.Hover is not { } hover)
        {
            return;
        }
        _card.Measure(Size.Infinity);
        var size = _card.DesiredSize;
        var origin = _scrubber.TranslatePoint(new Point(hover.X, 0), _layer) ?? default;
        var room = Math.Max(JGSpacing.Xs, _layer.Bounds.Width - size.Width - JGSpacing.Xs);
        Canvas.SetLeft(_card, Math.Clamp(origin.X - size.Width / 2, JGSpacing.Xs, room));
        Canvas.SetTop(_card, Math.Max(0, origin.Y - size.Height - JGSpacing.Xs));
    }

    private void Ask(bool exact)
    {
        if (_sampler is { } sampler)
        {
            sampler.Request(_wanted, exact);
        }
        else if (_opening is null && _path is { } path && path != _unreadable)
        {
            _ = OpenAsync(path);
        }
    }

    private async Task OpenAsync(string path)
    {
        using var opening = new CancellationTokenSource();
        _opening = opening;
        var scale = TopLevel.GetTopLevel(_scrubber)?.RenderScaling ?? 1;
        MpvFrameSampler? sampler = null;
        try
        {
            sampler = await MpvFrameSampler.OpenAsync(path, (int)(JGMetrics.ScrubFrameMaxWidth * scale),
                (int)(JGMetrics.ScrubFrameMaxHeight * scale), opening.Token);
        }
        catch (Exception error) when (error is InvalidOperationException or OperationCanceledException or DllNotFoundException)
        {
            sampler = null;
        }
        if (!ReferenceEquals(_opening, opening))
        {
            // Closed or another video meanwhile.
            Discard(sampler);
            return;
        }
        _opening = null;
        if (sampler is null)
        {
            _unreadable = path;
            Hide();
            return;
        }
        _sampler = sampler;
        sampler.FrameReady += OnFrame;
        if (_card.IsVisible)
        {
            sampler.Request(_wanted, exact: !_exact.IsEnabled);
        }
    }

    /// <summary>A frame from the reader's thread: the newest waits for the UI thread, older ones are dropped.</summary>
    private void OnFrame(MpvFrame frame)
    {
        if (Interlocked.Exchange(ref _pending, frame) is null)
        {
            Dispatcher.UIThread.Post(Show);
        }
    }

    private void Show()
    {
        if (Interlocked.Exchange(ref _pending, null) is not { } frame || _sampler is null)
        {
            return;
        }
        var scale = TopLevel.GetTopLevel(_scrubber)?.RenderScaling ?? 1;
        if (_bitmap is not { } bitmap || bitmap.PixelSize.Width != frame.Width || bitmap.PixelSize.Height != frame.Height)
        {
            _bitmap?.Dispose();
            bitmap = new WriteableBitmap(new PixelSize(frame.Width, frame.Height), new Vector(96 * scale, 96 * scale),
                PixelFormat.Bgra8888, AlphaFormat.Opaque);
            _bitmap = bitmap;
            _image.Source = bitmap;
            _image.Width = frame.Width / scale;
            _image.Height = frame.Height / scale;
        }
        using (var locked = bitmap.Lock())
        {
            for (var y = 0; y < frame.Height; y++)
            {
                Marshal.Copy(frame.Pixels, y * frame.Stride, locked.Address + y * locked.RowBytes, frame.Width * 4);
            }
        }
        var appeared = !_image.IsVisible;
        _image.IsVisible = true;
        _image.InvalidateVisual();
        if (appeared)
        {
            Place();
        }
    }

    private void Hide()
    {
        _exact.Stop();
        if (_card.IsVisible)
        {
            _card.IsVisible = false;
            _release.Stop();
            _release.Start();
        }
    }

    /// <summary>Closes the frame reader (on a worker: mpv takes a moment to end) and forgets its frame.</summary>
    private void Close()
    {
        _release.Stop();
        _opening?.Cancel();
        _opening = null;
        if (_sampler is { } sampler)
        {
            sampler.FrameReady -= OnFrame;
            _sampler = null;
            Discard(sampler);
        }
        _pending = null;
        _image.IsVisible = false;
        _image.Source = null;
        _bitmap?.Dispose();
        _bitmap = null;
        if (_path != _unreadable)
        {
            _unreadable = null;
        }
    }

    private static void Discard(MpvFrameSampler? sampler)
    {
        if (sampler is not null)
        {
            _ = Task.Run(sampler.Dispose);
        }
    }
}
