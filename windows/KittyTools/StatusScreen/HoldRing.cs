// 按住退出的进度环（PLAN-v72，照 mac StatusScreenView 的 Circle().trim）：线宽 2.5、两头圆，从 12 点顺时针。按住 2 秒匀速走满（是进度不是装饰，
// 减弱动态效果时照走），松开按 snap 从眼下缩回去（减弱时直接回去）。合成层的路径描边，走的是 TrimEnd，不占 UI 线程。
// 以前是系统的 ProgressRing：线细、两头平，松开那一下当场没。
using System.Numerics;
using KittyTools.Core;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace KittyTools;

internal sealed partial class HoldRing : Grid
{
    /// <summary>线宽（DIP）；描边骑在圆上，外径比 side 大这么多（mac stroke 同）。</summary>
    private const float LineWidth = 2.5f;

    private readonly ShapeVisual _visual;
    private readonly CompositionPathGeometry _arc;
    private int _turn;

    /// <param name="side">圆的直径（DIP）：退出提示 20，不遮屏的胶囊 30。</param>
    /// <param name="track">没走到的那一圈画什么颜色（null = 不画，不遮屏的胶囊）。</param>
    public HoldRing(double side, Color? track)
    {
        Width = Height = side;
        IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        if (track is { } color)
        {
            Children.Add(new Ellipse { Stroke = new SolidColorBrush(color), StrokeThickness = LineWidth, Margin = new Thickness(-LineWidth / 2) });
        }

        var radius = (float)side / 2;
        var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        using var builder = new CanvasPathBuilder(CanvasDevice.GetSharedDevice());
        // 一段弧画不了整圈：分成右半圈、左半圈
        var center = new Vector2(radius, radius);
        builder.BeginFigure(radius, 0);
        builder.AddArc(center, radius, radius, -MathF.PI / 2, MathF.PI);
        builder.AddArc(center, radius, radius, MathF.PI / 2, MathF.PI);
        builder.EndFigure(CanvasFigureLoop.Open);
        _arc = compositor.CreatePathGeometry(new CompositionPath(CanvasGeometry.CreatePath(builder)));
        _arc.TrimEnd = 0f;
        var shape = compositor.CreateSpriteShape(_arc);
        shape.StrokeBrush = compositor.CreateColorBrush(Theme.BrandPink);
        shape.StrokeThickness = LineWidth;
        shape.StrokeStartCap = CompositionStrokeCap.Round;
        shape.StrokeEndCap = CompositionStrokeCap.Round;
        shape.Offset = new Vector2(LineWidth / 2, LineWidth / 2);
        _visual = compositor.CreateShapeVisual();
        _visual.Size = new Vector2((float)side + LineWidth, (float)side + LineWidth);
        _visual.Offset = new Vector3(-LineWidth / 2, -LineWidth / 2, 0);
        // 一点没走时圆头会剩一个点：整层藏着
        _visual.Opacity = 0f;
        _visual.Shapes.Add(shape);
        ElementCompositionPreview.SetElementChildVisual(this, _visual);
    }

    /// <summary>按住：从眼下匀速走满，一共 seconds 秒。</summary>
    public void Run(double seconds)
    {
        _turn++;
        _visual.Opacity = 1f;
        var compositor = _visual.Compositor;
        var fill = compositor.CreateScalarKeyFrameAnimation();
        fill.InsertKeyFrame(1f, 1f, compositor.CreateLinearEasingFunction());
        fill.Duration = TimeSpan.FromSeconds(seconds);
        _arc.StartAnimation("TrimEnd", fill);
    }

    /// <summary>取消：缩回去。</summary>
    public void Release()
    {
        var mine = ++_turn;
        if (MotionCurves.Effective(MotionCurve.Snap, Motion.Reduced) is not { } snap)
        {
            _arc.StopAnimation("TrimEnd");
            _arc.TrimEnd = 0f;
            _visual.Opacity = 0f;
            return;
        }

        var compositor = _visual.Compositor;
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        // 不回弹：冲过头是「负的一截」
        _arc.StartAnimation("TrimEnd", Motion.CurveTo(compositor, 0f, snap with { Bounce = 0 }));
        batch.End();
        batch.Completed += (_, _) =>
        {
            if (mine == _turn)
            {
                _visual.Opacity = 0f;
            }
        };
    }
}
