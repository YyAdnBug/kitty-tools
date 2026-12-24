// 设置里「选项本身是图」的一行（PLAN-v44，设置焕新 A5，照 mac Settings/ThumbnailRow.swift）：左边名字 + 一句随选项换的小字，
// 右边一排 72 × 46 的缩略图（和别的控件一样放在行的右边）。选中的样子同通用 › 外观：外面一圈 2.5 的强调色、隔 1.5 的缝、圆角同心，
// 名字加粗；换选中只让那一圈淡入。←→ 换选项。缩略图里不写字：一小块桌面（壁纸渐变 + 底边一条任务栏，Windows 的桌面）+ 白色圆角块
// （带一片淡影子，mac ThumbnailBlock）；桌面按缩略图的圆角裁掉。
// 一行放不下（英文名字长、窗口窄）时整排缩略图换到名字下面一行、仍靠右（mac ViewThatFits，PLAN-v44 复查外壳 12）。
// 各个设置的缩略图在后半（Placement、PanelPosition、AudioSource、ToolbarAlign、Loupe、Deck、PanelStyle）。
using System.Numerics;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal static class Thumbnails
{
    public const double Width = 72;
    public const double Height = 46;

    /// <summary>整行大卡的画面高（mac ThumbnailMetrics.largeHeight，不含四周的选中圈和下面的名字）。</summary>
    public const double LargeHeight = 74;

    /// <summary>
    /// 一行缩略图：title 左边的名字；caption(i) 选第 i 项时名字下面那句；names 缩略图下面的名字；draw(i) 第 i 张缩略图；
    /// changed(i) 选了第 i 项（调用方存设置）。返回那一行（Card，GroupCards 照样连进框里）。
    /// fill：整行铺开的大卡（mac layout: .largeCards，一页最要紧的那一个样式用）：名字在上，缩略图在下面等宽排满一行、高 LargeHeight；
    /// 这时 draw 画的要能横着撑开，width / height 不用给。
    /// </summary>
    public static Border Row(string title, Func<int, string> caption, string? info, string[] names, Func<int, FrameworkElement> draw,
        int selected, Action<int> changed, double width = Width, double height = Height, bool fill = false)
    {
        if (fill)
        {
            (width, height) = (double.NaN, LargeHeight);
        }

        var current = Math.Clamp(selected, 0, names.Length - 1);
        Panel picker = fill
            ? new Grid { ColumnSpacing = 10 }
            : new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top };
        var rings = new List<Border>();
        var labels = new List<TextBlock>();
        var buttons = new List<Button>();
        Border? card = null;
        // 放不放得下一行（建好行之后才有）
        Action<double>? fit = null;

        void Show(int index, bool animate)
        {
            for (var i = 0; i < rings.Count; i++)
            {
                var on = i == index;
                labels[i].FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                labels[i].Foreground = on ? Theme.PrimaryText() : Theme.SecondaryText();
                AutomationProperties.SetItemStatus(buttons[i], on ? T("已选中") : string.Empty);
                // 选中圈只淡入 / 淡出（mac fadeIn），不做别的动画
                Motion.Fade(rings[i], on ? 1f : 0f, animate ? Core.MotionCurves.FadeInSeconds : 0.001);
            }

            if (card is not null)
            {
                SettingsUi.SetDescription(card, caption(index));
                // 左边那句跟着换，淡进来（mac .contentTransition(.opacity)）
                if (animate && SettingsUi.DescriptionLabel(card) is { } label)
                {
                    Motion.FadeIn(label, Core.MotionCurves.FadeInSeconds);
                }

                // 那句长短变了，放不放得下一行也可能跟着变
                fit?.Invoke(card.ActualWidth);
            }
        }

        void Pick(int index)
        {
            if (index == current || index < 0 || index >= names.Length)
            {
                return;
            }

            current = index;
            Show(index, animate: true);
            changed(index);
        }

        for (var index = 0; index < names.Length; index++)
        {
            var at = index;
            var thumbnail = draw(index);
            thumbnail.Width = width;
            thumbnail.Height = height;
            // 桌面按缩略图的圆角裁（Canvas 不裁子元素，直角会露出圆角外沿，PLAN-v44 复查 B1）：外框圆角 6 减描边 0.5
            ClipRounded(thumbnail, 5.5f);
            var frame = new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(6),
                BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
                BorderThickness = new Thickness(0.5),
                Child = thumbnail,
                Margin = new Thickness(4),
            };
            // 选中圈：外圆角 10（= 6 + 缝 1.5 + 圈 2.5，同心）
            var ring = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(2.5),
                // 高对比度时是系统的高亮色（PLAN-v44 复查 B4）
                BorderBrush = SettingsWindow.AccentFill(),
                IsHitTestVisible = false,
            };
            var slot = new Grid();
            slot.Children.Add(frame);
            slot.Children.Add(ring);
            var label = new TextBlock { Text = names[index], FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, MaxLines = 1 };
            // 缩略图和名字之间 8（mac 选中圈的 4 + 间距 4）
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(slot);
            stack.Children.Add(label);
            var button = new Button
            {
                Content = stack,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(10),
            };
            SettingsUi.Plain(button);
            // 读屏念「行名，选项」（mac 一排是一组、组名是行名：「截完图放哪，角落的缩略图，已选中」）
            AutomationProperties.SetName(button, T("{0}，{1}", title, names[index]));
            button.Click += (_, _) => Pick(at);
            // 按下去整张淡一点（mac ThumbnailButtonStyle 0.75），不缩放
            button.AddHandler(UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => stack.Opacity = 0.75), handledEventsToo: true);
            button.AddHandler(UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => stack.Opacity = 1), handledEventsToo: true);
            button.PointerCaptureLost += (_, _) => stack.Opacity = 1;
            button.PointerExited += (_, _) => stack.Opacity = 1;
            button.KeyDown += (_, args) =>
            {
                var step = args.Key switch
                {
                    Windows.System.VirtualKey.Left => -1,
                    Windows.System.VirtualKey.Right => 1,
                    _ => 0,
                };
                if (step != 0 && at + step >= 0 && at + step < buttons.Count)
                {
                    args.Handled = true;
                    Pick(at + step);
                    buttons[at + step].Focus(FocusState.Keyboard);
                }
            };
            rings.Add(ring);
            labels.Add(label);
            buttons.Add(button);
            picker.Children.Add(button);
            if (picker is Grid cells)
            {
                cells.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(button, index);
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            }
        }

        AutomationProperties.SetName(picker, title);
        if (fill)
        {
            card = SettingsUi.Card(title, caption(current), info: info, top: true);
            Show(current, animate: false);
            if (card.Child is Grid rows)
            {
                rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                rows.RowSpacing = 8;
                Grid.SetRow(picker, 1);
                Grid.SetColumnSpan(picker, rows.ColumnDefinitions.Count);
                rows.Children.Add(picker);
            }

            // 首尾两张的边线贴着行的左右边线（选中圈往外露，mac .padding(.horizontal, -ring)）
            picker.Margin = new Thickness(-4, 0, -4, -2);
            return card;
        }

        // 选中圈往外露：最右一张缩略图的右边和别的行的控件右边线对齐（mac .padding(.trailing, -ring)）
        picker.Margin = new Thickness(0, -4, -4, -2);
        card = SettingsUi.Card(title, caption(current), picker, info: info, top: true);
        Show(current, animate: false);
        var wrap = WrapWhenNarrow(card, picker);
        fit = wrap;
        card.SizeChanged += (_, args) => wrap(args.NewSize.Width);
        return card;
    }

    /// <summary>
    /// 一行放不下时（名字和那句不折行的宽 + 缩略图那一排 > 行宽）把缩略图那一排（连同 ⓘ）挪到名字下面一行、仍靠右，放得下再挪回来
    /// （mac ViewThatFits：先试一行，不行换成上下两行）。返回「按这个宽重新看一遍」。
    /// </summary>
    private static Action<double> WrapWhenNarrow(Border card, FrameworkElement picker)
    {
        if (card.Child is not Grid grid)
        {
            return _ => { };
        }

        // 行里放控件的那一格：缩略图那一排，或者带 ⓘ 时包着 ⓘ 和它的那一排
        var control = picker.Parent is StackPanel trailing && ReferenceEquals(trailing.Parent, grid) ? (FrameworkElement)trailing : picker;
        var column = Grid.GetColumn(control);
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var wrapped = false;
        return width =>
        {
            if (width <= 0)
            {
                return;
            }

            control.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var label = SettingsUi.TextOf(card) is { } text
                ? Math.Max(TextWidth(text.Title, Theme.FontSize("Kitty.FontSize.Body")), TextWidth(text.Detail, Theme.FontSize("Kitty.FontSize.Label")))
                : 0;
            var wrap = label + grid.ColumnSpacing + control.DesiredSize.Width + card.Padding.Left + card.Padding.Right + card.BorderThickness.Left
                + card.BorderThickness.Right > width;
            if (wrap == wrapped)
            {
                return;
            }

            wrapped = wrap;
            Grid.SetRow(control, wrap ? 1 : 0);
            Grid.SetColumn(control, wrap ? 0 : column);
            Grid.SetColumnSpan(control, wrap ? column + 1 : 1);
            control.HorizontalAlignment = HorizontalAlignment.Right;
            grid.RowSpacing = wrap ? 6 : 0;
        };

        static double TextWidth(string value, double size)
        {
            if (string.IsNullOrEmpty(value))
            {
                return 0;
            }

            var probe = new TextBlock { Text = value, FontSize = size, TextWrapping = TextWrapping.NoWrap };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Width;
        }
    }

    /// <summary>按圆角裁掉一块（Canvas / Grid 不裁子元素：合成层按大小挂一个圆角裁剪，同 DemoStage 的小屏幕）。大小变了跟着重挂。</summary>
    public static void ClipRounded(FrameworkElement element, float radius)
    {
        element.SizeChanged += (_, args) =>
        {
            try
            {
                var visual = ElementCompositionPreview.GetElementVisual(element);
                var shape = visual.Compositor.CreateRoundedRectangleGeometry();
                shape.Size = new Vector2((float)args.NewSize.Width, (float)args.NewSize.Height);
                shape.CornerRadius = new Vector2(radius, radius);
                visual.Clip = visual.Compositor.CreateGeometricClip(shape);
            }
            catch (Exception ex)
            {
                Log.Warn($"settings.clip {ex.GetType().Name}");
            }
        };
    }

    /// <summary>
    /// 一块东西底下垫一片淡影子（mac .shadow(color: .black.opacity(opacity), radius: blur, y: y)；PLAN-v44 复查 L290 / L330 / L334）。
    /// 返回一个同样大的 Grid：最底下一块同色同圆角的 Rectangle，它上面挂一个只画影子的 SpriteVisual（DropShadow 的形状取这块 Rectangle 的 alpha），
    /// 再上面是 content——挪它、转它、它在动画里时影子跟着。mac 的 radius 是模糊的半径，合成器的 BlurRadius 约是它的两倍。
    /// </summary>
    public static Grid Shadowed(FrameworkElement content, double radius, Color fill, double opacity, double blur, double y)
    {
        var host = new Rectangle { RadiusX = radius, RadiusY = radius, Fill = new SolidColorBrush(fill), IsHitTestVisible = false };
        AutomationProperties.SetAccessibilityView(host, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var grid = new Grid { Width = content.Width, Height = content.Height };
        grid.Children.Add(host);
        grid.Children.Add(content);
        host.SizeChanged += (_, args) =>
        {
            try
            {
                if (ElementCompositionPreview.GetElementChildVisual(host) is not SpriteVisual sprite)
                {
                    var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
                    var shadow = compositor.CreateDropShadow();
                    shadow.Color = Colors.Black;
                    shadow.Opacity = (float)opacity;
                    shadow.BlurRadius = (float)(blur * 2);
                    shadow.Offset = new Vector3(0, (float)y, 0);
                    shadow.Mask = host.GetAlphaMask();
                    sprite = compositor.CreateSpriteVisual();
                    sprite.Shadow = shadow;
                    ElementCompositionPreview.SetElementChildVisual(host, sprite);
                }

                sprite.Size = new Vector2((float)args.NewSize.Width, (float)args.NewSize.Height);
            }
            catch (Exception ex)
            {
                Log.Warn($"settings.shadow {ex.GetType().Name}");
            }
        };
        return grid;
    }

    // ---- 画法（坐标按 72 × 46）

    /// <summary>壁纸的两色（同 mac AppearanceThumbnail.wallpaper：浅色天蓝到淡紫、深色藏青到深紫）。</summary>
    public static (Color Top, Color Bottom) Wallpaper(bool dark) => dark
        ? (Color.FromArgb(255, 28, 41, 74), Color.FromArgb(255, 51, 38, 79))
        : (Color.FromArgb(255, 158, 189, 235), Color.FromArgb(255, 214, 204, 240));

    /// <summary>一小块桌面：壁纸渐变 + 底边 4 高的任务栏；内容按左上原点摆进去（Canvas）。</summary>
    public static Canvas Desk(double width = Width, double height = Height, double taskbar = 4)
    {
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var (top, bottom) = Wallpaper(dark);
        var desk = new Canvas
        {
            Width = width,
            Height = height,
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
        Place(desk, new Rectangle
        {
            Width = width,
            Height = taskbar,
            Fill = new SolidColorBrush(dark ? Color.FromArgb(89, 0, 0, 0) : Color.FromArgb(89, 255, 255, 255)),
        }, 0, height - taskbar);
        return desk;
    }

    /// <summary>缩略图里的一块（一扇窗、一张卡片）：白色圆角；深色外观里略灰一点。0.5 的细边（演示舞台里那几块用；缩略图、预览用带影子的 ShadowBlock）。</summary>
    public static Border Block(double width, double height, double radius = 2)
        => new()
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(radius),
            Background = new SolidColorBrush(BlockColor()),
            BorderBrush = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)),
            BorderThickness = new Thickness(0.5),
        };

    /// <summary>缩略图里的一块，照 mac ThumbnailBlock：白色圆角、不描边，底下一片淡影子（黑 0.18、模糊 1、往下 0.5）。</summary>
    public static Grid ShadowBlock(double width, double height, double radius = 2)
        => Shadowed(new Border { Width = width, Height = height, CornerRadius = new CornerRadius(radius), Background = new SolidColorBrush(BlockColor()) },
            radius, BlockColor(), 0.18, 1, 0.5);

    private static Color BlockColor() => Theme.EffectiveTheme == ElementTheme.Dark ? Color.FromArgb(255, 219, 219, 219) : Colors.White;

    /// <summary>一圈虚线框：原来在哪、闪一下就没的那一张。</summary>
    public static Rectangle Ghost(double width, double height, double thickness = 0.8)
        => new()
        {
            Width = width,
            Height = height,
            RadiusX = 1.5,
            RadiusY = 1.5,
            Stroke = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)),
            StrokeThickness = thickness,
            StrokeDashArray = new DoubleCollection { 2.5, 1.9 },
        };

    /// <summary>鼠标指针（黑底白边，6 × 9；scale 放大）。</summary>
    public static Microsoft.UI.Xaml.Shapes.Path Cursor(double scale = 1)
    {
        var figure = new PathFigure { StartPoint = new Point(0, 0), IsClosed = true, IsFilled = true };
        var segment = new PolyLineSegment();
        foreach (var (x, y) in new[] { (0.0, 8.0), (2.2, 6.2), (3.6, 9.0), (4.8, 8.4), (3.5, 5.7), (6.0, 5.6) })
        {
            segment.Points.Add(new Point(x * scale, y * scale));
        }

        figure.Segments.Add(segment);
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = geometry,
            Fill = new SolidColorBrush(Colors.Black),
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 0.6,
        };
    }

    /// <summary>摆到画布上的 (x, y)，返回原样。</summary>
    public static T Place<T>(Canvas canvas, T element, double x, double y) where T : UIElement
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
        return element;
    }

    /// <summary>截完图放哪：card 角落留一张 / clothesline 挂到屏幕顶上的绳子上 / none 只在右下角闪一下（虚线框）。</summary>
    public static FrameworkElement Placement(string placement)
    {
        var desk = Desk();
        Place(desk, ShadowBlock(32, 21), 8, 10);
        switch (placement)
        {
            case "clothesline":
                var rope = new PathFigure { StartPoint = new Point(36, 5) };
                rope.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(53, 10), Point2 = new Point(70, 5) });
                var line = new PathGeometry();
                line.Figures.Add(rope);
                desk.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                {
                    Data = line,
                    Stroke = new SolidColorBrush(Color.FromArgb(242, 255, 255, 255)),
                    StrokeThickness = 0.8,
                });
                var left = Place(desk, ShadowBlock(11, 8, 1), 42, 7);
                left.RenderTransform = new RotateTransform { Angle = -4, CenterX = 5.5, CenterY = 0 };
                var right = Place(desk, ShadowBlock(11, 8, 1), 56, 7);
                right.RenderTransform = new RotateTransform { Angle = 3, CenterX = 5.5, CenterY = 0 };
                break;
            case "none":
                Place(desk, Ghost(17, 11), 49, 27);
                break;
            default:
                Place(desk, ShadowBlock(17, 11, 1.5), 49, 27);
                break;
        }

        return desk;
    }

    /// <summary>面板出现在哪（剪贴板、启动器的面板、翻译浮窗，偏好值 top / mouse / last）：屏幕上方正中 / 指针旁边 / 拖过去的地方（虚线是原来的位置）。</summary>
    public static FrameworkElement PanelPosition(string position)
    {
        var desk = Desk();
        switch (position)
        {
            case "mouse":
                Place(desk, ShadowBlock(26, 17), 38, 19);
                Place(desk, Cursor(), 33, 13);
                break;
            case "last":
                Place(desk, Ghost(26, 17), 23, 6);
                Place(desk, ShadowBlock(26, 17), 8, 21);
                break;
            default:
                Place(desk, ShadowBlock(26, 17), 23, 6);
                break;
        }

        return desk;
    }

    /// <summary>剪贴板面板的样子（list / cards）：屏幕上方一块列表 / 贴着底边一排小卡，各带一条色带。给块 1 的「面板样式」那一行用。</summary>
    public static FrameworkElement PanelStyle(string style)
    {
        var desk = Desk();
        if (style == "cards")
        {
            Place(desk, ShadowBlock(64, 15, 2.5), 4, 24);
            var bands = new[] { Theme.Family.Clipboard, Theme.Family.Translate, Theme.Family.Shortcut, Theme.Family.Launcher };
            for (var index = 0; index < bands.Length; index++)
            {
                var tab = new Grid { Width = 13, Height = 10, CornerRadius = new CornerRadius(1) };
                tab.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });
                tab.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                tab.Children.Add(new Border { Background = new SolidColorBrush(bands[index]) });
                var paper = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 235, 235, 235)) };
                Grid.SetRow(paper, 1);
                tab.Children.Add(paper);
                Place(desk, tab, 7 + index * 15, 27);
            }
        }
        else
        {
            Place(desk, ShadowBlock(30, 22), 21, 6);
            for (var index = 0; index < 4; index++)
            {
                Place(desk, new Rectangle { Width = index == 0 ? 20 : 16, Height = 1.5, RadiusX = 0.75, RadiusY = 0.75, Fill = new SolidColorBrush(Color.FromArgb(255, 191, 191, 191)) },
                    25, 10 + index * 4.5);
            }
        }

        return desk;
    }

    /// <summary>录音来源（microphone / system / both）：白色圆片上的系统符号，不写字。</summary>
    public static FrameworkElement AudioSource(string source)
    {
        var desk = Desk();
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (source != "system")
        {
            row.Children.Add(Badge(Glyphs.Microphone));
        }

        if (source != "microphone")
        {
            row.Children.Add(Badge(Glyphs.Volume));
        }

        var center = new Grid { Width = Width, Height = 42 };
        center.Children.Add(row);
        Place(desk, center, 0, 1);
        return desk;

        static Border Badge(string glyph) => new()
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Colors.White),
            BorderBrush = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)),
            BorderThickness = new Thickness(0.5),
            Child = new FontIcon { Glyph = glyph, FontSize = 9, Foreground = new SolidColorBrush(Color.FromArgb(255, 64, 64, 64)) },
        };
    }

    /// <summary>截图工具栏（right / center）：贴着选区右边 / 在选区正下方。</summary>
    public static FrameworkElement ToolbarAlign(string align)
    {
        var desk = Desk();
        Place(desk, new Rectangle
        {
            Width = 40,
            Height = 22,
            Fill = new SolidColorBrush(Color.FromArgb(64, 255, 255, 255)),
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 0.8,
        }, 14, 8);
        Place(desk, new Rectangle { Width = 22, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Fill = new SolidColorBrush(Color.FromArgb(255, 46, 46, 46)) },
            align == "center" ? 23 : 32, 33);
        return desk;
    }

    /// <summary>框选时的放大镜（full / loupe / off）：放大镜加色值 / 只有放大镜 / 都不显示（只剩十字）。</summary>
    public static FrameworkElement Loupe(string loupe)
    {
        var desk = Desk();
        Place(desk, ShadowBlock(30, 20), 8, 10);
        var ink = new SolidColorBrush(Color.FromArgb(255, 51, 51, 51));
        Place(desk, new Rectangle { Width = 8, Height = 0.8, Fill = ink }, 30, 22);
        Place(desk, new Rectangle { Width = 0.8, Height = 8, Fill = ink }, 34, 18);
        if (loupe != "off")
        {
            var lens = new Grid { Width = 18, Height = 18 };
            lens.Children.Add(new Ellipse { Fill = new SolidColorBrush(Colors.White), Stroke = ink, StrokeThickness = 1 });
            lens.Children.Add(new Rectangle { Width = 3, Height = 3, Fill = new SolidColorBrush(Theme.AccentColor) });
            Place(desk, lens, 42, 4);
        }

        if (loupe == "full")
        {
            Place(desk, new Rectangle { Width = 20, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Fill = new SolidColorBrush(Color.FromArgb(255, 46, 46, 46)) }, 41, 26);
        }

        return desk;
    }

    /// <summary>便签那叠贴在哪边（left / right）、标签什么样（tabs / chips）、多大（small / standard / large）：几张小标签贴在屏幕边上，纸色是内容的颜色。</summary>
    public static FrameworkElement Deck(string edge = "right", string style = "tabs", string size = "standard")
    {
        var desk = Desk();
        var scale = size switch
        {
            "small" => 0.8,
            "large" => 1.25,
            _ => 1.0,
        };
        var width = (style == "chips" ? 7 : 15) * scale;
        var height = 6 * scale;
        var papers = new[] { Color.FromArgb(255, 255, 219, 107), Color.FromArgb(255, 255, 184, 199), Color.FromArgb(255, 168, 212, 255) };
        var top = (Height - 4 - (papers.Length * height + (papers.Length - 1) * 3 * scale)) / 2;
        for (var index = 0; index < papers.Length; index++)
        {
            var tab = new Grid { Width = width, Height = height, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(papers[index]) };
            if (style != "chips")
            {
                tab.Children.Add(new Rectangle
                {
                    Width = width * 0.5,
                    Height = 1.2,
                    RadiusX = 0.6,
                    RadiusY = 0.6,
                    Fill = new SolidColorBrush(Color.FromArgb(89, 0, 0, 0)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(2.5, 0, 0, 0),
                });
            }

            Place(desk, tab, edge == "left" ? 0 : Width - width, top + index * (height + 3 * scale));
        }

        return desk;
    }
}
