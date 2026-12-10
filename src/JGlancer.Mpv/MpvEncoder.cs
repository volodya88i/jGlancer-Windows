namespace JGlancer.Mpv;

/// <summary>
/// libmpv's encoding mode: a headless instance plays the input through its filters into the output file as fast as it
/// can (segment export, W-40). Options are mpv's (<c>o</c>, <c>of</c>, <c>oac</c>, <c>oacopts</c>, <c>start</c>,
/// <c>end</c>, <c>af</c>, …), set before the instance starts as encoding requires.
/// </summary>
public static class MpvEncoder
{
    /// <summary>True when the input played to its end (or <c>end</c>) and the output was written.</summary>
    /// <param name="progress">
    /// How far the encoding is, 0…1, as it moves on (on mpv's event thread; only when the input's length is known).
    /// </param>
    public static async Task<bool> EncodeAsync(string input, string output, IEnumerable<(string Name, string Value)> options,
        CancellationToken cancellation, Action<double>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var player = new MpvPlayer(
            new (string Name, string Value)[] { ("o", output), ("keep-open", "no"), ("vid", "auto") }.Concat(options),
            withVideo: true);
        player.Ended += reason => finished.TrySetResult(reason == MpvEndReason.EndOfFile);
        if (progress is not null)
        {
            var duration = 0d;
            player.DurationChanged += length => duration = length;
            player.TimeChanged += time =>
            {
                if (duration > 0)
                {
                    progress(Math.Clamp(time / duration, 0, 1));
                }
            };
        }
        using var registration = cancellation.Register(() => finished.TrySetResult(false));
        player.Load(input);
        return await finished.Task.ConfigureAwait(false) && File.Exists(output);
    }
}
