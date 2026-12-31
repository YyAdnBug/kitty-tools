// 设置里「选项本身是图」的一行（PLAN-v44，设置焕新 A5，照 mac Settings/ThumbnailRow.swift）：左边名字 + 一句随选项换的小字，
// 右边一排 72 × 46 的缩略图（和别的控件一样放在行的右边）。选中的样子同通用 › 外观：外面一圈 2.5 的强调色、隔 1.5 的缝、圆角同心，
// 名字加粗；换选中只让那一圈淡入。←→ 换选项。缩略图里不写字：一小块桌面（壁纸渐变 + 底边一条任务栏，Windows 的桌面）+ 白色圆角块
// （带一片淡影子，mac ThumbnailBlock）；桌面按缩略图的圆角裁掉。
// 一行放不下（英文名字长、窗口窄）时整排缩略图换到名字下面一行、仍靠右（mac ViewThatFits，PLAN-v44 复查外壳 12）。
// 一页 / 一个子页里最要紧的那个样式用整行铺开的大卡（LargeRow，PLAN-v53，mac .largeCards）。
// 各个设置的缩略图在后半（Placement、PanelPosition、AudioSource、ToolbarAlign、Loupe、WindowShadow、TranslateOverlay、Deck、
// NoteSize、PanelStyle、StatusLook、StatusPower、ReminderAlert）。
using System.Numerics;
using KittyTools.Infrastructure;
using KittyTools.Ui;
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

internal static partial class Thumbnails
{
    public const double Width = 72;
    public const double Height = 46;

    /// <summary>名字下面没有那句：图已经画清楚了的行（mac d6f136a3，caption 是 nil）。</summary>
    public static readonly Func<int, string> NoCaption = static _ => string.Empty;

    /// <summary>
    /// 一行缩略图：title 左边的名字；caption(i) 选第 i 项时名字下面那句；names 缩略图下面的名字；draw(i) 第 i 张缩略图；
    /// changed(i) 选了第 i 项（调用方存设置）。返回那一行（Card，GroupCards 照样连进框里）。
    /// </summary>
    public static Border Row(string title, Func<int, string> caption, string? info, string[] names, Func<int, FrameworkElement> draw,
        int selected, Action<int> changed, double width = Width, double height = Height)
    {
        var picker = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top };
        Border? card = null;
        // 放不放得下一行（建好行之后才有）
        Action<double>? fit = null;
        var cells = new Cells(title, names, selected, index =>
        {
            if (card is not null)
            {
                SettingsUi.SetDescription(card, caption(index));
                // 左边那句跟着换，淡进来（mac .contentTransition(.opacity)）
                if (SettingsUi.DescriptionLabel(card) is { } label)
                {
                    Motion.FadeIn(label, Core.MotionCurves.FadeInSeconds);
                }

                // 那句长短变了，放不放得下一行也可能跟着变
                fit?.Invoke(card.ActualWidth);
            }

            changed(index);
        });
        for (var index = 0; index < names.Length; index++)
        {
            var thumbnail = draw(index);
            thumbnail.Width = width;
            thumbnail.Height = height;
            // 桌面按缩略图的圆角裁（Canvas 不裁子元素，直角会露出圆角外沿，PLAN-v44 复查 B1）：外框圆角 6 减描边 0.5
            ClipRounded(thumbnail, 5.5f);
            var frame = Frame(height);
            frame.Width = width;
            frame.Child = thumbnail;
            // 缩略图和名字之间 8（mac 选中圈的 4 + 间距 4）
            picker.Children.Add(cells.Add(frame, spacing: 4));
        }

        // 选中圈往外露：最右一张缩略图的右边和别的行的控件右边线对齐（mac .padding(.trailing, -ring)）
        picker.Margin = new Thickness(0, -4, -4, -2);
        AutomationProperties.SetName(picker, title);
        card = SettingsUi.Card(title, caption(cells.Current), picker, info: info, top: true);
        cells.Show(animate: false);
        var wrap = WrapWhenNarrow(card, picker);
        fit = wrap;
        card.SizeChanged += (_, args) => wrap(args.NewSize.Width);
        return card;
    }

    /// <summary>整行大卡的画面高（mac ThumbnailMetrics.largeHeight）。</summary>
    public const double LargeHeight = 74;

    /// <summary>
    /// 整行铺开的大卡（PLAN-v53，mac ThumbnailRow 的 .largeCards）：一页 / 一个子页里最要紧的那个样式用它（状态屏的「样式」、提醒的「提醒方式」），一处最多一个。
    /// 上面一行是名字 + 随选项换的那句、行尾 ⓘ，下面几张等宽的卡（高 74、圈和圈之间 10），选中圈和小缩略图同一套。
    /// draw(i, 宽)：照那一格实际的宽度画（高 74）；窗口拉宽、收窄时重画，画的内容、那句说明变了（换了图标、拨了别的开关）调 redraw。
    /// </summary>
    public static Border LargeRow(string title, Func<int, string> caption, string? info, string[] names, Func<int, double, FrameworkElement> draw,
        int selected, Action<int> changed, out Action redraw)
    {
        var note = new TextBlock { FontSize = 12, Foreground = Theme.SecondaryText(), TextWrapping = TextWrapping.Wrap };
        var cells = new Cells(title, names, selected, index =>
        {
            Caption(index);
            Motion.FadeIn(note, Core.MotionCurves.FadeInSeconds);
            changed(index);
        });
        // 没有那句时不占一行
        void Caption(int index)
        {
            note.Text = caption(index);
            note.Visibility = note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        Caption(cells.Current);
        var texts = new StackPanel { Spacing = 2, Children = { new TextBlock { Text = title, FontSize = 14 }, note } };
        var head = new Grid { ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(texts);
        Button? about = null;
        if (info is not null)
        {
            about = SettingsUi.InfoButton(title, info);
            about.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(about, 1);
            head.Children.Add(about);
        }

        // 左右选中圈往外露：首尾两张卡的画面贴着行的左右边线（mac .padding(.horizontal, -ring)）
        var picker = new Grid { ColumnSpacing = 10, Margin = new Thickness(-4, 0, -4, 0) };
        AutomationProperties.SetName(picker, title);
        var paints = new List<Action>();
        for (var index = 0; index < names.Length; index++)
        {
            var at = index;
            var frame = Frame(LargeHeight);
            var drawn = 0.0;
            void Paint()
            {
                // 还没排过版、不知道多宽时不画：排好那一下会画
                if (drawn <= 0)
                {
                    return;
                }

                var picture = draw(at, drawn);
                picture.Width = drawn;
                picture.Height = LargeHeight;
                ClipRounded(picture, 5.5f);
                frame.Child = picture;
            }

            frame.SizeChanged += (_, args) =>
            {
                if (Math.Abs(args.NewSize.Width - drawn) >= 1)
                {
                    drawn = args.NewSize.Width;
                    Paint();
                }
            };
            paints.Add(Paint);
            var cell = cells.Add(frame, spacing: 5);
            cell.HorizontalAlignment = HorizontalAlignment.Stretch;
            cell.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            picker.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(cell, index);
            picker.Children.Add(cell);
        }

        redraw = () =>
        {
            Caption(cells.Current);
            paints.ForEach(paint => paint());
        };
        cells.Show(animate: false);
        var row = SettingsUi.Row(new StackPanel { Spacing = 8, Children = { head, picker } });
        AutomationProperties.SetName(row, title);
        if (about is not null)
        {
            SettingsUi.RevealsInfo(row, about);
        }

        return row;
    }

    /// <summary>缩略图的外框：圆角 6、0.5 的发丝线，四周留 4 给选中圈（描边 2.5 + 缝 1.5）。</summary>
    private static Border Frame(double height) => new()
    {
        Height = height,
        CornerRadius = new CornerRadius(6),
        BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
        BorderThickness = new Thickness(0.5),
        Margin = new Thickness(4),
    };

    /// <summary>几张缩略图里选一张：选中圈、下面的名字、按下去变淡、←→ 换选项、读屏。picked(i) 只在真的换了时调。</summary>
    private sealed class Cells(string title, string[] names, int selected, Action<int> picked)
    {
        private readonly List<Border> _rings = new();
        private readonly List<TextBlock> _labels = new();
        private readonly List<Button> _buttons = new();

        public int Current { get; private set; } = Math.Clamp(selected, 0, names.Length - 1);

        /// <summary>下一张：frame 是画面（Frame 建的外框），spacing 是它和名字之间空多少。</summary>
        public Button Add(Border frame, double spacing)
        {
            var at = _buttons.Count;
            // 选中圈：外圆角 10（= 6 + 缝 1.5 + 圈 2.5，同心）
            var ring = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(2.5),
                // 高对比度时是系统的高亮色（PLAN-v44 复查 B4）
                BorderBrush = SettingsWindow.AccentFill(),
                IsHitTestVisible = false,
            };
            var label = new TextBlock { Text = names[at], FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis };
            // 圈贴着图：名字比图宽时（英文）不跟着撑宽（mac 的圈是图的 overlay）；大卡的图不定宽，铺满一格
            var picture = new Grid
            {
                Children = { frame, ring },
                HorizontalAlignment = double.IsNaN(frame.Width) ? HorizontalAlignment.Stretch : HorizontalAlignment.Center,
            };
            var stack = new StackPanel { Spacing = spacing, Children = { picture, label } };
            var button = new Button
            {
                Content = stack,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                // 按钮按这个圆角裁内容：跟着选中圈写 10 的话，底下那行字长一点（英文的 Elements in Windows）两头就被切掉一两个像素
                CornerRadius = new CornerRadius(4),
            };
            SettingsUi.Plain(button);
            // 读屏念「行名，选项」（mac 一排是一组、组名是行名：「截完图放哪，角落的缩略图，已选中」）
            AutomationProperties.SetName(button, T("{0}，{1}", title, names[at]));
            button.Click += (_, _) => Pick(at);
            // 按下去整张淡一点（mac ThumbnailButtonStyle 0.75、hover 0.1 s），不缩放
            stack.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(0.1) };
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
                if (step != 0 && at + step >= 0 && at + step < _buttons.Count)
                {
                    args.Handled = true;
                    Pick(at + step);
                    _buttons[at + step].Focus(FocusState.Keyboard);
                }
            };
            _rings.Add(ring);
            _labels.Add(label);
            _buttons.Add(button);
            return button;
        }

        public void Show(bool animate)
        {
            for (var i = 0; i < _rings.Count; i++)
            {
                var on = i == Current;
                _labels[i].FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                _labels[i].Foreground = on ? Theme.PrimaryText() : Theme.SecondaryText();
                AutomationProperties.SetItemStatus(_buttons[i], on ? T("已选中") : string.Empty);
                // 选中圈只淡入 / 淡出（mac fadeIn），不做别的动画
                if (animate)
                {
                    Motion.Fade(_rings[i], on ? 1f : 0f, Core.MotionCurves.FadeInSeconds);
                }
                else
                {
                    // 刚建好当场定：放一段极短的动画也要到下一帧才生效，换页那一帧每一格都闪出圈
                    Motion.Crossfade(_rings[i], on, fromZero: false, animate: false);
                }
            }
        }

        private void Pick(int index)
        {
            if (index == Current)
            {
                return;
            }

            Current = index;
            Show(animate: true);
            picked(index);
        }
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

    /// <summary>按圆角裁掉一块（Canvas / Grid 不裁子元素：合成层按大小挂一个圆角裁剪）。大小变了跟着重挂。</summary>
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

    /// <summary>窗口截图带不带阴影（mac WindowShadowThumbnail）：截出来的图（虚线）比窗口大一圈、带阴影和透明边 / 和窗口差不多大、直角裁下。</summary>
    public static FrameworkElement WindowShadow(bool shadow)
    {
        var desk = Desk();
        if (shadow)
        {
            var window = new Border { Width = 36, Height = 22, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(BlockColor()) };
            Place(desk, Shadowed(window, 4, BlockColor(), 0.45, 4, 2), 18, 10);
            Place(desk, Ghost(52, 36), 10, 3);
        }
        else
        {
            Place(desk, ShadowBlock(36, 22, 1), 18, 10);
            Place(desk, Ghost(38, 24), 17, 9);
        }

        return desk;
    }

    /// <summary>截图翻译（mac TranslateOverlayThumbnail）：在浮窗里看（一块截图旁边一扇小浮窗）/ 盖回原图（截图上的字换成强调色的译文）。</summary>
    public static FrameworkElement TranslateOverlay(bool overlay)
    {
        var desk = Desk();
        if (overlay)
        {
            Shot(46, 28, 13, 7, covered: true);
            return desk;
        }

        Shot(34, 24, 5, 9, covered: false);
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var accent = Theme.AccentColor;
        var panel = new StackPanel { Spacing = 2, Padding = new Thickness(2.5) };
        foreach (var fill in new[] { Color.FromArgb(89, accent.R, accent.G, accent.B), dark ? Color.FromArgb(31, 255, 255, 255) : Color.FromArgb(31, 0, 0, 0) })
        {
            panel.Children.Add(new Rectangle { Height = 9, RadiusX = 1.5, RadiusY = 1.5, Fill = new SolidColorBrush(fill) });
        }

        Place(desk, new Border
        {
            Width = 26,
            Height = 28,
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(dark ? Color.FromArgb(235, 44, 44, 44) : Color.FromArgb(235, 246, 246, 246)),
            Child = panel,
        }, 42, 5);
        return desk;

        // 一块截图：三行字（盖回的是强调色），外面一圈强调色的框
        void Shot(double width, double height, double x, double y, bool covered)
        {
            var brand = new SolidColorBrush(Theme.AccentColor);
            Place(desk, ShadowBlock(width, height, 1.5), x, y);
            var ink = covered ? new SolidColorBrush(Theme.AccentColor) { Opacity = 0.8 } : new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
            var top = y + (height - 14) / 2;
            foreach (var fraction in new[] { 0.75, 0.55, 0.68 })
            {
                Place(desk, new Rectangle { Width = (width - 10) * fraction, Height = 2, RadiusX = 1, RadiusY = 1, Fill = ink }, x + 5, top);
                top += 6;
            }

            Place(desk, new Rectangle { Width = width + 4, Height = height + 4, Stroke = brand, StrokeThickness = 0.8 }, x - 2, y - 2);
        }
    }

    /// <summary>几张标签的纸色（柠檬、玫瑰、天蓝）：内容的颜色，不跟界面的强调色。</summary>
    private static readonly Color[] Papers = { Color.FromArgb(255, 255, 219, 107), Color.FromArgb(255, 255, 184, 199), Color.FromArgb(255, 168, 212, 255) };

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
        var top = (Height - 4 - (Papers.Length * height + (Papers.Length - 1) * 3 * scale)) / 2;
        for (var index = 0; index < Papers.Length; index++)
        {
            var tab = new Grid { Width = width, Height = height, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Papers[index]) };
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

    /// <summary>便签大小（small / medium / large / extraLarge，mac NoteSizeThumbnail）：屏幕边上一列小标签，旁边打开的那张便签小 / 中 / 大 / 特大（贴在哪边照「位置」）。</summary>
    public static FrameworkElement NoteSize(string size, string edge = "right")
    {
        var desk = Desk();
        var (width, height) = size switch
        {
            "small" => (20.0, 15.0),
            "large" => (31.0, 24.0),
            "extraLarge" => (38.0, 30.0),
            _ => (25.0, 19.0),
        };
        var left = edge == "left";
        // 一列标签宽 9、离屏幕边 2，便签离它 2；竖着在任务栏上面那块里居中
        for (var index = 0; index < Papers.Length; index++)
        {
            Place(desk, new Rectangle { Width = 9, Height = 4, RadiusX = 1, RadiusY = 1, Fill = new SolidColorBrush(Papers[index]) },
                left ? 2 : Width - 11, 13 + index * 6);
        }

        var note = new Canvas { Width = width, Height = height };
        Place(note, new Border { Width = width, Height = height, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Papers[0]) }, 0, 0);
        Place(note, Line(width * 0.5, 1.2, Color.FromArgb(89, 0, 0, 0)), 3, 3);
        Place(note, Line(width * 0.65, 1.2, Color.FromArgb(46, 0, 0, 0)), 3, 6.2);
        Place(desk, Shadowed(note, 2, Papers[0], 0.18, 1, 0.5), left ? 13 : Width - 13 - width, (Height - 4 - height) / 2);
        return desk;
    }

    /// <summary>一道字（图里不写字，用两头圆的横线代替）。</summary>
    private static Rectangle Line(double width, double height, Color color)
        => new() { Width = width, Height = height, RadiusX = height / 2, RadiusY = height / 2, Fill = new SolidColorBrush(color) };

    private static Color White(double opacity) => Color.FromArgb((byte)Math.Round(opacity * 255), 255, 255, 255);

    /// <summary>
    /// 状态屏「样式」的大卡（blackout / sign / dim / clear，mac StatusLookThumbnail + StatusNoticeSketch）：一小块桌面上缩小的那个样子——熄屏纯黑；
    /// 告示黑底、正中表情 + 两道字 + 一道时间；透出压暗、后面的窗口还看得见；不遮屏只在顶边正中一颗胶囊。
    /// </summary>
    public static FrameworkElement StatusLook(string look, string symbol, double width)
    {
        var desk = Desk(width, LargeHeight);
        Place(desk, ShadowBlock(40, 24, 3), 8, 8);
        Notice(desk, look, symbol, hasDetail: true, width);
        return desk;
    }

    /// <summary>缩小的状态屏，盖满 desk（宽 width、高 LargeHeight）；状态屏的样式卡、提醒的「进入状态屏」那张都用它。</summary>
    private static void Notice(Canvas desk, string look, string symbol, bool hasDetail, double width)
    {
        const double unit = LargeHeight / 100;
        if (look == Core.StatusPresets.Clear)
        {
            // 不遮屏：顶边正中一颗胶囊
            var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 * unit, VerticalAlignment = VerticalAlignment.Center };
            if (symbol.Length > 0)
            {
                words.Children.Add(StatusEmoji.Still(symbol, 10 * unit, dark: true));
            }

            words.Children.Add(Line(width * 0.16, 2.5, White(0.9)));
            var capsule = new Border
            {
                Height = 15 * unit,
                Padding = new Thickness(6 * unit, 0, 6 * unit, 0),
                CornerRadius = new CornerRadius(7.5 * unit),
                Background = new SolidColorBrush(Color.FromArgb(199, 0, 0, 0)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = words,
            };
            Place(desk, new Grid { Width = width, Children = { capsule } }, 0, 6 * unit);
            return;
        }

        var fill = look == Core.StatusPresets.Blackout ? Colors.Black
            : look == Core.StatusPresets.Dim ? Color.FromArgb(153, 0, 0, 0)
            : Color.FromArgb(255, 18, 18, 18);
        var cover = new Grid { Width = width, Height = LargeHeight, Background = new SolidColorBrush(fill) };
        Place(desk, cover, 0, 0);
        if (look == Core.StatusPresets.Blackout)
        {
            return;
        }

        var column = new StackPanel { Spacing = 5 * unit, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (symbol.Length > 0)
        {
            column.Children.Add(StatusEmoji.Still(symbol, 30 * unit, dark: true));
        }

        column.Children.Add(Line(width * 0.34, 6 * unit, White(0.92)));
        if (hasDetail)
        {
            column.Children.Add(Line(width * 0.24, 3.5 * unit, White(0.5)));
        }

        column.Children.Add(Line(width * 0.14, 3 * unit, White(0.3)));
        cover.Children.Add(column);
    }

    /// <summary>
    /// 状态屏「电源」（normal / awake / displayOn，mac StatusPowerThumbnail）：照常（屏幕熄了、电脑睡了：月亮）/ 不睡眠（屏幕熄了、电脑醒着：咖啡杯）/
    /// 屏幕常亮（亮着：太阳）。符号是 Segoe 里意思对得上的那个。
    /// </summary>
    public static FrameworkElement StatusPower(string power)
    {
        var desk = Desk();
        var on = power == Core.StatusPresets.DisplayOn;
        if (!on)
        {
            Place(desk, new Rectangle { Width = Width, Height = Height, Fill = new SolidColorBrush(Color.FromArgb(209, 0, 0, 0)) }, 0, 0);
        }

        Place(desk, new Border
        {
            Width = 25,
            Height = 25,
            CornerRadius = new CornerRadius(12.5),
            Background = new SolidColorBrush(White(on ? 0.85 : 0.12)),
            Child = new FontIcon
            {
                Glyph = on ? Glyphs.Brightness : power == Core.StatusPresets.Awake ? "\uEC32" : Glyphs.Sleep,
                FontSize = 15,
                Foreground = new SolidColorBrush(on ? Theme.AccentColor : White(0.9)),
            },
        }, (Width - 25) / 2, (Height - 25) / 2);
        return desk;
    }

    /// <summary>
    /// 提醒「提醒方式」的大卡（light / glow / full / status，mac ReminderAlertThumbnail）：小桌面 + 到点的那种样子，按卡的宽缩放（坐标按 190 宽摆）——
    /// 挂着的那条提示（画在屏幕顶上）/ 四边一圈强调色的光 + 那条提示 / 整屏压暗、正中一块底板 / 进入状态屏（画自带的「马上回来」）。
    /// </summary>
    public static FrameworkElement ReminderAlert(string alert, string symbol, bool hasDetail, double width)
    {
        var desk = Desk(width, LargeHeight);
        var scale = width / 190;
        Place(desk, ShadowBlock(150 * scale, 58 * scale, 4 * scale), 16 * scale, 16 * scale);
        switch (alert)
        {
            case Core.Reminder.Status:
                Notice(desk, Core.StatusPresets.Sign, "alarm-clock", hasDetail: false, width);
                break;
            case Core.Reminder.Full:
                var cover = new Grid { Width = width, Height = LargeHeight, Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)) };
                var plate = new StackPanel { Spacing = 5 * scale, HorizontalAlignment = HorizontalAlignment.Center };
                plate.Children.Add(ReminderIcon(symbol, 16 * scale));
                plate.Children.Add(Line(40 * scale, 3.5 * scale, White(0.92)));
                plate.Children.Add(Line(28 * scale, 2.5 * scale, White(0.45)));
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 * scale, HorizontalAlignment = HorizontalAlignment.Center };
                for (var index = 0; index < 3; index++)
                {
                    buttons.Children.Add(Line(13 * scale, 7 * scale, White(0.2)));
                }

                buttons.Children.Add(Line(18 * scale, 7 * scale, White(0.85)));
                plate.Children.Add(buttons);
                cover.Children.Add(new Border
                {
                    Padding = new Thickness(9 * scale, 6 * scale, 9 * scale, 6 * scale),
                    CornerRadius = new CornerRadius(8 * scale),
                    Background = new SolidColorBrush(Color.FromArgb(255, 38, 38, 38)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = plate,
                });
                Place(desk, cover, 0, 0);
                break;
            default:
                if (alert == Core.Reminder.Glow)
                {
                    // 从边上往里淡掉的一圈光（mac 是描边 7 再模糊 5）：几圈越往里越淡的框
                    var accent = Theme.AccentColor;
                    for (var ring = 0; ring < 5; ring++)
                    {
                        var inset = ring * 1.6 * scale;
                        Place(desk, new Rectangle
                        {
                            Width = width - 2 * inset,
                            Height = LargeHeight - 2 * inset,
                            Stroke = new SolidColorBrush(Color.FromArgb((byte)(230 - ring * 46), accent.R, accent.G, accent.B)),
                            StrokeThickness = 1.6 * scale,
                        }, inset, inset);
                    }
                }

                var words = new StackPanel { Spacing = 4 * scale, VerticalAlignment = VerticalAlignment.Center };
                words.Children.Add(Left(Line(44 * scale, 3.5 * scale, White(0.92))));
                if (hasDetail)
                {
                    words.Children.Add(Left(Line(32 * scale, 2.5 * scale, White(0.45))));
                }

                var card = new Grid
                {
                    Width = 156 * scale,
                    Height = 34 * scale,
                    Padding = new Thickness(9 * scale, 0, 9 * scale, 0),
                    ColumnSpacing = 6 * scale,
                    CornerRadius = new CornerRadius(11 * scale),
                    Background = new SolidColorBrush(Color.FromArgb(235, 0, 0, 0)),
                };
                card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                card.Children.Add(ReminderIcon(symbol, 20 * scale));
                Grid.SetColumn(words, 1);
                card.Children.Add(words);
                var answers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 * scale, VerticalAlignment = VerticalAlignment.Center };
                answers.Children.Add(Line(20 * scale, 10 * scale, White(0.22)));
                answers.Children.Add(Line(22 * scale, 10 * scale, White(0.85)));
                Grid.SetColumn(answers, 2);
                card.Children.Add(answers);
                Place(desk, card, (width - 156 * scale) / 2, 4 * scale);
                break;
        }

        return desk;

        static Rectangle Left(Rectangle line)
        {
            line.HorizontalAlignment = HorizontalAlignment.Left;
            return line;
        }

        static FrameworkElement ReminderIcon(string symbol, double size)
        {
            var icon = symbol.Length > 0 ? StatusEmoji.Still(symbol, size, dark: true) : KindTile.Create("reminders", FeatureIcons.Reminders, size);
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }
    }
}
