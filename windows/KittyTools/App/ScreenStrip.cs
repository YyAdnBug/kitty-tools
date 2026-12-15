// 屏上逐帧自检的共用件（2026-12-08）：WGC 抓一块显示器，但每帧只留屏幕上一块矩形（我们自己铺了底板的那块）的像素，不存整屏。
// 窗口自己的抓图（WindowShot / --notice-anim-test）看不到 DWM 给窗口的出场 / 收起动画、窗口改大小和内容错开的那几帧，这里看得到。
// 用的：--hud-close-test（控制条关掉白不白）、--notice-screen-test（轻提示各段动画）。
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.Imaging;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace KittyTools;

internal sealed class ScreenStrip : IDisposable
{
    /// <summary>一帧：Ms 是到手的时刻（从开始抓算起）；Shown 是系统合成这一帧的时刻（QPC，毫秒，同 Stopwatch.GetTimestamp 的钟）——
    /// 到手比合成晚几帧，要和别处记的时刻对齐就用 Shown。</summary>
    public sealed record Frame(double Ms, byte[] Pixels, double Shown = 0);

    private readonly D3DContext _context;
    private readonly CanvasDevice _canvas;
    private readonly Direct3D11CaptureFramePool _pool;
    private readonly GraphicsCaptureSession _session;
    private readonly ConcurrentQueue<Frame> _frames = new();
    private readonly Stopwatch _watch = Stopwatch.StartNew();

    public int Width { get; }

    public int Height { get; }

    /// <summary>从开始抓算起的毫秒（和 Frame.Ms 同一个钟）。</summary>
    public double Now => _watch.Elapsed.TotalMilliseconds;

    private ScreenStrip(RectInt32 area)
    {
        var bounds = Displays.MonitorBoundsAt(area.X + area.Width / 2, area.Y + area.Height / 2);
        var (x, y) = (Math.Max(0, area.X - bounds.Left), Math.Max(0, area.Y - bounds.Top));
        Width = Math.Min(area.Width, bounds.Width - x);
        Height = Math.Min(area.Height, bounds.Height - y);
        _context = D3DContext.Create(out var error) ?? throw new InvalidOperationException("d3d " + error);
        _canvas = CanvasDevice.CreateFromDirect3D11Device(_context.WinRt);
        var item = WgcInterop.ForMonitor(MonitorAt(area.X + area.Width / 2, area.Y + area.Height / 2))
                   ?? throw new InvalidOperationException("capture item missing");
        _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_context.WinRt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
        var canvas = _canvas;
        var (width, height) = (Width, Height);
        _pool.FrameArrived += (sender, _) =>
        {
            try
            {
                using var frame = sender.TryGetNextFrame();
                if (frame is null)
                {
                    return;
                }

                using var surface = frame.Surface;
                using var bitmap = CanvasBitmap.CreateFromDirect3D11Surface(canvas, surface);
                _frames.Enqueue(new Frame(
                    _watch.Elapsed.TotalMilliseconds, bitmap.GetPixelBytes(x, y, width, height), frame.SystemRelativeTime.TotalMilliseconds));
            }
            catch (Exception ex)
            {
                Log.Warn($"screen-strip.frame-failed 0x{ex.HResult:X8}");
            }
        };
        _session = _pool.CreateCaptureSession(item);
        try
        {
            _session.IsCursorCaptureEnabled = false;
            _session.IsBorderRequired = false;
        }
        catch
        {
            // 老系统没有这两个属性。
        }

        _session.StartCapture();
    }

    /// <summary>开始抓屏幕上的 <paramref name="area"/>（物理像素、虚拟屏坐标；整块要在同一块显示器上）。</summary>
    public static ScreenStrip Start(RectInt32 area) => new(area);

    /// <summary>停下，按时间先后给出抓到的帧。</summary>
    public async Task<List<Frame>> StopAsync()
    {
        _session.Dispose();
        await Task.Delay(100);
        return _frames.OrderBy(frame => frame.Ms).ToList();
    }

    public void Dispose()
    {
        _session.Dispose();
        _pool.Dispose();
        _canvas.Dispose();
        _context.Dispose();
    }

    /// <summary>铺在被测窗口后面的纯色底板：置顶、不抢焦点、不进 Alt+Tab；被测的窗口要比它后建（叠在它上面）。</summary>
    public static Window ShowBackdrop(RectInt32 area, Color color)
    {
        var backdrop = new Window { Content = new Grid { Background = new SolidColorBrush(color) } };
        HudFrame.Apply(backdrop);
        // 窗口四周有系统的隐形边框、四角是圆的：放大一圈，抓的那块整块都是底板（不然边上露出桌面）
        backdrop.AppWindow.MoveAndResize(new RectInt32(area.X - 16, area.Y - 16, area.Width + 32, area.Height + 32));
        backdrop.AppWindow.Show(false);
        return backdrop;
    }

    public static async Task SavePngAsync(string path, byte[] bgra, int width, int height)
    {
        using var stream = File.Create(path);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream.AsRandomAccessStream());
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)width, (uint)height, 96, 96, bgra);
        await encoder.FlushAsync();
    }

    /// <summary>几帧按时间排成一张图：每行 columns 张、中间隔 4 像素灰线（逐帧看动画用）。</summary>
    public static async Task SaveSheetAsync(string path, IReadOnlyList<Frame> frames, int width, int height, int columns)
    {
        if (frames.Count == 0)
        {
            return;
        }

        const int gap = 4;
        var rows = (frames.Count + columns - 1) / columns;
        var sheetWidth = columns * (width + gap) + gap;
        var sheetHeight = rows * (height + gap) + gap;
        var sheet = new byte[sheetWidth * sheetHeight * 4];
        Array.Fill(sheet, (byte)128);
        for (var index = 0; index < frames.Count; index++)
        {
            var left = gap + index % columns * (width + gap);
            var top = gap + index / columns * (height + gap);
            for (var row = 0; row < height; row++)
            {
                Buffer.BlockCopy(frames[index].Pixels, row * width * 4, sheet, ((top + row) * sheetWidth + left) * 4, width * 4);
            }
        }

        await SavePngAsync(path, sheet, sheetWidth, sheetHeight);
    }

    private static unsafe IntPtr MonitorAt(int x, int y)
        => (IntPtr)PInvoke.MonitorFromPoint(new System.Drawing.Point(x, y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST).Value;
}
