// 轻提示（0.1.0 用户定：不学 mac 的刘海岛，用 Windows 自己的样子）：像 Win11 调音量 / 亮度时任务栏上方那块浮层。
// 就是一扇和卡片一样大的小窗口：系统亚克力、DWM 画的 8 圆角 / 阴影 / 发丝线，鼠标所在屏的工作区底部居中、离任务栏 12。
// 不再用「大透明窗口 + 里面画一颗胶囊」：透明那一层在这台机器上一直是白的（0.1.0 用户反馈「外面一圈白色容器」）。
// 出场 / 收起交给系统（DWM 给窗口的淡入淡出），按钮、进度条都是系统控件（主按钮 AccentButtonStyle）。
// 报得出百分比的（下载更新、转 GIF、压缩）走 ShowProgress：标题后面一条细进度条，原地改、不重新出场、不播报。
// 能交互（PLAN-v8 第 5 批 H9–H14）：鼠标进来算悬停：停住计时、往上长成卡片（第一行 + 最多 4 行详情；窗口摆一次、内容由合成层滑过去），
// 按钮全露出来、加 ×；离开合回一行、接着走剩下的时间（至少 1.5 s）。点卡片本身只执行「打开」类的按钮。
// 鼠标在上面时来的新提示先排着（只留最新的），进行中那条的结果原地换。
// 窗口不抢焦点：WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW，SW_SHOWNOACTIVATE。
// 设置 › 通用「提示」（PLAN-v29 G1，mac 0.10.5 a200851e，规则在 Core NoticeRules）：停多久（短 / 标准 / 长；出错 6 秒、带说明的警告 4 秒）、
// 全屏时藏起来（按提示要出的那块屏认，挂着的提醒照常）、截图录屏时藏起来（开着时 WDA_EXCLUDEFROMCAPTURE、谁截都不进；关着时别的程序截得到，
// Kitty Tools 自己录屏、长截图时照样不进，截图冻结那一下先收起，见 ExcludedFromCapture / HideForCapture）。
// 灵动岛样式（PLAN-v27 I1–I5，设置 › 通用「提示显示在」屏幕顶部；默认还是底部）：同一扇窗口换位置和皮——
// 工作区顶部居中、离上沿 8，悬停往下长；黑底白字（深浅色都黑，同 mac 的岛），胶囊两头半圆：窗口背景全透明（TransparentBackdrop）、
// 没有 DWM 边框和阴影，形状是里面那块 Border 画的。透明接不上（I-1 小样不成）把 Capsule 改成 false：退回 DWM 8 圆角的黑条。
// 只换我们自己的提示，不碰系统通知（I5）；全屏不另做（I4）。设置改了 ApplyPosition 关掉重建。
// 挂着（Pin，PLAN-v12 N6 提醒的轻提醒，mac Island.pin）：不自己收，等点按钮或 ×（× = dismiss，「知道了」）；别处来的提示照常出，
// 它收起之后挂着的那条再露出来；Nudge = 再出一次、左右晃一下（催促）；Unpin 撤下。
// 挂着的那条跟着指针换屏（PLAN-v29 E3，mac Island.followPointer，issue #51）：边框亮在每块屏上，能关它的提示却只在到点那一刻指针所在的屏上；
// 露着时每秒看一眼指针在哪块屏，换了（或原来那块屏拔掉了）就挪过去，鼠标在提示上时不挪。全屏时本来就不藏（I4：置顶的小窗照常出）。
// 顶部样式上还挂「活动」（PLAN-v34：录制计时、一小时内的提醒倒数、正在播放）：没有提示时同一扇窗口收成一颗矮胶囊，提示来了原地让位，
// 点它展开成卡片。都在 NoticeActivities.cs（这里只在 ShowCore / Hide / Place / 点按 / 悬停各问它一句）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal enum NoticeTone
{
    Normal,
    Warning,
    Error,
}

/// <summary>
/// 提示上的一个按钮（PLAN-v8 H11）。第一个是最主要的（收着时只露它）。
/// Opens：「打开」类的（在资源管理器中显示、打开设置……）——点浮层本身也执行第一个这种；撤销、取消、重试不算。
/// </summary>
internal sealed record NoticeAction(string Title, Action Run, bool Opens = false);

/// <summary>几种常用的按钮（PLAN-v8 H14）。按钮名跟着界面语言（PLAN-v37）；调用方给的 title 自己先 T 好。</summary>
internal static class NoticeActions
{
    public static NoticeAction Reveal(string path) => new(T("在资源管理器中显示"), () => RevealInExplorer(path), Opens: true);

    public static NoticeAction Open(string path) => new(T("打开"), () => Launch(path), Opens: true);

    /// <summary>打开系统设置的某一页（ms-settings:…）。</summary>
    public static NoticeAction SystemSettings(string uri) => new(T("打开设置"), () => Launch(uri), Opens: true);

    /// <summary>跳到本 App 设置的某一页。</summary>
    public static NoticeAction AppSettings(string page, string? title = null)
        => new(title ?? T("打开设置"), () => ShellRuntime.Instance?.ShowSettings(welcome: false, page), Opens: true);

    /// <summary>打开设置里推进去的一个子页（PLAN-v28 X9：「打开同步设置」→ 通用 › 同步）。</summary>
    public static NoticeAction AppSettingsSubpage(string page, string sub, string? title = null)
        => new(title ?? T("打开设置"), () => ShellRuntime.Instance?.ShowSettingsSubpage(page, sub), Opens: true);

    public static void RevealInExplorer(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "/select,\"" + path + "\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.reveal-failed {ex.GetType().Name}");
        }
    }

    private static void Launch(string target)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.open-failed {ex.GetType().Name}");
            NoticeHost.Show(T("打不开"), ex.GetType().Name, NoticeTone.Error);
        }
    }
}

internal sealed unsafe partial class NoticeHost
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int SwShowNoActivate = 4;

    /// <summary>一行的高度（DIP）。</summary>
    private const double RowHeight = 46;

    /// <summary>内容最宽（DIP），再长就省略。</summary>
    private const double MaxCardWidth = 460;

    /// <summary>展开的卡片最高：第一行 46 + 4 行详情 + 底下 10。</summary>
    private const double MaxCardHeight = 134;

    /// <summary>卡片底边离工作区底边（任务栏上沿）的距离，Win11 音量浮层也是这么高。</summary>
    private const double BottomGap = 12;

    /// <summary>灵动岛样式：胶囊顶边离工作区顶边（PLAN-v27 I1）。</summary>
    private const double TopGap = 8;

    /// <summary>灵动岛样式展开成卡片时的圆角（收着时是高的一半）。</summary>
    private const double IslandCardRadius = 20;

    /// <summary>
    /// 灵动岛样式画真胶囊（透明背景）。I-1 小样在用户机器上透明那层不干净时改成 false：窗口留 DWM 边框和 8 圆角、内容铺黑。
    /// 不写成 const：false 那条分支编译器会报「到不了的代码」（警告当错误）。
    /// </summary>
    private static readonly bool Capsule = true;

    private const double ProgressWidth = 56;

    /// <summary>内容刚换 / 刚展开这么久之内点卡片不算（mac 0.3 s）。</summary>
    private const long ClickGraceMs = 300;

    private static NoticeHost? _current;

    /// <summary>R33 截图自检（WindowShot）用：当前这扇窗口的 HWND，没开就是 0。</summary>
    internal static IntPtr HandleForProbe =>
        _current is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(_current._window);

    /// <summary>--ui-snapshots 用：不用鼠标，直接摆出悬停展开的样子（PLAN-v8 第 5 批）。</summary>
    internal static void ExpandForProbe() => _current?.HoverStart();

    /// <summary>--notice-anim-test 用：XAML 一共排了几次版。</summary>
    internal static int LayoutPassesForProbe { get; private set; }

    private readonly Window _window;

    /// <summary>这一扇是顶部的灵动岛样式（建的时候按设置定）。</summary>
    private readonly bool _top;

    /// <summary>顶部样式、并且画的是真胶囊（透明背景）。</summary>
    private readonly bool _capsule;
    private readonly Grid _root;
    private readonly Border _content;
    private readonly FontIcon _icon;
    private readonly TextBlock _title;
    private readonly TextBlock _detail;
    private readonly TextBlock _detailFull;
    private readonly StackPanel _buttons;
    private readonly Button _close;
    private readonly ProgressBar _progressBar;

    /// <summary>标题那一排、整行（活动层往里加读数和「下一个」：没进可视树之前 Parent 是 null，直接留着）。</summary>
    private readonly StackPanel _titleRow;
    private readonly StackPanel _row;
    private readonly HWND _hwnd;
    private readonly DispatcherQueueTimer _hideTimer;

    /// <summary>挂着的那条露着时每秒看一眼指针换没换屏（E3）。</summary>
    private readonly DispatcherQueueTimer _follow;

    private bool _visible;

    /// <summary>挂着的那一条（Pin）：标题、详情、按钮、点 × 时做什么。</summary>
    private (string Title, string Detail, NoticeAction[] Actions, Action Dismiss)? _pin;

    /// <summary>现在露着的就是挂着的那一条（不自己收）。</summary>
    private bool _showingPin;

    /// <summary>隐身（DWM cloak）着等 XAML 画上：露面时先隐身再 ShowWindow，画好几帧才显形（见 Reveal）。</summary>
    private bool _cloaked;
    private long _firstFrameAt;
    private int _framesUntilUncloak;
    private DispatcherQueueTimer? _cloakFallback;
    private bool _progress;
    private int _generation;
    private IReadOnlyList<NoticeAction> _actions = Array.Empty<NoticeAction>();
    private bool _hovered;
    private long _contentChangedAt;
    private long _hideDeadline;
    private long _remainingMs;
    private (string Title, string Detail, NoticeTone Tone, double? Fraction, NoticeAction[] Actions)? _pending;

    private NoticeHost()
    {
        _top = SettingsService.Current.NoticePosition == "top";
        _capsule = _top && Capsule;
        _icon = new FontIcon
        {
            FontSize = 16,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _title = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _progressBar = new ProgressBar
        {
            Width = ProgressWidth,
            Minimum = 0,
            Maximum = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _detail = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 400,
        };
        var titleRow = _titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titleRow.Children.Add(_title);
        titleRow.Children.Add(_progressBar);
        var texts = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(titleRow);
        texts.Children.Add(_detail);
        _buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
        };
        _close = MakeCloseButton();
        var row = _row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Height = RowHeight };
        row.Children.Add(_icon);
        row.Children.Add(texts);
        row.Children.Add(_buttons);
        row.Children.Add(_close);

        // 展开后的完整详情：和标题左对齐（图标 16 + 间距 12），最多 4 行。
        _detailFull = new TextBlock
        {
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 4,
            MaxWidth = MaxCardWidth - 32 - 28,
            Margin = new Thickness(28, 0, 0, 10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Visibility = Visibility.Collapsed,
        };
        var layout = new StackPanel();
        layout.Children.Add(row);
        layout.Children.Add(_detailFull);

        _content = new Border
        {
            MaxWidth = MaxCardWidth,
            Padding = new Thickness(16, 0, _top ? 12 : 10, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = layout,
        };
        if (_top)
        {
            // 灵动岛的皮：纯黑、白字，一圈很淡的白描边（全屏的黑底上也看得出轮廓，同 mac 的岛）
            _content.Background = new SolidColorBrush(Theme.Shot.IslandBackground);
            _content.BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke);
            _content.BorderThickness = new Thickness(_capsule ? 1 : 0);
            _content.CornerRadius = new CornerRadius(_capsule ? RowHeight / 2 : 0);
        }

        _root = new Grid
        {
            // 退回 8 圆角黑条时（没有透明背景）窗口底下垫黑，内容没盖到的一两像素也是黑的
            Background = new SolidColorBrush(_top && !_capsule ? Theme.Shot.IslandBackground : Microsoft.UI.Colors.Transparent),
            // 建窗口时就按设置里选的深浅色：亚克力接上那一刻按的是这里的主题。以前到第一次 ShowCore 才设，
            // App 外观和系统不同（系统浅色、App 深色）时第一条提示从浅色那套过渡约 300 ms 才到深色，
            // 截图后的「已复制截图」就是一块白闪一下（0.1.2 用户反馈，逐帧录屏量的：黑 → 242 白 → 70 深）。
            // 灵动岛样式一律按深色（黑底上的字、按钮）。
            RequestedTheme = _top ? ElementTheme.Dark : Theme.ElementTheme,
        };
        _root.Children.Add(_content);
        _root.Tapped += OnTapped;
        _root.PointerEntered += (_, _) =>
        {
            if (_visible && !_hovered)
            {
                HoverStart();
            }
        };
        _root.PointerExited += (_, _) =>
        {
            if (_visible && _hovered)
            {
                HoverEnd();
            }
        };
        _root.LayoutUpdated += (_, _) => LayoutPassesForProbe++;
        // 读屏：轻提示是活区，出现时用 UIA 通知播报（讲述人 / NVDA 都认这一条）。
        AutomationProperties.SetLiveSetting(_root, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(_root, T("{0} 提示", Paths.ProductName));

        _window = new Window
        {
            Title = T("{0} 提示", Paths.ProductName),
            Content = _root,
            // 系统的亚克力：和 Win11 的音量 / 亮度浮层、开始菜单同一种材质，浅色 / 深色跟着窗口主题走。
            // 灵动岛样式：真胶囊要全透明的背景；退回黑条时不要材质（底下垫的黑）。
            SystemBackdrop = !_top ? new DesktopAcrylicBackdrop() : _capsule ? new TransparentBackdrop() : null,
        };
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        // 留着系统的细边框：圆角、阴影、发丝线都由 DWM 画（同截图卡片）。真胶囊不要：透明的两头外面会是一圈方形的阴影。
        presenter.SetBorderAndTitleBar(!_capsule, false);
        _window.AppWindow.SetPresenter(presenter);
        _window.AppWindow.IsShownInSwitchers = false;
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(_window);

        // 建好就把「不抢焦点」的样式挂上：第一次显示也不能激活，
        // 否则会在浮层里复制 / 删除之后把浮层抢掉（浮层失去激活就会收起）。
        var style = GetWindowLong((IntPtr)_hwnd.Value, GwlExStyle);
        SetWindowLong((IntPtr)_hwnd.Value, GwlExStyle, style | WsExNoActivate | WsExToolWindow);
        var round = _capsule ? 1 : 2; // DWMWCP_DONOTROUND（形状自己画）/ DWMWCP_ROUND：8 圆角（Win10 上这一句不起作用，窗口是直角）
        DwmSetWindowAttribute((IntPtr)_hwnd.Value, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        if (_capsule)
        {
            // R116 先核对第 1 条 ②：透明画刷接上了、胶囊外面还是黑的——DWM 还在窗口后面垫着重定向表面；把「玻璃框」扩到整个客户区，透明处才透出下面
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea((IntPtr)_hwnd.Value, ref margins);
        }

        _hideTimer = _window.DispatcherQueue.CreateTimer();
        _hideTimer.IsRepeating = false;
        _hideTimer.Tick += (_, _) => Hide();
        // ponytail: 每秒轮询一次指针（只在挂着的那条露着时转）；要更跟手就挂鼠标钩子，不值得
        _follow = _window.DispatcherQueue.CreateTimer();
        _follow.Interval = TimeSpan.FromSeconds(1);
        _follow.IsRepeating = true;
        _follow.Tick += (_, _) => FollowPointer();
        BuildActivityViews();
    }

    /// <summary>马上收起正露着的这一条（延时截图到点：提示不能进冻结帧）。挂着的那条（Pin）不动。</summary>
    public static void HideNow()
    {
        if (_current is { _visible: true, _showingPin: false } host)
        {
            host.Hide();
        }
    }

    /// <summary>
    /// 这一条进不进截图和录屏（PLAN-v29 G1）：「截图、录屏时藏起来」开着时谁截都不进；关着时（默认，同 mac）别的程序截图、录屏、共享屏幕
    /// 看得到，Kitty Tools 自己正录屏、长截图时照样不进（mac 自己截图录屏时滤掉本 App 的窗口；Windows 只有 WDA 这一个开关，管所有截屏）。
    /// 截图冻结那一下另由 HideForCapture 收起。截图自检（KITTY_HUD_CAPTURE=1，同录制条）放开。
    /// ponytail: 只在出提示时按当时的状态设；开录之前就露着、录着还没收的那一条会录进开头一两秒，要准就听 RecordingHost.Changed 改正露着的那一扇。
    /// </summary>
    private static bool ExcludedFromCapture
        => Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") != "1" &&
           (SettingsService.Current.NoticeHidesFromCapture || RecordingHost.IsRecording || ScrollingCapture.Active);

    /// <summary>
    /// 截图冻结之前（ScreenshotSession）：正露着、会被拍进去的那条（「截图、录屏时藏起来」关着）先收起，等 DWM 合成两帧再截（同 DesktopIcons）。
    /// 挂着的提醒不动。
    /// </summary>
    public static void HideForCapture()
    {
        if (!ExcludedFromCapture && _current is { _visible: true, _showingPin: false } host)
        {
            host.Hide();
            PInvoke.DwmFlush();
            PInvoke.DwmFlush();
        }
    }

    /// <summary>「全屏时藏起来」开着、提示要出的那块屏（露着就是窗口所在的那块，否则鼠标所在的那块）上前台窗口盖满整块屏（Core NoticeRules）。</summary>
    private bool HidesForFullScreen(bool pinned)
    {
        if (!SettingsService.Current.NoticeHidesInFullScreen || pinned)
        {
            return false;
        }

        int x, y;
        if (_visible)
        {
            var position = _window.AppWindow.Position;
            var size = _window.AppWindow.Size;
            (x, y) = (position.X + size.Width / 2, position.Y + size.Height / 2);
        }
        else
        {
            PInvoke.GetCursorPos(out var cursor);
            (x, y) = (cursor.X, cursor.Y);
        }

        return NoticeRules.HidesInFullScreen(true, ForegroundBounds(), Displays.MonitorBoundsAt(x, y), pinned);
    }

    /// <summary>
    /// 前台窗口看得见的边框（物理像素，DWMWA_EXTENDED_FRAME_BOUNDS）；桌面、任务栏、我们自己的窗口给 null（同 NoteDeck 认全屏的口径）。
    /// 晾衣绳（PLAN-v35 D4）也用它认「别的程序全屏占着这块屏」。
    /// </summary>
    internal static WorkArea? ForegroundBounds()
    {
        var front = PInvoke.GetForegroundWindow();
        if (front == default || Foreground.IsOurs(front))
        {
            return null;
        }

        var buffer = stackalloc char[32];
        var length = PInvoke.GetClassName(front, buffer, 32);
        var name = new string(buffer, 0, Math.Max(0, length));
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd")
        {
            return null;
        }

        return DwmGetWindowBounds((IntPtr)front.Value, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out var frame, sizeof(FrameRect)) == 0 &&
               frame.Right > frame.Left
            ? new WorkArea(frame.Left, frame.Top, frame.Right, frame.Bottom)
            : null;
    }

    /// <summary>
    /// 设置里换了「提示显示在」（PLAN-v27 I1）：手上这扇按旧样子建的，关掉；挂着的那条挪到新样子上。下一条提示按新设置建。
    /// 每次出提示前也看一眼（设置同步、导入、恢复默认改了它时不用另外接线）。
    /// </summary>
    public static void ApplyPosition()
    {
        if (_current is not { } host || host._top == (SettingsService.Current.NoticePosition == "top"))
        {
            return;
        }

        var pin = host._pin;
        host._pin = null;
        host.Hide();
        host._window.Close();
        _current = null;
        if (pin is { } kept)
        {
            Pin(kept.Title, kept.Detail, kept.Dismiss, kept.Actions);
        }
    }

    public static void Show(string title, string detail, NoticeTone tone, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions);
    }

    /// <summary>
    /// 进行中、报得出百分比（<paramref name="fraction"/> 0–1）：标题后面一条 56 宽的系统进度条，详情照旧写百分比。
    /// 同一个标题再调就原地改（只动进度条和宽度），不重新出场、不播报；一直挂着，60 s 兜底。只在 UI 线程调。
    /// </summary>
    public static void ShowProgress(string title, string detail, double fraction, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, NoticeTone.Normal, fraction, actions);
    }

    /// <summary>换上这一条；false = 「全屏时藏起来」没出（悬停着排队的算出了）。</summary>
    private bool ShowCore(string title, string detail, NoticeTone tone, double? fraction, NoticeAction[] actions)
    {
        var quiet = fraction is not null && _progress && _visible && _title.Text == title;
        // H13：鼠标在上面时来的新提示先排着（只留最新一条）；进行中那条的进度和结果原地换。
        if (_hovered && !_progress)
        {
            _pending = (title, detail, tone, fraction, actions);
            return true;
        }

        // 「全屏时藏起来」（PLAN-v29 G1）：提示要出的那块屏上前台正全屏就不出；挂着的提醒照常（mac：到点的提醒照常出现）
        if (HidesForFullScreen(pinned: _pin is { } held && held.Title == title && held.Detail == detail))
        {
            Log.Info("notice.hidden-fullscreen");
            return false;
        }

        _generation++;
        _pending = null;
        _progress = fraction is not null;
        _actions = actions;
        _showingPin = _pin is { } pin && pin.Title == title && pin.Detail == detail;
        BuildButtons();
        _root.RequestedTheme = _top ? ElementTheme.Dark : Theme.ElementTheme;
        _title.Text = title;
        _detail.Text = detail;
        _detailFull.Text = detail;
        var secondary = _top ? new SolidColorBrush(Theme.Shot.HudTextSecondary) : Theme.SecondaryText();
        _detail.Foreground = secondary;
        _detailFull.Foreground = secondary;
        _progressBar.Visibility = _progress ? Visibility.Visible : Visibility.Collapsed;
        if (fraction is { } value)
        {
            _progressBar.Value = Math.Clamp(value, 0, 1);
        }

        ApplyTone(tone);
        var dwell = NoticeRules.Seconds(_progress, error: tone == NoticeTone.Error, warning: tone == NoticeTone.Warning,
            hasDetail: !string.IsNullOrEmpty(detail), hasActions: actions.Length > 0, length: SettingsService.Current.NoticeLength);
        _contentChangedAt = Environment.TickCount64;
        // 顶部胶囊上挂着活动（胶囊、卡片露着，PLAN-v34）：原地换成这一条、从原来的位置滑过去，不重新出场
        var before = _window.AppWindow.Position;
        var fromActivity = LeaveActivityView();
        Place(_hovered);
        if (fromActivity)
        {
            SlideFrom(before, MotionCurve.Island);
        }

        // 进不进截图和录屏每条按当时的设置和状态设（ExcludedFromCapture）：以前一律不进——开录那条「正在录屏」会录进每段视频的开头。
        SetWindowDisplayAffinity((IntPtr)_hwnd.Value, ExcludedFromCapture ? 0x11u /* WDA_EXCLUDEFROMCAPTURE */ : 0u /* WDA_NONE */);
        if (!_visible)
        {
            _visible = true;
            if (!fromActivity)
            {
                Reveal();
            }
        }

        if (_showingPin)
        {
            _follow.Start();
        }
        else
        {
            _follow.Stop();
        }

        if (_hovered)
        {
            // 悬停着（进行中那条原地换了结果）：计时停着，离开时再走。
            _remainingMs = (long)(dwell * 1000);
        }
        else if (!_showingPin)
        {
            StartHideTimer((long)(dwell * 1000));
        }
        else
        {
            _hideTimer.Stop();
        }

        if (!quiet)
        {
            Announce(title, detail);
        }

        return true;
    }

    private void StartHideTimer(long milliseconds)
    {
        _hideTimer.Stop();
        _hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, milliseconds));
        _hideDeadline = Environment.TickCount64 + milliseconds;
        _hideTimer.Start();
    }

    /// <summary>
    /// 排好收着 / 展开的样子，把窗口摆成卡片那么大：鼠标所在屏的工作区底部居中、底边离任务栏 12，
    /// 展开时底边不动往上长（H10）。窗口带系统边框，客户区比窗口小一圈，按客户区算再把边框加回去。
    /// 灵动岛样式：工作区顶部居中、离上沿 8，展开时顶边不动往下长；真胶囊收着时圆角是高的一半，展开成卡片是 20。
    /// 收着的活动胶囊矮一点（CollapsedHeight 32），正在播放的卡片高一点（ExpandedMaxHeight），PLAN-v34。
    /// </summary>
    private void Place(bool expanded, bool atCursor = false)
    {
        ApplyLayout(expanded: false);
        _content.Measure(new Windows.Foundation.Size(MaxCardWidth, double.PositiveInfinity));
        var width = Math.Clamp(_content.DesiredSize.Width, CollapsedHeight, MaxCardWidth);
        var height = CollapsedHeight;
        if (expanded)
        {
            ApplyLayout(expanded: true);
            _content.Measure(new Windows.Foundation.Size(MaxCardWidth, double.PositiveInfinity));
            width = Math.Clamp(Math.Max(width, _content.DesiredSize.Width), RowHeight, MaxCardWidth);
            height = Math.Clamp(_content.DesiredSize.Height, RowHeight, ExpandedMaxHeight);
        }

        var display = (_visible || _wings) && !atCursor ? Displays.AtWindow(_hwnd) : Displays.AtCursor();
        var scale = display.Scale;
        var frameX = Math.Max(0, _window.AppWindow.Size.Width - _window.AppWindow.ClientSize.Width) / scale;
        var frameY = Math.Max(0, _window.AppWindow.Size.Height - _window.AppWindow.ClientSize.Height) / scale;
        var rect = _top
            ? MonitorLayout.NoticeTop(display.Work, scale, width + frameX, height + frameY, TopGap)
            : MonitorLayout.Notice(display.Work, scale, width + frameX, height + frameY, BottomGap);
        if (_capsule)
        {
            _content.CornerRadius = new CornerRadius(expanded ? IslandCardRadius : CollapsedHeight / 2);
        }

        _window.AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    private void ApplyLayout(bool expanded)
    {
        var hasDetail = !string.IsNullOrEmpty(_detail.Text);
        _detail.Visibility = hasDetail && !expanded ? Visibility.Visible : Visibility.Collapsed;
        _detailFull.Visibility = hasDetail && expanded ? Visibility.Visible : Visibility.Collapsed;
        _close.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        // 收着时字给按钮让地方：以前详情长了，右边的按钮被裁掉一半。
        var narrow = !expanded && _actions.Count > 0;
        _title.MaxWidth = narrow ? 230 : 400;
        _detail.MaxWidth = narrow ? 230 : 400;
        // 收着时只露第一个（最主要的）；展开后露其余的和最右边强调色的那个（H11，顺序是 BuildButtons 排好的）。
        for (var index = 0; index < _buttons.Children.Count; index++)
        {
            var shown = expanded ? index > 0 : index == 0;
            _buttons.Children[index].Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 出提示时就把两种样子的按钮都建好：收着时第一个（普通样式）；展开时其余的 + 第一个（强调色、放最右）。
    /// 悬停只切显示（以前每次悬停都现建一遍按钮，鼠标一进来先卡一下）。
    /// </summary>
    private void BuildButtons()
    {
        _buttons.Children.Clear();
        if (_actions.Count == 0)
        {
            return;
        }

        _buttons.Children.Add(MakeButton(_actions[0], primary: false));
        for (var index = 1; index < _actions.Count; index++)
        {
            _buttons.Children.Add(MakeButton(_actions[index], primary: false));
        }

        _buttons.Children.Add(MakeButton(_actions[0], primary: true));
    }

    /// <summary>系统按钮：主按钮是 AccentButtonStyle（强调色填满），其余是默认按钮。</summary>
    private Button MakeButton(NoticeAction action, bool primary)
    {
        var button = new Button
        {
            Content = action.Title,
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            Padding = new Thickness(10, 3, 10, 4),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (primary && Theme.Style("AccentButtonStyle") is { } accent)
        {
            button.Style = accent;
        }

        AutomationProperties.SetName(button, action.Title);
        button.Click += (_, _) => Run(action);
        return button;
    }

    private Button MakeCloseButton()
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 },
            Width = 28,
            Height = 28,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        AutomationProperties.SetName(button, T("关闭提示"));
        button.Click += (_, _) =>
        {
            // 挂着的那条点 ×：算「知道了」（dismiss 自己会 Unpin）。
            if (_showingPin && _pin is { } pin)
            {
                Run(new NoticeAction(T("知道了"), pin.Dismiss));
                return;
            }

            Hide();
        };
        return button;
    }

    /// <summary>点了按钮：执行，然后收起（按钮自己又弹了新提示的话不收，比如「撤销」之后的「已撤销」）。</summary>
    private void Run(NoticeAction action)
    {
        // 先当成不在悬停：按钮自己弹的新提示要马上换上，不能排队（H13 的队只给别处来的）。
        _hovered = false;
        _pending = null;
        var generation = _generation;
        try
        {
            action.Run();
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.action-failed {ex.GetType().Name}");
        }

        if (generation == _generation)
        {
            Hide();
        }
    }

    /// <summary>点卡片本身（不在按钮上）：只执行第一个「打开」类的按钮（H12）；刚换内容 / 刚展开 0.3 s 内不算。</summary>
    private void OnTapped(object sender, TappedRoutedEventArgs args)
    {
        // 收着的活动胶囊：点了展开成卡片（PLAN-v34）
        if (TapActivity(args))
        {
            return;
        }

        if (IsInsideButton(args.OriginalSource as DependencyObject) ||
            Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        if (_actions.FirstOrDefault(action => action.Opens) is { } open)
        {
            args.Handled = true;
            Run(open);
        }
    }

    private static bool IsInsideButton(DependencyObject? element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is Button)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>悬停（H10）：停住计时，往上长成卡片，按钮全露出来、加 ×。</summary>
    private void HoverStart()
    {
        // 活动的卡片本来就展开着：只停住计时（PLAN-v34）
        if (CardHoverStart())
        {
            return;
        }

        _hovered = true;
        _hideTimer.Stop();
        _remainingMs = Math.Max(0, _hideDeadline - Environment.TickCount64);
        _contentChangedAt = Environment.TickCount64;
        var before = _window.AppWindow.Position;
        Place(expanded: true);
        SlideFrom(before, MotionCurve.Island);
        // 展开才露出来的：完整详情、其余按钮、×，跟着淡入。
        Motion.Appear(_detailFull);
        Motion.Appear(_close);
        for (var index = 1; index < _buttons.Children.Count; index++)
        {
            if (_buttons.Children[index] is FrameworkElement button)
            {
                Motion.Appear(button);
            }
        }
    }

    private void HoverEnd()
    {
        _hovered = false;
        // 鼠标在上面时排着的那条：现在换上（「全屏时藏起来」没换上的，手上这条照常合上、接着走时间）
        if (_pending is { } pending)
        {
            _pending = null;
            if (ShowCore(pending.Title, pending.Detail, pending.Tone, pending.Fraction, pending.Actions))
            {
                return;
            }
        }

        // 活动的卡片：照旧展开着，到点合回胶囊（PLAN-v34）
        if (CardHoverEnd())
        {
            return;
        }

        _contentChangedAt = Environment.TickCount64;
        var before = _window.AppWindow.Position;
        Place(expanded: false);
        SlideFrom(before, MotionCurve.Retract);
        // 进行中的合回一行、继续挂着；别的接着走剩下的时间，至少 1.5 s。
        if (!_showingPin)
        {
            StartHideTimer(_progress ? 60_000 : Math.Max(1500, _remainingMs));
        }
    }

    /// <summary>
    /// 悬停展开 / 合上：窗口只摆一次，标题那一行由合成层从原来的屏幕位置滑到新位置（展开 island、合上 retract，H10）。
    /// 以前窗口顶边一下子往上拉、那一行跟着跳上去，看着一卡一卡的（2026-10-29 用户反馈）；也不每帧改窗口大小
    /// （顶边每帧动时内容会跟着抖，PLAN-v6 的逐帧探针量的只是底边）。系统关了动画效果时直接到位。
    /// ponytail: 窗口变大和内容的起点偏移不保证落在同一帧，最坏闪一帧；真机看得出来，再改成两扇窗口交叉淡变（DWM 自己的出场动画）。
    /// </summary>
    private void SlideFrom(PointInt32 before, MotionCurve curve)
    {
        var after = _window.AppWindow.Position;
        if (Motion.Reduced || (before.X == after.X && before.Y == after.Y))
        {
            return;
        }

        var scale = Displays.AtWindow(_hwnd).Scale;
        Motion.SlideTo(_content, (before.X - after.X) / scale, (before.Y - after.Y) / scale, MotionCurve.Instant);
        Motion.SlideTo(_content, 0, 0, curve);
    }

    /// <summary>语气图标：信息 / 进行中用强调色，警告橙、错误红（Windows 的 InfoBar 也是这几种颜色）。</summary>
    private void ApplyTone(NoticeTone tone)
    {
        var (glyph, color) = tone switch
        {
            NoticeTone.Warning => (Glyphs.Warning, Theme.Argb(255, 255, 159, 10)),
            NoticeTone.Error => (Glyphs.Error, Theme.Argb(255, 232, 17, 35)),
            _ => (Glyphs.Info, Theme.AccentColor),
        };
        _icon.Glyph = glyph;
        _icon.Foreground = new SolidColorBrush(color);
    }

    /// <summary>
    /// 露面：先隐身（DWM cloak）再 ShowWindow，XAML 画上第一帧、再过 4 次合成且 ≥ 50 ms 才显形，内容跟一个淡入（同截图遮罩的 SetCloaked）。
    /// 直接露出来时 XAML 还没画上，先是一块空白：复制截图那一下 UI 线程还要关遮罩、建角落卡，忙 120–170 ms，
    /// 0.1.2 逐帧录到深色时黑一块、浅色时白一块。排到低优先级再露也不行：遮罩关掉后 UI 线程空了一拍，露出来以后才去建角落卡，
    /// 两种外观都成了白一块。隐身着 UI 线程忙的时候 Rendering 不来，就一直藏着。
    /// </summary>
    private void Reveal()
    {
        SetCloaked(true);
        // 藏着的时候内容先透明：显形那一帧是空的亚克力，内容再淡入（不然先满着闪一帧、再从 0 淡入）。
        Motion.Fade(_content, 0f, 0.001);
        _firstFrameAt = 0;
        _framesUntilUncloak = 4;
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        CompositionTarget.Rendering += OnRenderingWhileCloaked;
        PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)SwShowNoActivate);
        // 万一一直不来帧（设备丢失之类），最多藏 300 ms。
        if (_cloakFallback is null)
        {
            _cloakFallback = _window.DispatcherQueue.CreateTimer();
            _cloakFallback.Interval = TimeSpan.FromMilliseconds(300);
            _cloakFallback.IsRepeating = false;
            _cloakFallback.Tick += (_, _) => Uncloak();
        }

        _cloakFallback.Start();
    }

    private void OnRenderingWhileCloaked(object? sender, object args)
    {
        if (_firstFrameAt == 0)
        {
            _firstFrameAt = Environment.TickCount64;
            return;
        }

        if (--_framesUntilUncloak > 0 || Environment.TickCount64 - _firstFrameAt < 50)
        {
            return;
        }

        Uncloak();
    }

    private void Uncloak()
    {
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        _cloakFallback?.Stop();
        if (!_cloaked)
        {
            return;
        }

        SetCloaked(false);
        // FadeIn 带 0 那一格关键帧：Appear 只有终点，第二次露面时从上一回的 1 起步，等于不淡入（逐帧录到的）。
        Motion.FadeIn(_content, MotionCurves.FadeInSeconds);
    }

    private void SetCloaked(bool cloaked)
    {
        _cloaked = cloaked;
        var value = cloaked ? 1 : 0;
        DwmSetWindowAttribute((IntPtr)_hwnd.Value, 13 /* DWMWA_CLOAK */, ref value, sizeof(int));
    }

    /// <summary>挂着的那条露着、指针换了屏（或那块屏拔掉了）：挪到指针那块屏上重新摆（E3）。鼠标在提示上时不挪。</summary>
    private void FollowPointer()
    {
        if (!_visible || !_showingPin || _hovered)
        {
            return;
        }

        // 那块屏拔掉了：系统不一定把这扇工具窗挪回来，中心点不在任何一块屏上就算丢了
        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        var lost = !Displays.IsOnScreen(position.X + size.Width / 2, position.Y + size.Height / 2);
        if (lost || Displays.AtCursor() != Displays.AtWindow(_hwnd))
        {
            Place(expanded: false, atCursor: true);
        }
    }

    /// <summary>收起：交给系统（DWM 给窗口自己的淡出）。</summary>
    private void Hide()
    {
        _hideTimer.Stop();
        _follow.Stop();
        // 顶部胶囊上还有活动（PLAN-v34）：不收窗口，原地换回胶囊
        if (FallBackToWings())
        {
            return;
        }

        _window.AppWindow.Hide();
        // 还藏着就收了：不再等帧，下次露面重新隐身。
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        _cloakFallback?.Stop();
        if (_cloaked)
        {
            SetCloaked(false);
        }

        _visible = false;
        _progress = false;
        _hovered = false;
        _pending = null;
        _actions = Array.Empty<NoticeAction>();
        _buttons.Children.Clear();
        // 别处来的提示收起了、还有挂着的：再露出来（挂着的那条自己被收起是 Unpin / 按钮处理过了，_pin 已经是 null）。
        var reshow = _pin is not null && !_showingPin;
        _showingPin = false;
        if (reshow)
        {
            _window.DispatcherQueue.TryEnqueue(ShowPin);
        }
    }

    /// <summary>
    /// 挂一条（提醒的轻提醒）：一直挂着，直到点了按钮或 ×（dismiss）。再挂一条换掉前一条。只在 UI 线程调。
    /// </summary>
    public static void Pin(string title, string detail, Action dismiss, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current._pin = (title, detail, actions, dismiss);
        _current.ShowPin();
    }

    /// <summary>撤下挂着的那一条（处理过了、功能关了）；正露着就收起。</summary>
    public static void Unpin()
    {
        if (_current is not { } host || host._pin is null)
        {
            return;
        }

        host._pin = null;
        if (host._showingPin && host._visible)
        {
            host.Hide();
        }
    }

    /// <summary>催一下：挂着的那条再出一次（播报），卡片左右晃。</summary>
    public static void Nudge()
    {
        if (_current is not { _pin: not null } host)
        {
            return;
        }

        host.ShowPin();
        // 露着的是别处来的提示时 ShowPin 不换上来：那就不晃（不然晃的是别人那条）。
        if (host._showingPin && host._visible)
        {
            Motion.Shake(host._content);
        }
    }

    private void ShowPin()
    {
        if (_pin is { } pin && !(_visible && !_showingPin))
        {
            ShowCore(pin.Title, pin.Detail, NoticeTone.Normal, null, pin.Actions);
        }
    }

    private void Announce(string title, string detail)
    {
        try
        {
            var text = string.IsNullOrWhiteSpace(detail) ? title : T("{0}，{1}", title, detail);
            if (_actions.Count > 0)
            {
                text = T("{0}。可以{1}", text, L10n.List(_actions.Select(action => action.Title)));
            }

            var peer = FrameworkElementAutomationPeer.FromElement(_root) ??
                       FrameworkElementAutomationPeer.CreatePeerForElement(_root);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-notice");
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.announce-failed {ex.GetType().Name}");
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(IntPtr hWnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(IntPtr hWnd, int index, int value);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmExtendFrameIntoClientArea")]
    private static partial int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

    /// <summary>RECT 的排法（LibraryImport 的源生成器认不出 CsWin32 生成的 RECT，同 RecordingFrame）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FrameRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static partial int DwmGetWindowBounds(IntPtr hWnd, int attribute, out FrameRect value, int size);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
}
