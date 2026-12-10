using System.Runtime.InteropServices;

namespace JGlancer.Mpv;

/// <summary>A small video frame in memory: BGRA, opaque, rows of <see cref="Stride"/> bytes.</summary>
public sealed record MpvFrame(byte[] Pixels, int Width, int Height, int Stride, double Time);

/// <summary>
/// Frames of a video at chosen times, scaled down, in memory (the seek bar's frame preview W-126 and the tile's scrub
/// W-127). A headless mpv of its own, paused, without sound or subtitles, renders through mpv's software render API
/// into a buffer at the size asked for. <see cref="Request"/> seeks; while a seek runs, mpv keeps only the latest, so a
/// fast-moving pointer never queues work. Frames come on a thread of their own (<see cref="FrameReady"/>).
/// </summary>
public sealed class MpvFrameSampler : IDisposable
{
    private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(5);
    private readonly MpvPlayer _player;
    private readonly GCHandle _self;
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _renderer;
    private nint _context;
    private volatile bool _stopping;
    // The size mpv renders (the stored picture) and the turn the frame then gets (W-126: the software renderer does
    // not turn videos filmed upright, so the sampler does).
    private int _width;
    private int _height;
    private int _stride;
    private int _rotation;
    private unsafe byte* _buffer;
    private byte[]? _last;
    private int _drawsFirst;

    private unsafe MpvFrameSampler()
    {
        _player = new MpvPlayer(
        [
            ("ao", "null"), ("aid", "no"), ("sid", "no"), ("sub-auto", "no"), ("vo", "libmpv"), ("osd-level", "0"),
            // Small frames: speed over the last bit of quality (no deblocking, the fast software scaler).
            ("hwdec", "no"), ("vd-lavc-skiploopfilter", "all"), ("sw-fast", "yes"), ("hr-seek-framedrop", "yes"),
        ], withVideo: true);
        _self = GCHandle.Alloc(this);
        var apiType = Marshal.StringToCoTaskMemUTF8("sw");
        try
        {
            var parameters = stackalloc MpvNative.RenderParam[2];
            parameters[0] = new MpvNative.RenderParam { Type = MpvNative.RenderParamApiType, Data = (void*)apiType };
            parameters[1] = default;
            nint context;
            var result = MpvNative.RenderContextCreate(&context, _player.Handle, parameters);
            if (result < 0)
            {
                _self.Free();
                _player.Dispose();
                throw new InvalidOperationException("mpv_render_context_create: " + MpvPlayer.ErrorText(result));
            }
            _context = context;
        }
        finally
        {
            Marshal.FreeCoTaskMem(apiType);
        }
        MpvNative.RenderContextSetUpdateCallback(_context, &OnUpdate, (void*)GCHandle.ToIntPtr(_self));
        _renderer = new Thread(RenderLoop) { IsBackground = true, Name = "mpv frames" };
        _renderer.Start();
    }

    /// <summary>A frame was drawn (the sampler's own thread).</summary>
    public event Action<MpvFrame>? FrameReady;

    /// <summary>The video's length in seconds.</summary>
    public double Duration { get; private set; }

    /// <summary>The size frames come in (upright).</summary>
    public (int Width, int Height) FrameSize => _rotation is 90 or 270 ? (_height, _width) : (_width, _height);

    /// <summary>
    /// Opens <paramref name="path"/> for frames that fit <paramref name="maxWidth"/> × <paramref name="maxHeight"/>
    /// (the video's shape kept); null when it has no video or cannot be opened.
    /// </summary>
    public static async Task<MpvFrameSampler?> OpenAsync(string path, int maxWidth, int maxHeight, CancellationToken cancellation)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWidth, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxHeight, 2);
        var sampler = await Task.Run(() => new MpvFrameSampler(), cancellation).ConfigureAwait(false);
        var sized = new TaskCompletionSource<(int Width, int Height)?>(TaskCreationOptions.RunContinuationsAsynchronously);
        sampler._player.VideoSizeChanged += (width, height) =>
        {
            if (width > 0 && height > 0)
            {
                sized.TrySetResult((width, height));
            }
        };
        sampler._player.Ended += _ => sized.TrySetResult(null);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(OpenLimit);
        using (limit.Token.Register(() => sized.TrySetResult(null)))
        {
            sampler._player.Load(path, paused: true);
            if (await sized.Task.ConfigureAwait(false) is not { } size || cancellation.IsCancellationRequested)
            {
                sampler.Dispose();
                return null;
            }
            sampler.Prepare(size.Width, size.Height, maxWidth, maxHeight);
            return sampler;
        }
    }

    /// <summary>
    /// Asks for the frame at <paramref name="seconds"/>: the keyframe before it (fast, while the pointer moves), or
    /// <paramref name="exact"/>ly that frame (when it rests).
    /// </summary>
    public void Request(double seconds, bool exact)
    {
        if (!_stopping)
        {
            _player.Seek(Math.Clamp(seconds, 0, Math.Max(0, Duration)), exact);
        }
    }

    private unsafe void Prepare(int videoWidth, int videoHeight, int maxWidth, int maxHeight)
    {
        Duration = _player.Duration ?? 0;
        _rotation = int.TryParse(_player.GetString("video-params/rotate"), out var degrees) ? (degrees % 360 + 360) % 360 : 0;
        var (uprightWidth, uprightHeight) = _rotation is 90 or 270 ? (videoHeight, videoWidth) : (videoWidth, videoHeight);
        var scale = Math.Min(1, Math.Min(maxWidth / (double)uprightWidth, maxHeight / (double)uprightHeight));
        _width = Math.Max(2, (int)Math.Round(videoWidth * scale));
        _height = Math.Max(2, (int)Math.Round(videoHeight * scale));
        // Rows and buffer on 64 bytes, as mpv's fast paths want.
        _stride = (_width * 4 + 63) / 64 * 64;
        _buffer = (byte*)NativeMemory.AlignedAlloc((nuint)(_stride * _height), 64);
        // The first frame came before the size was known: it is drawn now, whatever mpv's update says.
        Volatile.Write(ref _drawsFirst, 1);
        _wake.Set();
    }

    private unsafe void RenderLoop()
    {
        while (true)
        {
            _wake.WaitOne();
            if (_stopping)
            {
                return;
            }
            if (_buffer is null)
            {
                continue;
            }
            var fresh = (MpvNative.RenderContextUpdate(_context) & MpvNative.RenderUpdateFrame) != 0;
            if (!fresh && Interlocked.Exchange(ref _drawsFirst, 0) == 0)
            {
                continue;
            }
            if (Render() is { } frame)
            {
                FrameReady?.Invoke(frame);
            }
        }
    }

    private unsafe MpvFrame? Render()
    {
        var size = stackalloc int[2] { _width, _height };
        var format = stackalloc byte[] { (byte)'b', (byte)'g', (byte)'r', (byte)'0', 0 };
        var stride = (nuint)_stride;
        var parameters = stackalloc MpvNative.RenderParam[5];
        parameters[0] = new MpvNative.RenderParam { Type = MpvNative.RenderParamSwSize, Data = size };
        parameters[1] = new MpvNative.RenderParam { Type = MpvNative.RenderParamSwFormat, Data = format };
        parameters[2] = new MpvNative.RenderParam { Type = MpvNative.RenderParamSwStride, Data = &stride };
        parameters[3] = new MpvNative.RenderParam { Type = MpvNative.RenderParamSwPointer, Data = _buffer };
        parameters[4] = default;
        if (MpvNative.RenderContextRender(_context, parameters) < 0)
        {
            return null;
        }
        var (width, height) = FrameSize;
        var pixels = new byte[width * height * 4];
        Upright(new ReadOnlySpan<byte>(_buffer, _stride * _height), _width, _height, _stride, _rotation, pixels);
        // mpv also redraws the same frame (and, while a seek runs, the last one under the new time): only a new picture counts.
        if (_last is { } last && last.AsSpan().SequenceEqual(pixels))
        {
            return null;
        }
        _last = pixels;
        return new MpvFrame(pixels, width, height, width * 4, _player.Position ?? 0);
    }

    /// <summary>
    /// Copies a "bgr0" picture of <paramref name="width"/> × <paramref name="height"/> into <paramref name="target"/>
    /// turned <paramref name="rotation"/> degrees clockwise, opaque (the fourth byte of "bgr0" is undefined).
    /// </summary>
    internal static void Upright(ReadOnlySpan<byte> source, int width, int height, int stride, int rotation, Span<byte> target)
    {
        var turned = rotation is 90 or 270;
        var targetWidth = turned ? height : width;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (tx, ty) = rotation switch
                {
                    90 => (height - 1 - y, x),
                    180 => (width - 1 - x, height - 1 - y),
                    270 => (y, width - 1 - x),
                    _ => (x, y),
                };
                var from = y * stride + x * 4;
                var to = (ty * targetWidth + tx) * 4;
                target[to] = source[from];
                target[to + 1] = source[from + 1];
                target[to + 2] = source[from + 2];
                target[to + 3] = 255;
            }
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnUpdate(void* context)
    {
        // An mpv thread: no mpv calls here, only a wake-up for the render thread.
        if (GCHandle.FromIntPtr((nint)context).Target is MpvFrameSampler self && !self._stopping)
        {
            self._wake.Set();
        }
    }

    public unsafe void Dispose()
    {
        if (_stopping)
        {
            return;
        }
        _stopping = true;
        _wake.Set();
        _renderer.Join();
        // The render context goes before the player (render.h).
        MpvNative.RenderContextFree(_context);
        _context = 0;
        _player.Dispose();
        _self.Free();
        _wake.Dispose();
        if (_buffer is not null)
        {
            NativeMemory.AlignedFree(_buffer);
            _buffer = null;
        }
    }
}
