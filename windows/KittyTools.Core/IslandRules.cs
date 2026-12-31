// 刘海岛（插件，PLAN-v61）的纯规则：两种形态的尺寸、点一下做什么、卡片怎么轮、滑多少算数、快捷动作的先后。
// 规格：mac Shell/Island.swift（几何、滑动）、Island+Notch.swift（notchClick / rotate / swipe）、Island+Board.swift（键盘）、
// HotKeyCenter.swift 的 islandShortcuts / islandOrder / islandOff。期望值配单测 IslandRulesTests。用在 Shell/Notice*.cs、Settings/SettingsWindow.Island.cs。
namespace KittyTools.Core;

/// <summary>点一下（或按快捷键）时岛上是什么（mac Island.Content 里点刘海要分清的那几种）。</summary>
public enum IslandFace
{
    /// <summary>空着，或者两边挂着东西。</summary>
    Rest,

    /// <summary>那一张（快捷动作、暂存、最近的提示）。</summary>
    Board,

    /// <summary>活动的卡片。</summary>
    Card,

    /// <summary>别的提示。</summary>
    Notice,
}

public enum IslandStep
{
    None,

    /// <summary>打开：有活动开最要紧的那张卡片，没有开那一张。</summary>
    Open,

    /// <summary>轮到下一张。</summary>
    Turn,

    Close,
}

public static class IslandRules
{
    public const string Notch = "notch";
    public const string Capsule = "capsule";

    /// <summary>形态的存法（只在 Windows 之间同步）。</summary>
    public static readonly string[] Shapes = { Notch, Capsule };

    /// <summary>画出来的刘海（mac drawnNotch：宽 180、高跟菜单栏；Windows 没有菜单栏，写死 28，和标题栏差不多高、少挡一点）。</summary>
    public const double NotchWidth = 180;
    public const double NotchHeight = 28;

    /// <summary>刘海两边各露多少（mac wing）。</summary>
    public const double Wing = 36;

    /// <summary>第二件事在左边外面另占的一格多宽（mac slotWidth）：放得下 20 的封面、24 的一圈进度。</summary>
    public const double SlotWidth = 30;

    /// <summary>胶囊形态空着时那一小颗。</summary>
    public const double CapsuleWidth = 120;
    public const double CapsuleHeight = 24;

    /// <summary>开着一行最少比刘海宽多少、刘海下面最少多高（mac openSize）。</summary>
    public const double RowExtraWidth = 64;
    public const double RowHeight = 36;

    /// <summary>一瞥（换歌时垂一行）：比刘海宽多少、垂多高（mac glanceSize）。</summary>
    public const double GlanceExtraWidth = 72;
    public const double GlanceHeight = 32;

    /// <summary>那一张的宽（mac boardWidth）和快捷动作一格的宽。</summary>
    public const double BoardWidth = 420;
    public const double ActionWidth = 60;

    /// <summary>停上去鼓起：空着每侧 8、有活动每侧 12，往下都是 5（mac bulge）。</summary>
    public const double RestPeek = 8;
    public const double WingPeek = 12;
    public const double PeekDrop = 5;

    /// <summary>没有东西、没有历史可列时，那一张上最多列几条最近的提示。</summary>
    public const int HistoryLimit = 10;

    /// <summary>键盘叫出来以后这么久没按键就收（mac keyboardGrace）。</summary>
    public const double KeyboardSeconds = 6;

    /// <summary>进行中的提示这么久没做完就缩进刘海两边；这么久没有新进度就收掉（mac tuckDelay / progressStale）。</summary>
    public const double TuckSeconds = 3;
    public const double StaleSeconds = 60;

    /// <summary>轮换里「那一张」的名字（活动的 id 不会是它）。</summary>
    public const string Board = "";

    /// <summary>点刘海（mac notchClick）。</summary>
    public static IslandStep Click(IslandFace face, bool isDoubleClick) => face switch
    {
        // 双击的第二下不算：不然双击 = 打开又收起、或者连翻两张
        _ when isDoubleClick => IslandStep.None,
        IslandFace.Rest => IslandStep.Open,
        IslandFace.Board => IslandStep.Close,
        IslandFace.Card => IslandStep.Turn,
        _ => IslandStep.None,
    };

    /// <summary>
    /// 卡片开着时轮到谁（mac rotate）：活动从要紧到不要紧，轮完是那一张（Board）；那一张上再往下是第一个活动。
    /// 只有那一张、又已经在那一张上时返回 null（不用换）。
    /// </summary>
    public static string? Turn(IEnumerable<CapsuleSlot> slots, string? current, int step = 1)
    {
        var order = CapsuleActivities.Ranked(slots).Select(slot => slot.Id).Append(Board).ToList();
        if (order.Count == 1)
        {
            return current == Board ? null : Board;
        }

        var index = order.IndexOf(current ?? Board);
        if (index < 0)
        {
            return order[0];
        }

        return order[((index + step) % order.Count + order.Count) % order.Count];
    }

    /// <summary>
    /// 两指推了多远（mac pull 的手感）：路程一半以内一比一，过了一半打对折，最多到头。travel 是展开前后差多高。
    /// </summary>
    public static double Pulled(double points, double travel)
    {
        if (travel <= 0 || points <= 0)
        {
            return 0;
        }

        var half = travel / 2;
        return Math.Min(points <= half ? points : half + (points - half) / 2, travel);
    }

    /// <summary>松手时算不算数：推过一半，或者甩得够快（≥ 600 点/秒）又推了 8% 以上。</summary>
    public static bool Commits(double pulled, double travel, double pointsPerSecond)
        => travel > 0 && (pulled >= travel / 2 || (pointsPerSecond >= 600 && pulled > travel * 0.08));

    /// <summary>进度条拖着拖着到了头或者尾，上一下还不在那一头（mac hitEnd）：触控板一下。</summary>
    public static bool HitsEnd(double before, double now, double duration)
        => duration > 0 && ((now <= 0 && before > 0) || (now >= duration && before < duration));

    /// <summary>这一下手势算往哪个方向：竖着（开 / 收）要走够 6 点、是横向的 1.5 倍以上；横着（切歌）要走够 36 点、比竖向远。</summary>
    public static bool IsPull(double across, double down) => Math.Abs(down) >= 6 && Math.Abs(down) > Math.Abs(across) * 1.5;

    public static bool IsSkip(double across, double down) => Math.Abs(across) >= 36 && Math.Abs(across) > Math.Abs(down);

    /// <summary>
    /// 刘海两边的东西这一刻要往里挪多少，才贴着形体的边（mac Island.ride）：形体还没长到那么宽时，每侧往中间挪「还差的那一截」；
    /// 形体比它宽（展开成卡片、正从卡片缩回来）不挪；最多挪它自己那么宽（wing）。short：这一侧的边离该在的地方还差多少。
    /// </summary>
    public static double Ride(double wing, double shortBy) => Math.Clamp(shortBy, 0, wing);

    /// <summary>
    /// 指针在这个横坐标上归不归第二件（mac activity(at:in:)）：第二件在左边那一格时是那一格（鼓着再加那一圈），占着右边时是右边那一截。
    /// left / right 是形体的两条边。
    /// </summary>
    public static bool OnSecond(double x, double left, double right, SecondPlace place, bool peeking)
    {
        var grow = peeking ? WingPeek : 0;
        return place switch
        {
            SecondPlace.Slot => x < left + SlotWidth + grow,
            SecondPlace.Right => x > right - Wing - grow,
            _ => false,
        };
    }

    /// <summary>
    /// 停在这个横坐标上算不算要自动展开（mac hoverExpands）：左边算；右边算，除非是正在播放（那一截是播放 / 暂停钮）；中间的刘海也算，
    /// 除非「点刘海打开」关着（notch）。
    /// </summary>
    public static bool HoverExpands(double x, double left, double right, bool onMedia, double slot, bool notch)
        => x > right - Wing - WingPeek ? !onMedia : x < left + slot + Wing + WingPeek || notch;

    /// <summary>「显示在」的存法（同 mac islandDisplay 的 main / all；Windows 没有刘海屏，没有 notched 那一档）。</summary>
    public const string MainDisplay = "main";
    public const string AllDisplays = "all";
    public static readonly string[] DisplayPlaces = { MainDisplay, AllDisplays };

    /// <summary>
    /// 「所有显示器」时岛这会儿归哪一块（mac pickHome）：正开着就不动，否则指针在的那块、原来的那块、第一块（主显示器）。
    /// pointer / current 是第几块，−1 = 不在里面。一块都没有是 −1。
    /// </summary>
    public static int PickHome(int count, int current, int pointer, bool stays)
        => stays && current >= 0 && current < count ? current
            : pointer >= 0 && pointer < count ? pointer
            : current >= 0 && current < count ? current
            : count > 0 ? 0 : -1;

    /// <summary>键盘换选中的一格（到头绕回去）；还没选中时不管往哪边都是第一个（mac moved）。</summary>
    public static int Move(int selected, int step, int count)
        => count <= 0 ? -1 : selected < 0 ? 0 : ((selected + step) % count + count) % count;

    /// <summary>滚动的歌名：字比框多出多少（不到 1 当放得下：量出来的宽度有零头；mac IslandMarquee.overflow）。</summary>
    public static double MarqueeOverflow(double text, double box) => box > 0 && text - box >= 1 ? text - box : 0;

    /// <summary>
    /// 滚一个来回：停 1.5 秒 → 每秒 30 滚到尾 → 停 1.5 秒 → 滚回来。total 是一共几秒，leave / tail / back 是开始滚、到尾、往回滚各在几成的地方。
    /// </summary>
    public static (double Total, double Leave, double Tail, double Back) MarqueeBeat(double overflow)
    {
        var travel = overflow / 30;
        var total = 2 * (1.5 + travel);
        return (total, 1.5 / total, 0.5, (3 + travel) / total);
    }

    /// <summary>滚了 seconds 秒时往左挪到了多少（MarqueeBeat 的那一条曲线）。</summary>
    public static double MarqueeOffset(double overflow, double seconds)
    {
        var travel = overflow / 30;
        var at = seconds % (2 * (1.5 + travel));
        return at < 3 + travel ? Math.Clamp((at - 1.5) * 30, 0, overflow) : overflow - (at - 3 - travel) * 30;
    }

    /// <summary>那一张上能放的快捷动作，也是没排过时的先后（mac islandShortcuts；动作名是 Windows 的）。</summary>
    public static readonly IReadOnlyList<string> Actions = new[] { "screenshot", "ocr", "screenshotTranslate", "record", "audioRecord", "noteCapture" };

    /// <summary>存的先后（一行一个）：不认识的、重复的丢掉，没排过的补在后面。</summary>
    public static List<string> Order(string? stored)
    {
        var listed = Lines(stored).Where(Actions.Contains).Distinct(StringComparer.Ordinal).ToList();
        return listed.Concat(Actions.Where(action => !listed.Contains(action))).ToList();
    }

    public static HashSet<string> Off(string? stored)
        => Lines(stored).Where(Actions.Contains).ToHashSet(StringComparer.Ordinal);

    /// <summary>关掉的按固定先后写，免得开开关关在同步里来回算成不一样。</summary>
    public static string StoreOff(IReadOnlySet<string> off) => string.Join('\n', Actions.Where(off.Contains));

    /// <summary>mac 那边的动作名（识字、录屏两边叫法不同）：同步时一行一行换，不认识的原样留着。</summary>
    public static string ToMac(string stored) => Rename(stored, ("ocr", "recognizeText"), ("record", "screenRecord"));

    public static string FromMac(string stored) => Rename(stored, ("recognizeText", "ocr"), ("screenRecord", "record"));

    private static string Rename(string stored, params (string From, string To)[] names)
        => string.Join('\n', Lines(stored).Select(line => names.FirstOrDefault(name => name.From == line).To ?? line));

    private static string[] Lines(string? stored)
        => (stored ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
