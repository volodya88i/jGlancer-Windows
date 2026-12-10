using Avalonia.Controls;
using Avalonia.Threading;

namespace JGlancer.App.Library.Grid;

/// <summary>
/// The tile a context menu is for stays lit while the menu is open: the menu takes the pointer, which reads as the
/// pointer leaving the grid, and the tile's hover would fade out under the menu and back in after it (as Explorer, it
/// stays). Once the menu closes, the hover follows the pointer again.
/// </summary>
internal sealed partial class LibraryGrid
{
    private static readonly TimeSpan MenuHoverRelease = TimeSpan.FromMilliseconds(150);
    private bool _holdsHover;

    /// <summary>The menu a right click asked for opened (null: none did).</summary>
    public void HoldHoverWhileOpen(ContextMenu? menu)
    {
        if (menu is null)
        {
            ReleaseHover();
            return;
        }
        _holdsHover = true;
        menu.Closed += (_, _) => ReleaseHover();
    }

    private void ReleaseHover()
    {
        _holdsHover = false;
        // Windows moves the pointer anew over what the menu uncovered: on the grid that move lights the tile under it.
        // Without one the pointer is elsewhere, and the held tile fades.
        DispatcherTimer.RunOnce(() =>
        {
            if (!_holdsHover && !IsPointerOver && _hoverIndex is not null)
            {
                FadeHover(_hoverIndex, null);
                _hoverIndex = null;
                InvalidateVisual();
            }
        }, MenuHoverRelease);
    }
}
