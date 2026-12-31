// 正在播放的封面（mac IslandMedia.IslandMediaArt）：两边那一小张和播放卡片上那一张都是它。没有封面画放歌那个程序的图标，再没有是一个音符。
// 换歌时前后都有封面才翻面：0.14 秒缓入转到侧立（90°），侧立的那一刻换成新的、摆到另一侧（−90°），再用 0.32 秒 / bounce 0.3 的弹簧转回来。
// 连着换歌时接着画正画着的那一张，不闪一下中间那张。系统关了动画效果时直接换。
// 左右滑切歌时上面闪一下箭头（mac IslandSkipArrow）：暗一层底 + 白色的下一首 / 上一首，0.5 秒，不跟着翻。
// 透视挂在外层（自己），转的是里层：合成器里视觉自己的 TransformMatrix 排在旋转前面，挂在同一层上没有近大远小。
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class MediaCover : Grid
{
    /// <summary>转到侧立要多久（mac Style.Curve.flipOut = easeIn 0.14 s）。</summary>
    private const int FlipOutMs = 140;

    /// <summary>侧立以后转回来（mac Style.Curve.flipIn）。</summary>
    private static readonly SpringSpec FlipIn = new(0.32, 0.3);

    private readonly Border _face;

    /// <summary>该画的那一张（正在翻时是新的那张，画面上还是旧的）。</summary>
    private ImageSource? _cover;
    private DispatcherQueueTimer? _side;
    private Border? _skip;
    private DispatcherQueueTimer? _skipOver;

    /// <summary>圆角跟着大小走（mac size × 0.225）。</summary>
    public MediaCover(double size)
    {
        var radius = size * 0.225;
        Width = size;
        Height = size;
        _face = new Border { CornerRadius = new CornerRadius(radius) };
        Children.Add(_face);
        // SwiftUI rotation3DEffect 的 perspective 0.4：视点离开 边长 ÷ 0.4
        var half = (float)(size / 2);
        var depth = Matrix4x4.Identity;
        depth.M34 = (float)(-0.4 / size);
        ElementCompositionPreview.GetElementVisual(this).TransformMatrix =
            Matrix4x4.CreateTranslation(-half, -half, 0) * depth * Matrix4x4.CreateTranslation(half, half, 0);
        Unloaded += (_, _) =>
        {
            // 只是挪到淡出的那一层（离开又马上进可视树）的不算
            if (!IsLoaded)
            {
                Settle();
            }
        };
    }

    /// <summary>画这一份：封面 → 程序的图标 → 音符；null = 什么都不画。</summary>
    public void Show(CapsuleMedia? media)
    {
        if (media?.Cover is not { } cover)
        {
            _cover = null;
            Settle();
            _face.Background = media is null ? null
                : media.AppIcon is { } icon ? new ImageBrush { ImageSource = icon, Stretch = Stretch.Uniform }
                : new SolidColorBrush(Windows.UI.Color.FromArgb(41, 255, 255, 255));
            _face.Child = media is null || media.AppIcon is not null ? null : new FontIcon
            {
                Glyph = NoticeHost.MusicGlyph,
                FontSize = Width * 0.5,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(204, 255, 255, 255)),
            };
            return;
        }

        if (ReferenceEquals(cover, _cover))
        {
            return;
        }

        var flips = _cover is not null && !Motion.Reduced && _face.XamlRoot is not null && _face.ActualWidth > 0;
        _cover = cover;
        if (!flips)
        {
            Settle();
            return;
        }

        if (_side?.IsRunning == true)
        {
            // 正往侧面转：转到侧立时换上的就是最新这张
            return;
        }

        var visual = ElementCompositionPreview.GetElementVisual(_face);
        visual.CenterPoint = new Vector3((float)(Width / 2), (float)(Height / 2), 0);
        visual.RotationAxis = Vector3.UnitY;
        var turn = visual.Compositor.CreateScalarKeyFrameAnimation();
        turn.InsertKeyFrame(1f, 90f, visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), Vector2.One));
        turn.Duration = TimeSpan.FromMilliseconds(FlipOutMs);
        visual.StartAnimation("RotationAngleInDegrees", turn);
        if (_side is null)
        {
            _side = DispatcherQueue.CreateTimer();
            _side.IsRepeating = false;
            _side.Interval = TimeSpan.FromMilliseconds(FlipOutMs);
            _side.Tick += (_, _) => TurnBack();
        }

        _side.Start();
    }

    /// <summary>闪一下箭头；半秒里又滑了一次就换成新的那个、从头数。</summary>
    public void Flash(string glyph)
    {
        if (_skip is null)
        {
            _skip = new Border
            {
                CornerRadius = _face.CornerRadius,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(115, 0, 0, 0)),
                IsHitTestVisible = false,
                Child = new FontIcon { FontSize = Width * 0.42, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) },
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(
                _skip, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            Children.Add(_skip);
            _skipOver = DispatcherQueue.CreateTimer();
            _skipOver.IsRepeating = false;
            _skipOver.Interval = TimeSpan.FromMilliseconds(500);
            _skipOver.Tick += (_, _) => Motion.Fade(_skip, 0f, MotionCurves.Of(MotionCurve.Snap)!.Value.Duration);
        }

        ((FontIcon)_skip.Child).Glyph = glyph;
        Motion.FadeIn(_skip, MotionCurves.Of(MotionCurve.Snap)!.Value.Duration);
        _skipOver!.Stop();
        _skipOver.Start();
    }

    /// <summary>侧立了：换成新的，从另一侧转回来。</summary>
    private void TurnBack()
    {
        Paint();
        var visual = ElementCompositionPreview.GetElementVisual(_face);
        visual.StopAnimation("RotationAngleInDegrees");
        visual.RotationAngleInDegrees = -90f;
        visual.StartAnimation("RotationAngleInDegrees", Motion.CurveTo(visual.Compositor, 0f, FlipIn));
    }

    /// <summary>不翻了：当场摆正、画该画的那一张。</summary>
    private void Settle()
    {
        _side?.Stop();
        var visual = ElementCompositionPreview.GetElementVisual(_face);
        visual.StopAnimation("RotationAngleInDegrees");
        visual.RotationAngleInDegrees = 0f;
        Paint();
    }

    private void Paint()
    {
        if (_cover is null)
        {
            return;
        }

        _face.Child = null;
        _face.Background = new ImageBrush { ImageSource = _cover, Stretch = Stretch.UniformToFill };
    }
}
