// 剪贴板面板里的对话框（照 mac Clipboard/Dialogs.swift、mac-whisker-clipboard「浮起的东西」）：备注、编辑内容 / 新建片段、关键词、填空、
// 新建收藏夹、管理收藏夹（那张列表在 ClipGroupList.cs）、清空普通历史的确认。画在面板里，从搜索线下沿落下，不开系统对话框窗口：
// 宽 708、圆角 card、和动作菜单同一档的毛玻璃 + 阴影，只压暗列表区；关掉时淡出。标题 13 semibold、提示 11，键位提示和底栏一个写法
// （动词 + 键帽，只提示不能点），保存是主按钮（不能保存时置灰）。
// 键盘：Esc / Ctrl+W 关掉、Ctrl+Enter 保存（单行的 Enter 也保存）；关掉后焦点回到搜索框。
// 写了还没存的字时（HasDraft，PLAN-v76 R515）点压暗层不关、点面板外面面板不收，Esc / 取消照旧放弃。
// 清空普通历史的确认卡（PLAN-v29 C2）没有输入框：焦点留在搜索框，Enter / Esc / Ctrl+W 由面板接（IsConfirmingClear）。
using KittyTools.Core;
using KittyTools.Ui;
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

    /// <summary>浮起来的那一块（阴影 + 卡）：一起落下来。</summary>
    private readonly Grid _float = new();
    private readonly FloatingShadow _shadow = new();
    private readonly StackPanel _card;
    private bool _open;

    /// <summary>列表样式压暗整个列表区的那一层（黑 0.2）；卡片样式的在面板那边，压着下面那排卡。</summary>
    private readonly Border _dim = new() { Background = Dim(), IsHitTestVisible = false };

    /// <summary>保存：返回 false = 留着对话框（比如名字不能用，原因已经显示出来）。</summary>
    private Func<bool>? _save;
    private Func<bool>? _canSave;
    private Button? _saveButton;

    /// <summary>管理收藏夹开着时的那张列表。</summary>
    private ClipGroupList? _groupList;

    private Func<bool>? _undoGroup;

    /// <summary>开着的这张卡里的字和刚打开时不一样（备注、编辑内容、新建片段、关键词、填空；新建 / 管理收藏夹、清空确认不算，mac tracksDraft）。</summary>
    private Func<bool>? _hasDraft;

    /// <summary>有没存的字：写到一半去别处点一下，字不该丢（mac model.hasDraft）。</summary>
    public bool HasDraft => IsOpen && _hasDraft?.Invoke() == true;

    /// <summary>
    /// 管理收藏夹开着时的 Ctrl+Z：撤销删掉的收藏夹（mac：能撤就撤，不看输入框里有没有字、焦点在不在里面），在输入框自己撤打的字之前接走，
    /// 所以由面板最先问；正在改名时归改名的框。返回 false = 没有可撤的，照常交给输入框。
    /// </summary>
    public bool TryUndoGroup() => IsOpen && _undoGroup?.Invoke() == true;

    /// <summary>压暗层上能点的那一块（列表样式）。</summary>
    private readonly Button _scrim;

    public ClipDialogHost()
    {
        Visibility = Visibility.Collapsed;
        // 一行一行隔 10；收起着的那一行（报错、关键词的提醒）不占地方，所以是 StackPanel 不是 Grid
        _card = new StackPanel
        {
            Margin = new Thickness(6),
            Padding = new Thickness(14),
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Top,
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            BorderThickness = new Thickness(1),
        };
        _float.Children.Add(_shadow);
        _float.Children.Add(_card);
        _scrim = Scrim();
        Children.Add(_dim);
        Children.Add(_scrim);
        Children.Add(_float);
        // 卡的内容变高变矮（名字报错那一行出来、多一行关键词）：告诉面板重量一次（卡片样式的面板照它往上长，mac onCardHeight 一直量）
        _card.SizeChanged += (_, _) =>
        {
            _shadow.Follow(_card);
            if (IsOpen)
            {
                CardResized?.Invoke();
            }
        };
        SizeChanged += (_, _) => _shadow.Follow(_card);
        AddHandler(KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: false);
        GotFocus += (_, e) => _focused = e.OriginalSource as Control;
    }

    /// <summary>卡里最后拿着焦点的那个。</summary>
    private Control? _focused;

    /// <summary>面板收起过又呼出、卡还开着（写着没存的字）：焦点回到刚才那个框；正在卡里的不动。</summary>
    public void TakeFocus()
    {
        if (_focused is { FocusState: FocusState.Unfocused } control)
        {
            Focus(control);
        }
    }

    /// <summary>开着（关的时候先算关了：卡 0.10 s 淡出、压暗的那层 settle 淡出，淡完才真的收起，mac DialogOverlay）。</summary>
    public bool IsOpen => _open;

    /// <summary>开着的卡自己的高变了（PLAN-v39）。</summary>
    public event Action? CardResized;

    /// <summary>压暗的那一层（mac black 0.2）；卡片样式里压暗下面那排卡的也用它。</summary>
    internal static SolidColorBrush Dim() => new(Color.FromArgb(51, 0, 0, 0));

    /// <summary>压暗层上撑满的一颗透明按钮：点哪里都是取消（同点菜单外面），读屏走得到、按得了（mac 压暗层就是一颗「关闭对话框」的按钮）。</summary>
    internal Button Scrim()
    {
        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            BorderThickness = new Thickness(0),
            IsTabStop = false,
        };
        SettingsUi.Plain(button);
        AutomationProperties.SetName(button, T("关闭对话框"));
        button.Click += (_, _) =>
        {
            if (HasDraft)
            {
                SystemSound.Beep();
            }
            else
            {
                Close();
            }
        };
        return button;
    }

    /// <summary>收藏夹在别处变了（底栏「撤销」、同步来的）：管理收藏夹开着就跟着换。</summary>
    public void ReloadGroups() => _groupList?.Reload();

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
        _dim.Visibility = _scrim.Visibility = cards ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>开着的卡自然多高（连四周的 6）：卡片样式的面板往上长这么多。</summary>
    public double CardHeight
    {
        get
        {
            if (!IsOpen)
            {
                return 0;
            }

            _card.Measure(new Windows.Foundation.Size(PanelMetrics.DefaultPanelWidth, double.PositiveInfinity));
            return _card.DesiredSize.Height;
        }
    }

    public event Action? Closed;

    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        Reset();
        IsHitTestVisible = false;
        if (_cards)
        {
            // 面板马上缩回去，没地方淡出了
            Collapse();
        }
        else
        {
            Motion.Fade(_float, 0f, MotionCurves.FadeOutSeconds);
            Motion.FadeTo(_dim, 0f, MotionCurve.Settle, Collapse);
        }

        Closed?.Invoke();
    }

    private void Collapse()
    {
        if (_open)
        {
            return;
        }

        Visibility = Visibility.Collapsed;
        _card.Children.Clear();
    }

    private void Reset()
    {
        _save = null;
        _canSave = null;
        _saveButton = null;
        _confirmClear = null;
        _groupList = null;
        _undoGroup = null;
        _hasDraft = null;
        _focused = null;
    }

    /// <summary>OpenForm 之后叫：这几个框里的字和现在比，变了就是有没存的字。</summary>
    private void TrackDraft(params TextBox[] boxes)
    {
        var initial = boxes.Select(box => box.Text).ToArray();
        _hasDraft = () => boxes.Where((box, index) => ClipEdit.IsChanged(box.Text, initial[index])).Any();
    }

    /// <summary>备注：单行，Enter 保存、Esc 取消、空着保存 = 清除。</summary>
    public void ShowNote(string? note, Action<string?> save)
    {
        var box = Input(T("给这条起个名字，搜索时能搜到"), note ?? string.Empty);
        OpenForm(Title(T("备注")), new FrameworkElement[] { InputBox.Wrap(box) }, () =>
        {
            save(string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim());
            return true;
        }, singleLine: box);
        TrackDraft(box);
        Focus(box);
    }

    /// <summary>
    /// 编辑内容：正文 200 高；去掉空白为空、或和原文一样时「保存」置灰、Ctrl+Enter 不生效（mac canSave）。提示只说和这条有关的（note，没有就只有键位）。
    /// </summary>
    public void ShowEdit(string initial, string? note, Action<string> save)
    {
        var body = TextArea(initial);
        body.TextChanged += (_, _) => RefreshSave();
        OpenForm(Title(T("编辑内容")), new[] { InputBox.Wrap(body), Hints(KeyHint(T("保存"), "Ctrl+Enter"), note) }, () =>
        {
            save(ClipEdit.Text(body.Text, initial));
            return true;
        }, () => ClipEdit.CanSave(body.Text, initial));
        TrackDraft(body);
        Focus(body);
        body.SelectionStart = body.Text.Length;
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
        var title = Title(string.Empty);
        var counter = Caption(string.Empty, Theme.SecondaryText());
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(counter, FontNumeralAlignment.Tabular);
        counter.Visibility = names.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(title);
        SetColumn(counter, 1);
        header.Children.Add(counter);
        var hints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = HintSpacing };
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
            hints.Children.Add(KeyHint(Verb(), "Enter"));
            if (step > 0)
            {
                hints.Children.Add(Dot());
                hints.Children.Add(KeyHint(T("上一个"), "Shift+Tab"));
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
        OpenForm(header, new FrameworkElement[] { InputBox.Wrap(box), hints }, Advance, singleLine: box, verb: Verb());
        // 填空从空的开始：哪一格填了字都算
        _hasDraft = () => box.Text.Length > 0 || values.Values.Any(value => value.Length > 0);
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
        var hints = Hints(KeyHint(T("保存"), "Enter"), T("打完最后一个字就展开；空着保存就是不要关键词"));
        OpenForm(Title(T("关键词")), new[] { InputBox.Wrap(box), lines, hints }, () =>
        {
            save(SnippetKeyword.Normalized(box.Text));
            return true;
        }, () => check().Problem is null, singleLine: box);
        TrackDraft(box);
        Focus(box);
    }

    /// <summary>
    /// 新建片段（PLAN-v26 C4 多一行关键词）：名称（可选，存成备注）+ 关键词（可选）+ 正文；焦点先在名称框，名称、关键词框里 Enter / Tab 跳到下一格。
    /// asksKeyword：打关键词展开片段开着才问关键词（PLAN-v40 R205，同 mac keywordsOn：关键词只在它那里有用）。
    /// </summary>
    public void ShowNewSnippet(IReadOnlyList<SnippetKeyword.Other> others, string note, bool asksKeyword, Action<string?, string?, string> save)
    {
        var name = Input(T("名称（可选，用于搜索）"), string.Empty);
        var (keyword, lines, check) = KeywordField(null, others, T("关键词（可选，如 ;mail：在任何程序里打出它就换成这段）"));
        var body = TextArea(string.Empty);
        foreach (var (field, next) in asksKeyword ? new (TextBox, TextBox)[] { (name, keyword), (keyword, body) } : new (TextBox, TextBox)[] { (name, body) })
        {
            field.KeyDown += (_, args) =>
            {
                if (args.Key == VirtualKey.Enter && !IsDown(VirtualKey.Control))
                {
                    args.Handled = true;
                    Focus(next);
                }
            };
        }

        keyword.TextChanged += (_, _) => RefreshSave();
        body.TextChanged += (_, _) => RefreshSave();
        var rows = new List<FrameworkElement> { InputBox.Wrap(name) };
        if (asksKeyword)
        {
            rows.Add(InputBox.Wrap(keyword));
            rows.Add(lines);
        }

        rows.Add(InputBox.Wrap(body));
        rows.Add(Hints(KeyHint(T("保存"), "Ctrl+Enter"), note));
        OpenForm(Title(T("新建片段")), rows, () =>
        {
            save(name.Text, asksKeyword ? SnippetKeyword.Normalized(keyword.Text) : null, ClipEdit.Text(body.Text, string.Empty));
            return true;
        }, () => ClipEdit.CanSave(body.Text, string.Empty) && (!asksKeyword || check().Problem is null));
        TrackDraft(name, keyword, body);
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
        var problem = Caption(string.Empty, ErrorInk());
        var warnings = Caption(string.Empty, Theme.Caution());
        var lines = new StackPanel { Spacing = 10, Children = { problem, warnings } };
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

    /// <summary>清空普通历史的确认卡开着（PLAN-v29 C2）：卡里没有输入框、焦点留在面板的搜索框，Enter / Esc / Ctrl+W 由面板接。</summary>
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
        // 悬停、按下时系统会把字换回普通的颜色：一直是危险色（mac Style.danger）
        var danger = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
        var confirm = new Button { Content = T("清空"), IsTabStop = false, Foreground = danger };
        confirm.Resources["ButtonForegroundPointerOver"] = danger;
        confirm.Resources["ButtonForegroundPressed"] = danger;
        confirm.Click += (_, _) => ConfirmClear();
        Present(
            Title(T("清空所有普通历史？")),
            new[] { Hints(KeyHint(T("清空"), "Enter", danger: true), T("{0} 条会删掉，收藏和片段保留；清空后不能撤销", count)) },
            new[] { CancelButton(), confirm });
        _confirmClear = clear;
    }

    /// <summary>新建收藏夹：名字去空白、不重名、最多 24 字；「创建」一直能点，名字不能用时原因写在输入框下面（mac）。</summary>
    public void ShowNewGroup(Func<string, string?> create)
    {
        var box = Input(T("收藏夹名称"), string.Empty);
        var error = ErrorLine();
        OpenForm(Title(T("新建收藏夹")), new[] { WithNameLimit(box, InputBox.Wrap(box)), error }, () =>
        {
            var problem = create(box.Text);
            SetError(error, problem);
            return problem is null;
        }, singleLine: box, verb: T("创建"));
        Focus(box);
    }

    /// <summary>
    /// 管理收藏夹（mac ManageGroupsDialog）：上面键盘列表（ClipGroupList），下面「新建收藏夹」输入框，最后一行左边是键位提示、右边「完成」。
    /// 焦点一直在输入框：↑↓ 移动选中；输入框空着时 Enter 就地改名、Ctrl+Delete 删除（有字时 Enter 新建）、Ctrl+Z 撤销删掉的收藏夹。
    /// </summary>
    public void ShowManageGroups(ClipGroupsModel model)
    {
        var input = Input(T("新建收藏夹"), string.Empty);
        var error = ErrorLine();
        var list = new ClipGroupList(model, text => SetError(error, text), () => Focus(input), animatesHeight: !_cards);
        input.KeyDown += (_, args) =>
        {
            switch (args.Key)
            {
                case VirtualKey.Up:
                    args.Handled = true;
                    list.MoveSelection(-1);
                    break;
                case VirtualKey.Down:
                    args.Handled = true;
                    list.MoveSelection(1);
                    break;
                case VirtualKey.Enter when input.Text.Trim().Length == 0:
                    args.Handled = true;
                    list.StartRename();
                    break;
                case VirtualKey.Enter:
                    args.Handled = true;
                    if (list.Create(input.Text))
                    {
                        input.Text = string.Empty;
                    }

                    break;
                case VirtualKey.Delete or VirtualKey.Back when IsDown(VirtualKey.Control) && input.Text.Length == 0:
                    args.Handled = true;
                    list.DeleteSelected();
                    break;
            }
        };
        var hints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = HintSpacing, VerticalAlignment = VerticalAlignment.Center };
        hints.Children.Add(KeyHint(T("选择"), "↑↓"));
        hints.Children.Add(KeyHint(T("改名"), "Enter"));
        hints.Children.Add(KeyHint(T("删除"), "Ctrl+Delete"));
        hints.Children.Add(Dot());
        hints.Children.Add(Caption(T("拖动排序"), Theme.SecondaryText()));
        var done = new Button { Content = T("完成"), Style = Theme.Style("AccentButtonStyle"), IsTabStop = false };
        done.Click += (_, _) => Close();
        Present(Title(T("管理收藏夹")), new[] { list, WithNameLimit(input, InputBox.Wrap(input)), error }, new[] { done }, beside: hints);
        _groupList = list;
        _undoGroup = () =>
        {
            if (list.IsRenaming || !model.CanUndo())
            {
                return false;
            }

            list.Undo();
            return true;
        };
        Focus(input);
    }

    // ---- 摆一张卡

    /// <summary>有「取消」和主按钮的那些。save 返回 false = 留着对话框；canSave 没给 = 一直能按；singleLine 里 Enter 也保存；verb 没给 = 「保存」。</summary>
    private void OpenForm(
        FrameworkElement title, IReadOnlyList<FrameworkElement> rows, Func<bool> save, Func<bool>? canSave = null, TextBox? singleLine = null, string? verb = null)
    {
        var confirm = new Button { Content = verb ?? T("保存"), Style = Theme.Style("AccentButtonStyle"), IsTabStop = false };
        confirm.Click += (_, _) => Save();
        Present(title, rows, new[] { CancelButton(), confirm });
        _save = save;
        _canSave = canSave;
        _saveButton = confirm;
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
    }

    private Button CancelButton()
    {
        var cancel = new Button { Content = T("取消"), IsTabStop = false };
        cancel.Click += (_, _) => Close();
        return cancel;
    }

    /// <summary>换上一张卡、落下来：标题、中间几行、最后一行（右边是按钮，左边能放一段提示 beside）。</summary>
    private void Present(FrameworkElement title, IReadOnlyList<FrameworkElement> rows, IReadOnlyList<Button> buttons, FrameworkElement? beside = null)
    {
        Reset();
        _card.Children.Clear();
        _card.Children.Add(title);
        foreach (var row in rows)
        {
            _card.Children.Add(row);
        }

        var last = new Grid { ColumnSpacing = HintSpacing };
        last.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        last.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (beside is not null)
        {
            last.Children.Add(beside);
        }

        var trailing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var button in buttons)
        {
            // 都是胶囊：高 24、左右 11、按下缩到 0.97（mac BrandButtonStyle，旁边的「取消」一样高）
            button.Height = 24;
            button.MinHeight = 0;
            button.Padding = new Thickness(11, 0, 11, 0);
            button.CornerRadius = new CornerRadius(12);
            Motion.PressScale(button);
            trailing.Children.Add(button);
        }

        SetColumn(trailing, 1);
        last.Children.Add(trailing);
        _card.Children.Add(last);

        // 底和描边每次按当时的深浅色重设（同动作菜单）
        _card.Background = ClipPalette.Surface();
        _card.BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));
        _open = true;
        IsHitTestVisible = true;
        Visibility = Visibility.Visible;
        _shadow.Follow(_card);
        // 压暗和卡都沿 settle 淡入；卡另从搜索线下沿落 8，卡片样式贴着顶栏往上长、从下面升 8（mac DialogOverlay offset(y: above == nil ? -8 : 8)，settle）
        Motion.FadeUp(_dim, MotionCurve.Settle);
        Motion.FadeUp(_float, MotionCurve.Settle);
        Motion.SlideFrom(_float, 0, _cards ? 8 : -8, MotionCurve.Settle);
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

    internal void Save()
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
        // Ctrl+W 先关最上面的对话框，面板留着（mac ⌘W）
        if (args.Key == VirtualKey.Escape || (args.Key == VirtualKey.W && IsDown(VirtualKey.Control)))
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

    // ---- 卡里的零件

    private static TextBox Input(string placeholder, string text) => new()
    {
        PlaceholderText = placeholder,
        Text = text,
        FontSize = 14,
        Padding = new Thickness(8, 5, 8, 6),
        IsSpellCheckEnabled = false,
    };

    /// <summary>多行正文：字 200 高 + 上下各 6，左右的 8 在字上，滚动条贴着框的右边（mac SourceTextView horizontalInset）。</summary>
    private static TextBox TextArea(string text)
    {
        var body = new TextBox
        {
            // 先说收换行再放字：单行的框只留第一行
            AcceptsReturn = true,
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Height = 212,
            FontSize = 14,
            Padding = new Thickness(8, 6, 8, 6),
            IsSpellCheckEnabled = false,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(body, ScrollBarVisibility.Auto);
        return body;
    }

    /// <summary>
    /// 收藏夹名字的输入框（mac GroupNameField）：最多 24 字，多的打不进去，满了右边写「24/24」。field 是 box 摆进布局的那一层。
    /// </summary>
    internal static FrameworkElement WithNameLimit(TextBox box, FrameworkElement field)
    {
        box.MaxLength = ClipGroups.MaxNameLength;
        var counter = Caption($"{ClipGroups.MaxNameLength}/{ClipGroups.MaxNameLength}", Theme.SecondaryText());
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(counter, FontNumeralAlignment.Tabular);
        AutomationProperties.SetName(counter, T("已到 {0} 字上限", ClipGroups.MaxNameLength));
        counter.Margin = new Thickness(6, 0, 0, 0);
        void Show() => counter.Visibility = box.Text.Length >= ClipGroups.MaxNameLength ? Visibility.Visible : Visibility.Collapsed;
        box.TextChanged += (_, _) => Show();
        Show();
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(field);
        SetColumn(counter, 1);
        row.Children.Add(counter);
        return row;
    }

    private static TextBlock Title(string text) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.SemiBold,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static TextBlock Caption(string text, Brush ink) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = ink,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>报错的红（mac systemRed，不是危险色）。</summary>
    private static SolidColorBrush ErrorInk() => new(Theme.Value(0xFF3B30, 0xFF453A));

    private static TextBlock ErrorLine()
    {
        var line = Caption(string.Empty, ErrorInk());
        line.Visibility = Visibility.Collapsed;
        // 和上一行之间的 10 算在它自己的高里：长出来、收回去时一起动，不先跳 10
        line.Margin = new Thickness(0, -ErrorGap, 0, 0);
        line.Padding = new Thickness(0, ErrorGap, 0, 0);
        return line;
    }

    /// <summary>卡里行和行之间（_card.Spacing）。</summary>
    private const double ErrorGap = 10;

    /// <summary>输入框下面的报错：冒出来时那一行长到一行高、淡入，卡跟着长高；null = 淡出、收回去（mac .animation(pop, value: error)）。</summary>
    private void SetError(TextBlock line, string? text)
    {
        // Tag = 正露着（淡出的那一会儿已经不算）
        var shown = line.Tag is true;
        line.Tag = text is not null;
        if (text is not null)
        {
            line.Text = text;
            line.Visibility = Visibility.Visible;
            if (shown)
            {
                return;
            }

            Motion.FadeUp(line, MotionCurve.Pop);
            // 卡片样式的面板跟着卡变高，逐帧改窗口大小会抖：那边一步到位
            if (!_cards)
            {
                line.Height = double.NaN;
                line.Measure(new Windows.Foundation.Size(PanelMetrics.DefaultPanelWidth, double.PositiveInfinity));
                Motion.HeightFrom(line, 0, line.DesiredSize.Height + ErrorGap, MotionCurve.Pop);
            }

            return;
        }

        if (!shown)
        {
            return;
        }

        void Collapse()
        {
            if (line.Tag is false)
            {
                line.Visibility = Visibility.Collapsed;
                line.Height = double.NaN;
            }
        }

        if (_cards)
        {
            Collapse();
            return;
        }

        Motion.HeightFrom(line, line.ActualHeight, 0, MotionCurve.Pop, keep: true);
        Motion.FadeTo(line, 0f, MotionCurve.Pop, Collapse);
    }

    /// <summary>提示那一行里几样东西之间（mac HStack spacing 12）。</summary>
    private const double HintSpacing = 12;

    /// <summary>提示那一行：键位、「·」、一段说明（长了在自己那一列里折行，第一行和键帽对齐）；没有说明就只有键位。</summary>
    private static FrameworkElement Hints(FrameworkElement keys, string? note)
    {
        if (note is null)
        {
            return keys;
        }

        var row = new Grid { ColumnSpacing = HintSpacing };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        keys.VerticalAlignment = VerticalAlignment.Top;
        row.Children.Add(keys);
        var text = Caption(note, Theme.SecondaryText());
        var dot = Dot();
        foreach (var (block, column) in new[] { (dot, 1), (text, 2) })
        {
            // 键帽高 18、11 号的字一行 15：往下让 1.5，第一行对齐
            block.VerticalAlignment = VerticalAlignment.Top;
            block.Margin = new Thickness(0, 1.5, 0, 0);
            SetColumn(block, column);
            row.Children.Add(block);
        }

        return row;
    }

    /// <summary>提示里隔开两段的「·」（mac tertiary）。</summary>
    private static TextBlock Dot() => Caption("·", Theme.TertiaryText());

    /// <summary>一个键位提示：动词 + 键帽，隔 6（mac KeyHint）；危险的那个（清空）键帽实心危险色。</summary>
    private static StackPanel KeyHint(string verb, string key, bool danger = false)
    {
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        pair.Children.Add(Caption(verb, Theme.SecondaryText()));
        pair.Children.Add(KeyCap.Create(key, danger: danger));
        return pair;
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
