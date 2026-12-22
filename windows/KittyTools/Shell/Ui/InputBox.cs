// 输入框的样子（mac Style.swift InputBox）：圆角 card 的输入底、平时一圈发丝线；拿着焦点时换成 1 pt 强调色 0.55 的线、外面一圈强调色 0.18 的光，
// 0.12 s 淡变。剪贴板的对话框用它；翻译浮窗的原文框是早先自己画的同一个样子（TranslateWindow.SourceRing）。
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools.Ui;

internal static class InputBox
{
    /// <summary>
    /// 外面那圈光：mac 是强调色 0.18、4 pt 宽、跨在边上的线再模糊 2。WinUI 没有现成的模糊，按模糊后的样子拆成 1 DIP 一圈的几层（Inset 负数是往外）。
    /// ponytail: 透明度是按高斯模糊算出来的近似（同 TranslateWindow.GlowRings）；要更像就换成合成层的 DropShadow。
    /// </summary>
    private static readonly (double Inset, byte Alpha)[] Glow =
    {
        (-4, 8), (-3, 17), (-2, 28), (-1, 38), (1, 31), (2, 18),
    };

    /// <summary>把 <paramref name="box"/> 包进去，返回的是摆进布局的那一层；焦点环跟着它有没有焦点。强调色现取，所以每次开对话框现包一个。</summary>
    public static Grid Wrap(TextBox box)
    {
        SearchLine.MakePlain(box);
        SearchLine.HideClearButton(box);
        var accent = Theme.AccentColor;
        box.SelectionHighlightColor = new SolidColorBrush(Theme.Argb(102, accent.R, accent.G, accent.B));
        var glow = new Grid { IsHitTestVisible = false, Opacity = 0, OpacityTransition = Fade() };
        foreach (var (inset, alpha) in Glow)
        {
            glow.Children.Add(Ring(inset, new SolidColorBrush(Theme.Argb(alpha, accent.R, accent.G, accent.B))));
        }

        var rest = Ring(0, Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)));
        rest.OpacityTransition = Fade();
        var focused = Ring(0, new SolidColorBrush(Theme.Argb(140, accent.R, accent.G, accent.B)));
        focused.Opacity = 0;
        focused.OpacityTransition = Fade();
        var frame = new Grid();
        // 光画在框底下（框底是半透明的，里面那一半也透出来），线叠在框上
        frame.Children.Add(glow);
        frame.Children.Add(new Border
        {
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Child = box,
        });
        frame.Children.Add(rest);
        frame.Children.Add(focused);
        void Show(bool on)
        {
            glow.Opacity = on ? 1 : 0;
            focused.Opacity = on ? 1 : 0;
            rest.Opacity = on ? 0 : 1;
        }

        box.GotFocus += (_, _) => Show(true);
        box.LostFocus += (_, _) => Show(false);
        return frame;
    }

    private static ScalarTransition Fade() => new() { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) };

    private static Border Ring(double inset, Brush brush) => new()
    {
        Margin = new Thickness(inset),
        CornerRadius = new CornerRadius(Math.Max(0, Theme.Corner("Kitty.Corner.Card").TopLeft - inset)),
        BorderThickness = new Thickness(1),
        BorderBrush = brush,
        IsHitTestVisible = false,
    };
}
