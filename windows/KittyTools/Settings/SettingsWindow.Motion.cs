// 设置窗里的动效（PLAN-v53，照 mac 0.12.0 Settings/SettingsMotion.swift）：都很短，只有这几样——
// - 换页、推进子页和详情页、返回都瞬时（mac 2026-12-15 用户拍板去掉 0.12 s 淡入和从右边 12 滑进来的那段：新的一页本来就要建一会儿，
//   建好了还从透明淡进来，点了更像没反应）。别再给整页加透明度、位移动画
// - 开关带出的子行：从 0 展开到量出来的高（settle 0.24 s）、同时淡入（mac revealsRows，PLAN-v44 复查外壳 5）
// - 快捷键页按下哪个全局快捷键，那一行底下亮一块强调色（比行四周大 3、圆角 6）、1.2 s 淡掉（mac rowFlash）
// 设置里不做演示（mac 2026-12-21 用户：「把所有演示动画的功能都删掉，只保留这些切换的演示 icon」，PLAN-v53）：没有页头钉着的预览、插件页的舞台、
// 停上去才演的行；要一眼看懂的多选一用缩略图（Thumbnails.cs，静态），声音的行放试听，空列表的猫留着。
// 设置窗不在前台时（截图自检也是）不动：屏外拍到的就是停稳的样子。系统关了动画效果时只留淡入（Motion 自己管）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>
    /// 这一页开着的计时、挂在别处的监听（保持唤醒每分钟刷一次「还剩」、录制页看着麦克风插拔）怎么停：重建、换页、窗口真的关掉时挨个跑一遍。
    /// 剪贴板、快捷键两页切走后先放着（.Pages.cs）：在它们上面挂了东西，回来时要再挂一次（PageForm.Returns）。
    /// </summary>
    private readonly List<Action> _pageStops = new();

    /// <summary>重建、换页、关窗前：停下这一页开着的。</summary>
    private void StopPageTimers()
    {
        foreach (var stop in _pageStops)
        {
            stop();
        }

        _pageStops.Clear();
    }

    /// <summary>
    /// 开关带出的子行露出来时从 0 展开到自己的高、同时淡入（mac $x.revealsRows：高度 settle 0.24 s，PLAN-v44 复查外壳 5）；收起时直接收。
    /// 调用方先把 Visibility 设好再调（各页带出子行的开关都用它，不整页重建）。窗口在后台、还没排过版时只淡入。
    /// </summary>
    private void Reveal(params UIElement[] rows)
    {
        var animate = _active && AppWindow.IsVisible;
        foreach (var row in rows)
        {
            if (row is not FrameworkElement element || element.Visibility != Visibility.Visible)
            {
                continue;
            }

            if (!animate)
            {
                continue;
            }

            var width = (VisualTreeHelper.GetParent(element) as FrameworkElement)?.ActualWidth ?? 0;
            if (width > 0 && double.IsNaN(element.Height))
            {
                // 量出展开后的高（不算外边距：连进框里的行上边距是负的）
                element.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
                var height = element.DesiredSize.Height - element.Margin.Top - element.Margin.Bottom;
                if (height > 0.5)
                {
                    Motion.HeightFrom(element, 0, height, MotionCurve.Settle);
                }
            }

            Motion.Appear(element);
        }
    }

    /// <summary>全局快捷键按下了：正看着的这一页有它的录制框时，那一行亮一下（mac 是录制框那一行自己亮；换页时 _hotKeyCards 清空）。</summary>
    private void OnHotKeyPressed(string action)
    {
        if (IsClosed || !_active && !AppWindow.IsVisible)
        {
            return;
        }

        if (_hotKeyCards.TryGetValue(action, out var card))
        {
            FlashRow(card);
        }
    }

    /// <summary>
    /// 一行底下铺一块强调色、1.2 s 淡掉（mac 快捷键页 rowFlash：强调色 16%、画在行底下、比行四周大 3、圆角 6，easeOut，L532）：
    /// 插在行里那张 Grid 的最底下（字照样在上面），淡完撤掉。连着按两下：换上新的一块。
    /// </summary>
    private static void FlashRow(Border card)
    {
        if (card.XamlRoot is null || card.Child is not Grid row)
        {
            return;
        }

        foreach (var old in row.Children.OfType<Border>().Where(child => child.Name == SettingsUi.FlashName).ToList())
        {
            row.Children.Remove(old);
        }

        var accent = Theme.AccentColor;
        var flash = new Border
        {
            Name = SettingsUi.FlashName,
            // 从行的外沿再往外 3（抵掉内边距）
            Margin = new Thickness(-card.Padding.Left - 3, -card.Padding.Top - 3, -card.Padding.Right - 3, -card.Padding.Bottom - 3),
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(41, accent.R, accent.G, accent.B)),
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAccessibilityView(flash, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        Grid.SetColumnSpan(flash, Math.Max(1, row.ColumnDefinitions.Count));
        Grid.SetRowSpan(flash, Math.Max(1, row.RowDefinitions.Count));
        row.Children.Insert(0, flash);
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(flash);
            var compositor = visual.Compositor;
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 1f);
            // easeOut 1.2 s（mac Style.Curve.rowFlash）
            fade.InsertKeyFrame(1f, 0f, compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f)));
            fade.Duration = TimeSpan.FromSeconds(1.2);
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            visual.StartAnimation("Opacity", fade);
            batch.End();
            batch.Completed += (_, _) => row.Children.Remove(flash);
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.row-flash {ex.GetType().Name}");
            row.Children.Remove(flash);
        }
    }
}
