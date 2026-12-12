using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using JGlancer.Core.Playback;
using JGlancer.Design;
using SkiaSharp;

namespace JGlancer.App.Viewer.Media;

/// <summary>
/// The audio player's live backdrop (W-139): large slow waves of noise in the cover's three colors, drawn by a shader
/// on the GPU at a quarter of the window's resolution (the waves are soft) and stretched. The song's lows (0â€“200 Hz,
/// <see cref="BassEnvelope"/>) drive it: their strength speeds the flow up, warps the waves further and brightens
/// them, a kick lifts them for a moment. Brightness is capped so text on it keeps its contrast (dark themes: a glow in
/// the dark; light: pale tints). Frames run only while the song plays and motion is allowed; paused, it holds still.
/// A new cover's colors blend in.
/// </summary>
internal sealed class LiveBackdrop : Control
{
    /// <summary>The shader works at this fraction of the device's pixels on each side.</summary>
    private const float Resolution = 0.25f;

    /// <summary>How fast the waves flow with no bass and how much faster at full bass (shader time per second).</summary>
    private const double Flow = 0.05, FlowPerBass = 0.22;

    /// <summary>How fast the drawn bass follows the song's: up quickly, down slowly (seconds).</summary>
    private const double Attack = 0.06, Release = 0.45;

    /// <summary>
    /// How long the bass takes to come in once the song's lows are read (seconds): they arrive a few seconds into the
    /// song, and a song loud from its first beat jumped from still waves to full ones.
    /// </summary>
    private const double BassFadeIn = 2;

    /// <summary>How long a new cover's colors take to blend in (seconds).</summary>
    private const double PaletteBlend = 1.2;

    private const double MaxLead = 0.25;

    /// <summary>
    /// The least time between two drawn frames is this share of the chosen rate's frame time (Settings → Appearance →
    /// Frame rate, W-144; 30 by default): a little less than a whole frame, so the frames fall on every second, third
    /// or fifth refresh of the screen evenly.
    /// </summary>
    private const double FrameSlack = 0.9;

    private static readonly Lazy<SKRuntimeEffect?> WaveShader = new(Compile);

    private BassEnvelope? _bass;
    private float[] _from = [];
    private float[] _to = [];
    private bool _accentWaves = true;
    private long _paletteAt;
    private long _bassAt;
    private double _anchorTime;
    private long _anchorTicks;
    private double _rate;
    private double _phase;
    private double _level;
    private double _punch;
    private long _lastFrame;
    private long _lastDrawn;
    private bool _frameRequested;
    private double _frameInterval = FrameSlack / 30;

    /// <summary>Frames drawn so far (the developer's `--live-check`).</summary>
    public int FramesDrawn { get; private set; }


    /// <summary>
    /// Without a cover: the app's accent, a neutral gray and the two mixed (owner, 2026-12-12), read from the theme, so
    /// a new accent or theme repaints them.
    /// </summary>
    private float[] AccentPalette()
    {
        var accent = (this.Brush(JGColor.Accent) as ISolidColorBrush)?.Color ?? Color.FromUInt32(JGColor.Accent.Dark);
        var gray = (this.Brush(JGColor.TextSecondary) as ISolidColorBrush)?.Color ?? Color.FromUInt32(JGColor.TextSecondary.Dark);
        static float Mix(byte a, byte b) => (a + b) / 2f / 255f;
        return
        [
            accent.R / 255f, accent.G / 255f, accent.B / 255f,
            gray.R / 255f, gray.G / 255f, gray.B / 255f,
            Mix(accent.R, gray.R), Mix(accent.G, gray.G), Mix(accent.B, gray.B),
        ];
    }

    public LiveBackdrop()
    {
        IsHitTestVisible = false;
        // The theme's base color is read while drawing; the accent's waves follow the accent and the theme.
        ActualThemeVariantChanged += (_, _) => RefreshAccentWaves();
        ResourcesChanged += (_, _) => RefreshAccentWaves();
    }

    private void RefreshAccentWaves()
    {
        if (_accentWaves && PaletteProgress >= 1)
        {
            _from = _to = AccentPalette();
        }
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_to.Length == 0)
        {
            _from = _to = AccentPalette();
        }
    }

    /// <summary>Frames a second to draw at most (0: every refresh of the screen).</summary>
    public int FramesPerSecond
    {
        set => _frameInterval = value > 0 ? FrameSlack / value : 0;
    }

    /// <summary>The song's lows, or null while they are read (the waves drift without bass meanwhile).</summary>
    public void SetBass(BassEnvelope? bass)
    {
        _bass = bass;
        _bassAt = bass is not null && Motion ? Stopwatch.GetTimestamp() : 0;
        InvalidateVisual();
        RequestFrame();
    }

    /// <summary>The cover's colors (0xAARRGGBB), or null for none (the accent's family).</summary>
    public void SetPalette(IReadOnlyList<uint>? colors)
    {
        _accentWaves = colors is not { Count: >= CoverPalette.Count };
        var next = _accentWaves ? AccentPalette() : ToFloats(colors!);
        _from = _to.Length == 0 ? next : CurrentPalette();
        _to = next;
        _paletteAt = Motion ? Stopwatch.GetTimestamp() : 0;
        InvalidateVisual();
        RequestFrame();
    }

    /// <summary>The player's time (seconds) and speed (0 while paused, loading or stopped).</summary>
    public void Report(double time, double rate)
    {
        _anchorTime = time;
        _anchorTicks = Stopwatch.GetTimestamp();
        _rate = double.IsFinite(rate) && rate > 0 ? rate : 0;
        RequestFrame();
    }

    private static bool Motion => Settings.Motion.Enabled;

    private double SongTime => _rate <= 0 ? _anchorTime
        : _anchorTime + Math.Min(Stopwatch.GetElapsedTime(_anchorTicks).TotalSeconds, MaxLead) * _rate;

    private double BassGain => _bassAt == 0 ? 1 : JGMotion.Eased(Math.Clamp(Stopwatch.GetElapsedTime(_bassAt).TotalSeconds / BassFadeIn, 0, 1));

    private double PaletteProgress => _paletteAt == 0 ? 1 : Math.Clamp(Stopwatch.GetElapsedTime(_paletteAt).TotalSeconds / PaletteBlend, 0, 1);

    private float[] CurrentPalette()
    {
        var t = (float)JGMotion.Eased(PaletteProgress);
        var mixed = new float[_to.Length];
        for (var i = 0; i < mixed.Length; i++)
        {
            mixed[i] = _from[i] + (_to[i] - _from[i]) * t;
        }
        return mixed;
    }

    private static float[] ToFloats(IReadOnlyList<uint> colors)
    {
        var floats = new float[CoverPalette.Count * 3];
        for (var i = 0; i < CoverPalette.Count; i++)
        {
            floats[i * 3] = ((colors[i] >> 16) & 0xFF) / 255f;
            floats[i * 3 + 1] = ((colors[i] >> 8) & 0xFF) / 255f;
            floats[i * 3 + 2] = (colors[i] & 0xFF) / 255f;
        }
        return floats;
    }

    /// <summary>Asks for the next frame tick (state moves on every tick; it is drawn at most at the chosen rate, <see cref="FramesPerSecond"/>).</summary>
    private void RequestFrame()
    {
        if (_frameRequested || !IsEffectivelyVisible || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }
        _frameRequested = true;
        top.RequestAnimationFrame(_ =>
        {
            _frameRequested = false;
            Frame();
        });
    }

    private void Frame()
    {
        var now = Stopwatch.GetTimestamp();
        var dt = _lastFrame == 0 ? 0 : Math.Clamp(Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds, 0, 0.1);
        _lastFrame = now;
        var playing = _rate > 0 && Motion;
        var (level, punch) = playing && _bass is { } bass ? bass.At(SongTime) : (0, 0);
        var gain = BassGain;
        (level, punch) = (level * gain, punch * gain);
        _level = Follow(_level, level, dt);
        _punch = Follow(_punch, punch, dt);
        if (playing)
        {
            _phase += dt * (Flow + FlowPerBass * _level);
        }
        var settling = _level > 0.002 || _punch > 0.002;
        var more = IsEffectivelyVisible && (playing || PaletteProgress < 1 || (settling && Motion));
        // The last frame of a run is always drawn (it is where the waves come to rest).
        if (!more || Stopwatch.GetElapsedTime(_lastDrawn, now).TotalSeconds >= _frameInterval)
        {
            _lastDrawn = now;
            InvalidateVisual();
        }
        if (more)
        {
            RequestFrame();
        }
        else
        {
            _lastFrame = 0;
        }
    }

    private static double Follow(double shown, double target, double dt)
    {
        var time = target > shown ? Attack : Release;
        return shown + (target - shown) * (1 - Math.Exp(-dt / time));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible)
        {
            _lastFrame = 0;
            RequestFrame();
        }
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Bounds.Width <= 0 || Bounds.Height <= 0 || WaveShader.Value is null)
        {
            return;
        }
        var baseColor = (this.Brush(JGColor.BgBase) as ISolidColorBrush)?.Color ?? Colors.Black;
        var dark = baseColor.R * 0.2126 + baseColor.G * 0.7152 + baseColor.B * 0.0722 < 128;
        var palette = CurrentPalette();
        var uniforms = new Uniforms(
            (float)_phase, (float)_level, (float)_punch, palette,
            [baseColor.R / 255f, baseColor.G / 255f, baseColor.B / 255f], dark ? 1 : 0);
        context.Custom(new Operation(new Rect(Bounds.Size), uniforms));
        FramesDrawn++;
    }

    private sealed record Uniforms(float Time, float Level, float Punch, float[] Palette, float[] Base, float Dark);

    private sealed class Operation(Rect bounds, Uniforms values) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public bool HitTest(Point point) => false;

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Dispose()
        {
        }

        public void Render(ImmediateDrawingContext context)
        {
            using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease();
            if (lease is null || WaveShader.Value is not { } effect)
            {
                return;
            }
            var canvas = lease.SkCanvas;
            var scale = canvas.TotalMatrix.ScaleX;
            var width = Math.Max(1, (int)Math.Ceiling(bounds.Width * scale * Resolution));
            var height = Math.Max(1, (int)Math.Ceiling(bounds.Height * scale * Resolution));
            var target = new SKRect(0, 0, (float)bounds.Width, (float)bounds.Height);
            using var uniforms = new SKRuntimeEffectUniforms(effect)
            {
                ["uSize"] = new[] { (float)width, height },
                ["uTime"] = values.Time,
                ["uLevel"] = values.Level,
                ["uPunch"] = values.Punch,
                ["uC0"] = values.Palette[0..3],
                ["uC1"] = values.Palette[3..6],
                ["uC2"] = values.Palette[6..9],
                ["uBase"] = values.Base,
                ["uDark"] = values.Dark,
            };
            using var shader = effect.ToShader(uniforms);
            using var paint = new SKPaint { Shader = shader };
            // A small picture, stretched smoothly: on the GPU budgeted (its texture goes back to Skia's cache and the next
            // frame's comes from there); without one (the picture a menu's glass is made from, a snapshot) in memory,
            // where the shader at the window's full size took the processor a second and froze the app.
            var info = new SKImageInfo(width, height);
            using var small = lease.GrContext is { } gpu ? SKSurface.Create(gpu, true, info) : SKSurface.Create(info);
            if (small is null)
            {
                return;
            }
            // Only the part being repainted (with a pixel around it for the smooth stretch): when the window redraws a
            // small area over the waves (a playhead, a line of text), the shader runs only there.
            var clip = canvas.LocalClipBounds;
            var (sx, sy) = (width / target.Width, height / target.Height);
            var part = new SKRect(
                MathF.Max(0, MathF.Floor(clip.Left * sx) - 2), MathF.Max(0, MathF.Floor(clip.Top * sy) - 2),
                MathF.Min(width, MathF.Ceiling(clip.Right * sx) + 2), MathF.Min(height, MathF.Ceiling(clip.Bottom * sy) + 2));
            if (part.Width <= 0 || part.Height <= 0)
            {
                return;
            }
            small.Canvas.DrawRect(part, paint);
            using var image = small.Snapshot();
            canvas.DrawImage(image, new SKRect(0, 0, width, height), target, new SKSamplingOptions(SKFilterMode.Linear), null);
        }
    }

    private static SKRuntimeEffect? Compile()
    {
        var effect = SKRuntimeEffect.CreateShader(Shader, out var errors);
        if (effect is null)
        {
            Debug.WriteLine("LiveBackdrop shader: " + errors);
        }
        return effect;
    }

    // Value noise warped by itself (two levels), turned into broad ribbons; colored from the palette, then held to a
    // brightness the theme's text stays readable on.
    private const string Shader = """
        uniform float2 uSize;
        uniform float uTime;
        uniform float uLevel;
        uniform float uPunch;
        uniform float3 uC0;
        uniform float3 uC1;
        uniform float3 uC2;
        uniform float3 uBase;
        uniform float uDark;

        float hash(float2 p) {
            p = fract(p * float2(127.1, 311.7));
            p += dot(p, p + 19.19);
            return fract(p.x * p.y);
        }

        float noise(float2 p) {
            float2 i = floor(p);
            float2 f = fract(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            float a = hash(i);
            float b = hash(i + float2(1.0, 0.0));
            float c = hash(i + float2(0.0, 1.0));
            float d = hash(i + float2(1.0, 1.0));
            return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
        }

        float fbm(float2 p) {
            float v = 0.0;
            float a = 0.5;
            for (int k = 0; k < 4; k++) {
                v += a * noise(p);
                p = p * 2.02 + float2(3.1, 1.7);
                a *= 0.5;
            }
            return v;
        }

        float luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

        half4 main(float2 xy) {
            float2 p = xy / uSize.y * 1.15;
            float t = uTime;
            float warp = 2.4 + 1.6 * uLevel;
            float2 q = float2(fbm(p + float2(0.0, 0.31 * t)), fbm(p + float2(5.2, -0.23 * t)));
            float2 r = float2(fbm(p + warp * q + float2(1.7, 9.2) + 0.17 * t), fbm(p + warp * q + float2(8.3, 2.8) - 0.13 * t));
            float f = fbm(p + 2.0 * r);
            float ribbon = 0.5 + 0.5 * sin(6.2832 * (f * 1.4 + 0.08 * t));
            float3 c = mix(uC0, uC1, smoothstep(0.25, 0.75, f));
            c = mix(c, uC2, smoothstep(0.3, 0.9, length(r) * ribbon));
            float shape = clamp(f * f * 1.6 + 0.35 * ribbon * length(q), 0.0, 1.0);
            shape = mix(shape, 1.0, 0.25 * uPunch);
            float2 m = xy / uSize - 0.5;
            float fade = smoothstep(0.85, 0.15, length(m * float2(0.9, 1.15)));
            float3 base = pow(uBase, float3(2.2));
            float3 lin = pow(c, float3(2.2));
            float lum = luma(lin);
            float3 outLin;
            if (uDark > 0.5) {
                float cap = 0.03 + 0.02 * uLevel + 0.015 * uPunch;
                float aim = cap * mix(0.12, 1.0, shape) * mix(0.35, 1.0, fade);
                float3 tinted = lum > 0.0005 ? lin * (aim / lum) : float3(aim);
                outLin = max(base, min(tinted, float3(0.35)));
            } else {
                float floorL = 0.72 - 0.06 * uLevel - 0.05 * uPunch;
                outLin = mix(base, lin, 0.55 * shape * fade);
                float l2 = luma(outLin);
                if (l2 < floorL) {
                    outLin = mix(outLin, base, clamp((floorL - l2) / max(luma(base) - l2, 0.0001), 0.0, 1.0));
                }
            }
            return half4(half3(pow(clamp(outLin, 0.0, 1.0), float3(1.0 / 2.2))), 1.0);
        }
        """;
}
