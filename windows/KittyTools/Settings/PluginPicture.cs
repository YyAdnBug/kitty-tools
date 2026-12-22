// 插件介绍页顶上那一张静态图（PLAN-v54，照 mac 0.12.0 Settings/PluginPicture.swift，2026-12-22 界面做减法 B3）：看一眼就知道这个插件用起来是什么样。
// 画的，不是截图：浅深色、中英文同一份，图里不写要翻译的字；一帧都不动，读屏跳过。
// 都是线框：一小块桌面（壁纸渐变 + 底边一条任务栏，mac 是顶上的菜单栏）上摆几样东西。小件借 Thumbnails 的（ShadowBlock、Cursor）、
// 引导第一屏的大键帽（BigKey）；白卡片在深色外观里略灰一点，上面的字一律是黑的几成。
// 按插件的键（Features.Key）画：没画过的键返回 null，介绍页就没有这一行——新加插件在 Scene 里补一段。
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal static class PluginPicture
{
    /// <summary>图高（mac 168），宽铺满一行。</summary>
    private const double Height = 168;

    /// <summary>底边任务栏的高（mac LargeCardDesk 顶上的菜单栏 6）。</summary>
    private const double Taskbar = 6;

    /// <summary>窗口切换器那张按设置里的小样子放大多少（mac SwitcherSketch scale 2.2）。</summary>
    private const double SwitcherScale = 2.2;

    /// <summary>这个插件的那一张；没画过的是 null。</summary>
    public static FrameworkElement? Create(string plugin)
    {
        if (Scene(plugin) is not { } scene)
        {
            return null;
        }

        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var (top, bottom) = Thumbnails.Wallpaper(dark);
        var desk = new Grid
        {
            Height = Height,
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
        desk.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        desk.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Taskbar) });
        var bar = new Rectangle { Fill = dark ? Ink(0.35) : Light(0.35) };
        Grid.SetRow(bar, 1);
        desk.Children.Add(bar);
        desk.Children.Add(scene);
        // 圆角 6，挂到边上的（便签的标签、右键菜单的指针）跟着裁掉
        Thumbnails.ClipRounded(desk, 6);
        Silence(desk);
        return desk;
    }

    private static FrameworkElement? Scene(string plugin) => plugin switch
    {
        "snippets" => Centered(Snippets()),
        "notes" => Notes(),
        "reminders" => Reminders(),
        "statusScreen" => StatusScreen(),
        "finderMenu" => Centered(ExplorerMenu()),
        "windowLayout" => Centered(WindowLayout()),
        "windowSwitcher" => Centered(WindowSwitcher()),
        "keepAwake" => Centered(KeepAwake()),
        "bluetoothSnooze" => Centered(BluetoothSnooze()),
        "smoothScroll" => Centered(SmoothScroll()),
        "appShortcuts" => Centered(AppShortcuts()),
        _ => null,
    };

    // ---- 文字与记录

    /// <summary>打一个关键词，换成一整段。</summary>
    private static FrameworkElement Snippets()
    {
        var keyword = Thumbnails.ShadowBlock(76, 40, 8);
        keyword.VerticalAlignment = VerticalAlignment.Center;
        keyword.Children.Add(new TextBlock
        {
            Text = ";addr",
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = Theme.Size.Title,
            FontWeight = FontWeights.Medium,
            Foreground = Ink(0.75),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return Row(16, keyword, Arrow(), Card(190, 84, Column(11, Line(136), Line(152), Line(80))));
    }

    /// <summary>屏幕边上一叠标签，打开的那一张上有几条任务。</summary>
    private static FrameworkElement Notes()
    {
        var papers = new[] { Color.FromArgb(255, 255, 219, 107), Color.FromArgb(255, 255, 184, 199), Color.FromArgb(255, 168, 212, 255) };
        var body = Column(9, Line(70, 0.6));
        var widths = new double[] { 92, 74, 104 };
        for (var index = 0; index < widths.Length; index++)
        {
            var done = index == 0;
            FrameworkElement mark = done
                ? Icon(Glyphs.CheckCircle, 12, Ink(0.45))
                : new Ellipse { Width = 12, Height = 12, Stroke = Ink(0.45), StrokeThickness = 1.2 };
            body.Children.Add(Row(6, mark, Line(widths[index], done ? 0.18 : 0.35)));
        }

        body.Margin = new Thickness(14);
        body.HorizontalAlignment = HorizontalAlignment.Left;
        body.VerticalAlignment = VerticalAlignment.Top;
        var paper = Thumbnails.Shadowed(new Grid { Width = 176, Height = 116, Children = { body } }, 10, papers[0], 0.18, 5, 2);
        var tabs = Column(7);
        foreach (var color in papers)
        {
            tabs.Children.Add(new Border
            {
                Height = 24,
                Padding = new Thickness(9, 0, 9, 0),
                CornerRadius = new CornerRadius(6, 0, 0, 6),
                Background = new SolidColorBrush(color),
                Child = Line(30, 0.4),
            });
        }

        // 贴着屏幕右边
        var scene = Row(8, paper, tabs);
        scene.HorizontalAlignment = HorizontalAlignment.Right;
        return scene;
    }

    /// <summary>屏幕顶上出来的一条提醒：表情、两行字、两颗按钮（mac 没有刘海时的样子：离顶 8 的一块圆角黑卡）。</summary>
    private static FrameworkElement Reminders()
    {
        var content = new Grid { ColumnSpacing = 12, Padding = new Thickness(18, 0, 18, 0) };
        for (var index = 0; index < 4; index++)
        {
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = index == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }

        void Put(FrameworkElement element, int column)
        {
            element.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(element, column);
            content.Children.Add(element);
        }

        Put(StatusEmoji.Still("alarm-clock", 32, dark: true), 0);
        Put(Column(7, Bar(84, 5, Light(0.92)), Bar(58, 4, Light(0.45))), 1);
        Put(Bar(40, 18, Light(0.22)), 2);
        Put(Bar(44, 18, new SolidColorBrush(Theme.AccentColor)), 3);
        return new Border
        {
            Width = 300,
            Height = 64,
            Margin = new Thickness(0, 8, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            CornerRadius = new CornerRadius(20),
            Background = new SolidColorBrush(Colors.Black),
            Child = content,
        };
    }

    // ---- 睡眠与屏幕

    /// <summary>整块屏幕盖住：黑底、正中一个表情、标题、说明、时间三道线（mac StatusNoticeSketch 的告示，单位 = 高 / 100）。</summary>
    private static FrameworkElement StatusScreen()
    {
        const double unit = Height / 100;
        // 占整幅宽的几成、居中
        static Grid Share(double share, double height, double opacity)
        {
            var grid = new Grid();
            var side = new GridLength((1 - share) / 2, GridUnitType.Star);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = side });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = side });
            var line = Bar(double.NaN, height, Light(opacity));
            Grid.SetColumn(line, 1);
            grid.Children.Add(line);
            return grid;
        }

        var emoji = StatusEmoji.Still("hot-beverage", 30 * unit, dark: true);
        emoji.HorizontalAlignment = HorizontalAlignment.Center;
        var time = Share(0.14, 3 * unit, 0.3);
        time.Margin = new Thickness(0, 2 * unit, 0, 0);
        var notice = Column(5 * unit, emoji, Share(0.34, 6 * unit, 0.92), Share(0.24, 3.5 * unit, 0.5), time);
        notice.VerticalAlignment = VerticalAlignment.Center;
        var screen = new Grid { Background = new SolidColorBrush(Color.FromArgb(255, 18, 18, 18)), Children = { notice } };
        // 连任务栏一起盖住
        Grid.SetRowSpan(screen, 2);
        return screen;
    }

    /// <summary>屏幕亮着，记着还有多久。</summary>
    private static FrameworkElement KeepAwake()
    {
        var time = new TextBlock
        {
            Text = "1:59:48",
            FontSize = Theme.Size.Title,
            FontWeight = FontWeights.Medium,
            Foreground = Light(1),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var cup = new Viewbox
        {
            Width = 34,
            Height = 34,
            Child = new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = Ui.KindTile.Geometry(FeatureIcons.KeepAwake),
                Fill = Light(1),
                Width = 24,
                Height = 24,
                Stretch = Stretch.None,
            },
        };
        var inside = Column(8, cup, time);
        inside.VerticalAlignment = VerticalAlignment.Center;
        return Column(
            0,
            new Border { Width = 176, Height = 106, CornerRadius = new CornerRadius(10), Background = Ink(0.8), Child = inside },
            new Rectangle { Width = 216, Height = 7, RadiusX = 3, RadiusY = 3, Fill = Gray() });
    }

    /// <summary>合上盖子，耳机、鼠标、键盘都断开。</summary>
    private static FrameworkElement BluetoothSnooze()
    {
        var laptop = new Grid { Width = 130, Height = 72 };
        laptop.Children.Add(Icon(Glyphs.Sleep, 26, Light(1)));
        laptop.Children.Add(new Rectangle { Height = 10, RadiusX = 4, RadiusY = 4, Fill = Gray(), VerticalAlignment = VerticalAlignment.Bottom });
        static Ellipse Dot() => new() { Width = 4, Height = 4, Fill = Light(1) };
        var cut = Row(6, Dot(), Dot(), Dot(), Icon(Glyphs.Close, 14, Light(1)), Dot(), Dot(), Dot());
        var devices = Row(14, Icon(Glyphs.Headphones, 26, Light(1)), Icon(Glyphs.Mouse, 26, Light(1)), Icon(Glyphs.Keyboard, 26, Light(1)));
        cut.Opacity = devices.Opacity = 0.8;
        return Row(18, laptop, cut, devices);
    }

    // ---- 桌面

    /// <summary>在资源管理器里右键：菜单里的「Kitty Tools ▸」和它的一层子菜单。</summary>
    private static FrameworkElement ExplorerMenu()
    {
        var onAccent = Theme.OnAccentColor;
        var first = Menu(
            150,
            0,
            TrayGlyph.Element(14, onAccent),
            Icon(Glyphs.OpenFolder, 12, Ink(0.5)),
            Icon(Glyphs.Copy, 12, Ink(0.5)),
            Icon(Glyphs.Delete, 12, Ink(0.5)));
        var second = Menu(118, null, Icon(Glyphs.File, 12, Ink(0.5)), Icon(Glyphs.Link, 12, Ink(0.5)), Icon(Glyphs.ZipFolder, 12, Ink(0.5)));
        second.VerticalAlignment = VerticalAlignment.Top;
        var menus = Row(3, first, second);
        // 指针从菜单左上角外面一点点着（mac 偏 −8、−10）
        var cursor = Thumbnails.Cursor(1.7);
        cursor.Margin = new Thickness(-8, -10, 0, 0);
        cursor.HorizontalAlignment = HorizontalAlignment.Left;
        cursor.VerticalAlignment = VerticalAlignment.Top;
        return new Grid { Children = { menus, cursor } };
    }

    /// <summary>一个右键菜单：每行一个图标、一道字；selected 那一行铺强调色、行尾有 ›（null = 都没选）。</summary>
    private static Grid Menu(double width, int? selected, params FrameworkElement[] icons)
    {
        var shares = new[] { 0.42, 0.34, 0.5, 0.3 };
        var rows = Column(2);
        for (var index = 0; index < icons.Length; index++)
        {
            var on = index == selected;
            var ink = on ? new SolidColorBrush(Theme.OnAccentColor) : Ink(0.5);
            var row = new Grid { ColumnSpacing = 8, Height = 24, Padding = new Thickness(8, 0, 8, 0), CornerRadius = new CornerRadius(5) };
            if (on)
            {
                row.Background = new SolidColorBrush(Theme.AccentColor);
            }

            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(icons[index]);
            var line = Bar(width * shares[index], 4, ink);
            line.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(line, 1);
            row.Children.Add(line);
            if (on)
            {
                var chevron = Icon(Glyphs.ChevronRight, 9, ink);
                Grid.SetColumn(chevron, 2);
                row.Children.Add(chevron);
            }

            rows.Children.Add(row);
        }

        rows.Margin = new Thickness(5);
        var box = Thumbnails.ShadowBlock(width, icons.Length * 24 + (icons.Length - 1) * 2 + 10, 8);
        box.Children.Add(rows);
        return box;
    }

    /// <summary>左边半屏、右边上下各一块。</summary>
    private static FrameworkElement WindowLayout() => Row(6, Window(124, 130, selected: true), Column(6, Window(124, 62), Window(124, 62)));

    /// <summary>一扇窗口：右上角三颗窗口按钮（mac 是左上角三个点）；选中的铺一层淡强调色、描 2 的边。</summary>
    private static Grid Window(double width, double height, bool selected = false)
    {
        var window = Thumbnails.ShadowBlock(width, height, 6);
        if (selected)
        {
            var accent = Theme.AccentColor;
            window.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(46, accent.R, accent.G, accent.B)),
                BorderBrush = new SolidColorBrush(accent),
                BorderThickness = new Thickness(2),
            });
        }

        var buttons = Row(6, Icon(Glyphs.Minimize, 7, Ink(0.4)), Icon(Glyphs.Maximize, 7, Ink(0.4)), Icon(Glyphs.CloseWindow, 7, Ink(0.4)));
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        buttons.VerticalAlignment = VerticalAlignment.Top;
        buttons.Margin = new Thickness(8);
        window.Children.Add(buttons);
        return window;
    }

    /// <summary>窗口切换器：三扇窗口的缩略图排开、挑着中间那扇（mac 程序坞预览那张里的 SwitcherSketch，样式「缩略图」）。</summary>
    private static FrameworkElement WindowSwitcher()
    {
        const double scale = SwitcherScale;
        // mac SwitcherSketch.colors 的前三个：系统的蓝、绿、橙
        var colors = new[] { Theme.Value(0x007AFF, 0x0A84FF), Theme.Value(0x34C759, 0x30D158), Theme.Value(0xFF9500, 0xFF9F0A) };
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var cells = Row(3 * scale);
        for (var index = 0; index < colors.Length; index++)
        {
            var fill = new SolidColorBrush(colors[index]);
            var picture = Thumbnails.ShadowBlock(28 * scale, 18 * scale, 2 * scale);
            picture.Children.Add(new Border
            {
                Height = 3.5 * scale,
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(2 * scale, 2 * scale, 0, 0),
                Background = fill,
            });
            var name = Row(
                2 * scale,
                new Rectangle { Width = 6 * scale, Height = 6 * scale, RadiusX = 1.5 * scale, RadiusY = 1.5 * scale, Fill = fill },
                Bar(15 * scale, 2 * scale, dark ? Light(0.3) : Ink(0.3)));
            name.HorizontalAlignment = HorizontalAlignment.Center;
            cells.Children.Add(new Border
            {
                Padding = new Thickness(2.5 * scale),
                CornerRadius = new CornerRadius(4 * scale),
                Background = index == 1 ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)) : null,
                Child = Column(2 * scale, picture, name),
            });
        }

        cells.Margin = new Thickness(5 * scale);
        // 三格 (28 + 5)、两条缝 3、四边 5；高 = 缩略图 18 + 缝 2 + 图标 6 + 格子和面板的边
        var panel = new Grid { Width = (3 * 33 + 2 * 3 + 10) * scale, Height = (18 + 2 + 6 + 5 + 10) * scale, Children = { cells } };
        return Thumbnails.Shadowed(panel, 8 * scale, Theme.Value(0xF3F3F3, 0x2C2C2C), 0.22, 4 * scale, 1.5 * scale);
    }

    // ---- 键盘与鼠标

    /// <summary>普通滚轮一格一格跳，加了以后是一条滑下来的线。</summary>
    private static FrameworkElement SmoothScroll()
    {
        var steps = new PointCollection { new Point(0, 4) };
        for (var step = 0; step < 4; step++)
        {
            steps.Add(new Point((step + 1) * 30, step * 18 + 4));
            steps.Add(new Point((step + 1) * 30, (step + 1) * 18 + 4));
        }

        var stairs = new Polyline { Points = steps, Stroke = Ink(0.3), StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round };
        var figure = new PathFigure { StartPoint = new Point(0, 4) };
        figure.Segments.Add(new BezierSegment { Point1 = new Point(34, 6), Point2 = new Point(52, 74), Point3 = new Point(120, 74) });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var glide = new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = geometry,
            Stroke = new SolidColorBrush(Theme.AccentColor),
            StrokeThickness = 3,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        // 线比卡片里空出来的那块高几像素：放在 Canvas 里就不会被裁
        return Row(
            26,
            Card(150, 96, new Canvas { Children = { stairs } }),
            Icon(Glyphs.Mouse, 44, Light(1)),
            Card(150, 96, new Canvas { Children = { glide } }));
    }

    /// <summary>按住 Ctrl，弹出这个程序的全部快捷键。</summary>
    private static FrameworkElement AppShortcuts()
    {
        var columns = Row(18);
        foreach (var keys in new[] { "NOSW", "ZXCV" })
        {
            var column = Column(7);
            foreach (var key in keys)
            {
                var row = new Grid { Width = 122, Height = 18 };
                var line = Line(34 + key % 5 * 6);
                line.HorizontalAlignment = HorizontalAlignment.Left;
                row.Children.Add(line);
                var caps = Row(3, Cap("Ctrl"), Cap(key.ToString()));
                caps.HorizontalAlignment = HorizontalAlignment.Right;
                row.Children.Add(caps);
                column.Children.Add(row);
            }

            columns.Children.Add(column);
        }

        return Row(20, BigKey.Create("Ctrl"), Card(290, 124, columns));
    }

    /// <summary>白卡片上的小键帽：浅色那一套，深色外观里也是（mac 这里固定浅色）。</summary>
    private static Border Cap(string text) => new()
    {
        Height = 18,
        MinWidth = 18,
        Padding = new Thickness(4, 0, 4, 0),
        CornerRadius = new CornerRadius(4),
        Background = Ink(0.07),
        Child = new TextBlock
        {
            Text = text,
            FontSize = Theme.FontSize("Kitty.FontSize.KeyCap"),
            FontWeight = FontWeights.Medium,
            Foreground = Ink(0.55),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    // ---- 小件

    /// <summary>摆在正中；一行放不下（窗口拉到最窄、侧栏拉到最宽）时整个缩小，不裁掉两头。</summary>
    private static Viewbox Centered(FrameworkElement content) => new()
    {
        Child = content,
        StretchDirection = StretchDirection.DownOnly,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static SolidColorBrush Ink(double opacity) => new(Color.FromArgb((byte)Math.Round(opacity * 255), 0, 0, 0));

    private static SolidColorBrush Light(double opacity) => new(Color.FromArgb((byte)Math.Round(opacity * 255), 255, 255, 255));

    private static SolidColorBrush Gray() => new(Color.FromArgb(255, 128, 128, 128));

    private static Rectangle Bar(double width, double height, Brush fill) => new()
    {
        Width = width,
        Height = height,
        RadiusX = height / 2,
        RadiusY = height / 2,
        Fill = fill,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>白卡片上的一道字。</summary>
    private static Rectangle Line(double width, double opacity = 0.28) => Bar(width, 4, Ink(opacity));

    private static FontIcon Icon(string glyph, double size, Brush ink) => new()
    {
        Glyph = glyph,
        FontSize = size,
        Foreground = ink,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static FontIcon Arrow() => Icon(Glyphs.Forward, 20, Light(0.9));

    /// <summary>圆角 8 的白卡片，里面空 14、从左上角摆起。</summary>
    private static Grid Card(double width, double height, FrameworkElement content)
    {
        var card = Thumbnails.ShadowBlock(width, height, 8);
        content.Margin = new Thickness(14);
        content.HorizontalAlignment = HorizontalAlignment.Left;
        content.VerticalAlignment = VerticalAlignment.Top;
        card.Children.Add(content);
        return card;
    }

    /// <summary>横着排，竖向对齐到中间。</summary>
    private static StackPanel Row(double spacing, params FrameworkElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in items)
        {
            row.Children.Add(item);
        }

        return row;
    }

    /// <summary>竖着排，靠左（一道道字长短不一）。</summary>
    private static StackPanel Column(double spacing, params FrameworkElement[] items)
    {
        var column = new StackPanel { Spacing = spacing, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in items)
        {
            if (item is Rectangle { Width: > 0 } line && line.HorizontalAlignment == HorizontalAlignment.Stretch)
            {
                line.HorizontalAlignment = HorizontalAlignment.Left;
            }

            column.Children.Add(item);
        }

        return column;
    }

    /// <summary>整张图读屏跳过：Raw 不往下传，每个元素各自标。</summary>
    private static void Silence(UIElement element)
    {
        AutomationProperties.SetAccessibilityView(element, AccessibilityView.Raw);
        switch (element)
        {
            case Panel panel:
                foreach (var child in panel.Children)
                {
                    Silence(child);
                }

                break;
            case Border { Child: { } inner }:
                Silence(inner);
                break;
            case Viewbox { Child: { } scaled }:
                Silence(scaled);
                break;
        }
    }
}
