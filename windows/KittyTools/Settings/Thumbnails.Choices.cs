// 原来是开关、下拉加一句说明，PLAN-v73 改成缩略图的几行（照 mac Settings/ChoiceThumbnails.swift）：叫出晾衣绳、悬停时识别、框选时保持屏幕原色、
// 只冻结鼠标所在的屏幕（设置 › 截图），选中时原地展开预览、列表里直接显示图片（设置 › 剪贴板）；最后是平滑滚动「屏幕边上的滚轮」那一整块（EdgeMap）。
// 坐标照 mac 原样（72 × 46 的一小块桌面，图里不写字，强调色的是这一项说的那一块）；桌面的底边是任务栏（mac 是顶上一条菜单栏）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal static partial class Thumbnails
{
    private static Color Gray(double white) => Color.FromArgb(255, (byte)Math.Round(white * 255), (byte)Math.Round(white * 255), (byte)Math.Round(white * 255));

    private static Color Accent(double opacity) => Color.FromArgb((byte)Math.Round(opacity * 255), Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B);

    /// <summary>圆角的一块纯色。</summary>
    private static Rectangle Fill(double width, double height, Color color, double radius = 0)
        => new() { Width = width, Height = height, RadiusX = radius, RadiusY = radius, Fill = new SolidColorBrush(color) };

    /// <summary>
    /// 叫出晾衣绳：屏幕顶边哪一段亮着（中间是刘海岛占着的那块），下面垂着绳子；不用悬停的是一个键帽。
    /// 顶上那条在 mac 是放大的菜单栏（9 高），Windows 没有菜单栏，画的是屏幕最上沿的一道（6 高）。
    /// </summary>
    public static FrameworkElement ClotheslineReveal(ClotheslineReveal reveal)
    {
        const double edge = 6;
        var desk = Desk();
        Place(desk, Fill(Width, edge, White(0.45)), 0, 0);
        if (reveal is Core.ClotheslineReveal.Left or Core.ClotheslineReveal.Whole)
        {
            Place(desk, Fill(29, edge, Theme.AccentColor), 0, 0);
        }

        if (reveal is Core.ClotheslineReveal.Right or Core.ClotheslineReveal.Whole)
        {
            Place(desk, Fill(29, edge, Theme.AccentColor), 43, 0);
        }

        Place(desk, new Border { Width = 14, Height = 8, CornerRadius = new CornerRadius(0, 0, 2, 2), Background = new SolidColorBrush(Colors.Black) }, 29, 0);
        if (reveal == Core.ClotheslineReveal.Off)
        {
            var cap = ShadowBlock(20, 18, 4);
            cap.Children.Add(new FontIcon { Glyph = Glyphs.Keyboard, FontSize = 11, Foreground = new SolidColorBrush(Gray(0.25)) });
            Place(desk, cap, 26, 19);
            return desk;
        }

        var rope = new PathFigure { StartPoint = new Point(6, 13) };
        rope.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(36, 23), Point2 = new Point(66, 13) });
        var line = new PathGeometry();
        line.Figures.Add(rope);
        desk.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Data = line, Stroke = new SolidColorBrush(White(0.95)), StrokeThickness = 0.8 });
        foreach (var (x, angle) in new[] { (18.0, 4.0), (39.0, -3.0) })
        {
            // 挂着的那两张绕自己中间转（mac rotationEffect）
            Place(desk, ShadowBlock(14, 11, 1.5), x, 19).RenderTransform = new RotateTransform { Angle = angle, CenterX = 7, CenterY = 5.5 };
        }

        Place(desk, Cursor(), reveal == Core.ClotheslineReveal.Right ? 58 : 12, 3);
        return desk;
    }

    /// <summary>悬停时识别（ElementChoice 的先后：整扇窗口 / 窗口里的元素 / 网页里的也认）：指针停着的地方框出哪一块。</summary>
    public static FrameworkElement ElementDetection(int choice)
    {
        var desk = Desk();
        Place(desk, ShadowBlock(48, 31, 2.5), 12, 9);
        if (choice == 2)
        {
            // 浏览器：顶上一条地址栏，下面两块内容
            Place(desk, Line(30, 3, Gray(0.85)), 21, 12);
            Place(desk, Fill(19, 17, Gray(0.82), 1), 15, 19);
            Place(desk, Fill(19, 17, Gray(0.82), 1), 38, 19);
            Mark(21, 19, 37, 18);
            Place(desk, Cursor(), 46, 26);
            return desk;
        }

        // 普通窗口：左边一列侧栏，右边内容
        for (var index = 0; index < 4; index++)
        {
            Place(desk, Line(10, 2, Gray(0.72)), 15, 14.5 + index * 6);
        }

        Place(desk, Fill(27, 23, Gray(0.85), 1), 30, 13);
        if (choice == 1)
        {
            Mark(14, 6, 13, 18.5);
            Place(desk, Cursor(), 21, 21);
        }
        else
        {
            Mark(50, 33, 11, 8);
            Place(desk, Cursor(), 40, 21);
        }

        return desk;

        void Mark(double width, double height, double x, double y) => Place(desk, new Rectangle
        {
            Width = width,
            Height = height,
            RadiusX = 1.5,
            RadiusY = 1.5,
            Fill = new SolidColorBrush(Accent(0.18)),
            Stroke = new SolidColorBrush(Theme.AccentColor),
            StrokeThickness = 1.4,
        }, x, y);
    }

    /// <summary>框选时的屏幕：选区外压暗 / 原样。</summary>
    public static FrameworkElement KeepsColors(bool keeps)
    {
        var desk = Desk();
        Place(desk, ShadowBlock(46, 29, 2.5), 13, 10);
        // 四条颜色是画面里的东西（mac 系统的红橙绿蓝），不跟强调色
        var colors = new[] { Color.FromArgb(255, 255, 59, 48), Color.FromArgb(255, 255, 149, 0), Color.FromArgb(255, 52, 199, 89), Color.FromArgb(255, 0, 122, 255) };
        for (var index = 0; index < colors.Length; index++)
        {
            Place(desk, Fill(7, 16, colors[index]), 18 + index * 10, 16);
        }

        if (!keeps)
        {
            var shade = new GeometryGroup { FillRule = FillRule.EvenOdd };
            shade.Children.Add(new RectangleGeometry { Rect = new Rect(0, 0, Width, Height) });
            shade.Children.Add(new RectangleGeometry { Rect = new Rect(25, 13, 22, 22) });
            desk.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Data = shade, Fill = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)) });
        }

        // 白边外面垫一圈细的深色，压在白窗口上也看得见（mac 是一片很小的影子）
        Place(desk, new Rectangle { Width = 23, Height = 23, Stroke = new SolidColorBrush(Color.FromArgb(77, 0, 0, 0)), StrokeThickness = 0.5 }, 24.5, 12.5);
        Place(desk, new Rectangle { Width = 22, Height = 22, Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 1 }, 25, 13);
        return desk;
    }

    /// <summary>冻结哪几块屏：框选中的屏压暗、画着选区；没冻的那块照常放视频。</summary>
    public static FrameworkElement FrozenScreens(bool onlyPointer)
    {
        var desk = Desk();
        Screen(5, frozen: true);
        Screen(38, frozen: !onlyPointer);
        Place(desk, new Rectangle { Width = 14, Height = 9, Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 0.9 }, 10, 16);
        Place(desk, Cursor(), 23, 24);
        return desk;

        void Screen(double x, bool frozen)
        {
            var screen = ShadowBlock(29, 19, 1.5);
            screen.Children.Add(frozen
                ? Fill(29, 19, Color.FromArgb(140, 0, 0, 0), 1.5)
                : new FontIcon { Glyph = Glyphs.Play, FontSize = 9, Foreground = new SolidColorBrush(Theme.AccentColor) });
            Place(desk, screen, x, 12);
            Place(desk, Fill(2.5, 4, Gray(0.55)), x + 13.25, 31);
            Place(desk, Line(10, 1.5, Gray(0.55)), x + 9.5, 35);
        }
    }

    /// <summary>剪贴板列表里选中的那一条：原地展开成一张大卡 / 只高亮。</summary>
    public static FrameworkElement ClipboardLens(bool expands)
    {
        var desk = Desk();
        // 面板 46 × 36（mac 从 y 7 起，底边落在 43；这里底边是任务栏，往上挪 2）
        Place(desk, ShadowBlock(46, 34, 2.5), 13, 5);
        var top = 7.0;
        Row(24);
        var card = expands ? 17.0 : 6.0;
        Place(desk, Fill(42, card, Theme.AccentColor, 1.5), 15, top);
        var lit = Color.FromArgb(230, Theme.OnAccentColor.R, Theme.OnAccentColor.G, Theme.OnAccentColor.B);
        var widths = expands ? new[] { 28.0, 32.0, 20.0 } : new[] { 28.0 };
        // 里面的几条（每条占 4、间距 2）在那块里上下居中
        var inner = top + (card - (widths.Length * 4 + (widths.Length - 1) * 2)) / 2;
        for (var index = 0; index < widths.Length; index++)
        {
            Place(desk, Line(widths[index], 2, lit), 17, inner + 1 + index * 6);
        }

        top += card + 2;
        Row(20);
        if (!expands)
        {
            Row(30);
            Row(16);
        }

        return desk;

        void Row(double width)
        {
            Place(desk, Line(width, 2, Gray(0.72)), 17, top + 1);
            top += 6;
        }
    }

    /// <summary>剪贴板列表里的图片：一张小图 / 行首一个小方块。</summary>
    public static FrameworkElement ClipboardImageRows(bool shows)
    {
        var desk = Desk();
        Place(desk, ShadowBlock(46, 34, 2.5), 13, 5);
        var top = 8.0;
        Row(26);
        if (shows)
        {
            Place(desk, Picture(34, 15), 17, top);
            top += 19;
        }
        else
        {
            Place(desk, Picture(5, 5), 17, top);
            Place(desk, Line(18, 2, Gray(0.72)), 25, top + 1.5);
            top += 9;
        }

        Row(22);
        if (!shows)
        {
            Row(28);
        }

        return desk;

        void Row(double width)
        {
            Place(desk, Fill(5, 5, Gray(0.82), 1), 17, top);
            Place(desk, Line(width, 2, Gray(0.72)), 25, top + 1.5);
            top += 9;
        }

        // 一张照片：天和山
        static Border Picture(double width, double height)
        {
            var figure = new PathFigure { StartPoint = new Point(0, height), IsClosed = true, IsFilled = true };
            var ridge = new PolyLineSegment();
            foreach (var (x, y) in new[] { (0.35, 0.4), (0.55, 0.7), (0.72, 0.5), (1.0, 1.0) })
            {
                ridge.Points.Add(new Point(width * x, height * y));
            }

            figure.Segments.Add(ridge);
            var hills = new PathGeometry();
            hills.Figures.Add(figure);
            return new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(1.2),
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = Accent(0.55), Offset = 0 },
                        new GradientStop { Color = Theme.AccentColor, Offset = 1 },
                    },
                },
                Child = new Microsoft.UI.Xaml.Shapes.Path { Data = hills, Fill = new SolidColorBrush(White(0.85)) },
            };
        }
    }

    /// <summary>便签那叠平时的样子（mac NoteDeckThumbnail 的 rest）：0 缩成一颗药丸 / 1 一直展开（同 Deck）/ 2 什么都不画。</summary>
    public static FrameworkElement DeckRest(int rest, string edge, string style, string size)
    {
        if (rest == 1)
        {
            return Deck(edge, style, size);
        }

        var desk = Desk();
        if (rest == 2)
        {
            return desk;
        }

        // 深色竖胶囊，里面一张便签一道色条；离屏幕边 1.5
        var scale = size switch
        {
            "small" => 0.8,
            "large" => 1.25,
            _ => 1.0,
        };
        var (width, height) = (5.5 * scale, (Papers.Length * 4 + (Papers.Length - 1) * 1.5 + 3) * scale);
        var (x, y) = (edge == "left" ? 1.5 : Width - 1.5 - width, (Height - 4 - height) / 2);
        Place(desk, Fill(width, height, Gray(0.15), width / 2), x, y);
        for (var index = 0; index < Papers.Length; index++)
        {
            Place(desk, Fill(2.5 * scale, 4 * scale, Papers[index], 1.25 * scale), x + 1.5 * scale, y + (1.5 + index * 5.5) * scale);
        }

        return desk;
    }

    // ---- 屏幕边上的滚轮（mac Settings/PlaceMap.swift 的 EdgeMap）

    /// <summary>
    /// 画一块屏幕，四条边各挨着一个下拉：设了的那条边亮起来、画上做什么和哪头是加。上 / 左 · 图 · 右 / 下，竖着隔 6、横着隔 8；左右两列一样宽，图才在正中。
    /// 图只是给眼睛看的（读屏跳过），键盘和读屏用的是那四个下拉。换的时候当场变，不做动画（同 mac）。
    /// titles、hints 按 ScreenEdge 取；current / changed 读写一条边做什么。
    /// </summary>
    public static FrameworkElement EdgeMap(IReadOnlyList<EdgeEffect> effects, string[] names, Func<ScreenEdge, string> title, Func<ScreenEdge, string> hint,
        Func<ScreenEdge, EdgeEffect> current, Action<ScreenEdge, EdgeEffect> changed)
    {
        var picture = new Grid
        {
            Width = 184,
            Height = 114,
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(0.5),
            Background = Desk().Background,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(picture, AccessibilityView.Raw);
        void Paint()
        {
            picture.Children.Clear();
            foreach (var edge in new[] { ScreenEdge.Left, ScreenEdge.Right, ScreenEdge.Top, ScreenEdge.Bottom })
            {
                picture.Children.Add(Strip(edge, current(edge)));
            }
        }

        Paint();
        ComboBox Menu(ScreenEdge edge)
        {
            var combo = SettingsUi.Combo(names, Math.Max(0, IndexOf(current(edge))), index =>
            {
                changed(edge, effects[Math.Clamp(index, 0, effects.Count - 1)]);
                Paint();
            }, title(edge));
            combo.MinWidth = 0;
            AutomationProperties.SetHelpText(combo, hint(edge));
            return combo;
        }

        int IndexOf(EdgeEffect effect)
        {
            for (var index = 0; index < effects.Count; index++)
            {
                if (effects[index] == effect)
                {
                    return index;
                }
            }

            return -1;
        }

        var middle = new Grid { ColumnSpacing = 8 };
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        // Tab 的先后同 mac：上、左、右、下
        var (top, left, right, bottom) = (Menu(ScreenEdge.Top), Menu(ScreenEdge.Left), Menu(ScreenEdge.Right), Menu(ScreenEdge.Bottom));
        top.HorizontalAlignment = bottom.HorizontalAlignment = HorizontalAlignment.Center;
        left.HorizontalAlignment = HorizontalAlignment.Right;
        right.HorizontalAlignment = HorizontalAlignment.Left;
        left.VerticalAlignment = right.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(picture, 1);
        Grid.SetColumn(right, 2);
        middle.Children.Add(left);
        middle.Children.Add(picture);
        middle.Children.Add(right);
        return new StackPanel { Spacing = 6, Margin = new Thickness(0, 4, 0, 4), Children = { top, middle, bottom } };
    }

    /// <summary>一条边：关着是一道淡的，设了是强调色的一条，中间画做什么，两头画哪头加、哪头减（竖着的上面加，横着的右边加）。</summary>
    private static Border Strip(ScreenEdge edge, EdgeEffect effect)
    {
        var on = effect != EdgeEffect.Off;
        var vertical = edge is ScreenEdge.Left or ScreenEdge.Right;
        var thick = on ? 18.0 : 5.0;
        var strip = new Border
        {
            Width = vertical ? thick : 104,
            Height = vertical ? 72 : thick,
            CornerRadius = new CornerRadius(thick / 2),
            Background = new SolidColorBrush(on ? Theme.AccentColor : White(0.4)),
            Margin = new Thickness(5),
            HorizontalAlignment = edge switch
            {
                ScreenEdge.Left => HorizontalAlignment.Left,
                ScreenEdge.Right => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Center,
            },
            VerticalAlignment = edge switch
            {
                ScreenEdge.Top => VerticalAlignment.Top,
                ScreenEdge.Bottom => VerticalAlignment.Bottom,
                _ => VerticalAlignment.Center,
            },
        };
        if (!on)
        {
            return strip;
        }

        var ink = new SolidColorBrush(Theme.OnAccentColor);
        FontIcon Icon(string glyph, double size) => new() { Glyph = glyph, FontSize = size, Foreground = ink };
        var more = Icon(Glyphs.Add, 8);
        var less = Icon(Glyphs.Remove, 8);
        if (vertical)
        {
            more.VerticalAlignment = VerticalAlignment.Top;
            less.VerticalAlignment = VerticalAlignment.Bottom;
        }
        else
        {
            more.HorizontalAlignment = HorizontalAlignment.Right;
            less.HorizontalAlignment = HorizontalAlignment.Left;
        }

        strip.Child = new Grid
        {
            Margin = vertical ? new Thickness(0, 6, 0, 6) : new Thickness(6, 0, 6, 0),
            Children = { more, less, Icon(effect == EdgeEffect.Brightness ? Glyphs.Brightness : Glyphs.Volume, 11) },
        };
        return strip;
    }
}
