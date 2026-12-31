// 录屏时在画面上画（PLAN-v66，照 mac Screenshot/RecordPen.swift 和 ScreenRecorder.toggleDrawing）：控制条上点画笔 → 在被录的区域里按住拖就画
// （画笔 / 箭头 / 矩形，Shift 画正、画直），松手 2.5 秒后自己淡掉，画的都录进视频。颜色、粗细是截图标注里那个工具上次的样式。
// 再点一下亮着的工具、按 Esc（临时热键）、暂停、停止都是不画了；已经画上的照样到点淡掉；停止、放弃的那一刻全清掉。
// - 接鼠标的是一扇盖住被录区域的窗口（画布），只在画的时候露着：下面的程序这时点不到、滚轮也滚不到，键盘照旧归它们（不激活）。
//   逐像素透明的分层窗口在全透明的地方点得穿，所以画布是整扇 1/255 不透明的中灰：盖上去每个像素最多差半级，看不出、录出来也一样。
//   光标是十字（mac 想换、换不了：它不在前台）。控制条、摄像头小窗、圈和胶囊都提到画布上面，一直点得到。
// - 画出来的是点穿的小窗口（LayeredLayer），一笔切成一格一格：手往前走只重画最后那一两格，整屏一大笔也跟得上手；淡掉只换整扇的透明度。
//   录屏幕时系统照实录进去；录单个窗口时抓到的只有那扇窗口，录制线程自己来拿一份画进视频（Snapshot、DrawAll，同点按圈）。
// 形状、留多久、重画哪几格的规则在 Core 的 RecordPenRules。
// 线程：都在 UI 线程上；Snapshot、DrawAll 哪条线程都能调（笔画的那份列表由 Gate 挡着，PenMark 不可变）。
// ponytail: 画笔每一帧把整条笔迹描一遍（只贴到变了的那几格）：上万个点的一笔会慢，真碰到再照 mac penPath(near:) 只描附近那几截。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class RecordPen
{
    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */;
    private const string ClassName = "KittyTools.RecordPen";

    /// <summary>淡完了留着下次用的小窗口最多几扇。</summary>
    private const int MaxSpare = 8;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;

    private static readonly CanvasStrokeStyle Round = new()
    {
        StartCap = CanvasCapStyle.Round,
        EndCap = CanvasCapStyle.Round,
        LineJoin = CanvasLineJoin.Round,
    };

    /// <summary>一笔：经过的点、最新的样子、屏上画着的那几格。</summary>
    private sealed class Stroke
    {
        public required PenMark Mark { get; set; }

        /// <summary>屏上画着的是哪一份。</summary>
        public PenMark? Painted { get; set; }

        public List<PointD> Points { get; } = new();

        public bool Constrained { get; set; }

        /// <summary>手又动了，Mark 还没跟上（一帧跟一次）。</summary>
        public bool Moved { get; set; }

        public Dictionary<PixelRect, LayeredLayer> Tiles { get; } = new();
    }

    private static readonly object Gate = new();
    private static readonly List<Stroke> Strokes = new();
    private static readonly Stack<LayeredLayer> Spare = new();

    private static bool _open;
    private static PixelBounds _bounds;
    private static IntPtr _window;
    private static bool _registered;
    private static IntPtr _board;

    /// <summary>画布此刻摆在哪（屏幕物理像素）：消息里的坐标是它里面的。</summary>
    private static PixelRect _placed;

    /// <summary>手里这一笔。</summary>
    private static Stroke? _current;
    private static bool _running;
    private static bool _reduced;
    private static int? _escape;

    /// <summary>正在用哪样画；没在画是 null。</summary>
    public static AnnotationKind? Tool { get; private set; }

    /// <summary>开始画、换了一样、不画了：控制条上那几颗跟着变。</summary>
    public static event Action? Changed;

    /// <summary>画布（点按圈不画在它上面、截图的窗口列表跳过它）。</summary>
    public static bool Owns(IntPtr hwnd) => hwnd != IntPtr.Zero && hwnd == _board;

    /// <summary>被录的那一块此刻在屏幕上的框（录单个窗口时跟着窗口走）。</summary>
    private static PixelRect Region
    {
        get
        {
            var bounds = _window != IntPtr.Zero && RecordingFrame.WindowBounds(_window) is { } now ? now : _bounds;
            return new PixelRect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        }
    }

    // ---- 开、关

    /// <summary>开录：记下录哪儿。画布第一次画的时候才建。</summary>
    public static void Open(PixelBounds region, IntPtr window)
    {
        Close();
        (_bounds, _window, _open) = (region, window, true);
    }

    /// <summary>停止、放弃的那一刻：不画了，画上的也马上清掉（同边框和控制条）。</summary>
    public static void Close()
    {
        Stop();
        Rest();
        foreach (var layer in Strokes.SelectMany(stroke => stroke.Tiles.Values).Concat(Spare))
        {
            layer.Close();
        }

        lock (Gate)
        {
            Strokes.Clear();
        }

        Spare.Clear();
        if (_board != IntPtr.Zero)
        {
            DestroyWindow(_board);
            _board = IntPtr.Zero;
        }

        _open = false;
    }

    /// <summary>点了控制条上的画笔 / 箭头 / 矩形：开始画、换一样，再点亮着的那样就不画了。</summary>
    public static void Toggle(AnnotationKind tool)
    {
        if (!_open)
        {
            return;
        }

        if (Tool == tool)
        {
            Stop();
            return;
        }

        if (Tool is null)
        {
            if (!Ensure())
            {
                return;
            }

            Tool = tool;
            var place = _placed = Region;
            SetWindowPos(_board, -1 /* HWND_TOPMOST */, place.X, place.Y, place.Width, place.Height, 0x0010 | 0x0040 /* NOACTIVATE SHOWWINDOW */);
            RecordingHud.Raise();
            CameraBubble.Raise();
            InputOverlay.Raise();
            HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
            OnForegroundChanged((IntPtr)Foreground.Get().Value);
            RecordingHud.Say(T("在画面上拖动来画，按 Esc 退出"));
        }
        else
        {
            Tool = tool;
        }

        Changed?.Invoke();
        Log.Info($"record.pen tool={tool}");
    }

    /// <summary>不画了：鼠标还给下面的程序，手里那一笔算画完，画上的到点再淡。</summary>
    public static void Stop()
    {
        if (Tool is null)
        {
            return;
        }

        End();
        Tool = null;
        ReleaseCapture();
        ShowWindow(_board, 0 /* SW_HIDE */);
        HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
        EscapeKey.Pop(_escape);
        _escape = null;
        Changed?.Invoke();
        Log.Info("record.pen-off");
    }

    /// <summary>Esc = 不画了。Kitty 自己的窗口在前台时（设置窗、截图遮罩）放开，那一下 Esc 归它（mac 转交给本 App 的窗口）。</summary>
    private static void OnForegroundChanged(IntPtr hwnd)
    {
        if (Foreground.IsOurs(new HWND(hwnd)))
        {
            EscapeKey.Pop(_escape);
            _escape = null;
        }
        else
        {
            _escape ??= EscapeKey.Push(Stop);
        }
    }

    /// <summary>录着的那扇窗口挪了（RecordingFrame 每 200 ms 看一眼）：画布跟过去。画上的留在屏幕原处，同点按圈。</summary>
    public static void WindowMoved()
    {
        if (Tool is not null)
        {
            var place = _placed = Region;
            SetWindowPos(_board, 0, place.X, place.Y, place.Width, place.Height, 0x0004 | 0x0010 /* NOZORDER NOACTIVATE */);
        }
    }

    // ---- 一笔

    private static void Begin(AnnotationKind tool, PointD at)
    {
        End();
        _reduced = Motion.Reduced;
        var style = AnnotationStyle.Remembered(SettingsService.Current.ScreenshotToolStyles, tool);
        var scale = Displays.AtPoint((int)at.X, (int)at.Y).Scale;
        var stroke = _current = new Stroke { Mark = new PenMark(tool, style, new[] { at }, false, scale, 0) };
        stroke.Points.Add(at);
        lock (Gate)
        {
            Strokes.Add(stroke);
        }

        if (!_running)
        {
            _running = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private static void Extend(PointD to, bool constrained)
    {
        if (_current is not { } stroke)
        {
            return;
        }

        // 箭头、矩形只看两头
        if (stroke.Mark.Kind != AnnotationKind.Pen && stroke.Points.Count > 1)
        {
            stroke.Points[^1] = to;
        }
        else if (stroke.Points[^1] != to)
        {
            stroke.Points.Add(to);
        }

        stroke.Constrained = constrained;
        stroke.Moved = true;
    }

    /// <summary>松手：从这一刻起留 2.5 秒再淡掉。</summary>
    private static void End()
    {
        if (_current is not { } stroke)
        {
            return;
        }

        _current = null;
        Publish(stroke, RecordingEffects.Now);
    }

    private static void Publish(Stroke stroke, long endedAt)
    {
        stroke.Moved = false;
        var mark = stroke.Mark with { Points = stroke.Points.ToArray(), Constrained = stroke.Constrained, EndedAt = endedAt };
        lock (Gate)
        {
            stroke.Mark = mark;
        }
    }

    // ---- 屏上

    private static void OnRendering(object? sender, object args)
    {
        if (_current is { Moved: true } moving)
        {
            Publish(moving, 0);
        }

        var now = RecordingEffects.Now;
        var region = Region;
        for (var index = Strokes.Count - 1; index >= 0; index--)
        {
            var stroke = Strokes[index];
            if (RecordPenRules.AlphaAt(stroke.Mark, now, _reduced) is not { } alpha)
            {
                foreach (var layer in stroke.Tiles.Values)
                {
                    Recycle(layer);
                }

                lock (Gate)
                {
                    Strokes.RemoveAt(index);
                }

                continue;
            }

            Paint(stroke, region);
            foreach (var layer in stroke.Tiles.Values)
            {
                layer.SetOpacity(alpha);
            }
        }

        if (Strokes.Count == 0)
        {
            Rest();
        }
    }

    /// <summary>把变了的那几格重画一遍；画不到了的（矩形缩小了）收掉。</summary>
    private static void Paint(Stroke stroke, PixelRect region)
    {
        var mark = stroke.Mark;
        if (ReferenceEquals(mark, stroke.Painted))
        {
            return;
        }

        foreach (var tile in RecordPenRules.Tiles(RecordPenRules.Changed(stroke.Painted, mark)))
        {
            if (!RecordPenRules.Touches(mark, tile))
            {
                if (stroke.Tiles.Remove(tile, out var empty))
                {
                    Recycle(empty);
                }

                continue;
            }

            if (!stroke.Tiles.TryGetValue(tile, out var layer))
            {
                layer = Spare.TryPop(out var spare) ? spare : new LayeredLayer { Behind = _board };
                stroke.Tiles[tile] = layer;
            }

            layer.Paint(tile, region, mark, ds => Draw(ds, mark));
        }

        stroke.Painted = mark;
    }

    private static void Recycle(LayeredLayer layer)
    {
        if (Spare.Count >= MaxSpare)
        {
            layer.Close();
            return;
        }

        layer.Hide();
        layer.SetOpacity(1);
        Spare.Push(layer);
    }

    private static void Rest()
    {
        if (_running)
        {
            _running = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    // ---- 画（哪条线程都能调）

    /// <summary>此刻还在画面上的笔画和各自多不透明；一笔都没有是 null。</summary>
    public static IReadOnlyList<(PenMark Mark, double Alpha)>? Snapshot()
    {
        lock (Gate)
        {
            if (Strokes.Count == 0)
            {
                return null;
            }

            var now = RecordingEffects.Now;
            var marks = new List<(PenMark, double)>(Strokes.Count);
            foreach (var stroke in Strokes)
            {
                if (RecordPenRules.AlphaAt(stroke.Mark, now, _reduced) is { } alpha)
                {
                    marks.Add((stroke.Mark, alpha));
                }
            }

            return marks.Count == 0 ? null : marks;
        }
    }

    /// <summary>都画上（录制线程用）：region 是被录的那一块此刻在屏幕上的框，伸出它的裁掉。</summary>
    public static void DrawAll(CanvasDrawingSession ds, IReadOnlyList<(PenMark Mark, double Alpha)> marks, PixelRect region)
    {
        using var clip = ds.CreateLayer(1, new Windows.Foundation.Rect(region.X, region.Y, region.Width, region.Height));
        foreach (var (mark, alpha) in marks)
        {
            using var layer = alpha < 1 ? ds.CreateLayer((float)Math.Max(0, alpha)) : null;
            Draw(ds, mark);
        }
    }

    /// <summary>一笔：底下一圈淡黑（浅底深底上都看得清），上面是颜色。画笔、矩形是描出来的线，箭头是填出来的轮廓。</summary>
    private static void Draw(CanvasDrawingSession ds, PenMark mark)
    {
        if (RecordPenRules.Shape(mark) is not { } shape)
        {
            return;
        }

        var ink = AnnotationRenderer.FromArgb(mark.Style.PaintArgb);
        var halo = Color.FromArgb((byte)Math.Round(255 * RecordPenRules.HaloAlpha), 0, 0, 0);
        var width = (float)mark.Width;
        var around = 2 * (float)(RecordPenRules.HaloDip * mark.Scale);
        switch (shape.Kind)
        {
            case AnnotationKind.Pen when shape.Points.Count == 1:
                var dot = ToVector(shape.Points[0]);
                ds.FillCircle(dot, (width + around) / 2, halo);
                ds.FillCircle(dot, width / 2, ink);
                break;
            case AnnotationKind.Pen:
                using (var path = PenPath(ds, shape.Points))
                {
                    ds.DrawGeometry(path, halo, width + around, Round);
                    ds.DrawGeometry(path, ink, width, Round);
                }

                break;
            case AnnotationKind.Rectangle:
                var rect = new Windows.Foundation.Rect(shape.Rect.X, shape.Rect.Y, shape.Rect.Width, shape.Rect.Height);
                var radius = (float)Math.Min(3 * mark.Scale, Math.Min(rect.Width, rect.Height) / 2);
                using (var box = CanvasGeometry.CreateRoundedRectangle(ds, rect, radius, radius))
                {
                    ds.DrawGeometry(box, halo, width + around, Round);
                    ds.DrawGeometry(box, ink, width, Round);
                }

                break;
            case AnnotationKind.Arrow:
                var outlines = Annotation.ArrowOutlines(shape.From, shape.To, mark.Width, shape.Bend, mark.Style.Option == 1)
                    .Select(outline => CanvasGeometry.CreatePolygon(ds, outline.Select(ToVector).ToArray()))
                    .ToList();
                // 双头是两块：先把两块的淡黑都铺好，再填颜色，中间接上的地方不压出一道
                outlines.ForEach(outline => ds.DrawGeometry(outline, halo, around, Round));
                outlines.ForEach(outline => ds.FillGeometry(outline, ink));
                outlines.ForEach(outline => outline.Dispose());
                break;
        }
    }

    private static Vector2 ToVector(PointD point) => new((float)point.X, (float)point.Y);

    /// <summary>画笔：相邻点的中点之间用二次曲线连（控制点是原来的点），笔迹不起棱角（mac penPath，同截图标注的画笔）。</summary>
    private static CanvasGeometry PenPath(ICanvasResourceCreator creator, IReadOnlyList<PointD> points)
    {
        using var builder = new CanvasPathBuilder(creator);
        builder.BeginFigure(ToVector(points[0]));
        for (var index = 1; index + 1 < points.Count; index++)
        {
            var (point, next) = (ToVector(points[index]), ToVector(points[index + 1]));
            builder.AddQuadraticBezier(point, (point + next) / 2);
        }

        builder.AddLine(ToVector(points[^1]));
        builder.EndFigure(CanvasFigureLoop.Open);
        return CanvasGeometry.CreatePath(builder);
    }

    /// <summary>自检（--record-effects、--motion-screen-test 的 rec）：照真的一样画一笔画笔、一个箭头、一个矩形，马上松手；上一回的还没淡完就不再画。</summary>
    internal static void InjectDemo()
    {
        if (!_open || Strokes.Count > 0)
        {
            return;
        }

        var region = Region;
        PointD At(double x, double y) => new(region.X + region.Width * x, region.Y + region.Height * y);
        void Pull(AnnotationKind tool, params PointD[] points)
        {
            Begin(tool, points[0]);
            foreach (var point in points.Skip(1))
            {
                Extend(point, constrained: false);
            }

            End();
        }

        Pull(AnnotationKind.Pen, Enumerable.Range(0, 30).Select(step => At(0.1 + step * 0.008, 0.4 + 0.1 * Math.Sin(step / 3.0))).ToArray());
        Pull(AnnotationKind.Arrow, At(0.45, 0.6), At(0.6, 0.3));
        Pull(AnnotationKind.Rectangle, At(0.7, 0.3), At(0.9, 0.6));
    }

    // ---- 画布的窗口

    private static bool Ensure()
    {
        if (_board != IntPtr.Zero)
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
                hCursor = new HCURSOR(LoadCursor(IntPtr.Zero, 32515 /* IDC_CROSS */)),
                // 系统现成的中灰画刷，不用释放
                hbrBackground = new HBRUSH(GetStockObject(2 /* GRAY_BRUSH */)),
            };
            fixed (char* className = ClassName)
            {
                windowClass.lpszClassName = new PCWSTR(className);
                if (PInvoke.RegisterClassEx(in windowClass) == 0)
                {
                    Log.Warn($"record.pen-class-failed {Marshal.GetLastWin32Error()}");
                    return false;
                }
            }

            _registered = true;
        }

        _board = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, string.Empty, WsPopup, 0, 0, 1, 1, default, IntPtr.Zero, instance, (void*)0).Value;
        // 整扇 1/255：0 的话系统不把鼠标给它
        if (_board == IntPtr.Zero || !SetLayeredWindowAttributes(_board, 0, 1, 0x2 /* LWA_ALPHA */))
        {
            Log.Warn($"record.pen-create-failed {Marshal.GetLastWin32Error()}");
            if (_board != IntPtr.Zero)
            {
                // 别留着：没调成几乎透明的话下次露出来是一整块灰
                DestroyWindow(_board);
                _board = IntPtr.Zero;
            }

            return false;
        }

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
            Log.Warn($"record.pen-proc-failed {ex.GetType().Name}");
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    /// <summary>自己处理了的交回结果，别的交回 null（右键、滚轮照系统默认的来：都不做，也不穿下去）。</summary>
    private static int? OnMessage(uint msg, nuint keys, nint point)
    {
        // 鼠标消息的 lParam 是画布里的坐标（两个带符号的 16 位）；按住拖出去时是负的、比画布大的，照记，画的时候裁
        PointD At() => new(_placed.X + (short)(point & 0xFFFF), _placed.Y + (short)((point >> 16) & 0xFFFF));
        switch (msg)
        {
            case 0x0021: // WM_MOUSEACTIVATE：点它不激活，打字照旧给下面的程序
                return 3 /* MA_NOACTIVATE */;
            case 0x0201 when Tool is { } tool: // WM_LBUTTONDOWN
                SetCapture(_board);
                Begin(tool, At());
                return 0;
            case 0x0200: // WM_MOUSEMOVE
                Extend(At(), constrained: (keys & 0x0004 /* MK_SHIFT */) != 0);
                return 0;
            case 0x0202: // WM_LBUTTONUP
                End();
                ReleaseCapture();
                return 0;
            case 0x0215: // WM_CAPTURECHANGED：别的窗口抢走了鼠标，当松手
                End();
                return 0;
            default:
                return null;
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll", EntryPoint = "LoadCursorW")]
    private static partial IntPtr LoadCursor(IntPtr instance, IntPtr name);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetCapture(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr GetStockObject(int index);
}
