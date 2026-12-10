using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using JGlancer.Core.Conversion;
using JGlancer.Platform.Windows.Com;

namespace JGlancer.Platform.Windows;

/// <summary>
/// Photos for Convert… (W-125): decoded through WIC as the viewer shows them (any format Windows reads — HEIC, camera
/// RAW —, EXIF orientation applied, a wide-gamut profile converted to sRGB), scaled down if asked (Fant), and encoded
/// by WIC as JPEG, PNG or TIFF. JPEG and TIFF get the camera facts of the original: its EXIF block (date taken,
/// exposure, lens), its GPS block unless left out, and the camera, date and author tags; the orientation is not
/// copied, as the pixels are upright now. PNG keeps transparency; JPEG lays it on white.
/// </summary>
[SupportedOSPlatform("windows")]
public static unsafe partial class WicPhotoConverter
{
    private const uint GenericRead = 0x80000000;
    private const int CacheOnDemand = 0;
    private const int InterpolationFant = 3;
    private const int EncoderNoCache = 2;
    private const uint StgmCreateWriteExclusive = 0x1000 | 0x1 | 0x10;
    private const uint FileAttributeNormal = 0x80;
    private const byte TiffLzw = 4;
    private static readonly Guid FactoryClass = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    private static readonly Guid PixelFormatBgr24 = new("6fddc324-4e03-4bfe-b185-3d77768dc90c");
    private static readonly Guid PixelFormatBgra32 = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");
    private static readonly Guid ContainerJpeg = new("19e4a5aa-5662-4fc5-a0c0-1758028e1057");
    private static readonly Guid ContainerPng = new("1b7cfaf4-713f-473c-bbcd-6137425faeaf");
    private static readonly Guid ContainerTiff = new("163bcc30-e2e9-4f0b-961d-a3e9fdb788a3");

    // IFD0 tags copied as they are: camera maker and model, the date the file was written, the software, the author
    // and the copyright. (Orientation, the size and the image's own structure are the new file's.)
    private static readonly ushort[] CopiedTags = [271, 272, 305, 306, 315, 33432];
    private const ushort ExifColorSpace = 40961;

    /// <summary>
    /// Writes <paramref name="source"/> to <paramref name="target"/> (which must not exist) as JPEG, PNG or TIFF.
    /// Throws when the photo cannot be read or written.
    /// </summary>
    public static void Convert(string source, string target, PhotoTarget format, ConvertQuality quality, int maxSide, bool removesLocation)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentException.ThrowIfNullOrEmpty(target);
        if (format is not (PhotoTarget.Jpeg or PhotoTarget.Png or PhotoTarget.Tiff))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "WIC writes JPEG, PNG and TIFF");
        }
        var factory = ComInterop.Create<IWICImagingFactory>(FactoryClass, typeof(IWICImagingFactory).GUID);
        var owned = new List<object> { factory };
        try
        {
            nint pointer;
            Check(factory.CreateDecoderFromFilename(Win32.LongPath(source), null, GenericRead, CacheOnDemand, &pointer));
            var decoder = Own<IWICBitmapDecoder>(pointer, owned);
            Check(decoder.GetFrame(0, &pointer));
            var frame = Own<IWICBitmapFrameDecode>(pointer, owned);
            var (pixels, width, height, converted) = Decode(factory, frame, maxSide, owned);
            Encode(factory, frame, target, format, quality, pixels, width, height, converted, removesLocation, owned);
        }
        finally
        {
            for (var i = owned.Count - 1; i >= 0; i--)
            {
                ComInterop.Release(owned[i]);
            }
        }
    }

    /// <summary>The frame as upright straight (not premultiplied) BGRA, at most <paramref name="maxSide"/> on its longest side.</summary>
    private static (byte[] Pixels, int Width, int Height, bool ColorConverted) Decode(
        IWICImagingFactory factory, IWICBitmapFrameDecode frame, int maxSide, List<object> owned)
    {
        uint width;
        uint height;
        Check(frame.GetSize(&width, &height));
        var orientation = WicPhotoReader.Orientation(frame);
        var turned = orientation >= 5;
        // The size is asked for upright; the scaler works on the stored (unturned) frame.
        var (uprightWidth, uprightHeight) = turned ? ((int)height, (int)width) : ((int)width, (int)height);
        var (newWidth, newHeight) = Conversions.PhotoSize(uprightWidth, uprightHeight, maxSide);
        var (scaledWidth, scaledHeight) = turned ? ((uint)newHeight, (uint)newWidth) : ((uint)newWidth, (uint)newHeight);
        IWICBitmapSource stage = frame;
        nint pointer;
        if (scaledWidth != width || scaledHeight != height)
        {
            Check(factory.CreateBitmapScaler(&pointer));
            var scaler = Own<IWICBitmapScaler>(pointer, owned);
            Check(scaler.Initialize(stage, scaledWidth, scaledHeight, InterpolationFant));
            stage = scaler;
        }
        var profile = WicColor.WideProfile(factory, frame, owned);
        if (profile is not null)
        {
            stage = WicColor.ToSrgb(factory, stage, profile, owned);
        }
        Check(factory.CreateFormatConverter(&pointer));
        var converter = Own<IWICFormatConverter>(pointer, owned);
        var format = PixelFormatBgra32;
        Check(converter.Initialize(stage, &format, 0, 0, 0, 0));
        var pixels = GC.AllocateUninitializedArray<byte>(checked((int)(scaledWidth * scaledHeight * 4)));
        fixed (byte* buffer = pixels)
        {
            Check(converter.CopyPixels(0, scaledWidth * 4, (uint)pixels.Length, buffer));
        }
        var (upright, outWidth, outHeight) = WicPhotoDecoder.Orient(pixels, (int)scaledWidth, (int)scaledHeight, orientation);
        return (upright, outWidth, outHeight, profile is not null);
    }

    private static void Encode(IWICImagingFactory factory, IWICBitmapFrameDecode source, string target, PhotoTarget format,
        ConvertQuality quality, byte[] pixels, int width, int height, bool colorConverted, bool removesLocation, List<object> owned)
    {
        var opaque = format == PhotoTarget.Jpeg || IsOpaque(pixels);
        var data = opaque ? ToBgr(pixels) : pixels;
        var bytesPerPixel = opaque ? 3 : 4;
        var container = format switch
        {
            PhotoTarget.Png => ContainerPng,
            PhotoTarget.Tiff => ContainerTiff,
            _ => ContainerJpeg,
        };
        nint stream;
        Check(SHCreateStreamOnFileEx(Win32.LongPath(target), StgmCreateWriteExclusive, FileAttributeNormal, 1, 0, &stream));
        try
        {
            nint pointer;
            Check(factory.CreateEncoder(&container, null, &pointer));
            var encoder = Own<IWICBitmapEncoder>(pointer, owned);
            Check(encoder.Initialize(stream, EncoderNoCache));
            nint bagPointer;
            Check(encoder.CreateNewFrame(&pointer, &bagPointer));
            var frame = Own<IWICBitmapFrameEncode>(pointer, owned);
            var bag = bagPointer == 0 ? null : Own<IPropertyBag2>(bagPointer, owned);
            if (bag is not null)
            {
                SetOptions(bag, format, quality);
            }
            Check(frame.Initialize(bagPointer));
            Check(frame.SetSize((uint)width, (uint)height));
            double dpiX;
            double dpiY;
            if (source.GetResolution(&dpiX, &dpiY) >= 0 && dpiX > 0 && dpiY > 0)
            {
                _ = frame.SetResolution(dpiX, dpiY);
            }
            var pixelFormat = opaque ? PixelFormatBgr24 : PixelFormatBgra32;
            var asked = pixelFormat;
            Check(frame.SetPixelFormat(&pixelFormat));
            if (pixelFormat != asked)
            {
                throw new NotSupportedException($"the {format} encoder does not take {asked}");
            }
            if (format != PhotoTarget.Png)
            {
                CopyCameraFacts(factory, source, frame, format == PhotoTarget.Jpeg ? "/app1/ifd" : "/ifd", colorConverted, removesLocation, owned);
            }
            var stride = (uint)(width * bytesPerPixel);
            fixed (byte* buffer = data)
            {
                Check(frame.WritePixels((uint)height, stride, (uint)data.Length, buffer));
            }
            Check(frame.Commit());
            Check(encoder.Commit());
        }
        finally
        {
            // The encoder holds the stream too; the file closes when both let go.
            Marshal.Release(stream);
        }
    }

    /// <summary>JPEG's quality; TIFF is compressed losslessly (LZW, which every program reads).</summary>
    private static void SetOptions(IPropertyBag2 bag, PhotoTarget format, ConvertQuality quality)
    {
        var (name, value) = format switch
        {
            PhotoTarget.Jpeg => ("ImageQuality", new Variant { Type = PropVariant.R4, Single = Conversions.JpegQuality(quality) }),
            PhotoTarget.Tiff => ("TiffCompressionMethod", new Variant { Type = PropVariant.UI1, Byte = TiffLzw }),
            _ => ((string?)null, default(Variant)),
        };
        if (name is null)
        {
            return;
        }
        var text = Marshal.StringToCoTaskMemUni(name);
        try
        {
            var property = new PropBag2 { Name = text };
            Check(bag.Write(1, &property, &value));
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    /// <summary>
    /// The original's EXIF block, its GPS block (unless <paramref name="removesLocation"/>) and camera, date and
    /// author tags into the new frame at <paramref name="root"/> ("/app1/ifd" in a JPEG, "/ifd" in a TIFF). Best
    /// effort: a photo whose metadata WIC cannot carry over is still written, without it.
    /// </summary>
    private static void CopyCameraFacts(IWICImagingFactory factory, IWICBitmapFrameDecode source, IWICBitmapFrameEncode target,
        string root, bool colorConverted, bool removesLocation, List<object> owned)
    {
        nint pointer;
        if (source.GetMetadataQueryReader(&pointer) < 0 || pointer == 0)
        {
            return;
        }
        var reader = Own<IWICMetadataQueryReader>(pointer, owned);
        if (target.GetMetadataQueryWriter(&pointer) < 0 || pointer == 0)
        {
            return;
        }
        var writer = Own<IWICMetadataQueryWriter>(pointer, owned);
        foreach (var sourceRoot in new[] { "/app1/ifd", "/ifd" })
        {
            if (!CopyBlock(factory, reader, writer, sourceRoot + "/exif", root + "/exif"))
            {
                continue;
            }
            if (!removesLocation)
            {
                CopyBlock(factory, reader, writer, sourceRoot + "/gps", root + "/gps");
            }
            foreach (var tag in CopiedTags)
            {
                CopyValue(reader, writer, $"{sourceRoot}/{{ushort={tag}}}", $"{root}/{{ushort={tag}}}");
            }
            if (colorConverted)
            {
                // The pixels are sRGB now, whatever the camera's EXIF said ("uncalibrated" for Display P3).
                var srgb = new PropVariant { Type = PropVariant.UI2, Int64 = 1 };
                _ = writer.SetMetadataByName($"{root}/exif/{{ushort={ExifColorSpace}}}", &srgb);
            }
            return;
        }
    }

    /// <summary>A nested metadata block (EXIF, GPS) copied whole; false when the original has none there.</summary>
    private static bool CopyBlock(IWICImagingFactory factory, IWICMetadataQueryReader reader, IWICMetadataQueryWriter writer, string from, string to)
    {
        var value = default(PropVariant);
        if (reader.GetMetadataByName(from, &value) < 0)
        {
            return false;
        }
        try
        {
            if (value.Type != PropVariant.Unknown || value.Pointer == 0)
            {
                return false;
            }
            var readerId = typeof(IWICMetadataQueryReader).GUID;
            if (Marshal.QueryInterface(value.Pointer, in readerId, out var blockReader) < 0)
            {
                return false;
            }
            try
            {
                nint copy;
                if (factory.CreateQueryWriterFromReader(blockReader, null, &copy) < 0 || copy == 0)
                {
                    return false;
                }
                try
                {
                    var block = new PropVariant { Type = PropVariant.Unknown, Pointer = copy };
                    return writer.SetMetadataByName(to, &block) >= 0;
                }
                finally
                {
                    Marshal.Release(copy);
                }
            }
            finally
            {
                Marshal.Release(blockReader);
            }
        }
        finally
        {
            value.Clear();
        }
    }

    private static void CopyValue(IWICMetadataQueryReader reader, IWICMetadataQueryWriter writer, string from, string to)
    {
        var value = default(PropVariant);
        if (reader.GetMetadataByName(from, &value) < 0)
        {
            return;
        }
        try
        {
            if (value.Type != PropVariant.Empty && value.Type != PropVariant.Unknown)
            {
                _ = writer.SetMetadataByName(to, &value);
            }
        }
        finally
        {
            value.Clear();
        }
    }

    /// <summary>True when no pixel is see-through (then 24-bit pixels are written, a third smaller).</summary>
    internal static bool IsOpaque(ReadOnlySpan<byte> bgra)
    {
        for (var i = 3; i < bgra.Length; i += 4)
        {
            if (bgra[i] != 255)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>BGRA to BGR, laid on white where the pixels are see-through (JPEG has no transparency).</summary>
    internal static byte[] ToBgr(ReadOnlySpan<byte> bgra)
    {
        var count = bgra.Length / 4;
        var bgr = GC.AllocateUninitializedArray<byte>(count * 3);
        for (var i = 0; i < count; i++)
        {
            var alpha = bgra[i * 4 + 3];
            for (var c = 0; c < 3; c++)
            {
                var value = bgra[i * 4 + c];
                bgr[i * 3 + c] = alpha == 255 ? value : (byte)((value * alpha + 255 * (255 - alpha) + 127) / 255);
            }
        }
        return bgr;
    }

    private static T Own<T>(nint pointer, List<object> owned)
        where T : class
    {
        var wrapped = ComInterop.Wrap<T>(pointer);
        owned.Add(wrapped);
        return wrapped;
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateStreamOnFileEx(string file, uint mode, uint attributes, int create, nint template, nint* stream);
}
