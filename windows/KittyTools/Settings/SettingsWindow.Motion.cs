// 设置窗里的动效（PLAN-v44，设置焕新 A7，照 mac Settings/SettingsMotion.swift）：都很短，只有这几样——
// - 换页（侧栏换了一行）：新的一页淡入 0.12 s，不位移；侧栏选中照旧瞬时
// - 推进子页、详情页、插件的页：从右边 12 滑进来、同时淡入（settle 0.24 s）；返回照旧瞬时
// - 开关带出的子行：淡入（mac 是展开 0.24 s；WinUI 的行是一张张卡，量不出展开前的高，ponytail：只淡入）
// - 快捷键页按下哪个全局快捷键，那一行亮一块强调色、1.2 s 淡掉（mac rowFlash）
// 设置窗不在前台时（截图自检也是）不淡不滑：屏外拍到的就是停稳的样子。系统关了动画效果时只留淡入（Motion 自己管）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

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

    /// <summary>页头下面钉一块实时预览（功能关着时退淡）。建「高级…」表单时不画（表单盖着页面，预览在底下）。</summary>
    private void AddPreview(SettingsPreview.Scene scene, Feature? gate)
    {
        if (_buildingSheet)
        {
            return;
        }

        var preview = new SettingsPreview(scene, gate);
        _preview = preview;
        _pinned.Children.Add(preview.View);
        _pageStops.Add(preview.Stop);
    }

    /// <summary>插件页页头下面钉一块演示舞台（0.11.0「插件设置页的演示舞台」，DemoStage.cs）：打开这一页先演一遍；换页时停。</summary>
    private SettingsDemo AddDemo(SettingsDemo demo)
    {
        if (!_buildingSheet)
        {
            _pinned.Children.Add(demo.View);
            _pageStops.Add(demo.Stop);
            demo.PlayTour();
        }

        return demo;
    }

    /// <summary>这一行有演示：指针停上去时舞台一直演这一段，离开 0.3 s 回到静止帧（mac demoHover）。</summary>
    private static void DemoHover(FrameworkElement row, SettingsDemo demo, string scene)
    {
        row.PointerEntered += (_, _) => demo.Hover(scene);
        row.PointerExited += (_, _) => demo.Leave(scene);
    }

    /// <summary>预览画的那一项改了：预览从原来的样子过渡过去。</summary>
    private void RefreshPreview() => _preview?.Refresh();

    /// <summary>换页前：停下这一页开着的计时（预览、演示舞台）。</summary>
    private void StopPageMotion()
    {
        _preview = null;
        foreach (var stop in _pageStops)
        {
            stop();
        }

        _pageStops.Clear();
    }

    /// <summary>开关带出的子行露出来时淡入（mac $x.revealsRows）；收起时直接收。</summary>
    private static void Reveal(params UIElement[] rows)
    {
        foreach (var row in rows)
        {
            if (row is FrameworkElement element && element.Visibility == Visibility.Visible)
            {
                Motion.Appear(element);
            }
        }
    }

    /// <summary>全局快捷键按下了：正看着快捷键页时，那一行亮一下（看着别的页时不管）。</summary>
    private void OnHotKeyPressed(string action)
    {
        if (IsClosed || _currentPage != "hotkeys" || !_active && !AppWindow.IsVisible)
        {
            return;
        }

        if (_hotKeyCards.TryGetValue(action, out var card))
        {
            FlashRow(card);
        }
    }

    /// <summary>
    /// 一行上铺一块强调色、1.2 s 淡掉（mac 快捷键页 rowFlash）：合成层里一块子画面，盖在这一行上（22% 的强调色，字照样看得清），
    /// 圆角跟着这一行，淡完撤掉。
    /// </summary>
    private static void FlashRow(Border card)
    {
        if (card.XamlRoot is null || card.ActualWidth <= 0 || card.ActualHeight <= 0)
        {
            return;
        }

        try
        {
            var compositor = ElementCompositionPreview.GetElementVisual(card).Compositor;
            var accent = Theme.AccentColor;
            var sprite = compositor.CreateSpriteVisual();
            // 强调色 16%（mac rowFlash），字照样看得清
            sprite.Brush = compositor.CreateColorBrush(Windows.UI.Color.FromArgb(41, accent.R, accent.G, accent.B));
            sprite.Size = new Vector2((float)card.ActualWidth, (float)card.ActualHeight);
            var radius = (float)Math.Max(card.CornerRadius.TopLeft, card.CornerRadius.BottomLeft);
            if (radius > 0)
            {
                var shape = compositor.CreateRoundedRectangleGeometry();
                shape.Size = sprite.Size;
                shape.CornerRadius = new Vector2(radius);
                sprite.Clip = compositor.CreateGeometricClip(shape);
            }

            ElementCompositionPreview.SetElementChildVisual(card, sprite);
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 1f);
            // easeOut 1.2 s（mac Style.Curve.rowFlash）
            fade.InsertKeyFrame(1f, 0f, compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f)));
            fade.Duration = TimeSpan.FromSeconds(1.2);
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            sprite.StartAnimation("Opacity", fade);
            batch.End();
            batch.Completed += (_, _) =>
            {
                // 这一下淡完时还是它（没又按一次换成新的那块）才撤
                if (ReferenceEquals(ElementCompositionPreview.GetElementChildVisual(card), sprite))
                {
                    ElementCompositionPreview.SetElementChildVisual(card, null);
                }
            };
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.row-flash {ex.GetType().Name}");
        }
    }
}
