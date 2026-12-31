// 设置窗自己的几种动法（PLAN-v73 §3）：一块内容展开 / 收起（Fold）、跟着指针倾斜（Tilt，关于页和引导的品牌大图标）、滚到一处（ScrollTo）。
// 都是合成器动不了的量（高度、PlaneProjection 的角度），用 FrameSpring 逐帧走；半路反过来从眼下的位置、带着眼下的速度接着走。
using System.Diagnostics;
using System.Runtime.CompilerServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>mac Style.Curve.follow（.smooth(duration: 0.18)）：跟着指针、滑块走的量。</summary>
    public static readonly SpringSpec Follow = new(0.18, 0);

    /// <summary>正在展开 / 收起的一块：走到哪、要去哪、原来的样子（走完放回去）。</summary>
    private sealed class Folding
    {
        public required FrameSpring Spring;
        public bool Open;
        public double At;
        public Action? Done;

        /// <summary>淡的是哪一块：平常是它自己；分组框里的一行只淡里面的东西，底不淡（不然露出框后面的灰）。</summary>
        public required FrameworkElement Fades;
    }

    private static readonly ConditionalWeakTable<FrameworkElement, Folding> Folds = new();

    /// <summary>关了动画效果时正淡着要收起的一块（淡完才 Collapsed）：值是这一次的记号，中途又展开了就作废。</summary>
    private static readonly ConditionalWeakTable<FrameworkElement, object> Fading = new();

    /// <summary>这一块现在算不算露着：正在收的不算（它的 Visibility 还是 Visible）。</summary>
    public static bool IsUnfolded(FrameworkElement element)
        => Folds.TryGetValue(element, out var fold) ? fold.Open : element.Visibility == Visibility.Visible && !Fading.TryGetValue(element, out _);

    /// <summary>
    /// 一块内容展开 / 收起（mac withAnimation(settle) 下插入、拿掉一块：$x.revealsRows、更新日志的一版、DisclosureGroup）：高在 0 和自己的高
    /// 之间走、同时淡入淡出，下面的东西跟着让开；收完才 Collapsed，然后调 done。它的外边距和父级的行距一起收放，头尾不跳那几个像素。
    /// fades：只淡里面的这一块（分组框里的一行，底留着）。
    /// animate 是 false、还没排过版时直接到位；关了动画效果时高当场换、只淡（收起淡完才没，mac settle 减弱时两头都是 0.2 s 的淡）。已经是那个样子的不动。
    /// </summary>
    public static void Fold(FrameworkElement element, bool open, bool animate, Action? done = null, FrameworkElement? fades = null)
    {
        if (IsUnfolded(element) == open)
        {
            return;
        }

        fades ??= element;

        var parent = VisualTreeHelper.GetParent(element) as FrameworkElement;
        var spring = MotionCurves.Effective(MotionCurve.Settle, Reduced);
        if (Folds.TryGetValue(element, out var running))
        {
            running.Open = open;
            running.Done = done;
            FoldFade(running, open);
            running.Spring.Start(running.At, open ? 1 : 0, spring ?? MotionCurves.Of(MotionCurve.Settle)!.Value);
            return;
        }

        Fading.Remove(element);
        if (open)
        {
            element.Visibility = Visibility.Visible;
        }

        var width = (parent?.ActualWidth ?? 0) - (parent is StackPanel panel ? panel.Padding.Left + panel.Padding.Right : 0);
        if (!animate || spring is not { } settle || element.XamlRoot is null || width <= 0)
        {
            if (!open && animate && Reduced && element.XamlRoot is not null)
            {
                var mark = new object();
                Fading.AddOrUpdate(element, mark);
                Crossfade(fades, show: false, fromZero: false, animate: true, done: () =>
                {
                    if (!Fading.TryGetValue(element, out var latest) || !ReferenceEquals(latest, mark))
                    {
                        return;
                    }

                    Fading.Remove(element);
                    element.Visibility = Visibility.Collapsed;
                    Unfade(fades);
                    done?.Invoke();
                });
                return;
            }

            if (!open)
            {
                element.Visibility = Visibility.Collapsed;
            }
            else if (animate)
            {
                SettleIn(fades);
            }

            done?.Invoke();
            return;
        }

        // 露出来时别的行会重新连框、改这一块的外边距（Visibility 的回调）：这时才记
        var (margin, least, fixedHeight, align) = (element.Margin, element.MinHeight, element.Height, element.VerticalAlignment);
        double full;
        if (open)
        {
            element.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
            full = element.DesiredSize.Height - margin.Top - margin.Bottom;
        }
        else
        {
            full = element.ActualHeight;
        }

        // 高是 0 时它还占着的那一截：自己的外边距 + 父级的行距（连进框里的行上边距是负的行距，正好抵掉）
        var rest = margin.Top + margin.Bottom + ((parent as StackPanel)?.Spacing ?? 0);
        Folding fold = null!;
        void Apply(double at)
        {
            fold.At = at = Math.Clamp(at, 0, 1);
            if (fold.Spring.IsRunning)
            {
                element.Height = full * at;
                if (rest != 0)
                {
                    element.Margin = new Thickness(margin.Left, margin.Top - rest * (1 - at), margin.Right, margin.Bottom);
                }

                PullNext(element);
                return;
            }

            Folds.Remove(element);
            element.Height = fixedHeight;
            element.MinHeight = least;
            element.VerticalAlignment = align;
            if (rest != 0)
            {
                element.Margin = margin;
            }

            if (Pulled.TryGetValue(element, out var pulled))
            {
                Pulled.Remove(element);
                element.Margin = pulled.Value.Own;
            }

            if (!fold.Open)
            {
                element.Visibility = Visibility.Collapsed;
                Unfade(fold.Fades);
            }

            fold.Done?.Invoke();
            PullNext(element);
        }

        fold = new Folding { Spring = new FrameSpring(Apply), Open = open, At = open ? 0 : 1, Done = done, Fades = fades };
        Folds.AddOrUpdate(element, fold);
        element.MinHeight = 0;
        // 定了高的一块在比它高的格子里默认居中：收得比负的行距还矮时会浮在当中，上下各露一丝灰
        element.VerticalAlignment = VerticalAlignment.Top;
        if (open)
        {
            element.Height = 0;
            element.Margin = new Thickness(margin.Left, margin.Top - rest, margin.Right, margin.Bottom);
            PullNext(element);
        }

        FoldFade(fold, open);
        fold.Spring.Start(fold.At, open ? 1 : 0, settle);
    }

    /// <summary>被前面正在收的行往上拉着的那一块：原来的外边距、眼下给它写的（别处改过就按新的算）。</summary>
    private static readonly ConditionalWeakTable<FrameworkElement, StrongBox<(Thickness Own, Thickness Set)>> Pulled = new();

    /// <summary>
    /// 连进框里的行上边距是负的行距：高收到比行距还小时，StackPanel 里它占的地方不会变成负的，每一行都剩一截空，最后那一下才跳没
    /// （真机逐帧量到的：两行剩 16）。差的这一截让紧跟着的那一块多往上挪，挨个传下去，到第一块没在动的为止。
    /// </summary>
    private static void PullNext(FrameworkElement element)
    {
        if (VisualTreeHelper.GetParent(element) is not StackPanel panel)
        {
            return;
        }

        var lack = 0d;
        var passed = false;
        foreach (var child in panel.Children)
        {
            passed |= ReferenceEquals(child, element);
            if (child is not FrameworkElement one || one.Visibility == Visibility.Collapsed)
            {
                continue;
            }

            // 外边距在界面那头是单精度的，读回来和写进去的差一点点
            var own = Pulled.TryGetValue(one, out var pulled) && Math.Abs(pulled.Value.Set.Top - one.Margin.Top) < 0.01 ? pulled.Value.Own : one.Margin;
            if (lack > 0)
            {
                var set = new Thickness(own.Left, own.Top - lack, own.Right, own.Bottom);
                Pulled.AddOrUpdate(one, new StrongBox<(Thickness, Thickness)>((own, set)));
                one.Margin = set;
            }
            else if (pulled is not null)
            {
                Pulled.Remove(one);
                one.Margin = own;
            }

            var folding = Folds.TryGetValue(one, out _);
            if (passed && !folding)
            {
                return;
            }

            lack = folding ? Math.Max(0, -(one.Height + own.Top - lack + own.Bottom)) : 0;
        }
    }

    /// <summary>
    /// 刚摆出来就是停稳的样子：WinUI 的开关第一次套模板时，「开」那一态也照放 0.1 秒左右的动画——换页、重建之后整页的开关先灰一下再变成强调色
    /// （mac 换页是整页当场换好）；分段里选中的那一段的底也是从没有淡成强调色的。头一次排好版时把每组状态的动画跳到底，之后点它照常动。
    /// </summary>
    public static T StartSettled<T>(T control) where T : Control
    {
        control.Loaded += OnFirstLoaded;
        return control;
    }

    private static void OnFirstLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Control control)
        {
            return;
        }

        control.Loaded -= OnFirstLoaded;
        if (VisualTreeHelper.GetChildrenCount(control) == 0 || VisualTreeHelper.GetChild(control, 0) is not FrameworkElement root)
        {
            return;
        }

        // 分段的底（ToggleButton 模板里的 BrushTransition）：先摘掉过渡再把现在这一态重走一遍，当场就是选中的颜色
        var presenter = root as ContentPresenter;
        var transition = presenter?.BackgroundTransition;
        if (presenter is not null && transition is not null)
        {
            presenter.BackgroundTransition = null;
        }

        foreach (var group in VisualStateManager.GetVisualStateGroups(root))
        {
            try
            {
                if (transition is not null && group.CurrentState is { Name: var state } && state != "Normal")
                {
                    VisualStateManager.GoToState(control, "Normal", false);
                    VisualStateManager.GoToState(control, state, false);
                }

                group.CurrentState?.Storyboard?.SkipToFill();
            }
            catch (Exception ex)
            {
                // 那一组没在放：没什么可跳的
                Log.Warn($"motion.settle-failed {ex.GetType().Name}");
            }
        }

        if (presenter is not null && transition is not null)
        {
            presenter.BackgroundTransition = transition;
        }
    }

    /// <summary>展开 / 收起时的淡：展开从透明起，半路反过来从眼下的透明度接着。</summary>
    private static void FoldFade(Folding fold, bool open)
    {
        if (open && fold.At <= 0)
        {
            SettleIn(fold.Fades);
        }
        else
        {
            Crossfade(fold.Fades, open, fromZero: false, animate: true);
        }
    }

    /// <summary>系统的 easeOut（贝塞尔 0, 0, .58, 1），Storyboard 的关键帧用；合成器那边是 OutCurve。每次给新的：KeySpline 不能两处共用。</summary>
    public static Microsoft.UI.Xaml.Media.Animation.KeySpline OutSpline() => new()
    {
        ControlPoint1 = new Windows.Foundation.Point(0, 0),
        ControlPoint2 = new Windows.Foundation.Point(0.58, 1),
    };

    /// <summary>
    /// 滚到 to（mac withAnimation(Style.Curve.tab) 换 scrollPosition：easeOut，时长是给定的）：ChangeView 自带的动画时长定不了，所以逐帧自己走（同 ScrollBy，
    /// 一个 ScrollViewer 同时只有一段）。从眼下的位置起；减弱动画时当场到。走完、停在半路（StopScroll、又滚去别处）都调 done。
    /// </summary>
    public static void ScrollTo(ScrollViewer scroller, double to, double seconds, Action? done = null)
    {
        StopScroll(scroller);
        var from = scroller.VerticalOffset;
        to = Math.Clamp(to, 0, scroller.ScrollableHeight);
        if (Reduced || Math.Abs(to - from) < 0.5)
        {
            scroller.ChangeView(null, to, null, disableAnimation: true);
            done?.Invoke();
            return;
        }

        var started = Stopwatch.GetTimestamp();
        void Stop()
        {
            CompositionTarget.Rendering -= Step;
            Scrolls.Remove(scroller);
            done?.Invoke();
        }

        void Step(object? sender, object args)
        {
            var progress = Math.Min(1, Stopwatch.GetElapsedTime(started).TotalSeconds / seconds);
            scroller.ChangeView(null, from + (to - from) * (1 - Math.Pow(1 - progress, 1.8)), null, disableAnimation: true);
            if (progress >= 1)
            {
                Stop();
            }
        }

        Scrolls.AddOrUpdate(scroller, new Scrolling(to, Stop));
        CompositionTarget.Rendering += Step;
    }

    /// <summary>正在逐帧滚着的停在眼下（用户自己滚了；自己要定位之前也调，不然剩下的那段接着把它拉走）；没在滚什么都不做。</summary>
    public static void StopScroll(ScrollViewer scroller)
    {
        if (Scrolls.TryGetValue(scroller, out var running))
        {
            running.Stop();
        }
    }

    /// <summary>
    /// 跟着指针 3D 倾斜（mac BrandIcon）：target 是两轴的角度，跟手 follow、离开（null）时 settle 回正。holder 接指针、projection 挂在里面那张图上。
    /// </summary>
    public static void Tilt(FrameworkElement holder, PlaneProjection projection, Func<Windows.Foundation.Point, (double X, double Y)> target)
    {
        var x = new FrameSpring(value => projection.RotationX = value);
        var y = new FrameSpring(value => projection.RotationY = value);
        void Turn(double toX, double toY, SpringSpec spec)
        {
            x.Start(projection.RotationX, toX, spec);
            y.Start(projection.RotationY, toY, spec);
        }

        holder.PointerMoved += (_, e) =>
        {
            if (!Reduced)
            {
                var (toX, toY) = target(e.GetCurrentPoint(holder).Position);
                Turn(toX, toY, Follow);
            }
        };
        holder.PointerExited += (_, _) =>
        {
            if (projection.RotationX != 0 || projection.RotationY != 0 || x.IsRunning)
            {
                Turn(0, 0, MotionCurves.Of(MotionCurve.Settle)!.Value);
            }
        };
        holder.Unloaded += (_, _) =>
        {
            x.Stop();
            y.Stop();
        };
    }
}
