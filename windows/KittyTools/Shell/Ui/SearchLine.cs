// 搜索线（PLAN-v7 §2.2 / §3.1）：高 56、左右 18，17 号放大镜 + 20 号无边框输入框，
// 下面一条 hairline；标签胶囊插在放大镜和输入框之间（U2）。
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools.Ui;

public sealed partial class SearchLine : Grid
{
    public SearchLine()
        : this(T("搜索…"))
    {
    }

    public SearchLine(string placeholder)
    {
        Height = 56;
        Padding = new Thickness(18, 0, 18, 0);
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _icon = new FontIcon
        {
            Glyph = Glyphs.Search,
            FontSize = 17,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            // 同 mac SearchLine：符号定宽 20、右边 6 + 间距 6，输入框的字从左边 18 + 20 + 12 = 50 起（PLAN-v41 样式对齐）
            Margin = new Thickness(0, 0, 12, 0),
            Width = 20,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        SetColumn(_icon, 0);
        Children.Add(_icon);

        Chips = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 有标签时标签和字之间也空这么多（mac 同一排 spacing 6，卡片样式的胶囊里 8）；没有标签时不留，字照旧从 50 起。
        // 多一枚、少一枚时输入框和留着的标签从原来的地方滑过去（mac 整排 settle）
        Chips.SizeChanged += (_, args) =>
        {
            Chips.Margin = new Thickness(0, 0, args.NewSize.Width > 0 ? Chips.Spacing : 0, 0);
            Motion.SlideFrom(Box!, Taken(args.PreviousSize.Width) - Taken(args.NewSize.Width), 0, MotionCurve.Settle);
            foreach (var chip in Chips.Children.OfType<Border>())
            {
                if (_oldChips.TryGetValue((string)chip.Tag, out var was))
                {
                    Motion.SlideFrom(chip, was - chip.ActualOffset.X, 0, MotionCurve.Settle);
                }
            }

            double Taken(double width) => width > 0 ? width + Chips.Spacing : 0;
        };
        SetColumn(Chips, 1);
        Children.Add(Chips);
        SetColumn(_leaving, 1);
        Children.Add(_leaving);

        Box = new TextBox
        {
            PlaceholderText = placeholder,
            Style = Theme.Style("Kitty.InputStyle"),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            FontSize = Theme.FontSize("Kitty.FontSize.Search"),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            SelectionHighlightColor = new SolidColorBrush(Color.FromArgb(
                71, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)),
        };
        AutomationProperties.SetName(Box, placeholder);
        MakePlain(Box);

        SetColumn(Box, 2);
        Children.Add(Box);
        SetColumn(_trailing, 3);
        Children.Add(_trailing);

        _hairline = new Border
        {
            Height = 1,
            Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        SetColumnSpan(_hairline, 4);
        Children.Add(_hairline);
    }

    private readonly Border _hairline;
    private readonly FontIcon _icon;
    private readonly Border _trailing = new() { VerticalAlignment = VerticalAlignment.Center };

    /// <summary>
    /// 输入框右边放一样东西（剪贴板列表样式的范围标签，PLAN-v48，mac ClipTabs），和输入框隔 6（mac 同一排 spacing 6）；null = 拿掉、不占地方。
    /// 平时空着（启动器一直不放）。
    /// </summary>
    public void SetTrailing(UIElement? element)
    {
        _trailing.Child = element;
        _trailing.Margin = new Thickness(element is null ? 0 : 6, 0, 0, 0);
    }

    /// <summary>线头的符号：平时放大镜，Ctrl+K 菜单开着时换成命令符号（mac SearchLine symbol）。</summary>
    public void SetSymbol(string glyph) => Motion.SwapGlyph(_icon, glyph);

    public TextBox Box { get; }

    /// <summary>底下那条发丝线通栏（剪贴板照 mac：抵掉左右 18 的内边距）。</summary>
    public void ExtendHairline() => _hairline.Margin = new Thickness(-18, 0, -18, 0);

    /// <summary>不要输入框自带的清除钮（×）：便签的标题框旁边就是关闭钮，两个 × 挨着（Windows 核验 PLAN-v13 第 5 批）。
    /// 它的显隐是模板里的视觉状态用动画设的 Visibility，盖不住；把它压成 0 宽、透明、点不着。</summary>
    public static void HideClearButton(TextBox box)
    {
        box.Loaded += (_, _) =>
        {
            if (Find(box, "DeleteButton") is { } button)
            {
                button.Width = 0;
                button.Opacity = 0;
                button.IsHitTestVisible = false;
            }
        };

        static FrameworkElement? Find(DependencyObject parent, string name)
        {
            for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, index);
                if (child is FrameworkElement element && element.Name == name)
                {
                    return element;
                }

                if (Find(child, name) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }

    /// <summary>输入框去掉自己的底色和描边（悬停、拿焦点时也不画）：底和焦点环由外面那一层画（InputBox、翻译的原文框、历史搜索框也用）。</summary>
    public static void MakePlain(TextBox box)
    {
        foreach (var key in new[]
                 {
                     "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                     "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
                     "TextControlElevationBorderFocusedBrush",
                 })
        {
            box.Resources[key] = new SolidColorBrush(Colors.Transparent);
        }
    }

    /// <summary>
    /// 剪贴板卡片样式顶栏正中的那个搜索框（PLAN-v39，mac ClipShelfView.searchField）：高 32 的胶囊底、左右 12，14 号放大镜、15 号字，
    /// 几样东西隔 8，没有发丝线；false 换回平时的搜索线（56 高、左右 18、17 / 20 号、底下发丝线）。
    /// </summary>
    public void SetCapsule(bool capsule)
    {
        Height = capsule ? 32 : 56;
        Padding = capsule ? new Thickness(12, 0, 12, 0) : new Thickness(18, 0, 18, 0);
        CornerRadius = capsule ? new CornerRadius(16) : new CornerRadius(0);
        // mac Style.inputFill（0.045 / 0.07）= Kitty.Input
        Background = capsule ? Theme.Brush("Kitty.Input", Color.FromArgb(11, 0, 0, 0)) : null;
        _icon.FontSize = capsule ? 14 : 17;
        _icon.Margin = new Thickness(0, 0, capsule ? 8 : 12, 0);
        _icon.Width = capsule ? 16 : 20;
        Box.FontSize = capsule ? 15 : Theme.FontSize("Kitty.FontSize.Search");
        Chips.Spacing = capsule ? 8 : 6;
        _hairline.Visibility = capsule ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>下面什么都没有时（启动器的空首页）藏起发丝线，免得贴着面板底边多一条线。</summary>
    public void ShowHairline(bool shows) => _hairline.Visibility = shows ? Visibility.Visible : Visibility.Collapsed;

    public StackPanel Chips { get; }

    /// <summary>重摆之前画着的那几枚（按名字）各在哪：AddChip 只弹新来的，留着的从那里滑过去。</summary>
    private readonly Dictionary<string, double> _oldChips = new();

    /// <summary>拿掉的那几枚收拢时待的地方：叠在标签那一格上，不占宽、点不到。</summary>
    private readonly Canvas _leaving = new() { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>
    /// 拿掉全部标签（接着用 AddChip 重摆）：先都挪到一边开始收拢（mac TokenCollapse：从右往左收窄 + 淡出，settle，不占地方，
    /// 输入框同时滑过来），AddChip 摆回来的那几枚再从那边拿掉，剩下的就是真少掉的。
    /// </summary>
    public void ClearChips()
    {
        _oldChips.Clear();
        foreach (var chip in Chips.Children.OfType<Border>().ToList())
        {
            var (x, width) = ((double)chip.ActualOffset.X, chip.ActualWidth);
            Chips.Children.Remove(chip);
            // 还没画出来过的（同一下里摆了两回）不算原来就有
            if (width > 0)
            {
                _oldChips[(string)chip.Tag] = x;
                Canvas.SetLeft(chip, x);
                Canvas.SetTop(chip, -chip.Height / 2);
                _leaving.Children.Add(chip);
                Motion.ShrinkOut(chip, 1f, () => _leaving.Children.Remove(chip), wipe: width);
            }
        }
    }

    /// <summary>面板收起时拿掉标签、当场排好版：留到下次呼出再拿，收拢和输入框滑过来会在面板刚露面时放一遍。</summary>
    public void DropChips()
    {
        if (Chips.Children.Count > 0)
        {
            _oldChips.Clear();
            Chips.Children.Clear();
            UpdateLayout();
        }
    }

    /// <summary>U2 的筛选标签：高 22、12 medium、强调色 0.12 底 + AccentText 字，带 ×；新来的从 0.85 弹出来、锚在左边（mac）。</summary>
    public Border AddChip(string text, Action? onRemove = null)
    {
        var accent = Theme.AccentColor;
        var border = new Border
        {
            Height = 22,
            CornerRadius = new CornerRadius(11),
            // mac：左 10、带 × 时右 8、字到 × 6（× 的钮 16 宽、符号 8 居中，两边各空 4；PLAN-v39 对齐，原来 8 / 6 / 3）
            Padding = new Thickness(10, 0, onRemove is null ? 10 : 4, 0),
            Background = new SolidColorBrush(Color.FromArgb(31, accent.R, accent.G, accent.B)),
            VerticalAlignment = VerticalAlignment.Center,
            Tag = text,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (onRemove is not null)
        {
            var close = new Button
            {
                Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 8, FontWeight = FontWeights.Bold },
                Width = 16,
                Height = 16,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(close, T("移除 {0}", text));
            close.Click += (_, _) => onRemove();
            row.Children.Add(close);
        }

        border.Child = row;
        Chips.Children.Add(border);
        if (_leaving.Children.OfType<Border>().FirstOrDefault(old => (string)old.Tag == text) is { } stays)
        {
            _leaving.Children.Remove(stays);
        }

        if (!_oldChips.ContainsKey(text))
        {
            Motion.Grow(border, 0.85f, anchorX: 0);
        }

        return border;
    }
}
