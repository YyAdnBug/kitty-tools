// 平滑滚动（插件，PLAN-v31 S1–S6、PLAN-v56，照 mac 0.12.0 SmoothScroll/ScrollSmoothing.swift）的纯函数，单测锁住（SmoothScrollTests）。
// 执行层在 App 的 Shell/MouseHook.cs（低级鼠标钩子）和 SmoothScroll/（注入线程、起停）。和 mac 一样的做法：「目标 + 指数逼近」。
// - 归不归它管（Decide）：滚轮鼠标——一格一格的（delta 是 120 的整数倍），和高分辨率滚轮（一格拆成好几小段，delta 是 120 的几分之一）。
//   精确式触控板发的也是零碎的 delta，靠「此刻有没有手指搭在触控板上」分开（WheelOrigin），它的原样放过、也不反向。
//   别的程序注入的（LLMHF_INJECTED：远程控制、自动化、我们自己发的帧）原样放过。
//   停用的程序里不平滑、照样反向（PLAN-v45 R245，mac issue #89；反向是这只鼠标的方向，哪个程序里都一样），按**指针下面**那扇窗口的程序算
//   （mac 0.12.0 同）。我们自己的截图框选、长截图按物理方向换层 / 滚动，那时整个放过（执行层不交给 Decide）。
// - 修饰键：Ctrl 按着时不平滑（缩放交给程序；mac 是 ⌘）；设了「平滑缩放」时换成一小步一小步的 Ctrl + 滚轮（ZoomStep，PLAN-v74，mac 2026-12-30）。Shift 按着时照样平滑、仍是竖着的滚轮：Windows 上「Shift + 滚轮 = 左右滚」
//   是各个程序自己做的（浏览器、Office、资源管理器），发出去的每一帧 Shift 还按着，程序照它自己的习惯左右滚。
//   Alt、Win 各自可选（mac 的 ⌥、⌃，设置的键名照旧）：原样（默认，临时不平滑）、滚快 4 倍、滚慢 4 倍。反向不看修饰键，照样反。
//   平滑程度拉到 0 = 不平滑、只反向（按着设了滚快 / 滚慢的修饰键时照样放大缩小，一帧放完）。
//   「左右滚动也平滑」关着时，滚出来是左右的那一下（横着的滚轮、按着 Shift 拨的）照原样、只反向。
// - 滚多远：一格（120）× 「滚动距离」（50–300%）。系统设置里「一次滚动多少行」照常起作用（程序按 delta / 120 × 行数滚）。Windows 不给鼠标滚轮
//   加速，拨得快时有的鼠标把几格并成一个事件：「快速拨时滚得更远」开着照算，关着一下最多一格；高分辨率滚轮不管这一项。
//   开着时连着快拨几下，第三下起还会一下比一下远（WheelFlicks，PLAN-v74，mac 2026-12-30）：长文档拨到底。
// - 怎么滑（Motion）：每格加进「还没滚完的」，一帧帧放出去，每帧放剩下的 1 - e^(-dt/τ)（先快后慢），τ 由「平滑程度」定；放出来的再过一道
//   很短的低通（EaseIn，约一帧半）才发，起步是软的、不是第一帧就最大的那一步；剩不到 1 个单位就一次放完、停下。滚轮单位只能整数地发，
//   零头攒着下一帧补：放出去的加起来一点不差。「滚动模式」是柔和时中段更平、末段匀着收（Filter、Coast，mac 2026-12-28）。往回拨一格把没滚完的扔掉、马上往回走；紧跟在一串里的单独一格反向当成滚轮抖了一下，不理（Bounce）。
// - 投给谁（Target，mac issue #50）：每格记下光标下的顶层窗口和位置；再拨一格换了地方（另一个顶层窗口、同一扇里挪开 40 像素以上）
//   原来没滚完的扔掉；换了轴的也扔（上下滑到一半改拨左右，不斜着走，mac 0.12.1）。滑着时光标挪到别的窗口，剩下那段投回原来的窗口（执行层：PostMessage 给拨那一格时光标下的窗口），不跟着光标走。
// - 屏幕边上的滚轮（mac issue #71，EdgeStep / EdgeAt）：指针顶在设了动作的那条外沿上时，一格一格的滚轮换成调一档亮度或音量
//   （按着修饰键、停用的程序、触控板、高分辨率滚轮照常）。往前拨（远离自己，delta 为正）是调高。
namespace KittyTools.Core;

/// <summary>滚动模式（设置里存 mac ScrollSmoothing.Mode 的原始值 classic / soft；认不出的当经典）。</summary>
public enum GlideMode
{
    /// <summary>经典：先快后慢。</summary>
    Classic,

    /// <summary>柔和：起步和中段压平、末段匀着收，更平缓、没经典跟手。</summary>
    Soft,
}

/// <summary>按住 Alt / Win 拨滚轮时做什么（设置里存 mac ModifierAction 的原始值；认不出的当原样）。</summary>
public enum WheelModifierAction
{
    /// <summary>原样：临时不平滑。</summary>
    Raw,

    /// <summary>滚快：一格滚 4 倍远（长文档一路拨下去）。</summary>
    Fast,

    /// <summary>滚慢：一格滚四分之一（对齐、选到某一行）。</summary>
    Slow,
}

/// <summary>
/// 设置（UI 线程读设置拼好，交给钩子线程；键名同 mac Prefs.smoothScroll*）。Accelerates：快速拨时滚得更远；SmoothsHorizontal：左右滚动也平滑；
/// AltAction / WinAction：按住 Alt / Win 时（mac 的 ⌥ / ⌃）；Mode：滚动模式；CtrlZooms：按住 Ctrl 拨滚轮平滑缩放（mac 的 ⌘，关着 = 交给程序）。
/// </summary>
public sealed record ScrollSettings(
    int Strength = 50, int Speed = 100, bool ReverseVertical = false, bool ReverseHorizontal = false,
    bool Accelerates = true, bool SmoothsHorizontal = true,
    WheelModifierAction AltAction = WheelModifierAction.Raw, WheelModifierAction WinAction = WheelModifierAction.Raw,
    GlideMode Mode = GlideMode.Classic, bool CtrlZooms = false)
{
    public const int MinSpeed = 50;
    public const int MaxSpeed = 300;

    /// <summary>平滑程度 0 = 不平滑、只反向。</summary>
    public bool Smooths => Strength > 0;

    /// <summary>
    /// 指数逼近的时间常数（秒）：1 → 约 40 ms，50 → 120 ms（约 0.36 秒滑完九成五），100 → 200 ms（同 mac）；平滑程度 0 是 0
    /// （一帧放完：只在按着设了滚快 / 滚慢的修饰键时用得上）。
    /// </summary>
    public double Tau => Smooths ? 0.04 + Math.Min(Strength, 100) / 100.0 * 0.16 : 0;

    /// <summary>拨一格大约滑多久（秒，滑完九成五：两级低通 ≈ 3τ + EaseIn），设置页那一行写出来。</summary>
    public double GlideSeconds => Smooths ? 3 * Tau + ScrollMotion.EaseIn : 0;

    /// <summary>这一下按哪种模式滑：柔和只管一格一格的滚轮，高分辨率滚轮、平滑程度 0 一律经典（同 mac Settings.mode(for:)）。</summary>
    public GlideMode ModeFor(bool notched) => Smooths && notched ? Mode : GlideMode.Classic;

    /// <summary>
    /// 设置页「拨一格约滑几秒」（mac SmoothScrollTab.glide）：经典按 GlideSeconds；柔和照 60 帧把一格放一遍，数到滑完九成五的那一帧。
    /// </summary>
    public double PreviewSeconds()
    {
        if (ModeFor(notched: true) == GlideMode.Classic)
        {
            return GlideSeconds;
        }

        var motion = new ScrollMotion();
        motion.Add(0, UnitsPerNotch);
        var frames = 0;
        for (var sent = 0; sent * 100 < UnitsPerNotch * 95 && frames < 600; frames++)
        {
            sent += motion.Step(1.0 / 60, Tau, Mode).Dy;
        }

        return (frames - 1) / 60.0;
    }

    /// <summary>一格放出去多少滚轮单位（120 × 滚动距离；同步、导入来的值夹进 50–300%）。</summary>
    public double UnitsPerNotch => ScrollSmoothing.Notch * Math.Clamp(Speed, MinSpeed, MaxSpeed) / 100.0;
}

/// <summary>钩子里拿到的一个滚轮事件（MSLLHOOKSTRUCT 的 mouseData 高 16 位 + 修饰键，取成值好测）。Touchpad：触控板发的（WheelOrigin）。</summary>
public readonly record struct WheelInput(
    int Delta, bool Horizontal = false, bool Alt = false, bool Shift = false, bool Control = false, bool Win = false, bool Injected = false,
    bool Touchpad = false)
{
    /// <summary>一格一格的（120 的整数倍）；不是的是高分辨率滚轮或触控板。</summary>
    public bool Notched => Delta != 0 && Delta % ScrollSmoothing.Notch == 0;
}

/// <summary>
/// 一个滚轮事件是触控板发的还是滚轮鼠标发的（PLAN-v56；mac 按发送设备认，Windows 的低级钩子不告诉是哪台设备）：精确式触控板上有手指时系统
/// 一直发 Raw Input，零碎的 delta（不是 120 的整数倍）紧跟在触点后面就是触控板；手指抬起后的惯性还接着发，一个接一个不断开就还算它。
/// 没有手指、也不接着上一串的零碎 delta 是高分辨率滚轮。只在钩子线程上碰；时刻都是系统开机以来的毫秒（会绕回去，按差算）。
/// ponytail: 不走精确式触控板接口的老触控板、指点杆发零碎的 delta 时会被当成高分辨率滚轮（多滑一小会儿、跟着反向）；真有人报了再按 Raw Input
/// 的鼠标设备逐个对。
/// </summary>
public struct WheelOrigin
{
    /// <summary>离上一次触点多久以内的零碎 delta 算触控板（毫秒）。</summary>
    public const int TouchWindow = 150;

    /// <summary>惯性里两个事件最多隔多久还算同一串（毫秒）。</summary>
    public const int StreakWindow = 250;

    private uint _touch;
    private bool _touched;
    private uint _last;
    private bool _streak;

    /// <summary>触控板上有手指（来了一条 Raw Input）。</summary>
    public void Touch(uint time) => (_touch, _touched) = (time, true);

    public bool IsTouchpad(int delta, uint time)
    {
        _streak = _streak && Apart(time, _last) <= StreakWindow;
        if (delta % ScrollSmoothing.Notch == 0)
        {
            // 触控板那一串里偶尔也凑出一个整数倍；整数倍的不续那一串：惯性还没停就去拨鼠标，拨到第二三格就认回来了
            return _streak;
        }

        _streak = _streak || (_touched && Apart(time, _touch) <= TouchWindow);
        _last = time;
        return _streak;
    }

    private static long Apart(uint a, uint b) => Math.Abs((long)unchecked((int)(a - b)));
}

public enum WheelAction
{
    /// <summary>原样放过。</summary>
    Pass,

    /// <summary>吞掉、马上换成反过来的那一格发出去（不平滑）。</summary>
    Flip,

    /// <summary>吞掉，把这段距离（滚轮单位，已经反过向）交给 Motion 慢慢放。</summary>
    Smooth,
}

/// <summary>Flip：Amount 是反过来的 delta；Smooth：Amount 是要放的滚轮单位（正 = 往前 / 往右）。</summary>
public readonly record struct WheelDecision(WheelAction Action, double Amount = 0)
{
    public static readonly WheelDecision Pass = new(WheelAction.Pass);
}

/// <summary>屏幕的四条边（键名「smoothScrollEdgeLeft」…，同 mac FingerGesture.Edge 的原始值）。</summary>
public enum ScreenEdge
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>屏幕边上拨滚轮做什么（mac EdgeEffect 的原始值：off / brightness / volume；别的当关）。</summary>
public enum EdgeEffect
{
    Off,
    Brightness,
    Volume,
}

public static class ScrollSmoothing
{
    /// <summary>一格滚轮（WHEEL_DELTA）。</summary>
    public const int Notch = 120;

    /// <summary>
    /// 这一格怎么办。excluded：指针下面的程序停用了平滑滚动（停用名单、自带的虚拟机远程桌面、全屏游戏）——不平滑、照样反向（同按着 Alt 的一格）。
    /// </summary>
    public static WheelDecision Decide(WheelInput wheel, ScrollSettings settings, bool excluded)
    {
        if (wheel.Injected || wheel.Touchpad || wheel.Delta == 0)
        {
            return WheelDecision.Pass;
        }

        // 按着 Shift 拨的还是上下那个滚轮，跟着「上下反向」
        var flip = wheel.Horizontal ? settings.ReverseHorizontal : settings.ReverseVertical;
        var delta = flip ? -wheel.Delta : wheel.Delta;
        // 按着的 Alt / Win 设了什么：有一个是原样就原样；两个一起按、一快一慢的照 Alt
        var raw = (wheel.Alt && settings.AltAction == WheelModifierAction.Raw) || (wheel.Win && settings.WinAction == WheelModifierAction.Raw);
        var factor = wheel.Alt ? Factor(settings.AltAction) : wheel.Win ? Factor(settings.WinAction) : 1;
        var sideways = wheel.Horizontal || wheel.Shift;
        if (wheel.Control || excluded || raw || (!settings.Smooths && factor == 1) || (sideways && !settings.SmoothsHorizontal))
        {
            return flip ? new WheelDecision(WheelAction.Flip, delta) : WheelDecision.Pass;
        }

        // 一格一格的：不要加速时几格并成一个的也只算一格；高分辨率滚轮照它自己的零头算
        var notches = wheel.Notched && !settings.Accelerates ? Math.Sign(delta) : (double)delta / Notch;
        return new WheelDecision(WheelAction.Smooth, notches * settings.UnitsPerNotch * factor);
    }

    // ---- 按住 Ctrl 平滑缩放

    /// <summary>
    /// 这一格要不要换成平滑缩放：返回要发的「Ctrl + 滚轮」单位（往前拨为正 = 放大），null = 照常（一整格交给程序）。只认单独按着 Ctrl、拨上下
    /// 那个滚轮的。往前拨一律是放大，不管「上下反向」（同 mac zoomStep、EdgeStep）；一格就是一格，不乘「滚动距离」和连着快拨的倍数（拨得快
    /// 本来格数就多，再乘会一下缩到底）；高分辨率滚轮照它自己的零头，一下最多算一格。
    /// </summary>
    public static int? ZoomStep(WheelInput wheel, ScrollSettings settings, bool excluded)
    {
        if (!settings.CtrlZooms || excluded || wheel.Injected || wheel.Touchpad || wheel.Horizontal || wheel.Delta == 0 ||
            !wheel.Control || wheel.Alt || wheel.Shift || wheel.Win)
        {
            return null;
        }

        return wheel.Notched ? wheel.Delta : Math.Clamp(wheel.Delta, -Notch, Notch);
    }

    /// <summary>设置里存的滚动模式；认不出的当经典。</summary>
    public static GlideMode ParseMode(string? value) => value == "soft" ? GlideMode.Soft : GlideMode.Classic;

    public static string ModeValue(GlideMode mode) => mode == GlideMode.Soft ? "soft" : "classic";

    /// <summary>
    /// 一秒发几帧：拨滚轮的那块屏的刷新率，最多 240；读不到（0）、系统写「默认」（1）时按 60（同 mac ScrollClock：低于 60 的屏照它自己的）。
    /// </summary>
    public static double FrameRate(uint hertz) => hertz > 1 ? Math.Min(hertz, MaxFrameRate) : 60;

    /// <summary>一秒最多发几帧。比它还快的屏不跟刷新信号，按它用定时器（信号一秒来几百次，每次都发太密）。</summary>
    public const uint MaxFrameRate = 240;

    /// <summary>屏幕刷新之后过几成帧长再发这一帧（mac ScrollClock.deliveryPhase）：正好压在刷新那一刻发，程序一会儿收到零个、一会儿收到两个。</summary>
    public const double DeliveryPhase = 0.3;

    /// <summary>
    /// 刷新信号来了，这一拍要不要跳过（离上一帧还不到半帧长，elapsed、interval 是秒）：第一帧是拨下去当场发的，紧跟着的那次刷新不再发一帧
    /// （mac ScrollClock.pulse）。
    /// </summary>
    public static bool SkipsPulse(double elapsed, double interval) => elapsed + (interval * DeliveryPhase) < interval * 0.5;

    /// <summary>等刷新信号最多等多久（秒），过了由定时器接手；给刷新率会变的屏留够（mac ScrollClock.timeout）。</summary>
    public static double PulseTimeout(double interval) => Math.Max(interval * 2.5, 1.0 / 30);

    /// <summary>菜单、下拉列表的窗口类：它们一格挪一项，几十个小步会跳过几十项。</summary>
    public static bool IsMenuClass(string? name) => name is "#32768" or "ComboLBox";

    /// <summary>按着这样设了的修饰键时一格滚几倍远。</summary>
    public static double Factor(WheelModifierAction action) => action switch
    {
        WheelModifierAction.Fast => 4,
        WheelModifierAction.Slow => 0.25,
        _ => 1,
    };

    /// <summary>设置里存的那个值（同 mac ModifierAction 的原始值 raw / fast / slow）；认不出的当原样。</summary>
    public static WheelModifierAction ParseModifier(string? value) => value switch
    {
        "fast" => WheelModifierAction.Fast,
        "slow" => WheelModifierAction.Slow,
        _ => WheelModifierAction.Raw,
    };

    public static string ModifierValue(WheelModifierAction action) => action switch
    {
        WheelModifierAction.Fast => "fast",
        WheelModifierAction.Slow => "slow",
        _ => "raw",
    };

    /// <summary>
    /// 这一下不归平滑管、又有距离：滑着的那一段先停下（触控板一碰就停；按着 Ctrl 缩放、Alt 时剩下那截不接着滚，mac issue #37）。
    /// 注入的（我们自己的帧、别的程序发的）不算。
    /// </summary>
    public static bool Halts(WheelInput wheel, WheelDecision decision)
        => decision.Action != WheelAction.Smooth && !wheel.Injected && wheel.Delta != 0;

    // ---- 停用的程序

    /// <summary>自己管滚轮、不该平滑的：虚拟机、远程桌面、远程控制（一格变成几十个小滚动传过去）。全屏游戏另按 SHQueryUserNotificationState 认。</summary>
    public static readonly IReadOnlySet<string> BuiltInExcluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "mstsc.exe", "msrdc.exe", "vmconnect.exe", "WindowsSandboxClient.exe", "WindowsSandboxRemoteSession.exe",
        "vmware.exe", "vmplayer.exe", "VirtualBoxVM.exe", "VirtualBox.exe", "TeamViewer.exe", "AnyDesk.exe",
        "vncviewer.exe", "tvnviewer.exe", "parsecd.exe", "Moonlight.exe", "wfica32.exe", "CDViewer.exe",
        "rustdesk.exe", "ToDesk.exe", "SunloginClient.exe",
        // PLAN-v74（mac 2026-12-25 补的那几样）：UU 远程（它在 Windows 上叫 GameViewer）、向日葵国际版、CrossDesk、Splashtop；
        // 手机连接的手机投屏（mac 是 iPhone 镜像：平滑过去手机上一格滑太远）
        "GameViewer.exe", "AweSun.exe", "crossdesk.exe", "strwinclt.exe", "PhoneExperienceHost.exe",
    };

    /// <summary>指针下面的程序停没停用平滑（反向照旧）：用户的名单（exe 名，不分大小写）、自带的那几个、全屏游戏 / 放映。</summary>
    public static bool IsExcluded(string? exe, IEnumerable<string> list, bool fullScreenGame)
        => fullScreenGame ||
           exe is { Length: > 0 } name && (BuiltInExcluded.Contains(name) || list.Any(item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase)));

    // ---- 别的改滚轮的工具

    /// <summary>认得出的、也会改鼠标滚轮的工具（进程名，不带 .exe；界面上只写它们自己的名字，不写进文案）：两边一起开会平滑两次、反向两次。</summary>
    public static readonly IReadOnlyList<(string Process, string Name)> OtherTools = new[]
    {
        ("SmoothScroll", "SmoothScroll"), ("XMouseButtonControl", "X-Mouse Button Control"), ("WizMouse", "WizMouse"), ("KatMouse", "KatMouse"),
    };

    /// <summary>设置页权限那一组的橙字（mac SmoothScrollTab.warning）：钩子装不上、别的改滚轮的工具开着；都没有时 null。</summary>
    public static string? Warning(bool failed, IReadOnlyList<string> others)
    {
        var lines = new List<string>();
        if (failed)
        {
            lines.Add(T("接不住滚轮：系统没让装上鼠标钩子。退出 Kitty Tools 再打开试试。"));
        }

        if (others.Count > 0)
        {
            // 几个程序名连成「A」「B」（英文 “A”, “B”：mac 的 list.quoted）
            lines.Add(T("「{0}」也在处理鼠标滚轮：两边一起开会平滑两次、反向两次。用这里的就把那边的平滑和反向关掉。", string.Join(L10n.Id("list.quoted", "」「"), others)));
        }

        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    // ---- 屏幕边上的滚轮（mac issue #71）

    /// <summary>离屏幕外沿多近算「顶在边上」（像素）：指针推到边上就停在最边上那一两个像素里。</summary>
    public const int EdgeWidth = 2;

    /// <summary>
    /// 这一格要不要换成调一档：一格一格的竖着的滚轮、没按修饰键、不是注入的和触控板的、指针下面的程序没停用才换；返回调高（+1）还是
    /// 调低（-1），null = 照常滚。按手上的方向算：往前拨（delta 为正）是调高，不管插件里的反向开关。
    /// </summary>
    public static int? EdgeStep(WheelInput wheel, bool excluded)
        => excluded || wheel.Injected || wheel.Touchpad || !wheel.Notched || wheel.Horizontal || wheel.Alt || wheel.Shift || wheel.Control || wheel.Win
            ? null
            : wheel.Delta > 0 ? 1 : -1;

    /// <summary>
    /// 指针顶在哪条外沿上：在某块屏里、离它这条边不到 EdgeWidth 像素，且这条边外面紧挨着的不是别的屏（两块屏相接的那一段不算）；
    /// 角上几条都沾到时先看离得近的。只认设了动作的边（wanted），离得近的那条没设就看另一条。displays 是各块屏的物理像素（右、下不含）。
    /// </summary>
    public static ScreenEdge? EdgeAt(int x, int y, IReadOnlyList<WorkArea> displays, IReadOnlySet<ScreenEdge> wanted)
    {
        var found = displays.Where(area => Inside(area, x, y)).Take(1).ToList();
        if (wanted.Count == 0 || found.Count == 0)
        {
            return null;
        }

        var screen = found[0];
        var sides = new (ScreenEdge Edge, int Distance, int OutsideX, int OutsideY)[]
        {
            (ScreenEdge.Left, x - screen.Left, screen.Left - 1, y),
            (ScreenEdge.Right, screen.Right - 1 - x, screen.Right, y),
            (ScreenEdge.Top, y - screen.Top, x, screen.Top - 1),
            (ScreenEdge.Bottom, screen.Bottom - 1 - y, x, screen.Bottom),
        };
        return sides
            .Where(side => wanted.Contains(side.Edge) && side.Distance < EdgeWidth &&
                           !displays.Any(other => Inside(other, side.OutsideX, side.OutsideY)))
            .OrderBy(side => side.Distance)
            .Select(side => (ScreenEdge?)side.Edge)
            .FirstOrDefault();
    }

    private static bool Inside(WorkArea area, int x, int y) => x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;

    /// <summary>设置里存的那个值（同 mac EdgeEffect 的原始值）；别的、认不出的都当关。</summary>
    public static EdgeEffect ParseEffect(string? value) => value switch
    {
        "brightness" => EdgeEffect.Brightness,
        "volume" => EdgeEffect.Volume,
        _ => EdgeEffect.Off,
    };

    public static string EffectValue(EdgeEffect effect) => effect switch
    {
        EdgeEffect.Brightness => "brightness",
        EdgeEffect.Volume => "volume",
        _ => "off",
    };

    /// <summary>亮度每格调多少（百分点；Windows 亮度键的一档）。</summary>
    public const int BrightnessStep = 10;

    /// <summary>调一档之后的亮度：夹在 min–max 里。</summary>
    public static int NextBrightness(int current, int steps, int min = 0, int max = 100)
        => Math.Clamp(current + steps * BrightnessStep * Math.Max(1, max - min) / 100, min, max);
}

/// <summary>一格滚轮要去的地方：拨那一格时光标下的顶层窗口（GetAncestor GA_ROOT）、最里面那一层窗口和位置（物理像素）。</summary>
public readonly record struct ScrollTarget(nint Root = 0, nint Window = 0, int X = 0, int Y = 0)
{
    // ponytail: 按物理像素算，没乘缩放；200% 的屏上手晃 20 个逻辑像素就算换了地方。真机觉得太灵再按缩放换算。

    /// <summary>离上一格挪开多远（像素）算换了地方：一边拨一边手会带着鼠标晃几个像素；挪到另一块（侧栏和正文、左右分屏）都远过它。</summary>
    public const int Moved = 40;

    public bool IsSamePlace(ScrollTarget other)
        => Root == other.Root && Math.Sqrt((double)(X - other.X) * (X - other.X) + (double)(Y - other.Y) * (Y - other.Y)) <= Moved;
}

/// <summary>
/// 正在滑的那一段：还没放出去的距离、整数单位的零头、投给谁（同 mac ScrollSmoothing.Motion）。两级：拨下去的先进第一级，每帧按 τ 放一份进第二级，
/// 第二级再按 EaseIn 放出去发掉——起步是软的（第一帧不是最大的那一步），之后照 τ 先快后慢。
/// 柔和模式（PLAN-v74，mac 2026-12-28）：第一级的速度随剩下的线性下降、最后由最低速度接管（Coast），第二级压平大步（Filter）；不到 35 点的
/// 短距离照经典。mac 的常数是「点」（一格 40 点），这里一格 120 个单位：都乘 PointUnits，曲线一模一样，只是整数单位比整数像素细三倍。
/// </summary>
public struct ScrollMotion
{
    /// <summary>两帧之间最多按多久算（线程被耽搁了一阵，不一下子跳过去）。</summary>
    public const double MaxStep = 0.05;

    /// <summary>第二级的时间常数（秒）：约一帧半，起步多大约一帧的延迟（不超过 τ：平滑程度很轻时不拖）。</summary>
    public const double EaseIn = 0.012;

    /// <summary>mac 的一个点是几个滚轮单位（120 / 40）。</summary>
    public const double PointUnits = 3;

    /// <summary>柔和模式第二级的时间常数。</summary>
    private const double SoftEaseIn = 0.048;

    /// <summary>小幅定位（点）仍用经典曲线，两个轴各看各的。</summary>
    private const double MinimumSoftDistance = 35;

    // 柔和模式第一级：默认 τ 为 120 ms 时 9 点 / τ 正好 75 点每秒；短行程放慢中段，末段快停时才到匀速
    private const double CoastPoints = 9;
    private const double DecayScale = 1.25;
    private const double ShortGlidePoints = 52;
    private const double EndSpeedFraction = 0.35;
    private const double ReferenceRate = 75;
    private const double MinimumRate = 60;
    private const double MaxCoastSpeed = 180;
    private const double ResponsiveSpeed = 120;

    private Axis _x;
    private Axis _y;

    /// <summary>还没发出去的（两级加起来）。</summary>
    public readonly double RemainingX => _x.Remaining;

    public readonly double RemainingY => _y.Remaining;

    public ScrollTarget Target { get; private set; }

    public readonly bool IsIdle => RemainingX == 0 && RemainingY == 0;

    /// <summary>
    /// 再拨了一格：换了地方先把没滚完的扔掉（原来那截不跟着鼠标过去、新地方只滚新拨的这一格）；方向反了的也先扔掉
    /// （往下滑着时往上拨一格，马上往上走）；换了轴的也是（上下滑到一半改拨左右：另一个轴剩下的不接着滚，不然画面斜着走；两个轴都有的
    /// 各管各的）。之后的帧投到最近这一格（同一个地方里手晃的那几个像素跟着走）。
    /// </summary>
    public void Add(double dx, double dy, ScrollTarget target = default)
    {
        if (!target.IsSamePlace(Target))
        {
            this = default;
        }

        Target = target;
        if (dx == 0)
        {
            _x = default;
        }

        if (dy == 0)
        {
            _y = default;
        }

        _x.Add(dx);
        _y.Add(dy);
    }

    /// <summary>
    /// 放一帧：dt 是离上一帧多久（秒），返回这一帧发出去的整数单位（左右、上下）；都是 0 时这一帧不用发。τ 是 0 时一帧放完。
    /// interval：这块屏一帧多久（柔和模式按它选末速，真实 dt 只决定这一步放多少，抖动时不换曲线），null = 就用 dt。
    /// point：一个点几个单位（单测照 mac 的数跑时给 1）。
    /// </summary>
    public (int Dx, int Dy) Step(double dt, double tau, GlideMode mode = GlideMode.Classic, double? interval = null, double point = PointUnits)
    {
        var elapsed = Math.Clamp(dt, 0, MaxStep);
        var share = Share(elapsed, tau);
        var filter = new Filter(mode, elapsed, tau, point);
        Coast? coast = mode == GlideMode.Soft && tau > 0 ? new Coast(interval ?? dt, elapsed, tau, point) : null;
        return (_x.Step(share, filter, coast), _y.Step(share, filter, coast));
    }

    private static double Share(double elapsed, double tau) => tau > 0 ? 1 - Math.Exp(-elapsed / tau) : 1;

    /// <summary>第二级：小步照原来的响应，大步额外压平；切换点两边的输出是连着的。</summary>
    private readonly struct Filter
    {
        private readonly double _slow;
        private readonly double _allowance;

        public Filter(GlideMode mode, double elapsed, double tau, double point)
        {
            var fastTime = Math.Min(EaseIn, tau);
            Fast = Share(elapsed, fastTime);
            var slowTime = Math.Min(SoftEaseIn, tau);
            _slow = mode == GlideMode.Classic || slowTime <= fastTime ? Fast : Share(elapsed, slowTime);
            _allowance = ResponsiveSpeed * point * elapsed;
            Shortest = MinimumSoftDistance * point;
        }

        public double Fast { get; }

        /// <summary>这一段短过它（单位）就照经典。</summary>
        public double Shortest { get; }

        public double Output(double staged, bool starting)
        {
            var original = staged * Fast;
            if (_slow >= Fast)
            {
                return original;
            }

            var filtered = Math.Abs(staged) * _slow + _allowance;
            // 还没发过、压平会让第一个整数单位推迟的：按原来的响应攒
            return starting && filtered < 1 ? original : Math.CopySign(Math.Min(Math.Abs(original), filtered), staged);
        }
    }

    /// <summary>第一级：速度随剩下的线性下降、按真实 dt 积分，最后由最低速度接管。</summary>
    private readonly struct Coast
    {
        private readonly double _speed;
        private readonly double _scale;
        private readonly double _elapsed;
        private readonly double _tau;
        private readonly double _point;

        public Coast(double interval, double elapsed, double tau, double point)
        {
            var rate = interval > 0 ? 1 / interval : ReferenceRate;
            (_elapsed, _tau, _point) = (elapsed, tau, point);
            _scale = Math.Min(1, Math.Max(MinimumRate, rate) / ReferenceRate);
            _speed = Math.Min(MaxCoastSpeed, CoastPoints * _scale / tau) * point;
        }

        public double Release(double distance, double start)
        {
            var duration = _tau * (DecayScale + ShortGlidePoints * _point * _scale / start);
            var offset = duration * _speed * EndSpeedFraction;
            return Math.Max(_speed * _elapsed, (distance + offset) * (1 - Math.Exp(-_elapsed / duration)));
        }
    }

    /// <summary>一个轴：还在第一级的、第二级里的、整数单位的零头、这一段从多远开始滑、发过没有。</summary>
    private struct Axis
    {
        private double _pending;
        private double _staged;
        private double _carry;
        private double _start;
        private bool _sent;

        public readonly double Remaining => _pending + _staged;

        public void Add(double distance)
        {
            if (distance != 0 && Remaining != 0 && (distance > 0) != (Remaining > 0))
            {
                this = default;
            }

            _pending += distance;
            _start = Math.Abs(_pending);
        }

        /// <summary>放一帧：第一级放一份进第二级，第二级放一份出去；剩不到 1 个单位就一次放完。</summary>
        public int Step(double share, Filter filter, Coast? coast)
        {
            if (Remaining == 0)
            {
                return 0;
            }

            var soft = coast is not null && _start >= filter.Shortest;
            var part = Release(share, soft ? coast : null);
            _pending -= part;
            _staged += part;
            var sent = _pending == 0 && Math.Abs(_staged) < 1 ? _staged : soft ? filter.Output(_staged, starting: !_sent) : _staged * filter.Fast;
            _staged -= sent;
            // 整数单位才发得出去：零头记着下一帧补，这一段放完了就四舍五入一起发掉
            var last = Remaining == 0;
            var total = sent + _carry;
            var whole = last ? Math.Round(total, MidpointRounding.AwayFromZero) : Math.Truncate(total);
            _carry = last ? 0 : total - whole;
            _sent |= whole != 0;
            return (int)whole;
        }

        private readonly double Release(double share, Coast? coast)
        {
            var distance = Math.Abs(_pending);
            // 短距离和第一次真的发出去之前照经典
            return coast is { } soft && _sent
                ? Math.CopySign(Math.Min(distance, soft.Release(distance, _start)), _pending)
                : distance < 1 ? _pending : _pending * share;
        }
    }
}

/// <summary>
/// 连着快拨（拨一下、手指抬回来、再拨一下……）：第三下起一下比一下远，长文档、长列表里拨到底（PLAN-v74，照 mac ScrollSmoothing.Flicks，
/// 2026-12-30）。只看一格一格的滚轮；停一会儿、拨慢了、换方向、换地方就从头算。一下 = 同方向、两格之间不超过 Gap 秒的一串；至少 MinNotches 格、
/// 快过 MinSpeed 才算快拨，慢慢翻着读的、一次拨一两格的不算。
/// ponytail: 几个数照 mac，都没拿真鼠标量过；拨着拨着突然窜出去就调大 MinNotches、调小 Pause，够不着底就调大 Growth / Limit。
/// </summary>
public struct WheelFlicks
{
    public const double Gap = 0.16;

    /// <summary>两下之间最多停多久（秒）。</summary>
    public const double Pause = 0.4;

    public const int MinNotches = 3;

    /// <summary>一下里每秒至少几格。</summary>
    public const double MinSpeed = 16;

    /// <summary>从第三下起每下再乘多少，最多几倍。</summary>
    public const double Growth = 1.5;

    public const double Limit = 8;

    private ScrollTarget _target;

    /// <summary>上一格的方向：上下 ±1、左右 ±2；0 = 还没有。</summary>
    private int _direction;

    private double _start;
    private double _last;
    private int _notches;

    /// <summary>这一下之前已经连着快拨了几下。</summary>
    private int _streak;

    /// <summary>
    /// 来了一格（dx、dy 是要滑的距离，time 是事件的时刻，秒）：返回这一格该乘几倍。notches：Windows 不加速，有的鼠标拨快了把几格并成一个事件，
    /// 那是真的几格（mac 一个事件一格）。
    /// </summary>
    public double Factor(double dx, double dy, double time, ScrollTarget target = default, int notches = 1)
    {
        var direction = dy != 0 ? (dy > 0 ? 1 : -1) : dx > 0 ? 2 : -2;
        var idle = time - _last;
        if (direction != _direction || idle > Pause || !target.IsSamePlace(_target))
        {
            (_streak, _notches, _start) = (0, 0, time);
        }
        else if (idle > Gap)
        {
            var fast = _notches >= MinNotches && _notches - 1 >= MinSpeed * (_last - _start);
            (_streak, _notches, _start) = (fast ? _streak + 1 : 0, 0, time);
        }

        (_target, _direction, _last) = (target, direction, time);
        _notches += Math.Max(1, notches);
        return Math.Min(Math.Pow(Growth, Math.Max(_streak - 1, 0)), Limit);
    }
}

/// <summary>
/// 滚轮抖一下（便宜的滚轮在一串里夹一格反向，同 mac Bounce）：离上一格不到 Window 秒、和上一格反向的单独一格不理；连着两格反向才算
/// 真的往回拨（真往回拨也只丢第一格）。
/// </summary>
public struct WheelBounce
{
    public const double Window = 0.05;

    private double _lastTime;
    private bool _started;

    /// <summary>上一格认下的方向：上下 ±1、左右 ±2；0 = 还没有。</summary>
    private int _lastDirection;

    /// <summary>上一格是当成抖动扔掉的。</summary>
    private bool _suspect;

    /// <summary>这一格（horizontal：横着的；amount：要滑的距离；time：事件的时刻，秒）认不认。</summary>
    public bool Accept(bool horizontal, double amount, double time)
    {
        var direction = (amount > 0 ? 1 : -1) * (horizontal ? 2 : 1);
        var recent = _started && time - _lastTime < Window;
        _lastTime = time;
        _started = true;
        if (_lastDirection != 0 && direction == -_lastDirection && recent && !_suspect)
        {
            _suspect = true;
            return false;
        }

        _suspect = false;
        _lastDirection = direction;
        return true;
    }
}
