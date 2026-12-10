using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using JGlancer.App.FileOps;
using JGlancer.Core.Conversion;
using JGlancer.Core.Localization;
using JGlancer.Core.Scanning;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Conversion;

/// <summary>One Convert… request: the files, what they become, and where they go (null: beside each original).</summary>
internal sealed record ConvertRun(IReadOnlyList<string> Files, ConvertChoice Choice, string? Folder);

/// <summary>What a run made, how many files failed, and whether Stop ended it.</summary>
internal sealed record ConvertResult(IReadOnlyList<string> Made, int Failed, bool Stopped)
{
    /// <summary>The message for the toast or the window: what was made, what failed, a stop.</summary>
    public string Message
    {
        get
        {
            if (Made.Count == 0)
            {
                return Stopped ? L.T("Converting stopped") : L.Plural("Couldn't convert {0} files", Failed);
            }
            var parts = new List<string>
            {
                Made.Count == 1 ? L.T("Converted to “{0}”", Path.GetFileName(Made[0])) : L.Plural("Converted {0} files", Made.Count),
            };
            if (Failed > 0)
            {
                parts.Add(L.Plural("{0} couldn't be converted", Failed));
            }
            if (Stopped)
            {
                parts.Add(L.T("Converting stopped"));
            }
            return string.Join(" · ", parts);
        }
    }

    public Toast Toast => Made.Count > 0
        ? new Toast(Message, ActionLabel: L.T("Show in Explorer"), Action: () => ShellFiles.ShowInExplorer(Made))
        : new Toast(Message);
}

/// <summary>
/// The conversions of a window (W-125), one file at a time in the background while the app stays usable
/// (<see cref="MediaConverter"/>), run after run. A file that fails is counted and the next one goes on; Stop ends the
/// file being converted (its partial file is removed) and drops the rest. Each run ends in <c>finished</c> with what it
/// made. UI thread only, except the work itself.
/// </summary>
internal sealed class ConvertJobs(Action<ConvertRun, ConvertResult> finished) : Support.IBackgroundJobs, IDisposable
{
    private const double ProgressStep = 0.005;
    private readonly Queue<ConvertRun> _waiting = new();
    private readonly Stopwatch _clock = new();
    private CancellationTokenSource? _stop;
    private int _index;
    private int _count;
    private double _fileProgress;

    /// <summary>The file being converted.</summary>
    public string? Current { get; private set; }

    /// <summary>A run is going or waiting.</summary>
    public bool IsBusy => Current is not null || _waiting.Count > 0;

    public event EventHandler? Changed;

    public double Progress => _count == 0 ? 0 : Math.Clamp((_index + _fileProgress) / _count, 0, 1);

    public string? Title => Current is { } file ? L.T("Converting “{0}”…", Path.GetFileName(file)) : null;

    public string? Subject => Current;

    public string StopName => L.T("Stop Converting");

    public string Detail
    {
        get
        {
            var parts = new List<string>();
            if (_count > 1)
            {
                parts.Add(L.T("{0} of {1}", _index + 1, _count));
            }
            var progress = Progress;
            parts.Add(progress.ToString("P0", CultureInfo.CurrentCulture));
            if (progress > 0.05)
            {
                var left = _clock.Elapsed.TotalSeconds * (1 - progress) / progress;
                parts.Add(L.T("{0} left", Core.Model.DurationFormat.Positional(Math.Ceiling(left)) ?? ""));
            }
            var waiting = _waiting.Sum(run => run.Files.Count);
            if (waiting > 0)
            {
                parts.Add(L.Plural("{0} more waiting", waiting));
            }
            return string.Join(" · ", parts);
        }
    }

    public void Enqueue(ConvertRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        _waiting.Enqueue(run);
        if (Current is null)
        {
            _ = RunAsync();
        }
        else
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Stops the file being converted and drops the rest.</summary>
    public void Stop()
    {
        _waiting.Clear();
        _stop?.Cancel();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task RunAsync()
    {
        while (_waiting.TryDequeue(out var run))
        {
            using var stop = new CancellationTokenSource();
            _stop = stop;
            _count = run.Files.Count;
            _clock.Restart();
            var made = new List<string>();
            var failed = 0;
            for (_index = 0; _index < run.Files.Count && !stop.IsCancellationRequested; _index++)
            {
                var file = run.Files[_index];
                Current = file;
                _fileProgress = 0;
                Changed?.Invoke(this, EventArgs.Empty);
                if (await ConvertOneAsync(file, run, stop.Token) is { } path)
                {
                    made.Add(path);
                }
                else if (!stop.IsCancellationRequested)
                {
                    failed++;
                }
            }
            _stop = null;
            Current = null;
            finished(run, new ConvertResult(made, failed, stop.IsCancellationRequested));
        }
        _count = 0;
        Current = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The file made, or null when it failed or was stopped.</summary>
    private async Task<string?> ConvertOneAsync(string file, ConvertRun run, CancellationToken stop)
    {
        if (MediaClassifier.Classify(file)?.Kind is not { } kind)
        {
            return null;
        }
        var reported = 0d;
        void Report(double progress)
        {
            // mpv reports every frame: the card moves in steps.
            if (progress - reported < ProgressStep && progress < 1)
            {
                return;
            }
            reported = progress;
            Dispatcher.UIThread.Post(() =>
            {
                if (Current == file)
                {
                    _fileProgress = progress;
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            });
        }
        try
        {
            var target = Conversions.Target(file, kind, run.Choice, run.Folder, path => File.Exists(path) || Directory.Exists(path));
            return await MediaConverter.ConvertAsync(file, kind, run.Choice, target, Report, stop);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or COMException or InvalidOperationException
            or InvalidCastException or ArgumentException)
        {
            Trace.TraceWarning($"Converting {file} failed: {error}");
            return null;
        }
    }

    public void Dispose()
    {
        _waiting.Clear();
        _stop?.Cancel();
    }
}
