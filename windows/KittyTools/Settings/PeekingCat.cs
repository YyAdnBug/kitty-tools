// 设置里的探头猫（PLAN-v38 块 6，照 mac Settings/Illustration.swift 的 PeekingCat，mac 2026-12-09 设置焕新 A6）：和 App 图标是同一只，
// 趴在界面上某样东西的上沿往下看——空列表时趴在分组框上、引导第一屏趴在大键帽上、第二屏趴在快捷键卡片的右上角。调用方把它摆到框沿上：
// 猫顶到框沿的高度是 EdgeFor(width)，框沿以下那一小截是爪子。
// 图是 9 层同一块画布（664 × 498，框沿在 460）的透明 PNG（Resources/PeekCat/，在 Mac 上用 tools/peek-cat.swift 从 mac 的分层 PDF 渲出来），
// 每层一个同样大小的 Image 叠在一起，正好对齐。
// 会动（同 mac：弹簧 + 预备动作 + 跟随动作）：
//   探头：第一次进树时头从框沿下面冒上来（晚 0.12 s，带一点回弹），爪子晚一拍搭上框沿、落下时轻轻压一下，耳朵再晚一拍晃一下
//   眨眼：闭 0.06 s、停 0.04 s、睁 0.12 s，间隔 2.8–5.5 s 随机，两成连眨、两成半顺带抖耳；开心（引导里眯着眼）时不眨、偶尔抖耳
//   LookAt：指针在框里时瞳孔跟手（横 12、竖 8，画布单位），头慢半拍横移 6、绕脖子转 2°；指针出了框回正
//   点一下：头缩下去 30 再弹回来，耳朵抖一下，眨一下眼
//   Nod（引导里打上一个勾）：绕脖子 7° → −2.5° → 0，耳朵跟着晃
//   Cheer（引导第一屏按过之后）：好奇的眼睛换成眯着的（PLAN-v54，mac mood 换成 happy）
// 开销：只动几层手递 visual 的位移 / 缩放 / 旋转 / 透明度（合成器里跑），不逐帧重画；一直有的只有眨眼的计时，卸载时停、再进树时起。
// 系统关了动画效果（Motion.Reduced）时全不动，直接是趴好的样子。装饰，读屏不读。
// still（PLAN-v47，mac 界面做减法 C2）：面板里「这里还没有东西」的空状态也是它，静静趴在底边（Ui/EmptyState.WithCat）——不冒头、不眨眼、
// 点不动、不起计时。
using System.Globalization;
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace KittyTools;

internal sealed class PeekingCat
{
    // 画布 664 × 498（mac brand-icons.swift 的 peekBox），框沿在 460；下面的长度都是画布单位
    private const double CanvasWidth = 664;
    private const double CanvasHeight = 498;
    private const double EdgeLine = 460;

    /// <summary>点一下时头缩下去多少、爪子搭上来之前低多少（画布单位）</summary>
    private const float Duck = 30;
    private const float Reach = 18;

    // mac Style.Curve.catRise / catGrip / catLook 和 Style.Motion.track（interactiveSpring 的默认值）
    private static readonly SpringSpec CatRise = new(0.5, 0.22);
    private static readonly SpringSpec CatGrip = new(0.3, 0.18);
    private static readonly SpringSpec CatLook = new(0.6, 0);
    private static readonly SpringSpec Track = new(0.15, 0.14);

    private readonly double _width;
    private readonly double _height;
    /// <summary>画布单位换成 DIP</summary>
    private readonly float _scale;
    private bool _happy;
    /// <summary>只静静趴着，什么都不动（面板的空状态：干活的地方不抢眼）</summary>
    private readonly bool _still;
    /// <summary>头组：冒上来 / 缩下去（Translation 的 Y）、点头（绕脖子转）</summary>
    private readonly Grid _rise;
    /// <summary>头组里面一层：偏向指针（Translation 的 X、绕脖子转）；和 _rise 分开，两种动画才不互相打断</summary>
    private readonly Grid _lean;
    private readonly Image _earLeft;
    private readonly Image _earRight;
    /// <summary>眼白 + 瞳孔一组（眨眼按眼睛中线缩放）；开心时没有</summary>
    private readonly Grid? _eyes;
    private readonly Image? _pupils;
    private readonly Grid _paws;
    private readonly Image _rimHead;
    private readonly Image _rimPaws;
    private readonly DispatcherQueue _queue;
    private readonly DispatcherQueueTimer _blink;
    /// <summary>排着的「晚一拍再做」：留着引用直到走完，免得半路被回收</summary>
    private readonly HashSet<DispatcherQueueTimer> _later = new();
    /// <summary>第一次进树了（锚点设好、探过头了）</summary>
    private bool _ready;
    private Vector2 _look;

    public PeekingCat(double width, bool happy = false, bool still = false)
    {
        _width = width;
        _height = HeightFor(width);
        _scale = (float)(width / CanvasWidth);
        _happy = happy;
        _still = still;

        _rimHead = Layer("RimHead");
        _earLeft = Layer("EarLeft");
        _earRight = Layer("EarRight");
        _lean = Box(_rimHead, _earLeft, _earRight, Layer("Head"));
        if (happy)
        {
            _lean.Children.Add(Layer("Happy"));
        }
        else
        {
            _pupils = Layer("Pupils");
            _eyes = Box(Layer("Eyes"), _pupils);
            _lean.Children.Add(_eyes);
        }

        _rise = Box(_lean);
        // 头在框后面：只裁框沿以下；上面多留一整个高度、左右各多两成，耳朵转起来、点头时耳尖不被裁（同 mac 的 mask）
        var head = Box(_rise);
        head.Clip = new RectangleGeometry { Rect = new Rect(-width * 0.2, -_height, width * 1.4, EdgeFor(width) + _height) };

        _rimPaws = Layer("RimPaws");
        _paws = Box(_rimPaws, Layer("Paws"));

        var root = Box(head, _paws);
        // 整块都点得到（mac contentShape(.rect)）；静静趴着的那种点不动、不挡底下的
        root.Background = still ? null : new SolidColorBrush(Colors.Transparent);
        root.IsHitTestVisible = !still;
        AutomationProperties.SetAccessibilityView(root, AccessibilityView.Raw);
        View = root;
        ApplyRim();

        _queue = DispatcherQueue.GetForCurrentThread();
        _blink = _queue.CreateTimer();
        _blink.IsRepeating = false;
        _blink.Tick += (_, _) => Safely(BlinkTick);
        // 卸载时停眨眼的计时；窗口在后台、藏着、锁屏时计时照排、到点不眨（Animates）。
        root.Loaded += (_, _) => Safely(OnLoaded);
        root.Unloaded += (_, _) => _blink.Stop();
        root.ActualThemeChanged += (_, _) => ApplyRim();
        if (!still)
        {
            root.Tapped += (_, _) => Safely(Poke);
        }
    }

    /// <summary>
    /// 现在能不能动（mac animates = !reduceMotion && appearsActive，眨眼另看窗口看不看得见、屏幕醒没醒）：设置窗把自己的
    /// 「在前台、显示着、没锁屏」交进来；不能动时探头、眨眼、跟指针、点一下、点头都不做，摆成趴好的样子。
    /// </summary>
    public static Func<bool>? Active { get; set; }

    private static bool Animates => !Motion.Reduced && (Active?.Invoke() ?? true);

    /// <summary>width × HeightFor(width) 的一块</summary>
    public FrameworkElement View { get; }

    public static double HeightFor(double width) => width * CanvasHeight / CanvasWidth;

    /// <summary>框沿那条线离顶多高</summary>
    public static double EdgeFor(double width) => width * EdgeLine / CanvasWidth;

    /// <summary>点一下头（引导里打上一个勾）：往下点、回弹一点、停稳，耳朵跟着晃</summary>
    public void Nod() => Safely(() =>
    {
        if (!Animates || !_ready)
        {
            return;
        }

        var head = VisualOf(_rise);
        head.StartAnimation("RotationAngleInDegrees", Keys(head.Compositor, (0.14, 7f), (0.32, -2.5f), (0.58, 0f)));
        Twitch();
    });

    /// <summary>
    /// 换成开心的眼睛（mac mood 从 curious 换成 happy）：之后不眨眼、偶尔抖耳。眯着的那一层图读好了才把原来的眼睛藏起来，中间不会没有眼睛。
    /// </summary>
    public void Cheer()
    {
        if (_happy || _eyes is not { } eyes)
        {
            return;
        }

        _happy = true;
        var smile = Layer("Happy");
        smile.ImageOpened += (_, _) => eyes.Visibility = Visibility.Collapsed;
        _lean.Children.Add(smile);
    }

    /// <summary>指针相对猫眼睛的位置（−1…1）；null = 不在框里，回正。眼睛跟手、头慢半拍（眼睛先到、头后到，看着像在看）</summary>
    public void LookAt(Point? gaze) => Safely(() =>
    {
        if (!Animates || !_ready)
        {
            return;
        }

        var look = gaze is { } point
            ? new Vector2((float)Math.Clamp(point.X, -1, 1), (float)Math.Clamp(point.Y, -1, 1))
            : Vector2.Zero;
        if (look == _look)
        {
            return;
        }

        _look = look;
        var lean = Movable(_lean);
        lean.StartAnimation("Translation", Motion.CurveTo(lean.Compositor, new Vector3(look.X * 6 * _scale, 0, 0), CatLook));
        lean.StartAnimation("RotationAngleInDegrees", SpringTo(lean.Compositor, look.X * 2, CatLook));
        if (_pupils is not null)
        {
            var pupils = Movable(_pupils);
            pupils.StartAnimation(
                "Translation", Motion.CurveTo(pupils.Compositor, new Vector3(look.X * 12 * _scale, look.Y * 8 * _scale, 0), Track));
        }
    });

    private void OnLoaded()
    {
        ApplyRim();
        if (_still)
        {
            return;
        }

        if (!_ready)
        {
            _ready = true;
            Pivots();
            PeekIn();
        }

        ScheduleBlink();
    }

    /// <summary>各层转 / 缩放绕的点（mac 的 neck、eyeLine、耳根，爪子是底边正中）</summary>
    private void Pivots()
    {
        var neck = Anchor(512, 630);
        VisualOf(_rise).CenterPoint = neck;
        VisualOf(_lean).CenterPoint = neck;
        VisualOf(_earLeft).CenterPoint = Anchor(400, 380);
        VisualOf(_earRight).CenterPoint = Anchor(624, 380);
        if (_eyes is not null)
        {
            VisualOf(_eyes).CenterPoint = Anchor(512, 505);
        }

        VisualOf(_paws).CenterPoint = new Vector3((float)_width / 2, (float)_height, 0);
    }

    /// <summary>探头：头晚 0.12 s 从框沿下面冒上来（catRise，带回弹），爪子再晚 0.17 s 搭上（catGrip：从低 18、压扁到 0.85 弹回），耳朵再晚 0.12 s 晃</summary>
    private void PeekIn()
    {
        if (!Animates)
        {
            return;
        }

        var head = Movable(_rise);
        var compositor = head.Compositor;
        head.Properties.InsertVector3("Translation", new Vector3(0, (float)_height, 0));
        head.StartAnimation("Translation", Delay(Motion.CurveTo(compositor, Vector3.Zero, CatRise), 120));

        var paws = Movable(_paws);
        paws.Opacity = 0f;
        paws.Scale = new Vector3(1, 0.85f, 1);
        paws.Properties.InsertVector3("Translation", new Vector3(0, Reach * _scale, 0));
        paws.StartAnimation("Translation", Delay(Motion.CurveTo(compositor, Vector3.Zero, CatGrip), 290));
        paws.StartAnimation("Scale", Delay(Motion.CurveTo(compositor, Vector3.One, CatGrip), 290));
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 1f);
        fade.Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
        paws.StartAnimation("Opacity", Delay(fade, 290));
        Twitch(410);
    }

    /// <summary>点一下：头往下一缩（预备，snap）、0.11 s 后弹回来（catRise），耳朵抖一下，再过 0.14 s 眨一下眼</summary>
    private void Poke()
    {
        if (!Animates || !_ready)
        {
            return;
        }

        var head = Movable(_rise);
        var snap = MotionCurves.Of(MotionCurve.Snap).GetValueOrDefault();
        head.StartAnimation("Translation", Motion.CurveTo(head.Compositor, new Vector3(0, Duck * _scale, 0), snap));
        After(110, () =>
        {
            head.StartAnimation("Translation", Motion.CurveTo(head.Compositor, Vector3.Zero, CatRise));
            Twitch();
            After(140, Blink);
        });
    }

    /// <summary>眨眼：眼白 + 瞳孔按眼睛中线压到 0.08 再张开——闭得快（0.06 s）、停 0.04 s、睁得慢（0.12 s）</summary>
    private void Blink()
    {
        if (_eyes is null || Motion.Reduced)
        {
            return;
        }

        var eyes = VisualOf(_eyes);
        var compositor = eyes.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f));
        var shut = new Vector3(1, 0.08f, 1);
        var lid = compositor.CreateVector3KeyFrameAnimation();
        lid.InsertKeyFrame(0f, Vector3.One);
        lid.InsertKeyFrame(0.06f / 0.22f, shut, ease);
        lid.InsertKeyFrame(0.10f / 0.22f, shut);
        lid.InsertKeyFrame(1f, Vector3.One, ease);
        lid.Duration = TimeSpan.FromSeconds(0.22);
        eyes.StartAnimation("Scale", lid);
    }

    /// <summary>抖耳朵（跟随动作）：右耳比左耳晚 0.04 s，两只往相反方向转</summary>
    private void Twitch(int delayMs = 0)
    {
        if (Motion.Reduced)
        {
            return;
        }

        Turn(_earLeft, delayMs, (0.07, 11f), (0.19, -5f), (0.41, 0f));
        Turn(_earRight, delayMs, (0.04, 0f), (0.11, -11f), (0.23, 5f), (0.45, 0f));
    }

    private static void Turn(UIElement element, int delayMs, params (double At, float Value)[] frames)
    {
        var visual = VisualOf(element);
        visual.StartAnimation("RotationAngleInDegrees", Delay(Keys(visual.Compositor, frames), delayMs));
    }

    private void BlinkTick()
    {
        // 看不见、设置窗在后台、锁着屏时这一下不眨（mac WindowVisibility + ScreenWake + appearsActive），计时照排
        if (Animates)
        {
            if (_happy)
            {
                // 眯着眼时不眨，只偶尔抖一下耳朵
                if (Random.Shared.NextDouble() < 0.4)
                {
                    Twitch();
                }
            }
            else
            {
                Blink();
                if (Random.Shared.NextDouble() < 0.2)
                {
                    After(260, Blink);
                }

                if (Random.Shared.NextDouble() < 0.25)
                {
                    Twitch();
                }
            }
        }

        ScheduleBlink();
    }

    private void ScheduleBlink()
    {
        if (Motion.Reduced)
        {
            return;
        }

        _blink.Interval = TimeSpan.FromMilliseconds(Random.Shared.Next(2800, 5501));
        _blink.Start();
    }

    /// <summary>晚 ms 毫秒再做（mac 的 Task.sleep 接着改状态）</summary>
    private void After(int ms, Action action)
    {
        var timer = _queue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(ms);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _later.Remove(timer);
            Safely(action);
        };
        _later.Add(timer);
        timer.Start();
    }

    /// <summary>深色外观时头和爪子外面多一圈描边（深色底上看得出轮廓，同 mac）</summary>
    private void ApplyRim()
    {
        var rim = Theme.EffectiveTheme == ElementTheme.Dark ? Visibility.Visible : Visibility.Collapsed;
        _rimHead.Visibility = rim;
        _rimPaws.Visibility = rim;
    }

    /// <summary>mac 的 anchor(x, y)：设计坐标里的点（画布原点在设计坐标的 (180, 170)）换成元素里的 DIP</summary>
    private Vector3 Anchor(double x, double y)
        => new((float)((x - 180) / CanvasWidth * _width), (float)((y - 170) / CanvasHeight * _height), 0);

    /// <summary>一层图。读屏跳过：外面那块标了 Raw 不往下传，图自己有读屏对象，不标的话会一张张念「图像」。</summary>
    private Image Layer(string name)
    {
        var layer = new Image
        {
            Source = new BitmapImage(new Uri($"ms-appx:///Resources/PeekCat/{name}.png")),
            Width = _width,
            Height = _height,
            Stretch = Stretch.Fill,
        };
        AutomationProperties.SetAccessibilityView(layer, AccessibilityView.Raw);
        return layer;
    }

    /// <summary>和画布一样大的一层，里面的东西叠在一起</summary>
    private Grid Box(params UIElement[] children)
    {
        var grid = new Grid { Width = _width, Height = _height };
        foreach (var child in children)
        {
            grid.Children.Add(child);
        }

        return grid;
    }

    private static Visual VisualOf(UIElement element) => ElementCompositionPreview.GetElementVisual(element);

    /// <summary>要动 Translation 的先打开它（同 Motion.EnableTranslation：不开的话 StartAnimation 抛 ArgumentException）</summary>
    private static Visual Movable(UIElement element)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        return VisualOf(element);
    }

    private static T Delay<T>(T animation, int ms)
        where T : KeyFrameAnimation
    {
        if (ms > 0)
        {
            animation.DelayTime = TimeSpan.FromMilliseconds(ms);
        }

        return animation;
    }

    /// <summary>
    /// mac 的 KeyframeTrack：从 0 起，依次在第 At 秒到 Value。
    /// ponytail: mac 的 Cubic / Spring 关键帧一律用同一条缓出贝塞尔近似，这几下都不到 0.6 s、看不出差别；要更像就按段换曲线。
    /// </summary>
    private static ScalarKeyFrameAnimation Keys(Compositor compositor, params (double At, float Value)[] frames)
    {
        var total = frames[^1].At;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.25f, 0.1f), new Vector2(0.25f, 1f));
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 0f);
        foreach (var (at, value) in frames)
        {
            animation.InsertKeyFrame((float)(at / total), value, ease);
        }

        animation.Duration = TimeSpan.FromSeconds(total);
        return animation;
    }

    /// <summary>标量版的 Motion.CurveTo（它只有向量版；同 NoteMotion.Fill 的采样）：被打断时从现在的角度接着走</summary>
    private static ScalarKeyFrameAnimation SpringTo(Compositor compositor, float target, SpringSpec spec)
    {
        const int steps = 24;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.SetScalarParameter("target", target);
        animation.Duration = spec.Period;
        var linear = compositor.CreateLinearEasingFunction();
        for (var step = 1; step <= steps; step++)
        {
            var t = step / (double)steps;
            var progress = SpringEase.Progress(t, spec.Bounce).ToString("0.####", CultureInfo.InvariantCulture);
            animation.InsertExpressionKeyFrame((float)t, $"this.StartingValue + (target - this.StartingValue) * {progress}", linear);
        }

        return animation;
    }

    private static void Safely(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Log.Warn($"peekcat.failed {ex.GetType().Name}");
        }
    }
}
