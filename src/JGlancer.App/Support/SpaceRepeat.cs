using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace JGlancer.App.Support;

/// <summary>
/// Tells a held Space's repeats from a new press: Quick Preview opens or closes once per press, however long the key is
/// held (macOS Quick Look). Windows repeats a held key after its repeat delay (up to a second) and then every 33 to 400 ms;
/// Avalonia does not say which key-down is a repeat, so a Space within <see cref="RepeatWindow"/> of the last one with no
/// release between is taken for one. A release lost to another app only delays the next press by that much.
/// </summary>
internal static class SpaceRepeat
{
    private const long RepeatWindow = 1100;

    private static long s_lastDown;
    private static bool s_released = true;

    /// <summary>True while the Space key-down being routed now is a repeat of a held key.</summary>
    public static bool IsRepeat { get; private set; }

    /// <summary>Watches Space in every window of the app, before any of its handlers.</summary>
    public static void Install()
    {
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (e.Key == Key.Space)
            {
                var now = Environment.TickCount64;
                IsRepeat = !s_released && now - s_lastDown < RepeatWindow;
                s_lastDown = now;
                s_released = false;
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.KeyUpEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (e.Key == Key.Space)
            {
                s_released = true;
                IsRepeat = false;
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }
}
