using System.Runtime.InteropServices;

namespace JGlancer.Platform.Tests;

/// <summary>A picture of black text on white, drawn with GDI and saved as a BMP (text recognition tests).</summary>
internal static partial class TextPicture
{
    private const int Width = 900;
    private const int LineHeight = 90;

    public static void Write(string path, IReadOnlyList<string> lines)
    {
        var height = Math.Max(1, lines.Count) * LineHeight + LineHeight;
        var info = new BitmapInfoHeader
        {
            Size = Marshal.SizeOf<BitmapInfoHeader>(),
            Width = Width,
            Height = -height,
            Planes = 1,
            BitCount = 32,
        };
        var context = CreateCompatibleDC(0);
        var bitmap = CreateDIBSection(context, ref info, 0, out var bits, 0, 0);
        var font = CreateFontW(-56, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        try
        {
            var oldBitmap = SelectObject(context, bitmap);
            var oldFont = SelectObject(context, font);
            var pixels = new byte[Width * height * 4];
            Array.Fill(pixels, (byte)255);
            Marshal.Copy(pixels, 0, bits, pixels.Length);
            _ = SetBkMode(context, 1);
            _ = SetTextColor(context, 0);
            for (var i = 0; i < lines.Count; i++)
            {
                _ = TextOutW(context, 40, LineHeight / 2 + i * LineHeight, lines[i], lines[i].Length);
            }
            _ = GdiFlush();
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            SelectObject(context, oldFont);
            SelectObject(context, oldBitmap);
            using var file = new BinaryWriter(File.Create(path));
            file.Write((byte)'B');
            file.Write((byte)'M');
            file.Write(54 + pixels.Length);
            file.Write(0);
            file.Write(54);
            file.Write(40);
            file.Write(Width);
            file.Write(-height);
            file.Write((short)1);
            file.Write((short)32);
            file.Write(0);
            file.Write(pixels.Length);
            file.Write(2835);
            file.Write(2835);
            file.Write(0);
            file.Write(0);
            // GDI leaves the fourth byte at 0: the picture is opaque.
            for (var i = 3; i < pixels.Length; i += 4)
            {
                pixels[i] = 255;
            }
            file.Write(pixels);
        }
        finally
        {
            _ = DeleteObject(font);
            _ = DeleteObject(bitmap);
            _ = DeleteDC(context);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleDC(nint context);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateDIBSection(nint context, ref BitmapInfoHeader info, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic,
        uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);

    [LibraryImport("gdi32.dll")]
    private static partial nint SelectObject(nint context, nint item);

    [LibraryImport("gdi32.dll")]
    private static partial int SetBkMode(nint context, int mode);

    [LibraryImport("gdi32.dll")]
    private static partial uint SetTextColor(nint context, uint color);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TextOutW(nint context, int x, int y, string text, int length);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GdiFlush();

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint item);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(nint context);
}
