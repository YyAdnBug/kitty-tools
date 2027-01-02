// 一条打开着的便签（PLAN-v13 第 5 批，照 mac Notes/NoteSheet.swift + NoteSheetModel.swift）：纸色的一张，顶上一条色条，头部是纸色圆点
// （点了换颜色）、标题、任务、固定、「⋯」（操作菜单，同 Ctrl+K）、关闭；正文是 NoteEditor；底下一行小字（改于 · 字数）。
// **全部便签窗口的右栏 / 便签墙上的编辑卡、屏幕边缘那叠里打开的、浮动便签画的都是它**，外面那层只管怎么摆、怎么关、浮不浮（Host 回调）。
// 纸上的字一律用这条便签的墨色，不用强调色（纸色是内容的颜色）。
// 便签里的按键固定（PLAN-v13 §3.3）：Ctrl+K 操作、Ctrl+P 固定、Ctrl+T 任务、Ctrl+F 查找、Ctrl+Shift+A 归档、Ctrl+Shift+Delete 删除、
// Ctrl+. 换下一种纸色、Ctrl+, 便签设置、Esc / Ctrl+W 关。
// 写标题、正文按这一份记着的编号落，不按「现在开着哪条」：换一条的那一下旧的输入框晚到的那次得落回它自己那条（同 mac）。
// **它自己带着的那张标签**（R108，mac NoteSheet.tab；只在屏幕边缘那叠里打开的、浮动便签上，SetTab）：朝屏幕里面的那一侧一条和标签等宽的竖条，
// 底 = 纸上叠 16% 的色条色（NotePaper.TabFill），竖排的标题（同标签列的排法），和纸之间一道墨 14% 的竖线；点它 = 关掉（那叠里回到那一列，
// 浮着的收回边缘），按着拖 = 把手（Host.TabPressed：那叠里拖出来浮到屏幕上，浮着时挪窗口）。有这张标签时顶上的色条不画（同 mac：颜色靠标签读）。
// 两种长相（2026-12-11 样式对齐 mac）：那叠里打开的、浮动便签带头部（mac NoteSheet：高 36、左 14 右 6，12 的纸色圆点、14 半粗的标题、
// 四个 24 × 24 的墨色图标钮，停着垫墨 10% 的底；正文和底下小字左右 14，小字那行高 26）；全部便签窗口的右栏和编辑卡没有头部
// （Host.Chrome = false，mac NotesWindowView 的 NoteEditor：顶上 3 的色条、20 半粗的标题框左右 20 上 14、正文左右 20、小字那行高 28；
// 操作在窗口的工具栏上）。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;
using Windows.UI;

namespace KittyTools;

internal sealed class NoteSheetView
{
    private readonly Border _paper;
    private readonly Border _strip;
    private readonly Grid _layout;
    private readonly Grid _frame;
    private readonly NoteSheetTab _tab;
    private readonly Border _tabRule;
    private TabSide _tabSide;
    private NoteDeckMetrics _tabMetrics = new(1);
    private string? _tabDrawn;
    private readonly Button _dot;
    private readonly TextBox _title;
    private readonly Button _task;
    private readonly Button _pin;
    private readonly Button _more;
    private readonly Button _close;
    private readonly TextBlock _footnote;
    private readonly FontIcon _warning;

    /// <summary>刚才那次输入会超过一条便签的上限、没记进去：底下那行小字换成警告，再改一个字就收。</summary>
    private bool _overLimit;

    /// <summary>头部图标钮停着 / 按着时垫的底（墨 10% / 16%）、上面的字色：每扇便签一份，换纸色时改颜色（模板里认的是这几个画刷本身）。</summary>
    private readonly SolidColorBrush _hoverFill = new(Colors.Transparent);

    /// <summary>实心的图钉（mac pin.fill）：头部的固定钮固定着时用。</summary>
    private const string PinFilled = "\uE841";
    private readonly SolidColorBrush _pressFill = new(Colors.Transparent);
    private readonly SolidColorBrush _inkBrush = new(Colors.Black);
    private bool _settingTitle;
    private string? _id;

    /// <summary>外面那层：关（参数 = 用键盘关的：Esc、Ctrl+W；关闭钮、归档、删除之后是 false——那叠里键盘关连那一列一起收、别的回到那一列）、
    /// 浮出去 / 收回来、这一份浮着吗、有没有屏幕边缘那叠可回。</summary>
    public sealed class Host
    {
        public Action<bool> Close { get; init; } = _ => { };

        public Action? ToggleFloating { get; init; }

        public Func<bool> IsFloating { get; init; } = () => false;

        public bool ShowsClose { get; init; } = true;

        /// <summary>带不带头部那一排（圆点、任务、固定、⋯、关闭）：那叠里打开的、浮动便签带；全部便签窗口的右栏和编辑卡不带
        /// （mac 那里是 NoteEditor：只有色条、标题、正文、小字，操作在窗口的工具栏上）。</summary>
        public bool Chrome { get; init; } = true;

        /// <summary>按住头部空白处拖（浮动便签挪窗口、那叠里拖出来）。</summary>
        public Action<PointerRoutedEventArgs>? GripPressed { get; init; }

        /// <summary>按下它带着的那张标签（左键）：没挪开就松手 = 关掉 / 收回，按着拖 = 把手。怎么认由外面那层定。</summary>
        public Action<PointerRoutedEventArgs>? TabPressed { get; init; }

        /// <summary>那张标签读屏念什么（同头部的关闭钮：那叠里「关闭便签」，浮着时「收回边缘」/「取消浮动」）。</summary>
        public Func<string> TabName { get; init; } = () => T("关闭便签");
    }

    /// <summary>它带着的那张标签在哪一侧：没有（全部便签窗口）/ 左边（那叠在右边缘时，朝屏幕里面）/ 右边。</summary>
    public enum TabSide
    {
        None,
        Leading,
        Trailing,
    }

    private readonly Host _host;

    /// <summary>输入框占位字的颜色：标题框、正文框都换成这张纸的墨 35%（mac NotePlaceholder）。</summary>
    internal static readonly string[] PlaceholderKeys =
    {
        "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver",
        "TextControlPlaceholderForegroundFocused", "TextControlPlaceholderForegroundDisabled",
    };

    private readonly SolidColorBrush _placeholder = new();

    public NoteSheetView(Host host)
    {
        _host = host;
        Editor = new NoteEditor();
        Editor.BodyChanged += (id, body) =>
        {
            _overLimit = false;
            NoteStore.Instance?.SetBody(id, body);
        };
        Editor.CloseRequested += () => _host.Close(true);
        // 打到上限：底下那行小字换成警告（mac NoteFootnote），再改一个字就收
        Editor.Overflowed += () =>
        {
            _overLimit = true;
            ShowFootnote();
            NoteNotices.Announce(_footnote!, NotesWindowRules.OverLimitText);
        };
        Editor.UnsavedChanged += ShowFootnote;

        // 标题、正文、底下小字共用的左右边线：那叠 / 浮动便签 14，全部便签窗口 20（同 mac）
        var margin = host.Chrome ? 14 : 20;
        _strip = new Border { Height = 3, CornerRadius = new CornerRadius(8, 8, 0, 0) };
        _dot = HeaderButton(string.Empty, NotesWindowRules.ColorTitle, ShowColors);
        // 圆点占的地方是 12 宽，它的左边和正文的字同一条线；能点的宽 20，两边多出来的 4 用负的外边距收回去（mac，PLAN-v76 R525）
        _dot.Width = 20;
        _dot.Margin = new Thickness(-4, 0, -4, 0);
        _title = new TextBox
        {
            PlaceholderText = T("标题"),
            FontSize = host.Chrome ? 14 : 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            MinWidth = 40,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SearchLine.MakePlain(_title);
        SearchLine.HideClearButton(_title);
        foreach (var key in PlaceholderKeys)
        {
            _title.Resources[key] = _placeholder;
        }

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_title, T("便签标题"));
        _title.TextChanged += (_, _) =>
        {
            if (!_settingTitle && _id is { } id)
            {
                NoteStore.Instance?.SetTitle(id, _title.Text);
            }
        };
        _title.KeyDown += (_, e) =>
        {
            if (e.Key is VirtualKey.Enter or VirtualKey.Tab or VirtualKey.Down)
            {
                Editor.Focus();
                e.Handled = true;
            }
        };
        _task = HeaderButton(Glyphs.Tasks, NotesWindowRules.TaskHelp, () => Editor.ToggleTask());
        _pin = HeaderButton(Glyphs.Pin, T("固定（Ctrl+P）"), TogglePin);
        _more = HeaderButton(Glyphs.More, T("操作（Ctrl+K）"), ShowActions);
        _close = HeaderButton(Glyphs.Close, T("关闭（Esc）"), () => _host.Close(false));
        _close.Visibility = host.ShowsClose ? Visibility.Visible : Visibility.Collapsed;

        // 头部：高 36、左 14 右 6，钮之间 2；标题的字离圆点 8（mac NoteSheet.header）。不带头部时只剩标题框：左右 20、上 14、下 4
        var header = host.Chrome
            ? new Grid { Height = 36, Padding = new Thickness(margin, 0, 6, 0), ColumnSpacing = 2 }
            : new Grid { Padding = new Thickness(margin, 14, margin, 4) };
        _title.Margin = host.Chrome ? new Thickness(6, 0, 4, 0) : new Thickness(0);
        // 输入框自己不留内边距：标题的字和正文、小字同一条左边线
        _title.Padding = new Thickness(0);
        _title.BorderThickness = new Thickness(0);
        _title.MinHeight = 0;
        if (!host.Chrome)
        {
            foreach (var button in new[] { _dot, _task, _pin, _more, _close })
            {
                button.Visibility = Visibility.Collapsed;
            }
        }

        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var index = 0; index < 4; index++)
        {
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        header.Children.Add(_dot);
        Grid.SetColumn(_title, 1);
        header.Children.Add(_title);
        var column = 2;
        foreach (var button in new[] { _task, _pin, _more, _close })
        {
            Grid.SetColumn(button, column++);
            header.Children.Add(button);
        }

        // 头部空白处当把手（浮动便签挪窗口、那叠里拖出来）
        header.Background = new SolidColorBrush(Colors.Transparent);
        header.PointerPressed += (_, e) =>
        {
            // 只认左键：右键、中键进了系统的挪窗口循环，等不到松开左键，窗口会一直粘在鼠标上（mac 也只有左键拖得动）
            if (ReferenceEquals(e.OriginalSource, header) && e.GetCurrentPoint(header).Properties.IsLeftButtonPressed)
            {
                _host.GripPressed?.Invoke(e);
            }
        };

        _footnote = new TextBlock
        {
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        _warning = new FontIcon
        {
            Glyph = Glyphs.WarningFilled,
            FontSize = 11,
            Foreground = new SolidColorBrush(Theme.Family.For("warning")),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        var footnoteLine = new Grid();
        footnoteLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footnoteLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_footnote, 1);
        footnoteLine.Children.Add(_warning);
        footnoteLine.Children.Add(_footnote);
        // 底下那行小字：那叠 / 浮动便签高 26，全部便签窗口高 28，和正文同一条左边线
        var footnoteBar = new Border { Height = host.Chrome ? 26 : 28, Padding = new Thickness(margin, 0, margin, 0), Child = footnoteLine };
        Editor.SetMargin(margin);
        _layout = new Grid();
        _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _layout.Children.Add(_strip);
        Grid.SetRow(header, 1);
        _layout.Children.Add(header);
        Grid.SetRow(Editor.View, 2);
        _layout.Children.Add(Editor.View);
        Grid.SetRow(footnoteBar, 3);
        _layout.Children.Add(footnoteBar);
        // 读屏把它当一颗按钮，「调用」= 关掉 / 收回（同 mac 的 .isButton + 关掉的动作；R108 审查）
        _tab = new NoteSheetTab { Visibility = Visibility.Collapsed, Invoked = () => _host.Close(false) };
        _tab.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(_tab).Properties.IsLeftButtonPressed)
            {
                _host.TabPressed?.Invoke(e);
                e.Handled = true;
            }
        };
        _tab.SizeChanged += (_, _) => DrawTab();
        _tabRule = new Border { Width = 1, Visibility = Visibility.Collapsed };
        _frame = new Grid { Children = { _tab, _tabRule, _layout } };
        _paper = new Border { CornerRadius = new CornerRadius(8), Child = _frame };
        _paper.KeyDown += OnKeyDown;
        _paper.Unloaded += (_, _) => Detach();
        _paper.Loaded += (_, _) => Attach();
        Attach();
    }

    public FrameworkElement View => _paper;

    /// <summary>全部便签窗口列表的右栏（mac 那里是分栏的右边一整块）：不圆角、不描边，铺满。</summary>
    public void MakeFlush()
    {
        _flush = true;
        _paper.CornerRadius = new CornerRadius(0);
        _strip.CornerRadius = new CornerRadius(0);
        _paper.BorderThickness = new Thickness(0);
    }

    private bool _flush;

    /// <summary>纸里面的那一层（它带着的标签、头部、正文、小字）：那叠里打开的便签出场时动的是它（纸本身不动，见 NoteDeckWindows 文件头）。</summary>
    public FrameworkElement MotionTarget => _frame;

    /// <summary>它带着的那张标签放哪一侧、多宽、字多大（跟那叠的大小档走）。那叠换了边、换了大小档时外面再调一次。</summary>
    public void SetTab(TabSide side, NoteDeckMetrics metrics)
    {
        if (side == _tabSide && metrics == _tabMetrics)
        {
            return;
        }

        _tabSide = side;
        _tabMetrics = metrics;
        _frame.ColumnDefinitions.Clear();
        var shows = side != TabSide.None;
        _tab.Visibility = shows ? Visibility.Visible : Visibility.Collapsed;
        _tabRule.Visibility = _tab.Visibility;
        _strip.Visibility = shows ? Visibility.Collapsed : Visibility.Visible;
        if (shows)
        {
            _tab.Width = metrics.TabWidth;
            var leading = side == TabSide.Leading;
            _frame.ColumnDefinitions.Add(new ColumnDefinition { Width = leading ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
            _frame.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _frame.ColumnDefinitions.Add(new ColumnDefinition { Width = leading ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(_tab, leading ? 0 : 2);
            Grid.SetColumn(_tabRule, 1);
            Grid.SetColumn(_layout, leading ? 2 : 0);
        }
        else
        {
            Grid.SetColumn(_layout, 0);
        }

        _tabDrawn = null;
        DrawTab();
    }

    /// <summary>那张标签的底、竖线、竖排的标题（标题、高、深浅、大小档没变就不重排）。</summary>
    private void DrawTab()
    {
        if (_tabSide == TabSide.None || Note is not { } note)
        {
            return;
        }

        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var contrast = Theme.IsHighContrast;
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        var title = NoteStore.Instance?.Book.SummaryOf(note).Title ?? note.DisplayTitle;
        // 能排多长：上下各让出 14（同 mac 的边距）
        var length = Math.Max(_tab.ActualHeight - 28, 0);
        var key = string.Join('|', title, length, dark, contrast, note.Color, paper.Tone(dark).Ink, _tabMetrics.Scale);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_tab, _host.TabName());
        if (key == _tabDrawn)
        {
            return;
        }

        _tabDrawn = key;
        _tab.Background = new SolidColorBrush(Rgb(paper.TabFill(dark)));
        _tabRule.Background = new SolidColorBrush(Shade(paper.Rule(dark, contrast), tone.Paper));
        if (length <= 0)
        {
            _tab.Children.Clear();
            return;
        }

        var label = NoteDeckUi.Label(title, length, _tabMetrics.FontSize, tone.Ink);
        label.VerticalAlignment = VerticalAlignment.Center;
        _tab.Children.Clear();
        _tab.Children.Add(label);
    }

    public NoteEditor Editor { get; }

    public string? NoteId => _id;

    public Note? Note => _id is { } id ? NoteStore.Instance?.Book.Find(id) : null;

    private bool _attached;

    private void Attach()
    {
        if (_attached)
        {
            return;
        }

        _attached = true;
        if (NoteStore.Instance is { } store)
        {
            store.Changed += Refresh;
            store.SaveProblemChanged += ShowFootnote;
        }

        SettingsService.Changed += Refresh;
    }

    private void Detach()
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        if (NoteStore.Instance is { } store)
        {
            store.Changed -= Refresh;
            store.SaveProblemChanged -= ShowFootnote;
        }

        SettingsService.Changed -= Refresh;
    }

    /// <summary>换成这一条（null = 空着）。旧的那条是这次运行里新建、还空白着的：交给仓库删掉（mac NoteStore.left）。</summary>
    public void Show(string? id)
    {
        if (_id == id)
        {
            Refresh();
            return;
        }

        if (_id is { } old)
        {
            NoteStore.Instance?.Flush();
            NoteStore.Instance?.Left(old);
        }

        _id = id;
        _overLimit = false;
        if (id is null)
        {
            // 放掉编辑器里的那条（藏着的窗口里的编辑器还算「开着」，空白便签就删不掉了）
            Editor.Release();
        }

        Refresh();
    }

    public void FocusBody() => Editor.Focus();

    /// <summary>仓库变了 / 设置变了：标题、正文（和上次交出去的不一样才换）、纸色、按钮。</summary>
    public void Refresh()
    {
        var note = Note;
        _paper.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        if (note is null)
        {
            return;
        }

        // 读屏进到这张里先念是哪条（mac NoteSheet）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_paper,
            T("便签「{0}」", NoteStore.Instance?.Book.SummaryOf(note).Title ?? note.DisplayTitle));

        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var contrast = Theme.IsHighContrast;
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        _paper.Background = new SolidColorBrush(Rgb(tone.Paper));
        // 纸的描边：墨 14%（增强对比度 45%）、1（mac paper.rule）；列表的右栏铺满、不描
        _paper.BorderBrush = new SolidColorBrush(Shade(paper.Rule(dark, contrast), tone.Paper));
        _paper.BorderThickness = new Thickness(_flush ? 0 : 1);
        _strip.Background = new SolidColorBrush(Rgb(tone.Strip));
        DrawTab();
        var ink = new SolidColorBrush(Rgb(tone.Ink));
        _title.Foreground = ink;
        _placeholder.Color = Shade(new NoteShade(tone.Ink, 0.35), tone.Paper);
        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
        {
            _title.Resources[key] = ink;
        }

        foreach (var button in new[] { _task, _pin, _more, _close })
        {
            button.Foreground = ink;
        }

        // 头部的钮停着垫墨 10% 的底（mac PaperButtonStyle），按着 18%；字一直是墨色
        _inkBrush.Color = Rgb(tone.Ink);
        _hoverFill.Color = Color.FromArgb(26, (byte)(tone.Ink >> 16), (byte)(tone.Ink >> 8), (byte)tone.Ink);
        _pressFill.Color = Color.FromArgb(46, (byte)(tone.Ink >> 16), (byte)(tone.Ink >> 8), (byte)tone.Ink);

        _dot.Content = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = new SolidColorBrush(Rgb(tone.Paper)),
            Stroke = new SolidColorBrush(Rgb(tone.Strip)),
            // 纸色圆点（mac NoteDot）：12 的是 1.5 的圈，18 起 2
            StrokeThickness = 1.5,
        };
        // 固定着是实心的图钉（mac pin.fill），不是划掉的图钉
        Motion.SwapGlyph((FontIcon)_pin.Content, note.IsPinned ? PinFilled : Glyphs.Pin);
        // 读屏名是「固定（Ctrl+P）」；浮着的便签悬停提示多半句：固定了重启后还浮在这里（mac NoteSheet pinHelp）
        var pinName = T("{0}（Ctrl+P）", NotesWindowRules.PinTitle(note));
        var floating = _host.Chrome && _host.IsFloating();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_pin, pinName);
        ToolTipService.SetToolTip(_pin, !floating ? pinName
            : note.IsPinned ? T("取消固定（Ctrl+P）：重启后不再浮在这里") : T("固定（Ctrl+P）：重启后还浮在这里"));
        // 关闭钮：浮着时叫「收回边缘（Esc）」/「取消浮动（Esc）」（同它带着的那张标签，mac model.tuckTitle），那叠里「关闭（Esc）」
        var closeName = T("{0}（Esc）", floating ? _host.TabName() : T("关闭"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_close, closeName);
        ToolTipService.SetToolTip(_close, closeName);
        var readOnly = note.DeletedAt is not null;
        _task.IsEnabled = !readOnly;
        _title.IsReadOnly = readOnly;
        Editor.ReadOnly = readOnly;
        if (_title.FocusState == FocusState.Unfocused && _title.Text != note.Title)
        {
            _settingTitle = true;
            _title.Text = note.Title;
            _settingTitle = false;
        }

        var settings = SettingsService.Current;
        Editor.Images = NoteStore.Instance?.Images;
        Editor.Configure(paper, dark, contrast,
            new[] { 13, 15, 17, 20 }.Contains(settings.NotesFontSize) ? settings.NotesFontSize : 15,
            settings.NotesMarkdown, NoteStyles.SpacingFromName(settings.NotesLineSpacing) ?? NoteSpacing.Standard);
        Editor.Load(note);
        _footnoteInk = new SolidColorBrush(Shade(paper.SecondaryInk(dark, contrast), tone.Paper));
        _footnoteText = NotesWindowRules.Footnote(note, NoteStore.Now, TimeZoneInfo.Local);
        ShowFootnote();
    }

    private string _footnoteText = string.Empty;

    private Brush? _footnoteInk;

    /// <summary>底行：改于 · 字数；改动交不出去（R73）、落盘一直失败（R75）、打到上限时整行换成警告——只染三角，字用墨色
    /// （橙字在纸上对比度不够，mac NoteFootnote）。没存上的先说。</summary>
    private void ShowFootnote()
    {
        var warning = Editor.Unsaved ? NotesWindowRules.UnsavedText
            : NoteStore.Instance?.SaveProblem is not null ? NotesWindowRules.SaveRetryText
            : _overLimit ? NotesWindowRules.OverLimitText
            : null;
        _warning.Visibility = warning is null ? Visibility.Collapsed : Visibility.Visible;
        _footnote.Text = warning ?? _footnoteText;
        _footnote.Foreground = warning is null ? _footnoteInk : _inkBrush;
    }

    internal static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Color Shade(NoteShade shade, int paper) => Rgb(NotePaper.Mix(shade.Rgb, paper, shade.Opacity));

    /// <summary>头部的图标钮（mac NoteIconButton）：24 × 24、13 的墨色符号，停着垫墨 10% 的底、control 圆角。</summary>
    private Button HeaderButton(string glyph, string name, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 13 },
            Width = 24,
            Height = 24,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        // 系统按钮停着 / 按着时换成灰底、主题色的字：换成墨色这一套（同一个画刷，换纸色时改它的颜色）
        button.Resources["ButtonBackgroundPointerOver"] = _hoverFill;
        button.Resources["ButtonBackgroundPressed"] = _pressFill;
        button.Resources["ButtonForegroundPointerOver"] = _inkBrush;
        button.Resources["ButtonForegroundPressed"] = _inkBrush;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => action();
        return button;
    }

    // ---- 按键 ----

    private static bool Down(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!Down(VirtualKey.Control) || _id is not { } id)
        {
            if (e.Key == VirtualKey.Escape)
            {
                // 查找条开着先关它（光标在标题里时也是），再按才关便签（mac closesFindBar）
                if (Editor.IsFinding)
                {
                    Editor.HideFind();
                }
                else
                {
                    _host.Close(true);
                }

                e.Handled = true;
            }

            return;
        }

        var shift = Down(VirtualKey.Shift);
        e.Handled = (e.Key, shift) switch
        {
            // 全部便签窗口里没有「⋯」（mac 的窗口里也没有 ⌘K）：操作在工具栏上
            (VirtualKey.K, false) => _host.Chrome && Run(ShowActions),
            (VirtualKey.P, false) => Run(TogglePin),
            (VirtualKey.A, true) => Run(ToggleArchive),
            (VirtualKey.Delete, true) => Run(Delete),
            ((VirtualKey)190, false) => Run(() => CycleColor(id)),
            ((VirtualKey)188, false) => Run(OpenSettings),
            // 光标在标题框里也管用（正文里是编辑器自己接的，mac 是整块面板接）
            (VirtualKey.T, false) => Run(() =>
            {
                Editor.ToggleTask();
                Editor.Focus();
            }),
            (VirtualKey.F, false) => Run(Editor.ShowFind),
            (VirtualKey.W, false) => Run(() => _host.Close(true)),
            _ => false,
        };
    }

    private static bool Run(Action action)
    {
        action();
        return true;
    }

    // ---- 操作 ----

    private void TogglePin()
    {
        if (Note is { } note)
        {
            NoteStore.Instance?.SetPinned(note.Id, !note.IsPinned);
            NoteNotices.Announce(_pin, note.IsPinned ? T("已取消固定") : T("已固定"));
        }
    }

    private void CycleColor(string id)
    {
        var next = Core.Notes.Note.NextPreset(Note?.Color ?? 0);
        NoteStore.Instance?.SetColor(id, next);
        NoteNotices.Announce(_paper, T(NotePaper.Of(next).Name));
    }

    /// <summary>「便签设置…」：那叠里打开的先收起（它压在设置窗上面），浮着的留着（人自己放在屏幕上的，同 mac）。</summary>
    private void OpenSettings()
    {
        if (_host.Chrome && !_host.IsFloating())
        {
            _host.Close(true);
        }

        ShellRuntime.Instance?.ShowSettingsItem("notes.fontSize");
    }

    /// <summary>「在全部便签里打开」：那叠里的先收起，浮着的留着（同 mac）。</summary>
    private void OpenInWindow(string id)
    {
        if (_host.Chrome && !_host.IsFloating())
        {
            _host.Close(false);
        }

        NotesWindow.ShowNote(id);
    }

    private void ToggleArchive()
    {
        if (Note is not { } note)
        {
            return;
        }

        var archiving = !note.IsArchived;
        NoteStore.Instance?.SetArchived(note.Id, archiving);
        if (archiving)
        {
            _host.Close(false);
            NoteNotices.ShowArchived(note.Id, undoKey: false);
        }
    }

    private void Delete()
    {
        if (Note is not { } note)
        {
            return;
        }

        NoteStore.Instance?.Delete(note.Id);
        _host.Close(false);
        NoteNotices.ShowDeleted(note.Id, undoKey: false);
    }

    /// <summary>操作菜单（mac NoteSheetModel.actionItems）：固定 / 颜色 ›/ 任务｜归档 / 删除｜浮在屏幕上 / 在全部便签里打开 / 导出｜便签设置。</summary>
    private void ShowActions()
    {
        if (Note is not { } note)
        {
            return;
        }

        var menu = new MenuFlyout { ShouldConstrainToRootBounds = false };
        Item(menu.Items, NotesWindowRules.PinTitle(note), note.IsPinned ? Glyphs.Unpin : Glyphs.Pin, "Ctrl+P", TogglePin);
        var colors = new MenuFlyoutSubItem { Text = NotesWindowRules.ColorTitle, Icon = new FontIcon { Glyph = Glyphs.Palette } };
        FillColors(colors.Items, note, _dot, glyphs: true);
        menu.Items.Add(colors);
        Item(menu.Items, NotesWindowRules.TaskTitle, Glyphs.Tasks, "Ctrl+T", () => Editor.ToggleTask(), note.DeletedAt is null);
        menu.Items.Add(new MenuFlyoutSeparator());
        Item(menu.Items, NotesWindowRules.ArchiveTitle(note), Glyphs.Archive, "Ctrl+Shift+A", ToggleArchive);
        var delete = Item(menu.Items, NotesWindowRules.DeleteTitle, Glyphs.Delete, "Ctrl+Shift+Delete", Delete);
        delete.Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
        menu.Items.Add(new MenuFlyoutSeparator());
        if (_host.ToggleFloating is { } toggle)
        {
            Item(menu.Items, NotesWindowRules.FloatTitle(_host.IsFloating(), SettingsService.Current.NotesDeckEnabled), Glyphs.WindowStack, null, toggle);
        }

        Item(menu.Items, NotesWindowRules.OpenInWindowTitle, Glyphs.Window, null, () => OpenInWindow(note.Id));
        Item(menu.Items, NotesWindowRules.SingleExportTitle, Glyphs.Export, null, () => _ = NotesTransfer.ExportOneAsync(note.Id, _more.XamlRoot));
        menu.Items.Add(new MenuFlyoutSeparator());
        Item(menu.Items, T("便签设置…"), Glyphs.Settings, "Ctrl+,", OpenSettings);
        menu.Closed += (_, _) => Editor.Focus();
        menu.ShowAt(_more);
    }

    private static MenuFlyoutItem Item(IList<MenuFlyoutItemBase> items, string text, string glyph, string? key, Action action, bool enabled = true)
    {
        var item = new MenuFlyoutItem
        {
            Text = text,
            Icon = new FontIcon { Glyph = glyph },
            KeyboardAcceleratorTextOverride = key ?? string.Empty,
            IsEnabled = enabled,
        };
        item.Click += (_, _) => action();
        items.Add(item);
        return item;
    }

    private void ShowColors()
    {
        if (Note is not { } note)
        {
            return;
        }

        var menu = new MenuFlyout { ShouldConstrainToRootBounds = false };
        FillColors(menu.Items, note, _dot);
        menu.ShowAt(_dot);
    }

    /// <summary>
    /// 颜色菜单里的纸色圆点（mac NotePaper.swatch，16 见方）：纸色的底 + 1.5 的色条色圈——只有底的话，浅纸在浅色菜单上几乎看不见。
    /// PathIcon 只有一种颜色，所以画成图；按 200% 画，缩放再大也只是略软。
    /// </summary>
    internal static IconElement Swatch(NoteTone tone)
    {
        var image = new CanvasImageSource(CanvasDevice.GetSharedDevice(), 16, 16, 192);
        using (var ds = image.CreateDrawingSession(Color.FromArgb(0, 0, 0, 0)))
        {
            ds.FillCircle(8, 8, 7.25f, Rgb(tone.Paper));
            ds.DrawCircle(8, 8, 7.25f, Rgb(tone.Strip), 1.5f);
        }

        return new ImageIcon { Source = image };
    }

    /// <summary>颜色那份表（全 App 选颜色的地方共用，mac NotePaper.colorItems）：8 种｜自定义的｜其他颜色…</summary>
    public static void FillColors(IList<MenuFlyoutItemBase> items, Note note, FrameworkElement? anchor = null, bool glyphs = false)
    {
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var recent = NotePaper.RecentColors(SettingsService.Current.NotesRecentColors);
        var section = 0;
        foreach (var choice in NotePaper.ColorChoices(note.Color, recent, other: true))
        {
            if (choice.Section != section)
            {
                items.Add(new MenuFlyoutSeparator());
                section = choice.Section;
            }

            var item = new ToggleMenuFlyoutItem { Text = choice.Title, IsChecked = choice.IsChecked };
            if (choice.Color is { } color)
            {
                item.Icon = Swatch(NotePaper.Of(color).Tone(dark));
                item.Click += (_, _) =>
                {
                    NoteStore.Instance?.SetColor(note.Id, color);
                    if (anchor is not null)
                    {
                        NoteNotices.Announce(anchor, choice.Title);
                    }
                };
            }
            else
            {
                item.Icon = glyphs ? new FontIcon { Glyph = Glyphs.Eyedropper } : null;
                item.Click += (_, _) => NoteColorFlyout.Show(note.Id, anchor);
            }

            items.Add(item);
        }
    }
}

/// <summary>
/// 打开的便签带着的那张标签（R108 审查，mac NoteSheet.tab 是 .isButton、带关掉的动作）：读屏把它当一颗按钮，「调用」（Invoke）= Invoked（关掉 / 收回）。
/// 不进 Tab 键的顺序（同 mac 不当焦点）：键盘照旧用头部的关闭钮、Esc。点、拖还是 NoteSheetView 挂的指针事件。
/// </summary>
internal sealed partial class NoteSheetTab : Grid
{
    public Action? Invoked { get; set; }

    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new NoteSheetTabPeer(this);
}

/// <summary>NoteSheetTab 的读屏对象：按钮，能调用。</summary>
internal sealed partial class NoteSheetTabPeer(NoteSheetTab owner)
    : Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer(owner), Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider
{
    public void Invoke() => owner.Invoked?.Invoke();

    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationControlType GetAutomationControlTypeCore()
        => Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Button;

    protected override object GetPatternCore(Microsoft.UI.Xaml.Automation.Peers.PatternInterface patternInterface)
        => patternInterface == Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke ? this : base.GetPatternCore(patternInterface)!;
}
