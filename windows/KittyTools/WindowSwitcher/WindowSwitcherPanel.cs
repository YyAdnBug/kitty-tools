// 窗口切换器（插件，PLAN-v55；照 mac DockPreview/WindowSwitcherView.swift 和 DockPreviewView.swift 的 PreviewCard，f50c5fbe）的面板：
// 外壳同选状态的面板（亚克力、DWM 圆角阴影、置顶、不进 Alt+Tab），出在选的那块屏的正中。只管画、把鼠标和键盘交出去；列哪些、选哪张、
// 切过去、关掉都归宿主（WindowSwitcherHost），换一批、挪了位置都整份重画一遍（Render），只换选中走 Select。
// - 每一格在哪由 Core SwitcherLayout.Arrange 算好，用 Canvas 摆：活缩略图是盖在面板上面的一扇扇小窗（LiveThumbnail），位置要和格子对得上。
// - 缩略图盖着 XAML，所以角标、悬停的 ✕ − 最大化由 SwitcherLayer 画在更上面；那三颗钮本身是放在同一个位置的真按钮（被盖着看不见），
//   鼠标穿过两层小窗落到它们身上，点、提示、读屏都归它们。
// - 悬停、滚轮、中键在整块面板上按位置算是哪一格；鼠标真的挪过才算（面板出来时停在哪、格子换了位置都不算）。
// - 选中的底每格自己一块，换选中时按 snap 淡入淡出，不滑动（mac 也是每格自己一块底换颜色）；按住连发、关了动画效果时当场换。
// - 入场整扇一起淡入（mac 所有面板都只淡入）：面板连底板走 PanelStandIn.FadeIn，缩略图、角标那些小窗同一段时间里自己调透明度。悬停的三颗钮自己淡入淡出。
// - 用户关掉（Esc、点外面）时替身淡掉（PanelStandIn）；切过去当场没。
// - 换了一批（关掉一扇、搜索、清掉搜索、换成全部窗口）：对着原来的中心换大小（settle，mac panel.move(animated:)）。每一步先挪窗口、再把盖在上面的
//   小窗挪过去；横着的位置一直不变（内容居中，窗口两边一起收放），只有竖着的跟着顶边走。小窗不归面板裁，还没长到它们那儿时自己裁：
//   活缩略图只露框里的那部分，角标整个进了框才露。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

/// <summary>
/// 要画的一整份（宿主排好了给）。Entries 是列出来的全部，排不下的在 Plan 里没有框（不画、也选不到）；Counts：合成一格的那几格各有几扇；
/// Selected：选中第几张，没有是 −1。
/// </summary>
internal sealed record SwitcherScene(
    IReadOnlyList<SwitcherEntry> Entries, SwitcherPlan Plan, SwitcherArrangement Arrangement, SwitcherOptions Options,
    IReadOnlyDictionary<string, int> Counts, int Selected, bool Searching)
{
    public SwitcherEntry? SelectedEntry => Selected >= 0 && Selected < Entries.Count ? Entries[Selected] : null;
}

internal sealed partial class WindowSwitcherPanel : Window
{
    /// <summary>顶上那一行、图标样式底下那一行的字占多高。</summary>
    private const double LineHeight = 20;

    private const double SearchHeight = SwitcherLayout.Header - 4;
    private const double HeaderIcon = 16;
    private const double TitleIcon = 14;
    private const double PlaceholderIcon = 32;

    /// <summary>角标和圆钮离缩略图的边多远。</summary>
    private const double Inset = 4;

    private const double BadgeHeight = 16;
    private const double ToolSide = 22;
    private const double ToolGap = 4;

    /// <summary>图标样式的小角标：多大、离格子的边多远。</summary>
    private const double MarkSide = 18;

    private const double MarkInset = 3;

    /// <summary>图窄于这么宽时放不下第三颗钮（最大化）；mac 按卡片的框算，框里的图更窄时会伸出去，这里按图算。</summary>
    private const double FullScreenMinWidth = 90;

    private readonly UserControl _keys;
    private readonly Canvas _canvas;

    /// <summary>格子那一层，每次 Render 整个换掉。</summary>
    private readonly Canvas _board;

    private readonly Grid _header;
    private readonly Image _headerIcon;
    private readonly TextBlock _headerName;
    private readonly Border _searchBox;
    private readonly FontIcon _searchIcon;
    private readonly TextBox _search;
    private readonly TextBlock _empty;
    private readonly TextBlock _footer;

    /// <summary>排不下时最底下「还有 N 扇没列出来」（mac HiddenNote）。</summary>
    private readonly TextBlock _note;
    private readonly StackPanel _tools;
    private readonly Button[] _toolButtons;
    private readonly IntPtr _handle;

    private readonly List<Border> _highlights = new();
    private readonly List<Button> _cells = new();

    /// <summary>缩略图样式：每张图在面板里的哪（DIP）、盖什么角标。别的样式空着。</summary>
    private readonly List<(nint Id, RectD Box, string? State)> _pictures = new();

    private readonly Dictionary<nint, LiveThumbnail> _thumbnails = new();
    private readonly List<SwitcherLayer> _badges = new();
    private SwitcherLayer? _toolLayer;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _fade;

    /// <summary>三颗钮正在淡的那一段，和淡到了哪（0 看不见，1 全露出来）。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _toolFade;
    private double _toolLevel;

    /// <summary>三颗钮上一次画在第几张上；挪到另一张时，原来那三颗留在原处接着淡掉的那一层。</summary>
    private int _toolCell = -1;
    private SwitcherLayer? _toolGhost;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _ghostFade;

    /// <summary>按着的那颗钮缩到了哪（1 原大，0.97 按到底），和正在走的那一段。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _toolPress;
    private readonly double[] _toolScale = { 1, 1, 1 };

    /// <summary>面板换大小的那根弹簧（0 是从多大来的，1 是要到多大），和那两头（像素）。</summary>
    private readonly FrameSpring _sizing;
    private SizeInt32 _sizeFrom;
    private SizeInt32 _sizeTo;

    private SwitcherScene? _scene;
    private double _scale = 1;
    private int _centerX;
    private int _centerY;
    private int _selected = -1;
    private int _hovered = -1;
    private int _wheel;

    /// <summary>拖着东西停在第几张上（−1 没有），和停够了切过去的那个计时。</summary>
    private int _dragged = -1;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _spring;
    private int _generation;
    private nint _announced;
    private System.Drawing.Point _mouse;
    private bool _open;
    private bool _revealed;

    /// <summary>面板淡入到了哪（0 刚露面，1 淡完了）。</summary>
    private double _level;
    private bool _searching;
    private bool _composing;

    public WindowSwitcherPanel()
    {
        MemoryProbe.Watch(this);
        Title = T("{0} 窗口切换器", Paths.ProductName);
        _sizing = new FrameSpring(share =>
        {
            PutWindow(
                (int)Math.Round(_sizeFrom.Width + ((_sizeTo.Width - _sizeFrom.Width) * share)),
                (int)Math.Round(_sizeFrom.Height + ((_sizeTo.Height - _sizeFrom.Height) * share)));
            Overlay(moving: true);
        });
        _board = new Canvas();

        _headerIcon = new Image { Width = HeaderIcon, Height = HeaderIcon, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAccessibilityView(_headerIcon, AccessibilityView.Raw);
        _headerName = Line(14);
        _headerName.FontWeight = FontWeights.SemiBold;
        var app = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        app.Children.Add(_headerIcon);
        app.Children.Add(_headerName);
        _header = new Grid { Height = LineHeight };
        _header.Children.Add(app);

        _search = new TextBox
        {
            FontSize = 14,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0, 1, 0, 1),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            PlaceholderText = T("搜索窗口和程序"),
        };
        SearchLine.MakePlain(_search);
        AutomationProperties.SetName(_search, T("搜索窗口"));
        _search.TextChanged += (_, _) =>
        {
            if (_searching)
            {
                QueryChanged?.Invoke(_search.Text);
            }
        };
        _search.TextCompositionStarted += (_, _) => _composing = true;
        _search.TextCompositionEnded += (_, _) => _composing = false;
        var searchLine = new Grid { ColumnSpacing = 6 };
        searchLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _searchIcon = new FontIcon { Glyph = Glyphs.Search, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        searchLine.Children.Add(_searchIcon);
        Grid.SetColumn(_search, 1);
        searchLine.Children.Add(_search);
        _searchBox = new Border
        {
            Child = searchLine,
            Height = SearchHeight,
            Padding = new Thickness(8, 0, 8, 0),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Visibility = Visibility.Collapsed,
        };

        _empty = Line(13);
        _empty.Text = T("没有对上的窗口");
        _empty.TextAlignment = TextAlignment.Center;
        _footer = Line(13);
        _footer.TextAlignment = TextAlignment.Center;
        // 选中那扇的标题每格自己有名字，底下这一行读屏不再读一遍（同 mac）
        AutomationProperties.SetAccessibilityView(_footer, AccessibilityView.Raw);
        _note = Line(12);
        _note.TextAlignment = TextAlignment.Center;

        _toolButtons = new[]
        {
            Tool(T("关闭窗口"), index => CloseAsked?.Invoke(index)),
            Tool(T("最小化窗口"), index => MinimizeAsked?.Invoke(index)),
            Tool(T("最大化或还原"), index => FullScreenAsked?.Invoke(index)),
        };
        _tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = ToolGap, Visibility = Visibility.Collapsed };
        foreach (var button in _toolButtons)
        {
            _tools.Children.Add(button);
        }

        // 透明的底：空的地方也收得到鼠标
        _canvas = new Canvas
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), HorizontalAlignment = HorizontalAlignment.Center,
        };
        foreach (var part in new FrameworkElement[] { _board, _header, _searchBox, _empty, _footer, _note, _tools })
        {
            _canvas.Children.Add(part);
        }

        _canvas.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnPointerMoved), handledEventsToo: true);
        _canvas.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnPointerReleased), handledEventsToo: true);
        _canvas.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnWheel), handledEventsToo: true);
        _canvas.PointerExited += (_, _) =>
        {
            _hovered = -1;
            ShowTools();
        };
        _canvas.AllowDrop = true;
        _canvas.DragOver += OnDragOver;
        _canvas.DragLeave += (_, _) => EndDrag();
        _canvas.Drop += (_, e) =>
        {
            // 直接放在卡片上也只是切过去，东西不动
            e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            SpringOpen();
        };

        _keys = new UserControl { Content = _canvas, IsTabStop = true, UseSystemFocusVisuals = false, RequestedTheme = Theme.ElementTheme };
        AutomationProperties.SetName(_keys, T("窗口切换器"));
        // PreviewKeyDown：焦点在搜索框里时也先到这里
        _keys.PreviewKeyDown += OnPreviewKeyDown;
        Content = _keys;
        SystemBackdrop = new AcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            // Alt+F4 不真关，当成点了外面
            args.Cancel = true;
            Dismissed?.Invoke();
        };
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        // 图标样式只有一格时比系统给顶层窗口的最小宽（约 136 像素）还窄：放开，不然右边空一截（同 ScreenshotCard）
        NoteDeckTiny.Allow(_handle, frameless: false);
        WindowRelease.OnActivated(this, state =>
        {
            if (state == WindowActivationState.Deactivated && _open)
            {
                Dismissed?.Invoke();
            }
        });
        WindowRelease.OnClosed(this, () =>
        {
            // 淡入淡出的计时每次新建一个，留着最后那个就放不掉这扇窗
            _fade?.Stop();
            _toolFade?.Stop();
            _ghostFade?.Stop();
            _toolPress?.Stop();
            _sizing.Stop();
            (_fade, _toolFade, _ghostFade, _toolPress) = (null, null, null, null);
        });
    }

    // ---- 交给宿主的

    public event Action<int>? Opened;

    /// <summary>鼠标挪到了这一格上。</summary>
    public event Action<int>? Hovered;

    public event Action<int>? CloseAsked;

    public event Action<int>? MinimizeAsked;

    public event Action<int>? FullScreenAsked;

    /// <summary>滚轮一格：往下是 1，往上是 −1。</summary>
    public event Action<int>? Scrolled;

    public event Action<string>? QueryChanged;

    /// <summary>面板真的露出来了。</summary>
    public event Action? Revealed;

    /// <summary>点了面板外面，或者别的窗口到了前台。</summary>
    public event Action? Dismissed;

    /// <summary>按下一个键（键码、按着的修饰键、是不是按住连着来的）：给 true 就吃掉，false 留给搜索框。</summary>
    public Func<uint, HotKeyModifiers, bool, bool>? KeyPressed { get; set; }

    public IntPtr Handle => _handle;

    // ---- 开、收

    /// <summary>出在这块屏工作区的正中：画好了才露面，整块一起淡入。</summary>
    public void Open(WorkArea work, double scale, SwitcherScene scene)
    {
        IdleReclaimer.Cancel();
        _open = true;
        _revealed = false;
        _level = 0;
        _hovered = -1;
        _wheel = 0;
        _announced = 0;
        _composing = false;
        var generation = ++_generation;
        _scale = scale;
        _centerX = (work.Left + work.Right) / 2;
        _centerY = (work.Top + work.Bottom) / 2;
        PInvoke.GetCursorPos(out _mouse);
        _keys.RequestedTheme = Theme.ElementTheme;
        ApplyBrushes();
        Render(scene);
        _keys.UpdateLayout();
        WindowReveal.WhenDrawn(this, TakeKeyboard, () =>
        {
            if (generation != _generation || !_open)
            {
                // 上一次还没露面就收起了，这一下是它的：这一次也还没画好的话接着藏
                if (_open && !_revealed)
                {
                    WindowReveal.SetCloaked((HWND)_handle, true);
                }

                return;
            }

            _revealed = true;
            Overlay();
            FadeIn();
            Announce();
            Revealed?.Invoke();
        }, fades: true);
    }

    /// <summary>常驻的这几样每次打开重取颜色：收着的时候可能换过深浅色、高对比度（格子每次重画，不用管）。</summary>
    private void ApplyBrushes()
    {
        _headerName.Foreground = Theme.PrimaryText();
        _searchIcon.Foreground = _empty.Foreground = _footer.Foreground = _note.Foreground = Theme.SecondaryText();
        _searchBox.Background = ControlFill();
    }

    /// <summary>
    /// 从屏幕上没了，但窗口还在、还占着前台：宿主接着把前台交给要去的窗口，再调 Finish——先隐藏的话，系统会把前台闪给别的窗口。
    /// fades：用户关掉的，原地盖一张替身淡掉。
    /// </summary>
    public void Vanish(bool fades)
    {
        if (fades && _revealed)
        {
            PanelStandIn.Cover(this);
        }

        _open = false;
        _revealed = false;
        _level = 0;
        _hovered = -1;
        EndDrag();
        _fade?.Stop();
        _toolFade?.Stop();
        _ghostFade?.Stop();
        _toolPress?.Stop();
        _sizing.Stop();
        Array.Fill(_toolScale, 1);
        _toolLevel = 0;
        // 正按着一颗钮时收起：它松开的那一下（IsPressed 变了）不能再画一遍
        _tools.Visibility = Visibility.Collapsed;
        WindowReveal.SetCloaked((HWND)_handle, true);
        foreach (var thumbnail in _thumbnails.Values)
        {
            thumbnail.Dispose();
        }

        _thumbnails.Clear();
        foreach (var badge in _badges)
        {
            badge.Dispose();
        }

        _badges.Clear();
        _toolLayer?.Dispose();
        _toolGhost?.Dispose();
        (_toolLayer, _toolGhost, _toolCell) = (null, null, -1);
    }

    public void Finish()
    {
        AppWindow.Hide();
        _board.Children.Clear();
        _highlights.Clear();
        _cells.Clear();
        _pictures.Clear();
        _scene = null;
        IdleReclaimer.Schedule();
    }

    /// <summary>拿到前台和键盘（打开时；关掉、退出别的窗口把前台抢走以后）。</summary>
    public void TakeKeyboard()
    {
        Activate();
        Foreground.Restore((HWND)_handle);
        DispatcherQueue.TryEnqueue(TakeFocus);
    }

    private void TakeFocus() => (_searching ? (Control)_search : _keys).Focus(FocusState.Programmatic);

    // ---- 画

    /// <summary>整份重画：换了一批、挪了位置、哪张换了样子都走这里。面板对着原来的中心换大小。</summary>
    public void Render(SwitcherScene scene)
    {
        _scene = scene;
        var look = scene.Options.Look;
        var width = scene.Arrangement.Width;
        var inner = width - (SwitcherLayout.Padding * 2);
        KeepThumbnails(scene);
        // 换了一批，拖着停的那一格可能已经是别的窗口了：挪一下再重新算
        EndDrag();

        _board.Children.Clear();
        _highlights.Clear();
        _cells.Clear();
        _pictures.Clear();
        for (var index = 0; index < scene.Arrangement.Cells.Count; index++)
        {
            var cell = scene.Arrangement.Cells[index];
            var entry = scene.Entries[index];
            var count = scene.Counts.GetValueOrDefault(entry.App);
            var content = look switch
            {
                SwitcherLook.Icons => IconCell(entry, cell.Width - (SwitcherLayout.IconPadding * 2), count),
                SwitcherLook.Titles => TitleRow(entry, scene.Options.Size),
                _ => Card(entry, cell, scene.Plan.Thumbs[index]),
            };
            var highlight = Highlight(index == scene.Selected);
            _highlights.Add(highlight);
            var box = new Grid { Width = cell.Width, Height = cell.Height };
            box.Children.Add(highlight);
            var button = Press(content, entry, index);
            _cells.Add(button);
            box.Children.Add(button);
            Put(box, cell.X, cell.Y);
            _board.Children.Add(box);
        }

        _selected = scene.Selected;
        SwitchSearching(scene.Searching);
        _header.Visibility = look != SwitcherLook.Titles && !scene.Searching ? Visibility.Visible : Visibility.Collapsed;
        _header.Width = inner;
        _headerName.MaxWidth = Math.Max(inner - HeaderIcon - 6, 0);
        Put(_header, SwitcherLayout.Padding, SwitcherLayout.Padding);
        _searchBox.Width = inner;
        Put(_searchBox, SwitcherLayout.Padding, SwitcherLayout.Padding);
        _empty.Visibility = scene.Arrangement.Cells.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Width = inner;
        // 没有格子时说明就在顶上那一行下面，28 高里居中
        Put(_empty, SwitcherLayout.Padding, SwitcherLayout.Padding + SwitcherLayout.Header + ((SwitcherLayout.EmptyHeight - LineHeight) / 2));
        _footer.Visibility = look == SwitcherLook.Icons ? Visibility.Visible : Visibility.Collapsed;
        _footer.Width = inner;
        Put(_footer, SwitcherLayout.Padding, scene.Arrangement.Height - SwitcherLayout.Padding - LineHeight);
        // 缩略图、标题列表在最底下；图标样式在写选中那扇标题的那一行上面（同 mac）
        _note.Visibility = scene.Plan.Hidden > 0 ? Visibility.Visible : Visibility.Collapsed;
        _note.Text = T("还有 {0} 扇没列出来", scene.Plan.Hidden);
        _note.Width = inner;
        var noteTop = scene.Arrangement.Height - SwitcherLayout.Padding - SwitcherLayout.NoteHeight -
                      (look == SwitcherLook.Icons ? SwitcherLayout.IconFooter : 0);
        Put(_note, SwitcherLayout.Padding, noteTop + ((SwitcherLayout.NoteHeight - SwitcherLayout.TitleHeight) / 2));
        Describe();

        Place(width, scene.Arrangement.Height);
        if (_revealed)
        {
            // 格子换了位置：原处正在淡掉的那三颗下面已经不是那一张了
            _ghostFade?.Stop();
            _toolGhost?.Hide();
            if (_hovered >= 0)
            {
                // 鼠标没动，格子从它下面挪走了：钮跟到现在停着的那张上，接着点还能接着关
                _hovered = CellUnderMouse();
            }

            Overlay();
            Announce();
        }
    }

    /// <summary>只换选中的那张：底按 snap 淡入淡出（instant：按住方向键连发时当场到位），顶上、底下的字跟着换。</summary>
    public void Select(int index, bool instant)
    {
        if (_scene is not { } scene || index == _selected)
        {
            return;
        }

        // snap：关了动画效果时当场换，不留淡变（mac Motion.animation(reduced:)）
        var moves = !instant && !Motion.Reduced;
        if (_highlights.ElementAtOrDefault(_selected) is { } before)
        {
            Motion.Trade(before, shown: false, 1f, moves);
        }

        if (_highlights.ElementAtOrDefault(index) is { } now)
        {
            Motion.Trade(now, shown: true, 1f, moves);
        }

        _selected = index;
        _scene = scene with { Selected = index };
        Describe();
        Announce();
    }

    /// <summary>顶上那一行写选中那扇的程序，图标样式底下那一行写它的标题；每一格读屏的状态跟着换。</summary>
    private void Describe()
    {
        var entry = _scene?.SelectedEntry;
        for (var index = 0; index < _cells.Count; index++)
        {
            AutomationProperties.SetItemStatus(_cells[index], Status(index));
        }

        _headerName.Text = entry?.AppName ?? string.Empty;
        // 从中间截（mac truncationMode(.middle)）；宽在 Render 里先设好了
        _footer.Text = MiddleTrim.Fit(_footer, entry?.Label ?? string.Empty, _footer.Width);
        _headerIcon.Source = entry is null
            ? null
            : OpenWindows.Icon(entry.App, _scale, HeaderIcon, source =>
            {
                if (_scene?.SelectedEntry?.App == entry.App)
                {
                    _headerIcon.Source = source;
                }
            });
    }

    /// <summary>换了选中读一声（焦点一直在面板上，不在格子上，读屏自己不知道）。</summary>
    private void Announce()
    {
        if (_scene?.SelectedEntry is not { } entry || entry.Id == _announced)
        {
            return;
        }

        _announced = entry.Id;
        if (_cells.ElementAtOrDefault(_selected) is { } cell)
        {
            var peer = FrameworkElementAutomationPeer.FromElement(cell) ?? FrameworkElementAutomationPeer.CreatePeerForElement(cell);
            peer?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent,
                entry.Label + T("，") + Status(_selected), "window-switcher");
        }
    }

    /// <summary>一格的状态：「已选中，已最小化」，合成一格时再加「共 3 扇窗口」。</summary>
    private string Status(int index)
    {
        if (_scene?.Entries.ElementAtOrDefault(index) is not { } entry)
        {
            return string.Empty;
        }

        var count = _scene.Counts.GetValueOrDefault(entry.App);
        return string.Join(T("，"), new[]
        {
            index == _selected ? T("已选中") : null, SwitcherRules.StateName(entry.State), count > 1 ? T("共 {0} 扇窗口", count) : null,
        }.OfType<string>());
    }

    private void SwitchSearching(bool searching)
    {
        _searchBox.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        if (searching == _searching)
        {
            return;
        }

        _searching = searching;
        _composing = false;
        _search.Text = string.Empty;
        DispatcherQueue.TryEnqueue(TakeFocus);
    }

    /// <summary>面板要这么大：露着就滑过去，还没露面、减弱动态效果时当场到位。</summary>
    private void Place(double widthDip, double heightDip)
    {
        _sizing.Stop();
        _canvas.Width = widthDip;
        var width = MonitorLayout.Pixels(widthDip, _scale);
        var height = MonitorLayout.Pixels(heightDip, _scale);
        var now = AppWindow.ClientSize;
        if (_revealed && !Motion.Reduced && (width != now.Width || height != now.Height))
        {
            _sizeFrom = now;
            _sizeTo = new SizeInt32(width, height);
            _sizing.Start(0, 1, MotionCurves.Of(MotionCurve.Settle)!.Value);
            return;
        }

        PutWindow(width, height);
    }

    /// <summary>窗口当场摆成这么大（像素），对着开的那块屏的正中。</summary>
    private void PutWindow(int width, int height)
    {
        var box = new RectInt32(_centerX - (width / 2), _centerY - (height / 2), width, height);
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, box));
        // 从缩放不同的屏挪过来时，第一次的大小会被系统按两块屏的缩放比改掉；到了这块屏上再摆一次（同 StatusScreenPanel.PlaceAgain）
        var client = AppWindow.ClientSize;
        if (client.Width != width || client.Height != height)
        {
            AppWindow.MoveAndResize(HudFrame.WithFrame(this, box));
        }
    }

    // ---- 格子

    /// <summary>一格 = 一颗按钮：点一下切过去；名字是窗口标题，状态、怎么关写给读屏。</summary>
    private Button Press(FrameworkElement content, SwitcherEntry entry, int index)
    {
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            // 键盘焦点一直留在面板上（按键都归它分发）
            IsTabStop = false,
            AllowFocusOnInteraction = false,
        };
        SettingsUi.Plain(button);
        button.Click += (_, _) => Opened?.Invoke(index);
        AutomationProperties.SetName(button, entry.Label);
        AutomationProperties.SetHelpText(button, T("按 W 关闭窗口，M 最小化，F 最大化或还原"));
        return button;
    }

    /// <summary>中性的选中底；高对比度时多一圈描边（mac contrastSelectionBorder）。</summary>
    private static Border Highlight(bool on)
    {
        var highlight = new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Fill.Selected", Theme.Argb(0x12, 0, 0, 0)),
            BorderBrush = Theme.PrimaryText(),
            BorderThickness = new Thickness(Theme.IncreaseContrast ? 1 : 0),
            IsHitTestVisible = false,
        };
        // 一直在树上，露不露看不透明度（Motion.Trade 从眼下的样子接着走，来回扫也不会重来）
        ElementCompositionPreview.GetElementVisual(highlight).Opacity = on ? 1f : 0f;
        return highlight;
    }

    /// <summary>
    /// 缩略图卡片：上面是图（有活缩略图时留一块底和一圈发丝线，图由小窗盖上来；没有时是图标位），下面小图标 + 标题。
    /// </summary>
    private FrameworkElement Card(SwitcherEntry entry, RectD cell, SwitcherBox thumb)
    {
        var live = _thumbnails.ContainsKey(entry.Id);
        var picture = live ? SwitcherLayout.Fitted(entry.Size, thumb) : new RectD(0, 0, thumb.Width, thumb.Height);
        _pictures.Add((
            entry.Id,
            new RectD(cell.X + SwitcherLayout.CardPadding + picture.X, cell.Y + SwitcherLayout.CardPadding + picture.Y, picture.Width, picture.Height),
            SwitcherRules.StateName(entry.State)));

        var card = new Canvas { Margin = new Thickness(SwitcherLayout.CardPadding) };
        // 发丝线画在图外面一圈：画在里面会被小窗盖住
        var edge = live ? 1 : 0;
        var frame = new Border
        {
            Width = picture.Width + (edge * 2),
            Height = picture.Height + (edge * 2),
            CornerRadius = new CornerRadius(SwitcherLayout.CardPadding - 2 + edge),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(edge),
            Background = ControlFill(),
            Child = live ? null : IconOf(entry, PlaceholderIcon),
        };
        Put(frame, picture.X - edge, picture.Y - edge);
        card.Children.Add(frame);

        var title = Line(13, Theme.PrimaryText());
        title.Text = entry.Label;
        title.MaxWidth = Math.Max(thumb.Width - TitleIcon - 4, 0);
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        line.Children.Add(IconOf(entry, TitleIcon));
        line.Children.Add(title);
        var row = new Grid { Width = thumb.Width, Height = SwitcherLayout.TitleHeight };
        row.Children.Add(line);
        Put(row, 0, thumb.Height + SwitcherLayout.TitleGap);
        card.Children.Add(row);
        return card;
    }

    /// <summary>图标样式的一格：最小化的淡一些；右下角小角标写状态，合成一格时右上角写有几扇。</summary>
    private FrameworkElement IconCell(SwitcherEntry entry, double side, int count)
    {
        var cell = new Grid();
        var icon = IconOf(entry, side);
        icon.Opacity = entry.State == SwitcherState.Minimized ? 0.55 : 1;
        cell.Children.Add(icon);
        if (entry.State != SwitcherState.Shown)
        {
            var mark = Mark(new FontIcon
            {
                Glyph = entry.State == SwitcherState.Minimized ? Glyphs.Remove : Glyphs.Stack,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
            });
            mark.Width = MarkSide;
            mark.VerticalAlignment = VerticalAlignment.Bottom;
            cell.Children.Add(mark);
        }

        if (count > 1)
        {
            var number = Line(12, new SolidColorBrush(Theme.Shot.HudLabel));
            number.Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture);
            number.FontWeight = FontWeights.SemiBold;
            number.HorizontalAlignment = HorizontalAlignment.Center;
            var mark = Mark(number);
            mark.MinWidth = MarkSide;
            mark.Padding = new Thickness(5, 0, 5, 0);
            mark.VerticalAlignment = VerticalAlignment.Top;
            cell.Children.Add(mark);
        }

        return cell;
    }

    /// <summary>贴在图标格右边的小角标：深色 HUD 底 + 内描边（mac hudMark），两种外观都深色。</summary>
    private static Border Mark(UIElement content) => new()
    {
        Child = content,
        Height = MarkSide,
        CornerRadius = new CornerRadius(MarkSide / 2),
        Margin = new Thickness(MarkInset),
        HorizontalAlignment = HorizontalAlignment.Right,
        Background = new SolidColorBrush(Theme.Shot.HudFill),
        BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
        BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
    };

    /// <summary>标题列表的一行：小图标、标题、程序名（没标题时标题就是它，不再写），最右边是状态。标题长时只截标题。</summary>
    private FrameworkElement TitleRow(SwitcherEntry entry, SwitcherSize size)
    {
        var title = Line(
            size switch
            {
                SwitcherSize.Small => 13,
                SwitcherSize.Large => 16,
                _ => 14,
            },
            Theme.PrimaryText());
        title.Text = entry.Label;
        // 靠左：星号列只占标题要的宽，放不下时才缩——程序名、状态整个留着
        var left = new Grid { ColumnSpacing = 8, HorizontalAlignment = HorizontalAlignment.Left };
        AddColumn(left, IconOf(entry, size.TitleIcon()), GridLength.Auto);
        AddColumn(left, title, new GridLength(1, GridUnitType.Star));
        if (entry.Title.Length > 0)
        {
            var app = Line(title.FontSize - 1, Theme.SecondaryText());
            app.Text = entry.AppName;
            AddColumn(left, app, GridLength.Auto);
        }

        var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(8, 0, 8, 0) };
        AddColumn(row, left, new GridLength(1, GridUnitType.Star));
        if (SwitcherRules.StateName(entry.State) is { } state)
        {
            var status = Line(11, Theme.SecondaryText());
            status.Text = state;
            status.FontWeight = FontWeights.Medium;
            AddColumn(row, status, GridLength.Auto);
        }

        return row;
    }

    private static void AddColumn(Grid grid, FrameworkElement element, GridLength width)
    {
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        Grid.SetColumn(element, grid.ColumnDefinitions.Count - 1);
        grid.Children.Add(element);
    }

    /// <summary>程序图标；还没取到时先空着，取到了补上。程序文件、标志都认不出来的画占位符号（mac app.dashed）。</summary>
    private FrameworkElement IconOf(SwitcherEntry entry, double side)
    {
        if (OpenWindows.AppFor(entry.App) is null or { Exe: null, Logo: null })
        {
            var missing = new FontIcon
            {
                Glyph = Glyphs.AppPlaceholder,
                FontSize = side,
                Foreground = Theme.TertiaryText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetAccessibilityView(missing, AccessibilityView.Raw);
            return missing;
        }

        var image = new Image
        {
            Width = side,
            Height = side,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(image, AccessibilityView.Raw);
        image.Source = OpenWindows.Icon(entry.App, _scale, side, source => image.Source = source);
        return image;
    }

    private static TextBlock Line(double size, Brush? ink = null) => new()
    {
        FontSize = size,
        Foreground = ink,
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Brush ControlFill() => Theme.Brush("Kitty.Fill.Control", Theme.Argb(15, 0, 0, 0));

    private static void Put(FrameworkElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
    }

    // ---- 盖在上面的：活缩略图、角标、悬停的钮

    /// <summary>缩略图样式：列着的每扇一张活缩略图，已经有的留着接着用，不在了的撤掉。系统给不出画面的没有，卡片画图标位。</summary>
    private void KeepThumbnails(SwitcherScene scene)
    {
        var listed = scene.Options.Look == SwitcherLook.Thumbnails
            ? scene.Entries.Take(scene.Plan.Thumbs.Count).Select(entry => entry.Id).ToHashSet()
            : new HashSet<nint>();
        foreach (var gone in _thumbnails.Keys.Where(id => !listed.Contains(id)).ToList())
        {
            _thumbnails[gone].Dispose();
            _thumbnails.Remove(gone);
        }

        foreach (var id in listed)
        {
            // 面板还没露面时先全透明，跟着面板一起淡入
            if (!_thumbnails.ContainsKey(id) && LiveThumbnail.Create(id, _handle, Alpha(_level), LiveThumbnail.SmallCorner) is { } thumbnail)
            {
                _thumbnails[id] = thumbnail;
            }
        }
    }

    /// <summary>
    /// 把盖在上面的都摆到此刻的位置上，先后要对：缩略图、角标、悬停的钮。moving：面板正一步步换大小，内容没变，只挪位置。
    /// </summary>
    private void Overlay(bool moving = false)
    {
        var origin = Origin();
        // 走到头的那一步弹簧已经停了，照样按框摆一遍，把刚才还没露的露出来
        var frame = moving || _sizing.IsRunning ? Frame() : (PixelRect?)null;
        foreach (var (id, box, _) in _pictures)
        {
            if (_thumbnails.TryGetValue(id, out var thumbnail))
            {
                var left = origin.X + Pixel(box.X);
                var top = origin.Y + Pixel(box.Y);
                if (thumbnail.Place(new PixelRect(left, top, origin.X + Pixel(box.Right) - left, origin.Y + Pixel(box.Bottom) - top), frame) && !moving)
                {
                    thumbnail.Show(LiveThumbnail.TopMost);
                }
            }
        }

        if (moving)
        {
            MoveBadges(origin, frame!.Value);
            _toolLayer?.Fade(Alpha(_toolLevel), ToolsAt(origin));
        }
        else
        {
            ShowBadges();
            if (frame is { } now)
            {
                MoveBadges(origin, now);
            }

            ShowTools();
        }
    }

    private void FadeIn()
    {
        _fade?.Stop();
        _fade = Steps(MotionCurves.FadeInSeconds, share =>
        {
            // easeOut，和面板那一层（PanelStandIn.FadeIn）同一条
            _level = 1 - Math.Pow(1 - share, 1.7);
            foreach (var thumbnail in _thumbnails.Values)
            {
                thumbnail.SetOpacity(Alpha(_level));
            }

            foreach (var badge in _badges)
            {
                badge.Fade(Alpha(_level));
            }

            if (share >= 1)
            {
                ShowTools();
            }
        });
    }

    /// <summary>淡入淡出的计时：share 从 0 走到 1，约一帧一步。盖在上面的小窗不归合成层管，只好自己一步步调。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer Steps(double seconds, Action<double> step)
    {
        // 不用 TickCount64：它 15.6 毫秒才走一格，0.12 秒的淡入只剩七八步
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(8);
        timer.Tick += (sender, _) =>
        {
            var share = Math.Min(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds / seconds, 1);
            if (share >= 1)
            {
                sender.Stop();
            }

            step(share);
        };
        timer.Start();
        return timer;
    }

    private static byte Alpha(double level) => (byte)Math.Round(level * byte.MaxValue);

    /// <summary>角标跟着面板挪（画好的那张不动，只换位置）；还没整个进面板的框的先藏着。</summary>
    private void MoveBadges(System.Drawing.Point origin, PixelRect frame)
    {
        var used = 0;
        foreach (var (_, box, state) in _pictures)
        {
            if (state is null || used >= _badges.Count)
            {
                continue;
            }

            // 宽只算到缩略图的边：字有多宽这里不知道，伸不出那张图去
            var (x, y) = (origin.X + Pixel(box.X + Inset), origin.Y + Pixel(box.Bottom - Inset - BadgeHeight));
            var inside = x >= frame.X && y >= frame.Y && origin.X + Pixel(box.Right) <= frame.Right && origin.Y + Pixel(box.Bottom) <= frame.Bottom;
            _badges[used++].Fade(inside ? Alpha(_level) : (byte)0, (x, y));
        }
    }

    private void ShowBadges()
    {
        var used = 0;
        try
        {
            using var format = new CanvasTextFormat
            {
                FontFamily = "Segoe UI",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                WordWrapping = CanvasWordWrapping.NoWrap,
            };
            var origin = Origin();
            foreach (var (_, box, state) in _pictures)
            {
                if (state is null)
                {
                    continue;
                }

                if (used == _badges.Count)
                {
                    _badges.Add(new SwitcherLayer(_handle));
                }

                using var text = new CanvasTextLayout(CanvasDevice.GetSharedDevice(), state, format, 0, 0);
                var width = Math.Ceiling(text.LayoutBounds.Width) + 12;
                _badges[used].Show(
                    origin.X + Pixel(box.X + Inset), origin.Y + Pixel(box.Bottom - Inset - BadgeHeight), width, BadgeHeight, _scale,
                    Alpha(_level), ds =>
                    {
                        var line = Theme.Shot.HudStrokeWidth;
                        var radius = (float)(BadgeHeight / 2);
                        ds.FillRoundedRectangle(new Windows.Foundation.Rect(0, 0, width, BadgeHeight), radius, radius, Theme.Shot.HudFill);
                        ds.DrawRoundedRectangle(
                            new Windows.Foundation.Rect(line / 2, line / 2, width - line, BadgeHeight - line), radius, radius,
                            Theme.Shot.HudStroke, (float)line);
                        ds.DrawTextLayout(text, 6, (float)((BadgeHeight - text.LayoutBounds.Height) / 2), Theme.Shot.HudLabel);
                    });
                used++;
            }
        }
        catch (Exception ex)
        {
            // 显卡掉了（驱动重置、远程桌面切换）：这一次没有角标
            Log.Warn($"switcher.badge-failed {ex.GetType().Name}");
        }

        foreach (var spare in _badges.Skip(used))
        {
            spare.Hide();
        }
    }

    /// <summary>鼠标停着的那张左上角的 ✕ − 最大化：只在缩略图样式；最小化、最大化只对露着的，窄的放不下第三颗。</summary>
    private void ShowTools()
    {
        if (_level < 1 || _hovered < 0 || _hovered >= _pictures.Count || _scene is not { } scene)
        {
            _tools.Visibility = Visibility.Collapsed;
            FadeTools(false);
            return;
        }

        var shown = scene.Entries[_hovered].State == SwitcherState.Shown;
        _toolButtons[1].Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        var box = _pictures[_hovered].Box;
        _toolButtons[2].Visibility = shown && box.Width >= FullScreenMinWidth ? Visibility.Visible : Visibility.Collapsed;
        Put(_tools, box.X + Inset, box.Y + Inset);
        _toolCell = _hovered;
        _tools.Visibility = Visibility.Visible;
        PaintTools();
        FadeTools(true);
    }

    /// <summary>三颗钮淡入、淡出（mac transition(.opacity)，走的是卡片那条 glide）；减弱动态效果时当场到位。</summary>
    private void FadeTools(bool show)
    {
        _toolFade?.Stop();
        var from = _toolLevel;
        var to = show ? 1.0 : 0.0;
        if (from == to || Motion.Reduced)
        {
            SetToolLevel(to);
            return;
        }

        _toolFade = Glide(from, to, SetToolLevel);
    }

    /// <summary>鼠标挪到了另一张上：原来那三颗在原处接着淡掉，新的一组从头淡进来（mac 每张卡片自己有一组，各淡各的）。</summary>
    private void LeaveTools()
    {
        if (_toolLayer is not { } layer || _toolLevel <= 0 || Motion.Reduced)
        {
            return;
        }

        _toolFade?.Stop();
        _ghostFade?.Stop();
        (_toolGhost, _toolLayer) = (layer, _toolGhost);
        _toolLayer?.Hide();
        var from = _toolLevel;
        _toolLevel = 0;
        _ghostFade = Glide(from, 0, level => SetLevel(layer, level));
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer Glide(double from, double to, Action<double> set)
    {
        var glide = MotionCurves.Of(MotionCurve.Glide)!.Value;
        return Steps(
            glide.SettleSeconds,
            share => set(share >= 1 ? to : Math.Clamp(SpringEase.Lerp(from, to, glide, share * glide.SettleSeconds), 0, 1)));
    }

    /// <summary>按下的那颗缩到 0.97、松开回来（mac PressScale：easeOut 0.1 秒；减弱动态效果时不缩）。</summary>
    private void PressTools()
    {
        if (Motion.Reduced || _tools.Visibility != Visibility.Visible)
        {
            return;
        }

        _toolPress?.Stop();
        var from = _toolScale.ToArray();
        var to = _toolButtons.Select(button => button.IsPressed ? 0.97 : 1).ToArray();
        _toolPress = Steps(MotionCurves.FadeOutSeconds, share =>
        {
            var eased = 1 - ((1 - share) * (1 - share));
            for (var index = 0; index < to.Length; index++)
            {
                _toolScale[index] = from[index] + ((to[index] - from[index]) * eased);
            }

            PaintTools();
        });
    }

    private void SetToolLevel(double level)
    {
        _toolLevel = level;
        SetLevel(_toolLayer, level);
    }

    private static void SetLevel(SwitcherLayer? layer, double level)
    {
        if (level > 0)
        {
            layer?.Fade(Alpha(level));
        }
        else
        {
            layer?.Hide();
        }
    }

    private (int X, int Y) ToolsAt(System.Drawing.Point origin)
        => (origin.X + Pixel(Canvas.GetLeft(_tools)), origin.Y + Pixel(Canvas.GetTop(_tools)));

    private void PaintTools()
    {
        if (_tools.Visibility != Visibility.Visible)
        {
            return;
        }

        var shown = Enumerable.Range(0, _toolButtons.Length).Where(index => _toolButtons[index].Visibility == Visibility.Visible).ToArray();
        var origin = Origin();
        _toolLayer ??= new SwitcherLayer(_handle);
        _toolLayer.Show(
            ToolsAt(origin).X, ToolsAt(origin).Y,
            (shown.Length * (ToolSide + ToolGap)) - ToolGap, ToolSide, _scale, Alpha(_toolLevel), ds =>
            {
                for (var place = 0; place < shown.Length; place++)
                {
                    var center = new Vector2((float)((place * (ToolSide + ToolGap)) + (ToolSide / 2)), (float)(ToolSide / 2));
                    PaintTool(ds, center, shown[place], (float)_toolScale[shown[place]]);
                }
            });
    }

    /// <summary>一颗圆钮（which 同 _toolButtons 的先后）：深色 HUD 底 + 内描边，符号约 10 号粗；整颗绕中心缩放 scale。</summary>
    private static void PaintTool(CanvasDrawingSession ds, Vector2 center, int which, float scale)
    {
        var before = ds.Transform;
        ds.Transform = Matrix3x2.CreateScale(scale, center) * before;
        var radius = (float)(ToolSide / 2);
        var line = (float)Theme.Shot.HudStrokeWidth;
        ds.FillCircle(center, radius, Theme.Shot.HudFill);
        ds.DrawCircle(center, radius - (line / 2), Theme.Shot.HudStroke, line);
        using var round = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };
        void Stroke(float x1, float y1, float x2, float y2)
            => ds.DrawLine(center + new Vector2(x1, y1), center + new Vector2(x2, y2), Theme.Shot.HudLabel, 1.6f, round);

        switch (which)
        {
            case 0:
                Stroke(-3.2f, -3.2f, 3.2f, 3.2f);
                Stroke(-3.2f, 3.2f, 3.2f, -3.2f);
                break;
            case 1:
                Stroke(-3.8f, 0, 3.8f, 0);
                break;
            default:
                // 两个对角的箭头
                foreach (var way in new[] { -1f, 1f })
                {
                    Stroke(way, way, way * 4, way * 4);
                    Stroke(way * 4, way * 4, way * 4, way * 1.4f);
                    Stroke(way * 4, way * 4, way * 1.4f, way * 4);
                }

                break;
        }

        ds.Transform = before;
    }

    /// <summary>悬停的一颗钮：看得见的样子由 SwitcherLayer 画，这里是同一个位置的真按钮。</summary>
    private Button Tool(string name, Action<int> asked)
    {
        var button = new Button
        {
            Width = ToolSide,
            Height = ToolSide,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(ToolSide / 2),
            IsTabStop = false,
            AllowFocusOnInteraction = false,
        };
        SettingsUi.Plain(button);
        ToolTipService.SetToolTip(button, name);
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) =>
        {
            if (_hovered >= 0)
            {
                asked(_hovered);
            }
        };
        button.RegisterPropertyChangedCallback(ButtonBase.IsPressedProperty, (_, _) => PressTools());
        return button;
    }

    /// <summary>内容的左上角在屏幕上哪（像素）。面板正在换大小时窗口比内容宽或窄，内容居中。</summary>
    private unsafe System.Drawing.Point Origin()
    {
        var origin = new System.Drawing.Point(0, 0);
        PInvoke.ClientToScreen((HWND)_handle, &origin);
        if (_sizing.IsRunning)
        {
            origin.X += (AppWindow.ClientSize.Width - _sizeTo.Width) / 2;
        }

        return origin;
    }

    /// <summary>面板此刻的框（里面那一块，像素）。</summary>
    private unsafe PixelRect Frame()
    {
        var origin = new System.Drawing.Point(0, 0);
        PInvoke.ClientToScreen((HWND)_handle, &origin);
        return new PixelRect(origin.X, origin.Y, AppWindow.ClientSize.Width, AppWindow.ClientSize.Height);
    }

    private int Pixel(double dip) => (int)Math.Round(dip * _scale);

    // ---- 键盘、鼠标

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var key = (uint)e.Key;
        // 输入法组着字时键都归它（0xE5 = VK_PROCESSKEY）；单按修饰键不算一个键
        if ((_searching && (_composing || key == 0xE5)) || SwitcherKeyGate.ModifierOf(key) != HotKeyModifiers.None)
        {
            return;
        }

        if (KeyPressed?.Invoke(key, SwitcherHook.Pressed(), e.KeyStatus.WasKeyDown) == true)
        {
            e.Handled = true;
        }
    }

    private int CellAt(double x, double y)
    {
        var cells = _scene?.Arrangement.Cells ?? Array.Empty<RectD>();
        for (var index = 0; index < cells.Count; index++)
        {
            if (cells[index].Contains(new PointD(x, y)))
            {
                return index;
            }
        }

        return -1;
    }

    private int CellUnderMouse()
    {
        var origin = Origin();
        return CellAt((_mouse.X - origin.X) / _scale, (_mouse.Y - origin.Y) / _scale);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        PInvoke.GetCursorPos(out var now);
        if (now == _mouse)
        {
            // 面板出来时它就停在这里，或者格子在它下面换了位置：没真的挪
            return;
        }

        _mouse = now;
        var at = e.GetCurrentPoint(_canvas).Position;
        var index = CellAt(at.X, at.Y);
        if (index == _hovered)
        {
            return;
        }

        _hovered = index;
        if (index >= 0 && index != _toolCell)
        {
            LeaveTools();
        }

        ShowTools();
        if (index >= 0)
        {
            Hovered?.Invoke(index);
        }
    }

    /// <summary>中键点一张卡片 = 关掉那扇（只在缩略图样式，同 mac）。</summary>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_canvas);
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.MiddleButtonReleased &&
            _scene?.Options.Look == SwitcherLook.Thumbnails && CellAt(point.Position.X, point.Position.Y) is >= 0 and var index)
        {
            CloseAsked?.Invoke(index);
        }
    }

    /// <summary>
    /// 拖着东西停在卡片上 0.6 秒：切过去，接着拖进那扇窗口（mac DockPreviewView 的 SpringOpen，R551）。拖着时系统不报悬停，选中在这里跟着换；
    /// 图标样式没有（同 mac 的 IconCell）。同悬停：鼠标真的挪过才算。
    /// </summary>
    private void OnDragOver(object sender, DragEventArgs e)
    {
        // 收得下才有「放下」那一下；报「复制」最稳，来源不会因此删原件
        e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
        e.DragUIOverride.IsCaptionVisible = false;
        e.DragUIOverride.IsGlyphVisible = false;
        e.Handled = true;
        PInvoke.GetCursorPos(out var now);
        if (now == _mouse)
        {
            return;
        }

        _mouse = now;
        var at = e.GetPosition(_canvas);
        var index = _scene?.Options.Look == SwitcherLook.Icons ? -1 : CellAt(at.X, at.Y);
        if (index == _dragged)
        {
            return;
        }

        EndDrag();
        if (index < 0)
        {
            return;
        }

        _dragged = index;
        Hovered?.Invoke(index);
        if (_spring is null)
        {
            _spring = DispatcherQueue.CreateTimer();
            _spring.IsRepeating = false;
            _spring.Interval = TimeSpan.FromMilliseconds(600);
            _spring.Tick += (_, _) => SpringOpen();
        }

        _spring.Start();
    }

    private void SpringOpen()
    {
        var index = _dragged;
        EndDrag();
        if (_open && index >= 0)
        {
            Opened?.Invoke(index);
        }
    }

    private void EndDrag()
    {
        _dragged = -1;
        _spring?.Stop();
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        var properties = e.GetCurrentPoint(_canvas).Properties;
        if (properties.IsHorizontalMouseWheel)
        {
            // 横着滑不算挑（mac 只看竖着的）
            return;
        }

        _wheel += properties.MouseWheelDelta;
        while (Math.Abs(_wheel) >= 120)
        {
            var down = _wheel < 0;
            _wheel += down ? 120 : -120;
            Scrolled?.Invoke(down ? 1 : -1);
        }
    }
}
