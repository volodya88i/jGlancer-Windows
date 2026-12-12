using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using JGlancer.App.Viewer.Media.Lyrics;
using JGlancer.Core.Lyrics;
using JGlancer.Core.Settings;

namespace JGlancer.App.Viewer.Media;

/// <summary>
/// `--live-check &lt;log&gt;` (with `--open-first --open-kind audio`): the song plays on a loop with the live backdrop
/// and a synced text shown; for a few seconds it logs the longest time the UI thread did not respond, the process's
/// CPU and how many backdrop frames were drawn; then a context menu and a tooltip open over it (how long their glass
/// took, whether they count as open), a click into the text column reaches it (in perspective too), and the theme changes three times while it plays (each must survive). Quits.
/// </summary>
internal sealed partial class MediaViewerView
{
    public async Task RunLiveCheckAsync(string log)
    {
        var lines = new List<string>();
        await Task.Delay(TimeSpan.FromSeconds(2));
        if (_model is not { Current: { } item } model)
        {
            await File.WriteAllTextAsync(log, "no song");
            return;
        }
        var settings = Settings.SettingsStore.Current;
        settings.Update(s => s with { LiveBackdrop = true, ShowsLyrics = true });
        if (!model.Playback.Loops)
        {
            model.Playback.ToggleLoop();
        }
        model.Playback.Play();
        await Task.Delay(500);
        // A synced text of its own, a line every half second.
        var lrc = string.Join('\n', Enumerable.Range(0, 12).Select(i => string.Create(CultureInfo.InvariantCulture, $"[00:{i * 0.5:00.00}]Line number {i + 1} of the check")));
        _lyricsFor = item.Path;
        _lyricsPane.Show(new LyricsResult(LyricsState.Found, LrcParser.Parse(lrc), LyricsSource.File));
        ReportLyricsTime();
        var clock = Stopwatch.StartNew();
        var last = 0.0;
        var stall = 0.0;
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(4), DispatcherPriority.Input, (_, _) =>
        {
            var now = clock.Elapsed.TotalMilliseconds;
            stall = Math.Max(stall, now - last);
            last = now;
        });
        timer.Start();
        async Task Measure(string step, int milliseconds)
        {
            var process = Process.GetCurrentProcess();
            var cpu = process.TotalProcessorTime;
            var frames = Live.FramesDrawn;
            (stall, last) = (0, clock.Elapsed.TotalMilliseconds);
            var start = clock.Elapsed;
            await Task.Delay(milliseconds);
            process.Refresh();
            var seconds = (clock.Elapsed - start).TotalSeconds;
            var load = (process.TotalProcessorTime - cpu).TotalSeconds / seconds / Environment.ProcessorCount * 100;
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"{step}: UI stall {stall:0} ms, CPU {load:0.0} % of the machine, backdrop {(Live.FramesDrawn - frames) / seconds:0} frames/s, playing={model.Playback.IsPlaying}"));
        }
        await Measure("playing", 5000);
        lines.Add(TextHitCheck());
        var menu = new ContextMenu { ItemsSource = Enumerable.Range(1, 6).Select(i => new MenuItem { Header = "Item " + i }).ToList() };
        menu.Open(PlayButton);
        await Measure("context menu", 1500);
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"menu glass {Support.PopupGlass.LastMilliseconds:0.0} ms, open={Support.OpenPopups.Any}"));
        menu.Close();
        await Task.Delay(300);
        lines.Add($"after the menu closed: open={Support.OpenPopups.Any}");
        ToolTip.SetIsOpen(NextButton, true);
        await Measure("tooltip", 1500);
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"tooltip glass {Support.PopupGlass.LastMilliseconds:0.0} ms"));
        ToolTip.SetIsOpen(NextButton, false);
        foreach (var theme in new[] { AppTheme.Light, AppTheme.Black, AppTheme.Dark })
        {
            settings.Update(s => s with { Theme = theme });
            await Measure("theme " + theme, 1500);
        }
        model.Playback.Pause();
        await Measure("paused", 2000);
        timer.Stop();
        await File.WriteAllLinesAsync(log, lines);

        // Whether a point a third down the text column, where it is drawn (in perspective or not), reaches the text.
        string TextHitCheck()
        {
            if (TopLevel.GetTopLevel(this) is not { } top || _lyricsPane.RenderTransform is not Avalonia.Media.MatrixTransform transform)
            {
                return "perspective: no";
            }
            var m = transform.Matrix;
            var (x, y) = (_lyricsPane.Bounds.Width / 2, _lyricsPane.Bounds.Height / 3);
            var w = x * m.M13 + y * m.M23 + m.M33;
            var drawn = new Avalonia.Point((x * m.M11 + y * m.M21 + m.M31) / w, (x * m.M12 + y * m.M22 + m.M32) / w) + _lyricsPane.Bounds.Position;
            var inTop = Chrome.TranslatePoint(drawn, top) ?? default;
            var avalonia = _lyricsPane.TranslatePoint(new Avalonia.Point(x, y), top) ?? default;
            var hit = top.InputHitTest(inTop) as Avalonia.Visual;
            var inPane = hit is not null && (hit == _lyricsPane || Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(_lyricsPane, hit));
            return string.Create(CultureInfo.InvariantCulture,
                $"perspective: on={PerspectiveChosen}, drawn at {inTop.X:0},{inTop.Y:0}, Avalonia says {avalonia.X:0},{avalonia.Y:0}, hit {hit?.GetType().Name ?? "nothing"}, in the text={inPane}");
        }
        (TopLevel.GetTopLevel(this) as Window)?.Close();
    }
}
