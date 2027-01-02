// 晾衣绳（PLAN-v35 D4，用户 2026-12-06 拍板「做」；照 mac Screenshot/Clothesline.swift，提交 758ba482 起的晾衣绳四批、08d64efc、
// e9a4e2a8、10921d2b；PLAN-v42 R217 R218 照 mac 2026-12-09 重做 b489ebd7 c5d7a93b 5c6a4d5a c4fc7d0a 和 4e49d698）：
// 设置 › 截图「截完图放哪」选「挂到晾衣绳上」时，截完的图（截图、长截图、录屏、录音、GIF）挂到鼠标所在那块屏顶上的一排里，
// 手边常备几张——拖出去、单击拷贝、双击改标注、右键存储 / 共享 / 钉图 / 固定 / 全部存储。它和角落缩略图二选一。
// 挂的就是截图历史里的那几条（mac 拍板 B2：这里只记「挂着」这一笔，取下不动历史；历史里删掉的跟着取下）。挂着的、固定的编号记在这台电脑的
// 设置里（ClotheslinePegged / ClotheslineKept，不导出不同步），重新打开、更新之后挂回去；关掉截图、换了落点才清，退出不清（mac 4e49d698）。
// 最多 8 张、屏幕窄时按宽度减，超了最旧的没固定的自动取下（还在历史里）；固定的排最前、挂最左、挤不掉，只剩固定的挂不下时新截图不往上挂。
// 排法在 Core 的 ClotheslineLayout（每张挂哪一边第一次定下、按编号错落、挂在绳子的弧线下面），动作在 Core 的 ClotheslineMotion（滑、摆、
// 绳子起伏的那几根弹簧）。绳子、弹簧夹、正在摆 / 正在取下的卡画在盖在卡片上面的分层窗口里（ClotheslineLayer，块 4 复查 C1 C2）。
// 什么时候出来：挂上一张时出来亮 2.5 秒；鼠标在屏幕最上沿停住一会儿——哪一段、停多久在 设置 › 截图 里改（PLAN-v50，默认左半边、0.3 秒），
// 停住 = 挪不到 6 DIP，在最上沿按过鼠标的这一趟不出、出着的也收，菜单开着不出；全局快捷键「晾衣绳」（默认不设键）出来 / 收起。出来是从屏幕顶边上面
// 受重力掉下来、到位一沉一弹、挂着的左右交替晃一下，收起是往上滑回去（0.2 s 缓入，mac D5）；系统关了动画效果时直接出现 / 消失。
// 屏幕上面接着别的屏、顶上有任务栏时照样掉 / 滑，卡片小窗裁到工作区里（块 4 复查 C11）。挂上来那张摆一下、拷贝时轻晃、补位滑过去被带着晃（C2）。
// 鼠标离开这一排满 0.4 秒收起；只在鼠标所在的那块屏上，换屏跟过去；截图遮罩、长截图、状态屏开着，或者别的程序全屏占着那块屏时不出来。
// 指针停在一张卡上 0.4 秒、最近 1 秒没按过键、指针下面真是这张卡、键盘不在本程序别的窗口里时临时挂键（mac HoverKeyPanel，KeyActivity）：Ctrl+C 拷贝、Ctrl+S 存储、Esc 收起，空格看大图、Backspace / Delete 取下、
// Ctrl+Z 挂回刚取下的（mac 第 3 批）；取下、开着大图时键先留着，指针离开这一排才撤（不然紧跟的 Ctrl+Z、第二下 Backspace 落进前台程序）。
// 和 mac 不一样（MAC-DIFF）：每张卡是一扇不透明的 DWM 小窗（ClotheslineCard），静止时不歪（只在摆的那一两秒画进分层窗口里转）；
// 出来的触发是屏幕最上沿（Windows 没有菜单栏）；Windows 多一个「全部存储」；截完图从选区飞上来（用户 2026-12-15 定
// PLAN-v42 Q1 照 mac 飞：ShotToss，落到那一帧交接 TryHandOff）；不飞的（关了动画效果、录屏开着、转出来的文件）挂上去那一下那儿往下砸、卡片摆一下（mac 不飞的那条路）。录屏时分层窗口不出来（它进录屏，卡片不进），那几秒没有绳子。
// ponytail: 挂着东西时每 150 ms（出来时 100 ms）看一眼指针在哪——Windows 没有「只听移动、不吞点击」的办法：贴在顶边的感应条会吃掉
// 最大化窗口顶上那一行的点击（标签页、右上角的关闭），低级鼠标钩子又要单独的线程；什么都没挂时不跑。要省就换成钩子线程。
// ponytail: 收着时那几扇小窗留着（再出来不用重建，8 张也就几 MB）；取下、停掉时才关。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal static partial class Clothesline
{
    public const int CopyKeyId = 960;
    public const int SaveKeyId = 961;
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
    private static readonly Dictionary<string, (RectD Spot, int Side)> Places = new();

    /// <summary>正往下坠的取下来的卡（取下那一刻起；坠完关掉）。</summary>
    private static readonly List<Leaver> Leaving = new();

    /// <summary>
    /// 正在摆的卡的快照（分层窗口拿它转着画；停下来就扔，下次摆再拍）、正在拍的、拍不成的（这一次摆就不转了，停了再说），
    /// 拍好以后要做的（挂上来那一下、拷贝那一晃：等快照好了再起摆，不然先正着露一下再一下子歪过去）。
    /// </summary>
    private static readonly Dictionary<ClotheslineCard, CanvasBitmap> Faces = new();

    private static readonly HashSet<ClotheslineCard> Capturing = new();
    private static readonly HashSet<ClotheslineCard> FaceFailed = new();
    private static readonly Dictionary<ClotheslineCard, List<Action>> AfterFace = new();

    /// <summary>每张卡上一帧画成什么样（取下的那一刻从这里接着往下坠）。</summary>
    private static readonly Dictionary<string, ClotheslineLayerCard> Drawn = new();

    /// <summary>
    /// 正从选区飞过来、还没交给绳子的那几张（mac incoming，2026-12-15 照 mac 飞）：已经在 Pegged 里、排的时候占着位置，绳子上不画它；
    /// 值是原图的像素尺寸（历史还没记好时排法要它）。历史记好了卡片窗口先建好、藏着（Conceal），落到了再交接。
    /// </summary>
    private static readonly Dictionary<string, (int Width, int Height)> Incoming = new();

    /// <summary>飞着的那几张：飞行窗口、落到时的速度（像素 / 秒，还没落到是 null）、结果角标、落在哪块屏。</summary>
    private static readonly Dictionary<string, Toss> Tossing = new();

    /// <summary>拷贝时左右轮着晃（mac nudgeLeft）。</summary>
    private static bool _nudgeLeft;

    /// <summary>录屏开着：分层窗口藏着（它进录屏、卡片不进）。</summary>
    private static bool _layerOff;

    private static bool _keysSubscribed;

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

    /// <summary>指针在设的那一段上开始停的那一刻和那一点（收着时算停够没有；挪远了换成新的一点、重新计时）。</summary>
    private static long? _edgeSince;
    private static (int X, int Y) _edgeAt;

    /// <summary>在屏幕最上沿按过鼠标（去点标签页、关闭按钮、拖窗口）：指针离开那一条之前不出（mac clickedMenuBar）。</summary>
    private static bool _pressedOnEdge;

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
    private static double _liftHeight;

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

    /// <summary>截图自检：挂着的每张卡的窗口。</summary>
    internal static List<IntPtr> CardHandlesForProbe => Cards.Values.Select(card => card.Hwnd).ToList();

    /// <summary>
    /// --clothesline-screen-test：每张卡的窗口、卡片该多大（物理像素）、是不是正画在分层窗口里转，和分层窗口这一帧把它画在哪
    /// （没转的框、绕哪一点、转了多少；DIP，原点 = 工作区左上）；正往下坠的也算。
    /// </summary>
    internal static List<(string Id, IntPtr Hwnd, int Width, int Height, bool Turning, ClotheslineLayerCard? Drawn)> CardsForProbe
        => Cards.Select(pair => (pair.Key, pair.Value))
            .Concat(Leaving.Select(leaver => ("leaving", leaver.Card)))
            .Select(pair => (pair.Item1, pair.Item2.Hwnd, pair.Item2.CardSize.Width, pair.Item2.CardSize.Height, Faces.ContainsKey(pair.Item2),
                Drawn.TryGetValue(pair.Item1, out var drawn) ? drawn : (ClotheslineLayerCard?)null))
            .ToList();

    /// <summary>--motion-screen-test（pin 那几段）：最左边那张卡。</summary>
    internal static ClotheslineCard? CardForProbe => Cards.Values.MinBy(card => card.AppWindow.Position.X);

    /// <summary>--clothesline-screen-test：出来着没有。</summary>
    internal static bool ShownForProbe => _shown;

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
    /// 挂不上（历史关着、截图关着、挂满了固定的）返回 false，调用方当「都不要」（同 mac shotLanding）。
    /// </summary>
    /// <param name="storing">边飞边做的拷贝 / 存储（ShotFeedback）：成了是 ""（拷贝）或存到的路径，没成是 null、那张不留；没给就是拷好了。</param>
    public static bool Peg(byte[] png, PixelBounds origin, Task<string?>? storing = null)
    {
        var display = Displays.AtPoint((origin.Left + origin.Right) / 2, (origin.Top + origin.Bottom) / 2);
        if (!CanHang || !HasRoom(display))
        {
            return false;
        }

        storing ??= Task.FromResult<string?>(string.Empty);
        if (!Fly(ShotHistory.ReservedIdFor(png), png, WindowShadowShot.Framed(png, origin, display.Scale), display, storing))
        {
            _ = PegStoredAsync(png, display, storing);
        }

        return true;
    }

    /// <summary>不飞的：拷好、存好了再等它记进历史、挂上；没成的不挂。</summary>
    private static async Task PegStoredAsync(byte[] png, Displays.Display display, Task<string?> storing)
    {
        if (await storing is { } result)
        {
            WhenRecorded(() => ShotHistory.IdFor(png), display, result);
        }
    }

    /// <summary>截图所在那块屏上绳子这会儿露不出来（别的程序全屏占着）：挂上了也看不见，结果要另外说一声。</summary>
    public static bool CoveredAt(PixelBounds origin)
        => Suppressed(Displays.MonitorBoundsAt((origin.Left + origin.Right) / 2, (origin.Top + origin.Bottom) / 2));

    /// <summary>
    /// 从选区飞上来（用户 2026-12-15 拍板 PLAN-v42 Q1「照 mac 飞过去」，mac shotLanding + expect + FlyCard toss）：起飞这一刻就把这张算进挂着的
    /// （占着位置、不画），绳子先掉下来等着、别的卡让开，飞行卡片（ShotToss）沿弹道落到给它留的位置，落到那一帧交给绳子（TryHandOff）。
    /// 长截图飞开头那一屏，刚录完的飞最后一帧 / 波形图（mac 同，PLAN-v50）。
    /// 不飞、照原来那样记好了再挂：关了动画效果、录屏开着（飞行窗口会进录屏）、历史没给这份图定编号、这块屏被挡着。
    /// </summary>
    private static bool Fly(string? reserved, byte[] png, PixelBounds origin, Displays.Display display, Task<string?> storing)
    {
        if (Motion.Reduced || _layerOff || reserved is not { } id || origin.Width <= 0 || origin.Height <= 0 ||
            ShotHistory.Instance is not { } history)
        {
            return false;
        }

        // 录屏的封面不一定是 PNG：读不出头里的宽高时按录的那一块（比例一样）
        var pixels = PngSize(png) ?? (origin.Width, origin.Height);
        var monitor = Displays.MonitorBoundsAt(display.Work.Left + display.Work.Width / 2, display.Work.Top + display.Work.Height / 2);
        if (Suppressed(monitor))
        {
            return false;
        }

        Incoming[id] = pixels;
        Pegged.Remove(id);
        Pegged.Add(id);
        Trim(display);
        _holdUntil = Environment.TickCount64 + ClotheslineLayout.PegHoldMs;
        Watch();
        Present(display, arriving: null);
        if (!Places.ContainsKey(id))
        {
            // 这块屏上一张都挂不下它：当没飞，照原来那样
            Incoming.Remove(id);
            Pegged.Remove(id);
            return false;
        }

        Log.Info($"clothesline.toss count={Pegged.Count}");
        var toss = new Toss(display, storing);
        Tossing[id] = toss;
        _ = LaunchAsync(id, png, origin, toss);
        _ = StoredAsync(id, toss);
        // 历史记好了：卡片窗口先建好、藏着、拍好快照，落到了就交接；15 秒还记不上就取下（mac placeholderLimit）
        WhenRecorded(() => history.Find(id) is not null ? id : null, display, then: Recorded, gaveUp: () =>
        {
            if (Incoming.ContainsKey(id))
            {
                Unpeg(id);
            }
        });
        return true;
    }

    /// <summary>边飞边拷 / 存的有结果了：没成的取下来（mac abandon）；成了、已经交给绳子的这时补角标，还在路上的等交接（TryHandOff）。</summary>
    private static async Task StoredAsync(string id, Toss toss)
    {
        if (await toss.Storing is null)
        {
            Unpeg(id);
        }
        else if (!Tossing.ContainsKey(id) && Cards.TryGetValue(id, out var card) && ShowResult(toss, card, hold: Faces.ContainsKey(card)))
        {
            Tray.Pop();
        }
    }

    private static async Task LaunchAsync(string id, byte[] png, PixelBounds origin, Toss toss)
    {
        var flight = await ShotToss.FlyAsync(png, origin, Scale, () => LandingFor(id), velocity => Landed(id, velocity));
        if (flight is null)
        {
            // 飞不起来（图解不出、显卡不给）：当它已经落到、速度 0，记好了直接挂上
            Landed(id, default);
            return;
        }

        if (Tossing.TryGetValue(id, out var still) && still == toss)
        {
            toss.Flight = flight;
        }
        else
        {
            flight.Cancel();
        }
    }

    /// <summary>飞着的那张这一刻落在哪（屏幕物理像素）：给它留的位置，x 跟着它那根弹簧（别的卡取下、换位置时跟着挪），y 加上绳子此刻的起伏。</summary>
    private static ShotToss.Landing? LandingFor(string id)
    {
        if (!Incoming.ContainsKey(id) || !Places.TryGetValue(id, out var place))
        {
            return null;
        }

        var scale = Scale;
        var rest = place.Spot;
        var x = Springs.X(id) ?? rest.X;
        var pin = x + rest.Width / 2 + ClotheslineLayout.Clip(id) * rest.Width;
        var (from, to) = ClotheslineLayout.Segment(place.Side, _widthDip);
        var offset = Springs.Offset(pin, place.Side, from, to) - Springs.Lifted;
        // 和绳子上那张的窗口同样取整（Apply）：落到那一帧一个像素都不差
        return new ShotToss.Landing(
            _display.Work.Left + Math.Round(x * scale), _display.Work.Top + Math.Round(rest.Y * scale),
            MonitorLayout.Pixels(rest.Width, scale), MonitorLayout.Pixels(rest.Height, scale), Math.Round(offset * scale));
    }

    /// <summary>历史记好了（飞着的那张）：卡片窗口建好、藏着、记下结果角标（落到以后弹）、先拍快照；已经落到了就交接。</summary>
    private static void Recorded(string id)
    {
        if (!Tossing.TryGetValue(id, out var toss))
        {
            return;
        }

        toss.Recorded = true;
        if (_shown)
        {
            Present(_display, arriving: null);
        }

        if (Cards.TryGetValue(id, out var card))
        {
            ShowResult(toss, card, hold: !_layerOff && !Motion.Reduced);
        }

        TryHandOff(id);
    }

    /// <summary>落到了（ShotToss 在落到那一帧调；飞不起来的速度是 0）。</summary>
    private static void Landed(string id, VectorD velocity)
    {
        if (Tossing.TryGetValue(id, out var toss))
        {
            toss.Velocity = velocity;
            TryHandOff(id);
        }
    }

    /// <summary>
    /// 交给绳子（mac catchCard）：落到了、历史记好了、卡片的快照拍好了（摆的时候画它）才交——这一帧起绳子上那张摆在飞行卡片最后一帧那儿、
    /// 正着，带着落到时的速度起摆、往下砸绳子（Springs.Catch），卡片窗口露出来（转着时被分层窗口里的快照盖住），飞行窗口当场藏掉。
    /// 还差哪样就等哪样（飞行卡片停在落点上跟着绳子）。绳子这会儿收着（飞的时候被收起过）就直接摆出来，不再掉一次。
    /// </summary>
    private static void TryHandOff(string id)
    {
        if (!Tossing.TryGetValue(id, out var toss) || toss.Velocity is not { } velocity || !toss.Recorded || !Incoming.ContainsKey(id))
        {
            return;
        }

        if (!_shown)
        {
            Present(toss.Display, arriving: null, falls: false);
            if (!_shown)
            {
                // 这会儿不让露面（又按了截图、开着标注窗口、全屏程序在前台）：先算挂着的，下次出来就在绳子上；飞行卡片当场收，
                // 不收的话没有人再来收它，一直停在屏幕顶上（mac catchCard）
                Incoming.Remove(id);
                Tossing.Remove(id);
                toss.Flight?.Release();
                Remember();
                return;
            }
        }

        if (!Cards.TryGetValue(id, out var card) || !Places.TryGetValue(id, out var place))
        {
            return;
        }

        ShowResult(toss, card, hold: !_layerOff && !Motion.Reduced);

        // 要摆就先等快照（拍好以后 Capture 再叫一次这里）；拍不成的这次不转
        if (!_layerOff && !Motion.Reduced && !Faces.ContainsKey(card) && !FaceFailed.Contains(card))
        {
            Capture(card, () => TryHandOff(id));
            return;
        }

        Incoming.Remove(id);
        Tossing.Remove(id);
        var scale = Scale;
        var rest = place.Spot;
        Springs.Catch(id, rest.X, ClotheslineLayout.PinX(id, rest), place.Side, velocity.X / scale, velocity.Y / scale);
        _holdUntil = Math.Max(_holdUntil, Environment.TickCount64 + ClotheslineLayout.PegHoldMs);
        Remember();
        Log.Info("clothesline.caught");
        Apply();
        ClotheslineLayer.Raise();
        toss.Flight?.Release();
        StartTicking();
        // 角标跟着这一下弹出来：托盘图标也弹一下（mac badgeShown 的 onShow）；还没拷好的等 StoredAsync
        if (toss.Badged)
        {
            Tray.Pop();
        }
    }

    /// <summary>飞上来的那张的结果角标：拷好、存好了才有，只挂一次。交回这一次挂没挂。</summary>
    private static bool ShowResult(Toss toss, ClotheslineCard card, bool hold)
    {
        if (toss.Result is not { } result || toss.Badged)
        {
            return false;
        }

        toss.Badged = true;
        card.ShowResult(result.Length > 0 ? result : null, hold);
        return true;
    }

    /// <summary>PNG 头里的宽高（IHDR 紧跟在 8 字节签名后面）。</summary>
    private static (int Width, int Height)? PngSize(byte[] png)
    {
        if (png.Length < 24 || png[12] != (byte)'I' || png[13] != (byte)'H' || png[14] != (byte)'D' || png[15] != (byte)'R')
        {
            return null;
        }

        var width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        var height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        return width > 0 && height > 0 ? (width, height) : null;
    }

    /// <summary>飞着的一张（mac FlyCard.Catch 那一份）。</summary>
    private sealed class Toss(Displays.Display display, Task<string?> storing)
    {
        public Displays.Display Display { get; } = display;

        /// <summary>边飞边做的拷贝 / 存储（录制的早存好了，一开始就是完成的）。</summary>
        public Task<string?> Storing { get; } = storing;

        /// <summary>结果角标：拷好的是 ""（✓），存好的、录制的是存到的路径；还没好、没成是 null（不挂）。</summary>
        public string? Result => Storing.IsCompletedSuccessfully ? Storing.Result : null;

        public ShotToss? Flight { get; set; }

        public VectorD? Velocity { get; set; }

        public bool Recorded { get; set; }

        public bool Badged { get; set; }
    }

    /// <summary>录完 / 转完的文件挂得上吗（晾衣绳能用、那块屏还留得出一个位置）：挂不上的调用方当「都不要」。</summary>
    public static bool CanPegFile(PixelBounds? from) => CanHang && HasRoom(DisplayOf(from));

    /// <summary>刚录完的按录的那一块在哪块屏，转出来的按鼠标。</summary>
    private static Displays.Display DisplayOf(PixelBounds? from)
        => from is { } region
            ? Displays.AtPoint((region.Left + region.Right) / 2, (region.Top + region.Bottom) / 2)
            : Displays.AtCursor();

    /// <summary>
    /// 录完 / 转完的文件（ScreenshotCard.PlaceFileAsync）：刚录完的从录的那一块飞上来、带着「存到哪」的角标（mac land(.saved)），
    /// 别的等它进了历史再挂。
    /// 交回飞没飞（飞上来的、正常录完的不用再出提示）。
    /// </summary>
    public static bool PegFile(string path, PixelBounds? from, byte[]? poster, string? id)
    {
        var display = DisplayOf(from);
        if (from is { } region && poster is not null && Fly(id, poster, region, display, Task.FromResult<string?>(path)))
        {
            return true;
        }

        WhenRecorded(
            () => ShotHistory.Instance?.Items.FirstOrDefault(item => string.Equals(item.FilePath, path, StringComparison.OrdinalIgnoreCase))?.Id,
            display);
        return false;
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
    /// 截图是 ""（拷贝的 ✓）或存到的路径（文件夹 + 文件夹名），没飞上来的录制是 null（不出角标，mac 同）。
    /// then：找到了做的事（默认 Hang；飞过来的那张换成 Recorded）；gaveUp：15 秒还没有时做的事（飞过来的那张取下）。
    /// </summary>
    private static void WhenRecorded(
        Func<string?> find, Displays.Display display, string? result = null, Action<string>? then = null, Action? gaveUp = null)
    {
        then ??= found => Hang(found, display, result);
        if (find() is { } id)
        {
            then(id);
            return;
        }

        if (ShotHistory.Instance is not { } history || DispatcherQueue.GetForCurrentThread() is not { } queue)
        {
            return;
        }

        // 用完要放手：两个函数互相拿着它，不放的话每等一次就留下一份（WindowRelease 文件头）
        DispatcherQueueTimer? giveUp = queue.CreateTimer();
        Action? changed = null;
        changed = () =>
        {
            if (find() is { } found)
            {
                history.Changed -= changed;
                giveUp?.Stop();
                giveUp = null;
                then(found);
            }
        };
        giveUp.Interval = TimeSpan.FromSeconds(15);
        giveUp.IsRepeating = false;
        giveUp.Tick += (_, _) =>
        {
            giveUp = null;
            history.Changed -= changed;
            gaveUp?.Invoke();
        };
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
            // 挂上来那一下要摆：角标由分层窗口画在摆着的卡上、照样从 0.4 弹出来（mac 同），摆完了还没到 1.3 秒就换回卡片自己画
            card.ShowResult(result.Length > 0 ? result : null, hold: _shown && !_layerOff && !Motion.Reduced);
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
            // 它要从指针下面挪走了：钮跟着它走一路不对，先收掉，停下来再按指针认（mac keep → syncHover）
            if (_shown && _hovered == card)
            {
                card.SetHover(false);
                Hovered(card, false);
            }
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
        // 还在飞的：飞行卡片当场藏掉，绳子上没画过它，不坠
        if (Incoming.Remove(id))
        {
            falls = false;
        }

        if (Tossing.Remove(id, out var toss))
        {
            toss.Flight?.Cancel();
        }
        // 那儿往上一弹：弹在夹子那一点（卡片此刻的位置 + 夹子偏的那一截，mac release(at: 夹子)）
        if (Places.Remove(id, out var place) && falls)
        {
            var x = Springs.X(id) ?? place.Spot.X;
            Springs.Release(x + place.Spot.Width / 2 + ClotheslineLayout.Clip(id) * place.Spot.Width, place.Side);
        }

        ClotheslineLayerCard? last = Drawn.Remove(id, out var drawn) ? drawn : null;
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
            // 往下坠、淡掉：快照在分层窗口里坠（正在摆的接着用它那张、转着的角度不变；没在摆的现拍一张），拍不成挪小窗
            var leaver = new Leaver { Card = card, Last = (last ?? default) with { Badge = null, Lift = 0 }, Asked = Now, Top = card.AppWindow.Position.Y };
            Leaving.Add(leaver);
            if (_layerOff || last is null)
            {
                leaver.Since = Now;
            }
            else if (Faces.Remove(card, out var face))
            {
                leaver.Face = face;
                leaver.Since = Now;
                card.CloseCard();
            }
            else
            {
                Capture(card);
            }

            StartTicking();
        }
        else
        {
            if (Faces.Remove(card, out var face))
            {
                face.Dispose();
            }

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

        Log.Info($"clothesline.toggle show={!_shown} count={Pegged.Count}");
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
        Drawn.Clear();
        foreach (var toss in Tossing.Values)
        {
            toss.Flight?.Cancel();
        }

        Tossing.Clear();
        Incoming.Clear();
        foreach (var leaver in Leaving)
        {
            leaver.Card.CloseCard();
            leaver.Face?.Dispose();
        }

        Leaving.Clear();
        foreach (var face in Faces.Values)
        {
            face.Dispose();
        }

        Faces.Clear();
        FaceFailed.Clear();
        AfterFace.Clear();
        // 绳子那一层、它在显卡上的画布、夹子缓存都放掉（下次挂上再建）
        ClotheslineLayer.Close();
        KeyActivity.Watch(Owner, false);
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
            order.Select(ClotheslineLayout.Clip).ToList(),
            order.Select(ClotheslineLayout.Hang).ToList());
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var comingOut = !_shown;
        var placed = new HashSet<string>();
        Places.Clear();
        for (var index = 0; index < plan.Cards.Count; index++)
        {
            var id = order[plan.Indices[index]];
            var item = history.Find(id);
            // 飞着的那张历史可能还没记好：照样占着位置（没有卡片窗口），记好了再建
            if (item is null && !Incoming.ContainsKey(id))
            {
                continue;
            }

            var rect = plan.Cards[index];
            var side = plan.Sides[index];
            Sides[id] = side;
            Places[id] = (rect, side);
            Springs.Place(id, rect.X);
            if (id == snap || comingOut || id == arriving)
            {
                Springs.Snap(id);
            }

            placed.Add(id);
            if (item is null)
            {
                continue;
            }

            if (!Cards.TryGetValue(id, out var card))
            {
                card = new ClotheslineCard(item, Kept.Contains(id));
                Cards[id] = card;
            }

            card.Item = item;
            card.Resize(MonitorLayout.Pixels(rect.Width, scale), MonitorLayout.Pixels(rect.Height, scale));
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
        _cardsBottom = display.Work.Top + MonitorLayout.Pixels(plan.Cards.Count == 0 ? 0 : plan.Cards.Max(card => card.Bottom), scale);
        _shown = true;
        _hidingSince = null;
        _edgeSince = null;
        _linger = default;
        // 出来：从工作区顶边上面受重力掉下来（掉的那一截卡片裁掉、绳子在分层窗口外面，上面接着别的屏、顶上有任务栏都不露出来，C11）
        _liftHeight = ClotheslineLayout.FallHeight(width);
        if (comingOut && falls && !Motion.Reduced)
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
            if (!Cards.TryGetValue(id, out var card) || card.AppWindow.IsVisible)
            {
                continue;
            }

            // 飞着的那张：窗口先露出来但整个藏着（Conceal：区域是空的、DWM 不画外框），缩略图读进来、拍得了快照，落到那一帧交接
            if (Incoming.ContainsKey(id))
            {
                card.Conceal();
            }

            if (comingOut && Motion.Reduced)
            {
                // 关了动画效果：不掉、不晃，整张连阴影淡进来 0.12 s（mac D1）
                WindowReveal.WhenDrawn(card, card.Show, fades: true);
            }
            else
            {
                card.Show();
            }

            card.PlaceAgain();
        }

        // 新露出来的小窗在最上面：绳子、夹子那一层提回它们上面
        ClotheslineLayer.Raise();
        KeyActivity.Watch(Owner, true);
        // 挂上来的那张：摆一下、那儿往下砸（mac 不飞的那条路；系统关了动画效果时不摆）
        if (arriving is not null && placed.Contains(arriving) && !Motion.Reduced && Places.TryGetValue(arriving, out var arrived))
        {
            var id = arriving;
            var rest = arrived.Spot;
            Kick(Cards[id], () =>
            {
                if (Places.TryGetValue(id, out var place) && place.Spot == rest)
                {
                    Springs.Catch(id, rest.X, ClotheslineLayout.PinX(id, rest), place.Side);
                }
            });
        }

        StartTicking();
        Watch();
    }

    /// <summary>KeyActivity.Watch 用的「谁在看」。</summary>
    private static readonly object Owner = new();

    /// <summary>收起：往上滑回工作区顶边上面（0.2 s 缓入，mac D5；露到工作区外面的那一截裁掉），滑完才藏；animated 为 false、系统关了动画效果时直接藏。</summary>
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

        KeyActivity.Watch(Owner, false);
        if (animated && !Motion.Reduced)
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
        // 收着时绳子那一层连显卡上的画布一起放掉（再出来重建，几毫秒）
        ClotheslineLayer.Close();
        foreach (var card in Cards.Values)
        {
            card.AppWindow.Hide();
            card.Clip(null, null);
            DropFace(card);
        }
    }

    /// <summary>
    /// 别的功能占着屏幕（截图遮罩、长截图、长图标注窗口、状态屏；mac isCovered 算上标注遮罩，块 4 复查 A18），
    /// 或者别的程序全屏占着这块屏（mac D3：不盖在全屏程序上）。
    /// </summary>
    private static bool Suppressed(WorkArea monitor)
        => ScreenshotSession.IsActive || ScrollingCapture.Active || StatusScreenHost.Active || LongAnnotateWindow.IsOpen ||
           NoticeFullScreen.Covers(monitor);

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
        // 收起的那 0.2 秒弹簧停在那一刻（mac hide 当场停表，整块滑走）
        if (_hidingSince is null)
        {
            Springs.Advance(dt);
        }

        // 取下的那几张往下坠 LeaveDrop、淡掉（mac leaveDrop / leaveDuration）：拍好快照的画在分层窗口里坠、淡；
        // 拍不成（录屏开着、显卡不给）的照旧挪小窗，只坠不淡（窗口淡不了）
        for (var index = Leaving.Count - 1; index >= 0; index--)
        {
            var leaver = Leaving[index];
            if (leaver.Since is not { } since)
            {
                // 还在拍快照：拍得太久（0.3 秒）就不等了，挪小窗
                if (now - leaver.Asked > 0.3)
                {
                    leaver.Since = now;
                }

                continue;
            }

            var t = Math.Min(1, (now - since) / ClotheslineLayout.LeaveSeconds);
            if (t >= 1)
            {
                leaver.Card.CloseCard();
                leaver.Face?.Dispose();
                if (Faces.Remove(leaver.Card, out var stale))
                {
                    stale.Dispose();
                }

                Leaving.RemoveAt(index);
            }
            else if (leaver.Face is null)
            {
                leaver.Card.MoveTo(leaver.Card.AppWindow.Position.X, leaver.Top + (int)Math.Round(ClotheslineLayout.LeaveDrop * ShelfCardRules.EaseIn(t) * Scale));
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
                Apply(lift: ClotheslineLayout.TuckHeight(Springs.Lifted, _liftHeight, t) - Springs.Lifted);
            }
        }

        if (_shown || (!hiding && Leaving.Count > 0))
        {
            Apply();
        }

        if (!hiding && Leaving.Count == 0 && (!_shown || Springs.IsAtRest))
        {
            StopTicking();
            SyncHover();
            // 停下来了：摆完的换回小窗（最后一帧 Apply 已经按停了画过；这里把快照扔掉）。飞着的那张先拍好的留着，落到了就用
            foreach (var card in Faces.Keys.Where(card => !Incoming.ContainsKey(card.Item.Id)).ToList())
            {
                DropFace(card);
            }
        }
    }

    private static double Scale => _display.Scale <= 0 ? 1 : _display.Scale;

    /// <summary>
    /// 按弹簧此刻的样子摆每张卡、画分层窗口：x 是滑的那根；绳子在夹子那一点的高度 = 静止的弧线 + 弹簧的起伏 − 还在上面多高，
    /// 卡片挂在它下面 Hang(id)。在摆、拍好了快照的卡画进分层窗口里绕夹子转，小窗裁成转过的形状（被快照盖住）；
    /// 露在工作区上面的那一截裁掉（出来、收起时，C11）。
    /// </summary>
    private static void Apply(double lift = 0)
    {
        var scale = Scale;
        var left = _display.Work.Left;
        var top = _display.Work.Top;
        // 摆不摆：分层窗口开着（没在录屏）、没关动画效果
        var swings = !_layerOff && !Motion.Reduced;
        var drawn = new List<ClotheslineLayerCard>();
        foreach (var (id, place) in Places)
        {
            if (!Cards.TryGetValue(id, out var card))
            {
                continue;
            }

            var rect = place.Spot;
            var x = Springs.X(id) ?? rect.X;
            var pin = x + rect.Width / 2 + ClotheslineLayout.Clip(id) * rect.Width;
            var rope = RopeY(pin, place.Side, lift);
            var y = rope + ClotheslineLayout.Hang(id);
            // 悬停抬起：以夹子为轴放大一点（mac hoverLift）
            var frame = ClotheslineLayout.Lifted(new RectD(x, y, rect.Width, rect.Height), id, card.LiftAmount);
            var windowX = left + (int)Math.Round(frame.X * scale);
            var windowY = top + (int)Math.Round(frame.Y * scale);
            card.Place(windowX, windowY, MonitorLayout.Pixels(frame.Width, scale), MonitorLayout.Pixels(frame.Height, scale));
            // 还在飞的那张：窗口跟着挪、藏着，绳子那一层不画它、不挖空（飞行卡片在画）
            if (Incoming.ContainsKey(id))
            {
                continue;
            }

            var swinging = swings && Springs.Swinging(id);
            var face = swinging ? FaceFor(card) : null;
            if (!swinging)
            {
                DropFace(card);
            }

            var angle = face is null ? 0 : Springs.Angle(id);
            var drawnCard = new ClotheslineLayerCard(
                frame, pin, rope, pin, y - ClotheslineLayout.HangDrop, angle, PegColor(id), face, 1, card.LiftAmount,
                face is null ? null : card.HeldBadge(Now, scale));
            drawn.Add(drawnCard);
            Drawn[id] = drawnCard;
            card.Clip(
                face is null ? null : Turned(frame, pin, rope, angle, scale, windowX - left, windowY - top),
                windowY < top ? top - windowY : null);
        }

        foreach (var leaver in Leaving)
        {
            if (leaver.Face is null && leaver.Since is null)
            {
                // 还在拍快照：小窗还在原地，照旧挖空
                drawn.Add(leaver.Last with { Face = null, Angle = 0 });
            }
            else if (leaver.Face is { } face && leaver.Since is { } since)
            {
                var t = Math.Clamp((Now - since) / ClotheslineLayout.LeaveSeconds, 0, 1);
                // 往下坠和淡掉是同一条缓入（mac withAnimation(.easeIn(leaveDuration))）
                var gone = ShelfCardRules.EaseIn(t);
                var drop = ClotheslineLayout.LeaveDrop * gone;
                var last = leaver.Last;
                drawn.Add(last with
                {
                    Rect = new RectD(last.Rect.X, last.Rect.Y + drop, last.Rect.Width, last.Rect.Height),
                    PivotY = last.PivotY + drop,
                    PegY = last.PegY + drop,
                    Face = face,
                    Opacity = 1 - gone,
                });
            }
        }

        if (_layerOff)
        {
            // 录屏开着：分层窗口不出来（它进录屏，卡片不进）
            ClotheslineLayer.Hide();
            return;
        }

        var ropes = new List<IReadOnlyList<System.Numerics.Vector2>>();
        for (var side = 0; side < 2; side++)
        {
            var (from, to) = ClotheslineLayout.Segment(side, _widthDip);
            var points = new List<System.Numerics.Vector2>(ClotheslineLayout.RopePoints);
            for (var index = 0; index < ClotheslineLayout.RopePoints; index++)
            {
                var x = from + (to - from) * index / (ClotheslineLayout.RopePoints - 1);
                points.Add(new System.Numerics.Vector2((float)x, (float)RopeY(x, side, lift)));
            }

            ropes.Add(points);
        }

        ClotheslineLayer.Draw(left, top, _widthDip, ClotheslineLayout.PanelHeight(_widthDip), scale, ropes, drawn);
    }

    /// <summary>绳子在 x 处这一帧的高度（这一排里的 DIP）：静止的弧线 + 弹簧的起伏 − 还在上面多高。</summary>
    private static double RopeY(double x, int side, double lift)
    {
        var (from, to) = ClotheslineLayout.Segment(side, _widthDip);
        return ClotheslineLayout.RopeTop + ClotheslineLayout.Drop(x, from, to) + Springs.Offset(x, side, from, to) - Springs.Lifted - lift;
    }

    /// <summary>
    /// 转过 angle（绕 pivot）的卡片往里收 3 DIP 的那一圈（物理像素，相对小窗左上）：小窗裁成它，整个被分层窗口里转着画的快照盖住
    /// （快照是圆角的，收一点免得小窗的直角露出来）。offsetX / offsetY 是小窗左上在这一排里的位置（物理像素）。
    /// </summary>
    private static Point32[] Turned(RectD rect, double pivotX, double pivotY, double angle, double scale, int offsetX, int offsetY)
    {
        const double inset = 3;
        var (sin, cos) = Math.SinCos(angle);
        var corners = new[]
        {
            (rect.X + inset, rect.Y + inset),
            (rect.Right - inset, rect.Y + inset),
            (rect.Right - inset, rect.Bottom - inset),
            (rect.X + inset, rect.Bottom - inset),
        };
        return corners.Select(corner =>
        {
            var dx = corner.Item1 - pivotX;
            var dy = corner.Item2 - pivotY;
            var x = pivotX + dx * cos - dy * sin;
            var y = pivotY + dx * sin + dy * cos;
            return new Point32((int)Math.Round(x * scale) - offsetX, (int)Math.Round(y * scale) - offsetY);
        }).ToArray();
    }

    /// <summary>夹子的颜色：截图强调色（深色那一档，mac Shot.accent），固定着的深灰（mac keptPeg）。</summary>
    private static Windows.UI.Color PegColor(string id) => Kept.Contains(id) ? Theme.Shot.KeptPeg : Theme.Shot.Accent;

    // ---- 快照（摆、取下时分层窗口转着画的那张）

    /// <summary>这张的快照：有就给；没有就去拍（这一帧先不转，照旧是小窗），拍不成的这一次摆就不转了。</summary>
    private static CanvasBitmap? FaceFor(ClotheslineCard card)
    {
        if (Faces.TryGetValue(card, out var face))
        {
            return face;
        }

        if (!FaceFailed.Contains(card))
        {
            Capture(card);
        }

        return null;
    }

    /// <summary>拍一张快照（已经在拍就只记下拍好以后要做的）；拍好、拍不成都把 then 做了、再起表。</summary>
    private static async void Capture(ClotheslineCard card, Action? then = null)
    {
        if (then is not null)
        {
            if (!AfterFace.TryGetValue(card, out var list))
            {
                AfterFace[card] = list = new List<Action>();
            }

            list.Add(then);
        }

        if (Faces.ContainsKey(card) || !Capturing.Add(card))
        {
            if (Faces.ContainsKey(card))
            {
                RunAfterFace(card);
            }

            return;
        }

        var shot = await card.CaptureFaceAsync();
        Capturing.Remove(card);
        var face = shot is { } pixels ? ClotheslineLayer.Face(pixels.Pixels, pixels.Width, pixels.Height) : null;

        // 取下的那张等着它：拍好就关小窗、开始在分层窗口里坠；等太久已经改成挪小窗的，快照用不上了
        if (Leaving.FirstOrDefault(leaver => leaver.Card == card) is { } leaving)
        {
            AfterFace.Remove(card);
            if (leaving.Since is null && face is not null)
            {
                leaving.Face = face;
                leaving.Since = Now;
                card.CloseCard();
            }
            else
            {
                leaving.Since ??= Now;
                face?.Dispose();
            }

            StartTicking();
            return;
        }

        // 已经取下关掉了，或者等拍好时已经摆完、也没人等它：用不上（留着下次摆会是旧的样子）
        if (!Cards.ContainsValue(card) || (!AfterFace.ContainsKey(card) && !Springs.Swinging(card.Item.Id)))
        {
            face?.Dispose();
            AfterFace.Remove(card);
            return;
        }

        if (face is null)
        {
            // 这次不转了：等着跟快照一起摆的结果角标改在卡片上弹
            FaceFailed.Add(card);
            card.ReleaseResult();
        }
        else
        {
            if (Faces.Remove(card, out var old))
            {
                old.Dispose();
            }

            Faces[card] = face;
        }

        RunAfterFace(card);
        StartTicking();
    }

    private static void RunAfterFace(ClotheslineCard card)
    {
        if (AfterFace.Remove(card, out var actions))
        {
            foreach (var action in actions)
            {
                action();
            }
        }
    }

    /// <summary>
    /// 摆完了：快照扔掉（下次摆再拍——这期间卡上的东西可能变了），小窗不裁；画在分层窗口里的结果角标交回卡片自己画（ReleaseResult）。
    /// </summary>
    private static void DropFace(ClotheslineCard card)
    {
        var failed = FaceFailed.Remove(card);
        if (Faces.Remove(card, out var face))
        {
            face.Dispose();
            card.Clip(null, null);
            card.ReleaseResult();
        }
        else if (failed)
        {
            card.ReleaseResult();
        }
    }

    /// <summary>起摆（挂上来、拷贝）：先拍好快照再起（分层窗口没开、关了动画效果时直接起）。</summary>
    private static void Kick(ClotheslineCard card, Action kick)
    {
        if (_layerOff || Motion.Reduced)
        {
            kick();
            StartTicking();
            return;
        }

        Capture(card, () =>
        {
            kick();
            StartTicking();
        });
    }

    /// <summary>录屏开始 / 结束（RecordingHost.Changed）：分层窗口进录屏，录着的时候藏起来，录完画回来。</summary>
    private static void OnRecordingChanged()
    {
        var off = RecordingHost.IsRecording;
        if (off == _layerOff)
        {
            return;
        }

        _layerOff = off;
        if (off)
        {
            ClotheslineLayer.Hide();
            foreach (var card in Faces.Keys.ToList())
            {
                DropFace(card);
            }
        }

        if (_shown)
        {
            Apply();
        }
    }

    /// <summary>正往下坠的一张：上一帧画成什么样、快照（拍好之前是 null）、从哪一刻开始坠（拍快照的时候是 null）。</summary>
    private sealed class Leaver
    {
        public required ClotheslineCard Card { get; init; }

        public required ClotheslineLayerCard Last { get; init; }

        public required double Asked { get; init; }

        public required int Top { get; init; }

        public CanvasBitmap? Face { get; set; }

        public double? Since { get; set; }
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

        // 历史里删掉的跟着取下、改了标注的重读缩略图、录屏开始时分层窗口藏起来（挂着东西时才听）
        if (!_subscribed && ShotHistory.Instance is { } history)
        {
            _subscribed = true;
            history.Changed += OnHistoryChanged;
            history.ThumbnailChanged += OnThumbnailChanged;
            RecordingHost.Changed += OnRecordingChanged;
            _layerOff = RecordingHost.IsRecording;
        }

        // 划词取词发合成 Ctrl+C 之前：临时挂着的键都撤掉（mac HoverKeyPanel.releaseAll，块 4 复查 B8）
        if (!_keysSubscribed)
        {
            _keysSubscribed = true;
            KeyActivity.Released += () => ReleaseKeys(force: true);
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
            RecordingHost.Changed -= OnRecordingChanged;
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
        var pressed = MousePressed();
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
            var onStrip = ClotheslineLayout.OnStrip(cursor.X, cursor.Y, under);
            _pressedOnEdge = onStrip && (_pressedOnEdge || pressed);
            if (!onStrip || _pressedOnEdge || !WantsShow(cursor.X, cursor.Y, under))
            {
                _edgeSince = null;
                return;
            }

            // 停住才算：挪出 6 DIP 换成新的一点、重新计时，沿着上沿划过去不会叫出来
            var display = Displays.AtPoint(cursor.X, cursor.Y);
            if (_edgeSince is not { } since || !ClotheslineLayout.IsResting(cursor.X, cursor.Y, _edgeAt.X, _edgeAt.Y, display.Scale))
            {
                _edgeSince = now;
                _edgeAt = (cursor.X, cursor.Y);
                return;
            }

            if (now - since >= ClotheslineLayout.RevealDelayMs(SettingsService.Current.ClotheslineRevealDelay) && !MenuIsOpen())
            {
                _edgeSince = null;
                Present(display, arriving: null);
            }

            return;
        }

        if (Suppressed(_monitor))
        {
            // 别的功能要占屏幕了：当场让开（mac check 的 hide(animated: false)）
            Hide(animated: false);
            return;
        }

        var monitor = Displays.MonitorBoundsAt(cursor.X, cursor.Y);
        // 出着时在最上沿按了鼠标：人要点的是那里的东西，收起；正有卡片飞过来的不收（它落下来要接住，mac pressed）
        if (pressed && Incoming.Count == 0 && ClotheslineLayout.OnStrip(cursor.X, cursor.Y, monitor))
        {
            _pressedOnEdge = true;
            Hide();
            return;
        }

        // 换屏跟过去：指针到了另一块屏最上沿设的那一段
        if (monitor != _monitor && WantsShow(cursor.X, cursor.Y, monitor))
        {
            Hide(animated: false);
            Present(Displays.AtPoint(cursor.X, cursor.Y), arriving: null, falls: false);
            return;
        }

        // 指针在这一排上、或者在大图上，都算还在（mac：指针在大图上也算还在绳子上）
        var inside = ClotheslineLayout.KeepsOpen(cursor.X, cursor.Y, _monitor, _cardsBottom) || ClotheslinePreview.Contains(cursor.X, cursor.Y, slack: 4);
        // 取下一张、开着大图时留着的键：指针离开这一排和大图才撤
        if (_keysHeld && !inside && _hovered is null)
        {
            ReleaseKeys(force: true);
        }

        // 还亮着、指针在一张卡上、右键菜单开着：不算离开
        if (now < _holdUntil || _hovered is not null || Tossing.Count > 0 || Cards.Values.Any(card => card.MenuOpen))
        {
            _linger = default;
            return;
        }

        if (_linger.Update(inside, now))
        {
            Hide();
        }
    }

    /// <summary>指针在设的那一段上（顶部胶囊占着的那一块不算）。</summary>
    private static bool WantsShow(int x, int y, WorkArea monitor)
        => ClotheslineLayout.WantsShow(x, y, monitor, ClotheslineLayout.Reveal(SettingsService.Current.ClotheslineReveal), NoticeHost.TopSpan);

    /// <summary>
    /// 左右键正按着，或者上一次看以来按过。每一拍都要问（低位「按过」问一次就清掉，不问的话很久以前的一下会算到现在）。
    /// ponytail: 低位别的程序也能清掉，按得比一拍（150 毫秒）还快的那种偶尔漏一下；input 块的低级鼠标钩子起着时可以换成听它。
    /// </summary>
    private static bool MousePressed()
    {
        var left = PInvoke.GetAsyncKeyState(0x01);
        var right = PInvoke.GetAsyncKeyState(0x02);
        return left != 0 || right != 0;
    }

    /// <summary>前台程序的菜单开着（菜单栏、右键、系统菜单）：不出来，免得盖在菜单上（mac menuIsOpen）。自己画菜单的程序（浏览器）看不出来。</summary>
    private static unsafe bool MenuIsOpen()
    {
        var info = new GuiThreadInfo { Size = (uint)sizeof(GuiThreadInfo) };
        // GUI_INMENUMODE | GUI_SYSTEMMENUMODE | GUI_POPUPMENUMODE
        return GetGUIThreadInfo(0, ref info) && (info.Flags & 0x1C) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size;
        public uint Flags;
        public IntPtr Active;
        public IntPtr Focus;
        public IntPtr Capture;
        public IntPtr MenuOwner;
        public IntPtr MoveSize;
        public IntPtr Caret;
        public int CaretLeft;
        public int CaretTop;
        public int CaretRight;
        public int CaretBottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

    /// <summary>
    /// 卡片都停下来了：按指针实际压着哪张重认悬停（mac syncHover）——卡片在不动的指针底下滑走、滑过来时不报进出：固定的那张挪到最前以后
    /// ✕ 和图钉还挂在它身上、补位过来的那张不出。
    /// </summary>
    private static void SyncHover()
    {
        if (!_shown)
        {
            return;
        }

        var under = Cards.Values.FirstOrDefault(card =>
            card.AppWindow.IsVisible && !Incoming.ContainsKey(card.Item.Id) && KeyActivity.IsUnderPointer(card.Hwnd));
        if (under == _hovered)
        {
            return;
        }

        if (_hovered is { } left)
        {
            left.SetHover(false);
            Hovered(left, false);
        }

        if (under is not null)
        {
            under.SetHover(true);
            Hovered(under, true);
        }
    }

    private static void OnHistoryChanged()
    {
        if (ShotHistory.Instance is not { } history)
        {
            return;
        }

        var gone = Pegged.Where(id => history.Find(id) is null && !Incoming.ContainsKey(id)).ToList();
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
                Nudge(item.Id, card);
                break;
            case ShelfCommand.Copy:
                _ = ShotHistoryWindow.CopyAsync(item);
                Nudge(item.Id, card);
                break;
            case ShelfCommand.Save when !recording:
                _ = SaveAsync(item);
                break;
            case ShelfCommand.Share:
                _ = ShareAsync(item, card);
                break;
            case ShelfCommand.Upload:
                _ = ShotHistoryWindow.UploadAsync(item);
                break;
            case ShelfCommand.Pin:
                _ = ShotHistoryWindow.PinAsync(item);
                break;
            case ShelfCommand.Edit:
                // 改标注要开标注窗口：先收起，免得盖在上面
                Hide(animated: false);
                ShotHistoryWindow.Open(item);
                break;
            case ShelfCommand.Open:
                // 打开录屏、截图历史：照平时那样滑走（mac 是指针离开时滑走），不是一整排当场没了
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
                // 做好的那份记进历史后也挂上绳子（mac fc2d046f，用户「mp4 可以挂上，gif 咋没放上去」）
                ShotHistoryWindow.ConvertRecording(item, gif: command == ShelfCommand.Gif, onLine: true);
                break;
            case ShelfCommand.Trim:
                // 修剪窗口是普通窗口：先收起绳子，免得盖在上面（PLAN-v43 R225）
                Hide();
                ShotHistoryWindow.TrimRecording(item, onLine: true);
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
                // 不问，提示上「撤销」放回历史（mac actions.forget）；删了的经 Changed 跟着取下，绳子照旧亮着
                ShotHistoryWindow.Forget(new[] { item });
                break;
        }
    }

    /// <summary>拷贝时那张卡轻晃一下（左右轮着来，mac nudge）；收着、关了动画效果时不晃。</summary>
    private static void Nudge(string id, ClotheslineCard card)
    {
        if (!_shown || Motion.Reduced || !Cards.ContainsValue(card))
        {
            return;
        }

        _nudgeLeft = !_nudgeLeft;
        var angle = (_nudgeLeft ? 1 : -1) * ClotheslineMotion.CopyNudge;
        Kick(card, () => Springs.Nudge(id, angle));
    }

    /// <summary>存储：成品存到截图文件夹（按设置的格式、100% 那些，同截图历史），记进历史。</summary>
    private static async Task SaveAsync(ShotItem item)
    {
        if (await ShotHistoryWindow.OutputAsync(item) is not { } png)
        {
            return;
        }

        if (await ScreenshotOutput.QuickSavePngAsync(png, scale: item.Scale, app: item.Source) is { } path)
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
            NoticeHost.ShowWith(T("文件已经不在了"), string.Empty, NoticeTone.Warning, Glyphs.MissingFolder, null);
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
            if (_keysTimer is null && DispatcherQueue.GetForCurrentThread() is { } queue)
            {
                _keysTimer = queue.CreateTimer();
                _keysTimer.Interval = TimeSpan.FromMilliseconds(HoverKeys.DwellMs);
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

    /// <summary>这扇是晾衣绳自己的卡（前台在它上面不算「键盘在本程序别的窗口里」）。</summary>
    private static bool IsOwnCard(IntPtr hwnd) => Cards.Values.Any(card => card.Hwnd == hwnd);

    private static void TakeKeys()
    {
        if (_hovered is null || !_shown)
        {
            return;
        }

        // 能不能拿（mac HoverKeyPanel.mayTake）：最近 1 秒在别处按过键（只看按键，鼠标移动不算）、指针下面不是这张卡（被别的窗口盖着）、
        // 键盘在本程序别的窗口里（设置、剪贴板面板里正在打字）、正在收起，都先不拿，400 ms 后再看
        if (!KeyActivity.MayTake(_hovered.Hwnd, _hidingSince is null, IsOwnCard))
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
            // Esc 挂进全 App 那一摞（EscapeKey，PLAN-v43 R229）：和倒数、录音待录条谁后挂谁收，撤的时候只拿掉自己的
            _escape = EscapeKey.Push(OnEscape);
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
        foreach (var id in new[] { CopyKeyId, SaveKeyId, PreviewKeyId, BackKeyId, DeleteKeyId, UndoKeyId })
        {
            PInvoke.UnregisterHotKey(hwnd, id);
        }

        EscapeKey.Pop(_escape);
        _escape = null;
    }

    /// <summary>挂在 EscapeKey 那一摞里的标识（没挂上是 null）。</summary>
    private static int? _escape;

    /// <summary>Esc：大图开着时先收大图，不然收起绳子（mac 同）。</summary>
    private static void OnEscape()
    {
        if (!ClotheslinePreview.Close(animated: true))
        {
            Hide();
        }
    }

    /// <summary>一张卡这会儿在屏幕上的框（物理像素；大图从它长出来、缩回它，mac cardFrame）；收着、没有这张时是 null。</summary>
    internal static RectD? FrameOf(string id)
        => _shown && Cards.TryGetValue(id, out var card) && card.AppWindow.IsVisible
            ? new RectD(card.AppWindow.Position.X, card.AppWindow.Position.Y, card.AppWindow.Size.Width, card.AppWindow.Size.Height)
            : null;

    /// <summary>有一张在抬起 / 放下（ClotheslineCard 的弹簧走了一帧）：没在逐帧走的时候照新的大小摆一遍。</summary>
    internal static void CardLifted()
    {
        if (_shown && !_ticking)
        {
            Apply();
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

    /// <summary>空格：看大图。录制的先看文件还在不在（可能在断了的网络盘上，不在界面线程上看），等的时候绳子收了、这张取下了就算了。</summary>
    private static async Task PreviewAsync(ClotheslineCard card)
    {
        if (await ClotheslinePreview.CanShowAsync(card.Item))
        {
            if (!_shown || !Cards.ContainsValue(card))
            {
                return;
            }

            // 摆在绳子那一整排下面：挂着的卡会压住大图的上沿（mac panelFrame.minY）
            ClotheslinePreview.Show(
                card.Item, _display, _display.Work.Top + MonitorLayout.Pixels(ClotheslineLayout.PanelHeight(_widthDip), Scale));
            _keysHeld = true;
            UpdateUndoKey();
        }
        else if (card.Item.Kind != ShotKind.Audio)
        {
            // 文件不在了（mac 同：响一声）；录音本来就没有能看的，不响
            Beep();
        }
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
            case PreviewKeyId:
                if (!ClotheslinePreview.Close(animated: true) && Target() is { } shown)
                {
                    _ = PreviewAsync(shown);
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
        => ShotHistory.Instance?.Find(id) is { } item ? (item.PixelWidth, item.PixelHeight)
            : Incoming.TryGetValue(id, out var pixels) ? pixels : (0, 0);

    /// <summary>按排法的先后（固定的在前）每张的尺寸。</summary>
    private static List<(int Width, int Height)> Sizes() => ClotheslineLayout.Hangable(Pegged, Kept).Select(SizeOf).ToList();

    private static List<int?> SidesOf()
        => ClotheslineLayout.Hangable(Pegged, Kept).Select(id => Sides.TryGetValue(id, out var side) ? side : (int?)null).ToList();

    private static double WidthDip(Displays.Display display)
        => display.Work.Width / (display.Scale <= 0 ? 1 : display.Scale);

    private static void Beep() => MessageBeep(0xFFFFFFFF);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint type);
}
