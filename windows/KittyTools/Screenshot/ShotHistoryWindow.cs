// 截图历史窗口（PLAN-v8 第 2 批 H5，照 mac 的 ShotHistoryWindow / ShotHistoryView）：普通的 WinUI 窗口（外壳跟 Windows），
// 左边按天分组的缩略图网格（组标题吸顶），选中了右边才出 280 宽的预览、两行信息和一列操作；「全部 / 截图 / 长截图 / 录制」和搜索框
// 在标题栏里（mac 统一工具栏，PLAN-v50）。打开时不替人选第一张；位置和大小记在这台电脑。
// 空状态：搜不到、历史关着、还没有（mac 0.12.0 撤回了猫，照旧是符号加两行字，离顶上 80）。
// 网格是自己排的（ShotGridPanel，PLAN-v42 复查 C8，照 mac LazyVGrid adaptive + 顶对齐）：只有命中图里的字、多一行摘录的那张高，
// 同一行别的卡不跟着撑高；卡片是能拿焦点的 ContentControl（没有 GridViewItem 的悬停底、按下缩小、焦点框，复查 A8 H6/H7）。
// 只建一扇；关掉就整扇放掉，缩略图跟着放。入口：快捷动作「截图历史」（托盘、启动器、快捷键页）、设置 › 截图。
// 多选（照 mac 1ec2ca9a）：Ctrl 点加选或去掉、Shift 点从锚点连过去（Ctrl 点出来的零散的不丢）、Ctrl+A 全选列出来的、Shift + 方向键连着选；
// 选着两张以上时右边换成「已选 N 项」+ 各几个一共多大 + 能一起做的四件（拷贝 / 存储 / 在资源管理器中显示 / 删除），右键点选中的那几张里的
// 一张是整批的菜单，点选中外面那张还是单条那套、选中不变。选中自己管（卡上自己画描边）。
// 快捷键（照 mac 933c1dd9）：Ctrl+C 拷贝、Ctrl+S 存储、Ctrl+Shift+S 另存为、P 钉图（同截图时的钉图键）、Ctrl+O 识字并拷贝、Ctrl+Shift+R 在资源管理器中显示、
// Enter 改标注、Delete 删除、Ctrl+F 搜索、Ctrl+1–4 换筛选、方向键挑图（↑↓ 跳一行，一行几张按网格宽度量）；在搜索框里打字时方向键、Ctrl+C / A、
// Enter、Delete 让给输入框。右边每一行操作后面写着它的键。
// 拖出去（照 mac 0de6c18b / 605f41c8）：卡和右边的大预览都能拖到别的程序；按住的是选中的之一就拖全部选中的，不然只拖它（不改选中）。
// 录制的拖那个文件本身，别的拖一份成品 PNG（原图 + 标注，临时文件夹 kitty-shots\history 里，启动时清空）。
// PLAN-v29：网格底下一行「共 N 条 · 保留 N 天」+「清空历史…」（S3，mac a42b9b3e，整个历史、不看搜索筛选，存到文件夹的文件不动）；
// 单条多一项「共享…」（S4，截图在「另存为…」后、录制在「拷贝」后，给的是拖出去那一份）；存储、另存为、拖出去、拷贝成文件按
// 设置 › 截图 › 高级存成 JPG / 按 100% 存（S5，缩放用条目记的）。
// 搜图里的字（PLAN-v42 R216，mac 75fdf28e N2）：搜索按空白切词、每个词都要命中、可以落在不同的地方（来源、种类、文件名、图里的字；
// 复查 C14 起不搜日期，同 mac）；命中了图里的字的卡片底下露一行摘录，命中的词标黄底（同剪贴板透镜，深浅两档 systemYellow）。
// 识出一条字时（TextRead）只动那一张：它现在才命中、原来不在网格里才重排，已经在的只换摘录（复查 A6）。
// PLAN-v65（mac 9a833139）：删除不再问，提示上「撤销」或窗口里 Ctrl+Z 放回来、顺手选中（5 分钟里、没退出）；被搜索或筛选挡住时说一声。
// 重排时没变的卡接着用（mac LazyVGrid 只动变了的）：删一条、放回来、记进新的一条，别的缩略图不闪。
using System.Globalization;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Core;
using Windows.Win32;

namespace KittyTools;

internal sealed partial class ShotHistoryWindow : Window
{
    /// <summary>
    /// ponytail: 一次只排最近的这么多张，底下「再显示」往后加（30 天 / 2 GB 的历史通常几百张）；
    /// 真到上万张再换 ItemsRepeater + 自己的虚拟化布局。
    /// </summary>
    private const int PageSize = 120;

    private const double CardWidth = 168;

    private const double CardHeight = 112;

    /// <summary>卡片的圆角（mac Style.Radius.card 10；Styles.xaml 的 Kitty.Corner.Card 还是 8，块 6 统一刻度时再收）。</summary>
    private const double CardRadius = 10;

    private static ShotHistoryWindow? _current;

    /// <summary>点了 × 以后藏着、等系统收完窗口再真关的那一下（藏着时又打开就停掉它）。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _closeTimer;

    private bool _closed;

    private void HideThenClose()
    {
        AppWindow.Hide();
        if (_closeTimer is null)
        {
            _closeTimer = WindowRelease.CreateTimer(this, () =>
            {
                _closed = true;
                Close();
            });
            _closeTimer.Interval = TimeSpan.FromMilliseconds(300);
            _closeTimer.IsRepeating = false;
        }

        _closeTimer.Start();
    }

    /// <summary>屏上逐帧自检：同点 ×。</summary>
    internal void CloseLikeUserForProbe() => HideThenClose();

    /// <summary>屏上逐帧自检（MotionScreenProbe）：开着的那一扇。</summary>
    internal static Microsoft.UI.Xaml.Window? CurrentForProbe => _current;

    private readonly ShotHistory _history;
    private readonly Grid _root;

    /// <summary>筛选：0 全部、1 截图、2 长截图、3 录制；标题栏里那排分段（换筛选键按下时重画一份）。</summary>
    private int _filter;
    private readonly Border _filterHost;
    private readonly TextBox _search;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _groups;

    /// <summary>吸顶的组标题（mac pinnedViews）：现在滚到哪一天就写哪一天，下一组的标题顶上来时被它推走。各组自己的标题按顺序记着。</summary>
    private readonly Border _sticky;
    private readonly TextBlock _stickyTitle;
    private readonly List<TextBlock> _headers = new();

    /// <summary>空状态放在滚动区外面：不跟着上次滚到的位置走。</summary>
    private readonly Grid _empty;

    /// <summary>右边那一栏：选中了才出（mac）。</summary>
    private readonly Border _detailPane;
    private readonly Image _preview;

    /// <summary>右边大预览画的是哪个文件的哪一版（路径 + 修改时刻）。</summary>
    private string? _previewStamp;

    /// <summary>选着几张时预览那块里写的「已选 N 项」。</summary>
    private readonly TextBlock _previewCount;

    /// <summary>大预览没有图时的种类符号（mac 28 secondary，复查 A8 H10）。</summary>
    private readonly FontIcon _previewGlyph;
    private readonly TextBlock _infoTime;
    private readonly TextBlock _infoState;
    private readonly StackPanel _actions;
    private readonly List<ShotGridPanel> _grids = new();

    /// <summary>网格底下那一行（PLAN-v29 S3）：一共几条、留多久 + 「清空历史…」；历史空了不显示。</summary>
    private readonly Border _clearBar;
    private readonly TextBlock _countLine;

    /// <summary>现在列出来的（按顺序；方向键、Shift 点、全选都按它）和每一天各几张。</summary>
    private readonly List<ShotItem> _listed = new();
    private readonly List<int> _groupSizes = new();

    /// <summary>
    /// 选中的几张（照 mac：picked + 锚点；正好一张时右边是它的详情）。换了筛选、搜索被挡着的也还在里面、只是不算（PickedItems 只认列出来的），
    /// 换回来照旧选着。
    /// </summary>
    private readonly HashSet<string> _picked = new();

    /// <summary>每张卡的选中描边和卡本身（换选中时不用整个重排）。</summary>
    private readonly Dictionary<string, Border> _marks = new();
    private readonly Dictionary<string, ContentControl> _cards = new();
    private int _shown = PageSize;
    private string? _anchor;

    /// <summary>方向键从哪张出发（最后点的、挪到的那张）。</summary>
    private string? _cursor;

    /// <summary>
    /// 图里的字折叠后的字节（同剪贴板搜索：每打一个字都在全部历史里找，现折几百条长截图的字会卡）。按编号记，字变了（刚识出来、原图换过）重折。
    /// </summary>
    private readonly Dictionary<string, (string Text, byte[] Key)> _textKeys = new();

    private ShotHistoryWindow(ShotHistory history)
    {
        MemoryProbe.Watch(this);
        _history = history;
        Title = T("截图历史");
        // 设置窗的 Mica 在 Release AOT 下会抛（R31），这里同样不用系统背景材质，铺不透明的底。
        SystemBackdrop = null;

        _filterHost = new Border { VerticalAlignment = VerticalAlignment.Center };
        _search = new TextBox
        {
            // PLAN-v42 R216 起也搜图里的字（mac 同一句）
            PlaceholderText = T("搜来源、种类、文件名、图里的字"),
            FontSize = 14,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SearchLine.MakePlain(_search);
        AutomationProperties.SetName(_search, T("搜索截图历史"));
        _search.TextChanged += (_, _) => Rebuild(resetPaging: true);
        var (bar, drag) = BuildTitleBar();

        // 组和组之间 18、四边 16（mac ShotHistoryView，PLAN-v42 样式对齐；复查 A8 H2 底边也是 16）
        // Tab 只进一次网格（进来落在选中的那张上），卡和卡之间用方向键挑（120 张卡不该是 120 个 Tab 停靠点）
        _groups = new StackPanel { Spacing = 18, Padding = new Thickness(16), TabFocusNavigation = KeyboardNavigationMode.Once };
        _scroll = new ScrollViewer
        {
            Content = _groups,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            // 焦点停得住：刚打开、网格重排以后落在这里，方向键直接挑图，不用先点一下（KeepFocus）
            IsTabStop = true,
            UseSystemFocusVisuals = false,
        };
        AutomationProperties.SetName(_scroll, T("截图历史"));
        _scroll.ViewChanged += (_, _) => PinHeader();
        _groups.SizeChanged += (_, _) => PinHeader();
        _stickyTitle = GroupTitle(string.Empty);
        _sticky = new Border
        {
            Height = StickyHeight,
            Padding = new Thickness(16, 0, 0, 0),
            // 右边让出滚动条
            Margin = new Thickness(0, 0, 16, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = Theme.Brush("Kitty.PageBackground", Color.FromArgb(255, 243, 243, 243)),
            Child = _stickyTitle,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _stickyTitle.VerticalAlignment = VerticalAlignment.Center;
        // 念组标题的是各组自己的那一个
        AutomationProperties.SetAccessibilityView(_stickyTitle, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        _empty = new Grid { Margin = new Thickness(16, 0, 16, 0), Visibility = Visibility.Collapsed };

        // 图四边让 4（mac .padding(4)，复查 A8 H9）
        _preview = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(4) };
        _previewGlyph = new FontIcon
        {
            FontSize = 28,
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        // 选着几张时：两张叠着的符号，下面 8 写「已选 N 项」（mac many）
        _previewCount = new TextBlock
        {
            FontSize = 14,
            FontWeight = FontWeights.Medium,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        var previewFill = new Grid();
        previewFill.Children.Add(new StackPanel
        {
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _previewGlyph, _previewCount },
        });
        previewFill.Children.Add(_preview);
        // 圆角同卡片 10（复查 A8 H8）
        var previewBox = new Border
        {
            Height = 180,
            CornerRadius = new CornerRadius(CardRadius),
            Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(15, 0, 0, 0)),
            Child = previewFill,
            // 整块都能拖（没有图的录音也能，mac onDrag 挂在整块上），拖着的就是这块的样子
            CanDrag = true,
        };
        previewBox.DragStarting += (_, args) =>
        {
            if (OnlyPicked() is { } item)
            {
                OnDragStarting(item, args, pile: false);
            }
            else
            {
                args.Cancel = true;
            }
        };
        // 第一行正文（时间 · 尺寸 · 来源）；第二行说明档 secondary、没东西写时整行收起（复查 A8 H11 / H12；字号 PLAN-v50 照 mac 六档）
        _infoTime = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Subtitle"),
            TextWrapping = TextWrapping.Wrap,
        };
        _infoState = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        };
        // 操作一行一行隔 8（mac VStack spacing 8，复查 A8 H14）
        _actions = new StackPanel { Spacing = 8 };
        var detail = new StackPanel { Spacing = 10, Padding = new Thickness(16) };
        detail.Children.Add(previewBox);
        detail.Children.Add(_infoTime);
        detail.Children.Add(_infoState);
        // 信息和操作之间一条分隔线（mac Divider，复查 A8 H13）
        detail.Children.Add(new Border
        {
            Height = 1,
            Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
        });
        detail.Children.Add(_actions);
        _detailPane = new Border
        {
            Width = 280,
            Visibility = Visibility.Collapsed,
            BorderThickness = new Thickness(1, 0, 0, 0),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            Child = new ScrollViewer { Content = detail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        };

        // 网格底下一行（PLAN-v29 S3，同 mac 全部便签窗口「最近删除」那一行）：上边一条发丝线、高 36（复查 A8 H26），左右边距同网格，
        // 右边的「清空历史…」是小号按钮（mac DangerButton small）
        _countLine = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var clear = new Button
        {
            Content = T("清空历史…"),
            Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28)),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Padding = new Thickness(8, 1, 8, 2),
            MinHeight = 0,
        };
        clear.Click += (_, _) => _ = ClearAsync();
        var clearRow = new Grid { ColumnSpacing = 8 };
        clearRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        clearRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        clearRow.Children.Add(_countLine);
        Grid.SetColumn(clear, 1);
        clearRow.Children.Add(clear);
        _clearBar = new Border
        {
            Height = 36,
            Padding = new Thickness(16, 0, 16, 0),
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            Child = clearRow,
        };
        var gridColumn = new Grid();
        gridColumn.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        gridColumn.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        gridColumn.Children.Add(_scroll);
        gridColumn.Children.Add(_sticky);
        gridColumn.Children.Add(_empty);
        Grid.SetRow(_clearBar, 1);
        gridColumn.Children.Add(_clearBar);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.Children.Add(gridColumn);
        Grid.SetColumn(_detailPane, 1);
        body.Children.Add(_detailPane);

        _root = new Grid
        {
            RequestedTheme = Theme.ElementTheme,
            // ApplicationPageBackgroundThemeBrush 不在我们的主题字典里，取到的是跟系统走的那一套。
            Background = Theme.Brush("Kitty.PageBackground", Color.FromArgb(255, 243, 243, 243)),
        };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(bar);
        Grid.SetRow(body, 1);
        _root.Children.Add(body);
        Content = _root;
        // 标题那一块是拖得动的那一块（内容放进窗口之后再定）
        SetTitleBar(drag);
        _root.Loaded += (_, _) => _scroll.Focus(FocusState.Programmatic);

        var hwnd = (Windows.Win32.Foundation.HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = PInvoke.GetDpiForWindow(hwnd) / 96.0;
        // 位置和大小记着上次的（mac setFrameAutosaveName），没记过、那块屏不在了是 960 × 620、摆在正中
        if (!RestoreBounds())
        {
            AppWindow.Resize(new Windows.Graphics.SizeInt32((int)Math.Round(960 * scale), (int)Math.Round(620 * scale)));
            var work = Displays.AtCursor().Work;
            AppWindow.Move(new Windows.Graphics.PointInt32(
                work.Left + (work.Width - AppWindow.Size.Width) / 2, work.Top + (work.Height - AppWindow.Size.Height) / 2));
        }

        AppWindow.Changed += (_, args) =>
        {
            if ((args.DidPositionChange || args.DidSizeChange) && !_probing && AppWindow.IsVisible &&
                AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter { State: Microsoft.UI.Windowing.OverlappedPresenterState.Restored })
            {
                var (at, size) = (AppWindow.Position, AppWindow.Size);
                SettingsService.Current.ShotHistoryWindowBounds = new List<int> { at.X, at.Y, size.Width, size.Height };
                _boundsChanged = true;
            }
        };
        // 最小 720 × 420（mac ShotHistoryWindow contentMinSize，PLAN-v42）
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter overlapped)
        {
            overlapped.PreferredMinimumWidth = (int)Math.Round(720 * scale);
            overlapped.PreferredMinimumHeight = (int)Math.Round(420 * scale);
        }

        // 标题栏左上角的图标（2026-10-29 用户反馈：以前传 exe 路径，SetIcon 不认，显示的是系统默认图标）。
        AppWindow.SetIcon(Paths.AppIconFile);
        Theme.ApplyTitleBar(AppWindow);

        // 先于网格看到按键（方向键、Enter、Delete 在这里认，不让卡片 / 滚动区拿去）。
        _root.PreviewKeyDown += OnPreviewKeyDown;
        Activated += OnActivated;
        _history.Changed += OnHistoryChanged;
        _history.ThumbnailChanged += OnThumbnailChanged;
        _history.TextRead += OnTextRead;
        // 点 × / Alt+F4：先藏起来再关（2026-12-15 --motion-screen-test 逐帧：直接关时内容先拆掉，系统收窗口的那 160 ms 缩着淡掉的是一整块白底，
        // 同 HudFrame.Close 记的那个坑）。藏的时候系统照样边缩边淡，淡的是窗口原来的样子；淡完了再真关。
        AppWindow.Closing += (_, args) =>
        {
            if (_closeTimer is { IsRunning: true } || _closed)
            {
                return;
            }

            args.Cancel = true;
            HideThenClose();
        };
        WindowRelease.OnClosed(this, () =>
        {
            Activated -= OnActivated;
            _history.Changed -= OnHistoryChanged;
            _history.ThumbnailChanged -= OnThumbnailChanged;
            _history.TextRead -= OnTextRead;
            if (_boundsChanged)
            {
                SettingsService.Save();
            }

            _groups.Children.Clear();
            _grids.Clear();
            _cards.Clear();
            _marks.Clear();
            _preview.Source = null;
            _current = null;
            IdleReclaimer.Schedule();
        });
        PickFilter(0);
    }

    /// <summary>挪过、拉过大小，关窗时存一次。</summary>
    private bool _boundsChanged;

    /// <summary>自检开的那一扇：摆在哪不记。</summary>
    private bool _probing;

    /// <summary>照上次记的位置和大小摆（标题栏那一条不在任何一块屏上就不用）。</summary>
    private bool RestoreBounds()
    {
        if (SettingsService.Current.ShotHistoryWindowBounds is not [var x, var y, var width, var height] || width <= 0 || height <= 0 ||
            Microsoft.UI.Windowing.DisplayArea.GetFromRect(
                new Windows.Graphics.RectInt32(x, y, width, Math.Min(height, 40)), Microsoft.UI.Windowing.DisplayAreaFallback.None) is null)
        {
            return false;
        }

        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
        return true;
    }

    /// <summary>
    /// 标题栏那一行（mac 统一工具栏，同全部便签窗口）：左边窗口标题（拖得动的那一块），正中一排筛选，右边搜索框，再右边给系统的三个钮让位。
    /// </summary>
    private (Grid Bar, Grid Drag) BuildTitleBar()
    {
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;
        var bar = new Grid { Height = 48, Padding = new Thickness(16, 0, 8, 0), ColumnSpacing = 12 };
        foreach (var width in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        var drag = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        drag.Children.Add(new TextBlock
        {
            Text = T("截图历史"),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        bar.Children.Add(drag);
        Grid.SetColumn(_filterHost, 1);
        bar.Children.Add(_filterHost);
        // 搜索框：高 28、输入框的底、12 的放大镜 tertiary（同全部便签、翻译历史的搜索框，mac InputBox）
        var field = new Grid
        {
            Height = 28,
            Padding = new Thickness(8, 0, 8, 0),
            ColumnSpacing = 6,
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
        };
        field.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        field.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        field.Children.Add(new FontIcon { Glyph = Glyphs.Search, FontSize = 12, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(_search, 1);
        field.Children.Add(_search);
        // 靠右、最宽 240，窗口窄了跟着让（前一列只管占地方）
        var right = new Grid();
        right.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        right.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1000, GridUnitType.Star), MaxWidth = 240 });
        Grid.SetColumn(field, 1);
        right.Children.Add(field);
        Grid.SetColumn(right, 2);
        bar.Children.Add(right);
        var caption = new Border();
        Grid.SetColumn(caption, 3);
        bar.Children.Add(caption);
        // 系统三个钮占多宽（物理像素）换成 DIP 让出来；窗口挪到另一块屏、改了缩放时重算
        bar.SizeChanged += (_, _) =>
        {
            if (bar.XamlRoot is { } root)
            {
                caption.Width = AppWindow.TitleBar.RightInset / root.RasterizationScale;
            }
        };
        return (bar, drag);
    }

    /// <summary>换筛选（Ctrl+1–4）：那排分段照选的重画一份。点分段换的焦点回到网格上，方向键接着挑图。</summary>
    private void PickFilter(int filter)
    {
        _filter = filter;
        _filterHost.Child = SettingsUi.Segmented(
            new[]
            {
                T("全部"), L10n.Id("shot.history.shots", "截图"), L10n.Id("shot.history.scrolls", "长截图"), L10n.Id("shot.history.recordings", "录制"),
            },
            filter,
            next =>
            {
                _filter = next;
                Rebuild(resetPaging: true);
                _scroll.Focus(FocusState.Programmatic);
            },
            T("筛选"));
        Rebuild(resetPaging: true);
    }

    /// <summary>退到后台时分段里选中的那一段变灰，回来换回强调色（同设置窗，mac 系统分段控件）。</summary>
    private void OnActivated(object sender, Microsoft.UI.Xaml.WindowActivatedEventArgs args)
    {
        if (_filterHost.Child is not Border { Child: StackPanel segments })
        {
            return;
        }

        foreach (var segment in segments.Children.OfType<ToggleButton>())
        {
            SettingsUi.SegmentActive(segment, args.WindowActivationState != WindowActivationState.Deactivated);
        }
    }

    /// <summary>截图功能关掉时收起（mac applyFeatures）。</summary>
    public static void CloseIfOpen() => _current?.Close();

    /// <summary>开着（点了 ×、藏着等真关的不算）。</summary>
    internal static bool IsOpen => _current is { _closeTimer: not { IsRunning: true } };

    /// <summary>从这扇窗口念一句（在这里打开的标注窗口点了「完成」，它自己已经关了）；没开着什么都不做。</summary>
    internal static void Announce(string text)
    {
        if (IsOpen && _current is { } window)
        {
            ScreenReader.AnnounceSettled(window._root, () => text);
        }
    }

    /// <summary>打开（已经开着就拿到前面来）。</summary>
    public static void ShowWindow()
    {
        if (ShotHistory.Instance is not { } history)
        {
            NoticeHost.Show(T("截图历史用不了"), T("数据库没打开"), NoticeTone.Warning);
            return;
        }

        // 刚点了 ×、还藏着等真关：不关了，拿回来
        _current?._closeTimer?.Stop();
        _current ??= new ShotHistoryWindow(history);
        // 最小化着的先还原：Activate 只在任务栏上闪一下（同全部便签窗口）
        if (_current.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter
            {
                State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized,
            } presenter)
        {
            presenter.Restore();
        }

        _current.Activate();
        Log.Info("shots.window");
    }

    /// <summary>--ui-snapshots：开一扇不激活的（左上角，按当前外观新建；出完图由自检关掉）。</summary>
    internal static Window? OpenForProbe()
    {
        if (ShotHistory.Instance is not { } history)
        {
            return null;
        }

        _current?.Close();
        _current = new ShotHistoryWindow(history) { _probing = true };
        _current.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(8, 8, 1000, 640));
        _current.AppWindow.Show(activateWindow: false);
        return _current;
    }

    private void OnHistoryChanged() => Rebuild(resetPaging: false);

    /// <summary>
    /// 刚识出一条的字（复查 A6：原来正在搜时整片重建——缩略图、预览重读，焦点和开着的右键菜单丢，补旧图的那几十分钟每 5 秒闪一次）：
    /// 不在搜就不动；它已经在网格里（别的字段命中的）只换它那一格的摘录；原来不在、现在命中了、落在这一页里才重排（多出一张）。
    /// </summary>
    private void OnTextRead(string id)
    {
        var query = _search.Text.Trim();
        if (query.Length == 0 || _history.Find(id) is not { } item)
        {
            return;
        }

        if (_cards.TryGetValue(id, out var cell))
        {
            ShowExcerpt(cell, item, query);
        }
        else if (Filtered().Take(_shown).Any(listed => listed.Id == id))
        {
            Rebuild(resetPaging: false);
        }
    }

    /// <summary>这一条图里的字折叠后的字节；没识过、没字是 null。</summary>
    private byte[]? TextKey(ShotItem item)
    {
        if (string.IsNullOrEmpty(item.Text))
        {
            return null;
        }

        if (_textKeys.TryGetValue(item.Id, out var known) && string.Equals(known.Text, item.Text, StringComparison.Ordinal))
        {
            return known.Key;
        }

        var key = Search.FoldBytes(item.Text);
        _textKeys[item.Id] = (item.Text, key);
        return key;
    }

    private void OnThumbnailChanged(string id)
    {
        // 图换过了：这一张不接着用，重建一张
        _stale.Add(id);
        Rebuild(resetPaging: false);
    }

    /// <summary>缩略图重做过、下次重排要重建的那几张。</summary>
    private readonly HashSet<string> _stale = new();

    /// <summary>现在这些卡是照哪一套颜色建的。</summary>
    private (ElementTheme, Color) _look;

    private IEnumerable<ShotItem> Filtered()
    {
        var query = _search.Text.Trim();
        return _history.Items.Where(item => Listed(item, _filter, query));
    }

    /// <summary>
    /// 这一条列不列：种类对得上筛选，搜的词都命中——来源、种类（英文界面里打中文也找得到：中文原名也拼进去，同 mac titleResource.chinese）、
    /// 文件名、图里的字（mac ShotHistoryModel.filtered；复查 C14 起不搜日期，mac 也不搜）。
    /// </summary>
    private bool Listed(ShotItem item, int filter, string query)
    {
        var kindMatches = filter switch
        {
            1 => item.Kind == ShotKind.Shot,
            2 => item.Kind == ShotKind.Scroll,
            3 => ShotHistoryRules.IsRecording(item.Kind),
            _ => true,
        };
        if (!kindMatches)
        {
            return false;
        }

        if (query.Length == 0)
        {
            return true;
        }

        var fields = string.Join(
            ' ',
            ShotHistoryRules.Title(item.Kind),
            ShotHistoryRules.ChineseTitle(item.Kind),
            item.Source,
            Path.GetFileName(item.SavedPath ?? item.FilePath ?? string.Empty));
        return ShotHistoryRules.Matches(fields, TextKey(item), query);
    }

    private void Rebuild(bool resetPaging)
    {
        if (resetPaging)
        {
            _shown = PageSize;
        }

        KeepFocus(_groups);
        // 没变的卡接着用：重建的话缩略图要重新解、整片闪一下。换过深浅、强调色的颜色是建的时候取的，那次整片重建
        var look = (_root.ActualTheme, Theme.AccentColor);
        var same = look == _look;
        _look = look;
        var before = new Dictionary<string, (ContentControl Card, Border Mark)>();
        foreach (var (id, card) in _cards)
        {
            if (same && !_stale.Contains(id) && _marks.TryGetValue(id, out var mark))
            {
                before[id] = (card, mark);
            }
        }

        _stale.Clear();
        foreach (var grid in _grids)
        {
            grid.Children.Clear();
        }

        _groups.Children.Clear();
        _headers.Clear();
        _empty.Children.Clear();
        _empty.Visibility = Visibility.Collapsed;
        _grids.Clear();
        _cards.Clear();
        _marks.Clear();
        _listed.Clear();
        _groupSizes.Clear();
        _clearBar.Visibility = _history.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _countLine.Text = ShotHistoryRules.CountLine(_history.Items.Count, SettingsService.Current.ShotHistoryDays);
        var items = Filtered().ToList();
        if (items.Count == 0)
        {
            _empty.Children.Add(EmptyStateNow());
            _empty.Visibility = Visibility.Visible;
            PinHeader();
            Reselect();
            return;
        }

        var today = DateTime.Now;
        foreach (var group in items.Take(_shown).GroupBy(item => LocalTime(item.CreatedAt).Date))
        {
            var header = GroupTitle(ShotHistoryRules.DayTitle(group.Key, today));
            _headers.Add(header);
            _groups.Children.Add(header);
            // 卡片自己排（ShotGridPanel，复查 C8：只有命中图里的字的那张高）；点卡、选中自己管。
            var grid = new ShotGridPanel { ItemWidth = CardWidth };
            var count = 0;
            foreach (var item in group)
            {
                ContentControl card;
                if (before.TryGetValue(item.Id, out var old) && ReferenceEquals(old.Card.Tag, item))
                {
                    card = old.Card;
                    _marks[item.Id] = old.Mark;
                    ShowExcerpt(card, item, _search.Text.Trim());
                }
                else
                {
                    card = Card(item);
                }

                grid.Children.Add(card);
                _cards[item.Id] = card;
                _listed.Add(item);
                count++;
            }

            _groupSizes.Add(count);
            _grids.Add(grid);
            _groups.Children.Add(grid);
        }

        if (items.Count > _shown)
        {
            var more = new Button
            {
                Content = T("再显示 {0} 张", Math.Min(PageSize, items.Count - _shown)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0),
            };
            more.Click += (_, _) =>
            {
                _shown += PageSize;
                Rebuild(resetPaging: false);
            };
            _groups.Children.Add(more);
        }

        // 搜索、换筛选：新的一批从头看（「再显示」、删了几张、来了新的不动）
        if (resetPaging)
        {
            ScrollHome.Reset(_scroll);
        }

        Reselect();
    }

    /// <summary>
    /// 重排之后：删掉的不留在选中里；被筛选、搜索挡着的留着，只是右边不摆它、拷贝和 Delete 也不碰它（一张都没列出来时右边那一栏收起，
    /// mac chosen），换回来照旧选着。
    /// </summary>
    private void Reselect()
    {
        string? Kept(string? id) => id is not null && _history.Find(id) is not null ? id : null;
        var kept = _picked.Where(id => Kept(id) is not null).ToList();
        Apply(kept, Kept(_anchor) ?? kept.FirstOrDefault(), Kept(_cursor) ?? kept.FirstOrDefault());
    }

    /// <summary>这一块马上要拆掉重画：拿着焦点的在它里面就先挪到网格的滚动区上，不然焦点落到标题栏的筛选上，方向键、Delete 就不灵了。</summary>
    private void KeepFocus(Panel panel)
    {
        if (_root.XamlRoot is not { } root)
        {
            return;
        }

        for (var node = FocusManager.GetFocusedElement(root) as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, panel))
            {
                _scroll.Focus(FocusState.Programmatic);
                return;
            }
        }
    }

    /// <summary>组标题：说明档半粗 tertiary、左边缩 10（mac）。</summary>
    private static TextBlock GroupTitle(string text) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = FontWeights.SemiBold,
        Foreground = Theme.TertiaryText(),
        Margin = new Thickness(10, 0, 0, 0),
    };

    private const double StickyHeight = 28;

    /// <summary>吸顶（mac LazyVStack pinnedViews）：写现在滚到的那一组，它自己的标题还露着时不出；下一组的标题顶上来时把它推走。</summary>
    private void PinHeader()
    {
        TextBlock? current = null;
        TextBlock? next = null;
        foreach (var header in _headers)
        {
            if (TopOf(header) >= 0)
            {
                next = header;
                break;
            }

            current = header;
        }

        _sticky.Visibility = current is null ? Visibility.Collapsed : Visibility.Visible;
        if (current is null)
        {
            return;
        }

        _stickyTitle.Text = current.Text;
        _sticky.Translation = new System.Numerics.Vector3(0, (float)Math.Min(0, next is null ? 0 : TopOf(next) - StickyHeight), 0);

        // 标题离滚动区顶边多远；还没排过版的不算滚过去了
        double TopOf(TextBlock header) => header.ActualHeight <= 0
            ? double.MaxValue
            : header.TransformToVisual(_scroll).TransformPoint(new Windows.Foundation.Point(0, 0)).Y - 6;
    }

    /// <summary>
    /// 网格里一条都没有时（照 mac ShotHistoryView.emptyState，复查 A22）：在搜 → 搜不到；历史关着（截图功能或「保留截图历史」）→
    /// 已关闭 + 去设置的入口；别的（这一类没有也算）→ 还没有截图，保留几天照设置说。
    /// </summary>
    private FrameworkElement EmptyStateNow()
    {
        StackPanel empty;
        var days = SettingsService.Current.ShotHistoryDays;
        if (_search.Text.Trim().Length > 0)
        {
            empty = EmptyState.Create(Glyphs.Search, T("没有匹配的截图"), T("换个词试试"));
        }
        else if (!ShotHistory.IsOn)
        {
            empty = EmptyState.Create(Glyphs.History, T("截图历史已关闭"),
                T("在 设置 › 截图 › 截图历史 里打开「保留截图历史」，截图、长截图和录屏录音就会留在这里"));
            var open = new HyperlinkButton { Content = T("打开设置") };
            open.Click += (_, _) => ShellRuntime.Instance?.ShowSettingsItem("screenshot.history");
            // 手型光标（mac pointerStyle(.link)）
            var hand = new CursorHost { HorizontalAlignment = HorizontalAlignment.Center, Children = { open } };
            hand.SetCursor(Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Hand));
            empty.Children.Add(hand);
            // 说明那句最宽 360（mac frame(maxWidth: 360)），加上 EmptyState 自己左右各 24
            empty.MaxWidth = 408;
        }
        else
        {
            empty = EmptyState.Create(Glyphs.History, T("还没有截图"), days > 0
                ? T("截图、长截图和录屏录音都会留在这里，保留 {0} 天", days)
                : T("截图、长截图和录屏录音都会留在这里，一直留着"));
        }

        empty.VerticalAlignment = VerticalAlignment.Top;
        empty.Margin = new Thickness(0, 80, 0, 0);
        return empty;
    }

    /// <summary>
    /// 一张卡（照 mac ShotHistoryView.ShotCard，PLAN-v42 样式对齐）：168 × 112 的圆角 10 底（quaternary 0.4 ≈ Kitty.Fill.Control），
    /// 缩略图按比例放进去、四边让 2、圆角 8；不是截图的左下角一枚黑 0.55 底白字说明档半粗的胶囊角标；选中是 2 宽的强调色描边（不加底）。
    /// 卡片下面 6 一行时间（说明档次要色）；搜的词命中了图里的字时再一行摘录，命中的词标黄底（PLAN-v42 R216；只有这张高，复查 C8）。
    /// 外面一层 ContentControl 拿焦点（方向键挑到它、读屏跟着念），名字是「种类，时间 · 尺寸 · 来源[，摘录]」（mac accessibilityLabel，
    /// 复查 C14），选中时状态是「已选中」。没有悬停底、按下缩小、焦点框（mac 没有；选中描边就是指示，复查 A8 H7）。
    /// </summary>
    private ContentControl Card(ShotItem item)
    {
        var card = new Grid
        {
            Width = CardWidth,
            Height = CardHeight,
            CornerRadius = new CornerRadius(CardRadius),
            Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(15, 0, 0, 0)),
        };
        if (File.Exists(ShotHistory.ThumbnailPath(item.Id)))
        {
            card.Children.Add(new Border
            {
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(CardRadius - 2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Image
                {
                    Stretch = Stretch.Uniform,
                    Source = new BitmapImage
                    {
                        DecodePixelType = DecodePixelType.Logical,
                        DecodePixelWidth = (int)CardWidth,
                        CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                        UriSource = new Uri(ShotHistory.ThumbnailPath(item.Id)),
                    },
                },
            });
        }
        else
        {
            card.Children.Add(new FontIcon
            {
                Glyph = KindGlyph(item.Kind),
                FontSize = 22,
                Foreground = Theme.SecondaryText(),
            });
        }

        if (item.Kind != ShotKind.Shot)
        {
            // 不是截图的左下角一枚胶囊角标（长截图 / 录屏 / 录音 / GIF），mac 黑 0.55、说明档半粗
            card.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock
                {
                    Text = ShotHistoryRules.Title(item.Kind),
                    FontSize = Theme.FontSize("Kitty.FontSize.GroupHeader"),
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                },
            });
        }

        // 选中：强调色 2 宽描边（画在最上面，不挡点击；mac 不加底）
        var mark = new Border
        {
            CornerRadius = new CornerRadius(CardRadius),
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(Theme.AccentColor),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        card.Children.Add(mark);
        _marks[item.Id] = mark;

        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(card);
        stack.Children.Add(new TextBlock
        {
            Text = LocalTime(item.CreatedAt).ToString("t", L10n.Culture),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var cell = new ContentControl
        {
            Width = CardWidth,
            Tag = item,
            Content = stack,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
        };
        ShowExcerpt(cell, item, _search.Text.Trim());
        cell.Tapped += (_, _) => OnCardTapped(cell, item);
        cell.DoubleTapped += (_, _) => Edit(item);
        cell.ContextFlyout = Menu(item);
        cell.CanDrag = true;
        cell.DragStarting += (_, args) => OnDragStarting(item, args, pile: true);
        return cell;
    }

    /// <summary>
    /// 卡片底下那行摘录（搜的词命中了图里的字才有）和读屏念的名字：建卡时、识出这一条的字时（OnTextRead）照现在搜的词重画这一格。
    /// 黄底照 mac systemYellow 分深浅两档（浅 255,204,0、深 255,214,10，透明度同剪贴板透镜 0.35；复查 C14）。
    /// </summary>
    private void ShowExcerpt(ContentControl cell, ShotItem item, string query)
    {
        if (cell.Content is not StackPanel stack)
        {
            return;
        }

        while (stack.Children.Count > 2)
        {
            stack.Children.RemoveAt(2);
        }

        var excerpt = ShotHistoryRules.TextExcerpt(item.Text, query);
        if (excerpt is not null)
        {
            var line = new TextBlock
            {
                Text = excerpt,
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Margin = new Thickness(0, -3, 0, 0),
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var yellow = _root.ActualTheme == ElementTheme.Dark
                ? Color.FromArgb(89, 255, 214, 10)
                : Color.FromArgb(89, 255, 204, 0);
            var highlighter = new TextHighlighter { Background = new SolidColorBrush(yellow) };
            foreach (var (start, length) in Search.HitRanges(excerpt, query))
            {
                highlighter.Ranges.Add(new TextRange { StartIndex = start, Length = length });
            }

            line.TextHighlighters.Add(highlighter);
            stack.Children.Add(line);
        }

        var name = T("{0}，{1}", ShotHistoryRules.Title(item.Kind), Caption(item));
        AutomationProperties.SetName(cell, excerpt is null ? name : T("{0}，{1}", name, excerpt));
    }

    /// <summary>一条的说明（mac ShotHistoryModel.caption）：时间 · 像素尺寸 · 来源。右边信息的第一行、卡片读屏的名字用。</summary>
    internal static string Caption(ShotItem item)
    {
        var parts = new List<string> { LocalTime(item.CreatedAt).ToString("t", L10n.Culture) };
        if (item.PixelWidth > 0)
        {
            parts.Add($"{item.PixelWidth} × {item.PixelHeight}");
        }

        if (!string.IsNullOrEmpty(item.Source))
        {
            parts.Add(item.Source);
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// 第二行（mac ShotHistoryModel.details，复查 A8 H12）：已存到「文件夹」· N 条标注 · 钉过；都没有就是空的（整行收起）。
    /// 文件夹写资源管理器里的名字（「桌面」不是「Desktop」；网络盘上的写路径最后一段，不去问）。
    /// </summary>
    private static string Details(ShotItem item)
    {
        var parts = new List<string>();
        if (item.SavedPath is { Length: > 0 } saved && Path.GetDirectoryName(saved) is { Length: > 0 } folder)
        {
            parts.Add(T("已存到「{0}」", ScreenshotOutput.FolderName(folder)));
        }

        if (item.Annotations.Count > 0)
        {
            parts.Add(T("{0} 条标注", item.Annotations.Count));
        }

        if (item.PinnedAt is not null)
        {
            parts.Add(T("钉过"));
        }

        return string.Join(" · ", parts);
    }

    private static bool IsDown(Windows.System.VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    /// <summary>点一张：单点只选它、Ctrl 点加选或去掉、Shift 点从锚点连过去（ShotHistoryRules.Click）。焦点挪到这张上（搜索框里的方向键不再挡着）。</summary>
    private void OnCardTapped(ContentControl cell, ShotItem item)
    {
        cell.Focus(FocusState.Pointer);
        var (picked, anchor) = ShotHistoryRules.Click(
            Ids(), _picked, _anchor, item.Id, IsDown(Windows.System.VirtualKey.Control), IsDown(Windows.System.VirtualKey.Shift));
        Apply(picked, anchor, item.Id);
    }

    private List<string> Ids() => _listed.Select(item => item.Id).ToList();

    /// <summary>换选中：描边跟着换，右边换成单条的详情或「已选 N 项」，没选中就收起；刚点到、挪到的那张滚进视野（已经看得见的不动，mac）。</summary>
    private void Apply(IEnumerable<string> picked, string? anchor, string? cursor)
    {
        var next = picked.ToList();
        var moved = cursor is not null && cursor != _cursor;
        _picked.Clear();
        _picked.UnionWith(next);
        _anchor = anchor;
        _cursor = cursor;
        var items = PickedItems();
        _detailPane.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (moved && _cards.TryGetValue(cursor!, out var target))
        {
            if (target.ActualHeight <= 0)
            {
                _scroll.UpdateLayout();
            }

            // 上面多留吸顶标题那么高，不然滚上来的那张压在它底下。当场到位（mac scrollTo 没带动画）：按着方向键连着走时滑动会落在后面
            target.StartBringIntoView(new BringIntoViewOptions
            {
                AnimationDesired = false,
                TargetRect = new Windows.Foundation.Rect(0, -StickyHeight, CardWidth, target.ActualHeight + StickyHeight),
            });
        }

        foreach (var (id, mark) in _marks)
        {
            var isPicked = _picked.Contains(id);
            mark.Visibility = isPicked ? Visibility.Visible : Visibility.Collapsed;
            if (_cards.TryGetValue(id, out var cell))
            {
                AutomationProperties.SetItemStatus(cell, isPicked ? T("已选中") : string.Empty);
            }
        }

        if (items.Count > 1)
        {
            SelectMany(items);
        }
        else
        {
            Select(items.FirstOrDefault());
        }
    }

    /// <summary>选中的几张，按列出来的顺序；被筛选、搜索挡着的不算（mac chosen）。右边那一栏、拷贝、存储、Delete 都看它。</summary>
    private List<ShotItem> PickedItems() => _listed.Where(item => _picked.Contains(item.Id)).ToList();

    /// <summary>对着 item 做一件事时管哪几张：它是选着的好几张之一就是那几张，别的时候是 null（只管它自己）。</summary>
    private List<ShotItem>? ManyWith(ShotItem item)
        => _picked.Contains(item.Id) && PickedItems() is { Count: > 1 } many ? many : null;

    /// <summary>正好选着一张时是它。</summary>
    private ShotItem? OnlyPicked() => PickedItems() is [var only] ? only : null;

    /// <summary>右边：大预览、两行信息、这一条能做的操作。</summary>
    private void Select(ShotItem? item)
    {
        KeepFocus(_actions);
        _actions.Children.Clear();
        _previewCount.Visibility = Visibility.Collapsed;
        _infoTime.Visibility = Visibility.Visible;
        if (item is null)
        {
            _preview.Source = null;
            _previewGlyph.Visibility = Visibility.Collapsed;
            _infoTime.Text = string.Empty;
            _infoState.Text = string.Empty;
            return;
        }

        var previewPath = File.Exists(ShotHistory.ComposedPath(item.Id)) ? ShotHistory.ComposedPath(item.Id)
            : File.Exists(ShotHistory.ImagePath(item.Id)) ? ShotHistory.ImagePath(item.Id)
            : File.Exists(ShotHistory.ThumbnailPath(item.Id)) ? ShotHistory.ThumbnailPath(item.Id)
            : null;
        // 还是那张图（存储、改收藏之后重排一遍）就不换：换一次先空一下再出来
        var stamp = previewPath is null ? null : $"{previewPath}|{File.GetLastWriteTimeUtc(previewPath).Ticks}";
        if (stamp is null || _preview.Source is null || stamp != _previewStamp)
        {
            _preview.Source = previewPath is null
                ? null
                : new BitmapImage
                {
                    DecodePixelType = DecodePixelType.Logical,
                    DecodePixelWidth = 248,
                    CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                    UriSource = new Uri(previewPath),
                };
        }

        _previewStamp = stamp;
        // 没有图（录音、文件不在了）时画种类符号（复查 A8 H10）
        _previewGlyph.Glyph = KindGlyph(item.Kind);
        _previewGlyph.FontSize = 28;
        _previewGlyph.Visibility = previewPath is null ? Visibility.Visible : Visibility.Collapsed;

        _infoTime.Text = Caption(item);
        _infoState.Text = Details(item);
        _infoState.FontSize = Theme.FontSize("Kitty.FontSize.Meta");
        _infoState.Visibility = _infoState.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var action in Actions(item))
        {
            _actions.Children.Add(ActionButton(action));
        }
    }

    /// <summary>选着两张以上：预览那块里两张叠着的符号和「已选 N 项」，下面各几个一共多大、能一起做的四件（同 mac many）。</summary>
    private void SelectMany(List<ShotItem> items)
    {
        KeepFocus(_actions);
        _actions.Children.Clear();
        _preview.Source = null;
        _previewGlyph.Glyph = Glyphs.Stack;
        _previewGlyph.FontSize = 33;
        _previewGlyph.Visibility = Visibility.Visible;
        _previewCount.Text = T("已选 {0} 项", items.Count);
        _previewCount.Visibility = Visibility.Visible;
        _infoTime.Visibility = Visibility.Collapsed;
        // 小结比单条的第二行大一档（mac 12 / 11）
        _infoState.FontSize = Theme.FontSize("Kitty.FontSize.Subtitle");
        _infoState.Text = ShotHistoryRules.Summary(
            items.Select(item => (item.Kind, ShotHistoryRules.IsRecording(item.Kind) ? 0 : item.Bytes)).ToList());
        _infoState.Visibility = Visibility.Visible;
        if (items.Any(item => ShotHistoryRules.IsRecording(item.Kind)))
        {
            _ = AddRecordingSizesAsync(items);
        }

        // 右边那列不带条数（同单条的叫法；条数只在右键菜单里写，复查 A8 H23）
        foreach (var action in ManyActions(items, menu: false))
        {
            _actions.Children.Add(ActionButton(action));
        }
    }

    /// <summary>小结里加上录制那几条多大：要去看文件，可能在断了的网络盘上，不在界面线程上看；看完还选着同样这几张才写。</summary>
    private async Task AddRecordingSizesAsync(List<ShotItem> items)
    {
        var sizes = await Task.Run(() => items.Select(item => (item.Kind, SizeOf(item))).ToList());
        if (PickedItems().SequenceEqual(items))
        {
            _infoState.Text = ShotHistoryRules.Summary(sizes);
        }
    }

    /// <summary>占多大：录制的看文件本身，截图看原图 + 缩略图。</summary>
    private static long SizeOf(ShotItem item)
    {
        if (!ShotHistoryRules.IsRecording(item.Kind))
        {
            return item.Bytes;
        }

        try
        {
            return item.FilePath is { } path && File.Exists(path) ? new FileInfo(path).Length : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static Button ActionButton((string Glyph, string Title, string? Key, Action Run, bool Enabled, bool Danger) action)
    {
        // mac 的 plain 按钮（复查 A8 H14）：没有内边距、没有悬停 / 按下的底，一行就是图标 + 字 + 右边的键
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = clear,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            MinHeight = 0,
            // 点了不拿走焦点：方向键接着挑图（mac 的按钮也不拿）
            AllowFocusOnInteraction = false,
            IsEnabled = action.Enabled,
            Content = ActionContent(action.Glyph, action.Title, action.Key, action.Enabled, action.Danger),
        };
        foreach (var resource in new[]
                 {
                     "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ButtonBackgroundDisabled",
                     "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "ButtonBorderBrushDisabled",
                 })
        {
            button.Resources[resource] = clear;
        }

        AutomationProperties.SetName(button, action.Title);
        if (action.Key is { } key)
        {
            AutomationProperties.SetAcceleratorKey(button, key);
        }

        button.Click += (_, _) => action.Run();
        return button;
    }

    /// <summary>
    /// 右键菜单：每次打开现排——右键点的是多选里的一张就是整批的那四件，点在选中外面的那张只管它自己、不动选中（同 mac）。
    /// 先放一份单条的（空菜单不弹）。
    /// </summary>
    private MenuFlyout Menu(ShotItem item)
    {
        var menu = new MenuFlyout();
        Fill(menu, Actions(item));
        menu.Opening += (_, _) =>
            Fill(menu, ManyWith(item) is { } many ? ManyActions(many, menu: true) : Actions(item));
        return menu;
    }

    private static void Fill(MenuFlyout menu, List<(string Glyph, string Title, string? Key, Action Run, bool Enabled, bool Danger)> actions)
    {
        menu.Items.Clear();
        // 图标和键位只写在窗口右边那一列（mac 的右键菜单两样都没有）
        foreach (var (glyph, title, _, action, enabled, danger) in actions)
        {
            if (glyph == Glyphs.Gif)
            {
                // 右键里是三档的子菜单，右边那一列直接按上次那档转（PLAN-v76，同 mac）
                menu.Items.Add(GifService.Menu(action));
                continue;
            }

            var entry = new MenuFlyoutItem { Text = title, IsEnabled = enabled };
            if (danger)
            {
                entry.Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
                // 删除前一条分隔线（mac Divider，复查 A8 H24）
                if (menu.Items.Count > 0)
                {
                    menu.Items.Add(new MenuFlyoutSeparator());
                }
            }

            entry.Click += (_, _) => action();
            menu.Items.Add(entry);
        }
    }

    /// <summary>
    /// 一条能做的操作（右边那一列和右键菜单是同一份），后面写着它的键。顺序、叫法照 mac（复查 A8 H16 / H17）：录制的是打开、拷贝、共享…、
    /// 上传并拷贝链接（截图功能关着时没有）、转成 GIF、压缩（压缩出来的那段没有）、修剪…、在资源管理器中显示、删除；没存成文件的「在资源管理器中显示」灰着（mac hasFile）；删除就叫「删除」（不问，放得回来）。
    /// </summary>
    private List<(string Glyph, string Title, string? Key, Action Run, bool Enabled, bool Danger)> Actions(ShotItem item)
    {
        var reveal = (Glyphs.Folder, T("在资源管理器中显示"), (string?)"Ctrl+Shift+R", (Action)(() => Reveal(item)), HasFile(item), false);
        var delete = (Glyphs.Delete, T("删除"), (string?)"Delete", (Action)(() => Forget(new[] { item })), true, true);
        if (ShotHistoryRules.IsRecording(item.Kind))
        {
            var recording = new List<(string Glyph, string Title, string? Key, Action Run, bool Enabled, bool Danger)>
            {
                (Glyphs.OpenVideo, T("打开"), "Enter", () => Open(item), true, false),
                (Glyphs.Copy, T("拷贝"), "Ctrl+C", () => CopyFile(item), true, false),
                (Glyphs.Share, T("共享…"), null, () => _ = ShareAsync(item), true, false),
            };
            if (Features.IsOn(Feature.Screenshot))
            {
                recording.Add((Glyphs.Upload, T("上传并拷贝链接"), null, () => _ = UploadAsync(item), true, false));
            }

            // 录屏的转 GIF / 压缩（第四轮体检 U1）：以前只在角落卡上（卡滑走就找不到）和托盘里「最近录的那一段」。
            if (item.Kind == ShotKind.Video)
            {
                // 名字同 mac「转成 GIF」「压缩」，不置灰（同一段正忙时点了说「这一段还没做完」，PLAN-v43）
                recording.Add((Glyphs.Gif, T("转成 GIF"), null, () => ConvertRecording(item, gif: true), true, false));
                // 压缩出来的那段不再压（同 mac VideoJob.available，PLAN-v42）
                if (!CompressionRules.IsCompressed(item.FilePath))
                {
                    recording.Add((Glyphs.Compress, T("压缩"), null, () => ConvertRecording(item, gif: false), true, false));
                }

                // 修剪首尾（PLAN-v43 R225，mac 第七轮体检 N5，符号同 mac 的剪刀）
                recording.Add((Glyphs.Cut, T("修剪…"), null, () => TrimRecording(item), true, false));
            }

            recording.Add(reveal);
            recording.Add(delete);
            return recording;
        }

        var actions = new List<(string Glyph, string Title, string? Key, Action Run, bool Enabled, bool Danger)>
        {
            (Glyphs.Annotate, T("改标注"), "Enter", () => Edit(item), true, false),
            (Glyphs.Copy, T("拷贝"), "Ctrl+C", () => _ = CopyAsync(item), true, false),
            (Glyphs.Save, ScreenshotOutput.SaveTitle, "Ctrl+S", () => _ = SaveAsync(item, saveAs: false), true, false),
            (Glyphs.SaveAs, T("另存为…"), "Ctrl+Shift+S", () => _ = SaveAsync(item, saveAs: true), true, false),
            (Glyphs.Share, T("共享…"), null, () => _ = ShareAsync(item), true, false),
            (Glyphs.Pin, T("钉到屏幕"), "P", () => _ = PinAsync(item), true, false),
            (Glyphs.Ocr, T("识字并拷贝"), "Ctrl+O", () => _ = RecognizeAsync(item), true, false),
            reveal,
            delete,
        };
        if (Features.IsOn(Feature.Screenshot))
        {
            // 上传并拷贝链接（PLAN-v51）：在「共享…」下面，同 mac
            actions.Insert(
                actions.FindIndex(action => action.Glyph == Glyphs.Share) + 1,
                (Glyphs.Upload, T("上传并拷贝链接"), null, () => _ = UploadAsync(item), true, false));
        }

        return actions;
    }

    /// <summary>有没有文件可以在资源管理器里选中（录制的那个文件、存过的那份；mac hasFile 只看有没有记着，不在了点了再说）。</summary>
    private static bool HasFile(ShotItem item) => (item.FilePath ?? item.SavedPath) is { Length: > 0 };

    /// <summary>
    /// 选着好几张时能一起做的（同 mac）：拷贝成几个文件、一条条存到截图文件夹、在资源管理器里选中、删除。右边那一列不带条数（menu 是 false），
    /// 右键菜单带（「拷贝 N 项」「存储 N 项到「文件夹」」「删除 N 项」，复查 A8 H23 / H24）。
    /// </summary>
    private List<(string Glyph, string Title, string? Key, Action Run, bool Enabled, bool Danger)> ManyActions(List<ShotItem> items, bool menu)
    {
        var count = items.Count;
        return new()
        {
            (Glyphs.Copy, menu ? T("拷贝 {0} 项", count) : T("拷贝"), "Ctrl+C", () => _ = CopyManyAsync(items), true, false),
            (Glyphs.Save, menu ? T("存储 {0} 项到「{1}」", count, ScreenshotOutput.SaveFolderName) : ScreenshotOutput.SaveTitle,
                "Ctrl+S", () => _ = SaveManyAsync(items), items.Any(item => !ShotHistoryRules.IsRecording(item.Kind)), false),
            (Glyphs.Folder, T("在资源管理器中显示"), "Ctrl+Shift+R", () => RevealMany(items), true, false),
            (Glyphs.Delete, menu ? T("删除 {0} 项", count) : T("删除"), "Delete", () => Forget(items), true, true),
        };
    }

    /// <summary>
    /// 一行操作（mac row，复查 A8 H14）：图标 13 + 名字，右边是它的键（tertiary）；名字和键同一个字号（正文档），图标到字、字到键 6。
    /// 置灰的那行整行变淡。
    /// </summary>
    private static Grid ActionContent(string glyph, string title, string? key, bool enabled, bool danger)
    {
        var foreground = danger ? Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28)) : null;
        var row = new Grid { ColumnSpacing = 6, Opacity = enabled ? 1 : 0.4 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new FontIcon { Glyph = glyph, FontSize = 13 };
        var text = new TextBlock { Text = title, FontSize = Theme.FontSize("Kitty.FontSize.Body"), TextTrimming = TextTrimming.CharacterEllipsis };
        if (foreground is not null)
        {
            icon.Foreground = foreground;
            text.Foreground = foreground;
        }

        Grid.SetColumn(text, 1);
        row.Children.Add(icon);
        row.Children.Add(text);
        if (key is not null)
        {
            var cap = new TextBlock
            {
                Text = key,
                FontSize = Theme.FontSize("Kitty.FontSize.Body"),
                Foreground = Theme.TertiaryText(),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0),
            };
            Grid.SetColumn(cap, 2);
            row.Children.Add(cap);
        }

        return row;
    }

    /// <summary>
    /// 历史里的录屏转 GIF / 压缩（同角落卡、托盘那两项；进度和结果在轻提示里）。onLine：从晾衣绳上点的，做好的那份也挂上绳子；
    /// 历史窗口里点的只进历史（mac fc2d046f）。
    /// </summary>
    internal static void ConvertRecording(ShotItem item, bool gif, bool onLine = false) => _ = WithFileAsync(item, file =>
        _ = gif ? GifService.ConvertAsync(file, showCard: onLine) : CompressionService.CompressAsync(file, showCard: onLine));

    /// <summary>历史里的录屏「修剪…」（同角落卡、晾衣绳）：开修剪窗口，选好了另存「… 修剪版」。onLine 同 ConvertRecording。</summary>
    internal static void TrimRecording(ShotItem item, bool onLine = false)
        => _ = WithFileAsync(item, file => _ = VideoTrimWindow.ShowAsync(file, showCard: onLine));

    /// <summary>存着的那个文件（录制的、存过的）还在就拿它做 run，不在了说一声。看在不在不占界面线程（ShotHistory.FileExistsAsync）。</summary>
    private static async Task WithFileAsync(ShotItem item, Action<string> run)
    {
        if (await ShotHistory.FileExistsAsync(item) && (item.FilePath ?? item.SavedPath) is { } path)
        {
            run(path);
        }
        else
        {
            NoticeHost.ShowWith(T("文件已经不在了"), string.Empty, NoticeTone.Warning, Glyphs.MissingFolder, null);
        }
    }

    /// <summary>双击：截图的改标注（开标注窗口，改完回写这一条）；录制的用默认程序打开。</summary>
    internal static void Open(ShotItem item)
    {
        if (!ShotHistoryRules.IsRecording(item.Kind))
        {
            ScreenshotSession.StartEditing(item);
            return;
        }

        _ = WithFileAsync(item, path =>
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                {
                    UseShellExecute = true,
                });
            }
            catch (Exception ex)
            {
                Log.Warn($"shots.open-failed {ex.GetType().Name}");
                NoticeHost.Show(T("打不开这个文件"), ErrorText.For(ex), NoticeTone.Error);
            }
        });
    }

    /// <summary>
    /// 成品（画了标注的那张；没画就是原图）。等它回写完再读（刚打上的码还在往盘上写）；在线程池上读：长截图几十 MB（复查 A5）。
    /// </summary>
    private static async Task<byte[]?> ReadAsync(ShotItem item)
    {
        if (ShotHistory.Instance is { } history)
        {
            await history.WritesDone(item.Id);
        }

        var png = await Task.Run(() => ShotHistory.ReadOutput(item.Id));
        if (png is not null)
        {
            ShotHistory.RememberSource(png, item.Source);
        }

        return png;
    }

    /// <summary>成品；没了就说一声、交回 null。</summary>
    internal static async Task<byte[]?> OutputAsync(ShotItem item)
    {
        var png = await ReadAsync(item);
        if (png is null)
        {
            Missing();
        }

        return png;
    }

    /// <summary>历史里那条的原图读不出来（盘上被清了、坏了，mac missingShot）。</summary>
    private static void Missing() => NoticeHost.Show(T("这张图已经不在了"), T("历史里的原图被清掉了"), NoticeTone.Warning);

    /// <summary>双击、「改标注」、Enter：选中它再开（mac edit）。</summary>
    private void Edit(ShotItem item)
    {
        Apply(new[] { item.Id }, item.Id, item.Id);
        Open(item);
    }

    internal static async Task CopyAsync(ShotItem item)
    {
        // PNG 当场进剪贴板、DIB 晚点给（ScreenshotOutput.CopyPngAsync）
        if (await OutputAsync(item) is not { } png)
        {
            return;
        }

        // 同框选后的拷贝（PLAN-v15）：设置里选了 PNG 文件时拷的是拖出去的那一份，只在那时才做它。
        var file = SettingsService.Current.ScreenshotCopyAs == "file" ? await DragFileAsync(item) : null;
        await ScreenshotOutput.CopyPngAsync(
            png, item.PixelWidth, item.PixelHeight, source: T("截图历史"), existingFile: file, scale: item.Scale,
            preview: ScreenshotOutput.NoticeImage(ShotHistory.ThumbnailPath(item.Id)));
    }

    /// <summary>上传并拷贝链接（PLAN-v51，截图历史、晾衣绳）：传的是成品（没画标注时就是原图）；录制的传那个文件（PLAN-v76）。</summary>
    internal static async Task UploadAsync(ShotItem item)
    {
        if (ShotHistoryRules.IsRecording(item.Kind))
        {
            await WithFileAsync(item, file => _ = ShotUploader.RunFileAsync(file, ScreenshotOutput.NoticeImage(ShotHistory.ThumbnailPath(item.Id))));
            return;
        }

        if (await OutputAsync(item) is not { } png)
        {
            return;
        }

        await ShotUploader.RunAsync(png, item.Scale);
    }

    internal static void CopyFile(ShotItem item) => _ = WithFileAsync(item, path =>
    {
        // 不标成自己写的：和在资源管理器里拷贝文件一样进剪贴板历史（mac recordFiles）
        if (ClipboardWriter.WriteFiles(new[] { path }))
        {
            NoticeHost.ShowWithImage(T("已复制{0}", ShotHistoryRules.Title(item.Kind)), Path.GetFileName(path), NoticeTone.Success,
                ScreenshotOutput.NoticeImage(ShotHistory.ThumbnailPath(item.Id)));
        }
        else
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
        }
    });

    private async Task SaveAsync(ShotItem item, bool saveAs)
    {
        if (await OutputAsync(item) is not { } png)
        {
            return;
        }

        var path = saveAs
            ? await ScreenshotOutput.SavePngAsAsync(AppWindow, png, item.Scale, item.Source)
            : await ScreenshotOutput.QuickSavePngAsync(png, scale: item.Scale, app: item.Source);
        if (path is not null)
        {
            _history.MarkSaved(item.Id, path);
        }
    }

    /// <summary>「共享…」（PLAN-v29 S4）：系统的共享面板挂在这扇窗口上，给拖出去的那一份（录制的就是那个文件）。</summary>
    private async Task ShareAsync(ShotItem item)
    {
        if (await DragFileAsync(item) is not { } path)
        {
            NoticeHost.ShowWith(T("文件已经不在了"), string.Empty, NoticeTone.Warning, Glyphs.MissingFolder, null);
            return;
        }

        ShareSheet.Show(WinRT.Interop.WindowNative.GetWindowHandle(this), new[] { path });
    }

    /// <summary>
    /// 「清空历史…」（PLAN-v29 S3，mac a42b9b3e）：和 设置 › 截图 › 截图历史「现在清空…」同一句确认；整个历史、不看搜索和筛选，
    /// 存到文件夹里的文件、录制文件不动。
    /// </summary>
    private async Task ClearAsync()
    {
        if (_history.Items.Count == 0)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = T("清空截图历史？"),
            Content = T("{0} 条历史连同留着的原图一起删掉，不能撤销；已经存到文件夹里的文件不动。", _history.Items.Count),
            PrimaryButtonText = T("清空"),
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _root.XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        _picked.Clear();
        _anchor = null;
        _cursor = null;
        _history.Clear();
        NoticeHost.Show(T("已清空截图历史"), string.Empty, NoticeTone.Success);
    }

    /// <summary>钉回当初框的那一块；没记位置、那块屏已经不在了的钉在鼠标那块屏正中（PinHost.Restore）。</summary>
    internal static async Task PinAsync(ShotItem item)
    {
        if (await OutputAsync(item) is not { } png)
        {
            return;
        }

        PinHost.Restore(png, item.Frame, item.Scale);
        ShotHistory.Instance?.MarkPinned(item.Id);
    }

    private static async Task RecognizeAsync(ShotItem item)
    {
        // 认的是成品：看到什么认什么（同 mac）
        if (await OutputAsync(item) is not { } png)
        {
            return;
        }

        if (await ImageCodec.PngToBgraAsync(png) is not { } image)
        {
            Missing();
            return;
        }

        // 有二维码 / 条码就拷码的内容，不再识字（REVIEW R105，同 mac 截图历史的识字）；认码不用识字组件
        if (await OcrService.SayIfSlowAsync(OcrService.CopyBarcodesAsync(image.Bgra, image.Width, image.Height)))
        {
            return;
        }

        if (!OcrService.HasEngine)
        {
            OcrService.ShowMissing();
            return;
        }

        try
        {
            var (text, lines) = await OcrService.SayIfSlowAsync(OcrService.RecognizeAsync(
                image.Bgra, image.Width, image.Height, joined: SettingsService.Current.OcrJoinLines));
            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            if (OcrService.CopyText(text))
            {
                TextProofWindow.NotifyCopied(text, Task.FromResult<byte[]?>(png), image.Width, image.Height, lines);
            }
        }
        catch (Exception ex)
        {
            Log.Error("shots.ocr-failed", ex);
            OcrService.ShowFailed();
        }
    }

    internal static void Reveal(ShotItem item)
    {
        if (!HasFile(item))
        {
            NoticeHost.Show(T("这张还没存成文件，先存储一下"), string.Empty, NoticeTone.Normal);
            return;
        }

        _ = WithFileAsync(item, path =>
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
            catch
            {
                // 打不开资源管理器就算了。
            }
        });
    }

    /// <summary>
    /// 删掉几条（右边那列、右键、Delete、晾衣绳卡片上的「从历史里删掉」）：不问，提示上「撤销」放回来——历史窗口开着时由它放、顺手选中，
    /// 窗口里也能按 Ctrl+Z（mac delete + shotDeleted）。
    /// </summary>
    internal static void Forget(IReadOnlyCollection<ShotItem> items)
    {
        if (ShotHistory.Instance is not { } history || items.Count == 0)
        {
            return;
        }

        history.Remove(items.Select(item => item.Id).ToList(), undoable: true);
        NoticeHost.ShowWith(T("已删除 {0} 条", items.Count), string.Empty, NoticeTone.Normal, Glyphs.Delete, null, new NoticeAction(T("撤销"), () =>
        {
            if (_current is { } window)
            {
                window.UndoDelete();
            }
            else if (history.UndoRemove().Count > 0 && ScreenReader.IsOn)
            {
                // 历史窗口关着，屏上看不出放回来了：读屏开着时借提示念一句（mac 只播报；播报要挂在一扇开着的窗口上，这时只有提示那扇）
                NoticeHost.Show(T("已恢复"), string.Empty, NoticeTone.Normal);
            }
        }));
    }

    /// <summary>把最近删的那一批放回来、选中（mac undoDelete）；没有能放回来的什么都不做。放回来的被搜索词、筛选挡着看不见时说一声。</summary>
    private void UndoDelete()
    {
        var ids = _history.UndoRemove();
        if (ids.Count == 0)
        {
            return;
        }

        var visible = Filtered().Select((item, index) => (item.Id, Index: index)).Where(entry => ids.Contains(entry.Id)).ToList();
        if (visible.Count == 0)
        {
            Apply(ids, null, null);
            NoticeHost.Show(T("已恢复 {0} 条，被搜索或筛选挡住了", ids.Count), string.Empty, NoticeTone.Normal);
            return;
        }

        // 排在这一页后面的：多排几张，露得出来
        if (visible[^1].Index >= _shown)
        {
            _shown = visible[^1].Index + 1;
            Rebuild(resetPaging: false);
        }

        Apply(visible.Select(entry => entry.Id), visible[0].Id, visible[0].Id);
        ScreenReader.AnnounceSettled(_root, () => T("已恢复"));
    }

    // ---- 按键（照 mac 933c1dd9；先于网格看到，方向键不让滚动区拿去滚）

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = IsDown(Windows.System.VirtualKey.Control);
        var shift = IsDown(Windows.System.VirtualKey.Shift);
        // 在搜索框里打字时，方向键、Enter、Delete、Ctrl+C / A / Z 都让给它；焦点在按钮、筛选上时只让出按得动它们的那几个（方向键、Enter、空格）。
        var key = e.Key;
        var busy = e.OriginalSource is TextBox || (e.OriginalSource is ButtonBase &&
            (Direction(key) is not null || key is Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space));
        if (control && key is >= Windows.System.VirtualKey.Number1 and <= Windows.System.VirtualKey.Number4)
        {
            PickFilter(key - Windows.System.VirtualKey.Number1);
        }
        else if (control && key == Windows.System.VirtualKey.F)
        {
            _search.Focus(FocusState.Keyboard);
            _search.SelectAll();
        }
        else if (control && key == Windows.System.VirtualKey.S)
        {
            SaveSelection(saveAs: shift);
        }
        else if (control && !shift && key == Windows.System.VirtualKey.O)
        {
            WithSingleImage(item => _ = RecognizeAsync(item));
        }
        else if (control && shift && key == Windows.System.VirtualKey.R)
        {
            // 一张都没选时不动（mac 那几个钮这时不在）
            if (PickedItems() is { Count: > 0 } picked)
            {
                RevealMany(picked);
            }
        }
        else if (!control && !shift && key == Windows.System.VirtualKey.Enter && ReferenceEquals(e.OriginalSource, _search) &&
                 OnlyPicked() is { } found)
        {
            // 搜索框里 Enter 也打开选中的那张（mac ↩ 不看光标在哪）
            Edit(found);
        }
        else if (busy)
        {
            // 搜索框里 Esc 先清掉搜的字，再按回到网格
            if (key != Windows.System.VirtualKey.Escape || !ReferenceEquals(e.OriginalSource, _search))
            {
                return;
            }

            if (_search.Text.Length > 0)
            {
                _search.Text = string.Empty;
            }
            else
            {
                _scroll.Focus(FocusState.Programmatic);
            }
        }
        else if (!control && !shift && key == Windows.System.VirtualKey.P)
        {
            // 钉图是单键（同截图时的钉图，mac T；Ctrl+P 是各处留给打印的）
            WithSingleImage(item => _ = PinAsync(item));
        }
        else if (control && key == Windows.System.VirtualKey.A)
        {
            Apply(Ids(), _listed.FirstOrDefault()?.Id, _cursor);
        }
        else if (control && !shift && key == Windows.System.VirtualKey.Z)
        {
            UndoDelete();
        }
        else if (control && key == Windows.System.VirtualKey.C)
        {
            CopySelection();
        }
        else if (!control && key == Windows.System.VirtualKey.Enter && OnlyPicked() is { } item)
        {
            Edit(item);
        }
        else if (!control && key is Windows.System.VirtualKey.Delete or Windows.System.VirtualKey.Back && PickedItems() is { Count: > 0 } doomed)
        {
            Forget(doomed);
        }
        else if (!control && Direction(key) is { } step)
        {
            Move(step.Dx, step.Dy, shift);
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private static (int Dx, int Dy)? Direction(Windows.System.VirtualKey key) => key switch
    {
        Windows.System.VirtualKey.Left => (-1, 0),
        Windows.System.VirtualKey.Right => (1, 0),
        Windows.System.VirtualKey.Up => (0, -1),
        Windows.System.VirtualKey.Down => (0, 1),
        _ => null,
    };

    /// <summary>方向键挑图（一行几张按网格宽度量）；按着 Shift 是连着选。挪到的那张滚进眼前、拿到焦点（读屏跟着念）。</summary>
    private void Move(int dx, int dy, bool shift)
    {
        var ids = Ids();
        // 从锚点出发，没有锚点从选中的第一张（mac move）
        var current = (_anchor ?? _listed.FirstOrDefault(item => _picked.Contains(item.Id))?.Id) is { } from ? ids.IndexOf(from) : -1;
        // 一行几张和 ShotGridPanel 排的一样算
        var columns = ShotGridPanel.ColumnsFor(_grids.FirstOrDefault()?.ActualWidth ?? 0, CardWidth);
        if (ShotHistoryRules.Moved(current < 0 ? null : current, dx, dy, _groupSizes, columns) is not { } next)
        {
            return;
        }

        var target = ids[next];
        // 先给焦点再换选中：拿到焦点时系统自己也会滚一下，后说的那次（Apply 里给吸顶的标题留了地方）算数
        if (_cards.TryGetValue(target, out var cell))
        {
            cell.Focus(FocusState.Keyboard);
        }

        if (shift)
        {
            // 从锚点连过去、和选着的并起来，锚点跟着走（mac：往回按不会去掉）
            Apply(_picked.Union(ShotHistoryRules.Span(ids, Math.Max(current, 0), next)), target, target);
        }
        else
        {
            Apply(new[] { target }, target, target);
        }
    }

    /// <summary>只对「正好选着一张截图」做的（钉图、识字）。</summary>
    private void WithSingleImage(Action<ShotItem> run)
    {
        if (OnlyPicked() is { } item && !ShotHistoryRules.IsRecording(item.Kind))
        {
            run(item);
        }
    }

    private void CopySelection()
    {
        var items = PickedItems();
        if (items.Count > 1)
        {
            _ = CopyManyAsync(items);
        }
        else if (items.Count == 1 && ShotHistoryRules.IsRecording(items[0].Kind))
        {
            CopyFile(items[0]);
        }
        else if (items.Count == 1)
        {
            _ = CopyAsync(items[0]);
        }
    }

    private void SaveSelection(bool saveAs)
    {
        var items = PickedItems();
        if (items.Count > 1 && !saveAs)
        {
            _ = SaveManyAsync(items);
        }
        else if (items.Count == 1 && !ShotHistoryRules.IsRecording(items[0].Kind))
        {
            _ = SaveAsync(items[0], saveAs);
        }
    }

    // ---- 拖出去、一起拷贝 / 存储 / 显示 / 删除

    /// <summary>
    /// 这一条拖出去 / 一起拷贝 / 共享时给哪个文件（照 mac ShotHistory.dragFile）：录制的就是那个文件；
    /// 别的一律把成品 PNG（原图 + 标注）按设置存成 PNG / JPG、按 100% 缩（PLAN-v29 S5，缩放用条目记的）写一份到临时文件夹
    /// （history\&lt;编号&gt;\&lt;成品的时刻&gt;\&lt;格式&gt;），写过的直接用。存过盘的只借那个文件名、不给那个文件：存完又打了码的话，
    /// 那个文件里还是没打码的。没有返回 null。
    /// </summary>
    internal static async Task<string?> DragFileAsync(ShotItem item)
    {
        if (ShotHistoryRules.IsRecording(item.Kind))
        {
            return await ShotHistory.FileExistsAsync(item) ? item.FilePath : null;
        }

        if (ShotHistory.Instance is { } history)
        {
            await history.WritesDone(item.Id);
        }

        var source = File.Exists(ShotHistory.ComposedPath(item.Id)) ? ShotHistory.ComposedPath(item.Id) : ShotHistory.ImagePath(item.Id);
        if (!File.Exists(source))
        {
            return null;
        }

        try
        {
            // 每条一个子文件夹：同一秒截的两张名字一样，放一起会互相顶掉（启动时整个清掉）。成品的时刻、格式各放一层：改过标注、换了设置不拿
            // 旧的那份顶替，也不动正被别的程序拿着的旧文件
            var format = ScreenshotOutput.Format;
            var folder = Path.Combine(ScreenshotOutput.TempFolder, "history", item.Id,
                File.GetLastWriteTimeUtc(source).Ticks.ToString("x", CultureInfo.InvariantCulture), format.Folder);
            Directory.CreateDirectory(folder);
            var name = item.SavedPath is { Length: > 0 } saved
                ? Path.GetFileNameWithoutExtension(saved)
                : ScreenshotOutput.FileStem(LocalTime(item.CreatedAt), item.Source);
            var path = Path.Combine(folder, name + format.Extension);
            if (!File.Exists(path))
            {
                if (!format.Changes(item.Scale))
                {
                    File.Copy(source, path, overwrite: true);
                }
                else if (await ScreenshotOutput.ExportAsync(await File.ReadAllBytesAsync(source), item.Scale, format) is { } data)
                {
                    await File.WriteAllBytesAsync(path, data);
                }
                else
                {
                    return null;
                }
            }

            return path;
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.drag-file-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>
    /// 按住的是选中的之一就拖全部选中的，不然只拖它（不改选中）。<paramref name="pile"/>：跟着指针的是拖的那几张的缩略图摞成的一叠
    /// （网格里拖的，mac dragPreview）；大预览拖的就是那块的样子。
    /// </summary>
    private async void OnDragStarting(ShotItem item, DragStartingEventArgs args, bool pile)
    {
        // REVIEW R11：不在 UI 线程上同步等异步，用 deferral + await（同角落卡）。
        var deferral = args.GetDeferral();
        try
        {
            var items = ManyWith(item) ?? new List<ShotItem> { item };
            var files = new List<IStorageItem>();
            var dragged = new List<ShotItem>();
            foreach (var each in items)
            {
                if (await DragFileAsync(each) is { } path)
                {
                    files.Add(await StorageFile.GetFileFromPathAsync(path));
                    dragged.Add(each);
                }
            }

            if (files.Count == 0)
            {
                args.Cancel = true;
                return;
            }

            args.Data.SetStorageItems(files);
            args.Data.RequestedOperation = DataPackageOperation.Copy;
            args.Data.Properties.Title = files.Count == 1 ? files[0].Name : T("{0} 项", files.Count);
            if (pile && await ShotHistoryPile.DrawAsync(dragged, _root.XamlRoot?.RasterizationScale ?? 1) is { } picture)
            {
                args.DragUI.SetContentFromSoftwareBitmap(picture.Bitmap, picture.Anchor);
            }

            Log.Info($"shots.drag count={files.Count}");
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.drag-failed {ex.GetType().Name}");
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>好几张一起拷贝：剪贴板只装得下一张图，装成几个文件（同 mac copyMany，和拖出去同一份文件）。</summary>
    private static async Task CopyManyAsync(List<ShotItem> items)
    {
        var paths = new List<string>();
        foreach (var item in items)
        {
            if (await DragFileAsync(item) is { } path)
            {
                paths.Add(path);
            }
        }

        if (paths.Count == 0)
        {
            Missing();
        }
        else if (ClipboardWriter.WriteFiles(paths))
        {
            NoticeHost.Show(T("已复制 {0} 项", paths.Count), Path.GetFileName(paths[0]), NoticeTone.Success);
        }
        else
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
        }
    }

    /// <summary>好几张一起存：一条条存到截图文件夹，最后只说一句（同 mac saveMany）；录制的本来就是文件，跳过。</summary>
    internal static async Task SaveManyAsync(List<ShotItem> items)
    {
        string? first = null;
        var saved = 0;
        foreach (var item in items.Where(item => !ShotHistoryRules.IsRecording(item.Kind)))
        {
            if (await ReadAsync(item) is not { } png ||
                await ScreenshotOutput.QuickSavePngAsync(png, quiet: true, scale: item.Scale, app: item.Source) is not { } path)
            {
                continue;
            }

            ShotHistory.Instance?.MarkSaved(item.Id, path);
            first ??= path;
            saved++;
        }

        if (first is null)
        {
            // 写不进文件夹的那几张 QuickSavePngAsync 安静地跳过了；多半是原图不在了（mac 同一句）
            Missing();
            return;
        }

        NoticeHost.Show(T("已存 {0} 张", saved), Path.GetFileName(Path.GetDirectoryName(first)) ?? first, NoticeTone.Success,
            NoticeActions.Reveal(first), NoticeActions.Open(first));
    }

    /// <summary>在资源管理器里选中这几个文件（同一个文件夹的一次选中；没存成文件的、不在了的跳过）。</summary>
    private static void RevealMany(List<ShotItem> items) => _ = RevealManyAsync(items);

    private static async Task RevealManyAsync(List<ShotItem> items)
    {
        if (items.Count == 1)
        {
            Reveal(items[0]);
            return;
        }

        var paths = new List<string>();
        foreach (var path in items.Select(item => item.FilePath ?? item.SavedPath).OfType<string>())
        {
            if (await ShotHistory.IsThereAsync(path))
            {
                paths.Add(path);
            }
        }

        if (paths.Count == 0)
        {
            NoticeHost.Show(T("这几条都还没存成文件，先存储一下"), string.Empty, NoticeTone.Normal);
            return;
        }

        // ponytail: 散在好几个文件夹时只开前 4 个，每个文件夹一扇资源管理器。
        foreach (var folder in paths.GroupBy(path => Path.GetDirectoryName(path) ?? string.Empty).Take(4))
        {
            SelectInExplorer(folder.Key, folder.ToList());
        }
    }

    /// <summary>SHOpenFolderAndSelectItems：开 folder，选中里面的这几个文件（explorer /select 只选得了一个）。</summary>
    internal static void SelectInExplorer(string folder, List<string> files)
    {
        var parent = IntPtr.Zero;
        var children = new List<IntPtr>();
        try
        {
            parent = ILCreateFromPath(folder);
            children.AddRange(files.Select(ILCreateFromPath).Where(pidl => pidl != IntPtr.Zero));
            if (parent == IntPtr.Zero || children.Count == 0 ||
                SHOpenFolderAndSelectItems(parent, (uint)children.Count, children.ToArray(), 0) != 0)
            {
                Log.Warn("shots.reveal-many-failed");
            }
        }
        finally
        {
            foreach (var child in children)
            {
                ILFree(child);
            }

            if (parent != IntPtr.Zero)
            {
                ILFree(parent);
            }
        }
    }

    [LibraryImport("shell32.dll", EntryPoint = "ILCreateFromPathW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr ILCreateFromPath(string path);

    [LibraryImport("shell32.dll")]
    private static partial void ILFree(IntPtr pidl);

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(IntPtr folder, uint count, IntPtr[] items, uint flags);

    private static string KindGlyph(ShotKind kind) => kind switch
    {
        ShotKind.Video => Glyphs.Video,
        ShotKind.Audio => Glyphs.Waveform,
        ShotKind.Gif => Glyphs.Gif,
        _ => Glyphs.Image,
    };

    private static DateTime LocalTime(long unixMs) => DateTimeOffset.FromUnixTimeMilliseconds(unixMs).LocalDateTime;
}

/// <summary>
/// 截图历史里一天的那一组卡（PLAN-v42 复查 C8，照 mac LazyVGrid(.adaptive(minimum: 168), spacing: 12, alignment: .top)）：
/// 一行几张 = 放得下几张 ItemWidth 宽 + 12 间距的；列宽均分这一行的宽、卡在列里居中；行间 12。一行的高是这一行里最高的那张，
/// 卡片顶对齐：只有命中图里的字、多一行摘录的那张高一点，同一行别的卡不跟着撑高（GridView 的格子一样高，做不到）。
/// ponytail: 不虚拟化，一页最多 PageSize（120）张；真到上万张再换 ItemsRepeater + 自己的虚拟化布局。
/// </summary>
internal sealed partial class ShotGridPanel : Panel
{
    public const double Spacing = 12;

    public double ItemWidth { get; set; } = 168;

    /// <summary>这么宽放得下几列（至少 1）；方向键的 ↑↓ 跳一行也按它算。</summary>
    public static int ColumnsFor(double width, double item) => Math.Max(1, (int)((width + Spacing) / (item + Spacing)));

    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size available)
    {
        var width = double.IsInfinity(available.Width) ? ItemWidth : available.Width;
        var columns = ColumnsFor(width, ItemWidth);
        double height = 0;
        double row = 0;
        for (var index = 0; index < Children.Count; index++)
        {
            var child = Children[index];
            child.Measure(new Windows.Foundation.Size(ItemWidth, double.PositiveInfinity));
            row = Math.Max(row, child.DesiredSize.Height);
            if (index % columns == columns - 1 || index == Children.Count - 1)
            {
                height += row + (index == Children.Count - 1 ? 0 : Spacing);
                row = 0;
            }
        }

        return new Windows.Foundation.Size(width, height);
    }

    protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size final)
    {
        var columns = ColumnsFor(final.Width, ItemWidth);
        var column = Math.Max(0, (final.Width - Spacing * (columns - 1)) / columns);
        double top = 0;
        for (var start = 0; start < Children.Count; start += columns)
        {
            var end = Math.Min(Children.Count, start + columns);
            double row = 0;
            for (var index = start; index < end; index++)
            {
                row = Math.Max(row, Children[index].DesiredSize.Height);
            }

            for (var index = start; index < end; index++)
            {
                var child = Children[index];
                var size = child.DesiredSize;
                var left = (index - start) * (column + Spacing) + Math.Max(0, (column - size.Width) / 2);
                child.Arrange(new Windows.Foundation.Rect(left, top, size.Width, size.Height));
            }

            top += row + Spacing;
        }

        return final;
    }
}
