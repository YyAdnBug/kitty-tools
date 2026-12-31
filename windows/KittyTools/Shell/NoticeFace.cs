// 提示那一行 / 卡片上的一套控件（PLAN-v67，从 Notice.cs 的构造函数里拆出来的；样子照 mac IslandView 的 row / card / pinnedCard）。
// 有两套轮着用：换一条提示时新的填进另一套，旧的那一套整块留在原地淡掉、缩一点，新的晚一拍亮起来（mac 换内容时新旧各是一个视图，IslandView.appear）。
// 只有控件和进度条的动画，填什么、露哪几样在 NoticeHost（Notice.cs 的 ShowCore / ApplyLayout / BuildButtons）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed class NoticeFace
{
    /// <summary>进度条多宽（mac 56 × 4）。</summary>
    public const double BarWidth = 56;

    private readonly Microsoft.UI.Xaml.Shapes.Rectangle _fill;

    /// <summary>前导：语气色 / 活动色的圆底（mac IslandLeading）和上面的符号。</summary>
    public Border Plate { get; }

    public FontIcon Icon { get; }

    /// <summary>外来提示的前导（和 Plate 同一格，二选一）：发送方的图标（SourceImage）+ 右下角的语气角标（Badge）。</summary>
    public Grid SourceBox { get; }

    public Border SourceImage { get; }

    public Border Badge { get; }

    public FontIcon BadgeIcon { get; }

    public TextBlock Title { get; }

    /// <summary>活动卡片标题后面的读数。</summary>
    public TextBlock Reading { get; }

    public Grid Bar { get; }

    public TextBlock Detail { get; }

    public TextBlock DetailFull { get; }

    public StackPanel Buttons { get; }

    public Button Close { get; }

    /// <summary>「下一个」（胶囊形态的活动卡片才露）。</summary>
    public Button Next { get; }

    /// <summary>标题那一排、整行。第一行：前导 | 标题和详情（占剩下的宽）| 按钮 | 「下一个」| ×。卡片比这一行宽时按钮和 × 靠右上角（mac Spacer）。</summary>
    public StackPanel TitleRow { get; }

    public Grid Row { get; }

    /// <summary>展开的卡片最下面来源那一行（外来提示才有）：发丝线 + 「来自「X」」+「不再接收」。</summary>
    public StackPanel OriginRow { get; }

    public Border OriginRule { get; }

    public TextBlock OriginLabel { get; }

    public Button OriginMute { get; }

    /// <summary>整块（NoticeHost 放进内容那一格的就是它）。</summary>
    public StackPanel Layout { get; }

    /// <param name="close">点了 ×。</param>
    /// <param name="mute">点了「不再接收」。</param>
    /// <param name="next">点了「下一个」。</param>
    public NoticeFace(Action close, Action mute, Action next)
    {
        // 照 mac 那颗岛（IslandView.row）：间距 10、按钮之间 8。
        // 第一行是 Grid（按钮、× 要能靠右）：列之间的空用各自的外边距给，收起来的那一列连空一起没了（Grid 的 ColumnSpacing 不管列空没空）
        const double gap = 10;
        Icon = new FontIcon
        {
            FontSize = NoticeHost.PlateGlyphSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Plate = new Border
        {
            Child = Icon,
            VerticalAlignment = VerticalAlignment.Center,
            // 22 的框里一个 20 的圆
            Width = NoticeHost.PlateSize,
            Height = NoticeHost.PlateSize,
            CornerRadius = new CornerRadius(NoticeHost.PlateSize / 2),
            Margin = new Thickness(1, 0, 1 + gap, 0),
        };

        (SourceBox, SourceImage, Badge, BadgeIcon) = MakeSourceBox(gap);
        SourceBox.Visibility = Visibility.Collapsed;

        Title = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(NoticeHost.IslandTitle),
        };

        // 知道做到哪了：56 × 4 的细条，底 white 0.18、填强调色（mac fractionBar）；读屏念的是说明里的百分比，不念它
        _fill = new Microsoft.UI.Xaml.Shapes.Rectangle { HorizontalAlignment = HorizontalAlignment.Left, Width = BarWidth };
        Bar = new Grid
        {
            Width = BarWidth,
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(46, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Children = { _fill },
        };
        AutomationProperties.SetAccessibilityView(Bar, AccessibilityView.Raw);
        // 详情和标题同一行、同字号（mac 13）
        Detail = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 400,
        };
        var titleRow = TitleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = gap };
        titleRow.Children.Add(Title);
        titleRow.Children.Add(Bar);
        var texts = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = gap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        texts.Children.Add(titleRow);
        texts.Children.Add(Detail);
        Buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(gap, 0, 0, 0),
        };
        Close = NoticeHost.MakeCloseButton();
        Close.Click += (_, _) => close();
        Close.Margin = new Thickness(8, 0, 0, 0);
        var row = Row = new Grid { Height = NoticeHost.RowHeight };
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        Grid.SetColumn(texts, 1);
        Grid.SetColumn(Buttons, 2);
        Grid.SetColumn(Close, 4);
        row.Children.Add(Plate);
        row.Children.Add(SourceBox);
        row.Children.Add(texts);
        row.Children.Add(Buttons);
        row.Children.Add(Close);

        // 展开后的完整详情：和标题左对齐（圆底 22 + 间距 10，下面留 12，mac foldedDetail），最多 4 行。
        DetailFull = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 4,
            MaxWidth = NoticeHost.MaxCardWidth - 36 - 32,
            Margin = new Thickness(32, 0, 0, 12),
            HorizontalAlignment = HorizontalAlignment.Left,
            Visibility = Visibility.Collapsed,
        };
        // 数字等宽：进度每走一格，宽度不跟着抖（mac 进行中的详情是 monospacedDigit）；量宽的那个一起换，不然量窄了
        foreach (var text in new[] { Detail, DetailFull })
        {
            Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
        }

        // 外来提示展开的卡片最下面（mac originRow）：一条左右撑满的发丝线（白 0.14），下面左边「来自「X」」（white 0.45）、
        // 右边「不再接收」（medium、white 0.75，键盘够不着），线和字之间 10、底下留 12。字色在 FillOrigin 里给
        OriginRule = new Border { Height = 1 };
        OriginLabel = new TextBlock
        {
            FontSize = NoticeHost.OriginFontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        OriginMute = MakeMuteButton(mute);
        var originLabels = new Grid();
        originLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        originLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(OriginMute, 1);
        originLabels.Children.Add(OriginLabel);
        originLabels.Children.Add(OriginMute);
        OriginRow = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };
        OriginRow.Children.Add(OriginRule);
        OriginRow.Children.Add(originLabels);
        // 活动的卡片（录制、提醒、别的程序挂上来的）用同一套排法：标题后面跟着读数，按钮前面一个「下一个」
        Reading = new TextBlock
        {
            FontSize = 13,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(153, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(Reading, FontNumeralAlignment.Tabular);
        titleRow.Children.Insert(1, Reading);
        Next = NoticeHost.MakeIconButton(Glyphs.ChevronDown, T("下一个活动"), next);
        Next.Visibility = Visibility.Collapsed;
        Next.Margin = new Thickness(8, 0, 0, 0);
        // 第一行的第 4 列（按钮之后、× 之前）
        Grid.SetColumn(Next, 3);
        row.Children.Add(Next);

        Layout = new StackPanel();
        Layout.Children.Add(row);
        Layout.Children.Add(DetailFull);
        Layout.Children.Add(OriginRow);
    }

    /// <summary>进度走到几成：填的那一段匀速走 0.2 秒过去（mac Curve.progress）；animate = false、关了动画效果时直接到位。</summary>
    public void SetFraction(double fraction, bool animate)
    {
        _fill.Fill = new SolidColorBrush(Theme.AccentColor);
        Motion.IslandFill(_fill, Math.Clamp(fraction, 0, 1), animate ? 0.2 : 0);
    }

    /// <summary>
    /// 外来提示的前导（mac IslandLeading .source）：22 的格子里是发送方程序的图标（命令行是圆角块上的命令提示符），
    /// 成功 / 警告 / 出错在右下角挂一个语气色的小圆（往外挪 3、一圈卡片底色隔开；信息不挂）。读屏不念（mac accessibilityHidden）。
    /// 提示那一行和「最近的提示」里的每一行都用它，画什么由 NoticeHost.PaintSourceLeading / PaintThumbnailLeading 填。
    /// </summary>
    internal static (Grid Box, Border Image, Border Badge, FontIcon BadgeIcon) MakeSourceBox(double gap)
    {
        var image = new Border { Width = 22, Height = 22 };
        var badgeIcon = new FontIcon
        {
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badge = new Border
        {
            Width = NoticeHost.BadgeSize,
            Height = NoticeHost.BadgeSize,
            CornerRadius = new CornerRadius(NoticeHost.BadgeSize / 2),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            RenderTransform = new TranslateTransform { X = 3, Y = 3 },
            Child = badgeIcon,
            Visibility = Visibility.Collapsed,
        };
        var box = new Grid
        {
            Width = 22,
            Height = 22,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, gap, 0),
        };
        box.Children.Add(image);
        box.Children.Add(badge);
        AutomationProperties.SetAccessibilityView(box, AccessibilityView.Raw);
        return (box, image, badge, badgeIcon);
    }

    /// <summary>「不再接收」：一行小字（medium、white 0.75），透明底，悬停、按下也不换底，按下缩一点、淡一点；键盘够不着。</summary>
    internal static Button MakeMuteButton(Action mute)
    {
        var button = new Button
        {
            Content = T("不再接收"),
            FontSize = NoticeHost.OriginFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        AutomationProperties.SetName(button, T("不再接收"));
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var ink = new SolidColorBrush(Windows.UI.Color.FromArgb(191, 255, 255, 255));
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = clear;
            button.Resources["ButtonBorderBrush" + state] = clear;
            button.Resources["ButtonForeground" + state] = ink;
        }

        button.Background = clear;
        button.Foreground = ink;
        NoticeHost.IslandPress(button);
        button.Click += (_, _) => mute();
        return button;
    }
}
