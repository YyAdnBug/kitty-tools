// 图标格子倒数第二格「动画表情」（REVIEW R107，照 mac StatusPresetDetail.animatedCell + Settings/AnimatedEmojiPicker.swift）：状态和提醒的详情共用。
// 点开一个浮层，照系统表情面板排：顶上搜索框（一打开就能打字；中文名、关键词、英文、表情字本身都能搜，空格分开的词都要对上），
// 中间 6 列大格子从头滚到尾（「常用」= 最近挑过的、最多三行，再是表情与人物、动物与自然、食物、活动、旅行与地点、物品、旗帜，段之间空一点、
// 不写标题），底下一排分类图标（点了跳过去，滚到哪一段哪个亮）。格子画表情的系统样子（mac 是包里带的缩略图，Windows 不带：见 EmojiPack.cs），
// 名字在悬停提示里；格子不动（mac：挑上之后详情页的大预览自己放）。点一格就选上、浮层收起：自带的 28 个之一存自带的 id，别的存「pack:编号」，
// 第一次用到时下载。746 格只建看得见的和上下各一屏（mac LazyVGrid）：系统画一个彩色表情约 6 ms、屏外的也照画，一次建完要卡四五秒
// （2026-12-31 自检抓到：刚打开就点最后一段）。每段的高先占好，位置从头到尾不变；缺的每帧补一行，离眼前最近的先补。
// 对照表读不出来（EmojiPack.Catalog 是 null）时这一格不出。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class AnimatedEmojiPicker
{
    /// <summary>格子里这一格在 (值, 按钮) 表里的键（不会和表情 id、系统表情撞上）。</summary>
    public const string Key = "animated-emoji:";

    private const int Columns = 6;
    private const double Cell = 48;
    private const double Spacing = 4;
    /// <summary>mac Style.Curve.tab：easeOut 0.2 秒。</summary>
    private const double TabSeconds = 0.2;

    /// <summary>露出来的那一块约多高：一打开当场建好这么多，前后也各多备这么多。</summary>
    private const double Screenful = 340;

    private const double SectionSpacing = 14;

    /// <summary>一行格子：在哪块画布上、是哪一段的第几行、离内容顶上多远；建好了没有。</summary>
    private sealed class Row(Canvas host, IReadOnlyList<EmojiPackEntry> entries, int index, double top)
    {
        public Canvas Host { get; } = host;

        public IReadOnlyList<EmojiPackEntry> Entries { get; } = entries;

        public int Index { get; } = index;

        public double Top { get; } = top;

        public bool Built { get; set; }
    }

    /// <summary>底下那排分类的图标（同系统表情面板；Segoe UI Symbol 的单色字，跟着字色）：顺序同 EmojiPackCatalog.Categories。</summary>
    private static readonly Dictionary<string, string> CategoryGlyphs = new(StringComparer.Ordinal)
    {
        ["recent"] = "\U0001F552", ["people"] = "\U0001F600", ["nature"] = "\U0001F43E", ["food"] = "\U0001F354",
        ["activities"] = "⚽", ["travel"] = "\U0001F697", ["objects"] = "\U0001F4A1", ["flags"] = "\U0001F6A9",
    };

    /// <summary>选着的是不是动画表情包里的（不是自带的）：这一格亮、画它。</summary>
    public static bool IsPack(string symbol)
        => StatusEmojiCatalog.IsPackSymbol(symbol) && EmojiPack.DownloadableId(StatusEmoji.Canonical(symbol)) is not null;

    /// <summary>
    /// 格子里那一格：挑过动画表情包里的画它的静止画面（没下好是系统样子），没挑过是一个闪光；picked 收到挑好的值。Refresh：选中变了
    /// （挑了别的格子）时调，这一格跟着换（同 mac animatedCell，R107 审查）。对照表读不出来时整格没有（null）。
    /// </summary>
    public static (Button Button, Action Refresh)? Create(Func<string> current, Action<string> picked)
    {
        if (EmojiPack.Catalog is not { } catalog)
        {
            return null;
        }

        var button = EmojiChoice.Cell();
        void Show()
        {
            var symbol = StatusEmoji.Canonical(current());
            // 没挑过是一个单色的闪光（Segoe UI Symbol 的字，同浮层底下那排分类）
            button.Content = IsPack(symbol)
                ? StatusEmoji.Still(symbol, EmojiChoice.CellSize - 10, dark: false)
                : new FontIcon { Glyph = "\u2728", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 16, Foreground = Theme.SecondaryText() };
            AutomationProperties.SetName(button, IsPack(symbol) ? T("动画表情：{0}", StatusEmoji.Name(symbol)) : T("动画表情"));
        }

        Show();
        ToolTipService.SetToolTip(button, T("从动画表情里挑一个（会动，第一次用到时下载）"));
        // 面板自己排边距（12，同 mac），浮层那圈默认的内边距不要
        var presenter = new Style(typeof(FlyoutPresenter)) { BasedOn = Theme.Style("DefaultFlyoutPresenterStyle") };
        presenter.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        var flyout = new Flyout { Placement = FlyoutPlacementMode.Bottom, FlyoutPresenterStyle = presenter };
        button.Click += (_, _) =>
        {
            flyout.Content = Panel(catalog, current(), symbol =>
            {
                flyout.Hide();
                picked(symbol);
                Show();
                button.Focus(FocusState.Programmatic);
            });
            flyout.ShowAt(button);
        };
        return (button, new Action(Show));
    }

    /// <summary>浮层里的东西：搜索框、格子、分类那排。</summary>
    private static FrameworkElement Panel(EmojiPackCatalog catalog, string selection, Action<string> pick)
    {
        var current = StatusEmoji.Canonical(selection);
        var settings = SettingsService.Current;
        var recent = EmojiPackCatalog.ParseRecent(settings.EmojiPackRecent);
        var search = new TextBox { PlaceholderText = T("搜索"), Margin = new Thickness(12) };
        AutomationProperties.SetName(search, T("搜索动画表情"));
        var sections = new StackPanel { Spacing = SectionSpacing, Margin = new Thickness(12, 0, 12, 8) };
        var results = new StackPanel { Margin = new Thickness(12, 0, 12, 8), Visibility = Visibility.Collapsed };
        var content = new StackPanel { Children = { sections, results } };
        var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var bar = new Grid { Height = 44, Margin = new Thickness(8, 0, 8, 0) };
        var root = new Grid { Width = 332, Height = 440 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var divider = new Border { Height = 1, Background = Theme.Brush("DividerStrokeColorDefaultBrush", Theme.Argb(20, 0, 0, 0)) };
        Grid.SetRow(scroll, 1);
        Grid.SetRow(divider, 2);
        Grid.SetRow(bar, 3);
        root.Children.Add(search);
        root.Children.Add(scroll);
        root.Children.Add(divider);
        root.Children.Add(bar);

        void Choose(EmojiPackEntry entry)
        {
            settings.EmojiPackRecent = string.Join(',', EmojiPackCatalog.Recent(entry.Id, recent));
            SettingsService.Save();
            pick(EmojiPackCatalog.SymbolFor(entry.Id));
        }

        // 不搜时的几段：每段一块画布，高先占好
        var shown = catalog.Sections(recent);
        var browse = new List<Row>();
        var tops = new List<double>();
        var height = 0.0;
        foreach (var section in shown)
        {
            tops.Add(height);
            sections.Children.Add(NewGrid(section.Entries, height, browse));
            height += GridHeight(section.Entries.Count) + SectionSpacing;
        }

        // 眼下要补的那些行：几段的，或者搜出来的
        var rows = browse;
        // 点了底下哪一段（-1 = 没点、或者已经自己滚开了）
        var wanted = -1;
        // 正滚去点了的那一段；滚的时候先补要去的那一屏
        var jumping = false;
        var pumping = false;

        // 离 at 那一屏最近的、还没建的一行；一屏以外的先不建
        Row? Missing(double at, double within)
        {
            Row? nearest = null;
            var best = within;
            foreach (var row in rows)
            {
                var away = Math.Max(0, Math.Max(at - (row.Top + Cell), row.Top - (at + Screenful)));
                if (!row.Built && away < best)
                {
                    (nearest, best) = (row, away);
                }
            }

            return nearest;
        }

        void Build(Row row)
        {
            row.Built = true;
            for (var column = 0; column < Columns && row.Index * Columns + column < row.Entries.Count; column++)
            {
                var button = CellButton(row.Entries[row.Index * Columns + column], current, Choose);
                button.TabIndex = row.Index * Columns + column;
                Canvas.SetLeft(button, column * (Cell + Spacing));
                Canvas.SetTop(button, row.Index * (Cell + Spacing));
                row.Host.Children.Add(button);
            }
        }

        // 当场建好 at 那一屏
        void BuildScreen(double at)
        {
            while (Missing(at, within: 1) is { } row)
            {
                Build(row);
            }
        }

        void Pump(object? sender, object args)
        {
            var at = jumping && wanted >= 0 ? Math.Min(tops[wanted], scroll.ScrollableHeight) : scroll.VerticalOffset;
            if (root.XamlRoot is not null && Missing(at, Screenful) is { } row)
            {
                Build(row);
                return;
            }

            pumping = false;
            CompositionTarget.Rendering -= Pump;
        }

        void Fill()
        {
            if (!pumping)
            {
                pumping = true;
                CompositionTarget.Rendering += Pump;
            }
        }

        // 底下那排分类
        var buttons = new List<(string Id, Button Button)>();
        for (var index = 0; index < shown.Count; index++)
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var id = shown[index].Id;
            var title = T(EmojiPackCatalog.Categories.First(item => item.Id == id).Title);  // 分类名存中文、显示时 T
            var category = new Button
            {
                Width = 30,
                Height = 30,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(15),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                // 亮的那个底 0.2 秒淡过去（mac Style.Curve.tab）；系统关了动画效果时直接换
                Content = new Border
                {
                    Width = 30,
                    Height = 30,
                    CornerRadius = new CornerRadius(15),
                    BackgroundTransition = Motion.Reduced ? null : new BrushTransition { Duration = TimeSpan.FromSeconds(TabSeconds) },
                    Child = new TextBlock
                    {
                        Text = CategoryGlyphs.GetValueOrDefault(id, "•"),
                        FontFamily = new FontFamily("Segoe UI Symbol"),
                        FontSize = 15,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
            AutomationProperties.SetName(category, title);
            ToolTipService.SetToolTip(category, title);
            var target = index;
            category.Click += (_, _) => Jump(target, animated: true);
            Grid.SetColumn(category, index);
            bar.Children.Add(category);
            buttons.Add((id, category));
        }

        void Highlight(int active)
        {
            for (var index = 0; index < buttons.Count; index++)
            {
                var on = index == active;
                var face = (Border)buttons[index].Button.Content;
                face.Background = on
                    ? Theme.Brush("SubtleFillColorSecondaryBrush", Theme.Argb(20, 128, 128, 128))
                    : new SolidColorBrush(Colors.Transparent);
                ((TextBlock)face.Child).Foreground = on ? Theme.PrimaryText() : Theme.SecondaryText();
                AutomationProperties.SetItemStatus(buttons[index].Button, on ? Core.L10n.Id("statusEmoji.currentTab", "当前") : string.Empty);
            }
        }

        void Jump(int index, bool animated)
        {
            if (index < 0 || index >= tops.Count)
            {
                return;
            }

            wanted = index;
            var top = tops[index];
            if (animated)
            {
                // mac withAnimation(Style.Curve.tab)：滚和底下那颗亮起来都是 0.2 秒；途中只有要去的那一段亮着，不一段段亮过去
                Motion.StopScroll(scroll);
                jumping = true;
                Motion.ScrollTo(scroll, top, TabSeconds, done: () => jumping = false);
                Fill();
            }
            else
            {
                scroll.UpdateLayout();
                BuildScreen(Math.Min(top, scroll.ScrollableHeight));
                scroll.ChangeView(null, top, null, disableAnimation: true);
            }

            Highlight(index);
        }

        // 滚到一半自己拨滚轮、拖滚动条、用手指滚：停在眼下，跟着手走
        void TakeOver()
        {
            if (jumping)
            {
                wanted = -1;
                Motion.StopScroll(scroll);
            }
        }

        scroll.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => TakeOver()), handledEventsToo: true);
        scroll.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => TakeOver()), handledEventsToo: true);
        scroll.DirectManipulationStarted += (_, _) => TakeOver();
        scroll.ViewChanged += (_, args) =>
        {
            Fill();
            if (results.Visibility == Visibility.Visible || jumping)
            {
                return;
            }

            // 滚到哪一段：顶边已经过了的最后一段
            var active = 0;
            for (var index = 0; index < tops.Count; index++)
            {
                if (tops[index] <= scroll.VerticalOffset + 4)
                {
                    active = index;
                }
            }

            // 滚到底了：最后几段太短、顶边到不了那里——刚点的是哪一段就亮哪一段，自己滚到底的亮最后一段
            if (scroll.VerticalOffset >= scroll.ScrollableHeight - 1)
            {
                active = wanted > active ? wanted : shown.Count - 1;
            }
            else if (!args.IsIntermediate)
            {
                wanted = -1;
            }

            Highlight(active);
        };
        Highlight(0);

        // 搜：结果一块格子（同样每帧补一行）；没写词回到分段
        search.TextChanged += (_, _) =>
        {
            var query = search.Text.Trim();
            results.Children.Clear();
            var searching = query.Length > 0;
            sections.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
            results.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
            bar.Opacity = searching ? 0.4 : 1;
            bar.IsHitTestVisible = !searching;
            Motion.StopScroll(scroll);
            scroll.ChangeView(null, 0, null, true);
            rows = browse;
            if (!searching)
            {
                Fill();
                return;
            }

            var found = EmojiPackCatalog.Search(query, catalog.Entries);
            if (found.Count == 0)
            {
                results.Children.Add(new TextBlock
                {
                    Text = T("没有对上的动画表情"),
                    Foreground = Theme.SecondaryText(),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 40, 0, 0),
                });
                return;
            }

            rows = new List<Row>();
            results.Children.Add(NewGrid(found, 0, rows));
            Fill();
        };

        // 挂上之后：搜索框拿焦点、停在选着的那个所在的那一段（mac section），开始备后面一屏
        root.Loaded += (_, _) =>
        {
            search.Focus(FocusState.Programmatic);
            if (EmojiPack.DownloadableId(current) is { } id && catalog.Find(id) is { } entry)
            {
                Jump(shown.ToList().FindIndex(section => section.Id == entry.Group), animated: false);
            }
            else
            {
                BuildScreen(0);
            }

            Fill();
        };
        return root;
    }

    /// <summary>n 个格子排成几行、一共多高（行间有缝，最后一行底下没有）。</summary>
    private static double GridHeight(int count) => Math.Max(0, (count + Columns - 1) / Columns * (Cell + Spacing) - Spacing);

    /// <summary>一段的画布：大小先占好，里面的行记进 rows，等着建。</summary>
    private static Canvas NewGrid(IReadOnlyList<EmojiPackEntry> entries, double top, List<Row> rows)
    {
        var host = new Canvas
        {
            Width = Columns * (Cell + Spacing) - Spacing,
            Height = GridHeight(entries.Count),
            HorizontalAlignment = HorizontalAlignment.Left,
            // 行不按先后建，Tab 照格子的先后走（CellButton 的 TabIndex）
            TabFocusNavigation = KeyboardNavigationMode.Local,
        };
        for (var index = 0; index * Columns < entries.Count; index++)
        {
            rows.Add(new Row(host, entries, index, top + index * (Cell + Spacing)));
        }

        return host;
    }

    /// <summary>一格：表情的系统样子；选着的那个外面一圈强调色。名字在悬停提示和读屏里。</summary>
    private static Button CellButton(EmojiPackEntry entry, string current, Action<EmojiPackEntry> choose)
    {
        var selected = EmojiPackCatalog.SymbolFor(entry.Id) == current;
        var button = new Button
        {
            Width = Cell,
            Height = Cell,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8),
            Content = new TextBlock
            {
                Text = entry.Glyph,
                FontFamily = new FontFamily("Segoe UI Emoji"),
                FontSize = 28,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            },
        };
        // 指上去一块中性底（mac hovered：.quaternary）
        EmojiChoice.Frame(button, new SolidColorBrush(Colors.Transparent), Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)));
        EmojiChoice.Ring(button, selected);
        AutomationProperties.SetName(button, entry.DisplayName);
        ToolTipService.SetToolTip(button, entry.DisplayName);
        button.Click += (_, _) => choose(entry);
        return button;
    }
}
