namespace JGlancer.App.Viewer.Media;

/// <summary>
/// The headless frame readers (the seek bar's frame W-126, the tile's scrub W-127) hold their video open; before files
/// are moved, renamed or deleted they all let go.
/// </summary>
internal static class FrameReaders
{
    /// <summary>Raised by <see cref="ReleaseAll"/>; each reader closes.</summary>
    public static event Action? Releasing;

    /// <summary>Every frame reader lets go of its file now.</summary>
    public static void ReleaseAll() => Releasing?.Invoke();
}
