// 面板底栏、顶栏里的字钮和小图标钮的样子（PLAN-v76 panels R510，mac BarButtonStyle）：「粘贴 ↩」「操作 Ctrl+K」「设置」「退出」、齿轮、图钉……
// 平时只有字和图标；指上去垫一块 fill.hover，按下当场换成 fill.selected，松开淡掉（原来按一下像没点到）。
// 能点的是左右各多 reach、高 height 的一整块：按钮真的大一圈，多出来的宽用负外边距收回去，字的位置和间距不变；高收不回去，别超过那一条的高。
// 垫的那块底高 24、圆角 control，画在按钮里面（系统模板的底是整个按钮那么高）。
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools.Ui;

internal static class BarButton
{
    private const double FillHeight = 24;

    /// <summary>
    /// 给一颗已经放好内容的按钮换上这一套（Button、HyperlinkButton；摆进树之前调）。
    /// height：能点的高（面板底栏 36）；reach：左右各多出多少（底栏里各组隔 12，两边各 6 正好挨着、不叠）；dims：灰着时内容淡到一半。
    /// </summary>
    public static void Dress(ButtonBase button, double height = 36, double reach = 6, bool dims = true)
    {
        var label = button.Content as FrameworkElement ?? new TextBlock { Text = button.Content as string ?? string.Empty };
        button.Content = null;
        var own = label.Margin;
        label.Margin = new Thickness(own.Left + reach, own.Top, own.Right + reach, own.Bottom);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        var hover = Fill("Kitty.Fill.Hover", 10, height);
        var press = Fill("Kitty.Fill.Selected", 18, height);

        var face = new Grid();
        face.Children.Add(hover);
        face.Children.Add(press);
        face.Children.Add(label);

        // 系统自己的悬停底、按下底、灰着的底都清掉（要在套模板之前放进 Resources）；透明的照样接点按，空着才不接
        var clear = new SolidColorBrush(Colors.Transparent);
        var prefix = button is HyperlinkButton ? "HyperlinkButton" : "Button";
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed", "Disabled" })
        {
            button.Resources[$"{prefix}Background{state}"] = clear;
            button.Resources[$"{prefix}BorderBrush{state}"] = clear;
        }

        button.Background = clear;
        button.BorderThickness = new Thickness(0);
        button.Padding = new Thickness(0);
        button.MinWidth = 0;
        button.MinHeight = 0;
        button.Width = double.NaN;
        button.Height = height;
        button.Margin = new Thickness(-reach, 0, -reach, 0);
        button.VerticalAlignment = VerticalAlignment.Center;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        // 键盘焦点框跟着那块底，不是整个能点的高
        var inset = Math.Max(0, (height - FillHeight) / 2);
        button.FocusVisualMargin = new Thickness(0, inset, 0, inset);
        button.Content = face;

        button.RegisterPropertyChangedCallback(ButtonBase.IsPointerOverProperty, (_, _) => Motion.Hover(hover, button.IsPointerOver && !button.IsPressed));
        button.RegisterPropertyChangedCallback(ButtonBase.IsPressedProperty, (_, _) =>
        {
            if (button.IsPressed)
            {
                // 点得快时按下只有几十毫秒：淡入的话还没看见就松开了
                Motion.Unfade(press);
            }
            else
            {
                Motion.Hover(press, false);
            }

            Motion.Hover(hover, button.IsPointerOver && !button.IsPressed);
        });
        button.IsEnabledChanged += (_, _) => Dim();
        Dim();

        void Dim()
        {
            label.Opacity = button.IsEnabled || !dims ? 1 : 0.5;
            if (!button.IsEnabled)
            {
                Motion.Hover(hover, false);
                Motion.Hover(press, false);
            }
        }
    }

    /// <summary>换过样子的按钮里原来那份内容（字、键帽、图标）；没换过的就是它的 Content。</summary>
    public static FrameworkElement? Label(ContentControl button)
        => button.Content is Grid { Children: { Count: 3 } children } ? children[2] as FrameworkElement : button.Content as FrameworkElement;

    private static Border Fill(string key, byte fallbackAlpha, double height)
    {
        var fill = new Border
        {
            Height = Math.Min(height, FillHeight),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush(key, Theme.Argb(fallbackAlpha, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        // 翻译浮窗一直留着不重建：换了深浅色要重新取，不然白的底垫在浅色上看不见
        fill.ActualThemeChanged += (_, _) => fill.Background = Theme.Brush(key, Theme.Argb(fallbackAlpha, 0, 0, 0));
        ElementCompositionPreview.GetElementVisual(fill).Opacity = 0f;
        return fill;
    }
}
