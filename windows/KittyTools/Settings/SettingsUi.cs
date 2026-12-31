// 设置页的「行」和几个小零件（PLAN-v2 §3.4 / D4）：自己写，几十行，不引 CommunityToolkit。
// 2026-12-11 起（PLAN-v44，推翻 PLAN-v7 U6）照 mac 的分组表单画：一行 = 标题（常规字重）+ 一句说明，右边是控件（开关 / 下拉 / 按钮）
// 或一个箭头；相邻的行连成一个圆角框（GroupCards），行和行之间一条从文字那一列画起的细线；组标题在框上面（列表的「+ −」贴在它右边）、组的说明在框下面。
// 行尾、组标题旁的 ⓘ 平时藏着，指针停在那一行才出来（RevealsInfo，PLAN-v53）。页名只在窗口工具栏里，页头只有一句（PageLine）。
// 卡上不放装饰图标；只有标明「这一项是谁」的才在最左边：推进行的 24 色块（设置焕新 A4）、功能开关的家族色块、翻译服务的 logo（leading）。
// 全部颜色走主题资源，深浅色和高对比度自动跟着变。
using System.Runtime.CompilerServices;
using KittyTools.Ui;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static partial class SettingsUi
{
    /// <summary>变灰的行、关着的功能的透明度（mac Style.disabledOpacity 0.35；PLAN-v44 照 mac，原来 0.55 / 0.45）。</summary>
    public const double DisabledOpacity = 0.35;

    /// <summary>
    /// 设置卡：（身份图标）+ 标题 + 说明 + 右边控件（control 为 null 时整张卡可点，右侧显示箭头）。
    /// problem：说明写的是配置问题（没找到书签文件、未填密钥），用橙字（配置问题的语义色）。
    /// tag：标题后面的一枚小标签（翻译服务行的「免费」，PLAN-v22 F3），读屏跟着标题读。
    /// info：行尾 ⓘ 里的说明（PLAN-v28 X6，原理、隐私、规则、举例）：在控件左边，点开一个能选字的小浮层。
    /// top：名字和控件都贴上沿（缩略图那一行）。
    /// </summary>
    public static Border Card(
        string title,
        string description,
        FrameworkElement? control = null,
        Action? onClick = null,
        bool enabled = true,
        FrameworkElement? leading = null,
        bool problem = false,
        string? tag = null,
        string? info = null,
        bool top = false)
    {
        // top：名字贴上沿、和控件的上边对齐（缩略图那种高的控件，mac ThumbnailRow）；别的行竖向居中
        var text = new StackPanel { Spacing = 2, VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Center, Name = CardTextName };
        // mac 分组表单的行名是常规字重（PLAN-v44：原来半粗是 Windows 设置卡的样子）
        var heading = new TextBlock
        {
            Text = title,
            TextWrapping = TextWrapping.Wrap,
            // 名字空着：只有一句说明的行（mac 登录项要用户允许的那一行）
            Visibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
        };
        if (tag is null)
        {
            text.Children.Add(heading);
        }
        else
        {
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            titleRow.Children.Add(heading);
            // 新功能的「新」是描边的小胶囊（mac NewTag），别的标签（翻译服务的「免费」）照旧实底
            titleRow.Children.Add(tag == Core.WhatsNew.Label ? NewTag() : Tag(tag));
            text.Children.Add(titleRow);
            title = T("{0}（{1}）", title, tag);
        }
        if (!string.IsNullOrEmpty(description))
        {
            text.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                Foreground = problem ? Theme.Caution() : Theme.SecondaryText(),
                TextWrapping = TextWrapping.Wrap,
            });
            SyncPaths(text, problem ? description : null);
        }

        // 没有身份图标时不建那一列：空列也会吃一份 ColumnSpacing，标题就缩进去了。
        // 行首有色块、图标时和字之间 10（mac 各种行都是 HStack(spacing: 10)）
        var row = new Grid { ColumnSpacing = leading is null ? 14 : 10 };
        var column = 0;
        if (leading is not null)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            leading.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(leading, column++);
            row.Children.Add(leading);
        }

        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(text, column++);
        row.Children.Add(text);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Button? about = null;
        if (info is not null)
        {
            // ⓘ 在控件左边、间距 8（同 mac SettingRow：行尾、控件左边）
            var trailing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Center };
            about = InfoButton(title, info);
            trailing.Children.Add(about);
            if (control is not null)
            {
                trailing.Children.Add(control);
            }

            control = trailing;
        }

        if (control is not null)
        {
            Grid.SetColumn(control, column);
            row.Children.Add(control);
        }
        else if (onClick is not null)
        {
            var chevron = Chevron();
            Grid.SetColumn(chevron, column);
            row.Children.Add(chevron);
        }

        // mac 分组表单的一行（PLAN-v44）：左右 12、上下 8，最矮 38（mac 一行约 22 的控件 + 上下各 6–8）；底色是分组框的底
        var card = new Border
        {
            Style = Theme.Style("Kitty.CardStyle"),
            Child = row,
            Padding = new Thickness(12, 8, 12, 8),
            MinHeight = 38,
            Background = BoxBackground(),
        };
        if (about is not null)
        {
            RevealsInfo(card, about);
        }

        if (onClick is not null)
        {
            // Tapped（按下再松开、中间没拖动）：拖动排序的列表里按住卡拖走时不算点（以前用 PointerPressed，一按就打开了）；
            // 右键是卡上的菜单（RightTapped，不触发这里）。点在卡上的开关、按钮上时（Tapped 会冒泡上来）也不算点卡。
            card.Tapped += (_, e) =>
            {
                if (IsOff(card))
                {
                    return;
                }

                for (var node = e.OriginalSource as DependencyObject;
                     node is not null && !ReferenceEquals(node, card);
                     node = VisualTreeHelper.GetParent(node))
                {
                    if (node is Control)
                    {
                        return;
                    }
                }

                onClick();
            };
            Clicks.AddOrUpdate(card, onClick);
        }

        AutomationProperties.SetName(card, title.Length == 0 ? description : description.Length > 0 ? T("{0}，{1}", title, description) : title);
        Groupable.AddOrUpdate(card, new CardLayout(card.Margin, card.Padding));
        Keep(card);
        if (!enabled)
        {
            SetEnabled(card, false);
        }

        return card;
    }

    /// <summary>
    /// 变灰（mac FeatureGate / .disabled 的样子，PLAN-v44 复查外壳 1）：行只淡里面的内容，分组框的底、外沿和行间线不淡（mac 的框是表单画的）；
    /// 推进行同；有序列表一行一行淡；不是行的（组标题、脚注、空列表那块）整块淡。只管透明度，接不接点击、控件停不停用由调用方管。
    /// </summary>
    public static void Dim(UIElement element, bool dimmed)
    {
        var opacity = dimmed ? DisabledOpacity : 1;
        if (element is ListView list)
        {
            foreach (var item in list.Items.OfType<ListViewItem>())
            {
                if (item.Content is Border row)
                {
                    Dim(row, dimmed);
                }
            }

            return;
        }

        if (RowCard(element) is { Child: Grid grid })
        {
            foreach (var child in grid.Children)
            {
                if (child is not Border { Name: SeparatorName or FlashName })
                {
                    child.Opacity = opacity;
                }
            }

            return;
        }

        element.Opacity = opacity;
    }

    /// <summary>快捷键页行闪的那一块（SettingsWindow.FlashRow 插在行里 Grid 的最底下）：变灰时不跟着淡。</summary>
    public const string FlashName = "KittyRowFlash";

    private const string CardTextName = "KittyCardText";

    /// <summary>可点的卡点了做什么、右键菜单里各项做什么（列表的键盘操作要用，PLAN-v23 L1）。</summary>
    private static readonly ConditionalWeakTable<Border, Action> Clicks = new();

    /// <summary>Card() 建的卡：GroupCards 只连这些（别的 Border 不动）。值是卡原来的边距和内边距。</summary>
    private static readonly ConditionalWeakTable<Border, CardLayout> Groupable = new();

    /// <summary>子设置那一行（「也搜浏览历史」这种跟着上一行的）：连在组里时内容往里缩一档。</summary>
    private static readonly ConditionalWeakTable<Border, object> ChildRows = new();

    private sealed record CardLayout(Thickness Margin, Thickness Padding)
    {
        public bool Watched { get; set; }
    }

    /// <summary>
    /// 把这块元素的托管对象拴在它身上（上面几张表按托管对象认行）。C# 里 new 出来的 Border / Button 只是界面元素的一层包装：
    /// 没有别的托管引用时会被 GC 收掉，再从界面树里取回来（Children、Button.Content）是 CsWinRT 新建的另一层包装，表里就认不出了——
    /// 建页中途来一次 GC，推进行就单成一张卡、不连进分组框，点击 / 右键菜单的键盘操作也找不到（0.6.0 截图自检 Debug、Release 都偶发，
    /// 平台自检「AOT 下的转型和签名」那一节能稳定复现）。界面元素活着就一直留着自己的事件处理，挂一个捕获它自己的空处理，包装就跟着元素活。
    /// </summary>
    private static void Keep(FrameworkElement element) => element.Unloaded += (_, _) => GC.KeepAlive(element);

    /// <summary>行尾的 ›（mac chevron.forward：和正文一样大、三级字色；只是提示能推进，读屏不读）。推进行、有序列表的行、能点进去的卡共用。</summary>
    public static FontIcon Chevron()
    {
        var chevron = new FontIcon
        {
            Glyph = Glyphs.ChevronRight,
            FontSize = 14,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(chevron, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        return chevron;
    }

    /// <summary>标成上一行的子设置（mac 里缩进的那行）：连成一组时左边多缩 24，不再单独一张往里挪的卡。</summary>
    public static void MarkChild(Border card) => ChildRows.AddOrUpdate(card, new object());

    /// <summary>
    /// 相邻的行连成一块（mac 设置的分组表单：一节一个圆角框、行和行之间一条细线；2026-11-17 用户：「在 mac 上是一整块区域」）。
    /// 分组标题、脚注、空隙这些不是行的东西把它们隔开；收起的不算、也不隔开。行的显隐变了（子设置跟着开关露出来）就重连一遍。
    /// 推进行（PushRow：外面一个按钮包着一张卡）也连进来（PLAN-v44，同 mac：推进行和别的行在同一个框里）。
    /// 行间的细线从文字那一列画到右边的内边距（PLAN-v44，mac 的细线不通栏），子设置那一行再往里缩 24。
    /// spacing 是 content 的 Spacing：连着的行往上挪这么多贴住上一张。
    /// </summary>
    public static void GroupCards(Panel content, double spacing)
    {
        var radius = Theme.Corner("Kitty.Corner.Card").TopLeft;
        var run = new List<(FrameworkElement Outer, Border Card)>();

        void Flush()
        {
            for (var index = 0; index < run.Count; index++)
            {
                var (outer, card) = run[index];
                if (!Groupable.TryGetValue(card, out var layout))
                {
                    continue;
                }

                var first = index == 0;
                var last = index == run.Count - 1;
                card.CornerRadius = new CornerRadius(first ? radius : 0, first ? radius : 0, last ? radius : 0, last ? radius : 0);
                // 框的外沿：左右两条一直有，第一行有上边、最后一行有下边；行间的线另画（Separator），从文字列起
                card.BorderThickness = new Thickness(1, first ? 1 : 0, 1, last ? 1 : 0);
                var margin = OuterMargins.TryGetValue(outer, out var outerMargin) ? outerMargin.Value : layout.Margin;
                outer.Margin = new Thickness(margin.Left, first ? margin.Top : -spacing, margin.Right, margin.Bottom);
                var indent = ChildRows.TryGetValue(card, out _) ? 24 : 0;
                card.Padding = new Thickness(layout.Padding.Left + indent, layout.Padding.Top, layout.Padding.Right, layout.Padding.Bottom);
                SetSeparator(card, !last);
            }

            run.Clear();
        }

        foreach (var child in content.Children)
        {
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }

            if (RowCard(child) is { } card && child is FrameworkElement outer && Groupable.TryGetValue(card, out var layout))
            {
                if (!ReferenceEquals(outer, card) && !OuterMargins.TryGetValue(outer, out _))
                {
                    OuterMargins.AddOrUpdate(outer, new StrongBox<Thickness>(outer.Margin));
                    Keep(outer);
                }

                run.Add((outer, card));
                if (!layout.Watched)
                {
                    layout.Watched = true;
                    outer.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => GroupCards(content, spacing));
                }
            }
            else
            {
                Flush();
            }
        }

        Flush();

        // 收起的行回到单独一张的样子（再露出来时重连会改）
        foreach (var child in content.Children)
        {
            if (child.Visibility == Visibility.Collapsed && RowCard(child) is { } card && Groupable.TryGetValue(card, out var layout))
            {
                card.CornerRadius = new CornerRadius(radius);
                card.BorderThickness = new Thickness(1);
                card.Padding = layout.Padding;
                ((FrameworkElement)child).Margin = OuterMargins.TryGetValue((FrameworkElement)child, out var outerMargin) ? outerMargin.Value : layout.Margin;
                SetSeparator(card, false);
                // 建的时候就藏着的行（开关带出来的子行）也盯着：露出来时重连进框（原来只盯建的时候露着的，露出来的那行自成一张卡）
                if (!layout.Watched)
                {
                    layout.Watched = true;
                    child.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => GroupCards(content, spacing));
                }
            }
        }
    }

    /// <summary>
    /// 有序列表（ListView 里的一张张卡）连成一个框（PLAN-v44，mac 分组表单里的 List：一个圆角框、行间细线从文字列画起）：
    /// 第一行上边圆角、最后一行下边圆角、行间不空。拖动排序后整页重建，所以建的时候摆一次就够。
    /// </summary>
    public static void JoinRows(IReadOnlyList<Border> rows)
    {
        var radius = Theme.Corner("Kitty.Corner.Card").TopLeft;
        for (var index = 0; index < rows.Count; index++)
        {
            var first = index == 0;
            var last = index == rows.Count - 1;
            var row = rows[index];
            row.CornerRadius = new CornerRadius(first ? radius : 0, first ? radius : 0, last ? radius : 0, last ? radius : 0);
            row.BorderThickness = new Thickness(1, first ? 1 : 0, 1, last ? 1 : 0);
            row.Margin = new Thickness(0);
            // 列表的行比表单的行矮（mac OrderedList.rowHeight 36，上下各 4）；Windows 的字大一号，两行字的一行是 46
            row.Padding = new Thickness(row.Padding.Left, 4, row.Padding.Right, 4);
            row.MinHeight = 36;
            SetSeparator(row, !last);
        }
    }

    /// <summary>
    /// 行上的读屏提示（mac accessibilityHint：这个手势 / 这个键怎么做）：挂在这一行里第一个控件上（读屏落在控件上），没有控件就挂在行上。
    /// </summary>
    public static void Hint(Border card, string text)
    {
        static Control? First(UIElement element) => element switch
        {
            Control control => control,
            Panel panel => panel.Children.Select(First).FirstOrDefault(found => found is not null),
            Border { Child: { } child } => First(child),
            _ => null,
        };

        AutomationProperties.SetHelpText((UIElement?)First(card) ?? card, text);
    }

    /// <summary>
    /// 一块东西当分组框里的一行（没有标题和行尾控件的那种，mac 放在 Section 里）：同 Card 的边距和底，GroupCards 照样连进框、画行间线。
    /// </summary>
    public static Border Row(UIElement content, double vertical = 10)
    {
        var card = new Border
        {
            Style = Theme.Style("Kitty.CardStyle"),
            Padding = new Thickness(12, vertical, 12, vertical),
            Background = BoxBackground(),
            Child = new Grid { Children = { content } },
        };
        Groupable.AddOrUpdate(card, new CardLayout(card.Margin, card.Padding));
        Keep(card);
        return card;
    }

    /// <summary>只有一颗按钮的一行，行尾一个 ⓘ（mac HStack + Spacer + InfoButton，「清空使用记录…」）：按钮在左，指针停在这一行才露出 ⓘ。</summary>
    public static Border ActionRow(Button button, string info)
    {
        var about = InfoButton(button.Content as string ?? string.Empty, info);
        about.HorizontalAlignment = HorizontalAlignment.Right;
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.Children.Add(button);
        Grid.SetColumn(about, 1);
        line.Children.Add(about);
        var row = Row(line);
        RevealsInfo(row, about);
        return row;
    }

    /// <summary>这一块是不是一行：Card() 建的卡本身，或推进行外面那个按钮（里面是一张卡）。</summary>
    private static Border? RowCard(UIElement element) => element switch
    {
        Border border when Groupable.TryGetValue(border, out _) => border,
        Button { Content: Border inner } when Groupable.TryGetValue(inner, out _) => inner,
        _ => null,
    };

    /// <summary>分组框里一行的内容（底是框的，收起、展开时只淡内容）；不是一行的就是它自己。</summary>
    public static FrameworkElement RowContent(FrameworkElement element) => RowCard(element)?.Child as FrameworkElement ?? element;

    /// <summary>推进行外面那个按钮原来的边距（GroupCards 挪它，不挪里面那张卡）。</summary>
    private static readonly ConditionalWeakTable<FrameworkElement, StrongBox<Thickness>> OuterMargins = new();

    private const string SeparatorName = "KittyRowSeparator";

    /// <summary>
    /// 行底下那条细线（PLAN-v44，mac 分组表单的行间线）：画在行里那张 Grid 的最底下、往下伸出内边距那么多，正好落在两行的接缝上；
    /// 左右跟着内边距缩进，所以从文字那一列画起、右边停在控件的右沿。
    /// </summary>
    private static void SetSeparator(Border card, bool shown)
    {
        if (card.Child is not Grid row)
        {
            return;
        }

        var line = row.Children.OfType<Border>().FirstOrDefault(child => child.Name == SeparatorName);
        if (line is null)
        {
            if (!shown)
            {
                return;
            }

            line = new Border
            {
                Name = SeparatorName,
                Height = 1,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            };
            Grid.SetColumnSpan(line, Math.Max(1, row.ColumnDefinitions.Count));
            row.Children.Add(line);
        }

        // 缩略图那一行放不下时换成两行（Thumbnails.Row）：线要跨到最后一行底下
        Grid.SetRowSpan(line, Math.Max(1, row.RowDefinitions.Count));

        line.Margin = new Thickness(0, 0, 0, -card.Padding.Bottom);
        line.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>分组框的底（PLAN-v44：mac 分组表单的框；浅色近白、深色白 7%，高对比度是窗口色）。</summary>
    public static Brush BoxBackground() => Theme.Brush("Kitty.Settings.Box", Theme.EffectiveTheme == ElementTheme.Dark
        ? Theme.Argb(18, 255, 255, 255)
        : Theme.Argb(255, 250, 250, 250));

    /// <summary>表单那一栏的底（PLAN-v44：mac 设置窗右边那一大块；侧栏透出 Mica）。</summary>
    public static Brush FormBackground() => Theme.Brush("Kitty.Settings.Form", Theme.EffectiveTheme == ElementTheme.Dark
        ? Theme.Argb(255, 30, 30, 30)
        : Theme.Argb(255, 238, 238, 238));

    private static readonly ConditionalWeakTable<Border, Dictionary<string, Action>> MenuActions = new();

    /// <summary>记下卡上右键菜单的一项（灰着的不记）；名字去掉末尾的「…」（「删除…」「删除」都记成「删除」）。</summary>
    public static void RememberAction(Border card, string text, bool enabled, Action action)
    {
        if (enabled)
        {
            if (!MenuActions.TryGetValue(card, out var actions))
            {
                actions = new Dictionary<string, Action>();
                MenuActions.Add(card, actions);
                Keep(card);
            }

            actions[text.TrimEnd('…')] = action;
        }
    }

    /// <summary>
    /// 列表一行的右键菜单里加一项，键盘上也能做（PLAN-v23 L1：Delete 删、Alt + ↑ / ↓ 挪）；danger：删除用危险色（mac role: .destructive）。
    /// </summary>
    public static void AddRowAction(MenuFlyout menu, Border card, string text, bool enabled, Action action, bool danger = false)
    {
        var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
        if (danger)
        {
            item.Foreground = Theme.Critical();
        }

        item.Click += (_, _) => action();
        menu.Items.Add(item);
        RememberAction(card, text, enabled, action);
    }

    /// <summary>做卡上右键菜单里的那一项（没有、灰着的返回 false）。</summary>
    public static bool RunAction(Border card, string text)
    {
        if (!MenuActions.TryGetValue(card, out var actions) || !actions.TryGetValue(text, out var action))
        {
            return false;
        }

        action();
        return true;
    }

    /// <summary>点这张卡（同鼠标点它；不可点的返回 false）。</summary>
    public static bool Open(Border card)
    {
        if (!Clicks.TryGetValue(card, out var action) || IsOff(card))
        {
            return false;
        }

        action();
        return true;
    }

    /// <summary>一张 <see cref="Card"/> 的标题和说明（设置搜索落到哪一行用，PLAN-v26 G1）；不是卡片是 null。</summary>
    public static (string Title, string Detail)? TextOf(Border card)
    {
        if (card.Child is not Grid row ||
            row.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == CardTextName) is not { } text)
        {
            return null;
        }

        var parts = text.Children.Count > 0 && text.Children[0] is StackPanel titleRow
            ? titleRow.Children.OfType<TextBlock>().Select(block => block.Text)
            : text.Children.OfType<TextBlock>().Take(1).Select(block => block.Text);
        var detail = text.Children.OfType<TextBlock>().Skip(text.Children[0] is TextBlock ? 1 : 0).FirstOrDefault()?.Text ?? string.Empty;
        return (string.Join(" ", parts), detail);
    }

    /// <summary>
    /// 原地改一张 <see cref="Card"/> 的说明（空 = 收起那一行）。开关旁边的说明、下面那一行要跟着变时用它，
    /// 别整页重建：重建时整页的开关都换成新建的，看着每个都闪一下（2026-10-29 用户反馈）。
    /// </summary>
    public static void SetDescription(Border card, string description, bool problem = false)
    {
        if (card.Child is not Grid row ||
            row.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == CardTextName) is not { } text)
        {
            return;
        }

        var label = text.Children.Count > 1 ? text.Children[1] as TextBlock : null;
        if (string.IsNullOrEmpty(description))
        {
            if (label is not null)
            {
                label.Visibility = Visibility.Collapsed;
            }

            SyncPaths(text, null);
            return;
        }

        if (label is null)
        {
            label = new TextBlock
            {
                FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                TextWrapping = TextWrapping.Wrap,
            };
            text.Children.Add(label);
        }

        // 同一句不动：下面那排按钮重建会丢焦点
        if (label.Text != description || label.Visibility != Visibility.Visible)
        {
            SyncPaths(text, problem ? description : null);
        }

        label.Text = description;
        label.Foreground = problem ? Theme.Caution() : Theme.SecondaryText();
        label.Visibility = Visibility.Visible;
    }

    /// <summary>一张 <see cref="Card"/> 说明那一行的 TextBlock（还没有说明时是 null）：要单独给它做淡变时用。</summary>
    public static TextBlock? DescriptionLabel(Border card)
        => card.Child is Grid row &&
           row.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == CardTextName) is { } text &&
           text.Children.Count > 1 ? text.Children[1] as TextBlock : null;

    /// <summary>一张 <see cref="Card"/> 此刻的说明（收起了是空串）。</summary>
    public static string DescriptionOf(Border card)
        => card.Child is Grid row &&
           row.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == CardTextName) is { } text &&
           text.Children.Count > 1 && text.Children[1] is TextBlock { Visibility: Visibility.Visible } label
            ? label.Text
            : string.Empty;

    /// <summary>
    /// 原地改一行能不能用（和 Card 的 enabled 参数同一套：淡到 DisabledOpacity、不接点击）。带 ⓘ 的行照样收指针：说明变灰了也点得开
    /// （mac InfoButton 不跟着 .disabled；控件由调用方用 SettingsWindow.SetControlsEnabled 停用，它跳过 ⓘ）。
    /// </summary>
    public static void SetEnabled(UIElement element, bool enabled)
    {
        element.IsHitTestVisible = enabled || HasInfo(element);
        if (RowCard(element) is { } card)
        {
            if (enabled)
            {
                Off.Remove(card);
            }
            else
            {
                Off.AddOrUpdate(card, OffMark);
            }
        }

        Dim(element, !enabled);
    }

    /// <summary>这一行此刻停用着没有（功能关着、上一级开关关着）。</summary>
    public static bool IsOff(Border card) => Off.TryGetValue(card, out _);

    private static readonly object OffMark = new();

    private static readonly ConditionalWeakTable<Border, object> Off = new();

    /// <summary>标题后面的小标签（翻译服务行的「免费」）：和翻译浮窗目标语言上的「自动」同一个样子（强调色 0.16 底、强调色字、小号半粗）。</summary>
    public static Border Tag(string text)
    {
        var accent = Theme.AccentColor;
        return new Border
        {
            Padding = new Thickness(5, 0, 5, 1),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Theme.Argb(41, accent.R, accent.G, accent.B)),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
            },
        };
    }

    /// <summary>新功能的「新」（mac NewTag）：强调色细描边的小胶囊、强调色的字（小号半粗、左右 5），不铺底。读屏跟着标题读。</summary>
    public static Border NewTag() => new()
    {
        Padding = new Thickness(5, 0, 5, 1),
        CornerRadius = new CornerRadius(8),
        BorderBrush = new SolidColorBrush(Theme.AccentColor),
        BorderThickness = new Thickness(1),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = Core.WhatsNew.Label,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
        },
    };

    /// <summary>左右并排的小开关（用于卡片右侧）。</summary>
    public static ToggleSwitch Toggle(bool value, Action<bool> changed, string automationName)
    {
        var toggle = Motion.StartSettled(new ToggleSwitch
        {
            IsOn = value,
            OnContent = string.Empty,
            OffContent = string.Empty,
            MinWidth = 0,
            // 模板在开关右边给 On / OffContent 留了一列（ToggleSwitchPreContentMargin 12），MinWidth = 0 去不掉：
            // 往右抵掉它，开关的右沿和下拉框、按钮的右沿对齐（PLAN-v44 复查 B9，Windows 上核对）
            Margin = new Thickness(0, 0, -12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        toggle.Toggled += (_, _) => changed(toggle.IsOn);
        AutomationProperties.SetName(toggle, automationName);
        return toggle;
    }

    /// <summary>卡片右侧的下拉框。</summary>
    public static ComboBox Combo(string[] items, int selected, Action<int> changed, string automationName)
    {
        var combo = new ComboBox
        {
            SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)),
            MinWidth = 150,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (var item in items)
        {
            combo.Items.Add(item);
        }

        combo.SelectionChanged += (_, _) => changed(combo.SelectedIndex);
        AutomationProperties.SetName(combo, automationName);
        return combo;
    }

    /// <summary>
    /// 卡片右侧的分段按钮（mac .accentSegmented()：2–3 个短选项，2026-11-17 用户「mac 上是按钮选择」）。
    /// WinUI 没有分段控件：一排 ToggleButton 放在浅底圆角槽里，选中那段是强调色填充 + 强调色上的字（macOS 26 起的样子，换强调色跟着变，PLAN-v53），
    /// 点已选中的不取消；←→ 换选项。读屏按「名字：选项」读每一个，选没选中读开关状态。
    /// nextFrame：换一段要重建一大块界面的（快捷键页的分类、命令和别名、右键菜单的预览）用，选中的那段先画出来，16 ms 后再换内容——
    /// 挤在同一帧的话颜色要等几十行排完才动（PLAN-v73 R464，mac Binding.nextFrame）。
    /// </summary>
    public static FrameworkElement Segmented(string[] items, int selected, Action<int> changed, string automationName, bool nextFrame = false)
    {
        Microsoft.UI.Dispatching.DispatcherQueueTimer? swap = null;
        var buttons = new List<ToggleButton>();
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var current = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1));

        void Select(int index, bool notify)
        {
            for (var i = 0; i < buttons.Count; i++)
            {
                buttons[i].IsChecked = i == index;
            }

            if (notify && index != current)
            {
                current = index;
                if (nextFrame)
                {
                    if (swap is null)
                    {
                        swap = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
                        swap.Interval = TimeSpan.FromMilliseconds(16);
                        swap.IsRepeating = false;
                        // 连点两段只换到最后那一段；这一排已经被换下去（整页重建过）就不再换
                        swap.Tick += (_, _) =>
                        {
                            if (row.IsLoaded)
                            {
                                changed(current);
                            }
                        };
                    }

                    swap.Stop();
                    swap.Start();
                }
                else
                {
                    changed(index);
                }
            }

            current = index;
        }

        for (var index = 0; index < items.Length; index++)
        {
            var at = index;
            // WinUI 没有分段控件，ToggleButton 用轻量样式的键换掉选中 / 指上去的底色
            var button = new ToggleButton
            {
                Content = items[index],
                MinWidth = 48,
                MinHeight = 24,
                FontSize = 13,
                Padding = new Thickness(10, 2, 10, 3),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                CornerRadius = new CornerRadius(5),
            };
            SegmentLook(button);
            button.Click += (_, _) => Select(at, notify: true);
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
                    Select(at + step, notify: true);
                    buttons[at + step].Focus(FocusState.Keyboard);
                }
            };
            AutomationProperties.SetName(button, T("{0}：{1}", automationName, items[index]));
            buttons.Add(button);
            row.Children.Add(button);
        }

        Select(current, notify: false);
        var slot = new Border
        {
            Child = row,
            Padding = new Thickness(2),
            CornerRadius = new CornerRadius(7),
            Background = Theme.Brush("Kitty.Fill.Control", Windows.UI.Color.FromArgb(15, 0, 0, 0)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        AutomationProperties.SetName(slot, automationName);
        return slot;
    }

    /// <summary>焦点放到一排分段里选中的那一段（选了以后整页重建、换成新的一排时）。</summary>
    public static void FocusSegment(FrameworkElement segmented, FocusState state)
        => ((segmented as Border)?.Child as Panel)?.Children.OfType<ToggleButton>().FirstOrDefault(button => button.IsChecked == true)?.Focus(state);

    /// <summary>分段里一段的样子（macOS 26 起：选中是强调色填充、字是强调色上的字；没选中透明、指上去淡淡一层）。高对比度时是系统的高亮色。</summary>
    internal static void SegmentLook(ToggleButton button)
    {
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var chosen = SettingsWindow.AccentFill();
        var onChosen = SettingsWindow.OnAccentInk();
        var ink = Theme.PrimaryText();
        var hover = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0));
        foreach (var key in new[] { "ToggleButtonBackground", "ToggleButtonBackgroundDisabled", "ToggleButtonBorderBrush", "ToggleButtonBorderBrushPointerOver",
                     "ToggleButtonBorderBrushPressed", "ToggleButtonBorderBrushChecked", "ToggleButtonBorderBrushCheckedPointerOver",
                     "ToggleButtonBorderBrushCheckedPressed", "ToggleButtonBorderBrushDisabled", "ToggleButtonBorderBrushCheckedDisabled" })
        {
            button.Resources[key] = clear;
        }

        button.Resources["ToggleButtonBackgroundPointerOver"] = hover;
        button.Resources["ToggleButtonBackgroundPressed"] = hover;
        foreach (var key in new[] { "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver", "ToggleButtonBackgroundCheckedPressed",
                     "ToggleButtonBackgroundCheckedDisabled" })
        {
            button.Resources[key] = chosen;
        }

        foreach (var key in new[] { "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed",
                     "ToggleButtonForegroundCheckedDisabled" })
        {
            button.Resources[key] = onChosen;
        }

        foreach (var key in new[] { "ToggleButtonForeground", "ToggleButtonForegroundPointerOver", "ToggleButtonForegroundPressed",
                     "ToggleButtonForegroundDisabled" })
        {
            button.Resources[key] = ink;
        }

        Motion.StartSettled(button);
    }

    /// <summary>窗口退到后台时分段里选中的那一段退成中性灰，回到前台换回强调色（macOS 26 起的系统分段控件）。改的是 SegmentLook 给这颗按钮自己建的画刷；高对比度不动。</summary>
    internal static void SegmentActive(ToggleButton button, bool active)
    {
        if (Theme.IsHighContrast ||
            !button.Resources.TryGetValue("ToggleButtonBackgroundChecked", out var fill) || fill is not SolidColorBrush chosen ||
            !button.Resources.TryGetValue("ToggleButtonForegroundChecked", out var text) || text is not SolidColorBrush onChosen)
        {
            return;
        }

        var dark = button.ActualTheme == ElementTheme.Dark;
        chosen.Color = active ? Theme.AccentColor : dark ? Theme.Argb(41, 255, 255, 255) : Theme.Argb(31, 0, 0, 0);
        onChosen.Color = active ? Theme.OnAccentColor : dark ? Microsoft.UI.Colors.White : Theme.Argb(228, 0, 0, 0);
    }

    /// <summary>
    /// 卡片右侧一行横排的单选（mac radios：3–5 个选项、.radioGroup + 横排），系统的 RadioButton；
    /// 去掉它默认 120 的最小宽度，挨着排。
    /// </summary>
    public static FrameworkElement Radios(string[] items, int selected, Action<int> changed, string automationName)
    {
        var group = "kitty-radios-" + Guid.NewGuid().ToString("N");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center };
        var current = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1));
        for (var index = 0; index < items.Length; index++)
        {
            var at = index;
            var radio = new RadioButton
            {
                Content = items[index],
                GroupName = group,
                MinWidth = 0,
                IsChecked = index == current,
            };
            radio.Checked += (_, _) =>
            {
                if (at != current)
                {
                    current = at;
                    changed(at);
                }
            };
            row.Children.Add(radio);
        }

        AutomationProperties.SetName(row, automationName);
        return row;
    }

    /// <summary>
    /// 详情页里竖排表单用的「标题 + 分段 / 单选」（顶替带 Header 的 ComboBox）：SelectedIndex、SelectionChanged 同 ComboBox，
    /// 放进页面的是 View。
    /// </summary>
    public sealed class ChoiceView
    {
        public required FrameworkElement View { get; init; }

        public int SelectedIndex { get; internal set; }

        public event EventHandler? SelectionChanged;

        internal void Raise(int index)
        {
            SelectedIndex = index;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>上面一行标题、下面一组分段按钮（radios = true 时是横排单选）。</summary>
    public static ChoiceView Choice(string header, string[] items, int selected, bool radios = false)
    {
        ChoiceView? choice = null;
        var control = radios
            ? Radios(items, selected, index => choice!.Raise(index), header)
            : Segmented(items, selected, index => choice!.Raise(index), header);
        control.HorizontalAlignment = HorizontalAlignment.Left;
        var view = new StackPanel { Spacing = 6, Margin = new Thickness(0, 4, 0, 4) };
        view.Children.Add(new TextBlock { Text = header });
        view.Children.Add(control);
        choice = new ChoiceView { View = view, SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)) };
        return choice;
    }

    /// <summary>
    /// 分组标题（一组行上面那行，mac 分组表单的 Section header：正文字号半粗，和框里的文字同一条左边线）；
    /// info：解释一整组的话放在标题右边的 ⓘ 里（PLAN-v28 X6，原来的页脚），指针停在这一整条的任何地方才露出来；
    /// trailing：贴在右边的东西——列表的「+ −」（mac .listEditing，PLAN-v53：原来在列表下面单独一条），先加标题后加列表，Tab 先到「+」再进列表。
    /// </summary>
    public static UIElement Section(string title, string? subtitle = null, string? info = null, FrameworkElement? trailing = null)
    {
        // 透明底：整条宽都收指针（ⓘ 停上去才露）
        var panel = new StackPanel { Spacing = 2, Margin = new Thickness(12, 12, 12, 0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        var heading = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        FrameworkElement line = heading;
        if (info is not null)
        {
            var about = InfoButton(title, info);
            line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { heading, about } };
            RevealsInfo(panel, about);
        }

        if (trailing is not null)
        {
            // 标题靠左、按钮贴右边（mac HStack + Spacer(minLength: 8)）
            trailing.HorizontalAlignment = HorizontalAlignment.Right;
            trailing.VerticalAlignment = VerticalAlignment.Center;
            line.VerticalAlignment = VerticalAlignment.Center;
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(line);
            Grid.SetColumn(trailing, 1);
            row.Children.Add(trailing);
            line = row;
        }

        panel.Children.Add(line);
        if (!string.IsNullOrEmpty(subtitle))
        {
            panel.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        return panel;
    }

    /// <summary>ⓘ 的记号（SetControlsEnabled 认出它就跳过：功能关着时说明照样点得开）。</summary>
    private const string InfoTag = "KittyInfo";

    public static bool IsInfo(UIElement element) => element is Button { Tag: InfoTag };

    /// <summary>这一块里有没有 ⓘ（页是代码建的，Panel / Border 往下找就够）。</summary>
    public static bool HasInfo(UIElement? element) => element switch
    {
        Button button => IsInfo(button),
        Panel panel => panel.Children.Any(HasInfo),
        Border border => HasInfo(border.Child),
        _ => false,
    };

    /// <summary>这一行的 ⓘ 换一句（说法跟着别的开关变的，mac 每次现算）。</summary>
    public static void SetInfo(UIElement? row, string text)
    {
        switch (row)
        {
            case Button { Tag: InfoTag, Flyout: Flyout flyout } button:
                flyout.Content = InfoBody(text, flyout);
                AutomationProperties.SetHelpText(button, text);
                break;
            case Panel panel:
                foreach (var child in panel.Children)
                {
                    SetInfo(child, text);
                }

                break;
            case Border border:
                SetInfo(border.Child, text);
                break;
        }
    }

    /// <summary>
    /// 行尾、组标题旁边的 ⓘ（PLAN-v28 X6，mac InfoButton）：Segoe 的信息符号、次要字色、没有底；点开一个浮层，里面的字能选（宽 280，内边距是系统浮层自己的），只有一句说明、
    /// 下面是说明里写到的地方（PathButtons，PLAN-v73），不演什么。读屏名「「行名」的说明」，HelpText 是全文：不点开也听得到。平时藏着、位置照占，由 RevealsInfo 露出来；没挂它的地方一直露着。
    /// </summary>
    public static Button InfoButton(string rowTitle, string text)
    {
        var flyout = new Flyout { Placement = FlyoutPlacementMode.Bottom };
        flyout.Content = InfoBody(text, flyout);
        var button = new Button
        {
            Tag = InfoTag,
            Content = new FontIcon { Glyph = Glyphs.Info, FontSize = 14 },
            Padding = new Thickness(5),
            MinWidth = 0,
            MinHeight = 0,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            Flyout = flyout,
        };
        AutomationProperties.SetName(button, T("「{0}」的说明", rowTitle));
        AutomationProperties.SetHelpText(button, text);
        return button;
    }

    /// <summary>
    /// 这一行（或组标题那一整条）里的 ⓘ 平时藏着，指针停在行里的任何地方才露出来（mac revealsInfo，用户：一页七八个 ⓘ「很干扰视觉」）：
    /// 藏着时位置照占，露出来控件不挪、不淡入。说明正开着、键盘焦点落在它上面、开着读屏时一直露着
    /// （mac 是开着「键盘导航」时全露；Windows 没有那个总开关，Tab 本来就走得到按钮，换成走到哪个露哪个）。
    /// </summary>
    public static void RevealsInfo(FrameworkElement row, Button info)
    {
        var hovering = false;
        var open = false;
        var focused = false;
        void Update() => info.Opacity = hovering || open || focused || ScreenReader.IsOn ? 1 : 0;
        void Hover(bool on)
        {
            if (hovering != on)
            {
                hovering = on;
                Update();
            }
        }

        row.PointerEntered += (_, _) => Hover(true);
        // 说明收起来时指针可能还在行上，那一下没有 PointerEntered
        row.PointerMoved += (_, _) => Hover(true);
        row.PointerExited += (_, _) => Hover(false);
        row.PointerCanceled += (_, _) => Hover(false);
        info.GotFocus += (_, _) =>
        {
            focused = info.FocusState == FocusState.Keyboard;
            Update();
        };
        info.LostFocus += (_, _) =>
        {
            focused = false;
            Update();
        };
        if (info.Flyout is { } flyout)
        {
            flyout.Opened += (_, _) =>
            {
                open = true;
                Update();
            };
            flyout.Closed += (_, _) =>
            {
                open = false;
                Update();
            };
        }

        Update();
    }

    /// <summary>
    /// 推进行（PLAN-v28 X1，mac SettingsPushRow）：24 的彩色色块（设置焕新 A4：推进行标「这是谁」，leading）+ 标题（+ 一句副标题）、
    /// 行尾的状态（次要字色、在 › 左边；problem 时橙字）、›（mac chevron.forward，三级字色）。
    /// 整行是一个按钮：读屏名 = 标题，值 = 状态；和别的行连在同一个框里（GroupCards），指上去不铺底（同 mac）。
    /// keys：行尾 › 左边的键帽（功能页的「快捷键 ›」，PLAN-v29 G5）。
    /// </summary>
    public static Button PushRow(string title, string detail, string? value, bool problem, Action open, string? tag = null, UIElement? keys = null,
        FrameworkElement? leading = null)
    {
        // 行尾各项之间 6、先后是「状态 → 键帽 → ›」（mac SettingsPushRow）
        var trailing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(value))
        {
            trailing.Children.Add(new TextBlock
            {
                Text = value,
                Foreground = problem ? Theme.Caution() : Theme.SecondaryText(),
                VerticalAlignment = VerticalAlignment.Center,
                MaxLines = 1,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }

        if (keys is not null)
        {
            trailing.Children.Add(keys);
        }

        trailing.Children.Add(Chevron());
        var card = Card(title, detail, trailing, tag: tag, leading: leading);
        var button = new Button
        {
            Content = card,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
        };
        // 按钮自己指上去、按下去时铺的底和描边都去掉：mac 的推进行就是一行（按下去时字淡一下，是按钮自己的）
        Plain(button);
        AutomationProperties.SetName(button, tag is null ? title : T("{0}（{1}）", title, tag));
        if (!string.IsNullOrEmpty(value))
        {
            AutomationProperties.SetItemStatus(button, value);
        }

        AutomationProperties.SetHelpText(button, T("打开「{0}」", title));
        button.Click += (_, _) => open();
        return button;
    }

    /// <summary>推进行行尾的状态原地换一句（PushRow 建的时候给过 value 的才有那一格）。</summary>
    public static void SetPushValue(Button row, Core.SettingsSummary.RowValue value)
    {
        if (row.Content is Border { Child: Grid grid } &&
            grid.Children.OfType<StackPanel>().LastOrDefault()?.Children.FirstOrDefault() is TextBlock label)
        {
            label.Text = value.Text;
            label.Foreground = value.Problem ? Theme.Caution() : Theme.SecondaryText();
            AutomationProperties.SetItemStatus(row, value.Text);
        }
    }

    /// <summary>
    /// 按钮去掉 Windows 指上去 / 按下去的底和描边（轻量样式的几个键，PLAN-v44）：推进行、侧栏的行、工具栏的 ‹ 用。
    /// 换成 hover / pressed 给的颜色（不给 = 透明）。border：指上去、按下去时的描边（不给 = 透明）。
    /// </summary>
    public static void Plain(Button button, Brush? hover = null, Brush? pressed = null, Brush? border = null)
    {
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackground"] = clear;
        button.Resources["ButtonBackgroundPointerOver"] = hover ?? clear;
        button.Resources["ButtonBackgroundPressed"] = pressed ?? hover ?? clear;
        button.Resources["ButtonBackgroundDisabled"] = clear;
        button.Resources["ButtonBorderBrush"] = clear;
        button.Resources["ButtonBorderBrushPointerOver"] = border ?? clear;
        button.Resources["ButtonBorderBrushPressed"] = border ?? clear;
        button.Resources["ButtonBorderBrushDisabled"] = clear;
    }

    /// <summary>行尾并排的几样控件（mac HStack(spacing: 8)）：试听 + 下拉、试听 + 开关这种。</summary>
    public static StackPanel Beside(params UIElement[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        foreach (var control in controls)
        {
            row.Children.Add(control);
        }

        return row;
    }

    /// <summary>
    /// 声音设置行行尾的「试听」图标钮（mac AuditionButton：快门声、外来提示、提醒的提示音共用）：放的是真的声音，不走专注、录制、锁屏时不出声的那条路。
    /// 无边框、次要字色，点一下强调色亮 0.35 s、同时放大到 1.12 倍（系统关了动画效果时都不做）；没声音可放时灰着。
    /// </summary>
    public static Button Audition(string name, Action play)
    {
        var symbol = new FontIcon { Glyph = "\uE767", FontSize = 14, Foreground = Theme.SecondaryText() };
        var button = new Button
        {
            Content = symbol,
            Padding = new Thickness(5),
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Plain(button);
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        // 字形自己带着颜色，停用时不会跟着按钮变淡
        button.IsEnabledChanged += (_, _) => symbol.Opacity = button.IsEnabled ? 1 : DisabledOpacity;
        button.Click += async (_, _) =>
        {
            play();
            if (Motion.Reduced)
            {
                return;
            }

            symbol.Foreground = new SolidColorBrush(Theme.AccentColor);
            Motion.Zoom(symbol, 1.12f, Core.MotionCurve.Pop);
            await Task.Delay(350);
            symbol.Foreground = Theme.SecondaryText();
            Motion.Zoom(symbol, 1f, Core.MotionCurve.Pop);
        };
        return button;
    }

    /// <summary>
    /// 淡粉底、粉字的按钮（mac TintButtonStyle：强调色 14% 的底 + 强调色的字，按下去 24%）：比实心的主按钮轻，空列表里那几颗用。
    /// </summary>
    public static Button TintButton(string text)
    {
        var accent = Theme.AccentColor;
        var button = new Button
        {
            Content = text,
            FontSize = 13,
            Padding = new Thickness(14, 4, 14, 5),
            MinHeight = 26,
            FontWeight = FontWeights.Medium,
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Theme.Argb(36, accent.R, accent.G, accent.B)),
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
        };
        Plain(button, new SolidColorBrush(Theme.Argb(48, accent.R, accent.G, accent.B)), new SolidColorBrush(Theme.Argb(61, accent.R, accent.G, accent.B)));
        var ink = new SolidColorBrush(Theme.AccentTextColor);
        button.Resources["ButtonForegroundPointerOver"] = ink;
        button.Resources["ButtonForegroundPressed"] = ink;
        return button;
    }

    /// <summary>
    /// 整个列表空着（mac EmptyIllustration + catOnBox，设置焕新 A6）：一块分组框，里面一句标题 + 一句小字 + 正中几颗淡粉按钮；
    /// 探头猫趴在框的上沿往下看（头在框后面、爪子搭在框沿上），指针在框里时眼睛跟着看。放在组标题下面。
    /// </summary>
    public static FrameworkElement EmptyList(string title, string detail, params Button[] actions) => EmptyList(title, detail, null, actions);

    /// <summary>
    /// 同上，footer：同一组里跟在列表后面的那一行（网页搜索的「有本地结果时也显示兜底搜索」，mac 和空列表在同一个 Section 里），
    /// 放进同一个框、上面隔一条发丝线；它自己的框线、圆角、底色去掉（框由这里画）。
    /// </summary>
    public static FrameworkElement EmptyList(string title, string detail, Border? footer, Button[] actions)
    {
        const double catWidth = 84;
        var cat = new PeekingCat(catWidth);
        var edge = PeekingCat.EdgeFor(catWidth);
        var paws = PeekingCat.HeightFor(catWidth) - edge;
        var body = new StackPanel { Spacing = 6, Padding = new Thickness(16, paws + 6, 16, 14) };
        body.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        body.Children.Add(new TextBlock
        {
            Text = detail,
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var action in actions)
        {
            row.Children.Add(action);
        }

        body.Children.Add(row);
        var hairline = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        UIElement inside = body;
        if (footer is not null)
        {
            footer.BorderThickness = new Thickness(0);
            footer.CornerRadius = new CornerRadius(0);
            footer.Background = null;
            inside = new StackPanel
            {
                Children =
                {
                    body,
                    new Border { Height = 1, Margin = new Thickness(12, 0, 12, 0), Background = hairline },
                    footer,
                },
            };
        }

        var box = new Border
        {
            Background = BoxBackground(),
            BorderBrush = hairline,
            BorderThickness = new Thickness(1),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Child = inside,
            Margin = new Thickness(0, edge, 0, 0),
        };
        AutomationProperties.SetName(box, title);
        box.PointerMoved += (_, args) =>
        {
            // 猫的眼睛在这块的正中、顶上再往上一点：换成相对它的 −1…1
            var point = args.GetCurrentPoint(box).Position;
            var dx = (point.X - box.ActualWidth / 2) / Math.Max(box.ActualWidth / 2, 1);
            var dy = (point.Y + 30) / Math.Max(box.ActualHeight, 1);
            cat.LookAt(new Windows.Foundation.Point(Math.Clamp(dx, -1, 1), Math.Clamp(dy, -1, 1)));
        };
        box.PointerExited += (_, _) => cat.LookAt(null);
        cat.View.HorizontalAlignment = HorizontalAlignment.Center;
        cat.View.VerticalAlignment = VerticalAlignment.Top;
        var stage = new Grid
        {
            // 猫冒出框沿的那一截往上挪进组标题那一行（标题靠左、猫居中，不压字；mac 把猫挂在组标题上）
            Margin = new Thickness(0, -(edge - 30), 0, 0),
        };
        stage.Children.Add(box);
        stage.Children.Add(cat.View);
        return stage;
    }

    /// <summary>
    /// 组脚注（mac SectionFootnote）：写在这一组框的下面，12 secondary、靠左，左右缩 12（和组标题、框里的文字同一条左边线，PLAN-v44）；
    /// 框里不单独放一行说明。
    /// </summary>
    public static UIElement Footnote(string text) => new TextBlock
    {
        Text = text,
        FontSize = 11,
        Foreground = Theme.SecondaryText(),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(12, 0, 12, 4),
    };

    /// <summary>
    /// 页头（PLAN-v53，mac 0.12.0 PageHeader / DetailHeader；用户：「每个页面的 title 好像都重复了，只保留顶部的」）：一句说明或现在的状态
    /// （正文字号、次要字色，problem 时橙字）+ 行尾的控件（功能的总开关、整页是列表时的「+」、还没存的提醒的「添加」），之间 12。
    /// **页名不画**（在窗口工具栏里），只给读屏：整块是一级标题，名字 = 页名、值 = 那一句。
    /// icon：只有这一项自己的图才画（翻译服务的标志、提醒和状态的表情、网站图标、插件的色块，40 见方）；子页那种家族色块不画（推进行上已经有）。
    /// maxLines：列表页的说明不限行（0）；推进去的页最多两行、尾部截断。
    /// </summary>
    public static PageLineView PageLine(string name, string? line, bool problem = false, FrameworkElement? icon = null, FrameworkElement? trailing = null, int maxLines = 0)
    {
        var text = new TextBlock
        {
            Text = line ?? string.Empty,
            FontSize = 13,
            Foreground = problem ? Theme.Caution() : Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (maxLines > 0)
        {
            text.MaxLines = maxLines;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
        }

        var row = new Grid { ColumnSpacing = 12 };
        // 没有图标时不建那一列：空列也会吃一份 ColumnSpacing，那一句就缩进去了
        if (icon is not null)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            icon.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(icon);
        }

        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(text, row.ColumnDefinitions.Count - 1);
        row.Children.Add(text);
        if (trailing is not null)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, row.ColumnDefinitions.Count - 1);
            row.Children.Add(trailing);
        }

        AutomationProperties.SetHeadingLevel(text, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        return new PageLineView(row, text, name);
    }

    /// <summary>页头那一行：View 放进页头，Text 是那一句（详情页边打字边换）；读屏念「名字，那一句」，名字、那一句哪个换了都跟着。</summary>
    public sealed class PageLineView
    {
        private string _name;

        internal PageLineView(Grid view, TextBlock text, string name)
        {
            View = view;
            Text = text;
            _name = name;
            text.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Speak());
            Speak();
        }

        public Grid View { get; }

        public TextBlock Text { get; }

        /// <summary>改名：页头不画名字（在工具栏里），只换读屏念的。</summary>
        public void Rename(string name)
        {
            _name = name;
            Speak();
        }

        private void Speak() => AutomationProperties.SetName(Text, Text.Text.Length > 0 ? T("{0}，{1}", _name, Text.Text) : _name);
    }

    /// <summary>
    /// 表单的页头（「高级…」、导出、导入：盖在页面上的那几张没有工具栏，标题自己画；mac 的 sheet 页头：40 的家族色块 + 15 半粗的标题）+ 一句说明，竖向居中。
    /// </summary>
    /// <remarks>title、subtitle 是翻过的字，family 是色块的家族（Theme.Family.For 认的键）。</remarks>
    public static UIElement Header(string title, string subtitle, string? glyph = null, string? family = null)
    {
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var heading = new TextBlock
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        texts.Children.Add(heading);
        if (!string.IsNullOrEmpty(subtitle))
        {
            texts.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 13,
                Foreground = Theme.SecondaryText(),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        var row = new Grid { ColumnSpacing = 12, MinHeight = 40 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var block = KindTile.Create(family ?? "general", glyph ?? FeatureIcons.General, 40);
        block.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(block);
        Grid.SetColumn(texts, 1);
        row.Children.Add(texts);
        return row;
    }

    /// <summary>一个键一个键帽（快捷键页用）：强调色底的小方块。</summary>
    public static UIElement KeyCaps(string shortcut)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 「未设置」是 HotKeyManager.FormatFor 交来的中文标记（PLAN-v37：那边改成翻过的字时这里一起改成按 null 认）
        if (string.IsNullOrEmpty(shortcut) || shortcut == "未设置" || shortcut == T("未设置"))
        {
            row.Children.Add(new TextBlock { Text = T("未设置"), Foreground = Theme.SecondaryText() });
            return row;
        }

        foreach (var key in shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            row.Children.Add(KeyCap.Create(key));
        }

        return row;
    }

    /// <summary>
    /// 更新日志条目前的种类标签（同 mac 关于页的 ChangeRow）：新增绿、修复橙、性能紫、界面蓝（系统色，不是功能的颜色），字是种类色、底是同色 12%。
    /// </summary>
    public static Border TypeTag(string? type)
    {
        var (label, color) = type switch
        {
            "feat" => (T("新增"), Theme.Value(0x34C759, 0x30D158)),
            "fix" => (T("修复"), Theme.Value(0xFF9500, 0xFF9F0A)),
            "perf" => (T("性能"), Theme.Value(0xAF52DE, 0xBF5AF2)),
            "ui" => (T("界面"), Theme.Value(0x007AFF, 0x0A84FF)),
            _ => (type ?? string.Empty, Theme.Family.General),
        };
        return new Border
        {
            Padding = new Thickness(5, 1, 5, 1),
            CornerRadius = new CornerRadius(4),
            Background = Theme.Family.Tint(color, 31),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(color),
            },
        };
    }
}
