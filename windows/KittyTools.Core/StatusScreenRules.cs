// 状态屏的纯逻辑（PLAN-v12 N5，照 mac StatusScreen/ExitHold.swift、Passcode.swift 和 StatusScreen.swift 里的静态函数），配单测：
// - ExitHold：退出判断。只按着 Esc（不带 Ctrl / Alt / Shift / Win、不是连发、此刻没有别的键按着）或左键按在退出提示上开始计时，
//   满 2 秒完成；计时中松开、或又来了别的触碰（别的键、修饰键、别的鼠标键）就取消，要松开重按——抹布一把抹过去、猫踩过去都不会退出。
//   滚动不取消。顺带数「触碰」：除了开始按住的那一下，其余按下（不算连发）各算一次，滚动每秒最多算一次。
// - Passcode：退出密码（4–8 位数字）。数字按键位认（扫描码：主键盘那一排和小键盘；不看输入法、键盘布局、NumLock 和 Shift——
//   键盘被拦着的时候换不了输入法，认字符的话布局一变就再也输不对），打满位数当场比；Backspace 删一位，Esc 取消；
//   同一个键 50 ms 内的第二次按下当成同一下；每错满 5 次收起，要重新按住两秒。
// - StatusScreenRules：小字、结束时的一句话、防残影、眼睛探头、字号、提示的位置、不遮屏的胶囊（PLAN-v29 Z1）。
// 时刻都是注入的毫秒（Environment.TickCount64）；坐标是物理像素、原点左上。
namespace KittyTools.Core;

public enum StatusInputKind
{
    KeyDown,
    KeyUp,
    LeftDown,
    LeftUp,

    /// <summary>别的鼠标键（右键、中键、侧键）按下。</summary>
    Touch,
    Scroll,
}

/// <summary>拦下来的一个输入（InputBlock 交给会话）。Key 是虚拟键码，Scan / Extended 是扫描码（密码按键位认）。</summary>
public readonly record struct StatusInput(
    StatusInputKind Kind, int Key = 0, int Scan = 0, bool Extended = false, bool IsRepeat = false, bool HasModifiers = false,
    int X = 0, int Y = 0);

public enum HoldSource
{
    Key,
    Mouse,
}

public sealed class ExitHold
{
    /// <summary>按住多久算数（毫秒；画面上的进度环也按它走满）。</summary>
    public const long DurationMs = 2000;

    public const long ScrollGapMs = 1000;

    /// <summary>
    /// 记着「按着」的键这么久没有新动静就不再算数：松开的那一下万一没收到（钩子被系统摘过），不能让一个「松不开」的键永远挡着 Esc。
    /// ponytail: 靠连发判断还按没按着——不连发的键（修饰键、关了按键重复时）按住超过 5 秒会被当成松开；要准就问 GetAsyncKeyState。
    /// </summary>
    public const long StaleAfterMs = 5000;

    public const int Escape = 0x1B;

    private readonly Dictionary<int, long> _keysDown = new();
    private bool _leftDown;
    private long? _lastScroll;

    /// <summary>正在按住：哪一种、从什么时候起。</summary>
    public (HoldSource Source, long Since)? Holding { get; private set; }

    /// <summary>来了一个事件，返回算不算一次触碰。hints：这时看得见的退出提示在各屏上的范围（没显示着就是空的）。</summary>
    public bool Handle(StatusInput input, long now, IReadOnlyList<PixelRect>? hints = null)
    {
        switch (input.Kind)
        {
            case StatusInputKind.KeyDown:
            {
                var others = _keysDown.Any(pair => pair.Key != input.Key && now - pair.Value < StaleAfterMs);
                _keysDown[input.Key] = now;
                if (input.IsRepeat)
                {
                    return false;
                }

                if (input.Key == Escape && !input.HasModifiers && !others)
                {
                    // 已经在按住 Esc 时又来一下：接着算，不重来、不取消。
                    if (Holding?.Source == HoldSource.Key)
                    {
                        return false;
                    }

                    if (Holding is null)
                    {
                        Holding = (HoldSource.Key, now);
                        return false;
                    }
                }

                Holding = null;
                return true;
            }

            case StatusInputKind.KeyUp:
                _keysDown.Remove(input.Key);
                if (input.Key == Escape && Holding?.Source == HoldSource.Key)
                {
                    Holding = null;
                }

                return false;
            case StatusInputKind.LeftDown:
                _leftDown = true;
                if (Holding is null && hints is not null && hints.Any(hint => Contains(hint, input.X, input.Y)))
                {
                    Holding = (HoldSource.Mouse, now);
                    return false;
                }

                Holding = null;
                return true;
            case StatusInputKind.LeftUp:
                _leftDown = false;
                if (Holding?.Source == HoldSource.Mouse)
                {
                    Holding = null;
                }

                return false;
            case StatusInputKind.Touch:
                Holding = null;
                return true;
            default:
                if (_lastScroll is { } last && now - last < ScrollGapMs)
                {
                    return false;
                }

                _lastScroll = now;
                return true;
        }
    }

    /// <summary>按住还差多久（null = 没在按住，≤ 0 = 满了）。</summary>
    public long? Remaining(long now) => Holding is { } holding ? DurationMs - (now - holding.Since) : null;

    public bool IsComplete(long now) => Remaining(now) is { } rest && rest <= 0;

    /// <summary>还有键 / 左键按着（退出之后拦截留到它们松开）。</summary>
    public bool IsAnythingDown(long now) => _leftDown || _keysDown.Values.Any(at => now - at < StaleAfterMs);

    /// <summary>只取消进行中的按住，按着的键照记（密码框开着时：按键归它，但退出后拦截还要等这些键松开）。</summary>
    public void Cancel() => Holding = null;

    /// <summary>取消进行中的按住、忘掉按着的键（锁屏：之后松开的那一下收不到）。</summary>
    public void Reset()
    {
        Holding = null;
        _keysDown.Clear();
        _leftDown = false;
    }

    private static bool Contains(PixelRect rect, int x, int y) => x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom;
}

/// <summary>
/// 拦截层记着哪些键按着，给按键补上「连发」「带修饰键」两样（低级钩子不给）。和 ExitHold 一样按时刻过期（R70）：
/// 松开的那一下没收到（Ctrl+Alt+Del 进安全桌面再取消、钩子被系统摘过）的键，StaleAfterMs 之后不再算按着——
/// 不然之后每一下 Esc 都算带修饰键或连发，按住 Esc 永远退不出。真按着的键靠连发不断刷新时刻。
/// </summary>
public sealed class HeldKeys
{
    private readonly Dictionary<int, long> _down = new();

    /// <summary>按下：这一下是不是连发、此刻有没有别的修饰键按着。</summary>
    public (bool Repeat, bool Modifiers) Press(int key, long now)
    {
        var repeat = _down.TryGetValue(key, out var at) && now - at < ExitHold.StaleAfterMs;
        _down[key] = now;
        var modifiers = _down.Any(pair => pair.Key != key && IsModifier(pair.Key) && now - pair.Value < ExitHold.StaleAfterMs);
        return (repeat, modifiers);
    }

    public void Release(int key) => _down.Remove(key);

    public void Clear() => _down.Clear();

    /// <summary>Shift / Ctrl / Alt（左右两个和通用的）、左右 Win。</summary>
    public static bool IsModifier(int key) => key is 0x10 or 0x11 or 0x12 or >= 0xA0 and <= 0xA5 or 0x5B or 0x5C;
}

/// <summary>
/// 看拦截的钩子还在不在（PLAN-v72 §8）：系统摘钩子不发通知，但钩子吞掉的按下不会算进系统的按键状态——拦着的时候有哪个键新变成「按着」，
/// 就是漏过去的，钩子没了。拦截起来之前就按着的不算；一下只报一次（松开再按才再报）。只在一个线程上用。
/// </summary>
public sealed class LeakWatch
{
    private readonly bool[] _known = new bool[256];

    /// <summary>刚装上钩子：这一刻按着的都不算漏的。isDown：系统当不当这个虚拟键按着。</summary>
    public void Reset(Func<int, bool> isDown)
    {
        for (var key = 1; key < 0xFF; key++)
        {
            _known[key] = isDown(key);
        }
    }

    /// <summary>上次看过之后新漏过去的键。buttons：鼠标键也拦着（只拦键盘时鼠标键本来就放行）。</summary>
    public List<int> Check(Func<int, bool> isDown, bool buttons)
    {
        var leaked = new List<int>();
        for (var key = 1; key < 0xFF; key++)
        {
            var down = isDown(key);
            if (down && !_known[key] && Watches(key, buttons))
            {
                leaked.Add(key);
            }

            _known[key] = down;
        }

        return leaked;
    }

    /// <summary>不分左右的 Shift / Ctrl / Alt 不看（左右那两个会报）；自己抢前台时补的那一下本来就放行。</summary>
    private static bool Watches(int key, bool buttons)
        => key is not (0x10 or 0x11 or 0x12 or ModifierRelease.TapVirtualKey) && (buttons || key is not (0x01 or 0x02 or 0x04 or 0x05 or 0x06));
}

public enum PasscodeOutcome
{
    /// <summary>不归输入框管：别的键、鼠标、连发、松开。</summary>
    Ignored,

    /// <summary>打了一位、删了一位。</summary>
    Edited,

    /// <summary>打满了、不对：清空重来。</summary>
    Wrong,

    /// <summary>又错满 MaxMisses 次：该收起了。</summary>
    GaveUp,
    Matched,

    /// <summary>按了 Esc：不输了。</summary>
    Cancelled,
}

public sealed class Passcode
{
    public const int MinLength = 4;
    public const int MaxLength = 8;
    public const int MaxMisses = 5;

    /// <summary>输入框开着、这么久没按键就收起（毫秒）。</summary>
    public const long IdleMs = 10_000;

    /// <summary>同一个键隔得比这还近的两次按下当成同一下。</summary>
    public const long EchoMs = 50;

    /// <summary>凭据管理器里的条目名（Credentials 自己加前缀；不进设置文件、不跟导出备份走）。</summary>
    public const string Account = "statusScreenPasscode";

    private const int Backspace = 0x08;

    private readonly int[] _digits;
    private readonly List<int> _typed = new();
    private (int Key, long At)? _last;

    private Passcode(int[] digits, int typed, int misses)
    {
        _digits = digits;
        _typed.AddRange(digits.Take(typed));
        Misses = misses;
        Missed = misses > 0 && typed == 0;
    }

    public int Length => _digits.Length;

    public int Typed => _typed.Count;

    /// <summary>这次会话一共错了几次：只增不减（画面的圆点每变一次晃一下）。</summary>
    public int Misses { get; private set; }

    /// <summary>刚输错、还没接着打：提示写「密码不对」。</summary>
    public bool Missed { get; private set; }

    /// <summary>存着的 / 设置里填的文字 → 密码；不是 4–8 位 ASCII 数字就是 null。typed、misses 是截图自检摆样子用的。</summary>
    public static Passcode? Parse(string? text, int typed = 0, int misses = 0)
    {
        if (text is null || text.Length < MinLength || text.Length > MaxLength || !text.All(c => c is >= '0' and <= '9'))
        {
            return null;
        }

        return new Passcode(text.Select(c => c - '0').ToArray(), Math.Clamp(typed, 0, text.Length), Math.Max(0, misses));
    }

    /// <summary>设置里填的两遍有什么问题（null = 可以存）。</summary>
    public static string? Problem(string text, string confirmation)
    {
        if (Parse(text) is null)
        {
            return T("密码是 {0}–{1} 位数字", MinLength, MaxLength);
        }

        return text == confirmation ? null : T("再输一次，两次要一样");
    }

    /// <summary>扫描码 → 数字：主键盘那一排（不看布局）和小键盘（不看 NumLock；带扩展标志的是方向键这些，不算）。</summary>
    public static int? Digit(int scan, bool extended)
    {
        if (scan is >= 0x02 and <= 0x0B)
        {
            return scan == 0x0B ? 0 : scan - 1;
        }

        if (extended)
        {
            return null;
        }

        return scan switch
        {
            0x52 => 0,
            0x4F => 1,
            0x50 => 2,
            0x51 => 3,
            0x4B => 4,
            0x4C => 5,
            0x4D => 6,
            0x47 => 7,
            0x48 => 8,
            0x49 => 9,
            _ => null,
        };
    }

    /// <summary>输入框打开：从头输。</summary>
    public void Begin()
    {
        _typed.Clear();
        Missed = false;
        _last = null;
    }

    /// <summary>输入框开着时来了一个事件。数字带不带 Shift 都认（有的键盘布局数字要按着 Shift 打）。</summary>
    public PasscodeOutcome Handle(StatusInput input, long now)
    {
        if (input.Kind != StatusInputKind.KeyDown || input.IsRepeat)
        {
            return PasscodeOutcome.Ignored;
        }

        if (_last is { } last && last.Key == input.Key && now - last.At < EchoMs)
        {
            return PasscodeOutcome.Ignored;
        }

        _last = (input.Key, now);
        if (input.Key == ExitHold.Escape)
        {
            return input.HasModifiers ? PasscodeOutcome.Ignored : PasscodeOutcome.Cancelled;
        }

        if (input.Key == Backspace)
        {
            if (_typed.Count == 0)
            {
                return PasscodeOutcome.Ignored;
            }

            _typed.RemoveAt(_typed.Count - 1);
            return PasscodeOutcome.Edited;
        }

        if (Digit(input.Scan, input.Extended) is not { } digit)
        {
            return PasscodeOutcome.Ignored;
        }

        _typed.Add(digit);
        Missed = false;
        if (_typed.Count < _digits.Length)
        {
            return PasscodeOutcome.Edited;
        }

        if (_typed.SequenceEqual(_digits))
        {
            return PasscodeOutcome.Matched;
        }

        _typed.Clear();
        Misses++;
        Missed = true;
        return Misses % MaxMisses == 0 ? PasscodeOutcome.GaveUp : PasscodeOutcome.Wrong;
    }
}

public enum StatusExitReason
{
    Held,
    AutoEnd,
    Unlocked,

    /// <summary>前台换成了以管理员身份运行的程序：低级钩子收不到发给它的键，拦不住了（mac revoked：授权中途被关掉）。</summary>
    Elevated,

    /// <summary>键盘鼠标的拦截断了、重新装不上（mac revoked 的另一半）。</summary>
    HookLost,
    Quit,
}

public enum PeekEdge
{
    Top,
    Bottom,
    Left,
    Right,
}

/// <summary>眼睛从哪儿探出来：屏幕的哪条边、沿着边的哪儿（0–1：上下两条边从左往右，左右两条边从上往下；0 和 1 贴着角）。</summary>
public readonly record struct Peek(PeekEdge Edge, double Along);

public static class StatusScreenRules
{
    /// <summary>退出提示浮出来留多久（毫秒）。</summary>
    public const long HintDwellMs = 3000;

    /// <summary>鼠标一阵里累计挪过这么远（DIP）就浮出退出提示。</summary>
    public const double MouseTravelDip = 40;

    /// <summary>退出之后拦截最多再留多久（毫秒）。</summary>
    public const long LingerLimitMs = 2000;

    /// <summary>退出提示胶囊的大小（宽是中文的；别的语言见 StatusScreenView.HintWidth）、离屏幕底边多远（DIP）；鼠标按住的命中按它外扩 8。</summary>
    public const double HintWidth = 148;

    public const double HintHeight = 40;
    public const double HintBottom = 56;
    public const double HintSlop = 8;

    /// <summary>眼睛那张图露出屏幕边几成。</summary>
    public const double EyesShown = 0.8;

    /// <summary>没人碰时眼睛隔多久自己冒一次（毫秒，每次在这个范围里随机）。</summary>
    public const int PeekGapMinMs = 15_000;

    public const int PeekGapMaxMs = 45_000;

    /// <summary>上下两条边正中有东西时让开的那一段（沿边的比例）：底边正中是退出提示。</summary>
    public const double PeekMiddleLow = 0.35;

    public const double PeekMiddleHigh = 0.65;

    /// <summary>时长：「不到 1 分钟」「5 分钟」「1 小时」「1 小时 23 分」。</summary>
    public static string Span(int seconds)
    {
        var minutes = seconds / 60;
        if (minutes < 1)
        {
            return T("不到 1 分钟");
        }

        if (minutes < 60)
        {
            return T("{0} 分钟", minutes);
        }

        return minutes % 60 == 0 ? T("{0} 小时", minutes / 60) : L10n.Id("statusScreen.hoursMinutes", "{0} 小时 {1} 分", minutes / 60, minutes % 60);
    }

    /// <summary>小字里的时长，精确到秒：「5 秒」「3 分 05 秒」「1 小时 23 分 05 秒」（前面有更大的单位时补成两位，宽度不跳）。</summary>
    public static string Clock(int seconds)
    {
        seconds = Math.Max(0, seconds);
        var (hours, minutes, rest) = (seconds / 3600, seconds / 60 % 60, seconds % 60);
        // 分、秒补成两位的字串传进去（同 mac：英文表里是 {1} 不带格式）
        if (hours > 0)
        {
            return L10n.Id("statusScreen.clockHours", "{0} 小时 {1} 分 {2} 秒", hours, Padded(minutes), Padded(rest));
        }

        return minutes > 0 ? L10n.Id("statusScreen.clockMinutes", "{0} 分 {1} 秒", minutes, Padded(rest)) : L10n.Id("statusScreen.clockSeconds", "{0} 秒", rest);
    }

    private static string Padded(int value) => value.ToString("00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>小字里每秒在变的那个数：定了自动结束的是还剩几秒（倒数），没定的是已经过了几秒。</summary>
    public static int Reading(int elapsed, int autoEndMinutes)
        => autoEndMinutes > 0 ? Math.Max(0, autoEndMinutes * 60 - elapsed) : elapsed;

    /// <summary>画面上那行小字：「14:02 开始 · 已 1 小时 23 分 05 秒」；定了自动结束的倒数：「14:02 开始 · 还剩 4 分 32 秒」。</summary>
    public static string Footer(string started, int seconds, int autoEndMinutes = 0)
        => autoEndMinutes > 0
            ? L10n.Id("statusScreen.footerLeft", "{0} 开始 · 还剩 {1}", started, Clock(Reading(seconds, autoEndMinutes)))
            : L10n.Id("statusScreen.footerElapsed", "{0} 开始 · 已 {1}", started, Clock(Reading(seconds, autoEndMinutes)));

    /// <summary>小字里「几点开始」：中文「09:05」（和以前一样），英文按当地的短时间（9:05 AM，PLAN-v37 E）。</summary>
    public static string StartedText(DateTime local)
        => L10n.IsEnglish ? local.ToString("t", L10n.Culture) : local.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>怎么退出的一句话（进入时的播报、整屏的读屏名字）。</summary>
    public static string ExitWording(bool passcode) => passcode ? T("按住 Esc 两秒，再输入密码退出") : T("按住 Esc 两秒退出");

    /// <summary>
    /// 定了自动结束的、按钟点到点了没有（mac isOver）：睡着时定时器不走，每秒那一下和醒来那一下都看它。
    /// </summary>
    public static bool IsOver(int elapsed, int autoEndMinutes) => autoEndMinutes > 0 && elapsed >= autoEndMinutes * 60;

    /// <summary>拦不住了才结束的（提示用警告的样子，mac revoked）。</summary>
    public static bool LostBlock(StatusExitReason reason) => reason is StatusExitReason.Elevated or StatusExitReason.HookLost;

    /// <summary>
    /// 结束时提示的详情：「持续 1 小时 23 分 · 挡下 12 次触碰」；自动结束的写「到 5 分钟自动结束」；没有触碰就不写后半句；
    /// 拦不住了的只写为什么（mac summary 的 revoked）。
    /// </summary>
    public static string Summary(StatusExitReason reason, int seconds, int touches, int autoEndMinutes)
    {
        if (LostBlock(reason))
        {
            return reason == StatusExitReason.Elevated
                ? T("前台换成了以管理员身份运行的程序，键盘拦不住")
                : T("键盘鼠标的拦截断了，没能重新装上");
        }

        var lasted = reason == StatusExitReason.AutoEnd
            ? L10n.Id("statusScreen.autoEnded", "到 {0}自动结束", Span(autoEndMinutes * 60))
            : seconds < 60
                ? L10n.Id("statusScreen.lastedShort", "持续{0}", Span(seconds))
                : L10n.Id("statusScreen.lasted", "持续 {0}", Span(seconds));
        return touches > 0 ? L10n.Id("statusScreen.touches", "{0} · 挡下 {1} 次触碰", lasted, touches) : lasted;
    }

    /// <summary>
    /// 防残影：第几分钟 → 告示那一列挪开多少（DIP）。「屏幕常亮」的状态一挂就是几小时：每分钟挪几个点，横向 ±12、纵向 ±8 以内，
    /// 两个方向周期不一样；第 0 分钟在正中（同 mac 的 offset，Y 向下）。
    /// </summary>
    public static (double X, double Y) Drift(int minute)
        => (Math.Round(12 * Math.Sin(minute * 0.9), MidpointRounding.AwayFromZero),
            Math.Round(8 * Math.Sin(minute * 0.55), MidpointRounding.AwayFromZero));

    /// <summary>标题字号（DIP）：屏高 × 0.075，夹在 44–96。</summary>
    public static double TitleSize(double screenHeightDip) => Math.Clamp(screenHeightDip * 0.075, 44, 96);

    /// <summary>告示上的表情有多大：边长 = 标题字号 × 1.3。</summary>
    public static double EmojiSide(double title) => title * 1.3;

    /// <summary>退出提示在一块屏上的范围（物理像素）：底部居中，离底边 56 DIP。</summary>
    public static PixelRect HintRect(PixelRect screen, double scale, double widthDip = HintWidth)
    {
        var width = MonitorLayout.Pixels(widthDip, scale);
        var height = MonitorLayout.Pixels(HintHeight, scale);
        return new PixelRect(
            screen.X + (screen.Width - width) / 2, screen.Bottom - MonitorLayout.Pixels(HintBottom, scale) - height, width, height);
    }

    /// <summary>鼠标按住退出提示的命中范围：提示外扩 8 DIP。</summary>
    public static PixelRect HintHitRect(PixelRect screen, double scale, double widthDip = HintWidth)
    {
        var hint = HintRect(screen, scale, widthDip);
        var slop = MonitorLayout.Pixels(HintSlop, scale);
        return new PixelRect(hint.X - slop, hint.Y - slop, hint.Width + 2 * slop, hint.Height + 2 * slop);
    }

    /// <summary>不遮屏的胶囊（PLAN-v29 Z1，mac StatusScreen.clearSize / clearGap）最宽多少（DIP；高同退出提示 40）、离工作区顶边多远。</summary>
    public const double ClearWidth = 420;

    public const double ClearGap = 8;

    /// <summary>胶囊这一刻多宽（DIP）：收着 = 高（只剩表情的小方块）；展开 = 内容量出来的宽，夹在 40–420（放不下的标题截掉）。</summary>
    public static double ClearWidthDip(bool expanded, double contentDip)
        => expanded ? Math.Clamp(contentDip, HintHeight, ClearWidth) : HintHeight;

    /// <summary>
    /// 胶囊在一块屏上的范围（物理像素）：工作区顶边正中往下 8（任务栏放在顶上时自然在它下面；mac 菜单栏 / 刘海下面 8）。
    /// 窗口的客户区就摆在这里，按住胶囊退出认的也是它（mac clearHit：只认看得见的那一块）。
    /// </summary>
    public static PixelRect ClearRect(WorkArea work, double scale, double widthDip)
        => MonitorLayout.NoticeTop(work, scale, widthDip, HintHeight, ClearGap);

    /// <summary>
    /// 眼睛探出来之后在一块屏上的左上角（DIP，屏幕左上为原点）：贴着那条边，两成在屏幕外；沿着边从这个角到那个角，整只都在这条边上。
    /// side：眼睛的边长（= 那块屏的标题字号）。
    /// </summary>
    public static (double X, double Y) EyesOrigin(double width, double height, double side, Peek peek)
    {
        var outside = side - side * EyesShown;
        var x = (width - side) * peek.Along;
        var y = (height - side) * peek.Along;
        return peek.Edge switch
        {
            PeekEdge.Bottom => (x, height - side + outside),
            PeekEdge.Top => (x, -outside),
            PeekEdge.Left => (-outside, y),
            _ => (width - side + outside, y),
        };
    }

    /// <summary>图要转多少度：图的下边朝着那条边（从底边探出来是原样，从顶边是倒着的）。</summary>
    public static double EyesDegrees(PeekEdge edge) => edge switch
    {
        PeekEdge.Bottom => 0,
        PeekEdge.Left => 90,
        PeekEdge.Top => 180,
        _ => -90,
    };

    /// <summary>往屏幕外挪 distance 是多少（缩回去时整个挪出那条边；Y 向下）。</summary>
    public static (double X, double Y) Outward(PeekEdge edge, double distance) => edge switch
    {
        PeekEdge.Top => (0, -distance),
        PeekEdge.Bottom => (0, distance),
        PeekEdge.Left => (-distance, 0),
        _ => (distance, 0),
    };

    /// <summary>
    /// 随机挑一处探头（随机数传进来）：四条边里挑一条，不连着两次同一条；沿着边整条都可能。底边正中这会儿是退出提示
    /// （clearOfHint）时让开正中那一段、挪到两边去。Windows 没有刘海，顶边不用让。
    /// </summary>
    public static Peek RandomPeek(PeekEdge? last, bool clearOfHint, Random random)
    {
        var edges = Enum.GetValues<PeekEdge>().Where(edge => edge != last).ToArray();
        var edge = edges[random.Next(edges.Length)];
        var along = random.NextDouble();
        if (edge == PeekEdge.Bottom && clearOfHint && along >= PeekMiddleLow && along <= PeekMiddleHigh)
        {
            // 正中那一段对半挪到左右两头，仍然是均匀的。
            var width = PeekMiddleHigh - PeekMiddleLow;
            along += along < 0.5 ? -width : width;
        }

        return new Peek(edge, along);
    }

    /// <summary>
    /// 被挡下时左右晃（mac Style.swift 的 Shake，标题、密码框的圆点、不遮屏的整枚胶囊共用）：几秒时在哪（DIP），中间按直线走。
    /// </summary>
    public static readonly (double Seconds, double Value)[] ShakeKeys = { (0, 0), (0.07, -7), (0.15, 6), (0.23, -4), (0.31, 2), (0.40, 0) };

    /// <summary>
    /// 表情甩一下时绕底边转多少度、放大到多少（mac Flick）。源码写的是 −12° / 10° / −6° / 0 和 1.12，但每一段给的时间比弹簧自己的短得多，
    /// 走不到就换下一个目标：这里是 2026-12-31 在 Mac 上把那几条关键帧算出来的样子（最多 −4.7°、放大 1.07），最后一点收回原样。
    /// </summary>
    public static readonly (double Seconds, double Value)[] FlickAngles =
    {
        (0, 0), (0.02, -0.32), (0.04, -1.09), (0.06, -2.10), (0.08, -3.19), (0.10, -4.29), (0.12, -4.75), (0.14, -4.30), (0.16, -3.32), (0.18, -2.07),
        (0.20, -0.72), (0.22, 0.63), (0.24, 1.48), (0.26, 1.63), (0.28, 1.34), (0.30, 0.80), (0.34, -0.40), (0.38, -0.86), (0.42, -0.90), (0.46, -0.77),
        (0.50, -0.60), (0.56, 0),
    };

    public static readonly (double Seconds, double Value)[] FlickScales =
    {
        (0, 1), (0.02, 1.003), (0.04, 1.011), (0.06, 1.021), (0.08, 1.032), (0.10, 1.043), (0.12, 1.053), (0.14, 1.063), (0.16, 1.068), (0.18, 1.068),
        (0.20, 1.065), (0.24, 1.054), (0.28, 1.041), (0.32, 1.030), (0.36, 1.021), (0.40, 1.015), (0.44, 1.010), (0.50, 1.006), (0.56, 1),
    };

    /// <summary>一串「几秒时是多少」里 seconds 那一刻的值，两点之间按直线；出了头尾停在头尾。</summary>
    public static double At((double Seconds, double Value)[] keys, double seconds)
    {
        for (var index = 1; index < keys.Length; index++)
        {
            var (from, to) = (keys[index - 1], keys[index]);
            if (seconds < to.Seconds)
            {
                return from.Value + (to.Value - from.Value) * Math.Clamp((seconds - from.Seconds) / (to.Seconds - from.Seconds), 0, 1);
            }
        }

        return keys[^1].Value;
    }

    /// <summary>整扇收掉时淡多久（秒，匀速）：mac 状态屏、全屏提醒收掉交给系统淡，量出来约 0.15 s。</summary>
    public const double VanishSeconds = 0.15;

    /// <summary>表情出场从多高落下（标题字号的这么多倍）、从多小放大（mac：y −title × 0.9、0.3 → 1，pop）。</summary>
    public const double EmojiDrop = 0.9;

    public const double EmojiFrom = 0.3;

    /// <summary>深色剪影背后那团亮光（mac StatusEmoji.dim）：直径是表情的几倍、中心多亮、到多远淡没（离中心，表情边长的几倍）。</summary>
    public const double GlowDiameter = 1.5;

    public const double GlowAlpha = 0.3;
    public const double GlowRadius = 0.7;

    /// <summary>不遮屏的胶囊左边的内边距：展开 12、收着 5（mac）。</summary>
    public const double ClearInset = 12;

    public const double ClearTuckedInset = 5;

    /// <summary>告示上的动画现在做不做：设置里的总开关开着，而且系统没关动画效果。</summary>
    public static bool Animates(bool enabled, bool reduceMotion) => enabled && !reduceMotion;

    /// <summary>冒不冒眼睛：动画做着才冒；熄屏要保持纯黑、不遮屏只是一枚胶囊，都不冒（mac peeks）。</summary>
    public static bool Peeks(string style, bool animates) => animates && style is StatusPresets.Sign or StatusPresets.Dim;

    /// <summary>进入时要加载哪些表情的帧：这个状态自己的（选了才有、熄屏不要）和眼睛（冒眼睛时）；动画不做时一个都不加载。</summary>
    public static IReadOnlyList<string> EmojiToLoad(StatusPreset preset, bool animates)
    {
        if (!animates || preset.Style == StatusPresets.Blackout)
        {
            return Array.Empty<string>();
        }

        var ids = new List<string>();
        if (preset.Symbol.Length > 0)
        {
            ids.Add(preset.Symbol);
        }

        if (Peeks(preset.Style, animates))
        {
            ids.Add(StatusEmojiCatalog.Eyes);
        }

        return ids;
    }

    /// <summary>选状态的面板 / 快捷键：下一张（转一圈回到第一张）。</summary>
    public static int NextIndex(int current, int count) => count <= 0 ? 0 : (current + 1) % count;

    /// <summary>选状态的面板默认选中哪张：上次进入的那个，找不到就第一张。</summary>
    public static int DefaultIndex(IReadOnlyList<StatusPreset> presets, string? lastId)
        => Math.Max(0, presets.ToList().FindIndex(preset => preset.Id == lastId));

    /// <summary>选状态的面板里选中的那张放大到多少（mac StatusPicker.selectedScale，snap 曲线）。</summary>
    public const double PickerSelectedScale = 1.04;

    // 选状态的面板的尺寸（DIP，照 mac StatusPicker，PLAN-v38 块 7 样式对齐）：卡片 200 × 125；四周留给选中那一圈 4（圈 2 + 空 2）；
    // 卡片到下面那行字 6、那行字高 18；格子横向间距 8、行间 12；面板四周内缩 16；底栏高 36。
    public const double PickerCardWidth = 200;
    public const double PickerCardHeight = 125;
    public const double PickerRing = 4;
    public const double PickerLabelGap = 6;
    public const double PickerLabelHeight = 18;
    public const double PickerGap = 8;
    public const double PickerRowGap = 12;
    public const double PickerInset = 16;
    public const double PickerBarHeight = 36;
    public const int PickerColumns = 4;

    /// <summary>一格的宽高：卡片连四周那一圈 + 下面那行字（208 × 157）。</summary>
    public static (double Width, double Height) PickerCell
        => (PickerCardWidth + PickerRing * 2, PickerRing * 2 + PickerCardHeight + PickerLabelGap + PickerLabelHeight);

    /// <summary>
    /// count 个状态怎么排（mac StatusPicker.layout）：一行最多 4 张；面板宽至少两格（底栏的按键提示放得下）；高不超过 maxHeight
    /// （鼠标所在屏可见区的九成，至少露出一整行），超了卡片那一块在面板里滚。
    /// </summary>
    public static (int Columns, int Rows, double Width, double Height, bool Scrolls) PickerLayout(int count, double maxHeight)
    {
        count = Math.Max(count, 1);
        var columns = Math.Min(count, PickerColumns);
        var rows = (count + PickerColumns - 1) / PickerColumns;
        var cell = PickerCell;
        var full = PickerInset * 2 + rows * cell.Height + (rows - 1) * PickerRowGap + PickerBarHeight;
        var limit = Math.Max(maxHeight, PickerInset * 2 + cell.Height + PickerBarHeight);
        return (columns, rows, PickerInset * 2 + PickerGridWidth(Math.Max(columns, 2)), Math.Min(full, limit), full > limit);
    }

    /// <summary>columns 列卡片那一块多宽。</summary>
    public static double PickerGridWidth(int columns) => columns * PickerCell.Width + (columns - 1) * PickerGap;

    /// <summary>
    /// 选中怎么移动（mac StatusPicker.moved）：←→ 挨个走、到头回绕；↑↓ 换行、列不变，到了第一行 / 最后一行不动；
    /// 下一行不满、正下方没有卡片时落在最后一张。dx：-1 / 1 是 ← / →；dy：-1 / 1 是 ↑ / ↓。
    /// </summary>
    public static int PickerMoved(int selection, int dx, int dy, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        if (dx != 0)
        {
            return ((selection + Math.Sign(dx)) % count + count) % count;
        }

        if (dy < 0)
        {
            return selection >= PickerColumns ? selection - PickerColumns : selection;
        }

        if (dy > 0)
        {
            if (selection + PickerColumns < count)
            {
                return selection + PickerColumns;
            }

            return selection / PickerColumns < (count - 1) / PickerColumns ? count - 1 : selection;
        }

        return selection;
    }

    /// <summary>第 index 张那一行在卡片那一块里的纵向区间（含上面的内缩，同滚动内容的坐标；mac StatusPicker.span）。</summary>
    public static (double Top, double Bottom) PickerSpan(int index)
    {
        var top = PickerInset + Math.Max(index, 0) / PickerColumns * (PickerCell.Height + PickerRowGap);
        return (top, top + PickerCell.Height);
    }

    /// <summary>
    /// 要让第 index 张那一行完整露出来，卡片那一块滚到哪（mac ListReveal.target，coveredTop / inset 都是面板内缩）：往上滚时顶上让出内缩、
    /// 往下滚时底下留内缩，离顶不到两倍内缩直接回到 0；已经看得全（或可见区还没量到）是 null。offset：现在滚到哪；viewport：可见区多高。
    /// </summary>
    public static double? PickerReveal(int index, double offset, double viewport)
    {
        if (viewport <= 0)
        {
            return null;
        }

        var (top, bottom) = PickerSpan(index);
        double target;
        if (top - PickerInset < offset)
        {
            target = top - PickerInset;
        }
        else if (bottom > offset + viewport)
        {
            target = bottom + PickerInset - viewport;
        }
        else
        {
            return null;
        }

        return target < PickerInset * 2 ? 0 : target;
    }

    /// <summary>刚呼出时滚到哪（mac StatusPicker.initialScroll）：选中的那一行看不全就滚到露出它，看得见就在顶上。height：面板多高（PickerLayout）。</summary>
    public static double PickerInitialScroll(int selection, double height) => PickerReveal(selection, 0, height - PickerBarHeight) ?? 0;

    /// <summary>标题放不下两行时最多缩到多少（mac minimumScaleFactor(0.5)），再放不下才截。</summary>
    public const double TitleMinimumScale = 0.5;

    /// <summary>
    /// 字号 size 放不下时往小里缩（mac minimumScaleFactor）：fits(字号) 说那个字号放不放得下；给放得下的最大字号（精确到 0.5），
    /// 缩到 size × minScale 还放不下就给它（调用方再截掉）。
    /// </summary>
    public static double FitFontSize(double size, double minScale, Func<double, bool> fits)
    {
        if (size <= 0 || fits(size))
        {
            return size;
        }

        var low = size * minScale;
        if (!fits(low))
        {
            return low;
        }

        var high = size;
        while (high - low > 0.5)
        {
            var middle = (low + high) / 2;
            if (fits(middle))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>底栏「直接进入」后面的键帽：有几张写到几（最多 9；只有一张就是「1」，mac digitsCap）。</summary>
    public static string PickerDigitsCap(int count) => count > 1 ? $"1–{Math.Min(count, 9)}" : "1";

    /// <summary>卡片长成整屏走多久：island 那根弹簧停稳为止（mac StatusScreenPanel.grow 的 settlingDuration）。</summary>
    public static double GrowSeconds => MotionCurves.Of(MotionCurve.Island)!.Value.SettleSeconds;

    /// <summary>卡片（缩小的画面）的圆角，DIP（StatusScreenView.Preview 的 8）。</summary>
    public const double CardRadius = 8;

    /// <summary>从卡片长出来的是哪块屏：卡片中心所在的那块，都不在就第一块（mac growingIndex = keyIndex(卡片中心)）。</summary>
    public static int GrowingIndex(PixelRect card, IReadOnlyList<PixelRect> screens)
    {
        var x = card.X + card.Width / 2;
        var y = card.Y + card.Height / 2;
        var index = screens.ToList().FindIndex(screen => x >= screen.X && x < screen.Right && y >= screen.Y && y < screen.Bottom);
        return Math.Max(0, index);
    }

    /// <summary>
    /// 长了 seconds 秒时画面占屏幕的哪一块、圆角多大（R107，mac grow：island 曲线，圆角另走不回弹的那条）：
    /// 位置和大小从卡片按 island 插到整屏（略冲过头再回来），圆角从卡片的 radius 收到 0。Scale：画面要缩成多少（横竖各缩各的，
    /// 卡片 1.6 的比例和屏幕差一点）；Offset：画面左上角相对整屏左上角挪多少（物理像素）。
    /// </summary>
    public static (double X, double Y, double Width, double Height, double Radius, double ScaleX, double ScaleY) GrowFrame(
        PixelRect card, PixelRect full, double seconds, double radius)
    {
        var spring = MotionCurves.Of(MotionCurve.Island)!.Value;
        var p = SpringEase.At(spring, seconds);
        var round = SpringEase.At(spring with { Bounce = 0 }, seconds);
        double Lerp(double from, double to) => from + (to - from) * p;
        var x = Lerp(card.X, full.X);
        var y = Lerp(card.Y, full.Y);
        var width = Math.Max(1, Lerp(card.Width, full.Width));
        var height = Math.Max(1, Lerp(card.Height, full.Height));
        return (x, y, width, height, Math.Max(0, radius * (1 - round)),
            full.Width > 0 ? width / full.Width : 1, full.Height > 0 ? height / full.Height : 1);
    }
}

/// <summary>
/// 告示出场的时间表（PLAN-v12 第 7 批，照 mac StatusEntrance；时刻 = 画面出现后过了几秒）：标题从 TitleStart 起逐字浮现，
/// 字与字错开 Step、每个字走 GlyphSpan（三次方缓出）；说明和小字等最后一个字浮到一半时淡入（RestSpan）。
/// 每个字从「模糊 BlurRadius、往下 RiseFactor × 字号、透明」到原样（mac GlyphEmerge；模糊是每个字那一块盖一个背景模糊的合成层精灵，
/// PLAN-v45 块 7 复查，App 的 StatusScreenView.EmergeTitle）；模糊建不起来时退回放大 EmergeScale 收回来（R107 的做法）。
/// </summary>
public readonly record struct StatusEntrance(int Glyphs)
{
    public const double TitleStart = 0.06;
    public const double GlyphSpan = 0.28;
    public const double Stagger = 0.045;
    public const double StaggerLimit = 0.9;
    public const double RestSpan = 0.28;

    /// <summary>透出样式的底板淡进来多久（mac boardSpan）。</summary>
    public const double BoardSpan = 0.2;

    /// <summary>每个字从下面多远浮上来：字号的这么多倍（mac GlyphEmerge 的 rise = size × 0.1）。</summary>
    public const double RiseFactor = 0.1;

    /// <summary>每个字刚冒出来时多模糊（mac GlyphEmerge 的 blur 8 → 0）。</summary>
    public const double BlurRadius = 8;

    /// <summary>模糊建不起来时，每个字刚冒出来放大到多少（代替模糊：模糊让字往四周散开约一成）。</summary>
    public const double EmergeScale = 1.12;

    /// <summary>第 index 个字什么时候开始浮现（字形比字数多时，多出来的跟最后一个字一起）。</summary>
    public double GlyphStart(int index) => TitleStart + Step * Math.Min(index, Math.Max(Glyphs - 1, 0));

    /// <summary>字与字错开多少；标题长的时候压到整个标题在 StaggerLimit 秒内都开始浮现。</summary>
    public double Step => Glyphs > 1 ? Math.Min(Stagger, StaggerLimit / (Glyphs - 1)) : 0;

    /// <summary>说明和小字从什么时候开始淡入：最后一个字浮到一半。</summary>
    public double RestStart => TitleStart + Step * Math.Max(Glyphs - 1, 0) + GlyphSpan / 2;

    /// <summary>整个出场多久。</summary>
    public double End => RestStart + RestSpan;

    /// <summary>第 index 个字浮现到哪了（0–1，先快后慢）。</summary>
    public double Glyph(int index, double time) => Eased((time - GlyphStart(index)) / GlyphSpan);

    private static double Eased(double value) => 1 - Math.Pow(1 - Math.Clamp(value, 0, 1), 3);
}
