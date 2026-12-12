using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace JGlancer.App.Support;

/// <summary>
/// Whether a menu, drop-down or tooltip of the app is open now. The viewers keep their controls and the pointer while
/// one is: the pointer hidden over the photo vanished over its open context menu too, as Windows shows the cursor set
/// last until the pointer moves.
/// </summary>
internal static class OpenPopups
{
    private static readonly List<WeakReference<PopupRoot>> Roots = [];

    public static void Install() =>
        Control.LoadedEvent.AddClassHandler<PopupRoot>((root, _) =>
        {
            Prune();
            Roots.Add(new WeakReference<PopupRoot>(root));
        });

    /// <summary>True while one is open.</summary>
    public static bool Any
    {
        get
        {
            Prune();
            return Roots.Count > 0;
        }
    }

    private static void Prune() => Roots.RemoveAll(reference => !reference.TryGetTarget(out var root) || !root.IsVisible);
}
