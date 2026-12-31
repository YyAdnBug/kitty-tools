// 设置窗里的动效（PLAN-v53，照 mac 0.12.0 Settings/SettingsMotion.swift）：都很短，只有这几样——
// - 换页、推进子页和详情页、返回都瞬时（mac 2026-12-15 用户拍板去掉 0.12 s 淡入和从右边 12 滑进来的那段：新的一页本来就要建一会儿，
//   建好了还从透明淡进来，点了更像没反应）。别再给整页加透明度、位移动画
// - 开关带出的子行：在 0 和量出来的高之间展开、收起（settle 0.24 s）、同时淡入淡出（mac revealsRows，Motion.Fold，PLAN-v73）；
//   只有 mac 写了 revealsRows 的那几个开关，别的跟着选项换的行当场换
// - 快捷键页按下哪个全局快捷键，那一行底下亮一块强调色（四周大 6、圆角 6）、1.2 s 淡掉（mac rowFlash）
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
    /// 跟着开关、选项露出 / 收起的行（mac Form 里的 if）：显隐真变了才动，变了就把这一页的框重连一遍。
    /// animate：mac 写了 $x.revealsRows 的那几个开关（高度和透明度 settle 0.24 s，展开收起都走，Motion.Fold），别的当场换；窗口在后台时也当场换。
    /// </summary>
    private void ShowRows(bool animate, params (FrameworkElement Row, bool Shown)[] rows)
    {
        var moves = animate && _active && AppWindow.IsVisible;
        var changed = rows.Where(entry => Motion.IsUnfolded(entry.Row) != entry.Shown).ToList();
        if (changed.Count == 0)
        {
            return;
        }

        foreach (var (row, shown) in changed)
        {
            // 收完了才 Collapsed，那时框再连一遍
            Motion.Fold(row, shown, moves, moves && !shown ? JoinRows : null, SettingsUi.RowContent(row));
        }

        JoinRows();

        void JoinRows()
        {
            if (!IsClosed)
            {
                SettingsUi.GroupCards(_content, _content.Spacing);
            }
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
    /// 一行底下铺一块强调色、1.2 s 淡掉（mac 快捷键页 rowFlash：强调色 16%、画在行底下、比行里的东西四周大 6、圆角 6，easeOut，L532）：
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
            // 比行里的东西四周大 6（mac padding(-6)，和搜索描的那一圈一样大）
            Margin = new Thickness(-6),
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
