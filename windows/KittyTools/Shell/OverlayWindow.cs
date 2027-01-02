// 浮层：剪贴板面板和启动器共用的窗口。
// WinUI Window + OverlappedPresenter：无标题栏、保留边框（系统圆角 / 阴影 / 细描边）。
// 置顶、不可缩放、不进任务栏和 Alt+Tab；内容用亚克力。
// 关闭：Esc、Ctrl+W、再按一次热键、失去激活（不还前台）。
// 出现在哪（PLAN-v12 N2，mac b923b882）：设置 › 剪贴板 / 启动器「面板位置」——屏幕上方（默认）/ 跟随鼠标 / 上次位置；
// 按住面板上没有控件的地方（底栏的字、空白处）拖动能挪，松手记下左上角（上次位置用它，没拖过按屏幕上方）。
// 拖边改大小（PLAN-v14 V9–V11，mac 3e94388d）：系统的拖边（PanelResize），左右改宽（560–1200）、下边改最多几行（6.5–14.5，按半行吸附）、
// 下面两个角两样一起；顶边不动。拖的时候内容改高度先不做，松手记进设置（这台电脑自己的，不导出）、再按新上限改一次高度。
// 剪贴板的卡片样式（PLAN-v39，mac OverlayPanel bottomSpanning）：鼠标所在屏工作区底部横跨、左右下各留 8，从底边升起；
// 不能拖、不能拖边、不记位置；开对话框时往上长（底边不动）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal enum OverlayKind
{
    Clipboard,
    Launcher,
}

internal sealed unsafe class OverlayWindow : Window
{
    private readonly Grid _host;
    private readonly PanelResize _resize;

    /// <summary>这次的宽（DIP）：设置里记着的（拖左右边改的），夹在 560–1200 和工作区里；没记过 720。</summary>
    private double _widthDip = PanelMetrics.DefaultPanelWidth;

    /// <summary>面板跟着内容改高的那根弹簧（mac setContentHeight）。</summary>
    private readonly FrameSpring _heightSpring;

    /// <summary>挤压弹开、卡片样式从底边升起。</summary>
    private readonly PanelEntrance _entrance;

    private ClipboardPanel? _clipboard;
    private LauncherPanel? _launcher;
    private OverlayKind _kind;
    private HWND _hwnd;
    private HWND _previousForeground;
    private bool _visible;
    private bool _hiding;
    // 固定面板（第三版 §4）：固定后点别处不收起，粘贴粘进最近一个不是本 App 的前台窗口。
    private bool _pinned;
    /// <summary>这一次呼出：呼出前点开的慢程序启动完抢走前台时拿回来（PLAN-v41 复查 C3，mac LaunchSteal）；收起就放掉。</summary>
    private LaunchSteal? _launchSteal;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _foregroundTimer;
    private double _scale = 1;
    /// <summary>这次出现在的那块屏的工作区（长高时夹进去）。</summary>
    private WorkArea _work = new(int.MinValue / 2, int.MinValue / 2, int.MaxValue / 2, int.MaxValue / 2);
    private double _heightDip = 520;
    private bool _heightRequestedWhileSizing;

    // 拖动挪面板：按下时记下光标和窗口的位置，挪出 4 DIP 才算拖（之前不抓指针，单击照常落到下面的元素上）。
    private bool _dragArmed;
    private bool _dragging;
    private System.Drawing.Point _dragStartCursor;
    private PointInt32 _dragStartWindow;

    public OverlayWindow()
    {
        Title = T("{0} 浮层", Paths.ProductName);
        _host = new Grid { RequestedTheme = Theme.ElementTheme };

        Content = _host;
        SystemBackdrop = new AcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = true;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        // REVIEW R64 A：Alt+F4 不真关（关掉以后 OverlayHost 还指着这扇窗，下次按热键就失灵到重启），当成 Esc 收起。
        // AppWindow.Closing 只在系统入口（Alt+F4、标题栏）关的时候来，代码里的 Close() 不经过它。
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            HideOverlay(restoreForeground: true, fades: true);
        };

        _heightSpring = new FrameSpring(height =>
        {
            _heightDip = height;
            ApplyHeight(height);
        });
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        _entrance = new PanelEntrance(this);
        Activated += OnActivated;
        _resize = new PanelResize(_hwnd, SizeLimits);
        _resize.Started += () =>
        {
            _entrance.Finish();
            _heightSpring.Stop();
            _heightRequestedWhileSizing = false;
        };
        _resize.Ended += OnResized;

        // 只收没被控件处理掉的按下（输入框、按钮、列表项自己处理）；挪动、松手连处理过的也收（拖动中指针在 _host 上）。
        _host.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnHostPointerPressed), false);
        _host.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnHostPointerMoved), true);
        _host.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => EndDrag()), true);
        _host.PointerCaptureLost += (_, _) => EndDrag();
        // 面板样式在别处换了（同步、导入、设置页）：开着的剪贴板面板收起，下一次呼出是另一种样子（mac applyClipboardStyle，PLAN-v39）
        SettingsService.Changed += () =>
        {
            if (_visible && _kind == OverlayKind.Clipboard && _clipboard is { } clipboard &&
                clipboard.IsCards != (SettingsService.Current.ClipboardStyle == "cards"))
            {
                HideOverlay(restoreForeground: false);
            }
        };
    }

    public bool IsVisible => _visible;

    public OverlayKind Kind => _kind;

    public HWND PasteTarget => _previousForeground;

    /// <summary>固定着（只有剪贴板面板能固定）。</summary>
    public bool IsPinned => _pinned;

    /// <summary>点别处不收：固定着，或者剪贴板的对话框里有没存的字（PLAN-v76 R515，mac isPinned || hasDraft；原来写到一半去别处点一下，字就丢了）。</summary>
    public bool Stays => _pinned || (_kind == OverlayKind.Clipboard && _clipboard?.HasDraft == true);

    /// <summary>给启动器带一个查询（调试 / 从剪贴板等入口打开用）。</summary>
    public void SetLauncherQueryInner(string query) => _launcher?.SetQuery(query);

    /// <summary>自检档的操作脚本用（LauncherProbe）。</summary>
    internal LauncherPanel? Launcher => _launcher;

    internal ClipboardPanel? Clipboard => _clipboard;

    /// <summary>Ctrl+P / 底栏图钉：固定后点别处不收起（Esc 照样收）。记进设置，下次呼出照旧固定着。</summary>
    public void TogglePin()
    {
        _pinned = !_pinned;
        SettingsService.Current.ClipboardPinned = _pinned;
        SettingsService.Save();
        // 提示在面板底栏左边（PLAN-v7 §3.1），图钉跟着换样子。
        _clipboard?.SetPinned(_pinned);
        FollowForeground();
    }

    /// <summary>固定时用户可能点进别的程序再回来：隔一会儿记一下「最近一个不是本 App 的前台窗口」，粘贴就粘进它；没固定着就停。</summary>
    private void FollowForeground()
    {
        if (!Stays)
        {
            _foregroundTimer?.Stop();
            return;
        }

        // 计时器只在建的时候挂一次 Tick（REVIEW R51：以前每固定一次多挂一个，固定 N 次后每 400 ms 跑 N 遍）。
        if (_foregroundTimer is null)
        {
            _foregroundTimer = DispatcherQueue.CreateTimer();
            _foregroundTimer.Interval = TimeSpan.FromMilliseconds(400);
            _foregroundTimer.IsRepeating = true;
            _foregroundTimer.Tick += (_, _) => TrackExternalForeground();
        }

        _foregroundTimer.Start();
    }

    /// <summary>键盘在面板里，或在归它的窗口（放大预览）里（mac isKeyWindow）；还隐身着等第一帧的也算（马上就归它）。</summary>
    public bool HasKeyboard
    {
        get
        {
            var current = Foreground.Get();
            return _revealing || current == _hwnd || IsOwned(current);
        }
    }

    /// <summary>归面板所有的窗口（放大预览）。</summary>
    private bool IsOwned(HWND window)
        => window != default && GetWindow((IntPtr)window.Value, 4 /* GW_OWNER */) == (IntPtr)_hwnd.Value;

    /// <summary>开着、键盘在别的程序那里（固定着点过别处）时再按一次快捷键：把键盘拿回来，粘贴落回刚才那个程序（mac OverlayPanel.toggle）。</summary>
    public void TakeKeyboard()
    {
        var current = Foreground.Get();
        if (current != default && (!Foreground.IsOurs(current) || NoteEditing.Focused() is not null))
        {
            _previousForeground = current;
        }

        _launchSteal?.Summoned();
        // 焦点回搜索框在 OnActivated 的 CodeActivated 那一支
        Activate();
        Foreground.Restore(_hwnd);
    }

    private void TrackExternalForeground()
    {
        if (!_visible || !Stays)
        {
            _foregroundTimer?.Stop();
            return;
        }

        var current = Foreground.Get();
        if (current != default && !Foreground.IsOurs(current) && current != _hwnd)
        {
            _previousForeground = current;
        }
    }
    public void SetClipboardQuery(string query) => _clipboard?.SetQuery(query);

    public void ShowOverlay(OverlayKind kind)
    {
        IdleReclaimer.Cancel();
        Log.Info($"overlay.begin kind={kind}");
        // 开着时换成另一块（剪贴板 ↔ 启动器）：窗口一直在屏上，不用先隐身（还隐身着等第一帧的照样重新等）
        var shown = _visible && !_revealing;
        _kind = kind;
        _pinned = kind == OverlayKind.Clipboard && SettingsService.Current.ClipboardPinned;
        _host.RequestedTheme = Theme.ElementTheme;
        // 开着时换成另一块（剪贴板 ↔ 启动器）也算一次呼出（mac summoned()）
        if (_visible && _launchSteal is not null)
        {
            _launchSteal.Summoned();
        }
        else
        {
            _launchSteal?.End();
            _launchSteal = new LaunchSteal();
        }

        var before = Foreground.Get();
        // 便签的正文拿着焦点（全部便签窗口、那叠里打开的、浮动便签）：粘进那条便签（PLAN-v13 第 8 批，同 mac「从剪贴板 / 启动器粘贴落进便签」；
        // 还前台 + Ctrl+V，正文自己的粘贴接住：纯文本、图片照常）
        if (before != default && (!Foreground.IsOurs(before) || NoteEditing.Focused() is not null))
        {
            _previousForeground = before;
        }
        else if (TranslateHost.HasKeyboard && HotKeyBlocker.LastAppWindow is var app && RunningProcesses.IsOnScreen(app))
        {
            // 键盘在固定着的翻译浮窗里（它留在原处）：粘贴落回它前面那个程序（mac 的浮窗不换前台）
            _previousForeground = new HWND(app);
        }
        else
        {
            // REVIEW R56：从托盘、设置窗、截图历史这些自己的窗口里打开时，前台是自己，
            // 不能留着上一次的目标——那会把内容粘进一个跟这次无关的旧窗口。清空 = 只复制。
            _previousForeground = default;
        }

        // 收起前改高度的弹簧可能还没走完（变高 0.18 s）：停掉它，不然露出来以后被拖回上一次要的高度（PLAN-v41 R214，mac b8668fe0 / 3bc57bae）
        _heightSpring.Stop();
        _entrance.Stop();
        _host.Children.Clear();
        if (kind == OverlayKind.Clipboard && ClipboardService.Instance is not null)
        {
            _clipboard ??= CreateClipboardPanel();
            _host.Children.Add(_clipboard);
        }
        else
        {
            _launcher ??= CreateLauncherPanel();
            _host.Children.Add(_launcher);
        }

        // 先把内容填好，再按内容算第一次高度（PLAN-v2 §3.5：高度随内容）。
        if (kind == OverlayKind.Clipboard && _clipboard is not null)
        {
            _clipboard.OnShown();
            _heightDip = _clipboard.ContentHeightDip;
        }
        else if (_launcher is not null)
        {
            _launcher.OnShown();
            _heightDip = _launcher.ContentHeightDip;
            if (OverlayHost.PendingLauncherQuery is { } pending)
            {
                OverlayHost.PendingLauncherQuery = null;
                _launcher.SetQuery(pending);
                _heightDip = _launcher.ContentHeightDip;
            }
        }

        Log.Info($"overlay.content kind={kind} height={_heightDip:F0}");
        _resize.Enabled = !Cards;
        if (Cards)
        {
            PositionShelf(_heightDip);
        }
        else
        {
            PositionAtPointer(_heightDip);
        }

        _visible = true;
        FollowForeground();
        var panel = kind == OverlayKind.Clipboard ? (FrameworkElement)_clipboard! : _launcher!;
        if (shown)
        {
            Activate();
            Foreground.Restore(_hwnd);
            // 窗口一直露着，只有换上来的那一块淡入
            Motion.Appear(panel);
            Enter();
        }
        else
        {
            // 先隐身、画上几帧再露面（WindowReveal；2026-12-12 --motion-screen-test 逐帧量到：藏过的面板每次呼出，这一次的第一帧画出来之前
            // 窗口整块是白的，100 ms 上下，深色也是）；显形时整扇淡入，入场从那一刻开始
            Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(panel).Opacity = 1f;
            // 刚淡出的替身还在时直接盖住它，不再淡一遍、不再入场（mac present）
            var appears = !PanelStandIn.JustDismissed(this);
            _revealing = true;
            WindowReveal.WhenDrawn(this, () =>
            {
                Activate();
                Foreground.Restore(_hwnd);
            }, () =>
            {
                _revealing = false;
                if (_visible && appears)
                {
                    Enter();
                }
            }, fades: appears, rises: Cards);
        }

        if (kind == OverlayKind.Clipboard)
        {
            DispatcherQueue.TryEnqueue(() => _clipboard?.FocusSearch());
        }
        else
        {
            DispatcherQueue.TryEnqueue(() => _launcher?.FocusSearch());
        }

        Log.Info($"overlay.show kind={kind} height={_heightDip:F0}");
    }

    /// <summary>
    /// 入场：原地淡入，内容不动（mac 2026-12-21 起所有面板都不再往下落 6）；卡片样式整扇从屏幕底边升起，
    /// 开了「呼出面板时挤压弹开」时整扇挤压弹开（PanelEntrance）。
    /// </summary>
    private void Enter()
    {
        if (Cards)
        {
            _entrance.Rise();
        }
        else if (SettingsService.Current.PanelSqueezeEntrance)
        {
            _entrance.Squeeze();
        }
    }

    /// <summary>正隐身着等第一帧（WindowReveal 还没显形）：这时又呼出照旧当成没露面。</summary>
    private bool _revealing;

    /// <summary>
    /// 收起。fades：用户关掉的（Esc、Ctrl+W、点别处、再按一次快捷键）——原地盖一张替身淡掉（PanelStandIn，mac OverlayPanel.dismiss；
    /// 卡片样式的替身同时往下沉）；程序自己收的（粘贴、打开设置、截图）当场没（mac hide）。
    /// </summary>
    public void HideOverlay(bool restoreForeground, bool fades = false)
    {
        if (!_visible)
        {
            return;
        }

        _hiding = true;
        try
        {
            _visible = false;
            _pinned = false;
            _launchSteal?.End();
            _launchSteal = null;
            _foregroundTimer?.Stop();
            // 先收窗口再让内容复位（替身照的是屏幕上此刻的样子）；还隐身着等第一帧的没有样子可照
            PanelStandIn.Hide(this, fades && !_revealing, sinks: Cards);
            _entrance.Stop();
            _clipboard?.OnHidden(keepsDraft: _kind != OverlayKind.Clipboard);
            _launcher?.OnHidden();
            // 所有面板都收起两分钟后回收可以重建的缓存（第二版 §4.2）。
            IdleReclaimer.Schedule();
            Log.Info($"overlay.hide kind={_kind} restore={restoreForeground}");
            if (restoreForeground && _previousForeground != default)
            {
                Foreground.Restore(_previousForeground);
            }
        }
        finally
        {
            _hiding = false;
        }
    }

    /// <summary>预建两块面板（不显示），第一次打开就不用再建 XAML 树。</summary>
    public void PrewarmPanels()
    {
        _clipboard ??= CreateClipboardPanel();
        _launcher ??= CreateLauncherPanel();
        Log.Info("overlay.prewarmed");
    }

    public void AuditAccessibility()
    {
        if (_clipboard is not null)
        {
            AccessibilityAudit.Run(_clipboard, "clipboard");
        }

        if (_launcher is not null)
        {
            AccessibilityAudit.Run(_launcher, "launcher");
        }
    }

    private ClipboardPanel CreateClipboardPanel()
    {
        var panel = new ClipboardPanel();
        panel.CloseRequested += byUser => HideOverlay(restoreForeground: true, fades: byUser);
        // PLAN-v28 X9：齿轮 / Ctrl+, 落到「单击条目直接粘贴」（面板怎么用那一组的头一行），只剩片段时落到 设置 › 片段（PLAN-v29 C1）；
        // 底栏「没记下来」那句的「设置…」落到「不记录疑似密钥和银行卡号」（PLAN-v29 C3）。落到哪一行由面板给。
        panel.SettingsRequested += item =>
        {
            HideOverlay(restoreForeground: false);
            ShellRuntime.Instance?.ShowSettingsItem(item);
        };
        panel.HeightRequested += RequestHeight;
        // 底栏图钉 / Ctrl+P（以前这条事件没人接，点了没反应）。
        panel.PinRequested += TogglePin;
        return panel;
    }

    private LauncherPanel CreateLauncherPanel()
    {
        var panel = new LauncherPanel();
        // 启动器跑一条命令之前也从这里收起，那种要当场没（接着可能就是截图）：手上按着 Esc / W（Ctrl+W）的才是用户关掉
        panel.CloseRequested += () => HideOverlay(
            restoreForeground: true, fades: PInvoke.GetKeyState(0x1B /* VK_ESCAPE */) < 0 ||
                                            (PInvoke.GetKeyState('W') < 0 && PInvoke.GetKeyState(0x11 /* VK_CONTROL */) < 0));
        panel.SettingsRequested += () =>
        {
            HideOverlay(restoreForeground: false);
            // PLAN-v28 X9：落到「空搜索框里列出常用」
            ShellRuntime.Instance?.ShowSettingsItem("launcher.frequent");
        };
        panel.HeightRequested += RequestHeight;
        return panel;
    }

    /// <summary>
    /// 内容高度变了：顶边不动，只改高度（PLAN-v2 §3.5）。按内容变化（换选中、换范围、开面板、后到的结果）走不回弹的弹簧
    /// （变高 0.18 s、变矮 0.14 s，同 mac Style.Motion.panelTaller / panelShorter，PLAN-v41）；连着打字、Ctrl+K 菜单开着时不带动画，直接跳。
    /// </summary>
    private void RequestHeight(double dip, bool animated)
    {
        // 正在拖边：内容要的高度先不做（松手后按新上限再改一次）
        if (_resize.IsSizing)
        {
            _heightRequestedWhileSizing = true;
            return;
        }

        // 弹簧还在走：眼下的高度是半路上的，和这次要的一样也照改——往高里刚起步又要回原来的高度时，按眼下的高度比就跳过了，
        // 弹簧接着走完、停在高的那头，下面留一大块空白（PLAN-v41 R214，mac 17c8252b：启动器打 z 马上删掉）
        if (!_visible || (Math.Abs(dip - _heightDip) < 1 && !_heightSpring.IsRunning))
        {
            return;
        }

        if (!animated || Motion.Reduced)
        {
            _heightSpring.Stop();
            _heightDip = dip;
            ApplyHeight(dip);
            return;
        }

        var lead = WindowStage.Hold(this, 0, MonitorLayout.Pixels(dip, _scale) * 1.05);
        _heightSpring.Start(_heightDip, dip, MotionCurves.PanelHeight(_heightDip, dip), lead);
    }

    private void ApplyHeight(double dip)
    {
        if (Cards)
        {
            // 底边不动、往上长（夹在工作区里）
            var shelf = ClipShelfLayout.Frame(_work, _scale, dip);
            Settle(new RectInt32(shelf.X, shelf.Y, shelf.Width, shelf.Height));
            return;
        }

        var widthPx = MonitorLayout.Pixels(_widthDip, _scale);
        var heightPx = MonitorLayout.Pixels(dip, _scale);
        // 正在挤压弹开：眼下的左上角是半路上的，照终点算
        var (left, top) = _entrance.IsRunning ? (_entrance.End.X, _entrance.End.Y) : (AppWindow.Position.X, AppWindow.Position.Y);
        // 顶边不动；长高了会出工作区底边（跟随鼠标时贴着屏幕下沿出现）就整体往上挪。
        var rect = MonitorLayout.Clamp(new PixelRect(left, top, widthPx, heightPx), _work);
        Settle(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    /// <summary>窗口摆成这样；入场还在走就改它的终点，不另起一段和它抢。</summary>
    private void Settle(RectInt32 frame)
    {
        if (_entrance.IsRunning)
        {
            _entrance.End = frame;
        }
        else
        {
            WindowStage.Place(this, frame);
        }
    }

    /// <summary>拖边的范围：宽 560–1200；高是列表 6.5 到 14.5 行（启动器按这次的分组数算）。</summary>
    private PanelSizeLimits SizeLimits()
    {
        var (min, max) = _kind == OverlayKind.Clipboard
            ? PanelMetrics.ClipboardHeightRange()
            : LauncherListLayout.HeightRange(_launcher?.GroupCount ?? 0, _launcher?.DividerCount ?? 0);
        return new PanelSizeLimits(PanelMetrics.MinPanelWidth, PanelMetrics.MaxPanelWidth, min, max);
    }

    /// <summary>松手：宽记成 DIP、高记成最多几行（按半行吸附）；拖左边挪了左边，「上次位置」也跟着记。然后按新上限改一次高度。</summary>
    private void OnResized(bool widthChanged, bool heightChanged)
    {
        var display = Displays.AtWindow(_hwnd);
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        _work = display.Work;
        var size = AppWindow.Size;
        var settings = SettingsService.Current;
        var clipboard = _kind == OverlayKind.Clipboard;
        if (widthChanged)
        {
            _widthDip = Math.Round(size.Width / _scale);
            if (clipboard)
            {
                settings.ClipboardPanelWidth = _widthDip;
            }
            else
            {
                settings.LauncherPanelWidth = _widthDip;
            }
        }

        if (heightChanged)
        {
            var heightDip = size.Height / _scale;
            if (clipboard)
            {
                settings.ClipboardPanelRows = PanelMetrics.ClipboardRowsFor(heightDip);
            }
            else
            {
                settings.LauncherPanelRows = LauncherListLayout.RowsFor(heightDip, _launcher?.GroupCount ?? 0, _launcher?.DividerCount ?? 0);
            }
        }

        if (widthChanged || heightChanged)
        {
            if ((clipboard ? settings.ClipboardPanelPosition : settings.LauncherPanelPosition) == "last")
            {
                var position = AppWindow.Position;
                if (clipboard)
                {
                    settings.ClipboardPanelLeft = position.X;
                    settings.ClipboardPanelTop = position.Y;
                }
                else
                {
                    settings.LauncherPanelLeft = position.X;
                    settings.LauncherPanelTop = position.Y;
                }
            }

            SettingsService.Save();
            Log.Info($"overlay.resized kind={_kind} width={widthChanged} height={heightChanged}");
        }

        if (!_visible)
        {
            return;
        }

        // 松手后回到内容要的高度（拖得比内容高、或者拖的时候内容变了）
        _heightDip = size.Height / _scale;
        var wanted = clipboard ? _clipboard?.ContentHeightDip : _launcher?.ContentHeightDip;
        if (wanted is { } dip && (heightChanged || _heightRequestedWhileSizing))
        {
            RequestHeight(dip, animated: true);
        }

        _heightRequestedWhileSizing = false;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated && _visible && !_hiding && !_pinned && !OverlayHost.KeepOpenForProbe)
        {
            // 点的可能是归面板所有的窗口（Ctrl+Y 放大预览）：WS_EX_NOACTIVATE 拦不住 XAML 点击时抢焦点把它激活，
            // 以前面板一失去激活就收起、放大卡跟着没了（2026-10-29 用户反馈；mac 点放大卡面板不收）。
            // 等这一轮激活换完再看前台是谁：是面板自己的附属窗口就不收，把激活还给面板（键盘一直归面板）。
            // 呼出前点开的慢程序启动完抢走的那一下（PLAN-v41 复查 C3）也不收：拿回来。鼠标键按没按着要在这一刻读（点了别处时还按着）。
            var click = LaunchSteal.MouseButtonDown();
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_visible || _hiding)
                {
                    return;
                }

                var foreground = PInvoke.GetForegroundWindow();
                if (foreground == _hwnd)
                {
                    return;
                }

                if (IsOwned(foreground))
                {
                    PInvoke.SetForegroundWindow(_hwnd);
                    return;
                }

                if (_launchSteal?.Steals(foreground, click) == true && Reclaim())
                {
                    return;
                }

                // 对话框里有没存的字：留着，写完接着粘进最近点过的那个程序（同固定着）
                if (Stays)
                {
                    FollowForeground();
                    return;
                }

                // 被截图、录屏的框选盖住的当场收：冻结的画面里它还在，淡一下会看见它没了又出来
                HideOverlay(restoreForeground: false, fades: !ScreenshotSession.IsActive);
            });
            return;
        }

        if (args.WindowActivationState == WindowActivationState.CodeActivated && _visible)
        {
            if (_kind == OverlayKind.Clipboard)
            {
                DispatcherQueue.TryEnqueue(() => _clipboard?.FocusSearch());
            }
            else
            {
                DispatcherQueue.TryEnqueue(() => _launcher?.FocusSearch());
            }
        }
    }

    /// <summary>
    /// 慢程序启动时抢走前台的那一下（PLAN-v41 复查 C3，mac LaunchSteal.reclaim）：前台先还给呼出前的程序（慢程序开在它后面，
    /// 粘贴照旧落回它；从自己的窗口呼出的没有它），再把面板拿回来、焦点回输入框（CodeActivated 那一支）。
    /// 拿之前再看一眼：这一会儿鼠标键按下了（点了别处）、面板收了，就不拿，照常收起。
    /// </summary>
    private bool Reclaim()
    {
        if (_previousForeground != default && PInvoke.IsWindow(_previousForeground))
        {
            Foreground.Restore(_previousForeground);
        }

        if (!_visible || _hiding || LaunchSteal.MouseButtonDown())
        {
            return false;
        }

        Activate();
        return Foreground.Restore(_hwnd);
    }

    /// <summary>
    /// 出现的位置（设置 › 剪贴板 / 启动器「面板位置」，MonitorLayout.Placement）：屏幕上方 = 鼠标所在屏的上方正中；跟随鼠标 = 光标右下，
    /// 放不下翻到左边 / 上边（同翻译浮窗）；上次位置 = 上次拖到的地方，换算到鼠标所在屏同一相对位置（没拖过按屏幕上方）。
    /// 按鼠标所在显示器自己的缩放比例算尺寸，不用窗口当前所在那块屏的 DPI
    /// （两块屏缩放不同时，720 DIP 会算成一块屏的像素、摆到另一块屏上就缩水了）。
    /// </summary>
    private void PositionAtPointer(double heightDip)
    {
        var display = Displays.AtCursor();
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        _work = display.Work;
        var settings = SettingsService.Current;
        var clipboard = _kind == OverlayKind.Clipboard;
        _widthDip = PanelMetrics.PanelWidth(
            clipboard ? settings.ClipboardPanelWidth : settings.LauncherPanelWidth, (display.Work.Right - display.Work.Left) / _scale);
        var left = clipboard ? settings.ClipboardPanelLeft : settings.LauncherPanelLeft;
        var top = clipboard ? settings.ClipboardPanelTop : settings.LauncherPanelTop;
        var placement = MonitorLayout.Placement(
            clipboard ? settings.ClipboardPanelPosition : settings.LauncherPanelPosition, left is not null && top is not null);
        PixelRect rect;
        if (placement == PanelPlacement.Pointer)
        {
            PInvoke.GetCursorPos(out var cursor);
            rect = MonitorLayout.NearPointer(cursor.X, cursor.Y, display.Work, _scale, _widthDip, heightDip);
        }
        else if (placement == PanelPlacement.Last && left is int x && top is int y && Displays.IsOnScreen(x, y))
        {
            // 记着的那块屏拔掉了（左上角不在任何一块屏上）就退回屏幕上方，不夹到最近那块的边上（mac lastFrame 没重叠时也不用它）。
            var home = Displays.AtPoint(x, y);
            rect = MonitorLayout.Relocate(
                x, y, home.Work, display.Work, MonitorLayout.Pixels(_widthDip, _scale), MonitorLayout.Pixels(heightDip, _scale));
        }
        else
        {
            rect = MonitorLayout.Overlay(display.Work, _scale, _widthDip, heightDip, MonitorLayout.ClipboardTopFraction);
        }

        AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    /// <summary>这一次是剪贴板的卡片样式（面板 OnShown 时按设置定）。</summary>
    private bool Cards => _kind == OverlayKind.Clipboard && _clipboard?.IsCards == true;

    /// <summary>卡片样式：鼠标所在屏的工作区底部横跨（Core ClipShelfLayout.Frame）。</summary>
    private void PositionShelf(double heightDip)
    {
        var display = Displays.AtCursor();
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        _work = display.Work;
        var rect = ClipShelfLayout.Frame(_work, _scale, heightDip);
        AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    // ---- 拖动挪面板（上次位置记的就是这里）

    private void OnHostPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // 卡片样式固定在屏幕底部，不能拖（mac bottomSpanning 不记位置）
        if (!_visible || Cards || !e.GetCurrentPoint(_host).Properties.IsLeftButtonPressed ||
            IsControl(e.OriginalSource as DependencyObject))
        {
            return;
        }

        _entrance.Finish();
        PInvoke.GetCursorPos(out _dragStartCursor);
        _dragStartWindow = AppWindow.Position;
        _dragArmed = true;
        _dragging = false;
    }

    private void OnHostPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragArmed)
        {
            return;
        }

        if (!e.GetCurrentPoint(_host).Properties.IsLeftButtonPressed)
        {
            EndDrag();
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        var dx = cursor.X - _dragStartCursor.X;
        var dy = cursor.Y - _dragStartCursor.Y;
        if (!_dragging)
        {
            var threshold = 4 * _scale;
            if (Math.Abs(dx) < threshold && Math.Abs(dy) < threshold)
            {
                return;
            }

            _dragging = true;
            _host.CapturePointer(e.Pointer);
        }

        AppWindow.Move(new PointInt32(_dragStartWindow.X + dx, _dragStartWindow.Y + dy));
    }

    /// <summary>松手：拖过就记下左上角（剪贴板、启动器各一份），之后长高按挪到的那块屏夹。</summary>
    private void EndDrag()
    {
        var dragged = _dragging;
        _dragArmed = false;
        _dragging = false;
        if (!dragged)
        {
            return;
        }

        _host.ReleasePointerCaptures();
        var display = Displays.AtWindow(_hwnd);
        _work = display.Work;
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        var position = AppWindow.Position;
        var settings = SettingsService.Current;
        if (_kind == OverlayKind.Clipboard)
        {
            settings.ClipboardPanelLeft = position.X;
            settings.ClipboardPanelTop = position.Y;
        }
        else
        {
            settings.LauncherPanelLeft = position.X;
            settings.LauncherPanelTop = position.Y;
        }

        SettingsService.Save();
        Log.Info($"overlay.moved kind={_kind}");
    }

    /// <summary>
    /// 按在输入框、按钮、滚动条这类控件上：不拖（它们一般自己处理掉了按下，这里再挡一道）。列表（ScrollViewer 里）和能拖出去的条目
    /// （CanDrag，剪贴板条目拖到别的 App）也不拖：行靠 Tapped、不处理按下，不挡的话按住一动就成了挪面板（mac 的列表行也挪不了面板）。
    /// </summary>
    internal static bool IsControl(DependencyObject? element)
    {
        while (element is not null)
        {
            if (element is TextBox or ScrollViewer or UIElement { CanDrag: true } or Microsoft.UI.Xaml.Controls.Primitives.ButtonBase or
                Microsoft.UI.Xaml.Controls.Primitives.ScrollBar or Microsoft.UI.Xaml.Controls.Primitives.Thumb)
            {
                return true;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return false;
    }
}

internal static class OverlayHost
{
    private static OverlayWindow? _window;

    public static bool IsVisible => _window?.IsVisible == true;

    public static HWND PasteTarget => _window?.PasteTarget ?? default;

    /// <summary>键盘在剪贴板面板、启动器里（mac isKeyWindow）。</summary>
    public static bool HasKeyboard => _window is { IsVisible: true, HasKeyboard: true };

    /// <summary>剪贴板面板能不能出（PLAN-v29 C1）：剪贴板、片段有一个开着就行（剪贴板关着时面板里只剩片段）。</summary>
    private static bool Allowed(OverlayKind kind)
        => kind != OverlayKind.Clipboard || Features.IsOn(Feature.Clipboard) || Features.IsOn(Feature.Snippets);

    public static void Toggle(OverlayKind kind)
    {
        if (!Allowed(kind))
        {
            return;
        }

        if (_window is { IsVisible: true })
        {
            if (_window.Kind == kind)
            {
                // 键盘不在面板里（固定着、点过别的程序）：这一下是拿回键盘，不是收起（mac OverlayPanel.toggle）
                if (_window.HasKeyboard)
                {
                    _window.HideOverlay(restoreForeground: true, fades: true);
                }
                else
                {
                    _window.TakeKeyboard();
                }

                return;
            }

            TranslateHost.HideUnlessPinned();
            _window.ShowOverlay(kind);
            return;
        }

        Show(kind);
    }

    public static void Show(OverlayKind kind)
    {
        if (!Allowed(kind))
        {
            return;
        }

        TranslateHost.HideUnlessPinned();
        // 快速记一条（PLAN-v13）和剪贴板面板、启动器同位置，三块只开一个。
        NoteCaptureWindow.HideIfOpen();
        _window ??= new OverlayWindow();
        _window.ShowOverlay(kind);
    }

    /// <summary>收起；fades 见 OverlayWindow.HideOverlay（默认当场没：多半是别的界面要出来、要粘贴）。</summary>
    public static void Hide(bool restoreForeground, bool fades = false) => _window?.HideOverlay(restoreForeground, fades);

    /// <summary>翻译浮窗要出来：固定着的剪贴板面板留在原处，别的让开（mac：键盘给了浮窗，没固定的自己收）。</summary>
    public static void HideUnlessPinned()
    {
        if (_window is { Stays: false } window)
        {
            window.HideOverlay(restoreForeground: false);
        }
    }

    public static void AuditAccessibility() => _window?.AuditAccessibility();

    /// <summary>关掉某个功能时把它的浮层收起来（第三版 §2.3）。</summary>
    public static void HideKind(OverlayKind kind)
    {
        if (_window is { IsVisible: true } window && window.Kind == kind)
        {
            window.HideOverlay(restoreForeground: false);
        }
    }

    /// <summary>长截图开始：固定着、压在选区上的面板先藏起来，拍完放回（CoveringWindows）；它的放大预览压着就收掉（同 mac，不放回）。</summary>
    public static void StepAside(PixelBounds rect)
    {
        if (_window is not { IsVisible: true } window)
        {
            return;
        }

        CoveringWindows.StepAside(window, rect, () => window.IsVisible);
        if (window.Clipboard?.QuickLookForProbe is ClipQuickLook card &&
            (!window.AppWindow.IsVisible || CoveringWindows.Covers(card, rect)))
        {
            card.Hide();
        }
    }

    public static void SetClipboardQuery(string query) => _window?.SetClipboardQuery(query);

    /// <summary>
    /// 呼出剪贴板面板停在片段（PLAN-v29 C1：启动器 sn、托盘「片段」、设置 › 片段）：开着就原地切到片段，没开（或开的是启动器）先开；
    /// query 不是 null 时填进搜索框。片段关着时什么都不做（入口本来也不出）。
    /// </summary>
    public static void ShowSnippets(string? query)
    {
        if (!Features.IsOn(Feature.Snippets))
        {
            return;
        }

        if (VisibleClipboard is null)
        {
            Show(OverlayKind.Clipboard);
        }
        else if (_window is { HasKeyboard: false } window)
        {
            window.TakeKeyboard();
        }

        VisibleClipboard?.ShowSnippets(query);
    }

    /// <summary>全局动作「片段」（PLAN-v29 C1，mac toggleSnippets）：面板开着、键盘在它那里、停在片段时收起；别的同 ShowSnippets。</summary>
    public static void ToggleSnippets()
    {
        if (VisibleClipboard is { Scope: ClipScope.Snippets } && _window is { HasKeyboard: true })
        {
            Hide(restoreForeground: true, fades: true);
            return;
        }

        ShowSnippets(null);
    }

    public static void SetLauncherQuery(string query)
    {
        if (_window is { IsVisible: true } window)
        {
            window.SetLauncherQueryInner(query);
            return;
        }

        PendingLauncherQuery = query;
    }

    /// <summary>
    /// 打开启动器、填好 query（开着也重新填）。不能先 SetLauncherQuery 再 Show：剪贴板面板或启动器已经开着时字先填进去了，Show 又从空的开始。
    /// </summary>
    public static void ShowLauncher(string query)
    {
        PendingLauncherQuery = query;
        Show(OverlayKind.Launcher);
    }

    internal static string? PendingLauncherQuery;

    /// <summary>开着的剪贴板面板（打关键词展开带 {input} 的片段时在它里面填空）；没开、开的是启动器时是 null。</summary>
    internal static ClipboardPanel? VisibleClipboard
        => _window is { IsVisible: true, Kind: OverlayKind.Clipboard } window ? window.Clipboard : null;

    /// <summary>开着的启动器面板（自检档的操作脚本用；没开、开的是剪贴板时是 null）。</summary>
    internal static LauncherPanel? VisibleLauncher
        => _window is { IsVisible: true, Kind: OverlayKind.Launcher } window ? window.Launcher : null;

    /// <summary>浮层窗口的 HWND（自检档截图用，没建过是 0）。</summary>
    internal static IntPtr HandleForProbe => _window is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(_window);

    /// <summary>屏上逐帧自检（MotionScreenProbe）：失去激活也不收起（别的程序抢走前台时后面几段照样录得到；不像固定那样在底栏出提示）。</summary>
    internal static bool KeepOpenForProbe { get; set; }

    /// <summary>启动 3 秒后预建浮层和两块面板（第二版 §4.2：第一次按热键 115–256 ms → 十几毫秒）。</summary>
    public static void Prewarm()
    {
        try
        {
            _window ??= new OverlayWindow();
            _window.PrewarmPanels();
        }
        catch (Exception ex)
        {
            Log.Warn($"overlay.prewarm-failed {ex.GetType().Name}");
        }
    }
}
