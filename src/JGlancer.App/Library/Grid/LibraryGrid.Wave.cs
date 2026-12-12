using Avalonia;
using JGlancer.Design;

namespace JGlancer.App.Library.Grid;

/// <summary>
/// The files' wave (W-138): when another folder or album shows, the tiles on screen fade in rising from a little below,
/// as a diagonal wave from the top left corner: each column and each row one <see cref="JGMetrics.RevealStagger"/>
/// later, at most <see cref="JGMetrics.RevealMaxSteps"/> steps. Frames are requested only while it runs. Off while
/// motion is reduced.
/// </summary>
internal sealed partial class LibraryGrid
{
    private double _waveStart = double.NaN;
    private int _waveFirstRow;

    private static double WaveLength => JGMetrics.RevealMaxSteps * JGMetrics.RevealStagger + JGMetrics.RevealDuration;

    /// <summary>Brings the tiles on screen in as a wave.</summary>
    public void Wave()
    {
        if (!Settings.Motion.Enabled)
        {
            return;
        }
        _waveStart = Now;
        _waveFirstRow = _geometry.Columns > 0 ? VisibleRange().Start / _geometry.Columns : 0;
        RunFades();
    }

    private bool Waving(double now) => !double.IsNaN(_waveStart) && now - _waveStart < WaveLength;

    /// <summary>
    /// How far the tile at <paramref name="index"/> has come in (0 → 1, eased), with <paramref name="frame"/> lowered by
    /// what is left of its rise.
    /// </summary>
    private (Rect Frame, double Amount) Waved(int index, Rect frame, double now)
    {
        if (double.IsNaN(_waveStart) || _geometry.Columns <= 0)
        {
            return (frame, 1);
        }
        var row = index / _geometry.Columns - _waveFirstRow;
        var column = index % _geometry.Columns;
        var step = Math.Clamp(row + column, 0, JGMetrics.RevealMaxSteps);
        var amount = JGMotion.Eased((now - _waveStart - step * JGMetrics.RevealStagger) / JGMetrics.RevealDuration);
        return (frame.Translate(new Vector(0, (1 - amount) * JGSpacing.S)), amount);
    }

    /// <summary>Ends the wave once its last tile is in.</summary>
    private void EndWaveIfDone(double now)
    {
        if (!double.IsNaN(_waveStart) && !Waving(now))
        {
            _waveStart = double.NaN;
        }
    }
}
