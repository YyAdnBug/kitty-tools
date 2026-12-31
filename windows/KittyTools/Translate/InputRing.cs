// 输入框外面那一圈（mac Style.swift InputBox）：平时一圈发丝线；亮起来时换成 1 DIP 强调色 0.55 的线、外面一圈强调色 0.18 的光，
// 0.12 s 淡变（关了动画效果也淡变：只是透明度）。翻译浮窗的原文框和翻译历史的搜索框用（原来只有原文框有，写在 TranslateWindow 里）。
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class InputRing
{
    /// <summary>
    /// 外面那圈光：mac 是强调色 0.18、4 pt 宽、跨在边上的线再模糊 2。WinUI 没有现成的模糊，按那条线模糊后的样子拆成 1 DIP 一圈的
    /// 几层（往外 1–4、往里 1–2，越远越淡）：Inset 负数是往外。
    /// ponytail: 透明度是按高斯模糊算出来的近似，没和 mac 逐像素比；要更像就换成合成层的 DropShadow（遮罩用一圈形状）。
    /// </summary>
    private static readonly (double Inset, byte Alpha)[] GlowRings =
    {
        (-4, 8), (-3, 17), (-2, 28), (-1, 38), (1, 31), (2, 18),
    };

    /// <summary>
    /// 把画好底的框包进来：Frame 摆进布局，Show(true) 亮焦点环、Show(false) 回到中性的细线。框自己留一条透明的 1 DIP 边
    /// （线画在它上面，里面的字不挪）。强调色每次亮的时候现取（设置里换过强调色）。
    /// </summary>
    public static (Grid Frame, Action<bool> Show) Wrap(FrameworkElement box, double corner)
    {
        // 平时那圈线、焦点环、外面一圈光各是一层。光画在框底下（框底是半透明的，里面那一半也透出来），线叠在框上
        var rest = Ring(corner, 0);
        rest.BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 128, 128, 128));
        var focused = Ring(corner, 0);
        var glow = new Grid { IsHitTestVisible = false };
        // 透明度都放在合成层上（XAML 的 Opacity 不碰），淡变是 mac 的 easeOut
        ElementCompositionPreview.GetElementVisual(focused).Opacity = 0f;
        ElementCompositionPreview.GetElementVisual(glow).Opacity = 0f;
        var layers = GlowRings.Select(item => (Ring: Ring(corner, item.Inset), item.Alpha)).ToArray();
        foreach (var (ring, _) in layers)
        {
            glow.Children.Add(ring);
        }

        var frame = new Grid();
        frame.Children.Add(glow);
        frame.Children.Add(box);
        frame.Children.Add(rest);
        frame.Children.Add(focused);

        void Show(bool on)
        {
            if (on)
            {
                var accent = Theme.AccentColor;
                focused.BorderBrush = new SolidColorBrush(Theme.Argb(140, accent.R, accent.G, accent.B));
                foreach (var (ring, alpha) in layers)
                {
                    ring.BorderBrush = new SolidColorBrush(Theme.Argb(alpha, accent.R, accent.G, accent.B));
                }
            }

            Motion.EaseOut(focused, on ? 1f : 0f, MotionCurves.FadeInSeconds);
            Motion.EaseOut(glow, on ? 1f : 0f, MotionCurves.FadeInSeconds);
            Motion.EaseOut(rest, on ? 0f : 1f, MotionCurves.FadeInSeconds);
        }

        return (frame, Show);
    }

    /// <summary>1 DIP 的一圈：inset 往里缩（负数往外放），圆角跟着。</summary>
    private static Border Ring(double corner, double inset) => new()
    {
        Margin = new Thickness(inset),
        CornerRadius = new CornerRadius(Math.Max(0, corner - inset)),
        BorderThickness = new Thickness(1),
        BorderBrush = new SolidColorBrush(Colors.Transparent),
        IsHitTestVisible = false,
    };
}
