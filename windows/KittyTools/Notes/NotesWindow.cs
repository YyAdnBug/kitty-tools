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
// - 按键：Ctrl+N 新建、Ctrl+F 搜索（焦点在正文里时是便签内查找）、Delete（列表拿着焦点时）删除、Esc 收回编辑卡。搜索框里 ↓ 进列表 / 墙、
//   Enter 打开第一条结果、Esc 清掉搜索（OnSearchKeyDown，PLAN-v76 R524）。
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

    /// <summary>搜索框连外面的焦点环（搬来搬去的是它，PlaceChrome）。</summary>
    private readonly Grid _searchFrame;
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

    /// <summary>整批那一条出没出来（退场的动画走着时已经算收了）、出 / 收过几次（退场走完时认它，这时又出来了就不拆）。</summary>
    private bool _batchShown;
    private int _batchSerial;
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

    /// <summary>那块纸上一次是从哪张卡片长出来的（它正缩回去时又点开同一张：从半路接着长）。</summary>
    private string? _grownId;

    /// <summary>编辑卡是什么时候开的（双击卡片的第二下落在暗上不算收回）。</summary>
    private long _expandedAt;

    /// <summary>系统双击间隔的默认值（ms）。ponytail: 用默认值，不读 GetDoubleClickTime；改过双击速度的人第二下可能落在 500 ms 之外。</summary>
    private const long DoubleClickMs = 500;
    /// <summary>空状态（mac NotesWindowView.empty）：铺满列表 / 墙的位置，里面是什么由 ShowEmpty 换。</summary>
    private readonly Grid _empty = new() { Visibility = Visibility.Collapsed };
    private NotesScope _scope = NotesScope.All;
    private string? _selection;
    private bool _wallMode;

    /// <summary>这次打开以来刚删的、刚归档的（后做的在后）：Ctrl+Z 一项项放回原处，一起删 / 归档的一批算一项（mac undoStack）。</summary>
    private readonly List<(IReadOnlyList<string> Ids, bool Archived)> _removals = new();

    /// <summary>多选勾上的（N3）：两条以上才算在多选。</summary>
    private readonly HashSet<string> _marked = new(StringComparer.Ordinal);

    private bool Marking => _marked.Count > 1;

    /// <summary>勾上的、而且还看得见的（别处删了、搜索筛掉的不算），按现在的顺序。</summary>
    private List<string> MarkedIds => Notes.Select(note => note.Id).Where(_marked.Contains).ToList();
    private bool _populating;

    /// <summary>列表左栏多宽（mac 260–380，默认 300）。ponytail: 只记在这次运行里（关了窗口再开还是这么宽）；要跨重启得加一个不同步的偏好键。</summary>
    private static double _sideWidth = 300;

    /// <summary>上次关窗时在哪个视图、选着哪条、搜着什么：再打开还在那里（mac 的 NotesWindowModel 一直留着；撤销、勾选关窗照旧清）。只记在这次运行里。</summary>
    private static (NotesScope Scope, string? Selection, string Query) _left = (NotesScope.All, null, string.Empty);

    private const double SideMin = 260;
    private const double SideMax = 380;

    /// <summary>现在画的是空状态吗（null = 还没排过：第一次打开时不淡）、换过几次（淡完时认它）。</summary>
    private bool? _showsEmpty;
    private int _emptySerial;
    private bool _emptyFading;

    /// <summary>工具栏、分段上次按什么画的：没变就不重建（打字、换一条便签时多半没变，mac ToolbarState）。</summary>
    private string? _actionsState;
    private string? _scopesState;

    private NotesWindow()
    {
        MemoryProbe.Watch(this);
        Title = T("全部便签");
        SystemBackdrop = new MicaBackdrop();
        // 约 940 × 580、最小 720 × 420，关掉时记住在哪、多大（同 mac NotesWindow）
        if (!RestoreBounds())
        {
            AppWindow.Resize(new Windows.Graphics.SizeInt32(
                (int)(940 * Displays.SystemScale), (int)(580 * Displays.SystemScale)));
            var work = Displays.AtCursor().Work;
            AppWindow.Move(new Windows.Graphics.PointInt32(
                work.Left + (work.Width - AppWindow.Size.Width) / 2, work.Top + (work.Height - AppWindow.Size.Height) / 2));
        }

        AppWindow.Changed += (_, args) =>
        {
            if ((args.DidPositionChange || args.DidSizeChange) && AppWindow.IsVisible &&
                AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored })
            {
                var (at, size) = (AppWindow.Position, AppWindow.Size);
                _bounds = new Windows.Graphics.RectInt32(at.X, at.Y, size.Width, size.Height);
            }
        };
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

        _root.Loaded += (_, _) =>
        {
            FitCaption();
            // 一打开键盘就在墙上（mac NotesWallView 的 onAppear）。要等载入：早给的不成，系统随后会给标题栏上第一个按钮
            FocusWall();
        };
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
        // 有字就有「×」，不看焦点在不在（mac「清除搜索」）：输入框自带的那个只在拿着焦点时出来，收起它、自己画
        SearchLine.HideClearButton(_search);
        var clearSearch = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.ClearInput, FontSize = 12, Foreground = Theme.TertiaryText() },
            Padding = new Thickness(2),
            MinWidth = 0,
            MinHeight = 0,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            AllowFocusOnInteraction = false,
            Visibility = Visibility.Collapsed,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(clearSearch, T("清除搜索"));
        ToolTipService.SetToolTip(clearSearch, T("清除搜索"));
        clearSearch.Click += (_, _) => _search.Text = string.Empty;
        _search.TextChanged += (_, _) =>
        {
            clearSearch.Visibility = _search.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_searched && !Searching)
            {
                // 清掉了搜索：选中的没变、列表却从几条变回全部——当作还没滚到过它，下面重排完滚过去（mac clearedSearches）
                _rowRevealed = default;
                _wallRevealed = null;
            }

            _searched = Searching;
            Populate(reconcile: true);
        };
        _search.TextCompositionStarted += (_, _) => _searchComposing = true;
        _search.TextCompositionEnded += (_, _) => _searchComposing = false;
        _search.PreviewKeyDown += OnSearchKeyDown;
        // 搜索框：高 28、输入框的底、12 的放大镜 tertiary（同翻译历史的搜索框，mac InputBox）
        _searchField = new Grid
        {
            Height = 28,
            Padding = new Thickness(8, 0, 8, 0),
            ColumnSpacing = 6,
            // 卡片圆角、平时一圈发丝线，拿着焦点时换成强调色的焦点环（mac InputBox，同翻译历史的搜索框）
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
            BorderBrush = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(1),
        };
        (_searchFrame, var ring) = InputRing.Wrap(_searchField, Theme.Corner("Kitty.Corner.Card").TopLeft);
        _search.GotFocus += (_, _) => ring(true);
        _search.LostFocus += (_, _) => ring(false);
        _searchField.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _searchField.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _searchField.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(clearSearch, 2);
        _searchField.Children.Add(clearSearch);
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
            // 行的增删、换位置当场就位（mac 的 List 不带动画；系统默认每加一行都滑进来）
            ItemContainerTransitions = new Microsoft.UI.Xaml.Media.Animation.TransitionCollection(),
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

            // 系统多选（N3，mac setListSelection）：两条以上算勾上，一条就是打开它；Ctrl 点掉最后一条时还是原来那条
            var ids = _rows.SelectedItems.OfType<FrameworkElement>().Select(item => item.Tag).OfType<string>().ToList();
            if (ids.Count > 1)
            {
                Mark(ids, _selection is { } current && ids.Contains(current) ? current : Notes.Select(note => note.Id).FirstOrDefault(ids.Contains));
                return;
            }

            _marked.Clear();
            AllowReorder();
            if (ids.Count == 1)
            {
                Select(ids[0]);
            }

            SyncRowSelection();
            ShowDetail();
            BuildActions();
        };
        _rows.DragItemsCompleted += OnRowsReordered;
        // 右键菜单挂在整行上：行边上的空处、选中一行按菜单键 / Shift+F10 也出（菜单本身在 RowOf 里，随便签）。键盘和读屏停在这一层上，
        // 念的也挂过来
        _rows.ContainerContentChanging += (_, args) => Dress(args.ItemContainer, args.Item as FrameworkElement);
        _rows.KeyDown += (_, e) =>
        {
            if (e.Key is VirtualKey.Delete or VirtualKey.Back)
            {
                DeleteTargets();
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
        // 靠左上角摆：定了高的内容比可见区矮时，默认会被放到正中（mac alignment: .topLeading）
        _wallCanvas = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        // 整面墙拿着键盘时不画那一圈焦点框（mac focusEffectDisabled）：选中的那张自己描着边
        _wallScroll = new ScrollViewer
        {
            Content = _wallCanvas,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
        };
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
        // 用户自己滚了：选中跟随滚动不再追（handledEventsToo：ScrollViewer 已经把滚轮标成处理过）
        _wallScroll.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => _wallScrolling = null), true);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_wallScroll, T("便签墙：方向键挑一张，Enter 打开"));
        Grid.SetRow(_wallScroll, 1);
        _wall.Children.Add(_wallScroll);
        // 编辑卡那一层（mac NotesWallView.editorLayer）：后面 0.25 的暗（盖住整块墙和顶上那一条，点它收回）、一块从卡片的位置长到中央的纸
        // （_growPaper：纸色、3 的色条、发丝线、浮起来的阴影）、纸上淡入的编辑区（列表右栏那一套，mac NoteEditor）。
        // 阴影和 z 在那块纸上（XAML 的 Translation / Shadow），编辑区只动合成器里的透明度（PLAN-v45 复查 B1：同一个元素不混用两套）。
        _editCard = new Grid { Visibility = Visibility.Collapsed };
        _dim = new Border();
        // 双击一张卡片：第一下开了编辑卡，第二下落在这层暗上——不算收回（mac clickCount < 2）
        _dim.PointerPressed += (_, e) =>
        {
            if (Environment.TickCount64 - _expandedAt > DoubleClickMs && !e.GetCurrentPoint(null).Properties.IsRightButtonPressed)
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
        restore.Click += (_, _) => RestoreTargets();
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
        // 开着编辑卡时改窗口大小：编辑区和那块纸跟着变（mac GeometryReader），不动画
        _wall.SizeChanged += (_, _) =>
        {
            if (_editing)
            {
                var target = SizeEditor();
                NoteMotion.FrameTo(_growPaper, target, target, MotionCurve.Instant);
            }
        };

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
        _root.PreviewKeyDown += OnPreviewKeyDown;
        _root.KeyDown += OnKeyDown;
        Content = _root;
        // 标题那一块是拖得动的那一块（内容放进窗口之后再定）
        SetTitleBar(drag);

        WindowRelease.OnActivated(this, state =>
        {
            _active = state != WindowActivationState.Deactivated;
            _sheet.Editor.WindowActive = _cardSheet.Editor.WindowActive = _active;
            if (!_active)
            {
                NoteStore.Instance?.Flush();
                ShowSegmentsActive();
            }
            else
            {
                // 在设置里换了强调色再回到这扇窗：两排分段（选中的是强调色）重画
                BuildScopes();
                BuildActions();
                ShowSegmentsActive();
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

            _left = (_scope, _selection, _search.Text);
            SaveBounds();
            // 逐帧跟滚的那个是静态事件，还挂着的话窗口放不掉
            StopWallScroll();
            _instance = null;
            IdleReclaimer.Schedule();
        });
        if (NoteStore.Instance is { } notes)
        {
            notes.Changed += OnStoreChanged;
        }

        (_scope, _selection, _search.Text) = _left;
        BuildScopes();
        Populate(reconcile: true);
    }

    /// <summary>照上次记的位置和大小摆；没记过、标题栏那一条不在任何一块屏上返回 false。</summary>
    private bool RestoreBounds()
    {
        if (SettingsService.Current.NotesWindowBounds is not [var x, var y, var width, var height] || width <= 0 || height <= 0 ||
            DisplayArea.GetFromRect(new Windows.Graphics.RectInt32(x, y, width, Math.Min(height, 40)), DisplayAreaFallback.None) is null)
        {
            return false;
        }

        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
        return true;
    }

    /// <summary>挪过、拉过大小（AppWindow.Changed）：关窗时存一次；最大化、最小化着的不记。</summary>
    private Windows.Graphics.RectInt32? _bounds;

    private void SaveBounds()
    {
        if (_bounds is { } at)
        {
            SettingsService.Current.NotesWindowBounds = new List<int> { at.X, at.Y, at.Width, at.Height };
            SettingsService.Save();
        }
    }

    /// <summary>打开（已经开着就拿到前面）。</summary>
    public static void ShowWindow()
    {
        if (NoteStore.Instance is null)
        {
            NoticeHost.Show(T("便签这次用不了"), NotesRecovery.Unavailable ?? T("便签的数据打不开"), NoticeTone.Warning);
            return;
        }

        // 固定着的也收（mac hidePanels：打开设置、打开全部便签）
        OverlayHost.Hide(restoreForeground: false);
        TranslateHost.Hide(restoreForeground: false);
        _instance ??= new NotesWindow();
        // 最小化着的先还原（最大化过的回到最大化）：Activate 只在任务栏上闪一下
        if (_instance.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        _instance.Activate();
        _instance.BringToFront();
        // 打开时合一轮：看到的是别的电脑的最新样子（mac showNotes）
        _ = Syncer.Instance?.RoundAsync();
    }

    /// <summary>键盘给墙（mac NotesWallView 的 onAppear）：一打开、一换到墙，方向键、Enter、Delete 就管用，不用先点一下。</summary>
    private void FocusWall()
    {
        if (_wallMode && !_editing)
        {
            _wallScroll.Focus(FocusState.Programmatic);
        }
    }

    /// <summary>便签功能关掉时：开着就关（同 mac：最小化着的也关）。</summary>
    public static void CloseIfOpen() => _instance?.Close();

    /// <summary>从别处打开这一条（属于哪个视图就切到哪个视图）：选中它、列表滚到它，便签墙上放大成编辑卡。焦点不进正文（mac reveal）。</summary>
    public static void ShowNote(string id) => Open(id, focus: false);

    private static void Open(string id, bool focus)
    {
        var fresh = _instance is null;
        ShowWindow();
        if (_instance is not { } window || NoteStore.Instance?.Book.Find(id) is not { } note)
        {
            return;
        }

        if (window._editing && window._cardSheet.NoteId == id)
        {
            // 开着的就是它
            if (focus && note.DeletedAt is null)
            {
                window._cardSheet.FocusBody();
            }

            return;
        }

        window.CollapseCard();
        window._marked.Clear();
        window._scope = note.DeletedAt is not null ? NotesScope.Trash : note.IsArchived ? NotesScope.Archive : NotesScope.All;
        window._search.Text = string.Empty;
        window.Select(id);
        window.BuildScopes();
        window.Populate();
        if (window._wallMode)
        {
            window.ExpandCard(id, focus, grown: fresh);
        }
        else if (focus)
        {
            window._sheet.FocusBody();
        }
    }

    /// <summary>新建一条（复用本机建的空白便签）并在窗口里打开、焦点进正文。</summary>
    public static void NewNote()
    {
        if (NoteStore.Instance is not { } store)
        {
            ShowWindow();
            return;
        }

        var note = store.BlankOrNew();
        Open(note.Id, focus: true);
    }

    /// <summary>键盘焦点在哪（窗口还没载入时是 null）。</summary>
    private object? Focused => Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;

    private void BringToFront()
    {
        var hwnd = (Windows.Win32.Foundation.HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        Foreground.Restore(hwnd);
    }

    // 仓库变了：正在打字时攒 250 ms 再重排（打一个字就是一次变化），别的变化（删、归档、固定、换色、挪顺序、同步来的）当场重排。
    // 重排只换变了的那几行 / 那几张卡片（FillRows、Materialize）。
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _populateTimer;

    private void OnStoreChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        // 关窗时落盘也算一次变化：排到这里窗口已经关了
        if (_instance != this)
        {
            return;
        }

        if (!_sheet.Editor.HasFocus && !_cardSheet.Editor.HasFocus && Focused is not TextBox)
        {
            Populate();
            return;
        }

        // 正在打的那一条：左栏那一行当场跟着变（mac NoteRow 现问仓库，PLAN-v76 R524）；排到哪、分段的数、工具栏还是攒着
        if (!_wallMode && SelectedNote is { } typed && _rowViews.ContainsKey(typed.Id) && NoteStore.Instance is { } store)
        {
            RowOf(typed, store.Book.SummaryOf(typed), Theme.EffectiveTheme == ElementTheme.Dark);
        }

        if (_populateTimer is null)
        {
            _populateTimer = WindowRelease.CreateTimer(this, () => Populate());
            _populateTimer.Interval = TimeSpan.FromMilliseconds(250);
            _populateTimer.IsRepeating = false;
        }

        _populateTimer.Stop();
        _populateTimer.Start();
    });

    // ---- 视图、工具栏 ----

    /// <summary>分段「全部 N / 归档 N / 最近删除 N」（0 条不写数，mac scopePicker）。</summary>
    private void BuildScopes()
    {
        var scopes = new[] { NotesScope.All, NotesScope.Archive, NotesScope.Trash };
        var titles = scopes.Select(scope =>
        {
            var count = NoteStore.Instance is { } store ? NotesWindowRules.List(store.Book, scope).Count : 0;
            return count > 0 ? $"{NotesWindowRules.SegmentTitle(scope)} {count}" : NotesWindowRules.SegmentTitle(scope); // 0 条不写数字（同 mac，REVIEW R99）
        }).ToArray();
        var state = $"{string.Join('|', titles)}|{_scope}|{_wallMode}|{Theme.AccentColor}|{Theme.EffectiveTheme}";
        if (state == _scopesState)
        {
            return;
        }

        _scopesState = state;
        _scopes.Children.Clear();
        // 列表时铺满左栏、三段一样宽（系统分段在 VStack 里的样子）；便签墙时按字的宽（mac .fixedSize()）
        _scopes.Children.Add(Segmented(titles, titles, Array.IndexOf(scopes, _scope), index =>
        {
            _scope = scopes[index];
            Populate(reconcile: true);
            // 先换再收：纸按新的一墙缩（开着的那条不在里面就在中央淡掉）
            CollapseCard();
        }, fill: !_wallMode));
        ShowSegmentsActive();
    }

    /// <summary>这扇窗在前台。</summary>
    private bool _active = true;

    /// <summary>两排分段里选中的那一段：窗口在前台是强调色，退到后台退成中性灰（同设置窗，SettingsUi.SegmentActive）。</summary>
    private void ShowSegmentsActive()
    {
        foreach (var button in _scopes.Children.Concat(_actions.Children).OfType<Border>().Select(segmented => segmented.Child).OfType<Grid>()
                     .SelectMany(row => row.Children).OfType<ToggleButton>())
        {
            SettingsUi.SegmentActive(button, _active);
        }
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
                AllowFocusOnInteraction = false,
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
            Move(_searchFrame, _sideHeader, _wallHeader);
            Grid.SetColumn(_searchFrame, 2);
            Move(_empty, _side, _wall);
            Move(_trashBar, _side, _wall);
            _trashBar.Padding = new Thickness(NoteWall.Margin, 0, NoteWall.Margin, 0);
        }
        else
        {
            Move(_scopes, _wallHeader, _sideHeader);
            Move(_searchFrame, _wallHeader, _sideHeader);
            Move(_empty, _wall, _side);
            Move(_trashBar, _wall, _side);
            _trashBar.Padding = new Thickness(10, 0, 10, 0);
        }

        Grid.SetRow(_empty, 1);
        Grid.SetRow(_trashBar, 2);
    }

    private void BuildActions()
    {
        // 多选（N3，mac X6）：工具栏不变，删除、归档、固定、换色对着勾上的那几条（mac NotesWindowModel.targets）；
        // 窗口底部另浮一条整批的（BuildBatchBar）。任务、浮在屏幕上只管一条，多选时置灰
        var marked = Marking ? MarkedIds.Count : 0;
        var note = SelectedNote;
        var hasNote = note is not null || marked > 1;
        var single = marked < 2 ? note : null;
        var canTask = single is not null && single.DeletedAt is null && (!_wallMode || _editing);
        var floating = single is not null && NoteFloats.IsFloating(single.Id);
        var hasEdge = SettingsService.Current.NotesDeckEnabled;
        var state = $"{_wallMode}|{_scope}|{hasNote}|{marked}|{SortedByModified}|{canTask}|{single?.IsPinned}|{note?.IsArchived}|{single?.IsActive}"
                    + $"|{floating}|{hasEdge}|{SettingsService.Current.NotesDeckEdge}|{Theme.AccentColor}|{Theme.EffectiveTheme}";
        if (state == _actionsState)
        {
            // 名字、符号、能不能点都没变：不重建（重建的话鼠标停着的那个钮会闪一下）
            ShowMarking();
            return;
        }

        _actionsState = state;
        _actions.Children.Clear();

        // 顺序同 mac 的工具栏：显示方式（分段）｜排序｜固定、归档、任务、颜色、浮在屏幕上、删除（危险色）、新建、便签设置；
        // 最近删除里是 放回、永久删除…（危险色）、新建、便签设置（清空最近删除在列表 / 墙下面那一行）
        var layout = Segmented(
            new object[] { new FontIcon { Glyph = Glyphs.Grid, FontSize = 14 }, new FontIcon { Glyph = Glyphs.List, FontSize = 14 } },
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
        ShowSegmentsActive();

        // 排序（N4，mac X19）：只在「全部」里能换，别处置灰
        Button? sort = null;
        sort = AddAction(Glyphs.Sort, T("排序"), () =>
        {
            var menu = new MenuFlyout();
            foreach (var (value, title) in new[] { ((string?)null, T("手动顺序")), ("modified", T("最近修改")) })
            {
                var item = new ToggleMenuFlyoutItem { Text = title, IsChecked = (SettingsService.Current.NotesWindowSort ?? "manual") == (value ?? "manual") };
                item.Click += (_, _) =>
                {
                    SettingsService.Current.NotesWindowSort = value;
                    SettingsService.Save();
                    Populate(reconcile: true);
                };
                menu.Items.Add(item);
            }

            menu.ShowAt(sort!);
        }, _scope == NotesScope.All, T("排序：手动顺序 / 最近修改"));
        sort.Margin = new Thickness(0, 0, GroupGap, 0);

        if (_scope == NotesScope.Trash)
        {
            AddAction(Glyphs.Undo, NotesWindowRules.RestoreTitle, RestoreTargets, hasNote);
            Danger(AddAction(Glyphs.EmptyRecycleBin, NotesWindowRules.EraseTitle, EraseTargets, hasNote, T("永久删除（Ctrl+Shift+Delete）")));
        }
        else
        {
            var pin = NotesWindowRules.PinTitle(single);
            AddAction(single?.IsPinned == true ? Glyphs.Unpin : Glyphs.Pin, pin, PinTargets, hasNote, T("{0}（Ctrl+P）", pin));
            var archive = marked > 1 ? ArchiveTargetsTitle : NotesWindowRules.ArchiveTitle(note);
            AddAction(Glyphs.Archive, archive, ArchiveTargets, hasNote, T("{0}（Ctrl+Shift+A）", archive));
            AddAction(Glyphs.Tasks, NotesWindowRules.TaskTitle, ToggleTask, canTask, NotesWindowRules.TaskHelp);
            // 换颜色（REVIEW G10，mac 工具栏的调色板）：弹出和右键「颜色 ›」同一份纸色菜单；多选时选一种全换上
            Button? palette = null;
            palette = AddAction(Glyphs.Palette, NotesWindowRules.ColorTitle, () => ShowColorTargets(palette!), hasNote, T("换颜色（Ctrl+. 换下一种）"));
            // 浮着时：有屏幕边缘那叠就是朝那条边的「收回边缘」，没有是「取消浮动」（mac floatSymbol：sidebar.left / right、xmark.rectangle）
            AddAction(!floating ? Glyphs.WindowStack : !hasEdge ? Glyphs.Close : SettingsService.Current.NotesDeckEdge == "left" ? Glyphs.DockLeft : Glyphs.DockRight,
                NotesWindowRules.FloatTitle(floating, hasEdge), FloatSelected, single is { IsActive: true });
            Danger(AddAction(Glyphs.Delete, NotesWindowRules.DeleteTitle, DeleteTargets, hasNote, T("删除（Ctrl+Shift+Delete），进「最近删除」")));
        }

        // 「新建便签」是便签那一族自己的图标（mac kitty.notes.new），不是一个加号
        AddAction(new Viewbox { Width = 16, Height = 16, Child = FeatureIcon(FeatureIcons.NotesNew, Theme.PrimaryText()) }, NotesWindowRules.NewTitle, NewNote, true,
            T("{0}（Ctrl+N）", NotesWindowRules.NewTitle));
        AddAction(Glyphs.Settings, NotesWindowRules.SettingsTitle, OpenSettings, true, T("{0}（Ctrl+,）", NotesWindowRules.SettingsTitle));
        ShowMarking();
    }

    /// <summary>一个功能图标（FeatureIcons，24 格的路径），外面套 Viewbox 定大小。</summary>
    private static Microsoft.UI.Xaml.Shapes.Path FeatureIcon(string data, Brush ink) => new()
    {
        Data = KindTile.Geometry(data),
        Fill = ink,
        Width = 24,
        Height = 24,
        Stretch = Stretch.None,
    };

    /// <summary>「便签设置」（Ctrl+,）：攒着的改动先落下去，再打开设置窗的「便签」页。</summary>
    private static void OpenSettings()
    {
        NoteStore.Instance?.Flush();
        ShellRuntime.Instance?.ShowSettingsItem("notes.fontSize");
    }

    /// <summary>现在看着的那条的编辑区（便签墙上是编辑卡，列表里是右栏）。</summary>
    private NoteEditor CurrentEditor => (_wallMode ? _cardSheet : _sheet).Editor;

    /// <summary>「任务」（Ctrl+T）：正文里光标所在的那一行在普通行和任务之间切换，焦点进正文（mac toggleTask）。</summary>
    private void ToggleTask()
    {
        CurrentEditor.ToggleTask();
        CurrentEditor.Focus();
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
        if (Searching)
        {
            var none = EmptyState.Create(Glyphs.Search, T("没有匹配的便签"), string.Empty);
            var clear = new HyperlinkButton { Content = T("清除搜索"), HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 2, 4, 2) };
            // 手形光标是链接钮自带的；念的是按钮（PLAN-v74 §3.9）
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationControlType(clear, Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Button);
            clear.Click += (_, _) => _search.Text = string.Empty;
            none.Children.Add(clear);
            Show(none);
            return;
        }

        if (_scope != NotesScope.All)
        {
            Show(_scope == NotesScope.Archive
                ? EmptyState.Create(Glyphs.Archive, T("归档是空的"), T("暂时不看的便签可以归档，要用时再取消归档"))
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

        // 便签自己的图标（mac kitty.notes）：EmptyState 只画字体里的符号，换掉它
        var empty = EmptyState.Create(string.Empty, T("还没有便签"), string.Empty);
        empty.Children[0] = new Viewbox { Width = 28, Height = 28, Child = FeatureIcon(FeatureIcons.Notes, Theme.TertiaryText()) };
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

    private Button AddAction(string glyph, string name, Action action, bool enabled, string? help = null)
        => AddAction(new FontIcon { Glyph = glyph, FontSize = 16 }, name, action, enabled, help);

    /// <summary>
    /// 工具栏的一个钮；help：悬停提示（带键位），不给就是名字。点它不拿走焦点（mac 的工具栏钮、分段都不拿）：点完正文、列表接着收键盘——
    /// 拿走的话工具栏跟着重建，焦点就没了，方向键、Delete 按了没反应。Tab 照样走得到。
    /// </summary>
    private Button AddAction(FrameworkElement icon, string name, Action action, bool enabled, string? help)
    {
        var button = new Button
        {
            Content = icon,
            Width = 36,
            Height = 32,
            Padding = new Thickness(0),
            IsEnabled = enabled,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            AllowFocusOnInteraction = false,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, help ?? name);
        button.Click += (_, _) => action();
        _actions.Children.Add(button);
        return button;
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

    /// <summary>搜着（只有空白不算）。</summary>
    private bool Searching => Core.Search.Tokens(_search.Text).Length > 0;

    /// <summary>上次搜索词变的时候搜着没有：看出「清掉了搜索」。</summary>
    private bool _searched;

    /// <summary>搜索框里输入法正组着字。</summary>
    private bool _searchComposing;

    private bool CanReorder => _scope == NotesScope.All && !SortedByModified && !Searching && !_wallMode;

    /// <summary>
    /// 列表 / 墙按现在的视图和搜索词重排，只换变了的。reconcile：换了视图、搜索词、排序（mac reconcile）——选中的不在里面了就选第一条、
    /// 勾上的只留看得见的；仓库变了时不挪选中的（正在改的那条被搜索词筛掉时右栏还是它）。
    /// </summary>
    private void Populate(bool reconcile = false)
    {
        if (NoteStore.Instance is not { } store)
        {
            return;
        }

        _populateTimer?.Stop();
        var notes = Notes;
        var ids = notes.Select(note => note.Id).ToList();
        var moved = false;
        if (reconcile && NotesWindowRules.SelectionKeeping(_selection, ids) is var kept && kept != _selection)
        {
            if (_selection is { } left)
            {
                store.Flush();
                store.Left(left);
            }

            (_selection, moved) = (kept, true);
        }

        _marked.IntersectWith(ids);
        if (_marked.Count < 2)
        {
            _marked.Clear();
        }

        PlaceChrome();
        _list.Visibility = _wallMode ? Visibility.Collapsed : Visibility.Visible;
        _wall.Visibility = _wallMode ? Visibility.Visible : Visibility.Collapsed;
        ShowContent(notes.Count == 0);
        _trashBar.Visibility = _scope == NotesScope.Trash && store.Book.Trashed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_wallMode)
        {
            // 顺序变了（固定、删除、在别处挪了、搜索词筛掉了几张）：卡片滑到新位置、新来的淡进来、走掉的淡掉（settle）；只是打字、换时间不动
            var before = _wallSections.SelectMany(section => section.Ids).ToList();
            BuildWallSections();
            ArrangeWall(before.Count > 0 && !before.SequenceEqual(_wallSections.SelectMany(section => section.Ids)) ? MotionCurve.Settle : null);
            if (_editing)
            {
                // 开着的那条在别处没了、不是选中的了：收回（mac 看着 current 的变化）
                if (SelectedNote is { } open && open.Id == _cardSheet.NoteId)
                {
                    _cardSheet.Show(open.Id);
                    PaintEditCard();
                }
                else
                {
                    CollapseCard();
                }
            }

            if (_selection != _wallRevealed)
            {
                RevealWall(MotionCurve.Snap);
            }
        }
        else
        {
            FillRows(notes, store);
            _sheet.Show(SelectedNote?.Id);
            if (moved)
            {
                // 打着搜索词自动换到了头一条：同样标出命中（mac selectionChanged；再点它时已经选着，不会再来一次）
                RevealSearchHit(_sheet);
            }
        }

        ShowDetail();
        BuildActions();
        BuildScopes();
    }

    /// <summary>
    /// 有便签 ↔ 空的样子交叉淡变（mac 5b C9，settle）：列表连着走掉的那几行一起淡掉、淡完再清；便签墙走掉的卡片自己淡（Materialize），
    /// 回来时整面墙淡进来。换了搜索词、换了视图空的样子不同时当场换里面的字。
    /// </summary>
    private void ShowContent(bool empty)
    {
        var content = _wallMode ? (FrameworkElement)_wallScroll : _rows;
        if (empty)
        {
            ShowEmpty();
        }

        if (_showsEmpty == empty)
        {
            return;
        }

        var animates = _showsEmpty is not null;
        _showsEmpty = empty;
        var serial = ++_emptySerial;
        _wallScroll.Visibility = Visibility.Visible;
        if (!animates)
        {
            _empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            _rows.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            return;
        }

        var (leaving, coming) = empty ? (content, (FrameworkElement)_empty) : (_empty, content);
        if (!_emptyFading)
        {
            // 淡到一半又变回来的从半路接着走
            NoteMotion.SetOpacity(coming, 0);
        }

        _emptyFading = true;

        _empty.Visibility = Visibility.Visible;
        _rows.Visibility = Visibility.Visible;
        _empty.IsHitTestVisible = empty;
        NoteMotion.FadeAlong(coming, 1, MotionCurve.Settle, fadesWhenReduced: true);
        if (!_wallMode || !empty)
        {
            NoteMotion.FadeAlong(leaving, 0, MotionCurve.Settle, fadesWhenReduced: true);
        }

        After(NoteMotion.Seconds(MotionCurve.Settle), () =>
        {
            if (serial != _emptySerial)
            {
                return;
            }

            _emptyFading = false;
            _empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (empty)
            {
                _rows.Visibility = Visibility.Collapsed;
                ClearRows();
            }

            // 收着的那几个放回不透明：下次换显示方式、换回来时直接就是好的
            NoteMotion.SetOpacity(_empty, 1);
            NoteMotion.SetOpacity(_rows, 1);
            NoteMotion.SetOpacity(_wallScroll, 1);
        });
    }

    /// <summary>右栏（mac detail）：多选时只写「已选 N 条便签」；有便签但没选中时一行字；列表是空的时留白（左边已经说了）。</summary>
    private void ShowDetail()
    {
        var count = Marking ? _marked.Count : 0;
        _sheetHost.Visibility = count > 0 ? Visibility.Collapsed : Visibility.Visible;
        _noSelection.Text = count > 0 ? T("已选 {0} 条便签", count) : T("没有选中的便签");
        _noSelection.Visibility = !_wallMode && (count > 0 || (SelectedNote is null && _showsEmpty == false)) ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- 列表的行 ----

    /// <summary>一行画出来的东西：没变就不重画。</summary>
    private readonly record struct RowKey(string Title, string Preview, (int Done, int Total)? Progress, bool Pinned, int Color, string Ago, bool Dark, bool Contrast);

    /// <summary>建着的行（按便签编号；行是 ListView 里的那一项，内容变了只换里面的，项不换——选中、滚动位置不丢）、现在列表里从上到下是哪几条。</summary>
    private readonly Dictionary<string, (RowKey Key, Grid Host)> _rowViews = new(StringComparer.Ordinal);
    private readonly List<string> _rowOrder = new();

    /// <summary>上次滚到过的那一条（连「最近修改」排时它改的时间）：变了才滚过去。</summary>
    private (string? Id, long Modified) _rowRevealed;

    private void FillRows(List<Note> notes, NoteStore store)
    {
        if (notes.Count == 0)
        {
            // 空了：留着让它们跟着列表淡掉（ShowContent 淡完再清）
            return;
        }

        AllowReorder();
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        _populating = true;
        try
        {
            var wanted = notes.Select(note => note.Id).ToHashSet(StringComparer.Ordinal);
            for (var index = _rowOrder.Count - 1; index >= 0; index--)
            {
                if (!wanted.Contains(_rowOrder[index]))
                {
                    _rows.Items.RemoveAt(index);
                    _rowViews.Remove(_rowOrder[index]);
                    _rowOrder.RemoveAt(index);
                }
            }

            for (var index = 0; index < notes.Count; index++)
            {
                var id = notes[index].Id;
                var host = RowOf(notes[index], store.Book.SummaryOf(notes[index]), dark);
                if (index < _rowOrder.Count && _rowOrder[index] == id)
                {
                    continue;
                }

                if (_rowOrder.IndexOf(id) is var old and >= 0)
                {
                    _rows.Items.RemoveAt(old);
                    _rowOrder.RemoveAt(old);
                }

                _rows.Items.Insert(index, host);
                _rowOrder.Insert(index, id);
            }
        }
        finally
        {
            _populating = false;
        }

        SyncRowSelection();
        RevealRow();
    }

    /// <summary>能不能拖动排序：多选时不能（一次只挪得了一行，mac onMove）。</summary>
    private void AllowReorder()
    {
        var allowed = CanReorder && !Marking;
        _rows.CanReorderItems = allowed;
        _rows.AllowDrop = allowed;
        _rows.CanDragItems = allowed;
    }

    private void ClearRows()
    {
        _populating = true;
        try
        {
            _rows.Items.Clear();
        }
        finally
        {
            _populating = false;
        }

        _rowViews.Clear();
        _rowOrder.Clear();
    }

    /// <summary>列表里亮着的对上现在选中的 / 勾上的。</summary>
    private void SyncRowSelection()
    {
        var wanted = Marking ? _marked : _selection is { } id ? new HashSet<string>(StringComparer.Ordinal) { id } : new HashSet<string>(StringComparer.Ordinal);
        var shown = _rows.SelectedItems.OfType<FrameworkElement>().Select(item => item.Tag).OfType<string>().ToHashSet(StringComparer.Ordinal);
        wanted = wanted.Where(_rowViews.ContainsKey).ToHashSet(StringComparer.Ordinal);
        if (shown.SetEquals(wanted))
        {
            return;
        }

        _populating = true;
        try
        {
            _rows.SelectedItems.Clear();
            foreach (var each in wanted)
            {
                _rows.SelectedItems.Add(_rowViews[each].Host);
            }
        }
        finally
        {
            _populating = false;
        }
    }

    /// <summary>
    /// 程序改的选中（新建、从别处打开、删掉一条顶上来的）、按最近修改排时改了选中的那条（挪到最前）：滚到看得见，已经看得见的不动。
    /// 只是位置变了（同步来了一条插在前面）不滚：人可能正看着别处（mac 对标排查 notes-windows-A3）。
    /// </summary>
    private void RevealRow()
    {
        var now = (_selection, SortedByModified && SelectedNote is { } note ? note.ModifiedAt : 0);
        if (now == _rowRevealed || _selection is not { } id || !_rowViews.TryGetValue(id, out var row))
        {
            return;
        }

        _rowRevealed = now;
        // 晚一拍：刚插进去的行、刚打开的窗口还没排过，当场滚不准
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (_instance == this && _rowViews.TryGetValue(id, out var still) && ReferenceEquals(still.Host, row.Host))
            {
                _rows.ScrollIntoView(row.Host);
            }
        });
    }

    /// <summary>这条便签在列表里的那一项；画出来的东西变了就换掉里面的。</summary>
    private Grid RowOf(Note note, NoteBook.Summary summary, bool dark)
    {
        var key = new RowKey(summary.Title, summary.Preview, summary.Progress, note.IsPinned, note.Color,
            NotesWindowRules.Ago(note, NoteStore.Now, TimeZoneInfo.Local), dark, Theme.IsHighContrast);
        var known = _rowViews.TryGetValue(note.Id, out var row);
        if (known && row.Key == key)
        {
            return row.Host;
        }

        var host = known ? row.Host : new Grid { Tag = note.Id, ContextFlyout = ContextMenu(note) };
        host.Children.Clear();
        host.Children.Add(Row(note, summary, dark, key.Ago));
        // 念的一句：标题、已固定、纸色、任务做到哪、时间；预览在帮助文字里（mac accessibilityLabel / accessibilityValue）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(host, Spoken(note, summary) + SelectionAnnouncement.Comma + key.Ago);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(host, summary.Preview);
        _rowViews[note.Id] = (key, host);
        if (_rows.ContainerFromItem(host) is { } container)
        {
            Dress(container, host);
        }

        return host;
    }

    /// <summary>列表的一行外面系统那一层：右键菜单、念的名字和预览都照里面那一行（row 是 null = 这一层空出来了）。</summary>
    private static void Dress(DependencyObject container, FrameworkElement? row)
    {
        if (container is Control control)
        {
            control.ContextFlyout = row?.ContextFlyout;
        }

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            container, row is null ? string.Empty : Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(row));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(
            container, row is null ? string.Empty : Microsoft.UI.Xaml.Automation.AutomationProperties.GetHelpText(row));
    }

    /// <summary>读屏念一条便签：标题、已固定、纸色、任务做到哪（列表行、墙上的卡片同一句，后面再接上时间）。</summary>
    private static string Spoken(Note note, NoteBook.Summary summary) => string.Join(SelectionAnnouncement.Comma, new[]
    {
        summary.Title,
        note.IsPinned ? T("已固定") : string.Empty,
        T(NotePaper.Of(note).Name),
        summary.Progress is { } done ? Note.ProgressSpoken(done) : string.Empty,
    }.Where(part => part.Length > 0));

    /// <summary>
    /// 列表的一行（mac NoteRow）：12 的纸色圆点对着标题那一行；标题 body medium 单行，右边固定的带 10 的实心图钉（secondary）+ 相对时间
    /// caption tertiary；下面一行预览 caption secondary 单行（没有时「没有更多内容」tertiary），有任务的右边写进度（勾选框 + 「2 / 5」）；上下各 4。
    /// </summary>
    private static Grid Row(Note note, NoteBook.Summary summary, bool dark, string ago)
    {
        var tone = NotePaper.Of(note).Tone(dark);
        var grid = new Grid { Padding = new Thickness(0, 4, 0, 4), ColumnSpacing = 8 };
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
            meta.Children.Add(new FontIcon { Glyph = Glyphs.Pinned, FontSize = 10, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        }

        meta.Children.Add(new TextBlock
        {
            Text = ago,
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
        return grid;
    }

    /// <summary>任务进度（mac NoteProgress）：10 的勾选框（全做完时是打了勾的）+ 「2 / 5」caption；读屏读「任务完成 2 项，共 5 项」。</summary>
    internal static FrameworkElement Progress((int Done, int Total) progress, Brush ink)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new FontIcon
        {
            Glyph = progress.Done >= progress.Total ? Glyphs.TaskDone : Glyphs.TaskOpen,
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
        if (!_wallMode)
        {
            // 便签墙上不往编辑卡里放：收着的编辑卡拿着编号，空白便签就删不掉；放大时 ExpandCard 再放
            _sheet.Show(SelectedNote?.Id);
            RevealSearchHit(_sheet);
        }

        BuildActions();
    }

    /// <summary>在搜着的时候换了一条：正文里标出第一处命中（mac revealSearchHit）。</summary>
    private void RevealSearchHit(NoteSheetView sheet)
    {
        var (query, id) = (_search.Text, sheet.NoteId);
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        // 晚一拍：刚换上的字排好了才滚得到；这一拍里又换了一条就不管了（那一条自己会来）
        DispatcherQueue.TryEnqueue(() =>
        {
            if (sheet.NoteId == id)
            {
                sheet.Editor.RevealMatch(query);
            }
        });
    }

    private void OnRowsReordered(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        if (NoteStore.Instance is not { } store || args.Items.FirstOrDefault() is not FrameworkElement { Tag: string id })
        {
            return;
        }

        // 列表自己已经挪好了：记着的顺序跟上，再写回仓库
        for (var index = 0; index < _rows.Items.Count; index++)
        {
            if (_rows.Items[index] is FrameworkElement { Tag: string each } && each == id)
            {
                _rowOrder.Remove(id);
                _rowOrder.Insert(Math.Min(index, _rowOrder.Count), id);
                store.Move(id, index);
                return;
            }
        }
    }

    // ---- 操作 ----

    /// <summary>自检（NotesUiProbe）用的几个口子。</summary>
    internal static NotesWindow? ProbeInstance => _instance;

    internal bool ProbeWall => _wallMode;

    /// <summary>自检：列表视图右边那张正文。</summary>
    internal NoteEditor ProbeEditor => _sheet.Editor;

    /// <summary>自检：同在列表里点这一条（搜着词时会标出命中）。</summary>
    internal void ProbeSelect(string id) => Select(id);

    internal void ProbeSelectSearch()
    {
        _search.Focus(FocusState.Programmatic);
        _search.SelectAll();
    }

    /// <summary>自检：键盘在不在墙上。</summary>
    internal bool ProbeWallFocused => ReferenceEquals(Focused, _wallScroll);

    internal void ProbeToggleLayout() => ToggleLayout();

    /// <summary>自检（R327 空状态）：换到这个视图，搜这个词。</summary>
    internal void ProbeScope(NotesScope scope, string search)
    {
        _scope = scope;
        _search.Text = search;
        Populate(reconcile: true);
    }

    /// <summary>自检（N3）：勾上这几条（墙上），工具栏换成整批的；null 清掉。</summary>
    internal void ProbeMark(IReadOnlyList<string>? ids)
    {
        if (ids is null)
        {
            ClearMarks();
            return;
        }

        Mark(ids, ids[0]);
    }

    /// <summary>自检（第 7 批）：在编辑卡 / 右栏的正文上盖裁切层，拍完（shoot）收起。</summary>
    internal async Task ProbeCrop(byte[] bytes, int width, int height, Func<Task> shoot)
    {
        var editor = CurrentEditor;
        var asked = editor.AskCropAsync(bytes, width, height);
        await shoot();
        editor.CancelCrop();
        await asked;
    }

    internal void ProbeExpand(string id) => ExpandCard(id, focus: true);

    internal void ProbeCollapse() => CollapseCard();

    /// <summary>
    /// 便签墙 ↔ 列表（Ctrl+1 / Ctrl+2、工具栏的分段）：交叉淡变（mac 2026-12-09 设置焕新 5b A4，settle；不做形变）——走的那个淡掉、
    /// 不接鼠标，来的那个淡进来；淡完再拆墙上建着的卡片。系统关了动画效果时 0.2 s 淡变。
    /// </summary>
    private void ToggleLayout()
    {
        FrameworkElement leaving = _wallMode ? _wall : _list;
        _wallMode = !_wallMode;
        SettingsService.Current.NotesWindowLayout = _wallMode ? "wall" : "list";
        SettingsService.Save();
        CollapseCard();
        // 分段、搜索框搬到列表那边去：墙顶上那一条留着原来的高，淡走的墙不往上跳
        _wallHeader.MinHeight = _wallMode ? 0 : _wallHeader.ActualHeight;
        // 换过来的那个从头开始（mac 是新建的视图）：墙从顶上，列表滚到选中的那条
        if (_wallMode)
        {
            StopWallScroll();
            _wallScroll.ChangeView(null, 0, null, disableAnimation: true);
            _wallBand = 0;
            _wallRevealed = _selection;
        }
        else
        {
            _rowRevealed = default;
        }

        Populate();
        FrameworkElement coming = _wallMode ? _wall : _list;
        var mode = _wallMode;
        leaving.Visibility = Visibility.Visible;
        leaving.IsHitTestVisible = false;
        coming.IsHitTestVisible = true;
        NoteMotion.FadeAlong(leaving, 0, MotionCurve.Settle, fadesWhenReduced: true);
        if (!_layoutFading)
        {
            // 连着换两次的从半路接着走
            NoteMotion.SetOpacity(coming, 0);
        }

        _layoutFading = true;
        NoteMotion.FadeAlong(coming, 1, MotionCurve.Settle, fadesWhenReduced: true);
        FocusWall();
        var serial = ++_layoutSerial;
        After(NoteMotion.Seconds(MotionCurve.Settle), () =>
        {
            // 这中间又换过（哪怕又换回了这一个）：由后一次收尾
            if (serial != _layoutSerial)
            {
                return;
            }

            _layoutFading = false;
            leaving.IsHitTestVisible = true;
            NoteMotion.SetOpacity(leaving, 1);
            leaving.Visibility = Visibility.Collapsed;
            if (!mode)
            {
                ClearWall();
            }
        });
    }

    /// <summary>便签墙 ↔ 列表正在交叉淡变。</summary>
    private bool _layoutFading;
    private int _layoutSerial;

    private void ToggleArchive(string id)
    {
        if (NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note)
        {
            return;
        }

        var archiving = !note.IsArchived;
        Removing(new[] { id }, () => store.SetArchived(id, archiving));
        if (archiving)
        {
            _removals.Add((new[] { id }, Archived: true));
            NoteNotices.ShowArchived(id, undoKey: true);
        }
        else
        {
            // 结果就在眼前（它从归档里走了）：只念一句（mac Island.announce）
            NoteNotices.Announce(_root, T("已取消归档"));
        }
    }

    /// <summary>
    /// 把这几条从现在的列表里拿走（change 里做真的改动）：选中的在里面就挪到旁边那条、不再多选（mac removing）。编辑卡开着的那条被拿走时由
    /// Populate 收回（它的卡片已经不在墙上了：那块纸在中央淡掉）。
    /// </summary>
    private void Removing(IReadOnlyCollection<string> ids, Action change)
    {
        NoteStore.Instance?.Flush();
        var next = NotesWindowRules.SelectionAfterRemovingAll(ids, Notes.Select(note => note.Id).ToList());
        change();
        if (ids.Count > 1)
        {
            _marked.Clear();
        }

        if (_selection is { } id && ids.Contains(id))
        {
            NoteStore.Instance?.Left(id);
            _selection = next;
            Populate();
            if (!_wallMode)
            {
                RevealSearchHit(_sheet);
            }

            return;
        }

        Populate();
    }

    /// <summary>放回最近删的 / 归档的那一项并选中它（mac undoRemoval）：已经自己放回了、永久删了的跳过；归档的回到原来的位置。返回放没放回。</summary>
    private bool UndoRemoval()
    {
        while (_removals.Count > 0 && NoteStore.Instance is { } store)
        {
            var (ids, archived) = _removals[^1];
            _removals.RemoveAt(_removals.Count - 1);
            var back = ids.Where(id => store.Book.Find(id) is { } note && (archived ? note is { DeletedAt: null, IsArchived: true } : note.DeletedAt is not null)).ToList();
            if (back.Count == 0)
            {
                continue;
            }

            store.Batch(back, (book, id, now) => archived ? book.SetArchived(id, false, now, toFront: false) : book.Restore(id, now));
            SelectRestored(back, archived);
            return true;
        }

        return false;
    }

    /// <summary>提示上的「放回」「取消归档」已经放回了这几条：撤销栈里里面全是它们的那几项去掉，选中最后那条（mac restoreDeleted / restoreArchived）。</summary>
    public static void PutBack(IReadOnlyList<string> back, bool archived)
    {
        if (_instance is { } window && back.Count > 0)
        {
            window._removals.RemoveAll(item => item.Archived == archived && item.Ids.All(back.Contains));
            window.SelectRestored(back, archived);
        }
    }

    /// <summary>放回之后选中最后那条：去它在的那个视图，搜索词筛掉了它就清掉搜索；结果就在列表上，只念一句。</summary>
    private void SelectRestored(IReadOnlyList<string> back, bool archived)
    {
        if (NoteStore.Instance?.Book.Find(back[^1]) is not { } note)
        {
            return;
        }

        _scope = note.IsArchived ? NotesScope.Archive : NotesScope.All;
        if (Notes.All(each => each.Id != note.Id))
        {
            _search.Text = string.Empty;
        }

        Select(note.Id);
        Populate();
        NoteNotices.Announce(_root, (archived, back.Count) switch
        {
            (true, > 1) => T("已取消归档 {0} 条", back.Count),
            (true, _) => T("已取消归档「{0}」", note.DisplayTitle),
            (false, > 1) => T("已放回 {0} 条", back.Count),
            _ => T("已放回「{0}」", note.DisplayTitle),
        });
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
        if (ids.Count < 2)
        {
            if (_batchShown)
            {
                // 降到窗口底边外面、淡掉（mac .move(edge: .bottom) + opacity 的退场，settle）；走到一半又勾上了就不拆
                _batchShown = false;
                var serial = ++_batchSerial;
                _batchBar.IsHitTestVisible = false;
                if (!Motion.Reduced)
                {
                    NoteMotion.TranslateTo(_batchBar, new Vector3(0, BatchTravel, 0), MotionCurve.Settle);
                }

                NoteMotion.FadeAlong(_batchBar, 0, MotionCurve.Settle, fadesWhenReduced: true);
                After(NoteMotion.Seconds(MotionCurve.Settle), () =>
                {
                    if (serial == _batchSerial)
                    {
                        _batchBar.Visibility = Visibility.Collapsed;
                    }
                });
            }

            return;
        }

        if (_batchShown && _batchRow.Children.Count > 0 && _batchRow.Children[0] is TextBlock said && said.Text == T("已选 {0} 条", ids.Count) && _batchScope == _scope)
        {
            return;
        }

        _batchScope = _scope;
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
            _batchRow.Children.Add(BatchButton(Glyphs.Archive, ArchiveTargetsTitle, ArchiveTargets));
            Button? palette = null;
            palette = BatchButton(Glyphs.Palette, NotesWindowRules.ColorTitle, () => ShowColorTargets(palette!));
            _batchRow.Children.Add(palette);
            _batchRow.Children.Add(BatchButton(Glyphs.Delete, NotesWindowRules.DeleteTitle, DeleteTargets, danger: true));
        }

        _batchRow.Children.Add(BatchDivider());
        _batchRow.Children.Add(BatchButton(null, T("取消选择"), ClearMarks));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_batchBar, T("已选 {0} 条便签", ids.Count));
        if (!_batchShown)
        {
            // 从窗口底边升上来、淡入（settle）；系统关了动画效果时只淡入
            _batchShown = true;
            _batchSerial++;
            _batchBar.IsHitTestVisible = true;
            if (_batchBar.Visibility != Visibility.Visible)
            {
                NoteMotion.SetTranslation(_batchBar, new Vector3(0, Motion.Reduced ? 0 : BatchTravel, 0));
                NoteMotion.SetOpacity(_batchBar, 0);
                _batchBar.Visibility = Visibility.Visible;
            }

            NoteMotion.TranslateTo(_batchBar, Vector3.Zero, MotionCurve.Settle);
            NoteMotion.FadeAlong(_batchBar, 1, MotionCurve.Settle, fadesWhenReduced: true);
        }
    }

    /// <summary>整批那一条从多低的地方升上来：它自己 40 高 + 离窗口底边 14。</summary>
    private const float BatchTravel = 54;

    /// <summary>整批那一条是按哪个视图建的（最近删除里的钮不一样）。</summary>
    private NotesScope _batchScope;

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
            AllowFocusOnInteraction = false,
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
        if (NoteStore.Instance is not { } store || Targets is not { Count: > 0 } ids)
        {
            return;
        }

        Removing(ids, () => store.Batch(ids, (book, id, now) => book.Restore(id, now)));
        NoteNotices.Announce(_root, ids.Count > 1 ? T("已放回 {0} 条", ids.Count) : T("已放回"));
    }

    private void EraseTargets()
    {
        if (Targets is { Count: > 1 } ids)
        {
            _ = EraseMarkedAsync(ids);
            return;
        }

        _ = EraseSelectedAsync();
    }

    /// <summary>删除、归档、固定、换色对着谁：多选时是勾上的（按列表顺序），否则右边 / 编辑卡上那一条（mac targets）。</summary>
    private List<string> Targets => Marking ? MarkedIds : SelectedNote is { } note ? new List<string> { note.Id } : new List<string>();

    /// <summary>固定：多选时有没固定的就全固定，都固定着就全取消（mac pinTargets）；勾着的还勾着。</summary>
    private void PinTargets()
    {
        if (_scope == NotesScope.Trash || NoteStore.Instance is not { } store || Targets is not { Count: > 0 } ids)
        {
            return;
        }

        var pins = ids.Any(id => store.Book.Find(id) is { IsPinned: false });
        store.Batch(ids, (book, id, now) => book.SetPinned(id, pins, now));
        Populate();
    }

    /// <summary>归档：多选时整批归档（归档里是整批取消归档，回到原来的位置）；最近删除里没有归档，响一声。</summary>
    private void ArchiveTargets()
    {
        if (_scope == NotesScope.Trash)
        {
            SystemSound.Beep();
            return;
        }

        if (NoteStore.Instance is not { } store || Targets is not { Count: > 0 } ids)
        {
            return;
        }

        if (ids.Count == 1)
        {
            ToggleArchive(ids[0]);
            return;
        }

        var archiving = _scope != NotesScope.Archive;
        Removing(ids, () => store.Batch(ids, (book, id, now) => book.SetArchived(id, archiving, now, toFront: false)));
        if (archiving)
        {
            _removals.Add((ids, Archived: true));
            NoteNotices.ShowBatch(ids, archived: true);
        }
        else
        {
            NoteNotices.Announce(_root, T("已取消归档 {0} 条", ids.Count));
        }
    }

    /// <summary>删除：多选时整批进「最近删除」（一次 Ctrl+Z、提示上的「放回」整批放回）；最近删除里是永久删除，先确认（mac deleteTargets）。</summary>
    private void DeleteTargets()
    {
        if (_scope == NotesScope.Trash)
        {
            EraseTargets();
            return;
        }

        if (NoteStore.Instance is not { } store || Targets is not { Count: > 0 } ids)
        {
            return;
        }

        if (ids.Count == 1)
        {
            RemoveSelected(ids[0]);
            return;
        }

        Removing(ids, () => store.Batch(ids, (book, id, now) => book.Delete(id, now)));
        _removals.Add((ids, Archived: false));
        NoteNotices.ShowBatch(ids, archived: false);
    }

    /// <summary>Ctrl+.：轮到下一种纸色（多选时按第一条的颜色往下轮，全都换成它，mac cycleColorTargets）。</summary>
    private void CycleColorTargets()
    {
        if (Targets is { Count: > 0 } ids && NoteStore.Instance?.Book.Find(ids[0]) is { DeletedAt: null } first)
        {
            SetColor(ids, Note.NextPreset(first.Color));
        }
    }

    private void SetColor(IReadOnlyList<string> ids, int color)
    {
        NoteStore.Instance?.Batch(ids, (book, id, now) => book.SetColor(id, color, now));
        Populate();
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
                item.Click += (_, _) => SetColor(ids, color);
                items.Add(item);
            }
        }
        else if (SelectedNote is { } current)
        {
            NoteSheetView.FillColors(items, current, _wallMode ? _wallScroll : _rows);
        }
    }

    private async Task EraseMarkedAsync(List<string> ids)
    {
        if (await ConfirmAsync(T("永久删除这 {0} 条便签？", ids.Count), T("这些便签会被永久删除，不能撤销。"), T("永久删除")))
        {
            // 确认框开着时别处放回了的不删
            var still = ids.Where(id => NoteStore.Instance?.Book.Find(id) is { DeletedAt: not null }).ToList();
            Removing(still, () => NoteStore.Instance?.Erase(still));
        }
    }

    /// <summary>Esc、「取消选择」、不带修饰键点了一条：不再多选。</summary>
    private void ClearMarks()
    {
        if (_marked.Count == 0)
        {
            return;
        }

        _marked.Clear();
        ShowMarks();
    }

    /// <summary>勾上这几条（mac mark）：收回编辑卡；不到两条不算多选、就是选中它；focus 是勾完之后选中的那条。</summary>
    private void Mark(IReadOnlyCollection<string> ids, string? focus)
    {
        CollapseCard();
        _marked.Clear();
        if (ids.Count > 1)
        {
            _marked.UnionWith(ids);
        }

        if ((ids.Count == 1 ? ids.First() : focus) is { } id)
        {
            Select(id);
        }

        ShowMarks();
    }

    private void ShowMarks()
    {
        if (_wallMode)
        {
            MarkWall();
        }
        else
        {
            AllowReorder();
            SyncRowSelection();
        }

        ShowDetail();
        BuildActions();
    }

    /// <summary>Ctrl+A（N3）：看得见的全勾上。</summary>
    private void MarkAll()
    {
        var ids = Notes.Select(note => note.Id).ToList();
        if (ids.Count > 1)
        {
            Mark(ids, _selection);
        }
    }

    /// <summary>墙上 Ctrl 点 / Shift 点一张（N3，mac click）：Ctrl 勾上 / 去掉（去掉的正好是选中的那条时，选中挪到还勾着的第一条），
    /// Shift 从选中的那张勾到这张（屏上的顺序）。</summary>
    private void MarkWallCard(string id, bool range)
    {
        if (range && _selection is { } anchor && _wallIds.IndexOf(anchor) is var from and >= 0 && _wallIds.IndexOf(id) is var to and >= 0)
        {
            Mark(_wallIds.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1), id);
            return;
        }

        var next = Marking ? MarkedIds.ToHashSet(StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
        if (!Marking && _selection is { } current)
        {
            next.Add(current);
        }

        if (!next.Remove(id))
        {
            next.Add(id);
        }

        Mark(next, next.Contains(id) ? id : _selection is { } kept && next.Contains(kept) ? kept : _wallIds.FirstOrDefault(next.Contains));
    }

    private void RemoveSelected(string id)
    {
        if (NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note)
        {
            return;
        }

        if (note.DeletedAt is not null)
        {
            _ = EraseAsync(note);
            return;
        }

        Removing(new[] { id }, () => store.Delete(id));
        _removals.Add((new[] { id }, Archived: false));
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

    private Task EraseSelectedAsync() => SelectedNote is { } note ? EraseAsync(note) : Task.CompletedTask;

    /// <summary>永久删除一条，先确认。</summary>
    private async Task EraseAsync(Note note)
    {
        if (await ConfirmAsync(T("永久删除「{0}」？", note.DisplayTitle), T("这条便签会被永久删除，不能撤销。"), T("永久删除"))
            && NoteStore.Instance is { } store && store.Book.Find(note.Id) is { DeletedAt: not null })
        {
            Removing(new[] { note.Id }, () => store.Erase(note.Id));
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
                Add(NotesWindowRules.RestoreTitle, () => Removing(new[] { current.Id }, () => NoteStore.Instance?.Restore(current.Id)));
                menu.Items.Add(new MenuFlyoutSeparator());
                Add(NotesWindowRules.EraseTitle, () => _ = EraseAsync(current), danger: true);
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
    // 卡片自己的姿势（倾斜、立正、抬起来、放大）在里面那一层（Pose），两层叠起来；卡片本身只留 XAML 的 Translation 给阴影用，三层各动各的。
    // 支点各认各的：刚松手、还在摆的上一张留着它自己 visual 上的支点摆回 0，不会被新拖的那张换掉。系统关了动画效果时不歪。

    /// <summary>卡片的高看的东西：显示的标题、正文、固定（标题让出图钉的位置）、在不在最近删除（那里显示原文）、顶上那张缩略图多高（0 = 没有）、
    /// 「Markdown 样式」开没开。</summary>
    private readonly record struct CardKey(string Title, string Body, bool Pinned, bool Deleted, double Thumbnail, bool Markdown);

    private CardKey KeyOf(NoteStore store, Note note, NoteBook.Summary summary)
        => new(summary.Title, note.Body, note.IsPinned, note.DeletedAt is not null, ThumbnailOf(store, note), SettingsService.Current.NotesMarkdown);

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

    /// <summary>墙上建着的一张：外层 holder（摆在墙上、拖动让位时 Composition 挪它、进来走掉时淡它）、选中底、姿势那一层（倾斜、立正、抬起来、放大）、
    /// 卡片本身（纸和阴影）、底下那行小字（每次重排换一下时间）。Offset 是 holder 现在被挪向的位移（拖动让位时不为 0）。</summary>
    private sealed class WallCard(CardKey key, int color, bool dark, Grid holder, Border plate, Grid pose, Border card, TextBlock footer)
    {
        public CardKey Key { get; } = key;
        public int Color { get; } = color;
        public bool Dark { get; } = dark;
        public Grid Holder { get; } = holder;
        public Border Plate { get; } = plate;
        public Grid Pose { get; } = pose;
        public Border Card { get; } = card;
        public TextBlock Footer { get; } = footer;
        public Vector2 Offset { get; set; }
        public bool Placed { get; set; }

        /// <summary>排法给它的倾斜（不悬停、没拖着、没挑中时就这么斜）、鼠标在不在上面、是不是选中的 / 勾上的、现在摆成的（正走向的）姿势。</summary>
        public double Tilt { get; set; }
        public bool Hovered { get; set; }
        public bool Selected { get; set; }
        public (float Angle, float Rise, float Scale, Vector2 Center)? Posed { get; set; }

        /// <summary>松手那一刻手的速度（落下的那一段弹簧带着它起步，用一次就清）。</summary>
        public Vector2 Thrown { get; set; }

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
        public double SpeedY { get; set; }
        public ulong SpeedStamp { get; set; }

        /// <summary>量到的手速（每秒多少像素）：横的拿去摆，松手时整个交给落下的那条弹簧。</summary>
        public Vector2 Speed { get; set; }
    }

    private readonly Dictionary<string, (CardKey Key, double Height)> _cardHeights = new(StringComparer.Ordinal);
    private readonly Dictionary<string, WallCard> _wallViews = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBlock> _wallHeaders = new(StringComparer.Ordinal);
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
    private bool CanReorderWall => _scope == NotesScope.All && !SortedByModified && !Searching;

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
    /// 排墙、建看得见的卡片。motion：沿哪条弹簧——位置变了的卡片从原来画在的地方滑过去、新来的淡进来、走掉的淡掉（顺序变了是 settle、
    /// 拖完落下是 glide；同 mac：窗口改宽、打字变高、滚动不动画，是 null）。拖着一张时墙上是让过位的样子（各段的张数不变，只在同一段里挪）。
    /// </summary>
    private void ArrangeWall(MotionCurve? motion = null)
    {
        if (!_wallMode || NoteStore.Instance is not { } store)
        {
            return;
        }

        var width = _wallScroll.ActualWidth > 0 ? _wallScroll.ActualWidth : 1000;
        if (Math.Abs(width - _wallWidth) >= 0.5)
        {
            motion = null;
        }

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
        PlaceHeaders(shown, motion);
        Materialize(store, shown, dark, built, motion);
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

    /// <summary>段的小标题（「已固定」「其他」）：跟着卡片一起滑；多出来的淡进来、没了的淡掉。</summary>
    private void PlaceHeaders(NoteWall.Layout layout, MotionCurve? motion)
    {
        foreach (var gone in _wallHeaders.Keys.Where(title => layout.Headers.All(header => header.Title != title)).ToList())
        {
            FadeAway(_wallHeaders[gone], motion);
            _wallHeaders.Remove(gone);
        }

        foreach (var header in layout.Headers)
        {
            var target = new Vector2((float)header.Frame.X, (float)header.Frame.Y + 4);
            if (_wallHeaders.TryGetValue(header.Title, out var label))
            {
                Slide(label, target, motion);
                continue;
            }

            label = new TextBlock
            {
                Text = header.Title,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = Theme.TertiaryText(),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHeadingLevel(label, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
            Canvas.SetLeft(label, target.X);
            Canvas.SetTop(label, target.Y);
            _wallHeaders[header.Title] = label;
            _wallCanvas.Children.Add(label);
            FadeInto(label, motion);
        }
    }

    /// <summary>建 NoteWall.Visible 那几张（留着的视图照用、换一下底下的时间；改过的重建），摆到排法给的位置，滚出去的拆掉。</summary>
    private void Materialize(NoteStore store, NoteWall.Layout layout, bool dark, Dictionary<string, WallCard> built, MotionCurve? motion)
    {
        var visible = NoteWall.Visible(layout, _wallBand, WallViewport, new[] { _selection, _wallDrag?.Id });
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
            var isNew = false;
            if (!_wallViews.TryGetValue(id, out var view) || (!held && (view.Key != key || view.Color != note.Color || view.Dark != dark)))
            {
                var old = view;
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

                isNew = true;
                if (old is not null)
                {
                    // 同一张只是内容变了（固定、换色、打了字）：从原来画在的地方接着，不当成新来的
                    Canvas.SetLeft(view.Holder, Canvas.GetLeft(old.Holder));
                    Canvas.SetTop(view.Holder, Canvas.GetTop(old.Holder));
                    (view.Offset, view.Placed, view.Hovered) = (old.Offset, old.Placed, old.Hovered);
                    if (old.Offset != Vector2.Zero)
                    {
                        NoteMotion.SetTranslation(view.Holder, new Vector3(old.Offset, 0));
                    }

                    _wallCanvas.Children.Remove(old.Holder);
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
            // 倾斜不是动效：系统关了动画效果也照样斜（同 mac）；拖着的、鼠标停着的那张立正、抬起来，选中的只立正
            view.Tilt = layout.Tilts[index];
            Select(view, id == _selection || (Marking && _marked.Contains(id)), animated: !isNew);
            Pose(view, raised: dragged || view.Hovered, isNew ? null : motion);
            Canvas.SetZIndex(view.Holder, dragged ? 10_000 : view.Hovered ? 1 : 0);
            if (dragged)
            {
                continue;
            }

            var arrived = !view.Placed;
            Put(view, new Vector2((float)frame.X, (float)frame.Y), motion);
            if (arrived)
            {
                FadeInto(view.Holder, motion);
            }
        }

        foreach (var gone in _wallViews.Keys.Where(id => !wanted.Contains(id)).ToList())
        {
            FadeAway(_wallViews[gone].Holder, motion);
            _wallViews.Remove(gone);
        }

        // 放大成编辑卡的那张重建 / 滚进来时照样藏着（新建的 holder 是不透明的）
        if (_editing)
        {
            HideOpenedCard(fade: false);
        }
    }

    /// <summary>新来的淡进来（mac 插入的默认过渡，跟着那条弹簧）；motion 是 null 时（滚进来的、第一次排）直接在那儿。</summary>
    private static void FadeInto(FrameworkElement element, MotionCurve? motion)
    {
        if (motion is { } curve)
        {
            NoteMotion.SetOpacity(element, 0);
            NoteMotion.FadeAlong(element, 1, curve, fadesWhenReduced: true);
        }
    }

    /// <summary>从墙上拿走：淡掉、淡完再拆（在别的卡片下面、点不到）；motion 是 null 时（滚出去的）当场拆。</summary>
    private void FadeAway(FrameworkElement element, MotionCurve? motion)
    {
        if (motion is not { } curve)
        {
            _wallCanvas.Children.Remove(element);
            return;
        }

        element.IsHitTestVisible = false;
        Canvas.SetZIndex(element, -1);
        NoteMotion.FadeAlong(element, 0, curve, fadesWhenReduced: true);
        After(NoteMotion.Seconds(curve), () => _wallCanvas.Children.Remove(element));
    }

    /// <summary>把一张摆到 target（墙的坐标）：给了曲线时从它现在画在的地方滑过去，不然直接到。</summary>
    private static void Put(WallCard view, Vector2 target, MotionCurve? motion)
    {
        if (view.Placed)
        {
            Slide(view.Holder, target, motion, view.Offset != Vector2.Zero, view.Thrown);
        }
        else
        {
            Canvas.SetLeft(view.Holder, target.X);
            Canvas.SetTop(view.Holder, target.Y);
        }

        view.Offset = Vector2.Zero;
        view.Thrown = Vector2.Zero;
        view.Placed = true;
    }

    /// <summary>挪到 target，沿 motion 滑过去；shifted：身上带着让位的位移（要放回 0）。没给曲线时直接在新位置（正滑着的接着滑完）。</summary>
    private static void Slide(FrameworkElement element, Vector2 target, MotionCurve? motion, bool shifted = false, Vector2 speed = default)
    {
        var moved = new Vector2((float)Canvas.GetLeft(element), (float)Canvas.GetTop(element)) - target;
        if (moved == Vector2.Zero && !shifted)
        {
            return;
        }

        Canvas.SetLeft(element, target.X);
        Canvas.SetTop(element, target.Y);
        if (motion is { } curve)
        {
            NoteMotion.SlideFrom(element, moved, curve, speed);
        }
        else if (shifted)
        {
            NoteMotion.SetTranslation(element, Vector3.Zero);
        }
    }

    /// <summary>选中 / 勾上：后面那块中性的选中底淡进来（snap），卡片立正；挑走的淡掉、斜回去（mac isSelected）。</summary>
    private void Select(WallCard view, bool selected, bool animated)
    {
        if (selected == view.Selected)
        {
            return;
        }

        view.Selected = selected;
        if (animated)
        {
            NoteMotion.FadeAlong(view.Plate, selected ? 1 : 0, MotionCurve.Snap);
            Pose(view, raised: view.Hovered, MotionCurve.Snap);
        }
        else
        {
            NoteMotion.SetOpacity(view.Plate, selected ? 1 : 0);
        }
    }

    /// <summary>
    /// 一张卡片的姿势（mac WallCard）：悬停 / 拖着的立正、放大到 1.02（NoteWall.LiftScale，绕卡片中心）、往上抬 2、阴影加深（ThemeShadow 跟着卡片
    /// Translation 的 z 走），选中 / 勾上的只立正，别的时候按排法斜着（NoteWall.Pose）。motion：沿哪条弹簧过去（悬停、拖起来是 glide，
    /// 选中是 snap，跟着重排是那一下的），null 直接摆好（新建、滚进来的不该从 0 转过来）。已经是（正走向）这个姿势就不动，不打断在走的。
    /// ponytail: 阴影的深浅走 XAML 的隐式过渡（同样长、系统的缓动）：ThemeShadow 只认 XAML 的 Translation，那条弹簧加不上去。
    /// </summary>
    private static void Pose(WallCard view, bool raised, MotionCurve? motion)
    {
        var (angle, rise, depth) = NoteWall.Pose(view.Tilt, raised, view.Selected);
        var pose = ((float)angle, -(float)rise, raised ? (float)NoteWall.LiftScale : 1f, new Vector2((float)view.Card.Width / 2, (float)view.Card.Height / 2));
        if (view.Posed == pose)
        {
            return;
        }

        view.Posed = pose;
        NoteMotion.PoseTo(view.Pose, pose.Item1, pose.Item2, pose.Item3, pose.Item4, motion);
        view.Card.TranslationTransition = motion is { } curve && MotionCurves.Effective(curve, Motion.Reduced) is { } spec
            ? new Vector3Transition { Duration = spec.Period }
            : null;
        view.Card.Translation = new Vector3(0, 0, (float)depth);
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
            Pose(view, raised: view.Hovered, MotionCurve.Glide);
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
            Pose(view, raised: false, MotionCurve.Glide);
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
                Pose(lifted, raised: true, MotionCurve.Glide);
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
            if (MeasureSpeed(drag, point, current.Timestamp))
            {
                Lean(drag);
            }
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

        var current = e.GetCurrentPoint(_wallCanvas);
        var position = current.Position;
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
                    // 勾上了墙就拿焦点：还留在搜索框里的话，接着按 Delete 删的是搜索词（PLAN-v76 R524，同 mac）
                    FocusWall();
                    return;
                }

                ClearMarks();
                ExpandCard(id, focus: true);
            }

            return;
        }

        SettleSwing();
        // 甩着放手：落下的那条弹簧接上手的速度（停了 60 ms 以上再放的不算）
        if (current.Timestamp - drag.SpeedStamp < 60_000 && _wallViews.TryGetValue(id, out var thrown))
        {
            thrown.Thrown = drag.Speed;
        }

        if (drag.To != drag.From && NoteStore.Instance is { } store && _wallBase is { } based && based.SectionOf(drag.From) is { } section
            && NoteWall.StoreIndex(drag.Id, NoteWall.Moved(based.Ids, drag.From, drag.To), based.Sections[section],
                store.Book.Active.Select(note => note.Id).ToList()) is { } at)
        {
            store.Move(drag.Id, at);
            BuildWallSections();
        }

        // 落下：被拖的那张从松手的地方、让过位的从让到的地方滑到排好的位置（glide）
        ArrangeWall(MotionCurve.Glide);
    }

    /// <summary>
    /// 量手速：按两次指针事件之间算，间隔不到 8 ms 的攒到一起再算（高回报率的鼠标一下只挪零点几，算出来全是噪声）。量到新的返回 true。
    /// </summary>
    private static bool MeasureSpeed(WallDrag drag, Vector2 point, ulong stamp)
    {
        var seconds = stamp > drag.SpeedStamp ? (stamp - drag.SpeedStamp) / 1_000_000.0 : 0;
        var first = double.IsNaN(drag.SpeedX) || seconds == 0;
        if (!first && seconds < 0.008)
        {
            return false;
        }

        if (!first)
        {
            drag.Speed = new Vector2((float)((point.X - drag.SpeedX) / seconds), (float)((point.Y - drag.SpeedY) / seconds));
        }

        drag.SpeedX = point.X;
        drag.SpeedY = point.Y;
        drag.SpeedStamp = stamp;
        return !first;
    }

    /// <summary>
    /// 拖动中按横向手速定歪多少（swing 曲线追，每次从现在的角度接着走），停手 60 ms 没有新的挪动就回 0。角度变化不到 0.2° 不重新起动画。
    /// 系统关了动画效果时不歪。
    /// </summary>
    private void Lean(WallDrag drag)
    {
        if (Motion.Reduced || _swingHolder is null)
        {
            return;
        }

        SwingTo(NoteWall.Swing(drag.Speed.X, drag.Lever));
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
            DispatcherQueue.TryEnqueue(() => ArrangeWall(MotionCurve.Glide));
        }
    }

    // ---- 便签墙的键盘（PLAN-v20 N3）

    private NoteWall.Layout? _wallLayout;
    private List<string> _wallIds = new();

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
            MoveWallSelection(way, layout, e.KeyStatus.WasKeyDown);
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Enter or VirtualKey.Space && !Marking && _selection is { } id && _wallIds.Contains(id))
        {
            ExpandCard(id, focus: true);
            e.Handled = true;
        }
        else if (e.Key is VirtualKey.Delete or VirtualKey.Back)
        {
            // 墙上选中的 / 勾上的按 Delete / Backspace 删（mac ⌘⌫ / ⌫，REVIEW R99）
            DeleteTargets();
            e.Handled = true;
        }
    }

    /// <summary>往 direction 挑下一张（没有选中的先挑第一张）、不再多选；走不动就不动。挑中的那张没建（在可见区外）就先建出来再滚过去；
    /// 按着不放时一下一下直接到、不做滚动动画（mac press.phase == .repeat）。</summary>
    private void MoveWallSelection(NoteWall.Direction direction, NoteWall.Layout layout, bool repeat)
    {
        _marked.Clear();
        var current = _selection is { } id ? _wallIds.IndexOf(id) : -1;
        var next = current < 0 ? 0 : NoteWall.Neighbor(current, direction, layout);
        if (next is not { } index || index >= _wallIds.Count)
        {
            ShowMarks();
            return;
        }

        Select(_wallIds[index]);
        if (_selection is { } picked && !_wallViews.ContainsKey(picked))
        {
            ArrangeWall();
        }

        ShowMarks();
        RevealWall(repeat ? MotionCurve.Instant : MotionCurve.Snap);
        SayWallSelection();
    }

    /// <summary>读屏念墙上选中的那张（焦点在整面墙上，不在卡片上）。</summary>
    private void SayWallSelection()
    {
        if (_selection is { } said && _wallViews.TryGetValue(said, out var view))
        {
            NoteNotices.Announce(_wallScroll, Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(view.Card) + SelectionAnnouncement.Comma + view.Footer.Text);
        }
    }

    /// <summary>选中的、勾上的垫上选中底、立正，别的去掉、斜回去。</summary>
    private void MarkWall()
    {
        foreach (var (id, view) in _wallViews)
        {
            Select(view, id == _selection || (Marking && _marked.Contains(id)), animated: true);
        }
    }

    // ---- 选中跟随滚动（mac RevealsSelection）

    /// <summary>上次为它滚过的那条（选中的没变就不再滚：人可能正看着别处）。</summary>
    private string? _wallRevealed;

    /// <summary>正在走的那一段跟随滚动（逐帧采样）：曲线、起点、终点、开始的时刻；用户自己滚了就作废。</summary>
    private (SpringSpec Spring, double From, double To, long Start)? _wallScrolling;
    private bool _wallTicking;

    /// <summary>选中的那张被挡住时滚到看得见（Core NoteWall.Reveal：连它那一段的小标题，四边留一格），沿 curve 的弹簧（键盘 snap、点开 glide、连发直接到）；
    /// 看不看得见按还在走的那一段的终点判断。ScrollViewer 自己的滚动动画不是这条曲线，所以逐帧按 SpringEase 采样。</summary>
    private void RevealWall(MotionCurve curve)
    {
        _wallRevealed = _selection;
        if (_wallLayout is not { } layout || _selection is not { } id || layout.IndexOf(id) is not { } index
            || NoteWall.Reveal(layout, index, _wallScrolling?.To ?? _wallScroll.VerticalOffset, WallViewport) is not { } target)
        {
            return;
        }

        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spring)
        {
            StopWallScroll();
            // 墙刚重排、变高了：布局没跟上时滚不到新的底
            _wallScroll.UpdateLayout();
            _wallScroll.ChangeView(null, target, null, disableAnimation: true);
            return;
        }

        _wallScrolling = (spring, _wallScroll.VerticalOffset, target, System.Diagnostics.Stopwatch.GetTimestamp());
        if (!_wallTicking)
        {
            _wallTicking = true;
            CompositionTarget.Rendering += OnWallRendering;
        }
    }

    private void OnWallRendering(object? sender, object e)
    {
        if (_wallScrolling is { } scroll)
        {
            var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(scroll.Start).TotalSeconds;
            _wallScroll.ChangeView(null, SpringEase.Lerp(scroll.From, scroll.To, scroll.Spring, seconds), null, disableAnimation: true);
            if (seconds < scroll.Spring.SettleSeconds)
            {
                return;
            }
        }

        StopWallScroll();
    }

    private void StopWallScroll()
    {
        _wallScrolling = null;
        if (_wallTicking)
        {
            _wallTicking = false;
            CompositionTarget.Rendering -= OnWallRendering;
        }
    }

    /// <summary>自检：在墙上按一下方向键（不发真按键，直接走同一条路），返回挑中的那张。</summary>
    internal string? ProbeWallKey(NoteWall.Direction direction)
    {
        if (_wallLayout is { } layout)
        {
            MoveWallSelection(direction, layout, repeat: false);
        }

        return _selection;
    }

    /// <summary>离开便签墙（换成列表）：建着的卡片都拆掉（记下的高留着，换回来不用再量）。</summary>
    private void ClearWall()
    {
        _measureTimer?.Stop();
        _wallDrag = null;
        _wallPressed = null;
        _swingRelax?.Stop();
        _swingHolder = null;
        StopWallScroll();
        _wallCanvas.Children.Clear();
        _wallHeaders.Clear();
        _wallViews.Clear();
        _wallSections = new List<(string? Title, IReadOnlyList<string> Ids)>();
    }

    private static Color Shade(NoteShade shade, int paper) => Rgb(NotePaper.Mix(shade.Rgb, paper, shade.Opacity));

    /// <summary>
    /// 墙上的一张卡片：色条、标题（一两行）、开头几行字（超出的截断、底下渐隐）、底下的相对时间；量好的高。外面套一层 holder（摆在墙上、
    /// 拖动让位时 Composition 挪它），里面是选中底和姿势那一层（倾斜、立正、抬起来、放大，Pose），再里面才是卡片。
    /// 按下 / 拖动 / 松手走墙的拖动排序（OnCard*）；鼠标进出是悬停（HoverCard）；触屏不拖，点一下开编辑卡。
    /// </summary>
    private (WallCard Card, double Height) Card(Note note, NoteBook.Summary summary, CardKey key, bool dark)
    {
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        var ink = new SolidColorBrush(Rgb(tone.Ink));
        var secondary = new SolidColorBrush(Rgb(NotePaper.Mix(tone.Ink, tone.Paper, NotePaper.SecondaryOpacity)));
        var (title, body, metrics) = CardText(note, summary, key, paper, dark, ink);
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
                Glyph = Glyphs.Pinned,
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
        // 念的一句（方向键挑中时再接上时间，MoveWallSelection）；开头几行在帮助文字里（mac accessibilityLabel / accessibilityValue）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, Spoken(note, summary));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(card, summary.Preview);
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
                ExpandCard(id, focus: true);
            }
        };
        card.ContextFlyout = ContextMenu(note);
        // 选中底（Select 淡进淡出，平时透明）：比卡片四周各大 6、圆角卡片 + 6、中性的选中色；增强对比度时加一圈强调色 0.6 的 1 像素描边（mac）
        var plate = new Border
        {
            Margin = new Thickness(-6),
            CornerRadius = new CornerRadius(Theme.Corner("Kitty.Corner.Card").TopLeft + 6),
            Background = Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(18, 0, 0, 0)),
            BorderBrush = Theme.IsHighContrast
                ? new SolidColorBrush(Color.FromArgb(153, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B))
                : null,
            BorderThickness = new Thickness(Theme.IsHighContrast ? 1 : 0),
            IsHitTestVisible = false,
        };
        NoteMotion.SetOpacity(plate, 0);
        var pose = new Grid { Children = { card } };
        var holder = new Grid { Children = { plate, pose } };
        return (new WallCard(key, note.Color, dark, holder, plate, pose, card, footer), metrics.Height);
    }

    /// <summary>
    /// 卡片上的字：标题（一两行）和正文那一块（NoteCardText；最近删除里是原文），按卡片的宽量好，给出卡片的尺寸（NoteWall.Card）。
    /// 建卡片和后台分批量高都从这里来：只量高时不建纸、色条、底下那行和事件（MeasureCard，R108 审查）。
    /// </summary>
    private static (TextBlock Title, StackPanel? Body, NoteWall.CardMetrics Metrics) CardText(
        Note note, NoteBook.Summary summary, CardKey key, NotePaper paper, bool dark, Brush ink)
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
        var body = note.DeletedAt is null
            ? NoteCardText.Body(note, paper, dark, Theme.IsHighContrast, key.Markdown)
            : NoteCardText.Deleted(note, paper, dark);
        title.Measure(new Windows.Foundation.Size(title.Width, double.PositiveInfinity));
        body?.Measure(new Windows.Foundation.Size(NoteWall.TextWidth, double.PositiveInfinity));
        return (title, body, NoteWall.Card(note.IsPinned, title.DesiredSize.Height, body?.DesiredSize.Height ?? 0, key.Thumbnail));
    }

    /// <summary>只量一张卡片多高（后台分批量往下那些卡片用）。</summary>
    private static double MeasureCard(Note note, NoteBook.Summary summary, CardKey key, bool dark)
    {
        var paper = NotePaper.Of(note);
        return CardText(note, summary, key, paper, dark, new SolidColorBrush(Rgb(paper.Tone(dark).Ink))).Metrics.Height;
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

    /// <summary>
    /// 放大成编辑卡（mac NotesWallView.editorLayer + expandedChanged）：暗的一层跟着 glide 淡进来；一块纸从那张卡片**现在**在窗口里的位置长到
    /// 中央（glide，NoteWall.PaperRect：卡片滚出了可见区就从中央略小一圈长出来），那张卡片自己淡掉（settle）；编辑区晚 0.08 s 用 0.12 s 淡入
    /// （里面是 RichEditBox，不拿它做缩放）。系统关了动画效果时纸直接在中央，整层 0.2 s 淡进来。
    /// focus：焦点进正文；从别处打开的、最近删除里只读的不进，焦点给墙（它的 Esc 能收回）。grown：窗口一出来编辑卡就开着，什么都不长、不淡。
    /// </summary>
    private void ExpandCard(string id, bool focus, bool grown = false)
    {
        Select(id);
        MarkWall();
        RevealWall(focus && !grown ? MotionCurve.Glide : MotionCurve.Snap);
        ClearCardHover();
        var target = SizeEditor();
        _cardSheet.Show(id);
        // 同一张正缩回去又点开：从半路接着长，暗也接着淡（mac 弹簧换目标）
        var midway = !_editing && _grownId == id && _editCard.Visibility == Visibility.Visible;
        var from = midway ? NoteMotion.FrameOf(_growPaper) : PaperSource(id);
        _grownId = id;
        _editing = true;
        _editSerial++;
        _expandedAt = Environment.TickCount64;
        _editCard.Visibility = Visibility.Visible;
        _editCard.IsHitTestVisible = true;
        PaintEditCard();
        if (grown || Motion.Reduced)
        {
            NoteMotion.FrameTo(_growPaper, target, target, MotionCurve.Instant);
            NoteMotion.SetOpacity(_dim, 1);
            NoteMotion.SetOpacity(_cardFrame, 1);
            NoteMotion.SetOpacity(_editCard, grown ? 1 : 0);
            NoteMotion.FadeAlong(_editCard, 1, MotionCurve.Glide, fadesWhenReduced: !grown);
        }
        else
        {
            NoteMotion.SetOpacity(_editCard, 1);
            NoteMotion.FrameTo(_growPaper, from ?? Inset(target, NoteWall.PaperInset), target, MotionCurve.Glide);
            if (!midway)
            {
                NoteMotion.SetOpacity(_dim, 0);
            }

            NoteMotion.FadeAlong(_dim, 1, MotionCurve.Glide);
            NoteMotion.SetOpacity(_cardFrame, 0);
            NoteMotion.FadeTo(_cardFrame, 1, MotionCurves.FadeInSeconds, easeIn: false, TimeSpan.FromSeconds(0.08));
        }

        HideOpenedCard(fade: !grown);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_editing || _cardSheet.NoteId != id)
            {
                return;
            }

            if (focus && SelectedNote is { DeletedAt: null })
            {
                _cardSheet.FocusBody();
            }
            else
            {
                _wallScroll.Focus(FocusState.Programmatic);
            }

            RevealSearchHit(_cardSheet);
        });
        BuildActions();
    }

    /// <summary>
    /// 收回（不管从哪条路：Esc、点暗处、Ctrl+W、删除 / 归档 / 放回、换视图、在别处没了）：编辑区 0.1 s 淡掉、放掉那条（落盘、空白便签交给仓库删）；
    /// 那块纸缩回那张卡片**收回这一刻**在窗口里的位置（settle；按这一刻的排法和滚动位置，卡片滚走了、被筛掉了、删了就在中央略小一圈淡掉），
    /// 卡片淡回来，暗跟着 settle 淡掉；焦点回到墙上。墙当场就能点（这一层不接鼠标了），动画走完再拆。系统关了动画效果时整层 0.2 s 淡掉。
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
        var sheetGone = NoteMotion.Seconds(MotionCurve.Settle);
        if (Motion.Reduced)
        {
            NoteMotion.FadeAlong(_editCard, 0, MotionCurve.Settle, fadesWhenReduced: true);
        }
        else
        {
            // 从纸这一刻画在的地方缩（长到一半就按 Esc 时是半路，不先跳到中央）
            var now = NoteMotion.FrameOf(_growPaper);
            var target = EditorRect((_cardSheet.View.Width, _cardSheet.View.Height));
            var to = id is null ? null : PaperSource(id);
            NoteMotion.FadeTo(_cardFrame, 0, MotionCurves.FadeOutSeconds, easeIn: true);
            NoteMotion.FadeAlong(_dim, 0, MotionCurve.Settle);
            NoteMotion.FrameTo(_growPaper, now, to ?? Inset(target, NoteWall.PaperInset), MotionCurve.Settle, fadeOut: to is null);
            sheetGone = MotionCurves.FadeOutSeconds;
        }

        // 编辑区淡完再放掉那条（放掉时编辑区整块收起，不等的话淡不出来）；纸缩完再拆这一层
        After(sheetGone, () =>
        {
            if (serial == _editSerial)
            {
                _cardSheet.Show(null);
            }
        });
        After(NoteMotion.Seconds(MotionCurve.Settle), () =>
        {
            if (serial == _editSerial)
            {
                _editCard.Visibility = Visibility.Collapsed;
            }
        });
        HideOpenedCard(fade: true);
        BuildActions();
        // 焦点回到墙上，方向键接着从这张走（PLAN-v20 N3）
        _wallScroll.Focus(FocusState.Programmatic);
        MarkWall();
    }

    /// <summary>编辑卡开着时放大的那张淡掉（mac OpenFade：纸从它这里长出去），收回时淡回来（settle）；fade 是 false 时直接藏 / 露。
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
            if (fade)
            {
                NoteMotion.FadeAlong(view.Holder, hidden ? 0 : 1, MotionCurve.Settle, fadesWhenReduced: true);
            }
            else
            {
                NoteMotion.SetOpacity(view.Holder, hidden ? 0 : 1);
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
        // 后面那层暗：系统关了透明效果时深一档（mac reduceTransparency ? solidDim : dim）
        _dim.Background = new SolidColorBrush(
            Color.FromArgb((byte)Math.Round((Theme.ReduceTransparency ? NoteWall.SolidDim : NoteWall.Dim) * 255), 0, 0, 0));
        _cardTrash.Visibility = note.DeletedAt is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>编辑区按现在的墙定大小，返回它在这一层里的框（打开时、开着的时候改了窗口大小）。</summary>
    private RectD SizeEditor()
    {
        var size = NoteWall.EditorSize((_wall.ActualWidth > 0 ? _wall.ActualWidth : 1000, _wall.ActualHeight > 0 ? _wall.ActualHeight : 600));
        _cardSheet.View.Width = size.Width;
        _cardSheet.View.Height = size.Height;
        return EditorRect(size);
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
    private void After(double seconds, Action action) => OneShotTimer.Run(DispatcherQueue, TimeSpan.FromSeconds(seconds), action);

    // ---- 按键 ----

    private static bool Down(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    /// <summary>
    /// 窗口的快捷键（mac NotesWindowView.shortcuts + NotesWindow.handlesKeyDown）：先于输入框和便签自己接，焦点在哪都一样——删除、归档、固定、
    /// 换色对着多选勾上的那几条或者现在这条。Ctrl+Z / Ctrl+A 焦点在输入框里时归输入框。
    /// </summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Ctrl+Alt 是 AltGr（打字用的），不接
        if (!Down(VirtualKey.Control) || Down(VirtualKey.Menu))
        {
            return;
        }

        if (CurrentEditor.IsCropping && e.Key is VirtualKey.Z or VirtualKey.Y or VirtualKey.Delete)
        {
            // 正在裁图：不改藏着的正文、不放回也不删便签（mac holdsKeyboard）
            SystemSound.Beep();
            e.Handled = true;
            return;
        }

        var typing = CurrentEditor.HasFocus || Focused is TextBox;
        e.Handled = (e.Key, Down(VirtualKey.Shift)) switch
        {
            (VirtualKey.N, false) => Do(NewNote),
            (VirtualKey.F, false) => Do(Find),
            (VirtualKey.T, false) => Do(() =>
            {
                // 墙上没开编辑卡时没有「光标所在的那一行」：同工具栏的「任务」置灰（mac canTask）
                if (!Marking && SelectedNote is { DeletedAt: null } && (!_wallMode || _editing))
                {
                    ToggleTask();
                }
            }),
            (VirtualKey.P, false) => Do(PinTargets),
            (VirtualKey.A, true) => Do(ArchiveTargets),
            (VirtualKey.Delete, true) => Do(DeleteTargets),
            ((VirtualKey)190, false) => Do(CycleColorTargets),
            ((VirtualKey)188, false) => Do(OpenSettings),
            // Ctrl+1 便签墙、Ctrl+2 列表（同工具栏上的切换）
            (VirtualKey.Number1, false) => Do(() => SetLayout(wall: true)),
            (VirtualKey.Number2, false) => Do(() => SetLayout(wall: false)),
            // 开着编辑卡时先收回它，不关窗口（同 mac ⌘W，REVIEW R99）
            (VirtualKey.W, false) => Do(() =>
            {
                if (_editing)
                {
                    CollapseCard();
                }
                else
                {
                    Close();
                }
            }),
            (VirtualKey.Z, false) => Undo(),
            (VirtualKey.Y, false) or (VirtualKey.Z, true) => !typing && Do(CurrentEditor.Redo),
            (VirtualKey.A, false) => !typing && !_editing && Do(MarkAll),
            _ => false,
        };
    }

    private static bool Do(Action action)
    {
        action();
        return true;
    }

    private void SetLayout(bool wall)
    {
        if (_wallMode != wall)
        {
            ToggleLayout();
        }
    }

    /// <summary>Ctrl+F：编辑卡开着、焦点在正文里是便签内查找，否则去搜索框（mac find；编辑卡开着时搜索框被那层暗盖着）。</summary>
    private void Find()
    {
        if (_editing || CurrentEditor.HasFocus || CurrentEditor.IsFinding)
        {
            CurrentEditor.ShowFind();
            return;
        }

        _search.Focus(FocusState.Keyboard);
        _search.SelectAll();
    }

    /// <summary>
    /// 搜索框里的键（mac searchField，PLAN-v76 R524）：↓ 键盘交给列表 / 墙、选中第一条结果；Enter 打开它；Esc 清掉搜索词（没有词时照旧交给窗口）。
    /// 输入法组着字时这几个键归它（挑候选、上屏、取消）：0xE5 = VK_PROCESSKEY。
    /// </summary>
    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_searchComposing || e.Key == (VirtualKey)0xE5 || Down(VirtualKey.Control) || Down(VirtualKey.Menu) || Down(VirtualKey.Shift))
        {
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Down:
                EnterResults();
                break;
            case VirtualKey.Enter:
                OpenFirstResult();
                break;
            case VirtualKey.Escape when _search.Text.Length > 0:
                _search.Text = string.Empty;
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private string? FirstResult => NotesWindowRules.FirstResult(Searching, _selection, Notes.Select(note => note.Id).ToList());

    /// <summary>搜索框里按 ↓（mac enterResults）：清掉勾选、选中第一条结果，键盘给列表 / 墙。没有结果不做事。</summary>
    private void EnterResults()
    {
        if (FirstResult is not { } id)
        {
            return;
        }

        PickResult(id);
        if (!_wallMode)
        {
            FocusRow(id);
            return;
        }

        FocusWall();
        RevealWall(MotionCurve.Snap);
        SayWallSelection();
    }

    /// <summary>搜索框里按 Enter（mac openFirstResult）：打开第一条结果（墙上放大成编辑卡）、光标进正文。列表里的最近删除只读，同 ↓。</summary>
    private void OpenFirstResult()
    {
        if (!_wallMode && _scope == NotesScope.Trash)
        {
            EnterResults();
            return;
        }

        if (FirstResult is not { } id)
        {
            return;
        }

        PickResult(id);
        if (_wallMode)
        {
            ExpandCard(id, focus: true);
            return;
        }

        RevealRow();
        _sheet.FocusBody();
    }

    /// <summary>选中这一条、不再多选；墙上它在可见区外、还没建的先建出来。</summary>
    private void PickResult(string id)
    {
        _marked.Clear();
        Select(id);
        if (_wallMode && !_wallViews.ContainsKey(id))
        {
            ArrangeWall();
        }

        ShowMarks();
    }

    /// <summary>键盘给列表里的这一行：接着按方向键从它走。</summary>
    private void FocusRow(string id)
    {
        if (!_rowViews.TryGetValue(id, out var row))
        {
            return;
        }

        _rows.ScrollIntoView(row.Host);
        // 在可见区外的那一行还没有系统那一层：排一次才有
        _rows.UpdateLayout();
        ((_rows.ContainerFromItem(row.Host) as Control) ?? _rows).Focus(FocusState.Keyboard);
    }

    /// <summary>
    /// Ctrl+Z（mac undo）：焦点所在的输入框（正文、标题、搜索框）自己还有可撤销的打字就归它；否则放回刚删的 / 刚归档的；都没有再看正文里打的字。
    /// 返回接没接。
    /// </summary>
    private bool Undo()
    {
        var editor = CurrentEditor;
        if (Focused is TextBox { CanUndo: true } || (editor.HasFocus && editor.CanUndo))
        {
            return false;
        }

        if (!UndoRemoval())
        {
            // 没有可撤销的它自己会响一声
            editor.Undo();
        }

        return true;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
        {
            return;
        }

        if (_editing)
        {
            CollapseCard();
            e.Handled = true;
        }
        else if (_marked.Count > 0)
        {
            ClearMarks();
            e.Handled = true;
        }
    }
}
