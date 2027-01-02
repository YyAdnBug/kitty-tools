// 刘海岛的那一张（插件，PLAN-v61，mac Shell/IslandBoard.swift、Island+Board.swift）：点空着的刘海、按「打开刘海岛」、从启动器叫出来——
// 一排快捷动作，下面是暂存的文件（NoticeShelf.cs 画那一块），设置里开了再列最近的提示。
// 键盘叫出来时临时拿键盘：Esc 收起，左右键选、回车执行，6 秒没按键自己收；挂着带按钮的提示时先把键盘交给它的按钮，再按一次才是那一张。
// 收起、执行之前把键盘还给原来的窗口。点出来的不抢键盘；点了外面收起。
// 进行中的提示 3 秒没做完缩进刘海两边（左边一圈进度、右边百分比），也在这里（mac Island+Activity 的 tuck）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.Win32;
using Windows.Win32.Foundation;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace KittyTools;

internal sealed unsafe partial class NoticeHost
{
    /// <summary>进行中的那件缩到刘海两边时的编号：一个标题一件（mac Island.progressID）。</summary>
    private static string ProgressId(string title) => "progress:" + title;

    /// <summary>
    /// 最近的提示：标题、说明、语气、什么时候、「打开」类的按钮（撤销这类过后就不对了，不留），和它当时前面画的是什么
    /// （来源的图标、小图、换过的符号，都没有是语气的符号）。只在内存里。
    /// </summary>
    private sealed record Told(
        string Title, string Detail, NoticeTone Tone, long At, NoticeAction? Open, NoticeSource? Source, ImageSource? Image, string? Glyph);

    private static readonly List<Told> History = new();

    private StackPanel? _boardPanel;
    private StackPanel _quickRow = null!;
    private Border _quickRule = null!;
    private Border _shelfRule = null!;
    private StackPanel _historyList = null!;
    private TextBlock _boardEmpty = null!;
    private readonly List<(string Action, Button Button, Border Circle, Border Ring, TextBlock Name)> _quick = new();
    private int _selected = -1;

    /// <summary>临时拿着键盘；原来的前台窗口。</summary>
    private bool _keyboard;
    private HWND _summonedFrom;
    private DispatcherQueueTimer? _keyTimer;
    private DispatcherQueueTimer? _outsideWatch;
    private bool _pressedOutside;

    // ---- 叫出来、收起

    /// <summary>按「打开刘海岛」、从启动器叫（mac toggleBoard）：开着就收；挂着带按钮的提示时键盘先交给按钮；不然打开那一张。</summary>
    public static void ToggleBoard()
    {
        if (!IslandOn)
        {
            return;
        }

        _current ??= new NoticeHost();
        _current.Toggle();
    }

    private void Toggle()
    {
        if (_shelfReceiving)
        {
            return;
        }

        if (_visible && _cardId == ShelfId)
        {
            Hide();
            return;
        }

        if (_visible && !_keyboard && !_fullScreenHidden && _actions.Count > 0)
        {
            TakeKeyboard();
            if (_cardId is null && !_expanded)
            {
                Expand();
            }

            // 别的程序问的：一开始哪个都不选中，顺手按的回车不会替你答应
            Select(_question is null ? 0 : -1);
            Announce(_question is not null ? T("{0}，左右键选按钮，回车执行，Esc 关闭", _question.Heading)
                : _actions.Count == 1 ? T("{0}，回车「{1}」，Esc 关闭", _title.Text, _actions[0].Title)
                : T("{0}，左右键选按钮，回车执行，Esc 关闭；现在是「{1}」", _title.Text, _actions[0].Title), string.Empty, bare: true);
            return;
        }

        OpenBoard(summoned: true, byKeyboard: true);
    }

    /// <summary>打开那一张。summoned：不是指针点开的（到点自己收）；byKeyboard：临时拿键盘。</summary>
    private void OpenBoard(bool summoned, MotionCurve? curve = null, bool byKeyboard = false)
    {
        // 正进行中的先挪到刘海两边，收起那一张还看得到
        if (_visible && _progress)
        {
            Tuck();
        }

        ReleaseKeyboard();
        if (SettingsService.Current.IslandShowsHistory)
        {
            // 排着的那条已经在这张的列表里了，不用再弹；不列时留到这张收起再出（mac openBoard）
            // 占着的长活不在列表里：挪到刘海两边，不丢（mac openBoard）
            if (_pending is { Progress: { } queued })
            {
                Park(queued);
            }

            _pending?.Gone?.Invoke();
            _pending = null;
        }

        ExpandActivity(ShelfActivity(), summoned, curve);
        Log.Info($"island.board keyboard={byKeyboard}");
        if (byKeyboard)
        {
            // 键盘叫出来的一开始就选中第一个（mac boardSelection = 0）
            TakeKeyboard();
            Select(_quick.Count > 0 ? 0 : -1);
        }

        SayBoard();
    }

    private void SayBoard()
    {
        var parts = new List<string>();
        if (_quick.Count > 0)
        {
            parts.Add(T("快捷动作"));
        }

        if (SettingsService.Current.IslandShowsHistory)
        {
            parts.Add(T("最近的提示"));
        }

        var name = parts.Count == 2 ? T("最近的提示和快捷动作") : parts.Count == 1 ? parts[0] : T("文件暂存");
        Announce(!_keyboard ? name
            : _quick.Count > 0 ? T("{0}，左右键选快捷动作，回车执行，Esc 关闭；现在是「{1}」", name, SettingsDefaults.RowTitleShown(_quick[0].Action))
            : T("{0}，按 Esc 关闭", name), string.Empty, bare: true);
    }

    /// <summary>执行那一张上的动作：先收起、键盘还给原来的窗口，再做。</summary>
    private void Perform(string action)
    {
        Log.Info($"island.action {action}");
        Hide();
        ShellRuntime.Settled(action, () => ShellRuntime.Instance?.RunAction(action));
    }

    // ---- 画面

    /// <summary>那一张的内容（NoticeShelf 的 FillShelfCard 转过来）：哪几块露着照设置。</summary>
    private void FillBoard()
    {
        _boardPanel ??= BuildBoard();
        var settings = SettingsService.Current;
        var only = _shelfOnly;
        FillQuick();
        FillHistory();
        var history = !only && settings.IslandShowsHistory;
        var quick = !only && _quick.Count > 0;
        var shelf = only || settings.IslandShelf;
        Show(_quickRow, quick);
        Show(_quickRule, quick && (shelf || history));
        Show(_shelfPanel!, shelf);
        Show(_shelfRule, shelf && history);
        Show(_historyList, history && History.Count > 0);
        Show(_boardEmpty, !only && (history ? History.Count == 0 : !quick && !shelf));
        _boardEmpty.Text = history ? T("还没有提示") : T("快捷动作和最近的提示都关着");
        _quickRow.Margin = new Thickness(0, 7, 0, shelf || history ? 12 : 8);
        _shelfPanel!.Margin = new Thickness(0, only ? 0 : 4, 0, only ? 0 : 4);
        SetContent(_boardPanel, only ? new Thickness(14, 6, 14, 6) : new Thickness(14, 0, 14, 4));
        static void Show(UIElement element, bool shown) => element.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    private StackPanel BuildBoard()
    {
        _quickRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        _quickRule = Rule();
        _shelfRule = Rule();
        _historyList = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
        _boardEmpty = new TextBlock
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(White(115)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 16, 0, 16),
        };
        _shelfPanel ??= BuildShelfPanel();
        var panel = new StackPanel { Width = ShelfWidth };
        foreach (var part in new UIElement[] { _quickRow, _quickRule, _shelfPanel, _shelfRule, _historyList, _boardEmpty })
        {
            panel.Children.Add(part);
        }

        return panel;
        static Border Rule() => new() { Height = 0.5, Background = new SolidColorBrush(White(31)) };
    }

    /// <summary>快捷动作：设置里排的先后，关掉的、功能没开的不露。没变就不重建。</summary>
    private void FillQuick()
    {
        var settings = SettingsService.Current;
        var off = IslandRules.Off(settings.IslandActionsOff);
        var actions = IslandRules.Order(settings.IslandActionOrder)
            .Where(action => !off.Contains(action) && Features.IsOn(Features.ForHotKey(action))).ToList();
        if (_quick.Select(item => item.Action).SequenceEqual(actions, StringComparer.Ordinal))
        {
            return;
        }

        _quick.Clear();
        _quickRow.Children.Clear();
        _selected = -1;
        foreach (var action in actions)
        {
            var title = SettingsDefaults.RowTitleShown(action);
            var circle = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = new SolidColorBrush(White(31)) };
            // mac 15 点的符号：KindTile.Symbol 的功能图标是色块的 0.6，图标字体里的按「色块的一半」换算
            var glyph = SettingsWindow.HotKeyGlyph(action);
            circle.Child = KindTile.Symbol(glyph, glyph.StartsWith("F1 ", StringComparison.Ordinal) ? 28 : 30, White(235));
            var ring = new Border { Width = 42, Height = 42, Margin = new Thickness(-3), CornerRadius = new CornerRadius(21), BorderThickness = new Thickness(2), Visibility = Visibility.Collapsed };
            var disc = new Grid { Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Center };
            disc.Children.Add(circle);
            disc.Children.Add(ring);
            var name = new TextBlock
            {
                Text = title,
                FontSize = 11,
                Foreground = new SolidColorBrush(White(191)),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 2,
                LineHeight = 14,
            };
            // 上面留 3：选中的圈比圆大一圈，贴着按钮的边会被切掉
            var face = new StackPanel { Spacing = 5, Margin = new Thickness(0, 3, 0, 0), Width = IslandRules.ActionWidth };
            face.Children.Add(disc);
            face.Children.Add(name);
            var button = new Button
            {
                Content = face,
                Padding = new Thickness(0),
                MinWidth = 0,
                MinHeight = 0,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Top,
                UseSystemFocusVisuals = false,
            };
            var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
            {
                button.Resources["ButtonBackground" + state] = clear;
                button.Resources["ButtonBorderBrush" + state] = clear;
            }

            button.Background = clear;
            AutomationProperties.SetName(button, title);
            IslandPress(button);
            button.Click += (_, _) =>
            {
                if (Environment.TickCount64 - _contentChangedAt >= ClickGraceMs)
                {
                    Perform(action);
                }
            };
            _quick.Add((action, button, circle, ring, name));
            _quickRow.Children.Add(button);
        }
    }

    private void FillHistory()
    {
        _historyList.Children.Clear();
        if (!SettingsService.Current.IslandShowsHistory)
        {
            return;
        }

        var limit = IslandRules.HistoryLimit - (ShelfStore.Items.Count > 0 ? 2 : 0);
        foreach (var told in History.Take(limit))
        {
            _historyList.Children.Add(HistoryRow(told));
        }
    }

    /// <summary>一条提示（高 34）：前导（和它出来时一样，mac IslandLeading(content:)）+ 标题和说明 + 多久以前 + 「打开」类的按钮；有按钮时点整行等于点它。</summary>
    private Grid HistoryRow(Told told)
    {
        var row = new Grid { Height = 34, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        row.Children.Add(HistoryLeading(told));
        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = told.Title,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(White(235)),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        });
        if (told.Detail.Length > 0)
        {
            texts.Children.Add(new TextBlock
            {
                Text = FitMiddle(told.Detail, told.Open is null ? 270 : 190, 11, semibold: false),
                FontSize = 11,
                Foreground = new SolidColorBrush(White(128)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            });
        }

        Grid.SetColumn(texts, 1);
        row.Children.Add(texts);
        var ago = new TextBlock
        {
            Text = LauncherText.RelativeTime(told.At, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
            FontSize = 11,
            Foreground = new SolidColorBrush(White(102)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        Grid.SetColumn(ago, 2);
        row.Children.Add(ago);
        if (told.Open is { } open)
        {
            var button = MakeButton(open, primary: false);
            button.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(button, 3);
            row.Children.Add(button);
            row.Tapped += (_, args) =>
            {
                if (!IsInsideButton(args.OriginalSource as DependencyObject) && Environment.TickCount64 - _contentChangedAt >= ClickGraceMs)
                {
                    args.Handled = true;
                    Run(open);
                }
            };
        }

        AutomationProperties.SetName(row, told.Detail.Length > 0 ? T("{0}，{1}", told.Title, told.Detail) : told.Title);
        return row;
    }

    private static FrameworkElement HistoryLeading(Told told)
    {
        if (told.Source is not null || told.Image is not null)
        {
            var (box, image, badge, badgeIcon) = NoticeFace.MakeSourceBox(gap: 10);
            if (told.Source is { } source)
            {
                PaintSourceLeading(box, image, badge, badgeIcon, source, told.Tone);
            }
            else
            {
                PaintThumbnailLeading(box, image, badge, told.Image!);
            }

            return box;
        }

        var (glyph, glyphSize) = told.Glyph is { } own ? (own, PlateGlyphSize) : ToneSymbol(told.Tone);
        return new Border
        {
            Width = PlateSize,
            Height = PlateSize,
            CornerRadius = new CornerRadius(PlateSize / 2),
            Background = new SolidColorBrush(ToneColor(told.Tone)),
            Margin = new Thickness(1, 0, 11, 0),
            Child = new FontIcon
            {
                Glyph = glyph,
                FontSize = glyphSize,
                Foreground = new SolidColorBrush(told.Tone == NoticeTone.Normal ? Theme.OnAccentColor : Microsoft.UI.Colors.White),
            },
        };
    }

    /// <summary>记进最近的提示（进行中的、同一条又出一次的不记）；source、image、glyph 是它前面画的（同 ShowCore）。</summary>
    internal static void Remember(
        string title, string detail, NoticeTone tone, IReadOnlyList<NoticeAction> actions,
        NoticeSource? source = null, ImageSource? image = null, string? glyph = null)
    {
        History.RemoveAll(told => told.Title == title && told.Detail == detail);
        History.Insert(0, new Told(title, detail, tone, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            actions.FirstOrDefault(action => action.Opens), source, image, glyph));
        if (History.Count > IslandRules.HistoryLimit)
        {
            History.RemoveAt(History.Count - 1);
        }
    }

    // ---- 键盘

    private void TakeKeyboard()
    {
        _hideTimer.Stop();
        if (!_keyboard)
        {
            _keyboard = true;
            _summonedFrom = Foreground.Get();
            _root.IsTabStop = true;
            _root.UseSystemFocusVisuals = false;
            PInvoke.SetForegroundWindow(_hwnd);
        }

        _root.Focus(FocusState.Programmatic);
        RestartKeyTimer();
    }

    /// <summary>放开键盘：前台还是我们的才还给原来那扇窗口（用户自己换走了的不抢回来）。</summary>
    private void ReleaseKeyboard()
    {
        if (!_keyboard)
        {
            return;
        }

        _keyboard = false;
        _keyTimer?.Stop();
        Select(-1);
        _root.IsTabStop = false;
        var from = _summonedFrom;
        _summonedFrom = default;
        if (PInvoke.GetForegroundWindow() == _hwnd)
        {
            Foreground.Restore(from);
        }
    }

    private void RestartKeyTimer()
    {
        if (_keyTimer is null)
        {
            _keyTimer = _window.DispatcherQueue.CreateTimer();
            _keyTimer.IsRepeating = false;
            _keyTimer.Interval = TimeSpan.FromSeconds(IslandRules.KeyboardSeconds);
            _keyTimer.Tick += (_, _) => LetGo();
        }

        _keyTimer.Stop();
        _keyTimer.Start();
    }

    /// <summary>6 秒没按键、点到别的窗口去了：那一张收起；提示只还键盘，照指针离开那样合回去。</summary>
    private void LetGo()
    {
        if (!_keyboard)
        {
            return;
        }

        if (_cardId == ShelfId)
        {
            if (!PointerOnCard())
            {
                Hide();
                return;
            }

            ReleaseKeyboard();
            _hovered = true;
            _hoverWatch.Start();
            return;
        }

        ReleaseKeyboard();
        if (!PointerOnCard())
        {
            HoverEnd();
        }
        else
        {
            _hovered = true;
            _hoverWatch.Start();
        }
    }

    private void OnIslandKey(object sender, KeyRoutedEventArgs args)
    {
        if (!_keyboard)
        {
            return;
        }

        // 拿着键盘时别的键都吞掉，不漏给里面的控件
        args.Handled = true;
        RestartKeyTimer();
        PressKey(args.Key);
    }

    private void PressKey(VirtualKey key)
    {
        var board = _cardId == ShelfId;
        var count = board ? _quick.Count : _actions.Count;
        switch (key)
        {
            case VirtualKey.Escape when board:
                Hide();
                break;
            case VirtualKey.Escape:
                Dismiss();
                break;
            case VirtualKey.Left or VirtualKey.Right when count > 0:
                // 提示的主按钮在最右边（第 0 个），往左是下一个
                Select(IslandRules.Move(_selected, (key == VirtualKey.Right) == board ? 1 : -1, count));
                break;
            case VirtualKey.Enter when _selected >= 0 && _selected < count:
                if (board)
                {
                    Perform(_quick[_selected].Action);
                }
                else
                {
                    if (_question is null || IsSettled)
                    {
                        Run(_actions[_selected]);
                    }
                }

                break;
        }
    }

    /// <summary>画选中的那一圈；读屏跟着焦点念。</summary>
    private void Select(int index)
    {
        var said = _selected != index;
        _selected = index;
        for (var item = 0; item < _quick.Count; item++)
        {
            var on = _keyboard && _cardId == ShelfId && item == index;
            var (_, button, circle, ring, name) = _quick[item];
            circle.Background = new SolidColorBrush(White(on ? (byte)61 : (byte)31));
            ring.BorderBrush = new SolidColorBrush(Theme.AccentColor);
            ring.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            name.Foreground = new SolidColorBrush(White(on ? (byte)242 : (byte)191));
            if (on && said)
            {
                button.Focus(FocusState.Programmatic);
            }
        }

        if (!_keyboard || _cardId == ShelfId || index < 0 || index >= _actions.Count)
        {
            return;
        }

        // 收着时露的那颗主按钮在第 0 格，展开的从右往左排（BuildButtons）；别的程序问的另有一排
        var picked = _question is not null ? _questionButtons.ElementAtOrDefault(index)
            : _buttons.Children.Count == _actions.Count + 1 ? _buttons.Children[_actions.Count - index] as Button : null;
        if (picked is { } chosen)
        {
            chosen.FocusVisualPrimaryBrush = new SolidColorBrush(Theme.AccentColor);
            chosen.FocusVisualPrimaryThickness = new Thickness(2);
            chosen.FocusVisualSecondaryThickness = new Thickness(0);
            chosen.FocusVisualMargin = new Thickness(-3);
            chosen.Focus(FocusState.Keyboard);
        }
    }

    /// <summary>窗口不再是前台（点了别的窗口、切走了）：键盘放掉。</summary>
    private void OnIslandActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            LetGo();
        }
    }

    // ---- 点外面收起

    /// <summary>上一次因为点在外面收起是什么时候（那一下可能正点在别的屏的刘海上，不再当成打开）。</summary>
    private static long _closedOutsideAt;

    /// <summary>卡片、那一张开着时看着鼠标：在外面按下就收（mac 全局的点按监听）。ponytail: 60 ms 看一眼，只在开着时转；要更灵就挂鼠标钩子。</summary>
    private void WatchOutside(bool on)
    {
        if (!on)
        {
            _outsideWatch?.Stop();
            return;
        }

        if (_outsideWatch is null)
        {
            _outsideWatch = _window.DispatcherQueue.CreateTimer();
            _outsideWatch.IsRepeating = true;
            _outsideWatch.Interval = TimeSpan.FromMilliseconds(60);
            _outsideWatch.Tick += (_, _) =>
            {
                var down = PressedSinceLastLook();
                if (!down || _pressedOutside)
                {
                    _pressedOutside = down;
                    return;
                }

                _pressedOutside = true;
                if (_visible && _cardId is not null && !_shelfHeld && !_scrubbing && !PointerOnCard())
                {
                    _hovered = false;
                    _closedOutsideAt = Environment.TickCount64;
                    Hide();
                }
            };
        }

        // 打开它的那一下（还按着、刚松开）不算
        _ = PressedSinceLastLook();
        _pressedOutside = true;
        _outsideWatch.Start();
    }

    /// <summary>鼠标左键、右键这会儿按着，或者上次看过以后按过（低位）：触控板轻点按下到松开常常不到 60 毫秒，只看按着没有会漏掉。</summary>
    private static bool PressedSinceLastLook()
        // 两个都要问：问一次就把「按过」清掉
        => ((GetAsyncKeyState(0x01) | GetAsyncKeyState(0x02)) & 0x8001) != 0;

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    // ---- 进行中的提示缩进刘海两边

    private sealed record Running(string Title, string Detail, double Fraction, string? Glyph, NoticeAction[] Actions);

    /// <summary>露着的（或者刚露过的）那一件进行中；缩着时它在 Activities 里（ProgressId）。</summary>
    private static Running? _running;

    /// <summary>占着自己那条进行中的长活（Hold），按标题。</summary>
    private static readonly HashSet<string> Held = new(StringComparer.Ordinal);

    /// <summary>占着的那件被别的提示盖住、又没有刘海两边可以缩（刘海岛没添加）：先放这儿，那一条收起时换回来（mac parked）。</summary>
    private Running? _parked;
    private DispatcherQueueTimer? _tuck;
    private DispatcherQueueTimer? _stale;

    private static bool IsTucked => Activities.Any(item => item.Kind == CapsuleActivityKind.Progress);

    /// <summary>
    /// 带「停止」「取消」的长活（移动文件、转 GIF、压缩、上传）占着它那条进行中（R540，mac Island.hold）：来了别的提示不算它的结果——缩到刘海
    /// 两边，没有两边可缩的先放一边、那一条收起时换回来，按钮跟着（以前谁来都把它收掉，「停止」跟着没了）。title 和 ShowProgress 给的同一个，
    /// 在它之前调。做完、没做成、取消了都要 Release。没占着的照旧：别的提示一来就没了。只在 UI 线程调。
    /// ponytail: 按标题认：同时传两张截图时，先做完的那张把两张都放开（退回原来的样子）；要分开就给 Hold 配编号
    /// </summary>
    public static void Hold(string title) => Held.Add(title);

    /// <summary>
    /// 这件长活不占了：缩着的、放在一边的都收掉，不留一条停着不动的。**先放开再出结果**（mac release）：先出结果的话它还占着，会去占「放一边」
    /// 那一格，把另一件长活顶掉。指针停在它上面、又排着别的提示时，那一条当场换上。全屏藏起来了的当场收掉（结果也不会出）。
    /// 它还露着、又没有结果可说的，用 HideIfShowing（它自己也放开）。
    /// </summary>
    public static void Release(string title)
    {
        Unhold(title);
        EndProgress(title);
        if (_current is not { _visible: true, _progress: true } host || host._title.Text != title)
        {
            return;
        }

        if (host._pending is { } waiting)
        {
            host._pending = null;
            _ = waiting.Show();
        }
        else if (host.HidesForFullScreen(pinned: false))
        {
            host.Hide();
        }
    }

    /// <summary>
    /// 缩在刘海两边的那件展开几秒再缩回去（mac Island.expand，FileMoves.enqueue 用）：同一条队里又排上一批时，让人看见它的说明里多了
    /// 「后面还排着 N 批」。岛上正有别的、全屏着藏起来了、它没缩着都不动。只在 UI 线程调。
    /// </summary>
    public static void ExpandProgress(string title)
    {
        if (_current is { _visible: false } host && FindVisible(ProgressId(title)) is { } tucked && !host.HidesForFullScreen(pinned: false))
        {
            host.ExpandActivity(tucked, summoned: true);
        }
    }

    private static void Unhold(string title)
    {
        _ = Held.Remove(title);
        if (_current is { } host && host._parked?.Title == title)
        {
            host._parked = null;
        }
    }

    /// <summary>占着的进行中从岛上挪开（mac park）：已经在两边的不用挪；没占着的不管（它再走一格时自己回来，AdvanceAway）。</summary>
    private void Park(Running running)
    {
        if (!Held.Contains(running.Title) || HasActivity(ProgressId(running.Title)))
        {
            return;
        }

        Log.Info($"notice.progress-aside tucked={IslandOn}");
        if (IslandOn)
        {
            Upsert(ProgressActivity(running));
            RestartStale();
        }
        else
        {
            _parked = running;
        }
    }

    /// <summary>放在一边的那件换回来；没有、或者全屏着没出来是 false。</summary>
    private bool Unpark()
    {
        if (_parked is not { } aside || HidesForFullScreen(pinned: false))
        {
            return false;
        }

        _parked = null;
        return ShowCore(aside.Title, aside.Detail, NoticeTone.Normal, aside.Fraction, aside.Actions, glyph: aside.Glyph, queued: true);
    }

    /// <summary>不在岛上露着的那件走了一格（mac Island.progress）：缩着的、排着的、放在一边的各改各的；都不是、刚被别的提示顶掉的回到刘海两边。</summary>
    private static void AdvanceAway(string title, string detail, double fraction)
    {
        if (AdvanceTucked(title, detail, fraction))
        {
            return;
        }

        if (_current?._pending is { Progress: { } queued } waiting && queued.Title == title)
        {
            waiting.Progress = queued with { Detail = detail, Fraction = fraction };
        }
        else if (_current is { _parked: { } aside } host && aside.Title == title)
        {
            host._parked = aside with { Detail = detail, Fraction = fraction };
            if (!host._visible)
            {
                // 盖住它的那条收起时正全屏、没换回来：现在能出就出
                _ = host.Unpark();
            }
        }
        else if (_running is { } replaced && replaced.Title == title && IslandOn)
        {
            _running = replaced with { Detail = detail, Fraction = fraction };
            SetActivity(ProgressActivity(_running));
            _current?.RestartStale();
        }
    }

    /// <summary>进行中的提示露着：3 秒没做完就缩（没停在上面、键盘没拿着）。</summary>
    private void ArmTuck(bool on)
    {
        _tuck?.Stop();
        if (!on || !IslandOn)
        {
            return;
        }

        if (_tuck is null)
        {
            _tuck = _window.DispatcherQueue.CreateTimer();
            _tuck.IsRepeating = false;
            _tuck.Interval = TimeSpan.FromSeconds(IslandRules.TuckSeconds);
            _tuck.Tick += (_, _) =>
            {
                if (_visible && _progress && !_hovered && !_keyboard && _cardId is null)
                {
                    Tuck();
                    Hide();
                }
            };
        }

        _tuck.Start();
    }

    private void Tuck()
    {
        if (_running is null)
        {
            return;
        }

        Upsert(ProgressActivity(_running));
        RestartStale();
    }

    private static CapsuleActivity ProgressActivity(Running running)
        => new(ProgressId(running.Title), CapsuleActivityKind.Progress, running.Title, running.Glyph ?? Glyphs.Clock)
        {
            Detail = CapsuleActivities.ProgressDetail(running.Detail, running.Fraction),
            Reading = double.IsNaN(running.Fraction) ? default : CapsuleReading.Of(running.Fraction),
            Fraction = running.Fraction,
            Actions = running.Actions,
        };

    /// <summary>缩着的那一件走了一格；60 秒没有新进度就当它没了。没缩着是 false。actions：同名的又开始了一件，按钮换成它的。</summary>
    private static bool AdvanceTucked(string title, string detail, double fraction, NoticeAction[]? actions = null)
    {
        if (Activities.Find(item => item.Id == ProgressId(title)) is not { } tucked)
        {
            return false;
        }

        SetActivity(tucked with
        {
            Detail = CapsuleActivities.ProgressDetail(detail, fraction),
            Reading = double.IsNaN(fraction) ? default : CapsuleReading.Of(fraction),
            Fraction = fraction,
            Actions = actions ?? tucked.Actions,
        });
        _current?.RestartStale();
        return true;
    }

    private void RestartStale()
    {
        if (_stale is null)
        {
            _stale = _window.DispatcherQueue.CreateTimer();
            _stale.IsRepeating = false;
            _stale.Interval = TimeSpan.FromSeconds(IslandRules.StaleSeconds);
            _stale.Tick += (_, _) => ForgetProgress();
        }

        _stale.Stop();
        _stale.Start();
    }

    /// <summary>这一件做完了、不做了：缩着的收掉，晚到的那一格进度也不会再把它叫回来。</summary>
    private static void EndProgress(string title)
    {
        if (_running?.Title == title)
        {
            _running = null;
        }

        EndActivity(ProgressId(title));
        if (!IsTucked)
        {
            // 没有缩着的了：它那 60 秒别再走，不然会误伤下一件（ForgetProgress）
            _current?._stale?.Stop();
        }
    }

    /// <summary>60 秒没有新进度：缩着的都当没了（mac endProgress(all: true)）。</summary>
    private static void ForgetProgress()
    {
        _running = null;
        if (Activities.RemoveAll(item => item.Kind == CapsuleActivityKind.Progress) > 0)
        {
            RefreshActivities();
        }
    }

    /// <summary>--notice-screen-test、--ui-snapshots 用：不动真的键盘，照按键那样走一下。</summary>
    internal static void BoardForProbe(string step)
    {
        _current ??= new NoticeHost();
        switch (step)
        {
            case "open":
                _current.OpenBoard(summoned: true);
                break;
            case "tap":
                _ = _current._wings ? _current.OpenFromRest(fromNotch: true) : Tapped(_current);
                break;
            case "turn":
                _current._turnedAt = 0;
                _current.RotateCard(1);
                break;
            case "select":
                _current._keyboard = true;
                _current.Select(IslandRules.Move(_current._selected, 1, _current._quick.Count));
                _current._keyboard = false;
                break;
            case "skip":
                _current.Skip(next: true);
                break;
            case "tuck":
                _current.Tuck();
                _current.Hide();
                break;
        }

        static bool Tapped(NoticeHost host)
        {
            host.TapNotch();
            return true;
        }
    }

    /// <summary>--notice-screen-test 用：照触控板那样喂一下（手指往下是正的）。</summary>
    internal static void SwipeForProbe(double points) => _current?.OnTouchpad((int)Math.Round(points * 1.2) * (TouchpadReversed() ? -1 : 1), horizontal: false);
}
