// 晾衣绳（PLAN-v35 D4，用户 2026-12-06 拍板「做」；照 mac Screenshot/Clothesline.swift，提交 758ba482 起的晾衣绳四批、08d64efc、
// e9a4e2a8、10921d2b）：设置 › 截图「截完图放哪」选「挂到晾衣绳上」时，截完的图（截图、长截图、录屏、录音、GIF）挂到鼠标所在那块屏
// 顶上的一排里，手边常备几张——拖出去、单击拷贝、双击改标注、右键存储 / 共享 / 钉图 / 全部存储。它和角落缩略图二选一。
// 挂的就是截图历史里的那几条（mac 拍板 B2：这里只记「挂着」这一笔，取下不动历史；历史里删掉的跟着取下），不另存数据、不跨重启。
// 最多 8 张、屏幕窄时按宽度减，超了最旧的自动取下（还在历史里）；排法在 Core 的 ClotheslineLayout（纯函数，配单测）。
// 什么时候出来：挂上一张时出来亮 2.5 秒；鼠标停在屏幕最上沿 0.3 秒；全局快捷键「晾衣绳」（默认不设键）出来 / 收起。
// 鼠标离开这一排满 0.4 秒收起；只在鼠标所在的那块屏上，换屏跟过去；截图遮罩、长截图、状态屏开着，或者别的程序全屏占着那块屏时不出来。
// 和 mac 不一样（MAC-DIFF）：没有绳子和物理，每张卡是一扇不透明的 DWM 小窗（ClotheslineCard），排成一条直线；出来的触发是屏幕最上沿
// （Windows 没有菜单栏）；Windows 多一个「全部存储」。
// ponytail: 挂着东西时每 150 ms（出来时 100 ms）看一眼指针在哪——Windows 没有「只听移动、不吞点击」的办法：贴在顶边的感应条会吃掉
// 最大化窗口顶上那一行的点击（标签页、右上角的关闭），低级鼠标钩子又要单独的线程；什么都没挂时不跑。要省就换成钩子线程。
// ponytail: 收着时那几扇小窗留着（再出来不用重建，8 张也就几 MB）；取下、停掉时才关。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32;

namespace KittyTools;

internal static class Clothesline
{
    public const int CopyKeyId = 960;
    public const int SaveKeyId = 961;
    public const int CloseKeyId = 962;

    /// <summary>挂着的历史编号，挂上的先后（先挂上的靠外）。它就是「挂着」那个标记。</summary>
    private static readonly List<string> Pegged = new();

    /// <summary>每张挂着的卡（收着时窗口藏着、不关）。</summary>
    private static readonly Dictionary<string, ClotheslineCard> Cards = new();

    private static DispatcherQueueTimer? _watch;
    private static DispatcherQueueTimer? _keysTimer;
    private static bool _shown;
    private static bool _subscribed;
    private static Displays.Display _display;
    private static WorkArea _monitor;
    private static int _cardsBottom;

    /// <summary>刚挂上 / 刚叫出来：先亮着不收（看得见它落在哪），共享面板开着时也靠它撑 60 秒（同角落缩略图）。</summary>
    private static long _holdUntil;

    /// <summary>指针进了屏幕最上沿那一刻（收着时算停够没有）。</summary>
    private static long? _edgeSince;

    private static ClotheslineLinger _linger;
    private static ClotheslineCard? _hovered;
    private static ClotheslineCard? _keyed;

    /// <summary>截图功能开着、「截完图放哪」选的是晾衣绳。</summary>
    public static bool IsOn => Features.IsOn(Feature.Screenshot) && SettingsService.Current.ShotPlacement == "clothesline";

    /// <summary>此刻挂得上：IsOn，而且截图历史记着（挂的是历史里的条目，历史关着就没有编号）。</summary>
    private static bool CanHang => IsOn && ShotHistory.IsOn && ShotHistory.Instance is not null;

    /// <summary>挂着的截图（录制的不算）：「全部存储」存它们。</summary>
    public static List<ShotItem> PeggedShots()
        => Pegged.Select(id => ShotHistory.Instance?.Find(id)).OfType<ShotItem>()
            .Where(item => !ShotHistoryRules.IsRecording(item.Kind)).ToList();

    /// <summary>
    /// 截完的图（ShotFeedback.Delivered）：等它记进截图历史再挂（记历史不挡出图，ShotHistory.IdFor 在记好之后才认得这份 PNG）。
    /// 挂不上（历史关着、截图关着）返回 false，调用方当「都不要」：右下角闪一下（同 mac shotLanding）。
    /// </summary>
    public static bool Peg(byte[] png, PixelBounds origin)
    {
        if (!CanHang)
        {
            return false;
        }

        var display = Displays.AtPoint((origin.Left + origin.Right) / 2, (origin.Top + origin.Bottom) / 2);
        WhenRecorded(() => ShotHistory.IdFor(png), display);
        return true;
    }

    /// <summary>录完 / 转完的文件（ScreenshotCard.ShowFile）：同样等它进了历史再挂；挂不上返回 false（不出别的卡）。</summary>
    public static bool PegFile(string path)
    {
        if (!CanHang)
        {
            return false;
        }

        WhenRecorded(
            () => ShotHistory.Instance?.Items.FirstOrDefault(item => string.Equals(item.FilePath, path, StringComparison.OrdinalIgnoreCase))?.Id,
            Displays.AtCursor());
        return true;
    }

    /// <summary>找得到就挂；找不到就跟着历史的每次变化再找一次，15 秒还没有就算了（记历史失败）。</summary>
    private static void WhenRecorded(Func<string?> find, Displays.Display display)
    {
        if (find() is { } id)
        {
            Hang(id, display);
            return;
        }

        if (ShotHistory.Instance is not { } history || DispatcherQueue.GetForCurrentThread() is not { } queue)
        {
            return;
        }

        var giveUp = queue.CreateTimer();
        Action? changed = null;
        changed = () =>
        {
            if (find() is { } found)
            {
                history.Changed -= changed;
                giveUp.Stop();
                Hang(found, display);
            }
        };
        giveUp.Interval = TimeSpan.FromSeconds(15);
        giveUp.IsRepeating = false;
        giveUp.Tick += (_, _) => history.Changed -= changed;
        history.Changed += changed;
        giveUp.Start();
    }

    /// <summary>挂一张上去：挂满了最旧的自动取下（还在历史里），出来亮 2.5 秒；新的那张淡入。</summary>
    private static void Hang(string id, Displays.Display display)
    {
        if (!CanHang || ShotHistory.Instance?.Find(id) is null)
        {
            return;
        }

        Pegged.Remove(id);
        Pegged.Add(id);
        Trim(display);
        _holdUntil = Environment.TickCount64 + ClotheslineLayout.PegHoldMs;
        Log.Info($"clothesline.peg count={Pegged.Count}");
        Watch();
        Present(display, arriving: id);
    }

    /// <summary>挂不下的先从最旧的取下来（还在历史里）。</summary>
    private static void Trim(Displays.Display display)
    {
        while (Pegged.Count > 1 && ClotheslineLayout.Fits(Sizes(), WidthDip(display)) < Pegged.Count)
        {
            Close(Pegged[0]);
            Pegged.RemoveAt(0);
        }
    }

    /// <summary>取下（只去掉「挂着」这一笔，历史不动）：那张淡出关掉，剩下的重排；空了就收起。</summary>
    public static void Unpeg(string id)
    {
        if (!Pegged.Remove(id))
        {
            return;
        }

        Close(id);
        if (Pegged.Count == 0)
        {
            Hide();
            Unwatch();
            return;
        }

        if (_shown)
        {
            Present(_display, arriving: null);
        }
    }

    private static void Close(string id)
    {
        if (Cards.Remove(id, out var card))
        {
            if (_hovered == card)
            {
                _hovered = null;
            }

            ReleaseKeys(card);
            card.CloseCard();
        }
    }

    /// <summary>全局快捷键「晾衣绳」：出来 / 收起；上面空着时说一声（不然按了没反应，同 mac toggleClothesline）。</summary>
    public static void Toggle()
    {
        if (Pegged.Count == 0 || !CanHang)
        {
            NoticeHost.Show(T("晾衣绳上没有东西"), T("截完图挂上去（设置 › 截图「截完图放哪」）"), NoticeTone.Normal);
            return;
        }

        if (_shown)
        {
            Hide();
            return;
        }

        _holdUntil = Environment.TickCount64 + ClotheslineLayout.PegHoldMs;
        Present(Displays.AtCursor(), arriving: null);
    }

    /// <summary>停（截图关了、换了落点、历史关了）：收起、取下全部、窗口都关掉。</summary>
    public static void Stop()
    {
        Hide();
        foreach (var id in Pegged.ToList())
        {
            Close(id);
        }

        Pegged.Clear();
        Unwatch();
    }

    // ---- 出来、收起

    private static void Present(Displays.Display display, string? arriving)
    {
        if (Pegged.Count == 0 || ShotHistory.Instance is not { } history)
        {
            return;
        }

        var center = (display.Work.Left + display.Work.Width / 2, display.Work.Top + display.Work.Height / 2);
        var monitor = Displays.MonitorBoundsAt(center.Item1, center.Item2);
        if (Suppressed(monitor))
        {
            return;
        }

        var items = Pegged.Select(history.Find).ToList();
        var plan = ClotheslineLayout.Plan(Sizes(), WidthDip(display));
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var top = display.Work.Top + MonitorLayout.Pixels(ClotheslineLayout.TopMargin, scale);
        var placed = new HashSet<string>();
        for (var index = 0; index < plan.Cards.Count; index++)
        {
            if (items[plan.Indices[index]] is not { } item)
            {
                continue;
            }

            var rect = plan.Cards[index];
            if (!Cards.TryGetValue(item.Id, out var card))
            {
                card = new ClotheslineCard(item);
                Cards[item.Id] = card;
            }

            card.Item = item;
            card.Place(
                display.Work.Left + MonitorLayout.Pixels(rect.X, scale), top,
                MonitorLayout.Pixels(rect.Width, scale), MonitorLayout.Pixels(rect.Height, scale));
            if (item.Id == arriving)
            {
                card.Arrive();
            }

            placed.Add(item.Id);
        }

        // 这块屏上放不下的那几张先藏着（换到宽的屏上再露出来）
        foreach (var (_, card) in Cards.Where(pair => !placed.Contains(pair.Key)))
        {
            card.AppWindow.Hide();
        }

        _display = display;
        _monitor = monitor;
        _cardsBottom = top + MonitorLayout.Pixels(ClotheslineLayout.CardHeight, scale);
        _shown = true;
        _edgeSince = null;
        _linger = default;
        Watch();
    }

    public static void Hide()
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        _hovered = null;
        ReleaseKeys(_keyed);
        if (_watch is not null)
        {
            _watch.Interval = TimeSpan.FromMilliseconds(150);
        }

        foreach (var card in Cards.Values)
        {
            card.SetHover(false);
            card.AppWindow.Hide();
        }

        IdleReclaimer.Schedule();
    }

    /// <summary>别的功能占着屏幕（截图遮罩、长截图、状态屏），或者别的程序全屏占着这块屏（mac D3：不盖在全屏程序上）。</summary>
    private static bool Suppressed(WorkArea monitor)
        => ScreenshotSession.IsActive || ScrollingCapture.Active || StatusScreenHost.Active ||
           NoticeRules.HidesInFullScreen(true, NoticeHost.ForegroundBounds(), monitor, pinned: false);

    // ---- 看指针在哪

    private static void Watch()
    {
        if (_watch is null)
        {
            if (DispatcherQueue.GetForCurrentThread() is not { } queue)
            {
                return;
            }

            _watch = queue.CreateTimer();
            _watch.IsRepeating = true;
            _watch.Tick += (_, _) => Tick();
        }

        _watch.Interval = TimeSpan.FromMilliseconds(_shown ? 100 : 150);
        if (!_watch.IsRunning)
        {
            _watch.Start();
        }

        // 历史里删掉的跟着取下、改了标注的重读缩略图（挂着东西时才听）
        if (!_subscribed && ShotHistory.Instance is { } history)
        {
            _subscribed = true;
            history.Changed += OnHistoryChanged;
            history.ThumbnailChanged += OnThumbnailChanged;
        }
    }

    private static void Unwatch()
    {
        _watch?.Stop();
        _edgeSince = null;
        if (_subscribed && ShotHistory.Instance is { } history)
        {
            _subscribed = false;
            history.Changed -= OnHistoryChanged;
            history.ThumbnailChanged -= OnThumbnailChanged;
        }
    }

    private static void Tick()
    {
        // 换了落点、关了截图或历史：之前挂着的那几张也取下（mac 08d64efc：换成角落的缩略图之后停到菜单栏绳子照样滑下来）
        if (!CanHang)
        {
            Stop();
            return;
        }

        if (Pegged.Count == 0)
        {
            Hide();
            Unwatch();
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        var now = Environment.TickCount64;
        if (!_shown)
        {
            var under = Displays.MonitorBoundsAt(cursor.X, cursor.Y);
            if (!ClotheslineLayout.WantsShow(cursor.X, cursor.Y, under))
            {
                _edgeSince = null;
                return;
            }

            _edgeSince ??= now;
            if (now - _edgeSince.Value >= ClotheslineLayout.ShowDelayMs)
            {
                _edgeSince = null;
                Present(Displays.AtPoint(cursor.X, cursor.Y), arriving: null);
            }

            return;
        }

        if (Suppressed(_monitor))
        {
            Hide();
            return;
        }

        // 换屏跟过去：指针停到另一块屏的最上沿
        var monitor = Displays.MonitorBoundsAt(cursor.X, cursor.Y);
        if (monitor != _monitor && ClotheslineLayout.WantsShow(cursor.X, cursor.Y, monitor))
        {
            Present(Displays.AtPoint(cursor.X, cursor.Y), arriving: null);
            return;
        }

        // 还亮着、指针在一张卡上、右键菜单开着：不算离开
        if (now < _holdUntil || _hovered is not null || Cards.Values.Any(card => card.MenuOpen))
        {
            _linger = default;
            return;
        }

        if (_linger.Update(ClotheslineLayout.KeepsOpen(cursor.X, cursor.Y, _monitor, _cardsBottom), now))
        {
            Hide();
        }
    }

    private static void OnHistoryChanged()
    {
        if (ShotHistory.Instance is not { } history)
        {
            return;
        }

        var gone = Pegged.Where(id => history.Find(id) is null).ToList();
        foreach (var id in gone)
        {
            Unpeg(id);
        }

        // 存过了（MarkSaved）：卡上的菜单要多「在资源管理器中显示」，换成历史里最新的那份
        foreach (var (id, card) in Cards)
        {
            if (history.Find(id) is { } item)
            {
                card.Item = item;
            }
        }
    }

    private static void OnThumbnailChanged(string id)
    {
        if (Cards.TryGetValue(id, out var card))
        {
            card.LoadThumbnail();
        }
    }

    // ---- 卡片上的动作

    /// <summary>卡片上的一个动作（单击、双击、✕、右键菜单、按键都走它）。和截图历史窗口用同一套（ShotHistoryWindow 的那几个）。</summary>
    public static void Perform(ShelfCommand command, ShotItem item, ClotheslineCard card)
    {
        var recording = ShotHistoryRules.IsRecording(item.Kind);
        switch (command)
        {
            case ShelfCommand.Copy when recording:
                ShotHistoryWindow.CopyFile(item);
                break;
            case ShelfCommand.Copy:
                _ = ShotHistoryWindow.CopyAsync(item);
                break;
            case ShelfCommand.Save when !recording:
                _ = SaveAsync(item);
                break;
            case ShelfCommand.Share:
                _ = ShareAsync(item, card);
                break;
            case ShelfCommand.Pin:
                ShotHistoryWindow.Pin(item);
                break;
            case ShelfCommand.Edit:
            case ShelfCommand.Open:
                // 改标注要开截图遮罩 / 长图标注窗口：先收起，免得盖在上面、被拍进冻结画面
                Hide();
                ShotHistoryWindow.Open(item);
                break;
            case ShelfCommand.Reveal:
                ShotHistoryWindow.Reveal(item);
                break;
            case ShelfCommand.History:
                Hide();
                ShotHistoryWindow.ShowWindow();
                break;
            case ShelfCommand.Gif:
            case ShelfCommand.Compress:
                ShotHistoryWindow.ConvertRecording(item, gif: command == ShelfCommand.Gif);
                break;
            case ShelfCommand.Trim:
                // 修剪窗口是普通窗口：先收起绳子，免得盖在上面（PLAN-v43 R225）
                Hide();
                ShotHistoryWindow.TrimRecording(item);
                break;
            case ShelfCommand.SaveAll:
                _ = ShotHistoryWindow.SaveManyAsync(PeggedShots());
                break;
            case ShelfCommand.Unpeg:
                Unpeg(item.Id);
                break;
            case ShelfCommand.Forget:
                // 照历史的规矩问一次：打开历史窗口在那里问（mac 拍板 D2）；删了的经 Changed 跟着取下
                Hide();
                ShotHistoryWindow.ShowWindow(item.Id);
                break;
        }
    }

    /// <summary>存储：成品存到截图文件夹（按设置的格式、100% 那些，同截图历史），记进历史。</summary>
    private static async Task SaveAsync(ShotItem item)
    {
        if (ShotHistoryWindow.Output(item) is not { } png)
        {
            return;
        }

        if (await ScreenshotOutput.QuickSavePngAsync(png, scale: item.Scale) is { } path)
        {
            ShotHistory.Instance?.MarkSaved(item.Id, path);
        }
    }

    /// <summary>共享…：系统的共享面板挂在这张卡上，给拖出去的那一份；之后 60 秒里不收起（面板开着时卡没了，面板也跟着没，同角落缩略图）。</summary>
    private static async Task ShareAsync(ShotItem item, ClotheslineCard card)
    {
        _holdUntil = Environment.TickCount64 + 60_000;
        if (await ShotHistoryWindow.DragFileAsync(item) is not { } path)
        {
            NoticeHost.Show(T("文件已经不在了"), string.Empty, NoticeTone.Warning);
            return;
        }

        ShareSheet.Show(card.Hwnd, new[] { path });
    }

    // ---- 指针停在一张卡上时的键盘（同角落缩略图 PLAN-v26 S5、mac HoverKeyPanel）：停 0.4 秒后临时挂 Ctrl+C 拷贝、Ctrl+S 存储
    // （截图才有）、Esc 收起，移开 / 收起就撤。ponytail: 同角落缩略图，没看「最近没在别处打字」。

    public static void Hovered(ClotheslineCard card, bool inside)
    {
        if (inside)
        {
            _hovered = card;
            if (_keysTimer is null && DispatcherQueue.GetForCurrentThread() is { } queue)
            {
                _keysTimer = queue.CreateTimer();
                _keysTimer.Interval = TimeSpan.FromMilliseconds(400);
                _keysTimer.IsRepeating = false;
                _keysTimer.Tick += (_, _) => TakeKeys();
            }

            _keysTimer?.Start();
            return;
        }

        // 从一张直接挪到相邻那张：后到的「离开」别把新停的那张清掉
        if (_hovered == card)
        {
            _hovered = null;
            _keysTimer?.Stop();
        }

        ReleaseKeys(card);
    }

    private static void TakeKeys()
    {
        if (_hovered is not { } card || !_shown)
        {
            return;
        }

        ReleaseKeys(_keyed);
        _keyed = card;
        var hwnd = HiddenWindow.Hwnd;
        PInvoke.RegisterHotKey(hwnd, CopyKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_CONTROL, 0x43);
        if (!ShotHistoryRules.IsRecording(card.Item.Kind))
        {
            PInvoke.RegisterHotKey(hwnd, SaveKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_CONTROL, 0x53);
        }

        PInvoke.RegisterHotKey(hwnd, CloseKeyId, 0, 0x1B);
    }

    private static void ReleaseKeys(ClotheslineCard? card)
    {
        if (card is null || _keyed != card)
        {
            return;
        }

        _keyed = null;
        var hwnd = HiddenWindow.Hwnd;
        PInvoke.UnregisterHotKey(hwnd, CopyKeyId);
        PInvoke.UnregisterHotKey(hwnd, SaveKeyId);
        PInvoke.UnregisterHotKey(hwnd, CloseKeyId);
    }

    /// <summary>ShellRuntime 的 WM_HOTKEY：是晾衣绳临时挂的那几个键就交给它，返回 true。</summary>
    public static bool HandleKey(int id)
    {
        if (_keyed is not { } card || id is not (CopyKeyId or SaveKeyId or CloseKeyId))
        {
            return false;
        }

        switch (id)
        {
            case CopyKeyId:
                Perform(ShelfCommand.Copy, card.Item, card);
                break;
            case SaveKeyId:
                Perform(ShelfCommand.Save, card.Item, card);
                break;
            default:
                Hide();
                break;
        }

        return true;
    }

    // ---- 几何

    private static List<(int Width, int Height)> Sizes()
        => Pegged.Select(id => ShotHistory.Instance?.Find(id) is { } item ? (item.PixelWidth, item.PixelHeight) : (0, 0)).ToList();

    private static double WidthDip(Displays.Display display)
        => display.Work.Width / (display.Scale <= 0 ? 1 : display.Scale);
}
