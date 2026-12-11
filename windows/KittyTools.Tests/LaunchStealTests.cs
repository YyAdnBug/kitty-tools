// 慢启动的程序抢走面板键盘时拿不拿回来（PLAN-v41 复查 C3）：期望值照 mac KittyToolsTests/LaunchStealTests.swift，只测纯函数。
// 时刻都按「第 95 秒呼出、第 100 秒丢键盘」摆（毫秒）。mac 的「启动完不到 2 秒」「切桌面」「等原 App 回前台时点了别处」Windows 没有对应的数
// （见 LaunchStealRules 文件头），换成「呼出时有没有窗口、起了多久」两条。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class LaunchStealTests
{
    /// <summary>报的那一下：呼出前 3 秒点开、呼出时还没有窗口，呼出以后只在面板里打过字。</summary>
    private static LaunchStealSignals Signals(
        long createdAt = 92_000, bool hadWindow = false, long hidKey = 99_500, long ownKey = 99_500, bool click = false, int taken = 0)
        => new(SummonedAt: 95_000, LostAt: 100_000, CreatedAt: createdAt, HadWindowAtOpen: hadWindow, HidKey: hidKey, OwnKey: ownKey,
            ClickAtLoss: click, Taken: taken);

    [TestMethod]
    public void TakesBackFromAppStillLaunching() => Assert.IsTrue(LaunchStealRules.Steals(Signals()));

    [TestMethod]
    public void OnlyAppsLaunchedBeforeThePanel()
    {
        // 面板里打开的（起得比呼出晚）是你要去的地方
        Assert.IsFalse(LaunchStealRules.Steals(Signals(createdAt: 96_000)));
    }

    [TestMethod]
    public void OnlyDuringTheLaunch()
    {
        // 呼出时已经有窗口（早就开着、自己跳出来）不算；起了两分钟以上的（托盘里的程序到这时才弹窗口）不算
        Assert.IsFalse(LaunchStealRules.Steals(Signals(hadWindow: true)));
        Assert.IsTrue(LaunchStealRules.Steals(Signals(createdAt: 95_000 - LaunchStealRules.LaunchWindowMs)));
        Assert.IsFalse(LaunchStealRules.Steals(Signals(createdAt: 95_000 - LaunchStealRules.LaunchWindowMs - 1)));
    }

    [TestMethod]
    public void KeyThatWentElsewhereIsYours()
    {
        // 别的程序的快捷键：真按键比落进本程序的新，呼出以后多久以前都算
        Assert.IsFalse(LaunchStealRules.Steals(Signals(hidKey: 99_800, ownKey: 99_200)));
        Assert.IsFalse(LaunchStealRules.Steals(Signals(hidKey: 96_000, ownKey: 95_000)));
        // 呼出之前按的（呼出时落进本程序的那次记成呼出那一刻）不算
        Assert.IsTrue(LaunchStealRules.Steals(Signals(hidKey: 94_900, ownKey: 95_000)));
        // 正打着字被抢：丢键盘前 30 ms 内落进慢程序的那一下不算你转去别处
        Assert.IsTrue(LaunchStealRules.Steals(Signals(hidKey: 99_990, ownKey: 99_900)));
    }

    [TestMethod]
    public void ClickIsYours()
    {
        // 丢键盘那一刻鼠标键按着：点了它的窗口、任务栏，是你要去那里
        Assert.IsFalse(LaunchStealRules.Steals(Signals(click: true)));
        Assert.IsTrue(LaunchStealRules.UserActed(Signals(click: true)));
    }

    [TestMethod]
    public void AtMostThreeTimesPerApp()
    {
        Assert.IsTrue(LaunchStealRules.Steals(Signals(taken: 2)));
        Assert.IsFalse(LaunchStealRules.Steals(Signals(taken: 3)));
    }
}
