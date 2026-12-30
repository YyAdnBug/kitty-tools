// 全部便签窗口（PLAN-v13 第 5 批，照 mac Notes/NotesWindow.swift + NotesWindowView.swift + NotesWallView.swift；规则在 Core 的
// NotesWindowRules / NoteWall）：普通窗口（进任务栏和 Alt+Tab，同设置窗；Mica；内容伸进标题栏，工具栏在标题栏那一行，系统的三个钮照旧）。
// - 三个视图（全部 / 归档 / 最近删除）和搜索（标题 + 正文，同仓库的 Search）；两种显示方式：便签墙（默认）/ 列表，记住上次选的。
// - 长相照 mac NotesWindowView（2026-12-11 样式对齐）：约 940 × 580；工具栏在标题栏那一行（左边窗口标题，右边一组：显示方式的分段｜排序｜固定、归档、任务、
//   颜色、浮在屏幕上、删除、新建、便签设置）；分段「全部 N / 归档 N / 最近删除 N」和搜索框（高 28）列表时在左栏顶上、便签墙时在墙顶上那一条。
// - 列表：左栏 300（分段、搜索框、行 = 纸色圆点、标题 13 medium、相对时间、一行预览；最近删除里下面一行「清空最近删除…」），右栏是打开的那条
//   （NoteSheetView，不带头部：3 的色条、20 半粗的标题、正文、小字）；「全部」里没在搜索时能拖动排序。
// - 便签墙：卡片一样宽、高随内容，瀑布流（NoteWall.Arrange），分「固定的 / 其他」两段；点一张在墙上盖一层暗、一块纸从那张卡片长到中央、
//   编辑区淡进来（Esc 收回：纸缩回卡片现在的位置；ExpandCard / CollapseCard）。便签墙 ↔ 列表交叉淡变；列表左栏能拖宽（260–380）。
// - 最近删除里只读（令牌换成「[图片]」），工具栏是「放回」「永久删除…」，「清空最近删除…」在列表 / 墙下面那一行。
// - 右键菜单（PLAN-v54，不带图标、不写键位）：固定、归档、导出、颜色 ›、浮在屏幕上｜删除（最近删除里是放回｜永久删除、清空）；点在勾着的
//   几条之一上是整批那一份。删除 / 归档后提示里能撤销。
// - 按键：Ctrl+N 新建、Ctrl+F 搜索（焦点在正文里时是便签内查找）、Delete（列表拿着焦点时）删除、Esc 收回编辑卡。
// - 多选（PLAN-v26 N3，同 mac X6）：列表用系统多选（Ctrl / Shift 点），墙上 Ctrl / Shift 点卡片，Ctrl+A 全选；勾了两条以上时工具栏不变、
//   删除 / 归档 / 固定 / 换色对着勾上的，窗口底部浮一条整批的（mac NotesBatchBar），列表右栏写「已选 N 条便签」；一次 Ctrl+Z / 提示上的「撤销」整批放回。只算还看得见的。
// 落盘：打字走仓库（停手再落）；换一条、收回编辑卡、窗口失去激活、关窗口时 Flush。
// 便签墙的键盘（PLAN-v20 N3，mac NotesWallView）：墙拿着焦点时方向键在卡片之间挑（Core NoteWall.Neighbor：同一列上下、左右去最近的一列），
// 挑中的那张后面垫一块中性的选中底（mac：不用强调色）、滚进视野；Enter / 空格放大成编辑卡，Esc 收回后焦点回到墙上、还是那张。
// 便签墙（R108，同 mac）：能拖动排序（「全部」里、没在搜索时；松手按 NoteWall.StoreIndex 写回顺序）；只建可见区附近的卡片，
// 往下的高在后面分批量（「便签墙」那一节的注释）；卡片上的列表符号是淡色的原符号、代码块垫代码的底、超出的字底下渐隐；
// 鼠标停着 / 拖着的卡片立正、放大 1.02、抬起来、阴影加深（Pose）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;
using Windows.UI;

namespace KittyTools;

internal sealed class NotesWindow : Window
{
    private static NotesWindow? _instance;

    private readonly Grid _root;
    private readonly Grid _scopes;
    private readonly TextBox _search;
    private readonly Grid _searchField;
    private readonly Grid _trashBar;
    private readonly Grid _side;
    private readonly StackPanel _sideHeader;
    private readonly Grid _wallHeader;
    private readonly TextBlock _noSelection;
    private readonly StackPanel _actions;
    private readonly Grid _list;
    private readonly ListView _rows;
    private readonly NoteSheetView _sheet;
    private readonly Grid _wall;
    private readonly ScrollViewer _wallScroll;
    private readonly Canvas _wallCanvas;
    private readonly Grid _sheetHost;
    private readonly Grid _batchBar;

    /// <summary>整批那一条正在退场。</summary>
    private bool _batchLeaving;
    private readonly StackPanel _batchRow;
    private readonly Grid _editCard;
    private readonly Border _dim;
    private readonly Border _growPaper;
    private readonly Border _growStrip;
    private readonly Grid _cardFrame;
    private readonly StackPanel _cardTrash;
    private readonly NoteSheetView _cardSheet;

    /// <summary>编辑卡开着（收回的动画走完之前这一层还画着，但已经不算开着：墙能点、能挑）。</summary>
    private bool _editing;

    /// <summary>每开 / 收一次 +1：收回的动画放完时认它（这时又开了别的就不拆）。</summary>
    private int _editSerial;

    /// <summary>编辑卡是什么时候开的（双击卡片的第二下落在暗上不算收回）。</summary>
    private long _expandedAt;

    /// <summary>系统双击间隔的默认值（ms）。ponytail: 用默认值，不读 GetDoubleClickTime；改过双击速度的人第二下可能落在 500 ms 之外。</summary>
    private const long DoubleClickMs = 500;
    /// <summary>空状态（mac NotesWindowView.empty）：铺满列表 / 墙的位置，里面是什么由 ShowEmpty 换。</summary>
    private readonly Grid _empty = new() { Visibility = Visibility.Collapsed };
    private NotesScope _scope = NotesScope.All;
    private string? _selection;
    private bool _wallMode;

    // 这次打开以来删进「最近删除」的（Ctrl+Z 一条条放回，同 mac）。
    /// <summary>刚删的（Ctrl+Z 放回）：一次删的一批算一项（N3 整批删的一次放回）。</summary>
    private readonly List<IReadOnlyList<string>> _deleted = new();

    /// <summary>多选勾上的（N3）：两条以上才算在多选。</summary>
    private readonly HashSet<string> _marked = new(StringComparer.Ordinal);

    private bool Marking => _marked.Count > 1;

    /// <summary>勾上的、而且还看得见的（别处删了、搜索筛掉的不算），按现在的顺序。</summary>
    private List<string> MarkedIds => Notes.Select(note => note.Id).Where(_marked.Contains).ToList();
    private bool _populating;

    /// <summary>列表左栏多宽（mac 260–380，默认 300）。ponytail: 只记在这次运行里（关了窗口再开还是这么宽）；要跨重启得加一个不同步的偏好键。</summary>
    private static double _sideWidth = 300;

    private const double SideMin = 260;
    private const double SideMax = 380;

    /// <summary>排过一次了（第一次打开时空状态不淡入）。</summary>
    private bool _shownOnce;

    private NotesWindow()
    {
        MemoryProbe.Watch(this);
        Title = T("全部便签");
        SystemBackdrop = new MicaBackdrop();
        // 约 940 × 580、最小 720 × 420（同 mac NotesWindow）
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            (int)(940 * Displays.SystemScale), (int)(580 * Displays.SystemScale)));
        if (AppWindow.Presenter is OverlappedPresenter overlapped)
        {
            overlapped.PreferredMinimumWidth = (int)(720 * Displays.SystemScale);
            overlapped.PreferredMinimumHeight = (int)(420 * Displays.SystemScale);
        }

        if (File.Exists(Paths.AppIconFile))
        {
            AppWindow.SetIcon(Paths.AppIconFile);
        }

        _wallMode = SettingsService.Current.NotesWindowLayout != "list";
        _root = new Grid { RequestedTheme = Theme.ElementTheme };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // 工具栏就在标题栏里（mac 窗口的统一工具栏，PLAN-v45 复查 §8.1）：内容伸进标题栏（高的那一档 48，系统的三个钮跟着变高），
        // 这一行左边是窗口标题（拖得动的那一块，SetTitleBar），右边一组是显示方式、排序｜这条的操作、新建、便签设置（BuildActions），
        // 再右边给系统的三个钮让出位置（AppWindow.TitleBar.RightInset）。拖动区只是标题那一块，工具栏上的钮照常能点。
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        Theme.ApplyTitleBar(AppWindow);
        var bar = new Grid { Height = 48, Padding = new Thickness(16, 0, 8, 0) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var drag = new Grid
        {
            Background = new SolidColorBrush(Colors.Transparent),
            Children =
            {
                new TextBlock
                {
                    Text = T("全部便签"),
                    FontSize = 13,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
            },
        };
        bar.Children.Add(drag);
        _actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        Grid.SetColumn(_actions, 1);
        bar.Children.Add(_actions);
        var caption = new Border();
        Grid.SetColumn(caption, 2);
        bar.Children.Add(caption);
        _root.Children.Add(bar);
        // 系统三个钮占多宽（物理像素）换成 DIP 让出来；窗口挪到另一块屏、改了缩放时重算
        void FitCaption()
        {
            if (_root.XamlRoot is { } root)
            {
                caption.Width = AppWindow.TitleBar.RightInset / root.RasterizationScale;
            }
        }

        _root.Loaded += (_, _) => FitCaption();
        _root.SizeChanged += (_, _) => FitCaption();

        // 分段「全部 N / 归档 N / 最近删除 N」和搜索框（mac NotesWindowView.scopePicker / searchField）：列表时在左栏顶上，
        // 便签墙时在墙顶上那一条（左边分段、右边 240 宽的搜索框），PlaceChrome 搬过去
        _scopes = new Grid();
        _search = new TextBox
        {
            PlaceholderText = T("搜索便签"),
            FontSize = 13,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SearchLine.MakePlain(_search);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_search, T("搜索便签"));
        _search.TextChanged += (_, _) => Populate();
        _search.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape && _search.Text.Length > 0)
            {
                _search.Text = string.Empty;
                e.Handled = true;
            }
        };
        // 搜索框：高 28、输入框的底、12 的放大镜 tertiary（同翻译历史的搜索框，mac InputBox）
        _searchField = new Grid
        {
            Height = 28,
            Padding = new Thickness(8, 0, 8, 0),
            ColumnSpacing = 6,
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
        };
        _searchField.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _searchField.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _searchField.Children.Add(new FontIcon
        {
            Glyph = Glyphs.Search,
            FontSize = 12,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(_search, 1);
        _searchField.Children.Add(_search);

        // 最近删除里有东西时列表 / 墙下面那一行：发丝线 + 「留 30 天后自动删除」caption secondary + 危险色的「清空最近删除…」（高 36）
        _trashBar = new Grid { Height = 36, BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)), Visibility = Visibility.Collapsed };
        _trashBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _trashBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _trashBar.Children.Add(new TextBlock
        {
            Text = T("留 {0} 天后自动删除", NoteBook.TrashDays),
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var emptyTrash = new Button
        {
            Content = NotesWindowRules.EmptyTrashTitle,
            FontSize = 12,
            Padding = new Thickness(8, 2, 8, 3),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28)),
        };
        emptyTrash.Click += (_, _) => _ = EmptyTrashAsync();
        Grid.SetColumn(emptyTrash, 1);
        _trashBar.Children.Add(emptyTrash);

        // 列表：NavigationSplitView 两栏（mac）。左栏 300：分段、搜索框、列表、最近删除那一行；右栏是这条便签
        _list = new Grid { ColumnSpacing = 0 };
        _list.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(_sideWidth) });
        _list.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _side = new Grid
        {
            BorderThickness = new Thickness(0, 0, 1, 0),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
        };
        _side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // 分段：左右 10、上 4、下 8；搜索框左右 10
        _sideHeader = new StackPanel { Spacing = 8, Padding = new Thickness(10, 4, 10, 4) };
        _side.Children.Add(_sideHeader);
        _list.Children.Add(_side);
        _rows = new ListView
        {
            SelectionMode = ListViewSelectionMode.Extended,
            Padding = new Thickness(0, 0, 0, 8),
        };
        // 选中是中性的高亮（mac：列表选中不用强调色）：不要 Windows 11 列表左边那道强调色竖条
        _rows.Resources["ListViewItemSelectionIndicatorVisualEnabled"] = false;
        Grid.SetRow(_rows, 1);
        _rows.SelectionChanged += (_, _) =>
        {
            if (_populating)
            {
                return;
            }

            // 系统多选（N3）：两条以上换成整批的工具栏，一条照旧打开它
            var ids = _rows.SelectedItems.OfType<FrameworkElement>().Select(item => item.Tag).OfType<string>().ToList();
            var was = Marking;
            _marked.Clear();
            if (ids.Count > 1)
            {
                _marked.UnionWith(ids);
                BuildActions();
                return;
            }

            if (ids.Count == 1)
            {
                Select(ids[0]);
            }

            if (was)
            {
                BuildActions();
            }
        };
        _rows.DragItemsCompleted += OnRowsReordered;
        _rows.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Delete && Marking)
            {
                DeleteMarked();
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.Delete && _selection is { } id)
            {
                RemoveSelected(id);
                e.Handled = true;
            }
        };
        _side.Children.Add(_rows);
        // 左栏能拖宽（mac NavigationSplitView 260–380，默认 300）：右边那条线两边各 3 是把手，光标换成左右箭头
        var splitter = new CursorHost
        {
            Width = 6,
            Margin = new Thickness(0, 0, -3, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = new SolidColorBrush(Colors.Transparent),
        };
        Grid.SetRowSpan(splitter, 3);
        Canvas.SetZIndex(splitter, 5);
        splitter.Loaded += (_, _) => splitter.SetCursor(Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.SizeWestEast));
        double? dragFrom = null;
        var widthFrom = _sideWidth;
        splitter.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed)
            {
                dragFrom = e.GetCurrentPoint(_list).Position.X;
                widthFrom = _list.ColumnDefinitions[0].Width.Value;
                splitter.CapturePointer(e.Pointer);
                e.Handled = true;
            }
        };
        splitter.PointerMoved += (_, e) =>
        {
            if (dragFrom is { } from)
            {
                _sideWidth = Math.Clamp(widthFrom + e.GetCurrentPoint(_list).Position.X - from, SideMin, SideMax);
                _list.ColumnDefinitions[0].Width = new GridLength(_sideWidth);
            }
        };
        splitter.PointerReleased += (_, e) =>
        {
            dragFrom = null;
            splitter.ReleasePointerCapture(e.Pointer);
        };
        splitter.PointerCaptureLost += (_, _) => dragFrom = null;
        _side.Children.Add(splitter);
        // 右栏 = 这条便签（mac NoteEditor）：整块是它的纸色、顶上 3 的色条，没有头部那一排（操作在工具栏上），不圆角、铺满
        _sheet = new NoteSheetView(new NoteSheetView.Host
        {
            Close = _ => { },
            ShowsClose = false,
            Chrome = false,
            ToggleFloating = () => FloatSelected(),
            IsFloating = () => _selection is { } id && NoteFloats.IsFloating(id),
        });
        _sheet.MakeFlush();
        // 多选时右栏只写「已选 N 条便签」（mac detail）：编辑区整块藏起来（它自己的显示 / 隐藏跟着有没有那条走，所以外面再套一层）
        _sheetHost = new Grid { Children = { _sheet.View } };
        Grid.SetColumn(_sheetHost, 1);
        _list.Children.Add(_sheetHost);
        // 有便签但没选中时右边一行字（mac「没有选中的便签」callout secondary）；列表是空的时右边留白
        _noSelection = new TextBlock
        {
            Text = T("没有选中的便签"),
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        Grid.SetColumn(_noSelection, 1);
        _list.Children.Add(_noSelection);

        // 便签墙：顶上一条（左分段、右搜索框 240，左右 20、上下 8，下面一条发丝线）、墙、最近删除那一行
        _wall = new Grid();
        _wall.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _wall.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _wall.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _wallHeader = new Grid
        {
            Padding = new Thickness(NoteWall.Margin, 8, NoteWall.Margin, 8),
            ColumnSpacing = 12,
            BorderThickness = new Thickness(0, 0, 0, 1),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
        };
        _wallHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _wallHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _wallHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        _wall.Children.Add(_wallHeader);
        _wallCanvas = new Canvas();
        _wallScroll = new ScrollViewer { Content = _wallCanvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = true };
        _wallScroll.SizeChanged += (_, _) => ArrangeWall();
        // 滚动位置按段记：跨段才重排、建新露出来的卡片（R108）
        _wallScroll.ViewChanged += (_, _) =>
        {
            var band = NoteWall.Band(_wallScroll.VerticalOffset);
            if (band != _wallBand)
            {
                _wallBand = band;
                ArrangeWall();
            }
        };
        // 先于 ScrollViewer 自己处理方向键（不然方向键只是滚动）
        _wallScroll.PreviewKeyDown += OnWallKeyDown;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_wallScroll, T("便签墙：方向键挑一张，Enter 打开"));
        Grid.SetRow(_wallScroll, 1);
        _wall.Children.Add(_wallScroll);
        // 编辑卡那一层（mac NotesWallView.editorLayer）：后面 0.25 的暗（盖住整块墙和顶上那一条，点它收回）、一块从卡片的位置长到中央的纸
        // （_growPaper：纸色、3 的色条、发丝线、浮起来的阴影）、纸上淡入的编辑区（列表右栏那一套，mac NoteEditor）。
        // 阴影和 z 在那块纸上（XAML 的 Translation / Shadow），编辑区只动合成器里的透明度（PLAN-v45 复查 B1：同一个元素不混用两套）。
        _editCard = new Grid { Visibility = Visibility.Collapsed };
        _dim = new Border { Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(NoteWall.Dim * 255), 0, 0, 0)) };
        // 双击一张卡片：第一下开了编辑卡，第二下落在这层暗上——不算收回（mac clickCount < 2）
        _dim.PointerPressed += (_, _) =>
        {
            if (Environment.TickCount64 - _expandedAt > DoubleClickMs)
            {
                CollapseCard();
            }
        };
        _editCard.Children.Add(_dim);
        _growStrip = new Border { Height = 3, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(Theme.Corner("Kitty.Corner.Card").TopLeft, Theme.Corner("Kitty.Corner.Card").TopRight, 0, 0) };
        _growPaper = new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            BorderThickness = new Thickness(1),
            Child = _growStrip,
            Translation = new Vector3(0, 0, 32),
            Shadow = new ThemeShadow(),
            IsHitTestVisible = false,
        };
        var paperLayer = new Canvas { IsHitTestVisible = false, Children = { _growPaper } };
        _editCard.Children.Add(paperLayer);
        _cardSheet = new NoteSheetView(new NoteSheetView.Host
        {
            Close = _ => CollapseCard(),
            Chrome = false,
            ToggleFloating = () => FloatSelected(),
            IsFloating = () => _selection is { } id && NoteFloats.IsFloating(id),
        });
        // 最近删除里的编辑卡右下角多「放回」「永久删除…」（mac WallEditor：小号、右边 20、高 28 对着底下那行小字）
        var restore = new Button { Content = NotesWindowRules.RestoreTitle, FontSize = 12, Padding = new Thickness(8, 2, 8, 3), MinHeight = 0 };
        restore.Click += (_, _) => Run(id => NoteStore.Instance?.Restore(id));
        var erase = new Button
        {
            Content = NotesWindowRules.EraseTitle,
            FontSize = 12,
            Padding = new Thickness(8, 2, 8, 3),
            MinHeight = 0,
            Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28)),
        };
        erase.Click += (_, _) => _ = EraseSelectedAsync();
        _cardTrash = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Height = 28,
            Margin = new Thickness(0, 0, 20, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Visibility = Visibility.Collapsed,
            Children = { restore, erase },
        };
        restore.VerticalAlignment = VerticalAlignment.Center;
        erase.VerticalAlignment = VerticalAlignment.Center;
        _cardFrame = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _cardSheet.View, _cardTrash },
        };
        _editCard.Children.Add(_cardFrame);
        Grid.SetRowSpan(_editCard, 3);
        // 空状态、最近删除那一行之后才搬进来：编辑卡和它的暗压在它们上面
        Canvas.SetZIndex(_editCard, 10);
        _wall.Children.Add(_editCard);

        Grid.SetRow(_list, 1);
        Grid.SetRow(_wall, 1);
        _root.Children.Add(_list);
        _root.Children.Add(_wall);

        // 多选时浮在窗口底部正中的一条（mac NotesBatchBar：高 40、左右 16、钮之间 14，胶囊、浮起来的阴影、发丝线；底下留 14）。
        // 阴影和 z 在里面那块胶囊上（XAML 的门面属性），出场动的是外面这层（合成器），两层不混用（PLAN-v45 复查 B1）
        _batchRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        var capsule = new Border
        {
            Height = 40,
            Padding = new Thickness(16, 0, 16, 0),
            CornerRadius = new CornerRadius(20),
            Background = Theme.Brush("Kitty.CardSolid", Theme.Argb(255, 251, 251, 251)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Translation = new Vector3(0, 0, 32),
            Shadow = new ThemeShadow(),
            Child = _batchRow,
        };
        _batchBar = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 14),
            Visibility = Visibility.Collapsed,
            Children = { capsule },
        };
        Grid.SetRow(_batchBar, 1);
        Canvas.SetZIndex(_batchBar, 20);
        _root.Children.Add(_batchBar);
        _root.KeyDown += OnKeyDown;
        Content = _root;
        // 标题那一块是拖得动的那一块（内容放进窗口之后再定）
        SetTitleBar(drag);

        WindowRelease.OnActivated(this, state =>
        {
            if (state == WindowActivationState.Deactivated)
            {
                NoteStore.Instance?.Flush();
            }
            else if (_accent != Theme.AccentColor)
            {
                // 在设置里换了强调色再回到这扇窗：两排分段（选中的是强调色）重画
                _accent = Theme.AccentColor;
                BuildScopes();
                BuildActions();
            }
        });
        WindowRelease.OnClosed(this, () =>
        {
            NoteStore.Instance?.Flush();
            if (_selection is { } id)
            {
                NoteStore.Instance?.Left(id);
            }

            if (NoteStore.Instance is { } store)
            {
                store.Changed -= OnStoreChanged;
            }

            _instance = null;
            IdleReclaimer.Schedule();
        });
        if (NoteStore.Instance is { } notes)
        {
            notes.Changed += OnStoreChanged;
        }

        BuildScopes();
        Populate();
    }

    /// <summary>打开（已经开着就拿到前面）。</summary>
    public static void ShowWindow()
    {
        if (NoteStore.Instance is null)
        {
            NoticeHost.Show(T("便签这次用不了"), NotesRecovery.Unavailable ?? T("便签的数据打不开"), NoticeTone.Warning);
            return;
        }

        OverlayHost.Hide(restoreForeground: false);
        _instance ??= new NotesWindow();
        _instance.Activate();
        _instance.BringToFront();
    }

    /// <summary>便签功能关掉时：开着就关（同 mac：最小化着的也关）。</summary>
    public static void CloseIfOpen() => _instance?.Close();

    /// <summary>打开并选中这一条（属于哪个视图就切到哪个视图）。</summary>
    public static void ShowNote(string id)
    {
        ShowWindow();
        if (_instance is not { } window || NoteStore.Instance?.Book.Find(id) is not { } note)
        {
            return;
        }

        window._scope = note.DeletedAt is not null ? NotesScope.Trash : note.IsArchived ? NotesScope.Archive : NotesScope.All;
        window._search.Text = string.Empty;
        window._selection = id;
        window.BuildScopes();
        window.Populate();
        if (window._wallMode)
        {
            window.ExpandCard(id);
        }
        else
        {
            window._sheet.FocusBody();
        }
    }

    /// <summary>新建一条（复用本机建的空白便签）并在窗口里打开。</summary>
    public static void NewNote()
    {
        if (NoteStore.Instance is not { } store)
        {
            ShowWindow();
            return;
        }

        var note = store.BlankOrNew();
        ShowNote(note.Id);
    }

    private void BringToFront()
    {
        var hwnd = (Windows.Win32.Foundation.HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        Foreground.Restore(hwnd);
    }

    // 仓库变了：攒 250 ms 再整页重排（打一个字就是一次变化；每次都重建列表 / 便签墙太重，列表还会跳回顶上）
    // ponytail: 还是整页重建；要更省就只换打字的那一行 / 那一张卡。
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _populateTimer;

    private void OnStoreChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        // 关窗时落盘也算一次变化：排到这里窗口已经关了
        if (_instance != this)
        {
            return;
        }

        if (_populateTimer is null)
        {
            _populateTimer = WindowRelease.CreateTimer(this, Populate);
            _populateTimer.Interval = TimeSpan.FromMilliseconds(250);
            _populateTimer.IsRepeating = false;
        }

        _populateTimer.Stop();
        _populateTimer.Start();
    });

    // ---- 视图、工具栏 ----

    /// <summary>两排分段是按哪个强调色画的（换了、窗口再拿到前面时重画，见 Activated）。</summary>
    private Color _accent = Theme.AccentColor;

    /// <summary>分段「全部 N / 归档 N / 最近删除 N」（0 条不写数，mac scopePicker）。</summary>
    private void BuildScopes()
    {
        _scopes.Children.Clear();
        var scopes = new[] { NotesScope.All, NotesScope.Archive, NotesScope.Trash };
        var titles = scopes.Select(scope =>
        {
            var count = NoteStore.Instance is { } store ? NotesWindowRules.List(store.Book, scope).Count : 0;
            return count > 0 ? $"{NotesWindowRules.SegmentTitle(scope)} {count}" : NotesWindowRules.SegmentTitle(scope); // 0 条不写数字（同 mac，REVIEW R99）
        }).ToArray();
        // 列表时铺满左栏、三段一样宽（系统分段在 VStack 里的样子）；便签墙时按字的宽（mac .fixedSize()）
        _scopes.Children.Add(Segmented(titles, titles, Array.IndexOf(scopes, _scope), index =>
        {
            _scope = scopes[index];
            CollapseCard();
            BuildScopes();
            Populate();
        }, fill: !_wallMode));
    }

    /// <summary>
    /// 系统的分段控件（mac .accentSegmented()）：WinUI 没有，一排 ToggleButton 放在浅底圆角槽里；选中的那段是强调色填充 + 强调色上的字
    /// （macOS 26 起的样子，换强调色跟着变；同设置窗的分段，PLAN-v53。ToggleButton 的轻量样式换掉选中态的几个画刷，
    /// 增强对比度时照旧用系统的）。点已选中的不取消。items 是每一段的内容（字，或者一个符号），names 是读屏名和悬停提示；fill：铺满给的宽、每段一样宽。
    /// </summary>
    private static Border Segmented(IReadOnlyList<object> items, IReadOnlyList<string> names, int selected, Action<int> changed, bool fill = false)
    {
        var row = new Grid { ColumnSpacing = 2 };
        for (var index = 0; index < items.Count; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = fill ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }

        for (var index = 0; index < items.Count; index++)
        {
            var at = index;
            var button = new ToggleButton
            {
                Content = items[index],
                IsChecked = index == selected,
                MinWidth = 0,
                MinHeight = 0,
                Padding = fill ? new Thickness(4, 2, 4, 3) : new Thickness(10, 2, 10, 3),
                FontSize = 12,
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                HorizontalAlignment = fill ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            };
            if (!Theme.IsHighContrast)
            {
                SettingsUi.SegmentLook(button);
            }

            Grid.SetColumn(button, index);
            button.Click += (_, _) =>
            {
                button.IsChecked = true;
                if (at != selected)
                {
                    changed(at);
                }
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, names[index]);
            if (items[index] is not string)
            {
                ToolTipService.SetToolTip(button, names[index]);
            }

            row.Children.Add(button);
        }

        return new Border
        {
            Child = row,
            Padding = new Thickness(2),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(15, 0, 0, 0)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = fill ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
        };
    }

    /// <summary>
    /// 分段、搜索框、空状态、最近删除那一行搬到现在的显示方式里（mac NotesWindowView）：列表时在左栏（分段、搜索框在顶上，空状态在列表的位置），
    /// 便签墙时分段在墙顶上那一条的左边、搜索框在右边，空状态在墙的位置。
    /// </summary>
    private void PlaceChrome()
    {
        // 不问 element.Parent：窗口还没载入时它一直是 null，窗口没开着就直接打开一条、新建一条时会往同一个地方再加一遍、抛异常
        static void Move(FrameworkElement element, Panel from, Panel to)
        {
            if (to.Children.Contains(element))
            {
                return;
            }

            from.Children.Remove(element);
            to.Children.Add(element);
        }

        if (_wallMode)
        {
            Move(_scopes, _sideHeader, _wallHeader);
            Grid.SetColumn(_scopes, 0);
            Move(_searchField, _sideHeader, _wallHeader);
            Grid.SetColumn(_searchField, 2);
            Move(_empty, _side, _wall);
            Move(_trashBar, _side, _wall);
            _trashBar.Padding = new Thickness(NoteWall.Margin, 0, NoteWall.Margin, 0);
        }
        else
        {
            Move(_scopes, _wallHeader, _sideHeader);
            Move(_searchField, _wallHeader, _sideHeader);
            Move(_empty, _wall, _side);
            Move(_trashBar, _wall, _side);
            _trashBar.Padding = new Thickness(10, 0, 10, 0);
        }

        Grid.SetRow(_empty, 1);
        Grid.SetRow(_trashBar, 2);
    }

    private void BuildActions()
    {
        _actions.Children.Clear();
        // 多选（N3，mac X6）：工具栏不变，删除、归档、固定、换色对着勾上的那几条（mac NotesWindowModel.targets）；
        // 窗口底部另浮一条整批的（BuildBatchBar）。任务、浮在屏幕上只管一条，多选时置灰
        var marked = Marking ? MarkedIds.Count : 0;
        var note = SelectedNote;
        var hasNote = note is not null || marked > 1;
        var single = marked < 2 ? note : null;

        // 顺序同 mac 的工具栏：显示方式（分段）｜排序｜固定、归档、任务、颜色、浮在屏幕上、删除（危险色）、新建、便签设置；
        // 最近删除里是 放回、永久删除…（危险色）、新建、便签设置（清空最近删除在列表 / 墙下面那一行）
        var layout = Segmented(
            new object[] { new FontIcon { Glyph = "\uF0E2", FontSize = 14 }, new FontIcon { Glyph = "\uE8FD", FontSize = 14 } },
            new[] { T("便签墙（Ctrl+1）"), T("列表（Ctrl+2）") }, _wallMode ? 0 : 1, index =>
            {
                if ((index == 0) != _wallMode)
                {
                    ToggleLayout();
                }
            });
        // 三组（mac 工具栏的三个 ToolbarItem：显示方式｜排序｜其余一组）之间隔 12（钮之间 2 + 10），组里的钮挨着
        layout.Margin = new Thickness(0, 0, GroupGap, 0);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(layout, T("显示方式"));
        _actions.Children.Add(layout);

        // 排序（N4，mac X19）：只在「全部」里能换，别处置灰
        Button? sort = null;
        sort = AddAction("\uE8CB", SortedByModified ? T("排序：最近修改") : T("排序：手动"), () =>
        {
            var menu = new MenuFlyout();
            foreach (var (value, title) in new[] { ((string?)null, T("手动（能拖动排序）")), ("modified", T("最近修改")) })
            {
                var item = new ToggleMenuFlyoutItem { Text = title, IsChecked = (SettingsService.Current.NotesWindowSort ?? "manual") == (value ?? "manual") };
                item.Click += (_, _) =>
                {
                    SettingsService.Current.NotesWindowSort = value;
                    SettingsService.Save();
                    BuildActions();
                    Populate();
                };
                menu.Items.Add(item);
            }

            menu.ShowAt(sort!);
        }, _scope == NotesScope.All);
        sort.Margin = new Thickness(0, 0, GroupGap, 0);

        if (_scope == NotesScope.Trash)
        {
            AddAction(Glyphs.Undo, NotesWindowRules.RestoreTitle, RestoreTargets, hasNote);
            Danger(AddAction("\uE74D", NotesWindowRules.EraseTitle, EraseTargets, hasNote));
        }
        else
        {
            AddAction(single?.IsPinned == true ? Glyphs.Unpin : Glyphs.Pin, NotesWindowRules.PinTitle(single), PinTargets, hasNote);
            AddAction("\uE7B8", marked > 1 ? ArchiveTargetsTitle : NotesWindowRules.ArchiveTitle(note), ArchiveTargets, hasNote);
            AddAction("\uE9D5", NotesWindowRules.TaskHelp, () => (_wallMode ? _cardSheet : _sheet).Editor.ToggleTask(),
                single is not null && single.DeletedAt is null && (!_wallMode || _editing));
            // 换颜色（REVIEW G10，mac 工具栏的调色板）：弹出和右键「颜色 ›」同一份纸色菜单；多选时选一种全换上
            Button? palette = null;
            palette = AddAction(Glyphs.Palette, T("换颜色（Ctrl+. 换下一种）"), () => ShowColorTargets(palette!), hasNote);
            AddAction("\uE8A7", NotesWindowRules.FloatTitle(single is not null && NoteFloats.IsFloating(single.Id),
                SettingsService.Current.NotesDeckEnabled), FloatSelected, single is { IsActive: true });
            Danger(AddAction(Glyphs.Delete, NotesWindowRules.DeleteTitle, DeleteTargets, hasNote));
        }

        AddAction(Glyphs.Add, T("{0}（Ctrl+N）", NotesWindowRules.NewTitle), NewNote, true);
        AddAction(Glyphs.Settings, NotesWindowRules.SettingsTitle, () => ShellRuntime.Instance?.ShowSettingsItem("notes.fontSize"), true);
        ShowMarking();
    }

    /// <summary>工具栏三组之间多出来的空（加上钮之间的 2 是 12）。</summary>
    private const double GroupGap = 10;

    /// <summary>删除、永久删除：图标是危险色（mac Style.danger）；点不了时不染、跟着按钮变灰（mac .disabled 也是灰的）。
    /// 工具栏每次状态变了整排重建，建的时候看一次就够。</summary>
    private static void Danger(Button button)
    {
        if (button.IsEnabled)
        {
            ((FontIcon)button.Content).Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
        }
    }

    /// <summary>
    /// 空状态（mac NotesWindowView.empty，符号加字、四周 20）：搜不到是放大镜「没有匹配的便签」+「清除搜索」；
    /// 全部「还没有便签」+ 两个键；归档「归档是空的」+ 一句说明；最近删除「最近删除是空的」+ 留几天。
    /// </summary>
    private void ShowEmpty()
    {
        _empty.Children.Clear();
        if (Core.Search.Tokens(_search.Text).Length > 0)
        {
            var none = EmptyState.Create(Glyphs.Search, T("没有匹配的便签"), string.Empty);
            var clear = new HyperlinkButton { Content = T("清除搜索"), HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 2, 4, 2) };
            clear.Click += (_, _) => _search.Text = string.Empty;
            none.Children.Add(clear);
            Show(none);
            return;
        }

        if (_scope != NotesScope.All)
        {
            Show(_scope == NotesScope.Archive
                ? EmptyState.Create("\uE7B8", T("归档是空的"), T("暂时不看的便签可以归档，要用时再取消归档"))
                : EmptyState.Create(Glyphs.Delete, T("最近删除是空的"), T("删掉的便签在这里留 {0} 天", NoteBook.TrashDays)));
            return;
        }

        // 两行键位：字 secondary + 键帽（mac keyHint）；后一行读现在设的键，没设不写
        var hints = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        hints.Children.Add(KeyHint(T("在这里新建一条"), "Ctrl+N"));
        if (ShellRuntime.Instance?.HotKeys.ShortcutFor(HotKeyActions.NoteCapture) is { } capture)
        {
            hints.Children.Add(KeyHint(T("在任何地方{0}", T("快速记一条")), capture));
        }

        var empty = EmptyState.Create(Glyphs.NoteFromSelection, T("还没有便签"), string.Empty);
        empty.Children.Add(hints);
        Show(empty);

        void Show(StackPanel panel)
        {
            panel.Padding = new Thickness(20);
            _empty.Children.Add(panel);
        }
    }

    /// <summary>空状态里的一行键位：字 secondary、隔 6 一个键帽（mac keyHint + KeyCombo）。</summary>
    private static FrameworkElement KeyHint(string text, string keys)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        row.Children.Add(new TextBlock { Text = text, FontSize = 14, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(KeyCap.Create(keys));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, T("{0}：{1}", text, keys));
        return row;
    }

    private Button AddAction(string glyph, string name, Action action, bool enabled)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16 },
            Width = 36,
            Height = 32,
            Padding = new Thickness(0),
            IsEnabled = enabled,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => action();
        _actions.Children.Add(button);
        return button;
    }

    private void Run(Action<string> action)
    {
        if (_selection is { } id)
        {
            action(id);
        }
    }

    private Note? SelectedNote
        => _selection is { } id && NoteStore.Instance?.Book.Find(id) is { } note && NotesWindowRules.Belongs(note, _scope) ? note : null;

    private List<Note> Notes
        => NoteStore.Instance is { } store
            ? SortedByModified
                ? NotesWindowRules.ByModified(store.Book.Search(_search.Text, NotesWindowRules.List(store.Book, _scope)))
                : store.Book.Search(_search.Text, NotesWindowRules.List(store.Book, _scope))
            : new List<Note>();

    /// <summary>「全部」按最近修改排着（N4）：这时不能拖动排序。归档、最近删除照旧。</summary>
    private bool SortedByModified => _scope == NotesScope.All && SettingsService.Current.NotesWindowSort == "modified";

    private bool CanReorder => _scope == NotesScope.All && !SortedByModified && Core.Search.Tokens(_search.Text).Length == 0 && !_wallMode;

    /// <summary>列表 / 墙按现在的视图和搜索词重排；选中的还在就不动，不在了选第一条。</summary>
    private void Populate()
    {
        if (NoteStore.Instance is not { } store)
        {
            return;
        }

        var notes = Notes;
        var ids = notes.Select(note => note.Id).ToList();
        var previous = _selection;
        _selection = NotesWindowRules.SelectionKeeping(_selection, ids);
        if (previous is not null && previous != _selection)
        {
            store.Left(previous);
        }

        PlaceChrome();
        _list.Visibility = _wallMode ? Visibility.Collapsed : Visibility.Visible;
        _wall.Visibility = _wallMode ? Visibility.Visible : Visibility.Collapsed;
        // 有便签 ↔ 空的样子换的那一下，换上来的淡进来（mac 5b C9 是交叉淡变，这里只淡入新的那个）
        var wasEmpty = _empty.Visibility == Visibility.Visible;
        _empty.Visibility = notes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _rows.Visibility = notes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (wasEmpty != (notes.Count == 0) && _shownOnce && !Motion.Reduced)
        {
            var shown = notes.Count == 0 ? _empty : _wallMode ? (FrameworkElement)_wallScroll : _rows;
            NoteMotion.SetOpacity(shown, 0);
            NoteMotion.FadeTo(shown, 1, MotionCurves.Of(MotionCurve.Settle)!.Value.Duration, easeIn: false);
        }

        _shownOnce = true;
        _trashBar.Visibility = _scope == NotesScope.Trash && store.Book.Trashed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _noSelection.Visibility = !_wallMode && notes.Count > 0 && _selection is null && !Marking ? Visibility.Visible : Visibility.Collapsed;
        if (notes.Count == 0)
        {
            ShowEmpty();
        }
        if (_wallMode)
        {
            // 顺序变了（固定、删除、在别处挪了、搜索词筛掉了几张）：卡片滑到新位置（同 mac settle）；只是打字、换时间不动
            var before = _wallSections.SelectMany(section => section.Ids).ToList();
            BuildWallSections();
            ArrangeWall(animate: before.Count > 0 && !before.SequenceEqual(_wallSections.SelectMany(section => section.Ids)));
            if (_editing)
            {
                _cardSheet.Show(SelectedNote?.Id);
                if (SelectedNote is null)
                {
                    CollapseCard();
                }
                else
                {
                    PaintEditCard();
                }
            }
        }
        else
        {
            FillRows(notes, store);
            _sheet.Show(_selection);
        }

        BuildActions();
        BuildScopes();
    }

    private void FillRows(List<Note> notes, NoteStore store)
    {
        _populating = true;
        try
        {
            _rows.CanReorderItems = CanReorder;
            _rows.AllowDrop = CanReorder;
            _rows.CanDragItems = CanReorder;
            _rows.Items.Clear();
            var dark = Theme.EffectiveTheme == ElementTheme.Dark;
            foreach (var note in notes)
            {
                var row = Row(note, store.Book.SummaryOf(note), dark);
                _rows.Items.Add(row);
                if (note.Id == _selection)
                {
                    _rows.SelectedItem = row;
                }
            }
        }
        finally
        {
            _populating = false;
        }
    }

    /// <summary>
    /// 列表的一行（mac NoteRow）：12 的纸色圆点对着标题那一行；标题 body medium 单行，右边固定的带 10 的实心图钉（secondary）+ 相对时间
    /// caption tertiary；下面一行预览 caption secondary 单行（没有时「没有更多内容」tertiary），有任务的右边写进度（勾选框 + 「2 / 5」）；上下各 4。
    /// </summary>
    private FrameworkElement Row(Note note, NoteBook.Summary summary, bool dark)
    {
        var tone = NotePaper.Of(note).Tone(dark);
        var grid = new Grid { Tag = note.Id, Padding = new Thickness(0, 4, 0, 4), ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var dot = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = new SolidColorBrush(Rgb(tone.Paper)),
            Stroke = new SolidColorBrush(Rgb(tone.Strip)),
            StrokeThickness = 1.5,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 3, 0, 0),
        };
        grid.Children.Add(dot);
        var lines = new Grid { RowSpacing = 2, ColumnSpacing = 6 };
        lines.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        lines.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        lines.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        lines.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        lines.Children.Add(new TextBlock
        {
            Text = summary.Title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        });
        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (note.IsPinned)
        {
            meta.Children.Add(new FontIcon { Glyph = "\uE841", FontSize = 10, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        }

        meta.Children.Add(new TextBlock
        {
            Text = NotesWindowRules.Ago(note, NoteStore.Now, TimeZoneInfo.Local),
            FontSize = 11,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(meta, 1);
        lines.Children.Add(meta);
        var preview = new TextBlock
        {
            Text = summary.Preview.Length > 0 ? summary.Preview : T("没有更多内容"),
            FontSize = 12,
            Foreground = summary.Preview.Length > 0 ? Theme.SecondaryText() : Theme.TertiaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        Grid.SetRow(preview, 1);
        lines.Children.Add(preview);
        if (summary.Progress is { } progress)
        {
            var tasks = Progress(progress, Theme.SecondaryText());
            Grid.SetRow(tasks, 1);
            Grid.SetColumn(tasks, 1);
            lines.Children.Add(tasks);
        }

        Grid.SetColumn(lines, 1);
        grid.Children.Add(lines);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(grid, summary.Title);
        grid.ContextFlyout = ContextMenu(note);
        return grid;
    }

    /// <summary>任务进度（mac NoteProgress）：10 的勾选框（全做完时是打了勾的）+ 「2 / 5」caption；读屏读「任务完成 2 项，共 5 项」。</summary>
    internal static FrameworkElement Progress((int Done, int Total) progress, Brush ink)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new FontIcon
        {
            Glyph = progress.Done >= progress.Total ? "\uE73A" : "\uE739",
            FontSize = 10,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(new TextBlock
        {
            Text = Note.ProgressText(progress),
            FontSize = 11,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center,
        });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(panel, Note.ProgressSpoken(progress));
        return panel;
    }

    private static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private void Select(string id)
    {
        if (_selection == id)
        {
            return;
        }

        NoteStore.Instance?.Flush();
        if (_selection is { } old)
        {
            NoteStore.Instance?.Left(old);
        }

        _selection = id;
        if (_wallMode)
        {
            // 编辑卡收着时不往里放（收着的编辑卡拿着编号，空白便签就删不掉）；放大时 ExpandCard 再放
            if (_editing)
            {
                _cardSheet.Show(id);
            }
        }
        else
        {
            _sheet.Show(id);
            RevealSearchHit(_sheet);
        }

        BuildActions();
    }

    /// <summary>在搜着的时候换了一条：正文里标出第一处命中（mac revealSearchHit）。</summary>
    private void RevealSearchHit(NoteSheetView sheet)
    {
        var query = _search.Text;
        var tokens = Core.Search.Tokens(query);
        if (tokens.Length == 0)
        {
            return;
        }

        var body = sheet.Editor.Body;
        foreach (var token in tokens)
        {
            var index = body.IndexOf(token, StringComparison.CurrentCultureIgnoreCase);
            if (index >= 0)
            {
                // ponytail: 用存的正文里的位置（图片令牌在前面时会偏）；mac 去掉令牌和颜色标记再换算回来（NoteStore.firstMatch）。
                DispatcherQueue.TryEnqueue(() => sheet.Editor.Reveal(new NoteRange(index, token.Length)));
                return;
            }
        }
    }

    private void OnRowsReordered(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        if (NoteStore.Instance is not { } store || args.Items.FirstOrDefault() is not FrameworkElement { Tag: string id })
        {
            return;
        }

        var index = _rows.Items.IndexOf(args.Items[0]);
        if (index >= 0)
        {
            store.Move(id, index);
        }
    }

    // ---- 操作 ----

    /// <summary>自检（NotesUiProbe）用的几个口子。</summary>
    internal static NotesWindow? ProbeInstance => _instance;

    internal bool ProbeWall => _wallMode;

    internal void ProbeToggleLayout() => ToggleLayout();

    /// <summary>自检（R327 空状态）：换到这个视图，搜这个词。</summary>
    internal void ProbeScope(NotesScope scope, string search)
    {
        _scope = scope;
        _search.Text = search;
        BuildScopes();
        Populate();
    }

    /// <summary>自检（N3）：勾上这几条（墙上），工具栏换成整批的；null 清掉。</summary>
    internal void ProbeMark(IReadOnlyList<string>? ids)
    {
        if (ids is null)
        {
            ClearMarks();
            return;
        }

        _marked.Clear();
        _marked.UnionWith(ids);
        MarkWallFocus(bringIntoView: false);
        BuildActions();
    }

    internal void ProbeExpand(string id) => ExpandCard(id);

    internal void ProbeCollapse() => CollapseCard();

    /// <summary>
    /// 便签墙 ↔ 列表（Ctrl+1 / Ctrl+2、工具栏的分段）：交叉淡变（mac 2026-12-09 设置焕新 5b A4，settle；不做形变）——走的那个淡掉、
    /// 不接鼠标，来的那个淡进来；淡完再拆墙上建着的卡片。系统关了动画效果时直接换。
    /// </summary>
    private void ToggleLayout()
    {
        FrameworkElement leaving = _wallMode ? _wall : _list;
        _wallMode = !_wallMode;
        SettingsService.Current.NotesWindowLayout = _wallMode ? "wall" : "list";
        SettingsService.Save();
        CollapseCard();
        Populate();
        FrameworkElement coming = _wallMode ? _wall : _list;
        var mode = _wallMode;
        if (Motion.Reduced)
        {
            if (!mode)
            {
                ClearWall();
            }

            return;
        }

        var settle = MotionCurves.Of(MotionCurve.Settle)!.Value.Duration;
        leaving.Visibility = Visibility.Visible;
        leaving.IsHitTestVisible = false;
        NoteMotion.FadeTo(leaving, 0, settle, easeIn: true);
        NoteMotion.SetOpacity(coming, 0);
        NoteMotion.FadeTo(coming, 1, settle, easeIn: false);
        After(settle + 0.02, () =>
        {
            leaving.IsHitTestVisible = true;
            NoteMotion.SetOpacity(leaving, 1);
            if (_wallMode != mode)
            {
                return;
            }

            leaving.Visibility = Visibility.Collapsed;
            if (!mode)
            {
                ClearWall();
            }
        });
    }

    private void ToggleArchive(string id)
    {
        if (NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note)
        {
            return;
        }

        var next = NotesWindowRules.SelectionAfterRemoving(id, Notes.Select(item => item.Id).ToList());
        var archiving = !note.IsArchived;
        store.SetArchived(id, archiving);
        _selection = next;
        CollapseCard();
        // 归档的按钮叫「取消归档」、连着归档的合并（同 mac，REVIEW R99）
        if (archiving)
        {
            NoteNotices.ShowArchived(id, note.DisplayTitle);
        }
        else
        {
            NoticeHost.Show(T("已取消归档"), note.DisplayTitle, NoticeTone.Success,
                new NoticeAction(T("撤销"), () => store.SetArchived(id, true, toFront: false)));
        }
    }

    // ---- 多选（N3）----

    /// <summary>多选时归档那一钮叫什么：归档里是「取消归档」，别处「归档」（mac toolbarState.archiveTitle）。</summary>
    private string ArchiveTargetsTitle => _scope == NotesScope.Archive ? T("取消归档") : T("归档");

    /// <summary>
    /// 勾了两条以上时（N3，mac NotesBatchBar）：窗口底部正中浮一条胶囊——「已选 N 条」｜（最近删除里）放回、永久删除…，（别处）固定、归档、
    /// 颜色、删除｜取消选择；列表视图的右栏只写「已选 N 条便签」。和工具栏、右键菜单同一份操作（…Targets）。不多选了就收起。
    /// </summary>
    private void ShowMarking()
    {
        var ids = Marking ? MarkedIds : new List<string>();
        var marking = ids.Count > 1;
        _sheetHost.Visibility = marking ? Visibility.Collapsed : Visibility.Visible;
        if (marking && !_wallMode)
        {
            _noSelection.Text = T("已选 {0} 条便签", ids.Count);
            _noSelection.Visibility = Visibility.Visible;
        }
        else
        {
            _noSelection.Text = T("没有选中的便签");
            _noSelection.Visibility = !_wallMode && _rows.Items.Count > 0 && _selection is null ? Visibility.Visible : Visibility.Collapsed;
        }

        if (!marking)
        {
            if (_batchBar.Visibility == Visibility.Visible && !_batchLeaving)
            {
                // 降下去、淡掉（mac 同一条过渡的退场）；走到一半又勾上了就不收
                _batchLeaving = true;
                _batchBar.IsHitTestVisible = false;
                Motion.SlideTo(_batchBar, 0, Motion.Reduced ? 0 : 24, MotionCurve.Settle);
                Motion.Crossfade(_batchBar, show: false, fromZero: false, animate: true, done: () =>
                {
                    if (_batchLeaving)
                    {
                        _batchLeaving = false;
                        _batchBar.Visibility = Visibility.Collapsed;
                    }
                });
            }

            return;
        }

        _batchRow.Children.Clear();
        var count = new TextBlock
        {
            Text = T("已选 {0} 条", ids.Count),
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _batchRow.Children.Add(count);
        _batchRow.Children.Add(BatchDivider());
        if (_scope == NotesScope.Trash)
        {
            _batchRow.Children.Add(BatchButton(Glyphs.Undo, NotesWindowRules.RestoreTitle, RestoreTargets));
            _batchRow.Children.Add(BatchButton(null, NotesWindowRules.EraseTitle, EraseTargets, danger: true));
        }
        else
        {
            _batchRow.Children.Add(BatchButton(Glyphs.Pin, NotesWindowRules.PinTitle(null), PinTargets));
            _batchRow.Children.Add(BatchButton("\uE7B8", ArchiveTargetsTitle, ArchiveTargets));
            Button? palette = null;
            palette = BatchButton(Glyphs.Palette, NotesWindowRules.ColorTitle, () => ShowColorTargets(palette!));
            _batchRow.Children.Add(palette);
            _batchRow.Children.Add(BatchButton(Glyphs.Delete, NotesWindowRules.DeleteTitle, DeleteTargets, danger: true));
        }

        _batchRow.Children.Add(BatchDivider());
        _batchRow.Children.Add(BatchButton(null, T("取消选择"), ClearMarks));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_batchBar, T("已选 {0} 条便签", ids.Count));
        if (_batchBar.Visibility != Visibility.Visible || _batchLeaving)
        {
            _batchLeaving = false;
            _batchBar.IsHitTestVisible = true;
            _batchBar.Visibility = Visibility.Visible;
            // 从底下升上来、淡入（mac .move(edge: .bottom) + opacity，settle）；关了动画效果时只淡入
            Motion.Entrance(_batchBar, MotionCurve.Settle, rise: 24);
        }
    }

    /// <summary>整批那一条上的一个钮（无边框，13 号字；有符号的符号 + 字，危险色的字和符号都染）。</summary>
    private static Button BatchButton(string? glyph, string title, Action action, bool danger = false)
    {
        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (glyph is not null)
        {
            label.Children.Add(new FontIcon { Glyph = glyph, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        }

        label.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        var button = new Button
        {
            Content = label,
            Padding = new Thickness(6, 3, 6, 4),
            MinHeight = 0,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (danger)
        {
            button.Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
        }

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, title);
        button.Click += (_, _) => action();
        return button;
    }

    private static Border BatchDivider() => new()
    {
        Width = 1,
        Height = 16,
        Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
        VerticalAlignment = VerticalAlignment.Center,
    };

    // ---- 工具栏、整批那一条、右键菜单共用的操作：多选时对着勾上的（按现在的顺序），否则右边 / 编辑卡上那一条（mac …Targets）----

    private void RestoreTargets()
    {
        if (Marking && MarkedIds is { Count: > 1 } ids)
        {
            RunBatch(ids, (book, id, now) => book.Restore(id, now), T("已放回 {0} 条", ids.Count));
            return;
        }

        Run(id => NoteStore.Instance?.Restore(id));
    }

    private void EraseTargets()
    {
        if (Marking && MarkedIds is { Count: > 1 } ids)
        {
            _ = EraseMarkedAsync(ids);
            return;
        }

        _ = EraseSelectedAsync();
    }

    /// <summary>固定：多选时有没固定的就全固定，都固定着就全取消（mac pinTargets）。</summary>
    private void PinTargets()
    {
        if (Marking && MarkedIds is { Count: > 1 } ids)
        {
            var pins = ids.Any(id => NoteStore.Instance?.Book.Find(id) is { IsPinned: false });
            RunBatch(ids, (book, id, now) => book.SetPinned(id, pins, now), null);
            return;
        }

        if (SelectedNote is { } note)
        {
            NoteStore.Instance?.SetPinned(note.Id, !note.IsPinned);
        }
    }

    /// <summary>归档：多选时整批归档（归档里是整批取消归档）；最近删除里没有归档。</summary>
    private void ArchiveTargets()
    {
        if (_scope == NotesScope.Trash)
        {
            return;
        }

        if (Marking && MarkedIds is { Count: > 1 } ids)
        {
            var archiving = _scope != NotesScope.Archive;
            RunBatch(ids, (book, id, now) => book.SetArchived(id, archiving, now), archiving ? T("已归档 {0} 条", ids.Count) : T("已取消归档 {0} 条", ids.Count),
                () => NoteStore.Instance?.Batch(ids, (book, id, now) => book.SetArchived(id, !archiving, now, toFront: false)));
            return;
        }

        Run(ToggleArchive);
    }

    private void DeleteTargets()
    {
        if (Marking && MarkedIds.Count > 1)
        {
            DeleteMarked();
            return;
        }

        Run(RemoveSelected);
    }

    /// <summary>颜色菜单：一条时和右键「颜色 ›」同一份（8 种｜自定义的｜其他颜色…）；多选时选一种全换上（没有「其他颜色…」：取色面板一次改一条）。</summary>
    private void ShowColorTargets(FrameworkElement anchor)
    {
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom };
        FillTargetColors(menu.Items);
        if (menu.Items.Count > 0)
        {
            menu.ShowAt(anchor);
        }
    }

    /// <summary>工具栏的颜色菜单、多选时右键「颜色 ›」的那几项。</summary>
    private void FillTargetColors(IList<MenuFlyoutItemBase> items)
    {
        if (Marking && MarkedIds is { Count: > 1 } ids)
        {
            var notes = ids.Select(id => NoteStore.Instance?.Book.Find(id)).OfType<Note>().ToList();
            var dark = Theme.EffectiveTheme == ElementTheme.Dark;
            foreach (var choice in NotePaper.ColorChoices(notes.Count > 0 ? notes[0].Color : 0, NotePaper.RecentColors(SettingsService.Current.NotesRecentColors), other: false))
            {
                if (choice.Color is not { } color)
                {
                    continue;
                }

                var item = new MenuFlyoutItem { Text = choice.Title, Icon = NoteSheetView.Swatch(NotePaper.Of(color).Tone(dark)) };
                item.Click += (_, _) => RunBatch(ids, (book, id, now) => book.SetColor(id, color, now), null);
                items.Add(item);
            }
        }
        else if (SelectedNote is { } current)
        {
            NoteSheetView.FillColors(items, current, _wallMode ? _wallScroll : _rows);
        }
    }

    /// <summary>对勾上的那几条整批做一件事：一次落盘；做完清掉勾选，要的话底部说一句（带「撤销」）。</summary>
    private void RunBatch(IReadOnlyList<string> ids, Func<NoteBook, string, long, bool> change, string? said, Action? undo = null)
    {
        if (NoteStore.Instance is not { } store)
        {
            return;
        }

        var count = store.Batch(ids, change);
        ClearMarks();
        Log.Info($"notes.batch count={count}");
        if (said is not null && count > 0)
        {
            if (undo is not null)
            {
                NoticeHost.Show(said, string.Empty, NoticeTone.Success, new NoticeAction(T("撤销"), undo));
            }
            else
            {
                NoticeHost.Show(said, string.Empty, NoticeTone.Success);
            }
        }
    }

    /// <summary>整批删除（进最近删除）：一次 Ctrl+Z / 提示上的「撤销」整批放回。</summary>
    private void DeleteMarked()
    {
        var ids = MarkedIds;
        if (ids.Count == 0 || NoteStore.Instance is not { } store)
        {
            return;
        }

        CollapseCard();
        store.Batch(ids, (book, id, now) => book.Delete(id, now));
        _deleted.Add(ids);
        ClearMarks();
        NoticeHost.Show(T("已删除 {0} 条", ids.Count), T("在最近删除里留 {0} 天", NoteBook.TrashDays), NoticeTone.Success,
            new NoticeAction(T("撤销"), () =>
            {
                _deleted.Remove(ids);
                NoteStore.Instance?.Batch(ids, (book, id, now) => book.Restore(id, now));
            }));
    }

    private async Task EraseMarkedAsync(List<string> ids)
    {
        if (await ConfirmAsync(T("永久删除这 {0} 条便签？", ids.Count), T("它们会被永久删除，不能撤销。"), T("永久删除")))
        {
            // 确认框开着时别处放回了的不删
            var still = ids.Where(id => NoteStore.Instance?.Book.Find(id) is { DeletedAt: not null }).ToList();
            NoteStore.Instance?.Erase(still);
            ClearMarks();
        }
    }

    private void ClearMarks()
    {
        if (_marked.Count == 0)
        {
            return;
        }

        _marked.Clear();
        _populating = true;
        try
        {
            if (_rows.SelectedItems.Count > 1)
            {
                _rows.SelectedItems.Clear();
            }
        }
        finally
        {
            _populating = false;
        }

        if (_wallMode)
        {
            MarkWallFocus(bringIntoView: false);
        }

        BuildActions();
    }

    /// <summary>Ctrl+A（N3）：看得见的全勾上。</summary>
    private void MarkAll()
    {
        if (_wallMode)
        {
            _marked.Clear();
            _marked.UnionWith(_wallIds);
            MarkWallFocus(bringIntoView: false);
            BuildActions();
        }
        else
        {
            _rows.SelectAll();
        }
    }

    /// <summary>墙上 Ctrl 点 / Shift 点一张（N3）：Ctrl 勾上 / 去掉，Shift 从选中的那张勾到这张（屏上的顺序）。</summary>
    private void MarkWallCard(string id, bool range)
    {
        if (range && _wallIds.IndexOf(_wallFocus ?? _selection ?? id) is var from and >= 0 && _wallIds.IndexOf(id) is var to and >= 0)
        {
            _marked.Clear();
            _marked.UnionWith(_wallIds.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1));
        }
        else
        {
            if (_marked.Count == 0 && (_wallFocus ?? _selection) is { } current && current != id)
            {
                _marked.Add(current);
            }

            if (!_marked.Remove(id))
            {
                _marked.Add(id);
            }
        }

        MarkWallFocus(bringIntoView: false);
        BuildActions();
    }

    private void RemoveSelected(string id)
    {
        if (NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note)
        {
            return;
        }

        var next = NotesWindowRules.SelectionAfterRemoving(id, Notes.Select(item => item.Id).ToList());
        if (note.DeletedAt is not null)
        {
            _ = EraseSelectedAsync();
            return;
        }

        store.Delete(id);
        _deleted.Add(new[] { id });
        _selection = next;
        CollapseCard();
        NoteNotices.ShowDeleted(id, undoKey: true);
    }

    private void FloatSelected()
    {
        if (_selection is { } id)
        {
            NoteFloats.Toggle(id);
            BuildActions();
        }
    }

    private async Task EraseSelectedAsync()
    {
        if (_selection is not { } id || NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note)
        {
            return;
        }

        if (await ConfirmAsync(T("永久删除「{0}」？", note.DisplayTitle), T("这条便签会被永久删除，不能撤销。"), T("永久删除")))
        {
            var next = NotesWindowRules.SelectionAfterRemoving(id, Notes.Select(item => item.Id).ToList());
            store.Erase(id);
            _selection = next;
        }
    }

    private async Task EmptyTrashAsync()
    {
        if (NoteStore.Instance is not { } store || store.Book.Trashed.Count == 0)
        {
            return;
        }

        var count = store.Book.Trashed.Count;
        if (await ConfirmAsync(T("清空最近删除？"), T("里面的 {0} 条便签会被永久删除，不能撤销。", count), T("清空")))
        {
            store.EmptyTrash();
        }
    }

    private async Task<bool> ConfirmAsync(string title, string text, string verb)
    {
        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = title,
            Content = text,
            PrimaryButtonText = verb,
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _root.XamlRoot,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>一条的右键菜单（mac rowItems：不带图标、不写键位）；多选时点在勾上的那几条之一上是整批的那几项（mac batchItems）。</summary>
    private MenuFlyout ContextMenu(Note note)
    {
        var menu = new MenuFlyout();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            if (NoteStore.Instance?.Book.Find(note.Id) is not { } current)
            {
                return;
            }

            void Add(string text, Action action, bool danger = false)
            {
                var item = new MenuFlyoutItem { Text = text };
                if (danger)
                {
                    item.Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
                }

                item.Click += (_, _) => action();
                menu.Items.Add(item);
            }

            var colors = new MenuFlyoutSubItem { Text = NotesWindowRules.ColorTitle };
            if (Marking && MarkedIds is { Count: > 1 } ids && ids.Contains(current.Id))
            {
                if (_scope == NotesScope.Trash)
                {
                    Add(T("放回 {0} 条", ids.Count), RestoreTargets);
                    menu.Items.Add(new MenuFlyoutSeparator());
                    Add(T("永久删除 {0} 条…", ids.Count), EraseTargets, danger: true);
                    return;
                }

                Add(T("固定 / 取消固定"), PinTargets);
                Add(_scope == NotesScope.Archive ? T("取消归档 {0} 条", ids.Count) : T("归档 {0} 条", ids.Count), ArchiveTargets);
                FillTargetColors(colors.Items);
                menu.Items.Add(colors);
                menu.Items.Add(new MenuFlyoutSeparator());
                Add(T("删除 {0} 条", ids.Count), DeleteTargets, danger: true);
                return;
            }

            if (current.DeletedAt is not null)
            {
                Add(NotesWindowRules.RestoreTitle, () => NoteStore.Instance?.Restore(current.Id));
                menu.Items.Add(new MenuFlyoutSeparator());
                Add(NotesWindowRules.EraseTitle, () =>
                {
                    _selection = current.Id;
                    _ = EraseSelectedAsync();
                }, danger: true);
                Add(NotesWindowRules.EmptyTrashTitle, () => _ = EmptyTrashAsync(), danger: true);
                return;
            }

            Add(NotesWindowRules.PinTitle(current), () => NoteStore.Instance?.SetPinned(current.Id, !current.IsPinned));
            Add(NotesWindowRules.ArchiveTitle(current), () => ToggleArchive(current.Id));
            Add(NotesWindowRules.SingleExportTitle, () => _ = NotesTransfer.ExportOneAsync(current.Id, Content.XamlRoot));
            NoteSheetView.FillColors(colors.Items, current, _wallMode ? _wallScroll : _rows);
            menu.Items.Add(colors);
            if (current.IsActive)
            {
                Add(NotesWindowRules.FloatTitle(NoteFloats.IsFloating(current.Id), SettingsService.Current.NotesDeckEnabled),
                    () => NoteFloats.Toggle(current.Id));
            }

            menu.Items.Add(new MenuFlyoutSeparator());
            Add(NotesWindowRules.DeleteTitle, () => RemoveSelected(current.Id), danger: true);
        };
        return menu;
    }

    // ---- 便签墙 ----
    // 只建可见区附近的卡片（R108，mac NotesWallView + ListWindow）：位置全按排法算（NoteWall.Arrange），卡片的高按便签记下（_cardHeights：
    // 标题、正文、固定、删没删没变就不再量）；顶在可见区附近的（NoteWall.Reach）当场量，往下的先按 EstimatedHeight 排、在后面几轮分批量好
    // （一轮最多 8 ms，量完按真的高重排一次，挪的都在看不见的地方）。只建 NoteWall.Visible 那几张（加上方向键挑中的、正拖着的），
    // 滚动位置按段记，跨段才重算；卡片的视图按便签留着（_wallViews），滚出去的拆掉。
    // 拖动排序（R108，mac cardGesture）：按下就开始跟，挪过 4 才算拖（只在「全部」里、没在搜索时；触屏不拖，点一下照样开）；被拖的跟着指针走、
    // 立正，指针进到同一段里另一张的里面（四边各收 20%）时它让到那个位置，别的卡片滑开（glide）；落点只看拖动开始时那份排法
    // （NoteWall.DropTarget）；松手按 NoteWall.StoreIndex 写回仓库的顺序（NoteBook.Move：只改它自己的顺序值、记改顺序的时刻，同步照合）。
    // 拖到可见区外不会自己滚（同 mac 的 ponytail）。
    // 拖着的那张像捏着一张纸（mac 0.11.0 手感 F4）：绕按下的那一点按横向手速歪（NoteWall.Lever / Swing，每 1000 DIP/秒 6°、最多 8°），
    // swing 那根真弹簧追（换目标带着速度，NoteMotion.Swing）；停手 60 ms 回 0（冲过一点再摆正），松手 / 被取消后同一根弹簧摆停。转的是外层 holder 的手递 visual（Composition，合成器里跑）：
    // 卡片本身的 Rotation 给排法的倾斜和立正用（XAML 的 Rotation 和 Composition 的转动不能用在同一个元素上），两层叠起来。
    // 支点各认各的：刚松手、还在摆的上一张留着它自己 visual 上的支点摆回 0，不会被新拖的那张换掉。系统关了动画效果时不歪。

    /// <summary>卡片的高看的东西：显示的标题、正文、固定（标题让出图钉的位置）、在不在最近删除（那里显示原文）、顶上那张缩略图多高（0 = 没有）。</summary>
    private readonly record struct CardKey(string Title, string Body, bool Pinned, bool Deleted, double Thumbnail);

    private CardKey KeyOf(NoteStore store, Note note, NoteBook.Summary summary)
        => new(summary.Title, note.Body, note.IsPinned, note.DeletedAt is not null, ThumbnailOf(store, note));

    // 问过宽高的（读不出来的也在里面，不反复试；同步把图拿下来了再问一遍，ImagesArrived）、还在读几张
    private readonly HashSet<Guid> _thumbnailsAsked = new();
    private int _thumbnailsReading;

    /// <summary>
    /// 卡片顶上那张缩略图（正文里的第一张图，mac WallThumbnail）多高：宽高读过就按它算；没读过的去读文件头，这一批都读到了重排一遍墙
    /// （CardKey 变了，那几张自己重建）。文件不在、读不出来的是 0，不放。
    /// </summary>
    private double ThumbnailOf(NoteStore store, Note note)
    {
        if (store.Images is not { } images || NoteImages.First(note.Body) is not { } image)
        {
            return 0;
        }

        if (images.CachedSize(image.Id) is { } size)
        {
            return NoteWall.ThumbnailHeight(size.Width, size.Height);
        }

        if (_thumbnailsAsked.Add(image.Id))
        {
            _ = ReadThumbnailSizeAsync(images, image);
        }

        return 0;
    }

    /// <summary>同步把这几张图拿下来了：引用它们的卡片长出缩略图（mac imageArrivals）。</summary>
    public static void ImagesArrived(IReadOnlySet<Guid> ids)
    {
        if (_instance is { } window)
        {
            window._thumbnailsAsked.ExceptWith(ids);
            window.ArrangeWall();
        }
    }

    private async Task ReadThumbnailSizeAsync(NoteImageStore images, NoteImages.Image image)
    {
        _thumbnailsReading++;
        // 先让这一遍排完：文件不在时下面当场就读完了，不能排到一半又排一遍
        await Task.Yield();
        await images.SizeOfAsync(image);
        if (--_thumbnailsReading == 0 && ReferenceEquals(_instance, this))
        {
            ArrangeWall();
        }
    }

    /// <summary>墙上建着的一张：外层 holder（摆在墙上、拖动让位时 Composition 挪它）、卡片本身（纸、倾斜、挑中时的描边）、底下那行小字（每次重排换一下时间）。
    /// Offset 是 holder 现在被挪向的位移（拖动让位时不为 0）。</summary>
    private sealed class WallCard(CardKey key, int color, bool dark, Grid holder, Border card, TextBlock footer)
    {
        public CardKey Key { get; } = key;
        public int Color { get; } = color;
        public bool Dark { get; } = dark;
        public Grid Holder { get; } = holder;
        public Border Card { get; } = card;
        public TextBlock Footer { get; } = footer;
        public Vector2 Offset { get; set; }
        public bool Placed { get; set; }

        /// <summary>排法给它的倾斜（不悬停、没拖着、没挑中时就这么斜）、鼠标在不在上面、是不是方向键挑中的那张。</summary>
        public double Tilt { get; set; }
        public bool Hovered { get; set; }
        public bool Selected { get; set; }

        /// <summary>放大成了编辑卡、自己淡掉了（mac OpenFade）。</summary>
        public bool Hidden { get; set; }
    }

    /// <summary>正拖着的那张：编号、拖动开始时那份排法里原来是第几张、现在让到第几张、按下时指针离卡片左上角多远、
    /// 按在哪一半（NoteWall.Lever，拖着摆用）。</summary>
    private sealed class WallDrag(string id, int from, Vector2 grab, double lever)
    {
        public string Id { get; } = id;
        public int From { get; } = from;
        public int To { get; set; } = from;
        public Vector2 Grab { get; } = grab;
        public double Lever { get; } = lever;

        /// <summary>上一次量手速时指针的横坐标和时间戳（微秒，PointerPoint.Timestamp）；还没量过是 NaN。</summary>
        public double SpeedX { get; set; } = double.NaN;
        public ulong SpeedStamp { get; set; }
    }

    private readonly Dictionary<string, (CardKey Key, double Height)> _cardHeights = new(StringComparer.Ordinal);
    private readonly Dictionary<string, WallCard> _wallViews = new(StringComparer.Ordinal);
    private readonly List<TextBlock> _wallHeaders = new();
    private readonly HashSet<string> _pendingHeights = new(StringComparer.Ordinal);
    private List<(string? Title, IReadOnlyList<string> Ids)> _wallSections = new();
    private Dictionary<string, Note> _wallNotes = new(StringComparer.Ordinal);
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _measureTimer;
    private int _wallBand;
    private double _wallWidth;

    /// <summary>拖动开始时那份排法（落点只看它）；拖着时墙上画的是让过位的那份（_wallLayout）。</summary>
    private NoteWall.Layout? _wallBase;
    private WallDrag? _wallDrag;

    // 按下了一张卡片（还没算拖）：哪张、按下的地方（墙的坐标）
    private string? _wallPressed;
    private Vector2 _wallPressedAt;

    // 拖着摆（mac 手感 F4）：正在摆的那张的外层、绕哪一点（holder 自己的坐标）、现在追着的角度；停手 60 ms 回 0 的计时
    private Grid? _swingHolder;
    private Vector2 _swingCenter;
    private double _swingAngle;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _swingRelax;

    /// <summary>能拖动排序：「全部」里、没在搜索（墙；列表另有 CanReorder）。</summary>
    private bool CanReorderWall => _scope == NotesScope.All && !SortedByModified && Core.Search.Tokens(_search.Text).Length == 0;

    private double WallViewport => _wallScroll.ViewportHeight > 0 ? _wallScroll.ViewportHeight : 600;

    /// <summary>按现在的视图、搜索词分好段（固定的在前，最近删除里不分）；仓库变了、换了视图 / 搜索词时调，之后 ArrangeWall。</summary>
    private void BuildWallSections()
    {
        var notes = Notes;
        _wallNotes = notes.ToDictionary(note => note.Id, StringComparer.Ordinal);
        var pinned = notes.Where(note => note.IsPinned && _scope != NotesScope.Trash).Select(note => note.Id).ToList();
        var others = notes.Where(note => !(note.IsPinned && _scope != NotesScope.Trash)).Select(note => note.Id).ToList();
        _wallSections = _scope == NotesScope.Trash || pinned.Count == 0
            ? new List<(string? Title, IReadOnlyList<string> Ids)> { (null, notes.Select(note => note.Id).ToList()) }
            : new List<(string? Title, IReadOnlyList<string> Ids)> { (T("已固定"), pinned), (L10n.Id("wall.others", "其他"), others) };
        if (NoteStore.Instance is { } store)
        {
            // 不在了的便签不再记它的高
            foreach (var gone in _cardHeights.Keys.Where(id => store.Book.Find(id) is null).ToList())
            {
                _cardHeights.Remove(gone);
            }
        }
    }

    /// <summary>
    /// 排墙、建看得见的卡片。animate：位置变了的卡片从原来画在的地方滑过去（顺序变了、拖完落下；同 mac：窗口改宽、打字变高、滚动不动画）。
    /// 拖着一张时墙上是让过位的样子（各段的张数不变，只在同一段里挪）。
    /// </summary>
    private void ArrangeWall(bool animate = false)
    {
        if (!_wallMode || NoteStore.Instance is not { } store)
        {
            return;
        }

        var width = _wallScroll.ActualWidth > 0 ? _wallScroll.ActualWidth : 1000;
        animate &= Math.Abs(width - _wallWidth) < 0.5;
        _wallWidth = width;
        var ordered = _wallSections.SelectMany(section => section.Ids).ToList();
        var reach = NoteWall.Reach(_wallBand, WallViewport);
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var built = new Dictionary<string, WallCard>(StringComparer.Ordinal);
        _pendingHeights.Clear();
        var based = NoteWall.Arrange(_wallSections, width, (index, top) => HeightOf(store, ordered[index], top < reach, dark, built));
        _wallBase = based;
        var shown = based;
        if (_wallDrag is { } drag)
        {
            if (drag.From >= based.Ids.Count || based.Ids[drag.From] != drag.Id || !CanReorderWall)
            {
                // 拖着的时候墙变了（它被删了、别处改了顺序）、或者拖不了了（打了搜索词、换了视图、换成按最近修改排，同 mac
                // onChange(of: canReorder)）：当没拖
                _wallDrag = null;
                SettleSwing();
            }
            else if (drag.To != drag.From)
            {
                shown = ArrangeMoved(drag, width);
            }
        }

        _wallLayout = shown;
        _wallIds = shown.Ids.ToList();
        _wallCanvas.Height = shown.Height;
        _wallCanvas.Width = width;
        PlaceHeaders(shown);
        Materialize(store, shown, dark, built, animate);
        MarkWallFocus(bringIntoView: false);
        if (_pendingHeights.Count > 0)
        {
            StartMeasuring();
        }
    }

    /// <summary>拖着时让过位的各段：第 from 张挪成第 to 张（同一段里），各段张数不变。</summary>
    private List<(string? Title, IReadOnlyList<string> Ids)> MovedSections(int from, int to)
    {
        var moved = NoteWall.Moved(_wallSections.SelectMany(section => section.Ids).ToList(), from, to);
        var result = new List<(string? Title, IReadOnlyList<string> Ids)>();
        var start = 0;
        foreach (var (title, ids) in _wallSections)
        {
            result.Add((title, moved.GetRange(start, ids.Count)));
            start += ids.Count;
        }

        return result;
    }

    /// <summary>拖着时让过位的那份排法：卡片的高只用记下的（没量过的按估计的），不当场量。</summary>
    private NoteWall.Layout ArrangeMoved(WallDrag drag, double width)
    {
        var sections = MovedSections(drag.From, drag.To);
        var ids = sections.SelectMany(section => section.Ids).ToList();
        return NoteWall.Arrange(sections, width,
            (index, _) => _cardHeights.TryGetValue(ids[index], out var cached) ? cached.Height : NoteWall.EstimatedHeight);
    }

    /// <summary>一张卡片的高：记下的（标题、正文、固定、删没删没变）；没有就看要不要当场量——顶在可见区附近的量（顺手把卡片建好留给 Materialize），
    /// 往下的先按估计的高、记进待量的。</summary>
    private double HeightOf(NoteStore store, string id, bool measureNow, bool dark, Dictionary<string, WallCard> built)
    {
        if (!_wallNotes.TryGetValue(id, out var note))
        {
            return NoteWall.EstimatedHeight;
        }

        var summary = store.Book.SummaryOf(note);
        var key = KeyOf(store, note, summary);
        if (_cardHeights.TryGetValue(id, out var cached) && cached.Key == key)
        {
            return cached.Height;
        }

        if (!measureNow)
        {
            // 往下的先不量：改过的按上次量的高（比估计的近），没量过的按估计的
            _pendingHeights.Add(id);
            return _cardHeights.TryGetValue(id, out var stale) ? stale.Height : NoteWall.EstimatedHeight;
        }

        var (card, height) = Card(note, summary, key, dark);
        _cardHeights[id] = (key, height);
        built[id] = card;
        return height;
    }

    /// <summary>往下那些按估计的高排着的：一轮最多量 8 ms（按墙上的顺序），都量好了按真的高重排一次。拖着的时候不量。</summary>
    private void StartMeasuring()
    {
        if (_measureTimer is null)
        {
            _measureTimer = WindowRelease.CreateTimer(this, MeasureSome);
            _measureTimer.Interval = TimeSpan.FromMilliseconds(16);
        }

        if (!_measureTimer.IsRunning)
        {
            _measureTimer.Start();
        }
    }

    private void MeasureSome()
    {
        if (_wallDrag is not null || _wallPressed is not null)
        {
            return;
        }

        if (!_wallMode || NoteStore.Instance is not { } store || _pendingHeights.Count == 0)
        {
            _measureTimer?.Stop();
            return;
        }

        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var id in _wallSections.SelectMany(section => section.Ids).Where(_pendingHeights.Contains).ToList())
        {
            _pendingHeights.Remove(id);
            if (_wallNotes.TryGetValue(id, out var note))
            {
                var summary = store.Book.SummaryOf(note);
                var key = KeyOf(store, note, summary);
                // 只量高：标题和正文那一块排一遍就够，不建整张卡片（R108 审查）
                _cardHeights[id] = (key, MeasureCard(note, summary, key, dark));
            }

            if (clock.ElapsedMilliseconds >= 8)
            {
                return;
            }
        }

        _measureTimer?.Stop();
        ArrangeWall();
    }

    private void PlaceHeaders(NoteWall.Layout layout)
    {
        foreach (var old in _wallHeaders)
        {
            _wallCanvas.Children.Remove(old);
        }

        _wallHeaders.Clear();
        foreach (var header in layout.Headers)
        {
            var label = new TextBlock
            {
                Text = header.Title,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = Theme.TertiaryText(),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHeadingLevel(label, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
            Canvas.SetLeft(label, header.Frame.X);
            Canvas.SetTop(label, header.Frame.Y + 4);
            _wallCanvas.Children.Add(label);
            _wallHeaders.Add(label);
        }
    }

    /// <summary>建 NoteWall.Visible 那几张（留着的视图照用、换一下底下的时间；改过的重建），摆到排法给的位置，滚出去的拆掉。</summary>
    private void Materialize(NoteStore store, NoteWall.Layout layout, bool dark, Dictionary<string, WallCard> built, bool animate)
    {
        var visible = NoteWall.Visible(layout, _wallBand, WallViewport, new[] { _wallFocus, _wallDrag?.Id });
        var wanted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var index in visible)
        {
            var id = layout.Ids[index];
            if (!_wallNotes.TryGetValue(id, out var note))
            {
                continue;
            }

            wanted.Add(id);
            var summary = store.Book.SummaryOf(note);
            var key = KeyOf(store, note, summary);
            // 按着 / 拖着的那张不重建（R108 审查：拆了它的 holder 指针就丢了，「丢了指针」又会排一遍墙，画布上多出一张孤儿卡片）；松手后再换
            var held = id == _wallPressed || id == _wallDrag?.Id;
            if (!_wallViews.TryGetValue(id, out var view) || (!held && (view.Key != key || view.Color != note.Color || view.Dark != dark)))
            {
                if (view is not null)
                {
                    _wallCanvas.Children.Remove(view.Holder);
                }

                if (built.TryGetValue(id, out var fresh) && fresh.Key == key)
                {
                    view = fresh;
                }
                else
                {
                    var made = Card(note, summary, key, dark);
                    view = made.Card;
                    _cardHeights[id] = (key, made.Height);
                }

                _wallViews[id] = view;
                _wallCanvas.Children.Add(view.Holder);
            }
            else
            {
                view.Footer.Text = NotesWindowRules.Ago(note, NoteStore.Now, TimeZoneInfo.Local);
            }

            var frame = layout.Frames[index];
            view.Holder.Width = frame.Width;
            view.Holder.Height = frame.Height;
            view.Card.Width = frame.Width;
            view.Card.Height = frame.Height;
            var dragged = _wallDrag?.Id == id;
            // 倾斜不是动效：系统关了动画效果也照样斜（同 mac）；拖着的、鼠标停着的那张立正、抬起来，方向键挑中的只立正
            view.Tilt = layout.Tilts[index];
            // 挑中的、勾上的（多选）都立正（mac isSelected 含勾上的）
            view.Selected = id == _wallFocus || (Marking && _marked.Contains(id));
            view.Card.CenterPoint = new Vector3((float)(frame.Width / 2), (float)(frame.Height / 2), 0);
            Pose(view, raised: dragged || view.Hovered);
            Canvas.SetZIndex(view.Holder, dragged ? 10_000 : 0);
            if (dragged)
            {
                continue;
            }

            Put(view, new Vector2((float)frame.X, (float)frame.Y), animate);
        }

        foreach (var gone in _wallViews.Keys.Where(id => !wanted.Contains(id)).ToList())
        {
            _wallCanvas.Children.Remove(_wallViews[gone].Holder);
            _wallViews.Remove(gone);
        }

        // 放大成编辑卡的那张重建 / 滚进来时照样藏着（新建的 holder 是不透明的）
        if (_editing)
        {
            HideOpenedCard(fade: false);
        }
    }

    /// <summary>把一张摆到 target（墙的坐标）：animate 时从它现在画在的地方（位置 + 正被挪向的位移）滑过去（glide），不然直接到。</summary>
    private static void Put(WallCard view, Vector2 target, bool animate)
    {
        var current = new Vector2((float)Canvas.GetLeft(view.Holder), (float)Canvas.GetTop(view.Holder)) + view.Offset;
        Canvas.SetLeft(view.Holder, target.X);
        Canvas.SetTop(view.Holder, target.Y);
        var from = current - target;
        if (animate && view.Placed && from.Length() > 0.5f)
        {
            NoteMotion.SetTranslation(view.Holder, new Vector3(from, 0));
            NoteMotion.TranslateTo(view.Holder, Vector3.Zero, MotionCurve.Glide);
        }
        else if (view.Offset != Vector2.Zero)
        {
            NoteMotion.SetTranslation(view.Holder, Vector3.Zero);
        }

        view.Offset = Vector2.Zero;
        view.Placed = true;
    }

    /// <summary>
    /// 一张卡片的姿势（mac WallCard）：悬停 / 拖着的立正、放大到 1.02（NoteWall.LiftScale，绕卡片中心）、往上抬 2、阴影加深（ThemeShadow 跟着
    /// Translation 的 z 走），挑中 / 勾上的只立正（view.Selected，R108 审查），别的时候按排法斜着（NoteWall.Pose）。
    /// animated：第一次要动画时给卡片挂上 XAML 的隐式过渡（旋转、位移、缩放各 0.26 s），之后姿势变了都过渡过去——不在建卡片时就挂：
    /// 新建、滚进来的卡片摆初始姿势时不该从 0 转过来。系统关了动画效果时摘掉、直接到位（同 mac）。
    /// 卡片本身只用 XAML 的门面属性（Rotation / Translation / Scale / CenterPoint）；合成器里动的是外层 holder（位置、摆），两层不混用。
    /// ponytail: 隐式过渡用的是系统的缓动，不是 glide 那条弹簧；要一模一样得换成 Composition 动画（卡片的 Translation 已经给阴影用了，得再套一层）。
    /// </summary>
    private static void Pose(WallCard view, bool raised, bool animated = false)
    {
        var card = view.Card;
        if (Motion.Reduced)
        {
            card.RotationTransition = null;
            card.TranslationTransition = null;
            card.ScaleTransition = null;
        }
        else if (animated && card.RotationTransition is null)
        {
            var duration = MotionCurves.Of(MotionCurve.Glide)?.Period ?? TimeSpan.FromMilliseconds(260);
            card.RotationTransition = new ScalarTransition { Duration = duration };
            card.TranslationTransition = new Vector3Transition { Duration = duration };
            card.ScaleTransition = new Vector3Transition { Duration = duration };
        }

        var (angle, rise, depth) = NoteWall.Pose(view.Tilt, raised, view.Selected);
        var rotation = (float)angle;
        var translation = new Vector3(0, -(float)rise, (float)depth);
        var size = raised ? (float)NoteWall.LiftScale : 1f;
        var scale = new Vector3(size, size, 1);
        if (card.Rotation != rotation)
        {
            card.Rotation = rotation;
        }

        if (card.Translation != translation)
        {
            card.Translation = translation;
        }

        if (card.Scale != scale)
        {
            card.Scale = scale;
        }
    }

    /// <summary>鼠标进出一张卡片：立正、抬起来 / 斜回去。触屏不算悬停；编辑卡开着时后面的卡片不认（被那层暗盖着，进来的也不算）。</summary>
    private void HoverCard(string id, Border card, PointerRoutedEventArgs e, bool inside)
    {
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch
            || !_wallViews.TryGetValue(id, out var view) || !ReferenceEquals(view.Card, card))
        {
            return;
        }

        view.Hovered = inside && !_editing;
        if (_wallDrag?.Id != id)
        {
            Pose(view, raised: view.Hovered, animated: true);
            // 放大的那一点压在旁边那张上面
            Canvas.SetZIndex(view.Holder, view.Hovered ? 1 : 0);
        }
    }

    /// <summary>编辑卡开了：停着的那张斜回去（鼠标被那层暗挡着，离开的事件不一定来）。</summary>
    private void ClearCardHover()
    {
        foreach (var view in _wallViews.Values.Where(view => view.Hovered))
        {
            view.Hovered = false;
            Pose(view, raised: false, animated: true);
        }
    }

    // ---- 便签墙的拖动排序（R108）

    private void OnCardPressed(string id, Border card, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_wallCanvas);
        if (!point.Properties.IsLeftButtonPressed || e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch
            || _editing)
        {
            return;
        }

        _wallPressed = id;
        _wallPressedAt = new Vector2((float)point.Position.X, (float)point.Position.Y);
        card.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnCardMoved(string id, PointerRoutedEventArgs e)
    {
        if (_wallPressed != id)
        {
            return;
        }

        var current = e.GetCurrentPoint(_wallCanvas);
        var position = current.Position;
        var point = new Vector2((float)position.X, (float)position.Y);
        if (_wallDrag is null)
        {
            if (!CanReorderWall || (point - _wallPressedAt).Length() < NoteWall.DragSlop || _wallBase is not { } based
                || based.IndexOf(id) is not { } from)
            {
                return;
            }

            var frame = based.Frames[from];
            var grab = _wallPressedAt - new Vector2((float)frame.X, (float)frame.Y);
            _wallDrag = new WallDrag(id, from, grab, NoteWall.Lever(grab.Y, frame.Height));
            _swingRelax?.Stop();
            _swingHolder = null;
            if (_wallViews.TryGetValue(id, out var lifted))
            {
                // 抬起来：立正、阴影加深（glide）、压在别的上面，跟着指针走（位置不做动画）
                NoteMotion.SetTranslation(lifted.Holder, Vector3.Zero);
                lifted.Offset = Vector2.Zero;
                Pose(lifted, raised: true, animated: true);
                Canvas.SetZIndex(lifted.Holder, 10_000);
                // 拖着摆：绕按下的那一点（上一张还在摆的话它留着自己的支点摆完）
                _swingHolder = lifted.Holder;
                _swingCenter = grab;
                _swingAngle = 0;
            }
        }

        if (_wallDrag is not { } drag)
        {
            return;
        }

        if (_wallViews.TryGetValue(id, out var view))
        {
            var origin = point - drag.Grab;
            Canvas.SetLeft(view.Holder, origin.X);
            Canvas.SetTop(view.Holder, origin.Y);
            Lean(drag, point.X, current.Timestamp);
        }

        if (_wallBase is not { } baseLayout)
        {
            return;
        }

        var to = NoteWall.DropTarget(drag.From, drag.To, new PointD(point.X, point.Y), baseLayout);
        if (to == drag.To)
        {
            return;
        }

        // 让位：按让过位的那份排法，别的卡片滑到新位置（glide）；被拖的那张不跟着滑
        drag.To = to;
        var moved = to == drag.From ? baseLayout : ArrangeMoved(drag, _wallWidth);
        _wallLayout = moved;
        _wallIds = moved.Ids.ToList();
        for (var index = 0; index < moved.Ids.Count; index++)
        {
            if (moved.Ids[index] == id || !_wallViews.TryGetValue(moved.Ids[index], out var other))
            {
                continue;
            }

            var target = new Vector2((float)moved.Frames[index].X, (float)moved.Frames[index].Y)
                         - new Vector2((float)Canvas.GetLeft(other.Holder), (float)Canvas.GetTop(other.Holder));
            if (target != other.Offset)
            {
                other.Offset = target;
                NoteMotion.TranslateTo(other.Holder, new Vector3(target, 0), MotionCurve.Glide);
            }
        }
    }

    private void OnCardReleased(string id, Border card, PointerRoutedEventArgs e)
    {
        if (_wallPressed != id)
        {
            return;
        }

        var position = e.GetCurrentPoint(_wallCanvas).Position;
        var moved = (new Vector2((float)position.X, (float)position.Y) - _wallPressedAt).Length();
        var drag = _wallDrag;
        // 先清掉按着的状态再放开指针：放开时同步来的「丢了指针」就不再当成取消
        _wallPressed = null;
        _wallDrag = null;
        card.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
        if (drag is null)
        {
            // 没挪开：Ctrl / Shift 点是多选（N3）；平常点一下 = 清掉勾选、打开编辑卡（双击的第二下落在编辑卡后面那层暗上，不再开一次）
            if (moved < NoteWall.DragSlop && !_editing)
            {
                if (Down(VirtualKey.Control) || Down(VirtualKey.Shift))
                {
                    MarkWallCard(id, range: Down(VirtualKey.Shift));
                    return;
                }

                ClearMarks();
                ExpandCard(id);
            }

            return;
        }

        SettleSwing();
        if (drag.To != drag.From && NoteStore.Instance is { } store && _wallBase is { } based && based.SectionOf(drag.From) is { } section
            && NoteWall.StoreIndex(drag.Id, NoteWall.Moved(based.Ids, drag.From, drag.To), based.Sections[section],
                store.Book.Active.Select(note => note.Id).ToList()) is { } at)
        {
            store.Move(drag.Id, at);
            BuildWallSections();
        }

        // 落下：被拖的那张从松手的地方、让过位的从让到的地方滑到排好的位置（glide）
        ArrangeWall(animate: true);
    }

    /// <summary>
    /// 拖动中按横向手速定歪多少（swing 曲线追，每次从现在的角度接着走），停手 60 ms 没有新的挪动就回 0。手速按两次指针事件之间算，
    /// 间隔不到 8 ms 的攒到一起再算（高回报率的鼠标一下只挪零点几，算出来全是噪声）；角度变化不到 0.2° 不重新起动画。系统关了动画效果时不歪。
    /// </summary>
    private void Lean(WallDrag drag, double x, ulong stamp)
    {
        if (Motion.Reduced || _swingHolder is null)
        {
            return;
        }

        if (double.IsNaN(drag.SpeedX) || stamp <= drag.SpeedStamp)
        {
            drag.SpeedX = x;
            drag.SpeedStamp = stamp;
            return;
        }

        var seconds = (stamp - drag.SpeedStamp) / 1_000_000.0;
        if (seconds < 0.008)
        {
            return;
        }

        var angle = NoteWall.Swing((x - drag.SpeedX) / seconds, drag.Lever);
        drag.SpeedX = x;
        drag.SpeedStamp = stamp;
        SwingTo(angle);
        if (_swingRelax is null)
        {
            _swingRelax = WindowRelease.CreateTimer(this, () => SwingTo(0));
            _swingRelax.Interval = TimeSpan.FromMilliseconds(60);
            _swingRelax.IsRepeating = false;
        }

        _swingRelax.Stop();
        _swingRelax.Start();
    }

    /// <summary>松手、被取消、墙变了：同一根曲线摆回 0（冲过一点再摆正）。</summary>
    private void SettleSwing()
    {
        _swingRelax?.Stop();
        SwingTo(0);
    }

    private void SwingTo(double angle)
    {
        if (_swingHolder is not { } holder || (Math.Abs(angle - _swingAngle) < 0.2 && (angle != 0 || _swingAngle == 0)))
        {
            return;
        }

        _swingAngle = angle;
        // 追手速、停手 / 松手后摆正都是同一根真弹簧，换目标时带着这一刻的速度接着走（冲过竖直一点再摆一两下停，mac「冲过一点再摆正」）
        NoteMotion.Swing(holder, (float)angle, _swingCenter);
    }

    private void OnCardCaptureLost(string id)
    {
        if (_wallPressed != id)
        {
            return;
        }

        _wallPressed = null;
        if (_wallDrag is not null)
        {
            // 被系统取消了：当没拖，都滑回原位。推到下一拍再排：「丢了指针」可能是在排墙的半路上同步来的，不在里面再排一遍
            _wallDrag = null;
            SettleSwing();
            DispatcherQueue.TryEnqueue(() => ArrangeWall(animate: true));
        }
    }

    // ---- 便签墙的键盘（PLAN-v20 N3）

    private NoteWall.Layout? _wallLayout;
    private List<string> _wallIds = new();

    /// <summary>方向键挑中的那张（便签编号；墙重排后照样认得）。</summary>
    private string? _wallFocus;

    private void OnWallKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_wallMode || _editing || _wallLayout is not { } layout || _wallIds.Count == 0)
        {
            return;
        }

        NoteWall.Direction? direction = e.Key switch
        {
            VirtualKey.Up => NoteWall.Direction.Up,
            VirtualKey.Down => NoteWall.Direction.Down,
            VirtualKey.Left => NoteWall.Direction.Left,
            VirtualKey.Right => NoteWall.Direction.Right,
            _ => null,
        };
        if (direction is { } way)
        {
            MoveWallFocus(way, layout);
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Enter or VirtualKey.Space && _wallFocus is { } id && _wallIds.Contains(id))
        {
            ExpandCard(id);
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Delete or VirtualKey.Back && _wallFocus is { } target && _wallIds.Contains(target))
        {
            // 墙上挑中的那张按 Delete / Backspace 删（同 mac ⌘⌫ / ⌫，REVIEW R99；以前只有列表认 Delete）；多选时删勾上的（mac deleteTargets）
            if (Marking && MarkedIds.Count > 1)
            {
                DeleteMarked();
                e.Handled = true;
                return;
            }

            RemoveSelected(target);
            _wallFocus = _selection;
            e.Handled = true;
        }
    }

    /// <summary>往 direction 挑下一张（还没挑过的先挑第一张）；走不动就不动。挑中的那张没建（在可见区外）就先建出来再滚过去。</summary>
    private void MoveWallFocus(NoteWall.Direction direction, NoteWall.Layout layout)
    {
        var current = _wallFocus is { } id ? _wallIds.IndexOf(id) : -1;
        var next = current < 0 ? 0 : NoteWall.Neighbor(current, direction, layout);
        if (next is not { } index || index >= _wallIds.Count)
        {
            return;
        }

        _wallFocus = _wallIds[index];
        if (!_wallViews.ContainsKey(_wallFocus))
        {
            ArrangeWall();
        }

        MarkWallFocus(bringIntoView: true);
    }

    /// <summary>挑中的那张垫上选中底、立正（别的去掉、斜回去），要的话滚进视野；读屏念它的标题、固定、纸色、进度、时间。</summary>
    private void MarkWallFocus(bool bringIntoView)
    {
        foreach (var (id, view) in _wallViews)
        {
            var focused = id == _wallFocus;
            var marked = Marking && _marked.Contains(id);
            // 挑中的、勾上的（N3）：后面垫一块中性的选中底（mac：不用强调色、不描色条色的边；纸色是内容的颜色）
            if (view.Holder.Children[0] is Border plate)
            {
                plate.Visibility = focused || marked ? Visibility.Visible : Visibility.Collapsed;
            }
            // 挑中的、勾上的立正，挑走的、去掉勾的斜回去（同 mac：isSelected 含勾上的，NotesWallView card(isSelected:)；R108 审查）
            var selected = focused || marked;
            if (selected != view.Selected)
            {
                view.Selected = selected;
                Pose(view, raised: view.Hovered || _wallDrag?.Id == id, animated: true);
            }
        }

        if (bringIntoView && _wallFocus is { } focus && _wallViews.TryGetValue(focus, out var target))
        {
            target.Holder.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = !Motion.Reduced, VerticalAlignmentRatio = 0.5 });
            Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(_wallScroll)?.RaiseNotificationEvent(
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.MostRecent,
                Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(target.Card) + SelectionAnnouncement.Comma + target.Footer.Text,
                "notes-wall-focus");
        }
    }

    /// <summary>自检：在墙上按一下方向键（不发真按键，直接走同一条路），返回挑中的那张。</summary>
    internal string? ProbeWallKey(NoteWall.Direction direction)
    {
        if (_wallLayout is { } layout)
        {
            MoveWallFocus(direction, layout);
        }

        return _wallFocus;
    }

    /// <summary>离开便签墙（换成列表）：建着的卡片都拆掉（记下的高留着，换回来不用再量）。</summary>
    private void ClearWall()
    {
        _measureTimer?.Stop();
        _wallDrag = null;
        _wallPressed = null;
        _swingRelax?.Stop();
        _swingHolder = null;
        foreach (var view in _wallViews.Values)
        {
            _wallCanvas.Children.Remove(view.Holder);
        }

        _wallViews.Clear();
    }

    private static Color Shade(NoteShade shade, int paper) => Rgb(NotePaper.Mix(shade.Rgb, paper, shade.Opacity));

    /// <summary>
    /// 墙上的一张卡片：色条、标题（一两行）、开头几行字（超出的截断、底下渐隐）、底下的相对时间；量好的高。外面套一层 holder（摆在墙上、
    /// 拖动让位时 Composition 挪它），卡片本身的姿势（倾斜、抬起、阴影深浅）用它自己的 Rotation / Translation（Pose）。
    /// 按下 / 拖动 / 松手走墙的拖动排序（OnCard*）；鼠标进出是悬停（HoverCard）；触屏不拖，点一下开编辑卡。
    /// </summary>
    private (WallCard Card, double Height) Card(Note note, NoteBook.Summary summary, CardKey key, bool dark)
    {
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        var ink = new SolidColorBrush(Rgb(tone.Ink));
        var secondary = new SolidColorBrush(Rgb(NotePaper.Mix(tone.Ink, tone.Paper, NotePaper.SecondaryOpacity)));
        var (title, body, metrics) = CardText(note, summary, key, paper, tone, dark, ink);
        var stack = new StackPanel { Spacing = NoteWall.TitleGap, Padding = new Thickness(NoteWall.Padding, NoteWall.TopInset, NoteWall.Padding, 0) };
        if (metrics.ThumbnailHeight > 0 && NoteStore.Instance?.Images is { } images && NoteImages.First(note.Body) is { } image)
        {
            // 正文里的第一张图（mac WallThumbnail）：铺满、裁掉多的、居中；解好之前是纸色
            stack.Children.Add(new Border
            {
                Width = NoteWall.TextWidth,
                Height = metrics.ThumbnailHeight,
                Margin = new Thickness(0, 0, 0, NoteWall.ThumbnailGap - NoteWall.TitleGap),
                CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                Background = new ImageBrush
                {
                    ImageSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage
                    {
                        DecodePixelType = Microsoft.UI.Xaml.Media.Imaging.DecodePixelType.Logical,
                        DecodePixelWidth = (int)NoteWall.TextWidth,
                        UriSource = new Uri(images.PathFor(image)),
                    },
                    Stretch = Stretch.UniformToFill,
                },
            });
        }

        stack.Children.Add(title);
        if (body is not null)
        {
            // 超出卡片的截掉（露出 BodyRoom 那么高），底下 FadeHeight 渐隐（同 mac）
            body.MaxHeight = metrics.BodyRoom;
            body.VerticalAlignment = VerticalAlignment.Top;
            body.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, NoteWall.TextWidth, metrics.BodyRoom) };
            stack.Children.Add(metrics.Overflows
                ? (UIElement)new Grid { Height = metrics.BodyRoom, Children = { body, Fade(tone.Paper) } }
                : body);
        }

        // 底下一行：左边相对时间（最近删除里是删的时间），有任务的右边写进度（mac footer）
        var footer = new TextBlock
        {
            Text = NotesWindowRules.Ago(note, NoteStore.Now, TimeZoneInfo.Local),
            FontSize = 11,
            Foreground = secondary,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var foot = new Grid
        {
            Height = NoteWall.FooterHeight,
            ColumnSpacing = 6,
            Margin = new Thickness(NoteWall.Padding, 0, NoteWall.Padding, NoteWall.BottomInset),
            ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } },
            Children = { footer },
        };
        if (summary.Progress is { } progress)
        {
            var tasks = Progress(progress, secondary);
            Grid.SetColumn(tasks, 1);
            foot.Children.Add(tasks);
        }

        var grid = new Grid { Tag = note.Id };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(NoteWall.StripHeight) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(new Border { Background = new SolidColorBrush(Rgb(tone.Strip)) });
        Grid.SetRow(stack, 1);
        grid.Children.Add(stack);
        Grid.SetRow(foot, 2);
        grid.Children.Add(foot);
        if (note.IsPinned)
        {
            // 右上角 10 的实心图钉、次要的墨（mac pin.fill）
            var pin = new FontIcon
            {
                Glyph = "\uE841",
                FontSize = 10,
                Foreground = secondary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, NoteWall.TopInset + 3, NoteWall.Padding, 0),
            };
            Grid.SetRow(pin, 1);
            grid.Children.Add(pin);
        }

        // 纸色的底、卡片圆角（mac card 10 → Windows 8）、墨 14% 的发丝线（增强对比度 45%，mac paper.rule）
        var card = new Border
        {
            Background = new SolidColorBrush(Rgb(tone.Paper)),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            BorderBrush = new SolidColorBrush(Shade(paper.Rule(dark, Theme.IsHighContrast), paper.Tone(dark).Paper)),
            BorderThickness = new Thickness(1),
            Child = grid,
            Translation = new Vector3(0, 0, (float)NoteWall.RestDepth),
            Shadow = new ThemeShadow(),
        };
        // 念的一句（方向键挑中时，MarkWallFocus 再接上时间）：标题、已固定、纸色、任务做到哪（mac accessibilityLabel）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, string.Join(SelectionAnnouncement.Comma, new[]
        {
            summary.Title,
            note.IsPinned ? T("已固定") : string.Empty,
            T(paper.Name),
            summary.Progress is { } done ? Note.ProgressSpoken(done) : string.Empty,
        }.Where(part => part.Length > 0)));
        var id = note.Id;
        card.PointerPressed += (_, e) => OnCardPressed(id, card, e);
        card.PointerMoved += (_, e) => OnCardMoved(id, e);
        card.PointerReleased += (_, e) => OnCardReleased(id, card, e);
        card.PointerCaptureLost += (_, _) => OnCardCaptureLost(id);
        card.PointerEntered += (_, e) => HoverCard(id, card, e, inside: true);
        card.PointerExited += (_, e) => HoverCard(id, card, e, inside: false);
        // 鼠标、笔的点开在松手时认（OnCardReleased：和拖动排序是同一个手势）；触屏不拖，点一下照样开
        card.Tapped += (_, e) =>
        {
            if (e.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch)
            {
                ExpandCard(id);
            }
        };
        card.ContextFlyout = ContextMenu(note);
        // 选中底（MarkWallFocus 开关）：比卡片四周各大 6、圆角卡片 + 6、中性的选中色；增强对比度时加一圈强调色 0.6 的 1 像素描边（mac）
        var plate = new Border
        {
            Margin = new Thickness(-6),
            CornerRadius = new CornerRadius(Theme.Corner("Kitty.Corner.Card").TopLeft + 6),
            Background = Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(18, 0, 0, 0)),
            BorderBrush = Theme.IsHighContrast
                ? new SolidColorBrush(Color.FromArgb(153, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B))
                : null,
            BorderThickness = new Thickness(Theme.IsHighContrast ? 1 : 0),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        var holder = new Grid { Children = { plate, card } };
        return (new WallCard(key, note.Color, dark, holder, card, footer), metrics.Height);
    }

    /// <summary>
    /// 卡片上的字：标题（一两行）和正文那一块（NoteWall.CardLines 排的；最近删除里是原文），按卡片的宽量好，给出卡片的尺寸（NoteWall.Card）。
    /// 建卡片和后台分批量高都从这里来：只量高时不建纸、色条、底下那行和事件（MeasureCard，R108 审查）。
    /// </summary>
    private static (TextBlock Title, StackPanel? Body, NoteWall.CardMetrics Metrics) CardText(
        Note note, NoteBook.Summary summary, CardKey key, NotePaper paper, NoteTone tone, bool dark, Brush ink)
    {
        var title = new TextBlock
        {
            Text = summary.Title,
            FontSize = NoteWall.TitleSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            LineHeight = NoteWall.TitleLine,
            MaxLines = NoteWall.TitleLines,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = ink,
            Width = NoteWall.TitleWidthFor(note.IsPinned),
        };
        var body = note.DeletedAt is null ? CardBody(note, paper, tone, dark, ink) : DeletedBody(note, ink);
        title.Measure(new Windows.Foundation.Size(title.Width, double.PositiveInfinity));
        body?.Measure(new Windows.Foundation.Size(NoteWall.TextWidth, double.PositiveInfinity));
        return (title, body, NoteWall.Card(note.IsPinned, title.DesiredSize.Height, body?.DesiredSize.Height ?? 0, key.Thumbnail));
    }

    /// <summary>只量一张卡片多高（后台分批量往下那些卡片用）。</summary>
    private static double MeasureCard(Note note, NoteBook.Summary summary, CardKey key, bool dark)
    {
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        return CardText(note, summary, key, paper, tone, dark, new SolidColorBrush(Rgb(tone.Ink))).Metrics.Height;
    }

    /// <summary>
    /// 卡片上那段字：标题之后的开头几行（NoteWall.CardLines，PLAN-v16 V2）——标题按几级标题的字号加粗（同正文编辑器）、
    /// 无序列表的符号照原样画成淡色（R108，同 mac「列表符号变淡」：墨的 50%，高对比度 75%）、别的行去掉行内标记；
    /// 代码块里的行用等宽字、垫代码的底（R108，同 mac：逐行铺满字的宽，墨的 8%；不是正文编辑器里那块圆角的底）。
    /// 连着的普通行排在一个 TextBlock 里，连着的代码行排在一块垫了底的 TextBlock 里，从上到下摞起来。没有字返回 null。
    /// </summary>
    private static StackPanel? CardBody(Note note, NotePaper paper, NoteTone tone, bool dark, Brush ink)
    {
        var contrast = Theme.IsHighContrast;
        var faded = new SolidColorBrush(Shade(paper.FadedInk(dark, contrast), tone.Paper));
        var codeFill = new SolidColorBrush(Shade(paper.CodeFill(dark), tone.Paper));
        var mono = new FontFamily("Cascadia Mono, Consolas");
        var panel = new StackPanel { Width = NoteWall.TextWidth };
        TextBlock? text = null;
        TextBlock? code = null;
        foreach (var line in NoteWall.CardLines(note))
        {
            if (line.Kind == NoteWall.CardLineKind.Code)
            {
                text = null;
                if (code is null)
                {
                    var size = NoteStyles.CodeSize(NoteWall.BodySize);
                    code = CardLines(size, ink);
                    code.FontFamily = mono;
                    panel.Children.Add(new Border { Background = codeFill, Child = code });
                }
                else
                {
                    code.Inlines.Add(new Microsoft.UI.Xaml.Documents.LineBreak());
                }

                code.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = line.Text });
                continue;
            }

            code = null;
            if (text is null)
            {
                text = CardLines(NoteWall.BodySize, ink);
                panel.Children.Add(text);
            }
            else
            {
                text.Inlines.Add(new Microsoft.UI.Xaml.Documents.LineBreak());
            }

            switch (line.Kind)
            {
                case NoteWall.CardLineKind.Heading:
                    text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run
                    {
                        Text = line.Text,
                        FontSize = NoteStyles.HeadingSize(line.Level, NoteWall.BodySize),
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    });
                    break;
                case NoteWall.CardLineKind.Bullet:
                    text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = new string(' ', line.Indent) + line.Lead, Foreground = faded });
                    text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = line.Text });
                    break;
                default:
                    text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = line.Text });
                    break;
            }
        }

        return panel.Children.Count > 0 ? panel : null;
    }

    /// <summary>
    /// 超出卡片的字底下那一条渐隐（mac 是正文那一层的渐变蒙版）：WinUI 3 没有不透明度蒙版，纸是一块实色，盖一条从透明到纸色的渐变，看上去一样。
    /// 透明那头用纸色的 RGB、只把不透明度降到 0（用系统的透明色会往白 / 黑那边偏一点）。
    /// </summary>
    private static Border Fade(int paper)
    {
        var solid = Rgb(paper);
        var brush = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0, 1) };
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, solid.R, solid.G, solid.B), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = solid, Offset = 1 });
        return new Border
        {
            Height = NoteWall.FadeHeight,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = brush,
            IsHitTestVisible = false,
        };
    }

    /// <summary>卡片上的一段字：行距是正文编辑器「标准」那一档（同 mac；里面有大一号的标题时那一行自己撑高）。</summary>
    private static TextBlock CardLines(double size, Brush ink, string text = "") => new()
    {
        Text = text,
        FontSize = size,
        LineHeight = NoteStyles.LineHeight(size, NoteSpacing.Standard),
        TextWrapping = TextWrapping.Wrap,
        Foreground = ink,
    };

    /// <summary>最近删除里的卡片：原文（令牌换成「[图片]」），不加样式。没有字返回 null。</summary>
    private static StackPanel? DeletedBody(Note note, Brush ink)
        => NoteImages.Display(note.Body) is { Length: > 0 } text
            ? new StackPanel
            {
                Width = NoteWall.TextWidth,
                Children = { CardLines(NoteWall.BodySize, ink, text) },
            }
            : null;

    /// <summary>
    /// 放大成编辑卡（mac NotesWallView.editorLayer + expandedChanged）：暗的一层淡进来；一块纸从那张卡片**现在**在窗口里的位置长到中央（glide，
    /// NoteWall.PaperRect：卡片滚出了可见区就从中央略小一圈长出来），那张卡片自己淡掉；编辑区晚 0.08 s 用 0.12 s 淡入（编辑区里是 RichEditBox，
    /// 不拿它做缩放）。系统关了动画效果时纸直接在中央、都直接出现。
    /// </summary>
    private void ExpandCard(string id)
    {
        Select(id);
        _wallFocus = id;
        ClearCardHover();
        var size = NoteWall.EditorSize((_wall.ActualWidth > 0 ? _wall.ActualWidth : 1000, _wall.ActualHeight > 0 ? _wall.ActualHeight : 600));
        _cardSheet.View.Width = size.Width;
        _cardSheet.View.Height = size.Height;
        _cardSheet.Show(id);
        var from = PaperSource(id);
        _editing = true;
        _editSerial++;
        _expandedAt = Environment.TickCount64;
        _editCard.Visibility = Visibility.Visible;
        _editCard.IsHitTestVisible = true;
        PaintEditCard();
        var target = EditorRect(size);
        if (Motion.Reduced)
        {
            NoteMotion.FrameTo(_growPaper, target, target, MotionCurve.Instant);
            NoteMotion.SetOpacity(_dim, 1);
            NoteMotion.SetOpacity(_cardFrame, 1);
        }
        else
        {
            NoteMotion.FrameTo(_growPaper, from ?? Inset(target, NoteWall.PaperInset), target, MotionCurve.Glide);
            NoteMotion.SetOpacity(_dim, 0);
            NoteMotion.FadeTo(_dim, 1, MotionCurves.Of(MotionCurve.Glide)!.Value.Duration, easeIn: false);
            NoteMotion.SetOpacity(_cardFrame, 0);
            NoteMotion.FadeTo(_cardFrame, 1, MotionCurves.FadeInSeconds, easeIn: false, TimeSpan.FromSeconds(0.08));
        }

        HideOpenedCard(fade: true);
        DispatcherQueue.TryEnqueue(() =>
        {
            _cardSheet.FocusBody();
            RevealSearchHit(_cardSheet);
        });
        BuildActions();
    }

    /// <summary>
    /// 收回（不管从哪条路：Esc、点暗处、Ctrl+W、删除 / 归档 / 放回、换视图、在别处没了）：编辑区 0.1 s 淡掉、放掉那条（落盘、空白便签交给仓库删）；
    /// 那块纸缩回那张卡片**收回这一刻**在窗口里的位置（settle；按这一刻的排法和滚动位置，卡片滚走了、被筛掉了、删了就在中央略小一圈淡掉），
    /// 卡片淡回来，暗淡掉；焦点回到墙上。墙当场就能点（这一层不接鼠标了），动画放完再拆。系统关了动画效果时当场收。
    /// </summary>
    private void CollapseCard()
    {
        if (!_editing)
        {
            return;
        }

        NoteStore.Instance?.Flush();
        _editing = false;
        var serial = ++_editSerial;
        _editCard.IsHitTestVisible = false;
        var id = _cardSheet.NoteId;
        _wallFocus = id ?? _wallFocus;
        var settle = MotionCurves.Of(MotionCurve.Settle)!.Value.Duration;
        if (Motion.Reduced)
        {
            _editCard.Visibility = Visibility.Collapsed;
            _cardSheet.Show(null);
        }
        else
        {
            var target = EditorRect((_cardSheet.View.Width, _cardSheet.View.Height));
            var to = id is null ? null : PaperSource(id);
            NoteMotion.FadeTo(_cardFrame, 0, MotionCurves.FadeOutSeconds, easeIn: true);
            NoteMotion.FadeTo(_dim, 0, settle, easeIn: false);
            NoteMotion.FrameTo(_growPaper, target, to ?? Inset(target, NoteWall.PaperInset), MotionCurve.Settle, fadeOut: to is null);
            // 编辑区淡完再放掉那条（放掉时编辑区整块收起，不等的话淡不出来）；纸缩完再拆这一层
            After(MotionCurves.FadeOutSeconds, () =>
            {
                if (serial == _editSerial)
                {
                    _cardSheet.Show(null);
                }
            });
            After(settle + 0.05, () =>
            {
                if (serial == _editSerial)
                {
                    _editCard.Visibility = Visibility.Collapsed;
                }
            });
        }

        HideOpenedCard(fade: false);
        BuildActions();
        // 焦点回到墙上，方向键接着从这张走（PLAN-v20 N3）
        _wallScroll.Focus(FocusState.Keyboard);
        MarkWallFocus(bringIntoView: false);
    }

    /// <summary>编辑卡开着时放大的那张淡掉（mac OpenFade：纸从它这里长出去），收回时别的都淡回来（settle）；fade 是 false 时只淡回来。
    /// 墙重排、卡片重建以后也调一次（新建的 holder 是不透明的）。</summary>
    private void HideOpenedCard(bool fade)
    {
        var open = _editing ? _cardSheet.NoteId : null;
        foreach (var (id, view) in _wallViews)
        {
            var hidden = id == open;
            if (hidden == view.Hidden)
            {
                continue;
            }

            view.Hidden = hidden;
            if (fade || !hidden)
            {
                NoteMotion.FadeTo(view.Holder, hidden ? 0 : 1, MotionCurves.Of(MotionCurve.Settle)!.Value.Duration, easeIn: false);
            }
            else
            {
                NoteMotion.SetOpacity(view.Holder, 0);
            }
        }
    }

    /// <summary>编辑卡那块纸的颜色跟着这条便签（开着的时候换了色也跟上），最近删除里的露出「放回」「永久删除…」。</summary>
    private void PaintEditCard()
    {
        if (_cardSheet.Note is not { } note)
        {
            return;
        }

        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        _growPaper.Background = new SolidColorBrush(Rgb(tone.Paper));
        _growPaper.BorderBrush = new SolidColorBrush(Shade(paper.Rule(dark, Theme.IsHighContrast), tone.Paper));
        _growStrip.Background = new SolidColorBrush(Rgb(tone.Strip));
        _cardTrash.Visibility = note.DeletedAt is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>编辑区在这一层（墙连顶上那一条）里的框：正中（mac target，取整）。</summary>
    private RectD EditorRect((double Width, double Height) size)
    {
        var width = _wall.ActualWidth > 0 ? _wall.ActualWidth : 1000;
        var height = _wall.ActualHeight > 0 ? _wall.ActualHeight : 600;
        return new RectD(Math.Round((width - size.Width) / 2), Math.Round((height - size.Height) / 2), size.Width, size.Height);
    }

    /// <summary>编号是 id 的那张卡片现在在这一层里的位置（NoteWall.PaperRect：墙上的位置 − 滚过的 + 顶上那一条多高）；不在墙上、滚出了可见区给 null。
    /// 不看正拖着的那张让到了哪（同 mac）。</summary>
    private RectD? PaperSource(string id)
    {
        RectD? card = _wallLayout is { } layout && layout.IndexOf(id) is { } index ? layout.Frames[index] : null;
        return NoteWall.PaperRect(card, _wallHeader.ActualHeight, _wallScroll.VerticalOffset, _wallScroll.ViewportHeight);
    }

    private static RectD Inset(RectD rect, double by)
        => new(rect.X + by, rect.Y + by, Math.Max(rect.Width - 2 * by, 1), Math.Max(rect.Height - 2 * by, 1));

    /// <summary>seconds 秒后在界面线程上做一次（编辑卡收回的动画放完时拆）。</summary>
    private void After(double seconds, Action action)
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(seconds);
        timer.IsRepeating = false;
        timer.Tick += (sender, _) =>
        {
            sender.Stop();
            action();
        };
        timer.Start();
    }

    // ---- 按键 ----

    private static bool Down(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = Down(VirtualKey.Control);
        if (control && e.Key == VirtualKey.N)
        {
            NewNote();
            e.Handled = true;
        }
        else if (control && e.Key == VirtualKey.F && !(_sheet.Editor.HasFocus || _cardSheet.Editor.HasFocus))
        {
            _search.Focus(FocusState.Keyboard);
            _search.SelectAll();
            e.Handled = true;
        }
        else if (control && e.Key is VirtualKey.Number1 or VirtualKey.Number2)
        {
            // Ctrl+1 便签墙、Ctrl+2 列表（同工具栏上的切换）。
            if (_wallMode != (e.Key == VirtualKey.Number1))
            {
                ToggleLayout();
            }

            e.Handled = true;
        }
        else if (control && e.Key == VirtualKey.Z && !Down(VirtualKey.Shift) && FocusManager.GetFocusedElement(Content.XamlRoot) is not TextBox
                 && !(_sheet.Editor.HasFocus || _cardSheet.Editor.HasFocus) && _deleted.Count > 0)
        {
            // 焦点不在输入框里：放回刚删的那条（连着删了几条就一条条放回；整批删的一次放回，N3）。
            var ids = _deleted[^1];
            _deleted.RemoveAt(_deleted.Count - 1);
            NoteStore.Instance?.Batch(ids, (book, id, now) => book.Restore(id, now));
            e.Handled = true;
        }
        else if (control && e.Key == VirtualKey.A && FocusManager.GetFocusedElement(Content.XamlRoot) is not TextBox
                 && !(_sheet.Editor.HasFocus || _cardSheet.Editor.HasFocus) && !_editing)
        {
            MarkAll();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape && _marked.Count > 0 && !_editing)
        {
            ClearMarks();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape && _editing)
        {
            CollapseCard();
            e.Handled = true;
        }
        else if (control && e.Key == VirtualKey.W && !_editing)
        {
            // 没开编辑卡时 Ctrl+W 关窗（同 mac ⌘W，REVIEW R99）
            Close();
            e.Handled = true;
        }
    }
}
