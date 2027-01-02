// 状态屏每块显示器上的那几扇窗（PLAN-v12 N5，mac StatusScreenView.swift 的 StatusScreenPanel 在 Windows 上的做法）：
// - 熄屏 / 告示：一扇盖满整块屏（含任务栏）的不透明黑窗，告示那一列、退出提示、密码框、眼睛都在里面。
// - 透出：一扇 Win32 分层压暗层（黑、整体透明度 0.68，后面的窗口看得见），上面一扇 HUD 小窗放那一列（底板），退出提示、密码框各一扇 HUD 小窗，
//   眼睛画在一扇逐像素透明的分层小窗里（PeekLayer）。不用透明的 WinUI 窗口：透明那层在用户机器上是白的（0cc29cf7 删掉 TransparentBackdrop 的原因）。
// - 不遮屏（PLAN-v29 Z1，mac fe1bfc8f / f48e8317）：不盖屏，工作区顶边正中往下 8 一扇 HUD 小窗放胶囊（表情 + 标题 + 怎么退出），
//   展开 / 收着时窗口跟着 snap 改宽、被碰时整扇左右晃；设了退出密码、按住满了时同一扇窗当场换成密码框。不拿前台；鼠标没拦着时窗口自己收按下 / 松开 / 滚轮报给会话（OnPointer）。
// 都置顶、不进 Alt+Tab；鼠标所在那块屏的黑窗拿前台（全屏的前台窗口会把任务栏压下去），会话每秒把它们再提到最上面一次。
// 露面、收掉（PLAN-v72 照 mac）：先隐身（DWM cloak）、画上几帧再显形（不然一露面先白一块，同轻提示 fb6e2539），显形那一刻整扇 0.12 秒淡进来、出场从头演；
// 收掉时整扇 0.15 秒淡掉（WindowFade），键盘在那之前就由会话还给前台程序了。减弱动态效果时直接出现、直接没。
// 键盘鼠标由 InputBlock 吞掉，这些窗口自己收不到输入；鼠标按住退出提示由会话按钩子给的坐标自己算（HintHitRect；不遮屏是胶囊本身）。
// 从选状态的面板进来时，卡片所在那块屏的画面从卡片长到整屏（R107，mac grow；Growth）、不淡：熄屏 / 告示裁窗口本身的可见区域、画面跟着缩放，
// 透出裁压暗层（底板那扇小窗在原位淡进来）。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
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
using PointerUpdateKind = Microsoft.UI.Input.PointerUpdateKind;

namespace KittyTools;

internal sealed unsafe partial class StatusScreenPanel
{
    private const string ScrimClass = "KittyTools.StatusScrim";
    private const uint WsPopup = 0x80000000;
    private const uint ScrimExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ |
                                      0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */;

    /// <summary>退出提示、密码框浮上来 / 沉下去的那一截（DIP，mac offset 8）。</summary>
    private const float CapsuleRise = 8;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ScrimProcPtr = &ScrimProc;
    private static bool _scrimRegistered;

    private readonly StatusPreset _preset;
    private readonly bool _animates;
    private readonly bool _hasPasscode;

    /// <summary>「提醒：交周报」：提醒到点进来的才有（PLAN-v76 R523）；熄屏上不写，只读屏说。</summary>
    private readonly string? _reminder;
    private readonly double _width;
    private readonly double _height;
    private readonly double _title;

    // 熄屏 / 告示
    private Window? _surface;
    private WindowFade? _surfaceFade;
    private Grid? _surfaceRoot;
    private Canvas? _overlay;

    // 透出
    private IntPtr _scrim;
    private WindowFade? _scrimFade;
    private Window? _plate;
    private WindowFade? _plateFade;
    private Border? _plateContent;
    private FrameSpring? _plateSlide;
    private PeekLayer? _peeker;

    // 不遮屏
    private Window? _clearWindow;
    private WindowFade? _clearFade;
    private StatusScreenView.ClearParts? _clear;
    private WorkArea _work;
    private bool _clearExpanded = true;
    private bool _clearRevealed;
    private bool _clearPressing;
    private double _clearWidth;
    private double _clearShake;
    private long _shakeBegan;
    private FrameSpring? _clearSpring;
    private PixelRect _clearRect;

    private StatusScreenView.Column? _column;
    private Pod? _hint;
    private Pod? _prompt;
    private readonly double _hintWidth;
    private HoldRing? _ring;
    private bool _ringHeld;
    private TextBlock? _passcodeLabel;
    private StackPanel? _dots;
    private int _shownMisses;
    private FrameworkElement? _eyes;
    private (double X, double Y) _drift;
    private bool _closed;

    /// <summary>露着的那双眼睛从哪条边探出来（收回去往那边退）。不挂在 Tag 上：C# 的枚举装进 WinRT 的 object 在 AOT 下没把握。</summary>
    private PeekEdge _eyesEdge;

    /// <summary>底部的一枚胶囊（退出提示、密码框）：熄屏 / 告示放在整屏黑窗里，透出自己一扇 HUD 小窗（两枚叠着交叉淡变，所以各一扇）。</summary>
    private sealed class Pod
    {
        public required Border Capsule { get; init; }

        public required double Width { get; init; }

        public bool Shown { get; set; }

        public Window? Window { get; set; }

        public WindowFade? Fade { get; set; }

        /// <summary>那扇小窗画上过第一帧：之后再出来不用先隐身等它画。</summary>
        public bool Drawn { get; set; }
    }

    public StatusScreenPanel(PixelBounds bounds, double scale, StatusPreset preset, bool animates, bool hasPasscode, string? reminder = null)
    {
        _hasPasscode = hasPasscode;
        _reminder = string.IsNullOrEmpty(reminder) ? null : T("提醒：{0}", reminder);
        Bounds = bounds;
        Scale = scale <= 0 ? 1 : scale;
        _preset = preset;
        _animates = animates;
        _width = bounds.Width / Scale;
        _height = bounds.Height / Scale;
        _title = StatusScreenRules.TitleSize(_height);
        _hintWidth = StatusScreenView.HintWidth();
    }

    public PixelBounds Bounds { get; }

    public double Scale { get; }

    private PixelRect ScreenRect => new(Bounds.Left, Bounds.Top, Bounds.Width, Bounds.Height);

    /// <summary>鼠标按住退出提示的命中范围（物理像素）：提示外扩 8 DIP；不遮屏是胶囊这一刻的矩形（收着时只有表情那一块，mac clearHit）。</summary>
    public PixelRect HintHit => _clear is not null ? _clearRect : StatusScreenRules.HintHitRect(ScreenRect, Scale, _hintWidth);

    /// <summary>不遮屏、鼠标没拦着时胶囊窗自己收到的按下 / 松开 / 滚轮（会话的 OnInput；拦着鼠标时钩子吞掉了，不会来）。</summary>
    public Action<StatusInput>? OnPointer { get; set; }

    /// <summary>这块屏上我们自己的 WinUI 窗（自检截图只截它们）。</summary>
    public IEnumerable<IntPtr> Handles
        => new[] { Handle(_surface), Handle(_plate), PodHandle(_hint), PodHandle(_prompt), Handle(_clearWindow) }
            .Where(hwnd => hwnd != IntPtr.Zero);

    /// <summary>能当前台的那一扇（整屏黑窗、透出的底板；不遮屏没有）：前台被别的程序拿走时会话拿它抢回来。</summary>
    public IntPtr KeyWindow => _surface is not null ? Handle(_surface) : Handle(_plate);

    private static IntPtr PodHandle(Pod? pod) => pod is { Shown: true } ? Handle(pod.Window) : IntPtr.Zero;

    public bool Contains(int x, int y) => x >= Bounds.Left && x < Bounds.Right && y >= Bounds.Top && y < Bounds.Bottom;

    /// <summary>
    /// 摆出来。key：鼠标所在的那块（拿前台；不遮屏谁都不拿）。footer：小字的第一版（null = 不显示时间，那一行不要）。
    /// 建不出来抛出去，会话按「进不去」处理（拦截已经撤了才会抛到用户那里——见 StatusScreenHost.Enter）。
    /// </summary>
    /// <param name="growFrom">从选状态的面板进来、卡片在这块屏上：卡片在屏幕上的位置（物理像素），画面从它长到整屏（R107）。</param>
    /// <param name="again">换屏时重摆的（mac：已有的面板挪过去）：不淡入、不重演出场。</param>
    public void Present(bool key, string? footer, PixelRect? growFrom = null, bool again = false)
    {
        var fades = !again && !Motion.Reduced;
        var enters = !again && _animates;
        if (_preset.Style == StatusPresets.Clear)
        {
            PresentClear(fades);
        }
        else if (_preset.Style == StatusPresets.Dim)
        {
            PresentDim(key, footer, growFrom, fades, enters);
        }
        else
        {
            PresentSurface(key, footer, growFrom, fades, enters);
        }
    }

    /// <summary>
    /// 不遮屏：不建整屏黑窗、不压暗，这块屏工作区顶边正中往下 8 一扇 HUD 小窗（同透出的底板：置顶、不进 Alt+Tab、WS_EX_NOACTIVATE、
    /// DWM 细边框和 8 圆角）。不拿前台：只拦键盘时鼠标点别的窗口是正常在用（mac f48e8317）。一出来就是展开的，3 秒后收着。
    /// </summary>
    private void PresentClear(bool fades)
    {
        _work = Displays.AtPoint(Bounds.Left + 1, Bounds.Top + 1).Work;
        var parts = StatusScreenView.ClearContent(_preset, _animates, _reminder);
        _clear = parts;
        _ring = parts.Ring;
        AutomationProperties.SetName(parts.Root, AccessibleName());
        parts.Root.PointerPressed += OnClearPressed;
        parts.Root.PointerMoved += OnClearMoved;
        parts.Root.PointerReleased += (_, _) => ClearReleased();
        // 在胶囊上滚滚轮也算碰了一下（mac sendEvent 的 scrollWheel；一秒最多算一次，ExitHold 管）。鼠标拦着时钩子吞掉了，到不了这里
        parts.Root.PointerWheelChanged += (_, args) =>
        {
            args.Handled = true;
            OnPointer?.Invoke(new StatusInput(StatusInputKind.Scroll));
        };
        parts.Root.PointerCaptureLost += (_, _) => ClearReleased();
        var window = BareWindow(frame: true);
        _clearWindow = window;
        var hwnd = Handle(window);
        // 收着只有 40 宽：放开系统给顶层窗口定的最小宽（约 136），不然被撑宽。PLAN-v45 块 7 复查：只放开最小宽时真机量到收着是 56 × 41
        // （MAC-DIFF PLAN-v29 第 1 批），改成连系统边框一起去掉（窗口 = 客户区，同便签的药丸），DWM 的圆角和阴影照留；HudFrame.WithFrame
        // 量到的边框跟着变成 0。摆的时候还要绕过另一道最小宽，见 PlaceClear
        NoteDeckTiny.Allow(hwnd, frameless: true);
        window.Content = parts.Root;
        _clearSpring = new FrameSpring(width =>
        {
            _clearWidth = width;
            PlaceClear();
        });
        SettleClear();
        // 展开时右边先空一条、内容晚一两帧才跟上：里面一直按最宽的摆着，窗口只管露多少
        WindowStage.Keep(window, StatusScreenRules.ClearWidth * Scale);
        // 挂上之后量得准，再摆一次
        parts.Root.Loaded += (_, _) => SettleClear();
        var fade = new WindowFade(hwnd);
        _clearFade = fade;
        if (fades)
        {
            fade.Set(0);
        }

        RevealWhenDrawn(window, hwnd, activate: false, () => _closed, () =>
        {
            _clearRevealed = true;
            fade.In();
        });
    }

    /// <summary>不遮屏：这一刻该多宽（DIP）——密码框是它的宽、展开是内容量出来的宽（最宽 420）、收着 40。</summary>
    private double ClearTarget()
        => _clear is not { } parts ? StatusScreenRules.HintHeight
            : _prompt is { Shown: true } ? _prompt.Width
            : _clearExpanded ? StatusScreenView.ClearWidth(parts)
            : StatusScreenRules.ClearWidthDip(false, 0);

    /// <summary>不带动画，直接摆到该有的宽。</summary>
    private void SettleClear()
    {
        if (_closed)
        {
            return;
        }

        _clearSpring?.Stop();
        _clearWidth = ClearTarget();
        PlaceClear();
    }

    /// <summary>
    /// 不遮屏：胶囊窗摆在工作区顶边正中往下 8、这一刻的宽（StatusScreenRules.ClearRect），正在晃时往左右挪开一点。
    /// 按住认的是没晃的那个位置（mac clearHit 按面板算）。
    /// </summary>
    private void PlaceClear()
    {
        if (_clearWindow is null || _closed)
        {
            return;
        }

        _clearRect = StatusScreenRules.ClearRect(_work, Scale, _clearWidth);
        // 收着 40 宽，系统还有一道最小宽（逐帧自检量到被撑成 68、表情偏左）：同便签的药丸，绕过它摆
        NoteDeckTiny.MoveAndResize(Handle(_clearWindow), HudFrame.WithFrame(_clearWindow, new RectInt32(
            _clearRect.X + (int)Math.Round(_clearShake * Scale), _clearRect.Y, _clearRect.Width, _clearRect.Height)));
    }

    /// <summary>不遮屏展开 / 收着（mac .animation(snap, value: expanded)）：窗口改宽、字淡进淡出、左边的内边距同一根弹簧。没露面之前直接摆好。</summary>
    private void ExpandClear(StatusScreenView.ClearParts parts, bool expanded)
    {
        _clearExpanded = expanded;
        var snap = MotionCurves.Effective(MotionCurve.Snap, Motion.Reduced);
        StatusScreenView.ExpandClear(parts, expanded, animated: _clearRevealed);
        if (!_clearRevealed || snap is null || _clearSpring is null)
        {
            SettleClear();
            return;
        }

        _clearSpring.Start(_clearWidth, ClearTarget(), snap.Value);
    }

    /// <summary>不遮屏被碰：整枚胶囊左右晃（mac 晃的是连皮的整枚），0.4 秒。</summary>
    private void ShakeClear()
    {
        if (Motion.Reduced)
        {
            return;
        }

        if (_shakeBegan == 0)
        {
            CompositionTarget.Rendering += OnClearShake;
        }

        _shakeBegan = System.Diagnostics.Stopwatch.GetTimestamp();
    }

    private void OnClearShake(object? sender, object args)
    {
        var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(_shakeBegan).TotalSeconds;
        if (_closed || seconds >= StatusScreenRules.ShakeKeys[^1].Seconds)
        {
            CompositionTarget.Rendering -= OnClearShake;
            _shakeBegan = 0;
        }

        _clearShake = StatusScreenRules.At(StatusScreenRules.ShakeKeys, seconds);
        PlaceClear();
    }

    /// <summary>胶囊窗自己收的按下（鼠标没拦着时）：左键 = 按在胶囊正中（一定落在 HintHit 里），抓住指针等松开；别的键算一次触碰。</summary>
    private void OnClearPressed(object sender, PointerRoutedEventArgs args)
    {
        args.Handled = true;
        if (!args.GetCurrentPoint(null).Properties.IsLeftButtonPressed)
        {
            OnPointer?.Invoke(new StatusInput(StatusInputKind.Touch));
            return;
        }

        PressClear(sender, args);
    }

    private void PressClear(object sender, PointerRoutedEventArgs args)
    {
        _clearPressing = true;
        (sender as UIElement)?.CapturePointer(args.Pointer);
        OnPointer?.Invoke(new StatusInput(
            StatusInputKind.LeftDown, X: _clearRect.X + _clearRect.Width / 2, Y: _clearRect.Y + _clearRect.Height / 2));
    }

    /// <summary>
    /// 已经按着一个键时，别的键按下、先松开的那个，系统都报成「挪动」：照样当按下 / 松开算——按住胶囊时又按右键是取消（mac 每个键各报各的）。
    /// 单纯的挪动不算碰。
    /// </summary>
    private void OnClearMoved(object sender, PointerRoutedEventArgs args)
    {
        switch (args.GetCurrentPoint(null).Properties.PointerUpdateKind)
        {
            case PointerUpdateKind.LeftButtonPressed:
                PressClear(sender, args);
                break;
            case PointerUpdateKind.LeftButtonReleased:
                ClearReleased();
                break;
            case PointerUpdateKind.RightButtonPressed or PointerUpdateKind.MiddleButtonPressed or
                PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed:
                OnPointer?.Invoke(new StatusInput(StatusInputKind.Touch));
                break;
        }
    }

    private void ClearReleased()
    {
        if (!_clearPressing)
        {
            return;
        }

        _clearPressing = false;
        OnPointer?.Invoke(new StatusInput(StatusInputKind.LeftUp));
    }

    private void PresentSurface(bool key, string? footer, PixelRect? growFrom, bool fades, bool enters)
    {
        var window = BareWindow(frame: false);
        _surface = window;
        _surfaceRoot = new Grid
        {
            Background = new SolidColorBrush(Colors.Black),
            RequestedTheme = ElementTheme.Dark,
        };
        if (_preset.Style == StatusPresets.Sign)
        {
            var column = StatusScreenView.BuildColumn(_preset, _title, _width * 0.8, _animates, footer, _reminder);
            _column = column;
            _surfaceRoot.Children.Add(column.Root);
            if (enters)
            {
                StatusScreenView.HoldEntrance(column);
            }
        }

        _overlay = new Canvas();
        _surfaceRoot.Children.Add(_overlay);
        AutomationProperties.SetName(_surfaceRoot, AccessibleName());
        window.Content = _surfaceRoot;
        window.AppWindow.MoveAndResize(new RectInt32(Bounds.Left, Bounds.Top, Bounds.Width, Bounds.Height));
        var hwnd = Handle(window);
        PlaceAgain(hwnd);
        // 要从卡片长出来的：露面之前就把窗口裁成卡片那一块（第一帧就在卡片上），露面那一刻开始长、不淡
        var growth = growFrom is { } card ? new Growth(hwnd, _surfaceRoot, card, Bounds, Scale, () => _closed) : null;
        var fade = new WindowFade(hwnd);
        _surfaceFade = fade;
        if (fades && growth is null)
        {
            fade.Set(0);
        }

        RevealWhenDrawn(window, hwnd, key, () => _closed, () =>
        {
            growth?.Start();
            fade.In();
            if (enters && _column is { } shown)
            {
                StatusScreenView.PlayEntrance(shown);
            }
        });
    }

    private void PresentDim(bool key, string? footer, PixelRect? growFrom, bool fades, bool enters)
    {
        // 从卡片长出来的：压暗层露面之前裁成卡片那一块、不淡（R107）；别的先全透明着。长开、淡入都等底板显形那一刻一起开始（mac 压暗和底板在
        // 同一扇窗里）：建底板窗口、排那一列字占着界面线程，这会儿就开始的话开头几帧画不出来，桌面是一下子暗下去的
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        Growth? growth = null;
        var alpha = StatusScreenView.ScrimAlpha(HighContrast());
        var scrimFades = fades && growFrom is null;
        _scrim = CreateScrim(Bounds, scrimFades ? (byte)0 : alpha, growFrom is { } card
            ? new Action<IntPtr>(hwnd => growth = new Growth(hwnd, null, card, Bounds, Scale, () => _closed))
            : null);
        var scrimFade = new WindowFade(_scrim, alpha / 255.0, layered: true, shown: !scrimFades);
        _scrimFade = scrimFade;
        // 底板连内边距不超过屏宽 80%（mac sign：左右各留屏宽 10% 的 padding 套在底板外面），那一列再减掉左右内边距
        var column = StatusScreenView.BuildColumn(_preset, _title, _width * 0.8 - _title * 1.4, _animates, footer, _reminder);
        _column = column;
        // Windows 核验：窗口按量出来的大小摆好后，那一列在窗口里排得比量的窄，右边露出一条没画的白边（--status-screen-probe 的图）：
        // 底板铺满整扇窗、那一列在里面居中，宽窄差一点也都是 HUD 的底色
        column.Root.HorizontalAlignment = HorizontalAlignment.Center;
        column.Root.VerticalAlignment = VerticalAlignment.Center;
        if (enters)
        {
            StatusScreenView.HoldEntrance(column);
        }

        _plateContent = new Border
        {
            Background = new SolidColorBrush(StatusScreenView.HudFill),
            RequestedTheme = ElementTheme.Dark,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = column.Root,
        };
        AutomationProperties.SetName(_plateContent, AccessibleName());
        var plate = BareWindow(frame: true);
        if (key)
        {
            // R74：透出样式以前谁都不拿前台，前台是管理员程序时低级钩子收不到发给它的键（UIPI），字会打进被盖住的窗口。
            // 鼠标那块屏的底板拿前台（mac 每种样式都让面板当 key）。
            HudFrame.AllowActivate(plate);
        }

        _plate = plate;
        var plateHwnd = Handle(plate);
        var plateFade = new WindowFade(plateHwnd);
        _plateFade = plateFade;
        if (fades)
        {
            plateFade.Set(0);
        }

        plate.Content = _plateContent;
        // 先按最大可能摆好、隐身着画一遍，量出那一列多大再摆到正中。
        plate.AppWindow.MoveAndResize(new RectInt32(Bounds.Left, Bounds.Top, Bounds.Width, Bounds.Height / 2));
        _plateContent.Loaded += (_, _) => PlacePlate();
        RevealWhenDrawn(plate, plateHwnd, key, () => _closed, () =>
        {
            // 压暗 0.12 秒、底板 0.2 秒淡进来（mac StatusEntrance.boardSpan），里面同时开始出场
            growth?.Start();
            RaiseAll();
            scrimFade.In();
            plateFade.In(StatusEntrance.BoardSpan);
            if (enters)
            {
                StatusScreenView.PlayEntrance(column);
            }

            Log.Info($"status.dim-shown wait={System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:F0}ms grows={growth is not null}");
        });
    }

    /// <summary>透出：底板那扇窗按那一列量出来的大小摆到正中（再加上防残影的挪动）。</summary>
    private void PlacePlate()
    {
        if (_plate is null || _column is null || _closed)
        {
            return;
        }

        // 量的是那一列、四周再加上内边距；不量带内边距的底板：排的时候内边距要取整，和量的差一两个像素，说明那行就多折一行、整列放不下，
        // 系统沿着它的边裁一刀，表情落下来时上半截被切平（2026-12-31 逐帧自检）
        _column.Root.Measure(new Windows.Foundation.Size(_width * 0.8, double.PositiveInfinity));
        var (size, padding) = (_column.Root.DesiredSize, StatusScreenView.PlatePadding(_title));
        var width = (int)Math.Ceiling((size.Width + padding.Left + padding.Right) * Scale);
        var height = (int)Math.Ceiling((size.Height + padding.Top + padding.Bottom) * Scale);
        var x = Bounds.Left + (Bounds.Width - width) / 2 + (int)Math.Round(_drift.X * Scale);
        var y = Bounds.Top + (Bounds.Height - height) / 2 + (int)Math.Round(_drift.Y * Scale);
        _plate.AppWindow.MoveAndResize(HudFrame.WithFrame(_plate, new RectInt32(x, y, width, height)));
    }

    /// <summary>读屏读的整屏名字：「状态屏，标题，说明，按住 Esc 两秒退出」；提醒到点进来的先说是什么提醒。</summary>
    private string AccessibleName()
        => string.Join(L10n.Id("list.separator", "，"),
            new[] { T("状态屏"), _reminder, _preset.Title, _preset.Detail, StatusScreenRules.ExitWording(_hasPasscode) }.Where(part => !string.IsNullOrEmpty(part)));

    /// <summary>进入时读一遍（mac Island.announce）。</summary>
    public void Announce(string text)
    {
        var element = (FrameworkElement?)_surfaceRoot ?? (FrameworkElement?)_plateContent ?? _clear?.Root;
        if (element is null)
        {
            return;
        }

        try
        {
            var peer = FrameworkElementAutomationPeer.FromElement(element) ?? FrameworkElementAutomationPeer.CreatePeerForElement(element);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text, "kitty-status-screen");
        }
        catch (Exception ex)
        {
            Log.Warn($"status.announce-failed {ex.GetType().Name}");
        }
    }

    // ---- 会话每一拍 / 每次触碰调的

    public void SetFooter(string text)
    {
        if (_column?.Footer is { } footer)
        {
            footer.Text = text;
        }
    }

    /// <summary>
    /// 防残影：告示那一列挪到第几分钟该在的位置（settle；减弱动态效果时直接换）。透出挪的是底板那扇窗，跟着同一根弹簧。
    /// again：换屏后新摆的，直接就在该在的地方。
    /// </summary>
    public void SetDrift((double X, double Y) drift, bool again = false)
    {
        var from = _drift;
        if (_column is null || drift == from)
        {
            return;
        }

        var curve = again ? MotionCurve.Instant : MotionCurve.Settle;
        if (_plate is null)
        {
            _drift = drift;
            Motion.SlideTo(_column.Root, drift.X, drift.Y, curve);
            return;
        }

        _plateSlide?.Stop();
        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } settle)
        {
            _drift = drift;
            PlacePlate();
            return;
        }

        // 一分钟才挪一次，上一段早停稳了：每次从头走 0 → 1
        _plateSlide = new FrameSpring(progress =>
        {
            _drift = (from.X + (drift.X - from.X) * progress, from.Y + (drift.Y - from.Y) * progress);
            PlacePlate();
        });
        _plateSlide.Start(0, 1, settle);
    }

    /// <summary>挡下一次触碰：标题晃一下，动画开着时表情甩一下。不遮屏是整枚胶囊晃，表情不甩（mac 同）。</summary>
    public void Shake()
    {
        if (_clear is not null)
        {
            ShakeClear();
            return;
        }

        if (_column is null)
        {
            return;
        }

        Motion.Jolt(_column.TitleBox);
        if (_animates && _column.Emoji is { } emoji)
        {
            Motion.Flick(emoji);
        }
    }

    /// <summary>每秒把这几扇窗再提到最上面（任务栏、别的置顶窗口会自己往上冒）。眼睛垫在压暗层上面、底板和退出提示下面。</summary>
    public void RaiseAll() => RaiseStack(
        Handle(_clearWindow), PodHandle(_prompt), PodHandle(_hint), Handle(_plate), _peeker?.Handle ?? IntPtr.Zero, _scrim, Handle(_surface));

    /// <summary>退出提示浮出 / 收起；holding：进度环 2 秒匀速走满（取消就缩回去）。不遮屏：提示浮着、按住时胶囊展开，平时收着。</summary>
    public void SetHint(bool shown, bool holding)
    {
        if (_clear is { } parts)
        {
            if ((shown || holding) != _clearExpanded)
            {
                ExpandClear(parts, shown || holding);
            }
        }
        else
        {
            if (shown && _hint is null)
            {
                var (content, ring) = StatusScreenView.HintContent();
                _ring = ring;
                _hint = HostCapsule(content, _hintWidth);
            }

            if (_hint is { } pod && shown != pod.Shown)
            {
                ShowPod(pod, shown);
            }
        }

        // 进度环只在「按住」开始 / 结束时动：会话每次刷新都会调到这里，别把走到一半的环拉回去。
        if (_ring is null || holding == _ringHeld)
        {
            return;
        }

        _ringHeld = holding;
        if (holding)
        {
            _ring.Run(ExitHold.DurationMs / 1000.0);
        }
        else
        {
            _ring.Release();
        }
    }

    /// <summary>密码框：passcode 为 null 时收起；开着时按输到哪画圆点，又错了一次就晃一下。</summary>
    public void SetPasscode(Passcode? passcode)
    {
        if (passcode is null)
        {
            if (_prompt is { Shown: true } open)
            {
                ShowPrompt(open, false);
            }

            return;
        }

        if (_prompt is null)
        {
            var (content, label, dots) = StatusScreenView.PasscodeContent(passcode.Length);
            _passcodeLabel = label;
            _dots = dots;
            _prompt = HostCapsule(content, StatusScreenView.PasscodeWidth(passcode.Length));
            _shownMisses = passcode.Misses;
        }

        StatusScreenView.ShowTyped(_dots!, _passcodeLabel!, passcode);
        if (passcode.Misses != _shownMisses)
        {
            _shownMisses = passcode.Misses;
            Motion.Jolt(_dots!);
        }

        if (!_prompt.Shown)
        {
            ShowPrompt(_prompt, true);
        }
    }

    /// <summary>密码框出来 / 收起：不遮屏在胶囊那扇窗里和胶囊当场对换（mac 同，没有动画），别的样式同退出提示。</summary>
    private void ShowPrompt(Pod prompt, bool shown)
    {
        if (_clear is null)
        {
            ShowPod(prompt, shown);
            return;
        }

        prompt.Shown = shown;
        _clear.Root.Children.Clear();
        if (shown)
        {
            // 外壳由 DWM 画：密码框自己的底和圆角去掉（同透出的那扇小窗）
            prompt.Capsule.Visibility = Visibility.Visible;
            prompt.Capsule.Background = null;
            prompt.Capsule.BorderThickness = new Thickness(0);
            // 里面一直按最宽的摆着（WindowStage.Keep），露出来的是左边那一截
            prompt.Capsule.HorizontalAlignment = HorizontalAlignment.Left;
            _clear.Root.Children.Add(prompt.Capsule);
        }
        else
        {
            _clear.Root.Children.Add(_clear.Body);
        }

        SettleClear();
    }

    /// <summary>胶囊（退出提示、密码框）放哪：熄屏 / 告示放进整屏黑窗的底部正中，先沉着藏好；透出的窗口到第一次露出来时才建（ShowPod）。</summary>
    private Pod HostCapsule(UIElement content, double width)
    {
        var capsule = StatusScreenView.Capsule(content, width);
        capsule.Visibility = Visibility.Collapsed;
        if (_overlay is not null)
        {
            Canvas.SetLeft(capsule, (_width - width) / 2);
            Canvas.SetTop(capsule, _height - StatusScreenRules.HintBottom - StatusScreenRules.HintHeight);
            _overlay.Children.Add(capsule);
            Motion.Sink(capsule, CapsuleRise);
        }

        return new Pod { Capsule = capsule, Width = width };
    }

    /// <summary>
    /// 一枚胶囊浮出来 / 沉回去（mac hint / prompt：出来 easeOut 0.12、从下面浮上 8，回去 easeIn 0.10；从眼下接着走）。
    /// 整屏黑窗里动的是胶囊，透出动的是整扇小窗（透明度 + 位置）。
    /// </summary>
    private void ShowPod(Pod pod, bool shown)
    {
        pod.Shown = shown;
        if (_overlay is not null)
        {
            if (shown)
            {
                pod.Capsule.Visibility = Visibility.Visible;
                Motion.Float(pod.Capsule, true, CapsuleRise);
                return;
            }

            Motion.Float(pod.Capsule, false, CapsuleRise, () =>
            {
                if (!pod.Shown)
                {
                    pod.Capsule.Visibility = Visibility.Collapsed;
                }
            });
            return;
        }

        if (!shown)
        {
            pod.Fade?.Out(alpha => MovePod(pod, alpha), () =>
            {
                if (!pod.Shown && !_closed)
                {
                    pod.Window?.AppWindow.Hide();
                }
            });
            return;
        }

        // 透出：一扇 HUD 小窗放这一枚（外壳由 DWM 画，胶囊自己的底和圆角去掉）
        if (pod.Window is null)
        {
            var created = BareWindow(frame: true);
            pod.Window = created;
            pod.Capsule.Visibility = Visibility.Visible;
            pod.Capsule.Background = null;
            pod.Capsule.BorderThickness = new Thickness(0);
            var ground = new Grid { Background = new SolidColorBrush(StatusScreenView.HudFill), RequestedTheme = ElementTheme.Dark };
            ground.Children.Add(pod.Capsule);
            created.Content = ground;
            pod.Fade = new WindowFade(Handle(created));
            pod.Fade.Set(0);
            var rect = StatusScreenRules.HintRect(ScreenRect, Scale, pod.Width);
            created.AppWindow.MoveAndResize(HudFrame.WithFrame(created, new RectInt32(rect.X, rect.Y, rect.Width, rect.Height)));
        }

        if (pod.Drawn)
        {
            pod.Window.AppWindow.Show(false);
            RaiseAll();
            pod.Fade?.In(moved: alpha => MovePod(pod, alpha));
            return;
        }

        RevealWhenDrawn(pod.Window, Handle(pod.Window), activate: false, () => _closed, () =>
        {
            pod.Drawn = true;
            if (pod.Shown)
            {
                RaiseAll();
                pod.Fade?.In(moved: alpha => MovePod(pod, alpha));
            }
            else
            {
                pod.Window?.AppWindow.Hide();
            }
        });
    }

    /// <summary>透出：胶囊那扇小窗露出几成就浮上来几成（只挪、不改大小）。减弱动态效果时不挪位。</summary>
    private void MovePod(Pod pod, double alpha)
    {
        if (pod.Window is not { } window || _closed)
        {
            return;
        }

        var rect = StatusScreenRules.HintRect(ScreenRect, Scale, pod.Width);
        var sunk = Motion.Reduced ? 0 : (int)Math.Round(CapsuleRise * (1 - alpha) * Scale);
        window.AppWindow.MoveAndResize(HudFrame.WithFrame(window, new RectInt32(rect.X, rect.Y + sunk, rect.Width, rect.Height)));
    }

    /// <summary>眼睛：从 peek 那条边探出来；null = 缩回去。告示画在整屏黑窗里，透出画在一扇分层小窗里（PeekLayer）。</summary>
    public void SetPeek(Peek? peek)
    {
        if (_scrim != IntPtr.Zero)
        {
            if (peek is { } at && _eyesOut is false)
            {
                _eyesOut = true;
                // 每次探头一扇：上一双还在往回缩时照样缩完（自己关），新的另从一边探出来（mac 也是两双各走各的）
                _peeker = new PeekLayer(ScreenRect, Scale, _title, RaiseAll);
                _peeker.Show(at);
            }
            else if (peek is null && _eyesOut)
            {
                _eyesOut = false;
                _peeker?.Leave();
            }

            return;
        }

        if (_overlay is null)
        {
            return;
        }

        if (peek is null)
        {
            if (_eyes is not { } leaving)
            {
                return;
            }

            _eyes = null;
            var (outX, outY) = StatusScreenRules.Outward(_eyesEdge, _title);
            Motion.SlideTo(leaving, outX, outY, MotionCurve.Retract);
            // 缩完才拆：拆掉图层上就没有在播的动画了
            OneShotTimer.Run(leaving.DispatcherQueue, MotionCurves.Of(MotionCurve.Retract)!.Value.Settle, () => _overlay?.Children.Remove(leaving));
            return;
        }

        if (_eyes is not null)
        {
            return;
        }

        var side = _title;
        var eyes = StatusEmoji.Create(StatusEmojiCatalog.Eyes, side, animated: true);
        _eyesEdge = peek.Value.Edge;
        eyes.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        eyes.RenderTransform = new RotateTransform { Angle = StatusScreenRules.EyesDegrees(peek.Value.Edge) };
        var (x, y) = StatusScreenRules.EyesOrigin(_width, _height, side, peek.Value);
        Canvas.SetLeft(eyes, x);
        Canvas.SetTop(eyes, y);
        // 垫在退出提示下面：提示浮出来压在它上面。
        _overlay.Children.Insert(0, eyes);
        _eyes = eyes;
        var (dx, dy) = StatusScreenRules.Outward(peek.Value.Edge, side);
        Motion.SlideFrom(eyes, dx, dy, MotionCurve.Island);
    }

    /// <summary>透出：眼睛正露着（或正往外探）。</summary>
    private bool _eyesOut;

    // ---- 退出（锁屏也走这里：解锁会话就结束了，不会再露出来，画面和表情的帧当场放掉）

    /// <summary>
    /// 收掉。fades：整扇 0.15 秒淡掉再关（mac 交给系统淡）；键盘由会话在这之前还给前台程序，淡的这一会儿点得穿。
    /// 锁屏、App 要退出、换屏重摆、减弱动态效果时当场关。
    /// </summary>
    public void Close(bool fades = false)
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _clearSpring?.Stop();
        _plateSlide?.Stop();
        var peeker = _peeker;
        _peeker = null;
        var windows = new[] { _surface, _plate, _hint?.Window, _prompt?.Window, _clearWindow }.OfType<Window>().ToList();
        var scrim = _scrim;
        var shown = new[]
        {
            _surfaceFade, _scrimFade, _plateFade, _hint is { Shown: true } ? _hint.Fade : null, _prompt is { Shown: true } ? _prompt.Fade : null, _clearFade,
        }.OfType<WindowFade>().ToList();
        _surface = _plate = _clearWindow = null;
        _scrim = IntPtr.Zero;

        void Drop()
        {
            peeker?.Close();
            foreach (var window in windows)
            {
                try
                {
                    // 内容还在时先藏（WindowReveal）：直接 Close 时「不遮屏」的胶囊关掉那一下偶尔白一帧（--overlay-screen-test 量到）
                    WindowReveal.HideNow(window);
                    window.Close();
                }
                catch
                {
                    // 已经关了。
                }
            }

            DestroyScrim(scrim);
        }

        if (fades && !Motion.Reduced)
        {
            // 透出的眼睛在自己那扇分层小窗里：跟着一起淡（mac 画在同一扇窗里）
            WindowFade.Vanish(shown, Drop, left => peeker?.SetOpacity(left));
        }
        else
        {
            Drop();
        }
    }

    // ---- 窗口

    /// <summary>
    /// 一扇状态屏用的 WinUI 窗：置顶、不进 Alt+Tab、不能改大小。frame = false 是整屏黑窗（没边框、不圆角）；
    /// true 是 HUD 小窗（系统的细边框和 8 圆角、不抢焦点，HudFrame）。Alt+F4 这类系统入口关不掉（键盘本来也被拦着）。
    /// </summary>
    private Window BareWindow(bool frame)
    {
        var window = new Window { Title = T("状态屏") };
        if (frame)
        {
            HudFrame.Apply(window);
        }
        else
        {
            window.AppWindow.IsShownInSwitchers = false;
            var presenter = OverlappedPresenter.Create();
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
            window.AppWindow.SetPresenter(presenter);
            window.ExtendsContentIntoTitleBar = true;
            var square = 1; // DWMWCP_DONOTROUND：盖满整块屏，角上不留圆
            DwmSetWindowAttribute(Handle(window), 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, &square, sizeof(int));
            // 窗口 = 客户区 = 这块屏，不留系统的浅色框（多屏时它压到隔壁屏的边上，issue #38）
            Frameless.Apply(Handle(window));
        }

        window.AppWindow.Closing += (_, args) => args.Cancel = !_closed;
        return window;
    }

    private static IntPtr Handle(Window? window) => window is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(window);

    /// <summary>
    /// 到了这块屏上再按屏幕范围摆一次（窗口没有系统边框，Frameless：窗口 = 客户区）。窗口新建在别的屏上、两块屏缩放不同时，
    /// 第一次挪过来会碰上缩放变了（WM_DPICHANGED），大小可能被按两块屏的缩放比改掉；这时已经在这块屏上了，第二次不再变。
    /// 以前这里按客户区比窗口小多少往外扩一圈，那圈系统的浅色框多屏时压在隔壁屏的边上（issue #38）。
    /// </summary>
    private void PlaceAgain(IntPtr hwnd)
        => SetWindowPos(hwnd, new IntPtr(-1) /* HWND_TOPMOST */, Bounds.Left, Bounds.Top, Bounds.Width, Bounds.Height, 0x0010 /* SWP_NOACTIVATE */);

    /// <summary>
    /// 自检（--status-screen-probe，issue #38）：熄屏 / 告示那扇整屏窗的窗口矩形、客户区是不是正好这块屏（fits）。
    /// 透出样式没有整屏的 WinUI 窗（压暗层是没边框的 Win32 弹出窗），返回 null。不遮屏写胶囊：客户区该在的地方（expected）和窗口矩形
    /// （带 DWM 细边框，两边只差这一圈）。
    /// </summary>
    internal string? FrameReport()
    {
        WinRect window;
        WinRect client;
        if (_clearWindow is not null)
        {
            if (!GetWindowRect(Handle(_clearWindow), &window))
            {
                return "unreadable";
            }

            var rect = _clearRect;
            return $"clear work={_work.Left},{_work.Top},{_work.Right},{_work.Bottom} scale={Scale:0.##} width={_clearWidth:0.#} " +
                   $"expected={rect.X},{rect.Y},{rect.Right},{rect.Bottom} window={window.Left},{window.Top},{window.Right},{window.Bottom}";
        }

        var hwnd = Handle(_surface);
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, &window) || !GetClientRect(hwnd, &client))
        {
            return hwnd == IntPtr.Zero ? null : "unreadable";
        }

        var fits = window.Left == Bounds.Left && window.Top == Bounds.Top && window.Right == Bounds.Right && window.Bottom == Bounds.Bottom &&
                   client.Right == Bounds.Width && client.Bottom == Bounds.Height;
        return $"bounds={Bounds.Left},{Bounds.Top},{Bounds.Right},{Bounds.Bottom} scale={Scale:0.##} " +
               $"window={window.Left},{window.Top},{window.Right},{window.Bottom} client={client.Right}x{client.Bottom} fits={fits}";
    }

    /// <summary>
    /// 先隐身再露面，画上第一帧、再过 4 次合成且 ≥ 50 ms 才显形（最多藏 300 ms）：同轻提示 Reveal 的做法，不然一露面先白一块。
    /// activate：拿前台（全屏的前台窗口会把任务栏压下去）。closed：窗口已经被关了（关了就不再显形）。提醒的全屏底板也用它。
    /// </summary>
    internal static void RevealWhenDrawn(Window window, IntPtr hwnd, bool activate, Func<bool> closed, Action? revealed = null)
    {
        var cloak = 1;
        DwmSetWindowAttribute(hwnd, 13 /* DWMWA_CLOAK */, &cloak, sizeof(int));
        window.AppWindow.Show(activate);
        if (activate)
        {
            Foreground.Restore((HWND)hwnd);
        }

        RaiseTopmost(hwnd);
        var frames = 0;
        var started = Environment.TickCount64;
        Microsoft.UI.Dispatching.DispatcherQueueTimer? fallback = DispatcherQueueTimer(300);
        void Uncloak()
        {
            CompositionTarget.Rendering -= OnRendering;
            // 停了还要放手（同 WindowReveal.WhenDrawn）：不然窗口再也回收不了
            fallback?.Stop();
            fallback = null;
            if (closed())
            {
                return;
            }

            var visible = 0;
            DwmSetWindowAttribute(hwnd, 13, &visible, sizeof(int));
            try
            {
                revealed?.Invoke();
            }
            catch (Exception ex)
            {
                // 这里抛出去就是闪退，而状态屏正拦着键盘：最多少一段出场
                Log.Warn($"status.reveal-failed {ex.GetType().Name}");
            }
        }

        void OnRendering(object? sender, object args)
        {
            if (++frames >= 4 && Environment.TickCount64 - started >= 50)
            {
                Uncloak();
            }
        }

        CompositionTarget.Rendering += OnRendering;
        fallback.Tick += (_, _) => Uncloak();
        fallback.Start();
    }

    /// <summary>提到置顶那一层的最上面（不挪、不改大小、不激活）。</summary>
    private static void RaiseTopmost(IntPtr hwnd)
        => SetWindowPos(hwnd, new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE | NOMOVE | NOACTIVATE */);

    private static Microsoft.UI.Dispatching.DispatcherQueueTimer DispatcherQueueTimer(int milliseconds)
    {
        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = false;
        return timer;
    }

    /// <summary>
    /// 透出样式的压暗层：一扇黑底的分层弹出窗，整体不透明度 alpha（要淡进来的先给 0，之后归 WindowFade 管），盖满整块屏。建不出来抛异常。
    /// 提醒的全屏（ReminderScreen）也用它；关掉用 DestroyScrim。
    /// </summary>
    internal static IntPtr CreateScrim(PixelBounds bounds, byte alpha, Action<IntPtr>? beforeShow = null)
    {
        EnsureScrimClass();
        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        var hwnd = (IntPtr)Native.CreateWindowEx(
            ScrimExStyle, ScrimClass, "状态屏", WsPopup, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
            default, IntPtr.Zero, new HINSTANCE(module.Value), (void*)0).Value;
        if (hwnd == IntPtr.Zero)
        {
            throw new InvalidOperationException($"状态屏压暗层没建起来（{Marshal.GetLastWin32Error()}）");
        }

        SetLayeredWindowAttributes(hwnd, 0, alpha, 0x2 /* LWA_ALPHA */);
        beforeShow?.Invoke(hwnd);
        ShowWindow(hwnd, 4 /* SW_SHOWNOACTIVATE */);
        return hwnd;
    }

    private static void EnsureScrimClass()
    {
        if (_scrimRegistered)
        {
            return;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = ScrimProcPtr,
            hInstance = new HINSTANCE(module.Value),
            // 黑画刷整个进程只建这一个，不释放。
            hbrBackground = new Windows.Win32.Graphics.Gdi.HBRUSH(CreateSolidBrush(0x00000000)),
        };
        fixed (char* className = ScrimClass)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                throw new InvalidOperationException($"状态屏压暗层的窗口类没注册上（{Marshal.GetLastWin32Error()}）");
            }
        }

        _scrimRegistered = true;
    }

    internal static void DestroyScrim(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero)
        {
            DestroyWindow(hwnd);
        }
    }

    /// <summary>
    /// 这几扇（从最上面那扇往下写，没有的写 0）一起提到最上面：先提最上面的，下面的一扇扇排到它后面。不从下往上一扇扇提——压暗层先提上来的话，
    /// 底板、提示要被它盖住一帧，每秒黑着闪一下（2026-12-31 逐帧自检）。
    /// </summary>
    internal static void RaiseStack(params ReadOnlySpan<IntPtr> windows)
    {
        var above = new IntPtr(-1); // HWND_TOPMOST
        foreach (var hwnd in windows)
        {
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, above, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE | NOMOVE | NOACTIVATE */);
                above = hwnd;
            }
        }
    }

    internal static bool HighContrast()
    {
        try
        {
            return new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        }
        catch
        {
            return false;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT ScrimProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, int* value, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hwnd, WinRect* rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr hwnd, WinRect* rect);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(IntPtr hwnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    /// <summary>
    /// 画面从选状态的卡片长到整屏（R107，mac StatusScreenPanel.grow）：窗口一直是整屏大小，按 island 曲线每帧改窗口的可见区域
    /// （SetWindowRgn，圆角从卡片的 8 DIP 收到直角、不回弹，StatusScreenRules.GrowFrame）；告示的画面跟着缩放平移（content 的
    /// RenderTransform，横竖各缩各的），看起来就是卡片里那个缩小的画面长大。约 0.42 秒，UI 线程每帧算一次（CompositionTarget.Rendering）：
    /// 窗口的可见区域只能这么改，画面要和它对上同一帧。mac 是窗口先透明、只动内容图层——透明的 WinUI 窗在用户机器上是白的，所以裁窗口本身。
    /// 长到一半窗口被关了就停。
    /// </summary>
    private sealed class Growth
    {
        private readonly IntPtr _hwnd;
        private readonly FrameworkElement? _content;
        private readonly PixelRect _card;
        private readonly PixelRect _full;
        private readonly (int X, int Y) _origin;
        private readonly double _scale;
        private readonly Func<bool> _closed;
        private readonly CompositeTransform? _transform;
        private long _started;

        public Growth(IntPtr hwnd, FrameworkElement? content, PixelRect card, PixelBounds bounds, double scale, Func<bool> closed)
        {
            _hwnd = hwnd;
            _content = content;
            _card = card;
            _full = new PixelRect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            _scale = scale;
            _closed = closed;
            // 窗口区域按窗口左上角算（窗口没有系统边框，左上角就是这块屏的左上角；读不出来按屏幕算）
            WinRect window;
            _origin = GetWindowRect(hwnd, &window) ? (window.Left, window.Top) : (bounds.Left, bounds.Top);
            if (content is not null)
            {
                _transform = new CompositeTransform();
                content.RenderTransform = _transform;
            }

            Apply(0);
        }

        public void Start()
        {
            if (_started != 0)
            {
                return;
            }

            _started = System.Diagnostics.Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnRendering;
        }

        private void OnRendering(object? sender, object args)
        {
            var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(_started).TotalSeconds;
            if (_closed() || seconds >= StatusScreenRules.GrowSeconds)
            {
                CompositionTarget.Rendering -= OnRendering;
                Finish();
                return;
            }

            Apply(seconds);
        }

        private void Apply(double seconds)
        {
            var frame = StatusScreenRules.GrowFrame(_card, _full, seconds, StatusScreenRules.CardRadius * _scale);
            var left = (int)Math.Round(frame.X) - _origin.X;
            var top = (int)Math.Round(frame.Y) - _origin.Y;
            var diameter = (int)Math.Round(frame.Radius * 2);
            var region = CreateRoundRectRgn(
                left, top, left + (int)Math.Round(frame.Width) + 1, top + (int)Math.Round(frame.Height) + 1, diameter, diameter);
            // 设成了区域归系统管；没设成自己删
            if (region != IntPtr.Zero && SetWindowRgn(_hwnd, region, true) == 0)
            {
                DeleteObject(region);
            }

            if (_transform is not null)
            {
                _transform.ScaleX = frame.ScaleX;
                _transform.ScaleY = frame.ScaleY;
                _transform.TranslateX = (frame.X - _full.X) / _scale;
                _transform.TranslateY = (frame.Y - _full.Y) / _scale;
            }
        }

        private void Finish()
        {
            if (!_closed())
            {
                SetWindowRgn(_hwnd, IntPtr.Zero, true);
            }

            if (_content is not null)
            {
                _content.RenderTransform = null;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
