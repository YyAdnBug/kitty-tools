// 刘海两边的一个记号（PLAN-v67，mac IslandWings.mark / IslandActivityMark / IslandSourceMark / IslandRing）：正在播放是封面（暂停时暗一半）、
// 别的程序挂上来的是它的图标（说得出做到哪了外面再套一圈）、提醒自己的表情、一圈进度，不然是符号。左边那一只和同时露的第二件都是它。
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

/// <summary>两边能点的一块（记号、播放 / 暂停）：读屏当一颗按钮，「按下」它做 Invoked（mac accessibilityActions）；鼠标照旧由岛自己管。</summary>
internal partial class NoticeSpot : Grid
{
    /// <summary>null = 这会儿没有能做的。</summary>
    public Action? Invoked { get; set; }

    protected override AutomationPeer OnCreateAutomationPeer() => new NoticeSpotPeer(this);
}

internal sealed partial class NoticeSpotPeer(NoticeSpot owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider
{
    public void Invoke() => owner.Invoked?.Invoke();

    protected override AutomationControlType GetAutomationControlTypeCore() => owner.Invoked is null ? AutomationControlType.Text : AutomationControlType.Button;

    protected override string GetClassNameCore() => nameof(NoticeSpot);

    protected override object GetPatternCore(PatternInterface patternInterface)
        => patternInterface == PatternInterface.Invoke && owner.Invoked is not null ? this : base.GetPatternCore(patternInterface)!;
}

internal sealed partial class NoticeMark : NoticeSpot
{
    private readonly FontIcon _glyph = Centered(new FontIcon { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
    private readonly Border _emoji = Centered(new Border { Width = 15, Height = 15 });
    private readonly Border _icon = Centered(new Border());
    private readonly NoticeRing _ring = Centered(new NoticeRing());

    /// <summary>封面在里层：外层的透明度管「暂停时暗一半」，翻面的旋转在封面自己里面。</summary>
    private readonly Grid _coverBox = Centered(new Grid());
    private string? _emojiSymbol;
    private string? _iconPath;
    private bool _ringed;

    public NoticeMark()
    {
        Cover = new MediaCover(20);
        _coverBox.Children.Add(Cover);
        foreach (var part in new FrameworkElement[] { _glyph, _emoji, _coverBox, _icon, _ring })
        {
            part.Visibility = Visibility.Collapsed;
            Children.Add(part);
        }
    }

    public MediaCover Cover { get; }

    private static T Centered<T>(T element)
        where T : FrameworkElement
    {
        element.HorizontalAlignment = HorizontalAlignment.Center;
        element.VerticalAlignment = VerticalAlignment.Center;
        return element;
    }

    /// <summary>height：那一行多高（来源图标外面那一圈按它定大小）。</summary>
    public void Show(CapsuleActivity activity, double height)
    {
        var tint = activity.Media?.Tint ?? activity.Tint ?? Theme.AccentColor;
        double? progress = activity.Reading.Kind == CapsuleReadingKind.Fraction ? activity.Reading.Fraction : null;
        var icon = activity.Source is { Path: { } path } ? NoticeHost.SourceIcon(path, image =>
        {
            // 取图标的这一会儿可能已经换成别的了
            if (_iconPath == path)
            {
                _icon.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.Uniform };
            }
        }) : null;
        _iconPath = activity.Source?.Path;
        var emoji = activity.Media is null && _iconPath is null && activity.Emoji is { Length: > 0 } symbol ? symbol : null;
        Set(_coverBox, activity.Media is not null);
        Set(_icon, activity.Media is null && _iconPath is not null);
        Set(_emoji, emoji is not null);
        Set(_glyph, activity.Media is null && _iconPath is null && emoji is null && progress is null);
        if (activity.Media is { } media)
        {
            Cover.Show(media);
            Motion.IslandDim(_coverBox, media.Snapshot.IsPlaying ? 1f : 0.5f, 0.2);
        }
        else
        {
            Cover.Show(null);
        }

        if (emoji is not null && emoji != _emojiSymbol)
        {
            _emoji.Child = StatusEmoji.Still(emoji, 15, dark: true);
        }

        _emojiSymbol = emoji;
        _glyph.Glyph = activity.Glyph;
        _glyph.Foreground = new SolidColorBrush(tint);

        // 图标外面那一圈：外径 24，画出来的刘海只有 28 高，上下各留 2；图标 16，套着圈时收进圈里
        var outer = Math.Min(24, Math.Floor(height - 4));
        if (_iconPath is not null)
        {
            _icon.Width = _icon.Height = Math.Min(16, outer - 6);
            _icon.Background = icon is null ? null : new ImageBrush { ImageSource = icon, Stretch = Stretch.Uniform };
            _icon.Child = icon is null ? new FontIcon { Glyph = Glyphs.AppPlaceholder, FontSize = 13, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) } : null;
        }

        var rings = progress is not null && activity.Media is null && emoji is null;
        if (rings)
        {
            var around = _iconPath is not null;
            _ring.Size(around ? outer : 16.5, around ? 2 : 2.5);
            _ring.Show(progress!.Value, tint, animate: _ringed);
        }

        // 进度从无到有、从有到无只是那一圈淡入淡出（easeInOut .2），图标一直一样大
        if (rings != _ringed)
        {
            _ringed = rings;
            _ring.Visibility = Visibility.Visible;
            Motion.IslandDim(_ring, rings ? 1f : 0f, 0.2);
        }

        static void Set(UIElement element, bool shown) => element.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>一圈进度：底 white 0.18、填活动的颜色、圆头，从正上方顺时针，往前走用 0.2 秒匀速。</summary>
internal sealed partial class NoticeRing : Grid
{
    private readonly CompositionEllipseGeometry _track;
    private readonly CompositionEllipseGeometry _arc;
    private readonly CompositionSpriteShape _trackShape;
    private readonly CompositionSpriteShape _arcShape;
    private readonly ShapeVisual _visual;

    public NoticeRing()
    {
        var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        _visual = compositor.CreateShapeVisual();
        _track = compositor.CreateEllipseGeometry();
        _arc = compositor.CreateEllipseGeometry();
        _trackShape = compositor.CreateSpriteShape(_track);
        _trackShape.StrokeBrush = compositor.CreateColorBrush(Windows.UI.Color.FromArgb(46, 255, 255, 255));
        _arcShape = compositor.CreateSpriteShape(_arc);
        _arcShape.StrokeStartCap = _arcShape.StrokeEndCap = CompositionStrokeCap.Round;
        // 椭圆从右边（3 点钟）起：转到正上方
        _arcShape.RotationAngleInDegrees = -90;
        _visual.Shapes.Add(_trackShape);
        _visual.Shapes.Add(_arcShape);
        ElementCompositionPreview.SetElementChildVisual(this, _visual);
        Size(16.5, 2.5);
    }

    /// <summary>outer：外径（连线宽）。</summary>
    public void Size(double outer, double line)
    {
        Width = Height = outer;
        _visual.Size = new Vector2((float)outer);
        var (center, radius) = (new Vector2((float)(outer / 2)), new Vector2((float)((outer - line) / 2)));
        _track.Center = _arc.Center = _arcShape.CenterPoint = center;
        _track.Radius = _arc.Radius = radius;
        _trackShape.StrokeThickness = _arcShape.StrokeThickness = (float)line;
    }

    public void Show(double fraction, Windows.UI.Color tint, bool animate)
    {
        _arcShape.StrokeBrush = _arcShape.Compositor.CreateColorBrush(tint);
        var to = (float)(double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0);
        // 一点没走时圆头会画成一个点
        _arcShape.StrokeStartCap = _arcShape.StrokeEndCap = to > 0 ? CompositionStrokeCap.Round : CompositionStrokeCap.Flat;
        if (!animate || Motion.Reduced)
        {
            _arc.StopAnimation("TrimEnd");
            _arc.TrimEnd = to;
            return;
        }

        var walk = _arc.Compositor.CreateScalarKeyFrameAnimation();
        walk.InsertKeyFrame(1f, to, _arc.Compositor.CreateLinearEasingFunction());
        walk.Duration = TimeSpan.FromSeconds(0.2);
        _arc.StartAnimation("TrimEnd", walk);
    }
}
