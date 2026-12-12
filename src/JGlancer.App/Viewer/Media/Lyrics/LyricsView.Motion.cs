using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using JGlancer.Core.Lyrics;
using JGlancer.Design;

namespace JGlancer.App.Viewer.Media.Lyrics;

/// <summary>
/// The text's motion (W-137). The song's time runs on between the player's reports, as the scrubber's playhead does.
/// Every slot follows the column's scroll goal on its own critically damped spring; when the goal moves to the next
/// line, the slots below the last one sung start a little later each, so the lines move as a wave (going back to an
/// earlier line, the slots above it do, so lines never cross). Brightness and
/// size ease toward the line sung. Frames are drawn only while something moves, words fill or a pause's dots
/// breathe; otherwise a single timer wakes the column at the next line's start. Paused and settled: nothing runs.
/// Settings → Reduce motion (or Windows' animation effects off): every change is immediate.
/// </summary>
internal sealed partial class LyricsView
{
    /// <summary>How far the time may run ahead of the last report (seconds of song at rate 1).</summary>
    private const double MaxLead = 0.25;

    /// <summary>A difference between the drawn and the reported time fades over this (seconds), unless it is a jump.</summary>
    private const double TimeEasing = 0.15;

    private const double JumpLimit = 0.5;

    /// <summary>How long a new text takes to rise into place, per line (seconds).</summary>
    private const double AppearDuration = 0.5;

    private double _time;
    private double _rate;
    private double _anchorTime;
    private long _anchorTicks;
    private double _timeOffset;

    private bool _frameRequested;
    private double _lastFrame;
    private DispatcherTimer? _wake;

    private double _manualUntil;
    private double _manualScroll;
    private double _goal = double.NaN;
    private double _waveAt;
    private int _waveOrigin = -1;
    private bool _waveBack;
    private int _lastActive = -1;
    private double _appearStart;

    private static bool Motion => Settings.Motion.Enabled;

    private static double Clock => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The song's time drawn: predicted while playing, else the reported time.</summary>
    private double Now
    {
        get
        {
            if (_rate <= 0)
            {
                return _time;
            }
            var elapsed = Stopwatch.GetElapsedTime(_anchorTicks).TotalSeconds;
            return _anchorTime + Math.Min(elapsed, MaxLead) * _rate + _timeOffset * Math.Exp(-elapsed / TimeEasing);
        }
    }

    /// <summary>The player's time (seconds) and speed (0 while paused, loading or stopped).</summary>
    public void Report(double time, double rate)
    {
        var drawn = Now;
        _time = time;
        _rate = double.IsFinite(rate) && rate > 0 ? rate : 0;
        _anchorTime = time;
        _anchorTicks = Stopwatch.GetTimestamp();
        _timeOffset = _rate > 0 && Math.Abs(drawn - time) < JumpLimit ? drawn - time : 0;
        RequestFrame();
    }

    /// <summary>Scrolls by hand; synced text goes back to the line sung <see cref="JGMetrics.LyricsFollowDelay"/> later.</summary>
    private void ScrollBy(double delta)
    {
        var now = Clock;
        if (now >= _manualUntil)
        {
            // From where the column is drawn now.
            _manualScroll = double.IsNaN(_goal) ? 0 : _goal;
        }
        var height = Bounds.Height;
        var last = _slots[^1];
        _manualScroll = Math.Clamp(_manualScroll + delta, -height * Anchor, Math.Max(0, last.Top + last.Height - height * Anchor));
        _manualUntil = IsSynced ? now + JGMetrics.LyricsFollowDelay : double.MaxValue;
        RequestFrame();
    }

    /// <summary>Where the column should be scrolled: the line sung at the anchor, or where the hand left it.</summary>
    private double GoalAt(double time, double now)
    {
        if (now < _manualUntil || !IsSynced)
        {
            return _manualScroll;
        }
        var active = ActiveSlot(time);
        var slot = _slots[Math.Max(0, active)];
        return slot.Top + (AnchorsTop ? 0 : slot.Height / 2) - Bounds.Height * Anchor;
    }

    /// <summary>Everything at its place at once (a new size, a new text).</summary>
    private void Snap()
    {
        if (_slots.Count == 0 || Bounds.Height <= 0)
        {
            return;
        }
        if (!IsSynced && _manualUntil == 0)
        {
            // Unsynced text starts at its top, a little below the column's edge.
            _manualScroll = -JGMetrics.LyricsEdgeFade;
            _manualUntil = double.MaxValue;
        }
        var time = Now;
        var goal = GoalAt(time, Clock);
        var active = ActiveSlot(time);
        _goal = goal;
        _lastActive = active;
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            (slot.Scroll, slot.Goal, slot.Velocity) = (goal, goal, 0);
            slot.Emphasis = i == active ? 1 : 0;
        }
        InvalidateVisual();
        RequestFrame();
    }

    /// <summary>At the line sung now at once (the column shown again after a while).</summary>
    public void Settle() => Snap();

    private void RequestFrame()
    {
        if (_frameRequested || !IsEffectivelyVisible || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }
        _frameRequested = true;
        _wake?.Stop();
        top.RequestAnimationFrame(_ =>
        {
            _frameRequested = false;
            Frame();
        });
    }

    private void Frame()
    {
        if (_slots.Count == 0)
        {
            return;
        }
        var now = Clock;
        var dt = Math.Clamp(now - _lastFrame, 0, 0.05);
        _lastFrame = now;
        var time = Now;
        var moving = Step(dt, now, time);
        InvalidateVisual();
        if (moving || NeedsFrames(time))
        {
            RequestFrame();
        }
        else
        {
            ScheduleWake(time, now);
        }
    }

    /// <summary>Moves every slot one frame on; true while anything is still on its way.</summary>
    private bool Step(double dt, double now, double time)
    {
        var goal = GoalAt(time, now);
        var active = ActiveSlot(time);
        var manual = now < _manualUntil;
        if (double.IsNaN(_goal) || Math.Abs(goal - _goal) > 0.01)
        {
            // A new goal: the wave starts at the line that was sung. Going on, the lines above it move at once and the
            // ones below follow; going back (a click on an earlier line) the other way round, so a line never runs
            // into one that has not moved yet.
            _waveAt = now;
            _waveOrigin = manual || _lastActive < 0 ? -1 : _lastActive;
            _waveBack = !double.IsNaN(_goal) && goal < _goal;
            _goal = goal;
        }
        _lastActive = active;
        var motion = Motion;
        var omega = JGMetrics.LyricsSpringRate;
        var ease = 1 - Math.Exp(-dt / JGMetrics.LyricsEmphasisEase);
        var moving = false;
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var steps = _waveBack ? _waveOrigin - i : i - _waveOrigin;
            var delay = !motion || _waveOrigin < 0 ? 0 : JGMetrics.LyricsStagger * Math.Clamp(steps, 0, 12);
            if (now - _waveAt >= delay)
            {
                slot.Goal = goal;
            }
            else
            {
                moving = true;
            }
            var emphasis = IsSynced && i == active ? 1.0 : 0.0;
            if (!motion)
            {
                (slot.Scroll, slot.Velocity, slot.Emphasis, slot.Appear) = (slot.Goal, 0, emphasis, 1);
                continue;
            }
            // The critically damped spring, solved exactly for this frame.
            var x = slot.Scroll - slot.Goal;
            var v = slot.Velocity;
            var decay = Math.Exp(-omega * dt);
            slot.Scroll = slot.Goal + (x + (v + omega * x) * dt) * decay;
            slot.Velocity = (v - omega * (v + omega * x) * dt) * decay;
            if (Math.Abs(slot.Scroll - slot.Goal) < 0.2 && Math.Abs(slot.Velocity) < 0.5)
            {
                (slot.Scroll, slot.Velocity) = (slot.Goal, 0);
            }
            else
            {
                moving = true;
            }
            slot.Emphasis += (emphasis - slot.Emphasis) * ease;
            if (Math.Abs(slot.Emphasis - emphasis) < 0.002)
            {
                slot.Emphasis = emphasis;
            }
            else
            {
                moving = true;
            }
            if (slot.Appear < 1)
            {
                var visible = slot.Top - slot.Scroll < Bounds.Height && slot.Top + slot.Height - slot.Scroll > 0;
                var order = Math.Max(0, i - FirstVisible());
                var t = (now - _appearStart - order * JGMetrics.LyricsAppearStagger) / AppearDuration;
                slot.Appear = visible ? Math.Clamp(1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3), 0, 1) : 1;
                moving |= slot.Appear < 1;
            }
        }
        return moving;
    }

    private int FirstVisible()
    {
        for (var i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].Top + _slots[i].Height - _slots[i].Scroll > 0)
            {
                return i;
            }
        }
        return 0;
    }

    /// <summary>Frames are needed while words fill or a pause's dots breathe in a playing song.</summary>
    private bool NeedsFrames(double time)
    {
        if (_rate <= 0 || !IsSynced)
        {
            return false;
        }
        var active = ActiveSlot(time);
        return active >= 0 && (_slots[active].IsDots || _slots[active].Words is not null);
    }

    /// <summary>Nothing moves now: one timer for the next line's start (or the end of a hand scroll).</summary>
    private void ScheduleWake(double time, double now)
    {
        double? wait = null;
        if (_manualUntil > now && _manualUntil < double.MaxValue)
        {
            wait = _manualUntil - now;
        }
        if (_rate > 0 && IsSynced && _lyrics is { } lyrics)
        {
            var line = LyricsTiming.LineAt(lyrics.Lines, time);
            if (line + 1 < lyrics.Lines.Count)
            {
                var untilNext = (lyrics.Lines[line + 1].Start - time) / _rate;
                wait = wait is { } w ? Math.Min(w, untilNext) : untilNext;
            }
        }
        if (wait is not { } seconds)
        {
            return;
        }
        if (_wake is null)
        {
            _wake = new DispatcherTimer(DispatcherPriority.Render);
            _wake.Tick += (_, _) =>
            {
                _wake.Stop();
                RequestFrame();
            };
        }
        _wake.Interval = TimeSpan.FromSeconds(Math.Max(0.005, seconds));
        _wake.Start();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _lastFrame = Clock;
        RequestFrame();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _wake?.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible)
        {
            _lastFrame = Clock;
            Snap();
        }
        else if (change.Property == IsVisibleProperty)
        {
            _wake?.Stop();
        }
    }
}
