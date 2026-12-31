// 录屏的选区边框（2026-10-29 用户反馈：开录后选区的边框就没了，不知道在录哪）。照 mac ScreenRecorder.showFrame / ScrollBorderView：
// 倒数一开始就出、停止 / 放弃 / 取消那一刻收；选区外一圈 2 的截图强调色（每次出来现取）。倒数时走蚂蚁线，录着是实线，暂停是静止的
// 灰色虚线；线外面有一圈淡淡的发光，暂停时没有（PLAN-v52 复查；分段、亮度的数在 RecordingFrameRules）。
// 贴着屏幕边、外面放不下的那一侧：录屏收进选区里面画（线不进录屏，整屏、最大化的窗口也看得出在录哪；mac 是不画，
// 用户反馈「还是没有边框」后改的），这几条要设「不进截图 / 录屏」，设不上（老系统）就照 mac 不画；长截图一律只画外面。收进里面的一直是实线。
// 四条细窗口各占一条边，自己在 WM_ERASEBKGND 里填颜色（不建 XAML）；虚线的缝填一种近乎黑的颜色、设成整扇窗口的透明色。
// WS_EX_LAYERED | WS_EX_TRANSPARENT 让鼠标点穿，不激活、不进任务栏和 Alt+Tab。发光另是四扇逐像素透明的细窗口（LayeredLayer），
// 只画线外面那半圈：里半圈在选区里，会录进视频、拼进长截图（MAC-DIFF）。
// 「不进截图 / 录屏」（WDA_EXCLUDEFROMCAPTURE）只设在收进选区里面的那几条上：用户机器上（2026-10-29 实测，对照条
// 看不到）设了它的这种分层窗口连屏幕上都不显示，四条全设时边框整个看不见。选区外的线本来就不在录屏 / 长截图裁的范围里。
// 录的是一扇窗口时（WGC 跟着窗口录），每 200 ms 按窗口现在的位置重摆。
// 长截图也用它（同 mac ScrollCapture 的 ScrollBorderView）：另一套四条，录屏时也能截长图，两套各管各的。它的发光慢慢呼吸，自动滚动时
// 换成走着的蚂蚁线、发光停在中间值，对不上时变橙。
// 录屏时截图拍不到这一圈（CaptureCover），同 mac。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.UI.Dispatching;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class RecordingFrame
{
    private const string ClassName = "KittyTools.RecordingFrame";
    private const uint WsPopup = 0x80000000;
    private const uint WsExFlags = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ |
                                   0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT */;
    private const uint LwaColorKey = 0x1;
    private const uint LwaAlpha = 0x2;

    /// <summary>虚线的缝填的颜色（近乎黑，和强调色、橙、灰都撞不上），设成窗口的透明色。</summary>
    private const uint GapColor = 0x00010101;

    /// <summary>换色过渡多久（mac applyColor 0.2 秒）。</summary>
    private const int TintMs = 200;

    /// <summary>systemOrange（同面板状态行的橙字）、systemGray，都是深色那一档。</summary>
    private static readonly Color Orange = Color.FromArgb(255, 255, 159, 10);
    private static readonly Color Gray = Color.FromArgb(255, 142, 142, 147);

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> WndProcPtr = &WndProc;
    private static readonly Frame Recording = new("record", scrolling: false);
    private static readonly Frame Scrolling = new("scroll", scrolling: true);
    private static HINSTANCE _instance;
    private static bool _registered;

    /// <summary>
    /// 录屏：倒数开始时出（counting，走蚂蚁线）；录屏开始时再调一次，已经在了就停成实线。window 不是 0 时跟着那扇窗口走。
    /// </summary>
    public static void Show(PixelBounds region, IntPtr window = default, bool counting = false) => Recording.Show(region, window, counting);

    public static void Hide() => Recording.Hide();

    /// <summary>长截图：选区收起、开始滚时出，完成 / 放弃时收。</summary>
    public static void ShowScrolling(PixelBounds region) => Scrolling.Show(region, IntPtr.Zero, marching: false);

    public static void HideScrolling() => Scrolling.Hide();

    /// <summary>长截图对不上时边框变橙、接上了换回粉色（REVIEW G2，mac ScrollBorderView）。</summary>
    public static void SetScrollingLost(bool lost) => Scrolling.SetLost(lost);

    /// <summary>录屏暂停时边框换成灰色虚线、继续时换回来（PLAN-v43 R230，mac ScrollBorderView.setPaused）。</summary>
    public static void SetRecordingPaused(bool paused) => Recording.SetPaused(paused);

    /// <summary>截图拍屏的那一下，录屏的边框跟着让开 / 露回来（CaptureCover；发光那几扇它自己管）。</summary>
    public static void RefreshCover() => Recording.RefreshCover();

    /// <summary>是不是边框的窗口（截图的窗口列表跳过：它们不在冻结帧里，悬停也选不到）。</summary>
    public static bool Owns(IntPtr hwnd) => Recording.SideOf(hwnd) >= 0 || Scrolling.SideOf(hwnd) >= 0;

    private sealed class Frame
    {
        private readonly string _name;
        private readonly bool _scrolling;
        private readonly IntPtr[] _strips = new IntPtr[4];
        private readonly LayeredLayer[] _glow = { new(), new(), new(), new() };
        private RecordingFrameRules.Strip[] _lines = new RecordingFrameRules.Strip[4];
        private bool _shown;
        private bool _marching;
        private bool _paused;
        private bool _lost;

        /// <summary>线的颜色：从 _from 过渡到 _to，_tintedAt 是换的那一刻。</summary>
        private Color _from;
        private Color _to;
        private long _tintedAt;

        /// <summary>蚂蚁线 / 呼吸从哪一刻走起；_phase 是蚂蚁线此刻往前走了几个像素。</summary>
        private long _movedAt;
        private double _phase;

        private IntPtr _window;
        private PixelBounds _region;
        private PixelRect _screen;
        private double _scale = 1;
        private DispatcherQueueTimer? _follow;
        private DispatcherQueueTimer? _beat;

        public Frame(string name, bool scrolling)
        {
            _name = name;
            _scrolling = scrolling;
        }

        private bool Dashed => _marching || _paused;

        /// <summary>这个样子该是什么颜色（mac applyColor）：暂停灰、对不上橙，平时是此刻的强调色。</summary>
        private Color Target => _paused ? Gray : _lost ? Orange : Theme.Shot.Accent;

        /// <summary>第几条是它（上、下、左、右）；不是这一套的返回 -1。</summary>
        public int SideOf(IntPtr hwnd) => hwnd == IntPtr.Zero ? -1 : Array.IndexOf(_strips, hwnd);

        public void Show(PixelBounds region, IntPtr window, bool marching)
        {
            if (_shown)
            {
                // 倒数过就已经在了：数完了，蚂蚁线停成实线
                Restyle(marching, _paused, _lost);
                return;
            }

            if (!EnsureClass())
            {
                return;
            }

            (_shown, _window, _marching) = (true, window, marching);
            _from = _to = Target;
            _movedAt = Environment.TickCount64;
            _phase = 0;
            var created = 0;
            for (var i = 0; i < _strips.Length; i++)
            {
                var hwnd = (IntPtr)Native.CreateWindowEx(
                    WsExFlags, ClassName, string.Empty, WsPopup, 0, 0, 0, 0, default, IntPtr.Zero, _instance, (void*)0).Value;
                _strips[i] = hwnd;
                if (hwnd == IntPtr.Zero)
                {
                    // 日志可记 _name：哪一圈边框（Border(…) 传进来的那几个词）
                    Log.Warn($"record.frame-create-failed {_name} {Marshal.GetLastWin32Error()}");
                    continue;
                }

                created++;
                if (!SetLayered(hwnd))
                {
                    Log.Warn($"record.frame-layered-failed {_name} {Marshal.GetLastWin32Error()}");
                }
            }

            Place(window != IntPtr.Zero && WindowBounds(window) is { } bounds ? bounds : region);
            if (window != IntPtr.Zero)
            {
                _follow = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
                _follow.Interval = TimeSpan.FromMilliseconds(200);
                _follow.IsRepeating = true;
                _follow.Tick += (_, _) =>
                {
                    if (WindowBounds(_window) is { } moved && moved != _region)
                    {
                        Place(moved);
                        // 没拖过的摄像头小窗也跟着：不然挪了窗口它就留在原处、录不进去了
                        RecordCamera.WindowMoved();
                        RecordPen.WindowMoved();
                    }
                };
                _follow.Start();
            }

            Log.Info($"record.frame-shown {_name} created={created}");
        }

        public void SetPaused(bool paused) => Restyle(_marching, paused, _lost);

        public void SetLost(bool lost) => Restyle(_marching, _paused, lost);

        /// <summary>样子变了（数完了、暂停 / 继续、对不上 / 接上了、自动滚动开始 / 停了）：虚线实线马上换，颜色慢慢过渡过去（同 mac）。</summary>
        private void Restyle(bool marching, bool paused, bool lost)
        {
            if (!_shown || (marching, paused, lost) == (_marching, _paused, _lost))
            {
                return;
            }

            var now = Environment.TickCount64;
            if (marching != _marching)
            {
                _movedAt = now;
                _phase = 0;
            }

            _from = Tint(now);
            (_marching, _paused, _lost) = (marching, paused, lost);
            (_to, _tintedAt) = (Target, now);
            Refresh();
        }

        /// <summary>整扇的透明度、透明色都按现在的设一遍。</summary>
        public void RefreshCover()
        {
            foreach (var hwnd in _strips)
            {
                if (hwnd != IntPtr.Zero)
                {
                    SetLayered(hwnd);
                }
            }
        }

        /// <summary>截图拍屏的那一下整扇全透明（长截图自己的那一套不用让：它拍的是框里面，拍不到框）；虚线时缝的那种颜色算透明。</summary>
        private bool SetLayered(IntPtr hwnd)
            => SetLayeredWindowAttributes(
                hwnd, GapColor, (byte)(CaptureCover.Covered && !_scrolling ? 0 : 255), Dashed ? LwaAlpha | LwaColorKey : LwaAlpha);

        public void Hide()
        {
            if (!_shown)
            {
                return;
            }

            (_shown, _marching, _paused, _lost) = (false, false, false, false);
            _window = IntPtr.Zero;
            _follow?.Stop();
            _follow = null;
            _beat?.Stop();
            _beat = null;
            for (var i = 0; i < _strips.Length; i++)
            {
                _glow[i].Close();
                if (_strips[i] != IntPtr.Zero)
                {
                    DestroyWindow(_strips[i]);
                    _strips[i] = IntPtr.Zero;
                }
            }
        }

        private void Place(PixelBounds region)
        {
            _region = region;
            var monitor = PInvoke.MonitorFromPoint(
                new System.Drawing.Point(region.Left + region.Width / 2, region.Top + region.Height / 2),
                MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            if (monitor == default || !PInvoke.GetMonitorInfo(monitor, ref info))
            {
                return;
            }

            var screen = info.rcMonitor;
            _screen = new PixelRect(screen.left, screen.top, screen.right - screen.left, screen.bottom - screen.top);
            _scale = Displays.ScaleOf(monitor);
            _lines = RecordingFrameRules.Strips(
                region.Left, region.Top, region.Right, region.Bottom,
                screen.left, screen.top, screen.right, screen.bottom, _scale, insideAtEdges: !_scrolling);
            // 坐标不算隐私：真机上边框没出来时，看日志就知道是没建出来、摆错了地方，还是四条都是空的。
            Log.Info($"record.frame-place {_name} region={region.Left},{region.Top},{region.Right},{region.Bottom} " +
                     $"screen={screen.left},{screen.top},{screen.right},{screen.bottom} " +
                     $"strips={string.Join(' ', _lines.Select(strip => strip.IsEmpty ? "-" : $"{strip.X},{strip.Y},{strip.Width}x{strip.Height}"))}");
            for (var i = 0; i < _strips.Length; i++)
            {
                var hwnd = _strips[i];
                if (hwnd == IntPtr.Zero)
                {
                    continue;
                }

                var strip = _lines[i];
                if (strip.IsEmpty)
                {
                    ShowWindow(hwnd, 0 /* SW_HIDE */);
                    continue;
                }

                // 收进选区里面的线要「不进录屏」，设不上就不画；选区外的线不设（设了在用户机器上屏幕上也看不见）。
                // 跟着窗口走时同一条可能从外面挪到里面，每次都重设。
                var inside = IsInside(strip);
                if (!SetWindowDisplayAffinity(hwnd, inside ? 0x11u /* WDA_EXCLUDEFROMCAPTURE */ : 0u /* WDA_NONE */))
                {
                    Log.Warn($"record.frame-affinity-failed {_name} inside={inside} {Marshal.GetLastWin32Error()}");
                    if (inside)
                    {
                        ShowWindow(hwnd, 0 /* SW_HIDE */);
                        continue;
                    }
                }

                if (!SetWindowPos(hwnd, new IntPtr(-1) /* HWND_TOPMOST */, strip.X, strip.Y, strip.Width, strip.Height,
                        0x0010 /* SWP_NOACTIVATE */ | 0x0040 /* SWP_SHOWWINDOW */))
                {
                    Log.Warn($"record.frame-pos-failed {_name} {Marshal.GetLastWin32Error()}");
                }
            }

            Refresh();
        }

        /// <summary>这一条收在选区里面（外面放不下）。</summary>
        private bool IsInside(RecordingFrameRules.Strip strip)
            => strip.X >= _region.Left && strip.Y >= _region.Top &&
               strip.X + strip.Width <= _region.Right && strip.Y + strip.Height <= _region.Bottom;

        // ---- 画

        /// <summary>按现在的样子重画一遍；还有东西要走（蚂蚁线、呼吸、换色）就开表。</summary>
        private void Refresh()
        {
            // 透明色先设好再画缝，换回实线时画完了再撤：反过来有一下缝是黑的
            if (Dashed)
            {
                RefreshCover();
            }

            Repaint();
            if (!Dashed)
            {
                RefreshCover();
            }

            PaintGlow();
            if (_beat is null)
            {
                _beat = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
                _beat.Interval = TimeSpan.FromMilliseconds(33);
                _beat.IsRepeating = true;
                _beat.Tick += (_, _) => Beat();
            }

            _beat.Start();
        }

        private void Beat()
        {
            // 自动滚动什么时候开始、停，问长截图（面板上的 ▶ ⏸、A 键、对不上自己停的都算）
            if (_scrolling && ScrollingCapture.AutoScrolling != _marching)
            {
                Restyle(!_marching, _paused, _lost);
                return;
            }

            var now = Environment.TickCount64;
            var tinting = now - _tintedAt < TintMs;
            if (_marching && !Motion.Reduced)
            {
                var seconds = (now - _movedAt) / 1000.0;
                _phase = seconds / RecordingFrameRules.MarchSeconds % 1 * (RecordingFrameRules.MarchOn + RecordingFrameRules.MarchOff) * _scale;
                Repaint();
            }
            else if (tinting || !_from.Equals(_to))
            {
                Repaint();
            }

            if (!tinting)
            {
                _from = _to;
            }

            PaintGlow();
            if (!_scrolling && !_marching && !tinting)
            {
                // 录着、暂停着都是静止的
                _beat?.Stop();
            }
        }

        /// <summary>此刻的颜色。</summary>
        private Color Tint(long now)
        {
            var progress = Math.Clamp((now - _tintedAt) / (double)TintMs, 0, 1);
            byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * progress);
            return Color.FromArgb(255, Mix(_from.R, _to.R), Mix(_from.G, _to.G), Mix(_from.B, _to.B));
        }

        /// <summary>四条当场重画（不等 WM_PAINT 排到）。</summary>
        private void Repaint()
        {
            foreach (var hwnd in _strips)
            {
                if (hwnd != IntPtr.Zero)
                {
                    InvalidateRect(hwnd, IntPtr.Zero, true);
                    UpdateWindow(hwnd);
                }
            }
        }

        /// <summary>
        /// 线外面那半圈发光（mac 按实线那一圈的轮廓投影，虚线时也是整圈）：四边各画一次，之后只换整体的不透明度。暂停时是 0、窗口留着、
        /// 照样跟着摆（藏起来再出来会跑到控制条上面；截图要不要让开边框，看的是它们在哪，见 CaptureCover）。
        /// </summary>
        private void PaintGlow()
        {
            var opacity = RecordingFrameRules.Glow(
                _paused, breathes: _scrolling && !_marching && !Motion.Reduced, (Environment.TickCount64 - _movedAt) / 1000.0);
            // 光的颜色和线一起过渡（mac applyColor 两样同一个 0.2 秒）
            var (region, scale, color) = (_region, _scale, Tint(Environment.TickCount64));
            var reach = MonitorLayout.Pixels(RecordingFrameRules.GlowReach, scale);
            PixelRect[] bands =
            {
                new(region.Left - reach, region.Top - reach, region.Width + 2 * reach, reach),
                new(region.Left - reach, region.Bottom, region.Width + 2 * reach, reach),
                new(region.Left - reach, region.Top, reach, region.Height),
                new(region.Right, region.Top, reach, region.Height),
            };
            for (var i = 0; i < bands.Length; i++)
            {
                _glow[i].SetOpacity(opacity);
                _glow[i].Paint(bands[i], _screen, (region, scale, color), ds => DrawGlow(ds, region, scale, color));
            }
        }

        private static void DrawGlow(CanvasDrawingSession ds, PixelBounds region, double scale, Color color)
        {
            var line = MonitorLayout.Pixels(RecordingFrameRules.ThicknessDip, scale);
            using var outline = new CanvasCommandList(ds);
            using (var inner = outline.CreateDrawingSession())
            {
                inner.DrawRectangle(
                    new Windows.Foundation.Rect(region.Left - line / 2.0, region.Top - line / 2.0, region.Width + line, region.Height + line), color, line);
            }

            using var glow = new ShadowEffect
            {
                Source = outline,
                BlurAmount = (float)(RecordingFrameRules.GlowRadius * scale),
                ShadowColor = color,
            };
            ds.DrawImage(glow);
        }

        /// <summary>
        /// 填这一条（WM_ERASEBKGND）：虚线的段填颜色、缝填透明色，每个像素只填一次（先整条铺底再画段的话，合成器可能正好拿到铺了一半的）。
        /// </summary>
        public void Erase(int side, IntPtr dc)
        {
            var color = Tint(Environment.TickCount64);
            var line = CreateSolidBrush((uint)(color.R | (color.G << 8) | (color.B << 16)));
            var strip = _lines[side];
            if (!Dashed || IsInside(strip))
            {
                Fill(dc, side, 0, Whole, line);
            }
            else
            {
                var (on, off) = _marching
                    ? (RecordingFrameRules.MarchOn, RecordingFrameRules.MarchOff)
                    : (RecordingFrameRules.PausedOn, RecordingFrameRules.PausedOff);
                var gap = CreateSolidBrush(GapColor);
                var end = 0;
                foreach (var (from, to) in RecordingFrameRules.Dashes(
                             side, strip, _region.Left, _region.Top, _region.Right, _region.Bottom, on * _scale, off * _scale, _phase))
                {
                    Fill(dc, side, end, from, gap);
                    Fill(dc, side, from, to, line);
                    end = to;
                }

                Fill(dc, side, end, Whole, gap);
                DeleteObject(gap);
            }

            DeleteObject(line);
        }

        /// <summary>一条的末端：比哪条都长，窗口外面的系统自己裁掉。</summary>
        private const int Whole = 1 << 16;

        /// <summary>填一段：上下两条从左数，左右两条从上数。</summary>
        private static void Fill(IntPtr dc, int side, int from, int to, IntPtr brush)
        {
            var across = side < 2;
            var rect = new RECT { left = across ? from : 0, top = across ? 0 : from, right = across ? to : Whole, bottom = across ? Whole : to };
            FillRect(dc, in rect, brush);
        }
    }

    /// <summary>窗口看得见的边界（DWMWA_EXTENDED_FRAME_BOUNDS，不含看不见的拉伸边，同 WindowList）；窗口没了返回 null。</summary>
    internal static PixelBounds? WindowBounds(IntPtr window)
        => DwmGetWindowAttribute(window, 9, out RECT frame, sizeof(RECT)) == 0 && frame.right > frame.left
            ? new PixelBounds(frame.left, frame.top, frame.right, frame.bottom)
            : null;

    private static bool EnsureClass()
    {
        if (_registered)
        {
            return true;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _instance = new HINSTANCE(module.Value);
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = WndProcPtr,
            hInstance = _instance,
        };
        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"record.frame-class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        _registered = true;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == 0x0014 /* WM_ERASEBKGND */)
        {
            foreach (var frame in new[] { Recording, Scrolling })
            {
                if (frame.SideOf((IntPtr)hwnd.Value) is var side and >= 0)
                {
                    frame.Erase(side, (IntPtr)(nint)wParam.Value);
                    return new LRESULT(1);
                }
            }
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    [LibraryImport("user32.dll")]
    private static partial int FillRect(IntPtr hdc, in RECT rect, IntPtr brush);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InvalidateRect(IntPtr hwnd, IntPtr rect, [MarshalAs(UnmanagedType.Bool)] bool erase);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateWindow(IntPtr hwnd);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);

    // LibraryImport 的源生成器认不出 CsWin32 生成的 RECT（SYSLIB1051），这里自己声明一个（同 WindowList）。
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }
}
