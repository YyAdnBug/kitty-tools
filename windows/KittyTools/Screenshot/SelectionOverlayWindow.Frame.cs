// 遮罩的画面（PLAN-v50，规格 b-screenshot.md B10；照 mac 0.12.0 SelectionView+Drawing.swift）：压暗、悬停框、选区的双描边、手柄和指着的
// 那条边、顶部提示、放大镜和色值卡；单击选中也在这里（选的就是画出来的那一块）。
// - 平时有变化才重画（issue #80）；要动的那一小段（压暗换深浅、手柄弹出、提示浮上来和淡出、放大镜出现和翻边）才按屏幕刷新连着重画
//   （Animate），到点就停。各样只记自己从哪一刻开始，画的时候现算走到哪。
// - 悬停的洞在窗口之间滑过去（PLAN-v63，见 MoveHole）。手柄从 0、放大镜从 0.7 弹出照 mac（PLAN-v50 §2）。
// - 减弱动态效果：不位移、不放大，手柄、放大镜、提示只淡入 0.2 秒；压暗照旧（同 mac）。
using System.Diagnostics;
using System.Numerics;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private static readonly SpringSpec PopSpring = MotionCurves.Of(MotionCurve.Pop)!.Value;
    private static readonly SpringSpec GlideSpring = MotionCurves.Of(MotionCurve.Glide)!.Value;
    private static readonly SpringSpec SettleSpring = MotionCurves.Of(MotionCurve.Settle)!.Value;

    /// <summary>上面三根最慢的到这时也停稳了。</summary>
    private const double SpringSeconds = 0.6;

    // ---- 动画的时钟

    private long _animateUntil;
    private bool _animating;

    /// <summary>接下来这么多秒按屏幕刷新连着重画（已经在画就往后延）。</summary>
    private void Animate(double seconds)
    {
        _animateUntil = Math.Max(_animateUntil, Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency));
        if (!_animating)
        {
            _animating = true;
            CompositionTarget.Rendering += OnAnimate;
        }
    }

    private void OnAnimate(object? sender, object args)
    {
        // 先重画再看到没到点：最后一帧停在终点上
        _canvas.Invalidate();
        if (Stopwatch.GetTimestamp() >= _animateUntil)
        {
            StopAnimating();
        }
    }

    private void StopAnimating()
    {
        _animating = false;
        CompositionTarget.Rendering -= OnAnimate;
    }

    private static double Since(long start) => Stopwatch.GetElapsedTime(start).TotalSeconds;

    // ---- 量

    /// <summary>选区（或跨屏选区的一段）落在这块屏上。</summary>
    private bool SelectionHere => _session.HasSelection && (_session.SelectionScreen == _screen || _session.Spans);

    /// <summary>选区框画多大的圆角：跨屏的图不切圆角（PLAN-v30 §4），框也画直角。</summary>
    private float FrameRadius => _session.Spans ? 0 : SelectionRadius;

    /// <summary>屏内像素 → DIP，往外对齐到整像素（mac pixelAligned）：框正好框住出图的那几个像素。</summary>
    private RectD Aligned(RectD pixels) => RectD.FromLtrb(
        Math.Floor(pixels.X + 0.001) / _scale, Math.Floor(pixels.Y + 0.001) / _scale,
        Math.Ceiling(pixels.Right - 0.001) / _scale, Math.Ceiling(pixels.Bottom - 0.001) / _scale);

    internal static RectD Grown(RectD rect, double by) => new(rect.X - by, rect.Y - by, rect.Width + by * 2, rect.Height + by * 2);

    /// <summary>
    /// 描边中线夹进屏内 inset（线宽的一半，mac insideScreen）：贴着屏幕边的那几条边整条画在屏里。跨屏时不夹：那条边在隔壁屏上，
    /// 夹了接缝上会多一条线。
    /// </summary>
    private RectD InsideScreen(RectD rect, double inset) => _session.Spans
        ? rect
        : RectD.FromLtrb(
            Math.Max(rect.X, inset), Math.Max(rect.Y, inset),
            Math.Min(rect.Right, _screen.Width / _scale - inset), Math.Min(rect.Bottom, _screen.Height / _scale - inset));

    internal static Windows.Foundation.Rect ToRect(RectD rect) => new(rect.X, rect.Y, Math.Max(0, rect.Width), Math.Max(0, rect.Height));

    internal static Color Faded(Color color, double opacity)
        => Theme.Argb((byte)Math.Round(color.A * Math.Clamp(opacity, 0, 1)), color.R, color.G, color.B);

    private static void StrokeFrame(CanvasDrawingSession ds, RectD rect, double radius, Color color, float line)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        if (radius > 0)
        {
            ds.DrawRoundedRectangle(ToRect(rect), (float)radius, (float)radius, color, line);
        }
        else
        {
            ds.DrawRectangle(ToRect(rect), color, line);
        }
    }

    /// <summary>
    /// 影子：同一个形状按高斯分布的八个分位各往外 / 往里长一点、叠八层淡的，叠出来和模糊 sigma 的影子差不多深，不起效果链
    /// （光标一动就整屏重画，放大镜每帧都要它）。
    /// ponytail: 近似，角上比真的模糊略方；要一模一样换 ShadowEffect（ClotheslineLayer 那样）。
    /// </summary>
    internal static void DrawSoftShadow(CanvasDrawingSession ds, RectD rect, double radius, double sigma, double drop, double alpha)
    {
        var color = Theme.Argb((byte)Math.Round(255 * Math.Clamp(alpha, 0, 1) / ShadowSteps.Length), 0, 0, 0);
        if (color.A == 0)
        {
            return;
        }

        foreach (var step in ShadowSteps)
        {
            var spread = step * sigma;
            var layer = Grown(rect, spread).Offset(0, drop);
            if (layer.Width > 0 && layer.Height > 0)
            {
                var corner = (float)Math.Max(0, radius + spread);
                ds.FillRoundedRectangle(ToRect(layer), corner, corner, color);
            }
        }
    }

    /// <summary>标准正态的 1/16、3/16 … 15/16 分位。</summary>
    private static readonly double[] ShadowSteps = { 1.534, 0.887, 0.489, 0.157, -0.157, -0.489, -0.887, -1.534 };

    /// <summary>一块 HUD（mac Style.HUD.applySkin + applyShadow）：影子 0.35 黑、模糊 18（σ 9）、往下 6，底，外圈和内圈的描边。</summary>
    private static void DrawHud(CanvasDrawingSession ds, RectD rect, double radius, double opacity = 1)
    {
        DrawSoftShadow(ds, rect, radius, 9, 6, 0.35 * opacity);
        ds.FillRoundedRectangle(ToRect(rect), (float)radius, (float)radius, Faded(Theme.Shot.HudFill, opacity));
        StrokeFrame(ds, Grown(rect, 0.25), radius + 0.25, Faded(Theme.Shot.HudOutline, opacity), 0.5f);
        var line = Theme.Shot.HudStrokeWidth;
        StrokeFrame(ds, Grown(rect, -line / 2), Math.Max(0.1, radius - line / 2), Faded(Theme.Shot.HudStroke, opacity), (float)line);
    }

    /// <summary>工具栏两段（录屏时是录制条一段）之间的空。</summary>
    private const double BarGap = 6;

    /// <summary>工具栏的几段胶囊，从左到右（BuildToolbar 放）。</summary>
    private readonly List<Border> _capsules = new();

    /// <summary>尺寸胶囊摆在哪（DIP，露着时才算数）。</summary>
    private RectD _sizeFrame;

    /// <summary>
    /// 浮着的几样底下的影子（mac HUDBar / SizeField 的 applyShadow）：工具栏两段 / 录制条、样式托盘、尺寸胶囊、译文卡片、菜单。它们的底是半透明的，
    /// 垫一块不透明的投影会透出来，所以画在画布上。栏让位、收起时跟着淡掉，长出来时跟着长（BarShade）。
    /// </summary>
    private void DrawBarShadows(CanvasDrawingSession ds)
    {
        void Shade(RectD rect, double radius) => DrawSoftShadow(ds, rect, radius, 9, 6, 0.35);
        var bars = _toolbar.Visibility == Visibility.Visible && !_toolbarYielding && !_toolbarPending;
        if (bars)
        {
            // 各段的宽从量好的取，不等排版
            _toolbarShade.Rects.Clear();
            var x = Canvas.GetLeft(_toolbar);
            var y = Canvas.GetTop(_toolbar);
            foreach (var capsule in _capsules)
            {
                _toolbarShade.Rects.Add(new RectD(x, y, capsule.DesiredSize.Width, capsule.DesiredSize.Height));
                x += capsule.DesiredSize.Width + BarGap;
            }
        }

        var tray = bars && _styleTray.Visibility == Visibility.Visible;
        if (tray)
        {
            _trayShade.Rects.Clear();
            _trayShade.Rects.Add(_trayFrame);
        }

        var moving = Math.Max(_toolbarShade.Draw(ds, bars, 16), _trayShade.Draw(ds, tray, 10));
        if (_sizeCapsule.Visibility == Visibility.Visible)
        {
            Shade(_sizeFrame, 6);
        }

        if (_card is not null)
        {
            _cardShade.Rects.Clear();
            _cardShade.Rects.Add(_cardFrame);
            moving = Math.Max(moving, _cardShade.Draw(ds, shown: true, 10));
        }

        if (_menu is { } menu)
        {
            moving = Math.Max(moving, menu.Shade.Draw(ds, shown: true, 10));
        }

        if (moving > 0)
        {
            Animate(moving);
        }
    }

    /// <summary>工具栏（录制条）、样式托盘的影子：数和 GrowToolbar、GrowTray 一样。</summary>
    private readonly BarShade _toolbarShade = new(0.94, 8, BarPop, BarFadeSeconds);
    private readonly BarShade _trayShade = new(0.9, 6, BarPop, BarFadeSeconds);

    // ---- 压暗、悬停框

    /// <summary>正在从多深换到多深、从哪一刻开始（mac fillColor 的 0.12 秒）；NaN = 还没画过，第一次直接就位。</summary>
    private double _shadeFrom;
    private double _shadeTo = double.NaN;
    private long _shadeStart;

    /// <summary>露出来的那一刻：压暗从这时起 0.15 秒淡入（mac Beat.shadeIn）。0 = 没隐过身。</summary>
    private long _uncloakedAt;

    private double ShadeNow() => _shadeFrom + (_shadeTo - _shadeFrom) * Math.Min(1, Since(_shadeStart) / 0.12);

    private Color ShadeColor(bool hasHole)
    {
        var to = SelectionChrome.ShadeAlpha(hasHole, _keepsColors);
        if (to != _shadeTo)
        {
            _shadeFrom = double.IsNaN(_shadeTo) ? to : ShadeNow();
            _shadeTo = to;
            _shadeStart = Stopwatch.GetTimestamp();
            Animate(0.12);
        }

        var appeared = _cloaked ? 0 : _uncloakedAt == 0 ? 1 : Math.Min(1, Since(_uncloakedAt) / 0.15);
        return Theme.Argb((byte)Math.Round(255 * ShadeNow() * appeared), 0, 0, 0);
    }

    /// <summary>洞是什么：桌面（光标处零大小的一点）、悬停的那一块、选区。</summary>
    private enum HoleKind
    {
        Desktop,
        Hover,
        Selection,
    }

    /// <summary>洞停在哪（DIP）、正从哪滑过来（Start = 0 是没在滑）；_holeDrawn = 露出来之后画过，第一次直接就位。</summary>
    private (HoleKind Kind, RectD Rect, double Radius) _hole;
    private (RectD Rect, double Radius, SpringSpec Spring, long Start) _holeFrom;
    private bool _holeDrawn;

    /// <summary>光标最后在这块屏上的位置（DIP）：停到桌面上时洞缩到这里，从桌面移到窗口上时洞从这里长出来。</summary>
    private PointD _holeSpot;

    /// <summary>洞现在画在哪、多大的圆角。</summary>
    private (RectD Rect, double Radius) HoleNow()
    {
        if (_holeFrom.Start == 0)
        {
            return (_hole.Rect, _hole.Radius);
        }

        var t = MotionCurves.SpringProgress(_holeFrom.Spring, Since(_holeFrom.Start));
        double Mixed(double from, double to) => from + (to - from) * t;
        var (from, to) = (_holeFrom.Rect, _hole.Rect);
        return (new RectD(
            Mixed(from.X, to.X), Mixed(from.Y, to.Y), Math.Max(0, Mixed(from.Width, to.Width)), Math.Max(0, Mixed(from.Height, to.Height))),
            Math.Max(0, Mixed(_holeFrom.Radius, _hole.Radius)));
    }

    /// <summary>
    /// 洞换到这一块（mac updateHole，S5 窗口磁吸）：窗口之间、桌面 ↔ 窗口、层与层之间从现在的样子（可能还在动）用 glide 滑过去；单击选中
    /// 悬停的那一块用 pop 补上还没滑完的那一截；拖动、改选区一律跟手。减弱动态效果时都直接就位。
    /// </summary>
    private void MoveHole(HoleKind kind, RectD rect, double radius)
    {
        if (_holeFrom.Start != 0 && Since(_holeFrom.Start) >= SpringSeconds)
        {
            _holeFrom = default;
        }

        var last = _hole;
        // 停在桌面上时那一点跟着光标走，不算换了：正在缩的洞追着它
        var moved = kind != last.Kind || (kind != HoleKind.Desktop && (rect != last.Rect || radius != last.Radius));
        if (moved)
        {
            SpringSpec? spring = !_holeDrawn || Motion.Reduced || last.Kind == HoleKind.Selection ? null
                : kind != HoleKind.Selection ? GlideSpring
                : last.Kind == HoleKind.Hover && rect == last.Rect ? PopSpring : null;
            if (spring is { } chosen)
            {
                var (from, corner) = last.Kind == HoleKind.Desktop && _holeFrom.Start == 0
                    ? (new RectD(_holeSpot.X, _holeSpot.Y, 0, 0), 10.0)
                    : HoleNow();
                _holeFrom = (from, corner, chosen, Stopwatch.GetTimestamp());
                Animate(SpringSeconds);
            }
            else
            {
                _holeFrom = default;
            }
        }

        _hole = (kind, rect, radius);
        _holeDrawn = !_cloaked;
    }

    /// <summary>
    /// 压暗和悬停框（mac updateHole）：没有洞整屏 0.18，有洞（选区、指针下的窗口 / 元素）洞外 0.45；悬停框 2 宽的强调色、画在边里面，
    /// 里面淡淡一层 0.12（保持原色时只描边）。洞、悬停框、选区框同一个圆角（块 4 复查 A9）：框的形状就是出图的形状。换了一块时滑过去（MoveHole）。
    /// </summary>
    private void DrawShade(CanvasDrawingSession ds, RectD? selection, float width, float height)
    {
        if (OnScreen(_cursor))
        {
            _holeSpot = new PointD(_cursor.X / _scale, _cursor.Y / _scale);
        }

        // 正拖着新框（还是零大小的那一下）不亮指针下的窗口
        var hover = selection is null && _drag != DragKind.Draw ? _hover : null;
        if (selection is not null)
        {
            MoveHole(HoleKind.Selection, Aligned(selection.Value), FrameRadius);
        }
        else if (hover is { } hovered)
        {
            MoveHole(HoleKind.Hover, Aligned(WindowFrame(hovered)), RadiusFor(HoverWindow(hovered)));
        }
        else
        {
            MoveHole(_drag == DragKind.Draw ? HoleKind.Selection : HoleKind.Desktop, new RectD(_holeSpot.X, _holeSpot.Y, 0, 0), 0);
        }

        if (GroupHoles(hover) is { Count: > 0 } holes)
        {
            _holeFrom = default;
            ShadeColor(hasHole: true); // 之后接着从 0.45 换
            DrawGroupHoles(ds, holes, width, height);
            return;
        }

        var hasHole = selection is not null || hover is not null;
        var (cut, corner) = HoleNow();
        cut = RectD.FromLtrb(Math.Max(0, cut.X), Math.Max(0, cut.Y), Math.Min(width, cut.Right), Math.Min(height, cut.Bottom));
        if (cut.Width <= 0 || cut.Height <= 0)
        {
            var full = ShadeColor(hasHole: hasHole);
            if (full.A > 0)
            {
                ds.FillRectangle(0, 0, width, height, full);
            }

            return;
        }

        var shade = ShadeColor(hasHole);
        var radius = (float)corner;
        if (shade.A > 0)
        {
            var (left, top, right, bottom) = ((float)cut.X, (float)cut.Y, (float)cut.Right, (float)cut.Bottom);
            ds.FillRectangle(0, 0, width, top, shade);
            ds.FillRectangle(0, bottom, width, height - bottom, shade);
            ds.FillRectangle(0, top, left, bottom - top, shade);
            ds.FillRectangle(right, top, width - right, bottom - top, shade);
            if (radius > 0)
            {
                // 四个角外面那一小块也压暗，看到的就是截出来的样子（PLAN-v26 S4）
                using var square = CanvasGeometry.CreateRectangle(ds, ToRect(cut));
                using var round = CanvasGeometry.CreateRoundedRectangle(ds, ToRect(cut), radius, radius);
                using var corners = square.CombineWith(round, Matrix3x2.Identity, CanvasGeometryCombine.Exclude);
                ds.FillGeometry(corners, shade);
            }
        }

        // 悬停框跟着洞走，缩回桌面上那一点的时候也还在
        if (_hole.Kind == HoleKind.Selection)
        {
            return;
        }

        var frame = Grown(cut, -1);
        if (frame.Width <= 0 || frame.Height <= 0)
        {
            return;
        }

        var inner = Math.Max(0, radius - 1);
        if (!_keepsColors)
        {
            ds.FillRoundedRectangle(ToRect(frame), inner, inner, Faded(Accent, 0.12));
        }

        StrokeFrame(ds, frame, inner, Accent, 2);
    }

    // ---- 选区的框、手柄

    /// <summary>选区双描边（mac outline / outlineOuter）：里面 1.5 宽强调色，外面 1 宽 0.28 黑，亮底暗底都看得清；贴着屏幕边的画在边里面。</summary>
    private void DrawFrame(CanvasDrawingSession ds, RectD selection)
    {
        var rect = Aligned(selection);
        var radius = FrameRadius;
        StrokeFrame(ds, InsideScreen(Grown(rect, 2), 2), radius > 0 ? radius + 2 : 0, Theme.Argb(71, 0, 0, 0), 1);
        StrokeFrame(ds, InsideScreen(Grown(rect, 0.75), 0.75), radius > 0 ? radius + 0.75 : 0, Accent, 1.5f);
    }

    private static readonly CanvasStrokeStyle RoundCaps = new() { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };

    /// <summary>手柄依次弹出的顺序：从左上角顺时针。</summary>
    private static readonly SelectionHandle[] HandleOrder =
    {
        SelectionHandle.TopLeft, SelectionHandle.Top, SelectionHandle.TopRight, SelectionHandle.Right,
        SelectionHandle.BottomRight, SelectionHandle.Bottom, SelectionHandle.BottomLeft, SelectionHandle.Left,
    };

    /// <summary>手柄从哪一刻开始弹出来；0 = 没露着。</summary>
    private long _handlesAt;

    /// <summary>指着（或正拖着）的那条边 / 那个角，和放大过的手柄各从多大走到多大。</summary>
    private SelectionHandle? _hot;
    private readonly Dictionary<SelectionHandle, (double From, double To, long Start)> _handleScales = new();

    /// <summary>调整中才有手柄：哪块屏上正在框、识字 / 截图翻译、在图上选字时没有。</summary>
    private bool HandlesShown => SelectionHere && !_session.IsDrawing && !_pickingText &&
                                 _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record;

    /// <summary>点中哪条边 / 哪个角：边外 8，边内也是 8；选区很小时边内按比例缩，中间还能拖着平移（mac SelectionView.handle）。</summary>
    private SelectionHandle? EdgeAt(PointD point, RectD area)
        => RegionMath.HandleAt(point, area, 8 * _scale, RegionMath.EdgeInner(area, _scale));

    /// <summary>
    /// 指着的边 / 角（mac hotHandle）：拖着手柄时是在动的那一侧（拖过对边就换到另一侧）；别的拖动、打着字、输着尺寸时没有；点过一条边
    /// （_activeHandle）就一直是它；指针在栏上或选中标注的手柄上时没有。
    /// </summary>
    private SelectionHandle? HotHandle()
    {
        var area = _session.LocalTo(_screen);
        if (_drag == DragKind.Resize)
        {
            return _handle.Facing(_cursor, area);
        }

        if (_drag != DragKind.None || _textEditor is not null || _sizeEditing || _draggingChrome || _menu is not null)
        {
            return null;
        }

        if (_activeHandle is { } active && _document.SelectedId is null)
        {
            return active; // 点过的那条边一直加粗着，指针挪到哪都是
        }

        if (!CursorOnScreen || OverBars(_cursor, controls: true) ||
            (_session.Mode == ScreenshotMode.Capture && _session.SelectionScreen == _screen && AnnotationHandleAt(_cursor) is not null))
        {
            return null;
        }

        return EdgeAt(_cursor, area);
    }

    private double HandleScale(SelectionHandle handle) => _handleScales.TryGetValue(handle, out var scale)
        ? scale.From + (scale.To - scale.From) * MotionCurves.SpringProgress(PopSpring, Since(scale.Start))
        : 1;

    /// <summary>手柄露出来、指着的那个换了：记下从哪一刻开始动（每次画之前叫一次）。</summary>
    private void TrackHandles()
    {
        if (!HandlesShown)
        {
            _handlesAt = 0;
            _hot = null;
            _handleScales.Clear();
            return;
        }

        if (_handlesAt == 0)
        {
            _handlesAt = Stopwatch.GetTimestamp();
            Animate(SpringSeconds + 0.015 * HandleOrder.Length);
        }

        var hot = HotHandle();
        if (hot == _hot)
        {
            return;
        }

        foreach (var (handle, to) in new[] { (_hot, 1.0), (hot, 1.3) })
        {
            if (handle is { } each)
            {
                _handleScales[each] = (Motion.Reduced ? to : HandleScale(each), to, Stopwatch.GetTimestamp());
            }
        }

        _hot = hot;
        Animate(SpringSeconds);
    }

    /// <summary>指着的那条边加粗到 2.5（角 = 两条边，圆角的选区再接上那一段圆弧）。</summary>
    private void DrawHotEdge(CanvasDrawingSession ds, RectD selection)
    {
        if (_hot is not { } hot)
        {
            return;
        }

        var edge = InsideScreen(Grown(Aligned(selection), 0.75), 1.25);
        var radius = FrameRadius > 0 ? FrameRadius + 0.75 : 0;
        var r = (float)Math.Max(0, Math.Min(radius, Math.Min(edge.Width, edge.Height) / 2));
        var (left, top, right, bottom) = ((float)edge.X, (float)edge.Y, (float)edge.Right, (float)edge.Bottom);
        var vertical = hot.MovesMinX() || hot.MovesMaxX();
        var horizontal = hot.MovesMinY() || hot.MovesMaxY();
        var x = hot.MovesMinX() ? left : right;
        var y = hot.MovesMinY() ? top : bottom;
        using var path = new CanvasPathBuilder(ds);
        if (vertical)
        {
            path.BeginFigure(x, top + r);
            path.AddLine(x, bottom - r);
            path.EndFigure(CanvasFigureLoop.Open);
        }

        if (horizontal)
        {
            path.BeginFigure(left + r, y);
            path.AddLine(right - r, y);
            path.EndFigure(CanvasFigureLoop.Open);
        }

        if (r > 0 && vertical && horizontal)
        {
            var dx = hot.MovesMinX() ? 1f : -1f;
            var dy = hot.MovesMinY() ? 1f : -1f;
            var k = r * 0.4477f; // 四分之一圆的三次贝塞尔：控制点离角 r × (1 − 0.5523)
            path.BeginFigure(x, y + dy * r);
            path.AddCubicBezier(new Vector2(x, y + dy * k), new Vector2(x + dx * k, y), new Vector2(x + dx * r, y));
            path.EndFigure(CanvasFigureLoop.Open);
        }

        using var geometry = CanvasGeometry.CreatePath(path);
        ds.DrawGeometry(geometry, Accent, 2.5f, RoundCaps);
    }

    /// <summary>
    /// 手柄（mac updateHandles）：角 10 圆、边中点 16 × 5 胶囊，白底 + 1.5 强调色环；短边不到 40 不画边中点；圆角的选区角上的落在圆弧
    /// 正中；贴着屏幕边的往里挪到整个露出来。从左上角顺时针依次弹出（错开 15 毫秒），指着的放大到 1.3。
    /// </summary>
    private void DrawHandles(CanvasDrawingSession ds, RectD selection, float width, float height)
    {
        if (_handlesAt == 0)
        {
            return;
        }

        var rect = Aligned(selection);
        var small = Math.Min(rect.Width, rect.Height) < 40;
        var cornerInset = FrameRadius * (1 - 1 / Math.Sqrt(2));
        var since = Since(_handlesAt);
        var opacity = Motion.Reduced ? ReducedFade(since) : 1;
        var plain = ds.Transform;
        for (var index = 0; index < HandleOrder.Length; index++)
        {
            var handle = HandleOrder[index];
            var sideways = handle.MovesMinX() || handle.MovesMaxX();
            var upright = handle.MovesMinY() || handle.MovesMaxY();
            var corner = sideways && upright;
            if (small && !corner)
            {
                continue;
            }

            var point = handle.PointIn(rect);
            var (x, y) = (point.X, point.Y);
            // 跨屏选区落在隔壁屏上的手柄归那块屏画
            if (_session.Spans && (x < 0 || y < 0 || x > width || y > height))
            {
                continue;
            }

            var (w, h) = corner ? (10.0, 10.0) : sideways ? (5.0, 16.0) : (16.0, 5.0);
            if (corner)
            {
                x += handle.MovesMinX() ? cornerInset : -cornerInset;
                y += handle.MovesMinY() ? cornerInset : -cornerInset;
            }

            // 对齐到屏幕像素：边中点落在半像素上时胶囊发糊
            x = Math.Round(Math.Clamp(x, w / 2 + 1, Math.Max(w / 2 + 1, width - w / 2 - 1)) * _scale) / _scale;
            y = Math.Round(Math.Clamp(y, h / 2 + 1, Math.Max(h / 2 + 1, height - h / 2 - 1)) * _scale) / _scale;
            var scale = HandleScale(handle) * (Motion.Reduced ? 1 : MotionCurves.SpringProgress(PopSpring, since - index * 0.015));
            if (scale <= 0)
            {
                continue;
            }

            var shape = new RectD(x - w / 2, y - h / 2, w, h);
            var radius = Math.Min(w, h) / 2;
            ds.Transform = Matrix3x2.CreateScale((float)scale, new Vector2((float)x, (float)y)) * plain;
            DrawSoftShadow(ds, shape, radius, 1.5, 0.5, 0.3 * opacity);
            ds.FillRoundedRectangle(ToRect(shape), (float)radius, (float)radius, Faded(HandleFill, opacity));
            StrokeFrame(ds, shape, radius, Faded(Accent, opacity), 1.5f);
        }

        ds.Transform = plain;
    }

    // ---- 顶部提示

    internal const string HintDot = " · ";

    /// <summary>排好的一条提示：几行之间是换行；Dots 是每个「 · 」在字里从哪开始（画淡一点）；Frame 是 DIP。</summary>
    private sealed record HintPill(string Text, IReadOnlyList<int> Dots, CanvasTextFormat Font, RectD Frame, double Radius);

    private static readonly CanvasTextFormat HintFont = new()
    {
        FontFamily = WindowsVersions.FontFor("Segoe UI Variable Text"),
        FontSize = 13,
        HorizontalAlignment = CanvasHorizontalAlignment.Center,
        WordWrapping = CanvasWordWrapping.NoWrap,
    };

    /// <summary>改键的小胶囊用的字（ShotKeys.cs）：同一号、medium。</summary>
    private static readonly CanvasTextFormat KeyTipFont = new()
    {
        FontFamily = WindowsVersions.FontFor("Segoe UI Variable Text"),
        FontSize = 13,
        FontWeight = Microsoft.UI.Text.FontWeights.Medium,
        HorizontalAlignment = CanvasHorizontalAlignment.Center,
        WordWrapping = CanvasWordWrapping.NoWrap,
    };

    private HintPill? _hint;

    /// <summary>临时的那一句（挡下操作、翻译失败、已拷贝译文……）：有选区时也看得见；待机那几段有选区就藏。</summary>
    private bool _hintFlashing;

    /// <summary>什么时候出来、什么时候该走、从什么时候开始淡出（0 = 还没）；都是 Stopwatch 的刻度。</summary>
    private long _hintShownAt;
    private long _hintUntil;
    private long _hintLeftAt;

    /// <summary>提示占着地方：尺寸胶囊让开它（开始淡出就不算了）。</summary>
    private bool HintShows => _hint is not null && _hintLeftAt == 0 && (_hintFlashing || !SelectionHere);

    /// <summary>顶部提示换成这几段，seconds 秒后淡出（mac setParts + showHint）；再说一句时旧的那句作废。</summary>
    private void ShowHint(IReadOnlyList<string> parts, double seconds, bool flashing)
    {
        if (_timer is null)
        {
            return; // 遮罩已经收起了
        }

        _hint = LayOutHint(parts);
        _hintFlashing = flashing;
        _hintShownAt = Stopwatch.GetTimestamp();
        _hintUntil = _hintShownAt + (long)(seconds * Stopwatch.Frequency);
        _hintLeftAt = 0;
        Animate(0.5);
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    private void HideHint()
    {
        _hint = null;
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    /// <summary>到点开始淡出（PollCursor 每 20 毫秒看一次）；改键的小胶囊到点直接收。</summary>
    private void FadeHint()
    {
        if (_rebindTip is { } tip && Stopwatch.GetTimestamp() >= tip.Until)
        {
            StopRebind();
        }

        if (_hint is null || _hintLeftAt != 0 || Stopwatch.GetTimestamp() < _hintUntil)
        {
            return;
        }

        _hintLeftAt = Stopwatch.GetTimestamp();
        Animate(MotionCurves.FadeOutSeconds);
        UpdateSizeCapsule();
    }

    /// <summary>顶部提示：左右内边距 14，最宽 HintWidthLimit，离屏顶 64，横向居中。</summary>
    private HintPill LayOutHint(IReadOnlyList<string> parts)
    {
        var screen = _screen.Width / _scale;
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea.Width / _scale;
        var pill = LayOutPill(parts, HintFont, 14, SelectionChrome.HintWidthLimit(screen, work));
        return pill with { Frame = pill.Frame.Offset(Math.Round((screen - pill.Frame.Width) / 2), 64) };
    }

    /// <summary>
    /// 排版（mac HintPill.layOut）：宽过 limit（连左右内边距 side）就在段与段之间折行，几行各自居中；上下内边距 7。摆在 (0, 0)，放哪由调用方挪。
    /// </summary>
    private static HintPill LayOutPill(IReadOnlyList<string> parts, CanvasTextFormat font, double side, double limit)
    {
        var device = CanvasDevice.GetSharedDevice();
        (double Width, double Height) Measure(string text)
        {
            using var layout = new CanvasTextLayout(device, text, font, 0, 0);
            var bounds = layout.LayoutBoundsIncludingTrailingWhitespace;
            return (bounds.Width, bounds.Height);
        }

        var rows = SelectionChrome.HintRows(
            parts.Select(part => Math.Ceiling(Measure(part).Width)).ToList(), Measure(HintDot).Width, limit - side * 2);
        var text = new StringBuilder();
        var dots = new List<int>();
        var next = 0;
        foreach (var count in rows)
        {
            if (next > 0)
            {
                text.Append('\n');
            }

            for (var index = next; index < next + count; index++)
            {
                if (index > next)
                {
                    dots.Add(text.Length);
                    text.Append(HintDot);
                }

                text.Append(parts[index]);
            }

            next += count;
        }

        var size = Measure(text.ToString());
        var (width, height) = (Math.Ceiling(size.Width), Math.Ceiling(size.Height));
        // 折成几行时圆角照一行时的半径，不鼓成一团
        return new HintPill(
            text.ToString(), dots, font, new RectD(0, 0, width + side * 2, height + 14),
            (Math.Ceiling(height / Math.Max(1, rows.Count)) + 14) / 2);
    }

    private static void DrawPill(CanvasDrawingSession ds, HintPill pill, RectD frame, double opacity)
    {
        DrawHud(ds, frame, pill.Radius, opacity);
        using var layout = new CanvasTextLayout(ds, pill.Text, pill.Font, (float)frame.Width, (float)frame.Height);
        foreach (var dot in pill.Dots)
        {
            layout.SetColor(dot, HintDot.Length, Faded(Theme.Shot.HudTertiaryLabel, opacity));
        }

        ds.DrawTextLayout(layout, (float)frame.X, (float)frame.Y + 7, Faded(Theme.Shot.HudLabel, opacity));
    }

    /// <summary>系统关了动画效果时出来的那 0.2 秒淡入，缓入缓出（mac caAnimation(reduced:)）；since 是出来了多久。</summary>
    private static double ReducedFade(double since)
        => ScrollPreview.CubicBezier(0.42, 0, 0.58, 1, Math.Clamp(since / MotionCurves.ReducedFadeSeconds, 0, 1));

    /// <summary>从下面 8 浮上来（settle）+ 0.12 秒淡入，走的时候 0.10 秒淡出（mac showHint / dismissHint）。</summary>
    private void DrawHint(CanvasDrawingSession ds)
    {
        if (_hint is not { } hint || (SelectionHere && !_hintFlashing))
        {
            return;
        }

        var since = Since(_hintShownAt);
        var opacity = Motion.Reduced ? ReducedFade(since) : ScrollPreview.EaseOut(Math.Min(1, since / MotionCurves.FadeInSeconds));
        if (_hintLeftAt != 0)
        {
            var leaving = Math.Min(1, Since(_hintLeftAt) / MotionCurves.FadeOutSeconds);
            opacity *= 1 - ScrollPreview.CubicBezier(0.42, 0, 1, 1, leaving);
        }

        if (opacity <= 0)
        {
            return;
        }

        DrawPill(ds, hint, hint.Frame.Offset(0, Motion.Reduced ? 0 : 8 * (1 - MotionCurves.SpringProgress(SettleSpring, since))), opacity);
    }

    /// <summary>
    /// 待选时顶部提示的几段（mac hintParts）：认元素时单击选中的是指针下那一块，滚轮换大小、Tab 切只认窗口；切成只认窗口后写怎么切回来。
    /// 「上次区域」的键读截图时的键，没有上次区域、键清除了就不写。
    /// </summary>
    private List<string> HintParts()
    {
        var elements = _elementsOn && !_session.WindowsOnly;
        var layers = !_elementsOn ? Array.Empty<string>()
            : _session.WindowsOnly ? new[] { T("Tab 认元素") }
            : new[] { T("滚轮 换大小"), T("Tab 只认窗口") };
        var key = _session.LastRegion is not null
            ? ShotKeys.Current("lastRegion", SettingsService.Current.ScreenshotKeys)?.Display ?? string.Empty
            : string.Empty;
        var last = key.Length == 0 ? Array.Empty<string>() : new[] { T("{0} 上次区域", key) };
        var parts = new List<string>();
        switch (_session.Mode)
        {
            case ScreenshotMode.Ocr:
                return T("拖动框选要识别的文字或二维码 · Esc 取消").Split(HintDot).ToList();
            case ScreenshotMode.Translate:
                return T("拖动框选要翻译的文字 · Esc 取消").Split(HintDot).ToList();
            case ScreenshotMode.Record:
                parts.Add(T("拖动框选要录的区域"));
                parts.Add(elements ? T("单击选中") : T("单击选中窗口区域"));
                parts.AddRange(layers);
                parts.Add(T("单击桌面录整屏"));
                parts.Add(T("双击直接开始"));
                parts.AddRange(last);
                break;
            case ScreenshotMode.Capture when _session.PicksColor:
                parts.Add(T("单击取色"));
                break;
            case ScreenshotMode.Capture when _session.AutoTranslate:
                parts.Add(T("拖动框选要翻译的文字"));
                parts.Add(elements ? T("单击翻译") : T("单击翻译窗口"));
                parts.AddRange(layers);
                break;
            case ScreenshotMode.Capture when _session.AutoScroll:
                parts.Add(T("拖动框选要滚动截取的区域"));
                parts.Add(elements ? T("单击选中") : T("单击选中窗口"));
                parts.AddRange(layers);
                break;
            default:
                parts.Add(T("拖动框选"));
                parts.Add(elements ? T("单击选中") : T("单击选中窗口"));
                parts.AddRange(layers);
                parts.Add(T("Ctrl 单击选几扇窗口"));
                parts.Add(T("双击直接拷贝"));
                parts.AddRange(last);
                break;
        }

        parts.Add(T("Esc 取消"));
        return parts;
    }

    // ---- 放大镜、色值卡

    private const int LoupePixels = 15;
    private const float LoupeCell = 9;
    private const float LoupeSide = LoupePixels * LoupeCell;
    private const float LoupeCorner = 10;
    private const float LoupeCard = 40;

    private static readonly CanvasTextFormat LoupeHex = new()
    {
        FontFamily = WindowsVersions.FontFor("Cascadia Mono"), FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        WordWrapping = CanvasWordWrapping.NoWrap,
    };

    private static readonly CanvasTextFormat LoupePoint = new()
    {
        FontFamily = WindowsVersions.FontFor("Segoe UI Variable Text"), FontSize = 10, WordWrapping = CanvasWordWrapping.NoWrap,
    };

    private static readonly CanvasTextFormat LoupeKey = new()
    {
        FontFamily = WindowsVersions.FontFor("Segoe UI Variable Text"), FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Medium,
        HorizontalAlignment = CanvasHorizontalAlignment.Center, VerticalAlignment = CanvasVerticalAlignment.Center,
    };

    /// <summary>自检（ProbeMagnifier）：不管这一刻该不该有，都画出来。</summary>
    private bool _probeLoupe;

    /// <summary>放大镜从哪一刻冒出来（0 = 没露着）、在光标哪一侧、上一帧画在哪、翻边时从多远滑过来。</summary>
    private long _loupeAt;
    private (bool Left, bool Above)? _loupeSide;
    private PointD _loupeShown;
    private (double X, double Y, long Start) _loupeSlide;

    /// <summary>
    /// 指针（这块屏的像素）在露着的栏上（mac isOverBars）：工具栏 / 录制条、样式托盘、译文卡片、开着的菜单；controls 时能点的尺寸胶囊也算
    /// （mac isOverControls）。栏在让位、还没长出来时不算。
    /// </summary>
    private bool OverBars(PointD cursor, bool controls = false)
    {
        var point = new PointD(cursor.X / _scale, cursor.Y / _scale);
        bool Over(Border bar) => bar.Visibility == Visibility.Visible &&
            new RectD(Canvas.GetLeft(bar), Canvas.GetTop(bar), bar.DesiredSize.Width, bar.DesiredSize.Height).Contains(point);
        return (!_toolbarYielding && !_toolbarPending &&
                (Over(_toolbar) || (_styleTray.Visibility == Visibility.Visible && _trayFrame.Contains(point)))) ||
               (_card is not null && _cardFrame.Contains(point)) || _menu?.Frame.Contains(point) == true ||
               (controls && _sizeInteractive && Over(_sizeCapsule));
    }

    /// <summary>
    /// 这一刻该不该有放大镜（mac magnifierMoment，不看设置，按住 Ctrl 的十字准线也跟它走）：待选、拖动框选、拖手柄、吸管取色时有；
    /// 调整好了、平移、画标注、指针在栏上、指针在别的屏上时没有。
    /// </summary>
    private bool MagnifierMoment(PointD cursor)
    {
        if (_probeLoupe)
        {
            return true;
        }

        if (!_key || _draggingChrome || (_drag == DragKind.None && !OnScreen(cursor)) || OverBars(cursor))
        {
            return false;
        }

        return _drag switch
        {
            DragKind.Pending or DragKind.Draw or DragKind.Resize => true,
            DragKind.None => !_session.HasSelection || _picking,
            _ => false,
        };
    }

    /// <summary>设置里选了「不显示」时只有吸管取色时有。</summary>
    private bool ShowsMagnifier(PointD cursor)
        => MagnifierMoment(cursor) && (_picking || SettingsService.Current.ScreenshotLoupe != "off");

    /// <summary>
    /// 放大镜（mac placeMagnifier）：15 × 15 像素、每格 9（135），下面隔 6 贴 40 高的色值卡——只有截图时、按设置，吸管取色时一定有。放在
    /// 光标右下 20，靠边、压着正在拖的选区时换一侧；冒出来时从 0.7 放大（pop），换边滑过去（glide），平时死贴光标。
    /// </summary>
    private void DrawMagnifier(CanvasDrawingSession ds, float width, float height)
    {
        if (!ShowsMagnifier(_cursor))
        {
            _loupeAt = 0;
            _loupeSide = null;
            return;
        }

        var card = _session.Mode == ScreenshotMode.Capture && (_picking || SettingsService.Current.ScreenshotLoupe == "full");
        var total = LoupeSide + (card ? LoupeCard + 6 : 0);
        var cursor = new PointD(_cursor.X / _scale, _cursor.Y / _scale);
        RectD? avoiding = _drag is DragKind.Draw or DragKind.Resize && SelectionHere ? Aligned(_session.LocalTo(_screen)) : null;
        var place = SelectionChrome.MagnifierSide(cursor, LoupeSide, total, new RectD(0, 0, width, height), avoiding);
        // 对齐到屏幕像素：落在半像素上网格和字会糊
        double Snapped(double value) => Math.Round(value * _scale) / _scale;
        var x = Snapped(place.Left ? cursor.X - 20 - LoupeSide : cursor.X + 20);
        var y = Snapped(place.Above ? cursor.Y - 20 - total : cursor.Y + 20);
        if (_loupeAt == 0)
        {
            _loupeAt = Stopwatch.GetTimestamp();
            _loupeSlide = default;
            Animate(SpringSeconds);
        }
        else if (_loupeSide is { } side && side != place && !Motion.Reduced)
        {
            _loupeSlide = (_loupeShown.X - x, _loupeShown.Y - y, Stopwatch.GetTimestamp());
            Animate(SpringSeconds);
        }

        _loupeSide = place;
        if (_loupeSlide.Start != 0)
        {
            var left = 1 - MotionCurves.SpringProgress(GlideSpring, Since(_loupeSlide.Start));
            x += _loupeSlide.X * left;
            y += _loupeSlide.Y * left;
        }

        _loupeShown = new PointD(x, y);
        var since = Since(_loupeAt);
        if (Motion.Reduced)
        {
            // 淡入那 0.2 秒才开一层（只开放大镜这么大）
            using var layer = since < MotionCurves.ReducedFadeSeconds
                ? ds.CreateLayer((float)ReducedFade(since), new Windows.Foundation.Rect(x - 20, y - 20, LoupeSide + 40, total + 48))
                : null;
            DrawLoupe(ds, (float)x, (float)y, card);
            return;
        }

        var plain = ds.Transform;
        var scale = 0.7 + 0.3 * MotionCurves.SpringProgress(PopSpring, since);
        ds.Transform = Matrix3x2.CreateScale((float)scale, new Vector2((float)x + LoupeSide / 2, (float)(y + total / 2))) * plain;
        DrawLoupe(ds, (float)x, (float)y, card);
        ds.Transform = plain;
    }

    /// <summary>放大镜和色值卡本身（mac setUpMagnifier）：圆角 10、2 宽白环 + 影子，0.5 的像素网格，中间一行一列强调色的带，中心格按亮度描黑或白。</summary>
    private void DrawLoupe(CanvasDrawingSession ds, float x, float y, bool card)
    {
        const int radius = LoupePixels / 2;
        // 光标拖到了别的屏上：取屏边那个像素，不读到图外面去
        var pixelX = Math.Clamp((int)_cursor.X, 0, _screen.Width - 1);
        var pixelY = Math.Clamp((int)_cursor.Y, 0, _screen.Height - 1);
        var color = _screen.ColorAt(pixelX, pixelY);
        var loupe = new RectD(x, y, LoupeSide, LoupeSide);
        DrawSoftShadow(ds, loupe, LoupeCorner, 6, 2, 0.45);
        using (var clip = CanvasGeometry.CreateRoundedRectangle(ds, ToRect(loupe), LoupeCorner, LoupeCorner))
        using (ds.CreateLayer(1, clip))
        {
            ds.FillRectangle(ToRect(loupe), Colors.Black);
            for (var row = -radius; row <= radius; row++)
            {
                for (var column = -radius; column <= radius; column++)
                {
                    var (sampleX, sampleY) = (pixelX + column, pixelY + row);
                    if (sampleX < 0 || sampleY < 0 || sampleX >= _screen.Width || sampleY >= _screen.Height)
                    {
                        continue;
                    }

                    var index = (sampleY * _screen.Width + sampleX) * 4;
                    ds.FillRectangle(
                        x + (column + radius) * LoupeCell, y + (row + radius) * LoupeCell, LoupeCell, LoupeCell,
                        Theme.Argb(255, _screen.Bgra[index + 2], _screen.Bgra[index + 1], _screen.Bgra[index]));
                }
            }

            var middle = radius * LoupeCell;
            var across = new Windows.Foundation.Rect(x, y + middle, LoupeSide, LoupeCell);
            var down = new Windows.Foundation.Rect(x + middle, y, LoupeCell, LoupeSide);
            if (_keepsColors)
            {
                // 保持原色时十字带只描边：填上强调色，正中那个要取的像素也被染了
                ds.DrawRectangle(across, Accent, 1);
                ds.DrawRectangle(down, Accent, 1);
            }
            else
            {
                ds.FillRectangle(across, Faded(Accent, 0.18));
                ds.FillRectangle(down, Faded(Accent, 0.18));
            }

            var grid = Theme.Argb(36, 0, 0, 0);
            for (var line = 1; line < LoupePixels; line++)
            {
                ds.DrawLine(x + line * LoupeCell, y, x + line * LoupeCell, y + LoupeSide, grid, 0.5f);
                ds.DrawLine(x, y + line * LoupeCell, x + LoupeSide, y + line * LoupeCell, grid, 0.5f);
            }

            var luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            ds.DrawRectangle(
                new Windows.Foundation.Rect(x + middle, y + middle, LoupeCell, LoupeCell), luminance > 153 ? Colors.Black : Colors.White, 1);
        }

        StrokeFrame(ds, Grown(loupe, -1), LoupeCorner - 1, Colors.White, 2);
        if (!card)
        {
            return;
        }

        var info = new RectD(x, y + LoupeSide + 6, LoupeSide, LoupeCard);
        DrawHud(ds, info, LoupeCorner);
        var swatch = new RectD(info.X + 10, info.Y + 12, 16, 16);
        ds.FillRoundedRectangle(ToRect(swatch), 4, 4, Theme.Argb(255, color.R, color.G, color.B));
        StrokeFrame(ds, Grown(swatch, -0.25), 3.75, Theme.Argb(89, 255, 255, 255), 0.5f);
        ds.DrawText(_screen.HexAt(pixelX, pixelY), (float)info.X + 34, (float)info.Y + 4, Theme.Shot.HudLabel, LoupeHex);
        // 坐标是这块屏里的像素（mac 同）；数字等宽，挪动时不左右晃
        var position = $"{pixelX}, {pixelY}";
        using (var layout = new CanvasTextLayout(ds, position, LoupePoint, 0, 0))
        using (var typography = new CanvasTypography())
        {
            typography.AddFeature(CanvasTypographyFeatureName.TabularFigures, 1u);
            layout.SetTypography(0, position.Length, typography);
            ds.DrawTextLayout(layout, (float)info.X + 34, (float)info.Y + 21, Theme.Shot.HudSecondaryLabel);
        }

        // 取色的键（截图时的键里改得了，默认 C）
        var key = ShotKeys.Current("pickColor", SettingsService.Current.ScreenshotKeys)?.Display ?? "C";
        var keyWidth = Math.Max(20, key.Length * 7 + 8);
        var cap = ToRect(new RectD(info.Right - 10 - keyWidth, info.Y + 11, keyWidth, 18));
        ds.FillRoundedRectangle(cap, 4, 4, Theme.Shot.ChipFill);
        ds.DrawText(key, cap, Theme.Shot.HudLabel, LoupeKey);
    }

    // ---- 跟着指针

    /// <summary>
    /// 没拖着时指针动了一下（PointerMoved 和 PollCursor 共用，mac refreshPointer）：跟着它走的几样——悬停框、指着的边、放大镜、十字准线——
    /// 变了才重画。框好了、指针在选区里挪时什么都不变，就不整屏重画（issue #80）。
    /// </summary>
    private void FollowCursor(PointD previous)
    {
        var hover = _hover;
        UpdateHover();
        var changed = !Nullable.Equals(hover, _hover);
        if (changed)
        {
            // 尺寸胶囊跟着写悬停的窗口多大（REVIEW G6）
            UpdateSizeCapsule();
        }

        var crosshair = ShowsCrosshair;
        var magnifier = ShowsMagnifier(_cursor);
        if (changed || crosshair != _crosshair || (HandlesShown && HotHandle() != _hot) || (_loupeAt != 0) != magnifier ||
            (previous != _cursor && (crosshair || magnifier)))
        {
            _canvas.Invalidate();
        }

        _crosshair = crosshair;
    }

    /// <summary>
    /// Tab 换了「认窗口里的元素 / 只认窗口」（ScreenshotSession.ToggleWindowsOnly，几块屏一起换）：从最小那层重新认；光标所在的屏上再说
    /// 一遍能按什么，1.5 秒（mac elementModeChanged，不看「框选时显示操作提示」）。
    /// </summary>
    internal void ElementModeChanged()
    {
        _layerPinned = false;
        _elementLayer = 0;
        UpdateHover();
        UpdateSizeCapsule();
        _canvas.Invalidate();
        if (CursorOnScreen)
        {
            ShowHint(HintParts(), 1.5, flashing: false);
        }
    }

    // ---- 单击选中

    /// <summary>按下那一刻指针下面的那一块（没有选区时）：没拖开就松手，选中的就是它，手抖一下挪到隔壁窗口上也不换。</summary>
    private PixelBounds? _pressedHover;

    /// <summary>
    /// 单击选中的那一刻（TickCount64，0 = 不是或者过了）：双击间隔里栏正好长在鼠标底下也不接点，第二下归遮罩——选区里的双击，直接拷贝 /
    /// 开始录（mac clickSelected）。
    /// </summary>
    private long _pickedAt;

    private bool AwaitsSecondClick => _pickedAt != 0 && Environment.TickCount64 - _pickedAt < GetDoubleClickTime();

    /// <summary>单击（mac mouseUp .pending）：选中指针下的那扇窗口 / 那一层，停在桌面上选整块屏。</summary>
    private void PickHovered()
    {
        ResetAnnotations();
        var picked = _pressedHover ?? _hover ?? new PixelBounds(0, 0, _screen.Width, _screen.Height);
        _pickedAt = Environment.TickCount64;
        // 工具栏晚一点从选区那条边长出来（同拖完松手）
        _toolbarYielding = true;
        _session.SetWindowSelection(_screen, new RectD(picked.Left, picked.Top, picked.Width, picked.Height), HoverWindow(picked));
    }

    /// <summary>选区定下来就接着做的（mac autoStart）：截图翻译盖回截图上、「长截图」的快捷键（开始不了时说为什么，留在调整里）。</summary>
    private void AutoStart()
    {
        if (_session.Mode != ScreenshotMode.Capture)
        {
            return;
        }

        if (_session.AutoTranslate)
        {
            TranslateInPlace();
        }
        else if (_session.AutoScroll)
        {
            StartScrolling();
        }
    }
}
