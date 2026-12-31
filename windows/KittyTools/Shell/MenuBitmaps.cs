// 托盘菜单项前面的家族色符号（PLAN-v40 C3，mac 菜单项的 SF 符号）、托盘图标（PLAN-v54：单色剪影 / 彩色应用图标，加上录制、状态屏、粘贴队列、
// 暂停记录的角标和有新版本的小圆点，mac StatusItem；原来录制、暂停是两张现成的 .ico）。
// Win32 的菜单和托盘图标只认位图：功能图标的路径数据（FeatureIcons，"F1 …"）、圆点由 Core 的 IconRaster 算覆盖度（抗锯齿），
// Segoe 字形和数字用 GDI 画在黑底上取亮度当覆盖度（ANTIALIASED_QUALITY 是灰度抗锯齿），再按覆盖度把颜色叠上去。
// - 菜单项的位图是 32 位预乘 alpha（themed 菜单按 AC_SRC_ALPHA 贴），调用方在菜单销毁后 DeleteObject。
// - 托盘图标：剪影直接画；彩色的从应用图标取出直通 alpha 的 BGRA（GetIconInfo + GetDIBits），叠上角标，CreateIconIndirect 生成新的 HICON，调用方 DestroyIcon。
// 出错（GDI 句柄用光、取不出像素）一律返回 0，调用方照旧用没有符号 / 应用图标的样子。
using System.Globalization;
using System.Runtime.InteropServices;
using KittyTools.Core;
using Windows.UI;

namespace KittyTools;

/// <summary>托盘图标右下角的角标：同时只露一个，录制 > 状态屏 > 粘贴队列 > 暂停记录剪贴板（mac StatusItem.corner，录制 mac 是另一项）。</summary>
internal enum TrayBadge
{
    None,
    Recording,
    StatusScreen,
    Queue,
    Paused,
}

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
            // 功能图标 24 格：四边各留一成（同色块里的 0.6 太小，菜单里直接是符号）
            coverage = IconRaster.Path(PathOf(glyph), size, 24, size * 0.08);
        }
        else
        {
            coverage = TextCoverage(glyph, IconFont, size, size, 400, 0, 0, size, size);
        }

        var pixels = new byte[size * size * 4];
        IconRaster.Over(pixels, coverage, color.R, color.G, color.B, premultiplied: true);
        return Bitmap(pixels, size, out _);
    }

    /// <summary>画好的一张小图（size×size 的 BGRA、预乘 alpha，状态屏的表情）做成菜单项前面的 HBITMAP。取不到是 0。</summary>
    public static IntPtr Picture(byte[] pixels, int size) => Bitmap(pixels, size, out _);

    /// <summary>
    /// 托盘图标（PLAN-v54）：底是彩色的应用图标（app），没给就是单色剪影（ink）；右下角一个角标（mac StatusItem 的 BadgeDot：家族色圆底 + 白色的
    /// 数字 / 两竖 / 举手，录制是一颗红点），右上角一颗强调色小圆点（有新版本，update）。角标、圆点周围挖一圈缝，16 像素时也分得清。
    /// 取不到像素、建不出图标是 0（调用方退回应用图标），返回的 HICON 由调用方 DestroyIcon。
    /// </summary>
    public static IntPtr TrayIcon(IntPtr app, Color ink, int size, TrayBadge badge, int count, Color? update)
        => TrayPixels(app, ink, size, badge, count, update) is { } pixels ? Icon(pixels, size) : IntPtr.Zero;

    /// <summary>托盘图标动画的一帧（TrayMotion.cs）：TrayPixels 那一张绕正中缩到 scale、整张淡到 opacity。建不出是 0，返回的 HICON 由调用方 DestroyIcon。</summary>
    public static IntPtr TrayFrame(byte[] pixels, double scale, double opacity)
    {
        var size = (int)Math.Sqrt(pixels.Length / 4);
        return Icon(IconRaster.Frame(pixels, size, scale, opacity), size);
    }

    /// <summary>托盘图标的像素（size×size、直通 alpha 的 BGRA；截图自检拿它排样张）。取不到应用图标的像素是 null。</summary>
    public static byte[]? TrayPixels(IntPtr app, Color ink, int size, TrayBadge badge, int count, Color? update)
    {
        byte[] pixels;
        if (app == IntPtr.Zero)
        {
            pixels = new byte[size * size * 4];
            IconRaster.Over(pixels, IconRaster.Path(PathOf(TrayGlyph.Data), size, TrayGlyph.Grid), ink.R, ink.G, ink.B, premultiplied: false);
        }
        else if (IconPixels(app, size) is { } read)
        {
            pixels = read;
        }
        else
        {
            return null;
        }

        if (badge != TrayBadge.None)
        {
            // mac 是图标高的 9 / 16；要写数字的大一点
            var diameter = Math.Max(7, (int)Math.Round(size * (badge == TrayBadge.Queue ? 0.6 : 0.5)));
            var left = size - diameter;
            Dot(pixels, size, left, left, diameter, badge switch
            {
                TrayBadge.Recording => Theme.Argb(255, 0xFF, 0x3B, 0x30),
                TrayBadge.StatusScreen => Theme.Family.For("statusScreen"),
                TrayBadge.Queue => Theme.Family.For("clipboard"),
                _ => Theme.Argb(255, 0x8E, 0x8E, 0x93),
            });
            switch (badge)
            {
                case TrayBadge.Queue:
                    // 一位数 0.8、两位数 0.62 的字号，超过 99 写 99（mac 同）
                    var digits = count > 99 ? "99" : Math.Max(0, count).ToString(CultureInfo.InvariantCulture);
                    var height = Math.Max(5, (int)Math.Round(diameter * (digits.Length > 1 ? 0.62 : 0.8)));
                    IconRaster.Over(pixels, TextCoverage(digits, "Segoe UI", size, height, 700, left, left, size, size), 255, 255, 255, premultiplied: false);
                    break;
                case TrayBadge.Paused:
                    IconRaster.Over(pixels, IconRaster.Placed(PathOf(PauseBars), size, left, left, diameter / 100.0), 255, 255, 255, premultiplied: false);
                    break;
                case TrayBadge.StatusScreen:
                    // 举手占圆底的七成多，摆在正中
                    var hand = diameter * 0.76;
                    var inset = left + (diameter - hand) / 2;
                    IconRaster.Over(pixels, IconRaster.Placed(PathOf(StatusScreenView.RaisedHand), size, inset, inset, hand / 24), 255, 255, 255, premultiplied: false);
                    break;
            }
        }

        if (update is { } accent)
        {
            // mac 直径 6 / 16
            var diameter = Math.Max(5, (int)Math.Round(size * 0.375));
            Dot(pixels, size, size - diameter, 0, diameter, accent);
        }

        return pixels;
    }

    /// <summary>暂停的两竖（圆底的直径算 100 格；宽 16、高 46、左右各偏 13，mac BadgeDot.drawPause）。</summary>
    private const string PauseBars = "F1 M29,27L45,27L45,73L29,73Z M55,27L71,27L71,73L55,73Z";

    /// <summary>一颗圆点：先把底下的挖掉大一圈（每 16 像素 1 像素的缝），再画上。</summary>
    private static void Dot(byte[] pixels, int size, double left, double top, double diameter, Color color)
    {
        var radius = diameter / 2;
        IconRaster.Erase(pixels, IconRaster.Disc(size, left + radius, top + radius, radius + size / 16.0));
        IconRaster.Over(pixels, IconRaster.Disc(size, left + radius, top + radius, radius), color.R, color.G, color.B, premultiplied: false);
    }

    private static PathDataResult PathOf(string data)
    {
        if (!Parsed.TryGetValue(data, out var path))
        {
            path = PathData.Parse(data);
            Parsed[data] = path;
        }

        return path;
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
