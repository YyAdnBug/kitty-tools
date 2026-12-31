// 设置窗自己的两种动法（PLAN-v73 §3）：一块内容展开 / 收起（Fold）、跟着指针倾斜（Tilt，关于页和引导的品牌大图标）。
// 都是合成器动不了的量（高度、PlaneProjection 的角度），用 FrameSpring 逐帧走；半路反过来从眼下的位置、带着眼下的速度接着走。
using System.Runtime.CompilerServices;
using KittyTools.Core;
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
    }

    private static readonly ConditionalWeakTable<FrameworkElement, Folding> Folds = new();

    /// <summary>这一块现在算不算露着：正在收的不算（它的 Visibility 还是 Visible）。</summary>
    public static bool IsUnfolded(FrameworkElement element)
        => Folds.TryGetValue(element, out var fold) ? fold.Open : element.Visibility == Visibility.Visible;

    /// <summary>
    /// 一块内容展开 / 收起（mac withAnimation(settle) 下插入、拿掉一块：$x.revealsRows、更新日志的一版、DisclosureGroup）：高在 0 和自己的高
    /// 之间走、同时淡入淡出，下面的东西跟着让开；收完才 Collapsed，然后调 done。它的外边距和父级的行距一起收放，头尾不跳那几个像素。
    /// animate 是 false、还没排过版时直接到位；关了动画效果时展开只淡入、收起直接没。已经是那个样子的不动。
    /// </summary>
    public static void Fold(FrameworkElement element, bool open, bool animate, Action? done = null)
    {
        if (IsUnfolded(element) == open)
        {
            return;
        }

        var parent = VisualTreeHelper.GetParent(element) as FrameworkElement;
        var spring = MotionCurves.Effective(MotionCurve.Settle, Reduced);
        if (Folds.TryGetValue(element, out var running))
        {
            running.Open = open;
            running.Done = done;
            FoldFade(element, open);
            running.Spring.Start(running.At, open ? 1 : 0, spring ?? MotionCurves.Of(MotionCurve.Settle)!.Value);
            return;
        }

        if (open)
        {
            element.Visibility = Visibility.Visible;
        }

        var width = (parent?.ActualWidth ?? 0) - (parent is StackPanel panel ? panel.Padding.Left + panel.Padding.Right : 0);
        if (!animate || spring is not { } settle || element.XamlRoot is null || width <= 0)
        {
            if (!open)
            {
                element.Visibility = Visibility.Collapsed;
            }
            else if (animate)
            {
                SettleIn(element);
            }

            done?.Invoke();
            return;
        }

        // 露出来时别的行会重新连框、改这一块的外边距（Visibility 的回调）：这时才记
        var (margin, least, fixedHeight) = (element.Margin, element.MinHeight, element.Height);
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

                return;
            }

            Folds.Remove(element);
            element.Height = fixedHeight;
            element.MinHeight = least;
            if (rest != 0)
            {
                element.Margin = margin;
            }

            if (!fold.Open)
            {
                element.Visibility = Visibility.Collapsed;
                Unfade(element);
            }

            fold.Done?.Invoke();
        }

        fold = new Folding { Spring = new FrameSpring(Apply), Open = open, At = open ? 0 : 1, Done = done };
        Folds.AddOrUpdate(element, fold);
        element.MinHeight = 0;
        if (open)
        {
            element.Height = 0;
            element.Margin = new Thickness(margin.Left, margin.Top - rest, margin.Right, margin.Bottom);
        }

        FoldFade(element, open);
        fold.Spring.Start(fold.At, open ? 1 : 0, settle);
    }

    /// <summary>展开 / 收起时的淡：展开从透明起，半路反过来从眼下的透明度接着。</summary>
    private static void FoldFade(FrameworkElement element, bool open)
    {
        if (open && Folds.TryGetValue(element, out var fold) && fold.At <= 0)
        {
            SettleIn(element);
        }
        else
        {
            Crossfade(element, open, fromZero: false, animate: true);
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
