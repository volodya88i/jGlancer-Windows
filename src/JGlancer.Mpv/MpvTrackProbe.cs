namespace JGlancer.Mpv;

/// <summary>Lists a file's streams without playing it (Export Audio…, W-121): a headless mpv opens it paused.</summary>
public static class MpvTrackProbe
{
    /// <summary>The audio tracks embedded in <paramref name="path"/>, in the file's order; empty when it has none or cannot be opened.</summary>
    public static async Task<IReadOnlyList<MpvTrack>> AudioTracksAsync(string path, CancellationToken cancellation)
    {
        var listed = new TaskCompletionSource<IReadOnlyList<MpvTrack>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var player = new MpvPlayer([("ao", "null"), ("vid", "no"), ("sid", "no")]);
        // Read off mpv's event thread, as the other probes do.
        player.FileLoaded += () => _ = Task.Run(() =>
            listed.TrySetResult([.. player.Tracks().Where(t => t.Type == "audio" && !t.IsExternal)]));
        player.Ended += _ => listed.TrySetResult([]);
        using var registration = cancellation.Register(() => listed.TrySetResult([]));
        player.Load(path, paused: true);
        return await listed.Task.ConfigureAwait(false);
    }
}
