// 主界面（托盘左键，PLAN-v10 §5，照 mac Shell/HomePanel.swift）：一眼看到全部功能、点一下就用的那块面板。
// 分主次（PLAN-v54，mac 0.12.0 界面做减法 B1）：最上面一排「常用」（最多 5 个：40 的家族色块 + 名字 + 快捷键，不足 5 个时平均铺开），和托盘
// 右键菜单第一组是同一份；其余按颜色那几组收成小字，一组一段、前面一个这一组颜色的小方块，放不下折行，不写组名（读屏念）、不写快捷键（悬停提示里有）。
// 分节、折行、每一个的高亮在哪、选中怎么移动都在 Core 的 HomeLayout。
// 常用的名字放不下先缩（最多 0.85），还放不下（英文）整排高一行、名字折两行；一个快捷键都没有时不留快捷键那行小字。按下缩到 0.97（mac PressStyle）。
// 有关着的功能时最下面一行「N 个功能关着 · 管理…」；底栏左边有新版本时「更新到 x」，右边「设置 Ctrl+,」「退出 Ctrl+Q」（同 mac ⌘, ⌘Q）。
// 点功能：先收起、把前台还给打开之前的那扇窗口（划词翻译要从它取字；从托盘打开时前台是任务栏，就用切到任务栏之前的那扇，
// HotKeyBlocker.FrontBefore），等它真的回到前台、面板收干净再做（ShellRuntime.Settled，同托盘菜单）；点开关原地切、不收、不弹轻提示。
// 外壳同剪贴板面板：亚克力、DWM 圆角阴影、置顶、不进任务栏和 Alt+Tab，失去激活就收起，退场不淡出。
// 入口：托盘左键 / 在图标上按 Enter、空格（贴着任务栏、靠通知区那一侧，离任务栏 12，在原地淡入）；全局动作「打开主界面」和
// 第二次启动（鼠标所在屏的上方正中，同剪贴板面板），开着时再按 = 收起。开着时再点托盘 = 收起：点托盘时面板先失去激活收起，紧接着来的
// NIN_SELECT 不能再把它打开，收起后 300 ms 内的不开（mac 同一个坑：StatusItem.ownsClick）。
// 键盘：打开时没有选中，方向键 / Tab 才出一块中性高亮（焦点真的落在那一个上，读屏跟着念），↑↓ 落在上 / 下一行横向离得最近的那个；
// Enter / 空格执行，Esc、Ctrl+W 收起，Ctrl+, 设置，Ctrl+Q 退出。
// 直接打字（可打印字符）就收起、打开启动器，这一下键交给它的搜索框（PLAN-v11 F8，mac X12；开着中文输入法时从第一个字母起就进组字）。
// 选中高亮是底下单独一块，在它们之间滑过去、大小跟着变（Snap，按住连发不动画；位置算法在 Core 的 HomeLayout.Frames）；
// 开着的时候录屏 / 录音开始、停止，格子跟着换（「录屏」⇄「停止录屏」）（PLAN-v11 C2）。
// 开着时钉图那两格跟着钉图增减、藏起 / 显示变（PinHost.Changed，PLAN-v20 M1，同 mac）；保持唤醒那一格跟着开 / 停换名字（KeepAwakeHost.Changed）。
// 自己挑、自己排（PLAN-v29 M1 M2，mac ab0614f7 442973a1）：有哪些在 HomeTiles（先后同 Core ActionSections），照 设置 › 通用 › 托盘
// 放进常用、藏、排、分不分组（Core HomeLayout.Arranged）；右键「放进常用 / 移出常用」「从主界面隐藏」「编辑主界面…」（钉图那几项只有最后一个）；
// 全藏光了中间一颗「编辑主界面…」。放上来的启动器命令单独一组「命令」：点了同按它的快捷键（LauncherCommandKeys.Run），「查看端口占用」
// 「IP 地址」两个原地展开（PLAN-v29 M3，HomePanel.Detail.cs）。多了少了、展开收回时面板跟着改高（Resize，贴着任务栏的那条边不动），
// 展开收回时两面交叉淡变（SwapSide）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using Windows.System;
using Windows.UI.Core;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed partial class HomePanel : Window
{
    /// <summary>点托盘时面板先失去激活收起；这之后多久内来的 NIN_SELECT 不再打开（ms）。</summary>
    private const long ReopenGuardMs = 300;

    private static HomePanel? _instance;
    private static long _hiddenAt;

    /// <summary>收按键的那一层（没选中格子时焦点在它上面）。</summary>
    private readonly UserControl _keys;
    private StackPanel _content = new();

    /// <summary>平时只有 _content；换一面时旧的那一面垫在它底下淡出，淡完拿掉（SwapSide）。</summary>
    private readonly Grid _layers = new();
    private readonly List<ButtonBase> _tileViews = new();

    /// <summary>每一格悬停的底（一格一支）：选中的那格换成透明，只留选中的底（ShowSelection）。</summary>
    private readonly List<SolidColorBrush> _hoverFills = new();

    /// <summary>选中高亮：底下单独一块，滑到选中的那一个（PLAN-v11 C2）；每次 Render 重建。_highlightSize 是它正在变大变小的那一段。</summary>
    private Border? _highlight;
    private Storyboard? _highlightSize;
    private readonly HWND _hwnd;
    private List<HomeSection> _sections = new();
    private List<HomeTile> _tiles = new();

    /// <summary>每一个名字 14 号字一行多宽（按编号），每一个的高亮在哪（HomeLayout.Frames）；每次 Rebuild 重算。</summary>
    private readonly Dictionary<string, double> _textWidths = new(StringComparer.Ordinal);
    private List<HomeFrame> _frames = new();

    /// <summary>设置里有只在那里才有入口的新功能（PLAN-v16 G3）：底栏「设置」前面一个小圆点。</summary>
    private bool _settingsIsNew;
    private int _offCount;
    private int? _selection;
    private bool _visible;
    private bool _hiding;
    private HWND _previous;
    private double _scale = 1;

    /// <summary>照 设置 › 通用 › 托盘 怎么排（每次 Rebuild 读一遍设置）。</summary>
    private HomeArrangement _arrangement = HomeArrangement.Default;

    /// <summary>全藏光了（不是功能全关着）：中间放一颗「编辑主界面…」。</summary>
    private bool _emptied;

    /// <summary>常用里有一个的名字一行放不下（英文）：整排高一行、名字折两行。</summary>
    private bool _wraps;

    /// <summary>量名字一行多宽。</summary>
    private readonly TextBlock _measure = new();

    /// <summary>常用的名字一行的行高（12 号字；行高定死，一格里每一段的高才是算得出来的）。</summary>
    private const double TitleLine = 16;

    /// <summary>这次打开摆在哪：给一个高（物理像素）算客户区。从托盘打开的贴着任务栏的那条边不动，别的入口顶边不动，都夹进工作区。</summary>
    private Func<int, PixelRect> _frameFor = height => new PixelRect(0, 0, 0, height);

    /// <summary>改高的那一段（mac setContentHeight）：眼下多高、从多高到多高（DIP）、开始的时刻。</summary>
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _heightTimer;
    private double _height;
    private double _heightFrom;
    private double _heightTo;
    private long _heightStarted;

    private HomePanel()
    {
        Title = T("{0} 主界面", Paths.ProductName);
        _layers.Children.Add(_content);
        _heightTimer = DispatcherQueue.CreateTimer();
        _heightTimer.Interval = TimeSpan.FromMilliseconds(16);
        _heightTimer.IsRepeating = true;
        _heightTimer.Tick += (_, _) => StepHeight();
        _keys = new UserControl
        {
            Content = _layers,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            RequestedTheme = Theme.ElementTheme,
        };
        _keys.KeyDown += OnKeyDown;
        _keys.CharacterReceived += OnCharacterReceived;
        RecordingHost.Changed += OnRecordingChanged;
        AudioHost.Changed += OnRecordingChanged;
        PinHost.Changed += OnRecordingChanged;
        KeepAwakeHost.Changed += OnRecordingChanged;
        // 粘贴队列开始 / 停了：剪贴板那一节末尾「停止粘贴队列」那一格跟着出现 / 收起（PLAN-v40 C7）
        PasteQueueHost.Changed += OnRecordingChanged;
        AutomationProperties.SetName(_keys, T("主界面"));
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
        // Alt+F4 不真关（同剪贴板面板 R64 A）：当成 Esc 收起。
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            HideSelf(restoreForeground: true);
        };
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        Activated += OnActivated;
    }

    public static bool IsVisible => _instance?._visible == true;

    /// <summary>截图自检（WindowShot）用：这扇窗口的 HWND，没建过是 0。</summary>
    internal static IntPtr HandleForProbe => _instance is null ? IntPtr.Zero : Pointer(_instance._hwnd);

    // HWND.Value 是 void*：只在这里进 unsafe（整个类标 unsafe 的话里面的 async 方法不能 await，CS4004）。
    private static unsafe IntPtr Pointer(HWND hwnd) => (IntPtr)hwnd.Value;

    /// <summary>托盘左键 / 键盘选中：(x, y) 是托盘回调给的位置（拿不到图标矩形时用它）。</summary>
    public static void ShowFromTray(int x, int y, bool keyboard)
    {
        // 开着时点托盘：面板已经因为失去激活收起了，这一下不再打开（= 收起）。
        if (!keyboard && Environment.TickCount64 - _hiddenAt < ReopenGuardMs)
        {
            return;
        }

        if (IsVisible)
        {
            Hide(restoreForeground: false);
            return;
        }

        Show((x, y));
    }

    /// <summary>全局动作「打开主界面」：开着就收起，没开就在鼠标所在屏的上方正中打开。</summary>
    public static void Toggle()
    {
        if (IsVisible)
        {
            Hide(restoreForeground: true);
        }
        else
        {
            ShowAtCursor();
        }
    }

    /// <summary>鼠标所在屏的上方正中打开（全局动作、第二次启动）。</summary>
    public static void ShowAtCursor() => Show(null);

    public static void Hide(bool restoreForeground) => _instance?.HideSelf(restoreForeground);

    private static void Show((int X, int Y)? tray)
    {
        try
        {
            _instance ??= new HomePanel();
            _instance.ShowSelf(tray);
        }
        catch (Exception ex)
        {
            Log.Error("home.show-failed", ex);
        }
    }

    private static bool IsDown(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void ShowSelf((int X, int Y)? tray)
    {
        // 和剪贴板面板、启动器只开一个。
        OverlayHost.Hide(restoreForeground: false);
        var before = Foreground.Get();
        _previous = before != default && !Foreground.IsOurs(before) && !RunningProcesses.IsShellWindow(Pointer(before))
            ? before
            : HotKeyBlocker.FrontBefore;
        _keys.RequestedTheme = Theme.ElementTheme;
        Rebuild(appearing: true);
        var edge = Place(tray, PanelHeight());
        _visible = true;
        // 内容重建过，直接露面的第一帧是窗口的底色（浅色一块白、深色一块黑，--overlay-screen-test 每次都量到一帧）：
        // 隐身着拿前台、画上之后再显形，入场动画从显形开始（WindowReveal）
        ElementCompositionPreview.GetElementVisual(_content).Opacity = 0f;
        WindowReveal.WhenDrawn(this, () =>
        {
            Activate();
            Foreground.Restore(_hwnd);
        }, () => Enter(edge));
        DispatcherQueue.TryEnqueue(() => _keys.Focus(FocusState.Programmatic));
        Log.Info($"home.show tray={tray is not null} tiles={_tiles.Count} off={_offCount}");
    }

    /// <summary>
    /// 入场：原地淡入（mac 2026-12-21 起面板都不再往下落，同 OverlayWindow.Enter；从托盘打开原来从任务栏那边滑进来，PLAN-v47 一起去掉）；
    /// 快捷键打开、开了「挤压弹开」时挤压弹开。
    /// </summary>
    private void Enter(TaskbarEdge? edge)
    {
        if (!_visible)
        {
            return;
        }

        if (edge is null && SettingsService.Current.PanelSqueezeEntrance)
        {
            Motion.SqueezeIn(_content);
        }
        else
        {
            Motion.Appear(_content);
        }
    }

    /// <summary>摆窗口：从托盘打开贴着任务栏、对着图标；别的入口在鼠标所在屏的上方正中。返回从托盘打开时任务栏在哪条边。</summary>
    private TaskbarEdge? Place((int X, int Y)? tray, double heightDip)
    {
        TaskbarEdge? taskbar = null;
        if (tray is { } point)
        {
            if (!Tray.TryGetIconRect(out var left, out var top, out var right, out var bottom))
            {
                (left, top, right, bottom) = (point.X, point.Y, point.X, point.Y);
            }

            var x = (left + right) / 2;
            var y = (top + bottom) / 2;
            var display = Displays.AtPoint(x, y);
            _scale = display.Scale <= 0 ? 1 : display.Scale;
            var edge = HomeLayout.Edge(Displays.MonitorBoundsAt(x, y), display.Work, x, y);
            var width = MonitorLayout.Pixels(HomeLayout.Width, _scale);
            var gap = MonitorLayout.Pixels(HomeLayout.TaskbarGap, _scale);
            _frameFor = height =>
            {
                var (originX, originY) = HomeLayout.NearTray(display.Work, edge, left, top, right, bottom, width, height, gap);
                return new PixelRect(originX, originY, width, height);
            };
            taskbar = edge;
        }
        else
        {
            var at = Displays.AtCursor();
            _scale = at.Scale <= 0 ? 1 : at.Scale;
            var rect = MonitorLayout.Overlay(at.Work, _scale, HomeLayout.Width, heightDip, MonitorLayout.ClipboardTopFraction);
            _frameFor = height => MonitorLayout.Clamp(rect with { Height = height }, at.Work);
        }

        _heightTimer.Stop();
        _heightTo = heightDip;
        ApplyHeight(heightDip);
        return taskbar;
    }

    /// <summary>此刻该多高（DIP）：展开着是那一页的高，不然是格子那一块的。</summary>
    private double PanelHeight()
        => _detail is { } kind ? HomeDetail.Height(kind, DetailRowCount) : HomeLayout.Height(_sections, _offCount, TextWidth, _wraps, _emptied);

    /// <summary>
    /// 开着时格子多了少了、展开 / 收回：照同样的贴法改高，不回弹的弹簧（变高 0.18 s、变矮 0.14 s，mac panelTaller / panelShorter，同 OverlayWindow）；
    /// 系统关了动画效果时直接到位。
    /// </summary>
    private void Resize()
    {
        var height = PanelHeight();
        // 和终点比，不和眼下的比：刚起步又要回原来的高度时，按眼下的比就跳过了、停在高的那头（同 OverlayWindow.RequestHeight）
        if (!_visible || Math.Abs(height - _heightTo) < 0.5)
        {
            return;
        }

        _heightFrom = _height;
        _heightTo = height;
        if (Motion.Reduced)
        {
            _heightTimer.Stop();
            ApplyHeight(height);
            return;
        }

        _heightStarted = Environment.TickCount64;
        _heightTimer.Start();
    }

    private void StepHeight()
    {
        var t = (Environment.TickCount64 - _heightStarted) / 1000.0 / (_heightTo >= _heightFrom ? 0.18 : 0.14);
        if (t >= 1)
        {
            _heightTimer.Stop();
        }

        ApplyHeight(SpringEase.Lerp(_heightFrom, _heightTo, t, 0));
    }

    private void ApplyHeight(double heightDip)
    {
        _height = heightDip;
        var rect = _frameFor(MonitorLayout.Pixels(heightDip, _scale));
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, new RectInt32(rect.X, rect.Y, rect.Width, rect.Height)));
    }

    /// <summary>
    /// 换一面（格子 ↔ 端口 / IP 那一页）：旧的一面垫在底下淡出、淡完拿掉，新的一面同时淡入（mac 交叉淡变 settle），面板跟着改高。
    /// </summary>
    private void SwapSide()
    {
        var old = _content;
        old.IsHitTestVisible = false;
        _content = new StackPanel();
        _layers.Children.Add(_content);
        Render();
        Resize();
        Motion.Crossfade(old, show: false, fromZero: false, animate: true, done: () => _layers.Children.Remove(old));
        Motion.Crossfade(_content, show: true, fromZero: true, animate: true);
    }

    private void HideSelf(bool restoreForeground)
    {
        if (!_visible)
        {
            return;
        }

        _hiding = true;
        try
        {
            _visible = false;
            _hiddenAt = Environment.TickCount64;
            // 展开着的端口 / IP 那一页：停掉刷新，下次打开是格子（mac 面板收起时 closeDetail）
            StopDetail();
            _heightTimer.Stop();
            AppWindow.Hide();
            // 换面换到一半就收起的：垫在底下的那一面拿掉，下次打开不带着它
            while (_layers.Children.Count > 1)
            {
                _layers.Children.RemoveAt(0);
            }

            Log.Info($"home.hide restore={restoreForeground}");
            if (restoreForeground && _previous != default)
            {
                Foreground.Restore(_previous);
            }
        }
        finally
        {
            _hiding = false;
        }
    }

    private void OnActivated(object sender, Microsoft.UI.Xaml.WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated && _visible && !_hiding)
        {
            HideSelf(restoreForeground: false);
        }
    }

    // ---- 内容

    /// <summary>按此刻的状态重排。appearing：新打开（选中清掉）；开关切完原地刷新时选中留着。</summary>
    private void Rebuild(bool appearing)
    {
        var fresh = WhatsNewHost.Current();
        _settingsIsNew = Core.WhatsNew.InSettingsOnly(fresh);
        _arrangement = HomeTiles.Arrangement();
        var all = HomeTiles.Tiles(fresh);
        _sections = HomeLayout.Arranged(all, _arrangement);
        _emptied = _sections.Count == 0 && all.Count > 0;
        _tiles = _sections.SelectMany(section => section.Tiles).ToList();
        _textWidths.Clear();
        foreach (var tile in _tiles)
        {
            _textWidths[tile.Id] = MeasureText(tile.Label, Theme.Size.Body);
        }

        _wraps = _sections.Count > 0 && _sections[0].IsFavorites &&
                 _sections[0].Tiles.Any(tile => !HomeLayout.FitsOneLine(MeasureText(tile.Label, Theme.Size.Caption), tile.IsNew));
        _frames = HomeLayout.Frames(_sections, TextWidth, _wraps);
        _offCount = Features.Listed.Count(feature => !Features.IsOn(feature));
        if (appearing)
        {
            _selection = null;
        }
        else if (_selection >= _tiles.Count)
        {
            _selection = _tiles.Count == 0 ? null : _tiles.Count - 1;
        }

        Render();
    }

    /// <summary>字一行多宽；量不出（还没上过屏，给的是 0）按估的：汉字一个字宽，别的半个多（小字那几行照它定宽，不能是 0）。</summary>
    private double MeasureText(string text, double size)
    {
        _measure.Text = text;
        _measure.FontSize = size;
        _measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = _measure.DesiredSize.Width;
        return width > 0 ? width : text.Sum(character => character > '\u2E80' ? size : size * 0.55);
    }

    private double TextWidth(HomeTile tile) => _textWidths.GetValueOrDefault(tile.Id);

    private void Render()
    {
        _content.Children.Clear();
        _tileViews.Clear();
        _hoverFills.Clear();
        // 展开着端口 / IP 那一页（录屏开始停止、钉图变了也会走到这里重排）：画那一页，不画格子
        if (_detail is { } kind)
        {
            _highlight = null;
            RenderDetail(kind);
            return;
        }

        var grid = new StackPanel
        {
            Padding = new Thickness(HomeLayout.Inset, HomeLayout.Top, HomeLayout.Inset, HomeLayout.Bottom),
        };
        for (var index = 0; index < _sections.Count; index++)
        {
            var section = _sections[index];
            FrameworkElement view = section.IsFavorites ? FavoritesView(section) : GroupView(section);
            view.Margin = new Thickness(0, HomeLayout.Spacing(_sections, index), 0, 0);
            grid.Children.Add(view);
        }

        // 格子透明，选中的底是垫在下面的一块（ShowSelection 把它滑过去）
        _highlight = new Border
        {
            Background = Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 128, 128, 128)),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        var host = new Grid();
        host.Children.Add(_highlight);
        host.Children.Add(grid);
        _content.Children.Add(host);
        if (_emptied)
        {
            _content.Children.Add(EmptiedNote());
        }

        if (_offCount > 0)
        {
            _content.Children.Add(OffNote());
        }

        _content.Children.Add(Bar());
        ShowSelection();
    }

    /// <summary>常用：一排大格子，不足 5 个时平均铺开（mac HomeView.favorites）。组名「常用」只给读屏。</summary>
    private Grid FavoritesView(HomeSection section)
    {
        var row = new SpokenGroup { Width = HomeLayout.ContentWidth, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(row, L10n.Id("home.favorites", "常用"));
        var height = HomeLayout.FavoritesHeight(section.Tiles, _wraps);
        // 一个快捷键都没有：不留快捷键那行小字
        var showsKey = section.Tiles.Any(tile => tile.Key is not null);
        for (var column = 0; column < section.Tiles.Count; column++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tile = HomeButton(section.Tiles[column], FavoriteContent(section.Tiles[column], showsKey), HomeLayout.TileWidth, height, 8, favorite: true);
            Grid.SetColumn(tile, column);
            row.Children.Add(tile);
        }

        return row;
    }

    /// <summary>
    /// 一组小字（mac HomeView.group）：前面一个这一组颜色的小方块（不分组时没有）、对齐第一行，放不下折行。组名不写出来、只给读屏。
    /// </summary>
    private Grid GroupView(HomeSection section)
    {
        var view = new SpokenGroup();
        if (section.Title.Length > 0)
        {
            AutomationProperties.SetName(view, section.Title);
            view.Children.Add(new Border
            {
                Width = HomeLayout.MarkerSide,
                Height = HomeLayout.MarkerSide,
                CornerRadius = new CornerRadius(HomeLayout.MarkerSide * 0.225),
                Background = new SolidColorBrush(Theme.Family.For(section.Tiles[0].Family)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(HomeLayout.MarkerIndent, (HomeLayout.ItemHeight - HomeLayout.MarkerSide) / 2, 0, 0),
            });
        }

        var lines = new StackPanel { Margin = new Thickness(HomeLayout.Leading(section), 0, 0, 0) };
        foreach (var (start, count) in HomeLayout.Wrapped(section, TextWidth))
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Height = HomeLayout.ItemHeight };
            foreach (var tile in section.Tiles.Skip(start).Take(count))
            {
                line.Children.Add(HomeButton(
                    tile, ItemContent(tile), HomeLayout.ItemWidth(section, tile, TextWidth), HomeLayout.ItemFillHeight, 4, favorite: false));
            }

            lines.Children.Add(line);
        }

        view.Children.Add(lines);
        return view;
    }

    /// <summary>常用的一格：色块 40 + 名字 + 快捷键（mac HomeTile）。</summary>
    private StackPanel FavoriteContent(HomeTile tile, bool showsKey)
    {
        var icon = KindTile.Create(tile.Family, tile.Glyph, 40);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.Margin = new Thickness(0, 9, 0, 0);
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(icon);
        var room = HomeLayout.TitleRoom(tile.IsNew);
        var title = new TextBlock
        {
            Text = tile.Label,
            FontSize = Theme.Size.Caption,
            LineHeight = TitleLine,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Top,
        };
        FrameworkElement name;
        if (_wraps)
        {
            // 英文的名字长：整排高一行，名字折成两行、居中；每格的名字都占两行高、顶对齐，一行的和两行的格子里
            // 快捷键在同一高度（mac 第五轮体检 U3②）
            title.TextWrapping = TextWrapping.Wrap;
            title.MaxLines = 2;
            title.TextAlignment = TextAlignment.Center;
            title.MaxWidth = room;
            title.Height = 2 * TitleLine;
            name = title;
        }
        else
        {
            // 一行：放不下先缩，最多缩到 0.85（mac minimumScaleFactor），再放不下截断（截在 room / 0.85 处、整段缩进 room）
            title.TextWrapping = TextWrapping.NoWrap;
            title.MaxWidth = room / HomeLayout.MinTitleScale;
            name = new Viewbox
            {
                Child = title,
                StretchDirection = StretchDirection.DownOnly,
                MaxWidth = room,
                Height = TitleLine,
            };
        }

        name.HorizontalAlignment = HorizontalAlignment.Center;
        var line = WithDot(tile, name);
        line.HorizontalAlignment = HorizontalAlignment.Center;
        line.Margin = new Thickness(3, 6, 3, 0);
        stack.Children.Add(line);
        if (showsKey)
        {
            // 快捷键那行小字（mac 11 号圆体、medium、tertiary）：一行 13 高 + 上面 1 = KeyLine
            stack.Children.Add(new TextBlock
            {
                Text = tile.Key ?? string.Empty,
                FontSize = Theme.Size.Caption,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                Foreground = Theme.TertiaryText(),
                LineHeight = HomeLayout.KeyLine - 1,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Height = HomeLayout.KeyLine - 1,
                MaxWidth = HomeLayout.TileWidth - 6,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0),
            });
        }

        return stack;
    }

    /// <summary>小字的一项：只有名字（mac HomeItem；宽按 HomeLayout.ItemWidth 定死，和 ↑↓ 用的是同一份）。</summary>
    private static StackPanel ItemContent(HomeTile tile)
    {
        var line = WithDot(tile, new TextBlock
        {
            Text = tile.Label,
            FontSize = Theme.Size.Body,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            // 一项最宽一整行：比这还长的截断（横着排的一行里不设它就一直往右长）
            MaxWidth = HomeLayout.ContentWidth - HomeLayout.MarkerWidth - 2 * HomeLayout.ItemPadding - (tile.IsNew ? HomeLayout.DotWidth : 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        line.Margin = new Thickness(HomeLayout.ItemPadding, 0, 0, 0);
        line.VerticalAlignment = VerticalAlignment.Center;
        return line;
    }

    /// <summary>名字；新功能（PLAN-v16 G3）前面一个 6 px 强调色小圆点（iOS 主屏新装 App 那种），读屏念「新功能」。</summary>
    private static StackPanel WithDot(HomeTile tile, FrameworkElement name)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        if (tile.IsNew)
        {
            line.Children.Add(NewMark.Dot());
        }

        line.Children.Add(name);
        return line;
    }

    /// <summary>两种样子共用的按钮（mac HomeButton）：点了做、悬停的底、按下缩一点、右键、读屏；选中的底是 _highlight。</summary>
    private Button HomeButton(HomeTile tile, FrameworkElement content, double width, double height, double radius, bool favorite)
    {
        var index = _tileViews.Count;
        var button = new Button();
        Flatten(button);
        // 按下不换底色（悬停底留着），整格缩到 0.97（mac PressStyle）
        var hover = new SolidColorBrush(HoverColor);
        button.Resources["ButtonBackgroundPointerOver"] = button.Resources["ButtonBackgroundPressed"] = hover;
        _hoverFills.Add(hover);
        Motion.PressScale(button);
        button.Content = content;
        button.Width = width;
        button.Height = height;
        button.MinWidth = 0;
        button.MinHeight = 0;
        button.Padding = new Thickness(0);
        button.CornerRadius = new CornerRadius(radius);
        button.BorderThickness = new Thickness(0);
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.HorizontalContentAlignment = favorite ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        button.VerticalContentAlignment = favorite ? VerticalAlignment.Top : VerticalAlignment.Center;
        // 点了不抢焦点（面板随后就收起了）；键盘选中时焦点真的落在格子上，系统焦点框不画，用选中底色。
        button.AllowFocusOnInteraction = false;
        button.UseSystemFocusVisuals = false;
        button.Click += (_, _) => Run(index);
        button.GotFocus += (_, _) =>
        {
            if (_selection != index)
            {
                _selection = index;
                ShowSelection();
            }
        };
        ToolTipService.SetToolTip(button, tile.Key is { } key ? $"{tile.Title}  {key}" : tile.Title);
        AutomationProperties.SetName(button, tile.IsNew ? T("{0}，{1}", tile.Title, Core.WhatsNew.Spoken) : tile.Title);
        if (tile.Key is { } shortcut)
        {
            AutomationProperties.SetHelpText(button, T("快捷键 {0}", shortcut));
        }

        button.ContextFlyout = TileMenu(tile, favorite);
        _tileViews.Add(button);
        return button;
    }

    /// <summary>
    /// 一格的右键菜单（mac HomeButton.contextMenu）：放进 / 移出常用（只收动作，满了灰着）、从主界面隐藏、去设置排。不放「关掉这个功能」——
    /// 藏 = 少一个入口，关 = 快捷键也停。钉图、停止粘贴队列（有才出现的）只有「编辑主界面…」；放上来的命令「从主界面隐藏」= 拿掉。
    /// </summary>
    private MenuFlyout TileMenu(HomeTile tile, bool favorite)
    {
        var menu = new MenuFlyout();

        void Add(string text, Action run, bool enabled = true)
        {
            var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }

        if (HomeLayout.CanFavorite(tile.Id))
        {
            Add(favorite ? T("移出常用") : T("放进常用"), () => SetFavorite(tile.Id, !favorite),
                favorite || !HomeLayout.FavoritesFull(_arrangement.Favorites, HomeTiles.IsOn));
        }

        if (!tile.Id.StartsWith(HomeTiles.ExtraPrefix, StringComparison.Ordinal))
        {
            Add(T("从主界面隐藏"), () => HideTile(tile.Id));
            menu.Items.Add(new MenuFlyoutSeparator());
        }

        Add(T("编辑主界面…"), EditLayout);
        return menu;
    }

    /// <summary>右键「放进常用 / 移出常用」：写设置、当场重排（面板开着、跟着改高）。</summary>
    private void SetFavorite(string action, bool on)
    {
        HomeTiles.SetFavorite(action, on);
        Refresh();
    }

    /// <summary>全藏光了：中间一颗「编辑主界面…」（强调色文字按钮），不另写说明（mac HomeView.emptied）。</summary>
    private Border EmptiedNote()
    {
        var edit = new HyperlinkButton
        {
            Content = T("编辑主界面…"),
            FontSize = Theme.Size.Body,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        edit.Click += (_, _) => EditLayout();
        return new Border { Height = HomeLayout.EmptyHeight, Child = edit };
    }

    /// <summary>右键「从主界面隐藏」：写设置、当场重排；放上来的命令是拿掉（再放要从启动器 Ctrl+K 或设置里放）。</summary>
    private void HideTile(string id)
    {
        var settings = SettingsService.Current;
        if (HomeLayout.PinnedCommands(settings.HomeCommands).Contains(id))
        {
            settings.HomeCommands = HomeLayout.SetPinned(settings.HomeCommands, id, false);
        }
        else
        {
            var hidden = HomeLayout.Ids(settings.HomeHidden).ToHashSet(StringComparer.Ordinal);
            settings.HomeHidden = HomeLayout.HiddenText(HomeLayout.Hiding(hidden, id, true));
        }

        SettingsService.Save();
        Log.Info("home.hide-tile");
        Refresh();
    }

    /// <summary>开着时重排一遍：选中留着（超出了落到最后一个），面板跟着改高。</summary>
    private void Refresh()
    {
        Rebuild(appearing: false);
        Resize();
        RefocusSelection();
    }

    /// <summary>「编辑主界面…」：收起，打开 设置 › 通用 › 托盘。</summary>
    private void EditLayout()
    {
        HideSelf(restoreForeground: false);
        ShellRuntime.Instance?.ShowSettingsSubpage("general", "home");
    }

    private static Windows.UI.Color HoverColor => ((SolidColorBrush)Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 128, 128, 128))).Color;

    /// <summary>按钮的底、边、字在各状态都换成平的：平时透明、悬停 fill.hover、按下 fill.selected（要在套模板之前放进 Resources）。</summary>
    private static void Flatten(ButtonBase button)
    {
        var clear = new SolidColorBrush(Colors.Transparent);
        var hover = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 128, 128, 128));
        var pressed = Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 128, 128, 128));
        var text = Theme.PrimaryText();
        foreach (var prefix in new[] { "Button", "ToggleButton" })
        {
            foreach (var state in new[] { string.Empty, "Checked" })
            {
                button.Resources[$"{prefix}Background{state}"] = clear;
                button.Resources[$"{prefix}Background{state}PointerOver"] = hover;
                button.Resources[$"{prefix}Background{state}Pressed"] = pressed;
                button.Resources[$"{prefix}BorderBrush{state}"] = clear;
                button.Resources[$"{prefix}BorderBrush{state}PointerOver"] = clear;
                button.Resources[$"{prefix}BorderBrush{state}Pressed"] = clear;
                button.Resources[$"{prefix}Foreground{state}"] = text;
                button.Resources[$"{prefix}Foreground{state}PointerOver"] = text;
                button.Resources[$"{prefix}Foreground{state}Pressed"] = text;
            }
        }

        button.Background = clear;
    }

    /// <summary>「2 个功能关着 · 管理…」：点「管理…」到 设置 › 通用（「功能」那一节在里面）。</summary>
    private StackPanel OffNote()
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Height = HomeLayout.NoteHeight,
            // 离左边 16，和小方块、底栏一条线（mac Home.inset + 6）
            Padding = new Thickness(HomeLayout.Inset + HomeLayout.MarkerIndent, 0, 0, 0),
        };
        row.Children.Add(new TextBlock
        {
            Text = T("{0} 个功能关着 ·", _offCount),
            FontSize = Theme.Size.Caption,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var manage = new HyperlinkButton
        {
            Content = T("管理…"),
            FontSize = Theme.Size.Caption,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        AutomationProperties.SetName(manage, T("管理功能"));
        AutomationProperties.SetHelpText(manage, T("打开 设置 › 通用 › 功能，打开或关掉功能"));
        manage.Click += (_, _) =>
        {
            HideSelf(restoreForeground: false);
            ShellRuntime.Instance?.ShowSettingsSubpage("general", "features");
        };
        row.Children.Add(manage);
        return row;
    }

    /// <summary>
    /// 底栏（mac 同启动器的底栏：高 36、左右 16、两个动作间距 12）：左边有新版本时「更新到 x」，右边「设置 Ctrl+,」「退出 Ctrl+Q」（mac ⌘, ⌘Q）。
    /// 动作按钮自带左右 4 的内边距（同 PanelFooter.AddVerb）：按钮之间排 4、右边留 12，看上去字和字隔 12、键帽离右边 16，同 mac。
    /// </summary>
    private Grid Bar()
    {
        var bar = new Grid
        {
            Height = HomeLayout.BarHeight,
            Padding = new Thickness(16, 0, 12, 0),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 128, 128, 128)),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (UpdateService.OfferedVersion is { } available && !AutoUpdater.IsBusy)
        {
            // 下载符号 + 强调色字；原地换不了的（装在写不进去的地方）改成去发布页、悬停写原因（mac UpdateBarHint）
            var obstacle = AutoUpdater.Obstacle;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            content.Children.Add(new FontIcon { Glyph = Glyphs.Download, FontSize = 12 });
            content.Children.Add(new TextBlock
            {
                Text = obstacle is null ? T("更新到 {0}", available) : T("到发布页下载 {0}", available),
                FontSize = Theme.Size.Caption,
            });
            var update = new HyperlinkButton
            {
                Content = content,
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                IsTabStop = false,
            };
            AutomationProperties.SetName(update, obstacle is null ? T("更新到 {0}", available) : T("到发布页下载 {0}", available));
            ToolTipService.SetToolTip(update, obstacle ?? T("有新版本：下载并安装 {0}，装好自动重新打开", available));
            update.Click += (_, _) =>
            {
                HideSelf(restoreForeground: false);
                if (obstacle is null)
                {
                    _ = AutoUpdater.StartAsync();
                }
                else
                {
                    UpdateService.OpenAvailable();
                }
            };
            bar.Children.Add(update);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        // 同步停了、该让人知道了（PLAN-v26 I4，同 mac 0.10.1 U1）：「设置」挂一个小橙点，好了自己收；不然设置里有新的（只在那里才有入口的）
        // 挂强调色小圆点（mac barButton 的 isNew）
        var attention = Syncer.Instance?.Status.NeedsAttention == true;
        var spoken = attention ? T("{0}，{1}", T("设置"), T("同步停了")) : T("设置");
        var settings = BarButton(T("设置"), "Ctrl+,", _settingsIsNew ? T("{0}，{1}", spoken, Core.WhatsNew.Spoken) : spoken,
            () => ShellRuntime.Instance?.ShowSettings(welcome: false),
            attention ? AttentionDot() : _settingsIsNew ? NewMark.Dot() : null);
        if (attention)
        {
            ToolTipService.SetToolTip(settings, T("同步停了：到 设置 › 通用 › 同步 里看为什么"));
        }

        actions.Children.Add(settings);
        actions.Children.Add(BarButton(T("退出"), "Ctrl+Q", T("退出 Kitty Tools"), Quit));
        Grid.SetColumn(actions, 1);
        bar.Children.Add(actions);
        return bar;
    }

    private static Microsoft.UI.Xaml.Shapes.Ellipse AttentionDot() => new()
    {
        Width = 6,
        Height = 6,
        Fill = Theme.Caution(),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private Button BarButton(string title, string? key, string automationName, Action run, FrameworkElement? dot = null)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (dot is not null)
        {
            content.Children.Add(dot);
        }

        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.Size.Caption,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (key is not null)
        {
            var cap = KeyCap.Create(key);
            AutomationProperties.SetAccessibilityView(cap, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            content.Children.Add(cap);
        }

        var button = new Button
        {
            Padding = new Thickness(4, 2, 4, 2),
            MinHeight = 0,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
            AllowFocusOnInteraction = false,
            IsTabStop = false,
        };
        Flatten(button);
        button.Content = content;
        AutomationProperties.SetName(button, automationName);
        button.Click += (_, _) =>
        {
            HideSelf(restoreForeground: false);
            run();
        };
        return button;
    }

    // ---- 选中、按键、执行

    private void Select(int index, MotionCurve curve = MotionCurve.Snap)
    {
        if (index < 0 || index >= _tileViews.Count)
        {
            return;
        }

        _selection = index;
        ShowSelection(curve);
        _tileViews[index].Focus(FocusState.Keyboard);
    }

    /// <summary>自检（HomeSlideProbe）：照方向键挪一格选中，不发按键。</summary>
    internal static void ProbeMove(HomeMove direction)
    {
        if (_instance is not { _visible: true } panel)
        {
            return;
        }

        if (HomeLayout.Moved(panel._selection, direction, panel._frames) is { } next)
        {
            panel.Select(next);
        }
    }

    /// <summary>
    /// 高亮挪到选中的那一个：刚排出来（打开、重排）时直接落位，之后在它们之间滑、大小跟着变（mac matchedGeometryEffect + snap；按住连发、
    /// 减弱动态效果时直接跳）。没有选中时藏起来。
    /// </summary>
    private void ShowSelection(MotionCurve curve = MotionCurve.Snap)
    {
        if (_highlight is not { } highlight)
        {
            return;
        }

        // 选中的那格再悬停不叠一层底（mac 选中只铺 selectedFill）
        var hover = HoverColor;
        for (var tile = 0; tile < _hoverFills.Count; tile++)
        {
            _hoverFills[tile].Color = tile == _selection ? Colors.Transparent : hover;
        }

        if (_selection is not { } index || index < 0 || index >= _frames.Count)
        {
            highlight.Visibility = Visibility.Collapsed;
            return;
        }

        var frame = _frames[index];
        if (highlight.Visibility != Visibility.Visible)
        {
            curve = MotionCurve.Instant;
            highlight.Visibility = Visibility.Visible;
        }

        // mac 常用是 card 圆角、小字是 control 圆角（刻度里 8 / 4）
        highlight.CornerRadius = new CornerRadius(frame.Row == 0 && _sections[0].IsFavorites ? 8 : 4);
        ResizeHighlight(highlight, frame.Width, frame.Height, curve);
        Motion.SlideTo(highlight, frame.X, frame.Y, curve);
    }

    /// <summary>高亮从此刻的大小变到新的（位置由 SlideTo 在合成器里滑）：XAML 的依赖动画，宽高的本来值先设成新的，走完 / 被打断都落在它上面。</summary>
    private void ResizeHighlight(Border highlight, double width, double height, MotionCurve curve)
    {
        var (fromWidth, fromHeight) = (highlight.ActualWidth, highlight.ActualHeight);
        _highlightSize?.Stop();
        _highlightSize = null;
        highlight.Width = width;
        highlight.Height = height;
        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spring || fromWidth <= 0)
        {
            return;
        }

        var storyboard = new Storyboard { FillBehavior = FillBehavior.Stop };
        foreach (var (property, from, to) in new[] { ("Width", fromWidth, width), ("Height", fromHeight, height) })
        {
            var animation = new DoubleAnimation
            {
                From = from,
                To = to,
                Duration = new Duration(spring.Period),
                EnableDependentAnimation = true,
                EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 },
            };
            Storyboard.SetTarget(animation, highlight);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }

        _highlightSize = storyboard;
        storyboard.Begin();
    }

    /// <summary>开着的时候录屏 / 录音开始、停止：格子跟着换名字（「录屏」⇄「停止录屏」），选中留在原来那一格。</summary>
    private void OnRecordingChanged()
        => DispatcherQueue.TryEnqueue(() =>
        {
            if (_visible)
            {
                Refresh();
            }
        });

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = IsDown(VirtualKey.Control);
        if (control && e.Key == (VirtualKey)188 /* VK_OEM_COMMA */)
        {
            e.Handled = true;
            HideSelf(restoreForeground: false);
            ShellRuntime.Instance?.ShowSettings(welcome: false);
            return;
        }

        // Ctrl+Q 退出（mac 面板里 ⌘Q，同底栏「退出」的键帽）：只认单按 Ctrl
        if (control && e.Key == VirtualKey.Q && !IsDown(VirtualKey.Shift) && !IsDown(VirtualKey.Menu))
        {
            e.Handled = true;
            HideSelf(restoreForeground: false);
            Quit();
            return;
        }

        // Ctrl+W 收起（mac 每块浮层都认 ⌘W，同启动器）：只认单按 Ctrl
        if (control && e.Key == VirtualKey.W && !IsDown(VirtualKey.Shift) && !IsDown(VirtualKey.Menu))
        {
            e.Handled = true;
            HideSelf(restoreForeground: true);
            return;
        }

        if (control || IsDown(VirtualKey.Menu))
        {
            return;
        }

        // 端口 / IP 那一页：↑↓ 选行、Enter 拷贝、Delete 结束、Esc / ← 回到格子；别的键不管（不转去启动器）
        if (_detail is not null)
        {
            e.Handled = DetailKey(e);
            return;
        }

        HomeMove? move = e.Key switch
        {
            VirtualKey.Left => HomeMove.Left,
            VirtualKey.Right => HomeMove.Right,
            VirtualKey.Up => HomeMove.Up,
            VirtualKey.Down => HomeMove.Down,
            VirtualKey.Tab => IsDown(VirtualKey.Shift) ? HomeMove.Left : HomeMove.Right,
            _ => null,
        };
        if (move is { } direction)
        {
            e.Handled = true;
            if (HomeLayout.Moved(_selection, direction, _frames) is { } next)
            {
                Select(next, e.KeyStatus.WasKeyDown ? MotionCurve.Instant : MotionCurve.Snap);
            }

            return;
        }

        switch (e.Key)
        {
            // 格子有焦点时 Enter / 空格由按钮自己点（Click → Run）；这里接的是还没选中的时候。
            case VirtualKey.Enter or VirtualKey.Space:
                e.Handled = true;
                if (_selection is { } index)
                {
                    Run(index);
                }

                break;
            case VirtualKey.Escape:
                e.Handled = true;
                HideSelf(restoreForeground: true);
                break;
        }
    }

    /// <summary>
    /// 主界面里直接打字（PLAN-v11 F8，mac X12：以前按字母键什么都不发生）：可打印字符 → 收起、把前台还回去，
    /// 再打开启动器、这一下键交给它（之后接着在启动器里打）。空格留给「执行」；启动器关着时响一声（mac NSSound.beep）。
    /// </summary>
    private void OnCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs e)
    {
        var character = e.Character;
        if (_detail is not null || char.IsControl(character) || char.IsWhiteSpace(character) || IsDown(VirtualKey.Control) ||
            IsDown(VirtualKey.Menu))
        {
            return;
        }

        e.Handled = true;
        if (!Features.IsOn(Feature.Launcher))
        {
            SystemSound.Beep();
            return;
        }

        // 大写字母、按着 Shift 打的符号输入法也是直接上屏：不用再按一遍（到那时 Shift 多半已经松开，按出来的不是这个字）
        var scanCode = char.IsAscii(character) && !char.IsUpper(character) && !IsDown(VirtualKey.Shift) && !e.KeyStatus.IsExtendedKey
            ? e.KeyStatus.ScanCode
            : 0;
        Log.Info("home.type-to-launcher");
        HideSelf(restoreForeground: true);
        OverlayHost.Show(OverlayKind.Launcher);
        // 排在启动器自己拿焦点的那一下后面
        DispatcherQueue.TryEnqueue(() => TypeIntoLauncher(scanCode, character));
    }

    /// <summary>
    /// 刚才那一下键在启动器的搜索框里再按一遍，换掉框里原有的字：主界面收到的字母没经过输入法，直接填进去的话开着拼音打「weixin」，w 落成英文、
    /// 后面的才进组字（mac 把按键事件原样交给输入框）。只在搜索框真的拿着焦点、浮层是前台时发，不然会打进别的程序；等不到就直接填这个字。
    /// </summary>
    private static async void TypeIntoLauncher(uint scanCode, char character)
    {
        for (var until = Environment.TickCount64 + 500; scanCode != 0 && Environment.TickCount64 < until; await Task.Delay(10))
        {
            if (OverlayHost.VisibleLauncher is not { } launcher)
            {
                return;
            }

            if (Pointer(Foreground.Get()) == OverlayHost.HandleForProbe && launcher.XamlRoot is { } root &&
                FocusManager.GetFocusedElement(root) is TextBox search)
            {
                search.SelectAll();
                if (Keyboard.SendScanCode(scanCode))
                {
                    return;
                }

                break;
            }
        }

        if (OverlayHost.VisibleLauncher is not null)
        {
            OverlayHost.SetLauncherQuery(character.ToString());
        }
    }

    /// <summary>
    /// 点了 / 按了第 index 格：先收起、还前台，再做（要拍屏幕、要读那扇窗口的再等一下，ShellRuntime.Settled）。端口、IP 两格原地展开、不收；
    /// 放上来的别的命令同按它的快捷键（LauncherCommandKeys.Run：不用输东西的直接做，要参数 / 确认的打开启动器填好）。
    /// </summary>
    private void Run(int index)
    {
        if (index < 0 || index >= _tiles.Count)
        {
            return;
        }

        var tile = _tiles[index];
        // 放上来的命令：编号是命令表的（builtin: / system: / script:），和动作名不会撞
        var command = HomeLayout.PinnedCommands(SettingsService.Current.HomeCommands).Contains(tile.Id);
        if (command && HomeDetail.KindOf(tile.Id) is { } kind)
        {
            OpenDetail(kind);
            return;
        }

        var runtime = ShellRuntime.Instance;
        HideSelf(restoreForeground: true);
        if (command)
        {
            // 日志里不写脚本的路径（AGENTS 红线）
            Log.Info($"home.run-command {(tile.Id.StartsWith("script:", StringComparison.Ordinal) ? "script" : tile.Id)}");
            LauncherCommandKeys.Run(tile.Id);
            return;
        }

        Log.Info($"home.run {tile.Id}");
        switch (tile.Id)
        {
            case HomeTiles.PinsToggle:
                PinHost.ToggleHidden();
                break;
            case HomeTiles.PinsClose:
                PinHost.CloseAllByUser();
                break;
            case HomeTiles.StopPasteQueue:
                PasteQueueHost.StopByUser();
                break;
            default:
                ShellRuntime.Settled(tile.Id, () => runtime?.RunAction(tile.Id));
                break;
        }
    }

    /// <summary>退出（底栏「退出」、Ctrl+Q）：有下好的更新就装上再退。</summary>
    private static void Quit() => ShellRuntime.Instance?.Exit(installUpdate: true);

    /// <summary>开关切完重排了一遍：键盘选着的那格接着有焦点，不然焦点回到收按键的那层。</summary>
    private void RefocusSelection()
    {
        if (_selection is { } index && index < _tileViews.Count)
        {
            _tileViews[index].Focus(FocusState.Keyboard);
        }
        else
        {
            _keys.Focus(FocusState.Programmatic);
        }
    }
}
