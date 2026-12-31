// 刘海岛的形体（插件，PLAN-v61，mac Shell/IslandView.swift、Island+Notch.swift、Island+Pull.swift）：
// - 两种形态：刘海（贴着屏幕顶边，上平下圆、顶边两角往外弯出去，内容从 28 高的刘海下面排）和胶囊（离顶边 10 的那颗）。插件没添加时一律是胶囊的样子。
// - 空闲时也露着：_wings 开着、_wingsId 是 null = 两边什么都没挂；固定在主显示器，前台程序全屏时隐身。
// - 刘海的底是圆角矩形，顶边伸出舞台上沿一截（窗口切掉），两侧外弯的角是两块单位路径，跟形体走同一根弹簧。
// - 形体该用哪根弹簧、换内容时旧的怎么走新的怎么来、触控板两指跟手开合都在这里；那一张（快捷动作、暂存、最近的提示）和键盘在 NoticeBoard.cs。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Win32;

namespace KittyTools;

internal sealed unsafe partial class NoticeHost
{
    /// <summary>现在是哪一种样子：没露着、收着（空着 / 两边挂着东西 / 一瞥）、一行、大面。</summary>
    private enum Stance
    {
        None,
        Rest,
        Line,
        Card,
    }

    /// <summary>形体：在舞台里的位置大小、下面两角的圆角、顶边往外弯出去多少（胶囊是 0）。</summary>
    private readonly record struct Form(double X, double Y, double Width, double Height, double Radius, double Ear)
    {
        public static Form Mix(Form from, Form to, double amount)
        {
            double Between(double a, double b) => a + (b - a) * amount;
            return new(Between(from.X, to.X), Between(from.Y, to.Y), Between(from.Width, to.Width), Between(from.Height, to.Height),
                Between(from.Radius, to.Radius), Between(from.Ear, to.Ear));
        }
    }

    /// <summary>刘海的底往舞台上沿外面伸多少：比最大的圆角大，上面两角露不出来。</summary>
    private const double NotchBleed = 40;

    /// <summary>mac 的角是二次曲线，换成看着一样大的圆角要乘这么多（曲线中点离角 0.25 r，圆弧是 0.293 r）。</summary>
    private const double QuadCorner = 0.853;

    /// <summary>开着时换内容（mac islandResize）；手指推的（mac islandResponse 那条）用 MotionCurve.Island。</summary>
    private static readonly SpringSpec IslandResize = new(0.32, 0.15);

    /// <summary>大面自己展开前先缩一下（mac anticipation：每侧 4、底边 3，85 ms）。</summary>
    private const double DipSeconds = 0.085;

    private const double ContentInSeconds = 0.28;
    private const double ContentOutSeconds = 0.18;
    private const int ContentDelayMs = 60;

    /// <summary>收起时形体比内容晚一拍（mac 30 ms）。</summary>
    private const int CloseDelayMs = 30;

    private bool _notch;
    private Stance _stance;
    private Form _form;
    private ShapeVisual _ears = null!;
    private CompositionSpriteShape _earLeft = null!;
    private CompositionSpriteShape _earRight = null!;
    private readonly Border _ghost = new() { IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private DispatcherQueueTimer? _ghostTimer;
    private DispatcherQueueTimer? _dip;

    /// <summary>收起之后再回主显示器上露出来（提示是在别的屏上出的）。</summary>
    private bool _goHome;

    /// <summary>停着时的点击范围；动着时连它一起算进去（不把整块舞台都占了）。</summary>
    private (int Left, int Top, int Right, int Bottom)? _still;

    /// <summary>插件添加着：才有常驻、活动、那一张。</summary>
    private static bool IslandOn => Features.IsOn(Feature.Island);

    private static bool WantsNotch => IslandOn && SettingsService.Current.IslandShape != IslandRules.Capsule;

    /// <summary>空着的时候也露着。</summary>
    private static bool WantsIdle => IslandOn && SettingsService.Current.IslandAlwaysShown;

    /// <summary>内容从多高往下排：刘海形态让出刘海那一条。</summary>
    private double Inset => _notch ? IslandRules.NotchHeight : 0;

    private double StageTop => _notch ? 0 : TopRoomDip;

    /// <summary>
    /// 舞台的高（DIP）：放得下最高的那一张。列最近的提示时它有十几行高，不列就小一半（透明的舞台也要占一份位图）。
    /// </summary>
    private double StageHeight => StageTop + Math.Max(MediaCardHeight + Inset, IslandOn ? BoardRoom : 0) + ShadowRoomDip;

    private static double BoardRoom => SettingsService.Current.IslandShowsHistory ? 610 : 270;

    /// <summary>刘海外弯的两个角（单位大小的路径，靠 Scale 放到该有的大小；往里多叠一点，免得接缝漏光）。</summary>
    private void BuildEars(Compositor compositor, ContainerVisual stack)
    {
        const float over = 0.12f;
        CompositionSpriteShape Ear(bool left)
        {
            var device = CanvasDevice.GetSharedDevice();
            using var builder = new CanvasPathBuilder(device);
            var (outer, inner, past) = left ? (0f, 1f, 1f + over) : (1f, 0f, -over);
            builder.BeginFigure(outer, 0);
            builder.AddQuadraticBezier(new Vector2(inner, 0), new Vector2(inner, 1));
            builder.AddLine(past, 1);
            builder.AddLine(past, 0);
            builder.EndFigure(CanvasFigureLoop.Closed);
            var shape = compositor.CreateSpriteShape(compositor.CreatePathGeometry(new CompositionPath(CanvasGeometry.CreatePath(builder))));
            shape.FillBrush = compositor.CreateColorBrush(Microsoft.UI.Colors.Black);
            shape.Scale = Vector2.Zero;
            return shape;
        }

        _ears = compositor.CreateShapeVisual();
        _ears.RelativeSizeAdjustment = Vector2.One;
        _earLeft = Ear(left: true);
        _earRight = Ear(left: false);
        _ears.Shapes.Add(_earLeft);
        _ears.Shapes.Add(_earRight);
        stack.Children.InsertAtTop(_ears);
    }

    /// <summary>照设置换形态（建好时、设置变了时）。返回换没换。</summary>
    private bool SyncShape(bool force = false)
    {
        if (_notch == WantsNotch && !force)
        {
            return false;
        }

        _notch = WantsNotch;
        ApplySkin();
        _ears.IsVisible = _notch;
        if (!_notch)
        {
            // 停在 0 的外弯角：换成胶囊以后别留着
            _earLeft.Scale = _earRight.Scale = Vector2.Zero;
        }

        LayOutWings();
        return true;
    }

    /// <summary>形态、插件变了：正露着的当场收掉（不从一种样子变到另一种），该露的重新长出来。</summary>
    private static void OnShapeSettingsChanged()
    {
        if (_current is not { } host || !host.SyncShape())
        {
            return;
        }

        if (host._visible || host._wings || host._onScreen)
        {
            host._wings = false;
            host._cardId = null;
            host._goHome = false;
            host._stance = Stance.None;
            host.HideWindowNow();
        }
    }

    /// <summary>不等动画、不换回收着的样子：窗口当场没了（挂着的提醒下一拍自己再出来）。</summary>
    private void HideWindowNow()
    {
        var pinned = _pin is not null;
        _hideTimer.Stop();
        _follow.Stop();
        _tick.Stop();
        ForgetShelf();
        ReleaseKeyboard();
        WatchOutside(false);
        _onScreen = _visible = _progress = _hovered = _showingPin = _buttonsOut = false;
        _pending = null;
        _actions = Array.Empty<NoticeAction>();
        HideWindow();
        if (pinned)
        {
            _window.DispatcherQueue.TryEnqueue(ShowPin);
        }
    }

    // ---- 摆在哪、多大

    /// <summary>
    /// 摆在哪块屏：两边挂的、空着的、活动的卡片和那一张都在主显示器（刘海只有一个）；提示照旧露着就在原来那块、否则鼠标那块；
    /// 拖着文件开出来的在文件那块。
    /// </summary>
    private Displays.Display DisplayFor(bool atCursor)
        => IslandOn && (_wings || (_cardId is not null && !_shelfOnly))
            ? Home
            : (_visible || _wings) && !atCursor ? Displays.AtWindow(_hwnd) : Displays.AtCursor();

    /// <summary>窗口现在就在主显示器上。</summary>
    private bool AtHome => Displays.AtWindow(_hwnd) == Home;

    /// <summary>岛的家：主显示器。</summary>
    private static Displays.Display Home => Displays.All() is [var main, ..] ? new Displays.Display(main.Work, main.Scale) : Displays.AtCursor();

    /// <summary>收着时多大：空着的刘海 180 × 28、两边挂着东西每侧多 36、一瞥往下垂 32；空着的胶囊 120 × 24。停上去鼓起一圈。</summary>
    private (double Width, double Height) RestSize()
    {
        var idle = _wingsId is null;
        var (width, height) = _notch
            ? (IslandRules.NotchWidth + (idle ? 0 : 2 * IslandRules.Wing), IslandRules.NotchHeight)
            : (IslandRules.CapsuleWidth, IslandRules.CapsuleHeight);
        if (_glance)
        {
            return (IslandRules.NotchWidth + IslandRules.GlanceExtraWidth, height + IslandRules.GlanceHeight);
        }

        return _peeking
            ? (width + 2 * (idle ? IslandRules.RestPeek : IslandRules.WingPeek), height + IslandRules.PeekDrop)
            : (width, height);
    }

    /// <summary>这一种样子的形体。</summary>
    private Form FormOf(Stance stance, double width, double height)
    {
        var x = (StageWidth - width) / 2;
        if (!_notch)
        {
            return new Form(x, StageTop, width, height, stance == Stance.Card ? IslandCardRadius : height / 2, 0);
        }

        var (ear, bottom) = stance switch
        {
            Stance.Card => (24.0, 44.0),
            Stance.Line => (12.0, 24.0),
            _ when _glance => (12.0, 24.0),
            _ when _wingsId is null => _peeking ? (10.0, 13.0) : (0.0, 8.0),
            _ => (10.0, 12.0),
        };
        return new Form(x, 0, width, height, Math.Min(bottom * QuadCorner, height), ear);
    }

    /// <summary>顶边上的一条线：不常驻时从它长出来、收回它。</summary>
    private Form Tucked()
        => new((StageWidth - IslandRules.NotchWidth + 16) / 2, 0, IslandRules.NotchWidth - 16, 0, 0, 0);

    /// <summary>这一下用哪根弹簧（mac IslandView.curve）；null = 直接到位。</summary>
    private SpringSpec? SpringFor(Stance from, Stance to, MotionCurve? named, double was, double width)
    {
        if (Motion.Reduced)
        {
            return null;
        }

        if (named is { } curve)
        {
            return MotionCurves.Effective(curve, reduced: false);
        }

        return (from, to) switch
        {
            (Stance.Rest, Stance.Rest) => width >= was ? IslandGrow : MotionCurves.Of(MotionCurve.Retract),
            (_, Stance.Rest) => MotionCurves.Of(MotionCurve.Retract),
            (Stance.Line, Stance.Line) or (Stance.Card, Stance.Card) => IslandResize,
            (_, Stance.Card) => IslandBloom,
            _ => IslandGrow,
        };
    }

    /// <summary>
    /// 排好该是的样子，定形体的大小和在舞台里的位置：舞台在那块屏的工作区顶部居中（刘海形态贴着顶边，胶囊形态形体离上沿 TopGap），
    /// 展开时顶边不动往下长（H10）。露着时从原来的形体过渡过去，内容跟着走；舞台只在没露着或换了屏时挪。
    /// curve 不给 = 照 SpringFor；缩回 retract、鼓开 pop 由调用方点名。snap：进度走了一格（UpdateProgress），宽度直接到位、不走弹簧。
    /// </summary>
    private void Place(bool expanded, bool atCursor = false, MotionCurve? curve = null, bool snap = false)
    {
        _dip?.Stop();
        var stance = _wings ? Stance.Rest : expanded ? Stance.Card : Stance.Line;
        // 量自然大小：先去掉上一次定的大小和位置（DesiredSize 里带着 Margin）
        _content.Width = double.NaN;
        _content.Height = double.NaN;
        _content.Margin = default;
        var width = _cardRect.Width;
        var height = CollapsedHeight + Inset;
        if (_wings && (_notch || _wingsId is null))
        {
            (width, height) = RestSize();
        }
        else
        {
            // 进度走了一格、指针正在上面（多半要点「取消」）：不先按收着的样子量——那一下展开时的按钮收起又露出来，按到一半的点击就丢了。
            // 卡片从现在的宽往上长，不缩
            if (!snap || !expanded)
            {
                // 量之前先排一遍版：刚建的按钮、刚露出来的东西这时才套上模板，不然量窄了——第一条提示收着时按钮被裁掉（逐帧录到的）
                // （两边挂着东西时不排：提示那一块正在淡出，一动它的按钮就先没了）
                if (!_wings)
                {
                    ApplyLayout(expanded: false);
                }

                _content.UpdateLayout();
                _content.Measure(new Windows.Foundation.Size(MaxCardWidth, double.PositiveInfinity));
                // 最窄：活动的矮胶囊是它的高；一行 120（mac 胶囊 max(120, 内容)），刘海形态比刘海宽 64
                var least = _wings ? WingsHeight : _notch ? IslandRules.NotchWidth + IslandRules.RowExtraWidth : IslandMinWidth;
                width = Math.Clamp(_content.DesiredSize.Width, least, MaxCardWidth);
            }

            if (_wings)
            {
                height = WingsHeight;
                if (_peeking)
                {
                    // 指针停在胶囊上：两边鼓开一圈、往下长一点（PLAN-v45 R246，mac wingPeekGrow）
                    width = Math.Min(width + 2 * IslandRules.WingPeek, MaxCardWidth);
                    height += IslandRules.PeekDrop;
                }
            }
            else if (expanded)
            {
                ApplyLayout(expanded: true);
                _content.UpdateLayout();
                // 挂着的提醒、问「允许 / 不允许」那条：只按第一行定宽（mac CardLayout firstRowOnly），完整说明在这个宽里折行——展开前后按钮一点不挪
                _content.Measure(new Windows.Foundation.Size(_buttonsOut ? width : MaxCardWidth, double.PositiveInfinity));
                width = _buttonsOut ? width : Math.Clamp(Math.Max(width, _content.DesiredSize.Width), RowHeight, MaxCardWidth);
                height = Math.Clamp(_content.DesiredSize.Height, RowHeight + Inset, ExpandedMaxHeight + Inset);
            }
        }

        var moved = PlaceStage(DisplayFor(atCursor));
        var (was, old, from) = (_cardRect, _form, _stance);
        _form = FormOf(stance, width, height);
        _stance = stance;
        _cardRect = new Windows.Foundation.Rect(_form.X, _form.Y, width, height);
        _content.Margin = new Thickness(_cardRect.X, _cardRect.Y, 0, 0);
        _content.Width = width;
        _content.Height = height;
        if (snap && !moved && _form == old)
        {
            // 大小没变：正放着的出场、展开、合回接着走，点击范围也不用重设
            return;
        }

        // snap 时别的动画还没走完就沿弹簧接过去：直接到位会跳一下，点击范围也收早了（还在动的卡片会被裁掉一截）
        var spring = _onScreen && !moved && was.Width > 0 && (!snap || _settle.IsRunning)
            ? SpringFor(from, stance, curve, was.Width, width)
            : null;
        if (spring is { } bloom && curve is null && _notch && stance == Stance.Card && from != Stance.Card)
        {
            Dip(old, bloom);
        }
        else
        {
            Morph(_form, spring, stance == Stance.Rest && from != Stance.Rest ? CloseDelayMs : 0);
        }

        if (_wings)
        {
            // 两边的东西贴着形体的边走，中间不管
            SlideContent(0, 0, null);
            // 推着收回来的：形体已经被手推到差不多的大小了，从它现在的边起
            var edge = _pulledAway ? 0 : was.X - _cardRect.X;
            SlideBy(_wingLeft, edge, spring);
            SlideBy(_wingRight, -edge, spring);
        }
        else
        {
            // 换了一样内容（_swapped）：新的从小放大着来，不从旧的左上角滑
            SlideContent(_swapped ? 0 : was.X - _cardRect.X, was.Y - _cardRect.Y, _swapped ? null : spring);
        }

        _swapped = false;
        // 阴影：开着（提示那一行、卡片、一瞥）时有，收着的没有（mac 只在岛开着时有，耳朵不算）。
        // 先定阴影再定点击范围：停着时的范围要不要连阴影看它
        SetShadow(!_wings || _glance);
        if (spring is { } motion)
        {
            Settle(motion.SettleSeconds + DipSeconds);
        }
        else if (moved && _onScreen)
        {
            // 露着换了屏：RasterizationScale 要等 XAML 收到新的缩放才变，这会儿按旧缩放算点击范围会裁歪（R324），晚一点再收
            Settle(0.1);
        }
        else
        {
            SetHitArea(whole: false);
        }
    }

    /// <summary>舞台挪到这块屏顶上；返回挪没挪。</summary>
    private bool PlaceStage(Displays.Display display)
    {
        var stage = MonitorLayout.NoticeTop(display.Work, display.Scale, StageWidth, StageHeight, _notch ? 0 : TopGap - TopRoomDip);
        bool Off()
        {
            var (position, size) = (_window.AppWindow.Position, _window.AppWindow.Size);
            return position.X != stage.X || position.Y != stage.Y || size.Width != stage.Width || size.Height != stage.Height;
        }

        if (!Off())
        {
            return false;
        }

        var target = new RectInt32(stage.X, stage.Y, stage.Width, stage.Height);
        _still = null;
        _window.AppWindow.MoveAndResize(target);
        // 挪到缩放不同的屏上，第一次会碰上 WM_DPICHANGED，大小被按两块屏的缩放比改掉；这时已经在这块屏上了，
        // 再摆一次不再变（同 ClotheslineCard.PlaceAgain，PLAN-v57 R324：挂着的提醒换屏后错位）
        if (Off())
        {
            _window.AppWindow.MoveAndResize(target);
        }

        return true;
    }

    // ---- 动

    /// <summary>
    /// 形体的底、裁内容的形状、外弯的角和阴影的各圈变到 form；spring 是 null 时直接到位，否则沿曲线从现在的样子过去（打断了接着走）。
    /// 阴影第 k 圈每边大 ShadowBlurDip × k / 圈数、往下 ShadowDropDip：同一根曲线从「同样差这么多」的起点走，一路都贴着形体。
    /// </summary>
    private void Morph(Form form, SpringSpec? spring, int delayMs = 0)
    {
        var bleed = _notch ? NotchBleed : 0;
        var offset = new Vector2((float)form.X, (float)(form.Y - bleed));
        var size = new Vector2((float)form.Width, (float)(form.Height + bleed));
        var corner = new Vector2((float)form.Radius);
        Shape(_shapeGeometry, 0, 0);
        Shape(_clipGeometry, 0, 0);
        for (var ring = 0; ring < _shadowRings.Length; ring++)
        {
            Shape(_shadowRings[ring], (float)(ShadowBlurDip * (ring + 1) / _shadowRings.Length), (float)ShadowDropDip);
        }

        if (_notch)
        {
            var ear = new Vector2((float)form.Ear);
            Set(_earLeft, "Offset", new Vector2((float)(form.X - form.Ear), 0), value => _earLeft.Offset = value);
            Set(_earLeft, "Scale", ear, value => _earLeft.Scale = value);
            Set(_earRight, "Offset", new Vector2((float)(form.X + form.Width), 0), value => _earRight.Offset = value);
            Set(_earRight, "Scale", ear, value => _earRight.Scale = value);
        }

        void Shape(CompositionRoundedRectangleGeometry geometry, float grow, float drop)
        {
            Set(geometry, "Offset", offset + new Vector2(-grow, drop - grow), value => geometry.Offset = value);
            Set(geometry, "Size", size + new Vector2(2 * grow), value => geometry.Size = value);
            Set(geometry, "CornerRadius", corner + new Vector2(grow), value => geometry.CornerRadius = value);
        }

        void Set(CompositionObject target, string property, Vector2 to, Action<Vector2> assign)
        {
            if (spring is not { } curve)
            {
                target.StopAnimation(property);
                assign(to);
                return;
            }

            var animation = Motion.CurveTo(target.Compositor, to, curve);
            if (delayMs > 0)
            {
                animation.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            }

            target.StartAnimation(property, animation);
        }
    }

    /// <summary>大面自己展开（不是点的、推的）：先往里缩一点，再弹开（mac anticipation）。收着的那一块不缩到比空着的刘海还小。</summary>
    private void Dip(Form from, SpringSpec bloom)
    {
        var inset = Math.Min(4, Math.Max(0, (from.Width - IslandRules.NotchWidth) / 2));
        var lift = Math.Min(3, Math.Max(0, from.Height - IslandRules.NotchHeight));
        Morph(@from with { X = from.X + inset, Width = from.Width - 2 * inset, Height = from.Height - lift }, new SpringSpec(DipSeconds, 0));
        if (_dip is null)
        {
            _dip = _window.DispatcherQueue.CreateTimer();
            _dip.IsRepeating = false;
            _dip.Interval = TimeSpan.FromSeconds(DipSeconds);
            _dip.Tick += (_, _) => Morph(_form, IslandBloom);
        }

        _dip.Start();
    }

    /// <summary>内容从旧的左上角滑到新的（弹簧是现成的一根，不按曲线名取）；spring 是 null 时直接到位。</summary>
    private void SlideContent(double dx, double dy, SpringSpec? spring) => Slide(_content, dx, dy, spring);

    private static void SlideBy(FrameworkElement element, double dx, SpringSpec? spring) => Slide(element, dx, 0, spring);

    private static void Slide(FrameworkElement element, double dx, double dy, SpringSpec? spring)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");
        if (spring is not { } motion || (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5))
        {
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        visual.Properties.InsertVector3("Translation", new Vector3((float)dx, (float)dy, 0));
        visual.StartAnimation("Translation", Motion.CurveTo(visual.Compositor, Vector3.Zero, motion));
    }

    /// <summary>推上去、没拉开的那一下：内容已经跟着手淡掉了，收的时候不再从头淡一遍。</summary>
    private bool _pulledAway;

    /// <summary>刚换了一样内容，下一次 Place 不滑（新的自己放大着来）。</summary>
    private bool _swapped;

    /// <summary>
    /// 换内容：旧的留在原地淡掉、缩一点（不接点击，0.18 s 后拆掉），新的晚一拍放大着淡入。同一样东西只换边距。
    /// padding 是刘海下面那一块里的；收着的那一样（两边）不让刘海那一条。
    /// </summary>
    private void SetContent(UIElement child, Thickness padding)
    {
        if (!ReferenceEquals(child, _wingsPanel))
        {
            padding.Top += Inset;
        }

        if (ReferenceEquals(_content.Child, child))
        {
            _content.Padding = padding;
            return;
        }

        DropGhost();
        var old = _content.Child;
        if (ReferenceEquals(old, _mediaPanel))
        {
            _mediaTitle.Freeze();
            _mediaByline.Freeze();
        }
        else if (ReferenceEquals(child, _mediaPanel))
        {
            _mediaTitle.Thaw();
            _mediaByline.Thaw();
        }

        _content.Child = null;
        if (_onScreen && !_cloaked && old is not null && !_pulledAway)
        {
            _ghost.Child = old;
            _ghost.Margin = new Thickness(_cardRect.X, _cardRect.Y, 0, 0);
            _ghost.Width = _cardRect.Width;
            _ghost.Height = _cardRect.Height;
            _ghost.Padding = _content.Padding;
            Leave(_ghost, _cardRect.Width);
            if (_ghostTimer is null)
            {
                _ghostTimer = _window.DispatcherQueue.CreateTimer();
                _ghostTimer.IsRepeating = false;
                _ghostTimer.Interval = TimeSpan.FromSeconds(ContentOutSeconds + 0.03);
                _ghostTimer.Tick += (_, _) => DropGhost();
            }

            _ghostTimer.Start();
        }

        _content.Child = child;
        _content.Padding = padding;
        _swapped = true;
        if (_onScreen)
        {
            Arrive();
        }
    }

    private void DropGhost()
    {
        _ghostTimer?.Stop();
        _ghost.Child = null;
    }

    /// <summary>
    /// 新内容来：晚 60 ms，从 0.9 放大、淡入，顶边正中不动（mac 进场）；两边挂的是各自从 0.85 化出来（mac Melt，0.24 s）。
    /// 关了动画效果时只淡入。
    /// </summary>
    private void Arrive()
    {
        if (ReferenceEquals(_content.Child, _wingsPanel))
        {
            Still(_content);
            Grow(_wingLeft, 0.85f, 0.24, 0, IslandRules.Wing / 2, IslandRules.NotchHeight / 2);
            Grow(_wingRight, 0.85f, 0.24, 0, IslandRules.Wing / 2, IslandRules.NotchHeight / 2);
            return;
        }

        Grow(_content, 0.9f, ContentInSeconds, ContentDelayMs, _content.Width is var width && double.IsNaN(width) ? MaxCardWidth / 2 : width / 2, Inset);
    }

    private static void Grow(FrameworkElement element, float from, double seconds, int delayMs, double centerX, double centerY)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.22f, 1f), new Vector2(0.36f, 1f));
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.Opacity = 0;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 1f, ease);
        fade.Duration = TimeSpan.FromSeconds(Motion.Reduced ? 0.2 : seconds);
        fade.DelayTime = TimeSpan.FromMilliseconds(Motion.Reduced ? 0 : delayMs);
        visual.StartAnimation("Opacity", fade);
        visual.Scale = Vector3.One;
        if (Motion.Reduced)
        {
            return;
        }

        visual.CenterPoint = new Vector3((float)centerX, (float)centerY, 0);
        visual.Scale = new Vector3(from, from, 1);
        var zoom = compositor.CreateVector3KeyFrameAnimation();
        zoom.InsertKeyFrame(1f, Vector3.One, ease);
        zoom.Duration = TimeSpan.FromSeconds(seconds);
        zoom.DelayTime = TimeSpan.FromMilliseconds(delayMs);
        visual.StartAnimation("Scale", zoom);
    }

    /// <summary>旧内容走：淡掉、缩到 0.9，缓入（mac 退场）。</summary>
    private void Leave(FrameworkElement element, double width)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(1f, 1f));
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.Opacity = 1;
        visual.Scale = Vector3.One;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f, ease);
        fade.Duration = TimeSpan.FromSeconds(ContentOutSeconds);
        visual.StartAnimation("Opacity", fade);
        if (Motion.Reduced)
        {
            return;
        }

        visual.CenterPoint = new Vector3((float)(width / 2), (float)Inset, 0);
        var shrink = compositor.CreateVector3KeyFrameAnimation();
        shrink.InsertKeyFrame(1f, new Vector3(0.9f, 0.9f, 1), ease);
        shrink.Duration = TimeSpan.FromSeconds(ContentOutSeconds);
        visual.StartAnimation("Scale", shrink);
    }

    /// <summary>停掉还在走的进场 / 退场，回到原样。</summary>
    private static void Still(FrameworkElement element, float opacity = 1)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.Opacity = opacity;
        visual.Scale = Vector3.One;
    }

    /// <summary>刘海形态露面：从顶边一条线长出来（mac tucked → 该有的样子），内容晚一拍。</summary>
    private void GrowOut()
    {
        Morph(Tucked(), null);
        Morph(_form, _stance == Stance.Card ? IslandBloom : IslandGrow);
        Arrive();
        Settle(IslandGrow.SettleSeconds);
    }

    /// <summary>刘海形态收起：内容先走，形体晚一拍缩回顶边那条线；返回走多久。</summary>
    private double TuckIn()
    {
        var retract = MotionCurves.Of(MotionCurve.Retract)!.Value;
        if (!_pulledAway)
        {
            Leave(_content, _cardRect.Width);
        }

        SetShadow(false);
        Morph(Tucked(), retract, CloseDelayMs);
        return retract.SettleSeconds + CloseDelayMs / 1000.0;
    }

    // ---- 触控板两指：往下拉开、往上推回，跟着手走（mac Island+Pull）；左右滑切歌

    /// <summary>隔这么久没有新的一下就算换了一次手势（系统的惯性也算在同一次里）。</summary>
    private const long GestureGapMs = 200;

    /// <summary>这么久没动静算松手。</summary>
    private const int ReleaseMs = 90;

    private double _across;
    private double _down;
    private long _gestureAt;
    private long _gestureStart;
    private bool _gestureDone;

    /// <summary>正跟手：从哪种形体到哪种；开（true）还是收。</summary>
    private (Form From, Form To, bool Opens)? _pull;
    private DispatcherQueueTimer? _release;

    /// <summary>
    /// 触控板的一下。WinUI 报的是滚动量（120 = 滚轮一格 ≈ 100 像素），换成手指往下 / 往左走了多远：系统默认「手指往下、内容往下」
    /// （往上滚，正数），用户在系统设置里反过来的话跟着反。
    /// </summary>
    private void OnTouchpad(int delta, bool horizontal)
    {
        var now = Environment.TickCount64;
        if (now - _gestureAt > GestureGapMs)
        {
            (_across, _down, _gestureStart, _gestureDone) = (0, 0, now, false);
        }

        _gestureAt = now;
        if (_gestureDone)
        {
            return;
        }

        var points = delta * 100 / 120.0 * (TouchpadReversed() ? -1 : 1);
        if (horizontal)
        {
            _across += points;
        }
        else
        {
            _down += points;
        }

        if (_pull is not null)
        {
            Pull();
            return;
        }

        if (IslandRules.IsSkip(_across, _down))
        {
            Skip(next: _across > 0);
            return;
        }

        if (!IslandRules.IsPull(_across, _down))
        {
            return;
        }

        if (_down > 0 && !_wings)
        {
            // 开着时再往下：轮到下一张
            if (_cardId is not null && _down >= 24)
            {
                _gestureDone = true;
                RotateCard(1);
            }

            return;
        }

        if (_down < 0 && _wings)
        {
            return;
        }

        if (!_notch || Motion.Reduced)
        {
            if (Math.Abs(_down) >= 24)
            {
                _gestureDone = true;
                if (_down > 0)
                {
                    OpenFromRest(fromNotch: true);
                }
                else
                {
                    Dismiss();
                }
            }

            return;
        }

        BeginPull(opens: _down > 0);
    }

    private void BeginPull(bool opens)
    {
        var from = _form;
        if (opens)
        {
            if (!OpenFromRest(fromNotch: true, press: false))
            {
                _gestureDone = true;
                return;
            }

            _pull = (from, _form, true);
        }
        else
        {
            _pull = (from, RestForm(), false);
        }

        _hideTimer.Stop();
        _dip?.Stop();
        Slide(_content, 0, 0, null);
        SetHitArea(whole: true);
        _settle.Stop();
        Pull();
    }

    /// <summary>收起以后会是的形体：两边还挂着东西、空闲也露着就是那个，不然是顶边一条线。</summary>
    private Form RestForm()
    {
        var top = _pin is null ? TopVisible() : null;
        if (top is null && !WantsIdle)
        {
            return Tucked();
        }

        var width = IslandRules.NotchWidth + (top is null ? 0 : 2 * IslandRules.Wing);
        return new Form((StageWidth - width) / 2, 0, width, IslandRules.NotchHeight, (top is null ? 8 : 12) * QuadCorner, top is null ? 0 : 10);
    }

    private void Pull()
    {
        if (_pull is not { } pull)
        {
            return;
        }

        var travel = Math.Abs(pull.To.Height - pull.From.Height);
        var amount = travel <= 0 ? 1 : IslandRules.Pulled(pull.Opens ? _down : -_down, travel) / travel;
        Morph(Form.Mix(pull.From, pull.To, amount), null);
        // 内容跟着露 / 藏（mac PullFade：1 − 1.8a、缩 0.1a）
        var away = pull.Opens ? 1 - amount : amount;
        var visual = ElementCompositionPreview.GetElementVisual(_content);
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.CenterPoint = new Vector3((float)(_cardRect.Width / 2), (float)Inset, 0);
        visual.Opacity = (float)Math.Max(0, 1 - 1.8 * away);
        var scale = (float)(1 - 0.1 * away);
        visual.Scale = new Vector3(scale, scale, 1);
        if (amount >= 1)
        {
            EndPull();
            return;
        }

        if (_release is null)
        {
            _release = _window.DispatcherQueue.CreateTimer();
            _release.IsRepeating = false;
            _release.Interval = TimeSpan.FromMilliseconds(ReleaseMs);
            _release.Tick += (_, _) => EndPull();
        }

        _release.Stop();
        _release.Start();
    }

    /// <summary>松手：推过一半或者甩得够快就算，不然弹回去。</summary>
    private void EndPull()
    {
        _release?.Stop();
        if (_pull is not { } pull)
        {
            return;
        }

        _pull = null;
        _gestureDone = true;
        var travel = Math.Abs(pull.To.Height - pull.From.Height);
        var points = Math.Abs(_down);
        var seconds = Math.Max(0.03, (_gestureAt - _gestureStart) / 1000.0);
        if (IslandRules.Commits(IslandRules.Pulled(points, travel), travel, points / seconds) == pull.Opens)
        {
            // 停在开着的样子（拉开了，或者没推够）
            var spring = MotionCurves.Of(pull.Opens ? MotionCurve.Island : MotionCurve.Pop)!.Value;
            Morph(_form, spring);
            Settled(spring);
            if (!_hovered && _pin is null)
            {
                StartHideTimer(1500);
            }
        }
        else
        {
            _pulledAway = true;
            if (pull.Opens)
            {
                Hide();
            }
            else
            {
                Dismiss();
            }

            _pulledAway = false;
        }

        void Settled(SpringSpec spring)
        {
            var visual = ElementCompositionPreview.GetElementVisual(_content);
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, Vector3.One, new SpringSpec(0.2, 0)));
            visual.StartAnimation("Opacity", Motion.CurveTo(visual.Compositor, 1f, new SpringSpec(0.2, 0)));
            Settle(spring.SettleSeconds);
        }
    }

    /// <summary>左右滑切歌（一次手势一首；那一张开着时不认）：两边露着时形体往一侧伸出去 24 再弹回来，伸出去那一截里一个箭头；
    /// 播放卡片开着、系统关了动画效果时不伸，箭头闪在封面上（mac swipeTrack）。</summary>
    private void Skip(bool next)
    {
        _gestureDone = true;
        var media = (_wings ? FindVisible(_wingsId) : FindVisible(_cardId))?.Media ??
                    (_wings ? VisibleActivities().FirstOrDefault(activity => activity.Media is not null)?.Media : null);
        if (media is null || (next ? !media.Snapshot.CanNext : !media.Snapshot.CanPrevious))
        {
            return;
        }

        media.Send(next ? MediaCommand.Next : MediaCommand.Previous);
        Log.Info($"island.skip next={next}");
        if (!_onScreen)
        {
            return;
        }

        if (!_wings || Motion.Reduced)
        {
            (_wings ? _wingCover : _mediaCover).Flash(next ? NextGlyph : PreviousGlyph);
            return;
        }

        const double reach = 24;
        Morph(_form with { X = _form.X - (next ? 0 : reach), Width = _form.Width + reach }, new SpringSpec(0.12, 0));
        _skipArrow ??= new FontIcon
        {
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(White(230)),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
        };
        if (_skipArrow.Parent is null)
        {
            _cardHost.Children.Add(_skipArrow);
        }

        _skipArrow.Glyph = next ? Glyphs.ChevronRight : Glyphs.ChevronLeft;
        _skipArrow.Margin = new Thickness(next ? _form.X + _form.Width + 5 : _form.X - reach + 7, _form.Y + Math.Min(_form.Height, IslandRules.NotchHeight) / 2 - 6, 0, 0);
        Motion.FadeIn(_skipArrow, 0.08);
        Settle(0.7);
        if (_skipBack is null)
        {
            _skipBack = _window.DispatcherQueue.CreateTimer();
            _skipBack.IsRepeating = false;
            _skipBack.Interval = TimeSpan.FromSeconds(0.24);
            _skipBack.Tick += (_, _) =>
            {
                Motion.Fade(_skipArrow, 0, 0.12);
                if (_onScreen)
                {
                    Morph(_form, MotionCurves.Of(MotionCurve.Pop));
                }
            };
        }

        _skipBack.Stop();
        _skipBack.Start();
    }

    private FontIcon? _skipArrow;
    private DispatcherQueueTimer? _skipBack;

    /// <summary>系统设置 › 触控板 › 滚动方向改成「手指往下、内容往上」。</summary>
    private static bool TouchpadReversed()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad");
            return key?.GetValue("ScrollDirection") is int value && value != 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    // ---- 点

    /// <summary>
    /// 收着时点了、往下滑了：两边挂着东西就开最要紧的那张卡片，没有就开那一张。点在刘海上（fromNotch）的、「点刘海打开」关着时不管，
    /// 两边挂着的照常。返回开没开。
    /// </summary>
    private bool OpenFromRest(bool fromNotch, bool press = true)
    {
        var activity = _glance ? FindVisible(_wingsId) : TopVisible();
        if ((fromNotch || activity is null) && !_glance && !SettingsService.Current.IslandNotchClicks)
        {
            return false;
        }

        if (press)
        {
            // 点到岛本身：整座缩一下再弹回（mac Press，tapped 时 presses += 1）
            PressStage();
        }

        if (activity is not null)
        {
            ExpandActivity(activity, curve: MotionCurve.Island);
        }
        else
        {
            OpenBoard(summoned: false, MotionCurve.Island);
        }

        return true;
    }

    /// <summary>指针（舞台坐标）在刘海上：收着时是中间那一段，开着时是刘海那一条。胶囊形态空着的那颗整个都算。</summary>
    private bool OnNotch(Windows.Foundation.Point point)
        => _wings
            ? _wingsId is null || (_notch && Math.Abs(point.X - StageWidth / 2) <= IslandRules.NotchWidth / 2 && point.Y <= IslandRules.NotchHeight + IslandRules.PeekDrop)
            : _notch && point.Y <= IslandRules.NotchHeight;

    /// <summary>开着时点刘海（mac notchClick）：那一张收起，卡片轮到下一张，别的提示不管。刚换过内容的不算（免得一下点两次）。</summary>
    private void TapNotch()
    {
        var face = _cardId is null ? IslandFace.Notice : _cardId == ShelfId ? IslandFace.Board : IslandFace.Card;
        if (!SettingsService.Current.IslandNotchClicks || Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        switch (IslandRules.Click(face, isDoubleClick: false))
        {
            case IslandStep.Close:
                Hide();
                break;
            case IslandStep.Turn:
                RotateCard(1);
                break;
        }
    }

    /// <summary>轮到下一张（mac rotate）：活动从要紧到不要紧，轮完是那一张。</summary>
    private void RotateCard(int step)
    {
        if (_cardId is null || Environment.TickCount64 - _turnedAt < TurnGuardMs)
        {
            return;
        }

        var visible = VisibleActivities();
        var next = IslandRules.Turn(visible.Select(activity => activity.Slot), _cardId == ShelfId ? IslandRules.Board : _cardId, step);
        if (next == IslandRules.Board)
        {
            OpenBoard(summoned: false);
        }
        else if (visible.FirstOrDefault(activity => activity.Id == next) is { } activity)
        {
            ExpandActivity(activity);
        }
    }

    // ---- 一瞥：换歌时两边底下垂一行歌名，约两秒（mac glance）

    private bool _glance;
    private string? _glanceKey;
    private DispatcherQueueTimer? _glanceTimer;
    private TextBlock _glanceTitle = null!;
    private TextBlock _glanceArtist = null!;
    private StackPanel _glanceRow = null!;

    private void BuildGlance()
    {
        _glanceTitle = new TextBlock
        {
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(White(242)),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 130,
        };
        _glanceArtist = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(White(140)), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 70 };
        _glanceRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Height = 18,
            Margin = new Thickness(14, 3, 14, 11),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _glanceRow.Children.Add(new FontIcon { Glyph = MusicGlyph, FontSize = 10, Foreground = new SolidColorBrush(White(140)) });
        _glanceRow.Children.Add(_glanceTitle);
        _glanceRow.Children.Add(_glanceArtist);
    }

    /// <summary>正在播放换了一首：它正露在两边、没停在上面时垂一行（不念、不进最近的提示）。第一次露面不算换歌。</summary>
    private void Glance(CapsuleActivity? activity)
    {
        var key = GlanceKey(activity);
        var changed = key is not null && _glanceKey is not null && key != _glanceKey;
        _glanceKey = key ?? _glanceKey;
        if (activity?.Media is null)
        {
            EndGlance();
            return;
        }

        if (!changed || !_notch || !_onScreen || _peeking || _fullScreenHidden)
        {
            return;
        }

        _glanceTitle.Text = activity.Title;
        _glanceArtist.Text = activity.Media.Snapshot.Artist is { Length: > 0 } artist ? "· " + artist : string.Empty;
        _glanceRow.Visibility = Visibility.Visible;
        _glance = true;
        Motion.FadeIn(_glanceRow, 0.2, ContentDelayMs);
        if (_glanceTimer is null)
        {
            _glanceTimer = _window.DispatcherQueue.CreateTimer();
            _glanceTimer.IsRepeating = false;
            _glanceTimer.Interval = TimeSpan.FromSeconds(IslandRules.GlanceSeconds);
            _glanceTimer.Tick += (_, _) =>
            {
                if (EndGlance() && _wings)
                {
                    Place(expanded: false, curve: MotionCurve.Retract);
                }
            };
        }

        _glanceTimer.Stop();
        _glanceTimer.Start();
    }

    private static string? GlanceKey(CapsuleActivity? activity)
        => activity?.Media is { } media ? $"{activity.Title}\n{media.Snapshot.Artist}" : null;

    private bool EndGlance()
    {
        if (!_glance)
        {
            return false;
        }

        _glance = false;
        _glanceTimer?.Stop();
        _glanceRow.Visibility = Visibility.Collapsed;
        return true;
    }
}
