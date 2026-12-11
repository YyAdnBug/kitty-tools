// 剪贴板面板里的对话框（照 mac Clipboard/Dialogs.swift、mac-whisker-clipboard「浮起的东西」）：备注、编辑内容 / 新建片段、
// 新建收藏夹、管理收藏夹。画在面板里，从搜索线下沿落下：宽 708、圆角 card，只压暗列表区，不开系统对话框窗口；
// 标题 13 semibold、提示 11，键位提示和底栏一个写法（动词 + 键帽，只提示不能点），保存是主按钮（不能保存时置灰）。
// 键盘：Esc 取消、Ctrl+Enter 保存（单行的 Enter 也保存）；关掉后焦点回到搜索框。
// 清空普通历史的确认卡（PLAN-v29 C2）没有输入框：焦点留在搜索框，Enter / Esc 由面板接（IsConfirmingClear）。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;

namespace KittyTools;

internal sealed partial class ClipDialogHost : Grid
{
    /// <summary>新建 / 编辑片段的占位符说明（PLAN-v40 R205 起和 mac Snippet.placeholderHelp 一字不差，连「占位符：」）；跟着界面语言（PLAN-v37 C）。</summary>
    public static string PlaceholderHelp => T("占位符：{date} 日期、{time} 时间、{datetime} 日期和时间、{weekday} 星期几（能加偏移和格式：{date+1d}、{date-1w:yyyy/MM/dd}；单位 m 分钟、h 小时、d 天、w 周、M 月、y 年）、{uuid} 随机编号、{clipboard} 当前剪贴板、{clipboard:1}–{clipboard:9} 历史第 N 条文字（不算片段）、{input:称呼} 粘贴前填空、{cursor} 粘贴后光标停在这里");

    private readonly Grid _card;
    /// <summary>保存：返回 false = 留着对话框（比如名字不能用，原因已经显示出来）。</summary>
    private Func<bool>? _save;
    private Func<bool>? _canSave;
    private Button? _saveButton;
    private Action<KeyRoutedEventArgs>? _keys;

    public ClipDialogHost()
    {
        Visibility = Visibility.Collapsed;
        Background = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0));
        _card = new Grid
        {
            Margin = new Thickness(6, 6, 6, 0),
            Padding = new Thickness(14, 12, 14, 12),
            RowSpacing = 10,
            VerticalAlignment = VerticalAlignment.Top,
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = Theme.Brush("Kitty.CardSolid", Color.FromArgb(255, 251, 251, 251)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
        };
        Children.Add(_card);
        // 卡的内容变高变矮（名字报错那一行出来、多一行关键词）：告诉面板重量一次（卡片样式的面板照它往上长，mac onCardHeight 一直量）
        _card.SizeChanged += (_, _) =>
        {
            if (IsOpen)
            {
                CardResized?.Invoke();
            }
        };
        // 点压暗的地方 = 取消（同点菜单外面）。
        Tapped += (_, args) =>
        {
            if (ReferenceEquals(args.OriginalSource, this))
            {
                Close();
            }
        };
        AddHandler(KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: false);
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    /// <summary>开着的卡自己的高变了（PLAN-v39）。</summary>
    public event Action? CardResized;

    /// <summary>
    /// 卡片样式（PLAN-v39，mac DialogOverlay cardWidth / above）：卡同列表面板里的宽（708）、居中，贴着顶栏上沿（面板往上长出来的那块）；
    /// 这一层不压暗（压暗的是下面那排卡，面板另画一层），顶栏照常能点。false 换回列表样式（铺满、压暗整个列表区）。
    /// </summary>
    private bool _cards;

    public void SetCards(bool cards)
    {
        _cards = cards;
        // 卡宽同列表面板里的卡（720 − 左右各 6 = 708，mac-whisker clipboard.md「对话框宽同列表面板（708）」）
        _card.Width = cards ? PanelMetrics.DefaultPanelWidth - 12 : double.NaN;
        _card.HorizontalAlignment = cards ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        Background = cards ? null : new SolidColorBrush(Color.FromArgb(46, 0, 0, 0));
    }

    /// <summary>开着的卡自然多高（连上面的外边距、下面留 6）：卡片样式的面板往上长这么多。</summary>
    public double CardHeight
    {
        get
        {
            if (!IsOpen)
            {
                return 0;
            }

            _card.Measure(new Windows.Foundation.Size(PanelMetrics.DefaultPanelWidth, double.PositiveInfinity));
            return _card.DesiredSize.Height + 6;
        }
    }

    public event Action? Closed;

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        Visibility = Visibility.Collapsed;
        _card.Children.Clear();
        _card.RowDefinitions.Clear();
        _save = null;
        _canSave = null;
        _saveButton = null;
        _keys = null;
        _confirmClear = null;
        Closed?.Invoke();
    }

    /// <summary>备注：单行，Enter 保存、Esc 取消、空着保存 = 清除。</summary>
    public void ShowNote(string? note, Action<string?> save)
    {
        var box = Input(T("给这条起个名字，搜索时能搜到"), note ?? string.Empty);
        Open(T("备注"), new FrameworkElement[] { box }, () =>
        {
            save(string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim());
            return true;
        }, () => true,
            hint: null, singleLine: box);
        Focus(box);
    }

    /// <summary>
    /// 编辑内容 / 新建片段：正文 200 高；新建片段顶上多一行可选的「名称」（存成备注），焦点先在名称框、Enter / Tab 切到正文。
    /// 正文去掉空白为空、或和原文一样时「保存」置灰、Ctrl+Enter 不生效（mac canSave）。提示只说相关的。
    /// </summary>
    public void ShowText(string title, string initial, bool asksName, string? hint, Action<string?, string> save)
    {
        var body = new TextBox
        {
            Text = initial,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 200,
            FontSize = 14,
            IsSpellCheckEnabled = false,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(body, ScrollBarVisibility.Auto);
        StyleInput(body);
        var fields = new List<FrameworkElement>();
        TextBox? name = null;
        if (asksName)
        {
            name = Input(T("名称（可选，用于搜索）"), string.Empty);
            name.KeyDown += (_, args) =>
            {
                if (args.Key == VirtualKey.Enter && !IsDown(VirtualKey.Control))
                {
                    args.Handled = true;
                    Focus(body);
                }
            };
            fields.Add(name);
        }

        fields.Add(body);
        body.TextChanged += (_, _) => RefreshSave();
        Open(title, fields, () =>
        {
            save(name?.Text, body.Text);
            return true;
        },
            () => body.Text.Trim().Length > 0 && body.Text != initial, hint, singleLine: null);
        Focus((Control?)name ?? body);
        if (name is null)
        {
            body.SelectionStart = body.Text.Length;
        }
    }

    /// <summary>
    /// 片段的填空（PLAN-v26 C1，mac 0.10.0 X20 的 {input:称呼}；PLAN-v40 R205 照 mac FillDialog 重做）：{input:名字} 一个一个问（同名只问一次）——
    /// 标题「填写「名字」」（没写名字的「填写片段里的空」），两个以上时右上角「2/3」；Enter / Tab 下一个、最后一个 Enter 就粘贴（复制），
    /// Shift+Tab 回上一个，第一个空上什么都不做（焦点不跑出对话框）；Esc 不粘。一直是同一个输入框（换掉它焦点会回到搜索框），换一个空只换字和标题；
    /// 主按钮和键位提示的动词：不是最后一个空是「下一个」，最后一个是 verb。
    /// </summary>
    public void ShowInputs(IReadOnlyList<string> names, string verb, Action<IReadOnlyDictionary<string, string>> done)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var step = 0;
        var box = Input(string.Empty, string.Empty);
        var title = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var counter = new TextBlock
        {
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = names.Count > 1 ? Visibility.Visible : Visibility.Collapsed,
        };
        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(title);
        SetColumn(counter, 1);
        header.Children.Add(counter);
        var hints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        bool IsLast() => step + 1 >= names.Count;
        string Verb() => IsLast() ? verb : T("下一个");
        void Show()
        {
            var label = names[step];
            title.Text = label.Length == 0 ? T("填写片段里的空") : T("填写「{0}」", label);
            counter.Text = $"{step + 1}/{names.Count}";
            box.PlaceholderText = label.Length == 0 ? T("要填进去的字") : label;
            AutomationProperties.SetName(box, title.Text);
            box.Text = values.GetValueOrDefault(label, string.Empty);
            box.SelectionStart = box.Text.Length;
            hints.Children.Clear();
            hints.Children.Add(KeyHints((Verb(), "Enter")));
            if (step > 0)
            {
                hints.Children.Add(Dot());
                hints.Children.Add(KeyHints((T("上一个"), "Shift+Tab")));
            }

            if (_saveButton is not null)
            {
                _saveButton.Content = Verb();
            }
        }

        // Enter、主按钮：记下这一格，最后一格就交出去（返回 true 收起对话框），不是就换下一格
        bool Advance()
        {
            values[names[step]] = box.Text;
            if (IsLast())
            {
                done(values);
                return true;
            }

            step++;
            Show();
            return false;
        }

        box.PreviewKeyDown += (_, args) =>
        {
            if (args.Key != VirtualKey.Tab)
            {
                return;
            }

            // Tab 只往下一个空走（最后一个空上不粘贴：粘贴只认 Enter）；Shift+Tab 回上一个
            args.Handled = true;
            if (IsDown(VirtualKey.Shift))
            {
                if (step > 0)
                {
                    values[names[step]] = box.Text;
                    step--;
                    Show();
                }
            }
            else if (!IsLast())
            {
                Advance();
            }
        };
        Open(string.Empty, new FrameworkElement[] { box, hints }, Advance, () => true, hint: null, singleLine: box, saveText: Verb(), header: header);
        Show();
        Focus(box);
    }

    /// <summary>
    /// 片段的关键词（PLAN-v26 C4，照 mac SnippetKeyword）：单行，Enter 保存、空着保存 = 去掉；打不出来、太短太长、和别的片段一样时红字、「保存」置灰；
    /// 撞前缀、全是字母数字时橙字提醒，照样能存。
    /// </summary>
    public void ShowKeyword(string? current, IReadOnlyList<SnippetKeyword.Other> others, Action<string?> save)
    {
        var (box, lines, check) = KeywordField(current, others, T("如 ;mail：在任何程序里打出它就换成这段"));
        box.TextChanged += (_, _) => RefreshSave();
        // 输入框下面一行（mac KeywordDialog）：「保存 Enter · 打完最后一个字就展开；空着保存就是不要关键词」
        var hints = KeyHints((T("保存"), "Enter"));
        hints.Children.Add(Dot());
        hints.Children.Add(HintText(T("打完最后一个字就展开；空着保存就是不要关键词")));
        Open(T("关键词"), new FrameworkElement[] { box, lines, hints }, () =>
        {
            save(SnippetKeyword.Normalized(box.Text));
            return true;
        }, () => check().Problem is null, hint: null, singleLine: box);
        Focus(box);
    }

    /// <summary>
    /// 新建片段（PLAN-v26 C4 多一行关键词）：名称（可选）+ 关键词（可选）+ 正文；名称、关键词框里 Enter 跳到下一格。
    /// asksKeyword：打关键词展开片段开着才问关键词（PLAN-v40 R205，同 mac keywordsOn：关键词只在它那里有用）。
    /// </summary>
    public void ShowNewSnippet(IReadOnlyList<SnippetKeyword.Other> others, string hint, bool asksKeyword, Action<string?, string?, string> save)
    {
        var name = Input(T("名称（可选，用于搜索）"), string.Empty);
        var (keyword, lines, check) = KeywordField(null, others, T("关键词（可选，如 ;mail：在任何程序里打出它就换成这段）"));
        var body = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 200,
            FontSize = 14,
            IsSpellCheckEnabled = false,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(body, ScrollBarVisibility.Auto);
        StyleInput(body);
        foreach (var (from, to) in asksKeyword ? new (TextBox, Control)[] { (name, keyword), (keyword, body) } : new (TextBox, Control)[] { (name, body) })
        {
            from.KeyDown += (_, args) =>
            {
                if (args.Key == VirtualKey.Enter && !IsDown(VirtualKey.Control))
                {
                    args.Handled = true;
                    Focus(to);
                }
            };
        }

        keyword.TextChanged += (_, _) => RefreshSave();
        body.TextChanged += (_, _) => RefreshSave();
        Open(T("新建片段"), asksKeyword ? new FrameworkElement[] { name, keyword, lines, body } : new FrameworkElement[] { name, body }, () =>
        {
            save(name.Text, asksKeyword ? SnippetKeyword.Normalized(keyword.Text) : null, body.Text);
            return true;
        }, () => body.Text.Trim().Length > 0 && (!asksKeyword || check().Problem is null), hint, singleLine: null);
        Focus(name);
    }

    /// <summary>
    /// 关键词输入框 + 下面一两行（mac KeywordCheckLines：存不了的一行红字，要提醒的每条一行橙字，没有就不占地方）+ 现在的检查结果。
    /// </summary>
    private static (TextBox Box, FrameworkElement Lines, Func<SnippetKeyword.Check> Check) KeywordField(
        string? current, IReadOnlyList<SnippetKeyword.Other> others, string placeholder)
    {
        var box = Input(placeholder, current ?? string.Empty);
        // 打不进超过上限的字（mac maxLength: SnippetKeyword.maxLength，PLAN-v40 R205；原来 64、多出来的报「太长」）
        box.MaxLength = SnippetKeyword.MaxLength;
        // 只收英文类输入（mac romanOnly，PLAN-v40 C1）：输入范围设成半角字母数字，输入法在这个框里默认英文（同启动器「呼出时切到英文输入法」）
        var scope = new InputScope();
        scope.Names.Add(new InputScopeName(InputScopeNameValue.AlphanumericHalfWidth));
        box.InputScope = scope;
        AutomationProperties.SetName(box, T("关键词"));
        var problem = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Theme.Value(0xFF3B30, 0xFF453A)) };
        var warnings = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = Theme.Caution() };
        var lines = new StackPanel { Spacing = 2, Children = { problem, warnings } };
        SnippetKeyword.Check Check() => SnippetKeyword.Evaluate(box.Text, others);
        void Show()
        {
            var check = Check();
            problem.Text = check.Problem is { } found ? SnippetKeyword.Message(found) : string.Empty;
            problem.Visibility = check.Problem is null ? Visibility.Collapsed : Visibility.Visible;
            warnings.Text = string.Join("\n", check.Warnings.Select(SnippetKeyword.Message));
            warnings.Visibility = check.Warnings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            lines.Visibility = check.Problem is null && check.Warnings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        box.TextChanged += (_, _) => Show();
        Show();
        return (box, lines, Check);
    }

    /// <summary>清空普通历史的确认卡开着（PLAN-v29 C2）：卡里没有输入框、焦点留在面板的搜索框，Enter / Esc 由面板接。</summary>
    public bool IsConfirmingClear => IsOpen && _confirmClear is not null;

    private Action? _confirmClear;

    /// <summary>确认卡上「清空」/ Enter。</summary>
    public void ConfirmClear()
    {
        var clear = _confirmClear;
        Close();
        clear?.Invoke();
    }

    /// <summary>
    /// 清空普通历史的确认（PLAN-v29 C2，mac Dialogs.swift ClearHistoryDialog，a42b9b3e）：「清空所有普通历史？」、
    /// 「清空 [Enter]（危险色实心键帽）· N 条会删掉，收藏和片段保留；清空后不能撤销」、取消 / 清空（危险色字，同设置里「立即清空普通历史…」）。
    /// </summary>
    public void ShowClearHistory(int count, Action clear)
    {
        _card.Children.Clear();
        _card.RowDefinitions.Clear();
        _save = null;
        _canSave = null;
        _saveButton = null;
        _keys = null;
        _confirmClear = clear;
        var hint = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        hint.Children.Add(new TextBlock { Text = T("清空"), FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        hint.Children.Add(KeyCap.Create("Enter", danger: true));
        hint.Children.Add(new TextBlock
        {
            Text = T("· {0} 条会删掉，收藏和片段保留；清空后不能撤销", count),
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = T("取消"), IsTabStop = false };
        cancel.Click += (_, _) => Close();
        var confirm = new Button { Content = T("清空"), IsTabStop = false, Foreground = Theme.Critical() };
        confirm.Click += (_, _) => ConfirmClear();
        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);
        var rows = new FrameworkElement[]
        {
            new TextBlock { Text = T("清空所有普通历史？"), FontSize = 13, FontWeight = FontWeights.SemiBold },
            hint,
            buttons,
        };
        for (var index = 0; index < rows.Length; index++)
        {
            _card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SetRow(rows[index], index);
            _card.Children.Add(rows[index]);
        }

        Visibility = Visibility.Visible;
        // 列表从搜索栏下沿往下落 8；卡片样式贴着顶栏往上长，从下面升 8（mac DialogOverlay offset(y: above == nil ? -8 : 8)）
        Motion.Entrance(_card, MotionCurve.Settle, rise: _cards ? 8 : -8);
    }

    /// <summary>新建收藏夹：名字去空白、不重名、最多 24 字（满了右边显示「24/24」，不悄悄截断）。</summary>
    public void ShowNewGroup(Func<string, string?> create)
    {
        var box = Input(T("收藏夹名称"), string.Empty);
        box.MaxLength = ClipGroups.MaxNameLength;
        var counter = Counter(box);
        var error = ErrorText();
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(box);
        Grid.SetColumn(counter, 1);
        row.Children.Add(counter);
        box.TextChanged += (_, _) =>
        {
            error.Visibility = Visibility.Collapsed;
            RefreshSave();
        };
        Open(T("新建收藏夹"), new FrameworkElement[] { row, error }, () =>
        {
            if (create(box.Text) is { } problem)
            {
                error.Text = problem;
                error.Visibility = Visibility.Visible;
                return false;
            }

            return true;
        }, () => box.Text.Trim().Length > 0, hint: null, singleLine: box, saveText: T("新建"));
        Focus(box);
    }

    /// <summary>
    /// 管理收藏夹（mac ManageGroupsDialog）：键盘列表（行 28、名字 + 条数 + 「−」）+ 下面「新建收藏夹」输入框。焦点一直在输入框：
    /// ↑↓ 移动选中；输入框空着时 Enter 就地改名、Ctrl+Delete 删除（有字时 Enter 新建）；双击一行也改名；拖动一行排序。
    /// </summary>
    public void ShowManageGroups(ClipGroupsModel model)
    {
        var list = new StackPanel();
        // 卡片左右内边距 14：滚动条撑到卡边上
        var scroll = EdgeScroll.ToRightEdge(new ScrollViewer { Content = list, MaxHeight = 28 * 6.5, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 14);
        var input = Input(T("新建收藏夹"), string.Empty);
        input.MaxLength = ClipGroups.MaxNameLength;
        var counter = Counter(input);
        var error = ErrorText();
        var selected = 0;
        TextBox? renaming = null;
        string? renamingId = null;

        void Rebuild()
        {
            list.Children.Clear();
            var groups = model.Groups();
            selected = Math.Clamp(selected, 0, Math.Max(0, groups.Count - 1));
            if (groups.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = T("还没有收藏夹。放进收藏夹的条目都算收藏，不会被清理"),
                    FontSize = 12,
                    Foreground = Theme.SecondaryText(),
                    Margin = new Thickness(8, 4, 8, 4),
                    TextWrapping = TextWrapping.Wrap,
                });
                return;
            }

            for (var index = 0; index < groups.Count; index++)
            {
                var (id, name, count) = groups[index];
                var at = index;
                var row = new Grid
                {
                    Height = 28,
                    Padding = new Thickness(8, 0, 4, 0),
                    ColumnSpacing = 8,
                    CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                    Background = index == selected
                        ? Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(18, 0, 0, 0))
                        : new SolidColorBrush(Colors.Transparent),
                };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new FontIcon { Glyph = Glyphs.Folder, FontSize = 13, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
                FrameworkElement title;
                if (renamingId == id)
                {
                    renaming = Input(string.Empty, name);
                    renaming.Height = 22;
                    renaming.MinHeight = 22;
                    renaming.Padding = new Thickness(6, 1, 6, 1);
                    renaming.MaxLength = ClipGroups.MaxNameLength;
                    var box = renaming;
                    box.KeyDown += (_, args) =>
                    {
                        if (args.Key == VirtualKey.Enter)
                        {
                            args.Handled = true;
                            if (model.Rename(id, box.Text) is { } problem)
                            {
                                error.Text = problem;
                                error.Visibility = Visibility.Visible;
                                return;
                            }

                            renamingId = null;
                            renaming = null;
                            Rebuild();
                            Focus(input);
                        }
                        else if (args.Key == VirtualKey.Escape)
                        {
                            args.Handled = true;
                            renamingId = null;
                            renaming = null;
                            Rebuild();
                            Focus(input);
                        }
                    };
                    title = box;
                }
                else
                {
                    title = new TextBlock { Text = name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                }

                Grid.SetColumn(title, 1);
                row.Children.Add(title);
                var countText = new TextBlock
                {
                    Text = count.ToString(),
                    FontSize = 11,
                    Foreground = Theme.Brush("Kitty.Text.Tertiary", Color.FromArgb(140, 0, 0, 0)),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(countText, 2);
                row.Children.Add(countText);
                var remove = new Button
                {
                    Content = new FontIcon { Glyph = Glyphs.Remove, FontSize = 11 },
                    Foreground = new SolidColorBrush(Theme.Value(0xFF3B30, 0xFF453A)),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(6, 2, 6, 2),
                    IsTabStop = false,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                AutomationProperties.SetName(remove, T("删除收藏夹 {0}", name));
                remove.Click += (_, _) =>
                {
                    model.Delete(id, name);
                    Rebuild();
                    Focus(input);
                };
                Grid.SetColumn(remove, 3);
                row.Children.Add(remove);
                row.Tapped += (_, _) =>
                {
                    selected = at;
                    Rebuild();
                    Focus(input);
                };
                row.DoubleTapped += (_, args) =>
                {
                    args.Handled = true;
                    selected = at;
                    renamingId = id;
                    Rebuild();
                    if (renaming is { } box)
                    {
                        Focus(box);
                        box.SelectAll();
                    }
                };
                AttachDrag(row, at, groups.Count, (from, to) =>
                {
                    model.Move(id, to - from);
                    selected = to;
                    Rebuild();
                    Focus(input);
                });
                AutomationProperties.SetName(row, T("{0}，{1} 条", name, count));
                list.Children.Add(row);
            }
        }

        input.KeyDown += (_, args) =>
        {
            var groups = model.Groups();
            switch (args.Key)
            {
                case VirtualKey.Up when groups.Count > 0:
                    args.Handled = true;
                    selected = (selected - 1 + groups.Count) % groups.Count;
                    Rebuild();
                    break;
                case VirtualKey.Down when groups.Count > 0:
                    args.Handled = true;
                    selected = (selected + 1) % groups.Count;
                    Rebuild();
                    break;
                case VirtualKey.Enter when input.Text.Trim().Length == 0 && groups.Count > 0:
                    args.Handled = true;
                    renamingId = groups[selected].Id;
                    Rebuild();
                    if (renaming is { } box)
                    {
                        Focus(box);
                        box.SelectAll();
                    }

                    break;
                case VirtualKey.Enter:
                    args.Handled = true;
                    if (model.Create(input.Text) is { } problem)
                    {
                        error.Text = problem;
                        error.Visibility = Visibility.Visible;
                        break;
                    }

                    input.Text = string.Empty;
                    selected = model.Groups().Count - 1;
                    Rebuild();
                    break;
                case VirtualKey.Delete or VirtualKey.Back when IsDown(VirtualKey.Control) && input.Text.Length == 0 && groups.Count > 0:
                    args.Handled = true;
                    model.Delete(groups[selected].Id, groups[selected].Name);
                    Rebuild();
                    break;
            }
        };
        input.TextChanged += (_, _) => error.Visibility = Visibility.Collapsed;

        var inputRow = new Grid { ColumnSpacing = 8 };
        inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        inputRow.Children.Add(input);
        Grid.SetColumn(counter, 1);
        inputRow.Children.Add(counter);
        var keys = KeyHints((T("选择"), "↑↓"), (T("改名"), "Enter"), (T("删除"), "Ctrl+Delete"));
        keys.Children.Add(new TextBlock { Text = T("· 拖动排序"), FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        Rebuild();
        Open(T("管理收藏夹"), new FrameworkElement[] { scroll, inputRow, error, keys }, () => true, () => true, hint: null, singleLine: null,
            saveText: T("完成"), cancel: false);
        _keys = args =>
        {
            // 对话框开着时 Ctrl+Z 撤销删掉的收藏夹（mac）。
            if (args.Key == VirtualKey.Z && IsDown(VirtualKey.Control) && input.Text.Length == 0 && renaming is null)
            {
                args.Handled = true;
                model.Undo();
                Rebuild();
            }
        };
        Focus(input);
    }

    /// <summary>拖动一行排序：跟手（不动画），松手按落点换位置。</summary>
    private static void AttachDrag(Grid row, int index, int count, Action<int, int> moved)
    {
        double? start = null;
        row.PointerPressed += (_, args) =>
        {
            if (args.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
            {
                start = args.GetCurrentPoint(row.Parent as UIElement).Position.Y;
            }
        };
        row.PointerMoved += (_, args) =>
        {
            if (start is not { } origin || !args.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
            {
                return;
            }

            var delta = args.GetCurrentPoint(row.Parent as UIElement).Position.Y - origin;
            if (Math.Abs(delta) > 4)
            {
                row.CapturePointer(args.Pointer);
                row.Translation = new System.Numerics.Vector3(0, (float)delta, 0);
                Canvas.SetZIndex(row, 1);
            }
        };
        row.PointerReleased += (_, args) =>
        {
            if (start is not { } origin)
            {
                return;
            }

            start = null;
            var delta = args.GetCurrentPoint(row.Parent as UIElement).Position.Y - origin;
            row.ReleasePointerCaptures();
            row.Translation = default;
            var target = Math.Clamp(index + (int)Math.Round(delta / 28), 0, count - 1);
            if (Math.Abs(delta) > 4 && target != index)
            {
                moved(index, target);
            }
        };
    }

    /// <param name="header">标题那一行要另画的（填空的「填写「称呼」 2/3」）；null = 只是 title 那一行字。</param>
    private void Open(
        string title, IReadOnlyList<FrameworkElement> fields, Func<bool> save, Func<bool> canSave, string? hint, TextBox? singleLine,
        string? saveText = null, bool cancel = true, FrameworkElement? header = null)
    {
        _card.Children.Clear();
        _card.RowDefinitions.Clear();
        _confirmClear = null;
        _save = save;
        _canSave = canSave;
        var rows = new List<FrameworkElement>
        {
            header ?? new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold },
        };
        rows.AddRange(fields);
        if (singleLine is null && cancel)
        {
            var hints = KeyHints((T("保存"), "Ctrl+Enter"));
            if (hint is not null)
            {
                hints.Children.Add(new TextBlock
                {
                    Text = "· " + hint,
                    FontSize = 11,
                    Foreground = Theme.SecondaryText(),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 560,
                });
            }

            rows.Add(hints);
        }

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        if (cancel)
        {
            var cancelButton = new Button { Content = T("取消"), IsTabStop = false };
            cancelButton.Click += (_, _) => Close();
            buttons.Children.Add(cancelButton);
        }

        _saveButton = new Button
        {
            Content = saveText ?? T("保存"),
            Style = Theme.Style("AccentButtonStyle"),
            IsTabStop = false,
        };
        _saveButton.Click += (_, _) => Save();
        buttons.Children.Add(_saveButton);
        rows.Add(buttons);
        for (var index = 0; index < rows.Count; index++)
        {
            _card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SetRow(rows[index], index);
            _card.Children.Add(rows[index]);
        }

        if (singleLine is not null)
        {
            singleLine.KeyDown += (_, args) =>
            {
                if (args.Key == VirtualKey.Enter)
                {
                    args.Handled = true;
                    Save();
                }
            };
        }

        RefreshSave();
        Visibility = Visibility.Visible;
        // 列表从搜索栏下沿往下落 8；卡片样式贴着顶栏往上长，从下面升 8（mac DialogOverlay offset(y: above == nil ? -8 : 8)）
        Motion.Entrance(_card, MotionCurve.Settle, rise: _cards ? 8 : -8);
    }

    private void RefreshSave()
    {
        if (_saveButton is not null)
        {
            var ok = _canSave?.Invoke() != false;
            _saveButton.IsEnabled = ok;
            _saveButton.Opacity = ok ? 1 : 0.35;
        }
    }

    private void Save()
    {
        if (_canSave?.Invoke() == false || _save is not { } save)
        {
            return;
        }

        if (save())
        {
            Close();
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        _keys?.Invoke(args);
        if (args.Handled)
        {
            return;
        }

        if (args.Key == VirtualKey.Escape)
        {
            args.Handled = true;
            Close();
        }
        else if (args.Key == VirtualKey.Enter && IsDown(VirtualKey.Control))
        {
            args.Handled = true;
            Save();
        }
    }

    private static TextBox Input(string placeholder, string text)
    {
        var box = new TextBox { PlaceholderText = placeholder, Text = text, FontSize = 14, IsSpellCheckEnabled = false };
        StyleInput(box);
        return box;
    }

    /// <summary>焦点环品牌粉（mac）：只有拿着焦点的那个画粉色边，别的是发丝线。</summary>
    private static void StyleInput(TextBox box)
    {
        var accent = new SolidColorBrush(Theme.AccentColor);
        box.Resources["TextControlBorderBrushFocused"] = accent;
        box.Resources["TextControlElevationBorderFocusedBrush"] = accent;
        box.SelectionHighlightColor = new SolidColorBrush(Color.FromArgb(102, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B));
    }

    private static TextBlock Counter(TextBox box)
    {
        var counter = new TextBlock
        {
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        box.TextChanged += (_, _) =>
        {
            var full = box.Text.Length >= ClipGroups.MaxNameLength;
            counter.Text = $"{box.Text.Length}/{ClipGroups.MaxNameLength}";
            counter.Visibility = full ? Visibility.Visible : Visibility.Collapsed;
        };
        return counter;
    }

    private static TextBlock ErrorText() => new()
    {
        FontSize = 11,
        Foreground = new SolidColorBrush(Theme.Value(0xFF3B30, 0xFF453A)),
        Visibility = Visibility.Collapsed,
    };

    /// <summary>提示那一行里隔开两段的「·」（mac 的 tertiary 色）。</summary>
    private static TextBlock Dot() => new() { Text = "·", FontSize = 11, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>提示那一行里的一段说明（11、secondary）。</summary>
    private static TextBlock HintText(string text) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = Theme.SecondaryText(),
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
        MaxWidth = 560,
    };

    private static StackPanel KeyHints(params (string Verb, string Key)[] hints)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var (verb, key) in hints)
        {
            var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            pair.Children.Add(new TextBlock { Text = verb, FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
            var cap = KeyCap.Create(key);
            cap.VerticalAlignment = VerticalAlignment.Center;
            pair.Children.Add(cap);
            row.Children.Add(pair);
        }

        return row;
    }

    private static void Focus(Control control)
    {
        if (!control.Focus(FocusState.Programmatic))
        {
            control.Loaded += (_, _) => control.Focus(FocusState.Programmatic);
        }
    }

    private static bool IsDown(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
}

/// <summary>管理收藏夹对话框要的操作（面板实现，写库、刷新列表、底栏提示）。返回 string 的是「不能用的原因」，null = 成了。</summary>
internal sealed record ClipGroupsModel(
    Func<IReadOnlyList<(string Id, string Name, int Count)>> Groups,
    Func<string, string?> Create,
    Func<string, string, string?> Rename,
    Action<string, string> Delete,
    Action<string, int> Move,
    Action Undo);
