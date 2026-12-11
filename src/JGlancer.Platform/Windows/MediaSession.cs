using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using JGlancer.Platform.Windows.Com;

namespace JGlancer.Platform.Windows;

/// <summary>A button of Windows' media controls.</summary>
public enum MediaSessionButton
{
    Play,
    Pause,
    Stop,
    Next,
    Previous,
}

/// <summary>What Windows' media controls say the song is doing (Windows.Media.MediaPlaybackStatus).</summary>
public enum MediaSessionStatus
{
    Changing = 1,
    Stopped = 2,
    Playing = 3,
    Paused = 4,
}

/// <summary>The song Windows' media controls show: its tags, its cover (an encoded picture), and whether it has neighbours.</summary>
public sealed record MediaSessionSong(string Title, string? Artist, string? Album, byte[]? Cover, bool HasPrevious, bool HasNext);

/// <summary>
/// The app's entry in Windows' media controls (System Media Transport Controls, W-130): the media flyout of the volume
/// keys, the lock screen, and every taskbar widget that lists what plays (as it lists Spotify's songs) show the song's
/// title, artist, album and cover, its progress, and Play/Pause, Next, Previous and a seek bar that control it.
/// The controls belong to a hidden window of its own on a thread of its own (its message loop; the Windows Runtime's
/// multithreaded apartment), so they live as long as the app, whatever windows open and close; every call is queued to
/// that thread. Hidden (<see cref="Hide"/>) the entry leaves Windows' lists. Nothing ever waits for that thread: Windows
/// answers the first call from another process (its media service, and every shell add-on that lists what plays), and
/// one that hangs must not freeze the player that started the song (W-136).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class MediaSession : IDisposable
{
    private const uint Quit = 0x0012; // WM_QUIT
    private const uint Work = 0x8003; // WM_APP + 3
    private const uint OverlappedWindow = 0x00CF0000; // WS_OVERLAPPEDWINDOW
    private const int Default = unchecked((int)0x80000000); // CW_USEDEFAULT
    private const int MusicType = 1; // MediaPlaybackType_Music
    private const int ClosedStatus = 0; // MediaPlaybackStatus_Closed
    private const long TicksPerSecond = 10_000_000;
    private const string WindowClass = "jGlancer media session";

    private readonly Thread _thread;
    private readonly ConcurrentQueue<Action> _work = new();
    private uint _threadId;
    private int _disposed;
    private int _ended;
    private nint _window;
    private ISystemMediaTransportControls? _controls;
    private ISystemMediaTransportControls2? _controls2;
    private ISystemMediaTransportControlsDisplayUpdater? _updater;
    private ISystemMediaTransportControlsTimelineProperties? _timeline;
    private long _buttonToken;
    private long _seekToken;
    private bool _isEnabled;

    private MediaSession()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "jGlancer media session" };
        _thread.Start();
    }

    /// <summary>
    /// A session, made on its own thread: returns at once. What is shown before Windows has opened the controls is
    /// shown then; when Windows has no media controls for this app, the session does nothing.
    /// </summary>
    public static MediaSession Create() => new();

    /// <summary>A button was pressed in Windows' controls (or a media key Windows sent here). On a thread of Windows'.</summary>
    public event Action<MediaSessionButton>? ButtonPressed;

    /// <summary>The seek bar was moved to this many seconds. On a thread of Windows'.</summary>
    public event Action<double>? SeekRequested;

    /// <summary>Shows <paramref name="song"/> (the entry appears if it was hidden).</summary>
    public void Show(MediaSessionSong song)
    {
        ArgumentNullException.ThrowIfNull(song);
        Post(() => ShowNow(song));
    }

    /// <summary>Playing or paused, where, of how long (seconds), at what speed.</summary>
    public void SetState(MediaSessionStatus status, double position, double duration, double rate) =>
        Post(() => SetStateNow(status, position, duration, rate));

    /// <summary>Takes the entry out of Windows' lists.</summary>
    public void Hide() => Post(HideNow);

    private void Post(Action action)
    {
        if (Volatile.Read(ref _ended) != 0 || Volatile.Read(ref _disposed) != 0)
        {
            return;
        }
        _work.Enqueue(action);
        // Before the thread runs its loop the work waits in the queue; the loop starts with it.
        if (Volatile.Read(ref _threadId) is var thread and not 0)
        {
            PostThreadMessage(thread, Work, 0, 0);
        }
    }

    private void Run()
    {
        Message message;
        // Makes the thread's message queue before anyone can post to it.
        PeekMessage(&message, 0, 0, 0, 0);
        // A full fence each side: Dispose either sees the thread (and posts WM_QUIT) or the thread sees Dispose.
        Interlocked.Exchange(ref _threadId, GetCurrentThreadId());
        var joined = WinRt.Enter();
        try
        {
            Open();
        }
        catch (Exception)
        {
            // The entry in Windows' media controls is an extra: whatever Windows answers, the app plays on without it.
            _controls = null;
        }
        if (_controls is not null && Volatile.Read(ref _disposed) == 0)
        {
            DoWork();
            while (GetMessage(&message, 0, 0, 0) > 0)
            {
                if (message.Id == Work && message.Window == 0)
                {
                    DoWork();
                    continue;
                }
                TranslateMessage(&message);
                DispatchMessage(&message);
            }
        }
        Volatile.Write(ref _ended, 1);
        _work.Clear();
        try
        {
            Close();
        }
        catch (Exception)
        {
            // Windows went away first: nothing is left to take out of its lists.
        }
        if (joined)
        {
            WinRt.Leave();
        }
    }

    private void DoWork()
    {
        while (_work.TryDequeue(out var action))
        {
            try
            {
                action();
            }
            catch (Exception)
            {
                // Windows refused one update; the next one tries again.
            }
        }
    }

    private void Open()
    {
        var module = GetModuleHandle(null);
        fixed (char* className = WindowClass)
        {
            var windowClass = new WindowClassEx
            {
                Size = (uint)sizeof(WindowClassEx),
                Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"),
                Instance = module,
                ClassName = className,
            };
            RegisterClassEx(&windowClass);
            fixed (char* title = "jGlancer")
            {
                _window = CreateWindowEx(0, className, title, OverlappedWindow, Default, Default, Default, Default, 0, 0, module, 0);
            }
        }
        if (_window == 0 || WinRt.Factory<ISystemMediaTransportControlsInterop>("Windows.Media.SystemMediaTransportControls") is not { } interop)
        {
            return;
        }
        try
        {
            var interfaceId = typeof(ISystemMediaTransportControls).GUID;
            nint pointer;
            if (interop.GetForWindow(_window, &interfaceId, &pointer) < 0 || pointer == 0)
            {
                return;
            }
            _controls = ComInterop.Wrap<ISystemMediaTransportControls>(pointer);
        }
        finally
        {
            ComInterop.Release(interop);
        }
        _controls2 = _controls as ISystemMediaTransportControls2;
        nint updater;
        Marshal.ThrowExceptionForHR(_controls.GetDisplayUpdater(&updater));
        _updater = WinRt.As<ISystemMediaTransportControlsDisplayUpdater>(updater);
        _timeline = WinRt.Activate<ISystemMediaTransportControlsTimelineProperties>("Windows.Media.SystemMediaTransportControlsTimelineProperties");
        _controls.SetIsPlayEnabled(1);
        _controls.SetIsPauseEnabled(1);
        _controls.SetIsStopEnabled(1);
        var buttons = ComInterop.Expose(new ButtonHandler(this), typeof(IButtonPressedHandler).GUID);
        long token;
        try
        {
            if (_controls.AddButtonPressed(buttons, &token) >= 0)
            {
                _buttonToken = token;
            }
        }
        finally
        {
            Marshal.Release(buttons);
        }
        if (_controls2 is not null)
        {
            var seeks = ComInterop.Expose(new PositionHandler(this), typeof(IPositionRequestedHandler).GUID);
            try
            {
                if (_controls2.AddPlaybackPositionChangeRequested(seeks, &token) >= 0)
                {
                    _seekToken = token;
                }
            }
            finally
            {
                Marshal.Release(seeks);
            }
        }
    }

    private void ShowNow(MediaSessionSong song)
    {
        if (_controls is not { } controls || _updater is not { } updater)
        {
            return;
        }
        if (!_isEnabled)
        {
            _isEnabled = true;
            controls.SetIsEnabled(1);
        }
        updater.ClearAll();
        updater.SetMediaType(MusicType);
        nint pointer;
        if (updater.GetMusicProperties(&pointer) >= 0 && WinRt.As<IMusicDisplayProperties>(pointer) is { } music)
        {
            try
            {
                SetText(text => music.SetTitle(text), song.Title);
                SetText(text => music.SetArtist(text), song.Artist);
                if (music is IMusicDisplayProperties2 album)
                {
                    SetText(text => album.SetAlbumTitle(text), song.Album);
                }
            }
            finally
            {
                ComInterop.Release(music);
            }
        }
        if (song.Cover is { Length: > 0 } cover && Reference(cover) is { } reference)
        {
            try
            {
                updater.SetThumbnail(reference);
            }
            finally
            {
                Marshal.Release(reference);
            }
        }
        updater.Update();
        controls.SetIsPreviousEnabled(song.HasPrevious ? (byte)1 : (byte)0);
        controls.SetIsNextEnabled(song.HasNext ? (byte)1 : (byte)0);
    }

    private static void SetText(Func<nint, int> set, string? text)
    {
        var value = WinRt.String(text ?? "");
        try
        {
            set(value);
        }
        finally
        {
            WinRt.Free(value);
        }
    }

    /// <summary>
    /// A RandomAccessStreamReference over the encoded picture in an InMemoryRandomAccessStream (what every reader of
    /// the controls understands), with a reference the caller releases; 0 when Windows refuses.
    /// </summary>
    private static nint Reference(byte[] picture)
    {
        var memory = WinRt.Instance("Windows.Storage.Streams.InMemoryRandomAccessStream");
        if (memory == 0)
        {
            return 0;
        }
        try
        {
            var streamId = typeof(IComStream).GUID;
            nint pointer;
            if (CreateStreamOverRandomAccessStream(memory, &streamId, &pointer) < 0 || pointer == 0)
            {
                return 0;
            }
            var stream = ComInterop.Wrap<IComStream>(pointer);
            try
            {
                uint written;
                ulong position;
                fixed (byte* bytes = picture)
                {
                    if (stream.Write(bytes, (uint)picture.Length, &written) < 0 || written != picture.Length || stream.Seek(0, 0, &position) < 0)
                    {
                        return 0;
                    }
                }
            }
            finally
            {
                ComInterop.Release(stream);
            }
            var randomAccessId = typeof(IRandomAccessStream).GUID;
            if (Marshal.QueryInterface(memory, in randomAccessId, out var randomAccess) < 0)
            {
                return 0;
            }
            try
            {
                if (WinRt.Factory<IRandomAccessStreamReferenceStatics>("Windows.Storage.Streams.RandomAccessStreamReference") is not { } statics)
                {
                    return 0;
                }
                try
                {
                    nint reference;
                    return statics.CreateFromStream(randomAccess, &reference) < 0 ? 0 : reference;
                }
                finally
                {
                    ComInterop.Release(statics);
                }
            }
            finally
            {
                Marshal.Release(randomAccess);
            }
        }
        finally
        {
            Marshal.Release(memory);
        }
    }

    private void SetStateNow(MediaSessionStatus status, double position, double duration, double rate)
    {
        if (_controls is not { } controls || !_isEnabled)
        {
            return;
        }
        controls.SetPlaybackStatus((int)status);
        if (_controls2 is not { } controls2)
        {
            return;
        }
        if (_timeline is { } timeline && double.IsFinite(duration) && duration > 0)
        {
            var end = Ticks(duration);
            timeline.SetStartTime(0);
            timeline.SetMinSeekTime(0);
            timeline.SetEndTime(end);
            timeline.SetMaxSeekTime(end);
            timeline.SetPosition(Math.Clamp(Ticks(position), 0, end));
            controls2.UpdateTimelineProperties(timeline);
        }
        if (double.IsFinite(rate) && rate > 0)
        {
            controls2.SetPlaybackRate(rate);
        }
    }

    private static long Ticks(double seconds) => double.IsFinite(seconds) ? (long)(seconds * TicksPerSecond) : 0;

    private void HideNow()
    {
        if (_controls is not { } controls || !_isEnabled)
        {
            return;
        }
        _isEnabled = false;
        controls.SetPlaybackStatus(ClosedStatus);
        _updater?.ClearAll();
        _updater?.Update();
        controls.SetIsEnabled(0);
    }

    private void Close()
    {
        if (_controls is { } controls)
        {
            if (_buttonToken != 0)
            {
                controls.RemoveButtonPressed(_buttonToken);
            }
            if (_seekToken != 0)
            {
                _controls2?.RemovePlaybackPositionChangeRequested(_seekToken);
            }
            HideNow();
        }
        ComInterop.Release(_timeline);
        ComInterop.Release(_updater);
        ComInterop.Release(_controls);
        (_controls, _controls2, _updater, _timeline) = (null, null, null, null);
        if (_window != 0)
        {
            DestroyWindow(_window);
            _window = 0;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        if (Volatile.Read(ref _threadId) is var thread and not 0)
        {
            PostThreadMessage(thread, Quit, 0, 0);
        }
    }

    private void OnButton(int button)
    {
        MediaSessionButton? pressed = button switch
        {
            0 => MediaSessionButton.Play,
            1 => MediaSessionButton.Pause,
            2 => MediaSessionButton.Stop,
            6 => MediaSessionButton.Next,
            7 => MediaSessionButton.Previous,
            _ => null,
        };
        if (pressed is { } known)
        {
            ButtonPressed?.Invoke(known);
        }
    }

    /// <summary>The controls' ButtonPressed handler.</summary>
    [GeneratedComClass]
    private sealed partial class ButtonHandler(MediaSession session) : IButtonPressedHandler, IAgileObject
    {
        public int Invoke(nint sender, nint args)
        {
            try
            {
                if (WinRt.Query<ISystemMediaTransportControlsButtonPressedEventArgs>(args) is { } pressed)
                {
                    int button;
                    var result = pressed.GetButton(&button);
                    ComInterop.Release(pressed);
                    if (result >= 0)
                    {
                        session.OnButton(button);
                    }
                }
            }
            catch (Exception error) when (error is COMException or InvalidCastException or ExternalException)
            {
            }
            return 0;
        }
    }

    /// <summary>The controls' PlaybackPositionChangeRequested handler.</summary>
    [GeneratedComClass]
    private sealed partial class PositionHandler(MediaSession session) : IPositionRequestedHandler, IAgileObject
    {
        public int Invoke(nint sender, nint args)
        {
            try
            {
                if (WinRt.Query<IPlaybackPositionChangeRequestedEventArgs>(args) is { } requested)
                {
                    long time;
                    var result = requested.GetRequestedPlaybackPosition(&time);
                    ComInterop.Release(requested);
                    if (result >= 0)
                    {
                        session.SeekRequested?.Invoke((double)time / TicksPerSecond);
                    }
                }
            }
            catch (Exception error) when (error is COMException or InvalidCastException or ExternalException)
            {
            }
            return 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClassEx
    {
        public uint Size;
        public uint Style;
        public nint Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public char* MenuName;
        public char* ClassName;
        public nint SmallIcon;
    }

    [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW")]
    private static partial ushort RegisterClassEx(WindowClassEx* windowClass);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW")]
    private static partial nint CreateWindowEx(uint extendedStyle, char* className, char* title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandle(string? name);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    private static partial int GetMessage(Message* message, nint window, uint min, uint max);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessage(Message* message, nint window, uint min, uint max, uint remove);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(Message* message);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static partial nint DispatchMessage(Message* message);

    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostThreadMessage(uint thread, uint message, nint wParam, nint lParam);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("shcore.dll")]
    private static partial int CreateStreamOverRandomAccessStream(nint randomAccessStream, Guid* interfaceId, nint* result);
}
