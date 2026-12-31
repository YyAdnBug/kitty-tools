// 窗口截图的两件零件（PLAN-v26 S3；PLAN-v63 起出图在 SelectionOverlayWindow.WindowGroup.cs，照 mac WindowShot.swift：画面是冻结帧，
// 只有被别的窗口挡住的几块用这里单独抓的）：
// - GrabAsync：用 Windows.Graphics.Capture 单独抓一扇窗口现在的画面。抓不到（最小化、WGC 建不起来、3 秒没帧）返回 null。窗口所在的屏开着
//   HDR 时抓 16 位浮点帧、按那块屏的 SDR 白换回 sRGB（HdrCapture；8 位抓 HDR 内容同样过曝，2026-12-08 用户反馈）；
// - Shadowed：四周留边、用 Win2D 的 ShadowEffect 按形状画一圈阴影（参数接近系统窗口的阴影：往下 6、模糊 12、0.4 黑）。
// 窗口的圆角（CornerRadius）：Windows 11 默认 8 DIP，DWMWA_WINDOW_CORNER_PREFERENCE 说不要圆角的、最大化的、Windows 10 是直角，小圆角 4。
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace KittyTools;

internal static partial class WindowShadowShot
{
    /// <summary>阴影的几何（DIP）：四周留白、往下偏、模糊。</summary>
    private const float Margin = 32;

    /// <summary>出图四周的阴影边多宽（物理像素；钉图按它切掉阴影边，块 4 复查 B5）。</summary>
    internal static int MarginPixels(double scale) => (int)Math.Round(Margin * (float)scale);

    /// <summary>
    /// 这张图在屏幕上占的那一块：四周带着阴影边的窗口截图比选区（窗口）大一圈，卡片从这么大的地方起飞、按它的比例排（mac 的 frame 就是这一圈）；
    /// 别的就是选区。
    /// </summary>
    internal static PixelBounds Framed(byte[] png, PixelBounds region, double scale)
    {
        var (width, height) = PngInfo.Size(png) ?? default;
        var margin = PinFrame.ShadowMargin(width, height, region.Width, region.Height, MarginPixels(scale));
        return new PixelBounds(region.Left - margin, region.Top - margin, region.Right + margin, region.Bottom + margin);
    }

    private const float OffsetY = 6;
    private const float Blur = 12;

    /// <summary>抓一扇窗口、按它的圆角裁、带阴影出图（自检用：--window-shadow-probe、--capture-probe、钉图选字的自检）。</summary>
    public static async Task<byte[]?> CaptureAsync(IntPtr hwnd, double scale)
    {
        using var shot = await GrabAsync(hwnd);
        if (shot is null)
        {
            return null;
        }

        var device = CanvasDevice.GetSharedDevice();
        using var source = CanvasBitmap.CreateFromSoftwareBitmap(device, shot);
        using var rounded = new CanvasRenderTarget(device, shot.PixelWidth, shot.PixelHeight, 96);
        using (var ds = rounded.CreateDrawingSession())
        {
            var corner = CornerRadius(hwnd) * (float)scale;
            ds.Clear(Windows.UI.Color.FromArgb(0, 0, 0, 0));
            using var clip = CanvasGeometry.CreateRoundedRectangle(ds, 0, 0, shot.PixelWidth, shot.PixelHeight, corner, corner);
            using (ds.CreateLayer(1, clip))
            {
                ds.DrawImage(source);
            }
        }

        using var target = Shadowed(device, rounded, rounded, scale);
        return await PngAsync(target);
    }

    /// <summary>单独抓一扇窗口现在的画面（BGRA、预乘；四角没裁）。用完要 Dispose。</summary>
    public static async Task<SoftwareBitmap?> GrabAsync(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || IsIconic(hwnd))
        {
            return null;
        }

        // 窗口所在的屏开着 HDR：只走浮点那条，抓不到就返回 null（冻结帧已经换算过；8 位抓 HDR 内容是过曝的）。
        if (HdrCapture.OpenWindow(hwnd, out var hdrWidth, out var hdrHeight) is { } hdr)
        {
            try
            {
                return await ReadHdrAsync(hdr, hdrWidth, hdrHeight);
            }
            catch (Exception ex)
            {
                Log.Warn($"screenshot.window-shadow hdr-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
                return null;
            }
        }

        D3DContext? context = null;
        try
        {
            context = D3DContext.Create(out _);
            if (context is null || WgcInterop.ForWindow(hwnd) is not { } item)
            {
                return null;
            }

            var arrived = new TaskCompletionSource<SoftwareBitmap>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(context.WinRt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
            pool.FrameArrived += async (sender, _) =>
            {
                try
                {
                    using var frame = sender.TryGetNextFrame();
                    if (frame is null || arrived.Task.IsCompleted)
                    {
                        return;
                    }

                    var copy = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Premultiplied);
                    if (!arrived.TrySetResult(copy))
                    {
                        copy.Dispose();
                    }
                }
                catch (Exception ex)
                {
                    arrived.TrySetException(ex);
                }
            };
            using var session = pool.CreateCaptureSession(item);
            try
            {
                session.IsCursorCaptureEnabled = false;
                session.IsBorderRequired = false;
            }
            catch
            {
                // 老系统没有这两个属性：抓的时候窗口边上会闪一下黄框，图里没有
            }

            session.StartCapture();
            if (await Task.WhenAny(arrived.Task, Task.Delay(3000)) != arrived.Task)
            {
                Log.Warn("screenshot.window-shadow timeout");
                return null;
            }

            return await arrived.Task;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.window-shadow failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
        finally
        {
            context?.Dispose();
        }
    }

    /// <summary>HDR 那一路的第一帧（不阻塞 UI 线程地等，最多 3 秒）换成 BGRA 位图；用完就关这一路。抓不到返回 null。</summary>
    private static async Task<SoftwareBitmap?> ReadHdrAsync(HdrCapture hdr, int width, int height)
    {
        byte[]? pixels;
        using (hdr)
        {
            if (await Task.WhenAny(hdr.FirstFrame, Task.Delay(3000)) != hdr.FirstFrame)
            {
                Log.Warn("screenshot.window-shadow hdr-timeout");
                return null;
            }

            pixels = hdr.Read(new PixelBounds(0, 0, width, height), 0);
        }

        return pixels is null
            ? null
            : SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
    }

    /// <summary>image 四周留边（MarginPixels），底下按 shape 不透明的地方投一圈阴影；两张一样大（mac shadowed）。</summary>
    internal static CanvasRenderTarget Shadowed(ICanvasResourceCreator creator, CanvasBitmap image, CanvasBitmap shape, double scale)
    {
        var margin = MarginPixels(scale);
        var size = image.SizeInPixels;
        var target = new CanvasRenderTarget(creator, size.Width + margin * 2, size.Height + margin * 2, 96);
        using var ds = target.CreateDrawingSession();
        ds.Clear(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        using var shadow = new ShadowEffect
        {
            Source = shape,
            BlurAmount = Blur * (float)scale / 3,
            ShadowColor = Windows.UI.Color.FromArgb(102, 0, 0, 0),
        };
        ds.DrawImage(shadow, margin, margin + OffsetY * (float)scale);
        ds.DrawImage(image, margin, margin);
        return target;
    }

    internal static async Task<byte[]> PngAsync(CanvasRenderTarget target)
    {
        using var stream = new InMemoryRandomAccessStream();
        await target.SaveAsync(stream, CanvasBitmapFileFormat.Png);
        var bytes = new byte[stream.Size];
        stream.Seek(0);
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        return bytes;
    }

    /// <summary>一张 BGRA 位图的像素。</summary>
    internal static byte[] Pixels(SoftwareBitmap bitmap)
    {
        var bytes = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyToBuffer(bytes.AsBuffer());
        return bytes;
    }

    /// <summary>窗口自己的圆角（DIP）：Windows 11 默认 8、小圆角 4；说了不要圆角的、最大化的、Windows 10 是 0。</summary>
    internal static float CornerRadius(IntPtr hwnd)
    {
        if (Environment.OSVersion.Version.Build < 22000 || IsZoomed(hwnd))
        {
            return 0;
        }

        var preference = 0;
        // DWMWA_WINDOW_CORNER_PREFERENCE = 33：0 默认、1 不要圆角、2 圆角、3 小圆角
        if (DwmGetWindowAttribute(hwnd, 33, out preference, sizeof(int)) < 0)
        {
            preference = 0;
        }

        return preference switch
        {
            1 => 0,
            3 => 4,
            _ => 8,
        };
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(IntPtr hwnd);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
