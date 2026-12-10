using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace JGlancer.Platform.Windows.Com;

// WIC's encoding side (Convert…, W-125), vtables from wincodec.h and ocidl.h of the Windows SDK.

/// <summary>wincodec.h IWICBitmapEncoder.</summary>
[GeneratedComInterface]
[Guid("00000103-a8f2-4877-ba0a-fd2b6645fb94")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IWICBitmapEncoder
{
    /// <summary><paramref name="stream"/> is an IStream; cache option 2 = no cache.</summary>
    [PreserveSig]
    int Initialize(nint stream, int cacheOption);

    [PreserveSig]
    int GetContainerFormat(Guid* format);

    [PreserveSig]
    int GetEncoderInfo(nint* info);

    [PreserveSig]
    int SetColorContexts(uint count, nint* contexts);

    [PreserveSig]
    int SetPalette(nint palette);

    [PreserveSig]
    int SetThumbnail(nint thumbnail);

    [PreserveSig]
    int SetPreview(nint preview);

    /// <summary>A new frame and the property bag of its encoder options (both to release).</summary>
    [PreserveSig]
    int CreateNewFrame(nint* frame, nint* options);

    [PreserveSig]
    int Commit();

    [PreserveSig]
    int GetMetadataQueryWriter(nint* writer);
}

/// <summary>wincodec.h IWICBitmapFrameEncode.</summary>
[GeneratedComInterface]
[Guid("00000105-a8f2-4877-ba0a-fd2b6645fb94")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IWICBitmapFrameEncode
{
    [PreserveSig]
    int Initialize(nint options);

    [PreserveSig]
    int SetSize(uint width, uint height);

    [PreserveSig]
    int SetResolution(double dpiX, double dpiY);

    /// <summary>Asks for a pixel format; the encoder writes back the one it takes.</summary>
    [PreserveSig]
    int SetPixelFormat(Guid* format);

    [PreserveSig]
    int SetColorContexts(uint count, nint* contexts);

    [PreserveSig]
    int SetPalette(nint palette);

    [PreserveSig]
    int SetThumbnail(nint thumbnail);

    [PreserveSig]
    int WritePixels(uint lineCount, uint stride, uint bufferSize, byte* pixels);

    [PreserveSig]
    int WriteSource(nint source, nint rect);

    [PreserveSig]
    int Commit();

    [PreserveSig]
    int GetMetadataQueryWriter(nint* writer);
}

/// <summary>wincodec.h IWICMetadataQueryWriter (with the reader's methods first, as it derives from it).</summary>
[GeneratedComInterface]
[Guid("A721791A-0DEF-4d06-BD91-2118BF1DB10B")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IWICMetadataQueryWriter
{
    [PreserveSig]
    int GetContainerFormat(Guid* format);

    [PreserveSig]
    int GetLocation(uint maxLength, char* namespaceName, uint* actualLength);

    [PreserveSig]
    int GetMetadataByName([MarshalAs(UnmanagedType.LPWStr)] string name, PropVariant* value);

    [PreserveSig]
    int GetEnumerator(nint* enumerator);

    [PreserveSig]
    int SetMetadataByName([MarshalAs(UnmanagedType.LPWStr)] string name, PropVariant* value);

    [PreserveSig]
    int RemoveMetadataByName([MarshalAs(UnmanagedType.LPWStr)] string name);
}

/// <summary>ocidl.h IPropertyBag2: an encoder's options ("ImageQuality", "TiffCompressionMethod").</summary>
[GeneratedComInterface]
[Guid("22F55882-280B-11d0-A8A9-00A0C90C2004")]
[SupportedOSPlatform("windows")]
internal unsafe partial interface IPropertyBag2
{
    [PreserveSig]
    int Read(uint count, PropBag2* properties, nint errorLog, Variant* values, int* errors);

    [PreserveSig]
    int Write(uint count, PropBag2* properties, Variant* values);
}

/// <summary>ocidl.h PROPBAG2: a property's name (the rest stays zero for writing).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PropBag2
{
    public uint Type;
    public ushort VariantType;
    public ushort ClipboardFormat;
    public uint Hint;
    public nint Name;
    public Guid ClassId;
}

/// <summary>A VARIANT (x64 / arm64, 24 bytes) holding a float or a byte.</summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct Variant
{
    [FieldOffset(0)]
    public ushort Type;

    [FieldOffset(8)]
    public float Single;

    [FieldOffset(8)]
    public byte Byte;
}
