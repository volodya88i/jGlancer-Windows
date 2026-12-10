using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using JGlancer.Core.Model;
using JGlancer.Design;
using JGlancer.Mpv;

namespace JGlancer.App.Library.Grid;

/// <summary>
/// Scrubbing a video on its tile (W-127): the pointer resting on a video's tile for a moment opens a frame reader
/// (<see cref="MpvFrameSampler"/>, sized to the tile), and from then the pointer's place across the tile is the place
/// in the video: the tile shows that frame, a line along its bottom edge and the time in its badge. The keyframe
/// before the time while the pointer moves, the exact frame once it rests. Leaving the tile (or pressing a button)
/// brings the thumbnail back and closes the reader at once.
/// </summary>
internal sealed partial class LibraryGrid
{
    private readonly DispatcherTimer _scrubStart = new() { Interval = TimeSpan.FromSeconds(JGMetrics.TileScrubDelay) };
    private readonly DispatcherTimer _scrubExact = new() { Interval = TimeSpan.FromSeconds(JGMetrics.ScrubFrameExactDelay) };
    private long? _scrubId;
    private double _scrubFraction;
    private MpvFrameSampler? _scrubSampler;
    private CancellationTokenSource? _scrubOpening;
    private WriteableBitmap? _scrubBitmap;
    private bool _scrubShown;
    private MpvFrame? _scrubPending;
    private string? _scrubUnreadable;

    private void SetUpScrub()
    {
        _scrubStart.Tick += (_, _) =>
        {
            _scrubStart.Stop();
            if (_scrubId is { } id && _rows.TryGetValue(id, out var asset))
            {
                _ = OpenScrubAsync(asset);
            }
        };
        _scrubExact.Tick += (_, _) =>
        {
            _scrubExact.Stop();
            AskScrubFrame(exact: true);
        };
    }

    /// <summary>The frame being scrubbed on this tile, and where in the video it is (0…1), or null.</summary>
    private (Bitmap Frame, double Fraction, double Seconds)? Scrubbed(long id) =>
        id == _scrubId && _scrubShown && _scrubBitmap is { } frame && _scrubSampler is { } sampler
            ? (frame, _scrubFraction, _scrubFraction * sampler.Duration)
            : null;

    /// <summary>The pointer is over tile <paramref name="index"/> (null: none, or a button is down) at <paramref name="point"/>.</summary>
    private void ScrubAt(int? index, Point point)
    {
        if (index is not { } at || at >= Refs.Count || Refs[at] is not { Kind: MediaKind.Video } item
            || !_rows.TryGetValue(item.Id, out var asset) || asset.Duration is not > 0 || asset.IsCloudOnly
            || asset.Path == _scrubUnreadable || !_drawnFrames.TryGetValue(item.Id, out var frame) || frame.Width <= 0)
        {
            EndScrub();
            return;
        }
        _scrubFraction = Math.Clamp((point.X - frame.X) / frame.Width, 0, 1);
        if (_scrubId != item.Id)
        {
            EndScrub();
            _scrubId = item.Id;
            _scrubStart.Start();
            return;
        }
        if (_scrubSampler is not null)
        {
            AskScrubFrame(exact: false);
            _scrubExact.Stop();
            _scrubExact.Start();
            InvalidateVisual();
        }
    }

    private void AskScrubFrame(bool exact)
    {
        if (_scrubSampler is { } sampler)
        {
            sampler.Request(_scrubFraction * sampler.Duration, exact);
        }
    }

    private async Task OpenScrubAsync(Asset asset)
    {
        using var opening = new CancellationTokenSource();
        _scrubOpening = opening;
        var side = (int)Math.Max(2, _geometry.TileSide * (Avalonia.Controls.TopLevel.GetTopLevel(this)?.RenderScaling ?? 1));
        MpvFrameSampler? sampler;
        try
        {
            sampler = await MpvFrameSampler.OpenAsync(asset.Path, side, side, opening.Token);
        }
        catch (Exception error) when (error is InvalidOperationException or OperationCanceledException or DllNotFoundException)
        {
            sampler = null;
        }
        if (!ReferenceEquals(_scrubOpening, opening) || _scrubId != asset.Id)
        {
            // The pointer moved on meanwhile.
            DiscardScrub(sampler);
            return;
        }
        _scrubOpening = null;
        if (sampler is null)
        {
            _scrubUnreadable = asset.Path;
            return;
        }
        _scrubSampler = sampler;
        sampler.FrameReady += OnScrubFrame;
        AskScrubFrame(exact: true);
    }

    /// <summary>A frame from the reader's thread: the newest waits for the UI thread, older ones are dropped.</summary>
    private void OnScrubFrame(MpvFrame frame)
    {
        if (Interlocked.Exchange(ref _scrubPending, frame) is null)
        {
            Dispatcher.UIThread.Post(ShowScrubFrame);
        }
    }

    private void ShowScrubFrame()
    {
        if (Interlocked.Exchange(ref _scrubPending, null) is not { } frame || _scrubSampler is null)
        {
            return;
        }
        if (_scrubBitmap is not { } bitmap || bitmap.PixelSize.Width != frame.Width || bitmap.PixelSize.Height != frame.Height)
        {
            _scrubBitmap?.Dispose();
            bitmap = new WriteableBitmap(new PixelSize(frame.Width, frame.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
            _scrubBitmap = bitmap;
        }
        using (var locked = bitmap.Lock())
        {
            for (var y = 0; y < frame.Height; y++)
            {
                Marshal.Copy(frame.Pixels, y * frame.Stride, locked.Address + y * locked.RowBytes, frame.Width * 4);
            }
        }
        _scrubShown = true;
        InvalidateVisual();
    }

    /// <summary>The thumbnail comes back; the reader closes (on a worker: mpv takes a moment to end).</summary>
    private void EndScrub()
    {
        _scrubStart.Stop();
        _scrubExact.Stop();
        _scrubOpening?.Cancel();
        _scrubOpening = null;
        if (_scrubSampler is { } sampler)
        {
            sampler.FrameReady -= OnScrubFrame;
            _scrubSampler = null;
            DiscardScrub(sampler);
        }
        _scrubPending = null;
        var shown = _scrubShown;
        _scrubShown = false;
        _scrubId = null;
        if (shown)
        {
            InvalidateVisual();
        }
    }

    private static void DiscardScrub(MpvFrameSampler? sampler)
    {
        if (sampler is not null)
        {
            _ = Task.Run(sampler.Dispose);
        }
    }
}
