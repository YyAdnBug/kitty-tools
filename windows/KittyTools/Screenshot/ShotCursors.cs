// 截图遮罩里的光标（PLAN-v63，照 mac refreshCursor / TextRow.cursor）：张开的手（能拖的地方）、握着的手（正拖着）、箭头带加号（按住 Alt 拖副本）、
// 和荧光笔一样高的竖条。Windows 的系统光标里没有这四个（带加号的在 ole32 里，只有拖放用），所以两只手和竖条自己用 Win2D 画成位图、
// CreateIconIndirect 做成 HCURSOR，再经 IInputCursorStaticsInterop::CreateFromHCursor 换成 WinUI 的 InputCursor（它拷一份，HCURSOR 当场就能放）。
// 手的大小跟着屏幕缩放和系统设置里「鼠标指针大小」。哪一步不成都退回系统光标（SizeAll / 十字），不影响用。
// 同一种光标只做一次、一直留着：遮罩按「是不是同一个对象」判断要不要换；留着也免得正用着的被回收（issue #127）。只在 UI 线程上用。
using System.Numerics;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI;
using Microsoft.UI.Input;
using Windows.UI;

namespace KittyTools;

internal static partial class ShotCursors
{
    private static readonly Dictionary<InputSystemCursorShape, InputCursor> Shapes = new();
    private static readonly Dictionary<(bool Closed, double Scale), InputCursor> Hands = new();
    private static InputCursor? _copy;
    private static (double Height, uint Color, double Scale, InputCursor Cursor)? _bar;

    public static InputCursor System(InputSystemCursorShape shape)
    {
        if (!Shapes.TryGetValue(shape, out var cursor))
        {
            Shapes[shape] = cursor = InputSystemCursor.Create(shape);
        }

        return cursor;
    }

    /// <summary>张开的手 / 握着的手。</summary>
    public static InputCursor Hand(bool closed, double scale)
    {
        if (!Hands.TryGetValue((closed, scale), out var cursor))
        {
            var unit = scale * PointerSize;
            var side = (int)Math.Ceiling(24 * unit);
            Hands[(closed, scale)] = cursor = Make(side, side, ds => DrawHand(ds, closed, (float)unit)) ?? System(InputSystemCursorShape.SizeAll);
        }

        return cursor;
    }

    /// <summary>箭头带加号（mac dragCopy）：拖放时「复制」的那一个，在 ole32 里。</summary>
    public static InputCursor Copy(double scale)
    {
        try
        {
            return _copy ??= InputDesktopResourceCursor.CreateFromModule("ole32.dll", 3);
        }
        catch (Exception ex)
        {
            Log.Error("shot.cursor-copy", ex);
            return _copy = Hand(closed: true, scale);
        }
    }

    /// <summary>荧光笔：和这一笔一样高的竖条（mac：宽 9、圆角 2、颜色 0.7、1 宽 0.55 的黑边），落笔前就看得出会涂多高。只留最近一个。</summary>
    public static InputCursor Bar(double height, uint argb, double scale)
    {
        height = Math.Clamp(height, 6, 120);
        if (_bar is { } last && (last.Height, last.Color, last.Scale) == (height, argb, scale))
        {
            return last.Cursor;
        }

        var cursor = Make((int)Math.Round(9 * scale), (int)Math.Round((height + 2) * scale), ds =>
        {
            ds.Transform = Matrix3x2.CreateScale((float)scale);
            ds.FillRoundedRectangle(1.5f, 1, 6, (float)height, 2, 2, Color.FromArgb(179, (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            ds.DrawRoundedRectangle(1.5f, 1, 6, (float)height, 2, 2, Color.FromArgb(140, 0, 0, 0), 1);
        }) ?? System(InputSystemCursorShape.Cross);
        _bar = (height, argb, scale, cursor);
        return cursor;
    }

    /// <summary>系统设置里「鼠标指针大小」是默认的几倍（1–8）：自己做的光标系统不会替我们放大。</summary>
    private static double PointerSize
    {
        get
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors");
            return key?.GetValue("CursorBaseSize") is int size ? Math.Clamp(size / 32.0, 1, 8) : 1;
        }
    }

    /// <summary>一只白底黑边的手，24 × 24 一格，指着点在正中：手掌一块圆角矩形，指头是几根圆头的粗线；先整只画大一圈的黑，再盖上白。</summary>
    private static void DrawHand(CanvasDrawingSession ds, bool closed, float unit)
    {
        (float X1, float Y1, float X2, float Y2)[] fingers = closed
            ? new[] { (8.6f, 9.4f, 8.6f, 12f), (11.6f, 8.6f, 11.6f, 12f), (14.6f, 8.9f, 14.6f, 12f), (17.4f, 10.2f, 17.2f, 13f), (6.6f, 13.2f, 8.8f, 15f) }
            : new[] { (8.0f, 5.6f, 9.4f, 12f), (11.3f, 4.2f, 11.8f, 12f), (14.7f, 4.8f, 14.3f, 12f), (17.9f, 7.6f, 16.9f, 13f), (4.9f, 11.6f, 8.8f, 15.6f) };
        using var round = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };
        ds.Transform = Matrix3x2.CreateScale(unit);
        foreach (var (color, edge) in new[] { (Colors.Black, 0.55f), (Colors.White, -0.55f) })
        {
            ds.FillRoundedRectangle(8 - edge, 11 - edge, 10 + edge * 2, (closed ? 8.6f : 9.4f) + edge * 2, 3.6f + edge, 3.6f + edge, color);
            foreach (var (x1, y1, x2, y2) in fingers)
            {
                ds.DrawLine(x1, y1, x2, y2, color, 2.9f + edge * 2, round);
            }
        }
    }

    /// <summary>画一张 width × height 的位图做成光标，指着点在正中；不成是 null。</summary>
    private static unsafe InputCursor? Make(int width, int height, Action<CanvasDrawingSession> draw)
    {
        IntPtr color = IntPtr.Zero, mask = IntPtr.Zero, handle = IntPtr.Zero;
        try
        {
            using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96);
            using (var ds = target.CreateDrawingSession())
            {
                ds.Clear(Colors.Transparent);
                draw(ds);
            }

            // Win2D 给的是预乘的，HCURSOR 要直通的 alpha
            var pixels = target.GetPixelBytes();
            for (var index = 0; index < pixels.Length; index += 4)
            {
                if (pixels[index + 3] is var alpha and not (0 or 255))
                {
                    for (var channel = index; channel < index + 3; channel++)
                    {
                        pixels[channel] = (byte)Math.Min(255, pixels[channel] * 255 / alpha);
                    }
                }
            }

            fixed (byte* bits = pixels)
            fixed (byte* empty = new byte[(width + 15) / 16 * 2 * height])
            {
                color = CreateBitmap(width, height, 1, 32, bits);
                mask = CreateBitmap(width, height, 1, 1, empty);
            }

            var info = new IconInfo { IsIcon = 0, HotspotX = (uint)(width / 2), HotspotY = (uint)(height / 2), Mask = mask, Color = color };
            handle = color == IntPtr.Zero || mask == IntPtr.Zero ? IntPtr.Zero : CreateIconIndirect(&info);
            if (handle == IntPtr.Zero)
            {
                Log.Warn($"shot.cursor-failed {width}x{height}");
                return null;
            }

            return FromHandle(handle);
        }
        catch (Exception ex)
        {
            Log.Error("shot.cursor-failed", ex);
            return null;
        }
        finally
        {
            if (handle != IntPtr.Zero)
            {
                DestroyCursor(handle);
            }

            if (color != IntPtr.Zero)
            {
                DeleteObject(color);
            }

            if (mask != IntPtr.Zero)
            {
                DeleteObject(mask);
            }
        }
    }

    /// <summary>
    /// HCURSOR → InputCursor。接口在 microsoft.ui.input.inputcursor.interop.h（Windows App SDK，Win32 元数据里没有，CsWin32 生成不了）：
    /// IInspectable 后面的第一个方法就是 CreateFromHCursor，按 vtable 调。
    /// </summary>
    private static unsafe InputCursor FromHandle(IntPtr cursor)
    {
        const string name = "Microsoft.UI.Input.InputCursor";
        Marshal.ThrowExceptionForHR(WindowsCreateString(name, (uint)name.Length, out var text));
        IntPtr factory = IntPtr.Zero, result = IntPtr.Zero;
        try
        {
            var iid = new Guid("ac6f5065-90c4-46ce-beb7-05e138e54117");
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(text, &iid, &factory));
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)(*(void***)factory)[6])(factory, cursor, &result));
            return WinRT.MarshalInspectable<InputCursor>.FromAbi(result);
        }
        finally
        {
            if (result != IntPtr.Zero)
            {
                Marshal.Release(result);
            }

            if (factory != IntPtr.Zero)
            {
                Marshal.Release(factory);
            }

            WindowsDeleteString(text);
        }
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

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string source, uint length, out IntPtr text);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(IntPtr text);

    [LibraryImport("combase.dll")]
    private static unsafe partial int RoGetActivationFactory(IntPtr className, Guid* iid, IntPtr* factory);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial IntPtr CreateBitmap(int width, int height, uint planes, uint bitCount, void* bits);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteObject(IntPtr handle);

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr CreateIconIndirect(IconInfo* info);

    [LibraryImport("user32.dll")]
    private static partial int DestroyCursor(IntPtr cursor);
}
