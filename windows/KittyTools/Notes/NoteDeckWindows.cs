// 屏幕边缘那叠的四扇窗（PLAN-v13 第 6 批，照 mac Notes/NoteDeckPill.swift + NoteDeckView.swift + NoteDeckPanel.swift；逻辑在 NoteDeck.cs 的 NoteDeckBay）：
// - 药丸：贴边隔 1 的一小条，12 宽（PLAN-v16 V1；没有系统边框，画在透明舞台上，PLAN-v71；不拿前台、置顶、不进 Alt+Tab），一条便签一道色块，
//   超过 14 条合成一道；感应范围另由一条看不见的窗口管（NoteDeckSense，压在药丸下面）。鼠标进来 / 点一下扇出，按住 Alt 拖 = 换边、换高度。
//   「不显示药丸」时药丸收起、只留那条看不见的感应条（同 mac）。
// - 标签列：一张接一张往下压的纸色标签（标题竖排：中日韩文字正着、别的整段转 90°，排不下截断加「…」），「+N」展开全部、「+」新建；
//   点一张打开、停一会儿出预览卡、按着上下拖排序；右键标签 = 这条的操作，右键空白处 / 「+」/ 药丸 = 新建便签、全部便签、设置…。
// - 预览卡：标签旁边的一张小纸（标题 + 开头几行），鼠标挪上去不收、点它打开。
// - 打开的便签：挨着标签列，里面是 NoteSheetView（同全部便签窗口、浮动便签）。要打字，所以拿前台；失去前台 = 点了别处（没固定的收起）。
//   按住头部空白处往外拖过一段 = 浮到屏幕上（NoteFloats，接着由系统挪窗口）。
// 药丸和标签列是**透明舞台**（PLAN-v71，NoteDeckUi.Stage：TransparentBackdrop + 没有系统边框 + 「玻璃框」扩到整个客户区，同 Notice、NoteFly）：
// 看得见的只有自己画的——两头全圆的药丸、一张张纸色标签和它们的阴影，没有原来那条亚克力底板。预览卡、打开的便签还是不透明的小窗，
// 圆角、阴影是 DWM 的，不要 DWM 那圈细边框（NoteDeckUi.NoOutline，同 mac 没有描边），整扇淡入淡出、滑一小段走 NoteWindowFade。菜单是 MenuFlyout。
// 动效（R108、PLAN-v71，照 mac NoteDeckView / NoteDeckPill）：药丸在那叠展开时淡掉（0.10 s easeIn）、收回后淡回来（0.12 s easeOut）；
// 标签一张接一张从边外滑出来（每张晚 45 ms，pop）、收回时一起滑回去淡掉，标签斜 3°（打开的那张立正、探出 8，停着 / 拖着的探出 4，glide），
// 拖动排序时别的让位（glide），增删时剩下的滑到新位置、新来的淡入、走掉的淡出（settle）；预览卡整张从边那侧偏 8 滑回、淡入，收起反过来，
// 换到旁边那张标签时滑过去（snap）；打开的便签整张从边缘那侧偏 24、里面从 0.97 放回原大、淡入（glide），关掉淡出 0.10 s；
// 它自己带着一张标签（NoteSheetView 的 TabSide）。系统关了动画效果时都直接出现 / 消失。
// 标签列、药丸的动画在合成器线程上（NoteMotion），窗口不挪；预览卡、打开的便签挪的是窗口本身（最多 24，离屏幕边还有标签列那么宽，不会压到任务栏 / 隔壁屏）。
// 快速记一条的纸条落进药丸（mac 0.11.0 手感 F3）：落点那一道先藏着，落进来时从 0.3 倍弹出来、那排色条顺着长边鼓一下
// （NoteDeckPillWindow.AwaitArrival / Arrive；纸条本身在 NoteFly.cs）。
using System.Numerics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.UI;
using Windows.Win32;

namespace KittyTools;

/// <summary>几扇窗共用的小件。</summary>
internal static partial class NoteDeckUi
{
    public static Color Rgb(int rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static SolidColorBrush Brush(int rgb) => new(Rgb(rgb));

    public static NoteTone Tone(Note note) => NotePaper.Of(note).Tone(Theme.EffectiveTheme == ElementTheme.Dark);

    /// <summary>不拿前台的窗口里读不到这条线程的键盘状态，按键一律看系统的。</summary>
    public static bool KeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    public static Grid Root() => new() { Background = new SolidColorBrush(Colors.Transparent), RequestedTheme = Theme.ElementTheme };

    /// <summary>
    /// 「+N」「+」这类工具钮的 HUD 皮肤（mac hudSkin：永远深色，不染纸色——它们是工具不是便签）：深底白字，停着 / 按着深一档。
    /// 增强对比度时照旧用系统的按钮（HUD 的固定颜色在高对比度主题下不可读）。
    /// </summary>
    public static void HudSkin(Button button)
    {
        if (Theme.IsHighContrast)
        {
            return;
        }

        var fill = new SolidColorBrush(Theme.Shot.HudBackground);
        var text = new SolidColorBrush(Theme.Shot.HudText);
        button.Background = fill;
        button.Foreground = text;
        button.BorderThickness = new Thickness(1);
        button.BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudHover);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Theme.Shot.HudPressed);
        button.Resources["ButtonForegroundPointerOver"] = text;
        button.Resources["ButtonForegroundPressed"] = text;
        button.Resources["ButtonBorderBrushPointerOver"] = button.BorderBrush;
        button.Resources["ButtonBorderBrushPressed"] = button.BorderBrush;
    }

    /// <summary>一段字占多长（正着放的一格按这个字的宽算——中日韩文字是方的；转着放的是这段横排的宽）。</summary>
    public static double Advance(NoteDeckLabel.Run run, double fontSize) => Measure(run.Text, fontSize).Width;

    private static Windows.Foundation.Size Measure(string text, double fontSize)
    {
        var block = new TextBlock { Text = text, FontSize = fontSize, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        block.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return block.DesiredSize;
    }

    /// <summary>
    /// 竖排的标题（列里的标签和打开的便签带着的那张标签共用，mac NoteTabLabel）：正着放的字一字一格，别的整段转 90°（从上往下读），
    /// 排不下截断加「…」（NoteDeckLabel.Fitted）。length 是能排多长；横向居中，竖直方向和外边距由调用方定；不接鼠标。
    /// </summary>
    public static FrameworkElement Label(string title, double length, double fontSize, int ink)
    {
        var runs = NoteDeckLabel.Fitted(title, length, run => Advance(run, fontSize));
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false };
        var brush = Brush(ink);
        foreach (var run in runs)
        {
            var block = new TextBlock
            {
                Text = run.Text,
                FontSize = fontSize,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = brush,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            if (run.IsUpright)
            {
                stack.Children.Add(block);
                continue;
            }

            // 转 90°（从上往下读）：RenderTransform 不转布局，先按横排量好，再按竖着的尺寸占位
            var size = Measure(run.Text, fontSize);
            block.RenderTransform = new RotateTransform { Angle = 90 };
            var holder = new Canvas { Width = size.Height, Height = size.Width, HorizontalAlignment = HorizontalAlignment.Center };
            Canvas.SetLeft(block, size.Height);
            holder.Children.Add(block);
            stack.Children.Add(holder);
        }

        return stack;
    }

    /// <summary>右键药丸、标签列的空白处、「+」（三处同一份）：新建便签（就在这一叠里打开）、全部便签｜设置…。全 App 的右键菜单只有它带符号
    /// （mac edgeItems：和托盘菜单一样，前面是家族色的符号）。</summary>
    public static void ShowEdgeMenu(NoteDeckBay bay, FrameworkElement anchor, Windows.Foundation.Point? at)
    {
        var menu = new MenuFlyout { ShouldConstrainToRootBounds = false };
        Add(menu.Items, NotesWindowRules.NewTitle, bay.Create).Icon = Symbol(FeatureIcons.NotesNew);
        Add(menu.Items, T("全部便签"), NotesWindow.ShowWindow).Icon = Symbol(FeatureIcons.Notes);
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu.Items, T("设置…"), () => ShellRuntime.Instance?.ShowSettingsSubpage("notes", "deck")).Icon =
            new FontIcon { Glyph = Glyphs.Settings, Foreground = new SolidColorBrush(Theme.Family.For("general")) };
        Show(bay, menu, anchor, at);

        // 图标是 24 见方的路径，菜单把它缩到 16
        static PathIcon Symbol(string path) => new()
        {
            Data = KindTile.Geometry(path), Width = 24, Height = 24, Foreground = new SolidColorBrush(Theme.Family.For("notes")),
        };
    }

    /// <summary>右键一张标签：这条的操作，不用先打开它（mac tabItems）：固定、颜色 ›、浮在屏幕上 / 收回边缘｜归档、删除。</summary>
    public static void ShowTabMenu(NoteDeckBay bay, Note note, FrameworkElement anchor, Windows.Foundation.Point? at)
    {
        var store = NoteStore.Instance;
        var id = note.Id;
        var menu = new MenuFlyout { ShouldConstrainToRootBounds = false };
        Add(menu.Items, NotesWindowRules.PinTitle(note), () =>
        {
            store?.SetPinned(id, !note.IsPinned);
            NoteNotices.Announce(anchor, note.IsPinned ? T("已取消固定") : T("已固定"));
        });
        var colors = new MenuFlyoutSubItem { Text = NotesWindowRules.ColorTitle };
        NoteSheetView.FillColors(colors.Items, note, anchor);
        menu.Items.Add(colors);
        Add(menu.Items, NotesWindowRules.FloatTitle(NoteFloats.IsFloating(id)), () =>
        {
            if (id == bay.OpenId)
            {
                bay.FloatOpen(dragging: false);
            }
            else
            {
                NoteFloats.Toggle(id);
            }
        });
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu.Items, NotesWindowRules.ArchiveTitle(note), () =>
        {
            store?.SetArchived(id, true);
            NoteNotices.ShowArchived(id, undoKey: false);
        });
        var delete = Add(menu.Items, NotesWindowRules.DeleteTitle, () =>
        {
            store?.Delete(id);
            NoteNotices.ShowDeleted(id, undoKey: false);
        });
        delete.Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
        Show(bay, menu, anchor, at);
    }

    private static void Show(NoteDeckBay bay, MenuFlyout menu, FrameworkElement anchor, Windows.Foundation.Point? at)
    {
        // 菜单开着时这一列不收（不算没动静、鼠标出了热区也不算走了）；关了算一次动静
        menu.Opened += (_, _) => bay.MenuOpen = true;
        menu.Closed += (_, _) =>
        {
            bay.MenuOpen = false;
            bay.Activity();
        };
        if (at is { } point)
        {
            menu.ShowAt(anchor, new FlyoutShowOptions { Position = point });
        }
        else
        {
            menu.ShowAt(anchor);
        }
    }

    private static MenuFlyoutItem Add(IList<MenuFlyoutItemBase> items, string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        items.Add(item);
        return item;
    }

    /// <summary>
    /// 药丸和标签列的外壳（PLAN-v16 V1）：没有系统边框和标题栏（带边框、内容伸进标题栏的窗口有系统和 WinUI 定的最小宽，
    /// 12 宽的药丸会被撑成一张小卡、三十来宽的标签列会撑到七十、往屏幕外伸）；置顶、不能改大小、不进 Alt+Tab、不抢焦点，
    /// 不要细边框（NoOutline），最小宽高放开（NoteDeckTiny）。返回窗口句柄。
    /// </summary>
    private static IntPtr Shell(Window window)
    {
        window.AppWindow.IsShownInSwitchers = false;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(false, false);
        window.AppWindow.SetPresenter(presenter);
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000000 /* WS_EX_NOACTIVATE */);
        NoOutline(hwnd);
        NoteDeckTiny.Allow(hwnd);
        return hwnd;
    }

    /// <summary>
    /// 透明舞台（药丸、标签列）：在 Shell 上再把窗口底换成全透明的，去掉 DWM 的圆角和阴影，形状、阴影都自己画。做法同 Notice、NoteFly：
    /// 透明处要透出下面，得把「玻璃框」扩到整个客户区；**根元素一直用深色主题**（浅色主题时整块舞台画成白的，NoteFly 量到的），
    /// 真正的主题放在里面的东西上。
    /// </summary>
    public static IntPtr Stage(Window window)
    {
        var hwnd = Shell(window);
        window.SystemBackdrop = new TransparentBackdrop();
        NoteDeckTiny.Allow(hwnd, transparent: true);
        var square = 1; // DWMWCP_DONOTROUND
        DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref square, sizeof(int));
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
        return hwnd;
    }

    /// <summary>窗口只剩 rect 这一块（窗口自己的物理像素），外面点穿、不画；null = 整扇都在。</summary>
    public static void Clip(IntPtr hwnd, RectInt32? rect)
    {
        var region = rect is { } keep ? CreateRectRgn(keep.X, keep.Y, keep.X + keep.Width, keep.Y + keep.Height) : IntPtr.Zero;
        // 成功后区域归系统管，失败（返回 0）时自己删
        if (SetWindowRgn(hwnd, region, true) == 0 && region != IntPtr.Zero)
        {
            DeleteObject(region);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmExtendFrameIntoClientArea")]
    private static partial int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(IntPtr hwnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    /// <summary>
    /// 不要 DWM 在 Windows 11 上给圆角窗口画的那圈 1 像素细边框：深色下是一圈发白的线、四个角最明显（2026-11-12 用户反馈，
    /// mac 的便签没有）。圆角和阴影还在。便签的几扇窗（药丸、标签列、预览卡、打开的便签、浮动便签、快速记一条）都用。
    /// </summary>
    public static void NoOutline(IntPtr hwnd)
    {
        var none = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
        DwmSetWindowAttribute(hwnd, 34 /* DWMWA_BORDER_COLOR */, ref none, sizeof(int));
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

/// <summary>边上的药丸。</summary>
internal sealed class NoteDeckPillWindow : Window
{
    private readonly NoteDeckBay _bay;
    private readonly Grid _root;

    /// <summary>画出来的那颗药丸：HUD 皮肤的深底、两头全圆、一道发丝线（mac Style.HUD.applySkin）。淡入淡出、鼓一下动的是它，窗口不动。</summary>
    private readonly Border _plate;
    private readonly StackPanel _dashes;
    private readonly IntPtr _hwnd;
    private readonly IntPtr _sense;
    private RectInt32 _senseFrame;
    private DispatcherQueueTimer? _fading;
    private DispatcherQueueTimer? _swelling;

    /// <summary>露过面了：第一次出现不做动画（mac 同）。</summary>
    private bool _appeared;
    private bool _shown;
    private bool _hides;
    private bool _dragging;
    private bool _closed;

    // 快速记一条的纸条（mac 0.11.0 手感 F3）：药丸本身摆在哪（物理像素）、几条便签、纸条正往第几道飞（这一道先藏着，中途重画也藏着），
    // 2 秒还没落进来就当来了的兜底（只认最后那一次：连记两条落进同一道时，前一次的兜底不在后一张纸条半路上把它弹出来）
    private RectInt32 _body;
    private int _count;
    private int? _awaited;
    private DispatcherQueueTimer? _arrival;

    public NoteDeckPillWindow(NoteDeckBay bay)
    {
        MemoryProbe.Watch(this);
        _bay = bay;
        Title = T("{0} 便签", Paths.ProductName);
        _hwnd = NoteDeckUi.Stage(this);
        _sense = NoteDeckSense.Create(() =>
        {
            if (!_dragging)
            {
                _bay.PillEntered(NoteDeckUi.KeyDown(0x12 /* VK_MENU */));
            }
        });
        WindowRelease.OnClosed(this, () =>
        {
            _closed = true;
            NoteDeckSense.Destroy(_sense);
        });
        _dashes = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _plate = new Border
        {
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Child = _dashes,
        };
        // 舞台的根一直是深色（NoteDeckUi.Stage）；药丸是 HUD 皮肤，本来就永远深色
        _root = NoteDeckUi.Root();
        _root.RequestedTheme = ElementTheme.Dark;
        _root.Children.Add(_plate);
        AutomationProperties.SetHelpText(_root, T("便签：鼠标靠过来展开，按住 Alt 拖动换位置"));
        _root.PointerEntered += (_, _) =>
        {
            if (!_dragging)
            {
                _bay.PillEntered(NoteDeckUi.KeyDown(0x12 /* VK_MENU */));
            }
        };
        _root.PointerPressed += OnPressed;
        _root.PointerMoved += OnMoved;
        _root.PointerReleased += OnReleased;
        _root.PointerCaptureLost += (_, _) => _dragging = false;
        _root.RightTapped += (_, e) =>
        {
            e.Handled = true;
            NoteDeckUi.ShowEdgeMenu(_bay, _root, e.GetPosition(_root));
        };
        Content = _root;
    }

    /// <summary>窗口比药丸上下各多出来多少（物理像素）：鼓到 1.12 倍时不被窗口裁掉。平时这两截裁成点穿的（NoteDeckUi.Clip）。</summary>
    private static int SwellRoom(RectInt32 body) => (int)Math.Ceiling(body.Height * (NoteDeckLayout.ArrivalSwell - 1) / 2) + 1;

    /// <summary>把窗口摆到药丸那里（上下多出 SwellRoom），药丸画在正中，外面点穿。</summary>
    private void PlaceBody()
    {
        var room = SwellRoom(_body);
        AppWindow.MoveAndResize(new RectInt32(_body.X, _body.Y - room, _body.Width, _body.Height + 2 * room));
        var scale = _root.XamlRoot?.RasterizationScale ?? _bay.Scale;
        _plate.Margin = new Thickness(0, room / scale, 0, room / scale);
        _plate.CornerRadius = new CornerRadius(_body.Width / scale / 2);
        _swelling?.Stop();
        NoteDeckUi.Clip(_hwnd, new RectInt32(0, room, _body.Width, _body.Height));
    }

    /// <summary>摆好（sense：感应范围那块，body：药丸本身，物理像素）、画上每条便签的色块（hides：不显示药丸，只留看不见的感应条）。</summary>
    public void Update(RectInt32 sense, RectInt32 body, IReadOnlyList<int> colors, bool hides)
    {
        _hides = hides;
        _senseFrame = sense;
        _body = body;
        _count = colors.Count;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_root, T("便签，{0} 条", _count));
        PlaceBody();
        ApplyShown(animated: false);
        _dashes.Children.Clear();
        if (hides)
        {
            return;
        }

        var metrics = new NoteDeckMetrics(_bay.Options.Size.Scale());
        _dashes.Spacing = metrics.DashGap;
        var shown = Math.Min(colors.Count, NoteDeckLayout.MaxDashes);
        for (var index = 0; index < shown + (colors.Count > NoteDeckLayout.MaxDashes ? 1 : 0); index++)
        {
            // 深底上用这条便签深色那套的色条（mac NotePaper.brightStrip）；超过的那些合成一道灰的（mac HUD.tertiaryText）
            var fill = index < shown ? NoteDeckUi.Brush(NotePaper.Of(colors[index]).BrightStrip) : new SolidColorBrush(Theme.Shot.HudTertiaryLabel);
            _dashes.Children.Add(new Border
            {
                Width = metrics.DashWidth,
                Height = metrics.DashHeight,
                CornerRadius = new CornerRadius(metrics.DashWidth / 2),
                Background = fill,
                Opacity = index == _awaited ? 0 : 1,
            });
        }
    }

    /// <summary>
    /// 快速记一条的纸条要落进的那一道（mac NoteDeckPill.awaitArrival）：第 index 条便签那道色条在屏幕上的框（物理像素）；
    /// 药丸没露着（不显示药丸、那叠展开着、被全屏程序盖住）时 null。拿到就先把那一道藏起来（让出位置），纸条落进来时 Arrive。
    /// </summary>
    public RectInt32? AwaitArrival(int index)
    {
        if (_closed || _hides || !_shown || !AppWindow.IsVisible || _dashes.Children.Count == 0)
        {
            return null;
        }

        var scale = _bay.Scale;
        var dash = NoteDeckLayout.DashFrame(
            _body.Width / scale, _body.Height / scale, _count, index, new NoteDeckMetrics(_bay.Options.Size.Scale()));
        var slot = Math.Clamp(index, 0, _dashes.Children.Count - 1);
        _dashes.Children[slot].Opacity = 0;
        _awaited = slot;
        if (_arrival is null)
        {
            _arrival = WindowRelease.CreateTimer(this, () =>
            {
                if (_awaited is { } waiting)
                {
                    Arrive(waiting);
                }
            });
            _arrival.Interval = TimeSpan.FromSeconds(2);
            _arrival.IsRepeating = false;
        }

        _arrival.Stop();
        _arrival.Start();
        return new RectInt32(
            _body.X + (int)Math.Round(dash.X * scale), _body.Y + (int)Math.Round(dash.Y * scale),
            Math.Max((int)Math.Round(dash.Width * scale), 1), Math.Max((int)Math.Round(dash.Height * scale), 1));
    }

    /// <summary>纸条落进来（mac NoteDeckPill.arrive）：那一道从 0.3 倍弹出来（pop），药丸顺着长边鼓一下再落回（0.4 s）。
    /// 系统关了动画效果时只露出来。</summary>
    public void Arrive(int index)
    {
        _awaited = null;
        _arrival?.Stop();
        if (_closed || _dashes.Children.Count == 0)
        {
            return;
        }

        var dash = _dashes.Children[Math.Clamp(index, 0, _dashes.Children.Count - 1)];
        dash.Opacity = 1;
        if (Motion.Reduced)
        {
            return;
        }

        var metrics = new NoteDeckMetrics(_bay.Options.Size.Scale());
        NoteMotion.PopFrom(dash, 0.3f, new Vector2((float)metrics.DashWidth / 2, (float)metrics.DashHeight / 2), MotionCurve.Pop);
        // 鼓的这一会儿窗口整扇都在，鼓完再裁回药丸那么大
        NoteDeckUi.Clip(_hwnd, null);
        NoteMotion.Swell(
            _plate, (float)NoteDeckLayout.ArrivalSwell, new Vector2((float)_plate.ActualWidth / 2, (float)_plate.ActualHeight / 2),
            NoteDeckLayout.ArrivalSwellSeconds);
        if (_swelling is null)
        {
            _swelling = WindowRelease.CreateTimer(this, () =>
                NoteDeckUi.Clip(_hwnd, new RectInt32(0, SwellRoom(_body), _body.Width, _body.Height)));
            _swelling.Interval = TimeSpan.FromSeconds(NoteDeckLayout.ArrivalSwellSeconds + 0.05);
            _swelling.IsRepeating = false;
        }

        _swelling.Stop();
        _swelling.Start();
    }

    /// <summary>读屏开着时念一句（快速记一条的纸条落进来之后）：药丸露在屏上，从它这里发的通知读屏念得出来。</summary>
    public void Announce(string text)
    {
        if (!_closed)
        {
            NoteNotices.Announce(_root, text);
        }
    }

    /// <summary>按住 Alt 拖着的时候：只挪（显示 / 收起不动）。</summary>
    public void Move(RectInt32 sense, RectInt32 body)
    {
        _senseFrame = sense;
        _body = body;
        PlaceBody();
        NoteDeckSense.Place(_sense, _senseFrame, _hwnd, _shown);
    }

    /// <summary>露出 / 收起。animated：那叠展开时淡掉、收回后淡回来（mac setBodyShown）；被叫停、被全屏盖住、长截图让开时当场藏。</summary>
    public void SetShown(bool shown, bool animated)
    {
        if (shown == _shown)
        {
            return;
        }

        _shown = shown;
        ApplyShown(animated && _appeared && !Motion.Reduced);
        _appeared |= shown;
    }

    private void ApplyShown(bool animated)
    {
        var visible = _shown && !_hides;
        _fading?.Stop();
        if (visible && !AppWindow.IsVisible)
        {
            // 画上之后再显形：透明舞台头一帧是白的（同 NoteFly）
            NoteMotion.SetOpacity(_plate, animated ? 0 : 1);
            WindowReveal.WhenDrawn(this, () => AppWindow.Show(activateWindow: false), () =>
            {
                if (_shown && !_hides && animated)
                {
                    NoteMotion.FadeTo(_plate, 1, MotionCurves.FadeInSeconds, easeIn: false);
                }
            });
        }
        else if (visible)
        {
            if (animated)
            {
                NoteMotion.FadeTo(_plate, 1, MotionCurves.FadeInSeconds, easeIn: false);
            }
            else
            {
                NoteMotion.SetOpacity(_plate, 1);
            }
        }
        else if (AppWindow.IsVisible)
        {
            if (!animated)
            {
                AppWindow.Hide();
            }
            else
            {
                NoteMotion.FadeTo(_plate, 0, MotionCurves.FadeOutSeconds, easeIn: true);
                if (_fading is null)
                {
                    _fading = WindowRelease.CreateTimer(this, () =>
                    {
                        if (!_shown || _hides)
                        {
                            AppWindow.Hide();
                        }
                    });
                    _fading.Interval = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds);
                    _fading.IsRepeating = false;
                }

                _fading.Start();
            }
        }

        NoteDeckSense.Place(_sense, _senseFrame, _hwnd, _shown);
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (NoteDeckUi.KeyDown(0x12 /* VK_MENU */))
        {
            _dragging = _root.CapturePointer(e.Pointer);
        }
        else
        {
            // 点一下也扇出（读屏、触屏没有「靠过来」）
            _bay.PillEntered(altDown: false);
        }

        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging)
        {
            PInvoke.GetCursorPos(out var cursor);
            NoteDeck.DragPill(_bay, cursor.X, cursor.Y, drops: false);
        }
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        _root.ReleasePointerCapture(e.Pointer);
        PInvoke.GetCursorPos(out var cursor);
        NoteDeck.DragPill(_bay, cursor.X, cursor.Y, drops: true);
    }
}

/// <summary>
/// 扇出的那一列标签（透明舞台，NoteDeckUi.Stage：看得见的只有标签、「+N」「+」和它们的阴影）。
/// 动效（R108，照 mac NoteDeckView；做法见 NoteMotion）：这扇窗摆在终点不动、外缘贴着工作区的边，动的是里面的东西——标签从窗口外缘之外滑进来，看上去就是从屏幕边上出来的。每张标签两层：外层（slot）管出场 / 收回（左右滑、淡入淡出）
/// 和拖动排序时的让位（上下），里层那张纸管探出（打开的 8、停着 / 拖着的 4）和倾斜（3°，打开的那张立正）。
/// 这扇窗比标签宽 ColumnRoom（朝屏幕里面）、上下各多 ColumnBleed，装得下探出来的那一截、斜着的角和阴影；纸朝屏幕边多画出去 TiltBleed，
/// 那一截在窗口外、被裁掉。
/// </summary>
internal sealed class NoteDeckColumnWindow : Window
{
    private readonly NoteDeckBay _bay;
    private readonly Grid _root;
    private readonly List<Tab> _tabs = new();
    private readonly List<FrameworkElement> _buttons = new();
    private readonly IntPtr _hwnd;
    private RectInt32? _clip;
    private DispatcherQueueTimer? _hideTimer;
    private bool _shown;
    private bool _concealing;

    /// <summary>这一次出场从什么时候开始（Environment.TickCount64）：出场途中整列重建时，新建的标签从这一刻算接着走（NoteDeckLayout.RevealAt）。</summary>
    private long _revealedAt;

    /// <summary>被拖的那张跟着手的位移：一个用到底，只改 Y（松手、取消时摘下来）。</summary>
    private readonly TranslateTransform _dragTransform = new();

    // 按着一张标签：哪张、按下时鼠标的纵坐标（物理像素）、拖没拖起来、让位让到第几格
    private Tab? _pressed;
    private int _startY;
    private bool _dragging;
    private int _target;
    private NoteDeckLayout? _layout;
    private double _builtStep;

    /// <summary>标签太多、这一列自己滚的时候的那个（全部展开）；放得下时是 null。</summary>
    private ScrollViewer? _scroller;

    // 上次建的那一列（标签的编号、颜色、标题、排法、哪条边、深浅）：一样就不重建，只更新开着 / 浮着 / 停着这些状态（带动画）——
    // 重建会拆掉正按着的那张标签（拖动排序、按下后才出的预览卡都会让它丢掉指针），打字时标题没变也不白重建
    private string? _drawn;

    /// <summary>一张标签：外层 slot、里层的纸、朝里那条边上的竖条（开着 / 浮着），和它现在让到哪、探出多少、斜多少、鼠标在不在上面。</summary>
    private sealed class Tab(string id, int index, NoteSheetTab slot, Grid paper, Border caster, Border mark)
    {
        public string Id { get; } = id;
        public int Index { get; } = index;
        public NoteSheetTab Slot { get; } = slot;

        /// <summary>探出、倾斜动的那一层：纸和垫在它下面投阴影的那一块。</summary>
        public Grid Paper { get; } = paper;
        public Border Caster { get; } = caster;
        public Border Mark { get; } = mark;
        public double Shift { get; set; }
        public double Reach { get; set; } = double.NaN;
        public double Tilt { get; set; } = double.NaN;
        public bool Hovered { get; set; }
    }

    public NoteDeckColumnWindow(NoteDeckBay bay)
    {
        MemoryProbe.Watch(this);
        _bay = bay;
        Title = T("{0} 便签", Paths.ProductName);
        // 一列标签只有三十来宽：用带边框的外壳（HudFrame）时窗口被撑到七十（以前一百三十六）、往屏幕外伸，居中的标签整列落到屏幕外面
        // （2026-11-08 用户反馈「便签看不到、点不了」）
        _hwnd = NoteDeckUi.Stage(this);
        // 舞台的根一直是深色，标签那一层照 App 的深浅（Rebuild）
        _root = NoteDeckUi.Root();
        _root.RequestedTheme = ElementTheme.Dark;
        _root.RightTapped += (_, e) =>
        {
            if (!e.Handled)
            {
                e.Handled = true;
                NoteDeckUi.ShowEdgeMenu(_bay, _root, e.GetPosition(_root));
            }
        };
        _root.PointerMoved += (_, _) => _bay.Activity();
        // 快捷键叫出来时（PLAN-v26 N5）：这一列拿键盘，↑↓ / Enter / Esc 交给 NoteDeckBay.ColumnKey；丢了前台就不算叫出来的
        _root.IsTabStop = true;
        _root.KeyDown += (_, e) => e.Handled = _bay.ColumnKey(e.Key);
        WindowRelease.OnActivated(this, state =>
        {
            if (state == WindowActivationState.Deactivated)
            {
                _bay.ColumnDeactivated();
            }
        });
        Content = _root;
        // 关掉了（这块屏不放了）：收回动画的计时别再来碰已经关了的窗口
        WindowRelease.OnClosed(this, () => _shown = false);
    }

    /// <summary>拿键盘（N5）：激活这一列、焦点放到根上。</summary>
    public void TakeKeys()
    {
        Activate();
        _root.Focus(FocusState.Programmatic);
    }

    /// <summary>键盘选中的那张（N5）：同鼠标停着的样子（探出来）；null = 都不选。</summary>
    public void MarkKeyed(string? id)
    {
        foreach (var tab in _tabs)
        {
            tab.Hovered = tab.Id == id;
        }

        UpdateStates(animated: true);
    }

    private bool OnRight => _bay.Edge == NoteDeckEdge.Right;

    /// <summary>朝屏幕边的 x 方向（右边缘 +1）。</summary>
    private float Outward => (float)NoteDeckLayout.Outward(_bay.Edge);

    /// <summary>
    /// 摆好、画上这一列。窗口没露着（或者正在收回）时这一下是出场：标签（连「+N」「+」）一张接一张从边外滑进来、淡入（每张晚 45 ms，pop）；
    /// 系统关了动画效果时直接出现。
    /// </summary>
    public void Render(NoteDeckLayout layout, RectInt32 frame)
    {
        _layout = layout;
        var position = AppWindow.Position;
        var size = AppWindow.Size;
        if (position.X != frame.X || position.Y != frame.Y || size.Width != frame.Width || size.Height != frame.Height)
        {
            AppWindow.MoveAndResize(frame);
        }

        var fromHidden = !_shown;
        var revealing = fromHidden || _concealing;
        _hideTimer?.Stop();
        _concealing = false;
        // 出场还没放完（最后一张还没停稳）
        var elapsed = TimeSpan.FromMilliseconds(Math.Clamp(Environment.TickCount64 - _revealedAt, 0, 60_000));
        var entering = !revealing && MotionCurves.Of(MotionCurve.Pop) is { } pop && elapsed < NoteDeckLayout.RevealLength(pop);
        var rebuilt = false;
        var signature = Signature(layout);
        if (signature != _drawn && _pressed is null)
        {
            _drawn = signature;
            Rebuild(layout, slides: !revealing && !entering);
            rebuilt = true;
        }

        UpdateStates(animated: !revealing);
        if (revealing)
        {
            _revealedAt = Environment.TickCount64;
            Reveal(fromHidden, TimeSpan.Zero);
        }
        else if (rebuilt && entering)
        {
            // 出场途中整列重建了（比如新建的便签一打字，标题就变了）：新建的这批从「一直都在」的进度接着走，不从头再来、也不跳到终点
            Reveal(fromHidden: true, elapsed);
        }

        // 先把出场的起点设好再露出来：第一帧就是藏在边外的样子，不闪一下终点。刚重建的这一列直接露面偶尔先白一帧（--overlay-screen-test 量到）：
        // 画上之后再显形，出场从显形那一刻重新放（WindowReveal）
        if (fromHidden)
        {
            _shown = true;
            WindowReveal.WhenDrawn(this, () => AppWindow.Show(activateWindow: false), () =>
            {
                if (_shown && !_concealing)
                {
                    _revealedAt = Environment.TickCount64;
                    Reveal(fromHidden: true, TimeSpan.Zero);
                }
            });
        }
    }

    /// <summary>收起。animated：标签一起淡出、滑回边外（fadeOut 0.10 s，easeIn），0.14 s 后窗口收走（同 mac）；
    /// 被叫停、被全屏盖住、系统关了动画效果时当场收走。</summary>
    public void Conceal(bool animated)
    {
        if (!_shown)
        {
            return;
        }

        if (!animated || Motion.Reduced)
        {
            HideNow();
            return;
        }

        if (_concealing)
        {
            return;
        }

        _concealing = true;
        var away = new Vector3(Outward * (float)(_layout?.RevealDistance ?? 54), 0, 0);
        foreach (var element in Animated())
        {
            NoteMotion.TranslateOut(element, away, MotionCurves.FadeOutSeconds);
            NoteMotion.FadeTo(element, 0, MotionCurves.FadeOutSeconds, easeIn: true);
        }

        if (_hideTimer is null)
        {
            _hideTimer = WindowRelease.CreateTimer(this, HideNow);
            _hideTimer.IsRepeating = false;
        }

        _hideTimer.Interval = NoteDeckState.HideDuration;
        _hideTimer.Start();
    }

    /// <summary>正在收回的话当场收走（叫停时：截图的冻结帧里不留半截，同 mac）。</summary>
    public void FinishConceal()
    {
        if (_concealing)
        {
            HideNow();
        }
    }

    private void HideNow()
    {
        _hideTimer?.Stop();
        _concealing = false;
        if (!_shown)
        {
            return;
        }

        _shown = false;
        AppWindow.Hide();
        // 收起时鼠标多半在别处、离开的事件不一定来：停着的都算走了，下次出场从不探出开始
        foreach (var tab in _tabs)
        {
            tab.Hovered = false;
        }

        CancelPress();
        UpdateStates(animated: false);
    }

    /// <summary>
    /// 按着一张标签时这一列被收走了（「丢了指针」不一定来，R108 审查）：当没拖——放开指针、被拖的和让过位的都直接回原位（窗口已经收了，不放动画），
    /// 拖着的话告诉那叠拖完了。不清的话 _pressed 一直不为空，这一列再也不重建。
    /// </summary>
    private void CancelPress()
    {
        if (_pressed is not { } tab)
        {
            return;
        }

        var dragged = _dragging;
        _pressed = null;
        _dragging = false;
        tab.Slot.ReleasePointerCaptures();
        tab.Slot.RenderTransform = null;
        _dragTransform.Y = 0;
        Canvas.SetZIndex(tab.Slot, tab.Index);
        foreach (var other in _tabs.Where(other => other.Shift != 0))
        {
            other.Shift = 0;
            NoteMotion.SetTranslation(other.Slot, Vector3.Zero);
        }

        _target = -1;
        if (dragged)
        {
            _bay.Send(NoteDeckEvent.DragEnded);
        }
    }

    /// <summary>出场要动的：标签的外层、「+N」、「+」，从上到下。</summary>
    private IEnumerable<FrameworkElement> Animated() => _tabs.Select(tab => (FrameworkElement)tab.Slot).Concat(_buttons);

    /// <summary>
    /// 出场。fromHidden：先摆到出场进行到 elapsed 时该在的样子（elapsed 是 0 = 全在边外、透明），再走到位；不是的话（收回到一半又靠过来）
    /// 从现在画在的地方接着走。每张晚 45 ms（RevealDelay，第 7 张封顶），pop；系统关了动画效果时直接到位。
    /// </summary>
    private void Reveal(bool fromHidden, TimeSpan elapsed)
    {
        var index = 0;
        var away = Outward * (float)(_layout?.RevealDistance ?? 54);
        var spring = MotionCurves.Effective(MotionCurve.Pop, Motion.Reduced);
        foreach (var element in Animated())
        {
            if (spring is not { } pop)
            {
                NoteMotion.SetTranslation(element, Vector3.Zero);
                NoteMotion.SetOpacity(element, 1);
                continue;
            }

            var (wait, distance, opacity) = NoteDeckLayout.RevealAt(index++, fromHidden ? elapsed : TimeSpan.Zero, pop);
            if (fromHidden)
            {
                NoteMotion.SetTranslation(element, new Vector3(away * (float)distance, 0, 0));
                NoteMotion.SetOpacity(element, (float)opacity);
            }

            NoteMotion.TranslateTo(element, Vector3.Zero, MotionCurve.Pop, wait);
            NoteMotion.FadeAlong(element, 1, MotionCurve.Pop, delay: wait);
        }
    }

    /// <summary>每张标签现在的样子：开着的立正、探出 8、带竖条；浮着的带竖条、不探出；停着 / 拖着的探出 4；别的斜 3°。</summary>
    private void UpdateStates(bool animated)
    {
        if (_layout is not { } layout)
        {
            return;
        }

        ClipToTabs(layout);
        var pivot = new Vector2((float)layout.TabSlot(_bay.Edge).Pivot, (float)(layout.ItemHeight / 2));
        var book = NoteStore.Instance?.Book;
        foreach (var tab in _tabs)
        {
            var open = tab.Id == _bay.OpenId;
            var floating = NoteFloats.IsFloating(tab.Id);
            var lifted = _dragging && ReferenceEquals(_pressed, tab);
            tab.Mark.Visibility = open || floating ? Visibility.Visible : Visibility.Collapsed;
            if (book?.Find(tab.Id) is { } note)
            {
                // 读法同 mac：标题，已固定，浮在屏幕上，颜色名，任务进度（打开着的另说一句）
                AutomationProperties.SetName(tab.Slot, Spoken(note, book.SummaryOf(note), open, floating));
            }

            // 拿起来的那张阴影深一档（mac 0.30 / r10 / y4，平时 0.18 / r5 / y1）
            tab.Caster.Translation = new Vector3(0, 0, lifted ? 20 : 8);
            // 开着一条时鼠标划过别的标签不探出来（mac hover 只在扇开时算）
            var reach = NoteDeckLayout.Reach(open, (tab.Hovered && _bay.State.Phase == NoteDeckPhase.Fanned) || lifted);
            if (reach != tab.Reach)
            {
                var target = new Vector3(-Outward * (float)reach, 0, 0);
                if (animated && !double.IsNaN(tab.Reach))
                {
                    NoteMotion.TranslateTo(tab.Paper, target, MotionCurve.Glide);
                }
                else
                {
                    NoteMotion.SetTranslation(tab.Paper, target);
                }

                tab.Reach = reach;
            }

            var tilt = NoteDeckLayout.Tilt(_bay.Edge, !open);
            if (tilt != tab.Tilt)
            {
                NoteMotion.RotateTo(tab.Paper, (float)tilt, pivot, MotionCurve.Glide, animated && !double.IsNaN(tab.Tilt));
                tab.Tilt = tilt;
            }
        }
    }

    /// <summary>
    /// 标签外面透明的地方裁成点穿的（NoteDeckUi.Clip；整块接鼠标的话「一直展开」时屏幕边上这一条永远点不到下面的程序，滚动条常在那里）。
    /// 停着、拖着一张时不裁：探出来那张的阴影不被切掉，这时鼠标本来就在标签上。
    /// </summary>
    private void ClipToTabs(NoteDeckLayout layout)
    {
        var size = AppWindow.Size;
        RectInt32 clip = new(0, 0, size.Width, size.Height);
        if (!_dragging && !_tabs.Any(tab => tab.Hovered))
        {
            var rect = layout.ColumnClip(_bay.Edge);
            var left = (int)Math.Floor(rect.X * _bay.Scale);
            var top = (int)Math.Floor(rect.Y * _bay.Scale);
            // 贴屏幕边的那一侧留到窗口外缘（物理像素取整差的那一点也算进来）
            var right = OnRight ? size.Width : (int)Math.Ceiling((rect.X + rect.Width) * _bay.Scale);
            clip = new RectInt32(left, top, right - left, (int)Math.Ceiling(rect.Height * _bay.Scale));
        }

        if (_clip is { } last && last.Equals(clip))
        {
            return;
        }

        _clip = clip;
        NoteDeckUi.Clip(_hwnd, clip);
    }

    private static string Spoken(Note note, NoteBook.Summary summary, bool open, bool floating)
        => string.Join(SelectionAnnouncement.Comma, new[]
        {
            floating ? T("{0}（浮在屏幕上）", summary.Title) : open ? T("{0}（打开着）", summary.Title) : summary.Title,
            note.IsPinned ? T("已固定") : string.Empty,
            T(NotePaper.Of(note).Name),
            summary.Progress is { } progress ? Note.ProgressSpoken(progress) : string.Empty,
        }.Where(part => part.Length > 0));

    /// <summary>一段字占多长（正着放的一格按这个字的宽算——中日韩文字是方的；转着放的是这段横排的宽）。</summary>
    public static double Advance(NoteDeckLabel.Run run, double fontSize) => NoteDeckUi.Advance(run, fontSize);

    /// <summary>
    /// 重建这一列。slides：这一列露着时换了顺序 / 增删——还在的标签从它原来画在的地方（连让位、拖着的那一截）滑到新格子（settle，同 mac「增删、
    /// 换了顺序后剩下的滑到新位置」）；拖动排序松手后让过位的那几张已经在新格子上，只有被拖的那张从松手的地方落进去。
    /// </summary>
    private void Rebuild(NoteDeckLayout layout, bool slides)
    {
        var last = slides ? _tabs.ToDictionary(tab => tab.Id, tab => tab.Index * _builtStep + tab.Shift) : null;
        var before = _tabs.ToList();
        _tabs.Clear();
        _buttons.Clear();
        _root.Children.Clear();
        _builtStep = layout.Step;
        var right = OnRight;
        var slot = layout.TabSlot(_bay.Edge);
        var column = new StackPanel
        {
            Width = layout.ColumnWidth,
            HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Margin = new Thickness(0, NoteDeckLayout.ColumnBleed, 0, 0),
            RequestedTheme = Theme.ElementTheme,
        };
        var notes = _bay.Tabs;
        // 念的是一共几条，不是露出来几张（mac model.notes.count）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(column, T("便签，{0} 条", notes.Count + layout.Hidden));
        var host = new Canvas { Width = layout.ColumnWidth, Height = layout.StackHeight };
        for (var index = 0; index < notes.Count; index++)
        {
            var tab = MakeTab(notes[index], index, layout, slot);
            // 外层比纸宽出探出的那 8（接点击：探出来的那一截也点得到，R108 审查）
            Canvas.SetLeft(tab.Slot, right ? slot.Left - NoteDeckLayout.OpenReach : slot.Left);
            Canvas.SetTop(tab.Slot, index * layout.Step);
            Canvas.SetZIndex(tab.Slot, index);
            host.Children.Add(tab.Slot);
            _tabs.Add(tab);
            if (last is null)
            {
                continue;
            }

            if (!last.TryGetValue(tab.Id, out var was))
            {
                // 新来的淡入（mac ForEach 的增删，跟着 settle）；「+N」展开成几百张时只淡前面看得见的那些
                if (index < 24)
                {
                    NoteMotion.SetOpacity(tab.Slot, 0);
                    NoteMotion.FadeAlong(tab.Slot, 1, MotionCurve.Settle);
                }
            }
            else if (Math.Abs(was - index * layout.Step) > 0.5)
            {
                NoteMotion.SetTranslation(tab.Slot, new Vector3(0, (float)(was - index * layout.Step), 0));
                NoteMotion.TranslateTo(tab.Slot, Vector3.Zero, MotionCurve.Settle);
            }
        }

        if (last is not null && NoteMotion.Animates(MotionCurve.Settle))
        {
            FadeOutGone(before.Where(old => _tabs.All(tab => tab.Id != old.Id)).Take(24).ToList(), last, host);
        }

        // 露着时重建（删一条、改了顺序）：滚到哪还在哪，不跳回最上面
        var offset = slides ? _scroller?.VerticalOffset ?? 0 : 0;
        _scroller = null;
        if (layout.Viewport is { } viewport)
        {
            var scroller = new ScrollViewer
            {
                Width = layout.ColumnWidth,
                Height = viewport,
                Content = host,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            if (offset > 0)
            {
                scroller.Loaded += (_, _) => scroller.ChangeView(null, offset, null, disableAnimation: true);
            }

            column.Children.Add(scroller);
            _scroller = scroller;
        }
        else
        {
            column.Children.Add(host);
        }

        var metrics = layout.Metrics;
        var edgeSide = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        if (layout.Hidden > 0)
        {
            // 「+N」：HUD 皮肤、朝里的两个角是 control 圆角，11 半粗的数字（mac）
            var control = Theme.Corner("Kitty.Corner.Control").TopLeft;
            var more = new Button
            {
                Content = $"+{layout.Hidden}",
                Width = layout.TabWidth,
                Height = metrics.MoreHeight,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                FontSize = metrics.MoreFontSize,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                CornerRadius = right ? new CornerRadius(control, 0, 0, control) : new CornerRadius(0, control, control, 0),
                HorizontalAlignment = edgeSide,
                Margin = new Thickness(0, metrics.MoreGap, 0, 0),
            };
            NoteDeckUi.HudSkin(more);
            AutomationProperties.SetName(more, T("还有 {0} 条，全部展开", layout.Hidden));
            more.Click += (_, _) =>
            {
                _bay.Activity();
                _bay.Send(NoteDeckEvent.ShowAll);
            };
            column.Children.Add(more);
            _buttons.Add(more);
        }

        // 「+」在标签那一截里居中（不算朝里多出来的 ColumnRoom）
        var inset = (layout.TabWidth - metrics.PlusSize) / 2;
        // 「+」：26 的圆、HUD 皮肤、12 半粗的加号（跟着大小档缩放，mac metrics.fontSize）
        var plus = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Add, FontSize = metrics.FontSize, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
            Width = metrics.PlusSize,
            Height = metrics.PlusSize,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(metrics.PlusSize / 2),
            HorizontalAlignment = edgeSide,
            Margin = new Thickness(right ? 0 : inset, metrics.PlusGap, right ? inset : 0, 0),
        };
        NoteDeckUi.HudSkin(plus);
        AutomationProperties.SetName(plus, NotesWindowRules.NewTitle);
        ToolTipService.SetToolTip(plus, NotesWindowRules.NewTitle);
        plus.Click += (_, _) => _bay.Create();
        plus.RightTapped += (_, e) =>
        {
            e.Handled = true;
            NoteDeckUi.ShowEdgeMenu(_bay, plus, null);
        };
        column.Children.Add(plus);
        _buttons.Add(plus);
        _root.Children.Add(column);
    }

    /// <summary>走掉的那几张（删了、归档了、收进「+N」）留在原来的地方、垫在最下面淡掉（settle），淡完拿走。</summary>
    private void FadeOutGone(List<Tab> gone, Dictionary<string, double> last, Canvas host)
    {
        if (gone.Count == 0)
        {
            return;
        }

        foreach (var tab in gone)
        {
            (tab.Slot.Parent as Panel)?.Children.Remove(tab.Slot);
            tab.Slot.IsHitTestVisible = false;
            Canvas.SetTop(tab.Slot, last[tab.Id]);
            Canvas.SetZIndex(tab.Slot, -1);
            NoteMotion.SetTranslation(tab.Slot, Vector3.Zero);
            host.Children.Add(tab.Slot);
            NoteMotion.FadeAlong(tab.Slot, 0, MotionCurve.Settle);
        }

        OneShotTimer.Run(DispatcherQueue, MotionCurves.Of(MotionCurve.Settle)!.Value.Settle, () =>
        {
            foreach (var tab in gone)
            {
                host.Children.Remove(tab.Slot);
            }
        });
    }

    private string Signature(NoteDeckLayout layout)
    {
        var builder = new System.Text.StringBuilder();
        builder.Append(layout.Count).Append('|').Append(layout.Hidden).Append('|').Append(layout.Step).Append('|').Append(layout.ItemHeight)
            .Append('|').Append(layout.Viewport).Append('|').Append(layout.Style).Append('|').Append(_bay.Edge).Append('|')
            .Append(layout.TabWidth).Append('|').Append(Theme.EffectiveTheme).Append('|').Append(Theme.IsHighContrast);
        var book = NoteStore.Instance?.Book;
        foreach (var note in _bay.Tabs)
        {
            builder.Append('\n').Append(note.Id).Append(',').Append(note.Color).Append(',').Append(note.IsPinned).Append(',')
                .Append(book?.SummaryOf(note).Title ?? note.DisplayTitle);
        }

        return builder.ToString();
    }

    private Tab MakeTab(Note note, int index, NoteDeckLayout layout, (double Left, double Width, double Pivot, double Label) slot)
    {
        var tone = NoteDeckUi.Tone(note);
        var right = OnRight;
        var title = NoteStore.Instance?.Book.SummaryOf(note).Title ?? note.DisplayTitle;
        // 朝屏幕里面的两个角圆、贴边的方：带标题的是卡片圆角（mac card），只有色块的是 control 圆角（mac）
        var radius = Theme.Corner(layout.Style == NoteDeckTabStyle.Chips ? "Kitty.Corner.Control" : "Kitty.Corner.Card").TopLeft;
        var inward = right ? new CornerRadius(radius, 0, 0, radius) : new CornerRadius(0, radius, radius, 0);
        var face = new Grid();
        // 标题、固定的小点排在不算多画那一截的标签宽里
        var area = new Grid
        {
            Width = layout.TabWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(slot.Label, 0, 0, 0),
            IsHitTestVisible = false,
        };
        face.Children.Add(area);
        if (layout.Style == NoteDeckTabStyle.Tabs)
        {
            var label = NoteDeckUi.Label(title, layout.LabelHeight - layout.Metrics.LabelInset, layout.Metrics.FontSize, tone.Ink);
            label.VerticalAlignment = VerticalAlignment.Top;
            label.Margin = new Thickness(0, layout.Metrics.LabelInset / 2, 0, 0);
            area.Children.Add(label);
        }

        if (note.IsPinned)
        {
            // 固定的：贴边那一侧的上角一个 5 的色条色小点（同 mac，不跟大小档缩放）
            area.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = NoteDeckUi.Brush(tone.Strip),
                HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(5),
            });
        }

        // 开着 / 浮着的：朝里那条边上一道 3 宽的色条色竖条（不用强调色；同 mac）
        var chips = layout.Style == NoteDeckTabStyle.Chips;
        var mark = new Border
        {
            Width = 3,
            Height = Math.Max(layout.LabelHeight - 12, 6),
            CornerRadius = new CornerRadius(1.5),
            Background = NoteDeckUi.Brush(tone.Strip),
            HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = chips ? VerticalAlignment.Center : VerticalAlignment.Top,
            Margin = new Thickness(right ? 3 : 0, chips ? 0 : 6, right ? 0 : 3, 0),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        face.Children.Add(mark);
        // 描边（同 mac）：带标题的描一道墨 14% 的发丝线（高对比度 45%），只有色块的描 1.5 的色条色（只有底的话浅纸在浅色桌面上看不见）
        var paperColor = NotePaper.Of(note);
        var rule = paperColor.Rule(Theme.EffectiveTheme == ElementTheme.Dark, Theme.IsHighContrast);
        var side = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        // 阴影（mac black 0.18 / r5 / y1，「一张压一张」读得出来的那点层次）：垫一块和纸一样的底投下去（ThemeShadow 只能挂在不做合成动画的元素上，
        // 所以不挂在 body 上）。「+N」展开成一长列时不投（几百块阴影太重），靠描边读
        var caster = new Border
        {
            Width = slot.Width,
            Height = layout.ItemHeight,
            Background = NoteDeckUi.Brush(tone.Paper),
            CornerRadius = inward,
            HorizontalAlignment = side,
            Translation = new Vector3(0, 0, 8),
            TranslationTransition = new Vector3Transition { Duration = MotionCurves.Of(MotionCurve.Glide)!.Value.Settle },
            Shadow = layout.Count <= 2 * NoteDeckLayout.FanLimit ? new ThemeShadow() : null,
            IsHitTestVisible = false,
        };
        var sheet = new Border
        {
            Width = slot.Width,
            Height = layout.ItemHeight,
            Background = NoteDeckUi.Brush(tone.Paper),
            BorderBrush = NoteDeckUi.Brush(chips ? tone.Strip : NotePaper.Mix(rule.Rgb, tone.Paper, rule.Opacity)),
            BorderThickness = new Thickness(chips ? 1.5 : 1),
            CornerRadius = inward,
            Child = face,
            HorizontalAlignment = side,
        };
        var paper = new Grid { Width = slot.Width, Height = layout.ItemHeight, HorizontalAlignment = side, Children = { caster, sheet } };
        // 外层（slot）比纸宽出探出的那 8、垫一层透明的底：探出是 Composition 的位移，点击区不跟着走，探出来的那一截靠它接住点击和悬停。
        // 读屏把它当一颗按钮，「调用」= 点一下（mac .isButton + accessibilityAction）
        var holder = new NoteSheetTab
        {
            Width = slot.Width + NoteDeckLayout.OpenReach,
            Height = layout.ItemHeight,
            Background = new SolidColorBrush(Colors.Transparent),
            Children = { paper },
            Invoked = () => _bay.TapTab(note.Id),
        };
        var tab = new Tab(note.Id, index, holder, paper, caster, mark);
        Wire(tab);
        return tab;
    }

    /// <summary>点击、悬停、拖动、右键都挂在外层（slot）上：它比纸宽出朝里的 8，探出来的那一截也接得住。</summary>
    private void Wire(Tab tab)
    {
        var hit = tab.Slot;
        var id = tab.Id;
        hit.PointerEntered += (_, _) =>
        {
            tab.Hovered = true;
            if (!_dragging)
            {
                UpdateStates(animated: true);
            }

            _bay.Hover(id, true);
        };
        hit.PointerExited += (_, _) =>
        {
            tab.Hovered = false;
            if (!_dragging)
            {
                UpdateStates(animated: true);
            }

            _bay.Hover(id, false);
        };
        hit.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(hit).Properties.IsLeftButtonPressed)
            {
                return;
            }

            PInvoke.GetCursorPos(out var cursor);
            _pressed = tab;
            _startY = cursor.Y;
            _dragging = false;
            _target = tab.Index;
            hit.CapturePointer(e.Pointer);
            e.Handled = true;
        };
        hit.PointerMoved += (_, _) => Dragged(tab);
        hit.PointerReleased += (_, e) =>
        {
            if (!ReferenceEquals(_pressed, tab))
            {
                return;
            }

            // 先把按着的状态清掉再放开指针：放开时同步来的「丢了指针」就不再当成取消
            var dragged = _dragging;
            var offset = Clamped(tab);
            _pressed = null;
            _dragging = false;
            hit.ReleasePointerCapture(e.Pointer);
            e.Handled = true;
            if (dragged && _layout is { } current)
            {
                var target = NoteDeckLayout.DragTarget(tab.Index, offset, current.Step, current.Count);
                Drop(tab, offset);
                // 换了格子：仓库改顺序 → 同步来的 Render 重建这一列，被拖的那张从松手的地方落进新格子
                _bay.DragEnded(id, tab.Index, target);
            }
            else if (Math.Abs(Offset()) <= NoteDeckLayout.DragSlop)
            {
                // 按着挪开了才松手的不算点（mac dragEnded）：开着一条便签时标签排不了序，挪开松手不该把它换掉、收回去
                _bay.TapTab(id);
            }
        };
        hit.PointerCaptureLost += (_, _) =>
        {
            if (!ReferenceEquals(_pressed, tab))
            {
                return;
            }

            var dragged = _dragging;
            var offset = Clamped(tab);
            _pressed = null;
            _dragging = false;
            if (dragged)
            {
                // 被系统取消了（别的窗口抢了指针）：当没拖，都滑回原位
                Drop(tab, offset);
                Settle();
                _bay.Send(NoteDeckEvent.DragEnded);
            }
        };
        hit.RightTapped += (_, e) =>
        {
            e.Handled = true;
            if (NoteStore.Instance?.Book.Find(id) is { IsActive: true } current)
            {
                NoteDeckUi.ShowTabMenu(_bay, current, hit, e.GetPosition(hit));
            }
        };
    }

    /// <summary>按着挪：过了 DragSlop 才算拖动排序；被拖的跟着手（不做动画，夹在这一列里），别的让一格（glide）。</summary>
    private void Dragged(Tab tab)
    {
        if (!ReferenceEquals(_pressed, tab) || _layout is not { } layout)
        {
            return;
        }

        _bay.Activity();
        var offset = Offset();
        if (!_dragging && Math.Abs(offset) > NoteDeckLayout.DragSlop && _bay.State.Phase == NoteDeckPhase.Fanned)
        {
            _dragging = true;
            _bay.DragBegan();
            UpdateStates(animated: true);
        }

        if (!_dragging)
        {
            return;
        }

        if (!ReferenceEquals(tab.Slot.RenderTransform, _dragTransform))
        {
            tab.Slot.RenderTransform = _dragTransform;
        }

        _dragTransform.Y = Clamped(tab);
        Canvas.SetZIndex(tab.Slot, 10_000);
        var target = NoteDeckLayout.DragTarget(tab.Index, offset, layout.Step, layout.Count);
        if (target == _target)
        {
            return;
        }

        _target = target;
        foreach (var other in _tabs.Where(other => !ReferenceEquals(other, tab)))
        {
            var shift = NoteDeckLayout.Shift(other.Index, tab.Index, target, layout.Step);
            if (shift != other.Shift)
            {
                other.Shift = shift;
                NoteMotion.TranslateTo(other.Slot, new Vector3(0, (float)shift, 0), MotionCurve.Glide);
            }
        }
    }

    /// <summary>松手（或被取消）：跟着手的那一截换成 Composition 的位移、记成它现在画在的地方（下面重建时从这里落进新格子；没换格子就由 Settle 滑回去）。</summary>
    private void Drop(Tab tab, double offset)
    {
        tab.Slot.RenderTransform = null;
        _dragTransform.Y = 0;
        Canvas.SetZIndex(tab.Slot, tab.Index);
        NoteMotion.SetTranslation(tab.Slot, new Vector3(0, (float)offset, 0));
        tab.Shift = offset;
        if (_layout is { } layout && NoteDeckLayout.DragTarget(tab.Index, offset, layout.Step, layout.Count) == tab.Index)
        {
            Settle();
        }
    }

    /// <summary>让过位的、被拖的都滑回自己的格子（没换格子：glide，同让位那条；换了格子的在 Rebuild 里走 settle）。</summary>
    private void Settle()
    {
        foreach (var tab in _tabs.Where(tab => tab.Shift != 0))
        {
            tab.Shift = 0;
            NoteMotion.TranslateTo(tab.Slot, Vector3.Zero, MotionCurve.Glide);
        }

        _target = -1;
    }

    /// <summary>按下之后鼠标往下挪了多少（这块屏的 DIP）。</summary>
    private double Offset()
    {
        PInvoke.GetCursorPos(out var cursor);
        return (cursor.Y - _startY) / _bay.Scale;
    }

    /// <summary>被拖的那张跟着手挪多少：夹在这一列里，不拖出窗口。</summary>
    private double Clamped(Tab tab)
    {
        if (_layout is not { } layout)
        {
            return 0;
        }

        var lowest = (layout.Count - 1 - tab.Index) * layout.Step;
        return Math.Clamp(Offset(), -tab.Index * layout.Step, Math.Max(lowest, 0));
    }
}

/// <summary>标签旁边的预览卡。</summary>
internal sealed class NoteDeckPreviewWindow : Window
{
    private readonly NoteDeckBay _bay;
    private readonly Border _paper;
    private readonly StackPanel _content;
    private readonly TextBlock _title;
    private readonly TextBlock _body;
    private readonly StackPanel _meta;
    private readonly NoteWindowFade _fade;
    private RectInt32 _placed;
    private string? _id;
    private bool _shown;

    public NoteDeckPreviewWindow(NoteDeckBay bay)
    {
        MemoryProbe.Watch(this);
        _bay = bay;
        _fade = new NoteWindowFade(this);
        Title = T("{0} 便签", Paths.ProductName);
        HudFrame.Apply(this);
        NoteDeckUi.NoOutline(WinRT.Interop.WindowNative.GetWindowHandle(this));
        // mac 预览卡：左右 10 上下 8；标题 body 半粗墨色（右边有任务的写进度、固定的带 10 的实心图钉，次要的墨），下面摘要 caption、
        // 次要的墨、最多 4 行；纸的描边墨 14%
        _title = new TextBlock
        {
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 1,
        };
        _meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, 1, 0, 0) };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(_title);
        Grid.SetColumn(_meta, 1);
        head.Children.Add(_meta);
        _body = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 4 };
        _content = new StackPanel { Spacing = 4, Children = { head, _body } };
        _paper = new Border { Padding = new Thickness(10, 8, 10, 8), BorderThickness = new Thickness(1), Child = _content };
        var root = NoteDeckUi.Root();
        root.Children.Add(_paper);
        root.PointerEntered += (_, _) => _bay.HoverPreview(true);
        root.PointerExited += (_, _) => _bay.HoverPreview(false);
        root.Tapped += (_, _) =>
        {
            if (_id is { } id)
            {
                _bay.TapTab(id);
            }
        };
        Content = root;
    }

    public void Show(Note note, RectInt32 frame)
    {
        _id = note.Id;
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var paper = NotePaper.Of(note);
        var tone = paper.Tone(dark);
        _paper.Background = NoteDeckUi.Brush(tone.Paper);
        _paper.BorderBrush = NoteDeckUi.Brush(NotePaper.Mix(tone.Ink, tone.Paper, paper.Rule(dark, Theme.IsHighContrast).Opacity));
        var ink = NoteDeckUi.Brush(tone.Ink);
        var secondary = NoteDeckUi.Brush(NotePaper.Mix(tone.Ink, tone.Paper, NotePaper.SecondaryOpacity));
        var summary = NoteStore.Instance?.Book.SummaryOf(note);
        var preview = summary?.Preview ?? note.Preview;
        _title.Text = summary?.Title ?? note.DisplayTitle;
        _title.Foreground = ink;
        // 只有一行字的便签（没自己起标题、第一行之后没有别的）：只写标题、让它折到三行；自己起了标题、没有正文的和空便签写「没有更多内容」（墨 35%）
        var titleOnly = preview.Length == 0 && NoteText.TrimSpacesAndNewlines(note.Title).Length == 0 && _title.Text != Note.Untitled;
        _title.MaxLines = titleOnly ? 3 : 1;
        _body.Visibility = titleOnly ? Visibility.Collapsed : Visibility.Visible;
        _body.Text = preview.Length > 0 ? preview : T("没有更多内容");
        _body.Foreground = preview.Length > 0 ? secondary : NoteDeckUi.Brush(NotePaper.Mix(tone.Ink, tone.Paper, 0.35));
        _meta.Children.Clear();
        if (summary?.Progress is { } progress)
        {
            _meta.Children.Add(NotesWindow.Progress(progress, secondary));
        }

        if (note.IsPinned)
        {
            _meta.Children.Add(new FontIcon { Glyph = Glyphs.Pinned, FontSize = 10, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
        }

        AutomationProperties.SetName(_paper, _title.Text);
        // 卡片贴着内容高（mac）：PreviewFrame 的高只用来不出面板，短的便签底下不留一大块空纸
        _paper.Measure(new Windows.Foundation.Size(NoteDeckLayout.PreviewWidth, double.PositiveInfinity));
        if (_paper.DesiredSize.Height > 0)
        {
            frame.Height = Math.Max((int)Math.Ceiling(_paper.DesiredSize.Height * frame.Width / NoteDeckLayout.PreviewWidth), 1);
        }

        // 排出来的是客户区的大小，系统的边另外加：不加的话纸窄一圈、矮一截，第二行摘要只剩上半截
        var placed = HudFrame.WithFrame(this, frame);
        if (_shown && placed.Equals(_placed))
        {
            return;
        }

        _placed = placed;
        var rest = new PointInt32(placed.X, placed.Y);
        var spring = MotionCurves.Effective(MotionCurve.Snap, Motion.Reduced);
        if (_shown && spring is { } glide)
        {
            // 换到旁边那张标签：同一张卡滑过去，字当场换（mac：同一个视图，.animation(snap, value: preview)）
            AppWindow.Resize(new SizeInt32(placed.Width, placed.Height));
            _fade.SlideTo(rest, glide);
            return;
        }

        if (_shown || spring is not { } snap)
        {
            _fade.Reset();
            AppWindow.MoveAndResize(placed);
            if (!_shown)
            {
                _shown = true;
                AppWindow.Show(activateWindow: false);
            }

            return;
        }

        // 出来：整张从边那侧偏 8 滑回、淡入（snap）。正往回收的从眼下的样子接着走
        _shown = true;
        if (!AppWindow.IsVisible)
        {
            _fade.Conceal();
            AppWindow.MoveAndResize(placed);
            AppWindow.Show(activateWindow: false);
        }
        else
        {
            AppWindow.Resize(new SizeInt32(placed.Width, placed.Height));
            _fade.SlideTo(rest, snap);
            return;
        }

        _fade.Enter(rest, Aside, snap);
    }

    /// <summary>进出场往边那侧偏多少（物理像素，mac 8）。</summary>
    private int Aside => (int)Math.Round(NoteDeckLayout.Outward(_bay.Edge) * 8 * _bay.Scale);

    /// <summary>收起：淡掉、往边那侧滑 8（snap，同进场反过来）；animated 是 false（被叫停、被全屏盖住、长截图让开）时当场收走。</summary>
    public void Hide(bool animated = true)
    {
        if (_shown && animated && MotionCurves.Effective(MotionCurve.Snap, Motion.Reduced) is { } snap)
        {
            _shown = false;
            _fade.Leave(Aside, snap, 0, () => AppWindow.Hide());
            return;
        }

        if (_shown || (!animated && _fade.IsLeaving))
        {
            _shown = false;
            _fade.Reset();
            AppWindow.Hide();
        }
    }
}

/// <summary>从边缘打开的那条便签。</summary>
internal sealed partial class NoteDeckSheetWindow : Window
{
    private readonly NoteDeckBay _bay;
    private readonly Grid _root;
    private readonly IntPtr _hwnd;
    private readonly NoteWindowFade _fade;
    private RectInt32 _frame;
    private string? _id;
    private bool _closing;
    private DispatcherQueueTimer? _grip;
    private PointD _gripStart;
    private bool _gripFromTab;

    public NoteDeckSheetWindow(NoteDeckBay bay)
    {
        MemoryProbe.Watch(this);
        _bay = bay;
        Title = T("{0} 便签", Paths.ProductName);
        ExtendsContentIntoTitleBar = true;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        NoteDeckUi.NoOutline(_hwnd);
        _fade = new NoteWindowFade(this);
        Sheet = new NoteSheetView(new NoteSheetView.Host
        {
            Close = byKeyboard => _bay.CloseSheet(byKeyboard),
            ToggleFloating = () => _bay.FloatOpen(dragging: false),
            IsFloating = () => false,
            GripPressed = _ => StartGrip(fromTab: false),
            TabPressed = _ => StartGrip(fromTab: true),
        });
        var root = _root = new Grid { RequestedTheme = Theme.ElementTheme };
        root.Children.Add(Sheet.View);
        root.PointerMoved += (_, _) => _bay.Activity();
        Content = root;
        AppWindow.Closing += (_, args) =>
        {
            if (!_closing)
            {
                args.Cancel = true;
                _bay.CloseSheet(byKeyboard: false);
            }
        };
        WindowRelease.OnActivated(this, state =>
        {
            HasKey = state != WindowActivationState.Deactivated;
            Sheet.Editor.WindowActive = HasKey;
            if (!HasKey)
            {
                NoteStore.Instance?.Flush();
                _bay.SheetDeactivated(this);
            }
        });
    }

    public NoteSheetView Sheet { get; }

    /// <summary>拿着前台（键盘在它这儿）。</summary>
    public bool HasKey { get; private set; }

    /// <summary>开着哪一条（收起了、正在淡掉是 null）。</summary>
    public string? NoteId => _id;

    /// <summary>在屏幕上的位置（物理像素；出场还在滑时也是终点）。</summary>
    public RectD Frame => new(_frame.X, _frame.Y, _frame.Width, _frame.Height);

    public void Place(RectInt32 frame, string id)
    {
        // 正在淡出的（刚关掉又点开）：先收完，再从头出场
        if (_fade.IsLeaving)
        {
            FinishLeaving();
        }

        // 它带着的那张标签在朝屏幕里面的那一侧（右边缘时在左）
        Sheet.SetTab(
            _bay.Edge == NoteDeckEdge.Right ? NoteSheetView.TabSide.Leading : NoteSheetView.TabSide.Trailing,
            new NoteDeckMetrics(_bay.Options.Size.Scale()));
        // 出场还在滑的时候又来摆一遍、位置没变：别把它拽到终点
        if (!frame.Equals(_frame))
        {
            _frame = frame;
            _fade.Reset();
            AppWindow.MoveAndResize(frame);
        }

        if (_id != id)
        {
            _id = id;
            Sheet.Show(id);
        }
    }

    /// <summary>
    /// 露出来；takesKey：拿前台、焦点进正文（悬停打开的不拿）。窗口底下垫这条便签的纸色：里面从 0.97 放回原大的那几帧四周露出来的是纸。
    /// 还没露着时画上第一帧再显形、再出场（WindowReveal：第一次打开时先是几帧空白）。
    /// </summary>
    public void Present(bool takesKey)
    {
        if (_id is { } id && NoteStore.Instance?.Book.Find(id) is { } note)
        {
            _root.Background = NoteDeckUi.Brush(NoteDeckUi.Tone(note).Paper);
        }

        void Show()
        {
            if (!takesKey)
            {
                AppWindow.Show(activateWindow: false);
                // 两扇窗轮着用（NoteDeckBay.OpenSheet）：藏着的那扇还记着原来的上下，别露在正淡掉的那张底下
                AppWindow.MoveInZOrderAtTop();
                return;
            }

            AppWindow.Show(activateWindow: true);
            Activate();
            Foreground.Restore(new Windows.Win32.Foundation.HWND(_hwnd));
            Sheet.FocusBody();
        }

        if (AppWindow.IsVisible)
        {
            Show();
            return;
        }

        if (NoteMotion.Animates(MotionCurve.Glide))
        {
            _fade.Conceal();
        }

        WindowReveal.WhenDrawn(this, Show, () =>
        {
            // 显形之前又关掉了：不再出场
            if (_id is not null && !_fade.IsLeaving)
            {
                Emerge();
            }
        });
    }

    /// <summary>
    /// 出场（mac NoteEmerge，glide）：整张从边缘那侧偏 24 滑回、淡入（动的是这扇窗，圆角、阴影一起），里面的东西同时从 0.97
    /// （锚在边缘那一侧的竖直正中）放回原大。系统关了动画效果时直接出现。
    /// </summary>
    private void Emerge()
    {
        var target = Sheet.MotionTarget;
        if (MotionCurves.Effective(MotionCurve.Glide, Motion.Reduced) is not { } glide)
        {
            _fade.Reset();
            NoteMotion.PopFrom(target, 1, Vector2.Zero, MotionCurve.Instant);
            return;
        }

        var aside = NoteDeckLayout.Outward(_bay.Edge) * NoteDeckLayout.EmergeOffset;
        _fade.Enter(new PointInt32(_frame.X, _frame.Y), (int)Math.Round(aside * _bay.Scale), glide);

        // 锚在边缘那一侧：那叠在右边缘时是右边（同 mac anchor: .trailing / .leading）
        var width = target.ActualWidth > 0 ? target.ActualWidth : AppWindow.Size.Width / _bay.Scale;
        var height = target.ActualHeight > 0 ? target.ActualHeight : AppWindow.Size.Height / _bay.Scale;
        var anchor = new Vector2(_bay.Edge == NoteDeckEdge.Right ? (float)width : 0, (float)height / 2);
        NoteMotion.PopFrom(target, EmergeScale, anchor, MotionCurve.Glide);
    }

    /// <summary>打开的便签出场时从多大放回原大（mac NoteEmerge 0.97；PLAN-v45 复查用户定：Windows 照做）。</summary>
    private const float EmergeScale = 0.97f;

    /// <summary>
    /// 收起（留着下次用）：整张淡掉（fadeOut 0.10 s，easeIn，mac removal），淡完再藏、再放掉里面的便签；键盘由调用方当场还回去，不等它。
    /// animated 是 false（被叫停、浮到屏幕上去了）、系统关了动画效果时当场收走。
    /// </summary>
    public void HideQuietly(bool animated)
    {
        _grip?.Stop();
        HasKey = false;
        if (_id is null && !_fade.IsLeaving)
        {
            return;
        }

        _id = null;
        if (!animated || Motion.Reduced || !AppWindow.IsVisible)
        {
            FinishLeaving();
        }
        else if (!_fade.IsLeaving)
        {
            _root.IsHitTestVisible = false;
            _fade.Leave(0, null, MotionCurves.FadeOutSeconds, FinishLeaving);
        }
    }

    /// <summary>淡完了（或者不等它淡完）：藏起来，里面的便签放掉——藏着的窗口里的编辑器仍算「开着」，空白便签就删不掉了。</summary>
    private void FinishLeaving()
    {
        _fade.Stop();
        AppWindow.Hide();
        _fade.Reset();
        _root.IsHitTestVisible = true;
        Sheet.Show(null);
    }

    public void CloseQuietly()
    {
        _closing = true;
        _grip?.Stop();
        _fade.Stop();
        WindowReveal.HideNow(this);
        Close();
    }

    /// <summary>按住头部空白处 / 它带着的那张标签：往外拖过一段（NoteFloatLayout.Detaches）就浮到屏幕上，接着由系统挪窗口；
    /// 没拖开就松手：头部是什么都不做，标签上没挪开（NoteFloatLayout.Moved）= 点了一下 = 关掉、回到那一列（同 mac）。</summary>
    private void StartGrip(bool fromTab)
    {
        _gripFromTab = fromTab;
        PInvoke.GetCursorPos(out var start);
        if (_grip is null)
        {
            _grip = WindowRelease.CreateTimer(this, OnGripTick);
            _grip.Interval = TimeSpan.FromMilliseconds(16);
        }

        _gripStart = new PointD(start.X / _bay.Scale, start.Y / _bay.Scale);
        _grip.Start();
    }

    private void OnGripTick()
    {
        PInvoke.GetCursorPos(out var now);
        if (!NoteDeckUi.KeyDown(0x01 /* VK_LBUTTON */))
        {
            _grip?.Stop();
            if (_gripFromTab && !NoteFloatLayout.Moved(_gripStart, new PointD(now.X / _bay.Scale, now.Y / _bay.Scale)))
            {
                _bay.CloseSheet(byKeyboard: false);
            }

            return;
        }

        if (NoteFloatLayout.Detaches(_gripStart, new PointD(now.X / _bay.Scale, now.Y / _bay.Scale)))
        {
            _grip?.Stop();
            _bay.FloatOpen(dragging: true);
        }
    }
}

/// <summary>
/// 药丸和标签列的窗口过程补两件事：
/// - 放开系统给顶层窗口定的最小宽（约 136，PLAN-v16 V1）：没边框、PreferredMinimumWidth 设 1 都还被撑大，只好接 WM_GETMINMAXINFO，
///   先让后面的窗口过程填完，再把最小跟踪尺寸改成 1 × 1。
/// - 不要非客户区：SetBorderAndTitleBar(false, false) 之后 WinUI 还给窗口留着 WS_DLGFRAME（自己改样式它又加回来），四边各 3 像素
///   系统画的浅色框，深色下是一圈白线、12 宽的药丸客户区只剩 6（2026-11-12 屏上实测）。WM_NCCALCSIZE 直接答「客户区 = 整扇窗」。
/// </summary>
internal static unsafe partial class NoteDeckTiny
{
    private const uint WmGetMinMaxInfo = 0x0024;
    private const uint WmNcCalcSize = 0x0083;

    /// <param name="frameless">false：只放开最小宽，系统的细边框和圆角留着（状态屏不遮屏的胶囊，HudFrame 的窗）。</param>
    /// <param name="transparent">透明的窗口：放大窗口区域时系统不先刷一遍白底（同 Frameless.Apply）。</param>
    public static void Allow(IntPtr hwnd, bool frameless = true, bool transparent = false)
        => SetWindowSubclass(hwnd, &Proc, 1, (frameless ? 1u : 0u) | (transparent ? 2u : 0u));

    /// <summary>
    /// 摆位置和大小。系统还有一道最小宽，上面那一下放不开（2026-12-24 实测 51 宽的被撑成 70）：带着 SWP_NOSENDCHANGING 摆，系统就不改这个大小。
    /// 不先按平常的摆一次再改回来：屏幕上会漏出撑宽的那一帧（2026-12-31 逐帧自检：状态屏的胶囊展开头一帧 40 → 68 → 46）。
    /// </summary>
    public static void MoveAndResize(IntPtr hwnd, RectInt32 frame) => SetWindowPos(
        hwnd, IntPtr.Zero, frame.X, frame.Y, frame.Width, frame.Height, 0x0004 | 0x0010 | 0x0400 /* NOZORDER NOACTIVATE NOSENDCHANGING */);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr Proc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data)
    {
        if (message == 0x0014 /* WM_ERASEBKGND */ && (data & 2) != 0)
        {
            return 1;
        }

        if (message == WmNcCalcSize && wParam != IntPtr.Zero && (data & 1) != 0)
        {
            // 建议的窗口矩形原样当客户区：没有任何边框
            return IntPtr.Zero;
        }

        var result = DefSubclassProc(hwnd, message, wParam, lParam);
        if (message == WmGetMinMaxInfo && lParam != IntPtr.Zero)
        {
            // MINMAXINFO：ptReserved、ptMaxSize、ptMaxPosition、ptMinTrackSize（第 4 个 POINT，偏移 24）、ptMaxTrackSize
            var info = (int*)lParam;
            info[6] = 1;
            info[7] = 1;
        }

        return result;
    }

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(
        IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, UIntPtr, UIntPtr, IntPtr> proc, nuint id, nuint data);

    [LibraryImport("comctl32.dll")]
    private static partial IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
