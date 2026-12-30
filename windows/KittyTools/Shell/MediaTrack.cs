// 播放卡片上的进度条（mac IslandMedia.IslandTrack / IslandScrubber）：一条 5 高的细条（白 18%），填封面的主色；鼠标停在卡片上、
// 按住拖着时变成 7 高、露出 11 的白圆点（snap）。放着歌每秒推一格，用一秒匀速走过去；拖着、点着跳时跟手、不做动画。
// 接鼠标、键盘和读屏的是盖在上面的系统 Slider：完全透明，圆钮中心走的那一段正好对着细条（两头各伸出去 ThumbInset）。
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace KittyTools;

internal sealed partial class MediaTrack : Grid
{
    /// <summary>接鼠标的高（mac 18，比细条高，好点）。</summary>
    private const double HitHeight = 18;
    private const double Thick = 7;
    private const float Thin = 5f / 7;
    private const double Dot = 11;

    /// <summary>系统 Slider 圆钮的半径：它的中心走不到控件两头。</summary>
    private const double ThumbInset = 9;

    /// <summary>系统 Slider 自己的高。</summary>
    private const double SliderHeight = 32;

    private readonly Grid _bar;
    private readonly Rectangle _fill;
    private readonly Grid _dotAt;
    private readonly Ellipse _dot;
    private double _fraction;
    private bool _lifted;

    public MediaTrack(Slider slider)
    {
        Height = HitHeight;
        _fill = new Rectangle { HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        _bar = new Grid
        {
            Height = Thick,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(46, 255, 255, 255)),
            CornerRadius = new CornerRadius(Thick / 2),
            Children = { _fill },
        };
        _dot = new Ellipse { Width = Dot, Height = Dot, Fill = new SolidColorBrush(Microsoft.UI.Colors.White) };
        // 位置归外层、大小和显隐归里层：两条动画各管各的
        _dotAt = new Grid
        {
            Width = Dot,
            Height = Dot,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Children = { _dot },
        };
        slider.Opacity = 0;
        slider.VerticalAlignment = VerticalAlignment.Center;
        slider.Margin = new Thickness(-ThumbInset, (HitHeight - SliderHeight) / 2, -ThumbInset, (HitHeight - SliderHeight) / 2);
        Children.Add(_bar);
        Children.Add(_dotAt);
        Children.Add(slider);
        ElementCompositionPreview.SetIsTranslationEnabled(_dotAt, true);
        Raise(false, moves: false);
        SizeChanged += (_, _) => Arrange(_fraction, glides: false);
    }

    /// <summary>填的颜色（封面的主色）。</summary>
    public void Paint(Windows.UI.Color tint) => _fill.Fill = new SolidColorBrush(tint);

    /// <summary>填到几成。glides：每秒往前推的那一格，匀速走一秒；拖着时传 false。</summary>
    public void Show(double fraction, bool glides)
    {
        fraction = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;
        if (Math.Abs(fraction - _fraction) > 0.00001)
        {
            Arrange(fraction, glides);
        }
    }

    /// <summary>变粗、露出圆点 / 变回来。</summary>
    public void Lift(bool lifted)
    {
        if (_lifted != lifted)
        {
            Raise(lifted, moves: _bar.IsLoaded);
        }
    }

    private void Raise(bool lifted, bool moves)
    {
        _lifted = lifted;
        if (moves)
        {
            Motion.Trade(_dot, lifted, 0.4f, moves: true);
        }
        else
        {
            // 当场摆好，不等 Loaded（Trade 会等）：排着的「藏起来」会盖掉后来的「露出来」
            var dot = ElementCompositionPreview.GetElementVisual(_dot);
            dot.CenterPoint = new Vector3((float)(Dot / 2), (float)(Dot / 2), 0);
            dot.Opacity = lifted ? 1f : 0f;
            dot.Scale = lifted || Motion.Reduced ? Vector3.One : new Vector3(0.4f, 0.4f, 1);
        }

        var visual = ElementCompositionPreview.GetElementVisual(_bar);
        visual.CenterPoint = new Vector3(0, (float)(Thick / 2), 0);
        var target = new Vector3(1, lifted ? 1 : Thin, 1);
        if (moves && MotionCurves.Effective(MotionCurve.Snap, Motion.Reduced) is { } spring)
        {
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, target, spring));
        }
        else
        {
            visual.StopAnimation("Scale");
            visual.Scale = target;
        }
    }

    /// <summary>布局当场摆到新位置，画面从原来那儿匀速走过去。</summary>
    private void Arrange(double fraction, bool glides)
    {
        var width = ActualWidth;
        var (from, to) = (width * _fraction, width * fraction);
        _fraction = fraction;
        _fill.Width = to;
        _dotAt.Margin = new Thickness(to - Dot / 2, 0, -Dot, 0);

        var fill = ElementCompositionPreview.GetElementVisual(_fill);
        var dot = ElementCompositionPreview.GetElementVisual(_dotAt);
        if (!glides || Motion.Reduced || !IsLoaded || to <= 0)
        {
            fill.StopAnimation("Scale.X");
            fill.Scale = Vector3.One;
            dot.StopAnimation("Translation");
            dot.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var compositor = fill.Compositor;
        var linear = compositor.CreateLinearEasingFunction();
        var grow = compositor.CreateScalarKeyFrameAnimation();
        grow.InsertKeyFrame(0f, (float)(from / to));
        grow.InsertKeyFrame(1f, 1f, linear);
        grow.Duration = TimeSpan.FromSeconds(1);
        fill.StartAnimation("Scale.X", grow);
        var move = compositor.CreateVector3KeyFrameAnimation();
        move.InsertKeyFrame(0f, new Vector3((float)(from - to), 0, 0));
        move.InsertKeyFrame(1f, Vector3.Zero, linear);
        move.Duration = TimeSpan.FromSeconds(1);
        dot.StartAnimation("Translation", move);
    }
}
