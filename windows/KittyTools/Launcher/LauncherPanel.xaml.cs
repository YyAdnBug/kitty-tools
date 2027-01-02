// 启动器面板（PLAN-v9-launcher，照 mac LauncherPanelView）：搜索线 + 列表（LauncherListView，分组标题、40 的行、64 的计算卡）+ 底栏。
// 焦点一直在搜索框，方向键、Enter、Ctrl 组合键都在这里分给模型（状态和动作全在 LauncherModel）。高度随内容（Core 的
// LauncherListLayout.PanelHeight），顶边不动。按住 Ctrl 150 ms 后前九行的种类换成「Ctrl+N」键帽；按住 Ctrl / Alt / Shift 时
// 选中行的副标题换成替代动作。Ctrl+K（或光标在末尾时 →）开面板里的操作菜单（剪贴板的 ClipPalette），开着时搜索框用来过滤；
// 右键是同一份动作的系统菜单（不带图标、不写键位，同 mac）。底栏左边是种类，右边「主动作 ↩」「操作 Ctrl+K」，有新版本时多一枚「更新到 x」。
// PLAN-v69（mac 0.12.1）：列表能原地换成脚本那一页、录快捷键那一页（两边同时 settle 交叉淡变，Present）；路径模式的面包屑、箭头、眼睛
// （Ctrl+Shift+.）；文件行拖出去（LauncherDrag）；移到回收站的行淡掉、下面的顶上来，选中停在原来的位置。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using Windows.System;

namespace KittyTools;

public sealed partial class LauncherPanel : UserControl
{
    private readonly LauncherListView _list = new();

    /// <summary>脚本的一整页（看全文 / 全部输出）：开着时原地换掉列表（PLAN-v41 复查 MD:74）。</summary>
    private ScriptPageView _page = new() { Visibility = Visibility.Collapsed };

    /// <summary>另一张一样的：看全文按了运行时输出装进它，两张交叉淡变（mac pagePhase），换过去之后两张对调。</summary>
    private ScriptPageView _sparePage = new() { Visibility = Visibility.Collapsed };
    private readonly LauncherHotKeyPage _hotKeyPage = new() { Visibility = Visibility.Collapsed };

    /// <summary>列表、脚本那一页、录快捷键那一页里现在在前面的那一块（Present 换）。</summary>
    private FrameworkElement _front;
    private readonly ClipPalette _palette = new();
    private readonly Dictionary<string, BitmapImage> _icons = new();
    private readonly Dictionary<string, byte[]?> _pathIcons = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _pendingHosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _keyHintTimer;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _shiftTimer;
    private bool _active;
    private bool _composing;
    private bool _iconLoadQueued;
    private bool _suppressSearch;
    private bool _showKeyHints;
    private int _selected = -1;

    /// <summary>选中的那一项的 id：异步到的新结果按它保持选中（结果换掉之后就对不上 _selected 的位置了）。</summary>
    private string? _selectedId;
    private LauncherAlternate _alternate = LauncherAlternate.None;
    private double _paletteHeight;
    private string? _savedQuery;

    /// <summary>底栏现在摆的是哪一套：没变就不重建（按 ↓ 连发时多半不变）。</summary>
    private string _footerKey = string.Empty;

    /// <summary>底栏现在摆的是哪一页的（PagePhase）；刚呼出还没摆过是 null（那一次当场摆，不淡变）。</summary>
    private int? _footerPhase;

    public LauncherPanel()
    {
        InitializeComponent();
        _front = _list;
        SearchLineControl.ExtendHairline();
        // 底栏左边：色块（自己包在 24 宽的格子里）和种类名间距 10（PLAN-v41 复查 B1，mac resultBar 只在启动器这么摆）
        Footer.Left.Spacing = 10;
        SearchBox.PlaceholderText = Placeholder;
        AutomationProperties.SetName(SearchBox, Placeholder);
        SearchBox.TextChanged += OnSearchTextChanged;
        AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: true);
        PreviewKeyDown += OnPreviewKeyDown;
        AddHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnKeyUp), handledEventsToo: true);
        SearchBox.TextCompositionStarted += (_, _) => _composing = true;
        SearchBox.TextCompositionEnded += (_, _) =>
        {
            _composing = false;
            OnSearchTextChanged(SearchBox, null!);
        };
        _keyHintTimer = DispatcherQueue.CreateTimer();
        _keyHintTimer.Interval = TimeSpan.FromMilliseconds(150);
        _keyHintTimer.IsRepeating = false;
        _keyHintTimer.Tick += (_, _) => SetKeyHints(true);
        // Shift 在 Windows 上也用来打大写和符号：按住 300 ms 没打别的键才换副标题，不然打一个大写字母副标题就闪一下。
        _shiftTimer = DispatcherQueue.CreateTimer();
        _shiftTimer.Interval = TimeSpan.FromMilliseconds(300);
        _shiftTimer.IsRepeating = false;
        _shiftTimer.Tick += (_, _) => SetAlternate(LauncherAlternate.Shift);

        ListHost.Children.Insert(0, _list);
        ListHost.Children.Insert(1, _page);
        ListHost.Children.Insert(2, _sparePage);
        ListHost.Children.Insert(3, _hotKeyPage);
        _hotKeyPage.Changed += () =>
        {
            if (!_active)
            {
                return;
            }

            _footerKey = string.Empty;
            UpdateFooter();
            if (_hotKeyPage.Recorder is { IsRecording: false })
            {
                // 录上了 / 停了：键盘还给搜索框（打字照常回到结果，Esc、Enter 回列表）
                FocusSearch();
            }
        };
        _hotKeyPage.Escaped += () => Model?.CloseHotKeyEdit();
        // 菜单下面垫一层：点到菜单外面只关菜单，不落到后面的结果上（剪贴板那边用户报过点击穿透）。
        ListHost.Children.Add(_palette.Scrim);
        ListHost.Children.Add(_palette);
        _palette.Closed += OnPaletteClosed;
        _palette.FilterReset += () => SetSearchQuietly(string.Empty);
        _list.ItemTapped += index =>
        {
            CloseMenu();
            if (Model is { } model)
            {
                model.UserMovedSelection = true;
            }

            // 多选（L3）：Ctrl 点勾上 / 去掉一行，Shift 点从起点勾到这一行；平常的点清掉勾选
            if (_marked.Count > 0 && (IsDown(VirtualKey.Control) || IsDown(VirtualKey.Shift)) && !CanMark(index))
            {
                // 勾着几个时按着 Ctrl / Shift 点到不能勾的行：响一声，勾留着（mac）
                SystemSound.Beep();
                FocusSearch();
                return;
            }

            if (IsDown(VirtualKey.Control) && CanMark(index))
            {
                var marks = _marked.Count == 0 && CanMark(_selected) && _selected != index ? new HashSet<string> { Model!.Results[_selected].Id } : new HashSet<string>(_marked);
                var id = Model!.Results[index].Id;
                if (!marks.Remove(id))
                {
                    marks.Add(id);
                }

                _markAnchor = index;
                ApplyMarks(marks);
            }
            else if (IsDown(VirtualKey.Shift) && CanMark(index))
            {
                var anchor = _markAnchor >= 0 ? _markAnchor : _selected;
                MarkRange(anchor, index);
                _markAnchor = anchor;
            }
            else
            {
                ClearMarks();
            }

            Select(index, MotionCurve.Glide);
            // 点完把焦点放回搜索框（同剪贴板面板）：列表的 ScrollViewer 松手时会试着把焦点拿过去，
            // 焦点不在搜索框，点选之后按 Enter 就不一定打得开（issue #66）。
            FocusSearch();
        };
        _list.ItemDoubleTapped += id =>
        {
            if (Model is { } model && model.Results.FindIndex(item => item.Id == id) is >= 0 and var index)
            {
                Select(index, MotionCurve.Instant);
                model.KeyRepeat = false;
                model.Execute(model.Results[index]);
                AfterAction();
            }
        };
        _list.ItemRightTapped += OnItemRightTapped;
        _list.ItemDragStarting += (index, args) =>
        {
            if (Model is { } model && index < model.Results.Count)
            {
                var item = model.Results[index];
                LauncherDrag.Start(args, ListHost, LauncherModel.Dragged(item, MarkedItems), IconFor(item));
            }
            else
            {
                args.Cancel = true;
            }
        };
        // 放成了（对方收了）才收起；拖回来、Esc、对方不收都不收面板（mac）
        _list.ItemDropCompleted += result =>
        {
            if (result != Windows.ApplicationModel.DataTransfer.DataPackageOperation.None)
            {
                Model?.DidDrop();
            }
        };

        // 空闲两分钟后放掉缓存的图标位图，下次打开再按需解码。
        IdleReclaimer.Register(ReleaseCaches);
    }

    public event Action? CloseRequested;

    public event Action? SettingsRequested;

    /// <summary>内容高度变了（DIP，是否带动画）：浮层窗口据此改高度、顶边不动。</summary>
    public event Action<double, bool>? HeightRequested;

    /// <summary>搜索框的占位（PLAN-v29 L1，mac a200851e「搜索 App、算式；空格开头搜文件」，App 在 Windows 上叫应用）。</summary>
    private static string Placeholder => T("搜索应用、算式；空格开头搜文件");

    private TextBox SearchBox => SearchLineControl.Box;

    private static LauncherModel? Model => LauncherModel.Instance;

    private LauncherItem? SelectedItem
        => Model is { } model && _selected >= 0 && _selected < model.Results.Count ? model.Results[_selected] : null;

    /// <summary>空闲回收：放掉暂时不用的图标位图。</summary>
    public void ReleaseCaches()
    {
        _icons.Clear();
        _pathIcons.Clear();
        Log.Info("launcher.caches-released");
    }

    /// <summary>按当前结果算出来的面板高度（mac height(for:)）。</summary>
    public double ContentHeightDip
    {
        get
        {
            if (Model is not { } model)
            {
                return LauncherListLayout.SearchHeight + LauncherListLayout.BarHeight;
            }

            if (!ShowsBar)
            {
                return LauncherListLayout.SearchHeight;
            }

            // 脚本那一页：搜索线 + 320 + 底栏（mac height(for:) 的 review / output）；录快捷键那一页是 104
            if (model.Page is not null)
            {
                return LauncherListLayout.SearchHeight + LauncherListLayout.PageHeight + LauncherListLayout.BarHeight;
            }

            if (model.HotKeyEdit is not null)
            {
                return LauncherListLayout.SearchHeight + LauncherListLayout.HotKeyHeight + LauncherListLayout.BarHeight;
            }

            var heights = model.Results.Select(item => LauncherListLayout.HeightOf(item.Kind)).ToList();
            // 拖下边定的最多几行（PLAN-v14 V10，null = 默认 8.5）；打不开那一行另加 28（mac height(for:)）
            return LauncherListLayout.PanelHeight(
                heights, GroupCount, model.ShowsEmptyText, _palette.IsOpen ? _paletteHeight : 0,
                PanelMetrics.StoredRows(SettingsService.Current.LauncherPanelRows) ?? LauncherListLayout.VisibleRows,
                model.PinnedRows) +
                (model.Error is null ? 0 : LauncherListLayout.ErrorHeight);
        }
    }

    /// <summary>这次结果有几个分组标题（拖下边换算行数用）。</summary>
    public int GroupCount => Model?.Groups.Count ?? 0;

    /// <summary>固定着的面包屑那一行和下面的列表之间有没有线（0 或 1）：拖下边换算行数时也要算它。</summary>
    public int DividerCount => Model is { PinnedRows: > 0 } model && model.Results.Count > model.PinnedRows ? 1 : 0;

    /// <summary>
    /// 底栏露不露：空首页（第一次用、收藏和常用都没有）没有选中项可说，留着就是搜索线下面一截空白，整条收起、
    /// 连搜索线底下的发丝线一起（面板只剩搜索线）。有就地提示、「更新到 x」时照常露出来。
    /// </summary>
    private bool ShowsBar => Model is not { } model || model.Results.Count > 0 || model.ShowsEmptyText || _palette.IsOpen ||
                             Footer.HasNotice || UpdateService.OfferedVersion is not null || model.Error is not null ||
                             model.Page is not null || model.HotKeyEdit is not null;

    /// <summary>
    /// 打不开那一行（PLAN-v41 复查 L23，mac model.error）：出现时 settle 淡入，清掉时直接收（打字是热路径）。
    /// </summary>
    private void ApplyError()
    {
        var error = Model?.Error;
        var shown = ErrorRow.Visibility == Visibility.Visible;
        if (error is null)
        {
            ErrorRow.Visibility = Visibility.Collapsed;
            return;
        }

        var danger = Theme.Brush("Kitty.Danger", Windows.UI.Color.FromArgb(255, 196, 43, 28));
        ErrorIcon.Foreground = danger;
        ErrorText.Foreground = danger;
        ErrorText.Text = error;
        ErrorRow.Visibility = Visibility.Visible;
        if (!shown)
        {
            // 淡入，下面的让位，都是 settle（mac .transition(.opacity) + animation(settle, value: error)）
            Motion.Crossfade(ErrorRow, show: true, fromZero: true, animate: true);
            Motion.HeightFrom(ErrorRow, 0, LauncherListLayout.ErrorHeight, MotionCurve.Settle);
            Announce(error);
        }
    }

    private void ApplyBar()
    {
        var shows = ShowsBar;
        FooterRow.Height = new GridLength(shows ? LauncherListLayout.BarHeight : 0);
        Footer.Visibility = shows ? Visibility.Visible : Visibility.Collapsed;
        SearchLineControl.ShowHairline(shows);
    }

    /// <summary>
    /// 模型的回调接到这块面板上：每次呼出都接一次（截图自检会另建几块面板、把回调接走，真正那块再呼出时要接回来）。
    /// </summary>
    private void Wire()
    {
        if (Model is not { } model)
        {
            return;
        }

        model.HidePanel = () => CloseRequested?.Invoke();
        model.ReplaceQuery = text =>
        {
            SearchBox.Text = text;
            SearchBox.SelectionStart = text.Length;
        };
        model.ShowBarNotice = (text, actionText, action, success) =>
        {
            Footer.ShowNotice(text, actionText, action, success);
            // 从常用里移除了最后一项：首页空了，提示还得有地方显示。
            // ponytail: 提示 5 s 后退了，底栏要等下一次重画才收起；要马上收就给 PanelFooter 加一个提示退场的事件。
            ApplyBar();
            HeightRequested?.Invoke(ContentHeightDip, false);
        };
        model.Announce = Announce;
        model.PageChanged = OnPageChanged;
        model.HotKeyEditChanged = OnHotKeyEditChanged;
        model.RowsRemoving = removed => _list.BeginRemoving(removed);
        model.RowsRemoved = () =>
        {
            if (_active)
            {
                // 选中停在原来的位置：删的是它，就是顶上来的那一行（mac selection 不动）
                var index = Math.Min(_selected, model.Results.Count - 1);
                Render(index >= 0 ? model.Results[index].Id : null, resetScroll: false);
                _list.EndRemoving();
            }
        };
        model.ResultsChanged = keep =>
        {
            if (_active)
            {
                Render(keep ?? (model.UserMovedSelection ? _selectedId : null), resetScroll: false);
            }
        };
    }

    public void OnShown()
    {
        Wire();
        _active = true;
        _footerKey = string.Empty;
        _footerPhase = null;
        _alternate = LauncherAlternate.None;
        Footer.HideNotice();
        SetKeyHints(false);
        if (Model is not { } model)
        {
            return;
        }

        model.PrepareForShow();
        ApplyInputScope();
        SetSearchQuietly(model.Query);
        Render(model.KeptSelection, resetScroll: true);
        if (model.ResumesQuery)
        {
            // 接着上次的查询：字全选着，直接打字就替换（mac）。
            SearchBox.SelectAll();
        }

        FocusSearch();
    }

    public void OnHidden()
    {
        ScreenReader.Cancel();
        _active = false;
        Model?.DidHide(SelectedItem?.Id);
        _palette.Close();
        SetSearchQuietly(string.Empty);
        _selected = -1;
        _selectedId = null;
        _keyHintTimer.Stop();
        _shiftTimer.Stop();
        // Ctrl+数字打开东西后松开 Ctrl 那一下到不了这里：键帽在这里收掉，不然下次呼出每行还画着
        SetKeyHints(false);
        _list.SetItems(new LauncherListLayout(Array.Empty<double>(), Array.Empty<int>()), new Dictionary<int, string>(), -1,
            _ => throw new InvalidOperationException());
        Present(_list, animate: false);
        Footer.HideNotice();
    }

    /// <summary>
    /// 列表、脚本那一页、录快捷键那一页互相换（mac pagePhase + .transition(.opacity)，settle）：来的从 0 淡入、走的同时淡出，走完再收掉。
    /// </summary>
    private void Present(FrameworkElement view, bool animate)
    {
        var old = _front;
        _front = view;
        view.IsHitTestVisible = true;
        if (old == view)
        {
            return;
        }

        // 还在淡出的（换过去马上又换回来）从眼下的样子接着走
        var fresh = view.Visibility != Visibility.Visible;
        view.Visibility = Visibility.Visible;
        old.IsHitTestVisible = false;
        // 走的那一页先停手（录制框恢复热键、输出页的计时停下），样子留着淡完
        if (old == _hotKeyPage)
        {
            _hotKeyPage.Recorder?.Stop();
        }

        Motion.Crossfade(view, show: true, fromZero: fresh, animate);
        Motion.Crossfade(old, show: false, fromZero: false, animate, () =>
        {
            if (_front == old)
            {
                return;
            }

            old.Visibility = Visibility.Collapsed;
            if (old is ScriptPageView page)
            {
                page.Hide();
            }
            else if (old == _hotKeyPage)
            {
                _hotKeyPage.Hide();
            }
        });
    }

    /// <summary>录快捷键那一页开了 / 关了（mac hotKeyEdit）：一出来就在录，键盘交给录制框；关了还给搜索框。</summary>
    private void OnHotKeyEditChanged()
    {
        if (!_active || Model is not { } model)
        {
            return;
        }

        if (model.HotKeyEdit is not { } edit)
        {
            if (_front == _hotKeyPage)
            {
                Present(_list, animate: true);
                Render(_selectedId, resetScroll: false);
                FocusSearch();
            }

            return;
        }

        CloseMenu();
        ClearMarks();
        var context = new LauncherRowContext(edit.Item.Subtitle, false, false, KindName(edit.Item), null, IconFor(edit.Item));
        _hotKeyPage.Show(edit, new LauncherRowView(edit.Item, 0, context));
        Present(_hotKeyPage, animate: true);
        EmptyText.Visibility = Visibility.Collapsed;
        _footerKey = string.Empty;
        UpdateFooter();
        ApplyBar();
        HeightRequested?.Invoke(ContentHeightDip, true);
        // 菜单收起时会把键盘还给搜索框，排在它后面再开始录
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Model?.HotKeyEdit == edit)
            {
                _hotKeyPage.Begin();
            }
        });
    }

    private bool FromHotKeyPage(RoutedEventArgs e)
    {
        for (var node = e.OriginalSource as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node == _hotKeyPage)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 录快捷键那一页的按键（mac handleHotKeyCommand）：录着时都归录制框；没在录时 Esc、Enter 回列表，↑↓ Tab 不做事，打字照常（回到结果）。
    /// 返回 true = 别再当列表的键。
    /// </summary>
    private bool HandleHotKeyPageKey(KeyRoutedEventArgs e, LauncherModel model, bool control, bool plain)
    {
        if (model.HotKeyEdit is null)
        {
            return false;
        }

        if (_hotKeyPage.Recorder is { IsRecording: true })
        {
            return true;
        }

        switch (e.Key)
        {
            // 录上的那一下（可能就是 Ctrl+Enter）、Esc 停录的那一下还没松手时的自动连发都不算，带着修饰键的 Enter 也不算
            case VirtualKey.Enter when _hotKeyPage.Recorder?.Reassign is { } reassign:
                e.Handled = true;
                if (plain && !e.KeyStatus.WasKeyDown)
                {
                    reassign();
                }

                return true;
            case VirtualKey.Escape or VirtualKey.Enter:
                e.Handled = true;
                if (!e.KeyStatus.WasKeyDown && (plain || e.Key == VirtualKey.Escape))
                {
                    model.CloseHotKeyEdit();
                }

                return true;
            case VirtualKey.Up or VirtualKey.Down or VirtualKey.Tab:
                e.Handled = true;
                return true;
            case VirtualKey.W when control:
            case (VirtualKey)188 when control:
                return false;
            default:
                return true;
        }
    }

    /// <summary>
    /// 脚本那一页出来 / 长了 / 收掉（mac pagePhase）：列表和那一页交叉淡变（settle）；输出一行行冒出来时只换字、不动画。
    /// </summary>
    private void OnPageChanged()
    {
        if (!_active || Model is not { } model)
        {
            return;
        }

        var was = _front is ScriptPageView;
        if (model.Page is not { } page)
        {
            if (was)
            {
                Present(_list, animate: true);
                Render(_selectedId, resetScroll: false);
                FocusSearch();
            }

            return;
        }

        CloseMenu();
        // 看全文按了运行：输出装进另一张，两张交叉淡变；输出一行行冒出来、重跑还是同一张，当场换字
        if (was && _page.IsReview is { } review && review != page.IsReview)
        {
            (_page, _sparePage) = (_sparePage, _page);
        }

        // 先露出来再换内容：收着时滚动区不排版，回不到顶上
        Present(_page, animate: true);
        _page.Show(page);
        EmptyText.Visibility = Visibility.Collapsed;

        _footerKey = string.Empty;
        UpdateFooter();
        ApplyBar();
        if (!was)
        {
            HeightRequested?.Invoke(ContentHeightDip, AnimatesHeight);
        }

        if (page.IsReview && !page.IsRunnable)
        {
            // 看全文刚出来那 1 秒「运行」是灰的：到点再画一次底栏（mac isSettled）
            OneShotTimer.Run(DispatcherQueue, TimeSpan.FromMilliseconds(LauncherModel.ReviewDwellMs + 50), () =>
            {
                if (Model?.Page == page)
                {
                    _footerKey = string.Empty;
                    UpdateFooter();
                }
            });
        }
    }

    /// <summary>脚本那一页的按键（mac handleCommand 在 review / output 时）：返回 true = 已经处理。</summary>
    private bool HandlePageKey(KeyRoutedEventArgs e, LauncherModel model, bool control, bool plain)
    {
        if (model.Page is not { } page)
        {
            return false;
        }

        var controlOnly = control && !IsDown(VirtualKey.Shift) && !IsDown(VirtualKey.Menu);
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                if (page.IsReview)
                {
                    model.CancelReview();
                }
                else
                {
                    model.CloseOutput();
                }

                return true;
            // 按住不放的自动连发不算（mac handleReviewCommand / handleOutputCommand）：打开这一页的那一下连发过来不能放行下载来的脚本，
            // 跑得快的脚本跑完时也不能把输出粘贴出去；带着修饰键的也不算。两种都吞掉、不响
            case VirtualKey.Enter when e.KeyStatus.WasKeyDown || !plain:
                e.Handled = true;
                return true;
            case VirtualKey.Enter:
                e.Handled = true;
                if (page.IsReview)
                {
                    model.ApproveReview();
                }
                else
                {
                    model.PasteOutput();
                }

                AfterAction();
                return true;
            // 只认 Ctrl 本身（mac modifiers == .command）：Ctrl+Shift+C、Ctrl+Alt+R 这些不做
            case VirtualKey.C when controlOnly && !page.IsReview && SearchBox.SelectionLength == 0:
                e.Handled = true;
                model.CopyOutput();
                return true;
            case VirtualKey.R when controlOnly && !page.IsReview:
                e.Handled = true;
                // 按住不放的自动连发不算：一秒起十几个进程（mac 同）
                if (!e.KeyStatus.WasKeyDown)
                {
                    model.RerunOutput();
                }

                return true;
            case VirtualKey.Up or VirtualKey.Down:
                e.Handled = true;
                _page.Scroll(e.Key == VirtualKey.Down ? 1 : -1);
                return true;
            case VirtualKey.PageUp or VirtualKey.PageDown:
                e.Handled = true;
                _page.Scroll(e.Key == VirtualKey.PageDown ? 2 : -2);
                return true;
            case VirtualKey.Tab:
                e.Handled = true;
                return true;
            case VirtualKey.W when control:
            case (VirtualKey)188 when control:
                return false;
            default:
                // Ctrl+1–9、Ctrl+D、Ctrl+T 这些对着藏在后面的行的键都不做；打字、剪切复制粘贴照常归搜索框（mac handleKeyEquivalent）
                return true;
        }
    }

    public void FocusSearch()
    {
        if (!SearchBox.Focus(FocusState.Programmatic))
        {
            _ = FocusManager.TryFocusAsync(SearchBox, FocusState.Programmatic);
        }
    }

    /// <summary>调试 / 从别处带查询打开（截图和手测用）。</summary>
    public void SetQuery(string query)
    {
        if (Model is not { } model)
        {
            return;
        }

        SetSearchQuietly(query);
        model.Search(query);
        Render(null, resetScroll: true);
        FocusSearch();
    }

    // ---- 自检档的操作脚本（LauncherProbe）：像用户一样改搜索框、挪选中、按 Enter，走的是同一条代码路，不合成按键。

    /// <summary>改搜索框里的字（TextChanged 照常异步发，和打字一样触发搜索）。</summary>
    internal void ProbeType(string text)
    {
        SearchBox.Text = text;
        SearchBox.SelectionStart = text.Length;
    }

    internal string ProbeText => SearchBox.Text;

    internal void ProbeMove(int delta) => MoveSelection(delta, repeat: false);

    /// <summary>自检（ListTopProbe）：列表滚到哪了 / 像滚轮那样滚过去。</summary>
    internal (double Offset, double Drawn, double Viewport, double Extent) ScrollState => _list.ScrollState;

    internal void WheelForProbe(double offset) => _list.WheelForProbe(offset);

    /// <summary>自检（MotionScreenProbe.Launch）：当成指针停在第 index 行上、按住了 Ctrl；再用同一批结果重画一遍列表。</summary>
    internal void ProbeHover(int index, bool keys)
    {
        _list.HoverForProbe(index);
        SetKeyHints(keys);
    }

    internal void ProbeRefresh() => Render(_selectedId, resetScroll: false);

    /// <summary>Enter（没有修饰键）。</summary>
    /// <summary>自检：开 / 关 Ctrl+K 菜单（同按 Ctrl+K，PLAN-v20 L2）。</summary>
    internal void ProbeActions() => ToggleActions();

    internal void ProbeEnter()
    {
        if (Model is not { } model || SelectedItem is not { } item)
        {
            return;
        }

        model.KeyRepeat = false;
        model.Execute(item);
        AfterAction();
    }

    /// <summary>自检：给选中的那一行开录快捷键页 / 关掉（MotionScreenProbe.Launch）。</summary>
    internal void ProbeEditHotKey()
    {
        if (Model is { } model && SelectedItem is { } item && model.HotKeyTarget(item) is { } edit)
        {
            model.EditHotKey(edit);
        }
    }

    internal void ProbeCloseHotKey() => Model?.CloseHotKeyEdit();

    internal void ProbeToggleHidden() => TogglePathHidden();

    internal void ProbeGoUp() => GoUp();

    /// <summary>自检：把选中的那一行从列表里拿掉（同移到回收站之后，不碰文件）。</summary>
    internal void ProbeRemoveSelected()
    {
        if (Model is { } model && SelectedItem is { } item)
        {
            model.RemoveRows(new HashSet<string> { item.Id });
        }
    }

    /// <summary>自检：搜索线下面那一行「打不开」（同地址不成样子时）。</summary>
    internal void ProbeError()
    {
        Model?.ProbeError();
        AfterAction();
    }

    /// <summary>自检里晚一点再摆的那一步（拿着它，不然计时器还没到点就被回收了）。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _probeTimer;

    /// <summary>截图自检摆状态（UiSnapshotProbe）：launcher-home / -calc / -kill / -empty / -actions / -keys。</summary>
    public void ApplyProbeState(string name)
    {
        switch (name)
        {
            case "launcher-home":
                SetQuery(string.Empty);
                break;
            // 路径模式（PLAN-v26 L1、L3）：系统自带的壁纸文件夹（截图里没有个人的东西）；文件夹在后台读，读到了再勾两行、开 Ctrl+K
            case "launcher-path":
                SetQuery(@"C:\Windows\Web\");
                break;
            case "launcher-path-filter":
                SetQuery(@"C:\Windows\Web\sc");
                break;
            case "launcher-path-multi":
                SetQuery(@"C:\Windows\Web\");
                var later = _probeTimer = DispatcherQueue.CreateTimer();
                later.Interval = TimeSpan.FromMilliseconds(900);
                later.IsRepeating = false;
                later.Tick += (_, _) =>
                {
                    MarkRange(1, 2);
                    ToggleActions();
                };
                later.Start();
                break;
            case "launcher-calc":
                SetQuery("10 km to mi");
                break;
            case "launcher-kill":
                SetQuery("kill ");
                break;
            case "launcher-port":
                SetQuery("port ");
                break;
            case "launcher-empty":
                SetQuery("zzqqxxyy");
                break;
            case "launcher-prompt":
                SetQuery("g");
                break;
            case "launcher-actions":
                SetQuery("a");
                ToggleActions();
                break;
            case "launcher-actions-builtin":
                // 内置动作的 Ctrl+K：第一行的图标是字体图标，不是功能图标那一串路径
                SetQuery("剪贴板");
                ToggleActions();
                break;
            case "launcher-calc-actions":
                // 计算结果的 Ctrl+K：「复制十六进制」右边那行小字（三级文字）。
                SetQuery("0xFF + 1");
                ToggleActions();
                break;
            case "launcher-keys":
                SetQuery("a");
                SetKeyHints(true);
                break;
            // 0.1.1 功能图标（HANDTEST 799）：内置动作和 fy 行首的色块。搜的词是中文：英文界面里照样搜得到（PLAN-v37 C 搜索中英都认）
            case "launcher-icons-shot":
                SetQuery("截图");
                break;
            case "launcher-icons-clip":
                SetQuery("剪贴板");
                break;
            case "launcher-icons-record":
                SetQuery("录");
                break;
            case "launcher-icons-home":
                SetQuery("主界面");
                break;
            case "launcher-icons-fy":
                SetQuery("fy hello");
                break;
            // PLAN-v12 N1 货币候选（HANDTEST 924，PLAN-v16 V5 补拍）：「转」后面打了一半的货币名。
            case "launcher-currency":
                SetQuery("100 美元 转 英");
                break;
            default:
                SetQuery("a");
                break;
        }
    }

    /// <summary>设置 › 启动器「呼出时切到英文输入法」（L1）：搜索框的输入范围设成半角字母数字，输入法在这个框里默认英文，不动系统设置。</summary>
    private void ApplyInputScope()
    {
        var scope = new InputScope();
        scope.Names.Add(new InputScopeName(SettingsService.Current.LauncherRomanInput
            ? InputScopeNameValue.AlphanumericHalfWidth
            : InputScopeNameValue.Default));
        SearchBox.InputScope = scope;
    }

    // ---- 搜索和渲染

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        // 组字时不搜；删空了要搜（回到收藏 / 常用、菜单的过滤词清空），所以不挡空串。
        if (!_active || _suppressSearch || _composing)
        {
            return;
        }

        if (_palette.IsOpen)
        {
            _palette.SetFilter(SearchBox.Text);
            return;
        }

        // 字和模型的查询一样就不重搜：WinUI 的 TextChanged 是异步发的，SetSearchQuietly 那个开关拦不住它，
        // 不拦的话呼出时接着上次的查询、关掉 Ctrl+K 菜单这几处会再搜一遍、选中跳回第一行。
        if (Model is not { } model || SearchBox.Text == model.Query)
        {
            return;
        }

        if (model.CanUndoForget)
        {
            Footer.HideNotice();
        }

        // 看全文、录快捷键、全部输出那一页开着时打了字：回到结果（看全文的不跑；还在跑的停掉，同 Esc，mac 清搜索框时同）
        model.CancelReview();
        model.CloseOutput();
        model.CloseHotKeyEdit();
        model.UserMovedSelection = false;
        ClearMarks();
        _typedAt = Environment.TickCount64;
        model.Search(SearchBox.Text);
        Render(null, resetScroll: true);
    }

    /// <summary>上一次改搜索框的时刻（TickCount64 的毫秒）。</summary>
    private long _typedAt;

    /// <summary>
    /// 面板改高度带不带动画（mac model.resize：!showsActions && !isTyping）：打字引起的（连第一个字、慢慢打、输入法上字，PLAN-v49 L3.6）
    /// 和 Ctrl+K 菜单开着时直接到位；停下来之后才到的（文件、菜单项、外网地址、汇率）照常动画。
    /// </summary>
    private bool AnimatesHeight
        => !_palette.IsOpen && !LauncherListLayout.IsTyping(_typedAt, Environment.TickCount64);

    /// <summary>改搜索框里的字但不触发搜索（呼出、开关菜单时）。</summary>
    private void SetSearchQuietly(string text)
    {
        _suppressSearch = true;
        SearchBox.Text = text;
        SearchBox.SelectionStart = text.Length;
        _suppressSearch = false;
    }

    /// <summary>按模型的结果重画列表：keepId 那一项还在就留在它上面（上膛的那一项优先），否则回到第一行。</summary>
    private void Render(string? keepId, bool resetScroll)
    {
        if (Model is not { } model)
        {
            return;
        }

        var results = model.Results;
        var heights = results.Select(item => LauncherListLayout.HeightOf(item.Kind)).ToList();
        var layout = new LauncherListLayout(heights, model.Groups.Select(group => group.Row).ToList(), model.PinnedRows);
        var titles = new Dictionary<int, string>();
        foreach (var group in model.Groups)
        {
            titles.TryAdd(group.Row, group.Title);
        }

        var keep = model.ArmedId ?? keepId;
        var index = keep is null ? -1 : results.FindIndex(item => item.Id == keep);
        if (index < 0 && keep is not null && model.InPathMode)
        {
            // 手打的路径大小写可以和盘上的不一样
            index = results.FindIndex(item => string.Equals(item.Id, keep, StringComparison.OrdinalIgnoreCase));
        }

        _selected = index >= 0 ? index : results.Count > 0 ? 0 : -1;
        _selectedId = _selected >= 0 ? results[_selected].Id : null;
        _pendingHosts.Clear();
        _pendingPaths.Clear();
        // 后台结果换了一批（文件到了、读完了文件夹、删掉了几项）：勾着的还在的留着
        _marked.IntersectWith(results.Select(item => item.Id));
        if (_marked.Count == 0)
        {
            _markAnchor = -1;
        }

        _list.SetItems(layout, titles, _selected, BuildRow);
        // 那一页已经不在了（收起、粘贴、复制时模型直接清掉的）
        if (model.Page is null && model.HotKeyEdit is null)
        {
            Present(_list, animate: true);
        }

        var listed = _front == _list;
        if (listed)
        {
            _list.Visibility = results.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        EmptyText.Text = model.EmptyText;
        EmptyText.Visibility = model.ShowsEmptyText && listed ? Visibility.Visible : Visibility.Collapsed;
        if (resetScroll)
        {
            _list.ScrollToTop();
        }

        // 从头看的那几次（呼出、打字）选中的就是第一行：已经在顶上了，不再按视口算——这时的视口还是上一次的高度，会算出「放不下」往下滚
        if (_selected > 0 || (_selected == 0 && !resetScroll))
        {
            _list.Reveal(_selected);
        }

        _footerKey = string.Empty;
        UpdateFooter();
        ApplyError();
        ApplyBar();
        HeightRequested?.Invoke(ContentHeightDip, AnimatesHeight);
        LoadSiteIcons();
        LoadPathIcons();
    }

    private LauncherRowView BuildRow(int index)
    {
        var item = Model!.Results[index];
        var row = new LauncherRowView(item, index, Context(item, index), GoToPath, TogglePathHidden) { CanDrag = LauncherModel.CanDrag(item) };
        if (_marked.Contains(item.Id))
        {
            row.SetMarked(true);
        }

        // 滚出来的新行要的网站图标、文件图标也攒成一批去查（Render 末尾那一次只管得到当时建好的行）。
        if ((_pendingHosts.Count > 0 || _pendingPaths.Count > 0) && !_iconLoadQueued)
        {
            _iconLoadQueued = true;
            DispatcherQueue.TryEnqueue(() =>
            {
                _iconLoadQueued = false;
                LoadSiteIcons();
                LoadPathIcons();
            });
        }

        return row;
    }

    /// <summary>
    /// 点面包屑的一截、文件夹行尾的箭头，和往上走的几个键：搜索框换成那个文件夹，往上走时选中来的那一支（开着的 Ctrl+K 菜单说的是原来那一行，
    /// 先收起，mac goToPath）。当场搜：晚到的 TextChanged 看见字和查询一样就不再搜，选中不会被冲回第一行。
    /// </summary>
    private void GoToPath(string path)
    {
        if (Model is not { } model)
        {
            return;
        }

        CloseMenu();
        _list.ForgetTap();
        SetSearchQuietly(path);
        if (model.CanUndoForget)
        {
            Footer.HideNotice();
        }

        model.UserMovedSelection = false;
        ClearMarks();
        _typedAt = Environment.TickCount64;
        var branch = model.GoToPath(path);
        Render(branch, resetScroll: true);
        // 已经选中的就当自己挪过（mac reselect）；还没读到的由模型记着，读到了再选
        model.UserMovedSelection = branch is not null && string.Equals(_selectedId, branch, StringComparison.OrdinalIgnoreCase);
        FocusSearch();
    }

    /// <summary>Shift+Tab、Ctrl+↑（资源管理器习惯的 Alt+↑ 也认）、路径末尾的 \ 后面按 Backspace：回上一级；到了根响一声（mac goUpPath）。</summary>
    private void GoUp()
    {
        if (Model?.PathAbove is { } up)
        {
            GoToPath(up);
        }
        else
        {
            SystemSound.Beep();
        }
    }

    /// <summary>Backspace 退一级要抢在搜索框前面（冒泡上来时它已经删掉一个字了）；光标不在末尾、选着字、拼音没上屏时照常归它。</summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Back && _active && !_composing && !_palette.IsOpen && CaretAtEnd && !IsDown(VirtualKey.Control) &&
            !IsDown(VirtualKey.Menu) && Model is { Page: null, GoesUpOnDelete: true })
        {
            e.Handled = true;
            GoUp();
        }
    }

    /// <summary>行尾的眼睛 / Ctrl+Shift+.：选中留在原来那一项。</summary>
    private void TogglePathHidden()
    {
        CloseMenu();
        _list.ForgetTap();
        Model?.TogglePathHidden(_selectedId);
        FocusSearch();
    }

    /// <summary>
    /// 按快捷键跑一条要在启动器里接着做的（LauncherCommandKeys）：选中那一行、按一下 Enter（上膛、补关键词、先看全文都在模型的 Execute 里）。
    /// </summary>
    internal void ExecuteRow(LauncherKind kind, string target)
    {
        if (Model is not { } model)
        {
            return;
        }

        var index = model.Results.FindIndex(item => item.Kind == kind && string.Equals(item.Target, target, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return;
        }

        Select(index, MotionCurve.Instant);
        model.KeyRepeat = false;
        model.Execute(model.Results[index]);
        AfterAction();
    }

    private LauncherRowContext Context(LauncherItem item, int index)
    {
        var model = Model!;
        var selected = index == _selected;
        var armed = model.IsArmed(item);
        var alternate = selected ? model.AlternateSubtitle(item, _alternate) : null;
        var hotKey = selected && item.HotKeyAction is { } action && !_showKeyHints
            ? ShellRuntime.Instance?.HotKeys.ShortcutFor(action)
            : null;
        return new LauncherRowContext(
            alternate ?? item.Subtitle,
            alternate is not null && !armed,
            armed,
            KindName(item),
            hotKey,
            IconFor(item),
            CheckOf(index));
    }

    /// <summary>多选时这一行行首那一格（mac LauncherRow.check）：不在多选是 null，不能勾的留空位。</summary>
    private LauncherCheck? CheckOf(int index)
        => _marked.Count == 0 || Model is not { } model || index < 0 || index >= model.Results.Count
            ? null
            : !CanMark(index)
                ? LauncherCheck.Blank
                : _marked.Contains(model.Results[index].Id) ? LauncherCheck.Checked : LauncherCheck.Unchecked;

    private static string KindName(LauncherItem item)
        => item.Note ?? (item.Kind == LauncherKind.Path
            ? LauncherText.FileKindTitle(item.Target, item.IsFolder)
            : PanelFooterText.LauncherKindName(item.Kind, item.Target));

    /// <summary>某一行的副标题 / 快捷键键帽按现在的选中、上膛、修饰键重算（不重建整行）。</summary>
    private void RefreshRow(int index)
    {
        if (Model is not { } model || index < 0 || index >= model.Results.Count || _list.RowAt(index) is not { } row)
        {
            return;
        }

        var context = Context(model.Results[index], index);
        row.SetSubtitle(context.Subtitle, context.SubtitleIsAlternate, context.Armed);
        row.SetHotKey(context.HotKey);
    }

    /// <summary>换选中：撤掉上膛、不能再撤销移除，高亮滑过去、露出这一行，底栏跟着换。</summary>
    private void Select(int index, MotionCurve curve)
    {
        if (Model is not { } model || index < 0 || index >= model.Results.Count)
        {
            return;
        }

        var old = _selected;
        var disarmed = model.Disarm();
        if (model.CanUndoForget)
        {
            Footer.HideNotice();
        }

        model.DropUndo();
        _selected = index;
        _selectedId = model.Results[index].Id;
        _list.SetSelection(index, curve);
        _list.Reveal(index, curve);
        RefreshRow(old);
        RefreshRow(index);
        if (disarmed || old != index)
        {
            UpdateFooter();
        }
    }

    /// <summary>↑↓：单按到头绕回去，按住连发到头就停（ListStep）；停在头上的那几下连多选、上膛都不动（mac move）。</summary>
    private void MoveSelection(int delta, bool repeat)
    {
        if (Model is not { } model || model.Results.Count == 0)
        {
            return;
        }

        var index = ListStep.Next(Math.Max(0, _selected), delta, model.Results.Count, repeat);
        if (repeat && index == _selected)
        {
            return;
        }

        ClearMarks();
        model.UserMovedSelection = true;
        // 连发不动画（mac：键盘单按 snap、连发 instant）。
        Select(index, repeat ? MotionCurve.Instant : MotionCurve.Snap);
        // 焦点一直在搜索框，行上的选中读屏看不到：说出选中了什么（PLAN-v30 §3，mac A1：标题，种类）
        var item = model.Results[index];
        ScreenReader.AnnounceSettled(this, () => item.Title, () => KindName(item));
    }

    /// <summary>执行了一下但面板还开着（上膛了、补全了、响了一声）：上膛的那一项选中、副标题换成确认提示、底栏换危险色。</summary>
    private void AfterAction()
    {
        if (!_active || Model is not { } model)
        {
            return;
        }

        if (model.ArmedId is { } armed)
        {
            var index = model.Results.FindIndex(item => item.Id == armed);
            if (index >= 0 && index != _selected)
            {
                var old = _selected;
                _selected = index;
                _selectedId = armed;
                _list.SetSelection(index, MotionCurve.Snap);
                _list.Reveal(index, MotionCurve.Snap);
                RefreshRow(old);
            }
        }

        RefreshRow(_selected);
        _footerKey = string.Empty;
        UpdateFooter();
        if ((Model?.Error is not null) != (ErrorRow.Visibility == Visibility.Visible))
        {
            // 打不开那一行出来 / 收掉：面板跟着长高（mac 出现时 settle 展开）
            ApplyError();
            ApplyBar();
            HeightRequested?.Invoke(ContentHeightDip, true);
        }
    }

    // ---- 图标

    private ImageSource? IconFor(LauncherItem item)
    {
        string key;
        byte[]? bytes;
        switch (item.Kind)
        {
            case LauncherKind.Setting when SettingsExe is not null:
                // 系统设置的页：用「设置」应用的图标（mac 用系统设置 App 的图标）。取 SystemSettings.exe 的系统图标：
                // 开始菜单里那张商店 logo 四周留白很大，缩到 24 只剩一个小齿轮。
                key = "path:" + SettingsExe;
                bytes = PathIcon(SettingsExe);
                break;
            case LauncherKind.Setting:
                key = "settings-app";
                bytes = SettingsAppIcon();
                break;
            case LauncherKind.Url or LauncherKind.Search:
                if (LauncherText.Host(item.Target) is not { } host)
                {
                    return null;
                }

                bytes = SiteIcons.Peek(host, out var found);
                // 没查过浏览器图标库时先用的是链接预览那张：键分开，查到浏览器的那张后换得上（不被位图缓存挡住）。
                key = "site:" + host + (found ? ":browser" : ":preview");
                if (!found)
                {
                    _pendingHosts.Add(host);
                }

                break;
            case LauncherKind.App or LauncherKind.Window when item.IconData is { Length: > 0 } data:
                key = "app:" + item.Target;
                bytes = data;
                break;
            case LauncherKind.Script when item.IconData is { Length: > 0 } data:
                // 脚本头部写的图片（PLAN-v20 L1）：改了图片（长度变了）换一张
                key = "script:" + item.Target + ":" + data.Length;
                bytes = data;
                break;
            case LauncherKind.App or LauncherKind.Path:
                key = "path:" + item.Target;
                bytes = PathIcon(item.Target);
                break;
            case LauncherKind.Process when item.Process?.ExePath is { } exe:
                key = "path:" + exe;
                bytes = PathIcon(exe);
                break;
            case LauncherKind.MenuItem or LauncherKind.Window when item.IconPath is { } menuApp:
                // 前台程序的菜单项（PLAN-v32）、开着的窗口（PLAN-v55）：那个程序的图标
                key = "path:" + menuApp;
                bytes = PathIcon(menuApp);
                break;
            default:
                return null;
        }

        if (bytes is not { Length: > 0 })
        {
            return null;
        }

        if (_icons.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var image = new BitmapImage { DecodePixelWidth = 48 };
        _icons[key] = image;
        _ = LoadIconAsync(image, bytes);
        return image;
    }

    /// <summary>
    /// 文件、exe 的系统图标（按路径缓存；读不到的也记着，不反复读）。没读过的先空着、攒成一批去后台读：
    /// ShellIcons.LoadPng 里同步等 PNG 编码，在 UI 线程上调会把 UI 线程锁死（编码的续体要回 UI 线程）。
    /// </summary>
    private byte[]? PathIcon(string path)
    {
        if (_pathIcons.TryGetValue(path, out var cached))
        {
            return cached;
        }

        _pendingPaths.Add(path);
        return null;
    }

    /// <summary>这一轮布局要的文件 / exe 图标在线程池里读；读完记进缓存、重画一次。</summary>
    private void LoadPathIcons()
    {
        if (_pendingPaths.Count == 0)
        {
            return;
        }

        var paths = _pendingPaths.ToList();
        _pendingPaths.Clear();
        foreach (var path in paths)
        {
            _pathIcons[path] = null; // 读着的不再排进下一批
        }

        _ = LoadPathIconsAsync(paths, XamlRoot?.RasterizationScale ?? 1.0);
    }

    private async Task LoadPathIconsAsync(List<string> paths, double scale)
    {
        var loaded = await Task.Run(() => paths.Select(path => (Path: path, Bytes: ReadPathIcon(path, scale))).ToList());
        var any = false;
        foreach (var (path, bytes) in loaded)
        {
            _pathIcons[path] = bytes;
            any |= bytes is not null;
        }

        if (any && _active)
        {
            Render(_selectedId, resetScroll: false);
        }
    }

    private static byte[]? ReadPathIcon(string path, double scale)
    {
        try
        {
            return File.Exists(path) || Directory.Exists(path) ? ShellIcons.LoadPng(path, scale, 24) : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.path-icon-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>「设置」应用的 exe（没有就是 null，退回开始菜单里的商店 logo）。</summary>
    private static readonly string? SettingsExe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ImmersiveControlPanel", "SystemSettings.exe") is var exe &&
        File.Exists(exe)
            ? exe
            : null;

    private static byte[]? SettingsAppIcon()
        => AppCatalog.Instance?.Apps
            .FirstOrDefault(app => app.Target.Contains("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase))
            ?.IconData;

    /// <summary>这一轮布局报上来的网站主机攒成一批，在后台查本机浏览器的图标库；查到了再重画一次。</summary>
    private void LoadSiteIcons()
    {
        if (_pendingHosts.Count == 0)
        {
            return;
        }

        var hosts = _pendingHosts.ToList();
        _pendingHosts.Clear();
        SiteIcons.Load(hosts, () =>
        {
            if (_active)
            {
                Render(_selectedId, resetScroll: false);
            }
        });
    }

    private static async Task LoadIconAsync(BitmapImage image, byte[] bytes)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            await image.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.icon-failed {ex.GetType().Name}");
        }
    }

    // ---- 底栏

    /// <summary>
    /// 底栏的「更新到 x」（mac UpdateBarHint：arrow.down.circle.fill + brandInk 字，plain 按钮）；这份程序原地换不了时是「到发布页下载 x」，悬停写原因。
    /// HyperlinkButton 自带手形光标（mac .pointerStyle(.link)，同 BarNotice、主界面底栏那一枚）。
    /// </summary>
    private HyperlinkButton UpdateLink(string version)
    {
        var title = LauncherActions.UpdateTitle(version);
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        content.Children.Add(new FontIcon { Glyph = Glyphs.Download, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var accent = new SolidColorBrush(Theme.AccentTextColor);
        var button = new HyperlinkButton { Content = content, Foreground = accent };
        BarButton.Dress(button);
        // 悬停、按下不换字色
        button.Resources["HyperlinkButtonForegroundPointerOver"] = accent;
        button.Resources["HyperlinkButtonForegroundPressed"] = accent;
        button.Click += (_, _) =>
        {
            CloseRequested?.Invoke();
            LauncherActions.RunUpdate();
        };
        ToolTipService.SetToolTip(button, AutoUpdater.Obstacle ?? T("有新版本：下载并安装 {0}，装好自动重新打开", version));
        AutomationProperties.SetName(button, title);
        AutomationProperties.SetAutomationControlType(button, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Button);
        AutomationProperties.SetHelpText(button, AutoUpdater.Obstacle ?? T("有新版本，下载安装后自动重新打开"));
        return button;
    }

    /// <summary>
    /// 底栏（mac resultBar）：左边是选中项的种类（16 色块 + 种类名），多选时是「已选 N 个」「取消 Esc」；有新版本时后面多一枚「更新到 x」
    /// （下载图标 + 强调色字，没有键帽；没有选中项时只剩它），就地提示出来时都让开。右边「主动作 ↩」（上膛 / 强制的字和键帽是危险色，
    /// 参数没填够时不画成该按的主按钮）·「操作 Ctrl+K」。
    /// </summary>
    private void UpdateFooter()
    {
        if (Model is not { } model)
        {
            return;
        }

        // 换了页（列表、看全文、输出、录快捷键）和上面那一块一起交叉淡变（mac pagePhase）；同一页里换选中当场换
        var phase = model.Page is { } page ? page.IsReview ? 1 : 2 : model.HotKeyEdit is not null ? 3 : 0;
        var swaps = _footerPhase is { } last && last != phase;
        _footerPhase = phase;
        if (swaps)
        {
            _footerKey = string.Empty;
            Footer.Swap(() => BuildFooter(model));
        }
        else
        {
            BuildFooter(model);
        }
    }

    private void BuildFooter(LauncherModel model)
    {
        var item = SelectedItem;
        var update = UpdateService.OfferedVersion;
        if (model.Page is { } page)
        {
            UpdatePageFooter(page);
            return;
        }

        if (model.HotKeyEdit is not null)
        {
            UpdateHotKeyFooter(model);
            return;
        }

        var primary = item is null ? default : model.PrimaryAction(item);
        var inert = item is not null && model.IsMissingArguments(item);
        var marked = MarkedItems;
        var checkedCount = marked.Count;
        var many = checkedCount > 0 ? model.ManyTitle(marked) : string.Empty;
        var key = checkedCount > 0
            ? $"checked|{many}|{update}"
            : item is null
                ? "|" + update
                : $"{item.Kind}|{item.Note}|{item.Target}|{item.IsFolder}|{primary.Title}|{primary.Danger}|{inert}|{update}";
        if (key == _footerKey)
        {
            return;
        }

        _footerKey = key;
        Footer.ClearActions();

        if (checkedCount > 0)
        {
            // 多选（PLAN-v41 复查 L18，mac resultBar）：左边「已选 N 个」「取消 Esc」，右边「打开 N 个 ↩」（find 模式是「在资源管理器中显示 N 个」）
            // 「操作 Ctrl+K」；没有色块
            Footer.SetLeading(null);
            Footer.Status = T("已选 {0} 个", checkedCount);
            var cancel = PanelFooter.Verb(T("取消"), "Esc", primary: false, () =>
            {
                ClearMarks();
                FocusSearch();
            });
            AutomationProperties.SetName(cancel, T("取消多选"));
            Footer.SetExtra(Extra(cancel, update));
            Footer.AddVerb(many, "↩", primary: true, () =>
            {
                Model?.RunMany(MarkedItems);
                AfterAction();
            });
            Footer.AddVerb(T("操作"), "Ctrl+K", primary: false, ToggleActions);
            return;
        }

        Footer.SetExtra(Extra(null, update));

        if (item is null)
        {
            Footer.SetLeading(null);
            Footer.Status = string.Empty;
            return;
        }

        // 16 的色块放进和行图标一样宽（24）的格子：中心对上结果行的图标那一列（mac `.frame(width: 24)`）
        Footer.SetLeading(new Border
        {
            Width = 24,
            Child = KindTile.Create(KindTile.FamilyOf(item.Kind, item.Target), FooterGlyph(item), 16),
        });
        Footer.Status = KindName(item);
        var enter = Footer.AddVerb(primary.Title, "↩", primary: !inert, ExecuteSelected, primary.Danger);
        if (inert && BarButton.Label(enter) is StackPanel { Children.Count: > 0 } content && content.Children[0] is TextBlock verb)
        {
            // 参数没填够：Enter 只响一声，字也是次要色（mac inert）
            verb.Foreground = Theme.SecondaryText();
        }

        Footer.AddVerb(T("操作"), "Ctrl+K", primary: false, ToggleActions);
    }

    /// <summary>
    /// 脚本那一页的底栏（mac reviewBar / outputBar）：看全文是橙色盾牌「从网上下载的脚本」+「运行 ↩」（没看够 1 秒、看不全时灰着）「返回 Esc」；
    /// 输出是脚本色块「脚本输出」+ 跑着时「停止 Esc」，跑完「粘贴 ↩」「复制 Ctrl+C」「重跑 Ctrl+R」「返回 Esc」。
    /// </summary>
    private void UpdatePageFooter(ScriptPage page)
    {
        var model = Model!;
        var key = $"page|{page.IsReview}|{page.IsRunning}|{page.IsRunnable}|{page.Raw.Length > 0}|{model.CanRerunOutput}";
        if (key == _footerKey)
        {
            return;
        }

        _footerKey = key;
        Footer.ClearActions();
        Footer.SetExtra(null);
        Footer.SetLeading(new Border
        {
            Width = 24,
            Child = page.IsReview ? KindTile.Create("shortcut", Glyphs.Shield, 16) : KindTile.Create("command", Glyphs.TerminalFilled, 16),
        });
        Footer.Status = page.IsReview ? T("从网上下载的脚本") : T("脚本输出");
        if (page.IsReview)
        {
            var runnable = page.IsRunnable;
            var run = Footer.AddVerb(T("运行"), "↩", primary: runnable, () =>
            {
                model.ApproveReview();
                AfterAction();
            });
            run.IsEnabled = runnable;
            run.Opacity = runnable ? 1 : 0.35;
            Footer.AddVerb(T("返回"), "Esc", primary: false, model.CancelReview);
            return;
        }

        if (page.IsRunning)
        {
            Footer.AddVerb(T("停止"), "Esc", primary: false, model.CloseOutput);
            return;
        }

        if (page.Raw.Length > 0)
        {
            Footer.AddVerb(T("粘贴"), "↩", primary: true, model.PasteOutput);
            Footer.AddVerb(T("复制"), "Ctrl+C", primary: false, model.CopyOutput);
        }

        if (model.CanRerunOutput)
        {
            Footer.AddVerb(T("重跑"), "Ctrl+R", primary: false, model.RerunOutput);
        }

        Footer.AddVerb(T("返回"), "Esc", primary: false, model.CloseOutput);
    }

    /// <summary>录快捷键那一页的底栏（mac hotKeyBar）：左边橙色键盘色块「设置快捷键」，右边撞了键时「改给这个 ↩」、「返回 Esc」。</summary>
    private void UpdateHotKeyFooter(LauncherModel model)
    {
        var reassign = _hotKeyPage.Recorder?.Reassign;
        var key = $"hotkey|{reassign is not null}";
        if (key == _footerKey)
        {
            return;
        }

        _footerKey = key;
        Footer.ClearActions();
        Footer.SetExtra(null);
        Footer.SetLeading(new Border { Width = 24, Child = KindTile.Create("shortcut", Glyphs.Keyboard, 16) });
        Footer.Status = T("设置快捷键");
        if (reassign is not null)
        {
            // 现取：撞着的可能已经换了一个
            var button = Footer.AddVerb(T("改给这个"), "↩", primary: true, () => _hotKeyPage.Recorder?.Reassign?.Invoke());
            button.AllowFocusOnInteraction = false;
            ToolTipService.SetToolTip(button, T("清掉原来的，把这个组合设给这一个（↩）"));
        }

        Footer.AddVerb(T("返回"), "Esc", primary: false, () => model.CloseHotKeyEdit());
    }

    /// <summary>
    /// 状态字后面那一格：多选时的「取消 Esc」、有新版本时的「更新到 x」，隔 12（mac 底栏 HStack(spacing: 12)；和状态字的间距由 PanelFooter 补）。
    /// 两样都没有是 null。
    /// </summary>
    private FrameworkElement? Extra(Button? cancel, string? update)
    {
        if (cancel is null && update is null)
        {
            return null;
        }

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        if (cancel is not null)
        {
            panel.Children.Add(cancel);
        }

        if (update is not null)
        {
            panel.Children.Add(UpdateLink(update));
        }

        return panel;
    }

    /// <summary>底栏左边 16 色块的符号：只看种类（mac familySymbol）。</summary>
    private static string FooterGlyph(LauncherItem item) => item.Kind switch
    {
        LauncherKind.App => Glyphs.GridFilled,
        LauncherKind.Path => item.IsFolder ? Glyphs.OpenFolder : Glyphs.FileFilled,
        LauncherKind.Action => LauncherActions.IsStatusPreset(item.Target) ? FeatureIcons.StatusScreen : Glyphs.Command,
        LauncherKind.Command => Glyphs.Shutdown,
        LauncherKind.Setting => Glyphs.SettingsFilled,
        // sn 那一行（PLAN-v29 C1）
        LauncherKind.Clip when LauncherCommands.IsSnippetsClip(item) => FeatureIcons.Snippets,
        _ => KindTile.GlyphOf(item.Kind, item.Target),
    };

    // ---- 按键

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // 录制框接过的那一下还会冒泡到这里（handledEventsToo）：不再当列表的键，不然 Esc 停录之后接着清掉搜索词
        if (!_active || Model is not { } model || (e.Handled && FromHotKeyPage(e)))
        {
            return;
        }

        var control = IsDown(VirtualKey.Control);
        var shift = IsDown(VirtualKey.Shift);
        var alt = IsDown(VirtualKey.Menu);
        var repeat = e.KeyStatus.WasKeyDown;
        // 只按着这个键本身（Enter 放行脚本、粘贴输出、换快捷键的那几处只认它）
        var plain = !control && !shift && !alt;
        if (HandleHotKeyPageKey(e, model, control, plain))
        {
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Control:
                // 按住 Ctrl 150 ms 才浮现键帽。
                if (!_showKeyHints)
                {
                    _keyHintTimer.Stop();
                    _keyHintTimer.Start();
                }

                SetAlternate(LauncherAlternate.Control);
                return;
            case VirtualKey.Menu:
                SetAlternate(LauncherAlternate.Alt);
                return;
            case VirtualKey.Shift:
                if (!e.KeyStatus.WasKeyDown)
                {
                    _shiftTimer.Stop();
                    _shiftTimer.Start();
                }

                return;
        }

        // 按着 Shift 又打了别的键（大写字母、符号）：是在打字，不是要看 Shift+Enter。
        _shiftTimer.Stop();
        if (_alternate == LauncherAlternate.Shift && e.Key != VirtualKey.Enter)
        {
            SetAlternate(LauncherAlternate.None);
        }

        // Ctrl+↑（mac ⌘↑）、Alt+↑（资源管理器）：路径模式里回上一级，操作菜单开着也算。Ctrl+Alt+↑ 是挪收藏
        if (e.Key == VirtualKey.Up && control != alt && !shift && model is { InPathMode: true, Page: null })
        {
            e.Handled = true;
            GoUp();
            return;
        }

        if (_palette.IsOpen && HandlePaletteKey(e, control))
        {
            return;
        }

        if (HandlePageKey(e, model, control, plain))
        {
            return;
        }

        // 右 Alt（AltGr）打字时系统替它按着 Ctrl：有的键盘布局上 AltGr + 数字、D、T 打的是 @ # þ 这类字，交还输入框（E、C 在下面各自那几条里放过）
        if (control && IsDown(VirtualKey.RightMenu) &&
            e.Key is VirtualKey.T or VirtualKey.D or (>= VirtualKey.Number1 and <= VirtualKey.Number9))
        {
            return;
        }

        var item = SelectedItem;
        switch (e.Key)
        {
            case VirtualKey.Escape:
                // 先撤上膛，再清掉多选，再清空搜索，最后收起。
                e.Handled = true;
                model.DropUndo();
                if (model.Disarm())
                {
                    AfterAction();
                }
                else if (_marked.Count > 0)
                {
                    ClearMarks();
                }
                else if (SearchBox.Text.Length > 0)
                {
                    SearchBox.Text = string.Empty;
                }
                else
                {
                    CloseRequested?.Invoke();
                }

                break;
            case VirtualKey.Down:
            case VirtualKey.Up:
                var delta = e.Key == VirtualKey.Down ? 1 : -1;
                if (shift && !control && !alt && !Enumerable.Range(0, model.Results.Count).Any(CanMark))
                {
                    // 列表里没有文件、文件夹：Shift+↑↓ 交给输入框选字（mac moveUpAndModifySelection）
                    break;
                }

                e.Handled = true;
                if (control && alt && item is not null && model.MoveFavorite(item, delta))
                {
                    break;
                }

                // Shift+↑↓（L3）：从起点到移到的那一行（不绕回），中间能勾的都勾上；一个都勾不上响一声（mac extendChecks，起点不要求能勾）
                if (shift && !control && !alt)
                {
                    var current = Math.Max(0, _selected);
                    var anchor = _markAnchor >= 0 && _marked.Count > 0 ? _markAnchor : current;
                    var next = Math.Clamp(current + delta, 0, model.Results.Count - 1);
                    model.UserMovedSelection = true;
                    Select(next, repeat ? MotionCurve.Instant : MotionCurve.Snap);
                    MarkRange(anchor, next);
                    _markAnchor = anchor;
                    if (_marked.Count == 0)
                    {
                        SystemSound.Beep(e);
                    }

                    break;
                }

                MoveSelection(delta, repeat);
                break;
            case VirtualKey.Enter:
                e.Handled = true;
                if (item is null && !alt && !shift)
                {
                    if (control)
                    {
                        SystemSound.Beep(e);
                    }

                    break;
                }

                model.KeyRepeat = repeat;
                if (_marked.Count > 0 && !alt && !shift)
                {
                    // 多选（L3）：Enter 一起打开，Ctrl+Enter 一起在资源管理器里显示；find 模式反过来
                    model.RunMany(MarkedItems, control);
                }
                else if (alt)
                {
                    model.SearchInExplorer();
                }
                else if (shift && !control)
                {
                    model.SearchWeb();
                }
                else if (item is null)
                {
                    break;
                }
                else if (control && shift)
                {
                    model.RunAsAdmin(item);
                }
                else if (control)
                {
                    model.CommandReturn(item);
                }
                else
                {
                    model.Execute(item);
                }

                AfterAction();
                break;
            case VirtualKey.Tab:
                // 没得补也吞掉，不让焦点跳到别的控件。路径模式里 Shift+Tab 回上一级（L1）。
                e.Handled = true;
                if (shift && model.InPathMode)
                {
                    GoUp();
                    break;
                }

                if (item is not null)
                {
                    model.Complete(item);
                }

                break;
            // Ctrl+T：文件、文件夹在终端中打开（L2）；别的行没有这个动作，响一声（下面 Ctrl+E / C / D、Ctrl+数字同理，PLAN-v76 R512）
            case VirtualKey.T when control && !shift:
                e.Handled = true;
                if (item is not null && LauncherModel.IsFileRow(item))
                {
                    model.OpenInTerminal(item);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            // 菜单开着时 → 交给过滤框（HandlePaletteKey 没接它）；不然光标在末尾按 → 会把刚开的菜单又关掉。
            case VirtualKey.Right when item is not null && CaretAtEnd && !_palette.IsOpen:
                e.Handled = true;
                ToggleActions();
                break;
            case VirtualKey.K when control:
                e.Handled = true;
                if (item is null)
                {
                    SystemSound.Beep(e);
                }
                else
                {
                    ToggleActions();
                }

                break;
            // Ctrl+Shift+.（mac ⇧⌘.）：路径模式里收起 / 列出隐藏的项；没有那只眼睛时响一声
            case (VirtualKey)190 when control && shift && !alt:
                e.Handled = true;
                TogglePathHidden();
                break;
            // Ctrl+E（mac ⌘E）：编辑选中的脚本（REVIEW R92）
            case VirtualKey.E when control && !shift:
                // 右 Alt（AltGr）+ E 在有的键盘布局上是打 €：交还输入框
                if (alt && IsDown(VirtualKey.RightMenu))
                {
                    break;
                }

                e.Handled = true;
                if (item is { Kind: LauncherKind.Script })
                {
                    model.EditScript(item);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            // 浮层都认 Ctrl+W 收起（OverlayWindow 文件头、剪贴板面板同一处；REVIEW R41）。
            case VirtualKey.W when control:
                e.Handled = true;
                CloseRequested?.Invoke();
                break;
            // 勾着时对着勾的，不看搜索框里选没选字（回到原来的搜索时框里的字是全选着的，mac where !checked.isEmpty）
            case VirtualKey.C when control && (_marked.Count > 0 || SearchBox.SelectionLength == 0):
                if (item is null)
                {
                    e.Handled = true;
                    SystemSound.Beep(e);
                    break;
                }

                // 文件、文件夹（L2、L3）：Ctrl+Shift+C 拷贝文件、Ctrl+Alt+C 复制终端写法的路径；多选时 Ctrl+C 一行一个路径
                var files = _marked.Count > 0 ? MarkedItems : new List<LauncherItem> { item };
                if (alt && !shift && LauncherModel.IsFileRow(item))
                {
                    e.Handled = true;
                    model.CopyShellPaths(files);
                }
                else if (shift && LauncherModel.IsFileRow(item))
                {
                    e.Handled = true;
                    model.CopyFiles(files);
                }
                else if (shift && LauncherText.IsWebLink(item))
                {
                    e.Handled = true;
                    model.Copy(item, LauncherModel.CopyFormat.Markdown);
                }
                else if (alt || shift)
                {
                    // 这一行没有这个动作。右 Alt（AltGr）+ C 在有的键盘布局上是打字：交还输入框
                    if (!IsDown(VirtualKey.RightMenu))
                    {
                        e.Handled = true;
                        SystemSound.Beep(e);
                    }
                }
                else if (_marked.Count > 0)
                {
                    e.Handled = true;
                    model.CopyPaths(files);
                }
                else
                {
                    e.Handled = true;
                    if (model.CopyTitle(item) is not null)
                    {
                        model.Copy(item);
                    }
                    else
                    {
                        SystemSound.Beep(e);
                    }
                }

                break;
            case VirtualKey.D when control:
                e.Handled = true;
                if (item is not null)
                {
                    model.ToggleFavorite(item);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.Delete when control && model.IsShowingHome:
                // 「常用」里 Ctrl+Delete：忘掉这一项（有查询时照常删到词尾）。收藏上没有这个动作，响一声。
                e.Handled = true;
                if (item is not null)
                {
                    model.Forget(item);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.Z when control && model.CanUndoForget:
                e.Handled = true;
                Footer.HideNotice();
                model.UndoForget();
                break;
            case (VirtualKey)188 when control:
                // Ctrl+,（VK_OEM_COMMA）：直达设置 › 启动器。
                e.Handled = true;
                SettingsRequested?.Invoke();
                break;
            case >= VirtualKey.Number1 and <= VirtualKey.Number9 when control:
                e.Handled = true;
                // 从看得见的第一行数起（L6，同 mac 0.10.1：滚下去之后 Ctrl+1 是屏幕上第一行）
                var number = _list.FirstVisible + (int)e.Key - (int)VirtualKey.Number1;
                if (number >= model.Results.Count || model.IsPending(model.Results[number]))
                {
                    // 没有那么多行；或者列表脚本正在重跑：等到的结果里这一格不一定还是它，不执行（mac handleCommandKey）
                    SystemSound.Beep(e);
                }
                else
                {
                    model.KeyRepeat = repeat;
                    model.Execute(model.Results[number]);
                    AfterAction();
                }

                break;
        }
    }

    private void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Control:
                _keyHintTimer.Stop();
                SetKeyHints(false);
                SetAlternate(LauncherAlternate.None);
                break;
            case VirtualKey.Menu:
            case VirtualKey.Shift:
                _shiftTimer.Stop();
                SetAlternate(LauncherAlternate.None);
                break;
        }
    }

    private bool CaretAtEnd => SearchBox.SelectionLength == 0 && SearchBox.SelectionStart == SearchBox.Text.Length;

    // ---- 多选（PLAN-v26 L3，同 mac 0.10.3 c38685f0）：文件搜索、路径模式里 Shift+↑↓、Ctrl 点、Shift 点勾好几行

    /// <summary>勾上的那几行（结果的编号）、勾的先后，和 Shift 扩选的起点。</summary>
    private readonly HashSet<string> _marked = new();
    private readonly List<string> _markOrder = new();
    private int _markAnchor = -1;

    /// <summary>勾着的、现在看得见的，按勾的先后（mac checkedItems：一起打开、拷贝、拖出去都照这个顺序）。</summary>
    private List<LauncherItem> MarkedItems => Model is not { } model || _marked.Count == 0 ? new List<LauncherItem>()
        : _markOrder.Where(_marked.Contains).Select(id => model.Results.Find(item => item.Id == id)).OfType<LauncherItem>().ToList();

    /// <summary>能勾的：文件、文件夹的行（文件搜索、路径模式、收藏和常用里的，mac isCheckable）。</summary>
    private bool CanMark(int index)
        => Model is { } model && index >= 0 && index < model.Results.Count && LauncherModel.IsFileRow(model.Results[index]);

    private void MarkRange(int from, int to)
    {
        var marks = new HashSet<string>();
        for (var index = Math.Min(from, to); index <= Math.Max(from, to); index++)
        {
            if (CanMark(index))
            {
                marks.Add(Model!.Results[index].Id);
            }
        }

        ApplyMarks(marks);
    }

    private void ClearMarks()
    {
        _markAnchor = -1;
        if (_marked.Count > 0)
        {
            ApplyMarks(new HashSet<string>());
        }
    }

    private void ApplyMarks(HashSet<string> marks)
    {
        _marked.Clear();
        _marked.UnionWith(marks);
        _markOrder.RemoveAll(id => !marks.Contains(id));
        if (Model is not { } model)
        {
            return;
        }

        _markOrder.AddRange(model.Results.Where(item => marks.Contains(item.Id) && !_markOrder.Contains(item.Id)).Select(item => item.Id).ToList());

        for (var index = 0; index < model.Results.Count; index++)
        {
            if (_list.RowAt(index) is { } row)
            {
                row.SetMarked(_marked.Contains(model.Results[index].Id));
                row.SetCheck(CheckOf(index));
            }
        }

        if (_marked.Count > 1)
        {
            // 念「已选 N 个，标题」（PLAN-v41，mac LauncherModel+MultiSelect announceSettled；MAC-DIFF 原来那条去掉）
            var count = _marked.Count;
            var selected = _selected >= 0 && _selected < model.Results.Count ? model.Results[_selected].Title : null;
            ScreenReader.AnnounceSettled(this, () => T("已选 {0} 个", count), () => selected);
        }

        _footerKey = string.Empty;
        UpdateFooter();
    }

    private static bool IsDown(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void ExecuteSelected()
    {
        if (Model is { } model && SelectedItem is { } item)
        {
            model.KeyRepeat = false;
            model.Execute(item);
            AfterAction();
        }
    }

    /// <summary>按住修饰键：选中行的副标题换成它的替代动作（mac alternateSubtitle）。</summary>
    private void SetAlternate(LauncherAlternate alternate)
    {
        if (_alternate == alternate)
        {
            return;
        }

        _alternate = alternate;
        RefreshRow(_selected);
    }

    private void SetKeyHints(bool show)
    {
        if (_showKeyHints == show)
        {
            return;
        }

        _showKeyHints = show;
        _list.SetShortcutsShown(show);
        RefreshRow(_selected);
    }

    // ---- Ctrl+K 菜单、右键菜单

    /// <summary>Ctrl+K / → / 底栏「操作」：没有选中项时不打开；开着时再按是关。</summary>
    private void ToggleActions()
    {
        if (_palette.IsOpen)
        {
            _palette.Close();
            return;
        }

        // 脚本、录快捷键那一页开着时没有操作菜单（底栏就是那一页的几样，mac reviewBar / outputBar）
        if (Model is not { } model || SelectedItem is not { } item || model.Page is not null || model.HotKeyEdit is not null)
        {
            return;
        }

        // 点菜单项（不经过 Enter）执行的也要刷新上膛的副标题和底栏。多选时是对勾上的那几项的动作（L3）。
        var actions = (_marked.Count > 0 ? model.ActionsForMany(MarkedItems) : model.ActionsFor(item))
            .Select(action => action.Run is { } run
                ? action with
                {
                    Run = () =>
                    {
                        model.KeyRepeat = false;
                        run();
                        AfterAction();
                    },
                }
                : action)
            .ToList();
        _savedQuery = SearchBox.Text;
        SetSearchQuietly(string.Empty);
        var sections = actions.Select(action => action.Section).Distinct().Count();
        _paletteHeight = Math.Min(actions.Count * ClipPalette.RowHeight + Math.Max(0, sections - 1) * 9, ClipPalette.MaxListHeight) + 12;
        _palette.HorizontalAlignment = HorizontalAlignment.Right;
        _palette.VerticalAlignment = VerticalAlignment.Bottom;
        _palette.Margin = new Thickness(0, 0, 16, 4);
        _palette.Open("actions", actions);
        SearchBox.PlaceholderText = T("搜索操作");
        SearchLineControl.SetSymbol(Glyphs.Command);
        HeightRequested?.Invoke(ContentHeightDip, false);
        FocusSearch();
    }

    private void CloseMenu()
    {
        if (_palette.IsOpen)
        {
            _palette.Close();
        }
    }

    private void OnPaletteClosed()
    {
        SetSearchQuietly(_savedQuery ?? string.Empty);
        _savedQuery = null;
        SearchBox.PlaceholderText = Placeholder;
        SearchLineControl.SetSymbol(Glyphs.Search);
        if (_active)
        {
            // 菜单关了：回到结果的高度照常动画（mac 菜单开着时才直接到位）
            HeightRequested?.Invoke(ContentHeightDip, AnimatesHeight);
            FocusSearch();
        }
    }

    /// <summary>
    /// 菜单开着时的按键（mac handleMenuCommand）：↑↓ 选、Enter 执行、Esc / 过滤词为空时 ← 只关菜单；Tab 关菜单再补全；
    /// 菜单里标着的 Ctrl 组合键先关菜单再照常做。返回 true = 已经处理。
    /// </summary>
    private bool HandlePaletteKey(KeyRoutedEventArgs e, bool control)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                if (!_palette.Back())
                {
                    _palette.Close();
                }

                return true;
            case VirtualKey.Up:
                e.Handled = true;
                _palette.Move(-1);
                return true;
            case VirtualKey.Down:
                e.Handled = true;
                _palette.Move(1);
                return true;
            case VirtualKey.Enter when !control && !IsDown(VirtualKey.Menu) && !IsDown(VirtualKey.Shift):
                e.Handled = true;
                if (Model is { } model)
                {
                    model.KeyRepeat = e.KeyStatus.WasKeyDown;
                }

                if (_palette.Activate())
                {
                    AfterAction();
                }
                else
                {
                    // 一条都没搜到（mac runSelectedAction）
                    SystemSound.Beep(e);
                }

                return true;
            case VirtualKey.Left when SearchBox.Text.Length == 0:
                e.Handled = true;
                if (!_palette.Back())
                {
                    _palette.Close();
                }

                return true;
            case VirtualKey.K when control:
                e.Handled = true;
                _palette.Close();
                return true;
        }

        // Tab、Ctrl+Enter / Alt+Enter / Shift+Enter、别的 Ctrl 组合键：先关菜单再照常做；过滤框里有字时 Ctrl+A / V / X / Z / Delete 交给输入框。
        if (e.Key == VirtualKey.Tab || e.Key == VirtualKey.Enter ||
            (control && e.Key is not (VirtualKey.Control or VirtualKey.Shift or VirtualKey.Menu)))
        {
            if (control && SearchBox.Text.Length > 0 &&
                e.Key is VirtualKey.A or VirtualKey.V or VirtualKey.X or VirtualKey.Z or VirtualKey.Back or VirtualKey.Delete)
            {
                return true;
            }

            _palette.Close();
        }

        return false;
    }

    /// <summary>
    /// 右键（mac：和 Ctrl+K 同一份动作，对着被点的那一行）：用系统的菜单，节和节之间一条分隔线，不写键位。不改选中、不撤上膛（mac contextMenu 不动选中，
    /// PLAN-v69；以前右键会把选中挪过去）。
    /// </summary>
    private void OnItemRightTapped(int index, FrameworkElement row, Windows.Foundation.Point position)
    {
        if (Model is not { } model || index >= model.Results.Count)
        {
            return;
        }

        CloseMenu();
        var item = model.Results[index];
        var menu = new MenuFlyout();
        var lastSection = int.MinValue;
        // 点在勾着的行上是对勾着的那几个的动作，点别的行还是对那一行的（mac contextActions）
        foreach (var action in _marked.Contains(item.Id) ? model.ActionsForMany(MarkedItems) : model.ActionsFor(item))
        {
            if (lastSection != int.MinValue && action.Section != lastSection)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            lastSection = action.Section;
            var run = action.Run ?? (() => { });
            menu.Items.Add(ActionMenu.Create(new ActionMenuItem(string.Empty, action.Title, null, () =>
            {
                model.KeyRepeat = false;
                run();
                AfterAction();
            }, action.Danger)));
        }

        menu.Closed += (_, _) => FocusSearch();
        menu.ShowAt(row, new FlyoutShowOptions { Position = position });
    }

    private void Announce(string text)
    {
        try
        {
            var peer = FrameworkElementAutomationPeer.FromElement(this) ?? FrameworkElementAutomationPeer.CreatePeerForElement(this);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-launcher");
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.announce-failed {ex.GetType().Name}");
        }
    }
}
