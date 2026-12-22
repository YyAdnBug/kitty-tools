// 录屏叠加摄像头的圆形小窗（PLAN-v52，照 mac Screenshot/RecordCamera.swift 的 CameraBubble 和那扇 NSPanel）：正圆，里面是摄像头画面
// （铺满、裁正中、左右翻转像照镜子），没有画面时是深色圆、开不了时再画一个摄像机符号；边上一圈细线、四周一圈投影；按住哪儿都能拖，
// 指针进出告诉 RecordCamera（出 / 收悬停控件）。什么时候出来、摆在哪由 RecordCamera 定，这里只管这一扇窗口。
// 窗口：一扇 Win32 分层窗口（同 ShotToss、ClotheslineLayer：Win2D 画、UpdateLayeredWindow 交给系统）——圆边抗锯齿、带投影，
// 不用透明的 WinUI 窗口（用户机器上是白的）。不激活、不进 Alt+Tab、一直在最前面。
// 录屏录得到它（所见即所得，同 mac）：不设「不进截图录屏」（这台机器上分层窗口设了它连屏幕上都不显示）。录单个窗口时抓到的只有那扇窗口，
// 录制线程自己来拿一份画面画进去（Copy，WgcRecorder）。截图、长截图拍不到它（同 mac）：拍的那一下整扇变全透明、拍完放回来（HideForCapture）。
// 线程：窗口建在 UI 线程上，拖、悬停的消息在那边。新的一帧在取画面的线程上画好、直接交给系统（Push）：开录、停录、开面板时 UI 线程会卡一会儿，
// 小窗里的画面不能跟着停（会录进去）；只换像素、不带位置的 UpdateLayeredWindow 不经过窗口那条线程。两边都要画时 Gate 挡一下，
// UI 线程最多等 100 ms，不会互相等死。没有新画面时一拍都不画。
// 代价：一帧画 + 从显卡读回来 + 交给系统，中号 150% 缩放一帧约 0.4 MB、大号 200% 约 1.3 MB，每秒 30 帧（摄像头的帧率）。
// ponytail: 四周投影那一圈点不到后面别的程序的窗口（HTTRANSPARENT 只让给同一条线程的窗口），宽不过十几像素；要穿过去得拆成两扇窗口。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics.DirectX;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class CameraBubble
{
    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */;

    /// <summary>点穿（WS_EX_TRANSPARENT）：录屏中截图框选时加上，不然从小窗上开始的框选成了拖小窗。</summary>
    private const int ClickThrough = 0x00000020;

    private const string ClassName = "KittyTools.CameraBubble";

    /// <summary>四周给投影留的边和投影（DIP；同 ShotToss、晾衣绳的卡片：black 0.28、模糊 8、往下 6）。</summary>
    private const double Margin = 24;

    private const float ShadowBlur = 8;

    private const float ShadowDrop = 6;

    /// <summary>截图拍完后最多这么久自己露回来（毫秒）：长截图静止时 200 ms 拍一次，中间不能露。</summary>
    private const int CoverMs = 600;

    /// <summary>露回来之后这一小会儿仍算「让开着」：录屏抓到的画面比屏幕慢一两帧，这几帧里还没有它。</summary>
    private const int UncoverLagMs = 100;

    /// <summary>边上那一圈（mac white 0.25、0.5 点 = 视网膜屏上一个像素）。</summary>
    private static readonly Color Rim = Color.FromArgb(64, 255, 255, 255);

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;

    /// <summary>画布、位图、摄像头这一帧：UI 线程和取画面的线程都要画。</summary>
    private static readonly object Gate = new();

    /// <summary>给录制线程的那一份（只在拷的时候占着，录制线程不用等一整帧画完）。</summary>
    private static readonly object PublishGate = new();

    /// <summary>GUID_CONSOLE_DISPLAY_STATE：这个会话的显示器开 / 关 / 变暗（数据是一个 DWORD：0 关、1 开、2 变暗；同 ReminderCenter）。</summary>
    private static readonly Guid ConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    private static bool _registered;
    private static IntPtr _hwnd;
    private static IntPtr _displayNotification;
    private static volatile bool _visible;
    private static PixelRect _frame;
    private static double _scale = 1;
    private static bool _placePending;

    private static CanvasRenderTarget? _canvas;
    private static CanvasBitmap? _image;
    private static bool _symbol;

    /// <summary>等着、收着画面（ShowPlaceholder(symbol: false) 起）；收掉、停了以后迟到的几帧不要。</summary>
    private static volatile bool _accepts;
    private static byte[]? _pixels;
    private static IntPtr _bitmap;
    private static IntPtr _bits;
    private static int _capacity;

    private static byte[]? _published;
    private static int _publishedSide;
    private static PixelRect _publishedAt;
    private static long _version;

    private static volatile bool _covered;
    private static long _coveredUntil;
    private static long _uncoveredAt;
    private static Timer? _uncover;

    private static (int X, int Y)? _grab;
    private static bool _tracking;
    private static bool _passive;

    /// <summary>正在缓动：叫它停下（true = 直接落到终点、收尾，false = 停在半路，别的动作接手）。</summary>
    private static Action<bool>? _endGlide;

    /// <summary>在拖（每挪一下一次）、松手了、指针进出、显示器变了。都在 UI 线程上。</summary>
    public static Action? Dragged { get; set; }

    public static Action? Dropped { get; set; }

    public static Action<bool>? Hovered { get; set; }

    public static Action? DisplaysChanged { get; set; }

    /// <summary>显示器亮着（true）/ 熄了（false）；小窗刚建好时系统先报一次现在的。UI 线程上。</summary>
    public static Action<bool>? DisplayPower { get; set; }

    public static bool IsVisible => _visible;

    /// <summary>圆在屏幕上的框（物理像素）；藏着时是上一次的位置。</summary>
    public static PixelRect Frame => _frame;

    /// <summary>窗口句柄（没建是 0）：截图的窗口列表跳过它、自检截它。</summary>
    internal static IntPtr Handle => _hwnd;

    // ---- 出来、挪、收（UI 线程）

    /// <summary>摆到 frame、露出来（已经露着就只挪过去）。scale 是那块屏的缩放。</summary>
    public static void Show(PixelRect frame, double scale)
    {
        if (!Ensure())
        {
            return;
        }

        Place(frame, scale);
        if (_visible)
        {
            return;
        }

        _visible = true;
        // 藏着的时候没画新的一帧：先按现在的样子画好再露出来
        Paint(place: true);
        ShowWindow(_hwnd, 4 /* SW_SHOWNOACTIVATE */);
        Raise();
    }

    /// <summary>挪到 frame：只换位置时不重画；正在缓动的停在半路、直接过去（选区又动了，别再往旧的终点走）。</summary>
    public static void Place(PixelRect frame, double scale)
    {
        _endGlide?.Invoke(false);
        Put(frame, scale);
    }

    private static void Put(PixelRect frame, double scale)
    {
        if (_hwnd == IntPtr.Zero || (frame == _frame && Math.Abs(scale - _scale) < 0.001))
        {
            return;
        }

        var resized = frame.Width != _frame.Width || Math.Abs(scale - _scale) >= 0.001;
        if (!resized)
        {
            Move(frame);
            return;
        }

        if (Monitor.TryEnter(Gate, 100))
        {
            _frame = frame;
            _scale = scale <= 0 ? 1 : scale;
            _placePending = true;
            Monitor.Exit(Gate);
        }

        if (_visible)
        {
            Paint(place: true);
        }
    }

    /// <summary>
    /// 换大小、松手夹回屏里：从现在的框 settle 过去（mac Style.Motion.settle），到了调 done；减弱动态效果时直接到。
    /// </summary>
    public static void Glide(PixelRect target, double scale, Action done)
    {
        _endGlide?.Invoke(false);
        if (Motion.Reduced || !_visible || target == _frame)
        {
            Put(target, scale);
            done();
            return;
        }

        var from = _frame;
        var spec = MotionCurves.Of(MotionCurve.Settle)!.Value;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        void OnRendering(object? sender, object args)
        {
            var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
            // settle 是不回弹的弹簧，三倍周期时离终点不到千分之一
            if (seconds >= spec.Duration * 3)
            {
                _endGlide?.Invoke(true);
                return;
            }

            var t = MotionCurves.SpringProgress(spec, seconds);
            int Lerp(int a, int b) => a + (int)Math.Round((b - a) * t);
            var width = Lerp(from.Width, target.Width);
            Put(new PixelRect(Lerp(from.X, target.X), Lerp(from.Y, target.Y), width, width), scale);
        }

        CompositionTarget.Rendering += OnRendering;
        _endGlide = finish =>
        {
            _endGlide = null;
            CompositionTarget.Rendering -= OnRendering;
            if (finish)
            {
                Put(target, scale);
                done();
            }
        };
    }

    /// <summary>暂时藏起来（框选时选区没了）；窗口和画布留着。</summary>
    public static void Hide()
    {
        if (!_visible)
        {
            return;
        }

        _endGlide?.Invoke(false);
        _visible = false;
        _tracking = false;
        EndDrag(dropped: false);
        ShowWindow(_hwnd, 0 /* SW_HIDE */);
    }

    /// <summary>收掉：窗口、显卡上的画布、位图、最后一帧都放掉。</summary>
    public static void Close()
    {
        Hide();
        // 取画面的线程可能正画着一帧（最多几毫秒）：等它画完再拆
        lock (Gate)
        {
            _accepts = false;
            ReleaseSurfaces();
            _symbol = false;
            _frame = default;
            _covered = false;
        }

        lock (PublishGate)
        {
            _published = null;
            _publishedSide = 0;
        }

        _uncover?.Dispose();
        _uncover = null;
        _passive = false;
        if (_displayNotification != IntPtr.Zero)
        {
            UnregisterPowerSettingNotification(_displayNotification);
            _displayNotification = IntPtr.Zero;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    /// <summary>没有画面了：还在开（只有深色圆）；symbol：开不了、停了，画上摄像机符号。</summary>
    public static void ShowPlaceholder(bool symbol)
    {
        lock (Gate)
        {
            _accepts = !symbol;
            _image?.Dispose();
            _image = null;
            _symbol = symbol;
        }

        if (_visible)
        {
            Paint(place: false);
        }
    }

    /// <summary>提到最前面（遮罩拿了前台、控制条后出来时会盖住它）。</summary>
    public static void Raise()
    {
        if (_visible)
        {
            SetWindowPos(_hwnd, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE NOMOVE NOACTIVATE */);
        }
    }

    /// <summary>不接鼠标（录屏中截图的框选期间，mac isPassive）。</summary>
    public static void SetPassive(bool passive)
    {
        if (_passive == passive || _hwnd == IntPtr.Zero)
        {
            return;
        }

        _passive = passive;
        if (passive)
        {
            EndDrag(dropped: false);
        }

        var style = GetWindowLong(_hwnd, -20 /* GWL_EXSTYLE */);
        SetWindowLong(_hwnd, -20, passive ? style | ClickThrough : style & ~ClickThrough);
    }

    // ---- 画面（取画面的线程）

    /// <summary>新的一帧（BGRA，紧挨着排）：露着才画；藏着的只记下来，露出来的第一眼就是它、不闪一下空的圆。</summary>
    public static void Push(byte[] bgra, int width, int height)
    {
        if (!_accepts)
        {
            return;
        }

        lock (Gate)
        {
            if (!_accepts)
            {
                return;
            }

            try
            {
                if (_image is { } old && old.SizeInPixels.Width == (uint)width && old.SizeInPixels.Height == (uint)height)
                {
                    old.SetPixelBytes(bgra);
                }
                else
                {
                    _image?.Dispose();
                    _image = CanvasBitmap.CreateFromBytes(
                        CanvasDevice.GetSharedDevice(), bgra, width, height, DirectXPixelFormat.B8G8R8A8UIntNormalized, 96, CanvasAlphaMode.Ignore);
                }
            }
            catch (Exception ex)
            {
                Lost(ex);
                return;
            }
        }

        if (_visible)
        {
            Paint(place: false);
        }
    }

    /// <summary>为截图让开着（含刚露回来的一小会儿）：录屏幕的话这几帧里没有它，录制线程自己补画。</summary>
    public static bool IsCovered
        => _visible && (_covered || Environment.TickCount64 - Interlocked.Read(ref _uncoveredAt) < UncoverLagMs);

    /// <summary>
    /// 录制线程拿一份此刻的画面（预乘 BGRA，side × side，连投影那一圈），at 是它在屏幕上的框；没露着交回 false。
    /// version 传上次拿到的，没变就不重拷（buffer 照旧能用）。
    /// </summary>
    public static bool Copy(ref byte[]? buffer, ref long version, out int side, out PixelRect at)
    {
        lock (PublishGate)
        {
            side = _publishedSide;
            at = _publishedAt;
            if (!_visible || _published is not { } published || side == 0)
            {
                return false;
            }

            if (version == _version && buffer is not null)
            {
                return true;
            }

            var length = side * side * 4;
            if (buffer is null || buffer.Length != length)
            {
                buffer = new byte[length];
            }

            Buffer.BlockCopy(published, 0, buffer, 0, length);
            version = _version;
            return true;
        }
    }

    // ---- 截图让开（哪条线程都能调）

    /// <summary>
    /// 拍屏之前（ScreenCapture）：整扇变全透明、等 DWM 合成完这一帧，它不进截图、长截图。只换透明度，不藏窗口：不经过窗口那条线程，
    /// 悬停、拖着的状态也不丢。拍完调 ShowAfterCapture；一直在拍的（长截图）不用调，停拍 0.6 s 后自己露回来。
    /// </summary>
    public static void HideForCapture()
    {
        if (!_visible)
        {
            return;
        }

        Interlocked.Exchange(ref _coveredUntil, Environment.TickCount64 + CoverMs);
        if (_covered)
        {
            return;
        }

        _covered = true;
        Repaint();
        DwmFlush();
        _uncover ??= new Timer(_ => UncoverIfIdle(), null, Timeout.Infinite, Timeout.Infinite);
        _uncover.Change(CoverMs, Timeout.Infinite);
    }

    /// <summary>这一张拍完了：马上露回来。</summary>
    public static void ShowAfterCapture()
    {
        if (!_covered)
        {
            return;
        }

        _covered = false;
        Interlocked.Exchange(ref _uncoveredAt, Environment.TickCount64);
        Repaint();
    }

    private static void UncoverIfIdle()
    {
        var left = Interlocked.Read(ref _coveredUntil) - Environment.TickCount64;
        if (left > 0)
        {
            try
            {
                _uncover?.Change(left, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
                // 刚好收掉了
            }

            return;
        }

        ShowAfterCapture();
    }

    // ---- 画

    /// <summary>截图自检：不建窗口，按 size 画一张占位（symbol）的样子，交回那张画布（调用方放掉）。</summary>
    internal static CanvasRenderTarget RenderForProbe(CameraSize size, double scale, bool symbol, CanvasBitmap? image = null)
    {
        var diameter = (int)Math.Round(RecordCameraRules.Diameter(size) * scale);
        var side = diameter + 2 * MarginPixels(scale);
        var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), side, side, 96);
        using var ds = target.CreateDrawingSession();
        Draw(ds, side, diameter, scale, image, symbol);
        return target;
    }

    private static int MarginPixels(double scale) => (int)Math.Ceiling(Margin * scale);

    /// <summary>窗口（连投影那一圈）在屏幕上的框。</summary>
    private static PixelRect WindowRect(PixelRect frame, double scale)
    {
        var margin = MarginPixels(scale);
        return new PixelRect(frame.X - margin, frame.Y - margin, frame.Width + 2 * margin, frame.Width + 2 * margin);
    }

    private static void Draw(CanvasDrawingSession ds, int side, int diameter, double scale, CanvasBitmap? image, bool symbol)
    {
        var center = new Vector2(side / 2f, side / 2f);
        var radius = diameter / 2f;
        ds.Clear(Color.FromArgb(0, 0, 0, 0));
        ds.Antialiasing = CanvasAntialiasing.Antialiased;
        using (var mask = new CanvasCommandList(ds))
        {
            using (var inner = mask.CreateDrawingSession())
            {
                inner.FillCircle(center, radius, Color.FromArgb(255, 0, 0, 0));
            }

            using var shadow = new ShadowEffect
            {
                Source = mask,
                BlurAmount = (float)(ShadowBlur * scale),
                ShadowColor = Color.FromArgb(71, 0, 0, 0),
            };
            ds.DrawImage(shadow, 0, (float)(ShadowDrop * scale));
        }

        // 没有画面时看见的底
        ds.FillCircle(center, radius, HudParts.Solid);
        var box = new Windows.Foundation.Rect(center.X - radius, center.Y - radius, diameter, diameter);
        if (image is not null)
        {
            var crop = RecordCameraRules.SquareCrop((int)image.SizeInPixels.Width, (int)image.SizeInPixels.Height);
            using var clip = CanvasGeometry.CreateCircle(ds, center, radius);
            using (ds.CreateLayer(1, clip))
            {
                // 像照镜子那样左右翻转：举右手，画面里的手在右边
                ds.Transform = Matrix3x2.CreateScale(-1, 1, center);
                ds.DrawImage(
                    image, box, new Windows.Foundation.Rect(crop.X, crop.Y, crop.Width, crop.Height), 1,
                    CanvasImageInterpolation.HighQualityCubic);
                ds.Transform = Matrix3x2.Identity;
            }
        }
        else if (symbol)
        {
            using var format = new CanvasTextFormat
            {
                // 同 MenuBitmaps：Win11 是 Segoe Fluent Icons，Win10 是 Segoe MDL2 Assets，两套都有这个字
                FontFamily = Environment.OSVersion.Version.Build >= 22000 ? "Segoe Fluent Icons" : "Segoe MDL2 Assets",
                // 摄像机约占直径的三分之一宽（mac 占 0.32；这个字左右各空一点）
                FontSize = diameter * 0.34f,
                HorizontalAlignment = CanvasHorizontalAlignment.Center,
                VerticalAlignment = CanvasVerticalAlignment.Center,
            };
            ds.DrawText(Glyphs.VideoFilled, box, Theme.Shot.HudTertiaryLabel, format);
        }

        ds.DrawCircle(center, radius - 0.5f, Rim, 1);
    }

    /// <summary>
    /// 画一帧、交给系统。place：位置、大小变了（UI 线程）；只换像素时不带位置，不碰窗口那条线程。画不成（显卡掉了：驱动重置、远程桌面切换）
    /// 丢掉这一套，下一帧重建。
    /// </summary>
    private static void Paint(bool place)
    {
        if (!Monitor.TryEnter(Gate, 100))
        {
            // 那边正画着，画的就是最新的样子
            return;
        }

        try
        {
            if (_hwnd == IntPtr.Zero || _frame.Width <= 0)
            {
                return;
            }

            var window = WindowRect(_frame, _scale);
            var side = window.Width;
            if (!Reserve(side) || _canvas is not { } canvas || _pixels is not { } pixels)
            {
                return;
            }

            using (var ds = canvas.CreateDrawingSession())
            {
                Draw(ds, side, _frame.Width, _scale, _image, _symbol);
            }

            canvas.GetPixelBytes(pixels.AsBuffer(), 0, 0, side, side);
            var row = side * 4;
            for (var y = 0; y < side; y++)
            {
                Marshal.Copy(pixels, y * row, _bits + y * _capacity * 4, row);
            }

            lock (PublishGate)
            {
                (_pixels, _published) = (_published is { } spare && spare.Length == pixels.Length ? spare : new byte[pixels.Length], pixels);
                _publishedSide = side;
                _publishedAt = window;
                _version++;
            }

            Present(place || _placePending, side);
            _placePending = false;
        }
        catch (Exception ex)
        {
            Lost(ex);
        }
        finally
        {
            Monitor.Exit(Gate);
        }
    }

    /// <summary>画面没变、只换透明度（截图让开、露回来）：把手上那张再交一次。</summary>
    private static void Repaint()
    {
        if (!Monitor.TryEnter(Gate, 100))
        {
            return;
        }

        try
        {
            if (_hwnd != IntPtr.Zero && _bitmap != IntPtr.Zero && _frame.Width > 0)
            {
                Present(place: false, WindowRect(_frame, _scale).Width);
            }
        }
        finally
        {
            Monitor.Exit(Gate);
        }
    }

    private static void Lost(Exception ex)
    {
        Log.Warn($"record.camera-draw-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        ReleaseSurfaces();
    }

    /// <summary>画布和交给系统的位图按大号备着（换大小时不重建），缩放变大了才重建。</summary>
    private static bool Reserve(int side)
    {
        if (_canvas is not null && _bitmap != IntPtr.Zero && side <= _capacity)
        {
            return true;
        }

        _canvas?.Dispose();
        _canvas = null;
        if (_bitmap != IntPtr.Zero)
        {
            DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
        }

        _capacity = Math.Max(side, (int)Math.Ceiling(RecordCameraRules.Diameter(CameraSize.Large) * _scale) + 2 * MarginPixels(_scale));
        _canvas = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), _capacity, _capacity, 96);
        _pixels = new byte[_capacity * _capacity * 4];
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            var info = new BitmapInfo { Size = 40, Width = _capacity, Height = -_capacity, Planes = 1, BitCount = 32 };
            _bitmap = CreateDIBSection(screenDc, &info, 0, out _bits, IntPtr.Zero, 0);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        return _bitmap != IntPtr.Zero && _bits != IntPtr.Zero;
    }

    /// <summary>交给系统。内存 DC 现建现删：取画面那边的线程是线程池的，DC 归建它的线程，线程一退就作废。</summary>
    private static void Present(bool place, int side)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memoryDc = CreateCompatibleDC(screenDc);
        var previous = SelectObject(memoryDc, _bitmap);
        try
        {
            var window = WindowRect(_frame, _scale);
            var position = new Point32 { X = window.X, Y = window.Y };
            var size = new Size32 { Width = side, Height = side };
            var source = new Point32();
            var blend = new BlendFunction { SourceConstantAlpha = (byte)(_covered ? 0 : 255), AlphaFormat = 1 /* AC_SRC_ALPHA */ };
            if (!UpdateLayeredWindow(_hwnd, screenDc, place ? &position : null, &size, memoryDc, &source, 0, &blend, 0x2 /* ULW_ALPHA */))
            {
                Log.Warn($"record.camera-update-failed {Marshal.GetLastWin32Error()}");
            }
        }
        finally
        {
            SelectObject(memoryDc, previous);
            DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static void ReleaseSurfaces()
    {
        _image?.Dispose();
        _image = null;
        _canvas?.Dispose();
        _canvas = null;
        _pixels = null;
        _capacity = 0;
        if (_bitmap != IntPtr.Zero)
        {
            DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
            _bits = IntPtr.Zero;
        }
    }

    /// <summary>只换位置（拖、跟着选区走）：不重画。</summary>
    private static void Move(PixelRect frame)
    {
        _frame = frame;
        var window = WindowRect(frame, _scale);
        SetWindowPos(_hwnd, IntPtr.Zero, window.X, window.Y, 0, 0, 0x0001 | 0x0004 | 0x0010 /* NOSIZE NOZORDER NOACTIVATE */);
        lock (PublishGate)
        {
            _publishedAt = window;
            _version++;
        }
    }

    // ---- 窗口（UI 线程）

    private static bool Ensure()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return true;
        }

        var instance = new HINSTANCE(PInvoke.GetModuleHandle(default(PCWSTR)).Value);
        if (!_registered)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = ProcPtr,
                hInstance = instance,
                // 普通箭头（同 mac）：不设的话留着遮罩的十字
                hCursor = new HCURSOR(LoadCursor(IntPtr.Zero, 32512 /* IDC_ARROW */)),
            };
            fixed (char* className = ClassName)
            {
                windowClass.lpszClassName = new PCWSTR(className);
                if (PInvoke.RegisterClassEx(in windowClass) == 0)
                {
                    Log.Warn($"record.camera-class-failed {Marshal.GetLastWin32Error()}");
                    return false;
                }
            }

            _registered = true;
        }

        // 窗口标题就是读屏念的名字（mac 小窗的 accessibilityLabel）
        _hwnd = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, T("摄像头小窗"), WsPopup, 0, 0, 1, 1, default, IntPtr.Zero, instance, (void*)0).Value;
        if (_hwnd == IntPtr.Zero)
        {
            Log.Warn($"record.camera-create-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        var guid = ConsoleDisplayState;
        _displayNotification = RegisterPowerSettingNotification(_hwnd, &guid, 0 /* DEVICE_NOTIFY_WINDOW_HANDLE */);
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT Proc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (OnMessage(msg, wParam.Value, lParam.Value) is { } result)
            {
                return new LRESULT(result);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"record.camera-proc-failed {ex.GetType().Name}");
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    /// <summary>自己处理了的交回结果，别的交回 null（照系统默认的来）。</summary>
    private static int? OnMessage(uint msg, nuint kind, nint point)
    {
        PInvoke.GetCursorPos(out var cursor);
        switch (msg)
        {
            case 0x0084: // WM_NCHITTEST：四周的投影不算小窗（问的是哪一点在 lParam 里，两个带符号的 16 位）
                return RecordCameraRules.Hits(_frame, (short)(point & 0xFFFF), (short)((point >> 16) & 0xFFFF))
                    ? 1 /* HTCLIENT */
                    : -1 /* HTTRANSPARENT */;
            case 0x0021: // WM_MOUSEACTIVATE：点它不激活
                return 3 /* MA_NOACTIVATE */;
            case 0x0201: // WM_LBUTTONDOWN：按下的那一点离框的左上多远，拖的时候不变（换大小走到一半被抓住：先落到终点）
                _endGlide?.Invoke(true);
                _grab = (cursor.X - _frame.X, cursor.Y - _frame.Y);
                SetCapture(_hwnd);
                Raise();
                return 0;
            case 0x0200: // WM_MOUSEMOVE
                if (_grab is { } grab)
                {
                    var moved = _frame with { X = cursor.X - grab.X, Y = cursor.Y - grab.Y };
                    if (moved != _frame)
                    {
                        Move(moved);
                        Dragged?.Invoke();
                    }
                }

                if (!_tracking)
                {
                    var track = new TrackMouse { Size = (uint)sizeof(TrackMouse), Flags = 0x2 /* TME_LEAVE */, Window = _hwnd };
                    _tracking = TrackMouseEvent(ref track);
                    Hovered?.Invoke(true);
                }

                return 0;
            case 0x02A3: // WM_MOUSELEAVE
                _tracking = false;
                Hovered?.Invoke(false);
                return 0;
            case 0x0202: // WM_LBUTTONUP
                EndDrag(dropped: true);
                return 0;
            case 0x0215: // WM_CAPTURECHANGED：别的窗口抢走了鼠标，当松手
                if (_grab is not null)
                {
                    _grab = null;
                    Dropped?.Invoke();
                }

                return 0;
            case 0x007E: // WM_DISPLAYCHANGE
                DisplaysChanged?.Invoke();
                return null;
            case 0x0218 when kind == 0x8013: // WM_POWERBROADCAST / PBT_POWERSETTINGCHANGE：POWERBROADCAST_SETTING { Guid; uint DataLength; byte Data[] }
                var setting = (byte*)point;
                if (setting != null && *(Guid*)setting == ConsoleDisplayState && *(uint*)(setting + 16) >= 4)
                {
                    DisplayPower?.Invoke(*(uint*)(setting + 20) != 0); // 变暗（2）还算开着：人可能就在跟前
                }

                return null;
            default:
                return null;
        }
    }

    private static void EndDrag(bool dropped)
    {
        if (_grab is null)
        {
            return;
        }

        _grab = null;
        ReleaseCapture();
        if (dropped)
        {
            Dropped?.Invoke();
        }
    }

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

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouse
    {
        public uint Size;
        public uint Flags;
        public IntPtr Window;
        public uint HoverTime;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr destinationDc, Point32* position, Size32* size, IntPtr sourceDc, Point32* source,
        uint key, BlendFunction* blend, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("user32.dll", EntryPoint = "LoadCursorW")]
    private static partial IntPtr LoadCursor(IntPtr instance, IntPtr name);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetCapture(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackMouseEvent(ref TrackMouse track);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateDIBSection(IntPtr dc, BitmapInfo* info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr dc);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmFlush();

    [LibraryImport("user32.dll")]
    private static partial IntPtr RegisterPowerSettingNotification(IntPtr recipient, Guid* setting, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnregisterPowerSettingNotification(IntPtr handle);
}
