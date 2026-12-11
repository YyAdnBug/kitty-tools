// 平滑滚动（插件，PLAN-v31 S1–S6，照 mac SmoothScroll/ScrollSmoothing.swift：f9252831、2614ae4a、bd4141a8、28ba3264）的纯函数，
// 单测锁住（SmoothScrollTests）。执行层在 App 的 SmoothScroll/（低级鼠标钩子 + 注入线程）。和 mac 一样的做法：「目标 + 指数逼近」。
// - 归不归它管（Decide）：只管一格一格的鼠标滚轮——WM_MOUSEWHEEL / WM_MOUSEHWHEEL 的 delta 是 120 的整数倍。不是整数倍的
//   （精确式触控板两指滑、带高分辨率滚轮的鼠标）本来就是一小段一小段平滑的，原样放过、也不反向（mac 放过触控板；Windows 认不出
//   发送设备，按 delta 认，见 ponytail）。别的程序注入的（LLMHF_INJECTED：远程控制、自动化、老的触控板驱动、我们自己发的帧）原样放过。
//   停用的程序在前台时不平滑、照样反向（PLAN-v45 R245，mac issue #89 594bb9fc：原来连反向一起不管，远程桌面、虚拟机里反向不起作用；
//   反向是这只鼠标的方向，哪个程序里都一样）。我们自己的截图框选、长截图按物理方向换层 / 滚动，那时整个放过（执行层不交给 Decide）。Alt 按着时不平滑（临时关掉）；Ctrl 按着时不平滑（缩放交给程序）；反向不看修饰键，照样反。
//   Shift 按着时照样平滑、仍是竖着的滚轮：Windows 上「Shift + 滚轮 = 左右滚」是各个程序自己做的（浏览器、Office、资源管理器），
//   发出去的每一帧 Shift 还按着，程序照它自己的习惯左右滚（mac 是系统把滚轮换成横向，这里换了反而会被有的程序再换回去）。
//   平滑程度拉到 0 = 不平滑、只反向。
// - 滚多远：一格（120）× 「滚动距离」（50–300%）。系统设置里「一次滚动多少行」照常起作用（程序按 delta / 120 × 行数滚）。
// - 怎么滑（Motion）：每格加进「还没滚完的」，一帧帧放出去，每帧放剩下的 1 - e^(-dt/τ)（先快后慢），τ 由「平滑程度」定；
//   剩不到 1 个单位就一次放完、停下。滚轮单位只能整数地发，零头攒着下一帧补：放出去的加起来一点不差。往回拨一格把没滚完的扔掉、
//   马上往回走；紧跟在一串里的单独一格反向当成滚轮抖了一下，不理（Bounce）。
// - 投给谁（Target，mac issue #50）：每格记下光标下的顶层窗口和位置；再拨一格换了地方（另一个顶层窗口、同一扇里挪开 40 像素以上）
//   原来没滚完的扔掉。滑着时光标挪到别的窗口，剩下那段投回原来的窗口（执行层：PostMessage 给拨那一格时光标下的窗口），不跟着光标走。
// - 屏幕边上的滚轮（mac issue #71，EdgeStep / EdgeAt）：指针顶在设了动作的那条外沿上时，一格一格的滚轮换成调一档亮度或音量
//   （按着修饰键、停用的程序、触控板照常）。往前拨（远离自己，delta 为正）是调高。
// ponytail: 认触控板只看 delta 是不是 120 的整数倍：有的老触控板驱动发 120 的整数倍（会被当成鼠标滚轮平滑）、带高分辨率滚轮的鼠标
// 不平滑也不反向。真要分设备得另开 Raw Input 对上每个滚轮事件是哪台设备发的，等真机反馈再做。
namespace KittyTools.Core;

/// <summary>设置（UI 线程读设置拼好，交给钩子线程；键名同 mac Prefs.smoothScroll*）。</summary>
public sealed record ScrollSettings(int Strength = 50, int Speed = 100, bool ReverseVertical = false, bool ReverseHorizontal = false)
{
    public const int MinSpeed = 50;
    public const int MaxSpeed = 300;

    /// <summary>平滑程度 0 = 不平滑、只反向。</summary>
    public bool Smooths => Strength > 0;

    /// <summary>指数逼近的时间常数（秒）：1 → 约 40 ms，50 → 120 ms（约 0.36 秒滑完九成五），100 → 200 ms（同 mac）。</summary>
    public double Tau => 0.04 + Math.Clamp(Strength, 0, 100) / 100.0 * 0.16;

    /// <summary>一格放出去多少滚轮单位（120 × 滚动距离；同步、导入来的值夹进 50–300%）。</summary>
    public double UnitsPerNotch => ScrollSmoothing.Notch * Math.Clamp(Speed, MinSpeed, MaxSpeed) / 100.0;
}

/// <summary>钩子里拿到的一个滚轮事件（MSLLHOOKSTRUCT 的 mouseData 高 16 位 + 修饰键，取成值好测）。</summary>
public readonly record struct WheelInput(int Delta, bool Horizontal = false, bool Alt = false, bool Shift = false, bool Control = false, bool Injected = false)
{
    /// <summary>一格一格的鼠标滚轮（120 的整数倍）。</summary>
    public bool Notched => Delta != 0 && Delta % ScrollSmoothing.Notch == 0;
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
    /// 这一格怎么办。excluded：前台程序停用了平滑滚动（停用名单、自带的虚拟机远程桌面、全屏游戏）——不平滑、照样反向（同按着 Alt 的一格）。
    /// </summary>
    public static WheelDecision Decide(WheelInput wheel, ScrollSettings settings, bool excluded)
    {
        if (wheel.Injected || !wheel.Notched)
        {
            return WheelDecision.Pass;
        }

        var flip = wheel.Horizontal ? settings.ReverseHorizontal : settings.ReverseVertical;
        var delta = flip ? -wheel.Delta : wheel.Delta;
        if (excluded || wheel.Alt || wheel.Control || !settings.Smooths)
        {
            return flip ? new WheelDecision(WheelAction.Flip, delta) : WheelDecision.Pass;
        }

        return new WheelDecision(WheelAction.Smooth, (double)delta / Notch * settings.UnitsPerNotch);
    }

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
    };

    /// <summary>前台程序停没停用平滑（反向照旧）：用户的名单（exe 名，不分大小写）、自带的那几个、全屏游戏 / 放映。</summary>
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
    /// 这一格要不要换成调一档：一格一格的竖着的滚轮、没按修饰键、不是注入的、前台没停用才换；返回调高（+1）还是调低（-1），null = 照常滚。
    /// 按手上的方向算：往前拨（delta 为正）是调高，不管插件里的反向开关。
    /// </summary>
    public static int? EdgeStep(WheelInput wheel, bool excluded)
        => excluded || wheel.Injected || !wheel.Notched || wheel.Horizontal || wheel.Alt || wheel.Shift || wheel.Control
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

/// <summary>正在滑的那一段：还没放出去的距离、整数单位的零头、投给谁（同 mac ScrollSmoothing.Motion）。</summary>
public struct ScrollMotion
{
    /// <summary>两帧之间最多按多久算（线程被耽搁了一阵，不一下子跳过去）。</summary>
    public const double MaxStep = 0.05;

    private double _carryX;
    private double _carryY;

    public double RemainingX { get; private set; }

    public double RemainingY { get; private set; }

    public ScrollTarget Target { get; private set; }

    public readonly bool IsIdle => RemainingX == 0 && RemainingY == 0;

    /// <summary>
    /// 再拨了一格：换了地方先把没滚完的扔掉（原来那截不跟着鼠标过去、新地方只滚新拨的这一格）；方向反了的也先扔掉
    /// （往下滑着时往上拨一格，马上往上走）。之后的帧投到最近这一格（同一个地方里手晃的那几个像素跟着走）。
    /// </summary>
    public void Add(double dx, double dy, ScrollTarget target = default)
    {
        if (!target.IsSamePlace(Target))
        {
            this = default;
        }

        Target = target;
        if (dy != 0 && RemainingY != 0 && (dy > 0) != (RemainingY > 0))
        {
            (RemainingY, _carryY) = (0, 0);
        }

        if (dx != 0 && RemainingX != 0 && (dx > 0) != (RemainingX > 0))
        {
            (RemainingX, _carryX) = (0, 0);
        }

        RemainingX += dx;
        RemainingY += dy;
    }

    /// <summary>放一帧：dt 是离上一帧多久（秒），返回这一帧发出去的整数单位（左右、上下）；都是 0 时这一帧不用发。</summary>
    public (int Dx, int Dy) Step(double dt, double tau)
    {
        var elapsed = Math.Min(Math.Max(dt, 0), MaxStep);
        var share = tau > 0 ? 1 - Math.Exp(-elapsed / tau) : 1;
        var remainingX = RemainingX;
        var remainingY = RemainingY;
        var x = Take(ref remainingX, share);
        var y = Take(ref remainingY, share);
        RemainingX = remainingX;
        RemainingY = remainingY;
        return (Whole(x, ref _carryX, remainingX == 0), Whole(y, ref _carryY, remainingY == 0));
    }

    /// <summary>从剩下的里取一份；剩得不到 1 个单位就整个取走。</summary>
    private static double Take(ref double remaining, double share)
    {
        if (remaining == 0)
        {
            return 0;
        }

        if (Math.Abs(remaining) < 1)
        {
            var all = remaining;
            remaining = 0;
            return all;
        }

        var part = remaining * share;
        remaining -= part;
        return part;
    }

    /// <summary>小数单位攒着：发整数的那部分，零头记下（下一帧补）；这一段放完了（last）就把零头四舍五入一起发掉。</summary>
    private static int Whole(double value, ref double carry, bool last)
    {
        var total = value + carry;
        var rounded = last ? Math.Round(total, MidpointRounding.AwayFromZero) : Math.Truncate(total);
        carry = last ? 0 : total - rounded;
        return (int)rounded;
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
