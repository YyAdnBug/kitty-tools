// 样式托盘（PLAN-v50，mac EditorToolbar.swift 的 StyleBar / Swatch）：截图遮罩和长图标注窗口共用。高 34、圆角 10，和工具栏同一套深色材质。
// 内容跟着工具换：有颜色的工具 8 个色点（取过色时后面多一个那个颜色的）、吸管和「更多样式」｜ 三档（文字是「A− 20 A+」）｜ 选中序号时「− n +」｜
// 选项分段（空心 / 实心 / 不透明、无底 / 描边 / 底色、矩形 / 椭圆、模糊 / 像素 / 涂黑）｜「虚线」「点线」｜ 打码的「自动」。
// 这里只管画和点了什么；给谁看、摆哪儿、点了改谁归开它的窗口（Actions）。不抢焦点：打着字时点它改样式，输入框接着打。
using System.Globalization;
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class StyleTray : Grid
{
    /// <summary>
    /// 点了什么：换颜色 / 三档 / 选项 / 虚线，字号换一档（−1 / 1），在字号那颗钮旁边弹档位菜单，编号加减，一键打码，吸管取色，
    /// 在「更多样式」那颗钮旁边弹 StylePanel（没给就没有这颗钮）。
    /// </summary>
    internal sealed record Actions(
        Action<Func<AnnotationStyle, AnnotationStyle>> Restyle, Action<int> Step, Action<FrameworkElement> FontMenu,
        Action<int> Renumber, Action Redact, Action Pick, Action<FrameworkElement>? More = null);

    /// <summary>「更多样式」的图标（mac slider.horizontal.3）：Segoe 的 Equalizer 是竖着的三条，转 90° 就是横的。</summary>
    private const string MoreGlyph = "\uE9E9";

    private readonly Actions _actions;
    private readonly StackPanel _row = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 2,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>色点（取的那个颜色是 −1）、三档、选项，和它们各自的下标。</summary>
    private readonly List<(Swatch Swatch, int Index)> _colors = new();
    private readonly List<(Swatch Swatch, int Index)> _weights = new();
    private readonly List<(Button Button, Border Fill, TextBlock Title, int Index)> _options = new();

    /// <summary>「虚线」「点线」：点亮着的那颗就回到实线。</summary>
    private readonly List<(Button Button, Border Fill, TextBlock Title, AnnotationDash Dash)> _dashes = new();

    /// <summary>文字的字号那颗钮、选中序号时的编号（只换字，不重排）。</summary>
    private (Button Button, TextBlock Text)? _size;
    private TextBlock? _number;

    /// <summary>现在排着的是谁的、取的颜色；上次照着画的样式（null = 刚排好，第一次照着画不出动画）。</summary>
    private AnnotationKind? _kind;
    private int? _custom;
    private AnnotationStyle? _shown;

    /// <summary>「更多样式」那颗钮（没颜色的工具 null）：托盘重排过，开着的面板要知道它挪到哪去了。</summary>
    public FrameworkElement? MoreButton { get; private set; }

    public StyleTray(Actions actions)
    {
        _actions = actions;
        Height = 34;
        RequestedTheme = ElementTheme.Dark;
        CornerRadius = new CornerRadius(10);
        BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline);
        BorderThickness = new Thickness(0.5);
        Visibility = Visibility.Collapsed;
        // 内容离外沿 6.5（mac 材质内缩 0.5 + 栈两头 6）：外圈 0.5 + 内圈 HudStrokeWidth + 剩下的
        Children.Add(new Border
        {
            CornerRadius = new CornerRadius(9.5),
            Background = SelectionOverlayWindow.HudMaterial(bar: true),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Padding = new Thickness(6 - Theme.Shot.HudStrokeWidth, 0, 6 - Theme.Shot.HudStrokeWidth, 0),
            Child = _row,
        });
    }

    /// <summary>排好以后多大。宽按里面那一排量：换工具时宽度正在滑，托盘自己的 DesiredSize 是滑到一半的宽。</summary>
    public Windows.Foundation.Size PreferredSize
    {
        get
        {
            _row.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return new Windows.Foundation.Size(_row.DesiredSize.Width + 13, Height);
        }
    }

    /// <summary>
    /// 换了工具、多了少了取的颜色或编号那一段就重排；样式变了只改选中的（点放大一下）。number：选中的是序号时它的编号，别的是 null。
    /// 交回重排过没有，窗口据此让位置和宽度滑过去。
    /// </summary>
    public bool Update(AnnotationKind kind, AnnotationStyle style, int? number)
    {
        var rebuilt = kind != _kind || (style.Custom is null) != (_custom is null) || (number is null) != (_number is null);
        if (rebuilt)
        {
            Rebuild(kind, style.Custom, numbered: number is not null);
            (_kind, _custom, _shown) = (kind, style.Custom, null);
        }
        else if (style.Custom is { } rgb && rgb != _custom)
        {
            // 换了取的颜色（拖着「更多样式」的滑杆）：只换那一颗的颜色，不重排整条托盘
            _colors[^1].Swatch.Recolor(CustomColor(rgb), CustomName(rgb));
            _custom = rgb;
        }

        if (_number is { } text && number is { } value)
        {
            text.Text = value.ToString(CultureInfo.InvariantCulture);
            AutomationProperties.SetName(text, T("编号 {0}", value));
        }

        if (style == _shown)
        {
            return rebuilt;
        }

        var animate = _shown is not null;
        _shown = style;
        if (_size is { } size)
        {
            size.Text.Text = SizeText(style.FontSize);
            AutomationProperties.SetItemStatus(size.Button, size.Text.Text);
        }

        foreach (var (swatch, index) in _colors)
        {
            // 取过色时亮的是取的那个，预设色都不亮
            swatch.Choose(style.Custom is null ? index == style.Color : index < 0, animate);
        }

        foreach (var (swatch, index) in _weights)
        {
            // 拖角改过大小的序号、自己调过粗细的三档都不亮；打码涂黑没有强弱：三档灰掉，不藏（托盘不变宽，选项不从鼠标下面跑开）
            swatch.Choose(style.Diameter is null && style.Width is null && index == style.Weight, animate);
            swatch.Button.IsEnabled = !AnnotationKinds.BlacksOut(kind, style);
        }

        foreach (var (button, fill, title, index) in _options)
        {
            Mark(button, fill, title, index == style.Option);
        }

        foreach (var (button, fill, title, dash) in _dashes)
        {
            // 不透明的矩形、椭圆画不出虚线：灰掉、不藏（同打码涂黑时的三档）
            button.IsEnabled = AnnotationKinds.CanDash(kind, style);
            Mark(button, fill, title, style.Dash == dash);
        }

        return rebuilt;
    }

    private static void Mark(Button button, Border fill, TextBlock title, bool on)
    {
        fill.Background = new SolidColorBrush(on ? Theme.Shot.HudSelectedFill : Colors.Transparent);
        // 没选中的 0.80：底浅了一档（HudMaterial 的 bar），字跟着提（mac HUD.barSecondaryText）
        title.Foreground = new SolidColorBrush(on ? Theme.Shot.HudLabel : SelectionOverlayWindow.Faded(Theme.Shot.HudLabel, 0.80 / 0.95));
        MarkChosen(button, on);
    }

    private static Color CustomColor(int rgb) => AnnotationRenderer.FromArgb(0xFF000000u | (uint)rgb);

    private static string CustomName(int rgb) => T("取的颜色 {0}", $"#{rgb:X6}");

    /// <summary>字号的档位菜单（勾着现在的），选了调 pick。</summary>
    public static IReadOnlyList<HudMenu.Entry> FontEntries(double current, Action<double> pick)
        => AnnotationStyle.FontSizes
            .Select(size => new HudMenu.Entry(SizeText(size) + " pt", () => pick(size), Checked: size == current))
            .ToList();

    /// <summary>字号的写法：整数不带小数。</summary>
    internal static string SizeText(double size) => size.ToString("0.#", CultureInfo.InvariantCulture);

    private void Rebuild(AnnotationKind kind, int? custom, bool numbered)
    {
        _row.Children.Clear();
        _colors.Clear();
        _weights.Clear();
        _options.Clear();
        _dashes.Clear();
        _size = null;
        _number = null;
        MoreButton = null;
        if (AnnotationKinds.HasColor(kind))
        {
            for (var palette = 0; palette < AnnotationPalette.Argb.Length; palette++)
            {
                var index = palette;
                var swatch = new Swatch(14, AnnotationRenderer.ColorOf(index), outlined: true, T("{0}色", T(AnnotationPalette.Titles[index])));
                swatch.Button.Click += (_, _) => _actions.Restyle(style => style with { Color = index, Custom = null });
                _colors.Add((swatch, index));
                _row.Children.Add(swatch.Button);
            }

            if (custom is { } rgb)
            {
                // 已经在用它：点了不做事
                var picked = new Swatch(14, CustomColor(rgb), outlined: true, CustomName(rgb));
                _colors.Add((picked, -1));
                _row.Children.Add(picked.Button);
            }

            var dropper = IconKey(Glyphs.Eyedropper, T("吸管取色"), T("吸管：从截图里取一个颜色"));
            dropper.Click += (_, _) => _actions.Pick();
            _row.Children.Add(dropper);
            if (_actions.More is { } openMore)
            {
                var more = IconKey(
                    MoreGlyph, T("更多样式"),
                    AnnotationKinds.WidthRange(kind) is null ? T("更多样式：任意颜色、不透明度") : T("更多样式：任意颜色、不透明度、粗细"));
                ((FontIcon)more.Content).RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
                ((FontIcon)more.Content).RenderTransform = new RotateTransform { Angle = 90 };
                more.Click += (_, _) => openMore(more);
                MoreButton = more;
                _row.Children.Add(more);
            }

            _row.Children.Add(SelectionOverlayWindow.Separator());
        }

        if (kind == AnnotationKind.Text)
        {
            // 文字不出三档，换成字号
            var text = Label(string.Empty);
            var button = Key(text, T("字号"), _actions.FontMenu);
            ToolTipService.SetToolTip(button, T("选择字号"));
            _size = (button, text);
            _row.Children.Add(Track(
                Key(Label("A−"), T("缩小字号"), _ => _actions.Step(-1)), button, Key(Label("A+"), T("放大字号"), _ => _actions.Step(1))));
        }
        else
        {
            var titles = AnnotationKinds.WeightTitles(kind);
            for (var weight = 0; weight < titles.Length; weight++)
            {
                var index = weight;
                var swatch = new Swatch(index switch { 0 => 4, 1 => 7, _ => 10 }, Theme.Shot.HudLabel, outlined: false, T(titles[index]));
                // 序号拖角改过的大小、「更多样式」里调的粗细：点了三档就回到三档
                swatch.Button.Click += (_, _) => _actions.Restyle(style => style.Picked(index));
                _weights.Add((swatch, index));
                _row.Children.Add(swatch.Button);
            }
        }

        if (numbered)
        {
            _number = Label(string.Empty);
            _number.Width = 26;
            _number.TextAlignment = TextAlignment.Center;
            var track = Track(
                Key(Label("−"), T("编号减一"), _ => _actions.Renumber(-1)), _number, Key(Label("+"), T("编号加一"), _ => _actions.Renumber(1)));
            ToolTipService.SetToolTip(track, T("改这个序号的编号"));
            _row.Children.Add(SelectionOverlayWindow.Separator());
            _row.Children.Add(track);
        }

        var options = AnnotationKinds.OptionTitles(kind);
        if (options.Length > 0)
        {
            // 打码把模糊排前面（下标照旧）
            _row.Children.Add(SelectionOverlayWindow.Separator());
            _row.Children.Add(Track(AnnotationKinds.OptionOrder(kind).Select(index => Option(T(options[index]), index)).ToArray()));
        }

        if (AnnotationKinds.HasDash(kind))
        {
            _row.Children.Add(SelectionOverlayWindow.Separator());
            _row.Children.Add(Track(Dash(T("虚线"), AnnotationDash.Dashed), Dash(T("点线"), AnnotationDash.Dotted)));
        }

        if (kind == AnnotationKind.Mosaic)
        {
            // 一个动作，放最后
            var track = Track(Key(Label(T("自动")), T("自动打码"), _ => _actions.Redact()));
            ToolTipService.SetToolTip(track, T("找出手机号、邮箱、银行卡号、身份证号和密钥，自动打码"));
            _row.Children.Add(SelectionOverlayWindow.Separator());
            _row.Children.Add(track);
        }
    }

    private Button Option(string name, int index)
    {
        var (button, fill, title) = Segment(name);
        button.Click += (_, _) => _actions.Restyle(style => style with { Option = index });
        _options.Add((button, fill, title, index));
        return button;
    }

    private Button Dash(string name, AnnotationDash dash)
    {
        var (button, fill, title) = Segment(name);
        button.Click += (_, _) => _actions.Restyle(style => style.DashToggled(dash));
        _dashes.Add((button, fill, title, dash));
        return button;
    }

    /// <summary>选项里的一段：字宽 + 两边各 8，没有悬停底，选中的垫一块。底垫在内容上，按钮自己悬停、按下不会把它换掉。</summary>
    private static (Button Button, Border Fill, TextBlock Title) Segment(string name)
    {
        var title = Label(name);
        var fill = new Border { Height = 22, CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 0, 8, 0), Child = title };
        return (Plain(fill, name, hovers: false), fill, title);
    }

    /// <summary>色点后面的符号钮：吸管、更多样式（26 × 26、圆角 4、图标 12）。</summary>
    private static Button IconKey(string glyph, string name, string tip)
    {
        var button = Plain(new FontIcon { Glyph = glyph, FontSize = 12, Foreground = new SolidColorBrush(Theme.Shot.HudLabel) }, name);
        button.Width = 26;
        button.Height = 26;
        ToolTipService.SetToolTip(button, tip);
        return button;
    }

    /// <summary>字号、编号、选项、「自动」的轨道：高 26（里面 22 + 上下各 2）、圆角 6，里面的钮内缩 2、圆角 4（同心）。</summary>
    private static Border Track(params UIElement[] parts)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var part in parts)
        {
            row.Children.Add(part);
        }

        return new Border
        {
            Background = new SolidColorBrush(Theme.Shot.ChipFill),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = row,
        };
    }

    /// <summary>轨道里的一颗字钮：高 22、最窄 26，悬停出底。</summary>
    private static Button Key(TextBlock label, string name, Action<Button> click)
    {
        var button = Plain(label, name);
        button.Height = 22;
        button.MinWidth = 26;
        button.Padding = new Thickness(2, 0, 2, 0);
        button.Click += (_, _) => click(button);
        return button;
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = Microsoft.UI.Text.FontWeights.Medium,
        Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Button Plain(UIElement content, string name, bool hovers = true)
    {
        var button = new Button
        {
            Content = content,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            CornerRadius = new CornerRadius(4),
            // 点了就失焦会把打着的字收下
            AllowFocusOnInteraction = false,
        };
        AutomationProperties.SetName(button, name);
        SelectionOverlayWindow.Dress(button, hovers);
        return button;
    }

    /// <summary>读屏念这颗是不是选着的。</summary>
    private static void MarkChosen(Button button, bool on) => AutomationProperties.SetItemStatus(button, on ? T("已选中") : string.Empty);

    /// <summary>一个色点 / 粗细点（mac Swatch），占 26 × 26：选中时外面一圈 2 宽的强调色环（离点 2），连点一起放大到 1.1。</summary>
    private sealed class Swatch
    {
        private readonly Grid _body = new() { Width = 26, Height = 26 };
        private readonly Border _dot;
        private readonly Border _ring;
        private bool _chosen;

        public Swatch(double diameter, Color fill, bool outlined, string name)
        {
            _dot = new Border
            {
                Width = diameter,
                Height = diameter,
                CornerRadius = new CornerRadius(diameter / 2),
                Background = new SolidColorBrush(fill),
                // 黑色在深色的托盘上也看得见
                BorderBrush = new SolidColorBrush(Theme.Argb((byte)(Theme.IncreaseContrast ? 153 : 89), 255, 255, 255)),
                BorderThickness = new Thickness(outlined ? 0.5 : 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _body.Children.Add(_dot);
            _ring = new Border
            {
                Width = diameter + 8,
                Height = diameter + 8,
                CornerRadius = new CornerRadius(diameter / 2 + 4),
                BorderBrush = new SolidColorBrush(Theme.Shot.Accent),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _body.Children.Add(_ring);
            ElementCompositionPreview.GetElementVisual(_ring).Opacity = 0f;
            Button = Plain(_body, name, hovers: false);
            Button.Width = 26;
            Button.Height = 26;
            ToolTipService.SetToolTip(Button, name);
        }

        public Button Button { get; }

        /// <summary>换这一颗的颜色和名字（取的颜色）。</summary>
        public void Recolor(Color fill, string name)
        {
            _dot.Background = new SolidColorBrush(fill);
            AutomationProperties.SetName(Button, name);
            ToolTipService.SetToolTip(Button, name);
        }

        /// <summary>选中 / 取消。animate：放大沿 pop、环 0.12 秒淡变；刚排出来的直接摆好。</summary>
        public void Choose(bool on, bool animate)
        {
            if (on == _chosen)
            {
                return;
            }

            _chosen = on;
            MarkChosen(Button, on);
            var body = ElementCompositionPreview.GetElementVisual(_body);
            var target = on ? new Vector3(1.1f, 1.1f, 1) : Vector3.One;
            body.CenterPoint = new Vector3(13, 13, 0);
            if (animate && MotionCurves.Effective(MotionCurve.Pop, Motion.Reduced) is { } pop)
            {
                body.StartAnimation("Scale", Motion.CurveTo(body.Compositor, target, pop));
                Motion.Fade(_ring, on ? 1f : 0f, MotionCurves.FadeInSeconds);
                return;
            }

            var ring = ElementCompositionPreview.GetElementVisual(_ring);
            body.StopAnimation("Scale");
            ring.StopAnimation("Opacity");
            body.Scale = target;
            ring.Opacity = on ? 1f : 0f;
        }
    }
}
