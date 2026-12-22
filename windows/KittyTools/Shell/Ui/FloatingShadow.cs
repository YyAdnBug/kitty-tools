// 面板里浮起来的卡片的阴影（mac floatingShadow：黑 0.25、模糊 18、下移 8；动作菜单和剪贴板的对话框同一档）。
// 不用 ThemeShadow + Translation Z：浮在列表上时它让点击落到后面的条目上（2026-10-28 用户报点菜单穿透）。
// 这里是一块不接鼠标的空画布，合成层的 DropShadow 挂在它上面，位置、大小跟着那张卡（Follow）。
using System.Numerics;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;

namespace KittyTools.Ui;

internal sealed partial class FloatingShadow : Canvas
{
    private SpriteVisual? _shadow;

    public FloatingShadow() => IsHitTestVisible = false;

    /// <summary>挪到 <paramref name="card"/> 现在的位置、一样大（第一次调时建）；布局变了再调一次。两个都进了可视树才有事做。</summary>
    public void Follow(FrameworkElement card)
    {
        if (XamlRoot is null || card.XamlRoot is null)
        {
            return;
        }

        try
        {
            if (_shadow is null)
            {
                var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
                var shadow = compositor.CreateDropShadow();
                shadow.BlurRadius = 18;
                shadow.Offset = new Vector3(0, 8, 0);
                shadow.Color = Color.FromArgb(64, 0, 0, 0);
                _shadow = compositor.CreateSpriteVisual();
                _shadow.Shadow = shadow;
                ElementCompositionPreview.SetElementChildVisual(this, _shadow);
            }

            var at = card.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point(0, 0));
            _shadow.Offset = new Vector3((float)at.X, (float)at.Y, 0);
            _shadow.Size = new Vector2((float)card.ActualWidth, (float)card.ActualHeight);
        }
        catch (Exception ex)
        {
            Log.Warn($"shadow.failed {ex.GetType().Name}");
        }
    }
}
