using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace JGlancer.Platform.Windows.Com;

// Windows' media controls (Windows.Media.SystemMediaTransportControls, W-129) through raw WinRT ABI interfaces,
// NativeAOT-safe. IIDs from the SDK headers: um\systemmediatransportcontrolsinterop.h, winrt\windows.media.h,
// winrt\windows.storage.streams.h, um\objidlbase.h (IAgileObject, IStream); the event handlers are the
// ITypedEventHandler instances windows.media.h declares. WinRT's boolean is a byte, TimeSpan one Int64 (100 ns), an
// EventRegistrationToken one Int64. Methods after the last one used are left out.

/// <summary>systemmediatransportcontrolsinterop.h ISystemMediaTransportControlsInterop: the controls of a window.</summary>
[GeneratedComInterface]
[Guid("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISystemMediaTransportControlsInterop
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetForWindow(nint window, Guid* interfaceId, nint* controls);
}

/// <summary>windows.media.h ISystemMediaTransportControls.</summary>
[GeneratedComInterface]
[Guid("99fa3ff4-1742-42a6-902e-087d41f965ec")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISystemMediaTransportControls
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetPlaybackStatus(int* status);

    [PreserveSig]
    int SetPlaybackStatus(int status);

    [PreserveSig]
    int GetDisplayUpdater(nint* updater);

    [PreserveSig]
    int GetSoundLevel(int* level);

    [PreserveSig]
    int GetIsEnabled(byte* value);

    [PreserveSig]
    int SetIsEnabled(byte value);

    [PreserveSig]
    int GetIsPlayEnabled(byte* value);

    [PreserveSig]
    int SetIsPlayEnabled(byte value);

    [PreserveSig]
    int GetIsStopEnabled(byte* value);

    [PreserveSig]
    int SetIsStopEnabled(byte value);

    [PreserveSig]
    int GetIsPauseEnabled(byte* value);

    [PreserveSig]
    int SetIsPauseEnabled(byte value);

    [PreserveSig]
    int GetIsRecordEnabled(byte* value);

    [PreserveSig]
    int SetIsRecordEnabled(byte value);

    [PreserveSig]
    int GetIsFastForwardEnabled(byte* value);

    [PreserveSig]
    int SetIsFastForwardEnabled(byte value);

    [PreserveSig]
    int GetIsRewindEnabled(byte* value);

    [PreserveSig]
    int SetIsRewindEnabled(byte value);

    [PreserveSig]
    int GetIsPreviousEnabled(byte* value);

    [PreserveSig]
    int SetIsPreviousEnabled(byte value);

    [PreserveSig]
    int GetIsNextEnabled(byte* value);

    [PreserveSig]
    int SetIsNextEnabled(byte value);

    [PreserveSig]
    int GetIsChannelUpEnabled(byte* value);

    [PreserveSig]
    int SetIsChannelUpEnabled(byte value);

    [PreserveSig]
    int GetIsChannelDownEnabled(byte* value);

    [PreserveSig]
    int SetIsChannelDownEnabled(byte value);

    [PreserveSig]
    int AddButtonPressed(nint handler, long* token);

    [PreserveSig]
    int RemoveButtonPressed(long token);
}

/// <summary>windows.media.h ISystemMediaTransportControls2: the timeline, the rate, seeking.</summary>
[GeneratedComInterface]
[Guid("ea98d2f6-7f3c-4af2-a586-72889808efb1")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISystemMediaTransportControls2
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetAutoRepeatMode(int* mode);

    [PreserveSig]
    int SetAutoRepeatMode(int mode);

    [PreserveSig]
    int GetShuffleEnabled(byte* value);

    [PreserveSig]
    int SetShuffleEnabled(byte value);

    [PreserveSig]
    int GetPlaybackRate(double* rate);

    [PreserveSig]
    int SetPlaybackRate(double rate);

    [PreserveSig]
    int UpdateTimelineProperties(ISystemMediaTransportControlsTimelineProperties timeline);

    [PreserveSig]
    int AddPlaybackPositionChangeRequested(nint handler, long* token);

    [PreserveSig]
    int RemovePlaybackPositionChangeRequested(long token);
}

/// <summary>windows.media.h ISystemMediaTransportControlsDisplayUpdater.</summary>
[GeneratedComInterface]
[Guid("8abbc53e-fa55-4ecf-ad8e-c984e5dd1550")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISystemMediaTransportControlsDisplayUpdater
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetMediaType(int* type);

    [PreserveSig]
    int SetMediaType(int type);

    [PreserveSig]
    int GetAppMediaId(nint* id);

    [PreserveSig]
    int SetAppMediaId(nint id);

    [PreserveSig]
    int GetThumbnail(nint* thumbnail);

    [PreserveSig]
    int SetThumbnail(nint thumbnail);

    [PreserveSig]
    int GetMusicProperties(nint* properties);

    [PreserveSig]
    int GetVideoProperties(nint* properties);

    [PreserveSig]
    int GetImageProperties(nint* properties);

    [PreserveSig]
    int CopyFromFileAsync(int type, nint file, nint* operation);

    [PreserveSig]
    int ClearAll();

    [PreserveSig]
    int Update();
}

/// <summary>windows.media.h IMusicDisplayProperties.</summary>
[GeneratedComInterface]
[Guid("6bbf0c59-d0a0-4d26-92a0-f978e1d18e7b")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IMusicDisplayProperties
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetTitle(nint* text);

    [PreserveSig]
    int SetTitle(nint text);

    [PreserveSig]
    int GetAlbumArtist(nint* text);

    [PreserveSig]
    int SetAlbumArtist(nint text);

    [PreserveSig]
    int GetArtist(nint* text);

    [PreserveSig]
    int SetArtist(nint text);
}

/// <summary>windows.media.h IMusicDisplayProperties2.</summary>
[GeneratedComInterface]
[Guid("00368462-97d3-44b9-b00f-008afcefaf18")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IMusicDisplayProperties2
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetAlbumTitle(nint* text);

    [PreserveSig]
    int SetAlbumTitle(nint text);
}

/// <summary>windows.media.h ISystemMediaTransportControlsTimelineProperties (TimeSpans).</summary>
[GeneratedComInterface]
[Guid("5125316a-c3a2-475b-8507-93534dc88f15")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISystemMediaTransportControlsTimelineProperties
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetStartTime(long* time);

    [PreserveSig]
    int SetStartTime(long time);

    [PreserveSig]
    int GetEndTime(long* time);

    [PreserveSig]
    int SetEndTime(long time);

    [PreserveSig]
    int GetMinSeekTime(long* time);

    [PreserveSig]
    int SetMinSeekTime(long time);

    [PreserveSig]
    int GetMaxSeekTime(long* time);

    [PreserveSig]
    int SetMaxSeekTime(long time);

    [PreserveSig]
    int GetPosition(long* time);

    [PreserveSig]
    int SetPosition(long time);
}

/// <summary>windows.media.h ISystemMediaTransportControlsButtonPressedEventArgs.</summary>
[GeneratedComInterface]
[Guid("b7f47116-a56f-4dc8-9e11-92031f4a87c2")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISystemMediaTransportControlsButtonPressedEventArgs
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetButton(int* button);
}

/// <summary>windows.media.h IPlaybackPositionChangeRequestedEventArgs.</summary>
[GeneratedComInterface]
[Guid("b4493f88-eb28-4961-9c14-335e44f3e125")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IPlaybackPositionChangeRequestedEventArgs
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetRequestedPlaybackPosition(long* time);
}

/// <summary>windows.storage.streams.h IRandomAccessStreamReferenceStatics.</summary>
[GeneratedComInterface]
[Guid("857309dc-3fbf-4e7d-986f-ef3b1a07a964")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IRandomAccessStreamReferenceStatics
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int CreateFromFile(nint file, nint* reference);

    [PreserveSig]
    int CreateFromUri(nint uri, nint* reference);

    [PreserveSig]
    int CreateFromStream(nint stream, nint* reference);
}

/// <summary>objidlbase.h IStream (its ISequentialStream methods first): the cover written into a WinRT stream.</summary>
[GeneratedComInterface]
[Guid("0000000c-0000-0000-C000-000000000046")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IComStream
{
    [PreserveSig]
    int Read(byte* buffer, uint count, uint* read);

    [PreserveSig]
    int Write(byte* buffer, uint count, uint* written);

    [PreserveSig]
    int Seek(long move, uint origin, ulong* position);
}

/// <summary>windows.storage.streams.h IRandomAccessStream: only its IID is used.</summary>
[GeneratedComInterface]
[Guid("905a0fe1-bc53-11df-8c49-001e4fc686da")]
[SupportedOSPlatform("windows")]
internal partial interface IRandomAccessStream;

/// <summary>objidlbase.h IAgileObject: our event handlers may be called on any thread.</summary>
[GeneratedComInterface]
[Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90")]
[SupportedOSPlatform("windows")]
internal partial interface IAgileObject;

/// <summary>windows.media.h ITypedEventHandler&lt;SystemMediaTransportControls, ButtonPressedEventArgs&gt;.</summary>
[GeneratedComInterface]
[Guid("0557e996-7b23-5bae-aa81-ea0d671143a4")]
[SupportedOSPlatform("windows")]
internal partial interface IButtonPressedHandler
{
    [PreserveSig]
    int Invoke(nint sender, nint args);
}

/// <summary>windows.media.h ITypedEventHandler&lt;SystemMediaTransportControls, PlaybackPositionChangeRequestedEventArgs&gt;.</summary>
[GeneratedComInterface]
[Guid("44e34f15-bdc0-50a7-ace4-39e91fb753f1")]
[SupportedOSPlatform("windows")]
internal partial interface IPositionRequestedHandler
{
    [PreserveSig]
    int Invoke(nint sender, nint args);
}
