using System.Diagnostics;
using Avalonia.Controls;
using JGlancer.Design;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Library.Grid;

/// <summary>
/// Hover fades: the outline and wash under the pointer come and go in <see cref="JGMetrics.FadeDuration"/>, ease-out. A
/// selection made with the mouse (a click, the marquee) fades the same way (W-143); one made with the keys shows at once, so it never trails
/// the keyboard (macOS MAC-033). Only visible tiles fade; frames are
/// requested only while a fade runs, so an idle grid draws nothing. Off when Windows animation effects are off.
/// </summary>
internal sealed partial class LibraryGrid
{
    private readonly Dictionary<long, Fade> _hoverFades = [];
    private readonly Dictionary<long, Fade> _selectionFades = [];

    /// <summary>A click is changing the selection: its own change keeps the running fades (they turn from where they are).</summary>
    private bool _mouseSelecting;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _animating;

    private readonly record struct Fade(double From, double To, double Start);

    private double Now => _clock.Elapsed.TotalSeconds;

    private static double Value(Fade fade, double now)
    {
        var t = Math.Clamp((now - fade.Start) / JGMetrics.FadeDuration, 0, 1);
        var eased = 1 - (1 - t) * (1 - t);
        return fade.From + (fade.To - fade.From) * eased;
    }

    /// <summary>How hovered (0…1) a tile looks now.</summary>
    private double HoverAmount(long id, bool hovered, double now) =>
        _hoverFades.TryGetValue(id, out var fade) ? Value(fade, now) : hovered ? 1 : 0;

    /// <summary>How selected (0…1) a tile looks now.</summary>
    private double SelectionAmount(long id, double now) =>
        _selectionFades.TryGetValue(id, out var fade) ? Value(fade, now) : _model!.Selection.Contains(id) ? 1 : 0;

    /// <summary>The tiles on screen and whether each is selected, before a click changes the selection (null: no fades).</summary>
    private List<(long Id, bool Selected)>? SelectionOnScreen()
    {
        if (_model is null || !Settings.Motion.Enabled)
        {
            return null;
        }
        var refs = Refs;
        var (start, end) = VisibleRange();
        var shown = new List<(long, bool)>(Math.Max(0, end - start));
        for (var index = Math.Max(0, start); index < end && index < refs.Count; index++)
        {
            shown.Add((refs[index].Id, _model.Selection.Contains(refs[index].Id)));
        }
        return shown;
    }

    /// <summary>A fade toward what the selection no longer is (the keys changed it meanwhile) ends at once.</summary>
    private void DropStaleSelectionFades()
    {
        if (_mouseSelecting || _selectionFades.Count == 0 || _model is null)
        {
            return;
        }
        foreach (var (id, fade) in _selectionFades.ToList())
        {
            if (fade.To >= 0.5 != _model.Selection.Contains(id))
            {
                _selectionFades.Remove(id);
            }
        }
    }

    /// <summary>The tiles a click selected or cleared fade from how they looked to how they are.</summary>
    private void FadeSelection(List<(long Id, bool Selected)>? before)
    {
        if (before is null || _model is null)
        {
            return;
        }
        var now = Now;
        var started = false;
        foreach (var (id, was) in before)
        {
            var selected = _model.Selection.Contains(id);
            if (selected != was)
            {
                StartFade(_selectionFades, id, selected ? 1 : 0, now);
                started = true;
            }
        }
        if (started)
        {
            RunFades();
        }
    }

    private static void StartFade(Dictionary<long, Fade> fades, long id, double to, double now)
    {
        var from = fades.TryGetValue(id, out var running) ? Value(running, now) : 1 - to;
        fades[id] = new Fade(from, to, now);
    }

    /// <summary>The tile under the pointer changed: the old one fades out, the new one in.</summary>
    private void FadeHover(int? from, int? to)
    {
        if (!Settings.Motion.Enabled)
        {
            _hoverFades.Clear();
            return;
        }
        var now = Now;
        var refs = Refs;
        if (from is { } old && old < refs.Count)
        {
            StartFade(_hoverFades, refs[old].Id, 0, now);
        }
        if (to is { } next && next < refs.Count)
        {
            StartFade(_hoverFades, refs[next].Id, 1, now);
        }
        RunFades();
    }

    private void RunFades()
    {
        if (_animating || (_hoverFades.Count == 0 && _selectionFades.Count == 0 && !_reflowing && !Waving(Now)))
        {
            return;
        }
        _animating = true;
        InvalidateVisual();
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => Frame());
    }

    private void Frame()
    {
        _animating = false;
        var now = Now;
        Prune(_hoverFades, now);
        Prune(_selectionFades, now);
        EndReflowIfDone(now);
        EndWaveIfDone(now);
        InvalidateVisual();
        RunFades();
    }

    private static void Prune(Dictionary<long, Fade> fades, double now)
    {
        foreach (var (id, fade) in fades.ToList())
        {
            if (now - fade.Start >= JGMetrics.FadeDuration)
            {
                fades.Remove(id);
            }
        }
    }
}
