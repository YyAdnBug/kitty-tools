// 窗口逐帧变大时，不让里面空出一条（0.8.0 真机核验，2026-12-31 屏上逐帧自检量到的）：窗口一变大，系统当场就把新的那一截画出来，装 XAML 内容的
// 子窗口（DesktopChildSiteBridge）和它里面的画面却要晚一两帧才跟上——浅色的面板右边、下边露一条白，搜出结果长高那一下是整整一块白，
// 录制控制条、状态屏的胶囊是一条黑，右对齐的按钮还跟着左右抖一下。
// 办法：动之前先把那扇子窗口撑到够大（Hold，父窗口会裁掉多出来的），内容、亚克力都先画好在那儿，窗口只管一点点露出来；停了自己放开。
// - 面板（亚克力）：改大小都走 Place。内容当场按新的大小排好，窗口晚一帧再跟过去，那时里面已经画上了——连着打字、按住方向键这种不带动画的
//   当场换大小也一样，长高时底下不空一块、变矮时底栏不被切掉一帧。
// - 控制条、胶囊（自己铺底色）：内容就在撑大的那一块里排，贴右边的（right）子窗口的右边线始终对着窗口的右边线，窗口往左长时里面一个像素不动。
// - 撑出来的那截自己也要一两帧才画上：面板先等这几帧再开始长（Hold 交回要等几帧，给 FrameSpring.Start）；控制条、胶囊露面前就撑好，一直撑着
//   （Keep，它们没有菜单）。面板只在动的时候撑：一直撑着的话 XamlRoot 比窗口大，菜单、对话框会摆到看不见的地方去。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace KittyTools;

internal sealed unsafe partial class WindowStage
{
    private const uint WmWindowPosChanging = 0x0046;
    private const uint WmNcDestroy = 0x0082;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;

    /// <summary>最后一次撑之后多久放开（ms）：最长的那根弹簧（island、settle）也早停了。</summary>
    private const int ReleaseMs = 900;

    /// <summary>撑出来的那截画到屏幕上要几帧。</summary>
    private const int PaintFrames = 2;

    /// <summary>子窗口 → 它的这一份；窗口销毁时拿掉。只在界面线程上碰。</summary>
    private static readonly Dictionary<IntPtr, WindowStage> Stages = [];

    private readonly Window _window;
    private readonly IntPtr _bridge;
    private readonly bool _pin;
    private readonly bool _right;
    private DispatcherQueueTimer? _timer;
    private int _keep;
    private int _width;
    private int _height;

    /// <summary>内容已经照着排了、窗口还没过去的那个框（Place）：连着里面的宽高。</summary>
    private (RectInt32 Frame, int Width, int Height, Action<RectInt32> Move)? _next;

    /// <summary>窗口还要等几帧才过去；放进来的时刻。</summary>
    private int _wait;
    private long _placed;

    private WindowStage(Window window, IntPtr bridge, bool pin, bool right)
        => (_window, _bridge, _pin, _right) = (window, bridge, pin, right);

    /// <summary>
    /// 这扇窗口接下来要逐帧变大，客户区最大会到 width × height（物理像素，冲过头的那一点自己加上）。连着调只会越撑越大，最后一次之后不到一秒自己放开。
    /// 内容仍按窗口此刻的大小排。交回要先等几帧再开始长（撑出来的那截画上了才能露）；本来就够大是 0。撑不成就照旧，露一条边，不影响别的。
    /// </summary>
    public static int Hold(Window window, double width, double height)
        => Of(window, pin: true, right: false) is { } stage && stage.Hold(width, height) ? PaintFrames : 0;

    /// <summary>从现在起一直撑到至少 width 宽（物理像素）：没有菜单、自己铺底色的小条，露面之前调。right：贴着窗口的右边线（往左长的）。</summary>
    public static void Keep(Window window, double width, bool right = false)
    {
        if (Of(window, pin: false, right) is { } stage)
        {
            stage._keep = stage._width = Math.Max(stage._keep, (int)Math.Ceiling(width));
            stage.Fit();
        }
    }

    /// <summary>
    /// 窗口摆成 frame（外框，物理像素）：内容当场按那么大排，窗口等它画上了再过去——平常晚一帧，变大到没画过的地方要等 PaintFrames 帧。
    /// 逐帧走的弹簧每帧调一次，窗口就一直跟在内容后面一帧。没露面（藏着、隐身着）的、只挪地方不改大小的当场摆。
    /// move：真去摆的那一下（要另记一笔的窗口自己给），不给就是 AppWindow.MoveAndResize。
    /// </summary>
    public static void Place(Window window, RectInt32 frame, Action<RectInt32>? move = null)
    {
        move ??= window.AppWindow.MoveAndResize;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        if (Of(window, pin: true, right: false) is not { _pin: true } stage)
        {
            move(frame);
            return;
        }

        var (size, client) = (window.AppWindow.Size, window.AppWindow.ClientSize);
        if (!window.AppWindow.IsVisible || WindowReveal.IsCloaked(hwnd) ||
            (stage._next is null && size.Width == frame.Width && size.Height == frame.Height))
        {
            stage.Forget();
            move(frame);
            return;
        }

        // 上一帧放进来的那个该走了（弹簧每帧来一次）。同一帧里连着放两个的只算后一个
        if (stage._next is { } last && stage._wait <= 1 && Stopwatch.GetElapsedTime(stage._placed).TotalMilliseconds > 3)
        {
            stage._next = null;
            last.Move(last.Frame);
            (size, client) = (window.AppWindow.Size, window.AppWindow.ClientSize);
        }

        var (width, height) = (frame.Width - size.Width + client.Width, frame.Height - size.Height + client.Height);
        var waiting = stage._next is not null;
        stage._wait = stage.Hold(width, height) ? PaintFrames : waiting ? stage._wait : 1;
        stage._next = (frame, width, height, move);
        stage._placed = Stopwatch.GetTimestamp();
        stage.Pin(width, height);
        CompositionTarget.Rendering -= stage.OnRendering;
        CompositionTarget.Rendering += stage.OnRendering;
    }

    /// <summary>窗口的外框；正等着过去的按要去的那个算。</summary>
    public static RectInt32 FrameOf(Window window)
    {
        var bridge = FindWindowExW(WinRT.Interop.WindowNative.GetWindowHandle(window), IntPtr.Zero, "Microsoft.UI.Content.DesktopChildSiteBridge", null);
        var (position, size) = (window.AppWindow.Position, window.AppWindow.Size);
        return Stages.TryGetValue(bridge, out var stage) && stage._next is { } next
            ? next.Frame
            : new RectInt32(position.X, position.Y, size.Width, size.Height);
    }

    private void OnRendering(object? sender, object e)
    {
        if (_wait-- > 0 && _next is not null && Stages.ContainsKey(_bridge))
        {
            return;
        }

        var next = _next;
        Forget();
        if (next is { } due && Stages.ContainsKey(_bridge))
        {
            due.Move(due.Frame);
        }
    }

    private void Forget()
    {
        _next = null;
        CompositionTarget.Rendering -= OnRendering;
    }

    private static WindowStage? Of(Window window, bool pin, bool right)
    {
        var bridge = FindWindowExW(WinRT.Interop.WindowNative.GetWindowHandle(window), IntPtr.Zero, "Microsoft.UI.Content.DesktopChildSiteBridge", null);
        if (bridge == IntPtr.Zero)
        {
            return null;
        }

        if (!Stages.TryGetValue(bridge, out var stage))
        {
            if (!SetWindowSubclass(bridge, &Proc, 1, 0))
            {
                return null;
            }

            var made = stage = new WindowStage(window, bridge, pin, right);
            Stages[bridge] = made;
            // 一开始关就放手：Close 里面系统还会接着派消息，那时到点的计时器去改正在拆的内容就是闪退（0xC000027B，屏上自检抓到的）
            WindowRelease.OnClosed(window, made.Drop);
        }

        return stage;
    }

    /// <summary>撑到这么大；比眼下的大（要等它画上）是 true。</summary>
    private bool Hold(double width, double height)
    {
        var client = _window.AppWindow.ClientSize;
        var (wasWidth, wasHeight) = (Math.Max(_width, client.Width), Math.Max(_height, client.Height));
        _width = Math.Max(_width, Math.Max(client.Width, (int)Math.Ceiling(width)));
        _height = Math.Max(_height, Math.Max(client.Height, (int)Math.Ceiling(height)));
        Fit();
        // 停了就放手（计时器的 Tick 抓着这一份，这一份又拿着计时器）
        _timer?.Stop();
        _timer = _window.DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(ReleaseMs);
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Release();
        _timer.Start();
        return _width > wasWidth || _height > wasHeight;
    }

    /// <summary>窗口要关了：什么都不再动它。</summary>
    private void Drop()
    {
        _timer?.Stop();
        _timer = null;
        Forget();
        Stages.Remove(_bridge);
    }

    /// <summary>子窗口回到和窗口一样大，内容照旧铺满。</summary>
    private void Release()
    {
        _timer?.Stop();
        _timer = null;
        if (!Stages.ContainsKey(_bridge))
        {
            return;
        }

        (_width, _height) = (_keep, 0);
        if (_pin && _window.Content is FrameworkElement root)
        {
            (root.Width, root.Height) = (double.NaN, double.NaN);
            (root.HorizontalAlignment, root.VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        Fit();
    }

    /// <summary>照窗口此刻的客户区摆一次子窗口；多撑的那截在 Proc 里加。</summary>
    private void Fit()
    {
        var client = _window.AppWindow.ClientSize;
        SetWindowPos(_bridge, IntPtr.Zero, 0, 0, client.Width, client.Height, NoZOrder | NoActivate);
    }

    /// <summary>子窗口要改成 width × height（窗口的客户区那么大）：撑到够大，内容仍按客户区排。</summary>
    private void Adjust(WindowPos* position)
    {
        var (width, height) = (position->Width, position->Height);
        position->Width = Math.Max(width, _width);
        position->Height = Math.Max(height, _height);
        if (_right)
        {
            position->X = width - position->Width;
            position->Flags &= ~NoMove;
        }

        if (_pin)
        {
            // 内容走在窗口前面时照它的
            var (inner, tall) = _next is { } next ? (next.Width, next.Height) : (width, height);
            Pin(inner, tall);
        }
    }

    /// <summary>内容排成 width × height（物理像素），贴着左上角。</summary>
    private void Pin(int width, int height)
    {
        if (_window.Content is FrameworkElement { XamlRoot.RasterizationScale: > 0 and var scale } root)
        {
            (root.HorizontalAlignment, root.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
            (root.Width, root.Height) = (width / scale, height / scale);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static IntPtr Proc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data)
    {
        if (message == WmWindowPosChanging && lParam != IntPtr.Zero)
        {
            try
            {
                var position = (WindowPos*)lParam;
                if ((position->Flags & NoSize) == 0 && Stages.TryGetValue(hwnd, out var stage) && stage._width > 0)
                {
                    stage.Adjust(position);
                }
            }
            catch (Exception ex)
            {
                // 窗口正在关：内容已经拆了。窗口过程里抛出去就是闪退
                Log.Warn($"window.stage-failed {ex.GetType().Name}");
            }
        }
        else if (message == WmNcDestroy)
        {
            Stages.Remove(hwnd);
        }

        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public IntPtr Window;
        public IntPtr After;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public uint Flags;
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowExW(IntPtr parent, IntPtr after, string? className, string? title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(
        IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, UIntPtr, UIntPtr, IntPtr> proc, nuint id, nuint data);

    [LibraryImport("comctl32.dll")]
    private static partial IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
