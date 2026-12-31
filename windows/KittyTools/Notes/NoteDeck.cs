// 屏幕边缘的便签（PLAN-v13 第 6 批，照 mac Notes/NoteEdge.swift + NoteDeck.swift + NoteDeckModel.swift；规则和状态机在 Core 的
// NoteDeckLayout / NoteDeckState，规矩在 mac-overlay-panel §12）。平时贴在屏幕边上的一条药丸，鼠标靠过去扇出一列标签，点一张，
// 便签从边缘出来直接打字。
// - NoteDeck（这个静态类）管「几块屏」：什么时候有（设置里开着、而且至少一条没归档没删的便签）、放哪（主显示器 / 所有 / 指定的那块，
//   右边 / 左边，选哪边就放哪边、和另一块屏相接也放：PLAN-v18 L13）、只展开一块屏的、叫停（截图框选、长截图、录屏、状态屏）、新建便签、按住 Alt 拖药丸。
//   设置变了、屏幕变了、便签的条数和颜色变了重摆——都是现成的事件，没有定时器。
// - NoteDeckBay 是一块屏上的那叠：药丸、标签列、预览卡、打开的便签四扇窗（NoteDeckWindows.cs）。状态机变了按 EffectsOf 去做：
//   露出 / 收起、拿 / 还键盘、落盘。扇着、开着的时候每 150 ms 看一眼鼠标（离开热区、4 秒没动静；没拿键盘的便签点了别处），静置时没有计时器。
//   动效（R108）在那几扇窗里（NoteDeckWindows.cs 文件头）：这里只告诉标签列收回时放不放动画（被叫停、被全屏盖住时不放）。
// **Windows 自己定的（PLAN-v13 §3.2）**：贴在那块屏的**工作区**边上（永远不挡任务栏）；药丸、标签列（透明舞台，PLAN-v71）、
// 预览卡、打开的便签各是一扇小窗，没有 mac 那块整屏高的透明面板；打开的便签要打字，所以拿前台。
// 别的程序全屏时（前台窗口盖满那块屏）药丸收起、不扇出，设置里可开（挂了前台切换的系统事件，不轮询）。
// 坐标：Core 的函数不管单位。放哪块屏、拖药丸用物理像素（几块屏一起比）；一块屏里的摆法用这块屏的 DIP（物理像素 ÷ 这块屏的缩放），
// 摆窗口时再乘回去。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Graphics;
using Windows.Win32;

namespace KittyTools;

internal static partial class NoteDeck
{
    /// <summary>叫停时打开着的便签怎么办（mac NoteEdge.Suspension）。</summary>
    public enum Suspension
    {
        /// <summary>留着：截图 / 录屏框选和倒数（它是内容，留在冻结帧和录屏里）。</summary>
        KeepsOpen,

        /// <summary>没固定的收：截图翻译、识字、长截图。</summary>
        UnlessPinned,

        /// <summary>都收：状态屏。</summary>
        All,
    }

    private static readonly List<NoteDeckBay> Bays = new();
    private static int[] _colors = Array.Empty<int>();
    private static NoteStore? _store;
    private static IntPtr _hook;

    public static NoteDeckOptions Options { get; private set; } = new();

    /// <summary>自检（NotesUiProbe）：第一块屏的那一叠。</summary>
    internal static NoteDeckBay? ProbeBay => Bays.FirstOrDefault();

    /// <summary>
    /// 屏幕边缘的那叠实际在哪条边（mac NoteEdge.homeEdge）：frame（物理像素）所在的那块屏放了就是那块屏的，没放用放了的第一块的；
    /// 一块都没放（总开关关着、没有便签）是 null。不从那叠里出来的浮动便签按它定标签在哪一侧、收回往哪边滑。
    /// </summary>
    public static NoteDeckEdge? HomeEdge(RectD frame)
        => (Bays.FirstOrDefault(bay => NoteGeometry.OverlapArea(bay.ScreenFrame, frame) > 0) ?? Bays.FirstOrDefault())?.Edge;

    /// <summary>有展开着的（扇着、开着便签）：空闲回收看它。</summary>
    public static bool IsExpanded => Bays.Any(bay => bay.IsExpanded);

    /// <summary>读设置（功能开关关着时那叠也不出现）。</summary>
    public static NoteDeckOptions ReadOptions()
    {
        var s = SettingsService.Current;
        return NoteDeckOptions.Read(
            s.NotesDeckEnabled, Features.IsOn(Feature.Notes), s.NotesDeckEdge, s.NotesDeckDisplay, s.NotesDeckChosenDisplay,
            s.NotesDeckStyle, s.NotesDeckSize, s.NotesDeckSense, s.NotesDeckAlwaysFanned, s.NotesDeckHidesPill, s.NotesDeckPreview,
            s.NotesDeckOpensOnHover, s.NotesDeckOverFullScreen, s.NotesDeckNoteSize, s.NotesDeckPosition);
    }

    /// <summary>按现在的设置、屏幕、便签重摆：该有的建出来 / 挪到位，不该有的收掉。</summary>
    public static void Refresh()
    {
        if (NoteStore.Instance is not { } store)
        {
            CloseAll();
            return;
        }

        if (!ReferenceEquals(_store, store))
        {
            _store = store;
            store.Changed += StoreChanged;
        }

        Options = ReadOptions();
        _colors = store.Book.Active.Select(note => note.Color).ToArray();
        var screens = NoteFloats.Screens();
        var placements = Options.IsEnabled && _colors.Length > 0 ? NoteDeckLayout.Placements(screens, Options) : new List<NoteDeckPlacement>();
        var placed = new List<NoteDeckBay>();
        foreach (var placement in placements)
        {
            var screen = screens[placement.Screen];
            var bay = Bays.FirstOrDefault(item => item.ScreenName == screen.Name && !placed.Contains(item)) ?? new NoteDeckBay();
            bay.Place(screen, ScaleOf(screen), placement.Edge, Options);
            placed.Add(bay);
        }

        foreach (var old in Bays.Where(bay => !placed.Contains(bay)).ToList())
        {
            old.Close();
        }

        var appeared = Bays.Count == 0 && placed.Count > 0;
        Bays.Clear();
        Bays.AddRange(placed);
        // 浮动便签带着的那张标签跟着那叠在哪条边、多大（设置变了也跟，R108 审查）；屏幕变了的话位置也重算
        NoteFloats.Update(screens);
        UpdateHook();
        if (appeared)
        {
            HintIfFirst(placements[0].Edge);
        }
    }

    /// <summary>设置保存了（ShellRuntime.OnSettingsChanged）：那叠的选项真变了才重摆。</summary>
    public static void SettingsChanged()
    {
        if (NoteStore.Instance is not null && ReadOptions() != Options)
        {
            Refresh();
        }
    }

    private static void CloseAll()
    {
        foreach (var bay in Bays)
        {
            bay.Close();
        }

        Bays.Clear();
        UpdateHook();
    }

    private static void StoreChanged()
    {
        foreach (var bay in Bays)
        {
            bay.StoreChanged();
        }

        NoteFloats.Prune();
        if (_store is { } store && !store.Book.Active.Select(note => note.Color).SequenceEqual(_colors))
        {
            Refresh();
        }
    }

    private static double ScaleOf(NoteDeckScreen screen)
    {
        var scale = Displays.AtPoint((int)(screen.Frame.X + screen.Frame.Width / 2), (int)(screen.Frame.Y + screen.Frame.Height / 2)).Scale;
        return scale > 0 ? scale : 1;
    }

    /// <summary>每台电脑第一次出现时说一句在哪（说过了记在设置里，这个键不导出）。</summary>
    private static void HintIfFirst(NoteDeckEdge edge)
    {
        if (SettingsService.Current.NotesDeckHintShown)
        {
            return;
        }

        SettingsService.Current.NotesDeckHintShown = true;
        SettingsService.Save();
        NoticeHost.ShowWith(edge == NoteDeckEdge.Right ? T("便签在屏幕右边缘") : T("便签在屏幕左边缘"), T("鼠标靠过去就能看到"), NoticeTone.Normal, Glyphs.Comment, null);
    }

    // ---- 浮动便签、几叠之间 ----

    /// <summary>这条要浮到屏幕上了（NoteFloats.Float 调）：它正开在哪一叠里就从那叠里收掉（同一条便签不留两个正文框）。</summary>
    public static void Release(string id)
    {
        foreach (var bay in Bays.Where(bay => bay.OpenId == id))
        {
            bay.Lift();
        }
    }

    /// <summary>这条便签现在开在哪一叠里。</summary>
    public static bool IsOpen(string id) => Bays.Any(bay => bay.OpenId == id);

    /// <summary>
    /// 快速记一条存好后纸条往哪飞（mac 0.11.0 手感 F3，NoteEdge.landing）：(x, y)（物理像素，面板的正中）所在那块屏的那叠药丸里，
    /// id 这条那一道色条（物理像素）；拿到时那一道先藏着，纸条落进去调 Land。那块屏上没放那叠、药丸没露着（不显示药丸、一直展开、
    /// 正扇出着、被全屏程序盖住）、这条归档了时 null，调用方照旧出提示。**不跨屏飞**（同 mac）：纸条的舞台是一扇窗，跨屏时缩放不一样。
    /// 新建的那条这时已经在那叠里了：仓库的 Changed 是同步发的，条数、颜色变了当场重摆（StoreChanged → Refresh）。
    /// </summary>
    public static (RectInt32 Rect, Action Land)? Landing(string id, int x, int y)
        => Bays.FirstOrDefault(bay => bay.ContainsScreenPoint(x, y))?.Landing(id);

    /// <summary>一块屏的那叠要展开了：别的屏的让开（固定着的便签不收）。</summary>
    internal static void Expanding(NoteDeckBay from)
    {
        foreach (var bay in Bays.Where(bay => bay != from))
        {
            bay.Yield();
        }
    }

    /// <summary>「新建便签」：建一条并在鼠标所在屏的那叠里打开。false = 这边开不了（总开关关着、哪块屏都放不了），调用方去全部便签窗口。</summary>
    public static bool OpenNew() => Open(null);

    /// <summary>
    /// 全局动作「屏幕边缘的便签」（noteDeck，PLAN-v26 N5，同 mac 0.10.0 X16 / 09c70e9d）：鼠标所在那块屏的那一列扇出来、拿键盘，
    /// ↑↓ 选、Enter 打开、Esc 收回（键盘还给原来的程序）；再按一次也收回。屏幕边缘关着、一条便签都没有、正在截图 / 录屏 / 状态屏时说一声。
    /// </summary>
    public static void Summon()
    {
        if (!SettingsService.Current.NotesDeckEnabled)
        {
            NoticeHost.Show(T("屏幕边缘的便签关着"), T("在 设置 › 便签 › 屏幕边缘 里打开"), NoticeTone.Normal,
                new NoticeAction(T("打开设置"), () => ShellRuntime.Instance?.ShowSettingsItem("notes.deckEnabled")));
            return;
        }

        if (Bays.Count == 0)
        {
            NoticeHost.Show(T("还没有便签"), T("记下第一条，屏幕边缘就会出现"), NoticeTone.Normal,
                new NoticeAction(T("新建便签"), () => NotesHost.NewNote()));
            return;
        }

        if (!CanFan())
        {
            NoticeHost.Show(T("现在展开不了屏幕边缘的便签"), T("截图、录屏、状态屏结束后再试"), NoticeTone.Warning);
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        var bay = Bays.FirstOrDefault(bay => bay.ContainsScreenPoint(cursor.X, cursor.Y)) ?? Bays[0];
        // 快捷键叫出来的还开着、或者鼠标所在屏的那叠展开着（鼠标扇出来的、打开着便签的也算）：收回它（mac NoteEdge.summon）；
        // 别的屏上固定着打开的便签不动
        if (Bays.FirstOrDefault(each => each.IsSummoned) is { } summoned)
        {
            summoned.Dismiss();
        }
        else if (bay.IsExpanded)
        {
            bay.Dismiss();
        }
        else
        {
            bay.Summon();
        }
    }

    /// <summary>在鼠标所在屏的那叠里打开 id 这条（它正浮着就叫到前面）；null = 新建一条。</summary>
    public static bool Open(string? id)
    {
        var options = ReadOptions();
        if (NoteStore.Instance is not { } store || !options.IsEnabled || NoteDeckLayout.Placements(NoteFloats.Screens(), options).Count == 0)
        {
            return false;
        }

        id ??= store.BlankOrNew().Id;
        Refresh();
        PInvoke.GetCursorPos(out var cursor);
        var home = Bays.FirstOrDefault(bay => bay.ContainsScreenPoint(cursor.X, cursor.Y)) ?? Bays.FirstOrDefault();
        if (home is null)
        {
            return false;
        }

        home.OpenCreated(id);
        return true;
    }

    /// <summary>截图框选 / 长截图 / 录屏选区和倒数 / 状态屏开始时调：先落盘，扇着的当场收起。浮动便签不收（人自己放在屏幕上的内容）。</summary>
    public static void Suspend(Suspension kind)
    {
        NoteStore.Instance?.Flush();
        foreach (var bay in Bays)
        {
            bay.Suspend(kind);
        }
    }

    /// <summary>长截图开始：压在选区上的那叠整个藏起来（药丸、一直展开的标签列、固定打开着的便签），不然会印进长图；拍完 StepBack。</summary>
    public static void StepAside(PixelBounds rect)
    {
        foreach (var bay in Bays)
        {
            bay.SetAside(bay.ProbeWindows().Any(part => CoveringWindows.Covers(part.Window, rect)));
        }
    }

    /// <summary>长截图拍完：让开的那叠照原来的样子露回来。</summary>
    public static void StepBack()
    {
        foreach (var bay in Bays)
        {
            bay.SetAside(false);
        }
    }

    /// <summary>现在能不能扇出：没在截图框选 / 长截图 / 录屏倒数 / 状态屏。</summary>
    internal static bool CanFan()
        => !ScreenshotSession.IsActive && !ScrollingCapture.Active && !RecordingCountdown.Active && !StatusScreenHost.Active;

    // ---- 按住 Alt 拖药丸 ----

    /// <summary>跟着鼠标换边、换高度（「指定某一块」、而且那块真接着时还能换屏）；drops：松手了，记进设置再整个重摆。</summary>
    internal static void DragPill(NoteDeckBay bay, int x, int y, bool drops)
    {
        var screens = NoteFloats.Screens();
        var index = screens.FindIndex(screen => screen.Name == bay.ScreenName);
        if (index < 0)
        {
            return;
        }

        var crosses = NoteDeckLayout.CrossesScreens(Options.Display, screens);
        var height = NoteDeckLayout.PillHeight(_colors.Length, new NoteDeckMetrics(Options.Size.Scale())) * ScaleOf(screens[index]);
        if (NoteDeckLayout.Dragged(new PointD(x, y), screens, index, crosses, height) is not { } result)
        {
            return;
        }

        var target = screens[result.Placement.Screen];
        if (!drops)
        {
            bay.MovePill(target, ScaleOf(target), result.Placement.Edge, Options with { Position = result.Position });
            return;
        }

        var settings = SettingsService.Current;
        settings.NotesDeckEdge = result.Placement.Edge.Raw();
        settings.NotesDeckPosition = result.Position;
        if (crosses)
        {
            settings.NotesDeckChosenDisplay = target.Name;
        }

        SettingsService.Save();
        Refresh();
    }

    // ---- 全屏 ----

    /// <summary>不盖在全屏程序上（默认）且有那叠时，挂前台切换的系统事件（不轮询；进程外回调，在这条 UI 线程的消息循环里来）。</summary>
    private static unsafe void UpdateHook()
    {
        var wanted = Bays.Count > 0 && !Options.OverFullScreen;
        if (wanted && _hook == IntPtr.Zero)
        {
            _hook = SetWinEventHook(3 /* EVENT_SYSTEM_FOREGROUND */, 3, IntPtr.Zero, &OnForeground, 0, 0, 0 /* WINEVENT_OUTOFCONTEXT */);
            CheckFullScreen();
        }
        else if (!wanted && _hook != IntPtr.Zero)
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
            foreach (var bay in Bays)
            {
                bay.SetCovered(false);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static void OnForeground(IntPtr hook, uint e, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            CheckFullScreen();
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.deck-fullscreen-check-failed {ex.GetType().Name}");
        }
    }

    private static unsafe void CheckFullScreen()
    {
        var hwnd = PInvoke.GetForegroundWindow();
        foreach (var bay in Bays)
        {
            bay.SetCovered(IsFullScreen((IntPtr)hwnd.Value, bay));
        }
    }

    /// <summary>前台窗口盖满这块屏（不是桌面、不是我们自己的窗口）。</summary>
    private static unsafe bool IsFullScreen(IntPtr hwnd, NoteDeckBay bay)
    {
        if (hwnd == IntPtr.Zero || hwnd == GetShellWindow() || Foreground.IsOurs(new Windows.Win32.Foundation.HWND(hwnd)) || !GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        // 窗口的可见边框（DWM）：GetWindowRect 带着约 8 px 看不见的边，任务栏自动隐藏时最大化的窗口也会被当成全屏
        if (DwmGetWindowAttribute(hwnd, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out var visible, sizeof(WinRect)) == 0)
        {
            rect = visible;
        }

        var buffer = stackalloc char[32];
        var length = GetClassName(hwnd, buffer, 32);
        var name = new string(buffer, 0, Math.Max(length, 0));
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd")
        {
            return false;
        }

        var frame = bay.ScreenFrame;
        return rect.Left <= frame.X && rect.Top <= frame.Y && rect.Right >= frame.Right && rect.Bottom >= frame.Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr module, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int, int, uint, uint, void> callback,
        uint process, uint thread, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetShellWindow();

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out WinRect value, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hwnd, out WinRect rect);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr hwnd, char* buffer, int max);
}

/// <summary>一块屏上的那叠（mac NoteDeck + NoteDeckModel）。</summary>
internal sealed partial class NoteDeckBay
{
    private static readonly TimeSpan WatchInterval = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan PressInterval = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan PreviewDelay = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan PreviewLinger = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan HoverOpenDelay = TimeSpan.FromMilliseconds(400);

    private NoteDeckState _state;
    private NoteDeckOptions _options = new();

    // 快捷键叫出来的（N5）：拿着键盘、鼠标不在上面不收（进来过一次以后照鼠标的规矩）；叫之前前台是谁（Esc 还回去）
    private bool _summoned;
    private Windows.Win32.Foundation.HWND _summonedFrom;
    private NoteDeckScreen _screen;
    private RectD _screenPixels;
    private double _scale = 1;
    private NoteDeckEdge _edge;
    private RectD _panel;
    private double _pillCenter;
    private double? _openTop;
    private NoteDeckLayout? _layout;
    private NoteDeckPillWindow? _pill;
    private NoteDeckColumnWindow? _column;
    private NoteDeckPreviewWindow? _preview;
    private NoteDeckSheetWindow? _sheet;

    /// <summary>换一张标签时轮着用的另一扇：旧的那张在自己的窗里淡掉，新的那张从这一扇整张出来（OpenSheet）。</summary>
    private NoteDeckSheetWindow? _spareSheet;
    private DispatcherQueueTimer? _watch;
    private DispatcherQueueTimer? _hoverTimer;
    private Action? _hoverWork;
    private string? _hovered;
    private string? _previewId;
    private bool _covered;

    /// <summary>长截图时让开着（NoteDeck.StepAside）。</summary>
    private bool _aside;
    private bool _suspending;

    /// <summary>开着的这条正浮到屏幕上去（Lift）。</summary>
    private bool _lifting;
    private bool _takesKey = true;
    private bool _buttonWasDown;

    /// <summary>便签开着时在别的程序里按下了左键的地方（物理像素），等松开再判。</summary>
    private PointD? _press;
    private long _lastActivity;
    private long _outsideSince;
    private (int X, int Y) _lastCursor;

    /// <summary>自检（NotesUiProbe）：扇着、开着时不看鼠标（真的鼠标不在那叠上，不然 150 ms 就收回），也不因为失去前台收起。</summary>
    internal static bool ProbeHold { get; set; }

    /// <summary>这一叠建着的几扇窗（药丸、标签列、预览卡、打开的便签）：自检用，长截图时看压没压着选区也用。</summary>
    internal IEnumerable<(string Name, Microsoft.UI.Xaml.Window Window)> ProbeWindows()
    {
        if (_pill is not null)
        {
            yield return ("pill", _pill);
        }

        if (_column is not null)
        {
            yield return ("column", _column);
        }

        if (_preview is not null)
        {
            yield return ("preview", _preview);
        }

        if (_sheet is not null)
        {
            yield return ("sheet", _sheet);
        }

        if (_spareSheet is { AppWindow.IsVisible: true })
        {
            yield return ("sheet-leaving", _spareSheet);
        }
    }

    public string ScreenName => _screen.Name;

    /// <summary>这块屏的整块（物理像素）。</summary>
    public RectD ScreenFrame => _screenPixels;

    public string? OpenId => _state.OpenId;

    public bool IsExpanded => _state.IsExpanded;

    public NoteDeckState State => _state;

    public NoteDeckOptions Options => _options;

    public NoteDeckEdge Edge => _edge;

    public string? Hovered => _hovered;

    /// <summary>右键菜单正开着：这一列不收（不算没动静、鼠标出了热区也不算走了）。</summary>
    public bool MenuOpen { get; set; }

    private static NoteStore? Store => NoteStore.Instance;

    private static long Now => Environment.TickCount64;

    public bool ContainsScreenPoint(int x, int y)
        => x >= _screenPixels.X && x < _screenPixels.Right && y >= _screenPixels.Y && y < _screenPixels.Bottom;

    // ---- 这一列 ----

    /// <summary>没归档、没删的全部，按顺序。</summary>
    public IReadOnlyList<Note> Notes => Store?.Book.Active ?? (IReadOnlyList<Note>)Array.Empty<Note>();

    /// <summary>画出来的标签：平时最多 FanLimit 张，点了「+N」是全部。</summary>
    public IReadOnlyList<Note> Tabs => _state.ShowsAll ? Notes : Notes.Take(NoteDeckLayout.FanLimit).ToList();

    public NoteDeckLayout Layout()
    {
        var tabs = Tabs;
        var hidden = Notes.Count - tabs.Count;
        var longest = 0.0;
        if (NoteDeckLayout.MeasuresLongest(tabs.Count, hidden, _panel.Height, _options))
        {
            var font = new NoteDeckMetrics(_options.Size.Scale()).FontSize;
            longest = tabs.Select(note => NoteDeckLabel.Length(Store!.Book.SummaryOf(note).Title, run => NoteDeckColumnWindow.Advance(run, font)))
                .DefaultIfEmpty(0).Max();
        }

        _layout = new NoteDeckLayout(tabs.Count, hidden, longest, _panel.Height, _options);
        return _layout;
    }

    /// <summary>上次排的（每 150 ms 看鼠标时用，不重新量字）。</summary>
    private NoteDeckLayout CurrentLayout => _layout ?? Layout();

    public double ColumnTop(NoteDeckLayout layout) => NoteDeckLayout.ColumnTop(_pillCenter, layout.ColumnHeight, _panel.Height);

    private (double Width, double Height) NoteSize(NoteDeckLayout layout)
        => NoteDeckLayout.NoteSize(_options.NoteSize.Dimensions(), (_panel.Width, _panel.Height), layout.TabWidth);

    /// <summary>打开的便签的顶离面板顶多远：打开那一刻定住（对着它自己那张标签；不在这一列里就对着药丸）。</summary>
    private double NoteTop(NoteDeckLayout layout)
    {
        if (_openTop is { } top)
        {
            return top;
        }

        var tabs = Tabs;
        var index = tabs.ToList().FindIndex(note => note.Id == _state.OpenId);
        var center = index >= 0 ? ColumnTop(layout) + layout.TabCenter(index) : _pillCenter;
        return NoteDeckLayout.NoteTop(center, NoteSize(layout).Height, _panel.Height);
    }

    /// <summary>DIP（这块屏的）→ 物理像素。</summary>
    public RectInt32 Pixels(RectD rect)
        => new(
            (int)Math.Round(rect.X * _scale), (int)Math.Round(rect.Y * _scale),
            Math.Max((int)Math.Round(rect.Width * _scale), 1), Math.Max((int)Math.Round(rect.Height * _scale), 1));

    public double Scale => _scale;

    // ---- 摆放 ----

    /// <summary>摆到这块屏的这条边（设置、屏幕、便签条数变了都重摆一遍）。只摆窗口，不拿键盘。</summary>
    public void Place(NoteDeckScreen screen, double scale, NoteDeckEdge edge, NoteDeckOptions options)
    {
        _scale = scale;
        _screenPixels = screen.Frame;
        _screen = Dip(screen, scale);
        var count = Notes.Count;
        var pill = NoteDeckLayout.PillFrame(_screen, edge, count, options);
        var panel = NoteDeckLayout.PanelFrame(_screen, edge, options);
        var resized = panel != _panel || options.NoteSize != _options.NoteSize || options.Size != _options.Size || edge != _edge;
        _edge = edge;
        _panel = panel;
        _pillCenter = pill.Y + pill.Height / 2 - panel.Y;
        var always = options.AlwaysFanned != _state.AlwaysFanned;
        _options = options;
        if (options.AlwaysFanned)
        {
            _pill?.Close();
            _pill = null;
        }
        else
        {
            _pill ??= new NoteDeckPillWindow(this);
            _pill.Update(
                Pixels(pill), Pixels(NoteDeckLayout.PillBody(pill, edge, new NoteDeckMetrics(options.Size.Scale()))),
                Notes.Select(note => note.Color).ToList(), options.HidesPill);
        }

        if (always)
        {
            var old = _state;
            _state.SetAlwaysFanned(options.AlwaysFanned);
            Transitioned(old);
        }

        if (resized && _state.OpenId is not null)
        {
            _openTop = null;
            _openTop = NoteTop(Layout());
        }

        UpdatePill();
        Render();
        UpdateWatching();
    }

    /// <summary>按住 Alt 拖着的时候：只挪药丸，松手才写设置、整个重摆。</summary>
    public void MovePill(NoteDeckScreen screen, double scale, NoteDeckEdge edge, NoteDeckOptions options)
    {
        var frame = NoteDeckLayout.PillFrame(Dip(screen, scale), edge, Notes.Count, options);
        var body = NoteDeckLayout.PillBody(frame, edge, new NoteDeckMetrics(options.Size.Scale()));
        _pill?.Move(Scaled(frame, scale), Scaled(body, scale));
    }

    private static RectInt32 Scaled(RectD rect, double scale) => new(
        (int)Math.Round(rect.X * scale), (int)Math.Round(rect.Y * scale),
        Math.Max((int)Math.Round(rect.Width * scale), 1), Math.Max((int)Math.Round(rect.Height * scale), 1));

    private static NoteDeckScreen Dip(NoteDeckScreen screen, double scale)
        => new(screen.Name, Divide(screen.Frame, scale), Divide(screen.WorkArea, scale));

    private static RectD Divide(RectD rect, double scale) => new(rect.X / scale, rect.Y / scale, rect.Width / scale, rect.Height / scale);

    /// <summary>仓库里的便签变了：打开着的那条没了就关；预览卡指着的那条没了也收；标签跟着重画。</summary>
    public void StoreChanged()
    {
        if (_state.OpenId is { } open && Store?.Book.Find(open) is not { IsActive: true })
        {
            Send(NoteDeckEvent.Close);
        }

        if (_previewId is { } preview && Tabs.All(note => note.Id != preview))
        {
            SetPreview(null);
        }

        Render();
    }

    /// <summary>快速记一条的纸条落在这一叠的哪一道（NoteDeck.Landing）：药丸没露着、这条不在（归档了）时 null。</summary>
    public (RectInt32 Rect, Action Land)? Landing(string id)
    {
        var notes = Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            if (notes[index].Id != id)
            {
                continue;
            }

            var at = index;
            if (_pill is not { } pill || pill.AwaitArrival(at) is not { } rect)
            {
                return null;
            }

            // 落进去：那一道弹出来；读屏开着时药丸念一句（mac Island.announce「已记下，在屏幕边缘的便签里」）
            return (rect, () =>
            {
                pill.Arrive(at);
                pill.Announce(T("已记下，在屏幕边缘的便签里"));
            });
        }

        return null;
    }

    /// <summary>这块屏不放了：都收掉。</summary>
    public void Close()
    {
        Store?.Flush();
        StopWatching();
        _hoverTimer?.Stop();
        _sheet?.CloseQuietly();
        _sheet = null;
        _spareSheet?.CloseQuietly();
        _spareSheet = null;
        _column?.Close();
        _column = null;
        _preview?.Close();
        _preview = null;
        _pill?.Close();
        _pill = null;
    }

    /// <summary>别的程序全屏盖住了这块屏：药丸收起、扇着的收回；不盖了再露出来。</summary>
    public void SetCovered(bool covered)
    {
        if (_covered == covered)
        {
            return;
        }

        _covered = covered;
        if (covered)
        {
            Send(NoteDeckEvent.Suspend(closesOpen: false));
        }

        UpdatePill();
        // 「一直展开」时收回去还是那一列：要按 _covered 重画（藏起 / 露出）
        Render();
    }

    /// <summary>长截图时让开 / 露回来：状态不动（开着的便签还算开着），只是都不露着。</summary>
    public void SetAside(bool aside)
    {
        if (_aside == aside)
        {
            return;
        }

        _aside = aside;
        _spareSheet?.HideQuietly(animated: false);
        if (_state.Phase == NoteDeckPhase.Open && _sheet is { } sheet)
        {
            if (aside)
            {
                sheet.AppWindow.Hide();
            }
            else
            {
                sheet.AppWindow.Show(activateWindow: false);
            }
        }

        UpdatePill();
        Render();
    }

    /// <summary>被叫停：扇着的当场收起（不放收回的动画；刚收回、标签还在往回滑的也当场收走：截图的冻结帧里不留半截，同 mac）。</summary>
    public void Suspend(NoteDeck.Suspension kind)
    {
        _suspending = true;
        try
        {
            _column?.FinishConceal();
            Send(NoteDeckEvent.Suspend(kind switch
            {
                NoteDeck.Suspension.KeepsOpen => false,
                NoteDeck.Suspension.UnlessPinned => Current?.IsPinned != true,
                _ => true,
            }));
        }
        finally
        {
            _suspending = false;
        }
    }

    public void Yield() => Send(NoteDeckEvent.Yield(Current?.IsPinned ?? false));

    private Note? Current => _state.OpenId is { } id ? Store?.Book.Find(id) : null;

    // ---- 状态 ----

    public void Send(NoteDeckEvent e)
    {
        var old = _state;
        if (_state.Handle(e))
        {
            Transitioned(old);
        }
    }

    private void Transitioned(NoteDeckState old)
    {
        if (old.OpenId != _state.OpenId)
        {
            _openTop = null;
            if (_state.OpenId is not null)
            {
                _openTop = NoteTop(Layout());
            }

            if (old.OpenId is { } closed)
            {
                Store?.Left(closed);
            }
        }

        if (_state.Phase != NoteDeckPhase.Fanned)
        {
            ClearHover();
            _summoned = false;
        }

        var animated = !_suspending && !_covered && !_aside;
        var effects = NoteDeckState.EffectsOf(old, _state);
        if (effects.HasFlag(NoteDeckEffects.Flush))
        {
            Store?.Flush();
        }

        if (effects.HasFlag(NoteDeckEffects.Expand))
        {
            NoteDeck.Expanding(this);
        }

        var sheetHadKey = _sheet?.HasKey == true;
        if (effects.HasFlag(NoteDeckEffects.Hide) || effects.HasFlag(NoteDeckEffects.ReleaseKey))
        {
            // 浮到屏幕上去了的当场收（同 mac liftedID：这一份不露出来），别的淡掉
            _sheet?.HideQuietly(animated && !_lifting);
            if (!animated)
            {
                _spareSheet?.HideQuietly(animated: false);
            }

            // 键盘还给这会儿在用的程序，不是打开便签那一刻的（固定着的便签开着时人会在几个程序之间来回）：我们自己的浮层不算，
            // 人在全部便签、设置窗口里时留在那扇窗口（mac returnKeyboard 只让面板放手，回到哪由此刻的前台定）。
            // 浮到屏幕上去的不还：键盘交给浮出去的那张，还回去再抢回来会被系统的前台锁拦住
            if (sheetHadKey && !_lifting)
            {
                Foreground.Restore(HotKeyBlocker.FrontBefore);
            }
        }

        if (effects.HasFlag(NoteDeckEffects.Focus) && _state.OpenId is { } id)
        {
            OpenSheet(id);
        }
        else if (_state.Phase == NoteDeckPhase.Open && _state.OpenId is { } same)
        {
            // 换了设置、大小：位置跟上
            _sheet?.Place(Pixels(SheetFrame()), same);
        }

        if (_state.Phase == NoteDeckPhase.Rest)
        {
            // 标签滑回边外、淡掉，0.14 s 后窗口收走（R108）；被叫停时当场收走
            _column?.Conceal(animated: !_suspending);
            _preview?.Hide(animated);
            IdleReclaimer.Schedule();
        }

        UpdateWatching();
        UpdatePill();
        Render();
    }

    /// <summary>只在比「收回」多出来的时候看鼠标（扇着、开着、「+N」展开着、拖着）：「一直展开」静置的那一列不跑计时器（空闲 CPU 为 0）。
    /// 那一列上有动静时（Activity）再起。</summary>
    private void UpdateWatching()
    {
        if (_state.Phase != NoteDeckPhase.Rest && (_state.IsExpanded || _state.ShowsAll || _state.IsDragging))
        {
            StartWatching();
        }
        else
        {
            StopWatching();
        }
    }

    private void UpdatePill()
        => _pill?.SetShown(_state.Phase == NoteDeckPhase.Rest && !_covered && !_aside, animated: !_covered && !_aside && !_suspending);

    /// <summary>重画标签列（扇着、开着时露出来）、摆预览卡。标签列那扇透明的窗比标签宽 ColumnRoom、上下各多 ColumnBleed（装探出、斜着的角和阴影）。</summary>
    private void Render()
    {
        if (_state.Phase == NoteDeckPhase.Rest || _covered || _aside)
        {
            // 被全屏盖住、长截图时让开、被叫停：当场收走；平常收回带动画（Conceal 自己认正在收的）
            var animated = !_covered && !_aside && !_suspending;
            _column?.Conceal(animated);
            _preview?.Hide(animated);
            return;
        }

        var layout = Layout();
        var top = ColumnTop(layout);
        var frame = NoteDeckLayout.ColumnFrame(
            _panel, _edge, top - NoteDeckLayout.ColumnBleed, layout.ColumnHeight + 2 * NoteDeckLayout.ColumnBleed, layout.ColumnWidth);
        _column ??= new NoteDeckColumnWindow(this);
        _column.Render(layout, Pixels(frame));
        if (_previewId is { } preview && Store?.Book.Find(preview) is { } note)
        {
            // 离屏幕边「标签宽 + 10」、顶对着那张标签的顶（同 mac；不按标签列那扇窗的宽算，热区朝里那侧才留得住 20，R108 审查）
            var index = Tabs.ToList().FindIndex(item => item.Id == preview);
            _preview ??= new NoteDeckPreviewWindow(this);
            _preview.Show(note, Pixels(layout.PreviewFrame(_panel, _edge, top, index)));
        }
        else
        {
            _preview?.Hide();
        }
    }

    private RectD SheetFrame(NoteDeckLayout? layout = null)
    {
        layout ??= CurrentLayout;
        return NoteDeckLayout.NoteFrame(_panel, _edge, NoteTop(layout), NoteSize(layout), layout.TabWidth);
    }

    private void OpenSheet(string id)
    {
        _summonedFrom = default;

        // 开着一条、再点另一张标签：旧的那张 0.10 s 淡掉，新的那张整张从边上出来（mac 一条便签一块视图，.id(note.id)）
        if (_sheet is { NoteId: { } shown } leaving && shown != id)
        {
            _sheet = _spareSheet;
            _spareSheet = leaving;
        }

        _sheet ??= new NoteDeckSheetWindow(this);
        _sheet.Place(Pixels(SheetFrame()), id);
        _sheet.Present(_takesKey);
        // 新的那张先拿走前台，旧的再走：反过来的话前台会先落到别的程序上一下
        _spareSheet?.HideQuietly(animated: !_aside && !_covered);
    }

    // ---- 标签上的动作（标签列的窗口调）----

    /// <summary>快捷键叫出来的、还扇着。</summary>
    public bool IsSummoned => _summoned;

    /// <summary>快捷键叫出来（N5）：扇出、那一列拿键盘；先不停在哪一张上，↓ 从第一张起、↑ 从最后一张起（同 mac）。</summary>
    public void Summon()
    {
        _summonedFrom = PInvoke.GetForegroundWindow();
        Activity();
        // 有程序全屏盖着时快捷键照样叫得出来（mac 那一列的窗口带 fullScreenAuxiliary；「一直展开」又没开「盖在全屏程序上」的除外）。
        // 这一列一拿到键盘，前台就是我们自己、不再算盖着；收回去键盘还给那个程序，看前台的那一下（CheckFullScreen）再算回来
        if (!NoteDeck.Options.AlwaysFanned)
        {
            _covered = false;
        }

        Send(NoteDeckEvent.PillEntered(dragKeyDown: false, allowed: true));
        if (_state.Phase != NoteDeckPhase.Fanned || Tabs.Count == 0)
        {
            return;
        }

        _summoned = true;
        _column?.TakeKeys();
        Log.Info("notes.deck-summoned");
    }

    /// <summary>
    /// 叫出来的那一列上按了键（mac handleFanKey）：↑↓ 在标签间挪、转圈（停着的那张同鼠标悬停的样子，开着悬停预览就出预览卡），
    /// Enter 打开停着的那张，Esc、Ctrl+W 收回。认了返回 true。
    /// </summary>
    public bool ColumnKey(Windows.System.VirtualKey key)
    {
        if (_state.Phase != NoteDeckPhase.Fanned)
        {
            return false;
        }

        var ids = Tabs.Select(note => note.Id).ToList();
        switch (key)
        {
            case Windows.System.VirtualKey.Up or Windows.System.VirtualKey.Down when ids.Count > 0:
                var step = key == Windows.System.VirtualKey.Down ? 1 : -1;
                var at = _hovered is { } current ? ids.IndexOf(current) : -1;
                var next = ids[at >= 0 ? (at + step + ids.Count) % ids.Count : step > 0 ? 0 : ids.Count - 1];
                _hoverTimer?.Stop();
                _hovered = next;
                _column?.MarkKeyed(next);
                if (_options.ShowsPreview)
                {
                    SetPreview(next);
                }

                Activity();
                return true;
            case Windows.System.VirtualKey.Enter when _hovered is { } id && ids.Contains(id):
                _column?.MarkKeyed(null);
                TapTab(id);
                return true;
            case Windows.System.VirtualKey.Escape:
            case Windows.System.VirtualKey.W when NoteDeckUi.KeyDown(0x11 /* VK_CONTROL */):
                Dismiss();
                return true;
            case (Windows.System.VirtualKey)188 when NoteDeckUi.KeyDown(0x11 /* Ctrl + , */):
                _summonedFrom = default;
                Dismiss();
                ShellRuntime.Instance?.ShowSettingsItem("notes.fontSize");
                return true;
        }

        return false;
    }

    /// <summary>那一列丢了键盘（点了别的程序）：叫出来的、还扇着的跟着收回（mac onResignKey）；点的是自己的窗口（右键菜单）不收。</summary>
    public void ColumnDeactivated()
    {
        if (!_summoned || _state.Phase != NoteDeckPhase.Fanned || MenuOpen || ProbeHold || Foreground.IsOurs(Foreground.Get()))
        {
            return;
        }

        _summonedFrom = default;
        _column?.MarkKeyed(null);
        Send(NoteDeckEvent.Dismiss);
        _summoned = false;
    }

    /// <summary>用键盘收回：那一列（连打开着的便签）一起收，键盘还给叫出来之前的程序。「一直展开」时那一列还在、键盘照样还。</summary>
    public void Dismiss()
    {
        var from = _summoned ? _summonedFrom : default;
        _summoned = false;
        _summonedFrom = default;
        _column?.MarkKeyed(null);
        Send(NoteDeckEvent.Dismiss);
        if (from != default)
        {
            PInvoke.SetForegroundWindow(from);
        }
    }

    /// <summary>正开着的这条浮到屏幕上去了：这一叠里的当场收掉，不淡出（同一条便签不留两个正文框）。</summary>
    public void Lift()
    {
        _lifting = true;
        try
        {
            Send(NoteDeckEvent.Close);
        }
        finally
        {
            _lifting = false;
        }
    }

    /// <summary>点了一张标签：打开它；打开着的就是它 = 关（回到扇出）。它正浮在屏幕上：把浮着的那张叫到前面。</summary>
    public void TapTab(string id)
    {
        Activity();
        if (NoteFloats.IsFloating(id))
        {
            NoteFloats.Float(id, from: null, dragging: false);
            return;
        }

        Send(NoteDeckEvent.Tab(id));
    }

    /// <summary>鼠标进出一张标签：停一会儿出预览卡（「悬停即打开」开着时是打开），离开一会儿收。</summary>
    public void Hover(string id, bool inside)
    {
        if (_state.Phase != NoteDeckPhase.Fanned)
        {
            return;
        }

        Activity();
        if (!inside)
        {
            if (_hovered != id)
            {
                return;
            }

            _hovered = null;
            if (_previewId is not null)
            {
                After(PreviewLinger, () => SetPreview(null));
            }
            else
            {
                _hoverTimer?.Stop();
            }

            return;
        }

        if (!NoteDeck.CanFan())
        {
            return;
        }

        _hovered = id;
        if (_options.OpensOnHover)
        {
            After(HoverOpenDelay, () => OpenFromHover(id));
        }
        else if (_options.ShowsPreview && _previewId != id)
        {
            After(PreviewDelay, () => SetPreview(id));
        }
        else
        {
            _hoverTimer?.Stop();
        }
    }

    /// <summary>悬停够久了：打开，但不拿键盘（点进正文才拿）。浮在屏幕上的那条不开。</summary>
    private void OpenFromHover(string id)
    {
        if (!NoteDeck.CanFan() || _state.Phase != NoteDeckPhase.Fanned || NoteFloats.IsFloating(id))
        {
            return;
        }

        _takesKey = false;
        try
        {
            Send(NoteDeckEvent.Tab(id));
        }
        finally
        {
            _takesKey = true;
        }
    }

    /// <summary>鼠标进出预览卡：停在卡上就不收。</summary>
    public void HoverPreview(bool inside)
    {
        Activity();
        _hoverTimer?.Stop();
        if (!inside && _previewId is not null)
        {
            After(PreviewLinger, () => SetPreview(null));
        }
    }

    private void SetPreview(string? id)
    {
        if (_previewId == id)
        {
            return;
        }

        _previewId = id;
        Activity();
        Render();
    }

    private void ClearHover()
    {
        _hoverTimer?.Stop();
        _hovered = null;
        if (_previewId is not null)
        {
            _previewId = null;
            _preview?.Hide(animated: !_suspending);
        }
    }

    private void After(TimeSpan delay, Action work)
    {
        _hoverWork = work;
        if (_hoverTimer is null)
        {
            _hoverTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _hoverTimer.IsRepeating = false;
            _hoverTimer.Tick += (_, _) =>
            {
                if (_state.Phase == NoteDeckPhase.Fanned)
                {
                    _hoverWork?.Invoke();
                }
            };
        }

        _hoverTimer.Stop();
        _hoverTimer.Interval = delay;
        _hoverTimer.Start();
    }

    /// <summary>拖动排序开始 / 结束（标签列的窗口调；落到第几格由它按 DragTarget 算好）。</summary>
    public void DragBegan()
    {
        ClearHover();
        Send(NoteDeckEvent.DragBegan);
    }

    public void DragEnded(string id, int from, int target)
    {
        Send(NoteDeckEvent.DragEnded);
        if (target != from)
        {
            Store?.Move(id, target);
        }
    }

    /// <summary>「+」：建一条（有本机建的空白便签就用它）并在这叠里打开。</summary>
    public void Create()
    {
        if (Store is { } store)
        {
            OpenCreated(store.BlankOrNew().Id);
        }
    }

    /// <summary>
    /// 在这叠里打开刚建的那条（全局动作「新建便签」也走这里，mac open(created:)）。它本来就开着（复用的空白便签）时状态没变、键盘却可能
    /// 在别的程序里（在那边按的快捷键）：照样拿前台、焦点放进正文。复用的那条正浮在屏幕上：叫到前面就行。
    /// </summary>
    public void OpenCreated(string id)
    {
        if (NoteFloats.IsFloating(id))
        {
            NoteFloats.Float(id, from: null, dragging: false);
            return;
        }

        var wasOpen = _state.OpenId == id;
        Send(NoteDeckEvent.Created(id));
        if (wasOpen)
        {
            _sheet?.Present(takesKey: true);
        }
    }

    /// <summary>鼠标进了药丸 / 点了药丸。altDown：按着 Alt（要拖药丸，不扇出）。</summary>
    public void PillEntered(bool altDown)
    {
        if (_covered)
        {
            return;
        }

        Send(NoteDeckEvent.PillEntered(altDown, NoteDeck.CanFan()));
        Activity();
    }

    /// <summary>有动静（4 秒没动静才收回）。</summary>
    public void Activity()
    {
        _lastActivity = Now;
        UpdateWatching();
    }

    // ---- 打开的便签（它的窗口调）----

    /// <summary>键盘关（Esc、Ctrl+W）= 连那一列一起收回；鼠标关（关闭钮）= 回到那一列。</summary>
    public void CloseSheet(bool byKeyboard) => Send(byKeyboard ? NoteDeckEvent.Dismiss : NoteDeckEvent.Close);

    /// <summary>这扇窗丢了前台：只有开着的那扇算数（换了标签、正淡掉的那扇把前台交出去不算）。</summary>
    public void SheetDeactivated(NoteDeckSheetWindow sheet)
    {
        if (ReferenceEquals(sheet, _sheet))
        {
            SheetDeactivated();
        }
    }

    /// <summary>打开的便签失去了前台（点了别处）：没固定的收起。clicked：Watch 看到在别处点了一下。</summary>
    public void SheetDeactivated(bool clicked = false)
    {
        if (ProbeHold || _state.Phase != NoteDeckPhase.Open)
        {
            return;
        }

        var pressed = (GetAsyncKeyState(LaunchSteal.PrimaryButton) & 0x8000) != 0;
        // 前台换成了自己的浮层（剪贴板面板、启动器、翻译浮窗……）、选文件的对话框：不收——从它们粘回这条便签要它还在（第 8 批）。
        // 设置、全部便签、截图历史这些普通窗口：点了它们才算点别处（mac isOutside），快捷键、菜单叫出来的不算
        var front = Foreground.Get();
        IntPtr handle = front;
        if (Foreground.IsOurs(front) && (!(clicked || pressed) || RunningProcesses.IsPanel(handle) || RunningProcesses.IsDialog(handle)))
        {
            return;
        }

        // 别的程序里左键正按着：先不收，等松开再判（mac installMonitors，第四轮体检 U4）——从资源管理器、浏览器往开着的便签里拖图，
        // 按下的那一下在别的程序里，按下就收的话图还没拖到便签就没了。挪开过、松在这叠上的都不收，只有在别处点了一下才收
        if (pressed)
        {
            PInvoke.GetCursorPos(out var cursor);
            Press(new PointD(cursor.X, cursor.Y));
            return;
        }

        Send(NoteDeckEvent.ClickedOutside(Current?.IsPinned ?? false));
    }

    /// <summary>在别的程序里按下了左键（物理像素）：松开前看得勤一点，松开那一刻就判。</summary>
    private void Press(PointD at)
    {
        _press = at;
        if (_watch is { } watch)
        {
            watch.Interval = PressInterval;
        }
    }

    /// <summary>浮到屏幕上（操作菜单的「浮在屏幕上」、按住头部拖出去）：从它现在的位置浮出去，这叠里的收掉（NoteFloats.Float 里 Release）。</summary>
    public void FloatOpen(bool dragging)
    {
        if (_state.OpenId is not { } id || _sheet is null)
        {
            return;
        }

        NoteFloats.Float(id, _sheet.Frame, dragging, _edge, _sheet.Sheet.Editor.Selection);
    }

    // ---- 看着：离开热区、4 秒没动静、没拿键盘的便签点了别处 ----

    private void StartWatching()
    {
        if (_watch is null)
        {
            _watch = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _watch.Interval = WatchInterval;
            _watch.Tick += (_, _) => Watch();
        }

        if (!_watch.IsRunning)
        {
            _lastActivity = Now;
            _outsideSince = 0;
            _buttonWasDown = true;
            _press = null;
            _watch.Interval = WatchInterval;
            _watch.Start();
        }
    }

    private void StopWatching() => _watch?.Stop();

    private void Watch()
    {
        if (_state.Phase == NoteDeckPhase.Rest || !(_state.IsExpanded || _state.ShowsAll || _state.IsDragging))
        {
            StopWatching();
            return;
        }

        if (ProbeHold)
        {
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        if ((cursor.X, cursor.Y) != _lastCursor)
        {
            _lastCursor = (cursor.X, cursor.Y);
            if (IsInside(cursor.X, cursor.Y))
            {
                // 叫出来的：鼠标进来过一次以后照鼠标的规矩（mac pointerMoved）
                _summoned = false;
                Activity();
            }
        }

        var inside = IsInside(cursor.X, cursor.Y);
        var now = Now;
        if (_state.Phase == NoteDeckPhase.Fanned && !MenuOpen && !_state.IsDragging)
        {
            if (inside || _summoned)
            {
                _outsideSince = 0;
            }
            else if (_outsideSince == 0)
            {
                _outsideSince = now;
            }
            else if (now - _outsideSince >= (long)NoteDeckState.LeaveDelay.TotalMilliseconds)
            {
                Send(NoteDeckEvent.Left);
                return;
            }

            // 快捷键叫出来的：按键之间多给些工夫看（还是会收，mac idleWait）
            if (now - _lastActivity >= (long)NoteDeckState.IdleDelay.TotalMilliseconds * (_summoned ? 3 : 1))
            {
                Send(NoteDeckEvent.Idle);
                return;
            }
        }

        // 没拿键盘的便签（悬停打开的、点过别处的）：看左键在别处按下，松开时再判（最低那一位：上次看过之后按过，快速的一下也认得）
        var primary = LaunchSteal.PrimaryButton;
        var key = GetAsyncKeyState(primary);
        var down = (key & 0x8000) != 0;
        // 右键、中键按下就判：只有左键可能是在往便签里拖东西（mac installMonitors）。每一趟都读，免得留着很早以前的那一下
        var others = GetAsyncKeyState(primary ^ 0x03 /* 另一颗：VK_LBUTTON ↔ VK_RBUTTON */) | GetAsyncKeyState(0x04 /* VK_MBUTTON */);
        if (_state.Phase == NoteDeckPhase.Open && _sheet?.HasKey != true)
        {
            if ((others & 0x8001) != 0 && !inside)
            {
                SheetDeactivated(clicked: true);
            }

            var point = new PointD(cursor.X, cursor.Y);
            if (_press is null && !_buttonWasDown && (down || (key & 1) != 0) && !inside)
            {
                Press(point);
            }

            if (_press is { } press && !down)
            {
                _press = null;
                _watch!.Interval = WatchInterval;
                var moved = NoteFloatLayout.Moved(new PointD(press.X / _scale, press.Y / _scale), new PointD(point.X / _scale, point.Y / _scale));
                if (!moved && !inside)
                {
                    SheetDeactivated(clicked: true);
                }
            }
        }
        else if (_press is not null)
        {
            _press = null;
            _watch!.Interval = WatchInterval;
        }

        _buttonWasDown = down;
    }

    /// <summary>鼠标在热区（标签列四周 20、预览卡出着时连它）、药丸、打开的便签上。物理像素。</summary>
    private bool IsInside(int x, int y)
    {
        var point = new PointD(x / _scale, y / _scale);
        var layout = CurrentLayout;
        var zone = NoteDeckLayout.HotZone(_panel, _edge, ColumnTop(layout), layout.ColumnHeight, layout.TabWidth, _previewId is not null);
        if (NoteGeometry.Contains(zone, point))
        {
            return true;
        }

        return _state.Phase == NoteDeckPhase.Open && NoteGeometry.Contains(SheetFrame(layout), point);
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);
}
