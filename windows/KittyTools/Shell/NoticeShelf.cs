// 顶部胶囊的文件暂存：那一格「松手放进暂存」、那一排、点开 / 拖出去 / 共享 / 移除 / 清空（PLAN-v57 R321，mac Shell/IslandShelf.swift 的画面和
// Shell/Island+Shelf.swift 的操作；规格 windows/reference/mac-0.12/g-island-notes.md G3–G6 和「一之二」）。
// 怎么认出有人拖着文件在 ShelfCatcher.cs，架子在 ShelfStore.cs，规矩在 Core IslandShelf。
// - 暂存是胶囊的一种活动（NoticeActivities.cs，最不要紧的那一种）：架子上有东西时胶囊挂着托盘和个数，点开是那一排。mac 平时没有记号、
//   点刘海看那一张；Windows 没有「那一张」。空着的时候从启动器「文件暂存」打开，写一句怎么用。
// - 卡片宽 420、左右 14、上下 6。那一格高 60；放下后原地换成那一排：格子 56 × 52（图标 32、名字 10），行尾三颗 26 的圆钮（共享、压缩、清空）。
// - 正接着文件、右键菜单开着、正往外拖的时候（_shelfHeld）不按指针算进出：别处来的提示排着，放开以后先出它。
// - 双击：第一下已经把卡片收了，第二下由 ShelfCatcher.Shield 接住，不落到下面的窗口。
// - 核对、取图标都在后台；没核过的、没接上的只画通用图标，不去盘上取。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.UI;

namespace KittyTools;

internal sealed partial class NoticeHost
{
    /// <summary>暂存那个活动的编号，也是它的卡片（_cardId）。</summary>
    private const string ShelfId = "shelf";

    /// <summary>内容 392 + 左右各 14 = 卡片 420。</summary>
    private const double ShelfWidth = 392;

    /// <summary>那一格亮 / 暗的过渡（mac Style.Curve.hover，0.1 s）。</summary>
    private const double SlotFadeSeconds = 0.1;

    /// <summary>正接着文件；指针在那一格上；别按指针算进出；这张卡片是为接文件才开的。</summary>
    private bool _shelfReceiving;
    private bool _shelfTargeted;
    private bool _shelfHeld;
    private bool _shelfOnly;

    /// <summary>点过一个还在核（双击的第二下、连点都不算）。</summary>
    private bool _shelfBusy;

    private Grid? _shelfPanel;
    private Grid _shelfSlot = null!;
    private Microsoft.UI.Xaml.Shapes.Rectangle _slotLit = null!;
    private Grid _slotIcon = null!;
    private FontIcon _slotGlyphLit = null!;
    private TextBlock _slotCount = null!;
    private Grid _shelfRow = null!;
    private ScrollViewer _shelfScroll = null!;
    private StackPanel _shelfTiles = null!;
    private Button _shelfNext = null!;
    private StackPanel _shelfEmpty = null!;

    /// <summary>三块里该显示的那一块（刚换下来的还在淡，看 Visibility 不准）。</summary>
    private FrameworkElement? _shelfShown;
    private TextBlock _shelfHint = null!;
    private readonly Dictionary<string, ShelfTile> _tiles = new(StringComparer.OrdinalIgnoreCase);

    private DispatcherQueueTimer? _dragWatch;
    private bool _dragKeys;
    private long _dragReleasedAt;

    // ---- 给别处用的

    /// <summary>暂存的卡片开着时它在屏幕上的那一块，往上一直到工作区顶边（拖着的东西从顶边进来也算）；没开着是 null。</summary>
    internal static PixelRect? ShelfFrame => _current is { _visible: true, _cardId: ShelfId } host ? host.ShelfRect(toTop: true) : null;

    /// <summary>拖着文件的指针到了 (x, y)：胶囊这会儿让不让那一格顶上来（mac takesShelfDrop，IslandShelf.Takes）。</summary>
    internal static bool TakesShelf(int x, int y)
    {
        var suppressed = ScreenshotSession.IsActive || ScrollingCapture.Active || StatusScreenHost.Active || RecordingCountdown.Active ||
            (SettingsService.Current.NoticeHidesInFullScreen && NoticeFullScreen.Covers(Displays.MonitorBoundsAt(x, y)));
        return _current is { _visible: true } host
            ? IslandShelf.Takes(suppressed, host._cardId == ShelfId, host._actions.Count > 0, host._showingPin, host._cardId is not null,
                elsewhere: Displays.AtWindow(host._hwnd) != Displays.AtPoint(x, y))
            : IslandShelf.Takes(suppressed, shelfOpen: false, actions: false, pinned: false, card: false, elsewhere: false);
    }

    /// <summary>拖着文件进来了：开出那一格（暂存的卡片本来就开着就换成那一格）。</summary>
    internal static void BeginShelfDrop()
    {
        _current ??= new NoticeHost();
        _current.ReceiveShelf();
    }

    /// <summary>指针进 / 出那一格：线、底、图标换强调色，亮起来时图标弹一下。</summary>
    internal static void TargetShelf(bool targeted)
    {
        if (_current is { _shelfReceiving: true } host && host._shelfTargeted != targeted)
        {
            host._shelfTargeted = targeted;
            host.LightSlot(SlotFadeSeconds);
        }
    }

    /// <summary>没放进来（left = 离开那一格满 1.5 秒，不然是松开、取消）：为它开的收掉，本来就开着的换回那一排。</summary>
    internal static void AbandonShelf(bool left)
    {
        if (_current is not { _shelfReceiving: true } host)
        {
            return;
        }

        var leaves = host._shelfOnly || left;
        host.ForgetShelf();
        if (!leaves)
        {
            host.FillCard(ShelfActivity());
            host.Place(expanded: true);
            host.ReleaseShelf();
            return;
        }

        // 接着的时候排着的那条提示，Hide 自己换上
        host._hovered = false;
        host.Hide();
    }

    /// <summary>放进来了：那一格原地换成那一排，指针离开 1.5 秒收。那一格已经被别的顶掉了也照样放进去。</summary>
    internal static void DropShelf(IReadOnlyList<string> files)
    {
        var host = _current is { _cardId: ShelfId } open ? open : null;
        host?.ForgetShelf();
        if (host is not null)
        {
            Motion.StopScroll(host._shelfScroll);
            host._shelfScroll.ChangeView(0, null, null, disableAnimation: true);
        }

        // 存设置会当场通知胶囊跟上（OnActivitySettingsChanged → 那一格换成那一排）
        var added = ShelfStore.Add(files);
        Log.Info($"shelf.dropped files={files.Count} added={added} total={ShelfStore.Items.Count}");
        if (host is null)
        {
            return;
        }

        host._contentChangedAt = Environment.TickCount64;
        host.ReleaseShelf();
        host.Announce(added > 0 ? T("放进暂存了 {0} 个", added) : T("暂存里已经有了"), string.Empty);
    }

    /// <summary>--ui-snapshots 用：架子换了假的一份，胶囊、卡片跟上。</summary>
    internal static void SyncShelfForProbe()
    {
        RefreshActivities();
    }

    /// <summary>--ui-snapshots 用：摆出正接着文件的那一格（亮着 / 没亮）；null = 收掉。</summary>
    internal static void ReceiveShelfForProbe(bool? targeted)
    {
        if (targeted is { } lit)
        {
            BeginShelfDrop();
            TargetShelf(lit);
        }
        else
        {
            AbandonShelf(left: true);
        }
    }

    // ---- 活动

    /// <summary>空着时那一句：胶囊形态没有刘海，说往哪儿拖。</summary>
    private static string ShelfHint => WantsNotch ? T("把文件拖到刘海上暂存") : T("把文件拖到屏幕顶部正中暂存");

    /// <summary>那一张当成一个活动来开（编号、名字）；它不挂在刘海两边。</summary>
    private static CapsuleActivity ShelfActivity()
    {
        var count = ShelfStore.Items.Count;
        return new CapsuleActivity(ShelfId, CapsuleActivityKind.Shelf, T("文件暂存"), Glyphs.Shelf)
        {
            Detail = count == 0 ? ShelfHint : T("已有 {0} 个", count),
            Tint = White(217),
            Reading = CapsuleReading.Fixed(count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            OnWings = count > 0,
        };
    }

    /// <summary>核出来的结果变了：只重填格子，不重排卡片（同一帧里排两遍会掐掉正在走的滑动）。</summary>
    private static void OnShelfChecked()
    {
        if (_current is { _cardId: ShelfId, _shelfPanel: not null, _shelfReceiving: false } host)
        {
            host.FillTiles(animated: true);
        }
    }

    /// <summary>不接了、收起了、换成别的了：标记清掉。</summary>
    private void ForgetShelf() => _shelfReceiving = _shelfTargeted = _shelfHeld = _shelfOnly = false;

    private void ReceiveShelf()
    {
        var open = _cardId == ShelfId;
        _shelfOnly = !open;
        _shelfReceiving = _shelfHeld = true;
        // 开出来先是暗的，下一拍再亮、图标弹一下（mac：指针真进了那一格才亮）
        _shelfTargeted = false;
        _ = _window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => TargetShelf(ShelfCatcher.IsInside));
        if (open)
        {
            FillCard(ShelfActivity());
            Place(expanded: true);
        }
        else
        {
            ExpandActivity(ShelfActivity(), summoned: true);
            Haptics.Tap();
        }

        _hideTimer.Stop();
        _hovered = true;
        Announce(T("松手放进暂存"), string.Empty);
    }

    /// <summary>菜单开着、正往外拖：不按指针算进出，也不到点收。</summary>
    private void HoldShelf()
    {
        _shelfHeld = _hovered = true;
        _hideTimer.Stop();
    }

    /// <summary>放开：指针在卡片上就等它离开，不在就当场算离开（1.5 秒后收）。</summary>
    private void ReleaseShelf()
    {
        _shelfHeld = false;
        if (_cardId != ShelfId)
        {
            return;
        }

        _hovered = true;
        _remainingMs = 0;
        if (PointerOnCard())
        {
            _hoverWatch.Start();
        }
        else
        {
            HoverEnd();
        }
    }

    private PixelRect ShelfRect(bool toTop)
    {
        var (left, top, right, bottom) = CardPixels();
        var origin = _window.AppWindow.Position;
        var y = toTop ? Math.Min(origin.Y + top, Displays.AtWindow(_hwnd).Work.Top) : origin.Y + top;
        return new PixelRect(origin.X + left, y, right - left, origin.Y + bottom - y);
    }

    // ---- 画面

    private static Color White(byte alpha) => Color.FromArgb(alpha, 255, 255, 255);

    /// <summary>暂存的卡片（FillCard 转过来）：正接着文件是那一格，不然是那一排，空着是一句怎么用。</summary>
    private void FillShelfCard(Visibility more)
    {
        var fresh = _boardPanel is null || !ReferenceEquals(_content.Child, _boardPanel);
        FillBoard();

        _shelfHint.Text = ShelfHint;
        // 按钮跟着旧的那一块淡出，下次用到时重建（BuildButtons）
        _actions = Array.Empty<NoticeAction>();
        AutomationProperties.SetName(_root, _shelfOnly ? T("文件暂存") : T("刘海岛"));
        var count = ShelfStore.Items.Count;
        FrameworkElement shown = _shelfReceiving ? _shelfSlot : count > 0 ? _shelfRow : _shelfEmpty;
        var switched = !ReferenceEquals(_shelfShown, shown);
        SwitchShelf(shown, fresh);

        if (_shelfReceiving)
        {
            var accent = Theme.AccentColor;
            _slotLit.Stroke = _slotGlyphLit.Foreground = new SolidColorBrush(accent);
            _slotLit.Fill = new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B));
            _slotCount.Text = T("已有 {0} 个", count);
            _slotCount.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            LightSlot(switched ? 0.001 : SlotFadeSeconds);
            return;
        }

        _shelfNext.Visibility = VisibleActivities().Count > 0 ? more : Visibility.Collapsed;
        FillTiles(animated: !fresh && !switched);
    }

    /// <summary>
    /// 三块之间换（mac IslandShelfBlock 的 settle 交叉淡变）：放下、不接了、拿掉最后一个是原地换，旧的淡出、新的淡入；整张刚开出来的
    /// （fresh）当场到位，由 ExpandActivity 淡。旧的淡着时用负的下外边距让出高度：卡片马上按新的那一块定高，不等它淡完。
    /// </summary>
    private void SwitchShelf(FrameworkElement shown, bool fresh)
    {
        var last = _shelfShown;
        _shelfShown = shown;
        shown.IsHitTestVisible = true;
        shown.Margin = ShelfMargin(shown);
        var returning = shown.Visibility == Visibility.Visible;
        shown.Visibility = Visibility.Visible;
        if (fresh || last is null)
        {
            foreach (var part in new FrameworkElement[] { _shelfSlot, _shelfRow, _shelfEmpty })
            {
                if (!ReferenceEquals(part, shown))
                {
                    part.Visibility = Visibility.Collapsed;
                }
            }

            Motion.Unfade(shown);
            return;
        }

        if (ReferenceEquals(last, shown))
        {
            return;
        }

        last.IsHitTestVisible = false;
        var margin = ShelfMargin(last);
        last.Margin = new Thickness(margin.Left, margin.Top, margin.Right, -(margin.Top + last.ActualHeight));
        Motion.Crossfade(shown, show: true, fromZero: !returning, animate: true);
        Motion.Crossfade(last, show: false, fromZero: false, animate: true, () =>
        {
            if (!ReferenceEquals(_shelfShown, last))
            {
                last.Visibility = Visibility.Collapsed;
            }
        });
    }

    private Thickness ShelfMargin(FrameworkElement part)
    {
        var inset = ReferenceEquals(part, _shelfRow) ? 6 : ReferenceEquals(part, _shelfEmpty) ? 12 : 0;
        return new Thickness(0, inset, 0, inset);
    }

    private Grid BuildShelfPanel()
    {
        // 那一格：虚线框里图标 +「松手放进暂存」（+「已有 N 个」）。亮的那一层叠在上面，两层交叉淡变
        _slotLit = SlotFrame();
        var idle = SlotFrame();
        idle.Stroke = new SolidColorBrush(White(71));
        idle.Fill = new SolidColorBrush(White(15));
        _slotGlyphLit = SlotGlyph();
        var glyph = SlotGlyph();
        glyph.Foreground = new SolidColorBrush(White(217));
        _slotIcon = new Grid { VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5) };
        _slotIcon.Children.Add(glyph);
        _slotIcon.Children.Add(_slotGlyphLit);
        _slotCount = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(White(128)) };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(_slotCount, FontNumeralAlignment.Tabular);
        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = T("松手放进暂存"),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(White(235)),
        });
        texts.Children.Add(_slotCount);
        var label = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.Children.Add(_slotIcon);
        label.Children.Add(texts);
        // 三块都贴顶：淡着的那一块让出了高度，居中的话会往下窜
        _shelfSlot = new Grid { Height = 60, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
        _shelfSlot.Children.Add(idle);
        _shelfSlot.Children.Add(_slotLit);
        _shelfSlot.Children.Add(label);

        // 那一排：格子横着滚（不露滚动条）+ 行尾的圆钮
        _shelfTiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        _shelfScroll = new ScrollViewer
        {
            Content = _shelfTiles,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled,
            IsTabStop = false,
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(ShelfButton(Glyphs.Share, T("共享全部"), () => ShareShelf(ShelfStore.Items.ToList())));
        buttons.Children.Add(ShelfButton(Glyphs.ZipFolder, T("全部压缩成一个 ZIP"), () => CompressShelf(ShelfStore.Items.ToList())));
        buttons.Children.Add(ShelfButton(Glyphs.Close, T("清空暂存"), ClearShelf));
        _shelfNext = ShelfButton(Glyphs.ChevronDown, T("下一个活动"), () => TurnActivity(1));
        buttons.Children.Add(_shelfNext);
        _shelfRow = new Grid { VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
        _shelfRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _shelfRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(buttons, 1);
        _shelfRow.Children.Add(_shelfScroll);
        _shelfRow.Children.Add(buttons);

        // 空着：托盘 + 一句怎么用
        _shelfEmpty = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed,
        };
        _shelfEmpty.Children.Add(new FontIcon { Glyph = Glyphs.Shelf, FontSize = 12, Foreground = new SolidColorBrush(White(115)) });
        _shelfEmpty.Children.Add(_shelfHint = new TextBlock { FontSize = 13, Foreground = new SolidColorBrush(White(115)) });

        var panel = new Grid { Width = ShelfWidth };
        panel.Children.Add(_shelfSlot);
        panel.Children.Add(_shelfRow);
        panel.Children.Add(_shelfEmpty);
        return panel;
    }

    /// <summary>那一格的框：圆角 10、线宽 1.5、虚线 5 / 4（StrokeDashArray 按线宽的倍数算）。</summary>
    private static Microsoft.UI.Xaml.Shapes.Rectangle SlotFrame() => new()
    {
        RadiusX = 10,
        RadiusY = 10,
        StrokeThickness = 1.5,
        StrokeDashArray = new DoubleCollection { 5 / 1.5, 4 / 1.5 },
    };

    private static FontIcon SlotGlyph() => new() { Glyph = Glyphs.SaveToHistory, FontSize = 18 };

    /// <summary>行尾的圆钮（mac：26、白 0.12 底、符号 12 半粗白 0.85，按下缩到 0.96、淡到 0.8）。清空也是中性色：文件不动、能撤销。</summary>
    private static Button ShelfButton(string glyph, string name, Action click)
    {
        var button = MakeIconButton(glyph, name, click, 26);
        var (fill, ink, none) = (new SolidColorBrush(White(31)), new SolidColorBrush(White(217)), new SolidColorBrush(White(0)));
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = fill;
            button.Resources["ButtonForeground" + state] = ink;
            button.Resources["ButtonBorderBrush" + state] = none;
        }

        button.Background = fill;
        button.Foreground = ink;
        button.CornerRadius = new CornerRadius(13);
        ((FontIcon)button.Content).FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        IslandPress(button);
        return button;
    }

    /// <summary>
    /// 那一格亮 / 暗：线、底、图标在 seconds 里换过去；亮起来、暗下去图标都弹一下（mac symbolEffect(.bounce, value: lit)）。
    /// 刚露出来那一下（seconds 约等于 0）不弹，关了动画效果时也不弹。
    /// </summary>
    private void LightSlot(double seconds)
    {
        Motion.Fade(_slotLit, _shelfTargeted ? 1 : 0, seconds);
        Motion.Fade(_slotGlyphLit, _shelfTargeted ? 1 : 0, seconds);
        if (seconds >= SlotFadeSeconds)
        {
            Motion.PopScale(_slotIcon, 1);
        }
    }

    /// <summary>格子跟上架子：拿掉的淡出缩小，新来的淡入放大，留下的滑到新位置（mac settle；关了动画效果时只淡）。</summary>
    private void FillTiles(bool animated)
    {
        var items = ShelfStore.Items;
        var children = _shelfTiles.Children;
        var before = _tiles.Values.ToDictionary(tile => tile, tile => (double)tile.ActualOffset.X);
        foreach (var tile in _tiles.Values.Where(tile => !items.Contains(tile.FilePath, StringComparer.OrdinalIgnoreCase)).ToList())
        {
            _tiles.Remove(tile.FilePath);
            if (!animated)
            {
                children.Remove(tile);
                continue;
            }

            // 不再占地方（宽 + 间距），后面的当场滑过来；它自己在原地淡掉
            tile.Leaving = true;
            tile.IsHitTestVisible = false;
            tile.Margin = new Thickness(0, 0, -(ShelfTile.TileWidth + _shelfTiles.Spacing), 0);
            Motion.ShrinkOut(tile, 0.9f, () => children.Remove(tile), anchorX: 0.5);
        }

        var at = 0;
        foreach (var path in items)
        {
            while (at < children.Count && children[at] is ShelfTile { Leaving: true })
            {
                at++;
            }

            if (!_tiles.TryGetValue(path, out var tile))
            {
                tile = MakeTile(path);
                _tiles[path] = tile;
                children.Insert(at, tile);
                if (animated)
                {
                    Motion.Grow(tile, 0.9f, MotionCurve.Settle);
                }
            }
            else if (children.IndexOf(tile) is var from && from != at)
            {
                children.Move((uint)from, (uint)at);
            }

            ShowTile(tile);
            at++;
        }

        if (!animated)
        {
            return;
        }

        _shelfTiles.UpdateLayout();
        foreach (var (tile, x) in before)
        {
            if (!tile.Leaving && Math.Abs(x - tile.ActualOffset.X) >= 0.5)
            {
                Motion.SlideFrom(tile, x - tile.ActualOffset.X, 0, MotionCurve.Settle);
            }
        }
    }

    private ShelfTile MakeTile(string path)
    {
        var tile = new ShelfTile(path, FitMiddle(ShelfTile.NameOf(path), ShelfTile.TileWidth, ShelfTile.NameSize, semibold: false));
        tile.Invoked = () => UseShelfFile(path, reveal: false);
        tile.Tapped += (_, args) =>
        {
            args.Handled = true;
            UseShelfFile(path, reveal: false);
        };
        // 右键、菜单键、读屏「显示菜单」都从这里来（mac 的几个读屏动作就是菜单里那几条）
        tile.ContextRequested += (_, args) =>
        {
            args.Handled = true;
            ShowShelfMenu(tile, args.TryGetPosition(tile, out var at) ? at : new Windows.Foundation.Point(ShelfTile.TileWidth / 2, ShelfTile.IconSize));
        };
        tile.DragStarting += async (_, args) => await StartShelfDragAsync(tile, args);
        tile.DropCompleted += (_, args) => EndShelfDrag(tile.FilePath, args.DropResult);
        return tile;
    }

    /// <summary>这一格的图标和淡不淡：核过还在的才取资源管理器里那个图标，没核过、没接上的按扩展名取（不碰盘，同 mac）；没接上的整格 0.4。</summary>
    private void ShowTile(ShelfTile tile)
    {
        var state = ShelfStore.StateOf(tile.FilePath);
        tile.Opacity = state == ShelfPresence.Away ? 0.4 : 1;
        var scale = _root.XamlRoot?.RasterizationScale ?? Displays.AtWindow(_hwnd).Scale;
        if (state == ShelfPresence.Here)
        {
            if (!tile.HasOwnIcon)
            {
                tile.SetOwnIcon(ClipIcons.AppIcon(tile.FilePath, scale, ShelfTile.IconSize, tile.SetOwnIcon));
            }
        }
        else if (tile.Icon.Source is null && Path.GetExtension(tile.FilePath) is { Length: > 1 } extension)
        {
            tile.SetTypeIcon(ClipIcons.TypeIcon(extension, scale, ShelfTile.IconSize, tile.SetTypeIcon));
        }
    }

    /// <summary>滚轮在那一排上：放不下时横着滚（往下拨往右），返回 true；放得下是 false（照旧换下一个活动）。</summary>
    private bool ScrollShelf(int delta)
    {
        if (_shelfPanel is null || !ReferenceEquals(_shelfShown, _shelfRow) || _shelfScroll.ScrollableWidth < 1)
        {
            return false;
        }

        // 一格 120 走 96、滑过去，同剪贴板的卡片架
        Motion.ScrollBy(_shelfScroll, -delta * 0.8, horizontal: true);
        return true;
    }

    // ---- 操作

    /// <summary>点开 / 在资源管理器中显示：先核一下。没了的不出声（架子上已经拿掉），盘没接上的说一声。</summary>
    private async void UseShelfFile(string path, bool reveal)
    {
        if (_shelfBusy || Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        _shelfBusy = true;
        try
        {
            if ((await ShelfStore.UsableAsync(new[] { path })).Count == 0)
            {
                SayAway(path);
            }
            else
            {
                Log.Info(reveal ? "shelf.revealed" : "shelf.launched");
                LeaveShelf(reveal ? NoticeActions.Reveal(path) : NoticeActions.Open(path));
            }
        }
        finally
        {
            _shelfBusy = false;
        }
    }

    /// <summary>系统的共享面板：只给现在用得了的，一个都没有就什么都不做。</summary>
    private async void ShareShelf(IReadOnlyList<string> paths)
    {
        if (_shelfBusy || paths.Count == 0 || Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        _shelfBusy = true;
        try
        {
            var files = await ShelfStore.UsableAsync(paths);
            if (files.Count == 0)
            {
                SayAway(paths[0]);
            }
            else
            {
                Log.Info($"shelf.shared count={files.Count}");
                LeaveShelf(new NoticeAction(string.Empty, () => ShareSheet.Show(WinRT.Interop.WindowNative.GetWindowHandle(_window), files)));
            }
        }
        finally
        {
            _shelfBusy = false;
        }
    }

    /// <summary>
    /// 压成一个 ZIP（资源管理器右键那一套：放在第一个文件旁边、重名加「 2」、慢的带「停止」）：没接上的盘上的不算。做好的包也放进架子，
    /// 再拖出去、共享的多半就是它。
    /// </summary>
    private async void CompressShelf(IReadOnlyList<string> paths)
    {
        if (_shelfBusy || paths.Count == 0 || Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        _shelfBusy = true;
        try
        {
            var files = await ShelfStore.UsableAsync(paths);
            if (files.Count == 0)
            {
                SayAway(paths[0]);
            }
            else
            {
                Log.Info($"shelf.compressing count={files.Count}");
                LeaveShelf(new NoticeAction(string.Empty, () => _ = ExplorerArchives.CompressAsync(files, new ExplorerArchives.Choice(ArchiveFormat.Zip), Compressed)));
            }
        }
        finally
        {
            _shelfBusy = false;
        }
    }

    private static void Compressed(string archive)
    {
        if (IslandShelf.Key(archive) is { } key)
        {
            ShelfStore.Add(new[] { key });
        }

        Log.Info("shelf.compressed");
        Show(T("已压缩"), T("{0} · 也放进了暂存", Path.GetFileName(archive)), NoticeTone.Success, NoticeActions.Reveal(archive), new NoticeAction(T("共享…"), () =>
        {
            if (_current is { } host)
            {
                ShareSheet.Show(WinRT.Interop.WindowNative.GetWindowHandle(host._window), new List<string> { archive });
            }
        }));
    }

    /// <summary>用不了：还在架子上 = 它的盘没接上，收起来说一声；不在了 = 文件没了，什么都不说。</summary>
    private void SayAway(string path)
    {
        if (ShelfStore.Items.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            Log.Info("shelf.away");
            LeaveShelf(new NoticeAction(string.Empty, () => Show(T("这个文件所在的盘没接上"), T("接上之后再点"), NoticeTone.Warning)));
        }
    }

    /// <summary>清空：不问（文件不动、能撤销）。刚放进来的 0.3 秒里不算：那颗 × 正好挪到指针下面。</summary>
    private void ClearShelf()
    {
        var count = ShelfStore.Items.Count;
        if (_shelfBusy || count == 0 || Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        LeaveShelf(new NoticeAction(string.Empty, () =>
        {
            var cleared = new List<string>();
            // 先换成提示再清：反过来那一排会先闪一下空的
            Show(T("暂存清空了"), T("{0} 个文件还在原处", count), NoticeTone.Success, new NoticeAction(T("撤销"), () =>
            {
                Log.Info($"shelf.restored count={cleared.Count}");
                ShelfStore.Restore(cleared);
            }));
            cleared = ShelfStore.Clear();
            Log.Info($"shelf.cleared count={cleared.Count}");
        }));
    }

    /// <summary>
    /// 做这件事、收起卡片；原来那块地方再接住一个双击间隔的点击。核文件的那一会儿卡片已经换成别的了（右键菜单开着时来了提示）：只做事，不动露着的那条。
    /// </summary>
    private void LeaveShelf(NoticeAction action)
    {
        if (_cardId != ShelfId)
        {
            action.Run();
            return;
        }

        var card = ShelfRect(toTop: false);
        Run(action);
        ShelfCatcher.Shield(card);
    }

    private void ShowShelfMenu(ShelfTile tile, Windows.Foundation.Point position)
    {
        var path = tile.FilePath;
        var menu = new MenuFlyout { ShouldConstrainToRootBounds = false };
        void Add(string text, Action run)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }

        Add(T("打开"), () => UseShelfFile(path, reveal: false));
        Add(T("在资源管理器中显示"), () => UseShelfFile(path, reveal: true));
        Add(T("共享…"), () => ShareShelf(new[] { path }));
        Add(T("压缩"), () => CompressShelf(new[] { path }));
        menu.Items.Add(new MenuFlyoutSeparator());
        // 只是从架子上拿掉、文件不动：不用危险色（mac 同）
        Add(T("移除"), () =>
        {
            Log.Info("shelf.removed");
            ShelfStore.Remove(path);
        });
        menu.Opened += (_, _) => HoldShelf();
        menu.Closed += (_, _) => ReleaseShelf();
        menu.ShowAt(tile, new FlyoutShowOptions { Position = position });
    }

    // ---- 拖出去

    /// <summary>
    /// 往外拖：给的是文件本身，拷贝、移动、快捷方式都许。先核一下，没了、没接上就不拖。
    /// 拖着的时候不按指针算进出（拖出卡片外不收）；一边记着松手前按没按着 Ctrl / Alt（mac ⌥：拷贝、留着）。
    /// </summary>
    private async Task StartShelfDragAsync(ShelfTile tile, DragStartingEventArgs args)
    {
        HoldShelf();
        var deferral = args.GetDeferral();
        try
        {
            var path = tile.FilePath;
            if ((await ShelfStore.UsableAsync(new[] { path })).Count == 0)
            {
                args.Cancel = true;
                return;
            }

            IStorageItem item = await Task.Run(() => Directory.Exists(path))
                ? await StorageFolder.GetFolderFromPathAsync(path)
                : await StorageFile.GetFileFromPathAsync(path);
            args.Data.SetStorageItems(new List<IStorageItem> { item });
            args.AllowedOperations = DataPackageOperation.Copy | DataPackageOperation.Move | DataPackageOperation.Link;
            // 不指定想要哪种：资源管理器照它自己的（同一块盘移动、不同的盘拷贝，按着 Ctrl / Alt 另算）
            args.Data.RequestedOperation = DataPackageOperation.None;
            args.Data.Properties.Title = ShelfTile.NameOf(path);
            if (tile.Icon.Source is BitmapImage icon)
            {
                args.DragUI.SetContentFromBitmapImage(icon);
            }

            WatchShelfDrag();
        }
        catch (Exception ex)
        {
            Log.Warn($"shelf.drag-failed {ex.GetType().Name}");
            args.Cancel = true;
        }
        finally
        {
            if (args.Cancel)
            {
                ReleaseShelf();
            }

            deferral.Complete();
        }
    }

    /// <summary>拖着的时候每 50 毫秒记一下按没按着 Ctrl / Alt；松开 1 秒还没等到结束回调就不等了（那一次不拿掉）。</summary>
    private void WatchShelfDrag()
    {
        _dragKeys = false;
        _dragReleasedAt = 0;
        if (_dragWatch is null)
        {
            _dragWatch = _window.DispatcherQueue.CreateTimer();
            _dragWatch.Interval = TimeSpan.FromMilliseconds(50);
            _dragWatch.IsRepeating = true;
            _dragWatch.Tick += (_, _) =>
            {
                if (Keyboard.IsDown(0x01) || Keyboard.IsDown(0x02))
                {
                    _dragKeys = Keyboard.IsDown(0x11 /* VK_CONTROL */) || Keyboard.IsDown(0x12 /* VK_MENU */);
                    _dragReleasedAt = 0;
                    return;
                }

                var now = Environment.TickCount64;
                _dragReleasedAt = _dragReleasedAt == 0 ? now : _dragReleasedAt;
                if (now - _dragReleasedAt >= 1000)
                {
                    _dragWatch!.Stop();
                    ReleaseShelf();
                }
            };
        }

        _dragWatch.Start();
    }

    /// <summary>
    /// 拖完：放成了从架子上拿掉，按着 Ctrl / Alt 放下的留着，没放成的留着。
    /// 资源管理器在同一块盘上挪走时会报「没有」，所以当场和过一会儿各再核一遍：文件真没了就拿掉。
    /// </summary>
    private async void EndShelfDrag(string path, DataPackageOperation result)
    {
        _dragWatch?.Stop();
        var keeps = IslandShelf.Keeps((ShelfDrop)result, _dragKeys || Keyboard.IsDown(0x11) || Keyboard.IsDown(0x12));
        Log.Info($"shelf.dragged-out result={(int)result} keeps={keeps}");
        if (!keeps)
        {
            ShelfStore.Remove(path);
        }

        ReleaseShelf();
        ShelfStore.Refresh();
        await Task.Delay(1500);
        ShelfStore.Refresh();
    }
}

/// <summary>暂存那一排里的一格：图标 32 在上、名字 11 在下（mac 10，别处的字一样加 1）（中间截断，全名在悬停提示和读屏名里）；读屏当一颗按钮。</summary>
internal sealed partial class ShelfTile : Grid
{
    public const double TileWidth = 56;
    public const double IconSize = 32;
    public const double NameSize = 11;

    private readonly FontIcon _generic;

    public ShelfTile(string path, string shortName)
    {
        FilePath = path;
        Width = TileWidth;
        Height = 52;
        // 透明的底：格子的空白处也点得到
        Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        CanDrag = true;
        _generic = new FontIcon
        {
            Glyph = Path.HasExtension(path) ? Glyphs.File : Glyphs.Folder,
            FontSize = 26,
            Foreground = new SolidColorBrush(Color.FromArgb(191, 255, 255, 255)),
        };
        var picture = new Grid { Width = IconSize, Height = IconSize };
        picture.Children.Add(_generic);
        picture.Children.Add(Icon);
        var stack = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(picture);
        stack.Children.Add(new TextBlock
        {
            Text = shortName,
            FontSize = NameSize,
            LineHeight = 15,
            Foreground = new SolidColorBrush(Color.FromArgb(191, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        });
        Children.Add(stack);
        AutomationProperties.SetName(this, NameOf(path));
        ToolTipService.SetToolTip(this, NameOf(path));
    }

    public string FilePath { get; }

    public Image Icon { get; } = new() { Width = IconSize, Height = IconSize, Stretch = Stretch.Uniform };

    /// <summary>正淡出，排位时跳过它。</summary>
    public bool Leaving { get; set; }

    /// <summary>读屏「按下」它。</summary>
    public Action? Invoked { get; set; }

    /// <summary>文件名；盘根没有名字，写它自己。</summary>
    public static string NameOf(string path) => Path.GetFileName(path) is { Length: > 0 } name ? name : path;

    /// <summary>已经画着它自己的图标（不是按扩展名取的那个）。</summary>
    public bool HasOwnIcon { get; private set; }

    public void SetOwnIcon(ImageSource? image)
    {
        if (image is not null)
        {
            HasOwnIcon = true;
            Show(image);
        }
    }

    public void SetTypeIcon(ImageSource? image)
    {
        if (image is not null && !HasOwnIcon)
        {
            Show(image);
        }
    }

    private void Show(ImageSource image)
    {
        Icon.Source = image;
        _generic.Visibility = Visibility.Collapsed;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ShelfTilePeer(this);
}

internal sealed partial class ShelfTilePeer(ShelfTile owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider
{
    public void Invoke() => owner.Invoked?.Invoke();

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;

    protected override string GetClassNameCore() => nameof(ShelfTile);

    protected override object GetPatternCore(PatternInterface patternInterface)
        => patternInterface == PatternInterface.Invoke ? this : base.GetPatternCore(patternInterface)!;
}
