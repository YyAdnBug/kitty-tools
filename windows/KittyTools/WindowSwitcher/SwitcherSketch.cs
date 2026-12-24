// 设置 › 窗口切换器 ›「外观与窗口」里那几排缩略图（PLAN-v55，照 mac Settings/ThumbnailRow.swift 的 SwitcherSketch 和它后面几张）：
// 小桌面上摆一个示意的切换器，不写字、不读设置、不碰真的窗口。尺寸照 mac 的点数 × 缩放；桌面是 Windows 的（任务栏在底边，见 Thumbnails.Desk）。
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace KittyTools;

internal static class SwitcherSketch
{
    /// <summary>一格：第几个程序（定颜色）；最小化着的淡一半、右下角一个灰点。</summary>
    private readonly record struct Cell(int App, bool Minimized = false);

    /// <summary>摆出来的四扇窗口：甲、乙、甲的第二扇、丙。</summary>
    private static readonly Cell[] Sample = { new(0), new(1), new(0), new(2) };

    /// <summary>样式（整行大卡，横着撑开）：小桌面正中一个切换器。</summary>
    public static FrameworkElement Look(SwitcherLook look)
    {
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var (top, bottom) = Thumbnails.Wallpaper(dark);
        var desk = new Grid
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops =
                {
                    new GradientStop { Color = top, Offset = 0 },
                    new GradientStop { Color = bottom, Offset = 1 },
                },
            },
        };
        desk.Children.Add(new Border
        {
            Height = 6,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = new SolidColorBrush(dark ? Theme.Argb(89, 0, 0, 0) : Theme.Argb(89, 255, 255, 255)),
        });
        var switcher = Switcher(look, look == SwitcherLook.Titles ? 0.62 : 0.78, Sample, 1);
        switcher.Margin = new Thickness(0, 0, 0, 6);
        desk.Children.Add(switcher);
        return desk;
    }

    /// <summary>大小：小 / 中 / 大一档档变大；自动是中间那档外面一圈虚线。</summary>
    public static FrameworkElement Size(SwitcherSize size)
    {
        var scale = size switch
        {
            SwitcherSize.Small => 0.3,
            SwitcherSize.Large => 0.5,
            _ => 0.4,
        };
        var switcher = Switcher(SwitcherLook.Thumbnails, scale, Sample[..3], 1);
        if (size == SwitcherSize.Auto)
        {
            switcher.Margin = new Thickness(3);
            var ghost = Thumbnails.Ghost(double.NaN, double.NaN);
            (ghost.RadiusX, ghost.RadiusY) = (4, 4);
            switcher = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { switcher, ghost },
            };
        }

        return Centered(switcher);
    }

    /// <summary>显示在：两块屏（有任务栏的左边那块是主屏），切换器出在哪一块；鼠标那张右边画指针，前台窗口那张描一扇窗。</summary>
    public static FrameworkElement Screen(SwitcherScreen screen)
    {
        const double width = (Thumbnails.Width - 2) / 2;
        var main = Thumbnails.Desk(width);
        var other = Thumbnails.Desk(width, taskbar: 0);
        if (screen == SwitcherScreen.Front)
        {
            Thumbnails.Place(other, Thumbnails.ShadowBlock(22, 15, 1.5), 6.5, 9.5);
            Thumbnails.Place(other, Outline(22, 15, 1.5, 1), 6.5, 9.5);
        }

        Thumbnails.Place(screen == SwitcherScreen.Main ? main : other,
            Thumbnails.Shadowed(new Border { Width = 22, Height = 9, CornerRadius = new CornerRadius(2), Background = PanelBrush() }, 2, PanelColor, 0.2, 1, 0), 6.5, 24.5);
        if (screen == SwitcherScreen.Mouse)
        {
            Thumbnails.Place(other, Thumbnails.Cursor(0.8), 25, 31);
        }

        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { main, other } };
    }

    /// <summary>松开修饰键后：切过去（选中那扇描一圈）/ 保持开着（切换器还在）。</summary>
    public static FrameworkElement Release(SwitcherRelease release)
    {
        var desk = Thumbnails.Desk();
        Thumbnails.Place(desk, Thumbnails.ShadowBlock(30, 20), 8, 5);
        Thumbnails.Place(desk, Thumbnails.ShadowBlock(30, 20), 32, 11);
        if (release == SwitcherRelease.Focus)
        {
            Thumbnails.Place(desk, Outline(30, 20, 2, 1.2), 32, 11);
        }
        else
        {
            Center(desk, Switcher(SwitcherLook.Thumbnails, 0.36, Sample[..3], 1), 2);
        }

        return desk;
    }

    /// <summary>最小化的：淡的那格在中间 / 在最后 / 没有。</summary>
    public static FrameworkElement Tucked(SwitcherTucked tucked) => Centered(Switcher(SwitcherLook.Thumbnails, 0.42, tucked switch
    {
        SwitcherTucked.Show => new Cell[] { new(0), new(1, Minimized: true), new(2) },
        SwitcherTucked.Last => new Cell[] { new(0), new(2), new(1, Minimized: true) },
        _ => new Cell[] { new(0), new(2) },
    }, 0));

    /// <summary>一块小桌面，正中（任务栏上面那一片）摆 element。</summary>
    private static Canvas Centered(FrameworkElement element)
    {
        var desk = Thumbnails.Desk();
        Center(desk, element, 0);
        return desk;
    }

    private static void Center(Canvas desk, FrameworkElement element, double down)
        => Thumbnails.Place(desk, new Grid { Width = Thumbnails.Width, Height = Thumbnails.Height - 4, Children = { element } }, 0, down);

    /// <summary>示意的切换器：一块面板里排着几格，选中的那格铺中性高亮（和真的面板同一个色）。</summary>
    private static FrameworkElement Switcher(SwitcherLook look, double scale, IReadOnlyList<Cell> cells, int selected)
    {
        var titles = look == SwitcherLook.Titles;
        var row = new StackPanel { Orientation = titles ? Orientation.Vertical : Orientation.Horizontal, Spacing = (titles ? 1.5 : 3) * scale };
        for (var index = 0; index < cells.Count; index++)
        {
            var cell = cells[index];
            FrameworkElement content = look switch
            {
                SwitcherLook.Icons => WithBadge(new Grid { Children = { Tile(cell, 16 * scale, 4 * scale) } }, cell, scale),
                SwitcherLook.Titles => TitleRow(cell, scale),
                _ => Thumbnail(cell, scale),
            };
            content.Opacity = cell.Minimized ? 0.5 : 1;
            row.Children.Add(new Border
            {
                Padding = titles ? new Thickness(3 * scale, 2 * scale, 3 * scale, 2 * scale) : new Thickness(2.5 * scale),
                CornerRadius = new CornerRadius(4 * scale),
                Background = index == selected ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)) : null,
                Child = content,
            });
        }

        var panel = Thumbnails.Shadowed(
            new Border { Padding = new Thickness(5 * scale), CornerRadius = new CornerRadius(8 * scale), Background = PanelBrush(), Child = row },
            8 * scale, PanelColor, 0.22, 4 * scale, 1.5 * scale);
        panel.HorizontalAlignment = HorizontalAlignment.Center;
        panel.VerticalAlignment = VerticalAlignment.Center;
        return panel;
    }

    /// <summary>缩略图的一格：白块、顶上一条程序的颜色，下面一个小图标和一道线（标题）。</summary>
    private static StackPanel Thumbnail(Cell cell, double scale)
    {
        var picture = Thumbnails.ShadowBlock(28 * scale, 18 * scale, 2 * scale);
        picture.Children.Add(new Border
        {
            Height = 3.5 * scale,
            VerticalAlignment = VerticalAlignment.Top,
            CornerRadius = new CornerRadius(2 * scale, 2 * scale, 0, 0),
            Background = Fill(cell),
        });
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 * scale, HorizontalAlignment = HorizontalAlignment.Center };
        title.Children.Add(Tile(cell, 6 * scale, 1.5 * scale));
        title.Children.Add(Line(15 * scale, 2 * scale, 0.3));
        return new StackPanel { Spacing = 2 * scale, Children = { WithBadge(picture, cell, scale), title } };
    }

    /// <summary>标题列表的一行：小图标、一道长线（标题），最右边一道短线（程序名）。整行宽 106。</summary>
    private static StackPanel TitleRow(Cell cell, double scale)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Tile(cell, 7 * scale, 1.5 * scale));
        var title = Line(58 * scale, 2.5 * scale, 0.35);
        title.Margin = new Thickness(3 * scale, 0, 20 * scale, 0);
        row.Children.Add(title);
        row.Children.Add(Line(18 * scale, 2 * scale, 0.18));
        return row;
    }

    /// <summary>最小化着的：右下角一个带白边的小灰点。</summary>
    private static Grid WithBadge(Grid host, Cell cell, double scale)
    {
        if (cell.Minimized)
        {
            host.Children.Add(new Ellipse
            {
                Width = 5.5 * scale,
                Height = 5.5 * scale,
                Fill = Theme.SecondaryText(),
                Stroke = new SolidColorBrush(Theme.Argb(255, 255, 255, 255)),
                StrokeThickness = 0.6 * scale,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, -2 * scale, -2 * scale),
            });
        }

        return host;
    }

    private static Border Tile(Cell cell, double side, double radius)
        => new() { Width = side, Height = side, CornerRadius = new CornerRadius(radius), Background = Fill(cell), VerticalAlignment = VerticalAlignment.Center };

    private static Rectangle Line(double width, double height, double opacity) => new()
    {
        Width = width,
        Height = height,
        RadiusX = height / 2,
        RadiusY = height / 2,
        Fill = Theme.PrimaryText(),
        Opacity = opacity,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>一圈强调色：现在是哪一扇。</summary>
    private static Border Outline(double width, double height, double radius, double thickness) => new()
    {
        Width = width,
        Height = height,
        CornerRadius = new CornerRadius(radius),
        BorderBrush = SettingsWindow.AccentFill(),
        BorderThickness = new Thickness(thickness),
    };

    /// <summary>程序的颜色：蓝、绿、橙（mac systemBlue / systemGreen / systemOrange；蓝、橙借家族色）。</summary>
    private static SolidColorBrush Fill(Cell cell)
        => new(cell.App switch { 0 => Theme.Family.Clipboard, 1 => Theme.Value(0x34C759, 0x30D158), _ => Theme.Family.Shortcut });

    private static Windows.UI.Color PanelColor => Theme.Value(0xF6F6F6, 0x2E2E2E);

    private static SolidColorBrush PanelBrush() => new(PanelColor);
}
