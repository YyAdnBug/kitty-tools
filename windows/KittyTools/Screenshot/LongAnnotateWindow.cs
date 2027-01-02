// 标注一张现成的图（PLAN-v9 S12，PLAN-v50 照 mac AnnotateOverlay.swift / ScrollCanvas.swift 改成一整块屏）：整块屏压暗，图按宽适配（最大 1:1）
// 摆在正中的框里、长的在框里滚，下面两段工具栏和样式托盘，和截图遮罩同一套钮、同一种颜色。长截图拼完按「标注」、截图历史「改标注」都开它。
// 这个文件管窗口、栏、菜单、缩放、键盘、出图和自检；画、鼠标、裁剪框、打字、样式、一键打码在 LongAnnotateWindow.Canvas.cs。
// 画面是 Win2D 的 CanvasVirtualControl，只画看得见的那几块；长图切成 4096 行一条的位图（上限 30000 行，整张一张纹理会撞
// 16384 的上限，PLAN-v8 H7），出图也一条条画、再拼起来编 PNG。标注的模型、画法、命中和手柄全用截图遮罩那一套
// （Annotation / AnnotationRenderer / AnnotationDocument），坐标是图的像素，所以缩放不影响画好的标注。
// 键：截图时的那一份（工具、拷贝、存储、另存为、识字、撤销、重做、裁剪，设置里改过的照改过的认）；Ctrl+0 适合宽度、Ctrl+1 实际大小、
// Ctrl+= / Ctrl+- 和 Ctrl+滚轮缩放（画面中间那一点不动）、按住空格拖动平移、Ctrl+D 复制一份、方向键挪选中的（Shift 10 倍）、Delete 删、Enter 拷贝；
// Esc 一层层退：吸管 → 选中 → 工具 → 关（同截图遮罩），改过的要 2 秒内再按一次（提示音 + 顶上一句 + 读屏）。期间点了图、改了东西、按了别的键
// 都要重新按两下。
// 裁剪只是记着一个框：随时能再拉开、Esc 退回，出图和回写历史时才裁（mac X17）。
// 出图时一键打码还在识字就先不出（号码不跟着图出去）；拷贝、存储按设置存成 JPG / 按 100% 存，缩放用截图时那块屏的（PLAN-v29 S5）；
// 拷贝、存储、「完成」先关窗再编图（mac emit），没出成的提示上给「拷贝」「继续标注」；回写截图历史的那一条：原图不动，标注和成品换新的；
// 打过码、裁过的原图也换掉。
// 和 mac 不一样的（PLAN-v50 §2）：很长的图按宽适配（mac 按高缩，长截图会缩成 240 宽的一条）；自动打码认整张（mac 只认看得见的那段）；
// 没选中时方向键滚动。
// ponytail: 条带位图看过的都留着（最多和长图一样大，约 170 MB 显存）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Graphics.DirectX;
using Windows.System;
using Windows.Win32;

namespace KittyTools;

internal sealed partial class LongAnnotateWindow
{
    private const int BandRows = 4096;

    /// <summary>改过的要在这么久（毫秒）里再按一次 Esc 才关。</summary>
    private const int EscapeAgainMs = 2000;

    private static LongAnnotateWindow? _instance;

    /// <summary>长图标注窗口开着（晾衣绳这时不出来，mac isCovered 算上标注遮罩；块 4 复查 A18）。</summary>
    internal static bool IsOpen => _instance is not null;

    private readonly Window _window;
    private readonly IntPtr _hwnd;
    private bool _closed;

    private readonly byte[] _bgra;
    private readonly int _width;
    private readonly int _height;

    /// <summary>截图那块屏的缩放：标注的粗细、字号按它换成像素，出图的 DPI 也用它。</summary>
    private readonly double _scale;

    /// <summary>原图编好的 PNG（没画标注、没裁时出图直接用）；打开时就知道的编号：截图历史里那一条、那张钉图（别的是 null）。</summary>
    private readonly byte[]? _png;
    private readonly string? _historyId;

    /// <summary>记好了的那一条（没记历史、没记成是 null）：刚拼好的长截图是边开窗边记的，回写标注、记存到哪都等它，不另记一条。</summary>
    private readonly Task<string?> _recorded;

    /// <summary>这一条（这张钉图）的原图出图时已经换成裁过的、打过码的：没出成又接着标，取消了裁剪、删了马赛克也要再换回来。</summary>
    private bool _cut;
    private bool _masked;
    private readonly FrozenScreen _source;

    /// <summary>打开时的标注：和它一样就是没改过。</summary>
    private readonly List<Annotation> _opened;

    /// <summary>图的框和这块屏的大小（DIP）；窗口那块屏的缩放（和 _scale 不一定一样）。</summary>
    private readonly RectD _box;
    private readonly double _screenWidth;
    private readonly double _screenHeight;
    private readonly double _display;

    private readonly Canvas _root;
    private readonly ScrollViewer _scroller;
    private readonly CursorHost _page;
    private CanvasVirtualControl? _view;
    private readonly Canvas _editorLayer;

    /// <summary>底下那一帧屏幕（打开前冻的，画在暗底里；第一次画成位图后放掉字节）。</summary>
    private CanvasControl? _backdrop;
    private readonly (int Width, int Height) _backdropSize;
    private byte[]? _backdropBgra;
    private CanvasBitmap? _backdropBitmap;

    private readonly StackPanel _bar;
    private readonly Border _leftBar;
    private readonly Border _rightBar;
    private readonly Border _toolChip;
    private AnnotationKind? _chipTool;
    private readonly Dictionary<AnnotationKind, Button> _toolButtons = new();
    private readonly Button _undoButton;
    private readonly Button _redoButton;
    private readonly Button _cropButton;
    private readonly Button _saveCaret;
    private readonly StackPanel _savePair;
    private readonly StyleTray _tray;
    private RectD _trayFrame;
    private HudMenu? _menu;

    /// <summary>缩放（1 = 截图时的大小）；null = 按宽适配。</summary>
    private double? _zoom;
    private long _escapeArmedAt;

    /// <summary>顶上的一句提示（ShowHint）和收起它的计时器。</summary>
    private readonly Border _hint;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _hintTimer;

    /// <summary>正在识字、钉图上标好的正在换：键盘鼠标都不接。</summary>
    private bool _busy;

    private LongAnnotateWindow(
        byte[] bgra, int width, int height, double scale, IEnumerable<Annotation> annotations, string? historyId, byte[]? png,
        bool fromHistory, Task<string?>? recorded)
    {
        MemoryProbe.Watch(this);
        _bgra = bgra;
        _width = width;
        _height = height;
        _scale = scale <= 0 ? 1 : scale;
        _historyId = historyId;
        _recorded = recorded ?? Task.FromResult(historyId);
        _uploads = !fromHistory;
        _png = png;
        _source = new FrozenScreen { Index = 0, Bounds = new PixelBounds(0, 0, width, height), Scale = _scale, Bgra = bgra };
        _document.Load(annotations);
        _opened = _document.Items.ToList();

        // 鼠标所在的那块屏整块盖住；图的框让开任务栏
        PInvoke.GetCursorPos(out var cursor);
        var display = Displays.AtPoint(cursor.X, cursor.Y);
        var bounds = Displays.MonitorBoundsAt(cursor.X, cursor.Y);
        _display = Math.Max(1, display.Scale);
        _screenWidth = bounds.Width / _display;
        _screenHeight = bounds.Height / _display;
        _box = SelectionChrome.ImageBox(
            width / _scale, height / _scale,
            new RectD(
                (display.Work.Left - bounds.Left) / _display, (display.Work.Top - bounds.Top) / _display,
                display.Work.Width / _display, display.Work.Height / _display));

        _window = new Window { Title = T("{0} 标注", Paths.ProductName) };
        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        _window.AppWindow.SetPresenter(presenter);
        // 不留系统画的那圈 3 像素浅色框（同状态屏、截图遮罩，issue #38）
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_window);
        Frameless.Apply(_hwnd);

        _view = new CanvasVirtualControl();
        _view.RegionsInvalidated += OnRegions;
        _view.PointerPressed += OnPressed;
        _view.PointerMoved += OnMoved;
        _view.PointerReleased += OnDragEnded;
        _view.PointerCaptureLost += OnDragEnded;
        _view.PointerWheelChanged += OnWheel;
        _editorLayer = new Canvas();
        _page = new CursorHost { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _page.Children.Add(_view);
        _page.Children.Add(_editorLayer);
        _scroller = new ScrollViewer
        {
            Content = _page,
            Width = _box.Width,
            Height = _box.Height,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            ZoomMode = ZoomMode.Disabled,
        };
        Canvas.SetLeft(_scroller, _box.X);
        Canvas.SetTop(_scroller, _box.Y);
        _scroller.Loaded += (_, _) => _scroller.Focus(FocusState.Programmatic);
        AutomationProperties.SetHelpText(_scroller, T("数字键 1 到 0 选标注工具，Delete 删除选中的，Ctrl+Z 撤销，Enter 拷贝"));

        // 左段：十一个工具（下面一块滑动的强调色底）｜ 撤销、重做
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var kind in AnnotationKinds.All)
        {
            var button = Tool(
                SelectionOverlayWindow.ToolGlyph(kind), T(AnnotationKinds.Title(kind)), ShotKeys.IdFor(kind), () => SelectTool(kind));
            _toolButtons[kind] = button;
            tools.Children.Add(button);
        }

        _toolChip = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Theme.Shot.Accent),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        var toolLayer = new Grid();
        toolLayer.Children.Add(_toolChip);
        toolLayer.Children.Add(tools);
        _undoButton = Tool(Glyphs.Undo, T("撤销"), "undo", () => Step(redo: false));
        _redoButton = Tool(Glyphs.Redo, T("重做"), "redo", () => Step(redo: true));
        var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        marks.Children.Add(toolLayer);
        marks.Children.Add(SelectionOverlayWindow.Separator());
        marks.Children.Add(_undoButton);
        marks.Children.Add(_redoButton);

        // 右段：裁剪、识字 ｜ 存储 ▾ ｜（从历史打开的多一颗「完成」）✕ ✓
        _cropButton = Tool(Glyphs.Crop, T("裁剪"), "crop", ToggleCropping);
        _saveCaret = SelectionOverlayWindow.ToolbarButton(
            Glyphs.ChevronDown, SelectionOverlayWindow.ShotTip(T("更多存储选项"), "saveAs"), T("更多存储选项"));
        _savePair = SelectionOverlayWindow.CaretPair(
            Tool(Glyphs.Save, T("存储"), "save", () => Save(saveAs: false)), _saveCaret, _ => ShowSaveMenu());
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        actions.Children.Add(_cropButton);
        actions.Children.Add(Tool(Glyphs.Ocr, T("识字并拷贝"), "recognize", () => _ = RecognizeAsync()));
        actions.Children.Add(SelectionOverlayWindow.Separator());
        actions.Children.Add(_savePair);
        actions.Children.Add(SelectionOverlayWindow.Separator());
        if (fromHistory && historyId is not null)
        {
            actions.Children.Add(Clicked(
                SelectionOverlayWindow.ToolbarButton(
                    Glyphs.SaveToHistory, IsPin(historyId) ? T("完成：标到钉图上，不出图") : T("完成：标注存回截图历史，不出图"), T("完成")),
                FinishToHistory));
        }

        actions.Children.Add(Clicked(SelectionOverlayWindow.ToolbarButton(Glyphs.Close, T("取消（Esc）"), T("取消")), Dismiss));
        var check = new FontIcon
        {
            Glyph = Glyphs.Check,
            FontSize = 16.8,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new SolidColorBrush(SelectionOverlayWindow.OnShotAccent),
        };
        var copy = Clicked(SelectionOverlayWindow.AccentCircleButton(check, T("拷贝（Enter）"), T("拷贝")), Copy);
        copy.Margin = new Thickness(2, 0, 0, 0);
        Motion.PressScale(copy, 0.90f, MotionCurves.FadeInSeconds);
        actions.Children.Add(copy);

        _leftBar = SelectionOverlayWindow.Capsule(marks);
        _rightBar = SelectionOverlayWindow.Capsule(actions, right: 5.5);
        _bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, RequestedTheme = ElementTheme.Dark };
        _bar.Children.Add(_leftBar);
        _bar.Children.Add(_rightBar);
        _bar.SizeChanged += (_, _) =>
        {
            PlaceBar();
            UpdateTray();
        };
        Canvas.SetZIndex(_bar, 10);
        _tray = new StyleTray(new StyleTray.Actions(Restyle, StepStyle, ShowFontMenu, Renumber, AutoRedact, BeginPicking, ShowStylePanel));
        Motion.FadeOnCollapse(_tray, 0.10);
        Canvas.SetZIndex(_tray, 11);
        // 提示盖在图、栏、菜单上面，不接鼠标；读屏另由 Announce 念
        _hint = HintBorder(SelectionChrome.HintWidthLimit(_screenWidth, display.Work.Width / _display));
        Motion.FadeOnCollapse(_hint, MotionCurves.FadeOutSeconds);
        _hintTimer = WindowRelease.CreateTimer(_window, () => _hint.Visibility = Visibility.Collapsed);
        _hintTimer.Interval = TimeSpan.FromMilliseconds(EscapeAgainMs);
        _hintTimer.IsRepeating = false;

        _root = new Canvas { RequestedTheme = ElementTheme.Dark, Background = new SolidColorBrush(Colors.Transparent) };
        _root.Children.Add(_scroller);
        _root.Children.Add(_bar);
        _root.Children.Add(_tray);
        _root.Children.Add(_hint);
        _root.PreviewKeyDown += OnPreviewKeyDown;
        _root.KeyDown += OnKeyDown;
        _root.KeyUp += OnKeyUp;
        _root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnRootPressed), handledEventsToo: true);
        _root.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) =>
        {
            if (e.GetCurrentPoint(_root).Properties.PointerUpdateKind == Microsoft.UI.Input.PointerUpdateKind.LeftButtonReleased)
            {
                _releasedAt = Environment.TickCount64;
            }
        }), handledEventsToo: true);

        // 暗底：打开前冻下来的整块屏（不用透明窗口：用户机器上是白的）。冻不下来就只剩 shell 的深灰
        _backdropBgra = ScreenCapture.CaptureRegion(new PixelBounds(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
        _backdropSize = (bounds.Width, bounds.Height);
        _backdrop = new CanvasControl { IsHitTestVisible = false };
        _backdrop.Draw += OnBackdropDraw;
        AutomationProperties.SetAccessibilityView(_backdrop, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var shell = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(ColorHelper.FromArgb(255, 24, 24, 24)),
        };
        shell.Children.Add(_backdrop);
        shell.Children.Add(_root);
        _window.Content = shell;
        WindowRelease.OnClosed(_window, Release);
        // Alt+F4 和 Esc 一样：有改动要再来一次才放弃，正在识字时不关
        _window.AppWindow.Closing += (_, args) =>
        {
            if (_closed)
            {
                return;
            }

            args.Cancel = true;
            if (!_busy)
            {
                _window.DispatcherQueue.TryEnqueue(Dismiss);
            }
        };
        WindowRelease.OnActivated(_window, state =>
        {
            if (state != WindowActivationState.Deactivated)
            {
                StayOnTop(true);
            }

            // 按着空格切走，松手的那一下收不到
            if (state == WindowActivationState.Deactivated && _spaceDown)
            {
                _spaceDown = false;
                UpdateCursor();
            }
        });

        // 摆两次：从缩放不同的屏挪过来时，第一次会被系统按那块屏的缩放改掉大小
        var place = new RectInt32(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        _window.AppWindow.MoveAndResize(place);
        SelectionOverlayWindow.DisableRoundCorners(_hwnd);
        _window.AppWindow.MoveAndResize(place);
        Fit();
        PlaceBar();
        // 栏从靠着图的那条边长出来（mac bar.grow）
        SelectionOverlayWindow.GrowFrom(_bar, 0.94f, 0.5, below: Canvas.GetTop(_bar) + 20 > _box.Bottom, away: 8, delayMs: 40);
        Changed();
    }

    /// <summary>栏上的一颗钮：悬停提示带键；点了先收开着的菜单。</summary>
    private Button Tool(string glyph, string name, string shotId, Action run)
        => Clicked(SelectionOverlayWindow.ToolbarButton(glyph, SelectionOverlayWindow.ShotTip(name, shotId), name), run);

    private Button Clicked(Button button, Action run)
    {
        button.Click += (_, _) =>
        {
            _menu?.Dismiss();
            run();
        };
        return button;
    }

    /// <summary>
    /// 开一扇标注。bgra / 宽高是没画标注的原图，annotations 是当初画的（图的像素坐标），historyId 是截图历史里那一条
    /// （出图时回写；没记历史时 null），png 是原图编好的（没画标注时直接用）。fromHistory：从截图历史打开改标注的（多一颗「完成」，
    /// PLAN-v29 S8；长截图拼完按「标注」的没有）。recorded：编号还没有、正往历史里记着的（刚拼好的长截图），出图时等它。
    /// 已经开着一扇（PLAN-v42 R220，mac 45c3232b E11）：改过的（画过标注、裁过、正打着字）不被顶掉，提到前面、说一声，交回 false；
    /// 没改过的照旧换掉。原来一律只把开着的那扇提到前面、新的一声不响地不开。打开时出错（已经说过「标注打不开」）交回 null。
    /// </summary>
    public static bool? Open(
        byte[] bgra, int width, int height, double scale, IEnumerable<Annotation> annotations, string? historyId, byte[]? png,
        bool fromHistory = false, Task<string?>? recorded = null)
    {
        if (_instance is { } open)
        {
            if (open.IsChanged)
            {
                open._window.Activate();
                NoticeHost.Show(T("先完成或放弃正在标的那张"), string.Empty, NoticeTone.Warning);
                return false;
            }

            open.Close();
            _instance = null;
        }

        try
        {
            var opened = new LongAnnotateWindow(bgra, width, height, scale, annotations, historyId, png, fromHistory, recorded);
            _instance = opened;
            // 先隐身、画上几帧再显形：整块屏的窗口一露面会先白一下
            StatusScreenPanel.RevealWhenDrawn(opened._window, opened._hwnd, activate: true, () => opened._closed);
            Log.Info($"screenshot.long-annotate {width}x{height}");
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.long-annotate-failed", ex);
            _instance = null;
            NoticeHost.Show(T("标注打不开"), T("可以先拷贝或钉出来看"), NoticeTone.Warning);
            return null;
        }

        return true;
    }

    /// <summary>改过没有：标注和打开时不一样（画了又撤掉的不算）、正打着字、裁着（E11；Esc 按两下才放弃也是这个口径）。</summary>
    private bool IsChanged => _textEditor is not null || _crop is not null || !_document.Items.SequenceEqual(_opened);

    /// <summary>开着一扇、而且改过：提到前面，交回 true（截图历史开别的那张之前问它，ScreenshotSession.RefusesEdit）。</summary>
    internal static bool FrontIfChanged()
    {
        if (_instance is not { IsChanged: true } open)
        {
            return false;
        }

        open._window.Activate();
        return true;
    }

    /// <summary>
    /// 要开别的窗口（对照原图改字、系统设置）之前：这扇盖满整屏、又压在所有窗口上面，不让开的话新开的在底下看不见。先不置顶，
    /// 点回来再置顶（mac 的标注遮罩没让，新窗口被它盖着）。
    /// </summary>
    internal static void StepBack() => _instance?.StayOnTop(false);

    private void StayOnTop(bool on)
    {
        if (_window.AppWindow.Presenter is OverlappedPresenter presenter && presenter.IsAlwaysOnTop != on)
        {
            presenter.IsAlwaysOnTop = on;
        }
    }

    /// <summary>截图功能关掉时收起（mac applyFeatures）。</summary>
    internal static void CloseIfOpen() => _instance?.Close();

    /// <summary>关掉：先藏再关，整块屏的窗口直接关会闪一帧。关过的不再关（另存为先收了窗口）。</summary>
    private void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        WindowReveal.HideNow(_window);
        _window.Close();
    }

    // ---- 摆放、缩放

    /// <summary>栏照截图遮罩的规则贴着图的框，不跟「工具栏位置」走（mac Q7：图在正中，栏也在正中）。</summary>
    private void PlaceBar()
    {
        _bar.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var (x, y, _) = SelectionChrome.Toolbar(_box, _bar.DesiredSize.Width, 40, 40, _screenWidth, _screenHeight);
        Canvas.SetLeft(_bar, x);
        Canvas.SetTop(_bar, y);
        _backdrop?.Invalidate();
    }

    /// <summary>按现在的缩放排图。</summary>
    private void Fit()
    {
        _unit = (_zoom ?? ZoomSteps.Fit(_width / _scale, _box.Width)) / _scale;
        if (_zoom is null && _height * _unit > _box.Height && _height * _unit < _box.Height + 1)
        {
            // 框的高取整少了不到 1：不为它出竖滚动条
            _unit = _box.Height / _height;
        }

        _page.Width = _width * _unit;
        _page.Height = _height * _unit;
        if (_view is { } view)
        {
            view.Width = _page.Width;
            view.Height = _page.Height;
        }

        if (_textEditor is { } editor)
        {
            editor.Unit = _unit;
        }

        _view?.Invalidate();
        _backdrop?.Invalidate();
    }

    /// <summary>换缩放（null = 适合宽度）：滚动框里 at 那一点底下的图不动，不给是画面正中（键盘）。</summary>
    private void SetZoom(double? zoom, Windows.Foundation.Point? at = null)
    {
        var (width, height) = (_scroller.ViewportWidth, _scroller.ViewportHeight);
        var fixedAt = at ?? new Windows.Foundation.Point(width / 2, height / 2);
        var x = (_scroller.HorizontalOffset + fixedAt.X - Math.Max(0, (width - _page.Width) / 2)) / _unit;
        var y = (_scroller.VerticalOffset + fixedAt.Y - Math.Max(0, (height - _page.Height) / 2)) / _unit;
        _zoom = zoom;
        Fit();
        _scroller.UpdateLayout();
        _scroller.ChangeView(
            Math.Max(0, x * _unit + Math.Max(0, (width - _page.Width) / 2) - fixedAt.X),
            Math.Max(0, y * _unit + Math.Max(0, (height - _page.Height) / 2) - fixedAt.Y), null, true);
        if (at is not null)
        {
            // 指针没动，它底下还是图上那一点
            _lastViewPoint = new Windows.Foundation.Point(x * _unit, y * _unit);
        }

        UpdateCursor();
    }

    private void Zoom(bool up) => SetZoom(ZoomSteps.Next(_unit * _scale, up));

    /// <summary>Ctrl+滚轮、触控板捏合（发的是一串小格，按比例走）：一格 1.25 倍，指针底下那一点不动（mac 捏合同样）。</summary>
    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        if (!SelectionOverlayWindow.IsDown(VirtualKey.Control))
        {
            return;
        }

        e.Handled = true;
        var delta = e.GetCurrentPoint(_view).Properties.MouseWheelDelta;
        SetZoom(
            Math.Clamp(_unit * _scale * Math.Pow(1.25, delta / 120.0), ZoomSteps.Smallest, ZoomSteps.Largest),
            e.GetCurrentPoint(_scroller).Position);
    }

    /// <summary>看得见的那块图（_root 的 DIP，对到整像素）：外面那道描边贴着它。</summary>
    private RectD Shown()
    {
        double Snap(double value) => Math.Round(value * _display) / _display;
        var width = Math.Min(_width * _unit, _box.Width);
        var height = Math.Min(_height * _unit, _box.Height);
        return RectD.FromLtrb(
            Snap(_box.MidX - width / 2), Snap(_box.MidY - height / 2), Snap(_box.MidX + width / 2), Snap(_box.MidY + height / 2));
    }

    /// <summary>样式托盘的影子：跟着托盘一起长出来、淡出去（数同截图遮罩的 GrowTray）。</summary>
    private readonly BarShade _trayShade = new(0.9, 6, new SpringSpec(0.32, 0.18), 0.10);

    /// <summary>暗底：冻下来的那一帧铺满，压 0.68 黑（增强对比度 0.82，mac HUD.scrim）；图外两道描边，栏、托盘、菜单各垫一块影子。</summary>
    private void OnBackdropDraw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        if (_backdropBitmap is null && _backdropBgra is { } bgra)
        {
            _backdropBitmap = CanvasBitmap.CreateFromBytes(
                sender, bgra, _backdropSize.Width, _backdropSize.Height, DirectXPixelFormat.B8G8R8A8UIntNormalized);
            _backdropBgra = null;
        }

        var ds = args.DrawingSession;
        var size = new Windows.Foundation.Rect(0, 0, sender.ActualWidth, sender.ActualHeight);
        if (_backdropBitmap is { } bitmap)
        {
            ds.DrawImage(bitmap, size);
        }

        ds.FillRectangle(size, Theme.Argb(Theme.IncreaseContrast ? (byte)209 : (byte)173, 0, 0, 0));
        var shown = Shown();
        ds.DrawRectangle(
            SelectionOverlayWindow.ToRect(SelectionOverlayWindow.Grown(shown, 2)), Theme.Argb(71, 0, 0, 0), 1);
        ds.DrawRectangle(
            SelectionOverlayWindow.ToRect(SelectionOverlayWindow.Grown(shown, 0.75)), Theme.Shot.Accent, 1.5f);
        foreach (var half in new[] { _leftBar, _rightBar })
        {
            if (half.ActualWidth > 0)
            {
                var at = half.TransformToVisual(_root).TransformPoint(default);
                Shade(new RectD(at.X, at.Y, half.ActualWidth, half.ActualHeight), 16);
            }
        }

        var tray = _tray.Visibility == Visibility.Visible;
        if (tray)
        {
            _trayShade.Rects.Clear();
            _trayShade.Rects.Add(_trayFrame);
        }

        var moving = _trayShade.Draw(ds, tray, 10);
        if (_menu is { } menu)
        {
            moving = Math.Max(moving, menu.Shade.Draw(ds, shown: true, 10));
        }

        if (moving > 0)
        {
            // 影子还在长、在淡：下一帧接着画
            _root.DispatcherQueue.TryEnqueue(() => _backdrop?.Invalidate());
        }

        void Shade(RectD rect, double radius) => SelectionOverlayWindow.DrawSoftShadow(ds, rect, radius, 9, 6, 0.35);
    }

    // ---- 栏、托盘、菜单

    /// <summary>画、删、撤销、换工具、改样式、裁剪之后都走它：栏、托盘、光标、读屏名跟上，重画；Esc 的上膛解除。</summary>
    private void Changed()
    {
        _escapeArmedAt = 0;
        _undoButton.IsEnabled = _document.CanUndo;
        _redoButton.IsEnabled = _document.CanRedo && _textEditor is null;
        SelectionOverlayWindow.Tint(_cropButton, _cropping);
        foreach (var (kind, button) in _toolButtons)
        {
            // 选着的那颗下面是强调色底：悬停不再出底，图标换成强调色上的颜色
            var on = kind == _tool;
            SelectionOverlayWindow.SetHovers(button, !on);
            var ink = new SolidColorBrush(on ? SelectionOverlayWindow.OnShotAccent : Theme.Shot.HudLabel);
            if (button.Content is FontIcon icon)
            {
                icon.Foreground = ink;
            }
            else if (button.Content is TextBlock text)
            {
                text.Foreground = ink;
            }
        }

        MoveChip();
        UpdateTray();
        UpdateCursor();
        var count = _document.Items.Count;
        AutomationProperties.SetName(
            _scroller,
            count > 0 ? T("截图，{0} × {1} 像素，{2} 条标注", _width, _height, count) : T("截图，{0} × {1} 像素", _width, _height));
        _view?.Invalidate();
        _backdrop?.Invalidate();
    }

    /// <summary>当前工具的底块：在工具间滑过去；从无到有在那个工具上从 0.6 倍长出来，收起缩回去淡掉（同截图遮罩）。</summary>
    private void MoveChip()
    {
        if (_chipTool == _tool)
        {
            return;
        }

        var previous = _chipTool;
        _chipTool = _tool;
        if (_tool is not { } tool)
        {
            SelectionOverlayWindow.ShrinkChip(_toolChip);
            return;
        }

        _toolChip.Visibility = Visibility.Visible;
        var x = Array.IndexOf(AnnotationKinds.All, tool) * 34.0;
        if (previous is null)
        {
            Motion.SlideTo(_toolChip, x, 0, MotionCurve.Instant);
            Motion.Grow(_toolChip, 0.6f);
        }
        else
        {
            Motion.SlideTo(_toolChip, x, 0);
        }
    }

    /// <summary>样式托盘：在栏外侧（栏在图下面往下叠，别的往上叠），正对着那个工具，夹在屏内 10。</summary>
    private void UpdateTray()
    {
        if (StyleOwner is not { } owner)
        {
            _tray.Visibility = Visibility.Collapsed;
            _backdrop?.Invalidate();
            return;
        }

        var wasShown = _tray.Visibility == Visibility.Visible;
        var (oldFrame, oldWidth) = (_trayFrame, _tray.ActualWidth);
        var rebuilt = _tray.Update(
            owner, ShownStyle,
            _textEditor is null && _document.Selected is { Kind: AnnotationKind.Counter } counter ? counter.Number : null);
        _tray.Visibility = Visibility.Visible;
        if (!wasShown)
        {
            Motion.Unfade(_tray);
        }

        var center = SelectionOverlayWindow.FrameOf(_root, _toolButtons[owner]).MidX;
        var size = _tray.PreferredSize;
        var top = Canvas.GetTop(_bar);
        var x = Math.Round(Math.Clamp(center - size.Width / 2, 10, Math.Max(10, _screenWidth - size.Width - 10)));
        var y = top + 40 > _box.Bottom ? top + 46 : top - 6 - size.Height;
        Canvas.SetLeft(_tray, x);
        Canvas.SetTop(_tray, y);
        _trayFrame = new RectD(x, y, size.Width, size.Height);
        _backdrop?.Invalidate();
        if (!wasShown)
        {
            var root = Math.Clamp((center - x) / size.Width, 0, 1);
            SelectionOverlayWindow.GrowFrom(_tray, 0.9f, root, below: y > top, away: 6, delayMs: 0);
            _trayShade.Grow(root, below: y > top);
        }
        else if (rebuilt)
        {
            // 影子跟着滑（同截图遮罩的样式托盘）：上一段没滑完又换工具，从眼下的位置接着走
            var (dx, dy, speed) = _trayShade.Slide(new RectD(oldFrame.X, oldFrame.Y, oldWidth, size.Height), _trayFrame);
            Motion.SlideFrom(_tray, dx, dy, MotionCurve.Settle, speed);
            Motion.WidthFrom(_tray, oldWidth, size.Width, MotionCurve.Settle);
        }
    }

    /// <summary>亮出一个菜单；同一个正开着就收起（再点一次那颗钮）。</summary>
    private void ToggleMenu(string label, IReadOnlyList<HudMenu.Entry> entries, RectD anchor, RectD owner)
    {
        var again = _menu?.Label == label;
        _menu?.Dismiss();
        if (again)
        {
            return;
        }

        _menu = new HudMenu(label, entries, () =>
        {
            _menu = null;
            _backdrop?.Invalidate();
        })
        {
            Owner = owner,
        };
        _menu.Show(_root, anchor, _screenWidth, _screenHeight);
        _backdrop?.Invalidate();
    }

    /// <summary>「存储 ▾」：存储到「文件夹名」/ 另存为…，键读截图时的键（同框选的那个菜单，REVIEW G5）。</summary>
    private void ShowSaveMenu() => ToggleMenu(
        T("存储选项"),
        new HudMenu.Entry[]
        {
            new(ScreenshotOutput.SaveTitle, () => Save(saveAs: false), SelectionOverlayWindow.KeyOf("save")),
            new(T("另存为…"), () => Save(saveAs: true), SelectionOverlayWindow.KeyOf("saveAs")),
        },
        SelectionOverlayWindow.FrameOf(_root, _savePair), SelectionOverlayWindow.FrameOf(_root, _saveCaret));

    /// <summary>「更多样式」：任意颜色、不透明度、粗细（StylePanel）；再点一下收起（同截图遮罩）。</summary>
    private void ShowStylePanel(FrameworkElement button)
    {
        var label = T("更多样式");
        var again = _menu?.Label == label;
        _menu?.Dismiss();
        if (again || StyleOwner is not { } owner)
        {
            return;
        }

        var at = SelectionOverlayWindow.FrameOf(_root, button);
        var panel = new StylePanel(owner, ShownStyle, ApplyStyle);
        _menu = new HudMenu(label, panel, 0, () =>
        {
            _menu = null;
            panel.Finish(); // 滑杆还拖着就被收掉了：当松手，照样记一步撤销
            _backdrop?.Invalidate();
        })
        {
            Owner = at,
        };
        _menu.Show(_root, at, _screenWidth, _screenHeight);
        _backdrop?.Invalidate();
    }

    /// <summary>点了托盘上的字号数字：常用的几档。</summary>
    private void ShowFontMenu(FrameworkElement number)
    {
        var at = SelectionOverlayWindow.FrameOf(_root, number);
        ToggleMenu(
            T("字号"), StyleTray.FontEntries(ShownStyle.FontSize, size => Restyle(style => style with { TextSize = size })), at, at);
    }

    /// <summary>
    /// 哪儿按下都先经过这里（已经处理过的也算）：开着菜单，点菜单和开它的那颗钮以外的地方先收菜单；打着字，点图和栏以外的暗底把字收下。
    /// 按在图上的归 OnPressed。
    /// </summary>
    private void OnRootPressed(object sender, PointerRoutedEventArgs e)
    {
        var at = e.GetCurrentPoint(_root).Position;
        var point = new PointD(at.X, at.Y);
        if (_menu is { } menu)
        {
            if (!menu.Frame.Contains(point) && !menu.Owner.Contains(point))
            {
                menu.Dismiss();
            }
        }
        else if (_textEditor is not null && !Shown().Contains(point) && !_trayFrame.Contains(point) &&
                 !SelectionOverlayWindow.FrameOf(_root, _bar).Contains(point))
        {
            CommitText();
        }
    }

    // ---- 键盘

    /// <summary>先于滚动框看键：菜单开着先收；空格是平移不是翻页；选着标注、裁着的时候方向键不滚动。</summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_menu is { } menu && !HotKeyRules.IsModifierKey((uint)e.Key))
        {
            menu.Dismiss();
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                return;
            }
        }

        if (_textEditor is not null || _busy)
        {
            return;
        }

        var plain = !SelectionOverlayWindow.IsDown(VirtualKey.Control) && !SelectionOverlayWindow.IsDown(VirtualKey.Menu);
        switch (e.Key)
        {
            case VirtualKey.Shift or VirtualKey.Menu:
                Retrace();
                break;
            case VirtualKey.Space when plain && FocusManager.GetFocusedElement(_root.XamlRoot) is not Button:
                e.Handled = true;
                if (!_spaceDown)
                {
                    _spaceDown = true;
                    UpdateCursor();
                }

                break;
            case VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down
                when plain && (_cropping || _document.Selected is not null):
                e.Handled = true;
                if (!_cropping)
                {
                    Nudge(
                        e.Key == VirtualKey.Left ? -1 : e.Key == VirtualKey.Right ? 1 : 0,
                        e.Key == VirtualKey.Up ? -1 : e.Key == VirtualKey.Down ? 1 : 0);
                }

                break;
        }
    }

    private void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Space && _spaceDown)
        {
            _spaceDown = false;
            UpdateCursor();
        }
        else if (e.Key is VirtualKey.Shift or VirtualKey.Menu)
        {
            Retrace();
        }
    }

    /// <summary>拖着标注时按下、松开 Shift / Alt：指针没动也立刻照新的约束算一遍。</summary>
    private void Retrace()
    {
        if (_drag is Drag.Draw or Drag.Move or Drag.Resize)
        {
            DragTo(ToImage(_lastViewPoint));
        }
    }

    /// <summary>上一次在这扇窗口里松开左键，按钮上松的也算（TickCount64；很久以前 = 还没有）。</summary>
    private long _releasedAt = long.MinValue / 2;

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_textEditor is not null || _busy)
        {
            return;
        }

        var control = SelectionOverlayWindow.IsDown(VirtualKey.Control);
        var shift = SelectionOverlayWindow.IsDown(VirtualKey.Shift);
        if (e.Key == VirtualKey.C && control && !shift && !SelectionOverlayWindow.IsDown(VirtualKey.Menu) &&
            SelectionOverlayWindow.IsStrayCopy(_releasedAt))
        {
            // 画完一笔，划词软件替用户发的 Ctrl+C：当真了就拷贝、关窗（mac isStrayCopy）
            e.Handled = true;
            return;
        }

        var modifiers = (control ? HotKeyModifiers.Control : 0) |
                        (SelectionOverlayWindow.IsDown(VirtualKey.Menu) ? HotKeyModifiers.Alt : 0) |
                        (shift ? HotKeyModifiers.Shift : 0);
        // 截图时的键（PLAN-v18 S3，和截图框选同一份）
        var shot = !ShotKeys.IsReserved(new ShotKeyBinding((uint)e.Key, modifiers)) &&
                   ShotKeys.Matching((uint)e.Key, modifiers, SettingsService.Current.ScreenshotKeys) is { Up: false } matched
            ? matched.Id
            : null;
        if (_cropping && !control && e.Key != VirtualKey.Tab)
        {
            // 裁着：Esc 退回，Enter、裁剪的键收下，别的键不做事（带 Ctrl 的缩放、撤销照常）
            if (e.Key == VirtualKey.Escape)
            {
                FinishCropping(apply: false);
            }
            else if (e.Key == VirtualKey.Enter || shot == "crop")
            {
                FinishCropping(apply: true);
            }

            e.Handled = true;
            return;
        }

        if (shot is not null)
        {
            switch (shot)
            {
                case var id when AnnotationKinds.Parse(id) is { } tool:
                    SelectTool(tool);
                    break;
                case "copy":
                    Copy();
                    break;
                case "save" or "saveAs":
                    Save(saveAs: shot == "saveAs");
                    break;
                case "recognize":
                    _ = RecognizeAsync();
                    break;
                case "undo" or "redo":
                    Step(redo: shot == "redo");
                    break;
                case "crop":
                    ToggleCropping();
                    break;
                default:
                    return;
            }

            _escapeArmedAt = 0;
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Number0 or VirtualKey.NumberPad0 when control:
                SetZoom(null);
                break;
            case VirtualKey.Number1 or VirtualKey.NumberPad1 when control:
                SetZoom(1);
                break;
            case (VirtualKey)187 or VirtualKey.Add when control: // VK_OEM_PLUS（= / + 那个键）
                Zoom(up: true);
                break;
            case (VirtualKey)189 or VirtualKey.Subtract when control: // VK_OEM_MINUS
                Zoom(up: false);
                break;
            case VirtualKey.Z when control && shift:
                // 重做的另一个键（固定）
                Step(redo: true);
                break;
            case VirtualKey.D when control:
                DuplicateSelected();
                break;
            case VirtualKey.Escape:
                Escape();
                break;
            case VirtualKey.Enter:
                Copy();
                break;
            case VirtualKey.Delete or VirtualKey.Back:
                DeleteSelected();
                break;
            default:
                return;
        }

        // 按了 Esc 以外的键（接住了的）：Esc 的上膛解除（PLAN-v29 S7）
        if (e.Key != VirtualKey.Escape)
        {
            _escapeArmedAt = 0;
        }

        e.Handled = true;
    }

    /// <summary>Esc 一层层退：吸管、选中、工具，再是关（同截图遮罩的 EscapeStack）。</summary>
    private void Escape()
    {
        if (_picking)
        {
            _picking = false;
            UpdateCursor();
        }
        else if (_document.SelectedId is not null)
        {
            _document.SelectedId = null;
            Changed();
        }
        else if (_tool is not null)
        {
            SelectTool(null);
        }
        else
        {
            Dismiss();
        }
    }

    /// <summary>
    /// 关（Esc 退到底、✕）：没改过一下就关；改过的第一下只响一声、顶上写「再按一次」，2 秒内再来一下才放弃（mac dismiss）；
    /// 期间有了变化（Changed、点了图、按了别的键）就要重新来两下（PLAN-v29 S7）。
    /// </summary>
    private void Dismiss()
    {
        var now = Environment.TickCount64;
        if (!IsChanged || (_escapeArmedAt != 0 && now - _escapeArmedAt <= EscapeAgainMs))
        {
            Close();
            return;
        }

        _escapeArmedAt = now;
        SystemSound.Beep();
        ShowHint(T("再按一次 Esc 放弃这些改动"));
    }

    private void Announce(string text) => SelectionOverlayWindow.Announce(_scroller, text);

    /// <summary>
    /// 顶上写一句 + 念给读屏（mac notice，位置、样子同截图遮罩的顶部提示）：离屏顶 64、横向居中，从下面 8 浮上来，2 秒后淡出
    /// （=「再按一次」等多久）。原来只响一声、念给读屏，看着屏幕的人不知道要再按一次。
    /// </summary>
    private void ShowHint(string text)
    {
        ((TextBlock)((Border)_hint.Child).Child).Text = text;
        _hint.Visibility = Visibility.Visible;
        _hint.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(_hint, Math.Round((_screenWidth - _hint.DesiredSize.Width) / 2));
        Canvas.SetTop(_hint, 64);
        Motion.Entrance(_hint, MotionCurve.Settle, rise: 8);
        _hintTimer.Stop();
        _hintTimer.Start();
        Announce(text);
    }

    /// <summary>提示的胶囊：和栏同一套深色材质、两圈描边，左右 14、上下 7；最宽 limit，再长就折行。</summary>
    private static Border HintBorder(double limit)
    {
        var hint = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
            BorderThickness = new Thickness(0.5),
            MaxWidth = limit,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = new Border
            {
                CornerRadius = new CornerRadius(15.5),
                Padding = new Thickness(13, 6, 13, 6),
                Background = SelectionOverlayWindow.HudMaterial(),
                BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
                BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
                Child = new TextBlock
                {
                    FontSize = 13,
                    Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
        AutomationProperties.SetAccessibilityView(hint, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        Canvas.SetZIndex(hint, 40);
        return hint;
    }

    /// <summary>撤销 / 重做：打着的字先收下；没有可撤的响一声。</summary>
    private void Step(bool redo)
    {
        if (_drag != Drag.None)
        {
            return;
        }

        CommitText();
        if (!(redo ? _document.Redo() : _document.Undo()))
        {
            SystemSound.Beep();
            return;
        }

        Changed();
    }

    // ---- 出图

    /// <summary>
    /// 出图的像素：收下裁剪框和打着的字，等一键打码做完，叠上标注、裁好。没画标注又没裁时就是原图那一份（不拷）。
    /// 一条条画（原图 + 标注）再拼起来。
    /// </summary>
    private async Task<(byte[] Bgra, int Width, int Height)> PixelsAsync()
    {
        FinishCropping(apply: true);
        CommitText();
        if (_redaction is { IsCompleted: false } redaction)
        {
            // 自动打码还在识字：等它落下再出图（A1），号码不跟着图出去
            await redaction;
        }

        var area = Area;
        if (_document.Items.Count == 0)
        {
            return (_crop is null ? _bgra : ImageCrop.Crop(_bgra, _width, _height, area), area.Width, area.Height);
        }

        var device = CanvasDevice.GetSharedDevice();
        var output = new byte[area.Width * area.Height * 4];
        for (var index = area.Top / BandRows; index * BandRows < area.Bottom; index++)
        {
            var bandTop = index * BandRows;
            using var band = Band(device, index, cache: false);
            var from = Math.Max(area.Top, bandTop);
            var to = Math.Min(area.Bottom, bandTop + (int)band.SizeInPixels.Height);
            using var target = new CanvasRenderTarget(device, area.Width, to - from, 96);
            using (var ds = target.CreateDrawingSession())
            {
                DrawBand(ds, band, bandTop, _document.Items, new PointD(area.Left, from), 1, _scale);
            }

            var pixels = target.GetPixelBytes();
            Buffer.BlockCopy(pixels, 0, output, (from - area.Top) * area.Width * 4, pixels.Length);
        }

        return (output, area.Width, area.Height);
    }

    /// <summary>拼成 PNG；没画标注、没裁、手里有编好的原图时直接用它。</summary>
    private async Task<byte[]?> ComposeAsync()
    {
        try
        {
            var (bgra, width, height) = await PixelsAsync();
            return ReferenceEquals(bgra, _bgra) && _png is not null ? _png : await ImageCodec.BgraToPngAsync(width, height, bgra);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.long-export-failed", ex);
            return null;
        }
    }

    /// <summary>识字、等钉图换上的时候：键盘鼠标不接，栏变淡（不写字，同 mac）。</summary>
    private void SetBusy(bool on)
    {
        _busy = on;
        _bar.IsHitTestVisible = _tray.IsHitTestVisible = !on;
        Motion.Fade(_bar, on ? 0.5f : 1f, MotionCurves.FadeInSeconds);
    }

    /// <summary>
    /// 一键打码还在识字：拷贝、存储、识字、「完成」先不出，响一声、顶上写一句（mac emit / finish）。PixelsAsync 里那句等着的是保险。
    /// 出过了（窗口已经关了，连点两下的第二下）、正在识字的也不出。
    /// </summary>
    private bool RefusesOutput()
    {
        if (_busy || _closed)
        {
            return true;
        }

        if (_redaction is not { IsCompleted: false })
        {
            return false;
        }

        SystemSound.Beep();
        ShowHint(T("正在打码，稍等再出图"));
        return true;
    }

    /// <summary>
    /// 拷贝、存储、「完成」共用的头一步（mac emit / finish）：收下裁剪框和打着的字，先关窗，再编图、回写——长图编一张要一两秒，不压在屏幕上
    /// 等。标的是钉图的先不关、等编好（调用方编完再叫一次 Close）：先关的话会看见钉图还是旧样子、过一下才换。这一段里不让出线程：
    /// 从截图历史打开的，窗口一关就去拖那一条，等得到打过码的这张（ShotHistory.WritesDone）。
    /// 交回正在编的图（没编成是 null）和回写的那一条（没记历史、没记成是 null）。
    /// </summary>
    private (Task<byte[]?> Composed, Task<string?> Kept) Leave()
    {
        FinishCropping(apply: true);
        CommitText();
        if (IsPin(_historyId) && !_closed)
        {
            SetBusy(true);
        }
        else
        {
            Close();
        }

        var composed = ComposeAsync();
        return (composed, WriteBackAsync(composed));
    }

    private void Copy()
    {
        if (!RefusesOutput())
        {
            _ = CopyAsync();
        }
    }

    /// <summary>编好、拷走。没拷成的那条提示上再点「拷贝」也走这里（窗口早关了，重编一遍）。</summary>
    private async Task CopyAsync()
    {
        var png = await Leave().Composed;
        Close();
        if (png is null)
        {
            OfferAgain(T("截图编码失败"), T("请重试"));
        }
        else if (await ScreenshotOutput.CopyPngAsync(png, Area.Width, Area.Height, scale: _scale))
        {
            AutoUpload(png);
        }
        else
        {
            // CopyPngAsync 说的是同一句，这里换成带两条出路的
            OfferAgain(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"));
        }
    }

    /// <summary>截完自动上传（PLAN-v51）：刚拼好的长截图在这里出图也算；从截图历史打开改的不传（mac !fromHistory）。</summary>
    private readonly bool _uploads;

    private void AutoUpload(byte[] png)
    {
        if (_uploads)
        {
            ShotUploader.Auto(png, _scale);
        }
    }

    /// <summary>标的是一张钉图（PLAN-v65，按 A 打开的）：编号带着钉图的头，回写到钉图上、不进历史。</summary>
    internal static bool IsPin(string? id) => id?.StartsWith(PinHost.EditPrefix, StringComparison.Ordinal) == true;

    /// <summary>
    /// 「完成」（PLAN-v29 S8）：标注存回截图历史那一条（或那张钉图），不拷贝、不存文件、不出角落卡，关掉窗口。做好了只念给读屏、
    /// 画面上不出提示（mac Island.announce）：窗口已经没了，从截图历史窗口那儿念；它没开着（晾衣绳、角落卡打开的）就赶在关窗之前念。
    /// 钉图换好以后自己念「已标到钉图上」。
    /// </summary>
    private async void FinishToHistory()
    {
        if (RefusesOutput())
        {
            return;
        }

        var says = !IsPin(_historyId);
        if (says && !ShotHistoryWindow.IsOpen)
        {
            Announce(T("已存回截图历史"));
        }

        var png = await Leave().Composed;
        Close();
        if (png is null)
        {
            OfferAgain(T("没能存回"), T("再试一次，或者先拷贝"), NoticeTone.Warning);
        }
        else if (says)
        {
            ShotHistoryWindow.Announce(T("已存回截图历史"));
        }
    }

    /// <summary>
    /// 识字并拷贝（REVIEW G5）：认现在这张（裁过的认裁过的，打过码的认不出来，同 mac），文字放进剪贴板、窗口留着接着标。
    /// 长的切段分开认、像代码的一行一行原样（OcrService.RecognizeAsync，PLAN-v64）。
    /// </summary>
    private async Task RecognizeAsync()
    {
        if (RefusesOutput())
        {
            return;
        }

        SetBusy(true);
        try
        {
            var (bgra, width, height) = await PixelsAsync();
            // 图里有二维码 / 条码就拷码的内容，不再识字（REVIEW R105，同 mac 长图标注的识字）；认码不用识字组件
            if (await OcrService.SayIfSlowAsync(OcrService.CopyBarcodesAsync(bgra, width, height)))
            {
                return;
            }

            if (!OcrService.HasEngine)
            {
                OcrService.ShowMissing();
                return;
            }

            var (text, lines) = await OcrService.SayIfSlowAsync(OcrService.RecognizeAsync(bgra, width, height, SettingsService.Current.OcrJoinLines));
            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            if (!OcrService.CopyText(text))
            {
                return;
            }

            Log.Info($"long-annotate.ocr-copied chars={text.Length}");
            // 长图编成 PNG 要一会儿：先说已复制，边说边编，点「对照着改」时再等它
            TextProofWindow.NotifyCopied(text, ImageCodec.BgraToPngAsync(width, height, bgra), width, height, lines);
        }
        catch (Exception ex)
        {
            Log.Error("long-annotate.ocr-failed", ex);
            OcrService.ShowFailed();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void Save(bool saveAs)
    {
        if (RefusesOutput())
        {
            return;
        }

        // 存盘框开在窗口原来盖着的那块屏上；窗口先收了，框不浮在压暗的屏幕上（mac emit）
        var (at, size) = (_window.AppWindow.Position, _window.AppWindow.Size);
        var (composed, kept) = Leave();
        var png = await composed;
        Close();
        if (png is null)
        {
            OfferAgain(T("截图编码失败"), T("请重试"));
            return;
        }

        ScreenshotOutput.SaveAsCancelled = false;
        // 文件名里的「App」：标注完是新编的图，来源记在原图上（ShotHistory.SourceFor 按图认）
        var app = _png is null ? null : ShotHistory.SourceFor(_png);
        var path = saveAs
            ? await ScreenshotOutput.SavePngAsAsync(new PixelBounds(at.X, at.Y, at.X + size.Width, at.Y + size.Height), png, _scale, app)
            : await ScreenshotOutput.QuickSavePngAsync(png, scale: _scale, app: app);
        if (path is not null)
        {
            AutoUpload(png);
            if (await kept is { } id)
            {
                ShotHistory.Instance?.MarkSaved(id, path);
            }
        }
        else if (saveAs && ScreenshotOutput.SaveAsCancelled && (_uploads || IsPin(_historyId)))
        {
            // 没写成的不走这里：图已经改放进剪贴板、说清了（SaveFailedAsync）
            await OfferAfterCancelAsync(png);
        }
    }

    /// <summary>
    /// 窗口收了才知道没出成（图没编成、剪贴板被别的程序占着）：标注都还在这里，提示上给「拷贝」（重编一遍）「继续标注」两条出路，
    /// 同「另存为」点了取消的那条（ScreenshotSession.SaveAsCancelledAsync）。
    /// </summary>
    private void OfferAgain(string title, string detail, NoticeTone tone = NoticeTone.Error)
        => NoticeHost.Show(title, detail, tone,
            new NoticeAction(T("拷贝"), () => _ = CopyAsync()), new NoticeAction(T("继续标注"), Reopen));

    /// <summary>「继续标注」：原图、打开时的标注、后来画的和裁剪框照原样再开一扇（算改过的，Esc 要按两下，也撤得回去）。</summary>
    private void Reopen()
    {
        // 这会儿又在标另一张、改过了：提到前面、说一声，这一张的两条出路留着
        if (FrontIfChanged())
        {
            OfferAgain(T("先完成或放弃正在标的那张"), string.Empty, NoticeTone.Warning);
            return;
        }

        if (Open(_bgra, _width, _height, _scale, _opened, _historyId, _png, fromHistory: !_uploads, _recorded) != true ||
            _instance is not { } next)
        {
            OfferAgain(T("标注打不开"), T("可以先拷贝或钉出来看"), NoticeTone.Warning);
            return;
        }

        next._document.Commit(_document.Items);
        next._crop = _crop;
        (next._cut, next._masked) = (_cut, _masked);
        next.Changed();
    }

    /// <summary>
    /// 刚拼好的长图、钉图上标的「另存为」点了取消（mac saveAsCancelled）：窗口早收了，提示上给拷贝、接着标两条出路；从截图历史打开的
    /// 不提示。接着标的是没打码的原图和全部标注，打码还能挪、能删；裁过的是裁好的那块。
    /// </summary>
    private async Task OfferAfterCancelAsync(byte[] png)
    {
        var area = Area;
        var original = _crop is null && _png is not null
            ? _png
            : await ImageCodec.BgraToPngAsync(
                area.Width, area.Height, _crop is null ? _bgra : ImageCrop.Crop(_bgra, _width, _height, area));
        await ScreenshotSession.SaveAsCancelledAsync(
            png, new(Task.FromResult(original), null, Marks(mosaics: true), area.Width, area.Height, _scale, default), _recorded);
    }

    /// <summary>
    /// 交出去的标注：挪到裁好的左上角；裁到外面去的不留——聚光灯除外，压暗的是框外面，框裁掉了也还在起作用；局部放大的镜片裁掉了、
    /// 放大的那一块还在时，圈也还画着，同样留下。
    /// </summary>
    private List<ShotAnnotationData> Marks(bool mosaics)
    {
        var area = Area;
        bool Reaches(RectD box) => box.X < area.Width && box.Right > 0 && box.Y < area.Height && box.Bottom > 0;
        return _document.Items
            .Where(item => mosaics || item.Kind != AnnotationKind.Mosaic)
            .Select(item => item.Offset(-area.Left, -area.Top))
            .Where(item => _crop is null || item.Kind is AnnotationKind.Spotlight or AnnotationKind.Magnifier || Reaches(item.Bounds(_scale)))
            .Select(item => ShotAnnotations.ToData(item, 0, 0))
            .ToList();
    }

    /// <summary>
    /// 回写截图历史的那一条：标注和成品换新的。打过码、裁过的原图也换掉：打过码的那几块烧进去、标注里不带马赛克
    /// （第四轮体检 E6），裁过的宽高跟着改、标注挪到新的左上角。标的是钉图时打码不烧进去、跟别的标注一起交回：钉图只在内存里，
    /// 再按 A 还能挪、能删（mac 同）。图还没编完就交过去：窗口一关就去拖这一条的，要等到打过码的这张。
    /// 还在记的先等它记好；交回那一条的编号，没记历史、没记成是 null。
    /// </summary>
    private async Task<string?> WriteBackAsync(Task<byte[]?> composed)
    {
        if (await _recorded is not { } id || ShotHistory.Instance is not { } history)
        {
            return null;
        }

        var area = Area;
        var cropped = _crop is not null;
        var burns = !IsPin(id);
        _cut |= cropped;
        // 打开时就带着马赛克的（「另存为」点了取消、接着标）：盘上的原图里已经烧着它
        _masked |= burns && _document.Items.Concat(_opened).Any(item => item.Kind == AnnotationKind.Mosaic);
        (int, int)? resized = _cut ? (area.Width, area.Height) : null;
        history.UpdateAnnotations(id, Marks(mosaics: !burns), composed, _cut || _masked ? OriginalAsync() : null, resized);
        return id;

        async Task<byte[]?> OriginalAsync()
        {
            // 成品编好了再拼这一份：几百 MB 的长图不同时摊三份；成品没编成的用不着
            if (await composed is null)
            {
                return null;
            }

            // 打在另拷的一份上：没出成的「继续标注」还要没打码的原图
            var bgra = cropped ? ImageCrop.Crop(_bgra, _width, _height, area) : (byte[])_bgra.Clone();
            if (burns)
            {
                AnnotationRenderer.BurnMosaics(_document.Items, _source, _scale, bgra, area.Width, area.Height, area.Left, area.Top);
            }

            return await ImageCodec.BgraToPngAsync(area.Width, area.Height, bgra);
        }
    }

    /// <summary>
    /// 自检（Debug 的 --long-annotate-probe=行数）：造一张条纹长图、带几条跨 4096 行接缝的标注打开，
    /// 开头、接缝、滚到底各拍一张窗口（WGC），再出一次图量耗时；不写剪贴板、不碰截图历史，拍完关掉。
    /// </summary>
    internal static async Task ProbeAsync(int rows, string directory)
    {
        const int width = 1200;
        var bgra = new byte[width * rows * 4];
        for (var y = 0; y < rows; y++)
        {
            var shade = (byte)(y / 64 % 2 == 0 ? 240 : 200);
            for (var x = 0; x < width; x++)
            {
                var offset = (y * width + x) * 4;
                bgra[offset] = shade;
                bgra[offset + 1] = (byte)(y * 255 / rows);
                bgra[offset + 2] = (byte)(x * 255 / width);
                bgra[offset + 3] = 255;
            }
        }

        var seam = Math.Min(BandRows, rows / 2);
        var items = new[]
        {
            Annotation.Drawn(AnnotationKind.Rectangle, new PointD(100, seam - 200), new PointD(500, seam + 200), false,
                AnnotationStyle.DefaultFor(AnnotationKind.Rectangle)),
            Annotation.Drawn(AnnotationKind.Highlighter, new PointD(600, seam - 150), new PointD(1100, seam + 150), false,
                AnnotationStyle.DefaultFor(AnnotationKind.Highlighter)),
            Annotation.Drawn(AnnotationKind.Mosaic, new PointD(100, seam - 100), new PointD(500, seam + 100), false,
                AnnotationStyle.DefaultFor(AnnotationKind.Mosaic)),
            // PLAN-v76-shot：放大的那一块跨着接缝、一半打了码（镜片里得接得上、打过码的还是码）
            Annotation.Drawn(AnnotationKind.Magnifier, new PointD(480, seam), new PointD(800, seam + 320), false,
                AnnotationStyle.DefaultFor(AnnotationKind.Magnifier)),
            AnnotationRenderer.Measured(
                new Annotation
                {
                    Kind = AnnotationKind.Text, Rect = new RectD(120, 120, 0, 0), Text = "原来的字",
                    Style = AnnotationStyle.DefaultFor(AnnotationKind.Text),
                },
                1),
        }.OfType<Annotation>().ToList();
        Directory.CreateDirectory(directory);
        Open(bgra, width, rows, 1, items, null, null);
        if (_instance is not { } window)
        {
            Log.Warn("long-annotate.probe not-open");
            return;
        }

        var hwnd = window._hwnd;
        await Task.Delay(1500);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-top.png"));
        window._scroller.ChangeView(null, seam * window._unit - 300, null, true);
        await Task.Delay(1200);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-seam.png"));
        window._scroller.ChangeView(null, window._scroller.ScrollableHeight, null, true);
        await Task.Delay(1200);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-bottom.png"));
        var started = System.Diagnostics.Stopwatch.StartNew();
        var png = await window.ComposeAsync();
        Log.Info($"long-annotate.probe rows={rows} export-ms={started.ElapsedMilliseconds} png={png?.Length ?? 0} bands={window._bands.Count}");
        if (png is not null)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, "long-annotate-export.png"), png);
        }

        // C1：缩放档位（实际大小、往下两档、回到适合宽度）、双击文字重新编辑、拖到窗口下边自动滚。
        window._scroller.ChangeView(null, 0, null, true);
        await Task.Delay(300);
        var fit = window._unit;
        window.SetZoom(1);
        await Task.Delay(500);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-zoom-100.png"));
        var actual = window._unit;
        window.Zoom(up: false);
        window.Zoom(up: false);
        await Task.Delay(300);
        var smaller = window._unit;
        window.SetZoom(null);
        Log.Info($"long-annotate.probe zoom fit={fit:F3} actual={actual:F3} twoDown={smaller:F3} back={window._unit:F3}");

        var text = window._document.Items.First(item => item.Kind == AnnotationKind.Text);
        window.ShowText(new PointD(text.Rect.X, text.Rect.Y), text);
        await Task.Delay(300);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-text-reedit.png"));
        window._textEditor!.Text = "改过的字";
        window.CommitText();
        var texts = window._document.Items.Where(item => item.Kind == AnnotationKind.Text).ToList();
        Log.Info($"long-annotate.probe reedit texts={texts.Count} same-id={texts[0].Id == text.Id} changed={texts[0].Text == "改过的字"} undo={window._document.CanUndo}");

        window._drag = Drag.Draw;
        window._start = new PointD(200, 300);
        window._draft = Annotation.Drawn(AnnotationKind.Rectangle, window._start, window._start, false, window._style);
        window._lastViewPoint = new Windows.Foundation.Point(400, window._scroller.ViewportHeight - 8);
        window.UpdateEdgeScroll(new Windows.Foundation.Point(400, window._scroller.ViewportHeight - 8));
        await Task.Delay(1000);
        var scrolled = window._scroller.VerticalOffset;
        var draftBottom = window._draft?.Rect.Bottom ?? 0;
        window.EndDrag();
        Log.Info($"long-annotate.probe edge-scroll offset={scrolled:F0} draftBottom={draftBottom:F0} items={window._document.Items.Count}");

        // PLAN-v20 A1：自动打码（号码画在第一条、两条相叠的那一截、最后一条里）、吸管、改编号、样式托盘和两个菜单。
        await window.ProbeStyleExtrasAsync(hwnd, directory);

        // 裁剪（F11）：裁掉头尾各 500 行、左右各 100 列；拉着、收下各拍一张，出图量尺寸，再点一次「裁剪」还能拉回来。
        window.ToggleCropping();
        window._crop = new RectD(100, 500, width - 200, rows - 1000);
        window.Changed();
        await Task.Delay(400);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-crop-drag.png"));
        window.FinishCropping(apply: true);
        await Task.Delay(800);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-cropped.png"));
        var croppedPng = await window.ComposeAsync();
        var area = window.Area;
        window.ToggleCropping();
        var kept = window._crop?.Width ?? 0;
        Log.Info($"long-annotate.probe cropped={area.Width}x{area.Height} png={croppedPng?.Length ?? 0} " +
                 $"original={window._width}x{window._height} reopened-width={kept:F0}");
        window.FinishCropping(apply: false);
        if (croppedPng is not null)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, "long-annotate-cropped-export.png"), croppedPng);
        }

        window.Close();
    }

    /// <summary>
    /// 自检（PLAN-v20 A1）：在长图上画三段号码（手机号、邮箱、身份证号；第二段压在第一、二条识字相叠的那一截上），点「自动」，
    /// 看盖了几块（每段一块、不重复）；吸管取一个已知颜色的点；放一个序号改编号；样式托盘（序号 / 文字 / 打码）、字号和存储菜单各截一张。
    /// </summary>
    private async Task ProbeStyleExtrasAsync(IntPtr hwnd, string directory)
    {
        var samples = new (int Row, string Text)[]
        {
            (300, "电话 138 0013 8000"),
            (Math.Min(3870, _height - 200), "邮箱 zhang.xm@example.com"),
            (Math.Max(_height - 1000, 400), "身份证 11010519491231002X"),
        };
        var device = CanvasDevice.GetSharedDevice();
        foreach (var (row, text) in samples)
        {
            using var target = new CanvasRenderTarget(device, 700, 64, 96);
            using (var ds = target.CreateDrawingSession())
            {
                ds.Clear(Colors.White);
                ds.DrawText(text, 12, 10, Colors.Black, new Microsoft.Graphics.Canvas.Text.CanvasTextFormat { FontSize = 30, FontFamily = "Segoe UI" });
            }

            var pixels = target.GetPixelBytes();
            for (var y = 0; y < 64 && row + y < _height; y++)
            {
                Buffer.BlockCopy(pixels, y * 700 * 4, _bgra, ((row + y) * _width + 40) * 4, 700 * 4);
            }
        }

        _bands.Clear();
        _view?.Invalidate();
        var before = _document.Items.Count(item => item.Kind == AnnotationKind.Mosaic);
        AutoRedact();
        if (_redaction is { } redaction)
        {
            await redaction;
        }

        var masks = _document.Items.Where(item => item.Kind == AnnotationKind.Mosaic).Skip(before).ToList();
        // 每段号码：拿一条 64 行的窄条单独识字得到号码的框（窄条不会被判成斜的），打码要把它整个盖住
        var hits = 0;
        foreach (var (row, _) in samples)
        {
            var strip = new byte[_width * 64 * 4];
            Buffer.BlockCopy(_bgra, row * _width * 4, strip, 0, strip.Length);
            var (_, seen) = await OcrService.RecognizeAsync(strip, _width, 64, joined: false);
            var boxes = Redaction.Boxes(seen).Select(box => box.Offset(0, row)).ToList();
            if (boxes.Count > 0 && boxes.All(box => masks.Any(mask =>
                    mask.Rect.X <= box.X && mask.Rect.Y <= box.Y && mask.Rect.Right >= box.Right && mask.Rect.Bottom >= box.Bottom)))
            {
                hits++;
            }
        }

        // 日志可记 Text：自检时自己那条提示的字（打了几处码）
        Log.Info($"long-annotate.probe auto-redact added={masks.Count} samples={samples.Length} covered={hits} " +
                 $"slices={OcrBands.Rows(_width, _height).Count}");
        var redacted = await ComposeAsync();
        if (redacted is not null)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, "long-annotate-redacted-export.png"), redacted);
        }

        _scroller.ChangeView(null, Math.Max(0, samples[1].Row * _unit - 200), null, true);
        await Task.Delay(800);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-auto-redact.png"));

        // 吸管：取长图上 (60, 10) 那一点（渐变底，颜色已知）
        SelectTool(AnnotationKind.Rectangle);
        var index = (10 * _width + 60) * 4;
        var expected = (_bgra[index + 2] << 16) | (_bgra[index + 1] << 8) | _bgra[index];
        _picking = true;
        PickColor(new PointD(60, 10));
        Log.Info($"long-annotate.probe eyedropper custom={_style.Custom:X6} expected={expected:X6} ok={_style.Custom == expected}");

        // 序号：放一个、选中、编号加二减一
        var counter = new Annotation
        {
            Kind = AnnotationKind.Counter, From = new PointD(600, 200), Number = 1,
            Style = AnnotationStyle.DefaultFor(AnnotationKind.Counter),
        };
        {
            _document.Commit(_document.Items.Append(counter));
            _document.SelectedId = counter.Id;
            Renumber(1);
            Renumber(1);
            Renumber(-1);
            var number = _document.Items.First(item => item.Id == counter.Id).Number;
            Log.Info($"long-annotate.probe renumber number={number} ok={number == 2}");
        }

        // 样式托盘：选中序号（多「编号」一组）、文字工具（A− 字号 A+）和它的字号菜单、打码工具（多「自动」），再是存储菜单
        Changed();
        _scroller.ChangeView(null, 0, null, true);
        await Task.Delay(400);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-style-counter.png"));
        SelectTool(AnnotationKind.Text);
        await Task.Delay(400);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-style-text.png"));
        ShowFontMenu(_tray);
        await Task.Delay(400);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-menu-font.png"));
        _menu?.Dismiss();
        SelectTool(AnnotationKind.Mosaic);
        await Task.Delay(400);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-style-mosaic.png"));
        ShowSaveMenu();
        await Task.Delay(400);
        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, "long-annotate-menu-save.png"));
        _menu?.Dismiss();
        SelectTool(null);
    }

    private void OnDragEnded(object sender, PointerRoutedEventArgs e) => EndDrag();

    private void Release()
    {
        _closed = true;
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }

        // 输入框跟着窗口拆掉时会失去焦点：别再收字
        _textEditor = null;
        _backdropBitmap?.Dispose();
        _backdropBitmap = null;
        _backdropBgra = null;
        foreach (var band in _bands.Values)
        {
            band.Dispose();
        }

        _bands.Clear();
        try
        {
            // 画布（Win2D）是 C++ 写的：它事件上挂的函数抓着这里、这里又拿着它，就成了认不出的环，关掉的窗口一扇都放不掉。
            // 挂的一个都不能落下，拿着的也要放手（Win2D 文档「Avoiding memory leaks」；只摘不放手实测照样漏）
            if (_backdrop is { } backdrop)
            {
                _backdrop = null;
                backdrop.Draw -= OnBackdropDraw;
                backdrop.RemoveFromVisualTree();
            }

            if (_view is { } view)
            {
                _view = null;
                view.RegionsInvalidated -= OnRegions;
                view.PointerPressed -= OnPressed;
                view.PointerMoved -= OnMoved;
                view.PointerReleased -= OnDragEnded;
                view.PointerCaptureLost -= OnDragEnded;
                view.PointerWheelChanged -= OnWheel;
                view.RemoveFromVisualTree();
            }
        }
        catch
        {
            // 已经拆了。
        }
    }
}
