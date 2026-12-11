// 晾衣绳（PLAN-v35 D4，用户 2026-12-06 拍板「做」；照 mac Screenshot/Clothesline.swift，提交 758ba482 起的晾衣绳四批、08d64efc、
// e9a4e2a8、10921d2b；PLAN-v42 R217 R218 照 mac 2026-12-09 重做 b489ebd7 c5d7a93b 5c6a4d5a c4fc7d0a 和 4e49d698）：
// 设置 › 截图「截完图放哪」选「挂到晾衣绳上」时，截完的图（截图、长截图、录屏、录音、GIF）挂到鼠标所在那块屏顶上的一排里，
// 手边常备几张——拖出去、单击拷贝、双击改标注、右键存储 / 共享 / 钉图 / 固定 / 全部存储。它和角落缩略图二选一。
// 挂的就是截图历史里的那几条（mac 拍板 B2：这里只记「挂着」这一笔，取下不动历史；历史里删掉的跟着取下）。挂着的、固定的编号记在这台电脑的
// 设置里（ClotheslinePegged / ClotheslineKept，不导出不同步），重新打开、更新之后挂回去；关掉截图、换了落点才清，退出不清（mac 4e49d698）。
// 最多 8 张、屏幕窄时按宽度减，超了最旧的没固定的自动取下（还在历史里）；固定的排最前、挂最左、挤不掉，只剩固定的挂不下时新截图不往上挂。
// 排法在 Core 的 ClotheslineLayout（每张挂哪一边第一次定下、按编号错落），动作在 Core 的 ClotheslineMotion（挪位置的那几根弹簧）。
// 什么时候出来：挂上一张时出来亮 2.5 秒；鼠标停在屏幕最上沿 0.3 秒；全局快捷键「晾衣绳」（默认不设键）出来 / 收起。出来是从屏幕顶边上面
// 受重力掉下来、到位一沉一弹，收起是往上滑回去（0.2 s 缓入，mac D5）；系统关了动画效果时直接出现 / 消失。
// 鼠标离开这一排满 0.4 秒收起；只在鼠标所在的那块屏上，换屏跟过去；截图遮罩、长截图、状态屏开着，或者别的程序全屏占着那块屏时不出来。
// 指针停在一张卡上 0.4 秒临时挂键（mac HoverKeyPanel）：Ctrl+C 拷贝、Ctrl+S 存储、Esc 收起，空格看大图、Backspace / Delete 取下、
// Ctrl+Z 挂回刚取下的（mac 第 3 批）；取下、开着大图时键先留着，指针离开这一排才撤（不然紧跟的 Ctrl+Z、第二下 Backspace 落进前台程序）。
// 和 mac 不一样（MAC-DIFF）：没有绳子、卡片不摆不歪，每张卡是一扇不透明的 DWM 小窗（ClotheslineCard）；出来的触发是屏幕最上沿
// （Windows 没有菜单栏）；Windows 多一个「全部存储」；截完图不从选区飞过来（Windows 的截图不飞，0.1.0 用户定的），挂上去那一下那儿往下砸。
// ponytail: 挂着东西时每 150 ms（出来时 100 ms）看一眼指针在哪——Windows 没有「只听移动、不吞点击」的办法：贴在顶边的感应条会吃掉
// 最大化窗口顶上那一行的点击（标签页、右上角的关闭），低级鼠标钩子又要单独的线程；什么都没挂时不跑。要省就换成钩子线程。
// ponytail: 收着时那几扇小窗留着（再出来不用重建，8 张也就几 MB）；取下、停掉时才关。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal static partial class Clothesline
{
    public const int CopyKeyId = 960;
    public const int SaveKeyId = 961;
    public const int CloseKeyId = 962;
    public const int PreviewKeyId = 963;
    public const int BackKeyId = 964;
    public const int DeleteKeyId = 965;
    public const int UndoKeyId = 966;

    /// <summary>挂着的历史编号，挂上的先后（先挂上的靠外）。它就是「挂着」那个标记。</summary>
    private static readonly List<string> Pegged = new();

    /// <summary>固定着的（按固定的先后；排最前、挂最左、挤不掉）。</summary>
    private static readonly List<string> Kept = new();

    /// <summary>每张挂在哪一边（0 左、1 右）：第一次排时定下，取下一张别的不换边。</summary>
    private static readonly Dictionary<string, int> Sides = new();

    /// <summary>每张挂着的卡（收着时窗口藏着、不关）。</summary>
    private static readonly Dictionary<string, ClotheslineCard> Cards = new();

    /// <summary>每张静止时在这一排里的框（DIP，Y 是错落下去多少），和挂在哪一段。逐帧按它加上弹簧的起伏摆窗口。</summary>
    private static readonly Dictionary<string, (RectD Rest, int Side)> Places = new();

    /// <summary>正往下坠的取下来的卡（取下那一刻起；坠完关掉）。</summary>
    private static readonly List<(ClotheslineCard Card, double Since, int Top)> Leaving = new();

    private static readonly ClotheslineMotion Springs = new();

    private static DispatcherQueueTimer? _watch;
    private static DispatcherQueueTimer? _keysTimer;
    private static bool _shown;
    private static bool _subscribed;
    private static bool _restored;
    private static Displays.Display _display;
    private static WorkArea _monitor;
    private static int _cardsBottom;
    private static double _widthDip;

    /// <summary>刚挂上 / 刚叫出来：先亮着不收（看得见它落在哪），共享面板开着时也靠它撑 60 秒（同角落缩略图）。</summary>
    private static long _holdUntil;

    /// <summary>指针进了屏幕最上沿那一刻（收着时算停够没有）。</summary>
    private static long? _edgeSince;

    private static ClotheslineLinger _linger;
    private static ClotheslineCard? _hovered;

    /// <summary>临时挂着键（指针停在卡上 0.4 秒起）；取下一张、开着大图时留着到指针离开这一排（mac HoverKeyPanel.hold）。</summary>
    private static bool _keysTaken;

    private static bool _keysHeld;

    /// <summary>刚取下的那一张（Ctrl+Z 挂回）。</summary>
    private static ClotheslineTakeDown? _takeDown;

    /// <summary>
    /// 逐帧在走（CompositionTarget.Rendering 挂着）、上一帧的时刻（秒，Stopwatch：TickCount64 粒度约 15.6 ms，60 Hz 下隔十几帧来一次双倍步长、
    /// 120 Hz 屏上隔一帧不动——正是 mac 这次重做要治的「不丝滑」）；收起动画从哪一刻开始（null = 没在收）。
    /// </summary>
    private static bool _ticking;

    private static double _lastFrame;
    private static double? _hidingSince;

    /// <summary>收起要往上滑多高（DIP，屏幕顶上有任务栏时加上它）。</summary>
    private static double _liftHeight = ClotheslineLayout.FallHeight;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>截图功能开着、「截完图放哪」选的是晾衣绳。</summary>
    public static bool IsOn => Features.IsOn(Feature.Screenshot) && SettingsService.Current.ShotPlacement == "clothesline";

    /// <summary>此刻挂得上：IsOn，而且截图历史记着（挂的是历史里的条目，历史关着就没有编号）。</summary>
    private static bool CanHang => IsOn && ShotHistory.IsOn && ShotHistory.Instance is not null;

    /// <summary>挂着的截图（录制的不算）：「全部存储」存它们。</summary>
    public static List<ShotItem> PeggedShots()
        => Pegged.Select(id => ShotHistory.Instance?.Find(id)).OfType<ShotItem>()
            .Where(item => !ShotHistoryRules.IsRecording(item.Kind)).ToList();

    public static bool IsKept(string id) => Kept.Contains(id);

    /// <summary>
    /// 启动时（ShellRuntime，截图历史起来以后）：上次挂着的、固定的挂回去（历史里还在的那几张），先后、固定照旧；不出来不摇（mac 4e49d698）。
    /// 截图关着、落点不是晾衣绳时设置里记的就清掉（同 Stop）。
    /// </summary>
    public static void Restore()
    {
        if (_restored)
        {
            return;
        }

        _restored = true;
        var settings = SettingsService.Current;
        if (!CanHang)
        {
            if (settings.ClotheslinePegged is { Count: > 0 } || settings.ClotheslineKept is { Count: > 0 })
            {
                settings.ClotheslinePegged = null;
                settings.ClotheslineKept = null;
                SettingsService.Save();
            }

            return;
        }

        var history = ShotHistory.Instance!;
        Pegged.AddRange((settings.ClotheslinePegged ?? new()).Where(id => history.Find(id) is not null).Distinct());
        Kept.AddRange((settings.ClotheslineKept ?? new()).Where(Pegged.Contains).Distinct());
        Log.Info($"clothesline.restored count={Pegged.Count} kept={Kept.Count}");
        if (Pegged.Count > 0)
        {
            Watch();
        }
    }

    /// <summary>挂着的、固定的记进这台电脑的设置（跨重启）。</summary>
    private static void Remember()
    {
        var settings = SettingsService.Current;
        settings.ClotheslinePegged = Pegged.Count == 0 ? null : Pegged.ToList();
        settings.ClotheslineKept = Kept.Count == 0 ? null : Kept.ToList();
        SettingsService.Save();
    }

    /// <summary>
    /// 截完的图（ShotFeedback.Delivered）：等它记进截图历史再挂（记历史不挡出图，ShotHistory.IdFor 在记好之后才认得这份 PNG）。
    /// 挂不上（历史关着、截图关着、挂满了固定的）返回 false，调用方当「都不要」：右下角闪一下（同 mac shotLanding）。
    /// </summary>
    public static bool Peg(byte[] png, PixelBounds origin, string? savedPath = null)
    {
        var display = Displays.AtPoint((origin.Left + origin.Right) / 2, (origin.Top + origin.Bottom) / 2);
        if (!CanHang || !HasRoom(display))
        {
            return false;
        }

        WhenRecorded(() => ShotHistory.IdFor(png), display, savedPath ?? string.Empty);
        return true;
    }

    /// <summary>录完 / 转完的文件（ScreenshotCard.ShowFile）：同样等它进了历史再挂；挂不上返回 false（不出别的卡）。</summary>
    public static bool PegFile(string path)
    {
        var display = Displays.AtCursor();
        if (!CanHang || !HasRoom(display))
        {
            return false;
        }

        WhenRecorded(
            () => ShotHistory.Instance?.Items.FirstOrDefault(item => string.Equals(item.FilePath, path, StringComparison.OrdinalIgnoreCase))?.Id,
            display);
        return true;
    }

    /// <summary>
    /// 还给新截图留得出一个位置吗（mac slot 给 nil）：没固定的都能让位，只剩固定的还挂不下一张新的就没有。
    /// ponytail: 新的按一张 16:9 的算、只按这块屏算（mac 同样只按这块屏）。
    /// </summary>
    private static bool HasRoom(Displays.Display display, IReadOnlyList<string>? kept = null)
    {
        var fixedOnes = (kept ?? Kept).Where(Pegged.Contains).ToList();
        if (fixedOnes.Count == 0)
        {
            return true;
        }

        var sizes = fixedOnes.Select(SizeOf).Append((1600, 900)).ToList();
        return ClotheslineLayout.Fits(sizes, WidthDip(display)) > fixedOnes.Count;
    }

    /// <summary>
    /// 找得到就挂；找不到就跟着历史的每次变化再找一次，15 秒还没有就算了（记历史失败）。result：挂上后右上角那枚角标——
    /// 截图是 ""（拷贝的 ✓）或存到的路径（文件夹 + 文件夹名），录制的是 null（不出角标，mac 录制的落地没有角标）。
    /// </summary>
    private static void WhenRecorded(Func<string?> find, Displays.Display display, string? result = null)
    {
        if (find() is { } id)
        {
            Hang(id, display, result);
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
                Hang(found, display, result);
            }
        };
        giveUp.Interval = TimeSpan.FromSeconds(15);
        giveUp.IsRepeating = false;
        giveUp.Tick += (_, _) => history.Changed -= changed;
        history.Changed += changed;
        giveUp.Start();
    }

    /// <summary>
    /// 挂一张上去：挂满了最旧的没固定的自动取下（还在历史里），出来亮 2.5 秒；新的那张那儿往下砸一下，右上角弹出结果角标、停 1.3 s
    /// （mac model.badges）。
    /// </summary>
    private static void Hang(string id, Displays.Display display, string? result = null)
    {
        if (!CanHang || ShotHistory.Instance?.Find(id) is null)
        {
            return;
        }

        Pegged.Remove(id);
        Pegged.Add(id);
        Trim(display);
        Remember();
        _holdUntil = Environment.TickCount64 + ClotheslineLayout.PegHoldMs;
        Log.Info($"clothesline.peg count={Pegged.Count}");
        Watch();
        Present(display, arriving: id);
        if (result is not null && Cards.TryGetValue(id, out var card))
        {
            card.ShowResult(result.Length > 0 ? result : null);
        }
    }

    /// <summary>
    /// 挂不下的先从最旧的没固定的取下来（还在历史里）；keep 是刚挂回的那张（Ctrl+Z）：跳过它，没得挤了就取下它、响一声（mac 同）。
    /// 只剩固定的就不再取。
    /// </summary>
    private static void Trim(Displays.Display display, string? keep = null)
    {
        while (Pegged.Count > 1 && ClotheslineLayout.Fits(Sizes(), WidthDip(display), SidesOf()) < Pegged.Count)
        {
            if (Pegged.FirstOrDefault(id => !Kept.Contains(id) && id != keep) is not { } oldest)
            {
                if (keep is not null && Pegged.Contains(keep))
                {
                    Remove(keep, falls: false);
                    Beep();
                }

                break;
            }

            Remove(oldest, falls: _shown);
        }
    }

    /// <summary>取下（只去掉「挂着」这一笔，历史不动）：那张往下坠、关掉，那儿往上一弹，剩下的滑过去补位；空了就收起。undoable：能 Ctrl+Z 挂回。</summary>
    public static void Unpeg(string id, bool undoable = false)
    {
        var index = Pegged.IndexOf(id);
        if (index < 0)
        {
            return;
        }

        // 历史里删掉别的那张（undoable 为 false）不清掉记着的那张
        _takeDown = undoable
            ? new ClotheslineTakeDown(id, index, Sides.TryGetValue(id, out var side) ? side : null, Kept.IndexOf(id))
            : _takeDown;
        Remove(id, falls: _shown);
        Remember();
        // 取下（✕、右键、Backspace、拖进文件夹）之后键先拿着到指针离开这一排，Ctrl+Z 挂上（不然紧跟的 Ctrl+Z 落进前台程序，mac hold）
        if (undoable && _keysTaken)
        {
            _keysHeld = true;
            UpdateUndoKey();
        }
        if (Pegged.Count == 0)
        {
            // 留着能撤销的那一张时还亮着一会儿（键也留着）：不然紧跟的 Ctrl+Z 落进前台程序
            if (_takeDown is null)
            {
                Hide();
                Unwatch();
            }

            return;
        }

        if (_shown)
        {
            Present(_display, arriving: null);
        }
    }

    /// <summary>Ctrl+Z：刚取下的挂回原来的位置、原来那一边，固定的照旧固定、回到固定的里原来那个位置。没有能撤销的交回 false。</summary>
    public static bool UndoTakeDown()
    {
        if (_takeDown is not { } record || !CanHang || ShotHistory.Instance?.Find(record.Id) is null)
        {
            _takeDown = null;
            return false;
        }

        _takeDown = null;
        Pegged.Remove(record.Id);
        Pegged.Insert(Math.Clamp(record.PeggedIndex, 0, Pegged.Count), record.Id);
        if (record.Side is { } side)
        {
            Sides[record.Id] = side;
        }

        if (record.KeptIndex >= 0 && !Kept.Contains(record.Id))
        {
            Kept.Insert(Math.Clamp(record.KeptIndex, 0, Kept.Count), record.Id);
        }

        var display = _shown ? _display : Displays.AtCursor();
        Trim(display, keep: record.Id);
        Remember();
        if (!Pegged.Contains(record.Id))
        {
            return true;
        }

        Watch();
        Present(display, arriving: record.Id);
        // 挂回之后指针还在这一排：第二下 Ctrl+Z 吞掉、什么都不做（mac 面板还拿着键盘）
        if (_keysTaken)
        {
            _keysHeld = true;
        }

        return true;
    }

    /// <summary>
    /// 固定 / 取消固定（mac 第 3 批）：固定的排最前、挪到左边最外头（原来在右边的直接摆过去、不横穿），夹子深灰；固定了以后新截图没位置了
    /// 就不固定、说一句（ponytail：只按这块屏算）。
    /// </summary>
    public static void SetKept(string id, bool kept)
    {
        if (!Pegged.Contains(id) || Kept.Contains(id) == kept)
        {
            return;
        }

        var display = _shown ? _display : Displays.AtCursor();
        if (kept && !HasRoom(display, Kept.Append(id).ToList()))
        {
            NoticeHost.Show(T("绳子挂满了固定的，先取消固定一张"), string.Empty, NoticeTone.Warning);
            return;
        }

        // 固定的挂最左：原来在右边的直接摆过去（不横穿），原来就在左边的、取消固定的照弹簧滑（mac motion.snap 只在换边时）
        var wasRight = Sides.TryGetValue(id, out var side) && side == 1;
        if (kept)
        {
            Kept.Add(id);
            Sides[id] = 0;
            // 固定的排到最前，挂不下的那张挤掉最旧的没固定的（mac 同）
            Trim(display);
        }
        else
        {
            Kept.Remove(id);
        }

        Remember();
        if (Cards.TryGetValue(id, out var card))
        {
            card.SetKept(kept);
        }

        if (_shown)
        {
            Present(_display, arriving: null, snap: kept && wasRight ? id : null);
        }
    }

    /// <summary>从挂着的里拿掉一张：窗口往下坠（出来着的时候）或直接关掉。</summary>
    private static void Remove(string id, bool falls)
    {
        Pegged.Remove(id);
        Kept.Remove(id);
        Sides.Remove(id);
        // 那儿往上一弹：弹在夹子那一点（卡片此刻的位置 + 夹子偏的那一截，mac release(at: 夹子)）
        if (Places.Remove(id, out var place) && falls)
        {
            var x = Springs.X(id) ?? place.Rest.X;
            Springs.Release(x + place.Rest.Width / 2 + ClotheslineLayout.Clip(id) * place.Rest.Width, place.Side);
        }

        if (!Cards.Remove(id, out var card))
        {
            return;
        }

        if (_hovered == card)
        {
            _hovered = null;
        }

        ClotheslinePreview.CloseIfShowing(id);
        if (falls && !Motion.Reduced && card.AppWindow.IsVisible)
        {
            Leaving.Add((card, Now, card.AppWindow.Position.Y));
            StartTicking();
        }
        else
        {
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

    /// <summary>停（截图关了、换了落点、历史关了）：收起、取下全部、窗口都关掉，设置里记的也清掉。</summary>
    public static void Stop()
    {
        Hide(animated: false);
        foreach (var id in Pegged.ToList())
        {
            Remove(id, falls: false);
        }

        Pegged.Clear();
        Kept.Clear();
        Sides.Clear();
        Places.Clear();
        _takeDown = null;
        Remember();
        Unwatch();
    }

    // ---- 出来、收起

    /// <summary>
    /// 排好、摆上：arriving 是刚挂上的那张（那儿往下砸一下）；snap 是换了边的那张（直接摆过去）；falls 为 false 时出来不再掉一次
    /// （换屏跟过去，mac 是直接挪过去）。
    /// </summary>
    private static void Present(Displays.Display display, string? arriving, string? snap = null, bool falls = true)
    {
        if (Pegged.Count == 0 || ShotHistory.Instance is not { } history)
        {
            return;
        }

        var monitor = Displays.MonitorBoundsAt(display.Work.Left + display.Work.Width / 2, display.Work.Top + display.Work.Height / 2);
        if (Suppressed(monitor))
        {
            return;
        }

        var order = ClotheslineLayout.Hangable(Pegged, Kept);
        var width = WidthDip(display);
        var plan = ClotheslineLayout.Plan(
            order.Select(SizeOf).ToList(), width,
            order.Select(id => Sides.TryGetValue(id, out var side) ? side : (int?)null).ToList(),
            order.Select(ClotheslineLayout.Hang).ToList());
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var comingOut = !_shown;
        var placed = new HashSet<string>();
        Places.Clear();
        for (var index = 0; index < plan.Cards.Count; index++)
        {
            var id = order[plan.Indices[index]];
            if (history.Find(id) is not { } item)
            {
                continue;
            }

            var rect = plan.Cards[index];
            var side = plan.Sides[index];
            Sides[id] = side;
            Places[id] = (rect, side);
            if (!Cards.TryGetValue(id, out var card))
            {
                card = new ClotheslineCard(item, Kept.Contains(id));
                Cards[id] = card;
            }

            card.Item = item;
            // 换了强调色：夹子跟着换（Theme 不通知晾衣绳，每次出来对一遍）
            card.RefreshPeg();
            if (id == arriving)
            {
                // 收着时挂上一张：掉下来的同时这张那儿也砸一下（mac 不飞的那条路）
                Springs.Catch(id, rect.X, rect.X + rect.Width / 2 + ClotheslineLayout.Clip(id) * rect.Width, side);
            }
            else
            {
                Springs.Place(id, rect.X);
                if (id == snap || comingOut)
                {
                    Springs.Snap(id);
                }
            }

            card.Resize(MonitorLayout.Pixels(rect.Width, scale), MonitorLayout.Pixels(rect.Height, scale));
            placed.Add(id);
        }

        Springs.Keep(placed);
        // 这块屏上放不下的那几张先藏着（换到宽的屏上再露出来）
        foreach (var (_, card) in Cards.Where(pair => !placed.Contains(pair.Key)))
        {
            card.AppWindow.Hide();
        }

        _display = display;
        _monitor = monitor;
        _widthDip = width;
        _cardsBottom = display.Work.Top + MonitorLayout.Pixels(
            ClotheslineLayout.TopMargin + ClotheslineLayout.CardHeight + ClotheslineLayout.HangSpread, scale);
        _shown = true;
        _hidingSince = null;
        _edgeSince = null;
        _linger = default;
        // 出来：从屏幕顶边上面受重力掉下来（上面接着别的屏时不掉：掉的那一截会露在那块屏上）；屏幕顶上有任务栏时多掉它那么高，
        // 掉之前、收起之后都藏在屏幕外面，不压在任务栏上露出来
        _liftHeight = ClotheslineLayout.FallHeight + (display.Work.Top - monitor.Top) / scale;
        if (comingOut && falls && !Motion.Reduced && !ScreenAbove(monitor))
        {
            Springs.StartFalling(_liftHeight);
        }

        if (Motion.Reduced)
        {
            Springs.Settle();
        }

        Apply();
        foreach (var id in placed)
        {
            var card = Cards[id];
            if (!card.AppWindow.IsVisible)
            {
                card.Show();
            }

            if (id == arriving)
            {
                card.Arrive();
            }
        }

        StartTicking();
        Watch();
    }

    /// <summary>收起：往上滑回屏幕顶边上面（0.2 s 缓入，mac D5），滑完才藏；animated 为 false、系统关了动画效果、上面接着别的屏时直接藏。</summary>
    public static void Hide(bool animated = true)
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        _hovered = null;
        ClotheslinePreview.Close();
        ReleaseKeys(force: true);
        if (_watch is not null)
        {
            _watch.Interval = TimeSpan.FromMilliseconds(150);
        }

        foreach (var card in Cards.Values)
        {
            card.SetHover(false);
        }

        if (animated && !Motion.Reduced && !ScreenAbove(_monitor))
        {
            _hidingSince = Now;
            StartTicking();
        }
        else
        {
            HideWindows();
        }

        IdleReclaimer.Schedule();
    }

    private static void HideWindows()
    {
        _hidingSince = null;
        Springs.Settle();
        foreach (var card in Cards.Values)
        {
            card.AppWindow.Hide();
        }
    }

    /// <summary>这块屏顶上还接着别的屏（掉下来 / 滑回去的那一截会露在那块屏上）：左、中、右三处都看（上面那块只盖住一边时两头也算）。</summary>
    private static bool ScreenAbove(WorkArea monitor)
        => Displays.IsOnScreen(monitor.Left + 8, monitor.Top - 2) ||
           Displays.IsOnScreen(monitor.Left + monitor.Width / 2, monitor.Top - 2) ||
           Displays.IsOnScreen(monitor.Right - 8, monitor.Top - 2);

    /// <summary>别的功能占着屏幕（截图遮罩、长截图、状态屏），或者别的程序全屏占着这块屏（mac D3：不盖在全屏程序上）。</summary>
    private static bool Suppressed(WorkArea monitor)
        => ScreenshotSession.IsActive || ScrollingCapture.Active || StatusScreenHost.Active ||
           NoticeRules.HidesInFullScreen(true, NoticeHost.ForegroundBounds(), monitor, pinned: false);

    // ---- 逐帧（弹簧、坠下、收起；全静下来就停，Whisker §8）

    private static void StartTicking()
    {
        if (_ticking)
        {
            return;
        }

        _ticking = true;
        _lastFrame = Now;
        CompositionTarget.Rendering += OnFrame;
    }

    private static void StopTicking()
    {
        if (!_ticking)
        {
            return;
        }

        _ticking = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private static void OnFrame(object? sender, object args)
    {
        var now = Now;
        var dt = now - _lastFrame;
        _lastFrame = now;
        Springs.Advance(dt);

        // 取下的那几张往下坠 LeaveDrop、坠完关掉（mac leaveDrop / leaveDuration；窗口淡不了，只坠）
        for (var index = Leaving.Count - 1; index >= 0; index--)
        {
            var (card, since, top) = Leaving[index];
            var t = Math.Min(1, (now - since) / ClotheslineLayout.LeaveSeconds);
            if (t >= 1)
            {
                card.CloseCard();
                Leaving.RemoveAt(index);
            }
            else
            {
                card.MoveTo(card.AppWindow.Position.X, top + (int)Math.Round(ClotheslineLayout.LeaveDrop * t * t * Scale));
            }
        }

        var hiding = false;
        if (_hidingSince is { } hideStart)
        {
            var t = (now - hideStart) / ClotheslineLayout.HideSeconds;
            if (t >= 1)
            {
                HideWindows();
            }
            else
            {
                hiding = true;
                Apply(lift: _liftHeight * t * t);
            }
        }

        if (_shown)
        {
            Apply();
        }

        if (!hiding && Leaving.Count == 0 && (!_shown || Springs.IsAtRest))
        {
            StopTicking();
        }
    }

    private static double Scale => _display.Scale <= 0 ? 1 : _display.Scale;

    /// <summary>按弹簧此刻的样子摆每张卡：x 是滑的那根，y 是静止的错落 + 那一排在夹子那一点的起伏 − 还在上面多高。</summary>
    private static void Apply(double lift = 0)
    {
        var scale = Scale;
        var top = _display.Work.Top + (int)Math.Round(ClotheslineLayout.TopMargin * scale);
        foreach (var (id, place) in Places)
        {
            if (!Cards.TryGetValue(id, out var card))
            {
                continue;
            }

            var x = Springs.X(id) ?? place.Rest.X;
            var clipX = x + place.Rest.Width / 2 + ClotheslineLayout.Clip(id) * place.Rest.Width;
            var (from, to) = ClotheslineLayout.Segment(place.Side, _widthDip);
            var y = place.Rest.Y + Springs.Offset(clipX, place.Side, from, to) - Springs.Lifted - lift;
            card.MoveTo(_display.Work.Left + (int)Math.Round(x * scale), top + (int)Math.Round(y * scale));
        }
    }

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

        PInvoke.GetCursorPos(out var cursor);
        var now = Environment.TickCount64;
        if (Pegged.Count == 0)
        {
            // 最后一张刚取下、还能撤销：指针离开这一排再收
            if (_takeDown is null || !_shown || !ClotheslineLayout.KeepsOpen(cursor.X, cursor.Y, _monitor, _cardsBottom))
            {
                _takeDown = null;
                Hide();
                Unwatch();
            }

            return;
        }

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
            Hide(animated: false);
            Present(Displays.AtPoint(cursor.X, cursor.Y), arriving: null, falls: false);
            return;
        }

        // 大图开着时点了它外面：收大图（mac autoHide .clickOutside）。ponytail: 每 100 ms 看一眼鼠标键的「按过」位，快点一下可能漏
        if (ClotheslinePreview.IsShowing && ((GetAsyncKeyState(0x01) & 0x8001) != 0 || (GetAsyncKeyState(0x02) & 0x8001) != 0) &&
            !ClotheslinePreview.Contains(cursor.X, cursor.Y))
        {
            ClotheslinePreview.Close();
        }

        // 指针在这一排上、或者在大图上，都算还在（mac：指针在大图上也算还在绳子上）
        var inside = ClotheslineLayout.KeepsOpen(cursor.X, cursor.Y, _monitor, _cardsBottom) || ClotheslinePreview.Contains(cursor.X, cursor.Y);
        // 取下一张、开着大图时留着的键：指针离开这一排和大图才撤
        if (_keysHeld && !inside && _hovered is null)
        {
            ReleaseKeys(force: true);
        }

        // 还亮着、指针在一张卡上、右键菜单开着：不算离开
        if (now < _holdUntil || _hovered is not null || Cards.Values.Any(card => card.MenuOpen))
        {
            _linger = default;
            return;
        }

        if (_linger.Update(inside, now))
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
                // 改标注要开截图遮罩 / 长图标注窗口：先收起，免得盖在上面
                Hide(animated: false);
                ShotHistoryWindow.Open(item);
                break;
            case ShelfCommand.Reveal:
                ShotHistoryWindow.Reveal(item);
                break;
            case ShelfCommand.History:
                Hide(animated: false);
                ShotHistoryWindow.ShowWindow();
                break;
            case ShelfCommand.Gif:
            case ShelfCommand.Compress:
                ShotHistoryWindow.ConvertRecording(item, gif: command == ShelfCommand.Gif);
                break;
            case ShelfCommand.SaveAll:
                _ = ShotHistoryWindow.SaveManyAsync(PeggedShots());
                break;
            case ShelfCommand.Keep:
            case ShelfCommand.Unkeep:
                SetKept(item.Id, command == ShelfCommand.Keep);
                break;
            case ShelfCommand.Unpeg:
                Unpeg(item.Id, undoable: true);
                break;
            case ShelfCommand.Forget:
                // 照历史的规矩问一次：打开历史窗口在那里问（mac 拍板 D2）；删了的经 Changed 跟着取下
                Hide(animated: false);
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

    // ---- 指针停在一张卡上时的键盘（同角落缩略图 PLAN-v26 S5、mac HoverKeyPanel）：停 0.4 秒后临时挂键，移开 / 收起就撤。
    // ponytail: 同角落缩略图，没看「最近没在别处打字」。

    public static void Hovered(ClotheslineCard card, bool inside)
    {
        if (inside)
        {
            // 停到另一张卡上：「先拿着」作废，照常停够再拿（mac 同）
            if (_hovered != card)
            {
                _keysHeld = false;
            }

            _hovered = card;
            _hoveredAt = Environment.TickCount;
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

        ReleaseKeys(force: false);
    }

    private static int _hoveredAt;

    private static void TakeKeys()
    {
        if (_hovered is null || !_shown)
        {
            return;
        }

        // 最近 1 秒在别处打过字（停到卡上之后还有输入）就先不拿，400 ms 后再看（mac HoverKeyPanel.quiet）。
        // ponytail: GetLastInputInfo 也算鼠标移动，指针在卡上一直动就一直不拿；停稳 1 秒照样拿到
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        if (GetLastInputInfo(ref info) && unchecked(Environment.TickCount - (int)info.Time) < 1000 &&
            unchecked((int)info.Time - _hoveredAt) > 0)
        {
            _keysTimer?.Start();
            return;
        }

        var hwnd = HiddenWindow.Hwnd;
        if (!_keysTaken)
        {
            _keysTaken = true;
            // 按住不放的自动重复只认第一下（MOD_NOREPEAT，mac 同）
            PInvoke.RegisterHotKey(hwnd, CopyKeyId, HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x43);
            PInvoke.RegisterHotKey(hwnd, SaveKeyId, HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x53);
            PInvoke.RegisterHotKey(hwnd, CloseKeyId, HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x1B);
            PInvoke.RegisterHotKey(hwnd, PreviewKeyId, HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x20);
            PInvoke.RegisterHotKey(hwnd, BackKeyId, HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x08);
            PInvoke.RegisterHotKey(hwnd, DeleteKeyId, HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x2E);
        }

        UpdateUndoKey();
    }

    /// <summary>
    /// Ctrl+Z 只在有能挂回的那一张、或者刚取下 / 刚挂回、键还先拿着时挂着（没有就不吞前台程序的撤销；拿着的时候第二下吞掉不做事，mac 同）。
    /// </summary>
    private static void UpdateUndoKey()
    {
        var hwnd = HiddenWindow.Hwnd;
        PInvoke.UnregisterHotKey(hwnd, UndoKeyId);
        if (_keysTaken && (_takeDown is not null || _keysHeld))
        {
            PInvoke.RegisterHotKey(hwnd, UndoKeyId, HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_NOREPEAT, 0x5A);
        }
    }

    /// <summary>撤掉临时的键：force 为 false 时，取下过一张、开着大图的先留着（_keysHeld，指针离开这一排时 Tick 再撤）。</summary>
    private static void ReleaseKeys(bool force)
    {
        if (!_keysTaken || (!force && (_keysHeld || ClotheslinePreview.IsShowing)))
        {
            return;
        }

        _keysTaken = false;
        _keysHeld = false;
        var hwnd = HiddenWindow.Hwnd;
        foreach (var id in new[] { CopyKeyId, SaveKeyId, CloseKeyId, PreviewKeyId, BackKeyId, DeleteKeyId, UndoKeyId })
        {
            PInvoke.UnregisterHotKey(hwnd, id);
        }
    }

    /// <summary>键落在哪张卡上：指针停着的那张，没有就认指针底下那张（取下一张后补位滑过来的那张收不到「进入」，mac 同）。</summary>
    private static ClotheslineCard? Target()
    {
        if (_hovered is { } hovered)
        {
            return hovered;
        }

        PInvoke.GetCursorPos(out var cursor);
        return Cards.Values.FirstOrDefault(card => card.AppWindow.IsVisible && card.Contains(cursor.X, cursor.Y));
    }

    /// <summary>ShellRuntime 的 WM_HOTKEY：是晾衣绳临时挂的那几个键就交给它，返回 true。</summary>
    public static bool HandleKey(int id)
    {
        if (!_keysTaken || id is < CopyKeyId or > UndoKeyId)
        {
            return false;
        }

        switch (id)
        {
            case CopyKeyId when Target() is { } card:
                Perform(ShelfCommand.Copy, card.Item, card);
                break;
            case SaveKeyId when Target() is { } card && !ShotHistoryRules.IsRecording(card.Item.Kind):
                Perform(ShelfCommand.Save, card.Item, card);
                break;
            case CloseKeyId:
                // 大图开着时先收大图（mac 同）
                if (!ClotheslinePreview.Close())
                {
                    Hide();
                }

                break;
            case PreviewKeyId:
                if (!ClotheslinePreview.Close() && Target() is { } shown)
                {
                    if (ClotheslinePreview.CanShow(shown.Item))
                    {
                        ClotheslinePreview.Show(shown.Item, _display, _cardsBottom);
                        _keysHeld = true;
                        UpdateUndoKey();
                    }
                    else if (shown.Item.Kind != ShotKind.Audio)
                    {
                        // 文件不在了（mac 同：响一声）；录音本来就没有能看的，不响
                        Beep();
                    }
                }

                break;
            case BackKeyId or DeleteKeyId when Target() is { } card:
                Unpeg(card.Item.Id, undoable: true);
                break;
            case UndoKeyId:
                UndoTakeDown();
                UpdateUndoKey();
                break;
        }

        return true;
    }

    // ---- 几何

    private static (int Width, int Height) SizeOf(string id)
        => ShotHistory.Instance?.Find(id) is { } item ? (item.PixelWidth, item.PixelHeight) : (0, 0);

    /// <summary>按排法的先后（固定的在前）每张的尺寸。</summary>
    private static List<(int Width, int Height)> Sizes() => ClotheslineLayout.Hangable(Pegged, Kept).Select(SizeOf).ToList();

    private static List<int?> SidesOf()
        => ClotheslineLayout.Hangable(Pegged, Kept).Select(id => Sides.TryGetValue(id, out var side) ? side : (int?)null).ToList();

    private static double WidthDip(Displays.Display display)
        => display.Work.Width / (display.Scale <= 0 ? 1 : display.Scale);

    private static void Beep() => MessageBeep(0xFFFFFFFF);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInputInfo info);

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint type);
}
