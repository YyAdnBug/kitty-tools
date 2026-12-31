// 截完图从选区飞上晾衣绳、飞到角落缩略图（用户 2026-12-15 拍板 PLAN-v42 Q1「照 mac 飞过去」；照 mac Screenshot/FlyCard.swift：挂到晾衣绳那一路
// tossed / TossCardView，角落那一路 FlyCardView——两轴弹簧，Core ShotGlide，弹簧静下来交给角落那张卡，GlideAsync；
// 转出来、压出来、剪出来的没有起点，在角落里整张带着投影从 0.85 弹到原大，PopAsync）：
// 遮罩一收起，选区那张图沿弹道（Core ShotTossPath）飞到绳子上给它留的位置：第一帧和选区一模一样，头 0.18 s 长出圆角和投影，0.45 s 缩到卡片那么大，
// 最后三成的时间跟上绳子此刻的起伏，落到的那一帧正好在绳子上那张卡的位置——带着速度交给 Clothesline（landed），Clothesline 把卡片摆好、
// 起摆以后 Release，这扇窗口当场藏掉（同一帧换成绳子上那张，不空一帧）。落到了、绳子上那张还没准备好（历史没记完、快照没拍好）时停在落点上跟着绳子。
// 窗口：一扇点穿、不激活、不进 Alt+Tab 的 Win32 分层窗口（同 ClotheslineLayer：Win2D 画、UpdateLayeredWindow 交给系统），每帧只按卡片此刻的
// 大小（加一圈投影的边）挪、改大小、交一块位图——不用透明的 WinUI 窗口（透明窗口里 LayerVisual 会整块变黑、改大小 DWM 跟不上）。
// 不设「不进截图录屏」（这台机器上分层窗口设了它连屏幕上都不显示，见 ReminderGlow）；录屏开着时 Clothesline 不让它飞。
// ponytail: 头几帧选区很大时每帧要从显卡读回整张（全屏 4K 约 33 MB），缩得快（0.1 s 就缩了一半多），只有一两帧；要省就换 DirectComposition。
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal sealed partial class ShotToss
{
    /// <summary>
    /// 这一刻落在哪（屏幕物理像素）：卡片静止时的左上和大小（绳子上那张的窗口就摆在这儿），OffsetY 是绳子此刻在那儿的起伏和整排还在上面多高
    /// （往下为正），最后一段跟上它。
    /// </summary>
    public readonly record struct Landing(double X, double Y, int Width, int Height, double OffsetY);

    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ |
                                 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT：点穿 */;

    private const string ClassName = "KittyTools.ShotToss";

    /// <summary>卡片的圆角（同绳子上那张：DWM 的窗口圆角）、投影（同 ClotheslineLayer 转着画的那张：black 0.28、模糊 8、往下 6，DIP）。</summary>
    private const float Corner = 8;

    private const float ShadowBlur = 8;

    private const float ShadowDrop = 6;

    /// <summary>四周给投影留的边（DIP）。</summary>
    private const double Margin = 24;

    private static readonly unsafe delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;
    private static bool _registered;

    private readonly CanvasBitmap _image;
    private readonly PixelBounds _from;
    private readonly double _scale;
    private readonly Func<Landing?> _target;
    private readonly Action<VectorD> _landed;
    private readonly Route _route;
    private readonly long _started = Stopwatch.GetTimestamp();
    private IntPtr _hwnd;
    private CanvasRenderTarget? _canvas;
    private byte[]? _pixels;
    private IntPtr _memoryDc;
    private IntPtr _bitmap;
    private IntPtr _bits;
    private int _capacityWidth;
    private int _capacityHeight;
    private bool _landedCalled;
    private bool _done;
    private bool _shown;

    /// <summary>拍屏时藏起来了（HideForCapture）。</summary>
    private bool _hidden;

    /// <summary>整张卡的不透明度（只有角落里弹出来的那一路会动：0.12 s 淡进来）。</summary>
    private double _opacity = 1;

    /// <summary>怎么走：沿弹道落到绳子上 / 两轴弹簧飞到角落 / 在角落里弹出来。</summary>
    private enum Route
    {
        Toss,
        Glide,
        Pop,
    }

    private ShotToss(CanvasBitmap image, PixelBounds from, double scale, Func<Landing?> target, Action<VectorD> landed, Route route)
    {
        _route = route;
        _image = image;
        _from = from;
        _scale = scale <= 0 ? 1 : scale;
        _target = target;
        _landed = landed;
    }

    /// <summary>在飞的（一般就一张）。拍屏的不一定在 UI 线程上，碰它都上锁。</summary>
    private static readonly List<ShotToss> Flying = new();

    /// <summary>
    /// 拍屏之前（ScreenCapture，同 ClotheslineLayer.HideForCapture）：正飞着的藏起来、等 DWM 合成完，不然连按两次截图，冻结帧里有一张飞到一半的图。
    /// 藏了这一趟就不再露出来，照样飞完、交接。
    /// </summary>
    public static void HideForCapture()
    {
        ShotToss[] showing;
        lock (Flying)
        {
            showing = Flying.Where(toss => toss is { _shown: true, _hidden: false }).ToArray();
        }

        // 不在锁里藏：从别的线程藏窗口要等 UI 线程，它可能正等着这把锁
        foreach (var toss in showing)
        {
            toss._hidden = true;
            ShowWindow(toss._hwnd, 0 /* SW_HIDE */);
        }

        if (showing.Length > 0)
        {
            DwmFlush();
        }
    }

    /// <summary>截图自检：飞着的那扇窗口（没在飞是 0）。</summary>
    internal static IntPtr HandleForProbe { get; private set; }

    /// <summary>
    /// 起飞（UI 线程）：png 是选区那张图，from 是选区（屏幕物理像素），scale 是落点那块屏的缩放；target 每帧问落在哪（交回 null = 不飞了），
    /// landed 在落到的那一帧调、给落到时的速度（像素 / 秒，y 向下）。图解不出来、显卡不给时交回 null（调用方当没飞）。
    /// </summary>
    public static Task<ShotToss?> FlyAsync(byte[] png, PixelBounds from, double scale, Func<Landing?> target, Action<VectorD> landed)
        => StartAsync(png, from, scale, target, landed, Route.Toss);

    /// <summary>
    /// 飞到角落缩略图（mac FlyCardView）：target 是角落那张卡上图的那一块（OffsetY 不用），弹簧静下来（ShotGlide.HandOff）调 landed 交接，
    /// 交接好了调用方 Release。
    /// </summary>
    public static Task<ShotToss?> GlideAsync(byte[] png, PixelBounds from, double scale, Func<Landing?> target, Action landed)
        => StartAsync(png, from, scale, target, _ => landed(), Route.Glide);

    /// <summary>在角落里弹出来（mac popsIn：整张 0.85 → 1 + 淡入）：at 是角落那张卡上图的那一块，停稳了调 landed 交接，交接好了调用方 Release。</summary>
    public static Task<ShotToss?> PopAsync(byte[] png, PixelBounds at, double scale, Func<Landing?> target, Action landed)
        => StartAsync(png, at, scale, target, _ => landed(), Route.Pop);

    private static async Task<ShotToss?> StartAsync(
        byte[] png, PixelBounds from, double scale, Func<Landing?> target, Action<VectorD> landed, Route route)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(png.AsBuffer());
            stream.Seek(0);
            var image = await DecodeAsync(stream, PngInfo.Size(png), from);
            var toss = new ShotToss(image, from, scale, target, landed, route);
            if (!toss.Ensure())
            {
                image.Dispose();
                return null;
            }

            lock (Flying)
            {
                Flying.Add(toss);
            }

            toss.Frame();
            CompositionTarget.Rendering += toss.OnRendering;
            return toss;
        }
        catch (Exception ex)
        {
            Log.Warn($"shot-toss.start-failed {ex.GetType().Name} {ex.HResult:X8}");
            return null;
        }
    }

    /// <summary>
    /// 解开要飞的图。比选区长的（长截图）只解开头选区那个比例的一截：飞的就是它（mac visiblePart），整张解开又慢，太长的显卡也收不下。
    /// </summary>
    private static async Task<CanvasBitmap> DecodeAsync(IRandomAccessStream stream, (int Width, int Height)? size, PixelBounds from)
    {
        var device = CanvasDevice.GetSharedDevice();
        var (width, height) = size ?? (0, 0);
        var rows = from.Width > 0 ? (int)Math.Round(width * (double)from.Height / from.Width) : height;
        if (rows <= 0 || rows >= height)
        {
            return await CanvasBitmap.LoadAsync(device, stream, 96);
        }

        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var top = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            new BitmapTransform { Bounds = new BitmapBounds { X = 0, Y = 0, Width = (uint)width, Height = (uint)rows } },
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        // 画的时候按像素取，图自己记的 DPI 不算
        top.DpiX = 96;
        top.DpiY = 96;
        return CanvasBitmap.CreateFromSoftwareBitmap(device, top);
    }

    /// <summary>交接好了（绳子上那张这一帧已经摆出来）：当场藏掉、放掉。</summary>
    public void Release() => Finish();

    /// <summary>不飞了（那张取下了、晾衣绳停了）：当场藏掉、放掉，不再调 landed。</summary>
    public void Cancel()
    {
        _landedCalled = true;
        Finish();
    }

    private void OnRendering(object? sender, object args) => Frame();

    private void Frame()
    {
        if (_done)
        {
            return;
        }

        var t = (Stopwatch.GetTimestamp() - _started) / (double)Stopwatch.Frequency;
        if (_target() is not { } landing)
        {
            Cancel();
            return;
        }

        if (_route == Route.Glide)
        {
            Glide(t, landing);
            return;
        }

        if (_route == Route.Pop)
        {
            Pop(t, landing);
            return;
        }

        var path = new ShotTossPath(
            new PointD(_from.Left + _from.Width / 2.0, _from.Top), new PointD(landing.X + landing.Width / 2.0, landing.Y),
            ShotTossPath.Rise * _scale);
        var top = path.Point(t);
        var shrink = ShotTossPath.Shrink(t);
        var width = _from.Width + (landing.Width - _from.Width) * shrink;
        var height = _from.Height + (landing.Height - _from.Height) * shrink;
        var follow = ShotTossPath.Follow(t);
        // 落到以后（还在等交接）就停在落点上、跟着绳子：和绳子上那张的窗口同样取整，交接那一帧一个像素都不差
        var left = t >= ShotTossPath.Duration ? landing.X : top.X - width / 2;
        var y = t >= ShotTossPath.Duration ? landing.Y + landing.OffsetY : top.Y + landing.OffsetY * follow;
        try
        {
            Draw(Math.Round(left), Math.Round(y), width, height, ShotTossPath.Grow(t));
        }
        catch (Exception ex)
        {
            // 显卡掉了：不飞了，直接交给绳子（落到的速度当 0）
            Log.Warn($"shot-toss.draw-failed {ex.GetType().Name} {ex.HResult:X8}");
            if (!_landedCalled)
            {
                _landedCalled = true;
                _landed(default);
            }

            Finish();
            return;
        }

        if (t >= ShotTossPath.Duration && !_landedCalled)
        {
            _landedCalled = true;
            _landed(path.Velocity(ShotTossPath.Duration));
        }
    }

    /// <summary>
    /// 飞到角落那一路的一帧（mac FlyCardView）：中心 x、y 各走一根弹簧（时长不同走出弧线），尺寸走一根不回弹的；离落点不到一个像素就交接，
    /// 交接之前停在落点上。
    /// </summary>
    private void Glide(double t, Landing landing)
    {
        var (startX, startY) = (_from.Left + _from.Width / 2.0, _from.Top + _from.Height / 2.0);
        var (endX, endY) = (landing.X + landing.Width / 2.0, landing.Y + landing.Height / 2.0);
        var size = ShotGlide.Progress(t, ShotGlide.FrameSeconds, 0);
        var width = _from.Width + (landing.Width - _from.Width) * size;
        var height = _from.Height + (landing.Height - _from.Height) * size;
        var x = startX + (endX - startX) * ShotGlide.Progress(t, ShotGlide.SlideSeconds, ShotGlide.Bounce);
        var y = startY + (endY - startY) * ShotGlide.Progress(t, ShotGlide.RiseSeconds, ShotGlide.Bounce);
        Place(t, ShotGlide.FrameSeconds, landing, x, y, width, height, ShotTossPath.Grow(t));
    }

    /// <summary>在角落里弹出来的一帧（mac ShelfCardView popsIn）：绕中心从 0.85 弹到原大（pop），头 0.12 s 淡进来；圆角和投影一直在。</summary>
    private void Pop(double t, Landing landing)
    {
        // 越弹越大：画布一开始就按原大备好，不一帧一换
        var margins = 2 * (int)Math.Ceiling(Margin * _scale) + 4;
        if (!Reserve(landing.Width + margins, landing.Height + margins))
        {
            return;
        }

        var scale = ShotGlide.PopScale(t);
        _opacity = ScrollPreview.EaseOut(t / MotionCurves.FadeInSeconds);
        Place(
            t, MotionCurves.FadeInSeconds, landing, landing.X + landing.Width / 2.0, landing.Y + landing.Height / 2.0,
            landing.Width * scale, landing.Height * scale, 1);
    }

    /// <summary>角落那两路共用的后半：到了（ShotGlide.Lands，最早 earliest 秒）就摆正在落点上、交接一次；没到就画在 (x, y) 为中心的那一块。</summary>
    private void Place(double t, double earliest, Landing landing, double x, double y, double width, double height, double grow)
    {
        var remaining = Math.Max(
            Math.Max(Math.Abs(x - landing.X - landing.Width / 2.0), Math.Abs(y - landing.Y - landing.Height / 2.0)),
            Math.Max(Math.Abs(width - landing.Width), Math.Abs(height - landing.Height)));
        var settled = _landedCalled || ShotGlide.Lands(t, remaining, earliest);
        if (settled)
        {
            (x, y, width, height) = (landing.X + landing.Width / 2.0, landing.Y + landing.Height / 2.0, landing.Width, landing.Height);
        }

        try
        {
            Draw(Math.Round(x - width / 2), Math.Round(y - height / 2), width, height, grow);
        }
        catch (Exception ex)
        {
            Log.Warn($"shot-toss.draw-failed {ex.GetType().Name} {ex.HResult:X8}");
            if (!_landedCalled)
            {
                _landedCalled = true;
                _landed(default);
            }

            Finish();
            return;
        }

        if (settled && !_landedCalled)
        {
            _landedCalled = true;
            _landed(default);
        }
    }

    /// <summary>画一帧：卡片左上在 (left, top)、大小 width × height（屏幕物理像素），grow 是圆角和投影长出来多少。</summary>
    private void Draw(double left, double top, double width, double height, double grow)
    {
        var margin = (int)Math.Ceiling(Margin * _scale);
        var cardWidth = Math.Max(1, (int)Math.Round(width));
        var cardHeight = Math.Max(1, (int)Math.Round(height));
        var frameWidth = cardWidth + 2 * margin;
        var frameHeight = cardHeight + 2 * margin;
        if (!Reserve(frameWidth, frameHeight) || _canvas is not { } canvas || _pixels is not { } pixels)
        {
            return;
        }

        var card = new Windows.Foundation.Rect(margin, margin, cardWidth, cardHeight);
        var corner = (float)(Corner * _scale * grow);
        using (var ds = canvas.CreateDrawingSession())
        {
            ds.Clear(Color.FromArgb(0, 0, 0, 0));
            ds.Antialiasing = CanvasAntialiasing.Antialiased;
            if (grow > 0.001 && SystemShadow.On)
            {
                using var mask = new CanvasCommandList(ds);
                using (var inner = mask.CreateDrawingSession())
                {
                    inner.FillRoundedRectangle(card, corner, corner, Color.FromArgb(255, 0, 0, 0));
                }

                using var shadow = new ShadowEffect
                {
                    Source = mask,
                    BlurAmount = (float)(ShadowBlur * _scale),
                    ShadowColor = Color.FromArgb((byte)Math.Round(71 * grow), 0, 0, 0),
                };
                ds.DrawImage(shadow, 0, (float)(ShadowDrop * _scale * grow));
            }

            // 图按卡片的比例从正中取（同绳子上那张的 UniformToFill），圆角裁掉
            var source = Fill(_image.SizeInPixels.Width, _image.SizeInPixels.Height, cardWidth, cardHeight);
            using var clip = CanvasGeometry.CreateRoundedRectangle(ds, card, corner, corner);
            using (ds.CreateLayer(1, clip))
            {
                ds.DrawImage(_image, card, source, 1, CanvasImageInterpolation.HighQualityCubic);
            }

            if (grow > 0.001)
            {
                // 一圈细边（同绳子上那张：DWM 的窗口边框）
                ds.DrawRoundedRectangle(card, corner, corner, Color.FromArgb((byte)Math.Round(90 * grow), 0, 0, 0), (float)(0.5 * _scale));
            }
        }

        canvas.GetPixelBytes(pixels.AsBuffer(), 0, 0, frameWidth, frameHeight);
        var row = frameWidth * 4;
        for (var y = 0; y < frameHeight; y++)
        {
            Marshal.Copy(pixels, y * row, _bits + y * _capacityWidth * 4, row);
        }

        Present((int)left - margin, (int)top - margin, frameWidth, frameHeight);
    }

    /// <summary>图里取哪一块铺满卡片（正中、按卡片的比例）。</summary>
    private static Windows.Foundation.Rect Fill(uint imageWidth, uint imageHeight, int width, int height)
    {
        var scale = Math.Max(width / (double)imageWidth, height / (double)imageHeight);
        var sourceWidth = width / scale;
        var sourceHeight = height / scale;
        return new Windows.Foundation.Rect((imageWidth - sourceWidth) / 2, (imageHeight - sourceHeight) / 2, sourceWidth, sourceHeight);
    }

    /// <summary>画布、读回来的那块、交给系统的位图按「到现在最大的那一帧」备着（卡片一般越飞越小，第一帧就够了）。</summary>
    private unsafe bool Reserve(int width, int height)
    {
        if (_canvas is not null && width <= _capacityWidth && height <= _capacityHeight)
        {
            return true;
        }

        ReleaseSurfaces();
        var capacityWidth = Math.Max(width, _capacityWidth);
        var capacityHeight = Math.Max(height, _capacityHeight);
        _canvas = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), capacityWidth, capacityHeight, 96);
        _pixels = new byte[capacityWidth * capacityHeight * 4];
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            _memoryDc = CreateCompatibleDC(screenDc);
            var info = new BitmapInfo { Size = 40, Width = capacityWidth, Height = -capacityHeight, Planes = 1, BitCount = 32 };
            _bitmap = CreateDIBSection(screenDc, &info, 0, out _bits, IntPtr.Zero, 0);
            if (_bitmap == IntPtr.Zero || _bits == IntPtr.Zero)
            {
                ReleaseSurfaces();
                return false;
            }

            SelectObject(_memoryDc, _bitmap);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        _capacityWidth = capacityWidth;
        _capacityHeight = capacityHeight;
        return true;
    }

    private unsafe void Present(int x, int y, int width, int height)
    {
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            var position = new Point32 { X = x, Y = y };
            var size = new Size32 { Width = width, Height = height };
            var source = new Point32();
            var blend = new BlendFunction { SourceConstantAlpha = (byte)Math.Round(255 * Math.Clamp(_opacity, 0, 1)), AlphaFormat = 1 /* AC_SRC_ALPHA */ };
            if (!UpdateLayeredWindow(_hwnd, screenDc, &position, &size, _memoryDc, &source, 0, &blend, 0x2 /* ULW_ALPHA */))
            {
                Log.Warn($"shot-toss.update-failed {Marshal.GetLastWin32Error()}");
                return;
            }
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        if (!_shown)
        {
            _shown = true;
            ShowWindow(_hwnd, 4 /* SW_SHOWNOACTIVATE */);
            HandleForProbe = _hwnd;
        }
    }

    private void Finish()
    {
        if (_done)
        {
            return;
        }

        _done = true;
        lock (Flying)
        {
            Flying.Remove(this);
        }

        CompositionTarget.Rendering -= OnRendering;
        if (_hwnd != IntPtr.Zero)
        {
            ShowWindow(_hwnd, 0 /* SW_HIDE */);
            DestroyWindow(_hwnd);
            if (HandleForProbe == _hwnd)
            {
                HandleForProbe = IntPtr.Zero;
            }

            _hwnd = IntPtr.Zero;
        }

        ReleaseSurfaces();
        _image.Dispose();
    }

    private void ReleaseSurfaces()
    {
        _canvas?.Dispose();
        _canvas = null;
        _pixels = null;
        if (_bitmap != IntPtr.Zero)
        {
            DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
            _bits = IntPtr.Zero;
        }

        if (_memoryDc != IntPtr.Zero)
        {
            DeleteDC(_memoryDc);
            _memoryDc = IntPtr.Zero;
        }
    }

    private unsafe bool Ensure()
    {
        if (!_registered)
        {
            var module = PInvoke.GetModuleHandle(default(PCWSTR));
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = ProcPtr,
                hInstance = new HINSTANCE(module.Value),
            };
            fixed (char* className = ClassName)
            {
                windowClass.lpszClassName = new PCWSTR(className);
                if (PInvoke.RegisterClassEx(in windowClass) == 0)
                {
                    Log.Warn($"shot-toss.class-failed {Marshal.GetLastWin32Error()}");
                    return false;
                }
            }

            _registered = true;
        }

        var instance = PInvoke.GetModuleHandle(default(PCWSTR));
        _hwnd = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, string.Empty, WsPopup, 0, 0, 1, 1, default, IntPtr.Zero, new HINSTANCE(instance.Value), (void*)0).Value;
        if (_hwnd == IntPtr.Zero)
        {
            Log.Warn($"shot-toss.create-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT Proc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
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
        public uint Colors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size32
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr destinationDc, Point32* position, Size32* size, IntPtr sourceDc, Point32* source,
        uint key, BlendFunction* blend, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmFlush();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial IntPtr CreateDIBSection(IntPtr dc, BitmapInfo* info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr dc);
}
