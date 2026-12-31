// 自己画的窗口（晾衣绳、摄像头小窗、资源管理器右键的 .ico）上的图标：Win2D 按字体名只找得到系统里装着的字体，
// 找不到随包的 Resources/KittyIcons.ttf，所以把同一次生成的路径（IconPaths）直接填出来，样子和 XAML 里的 FontIcon 一样。
using System.Numerics;
using KittyTools.Core;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.UI;

namespace KittyTools;

internal static class IconShape
{
    /// <summary>画一个字，正中在 center；side 等于 FontIcon 的 FontSize（24 格缩成这么大）。字体里没有的不画。</summary>
    public static void Draw(CanvasDrawingSession ds, string glyph, Vector2 center, float side, Color color)
    {
        if (IconPaths.Of(glyph) is not { } data)
        {
            return;
        }

        using var builder = new CanvasPathBuilder(ds);
        builder.SetFilledRegionDetermination(CanvasFilledRegionDetermination.Winding);
        foreach (var figure in PathData.Parse(data).Figures)
        {
            builder.BeginFigure((float)figure.StartX, (float)figure.StartY);
            foreach (var segment in figure.Segments)
            {
                var first = new Vector2((float)segment.X1, (float)segment.Y1);
                var second = new Vector2((float)segment.X2, (float)segment.Y2);
                switch (segment.Command)
                {
                    case PathCommand.Line:
                        builder.AddLine(first);
                        break;
                    case PathCommand.Quadratic:
                        builder.AddQuadraticBezier(first, second);
                        break;
                    default:
                        builder.AddCubicBezier(first, second, new Vector2((float)segment.X3, (float)segment.Y3));
                        break;
                }
            }

            builder.EndFigure(CanvasFigureLoop.Closed);
        }

        using var shape = CanvasGeometry.CreatePath(builder);
        var before = ds.Transform;
        ds.Transform = Matrix3x2.CreateScale(side / 24) * Matrix3x2.CreateTranslation(center - new Vector2(side / 2)) * before;
        ds.FillGeometry(shape, color);
        ds.Transform = before;
    }
}
