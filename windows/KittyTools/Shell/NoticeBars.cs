// 正在播放的跳动条（PLAN-v67，mac IslandMedia.IslandBars）：5 根、宽 2、间隔 2、最高 14，以中线为轴上下对称地长（波形的样子，中间高两头矮）。
// 高低是听来的（NoticeAudio.cs，一拍 50 毫秒），两拍之间由合成器的动画补、本进程不逐帧画。以前那个一直来回弹的假动画删了：
// 听不了、系统关了动画效果、设置里关着时摆着不动，不拿假的顶上。
// 改几何的高、不用缩放：缩放会把圆头一起压扁，矮的时候成了小方块；最矮是一个圆点。
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

namespace KittyTools;

internal sealed partial class NoticeBars : Grid
{
    public const double BarsWidth = 5 * 2 + 4 * 2;
    public const double BarsHeight = 14;

    private readonly CompositionRoundedRectangleGeometry[] _bars = new CompositionRoundedRectangleGeometry[SoundBands.Count];
    private readonly CompositionSpriteShape[] _shapes = new CompositionSpriteShape[SoundBands.Count];
    private bool _moving;

    /// <summary>这会儿画的是听来的高低：换回静止的样子时滑过去，不跳一下。</summary>
    private bool _live;
    private bool _shown = true;
    private bool _covered;

    public NoticeBars()
    {
        Width = BarsWidth;
        Height = BarsHeight;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(this, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        var visual = compositor.CreateShapeVisual();
        visual.Size = new Vector2((float)BarsWidth, (float)BarsHeight);
        for (var bar = 0; bar < _bars.Length; bar++)
        {
            _bars[bar] = compositor.CreateRoundedRectangleGeometry();
            _bars[bar].CornerRadius = Vector2.One;
            _shapes[bar] = compositor.CreateSpriteShape(_bars[bar]);
            visual.Shapes.Add(_shapes[bar]);
        }

        ElementCompositionPreview.SetElementChildVisual(this, visual);
        Draw(BarLevels.Rest, 0);
        Loaded += (_, _) => NoticeAudio.Viewer(this);
        Unloaded += (_, _) => NoticeAudio.Viewer(this);
    }

    /// <summary>要跟着声音跳：在放着、动画没关、真挂在露着的窗口上（换成别的东西、窗口收了、全屏藏着时都不算）。</summary>
    public bool WantsSound => _moving && _shown && !_covered && !Motion.Reduced && IsLoaded;

    /// <summary>窗口隐身着（那块屏上正全屏、副本被真的那座盖着）：不听。</summary>
    public bool Covered
    {
        set
        {
            _covered = value;
            NoticeAudio.Viewer(this);
        }
    }

    /// <summary>moving：在播且速率大于 0。shown：这一组这会儿看得见（指针停上去换成播放钮时还算看得见）。</summary>
    public void Show(bool moving, bool shown, Windows.UI.Color color)
    {
        var fill = _shapes[0].Compositor.CreateColorBrush(color);
        foreach (var shape in _shapes)
        {
            shape.FillBrush = fill;
        }

        (_moving, _shown) = (moving, shown);
        NoticeAudio.Viewer(this);
        Levels(WantsSound ? NoticeAudio.Current : null);
    }

    /// <summary>听来的五根高低，一拍一次；null = 没在听，摆静止的样子。</summary>
    public void Levels(double[]? levels)
    {
        if (levels is not null && !WantsSound)
        {
            return;
        }

        Draw(levels ?? (_moving ? BarLevels.Lively : BarLevels.Rest), levels is not null ? 0.06 : _live ? 0.2 : 0);
        _live = levels is not null;
    }

    private void Draw(double[] heights, double seconds)
    {
        for (var bar = 0; bar < _bars.Length; bar++)
        {
            var height = Math.Max(BarsHeight * heights[bar], 2);
            var size = new Vector2(2, (float)height);
            var offset = new Vector2(bar * 4, (float)((BarsHeight - height) / 2));
            Set(_bars[bar], "Size", size, value => _bars[bar].Size = value);
            Set(_bars[bar], "Offset", offset, value => _bars[bar].Offset = value);
        }

        void Set(CompositionObject target, string property, Vector2 to, Action<Vector2> assign)
        {
            if (seconds <= 0)
            {
                target.StopAnimation(property);
                assign(to);
                return;
            }

            var move = target.Compositor.CreateVector2KeyFrameAnimation();
            move.InsertKeyFrame(1f, to, target.Compositor.CreateLinearEasingFunction());
            move.Duration = TimeSpan.FromSeconds(seconds);
            target.StartAnimation(property, move);
        }
    }
}
