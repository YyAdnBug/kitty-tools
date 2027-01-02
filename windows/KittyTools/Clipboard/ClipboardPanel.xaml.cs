// 剪贴板面板（照 mac 的透镜指令条 Lens Bar）：搜索线 + 单列列表 + 底栏。焦点一直在搜索框，方向键、Ctrl 组合键都在这里处理。
// 列表是 ClipListView（Core 的前缀和摆放，只建可见区附近的行）；选中行原地展开成透镜，高亮就是透镜的底。
// 选择模型在这里：一个选中项 + 多选的勾选集（Ctrl 单击 / Shift 单击 / Shift+↑↓），操作对象 = 勾选项（按复制先后）或选中项。
// 删除先只从列表拿掉（Ctrl+Z 可撤），面板收起时才真的删库。
// 剪贴板、片段两个功能各自能关（PLAN-v29 C1，mac fe98a71c）：呼出时按两个开关定样子（Core ClipPanelMode）——剪贴板关着时只剩片段
// （范围锁在片段，没有收藏、收藏夹、普通历史、清空历史），片段关着时看不到只是片段的条目（没有片段范围、Ctrl+N、存为 / 移出片段、关键词）。
using System.Diagnostics;
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Win32;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;

namespace KittyTools;

public sealed partial class ClipboardPanel : UserControl
{
    private readonly List<ClipEntry> _visible = new();
    private readonly ClipListView _list = new();
    /// <summary>多选的勾选项（条目 id）；空 = 不在多选状态。</summary>
    private readonly HashSet<long> _checked = new();
    /// <summary>搜索线的输入框（PLAN-v7 §2.2 的共用部件）。</summary>
    private TextBox SearchBox => SearchLineControl.Box;
    /// <summary>JSON 默认美化；一次呼出里点过「原文」就一直看原文，收起面板才复位（mac 体检 A10）。</summary>
    private bool _prettyJson = true;
    /// <summary>美化结果按条目缓存（正文变了重算，收起面板时清空）。</summary>
    private readonly Dictionary<long, (string Source, string? Pretty)> _prettyCache = new();
    /// <summary>当前透镜里的链接卡（取到预览后更新它）。</summary>
    private ClipLinkLens? _linkLens;
    /// <summary>Tab 的筛选面板 / Ctrl+K 的操作面板（画在面板里，焦点留在搜索框）。</summary>
    private readonly ClipPalette _palette = new();
    /// <summary>备注、编辑内容 / 新建片段、新建 / 管理收藏夹（画在面板里）。</summary>
    private readonly ClipDialogHost _dialogs = new();
    /// <summary>Ctrl+Y 放大预览（单独一扇不激活的窗口，第一次用时建）。</summary>
    private ClipQuickLook? _quickLook;
    /// <summary>菜单开着时搜索框是过滤词：原来的搜索词先收在这里。</summary>
    private string? _savedQuery;
    /// <summary>列表现在是照哪个搜索词（原样）排的：OnSearchTextChanged 拿它认「字其实没变」。</summary>
    private string _searched = string.Empty;
    /// <summary>筛选：类型、形态（选了形态类型一定是文本）、来源（exe 路径）。</summary>
    private ClipKind? _kindFilter;
    private ContentForm? _formFilter;
    private string? _sourceFilter;
    /// <summary>⌫ 第一下：最后一个标签待删。</summary>
    private bool _pendingChip;

    /// <summary>上一次摆标签时底色加深着的那枚（没有就是 null）：待删进出时底色淡过去。</summary>
    private string? _pendingShown;
    private readonly List<(string Name, Action Remove)> _chipRemovers = new();
    /// <summary>
    /// 面板里复制的那一份（mac pendingCopy）：列表这时不动，收起面板时剪贴板还是它（序号没变），就把原来那条挪到最前 / 把合成的记成一条新历史。
    /// Fresh = 合成的、新的字：暂停记录、只剩片段时不记。
    /// </summary>
    private (Action<ClipboardStore> Remember, bool Fresh, uint Sequence)? _pendingCopy;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _keyHintTimer;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _idleCommit;
    private ClipScope _scope = ClipScope.All;
    /// <summary>这一次呼出的样子（OnShown 时按剪贴板、片段两个开关定，PLAN-v29 C1）。</summary>
    private ClipPanelMode _mode = ClipPanelMode.Both;
    private string? _groupFilterId;
    private int _selected = -1;
    /// <summary>上一次换选中用的曲线（mac selectionMotion）：Esc 退多选、Ctrl+A 沿用它。</summary>
    private MotionCurve _selectionCurve = MotionCurve.Instant;
    /// <summary>Shift 单击 / Shift+↑↓ 整段选的起点。</summary>
    private long? _anchorId;
    private bool _active;
    /// <summary>列表区现在摆的是空的样子（UpdateEmptyState）。</summary>
    private bool _showsEmpty;
    private bool _showKeyHints;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _linkTimer;
    private CancellationTokenSource? _linkCts;
    private Uri? _linkPending;
    private bool _composing;
    private bool _shiftHeld;
    private bool _pinned;
    /// <summary>底栏右边现在摆的是哪一套按钮：没变就不重建（按 ↓ 连发时每下都重建会拖慢）。</summary>
    private string _footerActions = string.Empty;

    /// <summary>R33 性能探针用：当前显示的面板。</summary>
    public static ClipboardPanel? Current { get; private set; }

    public ClipboardPanel()
    {
        InitializeComponent();
        // XAML 里的字在这里按界面语言设（PLAN-v37 §3：XAML 不走表）
        SearchBox.PlaceholderText = DefaultPlaceholder;
        SearchLineControl.ExtendHairline();
        // 「·」和条数之间 8；动词、「更新到 x」自己左边另有 4，和前面的字隔 12（mac）
        Footer.Left.Spacing = 8;
        SearchBox.TextChanged += OnSearchTextChanged;
        AddHandler(KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: true);
        // 卡片样式的 ←→ / Home / End / Ctrl+←→ / Shift+←→、换标签的 Ctrl+←→ 在搜索框处理之前接走（mac 这几个键只归卡 / 标签，de9b251b doCommandBy），PLAN-v39 v48
        AddHandler(PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown), handledEventsToo: true);
        AddHandler(KeyUpEvent, new KeyEventHandler(OnKeyUp), handledEventsToo: true);
        SearchBox.TextCompositionStarted += (_, _) => _composing = true;
        SearchBox.TextCompositionEnded += (_, _) =>
        {
            _composing = false;
            OnSearchTextChanged(SearchBox, null!);
        };
        SearchBox.Loaded += (_, _) =>
        {
            if (_active)
            {
                FocusSearch();
            }
        };
        _keyHintTimer = DispatcherQueue.CreateTimer();
        _keyHintTimer.Interval = TimeSpan.FromMilliseconds(150);
        _keyHintTimer.IsRepeating = false;
        _keyHintTimer.Tick += (_, _) =>
        {
            SetKeyHints(IsDown(VirtualKey.Control));
            SetShiftHeld(IsDown(VirtualKey.Shift));
        };
        _idleCommit = DispatcherQueue.CreateTimer();
        _idleCommit.Interval = TimeSpan.FromMinutes(2);
        _idleCommit.IsRepeating = false;
        _idleCommit.Tick += (_, _) =>
        {
            if (_active && _pinned && !_dialogs.IsOpen)
            {
                Store?.CommitDeletion();
            }
        };
        AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => NoteActivity()), handledEventsToo: true);

        ListHost.Children.Insert(0, _list);
        ListHost.Children.Add(_palette.Scrim);
        ListHost.Children.Add(_palette);
        ListHost.Children.Add(_dialogs);
        _dialogs.Closed += OnDialogClosed;
        // 卡片样式：对话框里多出一行（报错、关键词）就跟着再往上长（mac onCardHeight）
        _dialogs.CardResized += () =>
        {
            if (_cards && _active)
            {
                HeightRequested?.Invoke(ContentHeightDip, false);
            }
        };
        _palette.Closed += OnPaletteClosed;
        _palette.FilterReset += () =>
        {
            SetSearchQuietly(string.Empty);
            UpdatePalettePlaceholder();
        };
        // 「转换 ›」子列表里过滤后一行不剩时的话（PLAN-v40 R200，mac actionsEmptyText）
        _palette.EmptyTextFor = submenu => submenu == T("转换") ? T("没有匹配的转换") : null;
        _list.ItemTapped += OnItemTapped;
        _list.ItemDoubleTapped += OnItemDoubleTapped;
        _list.ItemRightTapped += OnItemRightTapped;
        _list.ItemDragStarting += OnItemDragStarting;
        // 真放下了（对方收了）照常收起面板，固定着不收；拖回来 / 没放成不收（mac）。
        _list.ItemDropCompleted += result =>
        {
            if (result != DataPackageOperation.None)
            {
                CloseUnlessPinned();
            }
        };
        _list.NewSnippetTapped += () => ShowNewSnippet();
        if (ClipboardService.Instance?.Store is { } store)
        {
            store.Changed += OnStoreChanged;
        }

        // 空闲两分钟后放掉预览卡（图片解码最占内存），下次选中再建。
        IdleReclaimer.Register(ReleaseCaches);
    }

    /// <summary>
    /// 空闲回收：丢掉 JSON 美化的缓存（透镜本身面板收起时就拆了）、链接预览的头图、透镜记着的那张图，
    /// 还有搜索给每条存的折叠副本（等于全部文本再存一遍；重建只是一次冷搜，5000 条约 6 ms；REVIEW R51）。
    /// </summary>
    public void ReleaseCaches()
    {
        _prettyCache.Clear();
        LinkPreviewService.ReleaseImages();
        ClipLensView.ReleaseCache();
        Store?.ReleaseSearchCache();
        Log.Info("clipboard.caches-released");
    }

    /// <summary>要收起面板。true = 用户关的（Esc、Ctrl+W），整扇淡掉；程序自己收的（打开、钉到屏幕、更新）当场没（mac dismiss / hide）。</summary>
    public event Action<bool>? CloseRequested;

    /// <summary>打开设置、落到那一行（SettingsIndex 的 id）：齿轮 / Ctrl+, 是 GearItem，底栏「没记下来」那句的「设置…」是不记录疑似密钥那一行。</summary>
    public event Action<string>? SettingsRequested;

    /// <summary>齿轮 / Ctrl+, 落到哪一行：剪贴板开着是「单击条目直接粘贴」（PLAN-v28 X9），只剩片段时是 设置 › 片段（PLAN-v29 C1）。</summary>
    private string GearItem => _mode.ShowsHistory ? "clipboard.pasteOnClick" : "snippets.expand";

    /// <summary>搜索框空着、没有标签时的灰字。</summary>
    private string DefaultPlaceholder => _mode.ShowsHistory ? T("搜索剪贴板，Tab 筛选") : T("搜索片段，Tab 筛选");

    /// <summary>现在停在哪个范围（全局动作「片段」看它决定收起还是切过去）。</summary>
    internal ClipScope Scope => _scope;

    /// <summary>底栏图钉 / Ctrl+P：固定面板（第三版 §4）。</summary>
    public event Action? PinRequested;

    /// <summary>内容高度变了（DIP，是否带动画）：浮层窗口据此改高度、顶边不动（第二版 §3.5）。</summary>
    public event Action<double, bool>? HeightRequested;

    /// <summary>按当前条数算出来的面板高度（照 mac：透镜预留是常数，↑↓ 不改窗口高度；最多 520 DIP）。</summary>
    public double ContentHeightDip
    {
        get
        {
            // 卡片样式（PLAN-v39）：固定 318，开对话框时往上长对话框那么高（窗口按工作区夹）
            if (_cards)
            {
                return CardsHeightDip;
            }

            // 拖下边定的最多几行（PLAN-v14 V10，null = 默认 8.5）
            var rows = PanelMetrics.StoredRows(SettingsService.Current.ClipboardPanelRows);
            // 图片行没展开时比普通行高 24（mac rowsHeight 按每行的高累加）；一条都没有（只有「新建片段」那一行）时不预留透镜（mac）
            var taller = ImageRows ? (ClipLens.ImageRow - ClipLens.Head) * _visible.Count(entry => entry.Kind == ClipKind.Image) : 0;
            var height = PanelMetrics.ClipboardHeightFor(
                _visible.Count + (ShowsNewSnippetRow ? 1 : 0), _list.Layout.SectionTops.Count,
                reservesLens: LensEnabled && _visible.Count > 0, maxRows: rows, taller: taller);
            // 对话框开着给满；浮起的菜单开着时至少放得下 8.5 行（mac）。
            if (_dialogs.IsOpen)
            {
                return PanelMetrics.ClipboardMaxHeight(rows);
            }

            return _palette.IsOpen
                ? Math.Max(height, PanelMetrics.ClipboardPanelChrome + ClipPalette.MaxListHeight + 24)
                : height;
        }
    }

    /// <summary>设置 › 剪贴板 › 高级「选中时原地展开预览」（关掉 = 纯列表，透镜预留为 0）。</summary>
    private static bool LensEnabled => SettingsService.Current.ClipboardShowLens;

    /// <summary>设置 › 剪贴板「列表里直接显示图片」（图片条目画成图片行，ClipRowView）。</summary>
    private static bool ImageRows => SettingsService.Current.ClipboardImageRows;

    /// <summary>设置 › 剪贴板「默认粘贴为纯文本」。</summary>
    private static bool DefaultPlain => SettingsService.Current.ClipboardPastePlain;

    /// <summary>Enter / 双击 / Ctrl+1–9 / 单击直接粘贴：看「默认粘贴为纯文本」。</summary>
    private void PasteDefault() => Paste(DefaultPlain);

    /// <summary>
    /// 片段范围第一行固定一条「＋ 新建片段 Ctrl+N」（mac showsNewSnippetRow）：搜索 / 筛选没有结果时不画，让位给「没有匹配的条目」和清除按钮；
    /// 卡片样式没有这一张（mac 只在列表里画）。
    /// </summary>
    private bool ShowsNewSnippetRow => !_cards && _scope == ClipScope.Snippets && _mode.ShowsSnippets &&
                                       !(_visible.Count == 0 && (IsFiltered || _groupFilterId is not null));

    /// <summary>有搜索词，或者按种类、形态、来源筛着（mac isFiltered 去掉收藏夹那一样）。</summary>
    private bool IsFiltered => Query.Length > 0 || _kindFilter is not null || _formFilter is not null || _sourceFilter is not null;

    /// <summary>搜索框里的搜索词，原样。菜单开着时搜索框里打的是菜单的过滤词，看存下的那份。</summary>
    private string RawQuery => _palette.IsOpen ? _savedQuery ?? string.Empty : SearchBox.Text;

    /// <summary>搜索词（去掉首尾空白）。</summary>
    private string Query => RawQuery.Trim();

    private static ClipboardStore? Store => ClipboardService.Instance?.Store;

    public void OnShown()
    {
        Current = this;
        _active = true;
        _shiftHeld = false;
        // 上次固定着就还固定着（mac clipboardHideOnUnfocus）；图钉照它画，不出「已固定」那句
        _pinned = SettingsService.Current.ClipboardPinned;
        // 外观可能在收起期间换过：底栏按钮按新颜色重建一次。
        _footerActions = string.Empty;
        Footer.HideNotice();
        _browsing = false;
        _mode = new ClipPanelMode(Features.IsOn(Feature.Clipboard), Features.IsOn(Feature.Snippets));
        // 面板样式（PLAN-v39，设置 › 剪贴板）每次呼出时按设置定
        ApplyStyle(SettingsService.Current.ClipboardStyle == "cards");
        // 列表样式的搜索线右边那一排范围标签（PLAN-v48，设置 › 剪贴板，默认关）
        ApplyListTabs(SettingsService.Current.ClipboardListTabs);
        SearchBox.Text = string.Empty;
        SetKeyHints(false);
        SetScope(_mode.Home, refresh: false);
        Refresh(animated: false);
        ShowSkipped();
        FocusSearch();
    }

    /// <summary>
    /// 呼出时说一次上次以来没记下来的复制（PLAN-v29 C3，mac showSkipped，003b3778 D8）：只说条数和原因，有疑似密钥的带「设置…」
    /// 落到「不记录疑似密钥和银行卡号」。只剩片段时不说（剪贴板关着，本来就不记）。
    /// </summary>
    private void ShowSkipped()
    {
        if (ClipboardService.Instance?.TakeSkipped() is { } skipped && _mode.ShowsHistory)
        {
            ShowSkipped(skipped.Sensitive, skipped.TooLarge, skipped.Images);
        }
    }

    private void ShowSkipped(int sensitive, int tooLarge, int images = 0)
    {
        if (PanelFooterText.ClipSkipped(sensitive, tooLarge, images) is not { } text)
        {
            return;
        }

        // 前面一个橙色三角（mac BarNotice warning，PLAN-v40 C4）
        if (sensitive > 0)
        {
            Footer.ShowNotice(text + " ·", T("设置…"), () => SettingsRequested?.Invoke("clipboard.blockSensitive"), success: false, warning: true);
        }
        else
        {
            // 能撤销的和这一句停 5 秒，别的普通提示 1.6 秒（mac BarNotice）
            Footer.ShowNotice(text, success: false, warning: true, seconds: 5);
        }
    }

    /// <summary>
    /// 停在片段（PLAN-v29 C1：全局动作「片段」、启动器 sn、托盘、设置 › 片段）：开着的面板原地切过去；query 不是 null 时填进搜索框。
    /// </summary>
    internal void ShowSnippets(string? query)
    {
        _palette.Close();
        _groupFilterId = null;
        SetScope(ClipScope.Snippets, refresh: query is null);
        if (query is not null)
        {
            SetQuery(query);
        }
    }

    /// <summary>
    /// 设置 › 片段「新建片段…」/ 点设了关键词的一行（PLAN-v29 C1，mac editSnippet，003b3778 B4）：面板已经停在片段；
    /// id 是 null 弹「新建片段」，不然清掉搜索词、选中那条、弹「编辑片段」。
    /// </summary>
    internal void EditSnippet(long? id)
    {
        if (id is not { } target)
        {
            ShowNewSnippet();
            return;
        }

        if (SearchBox.Text.Length > 0)
        {
            SetSearchQuietly(string.Empty);
            Refresh(animated: false);
        }

        SelectWhere(entry => entry.Id == target);
        if (SelectedEntry is { } entry && entry.Id == target)
        {
            ShowEditContent(entry);
        }
    }

    /// <summary>从启动器「cb 词」进来：把词填进搜索框。</summary>
    public void SetQuery(string query)
    {
        SearchBox.Text = query;
        SearchBox.SelectionStart = SearchBox.Text.Length;
        Refresh(animated: false, restart: true);
        FocusSearch();
    }

    /// <summary>对话框里写了还没存的字：点面板外面时面板不收（OverlayWindow.Stays，PLAN-v76 R515）。</summary>
    public bool HasDraft => _dialogs.HasDraft;

    /// <summary>窗口激活后再抢一次焦点：刚 Activate 时 Focus 可能落不下去。</summary>
    public void FocusSearch()
    {
        // 对话框开着时焦点归对话框：面板刚打开时排进队列的那一下别把它抢走（设置 › 片段点一行、打关键词填空都是一打开就弹框，PLAN-v29 C1）；
        // 清空的确认卡没有输入框，焦点照旧在搜索框
        if (_dialogs.IsOpen && !_dialogs.IsConfirmingClear)
        {
            _dialogs.TakeFocus();
            return;
        }

        var ok = SearchBox.Focus(FocusState.Programmatic);
        Log.Info($"clipboard.focus ok={ok}");
        if (!ok)
        {
            _ = FocusManager.TryFocusAsync(SearchBox, FocusState.Programmatic);
        }
    }

    /// <param name="keepsDraft">收起的是启动器（同一扇窗，剪贴板先被它换下去了）：写着没存的字的那张卡留着，再呼出剪贴板时还在（mac 两扇窗，各留各的）。</param>
    public void OnHidden(bool keepsDraft = false)
    {
        ScreenReader.Cancel();
        Current = null;
        _active = false;
        _keyHintTimer.Stop();
        _idleCommit.Stop();
        _showKeyHints = false;
        _shiftHeld = false;
        Footer.HideNotice();
        SearchBox.Text = string.Empty;
        _visible.Clear();
        _checked.Clear();
        _anchorId = null;
        _selected = -1;
        _selectionCurve = MotionCurve.Instant;
        _list.Untrack();
        _linkLens = null;
        _palette.Close();
        if (!keepsDraft || !HasDraft)
        {
            _dialogs.Close();
        }

        _quickLook?.Hide(animated: false);
        _savedQuery = null;
        _groupFilterId = null;
        _kindFilter = null;
        _formFilter = null;
        _sourceFilter = null;
        _pendingChip = false;
        _pendingShown = null;
        _prettyJson = true;
        _prettyCache.Clear();
        _transformCache = null;
        _list.SetItems(_visible, Array.Empty<long>(), false, RowContext(), null, -1, null, 0);
        _shelf?.SetItems(_visible, 0, RowContext(), null, -1);
        SearchLineControl.DropChips();
        if (Store is { } store)
        {
            store.CommitDeletion();
            if (_pendingCopy is { } copy && copy.Sequence == PInvoke.GetClipboardSequenceNumber() && (!copy.Fresh || Records))
            {
                copy.Remember(store);
            }

            store.EnforceLimits();
        }

        _pendingCopy = null;
    }

    /// <summary>
    /// 面板里有动静（按键、点按、能撤销的改动、拨图钉、关对话框）：重新计时。删掉的平时等收起才真删，固定着的面板能开几个小时——这期间片段和收藏的
    /// 同步一直被跳过（ClipboardStore.SyncBusy），闪退的话删掉的还会回来；所以固定着闲够 2 分钟就提交一次，之后那几条 Ctrl+Z 撤不回（mac noteActivity）。
    /// </summary>
    private void NoteActivity()
    {
        _idleCommit.Stop();
        if (_active && Store?.CanUndo == true)
        {
            _idleCommit.Start();
        }
    }

    /// <summary>新的字、合成的几条记不记进历史（mac remember）：暂停记录时、只剩片段时（剪贴板关着，PLAN-v29 C1）不记。</summary>
    private bool Records => _mode.ShowsHistory && ClipboardService.Instance is { Paused: false };

    /// <summary>R33：5000 条时在第 4000 条附近按 ↓ 从选中到布局更新的耗时；返回中位数 / 最慢 5%。</summary>
    public (double Median, double P95, int Count) MeasureSelection(int steps)
    {
        var times = new List<double>(Math.Max(1, steps));
        // PLAN-v7 第 2 批的口径：在第 4000 条附近按 ↓（每一下都是从选中到布局更新完）。
        Select(Math.Min(3990, Math.Max(0, _visible.Count - steps - 1)), MotionCurve.Instant);
        UpdateLayout();
        for (var step = 0; step < steps && _visible.Count > 1; step++)
        {
            var watch = Stopwatch.StartNew();
            MoveSelection(1, extending: false, repeat: false);
            UpdateLayout();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }

        if (times.Count == 0)
        {
            return (0, 0, 0);
        }

        times.Sort();
        var median = times[times.Count / 2];
        var p95 = times[Math.Min(times.Count - 1, (int)(times.Count * 0.95))];
        return (median, p95, times.Count);
    }

    /// <param name="restart">搜索、筛选、范围换了（mac restartBrowsing）：回到第一条，不留着原来选中的那条；整张列表换掉，行直接到位。</param>
    /// <param name="toFirst">新条目进来、没在翻（mac itemsChanged）：选中也回到第一条，行照样滑过去。</param>
    public void Refresh(long? keepSelection = null, bool animated = true, bool restart = false, bool toFirst = false)
    {
        if (Store is not { } store)
        {
            return;
        }

        _searched = RawQuery;
        if (restart)
        {
            _browsing = false;
        }

        if (restart || toFirst)
        {
            _selectionCurve = MotionCurve.Instant;
        }

        // 摆着范围标签时：筛着的收藏夹被删了（同步删的、管理收藏夹里删的）标签回到「全部」（mac shelfTab；没摆标签的列表照旧留着那个筛选，同 mac）
        if (TabsShown && _groupFilterId is { } group && store.Groups.All(item => item.Id != group))
        {
            RefreshGroups();
        }

        // 收藏夹新建了、改名、挪了位置（管理收藏夹、同步来的）：标签跟着换（没变就什么都不做）
        UpdateTabs();

        _storeFirst = store.Items.Count > 0 ? store.Items[0].Id : null;
        _storeCount = store.Items.Count;
        var current = SelectedEntry?.Id;
        var previous = restart || toFirst ? null : keepSelection ?? current;
        var before = previous is null ? null : _visible.ToList();
        _visible.Clear();
        // 某来源的条目都没了自动清掉这个筛选（mac itemsChanged）：在算列表之前，不然这一次照旧是空的（同步来的删除、到期清理只刷新这一次）
        if (_sourceFilter is { } source && !store.Items.Any(entry => string.Equals(entry.SourceExe, source, StringComparison.OrdinalIgnoreCase)))
        {
            _sourceFilter = null;
            UpdateFilterChips();
        }

        var found = store.Filter(Query, _scope, _groupFilterId).Where(entry =>
            _mode.Shows(entry.Snippet, entry.Favorite) &&
            (_kindFilter is not { } kind || entry.Kind == kind) &&
            (_formFilter is not { } form || entry.Form == form) &&
            (_sourceFilter is null || string.Equals(entry.SourceExe, _sourceFilter, StringComparison.OrdinalIgnoreCase))).ToList();
        // 置顶的排在最前（PLAN-v39，mac visibleItems）：先置顶的在上；搜索、收藏、收藏夹筛选里一样。置顶是收藏的一种排法，只剩片段时不排
        _visible.AddRange(_mode.ShowsHistory ? ClipOrder.ToppedFirst(found, entry => entry.ToppedAt, entry => entry.CopiedAt) : found);
        // 勾选裁成看得见的；一条不剩就退出多选（mac 体检 B8）。
        var visibleIds = _visible.Select(entry => entry.Id).ToHashSet();
        _checked.IntersectWith(visibleIds);
        if (_anchorId is { } anchor && !visibleIds.Contains(anchor))
        {
            _anchorId = null;
        }

        var index = previous is { } id ? _visible.FindIndex(entry => entry.Id == id) : 0;
        if (index < 0 && before is not null)
        {
            index = NeighborOf(before, current);
        }

        _selected = _visible.Count == 0 ? -1 : Math.Max(0, index);
        // 增删、置顶、撤销之后露出选中的那条：滚动和高亮走同一条曲线（mac RevealsSelection 照 selectionMotion）。选中换了一条的（删了的挪到邻近、
        // 撤销回来选最前那条）是 snap，还是那一条（置顶、收藏挪了位置）照上一次换选中的那条曲线；换列表、新条目进来回到第一条的当场到。
        // 库一改先由 OnStoreChanged 刷新一遍、紧跟着动作自己再刷新一遍：第二遍选中没变，照记着的曲线把打断的滚动接着走完
        var glides = animated && _active && !restart && !toFirst;
        if (glides && previous is not null && SelectedEntry is { } now && now.Id != current)
        {
            _selectionCurve = MotionCurve.Snap;
        }

        var reveal = glides ? _selectionCurve : MotionCurve.Instant;
        // 从头看（呼出、搜索、换范围、没在翻时新来一条）：直接回到最顶上，不按「第一条看不看得见」算——呼出这一刻的视口、
        // 滚动位置都还是上一次收起时的，算出来要么不滚、要么往下滚（2026-12-31 用户反馈，--list-top-probe）
        var fromTop = previous is null;
        // 开头连着的置顶条目单独一组「置顶 · N」（mac daySections(topped:)），卡片样式里隔一道竖线
        var topped = ToppedCount;
        if (_cards && _shelf is { } shelf)
        {
            _linkLens = null;
            shelf.SetItems(_visible, topped, RowContext(), CheckedOrNull(), _selected);
            if (_selected >= 0 && !fromTop)
            {
                shelf.Reveal(_selected, reveal);
            }
            else
            {
                shelf.ScrollToStart();
            }
        }
        else
        {
            var (lens, lensHeight) = BuildLens();
            _list.SetItems(
                _visible, _visible.Select((entry, index) => index < topped ? ClipOrder.ToppedDay : ClipRowView.DayKey(entry.CopiedAt)).ToList(),
                ShowsNewSnippetRow, RowContext(), CheckedOrNull(), _selected, lens, lensHeight,
                // 增删、置顶、收藏、新复制进来的带动画；换范围、筛选、搜索（restart）换的是整张列表，直接到位（mac listMotion instant）
                animated && _active && !restart);
            if (_selected >= 0 && !fromTop)
            {
                _list.Reveal(_selected, reveal);
            }
            else
            {
                _list.ScrollToTop();
            }
        }

        // 放大预览开着时跟着选中走（mac QuickLookView.onChange(selectedItem)）：还是那一条就不动，不清掉里面选中的字；
        // 收藏变了（Ctrl+D、别处改的）页脚的「收藏」也要跟着换
        if (_quickLook is { IsOpen: true } card &&
            (card.EntryId != (SelectedEntry?.Id ?? -1) || SelectedEntry is { } shown && card.Favorite != shown.Favorite))
        {
            if (SelectedEntry is null)
            {
                card.ShowEmpty();
            }
            else
            {
                // 内容淡不淡看这一次选中怎么换的，窗口的大小总是滑过去（mac 只有按住连发时当场）
                ShowQuickLook(animated: reveal != MotionCurve.Instant, resizes: true);
            }
        }

        CloseGroupsIfUnchecked();
        ScheduleLinkPreview();
        UpdateFooter();
        UpdateEmptyState(animated && _active && !restart && !_cards);
        HeightRequested?.Invoke(ContentHeightDip, animated);
    }

    /// <summary>
    /// 选中的那条没了（删了、在收藏里取消收藏、同步删的）选哪条（mac changingList）：拿掉的最后一条后面第一条还在的，没有就它前面最后一条还在的；
    /// 这一次一条都没少 = 它在上一次刷新时就没了（库一改 OnStoreChanged 先刷新过一遍、已经挪到邻近那条），留在现在选中的 current。
    /// </summary>
    private int NeighborOf(List<ClipEntry> before, long? current)
    {
        var after = _visible.Select(entry => entry.Id).ToHashSet();
        var last = before.FindLastIndex(entry => !after.Contains(entry.Id));
        if (last < 0)
        {
            return Math.Max(0, _visible.FindIndex(entry => entry.Id == current));
        }

        var next = before.Skip(last).FirstOrDefault(entry => after.Contains(entry.Id))
                   ?? before.Take(last).LastOrDefault(entry => after.Contains(entry.Id));
        return next is null ? 0 : _visible.FindIndex(entry => entry.Id == next.Id);
    }

    /// <summary>换选中项（↑↓、点选、撤销回来）：只挪高亮和透镜，不重建列表。</summary>
    private void Select(int index, MotionCurve curve)
    {
        if (index < 0 || index >= _visible.Count)
        {
            return;
        }

        _selected = index;
        _selectionCurve = curve;
        if (_cards && _shelf is { } shelf)
        {
            shelf.SetSelection(index, Motion.Reduced ? MotionCurve.Instant : curve);
        }
        else
        {
            var (lens, lensHeight) = BuildLens();
            _list.SetSelection(index, lens, lensHeight, Motion.Reduced ? MotionCurve.Instant : curve);
            _list.Reveal(index, Motion.Reduced ? MotionCurve.Instant : curve);
        }

        if (_quickLook?.IsOpen == true)
        {
            // 放大卡开着时 ↑↓ 换条目，它跟着换。
            ShowQuickLook(animated: curve != MotionCurve.Instant);
        }

        ScheduleLinkPreview();
        UpdateFooter();
    }

    private ClipRowContext RowContext() => new(
        Query,
        ShowsGroupPill: _groupFilterId is null,
        ShowsKeyHints: _showKeyHints,
        Multi: _checked.Count > 0,
        Scale: XamlRoot?.RasterizationScale ?? 1.0,
        ImageRows: ImageRows);

    private IReadOnlySet<long>? CheckedOrNull() => _checked.Count > 0 ? new HashSet<long>(_checked) : null;

    /// <summary>勾选空了：底栏「收藏夹…」打开的那张列表是对着勾着的几条的，一起关（mac multiSelection didSet）。</summary>
    private void CloseGroupsIfUnchecked()
    {
        if (_checked.Count == 0 && _palette is { IsOpen: true, Kind: "groups" })
        {
            _palette.Close();
        }
    }

    /// <summary>勾选变了：行上的勾选圈跟着换，透镜在多选时收起。</summary>
    private void CheckedChanged(MotionCurve curve)
    {
        SetViewChecked(CheckedOrNull(), curve);
        Select(_selected, curve);
    }

    /// <summary>单击 / Ctrl 单击 / Shift 单击（mac ClipboardPanelModel.click）。</summary>
    private void OnItemTapped(int index, VirtualKeyModifiers modifiers)
    {
        if (index < 0 || index >= _visible.Count)
        {
            return;
        }

        var entry = _visible[index];
        _browsing = true;
        var click = ClipOrder.Click(
            modifiers.HasFlag(VirtualKeyModifiers.Control), modifiers.HasFlag(VirtualKeyModifiers.Shift), clicks: 1,
            SettingsService.Current.ClipboardPasteOnClick);
        if (click == ClipClick.Paste)
        {
            // 单击直接粘贴：粘点中的这一条（有勾选时也只粘它）；菜单开着时这一下只关菜单（mac）。
            if (_palette.IsOpen)
            {
                _palette.Close();
                return;
            }

            _checked.Clear();
            SetViewChecked(null);
            Select(index, MotionCurve.Instant);
            PasteDefault();
            return;
        }

        if (click == ClipClick.Check)
        {
            if (_checked.Count == 0 && SelectedEntry is { } current)
            {
                _checked.Add(current.Id);
            }

            if (!_checked.Remove(entry.Id))
            {
                _checked.Add(entry.Id);
            }

            _anchorId = entry.Id;
        }
        else if (click == ClipClick.Range)
        {
            // 起点：还没在多选时是现在停着的那条（点的、方向键到的）；在多选时是上次勾的那条，它被筛掉了也从停着的那条起
            // （mac 2027-01-01：原来一直从上一次点的那条起，点完按几下 ↓ 再 Shift 点，选中的是从旧的那条起的一段）
            var from = _checked.Count == 0 ? -1 : _visible.FindIndex(item => item.Id == _anchorId);
            if (from < 0)
            {
                from = _selected;
            }

            if (from < 0)
            {
                return;
            }

            _anchorId = _visible[from].Id;
            _checked.Clear();
            for (var at = Math.Min(from, index); at <= Math.Max(from, index); at++)
            {
                _checked.Add(_visible[at].Id);
            }
        }
        else
        {
            _anchorId = entry.Id;
            if (index == _selected && _checked.Count == 0)
            {
                // 点的就是选中的那条（多半点在它展开的透镜上）：不重建透镜，双击的第二下还落在同一块上
                FocusSearch();
                return;
            }

            _checked.Clear();
        }

        SetViewChecked(CheckedOrNull(), MotionCurve.Glide);
        Select(index, MotionCurve.Glide);
        FocusSearch();
    }

    /// <summary>双击一条（列表、卡片同一份）：粘贴。按着 Ctrl / Shift 连点两下还是勾选，不粘（mac click(modifiers:clicks:) 先看修饰键）。</summary>
    private void OnItemDoubleTapped(int index)
    {
        var modifiers = (IsDown(VirtualKey.Control) ? VirtualKeyModifiers.Control : VirtualKeyModifiers.None)
                        | (IsDown(VirtualKey.Shift) ? VirtualKeyModifiers.Shift : VirtualKeyModifiers.None);
        if (modifiers != VirtualKeyModifiers.None)
        {
            OnItemTapped(index, modifiers);
            return;
        }

        Select(index, MotionCurve.Instant);
        PasteDefault();
    }

    /// <summary>
    /// 底栏（卡片样式是顶栏，同一份；PLAN-v39 照 mac ClipBarStatus / ClipBarControls）：
    /// 左边「N 条」/「n / 总数 条」（暂停记录时前面是暂停符号、「已暂停记录」「·」），多选时「已选 N 条」+ 一排动词（合并粘贴 ↩ · 收藏 Ctrl+D · 收藏夹… · 删除 Del · 取消 Esc），
    /// 按住 Shift / Ctrl 时换成那个键的替代动作；右边「粘贴 ↩ · 操作 Ctrl+K ｜ 齿轮 图钉」（多选时没有「粘贴」，没有条目时只有齿轮、图钉）。
    /// </summary>
    private void UpdateFooter()
    {
        var selected = SelectedEntries;
        var hasItems = _visible.Count > 0;
        // 勾着就是多选的样子，只勾一条也算（mac：操作对象一律是勾着的）
        if (_checked.Count > 0)
        {
            var verb = selected.Count > 1 ? MultiPaste.ShortVerb(ModeOf(selected)) : T("粘贴");
            var allFavorite = selected.All(entry => entry.Favorite);
            FadeFooterLeft("multi");
            Footer.SetLeading(null);
            Footer.Status = PanelFooterText.ClipSelected(selected.Count);
            SetFooterActions($"multi:{verb}:{allFavorite}:{_pinned}", () =>
            {
                Footer.SetExtra(null);
                Footer.AddVerb(verb, "↩", primary: true, PasteDefault, left: true);
                // 收藏、收藏夹是剪贴板的：只剩片段时没有（PLAN-v29 C1）
                if (_mode.ShowsHistory)
                {
                    Footer.AddVerb(allFavorite ? T("取消收藏") : T("收藏"), "Ctrl+D", primary: false, FavoriteSelected, left: true);
                    // 「收藏夹…」打开收藏夹列表（和 Ctrl+K 的「移到收藏夹」子列表同一份，mac 体检 C3），锚在这个按钮上
                    _groupsVerb = Footer.AddVerb(T("收藏夹…"), null, primary: false,
                        () => ToggleMenu("groups", () => OpenPalette("groups", GroupItems(SelectedEntries), top: false)), left: true);
                }

                Footer.AddVerb(T("删除"), "Del", primary: false, DeleteSelected, danger: true, left: true);
                Footer.AddVerb(T("取消"), "Esc", primary: false, CancelMultiSelect, left: true);
                _actionsVerb = Footer.AddVerb(T("操作"), "Ctrl+K", primary: false, () => ToggleMenu("actions", OpenActionPalette));
                ToolTipService.SetToolTip(_actionsVerb, _cards ? T("全部操作（Ctrl+K）") : T("全部操作（Ctrl+K 或 →）"));
                Footer.AddSeparator();
                AddFooterIcons();
            });
            return;
        }

        // 暂停记录是剪贴板的：只剩片段时不说
        var paused = ClipboardService.Instance?.Paused == true && _mode.ShowsHistory;
        // 按住 Shift / Ctrl（mac 按住 ⌥ / ⌘）：左边换成那个键的替代动作，状态字让开
        var held = hasItems ? _shiftHeld ? "shift" : _showKeyHints ? "control" : string.Empty : string.Empty;
        // 搜不到时照样写「0 / 总数 条」（mac countText 一直在）；只是条数变了，那段字淡进来
        var status = held.Length > 0 ? string.Empty : PanelFooterText.ClipStatus(_visible.Count, VisibleTotal);
        if (_footerLeft == held && Footer.Status != status && !Footer.HasNotice)
        {
            Footer.FadeStatus();
        }

        FadeFooterLeft(held);
        Footer.Status = status;
        paused = paused && held.Length == 0;
        var update = held.Length == 0 ? UpdateService.OfferedVersion : null;
        SetFooterActions($"single:{hasItems}:{_pinned}:{held}:{DefaultPlain}:{update}:{paused}", () =>
        {
            Footer.SetLeading(paused ? PausedMark() : null);
            // 有新版本：条数后面常驻一枚强调色的「⬇ 更新到 x」（mac UpdateBarHint，只在左边是条数时露；就地提示出来时让开）。
            // 点了先收起面板再装。放在块 3 的 Footer.SetExtra 里（启动器同一个位置）
            Footer.SetExtra(update is null ? null : UpdateHint(update));

            if (held == "shift")
            {
                Footer.AddVerb(DefaultPlain ? T("保留格式粘贴") : T("粘贴为纯文本"), "Shift+Enter", primary: false,
                    () => Paste(!DefaultPlain), left: true, leadingKey: true);
            }
            else if (held == "control")
            {
                Footer.AddVerb(T("仅复制"), "Ctrl+Enter", primary: false, CopySelected, left: true, leadingKey: true);
                // 只提示、不能点的（mac：「·」tertiary、键帽、「直接粘贴」secondary），在左边那一组里，提示出来时一起藏。
                // 那一组间距 12：键帽和字之间是 6（mac）
                var dot = FooterHint("·", tertiary: true);
                Footer.AddLeft(dot);
                Footer.AddLeft(Ui.KeyCap.Create("Ctrl+1–9"));
                var direct = FooterHint(T("直接粘贴"));
                direct.Margin = new Thickness(-6, 0, 0, 0);
                Footer.AddLeft(direct);
            }

            if (hasItems)
            {
                // 悬停提示同 mac ClipBarControls：「粘贴到当前应用（Enter）」「全部操作（Ctrl+K 或 →）」，卡片样式里 → 是换卡，只写 Ctrl+K
                ToolTipService.SetToolTip(Footer.AddVerb(T("粘贴"), "↩", primary: true, PasteDefault), T("粘贴到当前应用（Enter）"));
                _actionsVerb = Footer.AddVerb(T("操作"), "Ctrl+K", primary: false, () => ToggleMenu("actions", OpenActionPalette));
                ToolTipService.SetToolTip(_actionsVerb, _cards ? T("全部操作（Ctrl+K）") : T("全部操作（Ctrl+K 或 →）"));
                Footer.AddSeparator();
            }

            AddFooterIcons();
        });
    }

    /// <summary>「⏸ 已暂停记录 ·」（mac Label + tertiary 的「·」）：放在条数前面。暂停符号用图标画，写成字会落到彩色表情字体上。</summary>
    private static StackPanel PausedMark()
    {
        var mark = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        mark.Children.Add(new FontIcon { Glyph = Glyphs.Pause, FontSize = 12, Foreground = Theme.SecondaryText() });
        mark.Children.Add(FooterHint(T("已暂停记录")));
        var dot = FooterHint("·", tertiary: true);
        dot.Margin = new Thickness(2, 0, 0, 0);
        mark.Children.Add(dot);
        return mark;
    }

    /// <summary>底栏左边现在是哪一种（"" 条数、"multi" 多选动词、"shift" / "control" 替代动作）。</summary>
    private string _footerLeft = string.Empty;

    /// <summary>左边换成另一种时沿 settle 淡入（mac blurReplace + settle；这里只淡、不带模糊，旧的那种当场拿掉）。条数自己变数字不算（FadeStatus）。</summary>
    private void FadeFooterLeft(string state)
    {
        if (state != _footerLeft)
        {
            _footerLeft = state;
            // 就地提示正摆在左边（按着 Ctrl 复制完再松手）：不对着它再淡入一次，它收走时照当时的状态画
            if (!Footer.HasNotice)
            {
                Motion.FadeUp(Footer.Left, MotionCurve.Settle);
            }
        }
    }

    /// <summary>「更新到 x」；这份程序原地换不了时是「到发布页下载 x」、悬停写原因（同启动器底栏 LauncherActions）。</summary>
    private HyperlinkButton UpdateHint(string version)
    {
        var title = LauncherActions.UpdateTitle(version);
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        content.Children.Add(new FontIcon { Glyph = Glyphs.Download, FontSize = 12, Foreground = new SolidColorBrush(Theme.AccentTextColor) });
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
            VerticalAlignment = VerticalAlignment.Center,
        });
        // 鼠标移上去是手形（mac .pointerStyle(.link)），做法同 Ui/BarNotice 的「撤销」
        var button = new HyperlinkButton
        {
            Content = content,
        };
        Ui.BarButton.Dress(button);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, title);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationControlType(
            button, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Button);
        ToolTipService.SetToolTip(button, AutoUpdater.Obstacle ?? T("有新版本：下载并安装 {0}，装好自动重新打开", version));
        button.Click += (_, _) =>
        {
            CloseRequested?.Invoke(false);
            LauncherActions.RunUpdate();
        };
        return button;
    }

    /// <summary>底栏左边只提示、不能点的字（mac：secondary，「·」tertiary）；放进 Footer 左边那一组，跟着 ClearActions 一起清掉。</summary>
    private static TextBlock FooterHint(string text, bool tertiary = false) => new()
    {
        Text = text,
        FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
        Foreground = tertiary ? Theme.TertiaryText() : Theme.SecondaryText(),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>底栏上一次画的图钉是不是固定着。</summary>
    private bool? _pinShown;

    /// <summary>齿轮（Ctrl+,）、图钉（Ctrl+P）。</summary>
    private void AddFooterIcons()
    {
        Footer.AddIconButton(Glyphs.Settings, _mode.ShowsHistory ? T("剪贴板设置") : T("片段设置"),
            _mode.ShowsHistory ? T("剪贴板设置（Ctrl+,）") : T("片段设置（Ctrl+,）"),
            () => SettingsRequested?.Invoke(GearItem));
        var pin = Footer.AddIconButton(
            _pinned ? Glyphs.Pinned : Glyphs.Pin,
            _pinned ? T("取消固定") : T("固定面板"),
            _pinned ? T("取消固定（Ctrl+P）") : T("固定面板（Ctrl+P）"),
            () => PinRequested?.Invoke());
        // 底栏整个重画，图钉是新的：刚换了样子的那一下弹出来（同 Motion.SwapGlyph）
        if (_pinShown is { } was && was != _pinned)
        {
            Motion.Grow(Ui.BarButton.Label(pin)!, 0.6f);
        }

        _pinShown = _pinned;
        // 固定着时图钉是强调色的字色、读屏念「已选中」（mac ClipBarControls：pin.fill + brandInk + isSelected）
        if (_pinned && Ui.BarButton.Label(pin) is FontIcon icon)
        {
            icon.Foreground = new SolidColorBrush(Theme.AccentTextColor);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(pin, T("已选中"));
        }
    }

    /// <summary>这个样子里一共有几条（底栏「n / 总数 条」的总数；mac totalCount）。</summary>
    private int VisibleTotal => Store?.Items.Count(entry => _mode.Shows(entry.Snippet, entry.Favorite)) ?? _visible.Count;

    /// <summary>多选「收藏夹…」那个按钮（收藏夹列表锚在它上面 / 下面）。</summary>
    private Button? _groupsVerb;

    /// <summary>「操作 Ctrl+K」那个按钮（Ctrl+K 菜单的右缘对着它的键帽，ActionsRightInset）。</summary>
    private Button? _actionsVerb;

    private void SetFooterActions(string key, Action build)
    {
        if (key == _footerActions)
        {
            return;
        }

        _footerActions = key;
        Footer.ClearActions();
        _groupsVerb = null;
        _actionsVerb = null;
        build();
    }

    /// <summary>浮层固定 / 取消固定之后（Ctrl+P、底栏图钉）：图钉换样子，左边就地提示一下。</summary>
    public void SetPinned(bool pinned)
    {
        _pinned = pinned;
        NoteActivity();
        UpdateFooter();
        ShowPanelNotice(pinned ? T("已固定") : T("已取消固定"));
        // 点底栏图钉时焦点在按钮上（按钮也刚被重建掉）：还给搜索框。
        FocusSearch();
    }

    /// <summary>--ui-snapshots：勾选前 count 行，出多选底栏的图。</summary>
    internal void SelectFirstForProbe(int count)
    {
        if (_visible.Count == 0)
        {
            return;
        }

        _checked.Clear();
        foreach (var entry in _visible.Take(count))
        {
            _checked.Add(entry.Id);
        }

        CheckedChanged(MotionCurve.Instant);
    }

    /// <summary>--ui-snapshots：开着的放大卡窗口。</summary>
    internal Window? QuickLookForProbe => _quickLook?.IsOpen == true ? _quickLook : null;

    /// <summary>--ui-snapshots 的几种状态（只在自检档里用）。</summary>
    internal void ApplyProbeState(string name)
    {
        switch (name)
        {
            case "clip-multi":
                SelectFirstForProbe(3);
                break;
            case "clip-search":
                SearchBox.Text = "release";
                Refresh(animated: false);
                break;
            case "clip-search-cleared":
                // 搜过再删空，要回到全部条目（以前空串不重搜，一直停在「release」的结果上）。
                SearchBox.Text = "release";
                Refresh(animated: false);
                SearchBox.Text = string.Empty;
                break;
            case "clip-snippets":
                SetScope(ClipScope.Snippets);
                break;
            case "clip-favorites":
                SetScope(ClipScope.Favorites);
                break;
            case "clip-lens-text":
                SelectWhere(entry => entry.Kind == ClipKind.Text && ContentForms.Detect(entry.Text) is null && entry.Text!.Contains('\n'));
                break;
            case "clip-lens-code":
                SelectWhere(entry => ContentForms.Detect(entry.Text) == ContentForm.Code);
                break;
            case "clip-lens-json":
                SelectWhere(entry => ContentForms.Detect(entry.Text) == ContentForm.Json);
                break;
            case "clip-lens-color":
                SelectWhere(entry => ContentForms.Detect(entry.Text) == ContentForm.Color && entry.Text!.StartsWith("rgba", StringComparison.Ordinal));
                break;
            case "clip-lens-link":
                SelectWhere(entry => ContentForms.Detect(entry.Text) == ContentForm.Link);
                break;
            case "clip-actions":
                SelectWhere(entry => entry.Form == ContentForm.Json);
                OpenActionPalette();
                break;
            case "clip-actions-multi":
                SelectFirstForProbe(3);
                OpenActionPalette();
                break;
            case "clip-filter":
                OpenFilterPalette();
                SearchBox.Text = "json";
                break;
            case "clip-chips":
                _scope = ClipScope.Favorites;
                _formFilter = ContentForm.Code;
                _kindFilter = ClipKind.Text;
                Refresh(animated: false);
                _pendingChip = true;
                UpdateFilterChips();
                break;
            case "clip-note":
                SelectWhere(entry => entry.Kind == ClipKind.Text);
                ShowNote(SelectedEntry!);
                break;
            case "clip-edit":
                SelectWhere(entry => entry.Form == ContentForm.Code);
                ShowEditContent(SelectedEntry);
                break;
            case "clip-new-snippet":
                ShowNewSnippet();
                break;
            case "clip-images":
                // PLAN-v26 C2：图片行（选中一条文字，两张图都是没选中的图片行）
                SelectWhere(entry => entry.Kind == ClipKind.Text);
                break;
            case "clip-images-selected":
                SelectWhere(entry => entry.Kind == ClipKind.Image);
                break;
            case "clip-keyword":
                // PLAN-v26 C4：关键词对话框（撞了别的片段的前缀，橙字）
                SelectWhere(entry => entry.Snippet && entry.Keyword == ProbeKeyword);
                if (SelectedEntry is { Snippet: true } keyed)
                {
                    ShowKeyword(keyed);
                }

                break;
            case "clip-inputs":
                // PLAN-v26 C1：{input:…} 填空
                SelectWhere(entry => entry.Snippet && entry.Keyword == ProbeKeyword);
                Paste(false);
                break;
            case "clip-groups":
                // 截图自检建的两个收藏夹：用户数据，不翻
                foreach (var group in new[] { "工作", "灵感" })
                {
                    Store?.CreateGroup(group);
                }

                ShowManageGroups();
                break;
            // PLAN-v48：搜索线右边的范围标签（设置里开着「搜索框右边显示收藏和收藏夹」时）：停在「全部」；停在第一个收藏夹（没有粉色标签）
            case "clip-tabs":
                ApplyListTabs(true);
                Refresh(animated: false);
                break;
            case "clip-tabs-group":
                ApplyListTabs(true);
                Refresh(animated: false);
                if (_tabs.FirstOrDefault(tab => tab.GroupId is not null) is { GroupId: not null } folder)
                {
                    SelectTab(folder);
                }

                break;
            case "clip-quicklook-json":
                SelectWhere(entry => entry.Form == ContentForm.Json);
                ShowQuickLook();
                break;
            case "clip-quicklook-text":
                SelectWhere(entry => entry.Kind == ClipKind.Text && entry.Form is null && entry.Text!.Length > 40);
                ShowQuickLook();
                break;
            case "clip-scrolled":
                Select(3, MotionCurve.Instant);
                _list.ScrollTo(150);
                break;
            // PLAN-v29 C1：剪贴板关着只剩片段（列表、占位字、底栏）；片段关着（开着筛选面板，没有片段、收藏还在）
            case "clip-snippets-only":
                SetModeForProbe(new ClipPanelMode(false, true));
                break;
            case "clip-snippets-off":
                SetModeForProbe(new ClipPanelMode(true, false));
                OpenFilterPalette();
                break;
            // PLAN-v29 C2：清空普通历史的确认卡
            case "clip-clear-history":
                ConfirmClearHistory();
                break;
            // PLAN-v29 C3：没记下来的复制（两种都有，带「设置…」）
            case "clip-skipped":
                ShowSkipped(1, 1, 1);
                break;
        }
    }

    /// <summary>截图自检：换成某个样子（OnShown 是按此刻的开关定的）。</summary>
    private void SetModeForProbe(ClipPanelMode mode)
    {
        _mode = mode;
        _footerActions = string.Empty;
        SetScope(_mode.Home, refresh: false);
        Refresh(animated: false);
    }

    /// <summary>
    /// 打关键词展开带 {input} 的片段（PLAN-v26 C5）：面板刚打开，清掉搜索、回到全部，选中这一条、弹填空（填好照常粘到面板记下的目标窗口）。
    /// </summary>
    internal void AskInputsFor(long id)
    {
        SearchBox.Text = string.Empty;
        SetScope(_mode.Home);
        SelectWhere(entry => entry.Id == id);
        if (SelectedEntry?.Id == id)
        {
            Paste(false);
        }
    }

    /// <summary>截图自检塞的那条片段的关键词（UiSnapshotProbe.SeedSampleExtras）。</summary>
    internal const string ProbeKeyword = ";meet";

    private void SelectWhere(Func<ClipEntry, bool> match)
    {
        var index = _visible.FindIndex(entry => match(entry));
        if (index >= 0)
        {
            Select(index, MotionCurve.Instant);
        }
    }

    /// <summary>多选时的「取消」/ Esc：退出多选，选中项不变。</summary>
    private void CancelMultiSelect()
    {
        if (_checked.Count == 0)
        {
            return;
        }

        _checked.Clear();
        CheckedChanged(_selectionCurve);
    }

    /// <summary>操作对象（mac targets）：勾选项里看得见的、按复制先后；没有勾选时是选中项。</summary>
    private List<ClipEntry> SelectedEntries => _checked.Count > 0
        ? _visible.Where(entry => _checked.Contains(entry.Id)).OrderBy(entry => entry.CopiedAt).ThenBy(entry => entry.Id).ToList()
        : SelectedEntry is { } entry ? new List<ClipEntry> { entry } : new List<ClipEntry>();

    /// <summary>
    /// 拖出去（第三版 §5）：文本带格式、文件给原文件、图片给一份临时副本；拖不算粘贴，不挪顺序也不记历史。
    /// 一律请求「复制」（REVIEW R64 C）：资源管理器在同一个盘上默认是「移动」，以前会把 images 里的原图挪走、把用户的原文件搬走。
    /// </summary>
    private async void OnItemDragStarting(int index, DragStartingEventArgs e)
    {
        // 拖的是勾选项之一就拖全部勾选项，否则只拖这一条（mac dragItems）；图片丢了、文件都不在了的不拖。
        var pressed = index >= 0 && index < _visible.Count ? _visible[index] : null;
        var entries = pressed is not null && !_checked.Contains(pressed.Id) ? new List<ClipEntry> { pressed } : SelectedEntries;
        if (entries.Count == 0 || GoneReason(entries) is not null)
        {
            e.Cancel = true;
            return;
        }

        // REVIEW R11：不在界面线程上同步等异步，用 deferral + await
        var deferral = e.GetDeferral();
        try
        {
            e.Data.Properties.Title = "Kitty Tools";
            e.Data.RequestedOperation = DataPackageOperation.Copy;
            e.AllowedOperations = DataPackageOperation.Copy;
            // 文字、文件、图片都放（mac 每条各交一份）：放到哪儿由对方挑
            var texts = entries.Where(entry => entry.Kind == ClipKind.Text).ToList();
            if (texts.Count > 0)
            {
                // 和粘贴写进剪贴板的同一份：几条合成一段、片段展开成纯文本（{input} 没问过，原样留着）
                e.Data.SetText(MergedText(texts, null));
                var rich = texts.Count == 1 && !texts[0].Snippet ? RichOf(texts[0]) : default;
                if (!string.IsNullOrEmpty(rich.Html))
                {
                    // 库里存的就是带「Version:… StartHTML:…」那段头的原样（ClipboardFormats.ReadRich），不能再包一层
                    e.Data.SetHtmlFormat(rich.Html.TrimEnd('\0'));
                }

                if (!string.IsNullOrEmpty(rich.Rtf))
                {
                    e.Data.SetRtf(rich.Rtf.TrimEnd('\0'));
                }
            }

            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = entries.SelectMany(entry => entry.Kind switch
            {
                ClipKind.Files => entry.Files.Where(OnDisk),
                ClipKind.Image => new[] { DragCopy(entry, taken) }.OfType<string>(),
                _ => Array.Empty<string>(),
            }).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var items = new List<IStorageItem>();
            foreach (var path in paths)
            {
                if (Directory.Exists(path))
                {
                    items.Add(await StorageFolder.GetFolderFromPathAsync(path));
                }
                else
                {
                    items.Add(await StorageFile.GetFileFromPathAsync(path));
                }
            }

            if (items.Count > 0)
            {
                e.Data.SetStorageItems(items);
            }

            if (texts.Count == 0 && items.Count == 0)
            {
                e.Cancel = true;
                return;
            }

            await SetDragCardAsync(e.DragUI, pressed ?? entries[0], entries.Count);
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.drag-failed {ex.GetType().Name}");
            e.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>
    /// 跟着指针走的那张小卡（mac ClipDrag.preview）：图标块 24 + 标题，间距 10、左右内边距 10、最宽 320、高 40，窗口底色 0.92、圆角 card、一圈发丝线，
    /// 以指针为中心；拖的不止一条时后面带条数。画不出来就照旧用系统截下来的那一行。
    /// </summary>
    private async Task SetDragCardAsync(DragUI ui, ClipEntry entry, int count)
    {
        var scale = XamlRoot?.RasterizationScale ?? 1;
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(ClipRowView.IconTile(entry, scale));
        var title = ClipRowView.TitleBlock(entry, entry.Form, string.Empty, picture: false, multi: false);
        Grid.SetColumn(title, 1);
        row.Children.Add(title);
        if (count > 1)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var badge = new Border
            {
                Height = 18,
                MinWidth = 18,
                Padding = new Thickness(5, 0, 5, 0),
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Theme.AccentColor),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture),
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Theme.OnAccentColor),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Grid.SetColumn(badge, 2);
            row.Children.Add(badge);
        }

        var card = new Border
        {
            Child = row,
            Height = ClipLens.Head,
            MaxWidth = 320,
            Padding = new Thickness(10, 0, 10, 0),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = new SolidColorBrush(Theme.Value(0xFBFBFB, 0x2B2B2B)) { Opacity = 0.92 },
            BorderBrush = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
        };
        // 在界面树里才画得出来：放进一层看不见、不占地方的，画完拿掉
        var stage = new Canvas { Width = 0, Height = 0, Opacity = 0, IsHitTestVisible = false, Children = { card } };
        Root.Children.Add(stage);
        try
        {
            // 图片行画的是另一张大图，图标块这么小的缩略图多半还没解：等一下（最多 0.2 秒）
            for (var wait = 0; entry.Kind == ClipKind.Image && wait < 4; wait++)
            {
                if (ClipIcons.Thumbnail(entry.Id, Paths.ImagesFile(entry.Id), scale, _ => { }) is not null)
                {
                    break;
                }

                await Task.Delay(50);
            }

            stage.UpdateLayout();
            var picture = new RenderTargetBitmap();
            await picture.RenderAsync(card);
            var pixels = await picture.GetPixelsAsync();
            if (picture.PixelWidth > 0 && picture.PixelHeight > 0)
            {
                var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
                    pixels, BitmapPixelFormat.Bgra8, picture.PixelWidth, picture.PixelHeight, BitmapAlphaMode.Premultiplied);
                bitmap.DpiX = 96 * scale;
                bitmap.DpiY = 96 * scale;
                ui.SetContentFromSoftwareBitmap(bitmap, new Windows.Foundation.Point(card.ActualWidth / 2, card.ActualHeight / 2));
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.drag-card-failed {ex.GetType().Name}");
        }
        finally
        {
            Root.Children.Remove(stage);
        }
    }

    /// <summary>
    /// 图片拖出去用的临时副本：%TEMP%\KittyTools-drag\条目编号\图片 宽×高.png（mac dragFile：同尺寸的图名字一样，所以按条目分文件夹；taken：一起拖的几张
    /// 撞了名的加序号，放进同一个文件夹不互相盖）。拖的是副本，被「移动」走了也不碍事；每次拖之前顺手删掉一天前的。原图不在了返回 null。
    /// </summary>
    private static string? DragCopy(ClipEntry entry, HashSet<string> taken)
    {
        try
        {
            var root = Path.Combine(Path.GetTempPath(), "KittyTools-drag");
            var folder = Path.Combine(root, entry.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.EnumerateFiles(root, "*.png", SearchOption.AllDirectories))
            {
                if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-1))
                {
                    File.Delete(old);
                }
            }

            // 文件名跟拖出去那一刻的界面语言（mac TRANSLATION.md「存下来的字」：建出来的文件名按当时的语言）
            var name = entry.Width > 0 ? T("图片 {0}×{1}.png", entry.Width, entry.Height) : T("图片.png");
            var stem = Path.GetFileNameWithoutExtension(name);
            for (var number = 2; !taken.Add(name); number++)
            {
                name = $"{stem} ({number}).png";
            }

            var path = Path.Combine(folder, name);
            File.Copy(Paths.ImagesFile(entry.Id), path, overwrite: true);
            // 复制过来的「修改时间」是原图的，一天前截的图会被上面那一趟当成旧的删掉
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            return path;
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.drag-copy-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>
    /// 没有条目时（mac ClipEmptyState，列表和卡片同一份）：空的收藏夹、没有收藏、没有历史是符号 + 标题 + 说明，搜索 / 筛选没结果是放大镜 +「清除搜索和筛选」。
    /// </summary>
    /// <param name="fades">这一次列表带动画（删掉最后一条、清空、撤销回来、第一条复制进来）：列表和空的样子交叉淡变（mac listMotion settle）；打字、换筛选、刚呼出、卡片样式照旧一下子换。</param>
    private void UpdateEmptyState(bool fades)
    {
        var showed = _showsEmpty;
        _showsEmpty = _visible.Count == 0 && !ShowsNewSnippetRow;
        if (!_showsEmpty)
        {
            void Collapse()
            {
                if (!_showsEmpty)
                {
                    EmptyHost.Visibility = Visibility.Collapsed;
                    EmptyHost.Children.Clear();
                }
            }

            if (showed && fades)
            {
                Motion.FadeUp(_list, MotionCurve.Settle);
                Motion.FadeTo(EmptyHost, 0f, MotionCurve.Settle, Collapse);
            }
            else if (showed)
            {
                Collapse();
            }

            return;
        }

        EmptyHost.Visibility = Visibility.Visible;
        EmptyHost.Children.Clear();
        if (!showed && fades)
        {
            Motion.FadeUp(EmptyHost, MotionCurve.Settle);
        }
        else if (!showed)
        {
            // 上一次是淡出去收的，透明度停在 0：放回来
            Motion.FadeTo(EmptyHost, 1f, MotionCurve.Instant);
        }

        // 同 mac isEmptyGroup：只按一个收藏夹筛、它里面一条都没有时教怎么放进来，不给「清除」（一点连收藏夹筛选也清了）
        if (_groupFilterId is { } group && !IsFiltered && _scope != ClipScope.Snippets &&
            Store?.Items.Any(entry => entry.GroupId == group) != true)
        {
            EmptyHost.Children.Add(Ui.EmptyState.Create(Glyphs.Folder, T("这个收藏夹还是空的"), T("在别的条目上按 Ctrl+K，选「移到收藏夹」放进来")));
        }
        else if (IsFiltered || _groupFilterId is not null)
        {
            var state = Ui.EmptyState.Create(Glyphs.Search, T("没有匹配的条目"), string.Empty);
            var clear = new HyperlinkButton
            {
                Content = T("清除搜索和筛选"),
                Padding = new Thickness(0),
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                IsTabStop = false,
            };
            clear.Click += OnEmptyClearClick;
            state.Children.Add(clear);
            EmptyHost.Children.Add(state);
        }
        else
        {
            EmptyHost.Children.Add(_scope == ClipScope.Favorites
                ? Ui.EmptyState.Create(Glyphs.Star, T("还没有收藏"), T("选中条目按 Ctrl+D 收藏；收藏不受保留天数影响"))
                : Ui.EmptyState.Create(Glyphs.Paste, T("还没有剪贴板历史"), T("复制的文本、图片和文件会出现在这里")));
        }
    }

    private void OnEmptyClearClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        _groupFilterId = null;
        _kindFilter = null;
        _formFilter = null;
        _sourceFilter = null;
        SetScope(_mode.Home);
        FocusSearch();
    }

    /// <summary>按住 Ctrl 150 ms 后前九行右边浮现数字键帽（PLAN-v2 §3.5）。</summary>
    private void SetKeyHints(bool show)
    {
        if (_showKeyHints == show)
        {
            return;
        }

        _showKeyHints = show;
        _list.SetKeyHints(show);
        _shelf?.SetKeyHints(show);
        // 按住 Ctrl：底栏左边换成「Ctrl+Enter 仅复制 · Ctrl+1–9 直接粘贴」（mac 按住 ⌘）
        _footerActions = string.Empty;
        UpdateFooter();
    }

    private ClipEntry? SelectedEntry => _selected >= 0 && _selected < _visible.Count ? _visible[_selected] : null;

    /// <summary>列表开头有几条置顶的（只剩片段时不排、不算，PLAN-v39）。</summary>
    private int ToppedCount => _mode.ShowsHistory ? ClipOrder.ToppedCount(_visible, entry => entry.ToppedAt) : 0;

    /// <summary>
    /// 库变了：新条目进来（最新的那条、条数变了）而用户没在浏览（没按方向键、没点过）时回到第一条（mac itemsChanged）；
    /// 别的（收藏、置顶、改备注、同步改了正文）选中留在原来那条。
    /// </summary>
    private void OnStoreChanged()
    {
        if (!_active || Store is not { } store)
        {
            return;
        }

        var arrived = (store.Items.Count > 0 ? store.Items[0].Id : (long?)null) != _storeFirst || store.Items.Count != _storeCount;
        // 删除、置顶、撤销这些在库里一改就同步来到这里（比它们自己那次 Refresh 早）：带动画，行才滑得过去（mac listMotion settle）；
        // 新复制进来、没在翻的选中回到第一条，行照样滑
        Refresh(SelectedEntry?.Id, toFirst: arrived && !_browsing);
        // 管理收藏夹开着：底栏「撤销」、别的电脑同步来的，框里那张列表也跟着换。晚一拍：框里自己改的由它自己摆
        DispatcherQueue.TryEnqueue(_dialogs.ReloadGroups);
    }

    /// <summary>上一次刷新时库里最新的那条和条数（OnStoreChanged 认新条目进来）。</summary>
    private long? _storeFirst;
    private int _storeCount;

    /// <summary>用户在浏览（按过方向键、点过一条）：新条目进来时选中不跳回第一条（mac isBrowsing）；呼出、换搜索 / 筛选时复位。</summary>
    private bool _browsing;

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        // 组字时不搜；删空了要搜（回到全部条目、菜单的过滤词清空），所以不挡空串（启动器同款）。
        if (!_active || _composing)
        {
            return;
        }

        if (_palette.IsOpen)
        {
            _palette.SetFilter(SearchBox.Text);
            return;
        }

        // 字和列表现在照着排的一样就不重搜（启动器同款）：WinUI 的 TextChanged 是之后才发的，关掉菜单把搜索词放回搜索框那一下
        // 到这里时菜单早关了——当成用户改了字的话，选中跳回第一条、从 Ctrl+K 点出来的「清空普通历史？」刚弹出来就被收掉
        if (SearchBox.Text == _searched)
        {
            return;
        }

        // 清空的确认卡开着时打字 = 没注意到卡、在找东西：收起卡，免得接着按 Enter 想粘贴却清空了历史（PLAN-v40 R203，mac 8dc4b540 E1）
        if (_dialogs.IsConfirmingClear)
        {
            _dialogs.Close();
        }

        if (_pendingChip)
        {
            _pendingChip = false;
            UpdateFilterChips();
        }

        Refresh(animated: false, restart: true);
    }

    private void SetScope(ClipScope scope, bool refresh = true)
    {
        // 这个样子里没有的范围换成起点（PLAN-v29 C1）
        _scope = _mode.Normalize(scope);
        RefreshGroups();
        if (refresh)
        {
            Refresh(restart: true);
            // 对话框开着（打着字按了「片段」快捷键）时焦点留在它里面
            FocusSearch();
        }
    }

    /// <summary>筛着的收藏夹没了（删了、别的电脑同步删的）就清掉这个筛选，再重摆粉色标签。收藏夹和范围是两件分开的事（mac groupFilter / scope）。</summary>
    private void RefreshGroups()
    {
        if (_groupFilterId is { } id && Store?.Groups.Any(group => group.Id == id) != true)
        {
            _groupFilterId = null;
        }

        UpdateFilterChips();
    }

    /// <summary>
    /// 选中项的透镜：正文区（按类型查表定高，可能是 0）+ 元信息行 22 + 底 8（同 mac LensView）；多选、没有选中、关了透镜时没有。
    /// 返回透镜（不含行头）和它的总高（含行头：40，图片行是上面 8 + 长到 108 高的图）。
    /// </summary>
    private (FrameworkElement? Lens, double Height) BuildLens()
    {
        _linkLens = null;
        if (SelectedEntry is not { } entry || _checked.Count > 0 || !LensEnabled)
        {
            return (null, ClipListLayout.RowHeight);
        }

        var form = entry.Form;
        var body = LensBodyHeight(entry);
        var scale = XamlRoot?.RasterizationScale ?? 1.0;
        var host = new Grid
        {
            // 透明的底：空着的地方也点得到（点、双击、右键、拖和行头同一套，ClipListView.Wire）
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Height = body + ClipLens.Meta + ClipLens.Bottom,
            Padding = new Thickness(ClipLensView.Left, 0, ClipLens.RowPadding, ClipLens.Bottom),
        };
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(body) });
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ClipLens.Meta) });
        if (body > 0)
        {
            var content = LensContent(entry, form, body, scale);
            // 正文放进固定高度里裁掉（不滚：滚轮滚的是列表）。
            var clip = new Grid { Height = body, VerticalAlignment = VerticalAlignment.Top, Children = { content } };
            clip.SizeChanged += (_, args) => clip.Clip = new RectangleGeometry
            {
                Rect = new Windows.Foundation.Rect(0, 0, args.NewSize.Width, body),
            };
            content.VerticalAlignment = VerticalAlignment.Top;
            host.Children.Add(clip);
        }

        var meta = ClipLensView.Meta(
            entry, form, scale,
            form == ContentForm.Json ? _prettyJson : null,
            () =>
            {
                _prettyJson = !_prettyJson;
                Select(_selected, MotionCurve.Instant);
            });
        Grid.SetRow(meta, 1);
        host.Children.Add(meta);
        // 读屏：「类型 · 前 200 字」，图片念识别出的字；没有正文区的只说类型（行标题已经把全文念过了，mac Lens.accessibilityValue）
        var preview = body <= 0 ? string.Empty : entry.Kind switch
        {
            ClipKind.Text => ClipLens.TextTitle(entry.Text),
            ClipKind.Image => ClipLens.TextTitle(entry.OcrText),
            _ => ClipRowView.TitleText(entry),
        };
        var type = ClipLensView.TypeTitle(entry, form);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(host, preview.Length > 0 ? $"{type} · {preview}" : type);
        return (host, ClipLens.HeadOf(entry.Kind, ImageRows) + body + ClipLens.Meta + ClipLens.Bottom);
    }

    /// <summary>正文区里按类型画什么。</summary>
    private FrameworkElement LensContent(ClipEntry entry, ContentForm? form, double body, double scale)
    {
        var query = Query;
        switch (entry.Kind)
        {
            case ClipKind.Image:
                return ClipLensView.Picture(entry, scale);
            case ClipKind.Files:
                return ClipLensView.Files(entry.Files, scale);
        }

        var text = entry.Text ?? string.Empty;
        switch (form)
        {
            case ContentForm.Color when ContentForms.Color(text) is { } color:
                return ClipLensView.ColorSwatch(color);
            case ContentForm.Link when LinkPreviewRules.SingleUrl(text) is { } uri:
            {
                var link = new ClipLinkLens(uri);
                if (LinkPreviewService.Enabled && LinkPreviewService.Peek(uri) is { } cached)
                {
                    link.Update(cached, animate: false);
                }

                _linkLens = link;
                return link;
            }

            case ContentForm.Code:
                return ClipLensView.Code(text, json: false, query, body);
            case ContentForm.Json:
                return ClipLensView.Code(DisplayText(entry), json: true, query, body);
            default:
                return ClipLensView.Text(text, query, body);
        }
    }

    /// <summary>透镜 / 放大卡里显示的正文：JSON 默认美化（缓存），其余原样。</summary>
    private string DisplayText(ClipEntry entry)
    {
        var text = entry.Text ?? string.Empty;
        if (!_prettyJson)
        {
            return text;
        }

        if (!_prettyCache.TryGetValue(entry.Id, out var cached) || !ReferenceEquals(cached.Source, text))
        {
            cached = (text, ClipPreviewRules.PrettyJson(text));
            _prettyCache[entry.Id] = cached;
        }

        return cached.Pretty ?? text;
    }

    /// <summary>正文区高度（Core 的 ClipLens 查表）；文本的 0 档先量标题在最窄的标题列里放不放得下。</summary>
    private double LensBodyHeight(ClipEntry entry)
    {
        var form = entry.Form;
        return ClipLens.BodyHeight(entry.Kind, form, entry.Text, form is null && ClipRowView.ShowsWholeText(entry, form), ImageRows);
    }

    /// <summary>
    /// 卡片样式的键（PLAN-v39）和换标签的键（列表样式摆着标签时，PLAN-v48）：在隧道阶段接走，搜索框根本收不到——不然它先挪了光标、
    /// Shift+→ 选中了搜索词、Ctrl+←→ 按词跳，再冒泡到这里换卡。菜单、对话框开着、输入法组字时不接（键归它们）。
    /// 列表样式里带 Shift 的 Ctrl+← Ctrl+→ 照旧是搜索框按词选中（mac 同：只有不带 ⇧ 的 ⌘← ⌘→ 换标签）。
    /// Ctrl+Z 也在这里接：能撤就撤条目，不管搜索框里有没有字（mac ⌘Z 只看 store.canUndo）——先搜一个词再删最常见，底栏写着「撤销 Ctrl+Z」时
    /// 不能只撤掉打的字；菜单的过滤框里有字时是撤过滤词。
    /// </summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        NoteActivity();
        _cardKeyEaten = false;
        _dialogKey = _dialogs.IsOpen && !_dialogs.IsConfirmingClear;
        _wasEmpty = SearchBox.Text.Length == 0;
        _wasAtEnd = SearchBox.SelectionLength == 0 && SearchBox.SelectionStart == SearchBox.Text.Length;
        if (!_active || _composing || e.Key == (VirtualKey)0xE5)
        {
            return;
        }

        var control = IsDown(VirtualKey.Control);
        var shift = IsDown(VirtualKey.Shift);
        if (_dialogs.IsOpen)
        {
            if (e.Key == VirtualKey.Z && control && !shift && _dialogs.TryUndoGroup())
            {
                e.Handled = true;
            }

            return;
        }

        var eaten = false;
        if (e.Key == VirtualKey.Z && control && !shift && Store?.CanUndo == true && (!_palette.IsOpen || _wasEmpty))
        {
            e.Handled = true;
            _palette.Close();
            UndoDelete();
            eaten = true;
        }
        else if (TabsShown && !_palette.IsOpen)
        {
            eaten = _cards ? HandleCardKey(e, control, shift) : HandleTabKey(e, control && !shift, shift);
        }

        if (eaten)
        {
            _cardKeyEaten = true;
            if (_pendingChip)
            {
                _pendingChip = false;
                UpdateFilterChips();
            }
        }
    }

    /// <summary>这一下已经在 OnPreviewKeyDown 里处理了（卡片的键、换标签的键、撤销）：冒泡上来的 KeyDown 不再做一遍。</summary>
    private bool _cardKeyEaten;

    /// <summary>
    /// 这一下按的时候对话框开着：归它。得在隧道阶段记——它按 Enter / Esc 把自己关掉以后，同一下还会冒泡到 OnKeyDown
    /// （处理过的也收），那时再问「开着没有」就把这一下当成了粘贴、收起面板。
    /// </summary>
    private bool _dialogKey;

    /// <summary>
    /// 这一下按下之前搜索框空不空、光标在不在末尾。冒泡到 OnKeyDown 时搜索框已经处理过这个键了，那时再看就晚了：Delete 删掉光标后面
    /// 最后一个字、退格删掉仅剩的一个字、→ 挪到词尾的那一下，会接着删掉条目、把标签标成待删、打开 Ctrl+K（mac 在输入框处理之前判断）。
    /// </summary>
    private bool _wasEmpty;
    private bool _wasAtEnd;

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_cardKeyEaten)
        {
            _cardKeyEaten = false;
            return;
        }

        // REVIEW R64 E：输入法组字时的 Enter / Esc / ↑↓ 是给输入法的（上屏、取消、选词），别当成粘贴、收起、换行。
        // 0xE5 = VK_PROCESSKEY：按键先交给了输入法。
        if (!_active || _composing || e.Key == (VirtualKey)0xE5)
        {
            return;
        }

        // 清空普通历史的确认卡（PLAN-v29 C2）没有自己的输入框、焦点留在搜索框：Enter 清空、Esc 取消从这里接。
        // Enter 的按住连发不算（从 Ctrl+K 里按 Enter 选这一项、手还没松开时不会接着清掉）。
        if (_dialogs.IsConfirmingClear)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                if (!e.KeyStatus.WasKeyDown)
                {
                    _dialogs.ConfirmClear();
                }
            }
            else if (e.Key == VirtualKey.Escape || (e.Key == VirtualKey.W && IsDown(VirtualKey.Control)))
            {
                e.Handled = true;
                _dialogs.Close();
            }

            return;
        }

        // 对话框开着：键盘归对话框（Esc、Ctrl+W 关它、Ctrl+Enter 保存），面板不再处理。
        if (_dialogKey || _dialogs.IsOpen)
        {
            return;
        }

        if (e.Key is VirtualKey.Control or VirtualKey.Shift)
        {
            // 按住满 150 ms 才换：Ctrl 亮出前九行的键帽，两个都把底栏左边换成那个键的替代动作。打大写字母、按 Ctrl+K 时一闪而过的不换（mac shownKeys）
            _keyHintTimer.Stop();
            _keyHintTimer.Start();
            return;
        }

        var control = IsDown(VirtualKey.Control);
        var shift = IsDown(VirtualKey.Shift);
        if (e.Key != VirtualKey.Back && _pendingChip)
        {
            _pendingChip = false;
            UpdateFilterChips();
            if (e.Key == VirtualKey.Escape)
            {
                // Esc 这一下只取消标签待删。
                e.Handled = true;
                return;
            }
        }

        // 菜单开着：↑↓ Enter → ← Esc Tab 归菜单，别的键归过滤框；Ctrl 组合键做了才收起菜单（mac：同启动器）。
        if (_palette.IsOpen && HandlePaletteKey(e, control, shift))
        {
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                // mac 的顺序：放大卡 → 标签待删 → 清搜索词 → 取消多选 → 收起。
                if (_quickLook?.IsOpen == true)
                {
                    _quickLook.Hide();
                }
                else if (SearchBox.Text.Length > 0)
                {
                    SearchBox.Text = string.Empty;
                }
                else if (_checked.Count > 0)
                {
                    CancelMultiSelect();
                }
                else
                {
                    CloseRequested?.Invoke(true);
                }

                break;
            case VirtualKey.W when control:
                e.Handled = true;
                CloseRequested?.Invoke(true);
                break;
            case VirtualKey.Down:
                e.Handled = true;
                MoveSelection(1, shift, e.KeyStatus.WasKeyDown);
                break;
            case VirtualKey.Up:
                e.Handled = true;
                MoveSelection(-1, shift, e.KeyStatus.WasKeyDown);
                break;
            case VirtualKey.A when control && SearchBox.Text.Length == 0:
                // 搜索框空着时 Ctrl+A 全选（mac）。
                e.Handled = true;
                if (_visible.Count > 1)
                {
                    _checked.Clear();
                    _checked.UnionWith(_visible.Select(entry => entry.Id));
                    CheckedChanged(_selectionCurve);
                }

                break;
            case VirtualKey.Enter when control:
                // Ctrl+Enter 仅复制（mac ⌘↩）。列表空着：要有条目才能做的键都响一声（PLAN-v76 R512，下面 Ctrl+C、Delete 同）。
                e.Handled = true;
                if (_visible.Count == 0)
                {
                    SystemSound.Beep(e);
                    break;
                }

                CopySelected();
                break;
            case VirtualKey.Enter:
                e.Handled = true;
                // 打开「默认粘贴为纯文本」后 Enter 和 Shift+Enter 对调（mac 体检 A5）。
                Paste(shift ^ DefaultPlain);
                break;
            case VirtualKey.Tab when shift:
                e.Handled = true;
                CycleScope();
                break;
            case VirtualKey.Tab:
                e.Handled = true;
                OpenFilterPalette();
                break;
            case VirtualKey.Right when !control && !shift && _wasAtEnd && SelectedEntry is not null:
                // 光标在搜索词末尾（或搜索为空）且有选中项：→ 打开 Ctrl+K（mac moveRight，只认不带修饰键的：Ctrl+→ 是按词跳）。
                e.Handled = true;
                OpenActionPalette();
                break;
            case VirtualKey.Back when !control && !shift && _wasEmpty && SearchLineControl.Chips.Children.Count > 0:
                // 搜索为空且有标签：第一下选中最后一个标签（待删），第二下删掉（mac）。
                e.Handled = true;
                if (_pendingChip)
                {
                    _pendingChip = false;
                    RemoveLastChip();
                }
                else
                {
                    _pendingChip = true;
                    UpdateFilterChips();
                    // 标签底色已经加深了，只给读屏念一句（mac）
                    if (_chipRemovers.Count > 0)
                    {
                        var name = _chipRemovers[^1].Name;
                        ScreenReader.AnnounceSettled(this, () => T("再按一次删除键，移除筛选：{0}", name));
                    }
                }

                break;
            case VirtualKey.N when control:
                e.Handled = true;
                if (_mode.ShowsSnippets)
                {
                    ShowNewSnippet();
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.E when control:
                e.Handled = true;
                if (SingleTarget is { Kind: ClipKind.Text } editable)
                {
                    ShowEditContent(editable);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.P when control:
                e.Handled = true;
                PinRequested?.Invoke();
                break;
            case VirtualKey.K when control:
                e.Handled = true;
                if (_visible.Count == 0)
                {
                    SystemSound.Beep(e);
                    break;
                }

                OpenActionPalette();
                break;
            case (VirtualKey)188 when control:
                // Ctrl+,：设置 › 剪贴板，只剩片段时 设置 › 片段（底栏齿轮同样直达）。
                e.Handled = true;
                SettingsRequested?.Invoke(GearItem);
                break;
            case VirtualKey.Delete when _wasAtEnd:
                e.Handled = true;
                if (_visible.Count == 0)
                {
                    SystemSound.Beep(e);
                    break;
                }

                DeleteSelected();
                break;
            case VirtualKey.C when control && shift:
                // Ctrl+Shift+C：复制路径（全是文件时）。
                e.Handled = true;
                if (!CopyPaths(SelectedEntries))
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.Y when control:
                e.Handled = true;
                if (!e.KeyStatus.WasKeyDown)
                {
                    ToggleQuickLook();
                }

                break;
            case VirtualKey.Space when !control && !shift && (_wasEmpty || _quickLook?.SelectedText is not null):
                // PLAN-v26 C3（mac 58a336b4）：搜索框空着时空格开关放大预览（有字时空格照常打进搜索框）；没有选中的也吞掉、响一声，
                // 按住不放的连发吞掉、不来回开关。大卡里选着字时有搜索词也收回（mac 那时键盘在大卡的正文上，CopyPlainTextView.onSpace）
                e.Handled = true;
                if (!e.KeyStatus.WasKeyDown)
                {
                    ToggleQuickLook();
                }

                break;
            case VirtualKey.C when control && _quickLook?.SelectedText is { } selection:
                // 放大卡里选中了字：只拷选中的纯文本（mac 体检 B11）。
                e.Handled = true;
                CopyText(selection, recordOnHide: true);
                break;
            case VirtualKey.C when control:
                if (SearchBox.SelectionLength > 0)
                {
                    break; // 搜索框里选中了字：交还给搜索框
                }

                e.Handled = true;
                if (_visible.Count == 0)
                {
                    SystemSound.Beep(e);
                    break;
                }

                CopySelected();
                break;
            case VirtualKey.D when control:
                e.Handled = true;
                // 收藏是剪贴板的：只剩片段时提示音（PLAN-v29 C1）；列表空着同样
                if (_mode.ShowsHistory && _visible.Count > 0)
                {
                    FavoriteSelected();
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.T when control:
                e.Handled = true;
                if (SingleTarget is { } translatable && CanTranslate(translatable))
                {
                    TranslateEntry(translatable);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.O when control:
                // Ctrl+O：打开链接 / 用默认程序打开文件。
                e.Handled = true;
                if (!OpenTarget(SingleTarget))
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.R when control:
                // Ctrl+R：在资源管理器中显示（文件）。
                e.Handled = true;
                if (SingleTarget is { Kind: ClipKind.Files } files)
                {
                    RevealFiles(files);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
            case VirtualKey.Number1 or VirtualKey.Number2 or VirtualKey.Number3 or VirtualKey.Number4
                or VirtualKey.Number5 or VirtualKey.Number6 or VirtualKey.Number7 or VirtualKey.Number8
                or VirtualKey.Number9 when control:
                e.Handled = true;
                var number = (int)e.Key - (int)VirtualKey.Number1;
                if (number < _visible.Count)
                {
                    _checked.Clear();
                    SetViewChecked(null);
                    Select(number, MotionCurve.Instant);
                    PasteDefault();
                }
                else
                {
                    SystemSound.Beep(e);
                }

                break;
        }
    }

    /// <summary>
    /// 菜单开着时的按键（mac handleCommand 里 palette 的那几条 + handleKeyEquivalent）。返回 true = 到此为止：没标 Handled 的是在改过滤词
    /// （空格、退格、Delete、Ctrl+← →……），归过滤框，不落到后面的列表上；false = 菜单已经收起，接着做面板自己的这个快捷键。
    /// </summary>
    private bool HandlePaletteKey(KeyRoutedEventArgs e, bool control, bool shift)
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
            case VirtualKey.Enter when !control && shift:
                // 就是操作菜单里写着的「粘贴为纯文本 Shift+Enter」，不是执行高亮的那一行（mac ⌥↩）；别的菜单里吞掉
                e.Handled = true;
                if (_palette.Kind == "actions")
                {
                    _palette.Close();
                    Paste(!DefaultPlain);
                }

                return true;
            case VirtualKey.Enter when !control:
                e.Handled = true;
                if (!_palette.Activate())
                {
                    SystemSound.Beep(e);
                }

                return true;
            case VirtualKey.Right when !control && !shift && _wasAtEnd && _palette.Kind == "actions":
                if (_palette.EnterSelected())
                {
                    e.Handled = true;
                }

                return true;
            case VirtualKey.Left when !control && !shift && _wasEmpty && _palette.Kind != "filter":
                e.Handled = true;
                if (!_palette.Back())
                {
                    _palette.Close();
                }

                return true;
            case VirtualKey.Tab when shift:
                // 菜单开着时 Shift+Tab 照样换范围 / 标签，菜单跟着关（mac cycleScope 在菜单那几条前面）
                e.Handled = true;
                CycleScope();
                return true;
            case VirtualKey.Tab:
                // Tab 开 / 关筛选面板；操作面板开着时 Tab 换成筛选面板。
                e.Handled = true;
                var wasFilter = _palette.Kind == "filter";
                _palette.Close();
                if (!wasFilter)
                {
                    OpenFilterPalette();
                }

                return true;
            case VirtualKey.K when control && _palette.Kind == "actions":
                e.Handled = true;
                _palette.Close();
                return true;
            case VirtualKey.Delete when _wasEmpty:
                // 过滤框里没字可删：就是菜单上写的「删除 Del」（mac ⌘⌫）；有字时归过滤框
                e.Handled = true;
                _palette.Close();
                if (_visible.Count == 0)
                {
                    SystemSound.Beep(e);
                    return true;
                }

                DeleteSelected();
                return true;
        }

        if (control && IsPanelShortcut(e.Key, shift))
        {
            _palette.Close();
            return false;
        }

        return true;
    }

    /// <summary>
    /// 菜单开着时按 Ctrl + 这个键，面板真有事做：做了才收起菜单（mac handleKeyEquivalent，体检 B10；Ctrl+Z 在 OnPreviewKeyDown）。
    /// 过滤框里有字时 Ctrl+A、选中了几个字时 Ctrl+C 是在改（拷）过滤词，别的没列的（Ctrl+V、Ctrl+←……）一直是。
    /// </summary>
    private bool IsPanelShortcut(VirtualKey key, bool shift) => key switch
    {
        VirtualKey.A => _wasEmpty && RawQuery.Length == 0,
        VirtualKey.C => shift || SearchBox.SelectionLength == 0,
        VirtualKey.Enter or VirtualKey.D or VirtualKey.E or VirtualKey.K or VirtualKey.N or VirtualKey.O or VirtualKey.P
            or VirtualKey.R or VirtualKey.T or VirtualKey.W or VirtualKey.Y => true,
        // 188 = 逗号（Ctrl+, 设置）
        _ => key == (VirtualKey)188 || (key >= VirtualKey.Number1 && key <= VirtualKey.Number9),
    };

    /// <summary>
    /// Shift+Tab（mac cycleScope）：摆着范围标签时往后换一个；没摆时范围在 全部 → 收藏 → 片段 之间循环，片段没添加时只有前两个，
    /// 只剩片段时不动（PLAN-v29 C1）。开着的菜单跟着关。
    /// </summary>
    private void CycleScope()
    {
        if (TabsShown)
        {
            CycleTab(1);
            return;
        }

        if (_mode.Scopes.Count > 1)
        {
            _palette.Close();
            SetScope(_mode.Next(_scope));
        }
    }

    private void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Control or VirtualKey.Shift))
        {
            return;
        }

        var control = e.Key == VirtualKey.Control;
        if (control)
        {
            SetKeyHints(false);
        }
        else
        {
            SetShiftHeld(false);
        }

        // 另一个还按着：它的 150 ms 从现在重新算（mac .task(id: heldKeys)）
        _keyHintTimer.Stop();
        if (IsDown(control ? VirtualKey.Shift : VirtualKey.Control))
        {
            _keyHintTimer.Start();
        }
    }

    /// <summary>按住 Shift 150 ms 后底栏左边换成「Shift+Enter 粘贴为纯文本」（PLAN-v7 §3.1）。</summary>
    private void SetShiftHeld(bool held)
    {
        if (_shiftHeld != held)
        {
            _shiftHeld = held;
            UpdateFooter();
        }
    }

    private static bool IsDown(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    /// <summary>
    /// ↑↓ 移动（单按到头绕回，按住连发到头就停，ListStep）/ Shift+↑↓ 从锚点整段选（到头停住）；按住连发时不动画。
    /// </summary>
    private void MoveSelection(int delta, bool extending, bool repeat, bool wraps = true)
    {
        if (_visible.Count == 0)
        {
            return;
        }

        var current = Math.Max(0, _selected);
        // wraps：到头绕回另一头（列表）；卡片样式不绕（一排几千张，← 一下跳到最后一张不对）。停在头上：不动，勾着的也不清
        var stops = extending || !wraps || repeat;
        var next = ListStep.Next(current, delta, _visible.Count, stops);
        if (next == current && !extending && stops)
        {
            return;
        }

        _browsing = true;
        var curve = repeat ? MotionCurve.Instant : MotionCurve.Snap;
        if (extending)
        {
            if (_anchorId is null || _checked.Count == 0)
            {
                _anchorId = _visible[current].Id;
            }

            var anchor = Math.Max(0, _visible.FindIndex(entry => entry.Id == _anchorId));
            _checked.Clear();
            for (var at = Math.Min(anchor, next); at <= Math.Max(anchor, next); at++)
            {
                _checked.Add(_visible[at].Id);
            }

            SetViewChecked(CheckedOrNull(), curve);
        }
        else if (_checked.Count > 0)
        {
            _checked.Clear();
            SetViewChecked(null, curve);
        }

        Select(next, curve);
        // 焦点一直在搜索框：说出选中了什么（PLAN-v30 §3，mac A1；图片的标题本来就是「图片 宽×高」，不再说一遍种类）
        var entry = _visible[next];
        ScreenReader.AnnounceSettled(this, () => ClipRowView.TitleText(entry),
            () => entry.Kind switch { ClipKind.Image => null, ClipKind.Files => T("文件"), _ => T("文本") });
    }

    private async void Paste(bool plain) => await PasteAsync(SelectedEntries, plain, null);

    /// <summary>几条一起时怎么粘 / 复制（只有一条时是 Sequential：照它自己的样子）。</summary>
    private static MultiPasteMode ModeOf(IReadOnlyList<ClipEntry> entries) => MultiPaste.Mode(
        entries.Count,
        entries.All(entry => entry.Kind == ClipKind.Text),
        entries.All(entry => entry.Kind == ClipKind.Files));

    /// <summary>
    /// 粘贴（第三版 §5，mac paste(_:)）：全是文本按复制先后合成一段、记一条新历史；全是文件一次写进全部文件；其余（一条，或混着图片）
    /// 按复制先后一条一条粘，间隔 250 ms、文字之间补换行。片段一律先展开占位符。粘成了不另说（mac 同）。
    /// inputs：片段的填空填好的字（PLAN-v26 C1）；片段里有 {input…} 而它是 null 时先在面板里问。
    /// </summary>
    private async Task PasteAsync(List<ClipEntry> entries, bool plain, IReadOnlyDictionary<string, string>? inputs)
    {
        if (entries.Count == 0)
        {
            return;
        }

        if (GoneReason(entries) is { } gone)
        {
            NoticeHost.Show(T("没能粘贴"), gone, NoticeTone.Error);
            return;
        }

        if (inputs is null && AsksInputs(entries, T("粘贴"), T("没能粘贴"), (left, filled) => PasteAsync(left, plain, filled)))
        {
            return;
        }

        var target = OverlayHost.PasteTarget;
        if (target == default)
        {
            // 没有可粘的窗口：只复制，该说的那边会说（mac 没授权辅助功能时也是把第一份写进剪贴板）
            await CopyAsync(entries, plain, inputs);
            return;
        }

        // 粘贴的那条才是剪贴板里的（mac send）
        _pendingCopy = null;
        var service = ClipboardService.Instance;
        var mode = ModeOf(entries);
        try
        {
            Log.Info($"clipboard.paste count={entries.Count} kinds={string.Join(',', entries.Select(entry => entry.Kind))} snippets={entries.Count(entry => entry.Snippet)} plain={plain} mode={mode}");
            switch (mode)
            {
                case MultiPasteMode.MergeText:
                {
                    var merged = MergedText(entries, inputs);
                    if (Paster.Paste(target, () => ClipboardWriter.WriteText(merged), service) && Records)
                    {
                        service?.Store.RecordOwnText(merged);
                    }

                    return;
                }

                case MultiPasteMode.FilesTogether:
                {
                    var together = Together(entries);
                    if (Paster.Paste(target, () => ClipboardWriter.WriteFiles(together.Files), service) && Records)
                    {
                        service?.Store.Record(together);
                    }

                    return;
                }
            }

            // 片段在粘第一条之前全部展开好：{clipboard} 是按下粘贴这一刻剪贴板里的，不是刚粘过去的上一条（mac payload）
            var expansions = entries.Select(entry => Expander.Of(entry, Store, inputs)).ToList();
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                var expansion = expansions[index];
                var last = index == entries.Count - 1;
                var dib = entry.Kind == ClipKind.Image ? await PrepareDibAsync(entry) : null;
                var rich = plain || expansion is not null ? default : RichOf(entry);
                // 后面还有就在文字末尾补一个换行，不然几段字粘成一行（带格式的只补纯文本那一份，mac）
                var text = (expansion?.Text ?? entry.Text ?? string.Empty) + (last ? string.Empty : "\r\n");
                var pasted = Paster.Paste(
                    target,
                    entry.Kind == ClipKind.Text
                        ? () => ClipboardWriter.WriteText(text, rich.Html, rich.Rtf)
                        : () => ClipboardWriter.WriteEntry(entry, null, null, plainText: false, dib),
                    service);
                if (!pasted)
                {
                    // REVIEW R60：Paster 自己会说具体原因；几条里的某一条失败就停在这一条
                    if (entries.Count > 1)
                    {
                        NoticeHost.Show(T("没能粘贴"), T("第 {0} 条失败", index + 1), NoticeTone.Error);
                    }

                    return;
                }

                if (!last)
                {
                    await Task.Delay(MultiPaste.SequentialDelayMs);
                }
            }

            if (entries.Count == 1)
            {
                service?.Store.Bump(entries[0].Id);
                // 粘贴完再按 {cursor} 往左挪（第三版 §4）
                if (expansions[0] is { CursorBackChars: > 0 } cursor)
                {
                    await Task.Delay(80);
                    Paster.SendLeft(cursor.CursorBackChars);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.paste-failed", ex);
            NoticeHost.Show(T("没能粘贴"), ErrorText.For(ex), NoticeTone.Error);
        }
    }

    /// <summary>
    /// 片段里有 {input…} 要填（mac asksInputs）：几条一起去重、在面板里一个个问，填完拿填的字接着做；没有要填的返回 false。
    /// 填的这期间被删了的条目跳过，全没了就说一声（failed 是标题）。
    /// </summary>
    private bool AsksInputs(List<ClipEntry> entries, string verb, string failed, Func<List<ClipEntry>, IReadOnlyDictionary<string, string>, Task> next)
    {
        var names = entries.SelectMany(entry => Expander.InputsOf(entry)).Distinct().ToList();
        if (names.Count == 0)
        {
            return false;
        }

        var ids = entries.Select(entry => entry.Id).ToList();
        _dialogs.ShowInputs(names, verb, filled =>
        {
            var left = ids.Select(id => Store?.Items.FirstOrDefault(item => item.Id == id)).OfType<ClipEntry>().ToList();
            if (left.Count == 0)
            {
                NoticeHost.Show(failed, T("这几条已经删掉了"), NoticeTone.Error);
                return;
            }

            _ = next(left, filled);
        });
        // 填空卡和别的对话框一样要地方（卡片样式往上长、压暗那排卡，PLAN-v39）
        OnDialogOpened();
        return true;
    }

    /// <summary>几条文字合成一段（mac merged）：按复制先后换行连起来，片段先展开；inputs 是 null（拖出去，没问过）时 {input…} 原样留着。</summary>
    private string MergedText(IEnumerable<ClipEntry> entries, IReadOnlyDictionary<string, string>? inputs)
        => MultiPaste.Merge(entries.Select(entry => Expander.Of(entry, Store, inputs)?.Text ?? entry.Text ?? string.Empty));

    /// <summary>几条文件合成的一条（mac together）：同一个文件只写一次。</summary>
    private static ClipEntry Together(IEnumerable<ClipEntry> entries) => new()
    {
        Kind = ClipKind.Files,
        FilePaths = string.Join('\n', entries.SelectMany(entry => entry.Files).Distinct(StringComparer.OrdinalIgnoreCase)),
        CopiedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
    };

    /// <summary>选中「只有一个网址」的文本，停 0.25 s 再取预览（第三版 §5）；关掉设置时连缓存都不显示。</summary>
    private void ScheduleLinkPreview()
    {
        _linkTimer ??= DispatcherQueue.CreateTimer();
        _linkTimer.Interval = TimeSpan.FromMilliseconds(250);
        _linkTimer.IsRepeating = false;
        _linkTimer.Stop();
        _linkCts?.Cancel();
        _linkPending = null;

        // 透镜和放大预览里的链接卡共用一次请求。卡片样式没有透镜：每张链接卡自己去取（ClipCardView.Link，PLAN-v39），放大预览开着时它的那张在这里取
        var uri = _linkLens?.Uri ?? _quickLook?.Link?.Uri;
        if (!LinkPreviewService.Enabled || uri is null || LinkPreviewService.Peek(uri) is not null ||
            !LinkPreviewRules.CanFetch(uri) || SensitiveText.LooksSensitive(SelectedEntry?.Text ?? string.Empty))
        {
            return;
        }

        _linkPending = uri;
        _linkTimer.Tick -= OnLinkTimerTick;
        _linkTimer.Tick += OnLinkTimerTick;
        _linkTimer.Start();
    }

    private void OnLinkTimerTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        if (_linkPending is { } uri)
        {
            _linkCts = new CancellationTokenSource();
            foreach (var card in LinkCards(uri))
            {
                card.SetLoading(true);
            }

            _ = LoadLinkPreviewAsync(uri, _linkCts.Token);
        }
    }

    private async Task LoadLinkPreviewAsync(Uri uri, CancellationToken cancellationToken)
    {
        var cached = await LinkPreviewService.FetchAsync(uri, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        foreach (var card in LinkCards(uri))
        {
            if (cached is null || !LinkPreviewService.Enabled)
            {
                card.SetLoading(false);
            }
            else
            {
                card.Update(cached, animate: true);
            }
        }

        // 行首的角标 / 图标块也换成网站图标（mac 行上的 favicon 跟着变）
        _list.RefreshIcon(_selected);
    }

    /// <summary>此刻显示着这个网址的链接卡：透镜里的、放大预览里的。</summary>
    private IEnumerable<ClipLinkLens> LinkCards(Uri uri)
        => new[] { _linkLens, _quickLook?.Link }.OfType<ClipLinkLens>().Where(card => card.Uri == uri).ToList();

    /// <summary>写一段字进剪贴板；recordOnHide：面板里不动，收起时剪贴板还是它就记成一条新历史（mac 合成的复制）。</summary>
    private void CopyText(string text, bool recordOnHide = false, string? notice = null)
    {
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        if (recordOnHide)
        {
            _pendingCopy = (store => store.RecordOwnText(text), true, PInvoke.GetClipboardSequenceNumber());
        }

        ShowPanelNotice(notice ?? T("已复制"), SelectionAnnouncement.Excerpt(text));
    }

    /// <summary>
    /// 面板里的提示（mac showToast / island）：平常在底栏左边；放大卡开着时底栏被它盖住，改走顶上的提示（那里多一行小字 detail）。
    /// spoken：读屏念的那一句，不给就念显示的字。
    /// </summary>
    private void ShowPanelNotice(string text, string detail = "", bool warning = false, string? spoken = null)
    {
        if (_quickLook?.IsOpen == true)
        {
            NoticeHost.Show(text, detail, warning ? NoticeTone.Warning : NoticeTone.Normal);
            return;
        }

        Footer.ShowNotice(text, success: !warning, warning: warning, spoken: spoken);
    }

    /// <summary>
    /// 能撤销的操作的提示（mac showUndo）：底栏「已删除 3 条 · 撤销 [Ctrl+Z]」停 5 秒，收起面板前按 Ctrl+Z 一直能撤；放大卡开着时底栏被它盖住，
    /// 顶上另出一条带「撤销」的（那一条自己会念，底栏就不念了）。
    /// </summary>
    private void ShowUndo(string text)
    {
        NoteActivity();
        var covered = _quickLook?.IsOpen == true;
        Footer.ShowNotice(text, T("撤销"), UndoDelete, success: false, actionKey: "Ctrl+Z",
            spoken: covered ? string.Empty : T("{0}，按 Ctrl+Z 撤销", text));
        if (covered)
        {
            NoticeHost.Show(text, string.Empty, NoticeTone.Normal, new NoticeAction(T("撤销"), () =>
            {
                if (Store?.CanUndo == true)
                {
                    UndoDelete();
                }
            }));
        }
    }

    private static async Task<byte[]?> PrepareDibAsync(ClipEntry entry)
        => (await ClipboardWriter.PrepareImageAsync(entry))?.Dib;

    private static (string? Html, string? Rtf) RichOf(ClipEntry entry)
        => entry.Kind == ClipKind.Text && ClipboardService.Instance is { } service
            ? service.Database.LoadRich(entry.Id)
            : (null, null);

    /// <summary>用不了的条目（图片文件丢了、文件全被移走）为什么用不了（mac unavailable）；都能用是 null。文件条目只要还有一个在就还能用。</summary>
    private static string? GoneReason(IEnumerable<ClipEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (entry.Kind == ClipKind.Image && !File.Exists(Paths.ImagesFile(entry.Id)))
            {
                return T("这张图片的文件已丢失");
            }

            if (entry.Kind == ClipKind.Files && !entry.Files.Any(OnDisk))
            {
                return T("文件已被移走或删除");
            }
        }

        return null;
    }

    private static bool OnDisk(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>
    /// 只写剪贴板、不关面板（mac copy(_:)）：一条照它自己的样子；全是文本合成一段、全是文件一次写进去；混着图片的只写第 1 条、如实说。
    /// 列表这时不动，收起面板时剪贴板还是它：一条的挪到最前，合成的记成一条新历史。inputs 同 PasteAsync。
    /// </summary>
    private async Task CopyAsync(List<ClipEntry> entries, bool plain, IReadOnlyDictionary<string, string>? inputs)
    {
        if (entries.Count == 0)
        {
            return;
        }

        var mode = ModeOf(entries);
        var partial = entries.Count > 1 && mode == MultiPasteMode.Sequential;
        // 只查真会写进去的
        if (GoneReason(partial ? entries.Take(1) : entries) is { } gone)
        {
            NoticeHost.Show(T("没能复制"), gone, NoticeTone.Error);
            return;
        }

        if (inputs is null && AsksInputs(entries, T("复制"), T("没能复制"), (left, filled) => CopyAsync(left, plain, filled)))
        {
            return;
        }

        try
        {
            bool wrote;
            Action<ClipboardStore> remember;
            var text = T("已复制");
            // 放大卡开着、提示走顶上时的那一行小字
            var detail = SelectionAnnouncement.Excerpt(ClipRowView.TitleText(entries[0]));
            switch (mode)
            {
                case MultiPasteMode.MergeText:
                {
                    var merged = MergedText(entries, inputs);
                    wrote = ClipboardWriter.WriteText(merged);
                    remember = store => store.RecordOwnText(merged);
                    detail = T("{0} 条合成一段", entries.Count);
                    break;
                }

                case MultiPasteMode.FilesTogether:
                {
                    var together = Together(entries);
                    wrote = ClipboardWriter.WriteFiles(together.Files);
                    remember = store =>
                    {
                        together.CopiedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        store.Record(together);
                    };
                    text = T("已复制 {0} 个文件", together.Files.Count(OnDisk));
                    detail = T("{0} 等 {1} 条", detail, entries.Count);
                    break;
                }

                default:
                {
                    var entry = entries[0];
                    var dib = entry.Kind == ClipKind.Image ? await PrepareDibAsync(entry) : null;
                    var rich = RichOf(entry);
                    wrote = Expander.Of(entry, Store, inputs) is { } expanded
                        ? ClipboardWriter.WriteText(expanded.Text)
                        : ClipboardWriter.WriteEntry(entry, rich.Html, rich.Rtf, plain, dib);
                    remember = store => store.Bump(entry.Id);
                    break;
                }
            }

            if (!wrote)
            {
                NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
                return;
            }

            ClipboardService.Instance?.MarkOwnWrite();
            Log.Info($"clipboard.copy count={entries.Count} kind={entries[0].Kind} mode={mode}");
            _pendingCopy = (remember, mode != MultiPasteMode.Sequential, PInvoke.GetClipboardSequenceNumber());
            if (partial)
            {
                // 没做全是警告，不带绿色对勾
                var why = T("剪贴板一次只能放一条，含图片的多选请直接粘贴");
                ShowPanelNotice(T("只复制了第 1 条"), why, warning: true, spoken: T("只复制了第 1 条，{0}", why));
                return;
            }

            ShowPanelNotice(text, detail);
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.copy-failed", ex);
            NoticeHost.Show(T("没能复制"), ErrorText.For(ex), NoticeTone.Error);
        }
    }

    private void DeleteSelected()
    {
        var entries = SelectedEntries;
        if (entries.Count == 0 || Store is not { } store)
        {
            return;
        }

        // 列表是自己动的：选中挪到邻近那条，别当成「没在翻、有新条目进来」回到第一条（滚轮翻下去、右键删除时；mac changingList）
        _browsing = true;
        store.DeleteWithUndo(entries.Select(entry => entry.Id).ToList());
        Refresh();
        ShowUndo(T("已删除 {0} 条", entries.Count));
    }

    /// <summary>撤销最近一批（Ctrl+Z、提示上的「撤销」）：列表自己变给人看了，只给读屏念一句（mac undoDelete）。</summary>
    private void UndoDelete()
    {
        if (Store is not { } store)
        {
            return;
        }

        Footer.HideNotice();
        _browsing = true;
        switch (store.Undo())
        {
            case { Kind: ClipUndoKind.Deleted or ClipUndoKind.Unretained, Entries: { Count: > 0 } restored }:
                // 删掉的、取消收藏 / 移出片段的回来后选中这批里最靠前的（库一改 OnStoreChanged 已经刷新过，_visible 是新的）
                var back = restored.Select(entry => entry.Id).ToHashSet();
                if (_visible.Find(entry => back.Contains(entry.Id)) is { } first)
                {
                    Refresh(first.Id);
                    ScreenReader.AnnounceSettled(this, () => T("已恢复 {0} 条", restored.Count));
                    break;
                }

                // 搜着别的词、停在别的标签：回来的都看不到，说一声（mac undoDelete；原来像是没撤）
                Refresh();
                ShowPanelNotice(T("已恢复 {0} 条，现在的筛选里看不到", restored.Count));
                break;
            case { Kind: ClipUndoKind.Group } group:
                RefreshGroups();
                Refresh();
                ScreenReader.AnnounceSettled(this, () => T("已恢复收藏夹「{0}」", group.GroupName));
                break;
        }
    }

    private void FavoriteSelected()
    {
        var entries = SelectedEntries;
        // 收藏是剪贴板的：只剩片段时哪里都没有这个按钮（PLAN-v29 C1）
        if (entries.Count == 0 || Store is not { } store || !_mode.ShowsHistory)
        {
            return;
        }

        // 批量：只要有一条不是收藏就全部收藏；全是收藏就全部取消（同时移出收藏夹，片段和备注不动）。
        ChangeRetained(() => store.ToggleFavorite(entries.Select(entry => entry.Id).ToList()), T("已取消收藏"));
    }

    /// <summary>
    /// Ctrl+K / 右键「置顶」「取消置顶」（PLAN-v39，mac toggleTop）：置顶的在最上面一组、置顶时顺手收藏；取消置顶回到按时间的位置、仍是收藏。
    /// 条目不会从当前列表消失（只换位置），选中跟着它走、滚到看得见；放大卡开着时提示走顶部（底栏被挡着）。
    /// </summary>
    private void ToggleTop(List<ClipEntry> targets)
    {
        if (targets.Count == 0 || Store is not { } store || !_mode.ShowsHistory)
        {
            return;
        }

        var keep = SelectedEntry?.Id;
        var top = store.ToggleTop(targets.Select(entry => entry.Id).ToList());
        // 置顶的那条从原来的位置滑到最上面一组（mac toggleTop listMotion settle）
        Refresh(keep);
        ShowPanelNotice(top ? T("已置顶") : T("已取消置顶"));
    }

    /// <summary>
    /// 收藏 / 取消收藏、存为 / 移出片段（PLAN-v76 R514，mac toggleFavorite / removeFromSnippets）：已经超过保留天数的说一声
    /// 「超过 N 天，稍后会被清理 · 撤销」；停在「收藏」、收藏夹、片段里、这几条当场从列表里没了的说 gone，也带「撤销」；
    /// 别处只是星标灭了，再按一次就回来，不提示——Ctrl+Z 一样撤得回（收藏夹、置顶一起回来）。change 返回超期的条数。
    /// </summary>
    private void ChangeRetained(Func<int> change, string gone)
    {
        var before = _visible.Select(entry => entry.Id).ToList();
        // 库一改 OnStoreChanged 当场刷新：_visible 是新的，没了的那条的选中已经挪到邻近
        var expired = change();
        NoteActivity();
        var left = _visible.Select(entry => entry.Id).ToHashSet();
        var vanished = !before.All(left.Contains);
        _browsing |= vanished;
        if (expired > 0)
        {
            ShowUndo(T("超过 {0} 天，稍后会被清理", SettingsService.Current.ClipboardRetentionDays));
        }
        else if (vanished)
        {
            ShowUndo(gone);
        }
    }

    private void ToggleSnippet(ClipEntry entry)
    {
        if (Store is { } store)
        {
            ChangeRetained(() => store.ToggleSnippet(entry.Id), T("已移出片段"));
        }
    }

    /// <summary>翻译文本，或识别出文字的图片（翻译识别出的字）。</summary>
    private static void TranslateEntry(ClipEntry entry)
    {
        var text = entry.Kind == ClipKind.Image ? entry.OcrText : entry.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            NoticeHost.Show(T("不能翻译"), T("只有文本和识别出文字的图片能翻译"), NoticeTone.Warning);
            return;
        }

        // 剪贴板面板留着，翻译浮窗只露出（PLAN §7.4 / PLAN-v2 §6 第 1 批）。
        TranslateHost.ShowTextKeepOverlay(text);
    }

    /// <summary>钉到屏幕：钉在正中、依次往右下错开（PinHost.Centered，同 mac）；没固定就先收起面板。文字条目排成卡片钉（PLAN-v16 S4）。</summary>
    private async Task PinImagesAsync(IReadOnlyList<ClipEntry> entries)
    {
        // 先查再收面板：图片文件丢了的说清楚，面板留着（mac pin(_:)）
        if (GoneReason(entries) is { } gone)
        {
            NoticeHost.Show(T("没能钉到屏幕"), gone, NoticeTone.Error);
            return;
        }

        CloseUnlessPinned();
        foreach (var entry in entries)
        {
            if (entry.Kind == ClipKind.Text && PinText.Clean(entry.Text) is { } text)
            {
                await PinHost.PinTextAsync(text);
                continue;
            }

            await PinImageAsync(entry);
        }
    }

    private async Task PinImageAsync(ClipEntry entry)
    {
        try
        {
            var png = await File.ReadAllBytesAsync(Paths.ImagesFile(entry.Id));
            var decoded = await ImageCodec.ReadPngAsync(png);
            if (decoded is not { } image)
            {
                NoticeHost.Show(T("没能钉到屏幕"), T("读不出这张图片"), NoticeTone.Error);
                return;
            }
            PinHost.Show(png, PinHost.Centered(image.Width, image.Height));
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.pin-failed", ex);
            NoticeHost.Show(T("没能钉到屏幕"), ErrorText.For(ex), NoticeTone.Error);
        }
    }

    private void OnItemRightTapped(int index, FrameworkElement row, Windows.Foundation.Point position)
    {
        if (index < 0 || index >= _visible.Count)
        {
            return;
        }

        // 右键对着被点的那一条（mac「右键传被点的 [item]」）；点在勾选项上就对着全部勾选项。
        var targets = _checked.Contains(_visible[index].Id) ? SelectedEntries : new List<ClipEntry> { _visible[index] };
        // 选中的就是它时不再选一遍：透镜会重建，菜单要贴着的那一块（右键点在透镜上）就不在了
        if (targets.Count == 1 && (index != _selected || _checked.Count > 0))
        {
            _browsing = true;
            _checked.Clear();
            SetViewChecked(null, MotionCurve.Glide);
            Select(index, MotionCurve.Glide);
        }

        ContextMenu(targets).ShowAt(row, new FlyoutShowOptions { Position = position });
    }

    // ---- 菜单：Tab 的筛选面板、Ctrl+K 的操作面板、多选底栏的收藏夹列表、右键菜单（PLAN-v9-clipboard I5、I11、I12、I16）

    /// <summary>单条操作（Ctrl+E / T / O / R）的对象：操作对象只有一条时就是它（mac singleTarget）。</summary>
    private ClipEntry? SingleTarget => SelectedEntries is { Count: 1 } targets ? targets[0] : null;

    private void OpenFilterPalette()
    {
        OpenPalette("filter", FilterItems(), top: true);
    }

    /// <summary>底栏的「操作」「收藏夹…」：那个菜单开着时再点一下是收起（mac palette == .actions ? nil : .actions）。</summary>
    private void ToggleMenu(string kind, Action open)
    {
        if (_palette.IsOpen && _palette.Kind == kind)
        {
            _palette.Close();
            return;
        }

        open();
    }

    private void OpenActionPalette()
    {
        var targets = SelectedEntries;
        if (targets.Count > 0)
        {
            OpenPalette("actions", ActionItems(targets), top: false);
        }
    }

    /// <summary>
    /// 打开面板里的菜单：搜索框这时用来过滤菜单，原来的搜索词先收着、关菜单时放回去。
    /// 筛选面板锚在搜索线左下，操作面板 / 收藏夹列表锚在底栏右上（对着「操作 Ctrl+K」）。
    /// </summary>
    private void OpenPalette(string kind, IReadOnlyList<PaletteItem> items, bool top, string? submenu = null)
    {
        if (!_palette.IsOpen)
        {
            _savedQuery = SearchBox.Text;
            SetSearchQuietly(string.Empty);
        }

        // 菜单、对话框画在面板里，被大卡挡着：大卡当场收，不缩回去（mac palette / dialog 的 didSet → endQuickLook）
        _quickLook?.Hide(animated: false);

        if (_cards)
        {
            // 卡片样式（PLAN-v39，mac ClipShelfView.menus）：三个菜单都从顶栏往下落在卡上，锚在各自的按钮下面
            AnchorShelfPalette(kind);
        }
        else
        {
            _palette.HorizontalAlignment = top ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            _palette.VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            // Ctrl+K 的右缘对着「操作 Ctrl+K」的键帽（mac），筛选面板锚在搜索线左下
            _palette.Margin = top ? new Thickness(12, 4, 0, 0) : new Thickness(0, 0, ActionsRightInset(), 4);
            if (kind == "groups" && _groupsVerb is { } button && Ui.BarButton.Label(button) is { } verb)
            {
                // 多选「收藏夹…」：锚在那个按钮上方、左缘对齐（mac 体检 C3）
                var x = verb.TransformToVisual(ListHost).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
                _palette.HorizontalAlignment = HorizontalAlignment.Left;
                _palette.Margin = new Thickness(Math.Max(12, x - 12), 0, 0, 4);
            }
        }

        _palette.Open(kind, items, submenu);
        UpdatePalettePlaceholder();
        UpdateFooter();
        HeightRequested?.Invoke(ContentHeightDip, false);
        FocusSearch();
    }

    /// <summary>
    /// 菜单开着时搜索框的占位和线头的符号（mac placeholder / searchSymbol）：三种菜单、「移到收藏夹 ›」「转换 ›」两个子列表各一句。
    /// 卡片样式里都不换（mac ClipShelfView.searchField 的放大镜和占位是定的）。
    /// </summary>
    private void UpdatePalettePlaceholder()
    {
        if (_cards)
        {
            return;
        }

        SearchBox.PlaceholderText = _palette.Kind switch
        {
            "filter" => _mode.ShowsHistory ? T("筛选范围、收藏夹、类型、来源") : T("筛选形态、来源"),
            "groups" => T("搜索收藏夹"),
            _ when _palette.SubmenuTitle == T("转换") => T("搜索转换"),
            _ => _palette.InSubmenu ? T("搜索收藏夹") : T("搜索操作"),
        };
        SearchLineControl.SetSymbol(_palette.Kind switch { "filter" => Glyphs.Filter, "groups" => Glyphs.Folder, _ => Glyphs.Command });
    }

    private void OnPaletteClosed()
    {
        SetSearchQuietly(_savedQuery ?? string.Empty);
        _savedQuery = null;
        SearchBox.PlaceholderText = SearchLineControl.Chips.Children.Count > 0 ? T("搜索") : DefaultPlaceholder;
        SearchLineControl.SetSymbol(Glyphs.Search);
        if (_active)
        {
            UpdateFooter();
            HeightRequested?.Invoke(ContentHeightDip, !_cards);
            FocusSearch();
        }
    }

    /// <summary>
    /// 程序自己改搜索框里的字（菜单开关时换过滤词）。WinUI 的 TextChanged 之后才发，在这里拦不住：OnSearchTextChanged 和菜单的 SetFilter
    /// 认「字其实没变」、不重搜。
    /// </summary>
    private void SetSearchQuietly(string text)
    {
        SearchBox.Text = text;
        SearchBox.SelectionStart = text.Length;
    }

    /// <summary>
    /// 筛选面板（mac filterItems）：收藏、各个收藏夹（紧跟在收藏下面，按顺序）、片段 ｜ 类型、形态 ｜ 来源（按条数从多到少，带程序图标）｜ 管理收藏夹…；
    /// 行尾写它是哪一种（「收藏夹 3」「来源 42」，打「来源」列出全部来源）；已生效的打 ✓，对它再按一次 = 取消。
    /// </summary>
    /// <remarks>
    /// PLAN-v29 C1：收藏、收藏夹、管理收藏夹是剪贴板的；范围「片段」两个都开着才有（只剩片段时范围就是它）；类型只剩片段时没有（片段都是文字）。
    /// </remarks>
    private List<PaletteItem> FilterItems()
    {
        var items = new List<PaletteItem>();
        // 摆着范围标签时（卡片样式 PLAN-v39；列表样式开着「搜索框右边显示收藏和收藏夹」PLAN-v48，mac listsScopes）：范围、收藏夹在标签里，这里不列
        var listsScopes = !TabsShown;
        var groups = _mode.ShowsHistory && listsScopes ? Store?.Groups.OrderBy(item => item.Position).ToList() ?? new List<ClipGroup>() : new List<ClipGroup>();
        if (_mode.ShowsHistory && listsScopes)
        {
            items.Add(new PaletteItem(L10n.Id("clipboard.scope.favorites", "收藏"), Glyphs.Star, 0, () => ToggleScope(ClipScope.Favorites),
                Checked: _scope == ClipScope.Favorites, Detail: T("范围")));
        }

        var counts = (Store?.Items ?? Array.Empty<ClipEntry>()).Where(entry => entry.GroupId is not null)
            .GroupBy(entry => entry.GroupId!, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var id = group.Id;
            items.Add(new PaletteItem(group.Name, Glyphs.Folder, 0, () =>
            {
                // 不动范围：能同时筛「片段」加某个收藏夹（mac）
                _groupFilterId = _groupFilterId == id ? null : id;
                RefreshGroups();
                Refresh(restart: true);
            }, Checked: _groupFilterId == id, Detail: T("收藏夹 {0}", counts.GetValueOrDefault(id))));
        }

        if (_mode.ShowsHistory && _mode.ShowsSnippets && listsScopes)
        {
            items.Add(new PaletteItem(L10n.Id("clipboard.scope.snippets", "片段"), Glyphs.Snippet, 0, () => ToggleScope(ClipScope.Snippets), Checked: _scope == ClipScope.Snippets, Detail: T("范围")));
        }

        var kinds = _mode.ShowsHistory
            ? new[] { (ClipKind.Text, T("文本"), Glyphs.Text), (ClipKind.Image, T("图片"), Glyphs.Image), (ClipKind.Files, T("文件"), Glyphs.File) }
            : Array.Empty<(ClipKind, string, string)>();
        foreach (var (kind, title, glyph) in kinds)
        {
            items.Add(new PaletteItem(title, glyph, 1, () =>
            {
                _kindFilter = _kindFilter == kind && _formFilter is null ? null : kind;
                // 选图片或文件就清掉形态（mac 联动）。
                _formFilter = null;
                Refresh(restart: true);
                UpdateFilterChips();
            }, Checked: _kindFilter == kind && _formFilter is null, Detail: T("类型")));
        }

        foreach (var form in new[] { ContentForm.Color, ContentForm.Json, ContentForm.Link, ContentForm.Code })
        {
            var glyph = ClipRowView.FormGlyph(form);
            items.Add(new PaletteItem(ContentForms.Title(form), glyph, 1, () =>
            {
                // 选了形态自动把类型切到文本（mac 联动）。
                _formFilter = _formFilter == form ? null : form;
                _kindFilter = _formFilter is null ? null : ClipKind.Text;
                Refresh(restart: true);
                UpdateFilterChips();
            }, Checked: _formFilter == form, Detail: T("形态")));
        }

        foreach (var (exe, name, count) in Sources())
        {
            items.Add(new PaletteItem(name, Glyphs.AppPlaceholder, 2, () =>
            {
                _sourceFilter = _sourceFilter == exe ? null : exe;
                Refresh(restart: true);
                UpdateFilterChips();
            }, Checked: string.Equals(_sourceFilter, exe, StringComparison.OrdinalIgnoreCase), Detail: T("来源 {0}", count), IconExe: exe));
        }

        if (_mode.ShowsHistory)
        {
            items.Add(new PaletteItem(T("管理收藏夹…"), Glyphs.ManageFolders, 3, () => ShowManageGroups()));
        }

        return items;
    }

    /// <summary>来源候选：按条数从多到少（没有来源的不列）；只数这个样子里看得到的（PLAN-v29 C1）。</summary>
    private List<(string Exe, string Name, int Count)> Sources()
        => (Store?.Items ?? Array.Empty<ClipEntry>())
            .Where(entry => !string.IsNullOrEmpty(entry.SourceExe) && _mode.Shows(entry.Snippet, entry.Favorite))
            .GroupBy(entry => entry.SourceExe!, StringComparer.OrdinalIgnoreCase)
            .Select(group => (group.Key, group.First().SourceName ?? Path.GetFileNameWithoutExtension(group.Key), group.Count()))
            .OrderByDescending(item => item.Item3)
            .ToList();

    private void ToggleScope(ClipScope scope) => SetScope(_scope == scope ? _mode.Home : scope);

    /// <summary>
    /// 操作面板（mac ClipboardPanelModel.actions(for:targets:)）：粘贴与复制 ｜ 按类型打开 / 查看 ｜ 收藏、收藏夹、片段、备注、编辑 ｜ 删除。
    /// 勾了不止一条时只给批量操作。右键菜单是同一份。
    /// </summary>
    private List<PaletteItem> ActionItems(List<ClipEntry> targets)
    {
        var single = targets.Count == 1 ? targets[0] : null;
        // 纯文本的替代粘贴 / 复制只在有得换时给：带格式的文本（片段本来就是纯文本）或多条
        var formatted = targets.Count > 1 || single is { Kind: ClipKind.Text, Rich: true, Snippet: false };
        var items = new List<PaletteItem>
        {
            new(targets.Count > 1 ? MultiPaste.ShortVerb(ModeOf(targets)) : T("粘贴"), Glyphs.Return, 0, PasteDefault, "Enter"),
        };
        if (formatted)
        {
            items.Add(new PaletteItem(DefaultPlain ? T("保留格式粘贴") : T("粘贴为纯文本"), DefaultPlain ? Glyphs.RichText : Glyphs.PlainText, 0, () => Paste(!DefaultPlain), "Shift+Enter"));
        }

        items.Add(new PaletteItem(T("仅复制"), Glyphs.Copy, 0, CopySelected, "Ctrl+Enter"));
        if (formatted)
        {
            items.Add(new PaletteItem(T("复制为纯文本"), Glyphs.Paste, 0, () => _ = CopyAsync(targets, plain: true, null)));
        }

        // 排成队列（PLAN-v40 R201，mac b6e5cc9a N9）：多选时才有，之后每按一次 Ctrl+V 粘下一条。队列是剪贴板这个功能的（只剩片段时没有）
        if (_mode.ShowsHistory && targets.Count > 1)
        {
            items.Add(new PaletteItem(T("排成队列"), Glyphs.Queue, 0, () => _ = QueueAsync(targets, null)));
        }

        // 转换 ›（PLAN-v40 R200，mac a57ba750 N1）：只对一条文字；这一行出不出现不用真转（Offers），子列表进去了才算（C8，mac lazySubmenu）
        if (single is not null && OffersTransforms(single))
        {
            items.Add(new PaletteItem(T("转换"), Glyphs.Swap, 0, null, LoadSubmenu: () => TransformItems(single)));
        }

        if (single is { Kind: ClipKind.Image } image && !string.IsNullOrWhiteSpace(image.OcrText))
        {
            items.Add(new PaletteItem(T("复制图中文字"), Glyphs.Ocr, 0, () => CopyText(image.OcrText!, recordOnHide: true, T("已复制图中文字"))));
        }

        if (targets.All(entry => entry.Kind == ClipKind.Files))
        {
            items.Add(new PaletteItem(T("复制路径"), Glyphs.Link, 0, () => CopyPaths(targets), "Ctrl+Shift+C"));
        }

        if (single is not null)
        {
            if (single.Kind == ClipKind.Files)
            {
                items.Add(new PaletteItem(T("打开"), Glyphs.OpenInNewWindow, 1, () => OpenTarget(single), "Ctrl+O"));
                items.Add(new PaletteItem(T("在资源管理器中显示"), Glyphs.Folder, 1, () => RevealFiles(single), "Ctrl+R"));
            }
            else if (single.Kind == ClipKind.Text && ContentForms.FirstLink(single.Text) is not null)
            {
                items.Add(new PaletteItem(T("打开链接"), Glyphs.Browser, 1, () => OpenTarget(single), "Ctrl+O"));
            }

            // 图片和不只是空白的文字都能钉（PLAN-v16 S4：文字排成卡片），在「翻译」前面
            if (CanPin && PinText.CanPin(single.Kind, single.Text))
            {
                items.Add(new PaletteItem(T("钉到屏幕"), Glyphs.Pin, 1, () => _ = PinImagesAsync(new[] { single })));
            }

            if (CanTranslate(single))
            {
                items.Add(new PaletteItem(T("翻译"), Glyphs.TextTranslate, 1, () => TranslateEntry(single), "Ctrl+T"));
            }

            if (single.Form == ContentForm.Json)
            {
                items.Add(new PaletteItem(_prettyJson ? T("显示原文") : T("美化 JSON"), Glyphs.Braces, 1, () =>
                {
                    _prettyJson = !_prettyJson;
                    Select(_selected, MotionCurve.Instant);
                }));
            }

            // 写这时按得动的那个键（mac）：搜索框空着是空格，有字时空格要打进框里，写 Ctrl+Y
            items.Add(new PaletteItem(T("放大预览"), Glyphs.View, 1, () =>
            {
                // 同按空格（mac：先选中这一条，再走同一个 toggleQuickLook）：记成在翻、链接卡去取预览
                SelectWhere(entry => entry.Id == single.Id);
                ToggleQuickLook();
            }, Query.Length == 0 ? T("空格") : "Ctrl+Y"));
        }
        else if (CanPin && targets.Any(entry => PinText.CanPin(entry.Kind, entry.Text)))
        {
            items.Add(new PaletteItem(T("钉到屏幕"), Glyphs.Pin, 1, () => _ = PinImagesAsync(targets.Where(entry => PinText.CanPin(entry.Kind, entry.Text)).ToList())));
        }

        // 收藏和收藏夹是剪贴板的、片段的几项是片段的：那个功能关着就没有（PLAN-v29 C1，mac fe98a71c）
        if (_mode.ShowsHistory)
        {
            var favorite = targets.All(entry => entry.Favorite);
            items.Add(new PaletteItem(favorite ? T("取消收藏") : T("收藏"), favorite ? Glyphs.Unfavorite : Glyphs.Star, 2, FavoriteSelected, "Ctrl+D"));
            // 置顶（PLAN-v39，mac issue #88）：收藏的一种排法，不设快捷键（Ctrl+P 是固定面板）
            var topped = targets.All(entry => entry.IsTopped);
            items.Add(new PaletteItem(topped ? T("取消置顶") : T("置顶"), topped ? Glyphs.Down : Glyphs.Up, 2, () => ToggleTop(targets)));
            if (Store?.Groups.Count is null or 0)
            {
                items.Add(new PaletteItem(T("放进新收藏夹…"), Glyphs.NewFolder, 2, () => ShowNewGroupFor(targets)));
            }
            else
            {
                items.Add(new PaletteItem(T("移到收藏夹"), Glyphs.Folder, 2, null, Submenu: GroupItems(targets)));
            }
        }

        if (_mode.ShowsSnippets && single is { Kind: ClipKind.Text, Snippet: false })
        {
            items.Add(new PaletteItem(T("存为片段"), Glyphs.Snippet, 2, () => ToggleSnippet(single)));
        }

        // 只剩片段时不给「移出片段」：移出去就成了看不见、到期会清掉的普通历史，要删用删除（mac）
        var snippets = targets.Where(entry => entry.Snippet).ToList();
        if (_mode.ShowsHistory && _mode.ShowsSnippets && snippets.Count > 0)
        {
            items.Add(new PaletteItem(T("移出片段"), Glyphs.SnippetRemove, 2, () => RemoveSnippets(snippets)));
        }

        if (single is not null)
        {
            items.Add(new PaletteItem(T("备注…"), Glyphs.Comment, 2, () => ShowNote(single)));
            // 片段的关键词：打关键词展开片段开着才有（关键词只在它那里有用；PLAN-v40 R205 同 mac，名字也同 mac 不带现在的关键词）
            if (single.Snippet && _mode.ShowsSnippets && KeywordsOn)
            {
                items.Add(new PaletteItem(T("关键词…"), Glyphs.Keyboard, 2, () => ShowKeyword(single)));
            }
            if (single.Kind == ClipKind.Text)
            {
                items.Add(new PaletteItem(T("编辑内容…"), Glyphs.Edit, 2, () => ShowEditContent(single), "Ctrl+E"));
            }
        }

        items.Add(new PaletteItem(T("删除"), Glyphs.Delete, 3, DeleteSelected, "Del", Danger: true));
        // 4 整个普通历史（PLAN-v29 C2，issue #62，mac a42b9b3e）：「全部」范围里、剪贴板开着、还有普通历史时才给
        if (_scope == ClipScope.All && _mode.ShowsHistory && Store is { } store && store.Items.Any(entry => !ClipboardStore.IsRetained(entry)))
        {
            items.Add(new PaletteItem(T("清空普通历史…"), Glyphs.ClearAll, 4, ConfirmClearHistory, Danger: true));
        }

        return items;
    }

    /// <summary>
    /// 「转换 ›」那一行给不给（mac offersTransforms）：一条不太长的文字。片段粘出去的是展开后的字：带占位符的（{clipboard}、{input}、日期、{cursor}、{uuid}）
    /// 到粘的那一刻才定，不给；不带的照给。ponytail: 要给就照粘贴先展开再转（还得接填空）。
    /// </summary>
    private static bool OffersTransforms(ClipEntry entry)
        => entry.Kind == ClipKind.Text && TextTransform.Offers(entry.Text) &&
           (!entry.Snippet ||
            SnippetRules.Expand(entry.Text!, DateTimeOffset.Now, () => string.Empty, () => null, _ => null).Text == entry.Text);

    /// <summary>「转换 ›」算过的（条目、正文、结果）：按条目缓存、连正文一起记，收起面板清空（mac transformCache）。</summary>
    private (long Id, string Text, List<(TextTransformKind Kind, string Text)> Results)? _transformCache;

    /// <summary>「转换 ›」的子列表：真进去（Ctrl+K 里进去、右键菜单画子菜单）时才算，选了粘贴换出来的字。</summary>
    private List<PaletteItem> TransformItems(ClipEntry entry)
    {
        var text = entry.Text ?? string.Empty;
        if (_transformCache is not { } cached || cached.Id != entry.Id || !string.Equals(cached.Text, text, StringComparison.Ordinal))
        {
            cached = (entry.Id, text, TextTransform.Results(text, ChineseScript.Convert));
            _transformCache = cached;
        }

        return cached.Results
            .Select(result => new PaletteItem(TextTransform.Title(result.Kind), TransformGlyph(result.Kind), TextTransform.Section(result.Kind),
                () => PasteTransformed(result.Text)))
            .ToList();
    }

    /// <summary>子列表每一项的符号（mac TextTransform.symbol）。</summary>
    private static string TransformGlyph(TextTransformKind kind) => kind switch
    {
        TextTransformKind.Uppercase => Glyphs.Uppercase,
        TextTransformKind.Lowercase => Glyphs.Lowercase,
        TextTransformKind.Capitalized => Glyphs.Capitalized,
        TextTransformKind.Tidy => Glyphs.Tidy,
        TextTransformKind.OneLine => Glyphs.OneLine,
        TextTransformKind.Simplified or TextTransformKind.Traditional => Glyphs.Chinese,
        TextTransformKind.UrlEncode => Glyphs.Percent,
        TextTransformKind.UrlDecode => Glyphs.Link,
        TextTransformKind.Base64Encode => Glyphs.Number,
        TextTransformKind.Base64Decode => Glyphs.PlainText,
        TextTransformKind.CompactJson => Glyphs.CompactLines,
        _ => Glyphs.Braces,
    };

    /// <summary>
    /// 「转换 ›」选了一项（mac paste(transformed:)）：换出来的字当新文字粘回原程序，和粘贴同一条路；记进历史（暂停记录、剪贴板关着时不记，
    /// 疑似密钥的不记——RecordOwnText 自己滤），原来那条不动、不挪到最前。没有可粘的窗口时只复制（同粘贴）。
    /// </summary>
    private void PasteTransformed(string text)
    {
        var service = ClipboardService.Instance;
        var target = OverlayHost.PasteTarget;
        if (target == default)
        {
            CopyText(text, recordOnHide: true);
            return;
        }

        _pendingCopy = null;
        Paster.Paste(target, () => ClipboardWriter.WriteText(text), service);
        if (Records)
        {
            service?.Store.RecordOwnText(text);
        }
    }

    /// <summary>
    /// Ctrl+K「排成队列」（PLAN-v40 R201，mac ClipboardPanelModel.queue）：按复制先后（同依次粘贴）一条一条备好写进剪贴板的样子——和粘贴同一种写法：
    /// 片段展开、{clipboard} 是排队这一刻的剪贴板、带不带格式看「默认粘贴为纯文本」，条与条之间不补换行——收起面板交给 PasteQueueHost。
    /// 带 {input} 的先问（填完回来接着排）；有用不了的条目（图片文件丢了、文件都被移走）整个不排，同粘贴。
    /// ponytail: 图片排队那一刻整张 PNG 读进内存、DIB 也转好，排着期间一直占着（十张大截图几十 MB），粘完 / 停就放掉（同 mac）；之后图被删、过期
    /// 照样粘得出来。要省再改成写剪贴板那一刻才读（读不到的跳过并说一声）。
    /// </summary>
    private async Task QueueAsync(List<ClipEntry> entries, IReadOnlyDictionary<string, string>? inputs)
    {
        if (entries.Count < 2)
        {
            return;
        }

        if (GoneReason(entries) is { } gone)
        {
            NoticeHost.Show(T("没能排成队列"), gone, NoticeTone.Error);
            return;
        }

        // 最后一个空的动词、条目全没了的标题同粘贴（mac 排队时 copies 是 false）
        if (inputs is null && AsksInputs(entries, T("粘贴"), T("没能粘贴"), (left, filled) => QueueAsync(left, filled)))
        {
            return;
        }

        try
        {
            var plain = DefaultPlain;
            var queued = new List<PasteQueueHost.Entry>();
            foreach (var entry in entries)
            {
                if (entry.Kind == ClipKind.Image)
                {
                    // 图片：PNG 字节和 DIB 这一刻就备好（mac 排队那一刻整份读进内存）
                    if (await ClipboardWriter.PrepareImageAsync(entry) is not { } image)
                    {
                        NoticeHost.Show(T("没能排成队列"), T("这张图片的文件已丢失"), NoticeTone.Error);
                        return;
                    }

                    queued.Add(new PasteQueueHost.Entry(ClipRowView.TitleText(entry), () => ClipboardWriter.WriteImagePng(image.Png, image.Dib)));
                    continue;
                }

                var expansion = Expander.Of(entry, Store, inputs ?? new Dictionary<string, string>());
                var rich = RichOf(entry);
                var files = entry.Files;
                queued.Add(new PasteQueueHost.Entry(
                    entry.Kind == ClipKind.Text ? entry.Text ?? string.Empty : ClipRowView.TitleText(entry),
                    expansion is { } expanded
                        ? () => ClipboardWriter.WriteText(expanded.Text)
                        : () => ClipboardWriter.WriteEntry(entry, rich.Html, rich.Rtf, plain),
                    entry.Kind == ClipKind.Files
                        ? () => files.Any(file => File.Exists(file) || Directory.Exists(file)) ? null : T("文件已被移走或删除")
                        : null));
            }

            // 剪贴板里马上是队列的第一条：面板里「仅复制」过的那条收起时不再挪
            _pendingCopy = null;
            OverlayHost.Hide(restoreForeground: true);
            PasteQueueHost.Start(queued);
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.queue-failed", ex);
            NoticeHost.Show(T("没能排成队列"), ErrorText.For(ex), NoticeTone.Error);
        }
    }

    /// <summary>
    /// 「清空普通历史…」（PLAN-v29 C2）：搜索线下面落下确认卡；Enter / 「清空」清掉（和 设置 › 剪贴板「立即清空普通历史…」同一个动作：
    /// 先提交撤销栈，收藏、片段、收藏夹里的留着，不能撤销），Esc / 「取消」不动。
    /// </summary>
    private void ConfirmClearHistory()
    {
        if (Store is not { } store)
        {
            return;
        }

        var count = store.Items.Count(entry => !ClipboardStore.IsRetained(entry));
        _dialogs.ShowClearHistory(count, () =>
        {
            // 「已删除 · 撤销 Ctrl+Z」不作数了：撤销栈跟着提交了
            Footer.HideNotice();
            var removed = store.ClearOrdinary();
            Refresh();
            // 提示走顶部的提示（mac 走刘海岛，PLAN-v39 对齐：Windows 的岛就是这个）
            NoticeHost.ShowWith(
                removed > 0 ? T("已清空普通历史") : T("没有可清空的普通历史"),
                removed > 0 ? T("删了 {0} 条，收藏和片段留着", removed) : string.Empty,
                removed > 0 ? NoticeTone.Success : NoticeTone.Normal, Glyphs.Delete, null);
        });
        OnDialogOpened();
        // 卡里没有输入框：焦点留在搜索框，Enter / Esc 才到得了面板（从右键菜单点进来时焦点可能不在这里）
        FocusSearch();
    }

    /// <summary>「移到收藏夹 ›」：各个收藏夹（都在里面的那个 ✓，再选一次移出）、「移出收藏夹」「新建收藏夹…」。</summary>
    private List<PaletteItem> GroupItems(List<ClipEntry> targets)
    {
        var items = new List<PaletteItem>();
        if (Store is not { } store)
        {
            return items;
        }

        foreach (var group in store.Groups.OrderBy(item => item.Position))
        {
            var id = group.Id;
            var inIt = targets.All(entry => entry.GroupId == id);
            items.Add(new PaletteItem(group.Name, Glyphs.Folder, 0, () => MoveToGroup(targets, inIt ? null : id), Checked: inIt));
        }

        if (targets.Any(entry => entry.GroupId is not null))
        {
            items.Add(new PaletteItem(T("移出收藏夹"), Glyphs.RemoveFrom, 1, () => MoveToGroup(targets, null)));
        }

        items.Add(new PaletteItem(T("新建收藏夹…"), Glyphs.NewFolder, 1, () => ShowNewGroupFor(targets)));
        return items;
    }

    private void MoveToGroup(List<ClipEntry> targets, string? groupId)
    {
        if (Store is not { } store)
        {
            return;
        }

        foreach (var entry in targets)
        {
            store.MoveToGroup(entry.Id, groupId);
        }

        Refresh(SelectedEntry?.Id);
    }

    private void RemoveSnippets(List<ClipEntry> snippets)
    {
        if (Store is { } store)
        {
            ChangeRetained(() => store.SetSnippet(snippets.Select(entry => entry.Id).ToList(), false), T("已移出片段"));
        }
    }

    /// <summary>右键菜单：和 Ctrl+K 同一份条目；分节是分隔线、子列表是子菜单、能勾选的打勾、删除是危险色；不带图标、不写键位（同 mac ActionContextMenu）。</summary>
    private MenuFlyout ContextMenu(List<ClipEntry> targets)
    {
        var menu = new MenuFlyout();
        void Fill(IList<MenuFlyoutItemBase> into, IReadOnlyList<PaletteItem> items)
        {
            var section = int.MinValue;
            foreach (var item in items)
            {
                if (section != int.MinValue && item.Section != section)
                {
                    into.Add(new MenuFlyoutSeparator());
                }

                section = item.Section;
                if (item.HasSubmenu)
                {
                    var sub = new MenuFlyoutSubItem { Text = item.Title };
                    Fill(sub.Items, item.SubmenuItems());
                    into.Add(sub);
                    continue;
                }

                var entry = item.Checked ? new ToggleMenuFlyoutItem { IsChecked = true } : new MenuFlyoutItem();
                entry.Text = item.Title;
                entry.IsEnabled = item.Run is not null;
                if (item.Danger)
                {
                    entry.Foreground = Theme.Brush("Kitty.Danger", Windows.UI.Color.FromArgb(255, 196, 43, 28));
                }

                var run = item.Run;
                entry.Click += (_, _) => run?.Invoke();
                into.Add(entry);
            }
        }

        Fill(menu.Items, ActionItems(targets));
        return menu;
    }

    /// <summary>有得翻（文字，或识别出文字的图片），翻译功能开着（mac canTranslate）。</summary>
    private static bool CanTranslate(ClipEntry entry)
        => Features.IsOn(Feature.Translate) &&
           (entry.Kind == ClipKind.Text ? !string.IsNullOrWhiteSpace(entry.Text) : entry.Kind == ClipKind.Image && !string.IsNullOrWhiteSpace(entry.OcrText));

    /// <summary>「钉到屏幕」归截图这个功能，它关着时没有（mac canPin）。</summary>
    private static bool CanPin => Features.IsOn(Feature.Screenshot);

    /// <summary>打开链接 / 用默认程序打开文件：没固定就先收起面板，再交给系统在后台打开（mac 体检 B13）。</summary>
    private bool OpenTarget(ClipEntry? entry)
    {
        if (entry is null)
        {
            return false;
        }

        var files = entry.Kind == ClipKind.Files;
        var targets = entry.Kind switch
        {
            ClipKind.Files => entry.Files.Where(OnDisk).ToList(),
            ClipKind.Text when ContentForms.FirstLink(entry.Text) is { } link => new List<string> { link.ToString() },
            _ => new List<string>(),
        };
        if (targets.Count == 0)
        {
            if (files)
            {
                NoticeHost.ShowWith(T("文件已不存在"), T("已被移走或删除"), NoticeTone.Warning, Glyphs.MissingFolder, null);
            }

            return files;
        }

        CloseUnlessPinned();
        foreach (var target in targets)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Warn($"clipboard.open-failed {ex.GetType().Name}");
                NoticeHost.Show(files ? T("打不开这个文件") : T("打不开这个链接"), ErrorText.For(ex), NoticeTone.Error);
            }
        }

        return true;
    }

    /// <summary>条目里还在的文件都选中（mac activateFileViewerSelecting）：散在好几个文件夹时一个文件夹开一扇。</summary>
    private void RevealFiles(ClipEntry entry)
    {
        var files = entry.Files.Where(OnDisk).Select(path => Path.TrimEndingDirectorySeparator(path)).ToList();
        if (files.Count == 0)
        {
            NoticeHost.ShowWith(T("文件已不存在"), T("已被移走或删除"), NoticeTone.Warning, Glyphs.MissingFolder, null);
            return;
        }

        CloseUnlessPinned();
        // ponytail: 只开前 4 个文件夹（同截图历史）
        foreach (var folder in files.GroupBy(path => Path.GetDirectoryName(path) ?? string.Empty, StringComparer.OrdinalIgnoreCase).Take(4))
        {
            if (folder.Key.Length == 0)
            {
                // 一整块盘没有上一级，直接打开它
                RevealInExplorer(folder.First());
                continue;
            }

            ShotHistoryWindow.SelectInExplorer(folder.Key, folder.ToList());
        }
    }

    private void CloseUnlessPinned()
    {
        if (!_pinned)
        {
            CloseRequested?.Invoke(false);
        }
    }

    // ---- 标签（范围、类型或形态、来源、收藏夹）

    /// <summary>搜索线里的标签（mac tokens 的顺序）：范围（收藏 / 片段）、类型或形态、来源、收藏夹；点 × 移除，点标签本身开筛选面板；⌫ 待删时底色加深。</summary>
    private void UpdateFilterChips()
    {
        SearchLineControl.ClearChips();
        var chips = new List<(string Text, Action Remove)>();
        // 摆着范围标签时（TabsShown，mac tokens）：范围和收藏夹在标签里，不出粉色标签
        if (!TabsShown && _scope != _mode.Home)
        {
            // 只剩片段时片段就是起点，不出标签（PLAN-v29 C1）
            chips.Add((_scope == ClipScope.Favorites ? L10n.Id("clipboard.scope.favorites", "收藏") : L10n.Id("clipboard.scope.snippets", "片段"),
                () => SetScope(_mode.Home)));
        }

        if (_formFilter is { } form)
        {
            chips.Add((ContentForms.Title(form), () =>
            {
                _formFilter = null;
                _kindFilter = null;
                Refresh(restart: true);
                UpdateFilterChips();
            }));
        }
        else if (_kindFilter is { } kind)
        {
            chips.Add((kind switch { ClipKind.Image => T("图片"), ClipKind.Files => T("文件"), _ => T("文本") }, () =>
            {
                _kindFilter = null;
                Refresh(restart: true);
                UpdateFilterChips();
            }));
        }

        if (_sourceFilter is { } source)
        {
            var name = Sources().FirstOrDefault(item => string.Equals(item.Exe, source, StringComparison.OrdinalIgnoreCase)).Name
                       ?? Path.GetFileNameWithoutExtension(source);
            chips.Add((name, () =>
            {
                _sourceFilter = null;
                Refresh(restart: true);
                UpdateFilterChips();
            }));
        }

        if (!TabsShown && _groupFilterId is { } id)
        {
            chips.Add((Store?.GroupName(id) ?? T("收藏夹"), () =>
            {
                _groupFilterId = null;
                RefreshGroups();
                Refresh(restart: true);
            }));
        }

        _chipRemovers.Clear();
        for (var index = 0; index < chips.Count; index++)
        {
            var (text, remove) = chips[index];
            _chipRemovers.Add((text, remove));
            var chip = SearchLineControl.AddChip(text, () =>
            {
                // 对话框开着时标签点不动（mac .disabled(dialog != nil)）：别在它上面再弹筛选面板、把列表换掉
                if (_dialogs.IsOpen)
                {
                    return;
                }

                remove();
                FocusSearch();
            });
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(chip, T("筛选：{0}", text));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(chip, T("按删除键移除"));
            chip.Tapped += (_, args) =>
            {
                args.Handled = true;
                if (!_dialogs.IsOpen)
                {
                    OpenFilterPalette();
                }
            };
            // 待删（⌫ 第一下）底色 0.12 → 0.30，不删了再淡回去，snap（mac TokenChip）
            var armed = _pendingChip && index == chips.Count - 1;
            if (armed != (_pendingShown == text))
            {
                var accent = Theme.AccentColor;
                var armedFill = new SolidColorBrush(Windows.UI.Color.FromArgb(77, accent.R, accent.G, accent.B));
                var to = armed ? armedFill : chip.Background;
                if (!armed)
                {
                    chip.Background = armedFill;
                }

                chip.BackgroundTransition = new BrushTransition { Duration = MotionCurves.Of(MotionCurve.Snap)!.Value.Settle };
                chip.Loaded += (_, _) => chip.Background = to;
            }
            else if (armed)
            {
                var accent = Theme.AccentColor;
                chip.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(77, accent.R, accent.G, accent.B));
            }
        }

        _pendingShown = _pendingChip && chips.Count > 0 ? chips[^1].Text : null;

        if (!_palette.IsOpen)
        {
            SearchBox.PlaceholderText = chips.Count > 0 ? T("搜索") : DefaultPlaceholder;
        }

        UpdateTabs();
    }

    private void RemoveLastChip()
    {
        if (_chipRemovers.Count > 0)
        {
            _chipRemovers[^1].Remove();
        }

        UpdateFilterChips();
    }

    // ---- 复制

    /// <summary>Ctrl+C / 仅复制（mac copySelection）。</summary>
    private void CopySelected() => _ = CopyAsync(SelectedEntries, plain: false, null);

    /// <summary>复制路径（全是文件时，多个按换行拼）；同 Ctrl+C：面板开着时列表不动，收起时才记成一条新历史。</summary>
    private bool CopyPaths(List<ClipEntry> targets)
    {
        if (targets.Count == 0 || !targets.All(entry => entry.Kind == ClipKind.Files))
        {
            return false;
        }

        CopyText(string.Join("\r\n", targets.SelectMany(entry => entry.Files)), recordOnHide: true, T("已复制路径"));
        return true;
    }

    // ---- Ctrl+Y 放大预览（PLAN-v9-clipboard D3）

    private void ToggleQuickLook()
    {
        if (_quickLook?.IsOpen == true)
        {
            _quickLook.Hide();
            return;
        }

        if (SelectedEntry is null)
        {
            SystemSound.Beep();
            return;
        }

        // 大卡开着时新条目进来（大卡里 Ctrl+C 复制了一段）选中不跳：大卡跟着选中走，会当场换成刚复制的那段（mac 体检 B11）
        _palette.Close();
        _browsing = true;
        ShowQuickLook();
        ScheduleLinkPreview();
    }

    /// <summary>
    /// 打开放大卡，或换成当前选中的那条（以剪贴板面板为中心；多选着也是看选中的这一条，mac selectedItem）。animated：换条目时内容淡入（连发时不）；
    /// resizes：内容当场换的，窗口的大小照样滑过去。
    /// </summary>
    private void ShowQuickLook(bool animated = true, bool resizes = false)
    {
        if (SelectedEntry is not { } entry || XamlRoot?.ContentIslandEnvironment is not { } island)
        {
            return;
        }

        var panel = (Windows.Win32.Foundation.HWND)Microsoft.UI.Win32Interop.GetWindowFromWindowId(island.AppWindowId);
        _quickLook ??= new ClipQuickLook();
        var (third, title, glyph) = entry.Kind switch
        {
            ClipKind.Files => ((Action<ClipEntry>?)RevealFiles, T("在资源管理器中显示"), Glyphs.Folder),
            ClipKind.Image when CanPin => (item => _ = PinImagesAsync(new[] { item }), T("钉到屏幕"), Glyphs.Pin),
            _ when entry.Form == ContentForm.Link => (item => OpenTarget(item), T("打开"), Glyphs.Browser),
            _ when entry.Form == ContentForm.Json => (_ =>
            {
                _prettyJson = !_prettyJson;
                Select(_selected, MotionCurve.Instant);
            }, _prettyJson ? T("原文") : T("美化"), Glyphs.Braces),
            // 收藏是剪贴板的：只剩片段时页脚没有第 3 个（PLAN-v29 C1）
            _ when !_mode.ShowsHistory => (null, string.Empty, string.Empty),
            // 只改大卡里的这一条，不管列表里勾着什么（mac）；库一改列表就刷新，Refresh 看到收藏变了把大卡重画一次
            _ => (item =>
            {
                if (Store is { } store)
                {
                    ChangeRetained(() => store.ToggleFavorite(item.Id), T("已取消收藏"));
                }
            }, entry.Favorite ? T("取消收藏") : T("收藏"), entry.Favorite ? Glyphs.FavoriteFilled : Glyphs.Star),
        };
        _quickLook.Show(
            entry,
            Query,
            entry.Form == ContentForm.Json ? DisplayText(entry) : entry.Text ?? string.Empty,
            new QuickLookActions(
                // 粘贴的是这张卡上的这一条，不管列表里勾选了什么（mac）
                () =>
                {
                    _checked.Clear();
                    SetViewChecked(null);
                    PasteDefault();
                },
                item => _ = CopyAsync(new List<ClipEntry> { item }, plain: false, null),
                third,
                title,
                glyph,
                () =>
                {
                    _quickLook?.Hide(animated: false);
                    OpenActionPalette();
                }),
            panel,
            () => SelectedOnScreen(panel),
            abovePanel: _cards,
            animated: animated,
            resizes: resizes);
    }

    /// <summary>选中的那一条在屏幕上的哪一块（物理像素）：放大预览从它长出来、缩回它（mac cardScreenFrame）；面板收起了、滚出可见区了是 null。</summary>
    private unsafe RectInt32? SelectedOnScreen(Windows.Win32.Foundation.HWND panel)
    {
        FrameworkElement view = _cards && _shelf is not null ? _shelf : _list;
        if (!_active || view.XamlRoot is not { } root || (_cards && _shelf is { } shelf ? shelf.SelectedRect() : _list.SelectedRect()) is not { } rect)
        {
            return null;
        }

        var at = view.TransformToVisual(null).TransformBounds(rect);
        var origin = default(System.Drawing.Point);
        PInvoke.ClientToScreen(panel, &origin);
        var scale = root.RasterizationScale;
        return new RectInt32(
            origin.X + (int)Math.Round(at.X * scale), origin.Y + (int)Math.Round(at.Y * scale),
            (int)Math.Round(at.Width * scale), (int)Math.Round(at.Height * scale));
    }

    // ---- 对话框（画在面板里，PLAN-v9-clipboard D2）

    private void OnDialogOpened()
    {
        _palette.Close();
        _quickLook?.Hide(animated: false);
        SetShelfScrim(true);
        SetTabsEnabled(false);
        // 对话框开着时底栏（卡片样式是顶栏）的动作点不动：点「粘贴」会收起面板、丢掉对话框里没保存的字（mac 同）
        Footer.SetActionsEnabled(false);
        HeightRequested?.Invoke(ContentHeightDip, !_cards);
    }

    private void OnDialogClosed()
    {
        SetShelfScrim(false);
        SetTabsEnabled(true);
        Footer.SetActionsEnabled(true);
        if (_active)
        {
            HeightRequested?.Invoke(ContentHeightDip, !_cards);
            FocusSearch();
            NoteActivity();
        }
    }

    /// <summary>打关键词展开片段开着（mac SnippetExpander.isOn）：新建片段问不问关键词、Ctrl+K 有没有「关键词…」。</summary>
    private static bool KeywordsOn => SettingsService.Current.ClipboardSnippetExpand && Features.IsOn(Feature.Snippets);

    /// <summary>新建片段（Ctrl+N）：名称（可选，存成备注）+ 正文；被当前范围 / 筛选 / 搜索挡住看不见时（像没存上）才说一声「已存为片段」（mac saveSnippet）。</summary>
    private void ShowNewSnippet()
    {
        // 关键词只在「打关键词展开片段」开着时问（PLAN-v40 R205，mac keywordsOn）
        _dialogs.ShowNewSnippet(Store?.KeywordOthers(null) ?? Array.Empty<SnippetKeyword.Other>(), ClipDialogHost.PlaceholderHelp, KeywordsOn, (name, keyword, body) =>
        {
            if (Store?.AddSnippet(body, name, keyword) is not { } entry)
            {
                return;
            }

            Refresh(entry.Id);
            if (_visible.All(item => item.Id != entry.Id))
            {
                NoticeHost.ShowWith(T("已存为片段"), SelectionAnnouncement.Excerpt(body), NoticeTone.Success, Glyphs.Snippet, null);
            }
        });
        OnDialogOpened();
    }

    /// <summary>
    /// 编辑内容（Ctrl+E）：只改正文，不改类型、不换范围；提示只说相关的——片段列占位符，带格式的写「保存后不再保留原来的格式」。
    /// </summary>
    private void ShowEditContent(ClipEntry? target = null)
    {
        var entry = target ?? SelectedEntry;
        if (entry is not { Kind: ClipKind.Text } || Store is not { } store)
        {
            return;
        }

        var hint = entry.Snippet ? ClipDialogHost.PlaceholderHelp
            : entry.Rich ? T("保存后不再保留原来的格式") : null;
        // 标题片段也叫「编辑内容」（PLAN-v40 R205，同 mac）
        _dialogs.ShowEdit(entry.Text ?? string.Empty, hint, body =>
        {
            store.UpdateText(entry.Id, body);
            Refresh(entry.Id);
        });
        OnDialogOpened();
    }

    /// <summary>片段的关键词（PLAN-v26 C4）：Ctrl+K「关键词…」、右键同名一项；只给片段。</summary>
    private void ShowKeyword(ClipEntry entry)
    {
        if (Store is not { } store || !entry.Snippet)
        {
            return;
        }

        _dialogs.ShowKeyword(entry.Keyword, store.KeywordOthers(entry.Id), keyword =>
        {
            store.SetKeyword(entry.Id, keyword);
            Refresh(entry.Id);
        });
        OnDialogOpened();
    }

    /// <summary>备注：单行，Enter 保存、空着保存 = 清除；所有条目都能写。</summary>
    private void ShowNote(ClipEntry entry)
    {
        _dialogs.ShowNote(entry.Note, note =>
        {
            Store?.SetNote(entry.Id, note);
            Refresh(entry.Id);
        });
        OnDialogOpened();
    }

    /// <summary>新建收藏夹（「放进新收藏夹…」「新建收藏夹…」）：建好就把这几条放进去。</summary>
    private void ShowNewGroupFor(List<ClipEntry> targets)
    {
        _dialogs.ShowNewGroup(name =>
        {
            if (Store is not { } store)
            {
                return null;
            }

            if (store.CreateGroup(name) is not { } group)
            {
                return CreateProblem(store);
            }

            MoveToGroup(targets, group.Id);
            return null;
        });
        OnDialogOpened();
    }

    private void ShowManageGroups()
    {
        if (Store is not { } store)
        {
            return;
        }

        _dialogs.ShowManageGroups(new ClipGroupsModel(
            Groups: () => store.Groups.OrderBy(group => group.Position)
                .Select(group => (group.Id, group.Name, store.Items.Count(entry => entry.GroupId == group.Id)))
                .ToList(),
            Create: name => store.CreateGroup(name) is null ? CreateProblem(store) : null,
            Rename: (id, name) => store.RenameGroup(id, name) ? null : T("名称为空或已有同名收藏夹"),
            Delete: (id, name) =>
            {
                store.DeleteGroup(id);
                RefreshGroups();
                Refresh();
                ShowUndo(T("已删除收藏夹「{0}」", name));
            },
            Move: (id, delta) => store.MoveGroup(id, delta),
            CanUndo: () => store.CanUndo,
            Undo: UndoDelete));
        OnDialogOpened();
    }

    /// <summary>收藏夹没建成的原因：到了上限，或者名字不能用（mac 就一句）。</summary>
    private static string CreateProblem(ClipboardStore store)
        => store.Groups.Count >= ClipGroups.MaxCount ? T("收藏夹最多 {0} 个", ClipGroups.MaxCount) : T("名称为空或已有同名收藏夹");

    private static void RevealInExplorer(string path)
    {
        try
        {
            var arguments = File.Exists(path) ? $"/select,\"{path}\"" : $"\"{path}\"";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = arguments,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.reveal-failed {ex.GetType().Name}");
        }
    }
}
