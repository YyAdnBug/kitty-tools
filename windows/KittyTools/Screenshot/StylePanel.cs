// 「更多样式」面板（PLAN-v63，mac StylePanel.swift）：样式托盘上那颗滑杆钮点开，任意颜色（色相 / 饱和度 / 亮度）、不透明度、粗细各一条滑杆。
// 装在一个 HudMenu 里弹出来：同时最多开一个、Esc 和点外面先收它，和别的 HUD 菜单同一套。拖着只改样子（live），松手才算一次改动（记一步撤销、
// 记成工具的样式）；拖到一半被收起（Esc）当成松手。截图遮罩和长图标注窗口都能用（StyleTray.Actions.More）。
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class StylePanel : StackPanel
{
    /// <summary>live：还拖着；改完（松手、读屏调一格）是 false。</summary>
    internal delegate void Change(bool live, Func<AnnotationStyle, AnnotationStyle> change);

    private const double PanelWidth = 252;
    private const double RowHeight = 28;

    private readonly Change _change;
    private readonly List<HudSlider> _sliders = new();
    private double _hue;
    private double _saturation;
    private double _brightness;

    public StylePanel(AnnotationKind kind, AnnotationStyle style, Change change)
    {
        _change = change;
        (_hue, _saturation, _brightness) = style.Hsb;
        // 外面那圈描边占掉的（HudMenu）从留边里扣
        var edge = 0.5 + Theme.Shot.HudStrokeWidth;
        Width = PanelWidth - edge * 2;
        Padding = new Thickness(12 - edge, 6 - edge, 12 - edge, 6 - edge);

        Add(T("色相"), _hue, value => $"{Math.Round(value * 360)}°", (value, live) =>
        {
            _hue = value;
            Recolor(live);
        }).Paint(Enumerable.Range(0, 7).Select(step => Shade(step / 6.0, 1, 1)).ToArray());
        Add(T("饱和度"), _saturation, Percent, (value, live) =>
        {
            _saturation = value;
            Recolor(live);
        });
        Add(T("亮度"), _brightness, Percent, (value, live) =>
        {
            _brightness = value;
            Recolor(live);
        });
        // 10%–100%；荧光笔本来就是半透的（不调是 45%）
        Add(T("不透明度"), (style.AlphaFor(kind) - 0.1) / 0.9, value => Percent(0.1 + value * 0.9), (value, live) =>
            change(live, old => old with { Opacity = Math.Round((0.1 + value * 0.9) * 100) / 100 }));
        if (AnnotationKinds.WidthRange(kind) is { } range)
        {
            var span = range.High - range.Low;
            var width = kind == AnnotationKind.Highlighter ? style.HighlighterHeight : style.LineWidth;
            double Points(double value) => Math.Round((range.Low + value * span) * 2, MidpointRounding.AwayFromZero) / 2;
            Add(T("粗细"), (width - range.Low) / span, value => StyleTray.SizeText(Points(value)), (value, live) =>
                change(live, old => old with { Width = Points(value) }));
        }

        Repaint();
    }

    /// <summary>面板收起来了：还拖着的那条当成松手，这一次改动照样能撤销。</summary>
    public void Finish()
    {
        foreach (var slider in _sliders)
        {
            slider.Finish();
        }
    }

    private static string Percent(double value) => $"{Math.Round(value * 100)}%";

    private static Color Shade(double hue, double saturation, double brightness)
        => AnnotationRenderer.FromArgb(0xFF000000u | MediaRules.FromHsb(hue, saturation, brightness));

    /// <summary>颜色变了：存成 0xRRGGBB（同吸管取的），三条颜色滑杆的底跟着换。</summary>
    private void Recolor(bool live)
    {
        var rgb = (int)MediaRules.FromHsb(_hue, _saturation, _brightness);
        _change(live, old => old with { Custom = rgb });
        Repaint();
    }

    private void Repaint()
    {
        var color = Shade(_hue, _saturation, _brightness);
        _sliders[1].Paint(Shade(_hue, 0, _brightness), Shade(_hue, 1, _brightness));
        _sliders[2].Paint(Colors.Black, Shade(_hue, _saturation, 1));
        _sliders[3].Paint(Color.FromArgb(26, color.R, color.G, color.B), color);
    }

    /// <summary>一行：名字（宽 62）、滑杆（118）、数字（42，靠右等宽）。</summary>
    private HudSlider Add(string title, double value, Func<double, string> text, Action<double, bool> changed)
    {
        var row = new Grid { Height = RowHeight };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            MaxWidth = 62,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var number = new TextBlock
        {
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(number, FontNumeralAlignment.Tabular);
        Grid.SetColumn(number, 2);
        row.Children.Add(number);
        var slider = new HudSlider(title, value, text, (next, live) =>
        {
            number.Text = text(next);
            changed(next, live);
        });
        number.Text = text(slider.Value);
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);
        _sliders.Add(slider);
        Children.Add(row);
        return slider;
    }
}

/// <summary>
/// HUD 上的一条滑杆（0–1，mac HUDSlider）：轨道高 8，能铺渐变；圆钮 12。点哪儿跳到哪儿，接着拖。鼠标自己接，不抢焦点（打着字时也能拖）；
/// 读屏归盖在上面的一个透明的系统 Slider。
/// </summary>
internal sealed partial class HudSlider : Grid
{
    /// <summary>圆钮占的宽（画出来四边各内缩 1）。</summary>
    private const double Knob = 14;

    private readonly Func<double, string> _text;
    private readonly Action<double, bool> _changed;
    private readonly Border _track;
    private readonly Border _fill;
    private readonly Border _knob;
    private readonly Slider _reader;
    private bool _syncing;

    public HudSlider(string name, double value, Func<double, string> text, Action<double, bool> changed)
    {
        _text = text;
        _changed = changed;
        Value = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
        Background = new SolidColorBrush(Colors.Transparent); // 轨道上下的空处也接鼠标
        _fill = new Border
        {
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Theme.Shot.HudSelectedFill),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _track = new Border
        {
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Theme.Shot.ChipFill),
            BorderBrush = new SolidColorBrush(Theme.Argb((byte)(Theme.IncreaseContrast ? 153 : 89), 255, 255, 255)),
            BorderThickness = new Thickness(0.5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = _fill,
        };
        _knob = new Border
        {
            Width = Knob - 2,
            Height = Knob - 2,
            CornerRadius = new CornerRadius(Knob / 2 - 1),
            Background = new SolidColorBrush(Colors.White),
            BorderBrush = new SolidColorBrush(Theme.Argb(89, 0, 0, 0)),
            BorderThickness = new Thickness(0.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 读屏一格 ±0.05；看不见、不接鼠标、Tab 不停在上面
        _reader = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            SmallChange = 0.05,
            LargeChange = 0.05,
            StepFrequency = 0.001,
            Value = Value,
            Opacity = 0,
            IsHitTestVisible = false,
            IsTabStop = false,
            Height = 28,
            MinHeight = 0,
        };
        AutomationProperties.SetName(_reader, name);
        AutomationProperties.SetItemStatus(_reader, text(Value));
        _reader.ValueChanged += (_, args) =>
        {
            if (!_syncing)
            {
                Set(args.NewValue, live: false);
            }
        };
        Children.Add(_track);
        Children.Add(_knob);
        Children.Add(_reader);
        SizeChanged += (_, _) => Arrange();
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && CapturePointer(e.Pointer))
            {
                Follow(e, live: true);
            }

            e.Handled = true;
        };
        PointerMoved += (_, e) =>
        {
            if (IsLive)
            {
                Follow(e, live: true);
            }
        };
        PointerReleased += (_, e) =>
        {
            if (IsLive)
            {
                Follow(e, live: false);
                ReleasePointerCapture(e.Pointer);
            }
        };
        PointerCaptureLost += (_, _) => Finish();
    }

    public double Value { get; private set; }

    /// <summary>正拖着。</summary>
    public bool IsLive { get; private set; }

    /// <summary>轨道从左到右的颜色（两个以上）；没给过 = 普通轨道，左边一截亮。</summary>
    public void Paint(params Color[] colors)
    {
        var stops = new GradientStopCollection();
        for (var index = 0; index < colors.Length; index++)
        {
            stops.Add(new GradientStop { Color = colors[index], Offset = (double)index / (colors.Length - 1) });
        }

        _track.Background = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0.5),
            EndPoint = new Windows.Foundation.Point(1, 0.5),
            GradientStops = stops,
        };
        _fill.Visibility = Visibility.Collapsed;
    }

    /// <summary>还拖着就当成在这里松手。</summary>
    public void Finish()
    {
        if (IsLive)
        {
            Set(Value, live: false);
        }
    }

    private void Follow(Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e, bool live)
    {
        var span = ActualWidth - Knob;
        var x = e.GetCurrentPoint(this).Position.X;
        Set(span > 0 ? (x - Knob / 2) / span : 0, live);
    }

    private void Set(double value, bool live)
    {
        Value = Math.Clamp(value, 0, 1);
        IsLive = live;
        _syncing = true;
        _reader.Value = Value;
        _syncing = false;
        AutomationProperties.SetItemStatus(_reader, _text(Value));
        Arrange();
        _changed(Value, live);
    }

    private void Arrange()
    {
        var x = Knob / 2 + Value * Math.Max(0, ActualWidth - Knob);
        _knob.Margin = new Thickness(x - Knob / 2 + 1, 0, 0, 0);
        _fill.Width = x;
    }
}
