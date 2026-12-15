// 主界面（托盘左键，PLAN-v10 §5，照 mac Shell/HomePanel.swift）：一眼看到全部功能、点一下就用的那块面板。
// 内容和托盘菜单 / mac 菜单栏同一份、同名同序：剪贴板与启动器（PLAN-v29 C1 加了片段）｜翻译｜截图与录制，关着的功能不出现，每节末尾接那一节的开关和钉图项；
// 两个功能合一节的只剩一个时节名换成它的名字；只有一格的节不画标题、连着的并成一行（分节、排版、选中怎么移动在 Core 的 HomeLayout）。
// 一格 = 30 的家族色块 + 名字 + 快捷键，一行 5 格，92 × 76、面板 488（PLAN-v45 照 mac 改，原来 104 × 78）：名字放不下先缩（最多 0.85），
// 还放不下（英文）整块面板的格子高一行、名字折两行；一行里一格快捷键都没有时不留快捷键那行小字（mac 产品体检 V4）。格子的高亮是 8 圆角
// （mac card 10 换成刻度的 8），按下缩到 0.97（mac PressStyle）。
// 有关着的功能时最下面一行「N 个功能关着 · 管理…」；底栏左边有新版本时「更新到 x」，右边「设置 Ctrl+,」「退出 Ctrl+Q」（同 mac ⌘, ⌘Q）。
// 点功能：先收起、把前台还给打开之前的那扇窗口（划词翻译要从它取字；从托盘打开时前台是任务栏，就用 z 序最上面那扇应用窗口），
// 截图 / 识字 / 截图翻译 / 录屏再等 300 ms（同托盘菜单）；点开关原地切、不收、不弹轻提示。
// 外壳同剪贴板面板：亚克力、DWM 圆角阴影、置顶、不进任务栏和 Alt+Tab，失去激活就收起，退场不淡出。
// 入口：托盘左键 / 在图标上按 Enter、空格（贴着任务栏、靠通知区那一侧，离任务栏 12，从任务栏那边滑进来）；全局动作「打开主界面」和
// 第二次启动（鼠标所在屏的上方正中，同剪贴板面板），开着时再按 = 收起。开着时再点托盘 = 收起：点托盘时面板先失去激活收起，紧接着来的
// NIN_SELECT 不能再把它打开，收起后 300 ms 内的不开（mac 同一个坑：StatusItem.ownsClick）。
// 键盘：打开时没有选中，方向键 / Tab 才出一块中性高亮（焦点真的落在那一格上，读屏跟着念）；Enter / 空格执行，Esc 收起，Ctrl+, 设置，Ctrl+Q 退出。
// 直接打字（可打印字符）就收起、打开启动器并填进这个字（PLAN-v11 F8，mac X12）。
// 从托盘用键盘打开时停在第一格。
// 选中高亮是格子底下单独一块，在格子间滑过去（Snap，同剪贴板 / 启动器；位置算法在 Core 的 HomeLayout.TileOrigin）；
// 开着的时候录屏 / 录音开始、停止，格子跟着换（「录屏」⇄「停止录屏」）（PLAN-v11 C2）。
// 开着时钉图那两格跟着钉图增减、藏起 / 显示变（PinHost.Changed，PLAN-v20 M1，同 mac）；保持唤醒那一格跟着开 / 停换名字（KeepAwakeHost.Changed）。
// 自己挑、自己排（PLAN-v29 M1 M2，mac ab0614f7 442973a1）：格子从哪来在 HomeTiles（分节同 Core ActionSections），照 设置 › 通用 › 主界面
// 藏、排、分不分组（Core HomeLayout.Arranged；图标一律家族色的色块，单色 mac d59f21eb 删了）；格子右键「从主界面隐藏」「编辑主界面…」（钉图那两项只有后者）；全藏光了中间一颗
// 「编辑主界面…」。放上来的启动器命令一节「命令」：点了同按它的快捷键（LauncherCommandKeys.Run），「查看端口占用」「IP 地址」两格
// 原地展开（PLAN-v29 M3，HomePanel.Detail.cs）。格子多了少了、展开收回时面板跟着改高（Resize，贴着任务栏的那条边不动）。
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
    private readonly StackPanel _content;
    private readonly List<ButtonBase> _tileViews = new();

    /// <summary>选中高亮：格子底下单独一块，滑到选中的那一格（PLAN-v11 C2）；每次 Render 重建。</summary>
    private Border? _highlight;
    private readonly HWND _hwnd;
    private List<HomeSection> _sections = new();
    private List<HomeTile> _tiles = new();

    /// <summary>这次打开时要标「新」的（PLAN-v16 G3）。</summary>
    private List<Core.WhatsNewEntry> _fresh = new();
    private int _offCount;
    private int? _selection;
    private bool _visible;
    private bool _hiding;
    private HWND _previous;
    private double _scale = 1;

    /// <summary>照 设置 › 通用 › 主界面 怎么排（每次 Rebuild 读一遍设置）。</summary>
    private HomeArrangement _arrangement = HomeArrangement.Default;

    /// <summary>格子全藏光了（不是功能全关着）：中间放一颗「编辑主界面…」。</summary>
    private bool _emptied;

    /// <summary>有一格的名字一行放不下（英文）：整块面板的格子高一行、名字折两行（mac Home.tileHeight）；_tileHeight 是这时格子的高。</summary>
    private bool _wraps;
    private double _tileHeight = HomeLayout.TileHeight;

    /// <summary>量名字一行多宽（12 号字）。</summary>
    private readonly TextBlock _measure = new();

    /// <summary>名字一行的行高（12 号字；行高定死，格子里每一段的高才是算得出来的）。</summary>
    private const double TitleLine = 16;

    /// <summary>这次从哪打开（托盘回调给的位置；null = 鼠标所在屏的上方）、摆好的客户区（物理像素）：改高度时照同样的贴法重摆。</summary>
    private (int X, int Y)? _tray;

    private RectInt32 _client;

    private HomePanel()
    {
        Title = T("{0} 主界面", Paths.ProductName);
        _content = new StackPanel();
        _keys = new UserControl
        {
            Content = _content,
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

        Show((x, y), keyboard);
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
    public static void ShowAtCursor() => Show(null, keyboard: false);

    public static void Hide(bool restoreForeground) => _instance?.HideSelf(restoreForeground);

    private static void Show((int X, int Y)? tray, bool keyboard)
    {
        try
        {
            _instance ??= new HomePanel();
            _instance.ShowSelf(tray, keyboard);
        }
        catch (Exception ex)
        {
            Log.Error("home.show-failed", ex);
        }
    }

    private static bool IsDown(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void ShowSelf((int X, int Y)? tray, bool keyboard)
    {
        // 和剪贴板面板、启动器只开一个。
        OverlayHost.Hide(restoreForeground: false);
        var before = Foreground.Get();
        _previous = before != default && !Foreground.IsOurs(before) && !RunningProcesses.IsShellWindow(Pointer(before))
            ? before
            : (HWND)RunningProcesses.TopAppWindow();
        _keys.RequestedTheme = Theme.ElementTheme;
        Rebuild(appearing: true);
        _tray = tray;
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
        DispatcherQueue.TryEnqueue(() =>
        {
            if (keyboard && _tileViews.Count > 0)
            {
                Select(0);
            }
            else
            {
                _keys.Focus(FocusState.Programmatic);
            }
        });

        Log.Info($"home.show tray={tray is not null} keyboard={keyboard} tiles={_tiles.Count} off={_offCount}");
    }

    /// <summary>入场：从托盘打开时从任务栏那边滑进来；快捷键打开同剪贴板面板（往下落，开了「挤压弹开」就挤压弹开）。</summary>
    private void Enter(TaskbarEdge? edge)
    {
        if (!_visible)
        {
            return;
        }

        switch (edge)
        {
            case TaskbarEdge.Bottom:
                Motion.Entrance(_content, rise: 16);
                break;
            case TaskbarEdge.Top:
                Motion.Entrance(_content, rise: -16);
                break;
            case TaskbarEdge.Left:
                Motion.Entrance(_content, rise: 0, slide: -16);
                break;
            case TaskbarEdge.Right:
                Motion.Entrance(_content, rise: 0, slide: 16);
                break;
            default:
                if (SettingsService.Current.PanelSqueezeEntrance)
                {
                    Motion.SqueezeIn(_content);
                }
                else
                {
                    Motion.Entrance(_content);
                }

                break;
        }
    }

    /// <summary>摆窗口：从托盘打开贴着任务栏、对着图标；别的入口在鼠标所在屏的上方正中。返回从托盘打开时任务栏在哪条边。</summary>
    private TaskbarEdge? Place((int X, int Y)? tray, double heightDip)
    {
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
            var height = MonitorLayout.Pixels(heightDip, _scale);
            var (originX, originY) = HomeLayout.NearTray(
                display.Work, edge, left, top, right, bottom, width, height,
                MonitorLayout.Pixels(HomeLayout.TaskbarGap, _scale));
            _client = new RectInt32(originX, originY, width, height);
            AppWindow.MoveAndResize(HudFrame.WithFrame(this, _client));
            return edge;
        }

        var at = Displays.AtCursor();
        _scale = at.Scale <= 0 ? 1 : at.Scale;
        var rect = MonitorLayout.Overlay(at.Work, _scale, HomeLayout.Width, heightDip, MonitorLayout.ClipboardTopFraction);
        _client = new RectInt32(rect.X, rect.Y, rect.Width, rect.Height);
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, _client));
        return null;
    }

    /// <summary>此刻该多高（DIP）：展开着是那一页的高，不然是格子那一块的。</summary>
    private double PanelHeight()
        => _detail is { } kind ? HomeDetail.Height(kind, DetailRowCount) : HomeLayout.Height(_sections, _offCount, _emptied, _tileHeight);

    /// <summary>
    /// 开着时格子多了少了、展开 / 收回：照同样的贴法改高。从托盘打开的重新贴一遍（贴着任务栏的那条边不动、夹进工作区）；
    /// 别的入口顶边不动。ponytail: 直接跳到新高度，没有 mac 那样的高度动画（系统的窗口外框跟不上逐帧改尺寸，同「挤压弹开」那条）。
    /// </summary>
    private void Resize()
    {
        if (!_visible)
        {
            return;
        }

        var height = MonitorLayout.Pixels(PanelHeight(), _scale);
        if (height == _client.Height)
        {
            return;
        }

        if (_tray is { } point)
        {
            Place(point, PanelHeight());
            return;
        }

        _client = new RectInt32(_client.X, _client.Y, _client.Width, height);
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, _client));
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
            AppWindow.Hide();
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
        _fresh = WhatsNewHost.Current();
        var settings = SettingsService.Current;
        _arrangement = HomeArrangement.Parse(settings.HomeOrder, settings.HomeHidden, settings.HomeGrouped);
        var groups = HomeTiles.Groups();
        _sections = HomeLayout.Arranged(groups, _arrangement);
        _emptied = _sections.Count == 0 && groups.Any(group => group.Tiles.Count > 0);
        _tiles = _sections.SelectMany(section => section.Tiles).ToList();
        _wraps = _tiles.Any(tile => !HomeLayout.FitsOneLine(TitleWidth(tile.Title), Core.WhatsNew.MarksAction(tile.Id, _fresh)));
        _tileHeight = HomeLayout.TileHeightFor(_wraps);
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

    /// <summary>名字 12 号字一行多宽；量不出（还没排过版）是 0，当放得下（同 AppShortcutsWindow.Measure 的退路）。</summary>
    private double TitleWidth(string text)
    {
        _measure.Text = text;
        _measure.FontSize = Theme.FontSize("Kitty.FontSize.Meta");
        _measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return _measure.DesiredSize.Width;
    }

    private void Render()
    {
        _content.Children.Clear();
        _tileViews.Clear();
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
        var index = 0;
        for (var sectionIndex = 0; sectionIndex < _sections.Count; sectionIndex++)
        {
            var section = _sections[sectionIndex];
            if (section.Title is { } title)
            {
                var heading = new TextBlock
                {
                    Text = title,
                    FontSize = Theme.FontSize("Kitty.FontSize.GroupHeader"),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = Theme.TertiaryText(),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    // 6 + 面板内缩 10 = 16，和底栏、别的面板的分组标题一条线（mac 产品体检 V4，原来 20）
                    Margin = new Thickness(HomeLayout.TitleIndent, 0, 0, 2),
                };
                AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
                grid.Children.Add(new Border { Height = HomeLayout.TitleHeight, Child = heading });
            }
            else if (sectionIndex > 0)
            {
                grid.Children.Add(new Border { Height = HomeLayout.UntitledGap });
            }

            var rows = new StackPanel { Spacing = HomeLayout.Gap };
            var offset = index;
            foreach (var chunk in HomeLayout.Chunks(section.Tiles))
            {
                // 这一行一格快捷键都没有：矮一行小字（mac 产品体检 V4）
                var rowHeight = HomeLayout.RowHeight(chunk, _tileHeight);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = HomeLayout.Gap };
                foreach (var tile in chunk)
                {
                    row.Children.Add(TileView(tile, offset++, rowHeight));
                }

                rows.Children.Add(row);
            }

            grid.Children.Add(rows);
            index += section.Tiles.Count;
        }

        // 格子透明，选中的底是垫在下面的一块（ShowSelection 把它滑过去）。
        _highlight = new Border
        {
            Width = HomeLayout.TileWidth,
            Height = _tileHeight,
            // mac 格子的高亮是 card 圆角（10，和面板 16 同心）；刻度里 card 是 8（窗口 8 圆角、内缩 10）
            CornerRadius = new CornerRadius(8),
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
        if (_sections.Count == 0 && _emptied)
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

    /// <summary>
    /// 一格：色块 + 名字 + 快捷键（mac HomeTile）。rowHeight 是这一行的高（HomeLayout.RowHeight）：比整块面板的格子高矮的那一行
    /// 一格快捷键都没有，不留快捷键那行小字。
    /// </summary>
    private ButtonBase TileView(HomeTile tile, int index, double rowHeight)
    {
        var showsKey = rowHeight >= _tileHeight;
        // 一律家族色色块（PLAN-v44，同 mac d59f21eb：主界面的单色图标删了）
        var icon = KindTile.Create(tile.Family, tile.Glyph, 30);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.Margin = new Thickness(0, 9, 0, 0);
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(icon);
        // 新功能（PLAN-v16 G3）：名字前一个 6 px 强调色小圆点（iOS 主屏新装 App 那种），读屏念「新功能」
        var isNew = Core.WhatsNew.MarksAction(tile.Id, _fresh);
        var room = HomeLayout.TitleRoom(isNew);
        var title = new TextBlock
        {
            Text = tile.Title,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            LineHeight = TitleLine,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Top,
        };
        FrameworkElement name;
        if (_wraps)
        {
            // 英文的名字长：整块面板的格子高一行，名字折成两行、居中；每格的名字都占两行高、顶对齐，一行的和两行的格子里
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

        if (isNew)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(3, 6, 3, 0) };
            line.Children.Add(Ui.NewMark.Dot());
            line.Children.Add(name);
            stack.Children.Add(line);
        }
        else
        {
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(3, 6, 3, 0);
            stack.Children.Add(name);
        }

        if (showsKey)
        {
            // 快捷键那行小字（mac 10 号圆体、tertiary；这里键帽的 11 号）：一行 13 高 + 上面 1 = KeyLine
            stack.Children.Add(new TextBlock
            {
                Text = tile.Key ?? string.Empty,
                FontSize = Theme.FontSize("Kitty.FontSize.KeyCap"),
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

        ButtonBase button = new Button();
        Flatten(button);
        // 按下不换底色（悬停底留着），整格缩到 0.97（mac PressStyle）
        button.Resources["ButtonBackgroundPressed"] = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 128, 128, 128));
        PressScale(button, 0.97f);
        button.Content = stack;
        button.Width = HomeLayout.TileWidth;
        button.Height = rowHeight;
        button.Padding = new Thickness(0);
        button.CornerRadius = new CornerRadius(8);
        button.BorderThickness = new Thickness(0);
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Top;
        // 点了不抢焦点（面板随后就收起了）；键盘选中时焦点真的落在格子上，系统焦点框不画，用选中底色。
        button.AllowFocusOnInteraction = false;
        button.UseSystemFocusVisuals = false;
        button.Click += (_, _) => Run(index);
        button.GotFocus += (_, _) =>
        {
            _selection = index;
            ShowSelection();
        };
        ToolTipService.SetToolTip(button, tile.Key is { } key ? $"{tile.Title}  {key}" : tile.Title);
        AutomationProperties.SetName(button, isNew ? T("{0}，{1}", tile.Title, Core.WhatsNew.Spoken) : tile.Title);
        if (tile.Key is { } shortcut)
        {
            AutomationProperties.SetHelpText(button, T("快捷键 {0}", shortcut));
        }

        // 右键（PLAN-v29 M1，mac 拍板 A1 A2 A8）：只放藏这一格和去设置排，不放「关掉这个功能」——藏 = 少一个入口，关 = 快捷键也停。
        // 钉图那两项（有钉图时才出现）不让藏；放上来的命令「从主界面隐藏」= 拿掉
        var menu = new MenuFlyout();
        if (tile.Id is not (HomeTiles.PinsToggle or HomeTiles.PinsClose or HomeTiles.StopPasteQueue))
        {
            var hide = new MenuFlyoutItem { Text = T("从主界面隐藏") };
            hide.Click += (_, _) => HideTile(tile.Id);
            menu.Items.Add(hide);
            menu.Items.Add(new MenuFlyoutSeparator());
        }

        var edit = new MenuFlyoutItem { Text = T("编辑主界面…") };
        edit.Click += (_, _) => EditLayout();
        menu.Items.Add(edit);
        button.ContextFlyout = menu;

        _tileViews.Add(button);
        return button;
    }

    /// <summary>格子全藏光了：中间一颗「编辑主界面…」（强调色文字按钮），不另写说明（mac HomeView.emptied）。</summary>
    private Border EmptiedNote()
    {
        var edit = new HyperlinkButton
        {
            Content = T("编辑主界面…"),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        edit.Click += (_, _) => EditLayout();
        return new Border { Height = HomeLayout.EmptyHeight, Child = edit };
    }

    /// <summary>格子右键「从主界面隐藏」：写设置、当场重排（面板开着、跟着改高）；放上来的命令是拿掉（再放要从启动器 Ctrl+K 或设置里放）。</summary>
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
        Rebuild(appearing: false);
        Resize();
        RefocusSelection();
    }

    /// <summary>「编辑主界面…」：收起，打开 设置 › 通用 › 主界面。</summary>
    private void EditLayout()
    {
        HideSelf(restoreForeground: false);
        ShellRuntime.Instance?.ShowSettingsSubpage("general", "home");
    }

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

    /// <summary>
    /// 按下时缩一点、松开 / 移开回原样（同 ReminderScreen.PressScale；按钮自己吃掉按下，所以连已处理的也听）。顶部胶囊的按钮也用它。
    /// ponytail: 和 ReminderScreen 那份是同一段，该挪进 Motion（不归这一块的文件），挪的时候两处一起换。
    /// </summary>
    internal static void PressScale(ButtonBase button, float scale)
    {
        button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Motion.Zoom(button, scale, MotionCurve.Instant)), true);
        void Release(object sender, PointerRoutedEventArgs args) => Motion.Zoom(button, 1f, MotionCurve.Instant);
        button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(Release), true);
    }

    /// <summary>「2 个功能关着 · 管理…」：点「管理…」到 设置 › 通用（「功能」那一节在里面）。</summary>
    private StackPanel OffNote()
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Height = HomeLayout.NoteHeight,
            Padding = new Thickness(HomeLayout.Inset + 10, 0, 0, 0),
        };
        row.Children.Add(new TextBlock
        {
            Text = T("{0} 个功能关着 ·", _offCount),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var manage = new HyperlinkButton
        {
            Content = T("管理…"),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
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
            var update = new HyperlinkButton
            {
                Content = T("更新到 {0}", available),
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                IsTabStop = false,
            };
            update.Click += (_, _) =>
            {
                HideSelf(restoreForeground: false);
                _ = AutoUpdater.StartAsync();
            };
            bar.Children.Add(update);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        // 同步停了、该让人知道了（PLAN-v26 I4，同 mac 0.10.1 U1）：「设置」挂一个小橙点，好了自己收
        var attention = Syncer.Instance?.Status.NeedsAttention == true;
        actions.Children.Add(BarButton(T("设置"), "Ctrl+,", attention ? T("设置（同步停了）") : T("设置"),
            () =>
            {
                // 同步停了：直接推进 通用 › 同步（PLAN-v28 X9）
                if (attention)
                {
                    ShellRuntime.Instance?.ShowSettingsSubpage("general", "sync");
                }
                else
                {
                    ShellRuntime.Instance?.ShowSettings(welcome: false);
                }
            }, attention));
        actions.Children.Add(BarButton(T("退出"), "Ctrl+Q", T("退出 Kitty Tools"), Quit));
        Grid.SetColumn(actions, 1);
        bar.Children.Add(actions);
        return bar;
    }

    private Button BarButton(string title, string? key, string automationName, Action run, bool dot = false)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (dot)
        {
            content.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = Theme.Caution(),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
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

    private void Select(int index)
    {
        if (index < 0 || index >= _tileViews.Count)
        {
            return;
        }

        _selection = index;
        ShowSelection();
        _tileViews[index].Focus(FocusState.Keyboard);
    }

    /// <summary>自检（HomeSlideProbe）：照方向键挪一格选中，不发按键。</summary>
    internal static void ProbeMove(HomeMove direction)
    {
        if (_instance is not { _visible: true } panel)
        {
            return;
        }

        if (HomeLayout.Moved(panel._selection, direction, HomeLayout.Rows(panel._sections)) is { } next)
        {
            panel.Select(next);
        }
    }

    /// <summary>
    /// 高亮挪到选中的那一格：刚排出来（打开、重排）时直接落位，之后在格子间滑（键盘驱动的选中高亮用 Snap，减弱动态效果时直接跳）。
    /// 没有选中时藏起来。
    /// </summary>
    private void ShowSelection()
    {
        if (_highlight is not { } highlight)
        {
            return;
        }

        if (_selection is not { } index || index < 0 || index >= _tiles.Count)
        {
            highlight.Visibility = Visibility.Collapsed;
            return;
        }

        var (x, y, height) = HomeLayout.TileOrigin(_sections, index, _tileHeight);
        // 没有快捷键的那一行矮一截：高亮跟着这一行的高（mac 的高亮就是那一格的底）
        highlight.Height = height;
        var appearing = highlight.Visibility != Visibility.Visible;
        highlight.Visibility = Visibility.Visible;
        Motion.SlideTo(highlight, x, y, appearing ? MotionCurve.Instant : MotionCurve.Snap);
    }

    /// <summary>开着的时候录屏 / 录音开始、停止：格子跟着换名字（「录屏」⇄「停止录屏」），选中留在原来那一格。</summary>
    private void OnRecordingChanged()
        => DispatcherQueue.TryEnqueue(() =>
        {
            if (_visible)
            {
                Rebuild(appearing: false);
                // 钉图多了少了：格子的行数会变（PLAN-v29 起面板跟着改高）
                Resize();
                RefocusSelection();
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
            if (HomeLayout.Moved(_selection, direction, HomeLayout.Rows(_sections)) is { } next)
            {
                Select(next);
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
    /// 再打开启动器并填进这个字（之后接着在启动器里打，输入法也在那边）。空格留给「执行」；启动器关着时不管。
    /// </summary>
    private void OnCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs e)
    {
        var character = e.Character;
        if (_detail is not null || char.IsControl(character) || char.IsWhiteSpace(character) || IsDown(VirtualKey.Control) ||
            IsDown(VirtualKey.Menu) || !Features.IsOn(Feature.Launcher))
        {
            return;
        }

        e.Handled = true;
        Log.Info("home.type-to-launcher");
        HideSelf(restoreForeground: true);
        OverlayHost.SetLauncherQuery(character.ToString());
        OverlayHost.Show(OverlayKind.Launcher);
    }

    /// <summary>
    /// 点了 / 按了第 index 格：先收起、还前台，再做（要拍屏幕的再等 300 ms）。端口、IP 两格原地展开、不收；
    /// 放上来的别的命令同按它的快捷键（LauncherCommandKeys.Run：不用输东西的直接做，要参数 / 确认的打开启动器填好）。
    /// </summary>
    private async void Run(int index)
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

        var capture = tile.Id is HotKeyActions.Screenshot or HotKeyActions.ScreenshotLast or HotKeyActions.Ocr
                          or HotKeyActions.ScreenshotTranslate ||
                      (tile.Id == HotKeyActions.Record && !RecordingHost.IsRecording);
        if (capture)
        {
            await Task.Delay(300);
        }

        Log.Info($"home.run {tile.Id}");
        switch (tile.Id)
        {
            case HomeTiles.PinsToggle:
                PinHost.ToggleHidden();
                break;
            case HomeTiles.PinsClose:
                PinHost.CloseAll();
                break;
            case HomeTiles.StopPasteQueue:
                PasteQueueHost.StopByUser();
                break;
            default:
                runtime?.RunAction(tile.Id);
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
