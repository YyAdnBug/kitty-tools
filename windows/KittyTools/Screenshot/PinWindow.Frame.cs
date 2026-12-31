// 钉图的外框和动画（PLAN-v65，照 mac 0.12.1 PinPanel）：
// - 钉上：整扇窗口从 1.04 倍弹回原位（spring 0.35 / 0.25）、同时 0.12 s 淡入；超过半屏的、系统关了动画效果的只淡入（后者 0.2 s）。
//   图解好、画上之后才开始，不然先露一块底色。
// - 关掉：0.16 s 先慢后快缩到 0.92 倍 + 淡出；关了动画效果的只淡出。
// - 放回来（「关闭全部钉图」提示上的「撤销」）：停掉关的动画、照原来的位置大小透明度 0.18 s 淡入。
// - 按键缩放（Ctrl+= / Ctrl+- / Ctrl+0）走 settle；滚轮、捏合、圆钮、菜单、拖边一下子到。
// - 隐藏边框和阴影：直角、不画系统的阴影和细边，指针停够 0.3 s 时描一圈灰的细边（白底图钉在白底窗口上，不然找不到它的边）。
// - 拖边、拖角改大小（边上角上换光标）、方向键微调、A 接着标注。
// 窗口没有系统边框（和晾衣绳的卡片 ClotheslineCard 同一招：NoteDeckTiny 去掉非客户区、放开最小宽，DWM 照画圆角、细边、阴影），图正好贴着
// 窗口，逐帧改大小就是逐帧摆窗口。
// 和 mac 不一样的：圆角是 DWM 给的 8（mac 10，或者截图圆角 × 放大倍数）。
using System.Diagnostics;
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.Win32;

namespace KittyTools;

internal sealed partial class PinWindow
{
    /// <summary>钉上的那一下（mac popSpring；规则写 0.3，bounce 封顶 0.25）。</summary>
    private static readonly SpringSpec PopSpring = new(0.35, 0.25);

    /// <summary>关掉缩到多小、多久（mac Beat.pinClose）。</summary>
    private const double CloseScale = 0.92;

    private const double CloseSeconds = 0.16;

    /// <summary>等图解好最多等多久（毫秒）：再慢也先出来。</summary>
    private const int LoadWaitMs = 600;

    /// <summary>第二下按住拖开这么远（DIP）就不算双击（mac 3 点）。</summary>
    private const double DoubleClickSlop = 3;

    /// <summary>逐帧走的窗口：0–1 是从 _from 走到 _to（钉上、按键缩放共用一根）。</summary>
    private readonly FrameSpring _frames;
    private RectD _from;
    private RectD _to;
    private bool _popping;

    /// <summary>整扇窗口眼下的透明度，和第几次淡（换一次就把上一次的作废）。</summary>
    private double _alpha = 1;
    private int _fade;

    /// <summary>正在关（淡出中），或者关掉了、藏着等「撤销」。</summary>
    private bool _fading;

    /// <summary>淡完是藏着等「撤销」（true），还是真的关。</summary>
    private bool _keep;

    /// <summary>关掉之前的框：放回来时照它摆。</summary>
    private RectD? _whole;

    /// <summary>拖着挪时指针离左上角多远（物理像素）；拖边时按着哪个手柄、差多少。</summary>
    private PointD? _grip;
    private (SelectionHandle Handle, double X, double Y)? _pull;

    /// <summary>上一下按在哪、什么时候；这一下是连着的第二下时按在哪（松手还在就是双击）。</summary>
    private long _pressedAt;
    private (int X, int Y) _pressedOn;
    private (int X, int Y)? _second;

    private InputSystemCursorShape _shape = InputSystemCursorShape.Arrow;
    private Border? _edge;
    private bool _hidesFrame;

    // ---- 外框

    /// <summary>没有系统边框、DWM 照画圆角和阴影；显示、藏起不走系统的过渡（mac animationBehavior = .none：全部隐藏 / 显示一下子到）。</summary>
    private unsafe void PrepareFrame()
    {
        NoteDeckTiny.Allow(_hwnd, frameless: true);
        var disabled = 1;
        DwmSetWindowAttribute(_hwnd, 3 /* DWMWA_TRANSITIONS_FORCEDISABLED */, &disabled, sizeof(int));
        DrawFrame();
    }

    /// <summary>圆角、阴影、细边画不画。</summary>
    private unsafe void DrawFrame()
    {
        var corner = _hidesFrame ? 1 /* DWMWCP_DONOTROUND */ : 2 /* DWMWCP_ROUND */;
        DwmSetWindowAttribute(_hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, &corner, sizeof(int));
        // 没有系统边框的窗口「按样式」只画细边、不画阴影，要写明 ENABLED（ClotheslineCard.DrawFrame）
        var policy = _hidesFrame ? 1 /* DWMNCRP_DISABLED */ : 2 /* DWMNCRP_ENABLED */;
        DwmSetWindowAttribute(_hwnd, 2 /* DWMWA_NCRENDERING_POLICY */, &policy, sizeof(int));
        var border = _hidesFrame ? unchecked((int)0xFFFFFFFE) /* DWMWA_COLOR_NONE */ : unchecked((int)0xFFFFFFFF) /* DWMWA_COLOR_DEFAULT */;
        DwmSetWindowAttribute(_hwnd, 34 /* DWMWA_BORDER_COLOR */, &border, sizeof(int));
    }

    /// <summary>「隐藏边框和阴影」（mac hidesFrame）。带阴影的窗口截图不跟着变。</summary>
    public bool HidesFrame
    {
        get => _hidesFrame;
        set
        {
            if (_hidesFrame == value || _shadow > 0)
            {
                return;
            }

            _hidesFrame = value;
            DrawFrame();
            UpdateEdge(_hovering);
        }
    }

    /// <summary>藏了边框的：指针停在上面时描一圈细边。</summary>
    private void UpdateEdge(bool shown)
    {
        shown &= _hidesFrame;
        if (_edge is null)
        {
            if (!shown)
            {
                return;
            }

            // 没有阴影衬着，淡色的分隔线看不见：用中灰，白底黑底都看得出（mac systemGray）
            _edge = new Border
            {
                BorderBrush = new SolidColorBrush(Theme.Argb(255, 142, 142, 147)),
                BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
                IsHitTestVisible = false,
            };
            _root.Children.Insert(2, _edge);
        }

        _edge.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- 逐帧摆窗口

    /// <summary>把图摆到这个框（没取整）：先按新的宽高排好里面，再挪窗口。</summary>
    private void Land(RectD exact)
    {
        var dip = DisplayScale;
        dip = dip <= 0 ? 1 : dip;
        var (left, top, width, height) = PinFrame.Landed(exact);
        SettleLayout(width / dip, height / dip);
        var landed = (left - _inset.Left, top - _inset.Top, width + _inset.Width, height + _inset.Height);
        AppWindow.MoveAndResize(new RectInt32(landed.Item1, landed.Item2, landed.Item3, landed.Item4));
        _zoomed = (exact, landed);
    }

    /// <summary>只挪、不改大小（拖着走、方向键）。</summary>
    private void MoveTo(RectD exact)
    {
        var (left, top, _, _) = PinFrame.Landed(exact);
        AppWindow.Move(new PointInt32(left - _inset.Left, top - _inset.Top));
        var size = AppWindow.Size;
        _zoomed = (exact, (left - _inset.Left, top - _inset.Top, size.Width, size.Height));
    }

    /// <summary>从 from 沿弹簧走到 to。</summary>
    private void Glide(RectD from, RectD to, SpringSpec spec)
    {
        _frames.Stop();
        (_from, _to) = (from, to);
        _frames.Start(0, 1, spec);
    }

    /// <summary>钉上的回弹停在原位：用户开始拖、缩放、按方向键、关掉时都先走这里，不然下一帧又把窗口按回去（mac finishPopIn）。</summary>
    private void FinishPopIn()
    {
        if (!_popping)
        {
            return;
        }

        _popping = false;
        if (_frames.IsRunning)
        {
            _frames.Stop();
            Land(_to);
        }
    }

    /// <summary>整扇窗口淡到 to，ease 是 0–1 的时间进度换成走了几分之几；step 每帧跟着走，done 走完再调（下一次淡开始了就都不调）。</summary>
    private void FadeTo(double to, double seconds, Func<double, double> ease, Action<double>? step = null, Action? done = null)
    {
        var mine = ++_fade;
        var from = _alpha;
        var began = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += Step;

        void Step(object? sender, object e)
        {
            if (mine != _fade || _closed)
            {
                CompositionTarget.Rendering -= Step;
                return;
            }

            var time = Stopwatch.GetElapsedTime(began).TotalSeconds / seconds;
            var progress = time >= 1 ? 1 : ease(time);
            SetWindowAlpha(from + (to - from) * progress);
            step?.Invoke(progress);
            if (time < 1)
            {
                return;
            }

            CompositionTarget.Rendering -= Step;
            if (done is not null)
            {
                // 别在画这一帧的回调里拆窗口
                _root.DispatcherQueue.TryEnqueue(() =>
                {
                    if (mine == _fade && !_closed)
                    {
                        done();
                    }
                });
            }
        }
    }

    private static double EaseIn(double t) => ScrollPreview.CubicBezier(0.42, 0, 1, 1, t);

    private static double EaseInOut(double t) => ScrollPreview.CubicBezier(0.42, 0, 0.58, 1, t);

    // ---- 出来、关掉、放回来

    public void ShowPin()
    {
        // 不激活（复查 A4，mac 钉上时不抢键盘）：前台程序照旧；点一下钉图它才到前台，焦点先放在图上，到前台后按键归它
        SetWindowAlpha(0);
        AppWindow.Show(false);
        _root.Focus(FocusState.Programmatic);
        _ = PopInAsync();
        // 读屏念一句（mac Island.announce：钉图不抢键盘，读屏的焦点不在它上面）
        ScreenReader.AnnounceSettled(_root, () => T("已钉到屏幕"));
    }

    /// <summary>图画上以后才露面：透明着等它解好、再等两帧。</summary>
    private async Task PopInAsync()
    {
        await Task.WhenAny(_loaded, Task.Delay(LoadWaitMs));
        var frames = 0;
        var drawn = new TaskCompletionSource();
        void Count(object? sender, object e)
        {
            if (++frames >= 2)
            {
                CompositionTarget.Rendering -= Count;
                drawn.TrySetResult();
            }
        }

        CompositionTarget.Rendering += Count;
        await drawn.Task;
        if (_closed || _fading)
        {
            return;
        }

        var reduced = Motion.Reduced;
        FadeTo(
            _opacity, reduced ? MotionCurves.ReducedFadeSeconds : MotionCurves.FadeInSeconds, reduced ? EaseInOut : ScrollPreview.EaseOut);
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).OuterBounds;
        var whole = ExactFrame();
        // 等的这一会儿已经在拖、在缩放了：不弹
        if (reduced || _dragging || _frames.IsRunning || whole.Width * whole.Height > (double)screen.Width * screen.Height / 2)
        {
            return;
        }

        _popping = true;
        Land(PinFrame.Scaled(whole, 1.04));
        Glide(PinFrame.Scaled(whole, 1.04), whole, PopSpring);
    }

    /// <summary>
    /// 关掉：缩到 0.92 倍并淡出 0.16 s，完了收窗口。keep：藏着留给「撤销」（Reappear 放回来、Discard 真的关）。
    /// 本来就藏着的（隐藏全部钉图、长截图让开）不演。
    /// </summary>
    public void FadeOut(bool keep = false)
    {
        if (_fading || _closed)
        {
            return;
        }

        FinishPopIn();
        _frames.Stop();
        EndDrag();
        _fading = true;
        _keep = keep;
        _slider?.Dismiss();
        ReleaseKeys();
        _root.IsHitTestVisible = false;
        var whole = ExactFrame();
        _whole = whole;
        void Done()
        {
            if (_keep)
            {
                AppWindow.Hide();
            }
            else
            {
                Close();
            }
        }

        if (!AppWindow.IsVisible)
        {
            Done();
            return;
        }

        FadeTo(
            0, CloseSeconds, EaseIn,
            Motion.Reduced ? null : progress =>
            {
                var scale = 1 + (CloseScale - 1) * progress;
                Land(PinFrame.Scaled(whole, scale));
                // 图跟着窗口缩，圆钮是定死的 22：一起缩（mac 缩的是整层）。圆钮用着 OpacityTransition，设 RenderTransform 会当场抛，只能用 Scale
                _hover.CenterPoint = new Vector3((float)_hover.ActualWidth, 0, 0);
                _hover.Scale = new Vector3((float)scale, (float)scale, 1);
            }, Done);
    }

    /// <summary>关掉以后又放回来（mac reappear）：还是这一扇，位置、大小、透明度照旧，圆钮收着，淡入。</summary>
    public void Reappear()
    {
        if (_closed)
        {
            return;
        }

        _fading = false;
        _fade++;
        if (_whole is { } whole)
        {
            Land(whole);
        }

        _root.IsHitTestVisible = true;
        _hover.Scale = Vector3.One;
        Left();
        HidesFrame = SettingsService.Current.PinHidesFrame;
        ShowAgain(fades: true);
    }

    /// <summary>不会再放回来了（提示收了、又关了一批）。还在淡的淡完再关（全屏时提示不出，当场就叫过来）。</summary>
    public void Discard()
    {
        _keep = false;
        if (!_closed && !AppWindow.IsVisible)
        {
            Close();
        }
    }

    /// <summary>藏起（隐藏全部钉图、长截图让开）：当成指针走了，不然键还占着、圆钮还露着。</summary>
    public void Tuck()
    {
        _slider?.Dismiss();
        Left();
        AppWindow.Hide();
    }

    /// <summary>露出来、放到最上面（全部放回时从后往前一张张来，谁压着谁不变）。fades：从透明淡回来（长截图放回、撤销，mac 0.18 s）。</summary>
    public void ShowAgain(bool fades = false)
    {
        if (fades)
        {
            if (!AppWindow.IsVisible)
            {
                SetWindowAlpha(0);
            }
        }
        else if (_alpha != _opacity)
        {
            _fade++;
            SetWindowAlpha(_opacity);
        }

        AppWindow.Show(false);
        SetWindowPos(_hwnd, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE NOMOVE NOACTIVATE */);
        if (fades)
        {
            FadeTo(_opacity, MotionCurves.CrossfadeSeconds, EaseInOut);
        }
    }

    // ---- 拖边拖角、光标、双击

    /// <summary>离 start 多远（DIP）。</summary>
    private double Away(int x, int y, (int X, int Y) start)
    {
        var (dx, dy) = ((double)x - start.X, (double)y - start.Y);
        return Math.Sqrt(dx * dx + dy * dy) / Math.Max(0.5, DisplayScale);
    }

    private void EndDrag() => (_dragging, _grip, _pull, _second) = (false, null, null, null);

    /// <summary>这一点（钉图里，DIP）按下是改大小吗：圆钮上不是；按住 Alt 在哪拖都是挪（mac resizeHandle）。</summary>
    private SelectionHandle? HandleAt(Windows.Foundation.Point point)
    {
        if (AltDown() || (_hover.IsHitTestVisible && _hover.TransformToVisual(_root)
                .TransformBounds(new Windows.Foundation.Rect(0, 0, _hover.ActualWidth, _hover.ActualHeight)).Contains(point)))
        {
            return null;
        }

        return PinFrame.ResizeHandle(new PointD(point.X, point.Y), new RectD(0, 0, _root.ActualWidth, _root.ActualHeight));
    }

    /// <summary>边上角上是改大小的光标（没点过的钉图也换），停在字上是 I 形，别处箭头（按下就挪）。</summary>
    private void UpdateCursor(PointerRoutedEventArgs e)
    {
        var shape = HandleAt(e.GetCurrentPoint(_root).Position) switch
        {
            SelectionHandle.Left or SelectionHandle.Right => InputSystemCursorShape.SizeWestEast,
            SelectionHandle.Top or SelectionHandle.Bottom => InputSystemCursorShape.SizeNorthSouth,
            SelectionHandle.TopLeft or SelectionHandle.BottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
            SelectionHandle.TopRight or SelectionHandle.BottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
            _ => OnText() ? InputSystemCursorShape.IBeam : InputSystemCursorShape.Arrow,
        };
        if (shape != _shape)
        {
            _shape = shape;
            _root.SetCursor(InputSystemCursor.Create(shape));
        }

        bool OnText()
        {
            var (x, y) = ImagePoint(e);
            return !AltDown() && _picker.OnText(x, y, Slack);
        }
    }

    // ---- 方向键

    /// <summary>方向键微调（mac nudge）：一下 1 点，按住 Shift 10 点，按住不放接着走；正拖着时不动；会整个挪出屏幕的那一下不动、响一声。</summary>
    private void Nudge(VirtualKey key, bool shift)
    {
        if (_dragging || _fading)
        {
            return;
        }

        FinishPopIn();
        _frames.Stop();
        var step = (shift ? 10 : 1) * Math.Max(0.5, DisplayScale);
        var now = ExactFrame();
        var next = now.Offset(
            key == VirtualKey.Left ? -step : key == VirtualKey.Right ? step : 0,
            key == VirtualKey.Up ? -step : key == VirtualKey.Down ? step : 0);
        var screens = Displays.All().Select(display => (
            RectD.FromLtrb(display.Bounds.Left, display.Bounds.Top, display.Bounds.Right, display.Bounds.Bottom), display.Scale));
        if (!PinFrame.MayNudge(now, next, screens))
        {
            SystemSound.Beep();
            return;
        }

        MoveTo(next);
    }

    // ---- 标注（mac 2026-12-30）

    /// <summary>没画标注的原图和画过的标注（在内存里，跟着钉图走；null = 没标过，原图就是钉着的这张）。</summary>
    private byte[]? _original;
    private IReadOnlyList<ShotAnnotationData> _annotations = Array.Empty<ShotAnnotationData>();

    /// <summary>交给标注窗口的编号：它「完成」和出图时按编号回写（ShotHistory.UpdateAnnotations 认出来转给 PinHost.TakesEdit）。</summary>
    public string EditId { get; } = PinHost.EditPrefix + Guid.NewGuid().ToString("N");

    /// <summary>A、右键「标注…」：打开原图和上次画的，标好的换回这张钉图。正在标的那张改过就不换，提示先做完它。</summary>
    private async Task AnnotateAsync()
    {
        ReleaseKeys();
        if (ScreenshotSession.RefusesEdit() || ScreenshotSession.IsActive || TranslateHost.IsSelectionBusy)
        {
            return;
        }

        var png = _original ?? _png;
        if (await ImageCodec.PngToBgraAsync(png) is not { } image)
        {
            NoticeHost.Show(T("标注打不开"), T("可以先拷贝或钉出来看"), NoticeTone.Warning);
            return;
        }

        var scale = Math.Max(1, PixelsPerDip);
        var marks = _annotations.Select(data => ShotAnnotations.FromData(data, 0, 0, scale)).OfType<Annotation>().ToList();
        // fromHistory：栏上有「完成」、不自动上传
        if (LongAnnotateWindow.Open(image.Bgra, image.Width, image.Height, scale, marks, EditId, png, fromHistory: true) == true)
        {
            Log.Info($"pin.annotate marks={marks.Count}");
        }
    }

    /// <summary>钉上时（没放大）一点几个像素。</summary>
    private double PixelsPerDip
        => PngInfo.Size(_png) is { } size ? (size.Width - 2 * _shadow) / Math.Max(1, _baseDip.Width) : DisplayScale;

    /// <summary>
    /// 换成标好的那张（mac PinPanel.show）：左上角和放大了几倍不变，裁过的按新的大小；图里的字重新认。original 是裁过的原图
    /// （没给就还是原来那张）。
    /// </summary>
    public async Task SwapAsync(IReadOnlyList<ShotAnnotationData> annotations, byte[] png, Task<byte[]?>? original, bool cropped)
    {
        var redone = original is null ? null : await original;
        if (_closed || PngInfo.Size(png) is not { } size)
        {
            return;
        }

        var perDip = PixelsPerDip;
        // 裁好的原图没编出来：标好的这张就当原图（再标时改不了这一次画的）。退回裁之前的那张，标注对不上位置，打的码会露出来
        var lost = original is not null && redone is null;
        var source = ShotHistory.SourceFor(_png);
        _original = lost ? png : redone ?? _original ?? _png;
        ShotHistory.RememberSource(_original, source);
        _annotations = lost ? Array.Empty<ShotAnnotationData>() : annotations;
        ShotHistory.RememberSource(png, source);
        _png = png;
        if (cropped)
        {
            _shadow = 0;
            HidesFrame = SettingsService.Current.PinHidesFrame;
        }

        _shown = png;
        _read = false;
        _picker.Load(Array.Empty<OcrLine>());
        DrawSelection();
        await (_loaded = LoadImageAsync());
        if (_closed)
        {
            return;
        }

        var whole = ((size.Width - 2 * _shadow) / perDip, (size.Height - 2 * _shadow) / perDip);
        if (cropped)
        {
            FinishPopIn();
            _frames.Stop();
            var dip = Math.Max(0.5, DisplayScale);
            // 标的时候这张被关掉了（还撤销得回来）：只记下放回来时多大，窗口不动
            var at = _fading && _whole is { } kept ? kept : ExactFrame();
            var landed = new RectD(at.X, at.Y, whole.Item1 * _scale * dip, whole.Item2 * _scale * dip);
            _baseDip = whole;
            if (_fading)
            {
                _whole = landed;
            }
            else
            {
                Land(landed);
            }

            UpdateZoomButton(whole.Item1 * _scale);
        }

        UpdateAutomation();
        ScreenReader.AnnounceSettled(_root, () => T("已标到钉图上"));
        if (_hovering)
        {
            _ = ReadWordsAsync();
        }
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
}
