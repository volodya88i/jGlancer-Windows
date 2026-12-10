using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace JGlancer.Platform.Windows.Com;

// Windows' text recognition (Windows.Media.Ocr) through raw WinRT ABI interfaces, NativeAOT-safe (W-128). Every
// interface derives from IInspectable: its three methods come first. IIDs from the SDK headers (winrt\
// windows.media.ocr.h, windows.graphics.imaging.h, windows.security.cryptography.h, windows.globalization.h,
// asyncinfo.h); the parameterized ones (IAsyncOperation<OcrResult>, IVectorView<OcrLine>) are the instances the headers
// declare. Methods after the last one used are left out.

/// <summary>windows.media.ocr.h IOcrEngineStatics.</summary>
[GeneratedComInterface]
[Guid("5bffa85a-3384-3540-9940-699120d428a8")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IOcrEngineStatics
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetMaxImageDimension(uint* value);

    [PreserveSig]
    int GetAvailableRecognizerLanguages(nint* value);

    [PreserveSig]
    int IsLanguageSupported(nint language, byte* result);

    [PreserveSig]
    int TryCreateFromLanguage(nint language, nint* engine);

    [PreserveSig]
    int TryCreateFromUserProfileLanguages(nint* engine);
}

/// <summary>windows.media.ocr.h IOcrEngine.</summary>
[GeneratedComInterface]
[Guid("5a14bc41-5b76-3140-b680-8825562683ac")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IOcrEngine
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int RecognizeAsync(nint softwareBitmap, nint* operation);

    [PreserveSig]
    int GetRecognizerLanguage(nint* language);
}

/// <summary>asyncinfo.h IAsyncInfo.</summary>
[GeneratedComInterface]
[Guid("00000036-0000-0000-C000-000000000046")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IAsyncInfo
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetId(uint* id);

    /// <summary>AsyncStatus: 0 started, 1 completed, 2 canceled, 3 error.</summary>
    [PreserveSig]
    int GetStatus(int* status);

    [PreserveSig]
    int GetErrorCode(int* error);

    [PreserveSig]
    int Cancel();

    [PreserveSig]
    int Close();
}

/// <summary>windows.media.ocr.h IAsyncOperation&lt;OcrResult&gt;.</summary>
[GeneratedComInterface]
[Guid("c7d7118e-ae36-59c0-ac76-7badee711c8b")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IAsyncOperationOfOcrResult
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int PutCompleted(nint handler);

    [PreserveSig]
    int GetCompleted(nint* handler);

    [PreserveSig]
    int GetResults(nint* result);
}

/// <summary>windows.media.ocr.h IOcrResult.</summary>
[GeneratedComInterface]
[Guid("9bd235b2-175b-3d6a-92e2-388c206e2f63")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IOcrResult
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetLines(nint* lines);

    /// <summary>IReference&lt;double&gt;: degrees clockwise, or null for level text.</summary>
    [PreserveSig]
    int GetTextAngle(nint* angle);
}

/// <summary>windows.foundation.h Rect.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WinRtRect
{
    public float X;
    public float Y;
    public float Width;
    public float Height;
}

/// <summary>windows.media.ocr.h IReference&lt;double&gt;.</summary>
[GeneratedComInterface]
[Guid("2f2d6c29-5473-5f3e-92e7-96572bb990e2")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IReferenceOfDouble
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetValue(double* value);
}

/// <summary>windows.media.ocr.h IVectorView&lt;OcrWord&gt;.</summary>
[GeneratedComInterface]
[Guid("805a60c7-df4f-527c-86b2-e29e439a83d2")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IVectorViewOfOcrWord
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetAt(uint index, nint* word);

    [PreserveSig]
    int GetSize(uint* size);
}

/// <summary>windows.media.ocr.h IOcrWord.</summary>
[GeneratedComInterface]
[Guid("3c2a477a-5cd9-3525-ba2a-23d1e0a68a1d")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IOcrWord
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetBoundingRect(WinRtRect* rect);

    [PreserveSig]
    int GetText(nint* text);
}

/// <summary>windows.media.ocr.h IVectorView&lt;OcrLine&gt;.</summary>
[GeneratedComInterface]
[Guid("60c76eac-8875-5ddb-a19b-65a3936279ea")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IVectorViewOfOcrLine
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetAt(uint index, nint* line);

    [PreserveSig]
    int GetSize(uint* size);
}

/// <summary>windows.media.ocr.h IVectorView&lt;Language&gt;.</summary>
[GeneratedComInterface]
[Guid("144b0f3d-2d59-5dd2-b012-908ec3e06435")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IVectorViewOfLanguage
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetAt(uint index, nint* language);

    [PreserveSig]
    int GetSize(uint* size);
}

/// <summary>windows.media.ocr.h IOcrLine.</summary>
[GeneratedComInterface]
[Guid("0043a16f-e31f-3a24-899c-d444bd088124")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IOcrLine
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetWords(nint* words);

    [PreserveSig]
    int GetText(nint* text);
}

/// <summary>windows.globalization.h ILanguage.</summary>
[GeneratedComInterface]
[Guid("ea79a752-f7c2-4265-b1bd-c4dec4e4f080")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ILanguage
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int GetLanguageTag(nint* tag);
}

/// <summary>windows.graphics.imaging.h ISoftwareBitmapStatics.</summary>
[GeneratedComInterface]
[Guid("df0385db-672f-4a9d-806e-c2442f343e86")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ISoftwareBitmapStatics
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int Copy(nint source, nint* value);

    [PreserveSig]
    int Convert(nint source, int format, nint* value);

    [PreserveSig]
    int ConvertWithAlpha(nint source, int format, int alpha, nint* value);

    /// <summary>A bitmap holding a copy of <paramref name="buffer"/> (BitmapPixelFormat: 87 Bgra8).</summary>
    [PreserveSig]
    int CreateCopyFromBuffer(nint buffer, int format, int width, int height, nint* value);
}

/// <summary>windows.security.cryptography.h ICryptographicBufferStatics: an IBuffer from bytes.</summary>
[GeneratedComInterface]
[Guid("320b7e22-3cb0-4cdf-8663-1d28910065eb")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface ICryptographicBufferStatics
{
    [PreserveSig]
    int GetIids(uint* count, Guid** iids);

    [PreserveSig]
    int GetRuntimeClassName(nint* name);

    [PreserveSig]
    int GetTrustLevel(int* level);

    [PreserveSig]
    int Compare(nint first, nint second, byte* equal);

    [PreserveSig]
    int GenerateRandom(uint length, nint* buffer);

    [PreserveSig]
    int GenerateRandomNumber(uint* value);

    [PreserveSig]
    int CreateFromByteArray(uint length, byte* value, nint* buffer);
}

/// <summary>WinRT activation and strings (combase.dll).</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WinRt
{
    private const int MultiThreaded = 1;

    /// <summary>The activation factory of <paramref name="className"/> as <typeparamref name="T"/>; null when Windows has none.</summary>
    public static T? Factory<T>(string className)
        where T : class
    {
        var name = Create(className);
        try
        {
            var interfaceId = typeof(T).GUID;
            nint factory;
            return RoGetActivationFactory(name, &interfaceId, &factory) < 0 || factory == 0 ? null : ComInterop.Wrap<T>(factory);
        }
        finally
        {
            _ = WindowsDeleteString(name);
        }
    }

    /// <summary>Wraps <paramref name="pointer"/> (taking over its reference) as <typeparamref name="T"/> after asking for it.</summary>
    public static T? As<T>(nint pointer)
        where T : class
    {
        if (pointer == 0)
        {
            return null;
        }
        var interfaceId = typeof(T).GUID;
        nint wanted;
        var result = Marshal.QueryInterface(pointer, in interfaceId, out wanted);
        Marshal.Release(pointer);
        return result < 0 || wanted == 0 ? null : ComInterop.Wrap<T>(wanted);
    }

    /// <summary>A new instance of <paramref name="className"/> as <typeparamref name="T"/>; null when Windows has none.</summary>
    public static T? Activate<T>(string className)
        where T : class =>
        As<T>(Instance(className));

    /// <summary>A new instance of <paramref name="className"/> (its IInspectable, which the caller releases); 0 when Windows has none.</summary>
    public static nint Instance(string className)
    {
        var name = Create(className);
        try
        {
            nint instance;
            return RoActivateInstance(name, &instance) < 0 ? 0 : instance;
        }
        finally
        {
            _ = WindowsDeleteString(name);
        }
    }

    /// <summary>
    /// <paramref name="pointer"/> (borrowed: its reference stays the caller's) as <typeparamref name="T"/>; null when it
    /// is not one.
    /// </summary>
    public static T? Query<T>(nint pointer)
        where T : class
    {
        if (pointer == 0)
        {
            return null;
        }
        var interfaceId = typeof(T).GUID;
        return Marshal.QueryInterface(pointer, in interfaceId, out var wanted) < 0 || wanted == 0 ? null : ComInterop.Wrap<T>(wanted);
    }

    /// <summary>An HSTRING of <paramref name="text"/> to pass in; free it with <see cref="Free"/>.</summary>
    public static nint String(string text) => Create(text);

    public static void Free(nint text) => _ = WindowsDeleteString(text);

    /// <summary>The text of an HSTRING, which is then freed.</summary>
    public static string Take(nint text)
    {
        if (text == 0)
        {
            return "";
        }
        try
        {
            uint length;
            var buffer = WindowsGetStringRawBuffer(text, &length);
            return buffer is null ? "" : new string(buffer, 0, (int)length);
        }
        finally
        {
            _ = WindowsDeleteString(text);
        }
    }

    /// <summary>Joins this thread to the Windows Runtime (multithreaded); pair with <see cref="Leave"/>.</summary>
    public static bool Enter() => RoInitialize(MultiThreaded) >= 0;

    public static void Leave() => RoUninitialize();

    private static nint Create(string text)
    {
        nint result;
        fixed (char* chars = text)
        {
            Marshal.ThrowExceptionForHR(WindowsCreateString(chars, (uint)text.Length, &result));
        }
        return result;
    }

    [LibraryImport("combase.dll")]
    private static partial int RoGetActivationFactory(nint className, Guid* interfaceId, nint* factory);

    [LibraryImport("combase.dll")]
    private static partial int RoActivateInstance(nint className, nint* instance);

    [LibraryImport("combase.dll")]
    private static partial int RoInitialize(int type);

    [LibraryImport("combase.dll")]
    private static partial void RoUninitialize();

    [LibraryImport("combase.dll")]
    private static partial int WindowsCreateString(char* text, uint length, nint* result);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(nint text);

    [LibraryImport("combase.dll")]
    private static partial char* WindowsGetStringRawBuffer(nint text, uint* length);
}
