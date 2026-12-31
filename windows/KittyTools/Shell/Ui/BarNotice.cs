// 底栏左边的就地提示（PLAN-v7 §2.2，mac BarNoticeView）：成功是绿色圆底白勾 + secondary 字；警告（没记下来的复制、只复制了第 1 条）
// 是橙色三角 + secondary 字（PLAN-v39 / PLAN-v40 C4，mac .warning / .notice，三角是 systemOrange、字不上色）；能撤销的不带符号；「撤销」用 AccentText。
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools.Ui;

internal static class BarNotice
{
    /// <summary>换上、换下时缩到多小（mac 就地提示和左半换样子一律 .blurReplace + settle：缩一点、糊一下、淡变）。</summary>
    private const float LeavingScale = 0.96f;

    /// <summary>
    /// 换上：从小一点长到原大，沿 curve 淡进来（面板底栏是 settle，主界面端口 / IP 那一页是 snap）。
    /// ponytail: 没做那一下模糊：底栏背后是系统毛玻璃，盖一层背景画刷糊不到它，原来的字还会从底下透出来；要做得把提示先画成一张图再糊。
    /// </summary>
    public static void Arrive(FrameworkElement notice, MotionCurve curve = MotionCurve.Settle)
    {
        Motion.Grow(notice, LeavingScale, curve, anchorX: 0, fades: false);
        Motion.FadeUp(notice, curve);
    }

    /// <summary>换下：缩一点、淡掉，走完调 done。</summary>
    public static void Leave(FrameworkElement notice, Action done, MotionCurve curve = MotionCurve.Settle)
        => Motion.ShrinkOut(notice, LeavingScale, done, spring: MotionCurves.Of(curve));

    /// <param name="actionKey">动作的键（剪贴板的「撤销」是 Ctrl+Z）：画成键帽跟在动作后面，字和动作之间单独一个「·」（mac BarNoticeView.undo）。</param>
    public static StackPanel Create(
        string text, string? actionText = null, Action? action = null, bool success = true, bool warning = false, string? actionKey = null)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = actionKey is null ? 6 : 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (warning)
        {
            row.Children.Add(new FontIcon
            {
                Glyph = Glyphs.Warning,
                FontSize = 12,
                // mac systemOrange（PLAN-v39；不用 Windows 的 Caution 暗黄）
                Foreground = new SolidColorBrush(Theme.Value(0xFF9500, 0xFF9F0A)),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        else if (success)
        {
            var badge = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                // mac systemGreen（同下面的橙，不用 Windows 的暗绿：深色里白勾压在上面看不清）
                Background = new SolidColorBrush(Theme.Value(0x34C759, 0x30D158)),
                Child = new FontIcon
                {
                    Glyph = Glyphs.Check,
                    FontSize = 8,
                    Foreground = new SolidColorBrush(Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            // 对勾不弹：mac 写了 .symbolEffect(.bounce, value: text)，但提示一换字就是新的一条（.id），那一下从来不出
            row.Children.Add(badge);
        }

        row.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!string.IsNullOrWhiteSpace(actionText) && action is not null)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            content.Children.Add(new TextBlock
            {
                Text = actionText,
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                VerticalAlignment = VerticalAlignment.Center,
            });
            if (actionKey is not null)
            {
                row.Children.Add(new TextBlock
                {
                    Text = "·",
                    FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                    Foreground = Theme.TertiaryText(),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                content.Children.Add(KeyCap.Create(actionKey));
            }

            // HyperlinkButton 自带手形光标（mac .pointerStyle(.link)；WinUI 的 HyperlinkButton::Initialize），普通按钮要设光标得另写子类
            var button = new HyperlinkButton
            {
                Content = content,
                Padding = new Thickness(2, 0, 2, 0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(button, actionText);
            AutomationProperties.SetAutomationControlType(button, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Button);
            button.Click += (_, _) => action();
            row.Children.Add(button);
        }

        return row;
    }
}
