// 设置窗里的动效（PLAN-v44，设置焕新 A7，照 mac Settings/SettingsMotion.swift）：都很短，只有这几样——
// - 换页（侧栏换了一行）：新的一页淡入 0.12 s，不位移；侧栏选中照旧瞬时
// - 推进子页、详情页、插件的页：从右边 12 滑进来、同时淡入（settle 0.24 s）；返回照旧瞬时
// - 开关带出的子行：从 0 展开到量出来的高（settle 0.24 s）、同时淡入（mac revealsRows，PLAN-v44 复查外壳 5）
// - 快捷键页按下哪个全局快捷键，那一行底下亮一块强调色（比行四周大 3、圆角 6）、1.2 s 淡掉（mac rowFlash）
// - 指针停在挂了 PreviewHover 的行上，这一页的预览一轮一轮地演那一行的效果（mac .previews；节奏在 SettingsPreview）
// 设置窗不在前台时（截图自检也是）不淡不滑：屏外拍到的就是停稳的样子。系统关了动画效果时只留淡入（Motion 自己管）。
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
    /// <summary>上一次建好时侧栏选中的那一行、推进了几层：换页淡入、推进滑入就看它们变没变。</summary>
    private string? _arrivedPage;

    private int _arrivedDepth;

    /// <summary>这一页开着的、要在换页时停下的东西（预览舞台、演示舞台的计时）。</summary>
    private readonly List<Action> _pageStops = new();

    /// <summary>
    /// 页建好之后：换了一页就淡入（从「插件」进某个插件的设置页也算换页，同 mac：navigation.page 变了），同一页里推进深了一层就从右边滑进来。
    /// </summary>
    private void Arrive()
    {
        var page = _currentPage;
        var depth = RouteDepth();
        if (_active && AppWindow.IsVisible && _arrivedPage is not null)
        {
            if (page != _arrivedPage)
            {
                Motion.FadeIn(_pinned, MotionCurves.FadeInSeconds);
                Motion.FadeIn(_scroll, MotionCurves.FadeInSeconds);
            }
            else if (depth > _arrivedDepth)
            {
                Motion.Entrance(_pinned, MotionCurve.Settle, rise: 0, slide: 12);
                Motion.Entrance(_scroll, MotionCurve.Settle, rise: 0, slide: 12);
            }
        }

        _arrivedPage = page;
        _arrivedDepth = depth;
    }

    /// <summary>推进了几层：子页（怎么写脚本是两层）、详情、翻译服务详情各算一层；「高级…」是表单，不算；插件的页是换页。</summary>
    private int RouteDepth()
        => (_subpage is { } sub && sub != SettingsIndex.Advanced ? (sub == "script-guide" ? 2 : 1) : 0)
           + (_detail is not null ? 1 : 0)
           + (_serviceDetail is not null ? 1 : 0);

    /// <summary>这一页钉在页头下面的实时预览（设置焕新 A2）；改了相关的设置调 RefreshPreview。</summary>
    private SettingsPreview? _preview;

    /// <summary>上一次画的预览是哪一个场景、那时功能开没开：拨了页头的总开关整页重画时，新的预览从原来的样子退灰 / 回来（L266）。</summary>
    private (SettingsPreview.Scene Scene, bool On)? _previewGate;

    /// <summary>页头下面钉一块实时预览（功能关着时退淡、去色）。建「高级…」表单时不画（表单盖着页面，预览在底下）。</summary>
    private void AddPreview(SettingsPreview.Scene scene, Feature? gate)
    {
        if (_buildingSheet)
        {
            return;
        }

        var on = gate is not { } feature || Features.IsOn(feature);
        // 同一个场景、开关拨过了：先摆原来的透明度，再 settle 过去（mac PreviewGate .animation(settle, value: isOn)）
        var was = _previewGate is { } last && last.Scene == scene && last.On != on ? last.On : (bool?)null;
        _previewGate = (scene, on);
        var preview = new SettingsPreview(scene, gate, was);
        _preview = preview;
        _pinned.Children.Add(preview.View);
        _pageStops.Add(preview.Stop);
    }

    /// <summary>这一页钉着的演示舞台（设置窗进出前台时告诉它，DemoStage 只在前台演）。</summary>
    private SettingsDemo? _demo;

    /// <summary>
    /// 下一次建这一页的演示舞台时只演这一段（不演打开时那一整轮）：恢复默认这类改了设置又要整页重建的，建之前记下变了的那段（L618，
    /// mac 恢复默认后只演变了的那段）。AddDemo 用掉就清。
    /// </summary>
    private string? _demoReplay;

    /// <summary>插件页页头下面钉一块演示舞台（0.11.0「插件设置页的演示舞台」，DemoStage.cs）：打开这一页先演一遍；换页时停。</summary>
    private SettingsDemo AddDemo(SettingsDemo demo)
    {
        if (!_buildingSheet)
        {
            _pinned.Children.Add(demo.View);
            _pageStops.Add(demo.Stop);
            _demo = demo;
            if (_demoReplay is { } scene)
            {
                demo.Changed(scene);
            }
            else
            {
                demo.PlayTour();
            }
        }

        _demoReplay = null;
        return demo;
    }

    /// <summary>这一行有演示：指针停上去时舞台一直演这一段，离开 0.3 s 回到静止帧（mac demoHover）。</summary>
    private static void DemoHover(FrameworkElement row, SettingsDemo demo, string scene)
    {
        row.PointerEntered += (_, _) => demo.Hover(scene);
        row.PointerExited += (_, _) => demo.Leave(scene);
    }

    /// <summary>
    /// 这一行有演示（mac .previews）：指针停上去时这一页的预览一轮一轮地演它的效果，离开 0.3 s 后滑回静止帧（SettingsPreview.Hover / Leave）。
    /// 挂在预览建好之后建的行上（同一页 AddPreview 之后；「高级…」表单里是表单自己那块舞台）；这一页没有预览时什么都不挂。
    /// </summary>
    private T PreviewHover<T>(T row) where T : FrameworkElement
    {
        if (_preview is { } preview)
        {
            row.PointerEntered += (_, _) => preview.Hover();
            row.PointerExited += (_, _) => preview.Leave();
        }

        return row;
    }

    /// <summary>预览画的那一项改了：预览从原来的样子过渡过去（正停在行上演着时看完过渡再从头演）。</summary>
    private void RefreshPreview() => _preview?.Refresh();

    /// <summary>换页前：停下这一页开着的计时（预览、演示舞台）。</summary>
    private void StopPageMotion()
    {
        _preview = null;
        _demo = null;
        // 换到别的页：回来时预览照当时的开关直接画，不从离开时的样子过渡
        if (_currentPage != _arrivedPage)
        {
            _previewGate = null;
        }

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
