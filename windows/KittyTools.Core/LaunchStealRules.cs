// 慢启动的程序抢走面板键盘时拿不拿回来（PLAN-v41 复查 C3，照 mac Shell/LaunchSteal.swift 的 steals / userActed，纯函数配单测 LaunchStealTests）。
// 点开一个启动慢的程序、它还没起来就呼出剪贴板 / 启动器：它的窗口第一次出来那一下要是把前台拿走了（Windows 的前台锁多数时候挡得住，
// 挡不住的时候），这一下不算数，前台还给原来的程序、面板接着拿键盘。用户自己点别处、Alt+Tab、按别的快捷键时绝不抢。
// 时刻都是 Environment.TickCount64 的毫秒。和 mac 不一样的两处：
// - Windows 没有「启动完了」的通知：「还在启动」按呼出那一刻它一扇看得见的顶层窗口都没有、而且是呼出前 2 分钟以内起的进程认
//   （mac：还没启动完，或启动完不到 2 秒）；早就开着、一直藏在托盘里的程序到这时才弹窗口的不算（起得太早）。
// - 点击只看丢键盘那一刻鼠标键是不是按着（点了它的窗口、任务栏按钮，前台是按下时换的）；mac 看呼出以后有没有点过别处。
//   切虚拟桌面、Alt+Tab 都先把前台交给资源管理器（早就开着），轮不到这里判。
namespace KittyTools.Core;

/// <summary>判这一下要不要拿回来用的数（mac LaunchSteal.Signals）。</summary>
/// <param name="SummonedAt">这次呼出的时刻（开着时再按快捷键拿回键盘也算）。</param>
/// <param name="LostAt">面板丢键盘的时刻。</param>
/// <param name="CreatedAt">抢走前台的进程是什么时候起的。</param>
/// <param name="HadWindowAtOpen">呼出那一刻它已经有看得见的顶层窗口（早就开着，自己跳出来的不管，mac 拍板 D5）。</param>
/// <param name="HidKey">最近一次真键盘按下（不管落到哪）。</param>
/// <param name="OwnKey">最近一次落进本程序的真按键（呼出时记成呼出那一刻）。</param>
/// <param name="ClickAtLoss">丢键盘那一刻鼠标键按着。</param>
/// <param name="Taken">这次呼出已经从它手里拿回过几次。</param>
public readonly record struct LaunchStealSignals(
    long SummonedAt, long LostAt, long CreatedAt, bool HadWindowAtOpen, long HidKey, long OwnKey, bool ClickAtLoss, int Taken);

public static class LaunchStealRules
{
    /// <summary>呼出前多久以内起的进程算「还在启动」（ponytail: 慢的大程序开机后第一次开也就几十秒；更慢的照旧丢键盘）。</summary>
    public const long LaunchWindowMs = 120_000;

    /// <summary>是不是「呼出前点开的慢程序启动时那一下」。</summary>
    public static bool Steals(LaunchStealSignals s)
        => s.CreatedAt <= s.SummonedAt && s.SummonedAt - s.CreatedAt <= LaunchWindowMs && !s.HadWindowAtOpen && s.Taken < 3 &&
           !UserActed(s);

    /// <summary>
    /// 呼出以后、丢键盘之前你在别处做了事：真键盘按下比落进本程序的那次还新（差过 50 ms：Win 键组合、别的程序的快捷键），
    /// 丢键盘前 30 ms 以内的不算（正打着字时被抢，那几下落进了它，不是你转去别处）；或者丢键盘那一刻鼠标键按着。
    /// </summary>
    public static bool UserActed(LaunchStealSignals s)
        => (s.HidKey > s.OwnKey + 50 && s.HidKey < s.LostAt - 30) || s.ClickAtLoss;
}
