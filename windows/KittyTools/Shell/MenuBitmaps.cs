// 托盘菜单项前面的家族色符号、托盘图标右下角剩几条的数字角标（PLAN-v40 C2 C3；mac 菜单项的 SF 符号、StatusItem 的 BadgeDot .queue）。
// Win32 的菜单和托盘图标只认位图：功能图标的路径数据（FeatureIcons，"F1 …"）、圆点由 Core 的 IconRaster 算覆盖度（抗锯齿），
// Segoe 字形和数字用 GDI 画在黑底上取亮度当覆盖度（ANTIALIASED_QUALITY 是灰度抗锯齿），再按覆盖度把颜色叠上去。
// - 菜单项的位图是 32 位预乘 alpha（themed 菜单按 AC_SRC_ALPHA 贴），调用方在菜单销毁后 DeleteObject。
// - 托盘图标：从现成的图标取出直通 alpha 的 BGRA（GetIconInfo + GetDIBits），叠上圆点和数字，CreateIconIndirect 生成新的 HICON，调用方 DestroyIcon。
// 出错（GDI 句柄用光、取不出像素）一律返回 0，调用方照旧用没有符号 / 没有角标的样子。
using System.Globalization;
using System.Runtime.InteropServices;
using KittyTools.Core;
using Windows.UI;

namespace KittyTools;

internal static unsafe partial class MenuBitmaps
{
    private const uint DibRgbColors = 0;
    private const int Transparent = 1;
    private const uint AntialiasedQuality = 4;
    private const uint DefaultCharset = 1;
    private const uint DtCenter = 0x1;
    private const uint DtVCenter = 0x4;
    private const uint DtSingleLine = 0x20;
    private const uint DtNoPrefix = 0x800;

    private static readonly Dictionary<string, PathDataResult> Parsed = new(StringComparer.Ordinal);

    /// <summary>Segoe 的图标字体：Windows 11 是 Segoe Fluent Icons，Windows 10 是 Segoe MDL2 Assets（两者的码位大都一样）。</summary>
    private static string IconFont => Environment.OSVersion.Version.Build >= 22000 ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    /// <summary>菜单项前面的符号：size×size、32 位预乘 alpha 的 HBITMAP；glyph 是功能图标的路径数据或 Segoe 字形。取不到是 0。</summary>
    public static IntPtr Symbol(string glyph, Color color, int size)
    {
        if (size <= 0 || string.IsNullOrEmpty(glyph))
        {
            return IntPtr.Zero;
        }

        byte[] coverage;
        if (glyph.StartsWith("F1 ", StringComparison.Ordinal) || glyph.StartsWith("F0 ", StringComparison.Ordinal))
        {
            if (!Parsed.TryGetValue(glyph, out var path))
            {
                path = PathData.Parse(glyph);
                Parsed[glyph] = path;
            }

            // 功能图标 24 格：四边各留一成（同色块里的 0.6 太小，菜单里直接是符号）
            coverage = IconRaster.Path(path, size, 24, size * 0.08);
        }
        else
        {
            coverage = TextCoverage(glyph, IconFont, size, size, 400, 0, 0, size, size);
        }

        var pixels = new byte[size * size * 4];
        IconRaster.Over(pixels, coverage, color.R, color.G, color.B, premultiplied: true);
        return Bitmap(pixels, size, out _);
    }

    /// <summary>
    /// 托盘图标右下角的数字角标（mac：剪贴板蓝底白字，一位数 0.8、两位数 0.62 的字号，超过 99 写 99）：在 baseIcon 上叠好的新 HICON；
    /// 取不到像素是 0（调用方照旧用 baseIcon）。
    /// </summary>
    public static IntPtr Badge(IntPtr baseIcon, int count, int size, Color color)
    {
        if (IconPixels(baseIcon, size) is not { } pixels)
        {
            return IntPtr.Zero;
        }

        var diameter = Math.Max(7, (int)Math.Round(size * 0.6));
        var left = size - diameter;
        var radius = diameter / 2.0;
        IconRaster.Over(pixels, IconRaster.Disc(size, left + radius, left + radius, radius), color.R, color.G, color.B, premultiplied: false);
        var digits = count > 99 ? "99" : Math.Max(0, count).ToString(CultureInfo.InvariantCulture);
        var height = Math.Max(5, (int)Math.Round(diameter * (digits.Length > 1 ? 0.62 : 0.8)));
        var text = TextCoverage(digits, "Segoe UI", size, height, 700, left, left, size, size);
        IconRaster.Over(pixels, text, 255, 255, 255, premultiplied: false);
        return Icon(pixels, size);
    }

    /// <summary>在 size×size 的黑底上用白字画 text（放进那一块的正中），取每个像素的亮度当覆盖度。</summary>
    private static byte[] TextCoverage(string text, string face, int size, int height, int weight, int left, int top, int right, int bottom)
    {
        var coverage = new byte[size * size];
        var dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            return coverage;
        }

        var header = Header(size);
        var bitmap = CreateDIBSection(dc, &header, DibRgbColors, out var bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero || bits == IntPtr.Zero)
        {
            DeleteDC(dc);
            return coverage;
        }

        var oldBitmap = SelectObject(dc, bitmap);
        var buffer = new Span<byte>((void*)bits, size * size * 4);
        buffer.Clear();
        var font = CreateFontW(-height, 0, 0, 0, weight, 0, 0, 0, DefaultCharset, 0, 0, AntialiasedQuality, 0, face);
        var oldFont = font == IntPtr.Zero ? IntPtr.Zero : SelectObject(dc, font);
        SetTextColor(dc, 0x00FFFFFF);
        SetBkMode(dc, Transparent);
        var rect = new Rect { Left = left, Top = top, Right = right, Bottom = bottom };
        DrawTextW(dc, text, text.Length, &rect, DtCenter | DtVCenter | DtSingleLine | DtNoPrefix);
        GdiFlush();
        for (var index = 0; index < coverage.Length; index++)
        {
            coverage[index] = Math.Max(buffer[index * 4], Math.Max(buffer[index * 4 + 1], buffer[index * 4 + 2]));
        }

        if (font != IntPtr.Zero)
        {
            SelectObject(dc, oldFont);
            DeleteObject(font);
        }

        SelectObject(dc, oldBitmap);
        DeleteObject(bitmap);
        DeleteDC(dc);
        return coverage;
    }

    /// <summary>BGRA 像素做成一张 32 位、从上往下的 DIB（HBITMAP）。</summary>
    private static IntPtr Bitmap(byte[] pixels, int size, out IntPtr bits)
    {
        var header = Header(size);
        var bitmap = CreateDIBSection(IntPtr.Zero, &header, DibRgbColors, out bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero || bits == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        pixels.AsSpan().CopyTo(new Span<byte>((void*)bits, pixels.Length));
        GdiFlush();
        return bitmap;
    }

    /// <summary>直通 alpha 的 BGRA 做成 HICON（AND 掩码全 0，透明全靠 alpha）。</summary>
    private static IntPtr Icon(byte[] pixels, int size)
    {
        var color = Bitmap(pixels, size, out _);
        if (color == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var mask = CreateBitmap(size, size, 1, 1, IntPtr.Zero);
        var info = new IconInfo { IsIcon = 1, Mask = mask, Color = color };
        var icon = CreateIconIndirect(&info);
        DeleteObject(color);
        if (mask != IntPtr.Zero)
        {
            DeleteObject(mask);
        }

        return icon;
    }

    /// <summary>
    /// 图标的像素（size×size、直通 alpha 的 BGRA）：颜色位图带 alpha 就用它的；整张 alpha 都是 0（老式的掩码图标）就按 AND 掩码补透明。取不到是 null。
    /// </summary>
    private static byte[]? IconPixels(IntPtr icon, int size)
    {
        if (icon == IntPtr.Zero || GetIconInfo(icon, out var info) == 0)
        {
            return null;
        }

        try
        {
            var pixels = ReadBitmap(info.Color, size);
            if (pixels is null)
            {
                return null;
            }

            var hasAlpha = false;
            for (var index = 3; index < pixels.Length; index += 4)
            {
                if (pixels[index] != 0)
                {
                    hasAlpha = true;
                    break;
                }
            }

            if (!hasAlpha && ReadBitmap(info.Mask, size) is { } mask)
            {
                for (var index = 0; index < pixels.Length; index += 4)
                {
                    // AND 掩码：黑 = 不透明、白 = 透明
                    pixels[index + 3] = mask[index] == 0 ? (byte)255 : (byte)0;
                }
            }

            return pixels;
        }
        finally
        {
            if (info.Color != IntPtr.Zero)
            {
                DeleteObject(info.Color);
            }

            if (info.Mask != IntPtr.Zero)
            {
                DeleteObject(info.Mask);
            }
        }
    }

    /// <summary>位图读成 size×size、32 位、从上往下的 BGRA。</summary>
    private static byte[]? ReadBitmap(IntPtr bitmap, int size)
    {
        if (bitmap == IntPtr.Zero)
        {
            return null;
        }

        var dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var header = Header(size);
            var pixels = new byte[size * size * 4];
            fixed (byte* target = pixels)
            {
                return GetDIBits(dc, bitmap, 0, (uint)size, target, &header, DibRgbColors) > 0 ? pixels : null;
            }
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    private static BitmapInfoHeader Header(int size) => new()
    {
        Size = (uint)sizeof(BitmapInfoHeader),
        Width = size,
        Height = -size,
        Planes = 1,
        BitCount = 32,
        Compression = 0,
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon;
        public uint HotspotX;
        public uint HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr dc, IntPtr gdiObject);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteObject(IntPtr gdiObject);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateDIBSection(IntPtr dc, BitmapInfoHeader* info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateBitmap(int width, int height, uint planes, uint bitCount, IntPtr bits);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, void* bits, BitmapInfoHeader* info, uint usage);

    [LibraryImport("gdi32.dll", EntryPoint = "CreateFontW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateFontW(
        int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut, uint charset,
        uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);

    [LibraryImport("gdi32.dll")]
    private static partial uint SetTextColor(IntPtr dc, uint color);

    [LibraryImport("gdi32.dll")]
    private static partial int SetBkMode(IntPtr dc, int mode);

    [LibraryImport("gdi32.dll")]
    private static partial int GdiFlush();

    [LibraryImport("user32.dll", EntryPoint = "DrawTextW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int DrawTextW(IntPtr dc, string text, int count, Rect* rect, uint format);

    [LibraryImport("user32.dll")]
    private static partial int GetIconInfo(IntPtr icon, out IconInfo info);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreateIconIndirect(IconInfo* info);
}
