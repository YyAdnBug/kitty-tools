// 动效：mac 的几条弹簧在 Windows 上的做法（参数和规则的纯数据在 Core 的 MotionCurves）。
// 位移走 CurveTo：把 Core 的 SpringEase（SwiftUI 那根弹簧的解析解）采样成 Composition 关键帧（合成器里跑，不占主线程）；改宽高这类 XAML 依赖动画
// 用 SpringFrames；窗口的高这种只能逐帧设的用 FrameSpring。动画的时长一律是弹簧停稳的 SettleSeconds，不是 Duration。
// 淡入 easeOut、淡出 easeIn、减弱动画时 easeInOut（mac Style.fadeIn / fadeOut / Curve.reduced），都从 Easing 拿。
// 哪个界面要自己的一种动法：写在自己的 Motion.<块>.cs 里（partial），别往这份里加。
// 读 UISettings.AnimationsEnabled，系统关了动画效果时只留淡入淡出（snap / glide 的入场直接出现，同 mac）。
// 「从小放大」照 mac 逐处定（PLAN-v54，用户 2026-12-22「整个样式和布局都要对齐 macOS」；推翻 0.1.0 的「Windows 版全 App 不要这种效果」）：
// 面板整块照旧只淡入（mac 2026-12-21 起也是）；浮在面板上的小东西——菜单、标签、徽章、键帽、勾——从小放大弹出来，锚在它来的那一边。
// 哪一处从多小、锚在哪、哪条曲线在 reference/mac-0.12/e-calm-ui.md 的 E13，都走 Grow 这一处。便签的在 Notes/NoteMotion（PopFrom）。
// 各界面只用下面四个现成的用法，不要自己拼 Composition：
//   Appear    出现：只淡入。**面板入场都用它**（剪贴板、启动器、翻译浮窗、主界面、快速记一条、App 快捷键、选状态；mac 2026-12-21 起不再下落）
//   Entrance  从它来的那一边出来：透明度 0→1 + 位移（卡片样式从底边升起、对话框从搜索线落下）
//   Grow      小东西从小放大着出来（拿掉时 ShrinkOut；一直在树上、时露时收的用 Toggle，换图标的样子用 SwapGlyph）
//   SlideTo   选中高亮滑动（把一块高亮挪到目标位置）
// 另有 FadeIn / Fade 两个淡变（底栏就地提示），状态屏专用的 Emerge（标题逐字）、Zoom（选状态的卡片放大），轻提示收起的 Exit。
using System.Globalization;
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace KittyTools;

internal static partial class Motion
{
    private static bool? _animationsEnabled;

    /// <summary>系统「动画效果」开关（辅助功能 › 视觉效果）。</summary>
    public static bool Reduced
    {
        get
        {
            _animationsEnabled ??= ReadAnimationsEnabled();
            return _animationsEnabled == false;
        }
    }

    /// <summary>系统设置改了之后重新读一次（设置窗打开时顺手调）。</summary>
    public static void Refresh() => _animationsEnabled = ReadAnimationsEnabled();

    private static bool ReadAnimationsEnabled()
    {
        // 自检档里 KITTY_REDUCED_MOTION=1 当作系统关了动画效果（HANDTEST 811 之类，不用去改系统设置）。
        if (Paths.IsTestProfile && Environment.GetEnvironmentVariable("KITTY_REDUCED_MOTION") == "1")
        {
            return false;
        }

        try
        {
            return new UISettings().AnimationsEnabled;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// 入场：透明度 0→1（0.12 s）+ 内容下落 6 px（glide 弹簧）。rise 是起点的竖直偏移：默认 −6 往下落，
    /// 截图工具栏在选区上方时传 6 往上升（从靠选区那条边长出来）。slide 是起点的水平偏移（主界面贴着左 / 右边的任务栏时从那边滑进来）。
    /// 系统关了动画效果（PLAN-v45 复查 C 1.5，同 mac Motion.animation(reduced:)）：snap / glide（默认）/ instant 直接出现——透明度、位移当场设到终点
    /// （调用方事先藏成透明的也一起放出来，Notice 露面前就是先淡到 0 的）；pop / settle / island 这些只留 0.2 s 的淡入。
    /// </summary>
    /// <param name="spring">不用七条里现成的那条时自己给（剪贴板、启动器入场是 settle 带 0.12 的回弹，同 mac OverlayPanel.animateIn）；
    /// 系统关了动画照旧只淡入。</param>
    public static void Entrance(
        FrameworkElement element, MotionCurve curve = MotionCurve.Glide, float rise = -6, float slide = 0, SpringSpec? spring = null)
        => WhenReady(element, visual =>
        {
            var compositor = visual.Compositor;
            if (Reduced)
            {
                visual.StopAnimation("Opacity");
                visual.Opacity = 1f;
                // 上一次没减弱时留下的位移（收起时走了一截）放回 0；同一个元素没减弱时本来也要打开它
                EnableTranslation(element);
                visual.StopAnimation("Translation");
                visual.Properties.InsertVector3("Translation", Vector3.Zero);
                if (MotionCurves.RunsWhenReduced(curve))
                {
                    visual.Opacity = 0f;
                    StartFade(visual, 1f, MotionCurves.ReducedFadeSeconds);
                }

                return;
            }

            visual.Opacity = 0f;
            StartFade(visual, 1f, MotionCurves.FadeInSeconds);

            if (MotionCurves.Effective(curve, Reduced) is not { } effective)
            {
                return;
            }

            EnableTranslation(element);
            visual.Properties.InsertVector3("Translation", new Vector3(slide, rise, 0));
            visual.StartAnimation("Translation", CurveTo(compositor, Vector3.Zero, spring ?? effective));
        });

    /// <summary>
    /// 挤压弹开（设置 › 通用 › 动效「呼出面板时挤压弹开」，同 mac OverlayPanel.squeezeIn）：从 0.9 宽 × 0.75 高（顶边不动、左右居中）
    /// 按 island 弹开、略冲过头再回来，同时淡入；系统关了动画效果时只淡入（同 Entrance 的减弱）。
    /// ponytail: mac 是整扇窗口逐帧改尺寸；Windows 的窗口外框和阴影是 DWM 画的、跟不上，这里只缩放里面的内容，
    /// 头几帧内容四周露出窗口底色。手感不好就照 mac 默认关着。
    /// </summary>
    public static void SqueezeIn(FrameworkElement element)
    {
        if (Reduced)
        {
            Entrance(element);
            return;
        }

        WhenReady(element, visual =>
        {
            var spring = MotionCurves.Effective(MotionCurve.Island, Reduced);
            if (spring is null)
            {
                return;
            }

            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), 0, 0);
            visual.Scale = new Vector3(0.9f, 0.75f, 1);
            visual.StartAnimation("Scale", CurveTo(visual.Compositor, Vector3.One, spring.Value));
            visual.Opacity = 0f;
            StartFade(visual, 1f, MotionCurves.FadeInSeconds);
        });
    }

    /// <summary>
    /// 状态屏标题的一个字浮现（R107，mac GlyphEmerge）：晚 delay 秒开始，span 秒内透明度 0→1、从往下 rise 回到原位、从放大 scale 收到 1
    /// （绕 center，元素自己的坐标），三次方缓出（同 StatusEntrance.Glyph）；开始之前一直停在起点（透明）。
    /// 调用方只在动画开着、没减弱动态效果时用。mac 还有模糊 8 → 0：WinUI 要每个字一张离屏表面 + 效果画刷，这里用放大一点代替。
    /// </summary>
    public static void Emerge(FrameworkElement element, double delay, double span, float rise, float scale, Vector2 center)
        => WhenReady(element, visual =>
        {
            var compositor = visual.Compositor;
            // 三次方缓出：1 − (1 − t)³ 的贝塞尔近似
            var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.33f, 1f), new Vector2(0.68f, 1f));
            var duration = TimeSpan.FromSeconds(Math.Max(0.001, span));
            var wait = TimeSpan.FromSeconds(Math.Max(0, delay));
            EnableTranslation(element);
            visual.CenterPoint = new Vector3(center, 0);
            visual.Opacity = 0f;
            visual.Scale = new Vector3(scale, scale, 1);
            visual.Properties.InsertVector3("Translation", new Vector3(0, rise, 0));

            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 0f);
            fade.InsertKeyFrame(1f, 1f, ease);
            var lift = compositor.CreateVector3KeyFrameAnimation();
            lift.InsertKeyFrame(0f, new Vector3(0, rise, 0));
            lift.InsertKeyFrame(1f, Vector3.Zero, ease);
            var settle = compositor.CreateVector3KeyFrameAnimation();
            settle.InsertKeyFrame(0f, new Vector3(scale, scale, 1));
            settle.InsertKeyFrame(1f, Vector3.One, ease);
            foreach (var animation in new KeyFrameAnimation[] { fade, lift, settle })
            {
                animation.Duration = duration;
                animation.DelayTime = wait;
                animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            }

            visual.StartAnimation("Opacity", fade);
            visual.StartAnimation("Translation", lift);
            visual.StartAnimation("Scale", settle);
        });

    /// <summary>
    /// 放大到 scale / 回到 1（选状态的面板里选中的那张卡片，R107，mac selectedScale 1.04 + snap）：绕元素中心，snap 曲线；
    /// 减弱动态效果、Instant 时直接设。被打断时从当前值接着走（CurveTo）。
    /// </summary>
    public static void Zoom(FrameworkElement element, float scale, MotionCurve curve = MotionCurve.Snap)
        => WhenReady(element, visual =>
        {
            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
            var target = new Vector3(scale, scale, 1);
            var spring = MotionCurves.Effective(curve, Reduced);
            if (spring is null)
            {
                visual.StopAnimation("Scale");
                visual.Scale = target;
                return;
            }

            visual.StartAnimation("Scale", CurveTo(visual.Compositor, target, spring.Value));
        });

    /// <summary>
    /// 退场（轻提示收起，2026-12-08）：透明度 →0，同时往 drop 方向走一截（缓入，越走越快），都是 seconds 秒；系统关了动画效果时只淡出。
    /// 停在终点（透明），下次用 Entrance 重新入场。
    /// </summary>
    public static void Exit(FrameworkElement element, float drop, double seconds)
        => WhenReady(element, visual =>
        {
            StartFade(visual, 0f, seconds);
            if (Reduced)
            {
                return;
            }

            EnableTranslation(element);
            var compositor = visual.Compositor;
            var move = compositor.CreateVector3KeyFrameAnimation();
            move.InsertKeyFrame(1f, new Vector3(0, drop, 0), compositor.CreateCubicBezierEasingFunction(new Vector2(0.5f, 0f), new Vector2(1f, 1f)));
            move.Duration = TimeSpan.FromSeconds(Math.Max(0.001, seconds));
            visual.StartAnimation("Translation", move);
        });

    /// <summary>
    /// 从小放大着出来（PLAN-v54，mac 各处的 .scale(x).combined(with: .opacity)）：从 from 倍沿 curve 到原大，锚在 (anchorX, anchorY)
    /// （元素自己的比例，0–1），给了 slide / rise 时另从那么远滑回来；同时淡入 0.12 s（fades 是 false 时不碰透明度：自己在淡的，如呼吸的红点）。
    /// 晚 delayMs 开始，这之前停在起点。spring：不用七条里现成的那条时自己给。系统关了动画效果时只淡入 0.2 s，一起出来的不错开。
    /// </summary>
    public static void Grow(
        FrameworkElement element, float from, MotionCurve curve = MotionCurve.Pop, double anchorX = 0.5, double anchorY = 0.5,
        float slide = 0, float rise = 0, int delayMs = 0, bool fades = true, SpringSpec? spring = null)
    {
        if (fades)
        {
            // 刚放进可视树的先压成透明，免得按原大闪一帧
            try
            {
                ElementCompositionPreview.GetElementVisual(element).Opacity = 0f;
            }
            catch (Exception ex)
            {
                Log.Warn($"motion.failed {ex.GetType().Name}");
                return;
            }
        }

        WhenReady(element, visual =>
        {
            visual.StopAnimation("Scale");
            if ((spring ?? MotionCurves.Of(curve)) is not { } effective || Reduced)
            {
                visual.Scale = Vector3.One;
                if (fades)
                {
                    StartFade(visual, 1f, MotionCurves.ReducedFadeSeconds);
                }

                return;
            }

            var compositor = visual.Compositor;
            var delay = TimeSpan.FromMilliseconds(delayMs);
            Anchor(visual, element, anchorX, anchorY);
            visual.Scale = new Vector3(from, from, 1);
            var grow = CurveTo(compositor, Vector3.One, effective);
            grow.DelayTime = delay;
            visual.StartAnimation("Scale", grow);
            if (slide != 0 || rise != 0)
            {
                EnableTranslation(element);
                visual.Properties.InsertVector3("Translation", new Vector3(slide, rise, 0));
                var move = CurveTo(compositor, Vector3.Zero, effective);
                move.DelayTime = delay;
                visual.StartAnimation("Translation", move);
            }

            if (fades)
            {
                var fade = compositor.CreateScalarKeyFrameAnimation();
                fade.InsertKeyFrame(1f, 1f, Easing(compositor, 1f));
                fade.Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
                fade.DelayTime = delay;
                visual.StartAnimation("Opacity", fade);
            }
        });
    }

    /// <summary>缩放绕着哪一点（元素自己的比例，0–1）；还没排过版的跟着元素的大小走。</summary>
    private static void Anchor(Visual visual, FrameworkElement element, double x, double y)
    {
        if (element.ActualWidth > 0)
        {
            visual.CenterPoint = new Vector3((float)(element.ActualWidth * x), (float)(element.ActualHeight * y), 0);
            return;
        }

        var center = visual.Compositor.CreateExpressionAnimation("Vector3(this.Target.Size.X * x, this.Target.Size.Y * y, 0)");
        center.SetScalarParameter("x", (float)x);
        center.SetScalarParameter("y", (float)y);
        visual.StartAnimation("CenterPoint", center);
    }

    /// <summary>按住 Ctrl 露出来的数字键帽用的曲线（mac Style.Curve.fadeIn，easeOut 0.12 s；每行再错开 15 ms）：给 Grow / ShrinkOut / Toggle 的 spring。</summary>
    public static readonly SpringSpec KeyCap = new(MotionCurves.FadeInSeconds, 0);

    /// <summary>
    /// 一颗时露时收的小东西（mac 的 .transition(.scale(from).combined(with: .opacity))）：露出来 Grow（pop），收起来 ShrinkOut（settle），
    /// 缩完才 Collapsed：旁边的要在它缩着的时候就让位，调用方自己把它占的地方先收掉（翻译浮窗那两枚胶囊）。正在缩走的点不到——
    /// IsHitTestVisible 也是「这会儿该不该在」的记号：反复用同一个 shown 叫不会重来，缩到一半又要露出来时照样接着长。
    /// </summary>
    public static void Toggle(
        FrameworkElement element, bool shown, float from, double anchorX = 0.5, SpringSpec? spring = null, int delayMs = 0)
    {
        if (shown == (element.Visibility == Visibility.Visible && element.IsHitTestVisible))
        {
            return;
        }

        element.IsHitTestVisible = shown;
        if (element.XamlRoot is null)
        {
            // 窗口刚建、还没画过：一开始就在的不播（mac 的过渡也只管后来的变化）
            element.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        if (shown && element.Visibility == Visibility.Visible)
        {
            // 还在缩着：从眼下的样子长回去（Grow 从头来，会先闪没一下）
            WhenReady(element, visual =>
            {
                StartFade(visual, 1f, Reduced ? MotionCurves.ReducedFadeSeconds : MotionCurves.FadeInSeconds);
                if (!Reduced && (spring ?? MotionCurves.Of(MotionCurve.Pop)) is { } back)
                {
                    visual.StartAnimation("Scale", CurveTo(visual.Compositor, Vector3.One, back));
                }
            });
            return;
        }

        if (shown)
        {
            element.Visibility = Visibility.Visible;
            Grow(element, from, anchorX: anchorX, spring: spring, delayMs: delayMs);
            return;
        }

        ShrinkOut(
            element, from,
            () =>
            {
                if (!element.IsHitTestVisible)
                {
                    element.Visibility = Visibility.Collapsed;
                }
            },
            anchorX, spring, delayMs);
    }

    /// <summary>
    /// 图标换个样子（mac contentTransition(.symbolEffect(.replace))：固定、收藏、拷贝换成对勾、勾选）：新的从 0.6 弹出来；
    /// 字形没变时什么都不做，还没进可视树的（刚建）直接换。
    /// </summary>
    public static void SwapGlyph(Microsoft.UI.Xaml.Controls.FontIcon icon, string glyph)
    {
        if (icon.Glyph == glyph)
        {
            return;
        }

        icon.Glyph = glyph;
        if (icon.XamlRoot is not null)
        {
            Grow(icon, 0.6f);
        }
    }

    /// <summary>
    /// 叠在同一处的两样东西里的一样露出来 / 让开（mac 刘海右边的跳动条和播放钮）：透明度 0 ↔ 1、大小 from ↔ 1，snap 曲线，从眼下的样子接着走。
    /// 一直留在布局里，不动 Visibility。moves = false 时当场摆好；系统关了动画效果时只淡、不缩。
    /// </summary>
    public static void Trade(FrameworkElement element, bool shown, float from, bool moves)
        => WhenReady(element, visual =>
        {
            Anchor(visual, element, 0.5, 0.5);
            var small = shown || Reduced ? 1f : from;
            var spring = MotionCurves.Effective(MotionCurve.Snap, false);
            if (!moves || spring is null)
            {
                visual.StopAnimation("Opacity");
                visual.StopAnimation("Scale");
                visual.Opacity = shown ? 1f : 0f;
                visual.Scale = new Vector3(small, small, 1);
                return;
            }

            visual.StartAnimation("Opacity", CurveTo(visual.Compositor, shown ? 1f : 0f, spring.Value));
            visual.StartAnimation("Scale", CurveTo(visual.Compositor, new Vector3(small, small, 1), spring.Value));
        });

    /// <summary>
    /// 做成了弹一下（mac 成功的对勾 symbolEffect(.bounce)）：等它露出来以后绕中心鼓到 1.22、回到 0.95、落回 1，共 0.5 s，只播一次。
    /// 系统关了动画效果时不弹。
    /// </summary>
    public static void Cheer(FrameworkElement element, int delayMs) => Cheer(element, delayMs, 1f);

    /// <summary>图标换个样子、换上的弹一下（mac contentTransition(.symbolEffect(.replace)) + symbolEffect(.bounce)：收藏的星）。</summary>
    public static void SwapCheer(Microsoft.UI.Xaml.Controls.FontIcon icon, string glyph)
    {
        if (icon.Glyph == glyph)
        {
            return;
        }

        icon.Glyph = glyph;
        if (icon.XamlRoot is not null)
        {
            Cheer(icon, 0, 0.6f);
        }
    }

    private static void Cheer(FrameworkElement element, int delayMs, float from)
    {
        if (Reduced)
        {
            return;
        }

        WhenReady(element, visual =>
        {
            Anchor(visual, element, 0.5, 0.5);
            var ease = visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.33f, 0f), new Vector2(0.4f, 1f));
            var pop = visual.Compositor.CreateVector3KeyFrameAnimation();
            pop.InsertKeyFrame(0f, new Vector3(from, from, 1));
            pop.InsertKeyFrame(0.35f, new Vector3(1.22f, 1.22f, 1), ease);
            pop.InsertKeyFrame(0.7f, new Vector3(0.95f, 0.95f, 1), ease);
            pop.InsertKeyFrame(1f, Vector3.One, ease);
            pop.Duration = TimeSpan.FromMilliseconds(500);
            pop.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            visual.StartAnimation("Scale", pop);
        });
    }

    /// <summary>出现：只淡入（面板入场；小东西从小放大是 Grow）。</summary>
    public static void Appear(FrameworkElement element)
        => WhenReady(element, visual =>
        {
            visual.Opacity = 0f;
            StartFade(visual, 1f, MotionCurves.FadeInSeconds);
        });

    /// <summary>
    /// 选中高亮滑动：把一块高亮从当前位置（正在滑的话从滑到的地方）挪到目标位置；
    /// Instant 或减弱动画时直接跳过去，并停掉还在跑的那一段。半路又换目标（连着按方向键、指针扫过一排）时带着眼下的速度接着走，
    /// 不会每换一次顿一下（SwiftUI 弹簧的样子）。
    /// </summary>
    public static void SlideTo(FrameworkElement element, double x, double y, MotionCurve curve = MotionCurve.Glide)
    {
        var slide = Slides.GetValue(element, static _ => new Sliding());
        var mine = ++slide.Turn;
        WhenReady(element, visual =>
        {
            // 等 Loaded 的那一次可能排在后来直接摆的后面：不是最后一次就不算，不然又把它拉回旧位置
            if (slide.Turn != mine)
            {
                return;
            }

            var target = new Vector3((float)x, (float)y, 0);
            EnableTranslation(element);
            var spring = MotionCurves.Effective(curve, Reduced);
            if (spring is null)
            {
                visual.StopAnimation("Translation");
                visual.Properties.InsertVector3("Translation", target);
                slide.X = slide.Y = null;
                return;
            }

            // 合成器不报正在跑的动画走到哪、多快：按上一段用解析解算；没有上一段就是静止在属性里那个值
            var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(slide.Started).TotalSeconds;
            visual.Properties.TryGetVector3("Translation", out var rest);
            slide.X = slide.X?.Turn(spring.Value, x, seconds) ?? new SpringRun(spring.Value, rest.X, x);
            slide.Y = slide.Y?.Turn(spring.Value, y, seconds) ?? new SpringRun(spring.Value, rest.Y, y);
            slide.Started = System.Diagnostics.Stopwatch.GetTimestamp();
            var velocity = new Vector3((float)slide.X.Value.Velocity, (float)slide.Y.Value.Velocity, 0);
            visual.StartAnimation("Translation", CurveTo(visual.Compositor, target, spring.Value, velocity));
        });
    }

    /// <summary>一个元素的 SlideTo：到第几次了、正在走的那一段（横、竖）和它开始的时刻。</summary>
    private sealed class Sliding
    {
        public int Turn;
        public SpringRun? X;
        public SpringRun? Y;
        public long Started;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Sliding> Slides = new();

    /// <summary>
    /// 已经摆到新位置的元素从旧位置滑过来（截图样式托盘换工具，PLAN-v11 C4）：Translation 先设成旧位置减新位置、再沿曲线回到 0。
    /// Instant 或减弱动画时直接停在新位置。
    /// </summary>
    public static void SlideFrom(FrameworkElement element, double dx, double dy, MotionCurve curve)
        => WhenReady(element, visual =>
        {
            EnableTranslation(element);
            var spring = MotionCurves.Effective(curve, Reduced);
            visual.StopAnimation("Translation");
            if (spring is null || (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5))
            {
                visual.Properties.InsertVector3("Translation", Vector3.Zero);
                return;
            }

            visual.Properties.InsertVector3("Translation", new Vector3((float)dx, (float)dy, 0));
            visual.StartAnimation("Translation", CurveTo(visual.Compositor, Vector3.Zero, spring.Value));
        });

    /// <summary>
    /// 宽度从 from 变到 to（截图样式托盘换工具时宽度 settle，C4）：XAML 的依赖动画，走完把 Width 放回自动；keep 时停在 to
    /// （摆在画布上、没有「自动」可回的，PLAN-v44 预览里便签那叠的标签）。减弱动画、差不到半个 DIP 时直接放回自动 / 设成 to。
    /// </summary>
    public static void WidthFrom(FrameworkElement element, double from, double to, MotionCurve curve, bool keep = false)
        => SizeFrom(element, "Width", from, to, curve, keep);

    /// <summary>
    /// 高度从 from 变到 to（同 WidthFrom）：设置里开关带出的子行展开（mac revealsRows，0 → 量出来的高）、预览里面板换了内容时高度 settle。
    /// 走的时候 MinHeight 先放到 0（不然卡片的最矮 38 挡着展不开），走完放回去。
    /// </summary>
    public static void HeightFrom(FrameworkElement element, double from, double to, MotionCurve curve, bool keep = false)
        => SizeFrom(element, "Height", from, to, curve, keep);

    /// <summary>HeightFrom 走着的时候元素原来的 MinHeight。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, System.Runtime.CompilerServices.StrongBox<double>> Minimums = new();

    private static void SizeFrom(FrameworkElement element, string property, double from, double to, MotionCurve curve, bool keep)
    {
        var height = property == "Height";
        var rest = keep ? to : double.NaN;
        var spring = MotionCurves.Effective(curve, Reduced);
        if (spring is null || double.IsNaN(from) || from < 0 || (from <= 0 && !height) || Math.Abs(from - to) < 0.5)
        {
            if (height)
            {
                element.Height = rest;
            }
            else
            {
                element.Width = rest;
            }

            return;
        }

        if (height)
        {
            // 原来的最矮记一次（前一段还没走完又来一段时不把 0 当成原来的）
            if (!Minimums.TryGetValue(element, out _))
            {
                Minimums.Add(element, new System.Runtime.CompilerServices.StrongBox<double>(element.MinHeight));
            }

            element.MinHeight = 0;
        }

        var animation = SpringFrames(from, to, spring.Value);
        Storyboard.SetTarget(animation, element);
        Storyboard.SetTargetProperty(animation, property);
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Completed += (_, _) =>
        {
            storyboard.Stop();
            if (height)
            {
                element.Height = rest;
                if (Minimums.TryGetValue(element, out var minimum))
                {
                    Minimums.Remove(element);
                    element.MinHeight = minimum.Value;
                }
            }
            else
            {
                element.Width = rest;
            }
        };
        storyboard.Begin();
    }

    /// <summary>
    /// 小圆点被选中时 pop 一下（截图样式托盘的色点 / 粗细点，C4，mac Swatch）：1 → 1.28 → rest，时长用 Pop 那条曲线的；
    /// 减弱动画时直接停在 rest。RenderTransform 换成新的 ScaleTransform。
    /// </summary>
    public static void PopScale(FrameworkElement element, double rest)
    {
        var scale = new ScaleTransform { ScaleX = rest, ScaleY = rest };
        element.RenderTransform = scale;
        if (MotionCurves.Effective(MotionCurve.Pop, Reduced) is not { } spring)
        {
            return;
        }

        scale.ScaleX = scale.ScaleY = 1;
        var total = spring.Period.TotalMilliseconds;
        var storyboard = new Storyboard();
        foreach (var property in new[] { "ScaleX", "ScaleY" })
        {
            var frames = new DoubleAnimationUsingKeyFrames();
            frames.KeyFrames.Add(new EasingDoubleKeyFrame
            {
                KeyTime = TimeSpan.FromMilliseconds(total * 0.4),
                Value = 1.28,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            });
            frames.KeyFrames.Add(new EasingDoubleKeyFrame
            {
                KeyTime = TimeSpan.FromMilliseconds(total),
                Value = rest,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
            });
            Storyboard.SetTarget(frames, scale);
            Storyboard.SetTargetProperty(frames, property);
            storyboard.Children.Add(frames);
        }

        storyboard.Begin();
    }

    /// <summary>
    /// 被挡下的反馈（状态屏的标题、密码框的圆点，mac Style.swift 的 Shake）：左右晃一下，位移 0, −7, 6, −4, 2, 0，共 0.4 s。
    /// 系统关了动画效果时不晃。steps、milliseconds：长截图「对不上」用 mac 的另一组（0, −6, 6, −4, 4, 0，0.35 s）。
    /// </summary>
    public static void Shake(FrameworkElement element, float[]? steps = null, int milliseconds = 400)
    {
        if (Reduced)
        {
            return;
        }

        steps ??= new float[] { 0, -7, 6, -4, 2, 0 };
        WhenReady(element, visual =>
        {
            EnableTranslation(element);
            var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
            for (var index = 0; index < steps.Length; index++)
            {
                animation.InsertKeyFrame(index / (float)(steps.Length - 1), new Vector3(steps[index], 0, 0));
            }

            animation.Duration = TimeSpan.FromMilliseconds(milliseconds);
            visual.StartAnimation("Translation", animation);
        });
    }

    /// <summary>
    /// 闹钟晃两下（PLAN-v45 R244，mac 7ec614cc：挂着的提醒那个符号的 wiggle 重复 2 次，只播一次不循环）：绕中心左右摆两个来回，0.6 s。
    /// 系统关了动画效果时不晃。
    /// </summary>
    public static void Wiggle(FrameworkElement element)
    {
        if (Reduced)
        {
            return;
        }

        WhenReady(element, visual =>
        {
            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
            var rotation = visual.Compositor.CreateScalarKeyFrameAnimation();
            float[] steps = { 0, -14, 12, -12, 10, 0 };
            for (var index = 0; index < steps.Length; index++)
            {
                rotation.InsertKeyFrame(index / (float)(steps.Length - 1), steps[index]);
            }

            rotation.Duration = TimeSpan.FromMilliseconds(600);
            visual.StartAnimation("RotationAngleInDegrees", rotation);
        });
    }

    /// <summary>
    /// 状态屏的表情被碰时绕底边甩一下（mac：−12° / 10° / −6° / 0，放大到 1.12 再回来，0.5 s）。系统关了动画效果时不甩。
    /// </summary>
    public static void Swing(FrameworkElement element)
    {
        if (Reduced)
        {
            return;
        }

        WhenReady(element, visual =>
        {
            var compositor = visual.Compositor;
            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)element.ActualHeight, 0);
            var rotation = compositor.CreateScalarKeyFrameAnimation();
            rotation.InsertKeyFrame(0.2f, -12);
            rotation.InsertKeyFrame(0.45f, 10);
            rotation.InsertKeyFrame(0.7f, -6);
            rotation.InsertKeyFrame(1f, 0);
            rotation.Duration = TimeSpan.FromMilliseconds(500);
            var scale = compositor.CreateVector3KeyFrameAnimation();
            scale.InsertKeyFrame(0.3f, new Vector3(1.12f, 1.12f, 1));
            scale.InsertKeyFrame(1f, Vector3.One);
            scale.Duration = TimeSpan.FromMilliseconds(500);
            visual.StartAnimation("RotationAngleInDegrees", rotation);
            visual.StartAnimation("Scale", scale);
        });
    }

    /// <summary>
    /// 弹簧曲线采样成关键帧（Core 的 SpringEase，时长 = 弹簧停稳的 SettleSeconds）：每一帧是
    /// this.StartingValue + (target − this.StartingValue) × p，被打断时从当前值接着走；velocity 是接上来时已经有的速度（每秒），不给就是从静止起步。
    /// ponytail: 不用 CreateSpring*Animation——第七版第 3 批实测轻提示几何上的 Composition 弹簧 2 秒多还在
    /// 一像素一像素地爬；采样 24 帧肉眼看不出折线。要换回真弹簧先用 --notice-anim-test 量。
    /// </summary>
    public static Vector3KeyFrameAnimation CurveTo(Compositor compositor, Vector3 target, SpringSpec spec, Vector3 velocity = default)
    {
        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.SetVector3Parameter("target", target);
        animation.SetVector3Parameter("velocity", velocity);
        FillCurve(compositor, animation, spec, velocity != default);
        return animation;
    }

    /// <inheritdoc cref="CurveTo(Compositor, Vector3, SpringSpec, Vector3)"/>
    public static Vector2KeyFrameAnimation CurveTo(Compositor compositor, Vector2 target, SpringSpec spec)
    {
        var animation = compositor.CreateVector2KeyFrameAnimation();
        animation.SetVector2Parameter("target", target);
        FillCurve(compositor, animation, spec, false);
        return animation;
    }

    /// <inheritdoc cref="CurveTo(Compositor, Vector3, SpringSpec, Vector3)"/>
    public static ScalarKeyFrameAnimation CurveTo(Compositor compositor, float target, SpringSpec spec)
    {
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.SetScalarParameter("target", target);
        FillCurve(compositor, animation, spec, false);
        return animation;
    }

    /// <summary>把弹簧采样填进动画（参数 target、要带速度时还有 velocity 由调用方先设好）。</summary>
    public static void FillCurve(Compositor compositor, KeyFrameAnimation animation, SpringSpec spec, bool moving)
    {
        animation.Duration = spec.Settle;
        var linear = compositor.CreateLinearEasingFunction();
        foreach (var sample in SpringEase.Samples(spec))
        {
            var carry = moving ? $" + velocity * {Text(sample.Carry)}" : "";
            animation.InsertExpressionKeyFrame(
                (float)sample.At, $"this.StartingValue + (target - this.StartingValue) * {Text(sample.Progress)}{carry}", linear);
        }

        static string Text(double value) => $"({value.ToString("0.######", CultureInfo.InvariantCulture)})";
    }

    /// <summary>弹簧采样成 XAML 的依赖动画（宽、高、Canvas.Left 这些合成器动不了的属性）：从 from 走到 to，时长 = 弹簧停稳。</summary>
    public static DoubleAnimationUsingKeyFrames SpringFrames(double from, double to, SpringSpec spec)
    {
        var frames = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
        frames.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = from });
        foreach (var sample in SpringEase.Samples(spec))
        {
            frames.KeyFrames.Add(new LinearDoubleKeyFrame
            {
                KeyTime = TimeSpan.FromSeconds(sample.At * spec.SettleSeconds),
                Value = from + (to - from) * sample.Progress,
            });
        }

        return frames;
    }

    /// <summary>淡变的缓动：淡入 easeOut、淡出 easeIn（mac Style.fadeIn / fadeOut）；减弱动画时 easeInOut（Curve.reduced）。</summary>
    private static CompositionEasingFunction Easing(Compositor compositor, float to)
        => Reduced ? compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f))
            : to >= 1f ? compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f))
            : compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(1f, 1f));

    /// <summary>
    /// 单独一次淡入 / 淡出（轻提示的内容晚 60 ms 淡入用）。<paramref name="delayMs"/> 是延迟。
    /// 减弱动画时保留这段淡变（PLAN-v2 §3.3：关了动画效果只留淡入淡出）。
    /// </summary>
    public static void Fade(FrameworkElement? element, float to, double seconds, int delayMs = 0)
    {
        if (element is null)
        {
            return;
        }

        WhenReady(element, visual =>
        {
            var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(1f, to, Easing(visual.Compositor, to));
            fade.Duration = TimeSpan.FromSeconds(seconds);
            if (delayMs > 0)
            {
                fade.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            }

            visual.StartAnimation("Opacity", fade);
        });
    }

    /// <summary>
    /// 往后每次收起（Visibility = Collapsed）或从树上拿掉时，先淡出 seconds 再没（mac removal: .opacity）：系统的隐式收起动画，
    /// Visibility 当场就是 Collapsed，拿它当「露着没有」的地方不用改。淡完不透明度停在 0，再露出来那一下要调 Unfade。
    /// </summary>
    public static void FadeOnCollapse(FrameworkElement element, double seconds)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(element).Compositor;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.Target = "Opacity";
        fade.InsertKeyFrame(1f, 0f, Easing(compositor, 0f));
        fade.Duration = TimeSpan.FromSeconds(seconds);
        ElementCompositionPreview.SetImplicitHideAnimation(element, fade);
    }

    /// <summary>FadeOnCollapse 的元素再露出来：不透明度当场回到 1（要淡入、要长出来的接着自己动）。</summary>
    public static void Unfade(FrameworkElement element)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Opacity");
        visual.Opacity = 1f;
    }

    /// <summary>
    /// 从完全透明淡入（底栏就地提示、轻提示的内容）。<paramref name="delayMs"/> 期间保持透明。
    /// 不能用 Fade(…, 0, 0) 先清零：Composition 的关键帧动画时长至少 1 ms，0 会抛异常。
    /// </summary>
    public static void FadeIn(FrameworkElement element, double seconds, int delayMs = 0)
        => WhenReady(element, visual =>
        {
            visual.Opacity = 0f;
            var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 0f);
            fade.InsertKeyFrame(1f, 1f, Easing(visual.Compositor, 1f));
            fade.Duration = TimeSpan.FromSeconds(Math.Max(0.001, seconds));
            if (delayMs > 0)
            {
                fade.DelayTime = TimeSpan.FromMilliseconds(delayMs);
                fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            }

            visual.StartAnimation("Opacity", fade);
        });

    /// <summary>
    /// 要在合成器里动 handoff visual 的 "Translation"，得先打开它；不开的话 StartAnimation 抛 ArgumentException
    /// （第七版之前入场的下落和高亮滑动一直是这样失败的，日志里的 motion.failed，只剩淡入 / 直接跳）。
    /// 打开之后它和 XAML 的 UIElement.Translation 是叠加的两份：只写合成器这份（Properties 里的 "Translation"），
    /// XAML 那份别碰，否则偏移翻倍（实测高亮往下错了一行的一半；画面看着对时点击判定也会错，见 SettingsWindow 的 SheetCard）。
    /// 要影子（ThemeShadow 靠 XAML 的 Translation.Z）又要动的，分两层：外层交给这里，影子在里层。
    /// </summary>
    private static void EnableTranslation(UIElement element)
        => ElementCompositionPreview.SetIsTranslationEnabled(element, true);

    private static void StartFade(Visual visual, float target, double seconds)
    {
        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, target, Easing(visual.Compositor, target));
        fade.Duration = TimeSpan.FromSeconds(seconds);
        visual.StartAnimation("Opacity", fade);
    }

    /// <summary>元素还没进可视树时等它 Loaded；已经有了就直接做。</summary>
    /// <summary>
    /// 正在播放的跳动条（PLAN-v34 顶部胶囊，mac IslandBars）：一根竖条底边不动、在 low 和满高之间来回伸缩，转一圈 seconds 秒，一直转到 Still。
    /// 系统关了动画效果时不动（停在 0.6）。只在合成器里跑，不占 UI 线程。
    /// </summary>
    public static void Bounce(FrameworkElement bar, double seconds, float low)
    {
        if (Reduced)
        {
            Still(bar, 0.6f);
            return;
        }

        WhenReady(bar, visual =>
        {
            visual.CenterPoint = new Vector3((float)bar.Width / 2, (float)bar.Height, 0);
            var scale = visual.Compositor.CreateVector3KeyFrameAnimation();
            scale.InsertKeyFrame(0f, new Vector3(1, low, 1));
            scale.InsertKeyFrame(0.5f, Vector3.One);
            scale.InsertKeyFrame(1f, new Vector3(1, low, 1));
            scale.Duration = TimeSpan.FromSeconds(seconds);
            scale.IterationBehavior = AnimationIterationBehavior.Forever;
            visual.StartAnimation("Scale", scale);
        });
    }

    /// <summary>跳动条停住（暂停着、换成别的活动）：停在 level 那么高。</summary>
    public static void Still(FrameworkElement bar, float level)
        => WhenReady(bar, visual =>
        {
            visual.StopAnimation("Scale");
            visual.CenterPoint = new Vector3((float)bar.Width / 2, (float)bar.Height, 0);
            visual.Scale = new Vector3(1, level, 1);
        });

    private static void WhenReady(FrameworkElement element, Action<Visual> apply)
    {
        void Run()
        {
            try
            {
                apply(ElementCompositionPreview.GetElementVisual(element));
            }
            catch (Exception ex)
            {
                Log.Warn($"motion.failed {ex.GetType().Name}");
            }
        }

        if (element.XamlRoot is not null)
        {
            Run();
            return;
        }

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            element.Loaded -= OnLoaded;
            Run();
        }

        element.Loaded += OnLoaded;
    }

    // ---- PLAN-v41 复查：翻译浮窗照 mac 补的几种动效

    /// <summary>
    /// 按下缩到 0.97、松开 / 拖出去回到 1（mac PressScale、BrandButtonStyle：Style.Curve.hover = easeOut 0.10 s）：翻译浮窗的互换钮、
    /// 复制即译胶囊、「翻译 ↩」、空状态的主按钮；截图栏上的钮缩到 0.90、0.12 秒（mac BarButton）。绕元素中心、合成器上动；系统关了
    /// 动画效果时不缩（Whisker §7：减弱时不位移不缩放）。按钮自己把按下标成已处理，所以用 handledEventsToo 挂。
    /// </summary>
    public static void PressScale(FrameworkElement element, float pressed = 0.97f, double seconds = MotionCurves.FadeOutSeconds)
    {
        void To(float scale)
        {
            // 正在缩走的（Toggle：按一下就把自己关掉的胶囊）不把它放大回来
            if ((Reduced && scale < 1) || !element.IsHitTestVisible)
            {
                return;
            }

            try
            {
                var visual = ElementCompositionPreview.GetElementVisual(element);
                var compositor = visual.Compositor;
                visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
                var animation = compositor.CreateVector3KeyFrameAnimation();
                animation.InsertKeyFrame(
                    1f, new Vector3(scale, scale, 1), compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f)));
                animation.Duration = TimeSpan.FromSeconds(seconds);
                visual.StartAnimation("Scale", animation);
            }
            catch (Exception ex)
            {
                Log.Warn($"motion.failed {ex.GetType().Name}");
            }
        }

        var press = new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => To(pressed));
        var release = new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => To(1f));
        element.AddHandler(UIElement.PointerPressedEvent, press, handledEventsToo: true);
        element.AddHandler(UIElement.PointerReleasedEvent, release, handledEventsToo: true);
        element.AddHandler(UIElement.PointerCaptureLostEvent, release, handledEventsToo: true);
        element.AddHandler(UIElement.PointerCanceledEvent, release, handledEventsToo: true);
        element.AddHandler(UIElement.PointerExitedEvent, release, handledEventsToo: true);
    }

    /// <summary>
    /// 转到 degrees 度（翻译卡片收起 / 展开的箭头，mac rotationEffect(180°) 跟着 settle）：绕元素中心、从眼下的角度接着转；
    /// Instant 或关了动画效果时直接设。spec：不用 curve 现成的那根弹簧时自己给（翻译卡片「重新翻译」转一整圈，现成的不是太快就是会回弹）。
    /// </summary>
    public static void RotateTo(FrameworkElement element, float degrees, MotionCurve curve, SpringSpec? spec = null)
        => WhenReady(element, visual =>
        {
            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
            if (MotionCurves.Effective(curve, Reduced) is not { } spring)
            {
                visual.StopAnimation("RotationAngleInDegrees");
                visual.RotationAngleInDegrees = degrees;
                return;
            }

            visual.StartAnimation("RotationAngleInDegrees", CurveTo(visual.Compositor, degrees, spec ?? spring));
        });

    /// <summary>
    /// 折起来的东西露出 / 收回（翻译卡片的正文，mac ProviderCardView：.move(edge: .top) + 透明度，settle）：show 时从往上 distance 处
    /// 滑下来、淡入；否则滑上去、淡出，走完调 done（调用方这时再收起布局）。外面要有裁剪，滑上去才不会盖住标题行。
    /// 关了动画效果时只淡变 0.2 s；还没进可视树、出了错时不动、直接调 done。
    /// </summary>
    public static void Reveal(FrameworkElement element, bool show, float distance, Action? done = null)
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            EnableTranslation(element);
            if (element.XamlRoot is null)
            {
                visual.StopAnimation("Opacity");
                visual.StopAnimation("Translation");
                visual.Opacity = show ? 1f : 0f;
                visual.Properties.InsertVector3("Translation", Vector3.Zero);
                done?.Invoke();
                return;
            }

            var compositor = visual.Compositor;
            var spring = MotionCurves.Effective(MotionCurve.Settle, Reduced);
            if (show)
            {
                visual.Opacity = 0f;
                visual.Properties.InsertVector3("Translation", new Vector3(0, spring is null ? 0 : -distance, 0));
            }

            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            if (spring is { } settle)
            {
                visual.StartAnimation("Translation", CurveTo(compositor, show ? Vector3.Zero : new Vector3(0, -distance, 0), settle));
                visual.StartAnimation("Opacity", CurveTo(compositor, show ? 1f : 0f, settle));
            }
            else
            {
                visual.StopAnimation("Translation");
                visual.Properties.InsertVector3("Translation", Vector3.Zero);
                StartFade(visual, show ? 1f : 0f, MotionCurves.ReducedFadeSeconds);
            }

            batch.End();
            if (done is not null)
            {
                batch.Completed += (_, _) => done();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"motion.failed {ex.GetType().Name}");
            done?.Invoke();
        }
    }

    /// <summary>
    /// 交叉淡变的一半（mac settle 交叉淡变：翻译结果区换一种、开关翻译历史）：show 时淡到 1（fromZero 从 0 起，否则从眼下的透明度接着），
    /// 否则淡到 0、走完调 done（调用方这时再收起）。关了动画效果时 0.2 s 纯淡变；animate 是 false（收着的窗口里换内容）、
    /// 还没进可视树、出了错时直接到位、直接调 done。
    /// </summary>
    public static void Crossfade(FrameworkElement element, bool show, bool fromZero, bool animate, Action? done = null)
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            if (!animate || element.XamlRoot is null)
            {
                visual.StopAnimation("Opacity");
                visual.Opacity = show ? 1f : 0f;
                done?.Invoke();
                return;
            }

            var compositor = visual.Compositor;
            if (show && fromZero)
            {
                visual.Opacity = 0f;
            }

            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            if (MotionCurves.Effective(MotionCurve.Settle, Reduced) is { } settle)
            {
                visual.StartAnimation("Opacity", CurveTo(compositor, show ? 1f : 0f, settle));
            }
            else
            {
                StartFade(visual, show ? 1f : 0f, MotionCurves.ReducedFadeSeconds);
            }

            batch.End();
            if (done is not null)
            {
                batch.Completed += (_, _) => done();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"motion.failed {ex.GetType().Name}");
            done?.Invoke();
        }
    }

    // ---- PLAN-v41 复查：翻译历史、服务方块照 mac 补的两种

    /// <summary>
    /// 淡入（mac .transition(.opacity) 在 settle 下的进场：翻译历史换范围后的新列表、撤销删除插回的行、服务方块取到的官网图标）：
    /// 先压成透明，进了可视树再沿 settle 淡到 1；关了动画效果时 0.2 s 纯淡入。
    /// </summary>
    public static void SettleIn(FrameworkElement element)
    {
        try
        {
            ElementCompositionPreview.GetElementVisual(element).Opacity = 0f;
        }
        catch (Exception ex)
        {
            Log.Warn($"motion.failed {ex.GetType().Name}");
            return;
        }

        WhenReady(element, visual =>
        {
            if (MotionCurves.Effective(MotionCurve.Settle, Reduced) is { } settle)
            {
                visual.StartAnimation("Opacity", CurveTo(visual.Compositor, 1f, settle));
            }
            else
            {
                StartFade(visual, 1f, MotionCurves.ReducedFadeSeconds);
            }
        });
    }

    /// <summary>
    /// 一行 / 一颗胶囊被拿掉（mac 翻译历史 rowTransition 的 removal：.opacity + .scale(0.96, anchor: .leading)，settle）：淡出、同时
    /// 缩到 scale（锚在竖直正中、横向 anchorX，默认左边），走完调 done（调用方这时再从树上拿掉 / 收起）。关了动画效果时只淡出 0.2 s；
    /// 没进可视树、出了错时直接调 done。spring / delayMs 同 Grow。给了 wipe（元素自己的宽）时另从右往左遮到没有
    /// （mac 剪贴板的筛选标签 TokenCollapse，scale 给 1）。
    /// </summary>
    public static void ShrinkOut(
        FrameworkElement element, float scale, Action done, double anchorX = 0, SpringSpec? spring = null, int delayMs = 0, double wipe = 0)
    {
        try
        {
            if (element.XamlRoot is null)
            {
                done();
                return;
            }

            var visual = ElementCompositionPreview.GetElementVisual(element);
            var compositor = visual.Compositor;
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            if (!Reduced && (spring ?? MotionCurves.Of(MotionCurve.Settle)) is { } settle)
            {
                Anchor(visual, element, anchorX, 0.5);
                var fade = CurveTo(compositor, 0f, settle);
                var shrink = CurveTo(compositor, new Vector3(scale, scale, 1), settle);
                fade.DelayTime = shrink.DelayTime = TimeSpan.FromMilliseconds(delayMs);
                visual.StartAnimation("Opacity", fade);
                visual.StartAnimation("Scale", shrink);
                if (wipe > 0)
                {
                    var clip = compositor.CreateInsetClip();
                    visual.Clip = clip;
                    clip.StartAnimation("RightInset", CurveTo(compositor, (float)wipe, settle));
                }
            }
            else
            {
                StartFade(visual, 0f, MotionCurves.ReducedFadeSeconds);
            }

            batch.End();
            batch.Completed += (_, _) => done();
        }
        catch (Exception ex)
        {
            Log.Warn($"motion.failed {ex.GetType().Name}");
            done();
        }
    }
}
