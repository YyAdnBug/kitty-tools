// 保持唤醒（PLAN-v20 K1 K2，照 mac KeepAwakeTests，f48c5d2e）的纯函数：定时的时段（工作日、跨午夜、全天、关着）、下一次要变的时刻、
// 读写，启动器「awake …」的解析和那几行，剩多久的说法；插件没添加时启动器里「添加…插件」那一行；自动停（PLAN-v56）的判断。
// 执行层（电源请求、到点、醒来、锁屏和电量的通知）不测。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class KeepAwakeTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    /// <summary>2026-11-16 是周一；给的是北京时间，返回 UTC。</summary>
    private static DateTime At(int day, int hour, int minute = 0)
        => TimeZoneInfo.ConvertTimeToUtc(new DateTime(2026, 11, day, hour, minute, 0, DateTimeKind.Unspecified), Zone);

    [TestMethod]
    public void WorkdaysWindow()
    {
        var plan = new KeepAwakeSchedule { IsOn = true };
        Assert.IsTrue(plan.Contains(At(16, 10), Zone));
        Assert.IsFalse(plan.Contains(At(16, 8, 59), Zone));
        Assert.IsFalse(plan.Contains(At(16, 18), Zone), "结束那一刻已经出了时段");
        Assert.IsFalse(plan.Contains(At(21, 10), Zone), "周六");
        Assert.AreEqual(At(16, 9), plan.NextChange(At(16, 8), Zone));
        Assert.AreEqual(At(16, 18), plan.NextChange(At(16, 10), Zone));
        Assert.AreEqual(At(23, 9), plan.NextChange(At(20, 19), Zone), "周五下班之后：下一次是下周一 9 点");
        Assert.AreEqual("工作日 9:00–18:00", plan.Summary);
    }

    [TestMethod]
    public void OvernightWindow()
    {
        // 结束早于开始 = 跨午夜，算在开始那天：周五 22:00 管到周六 2:00，周四晚上不算
        var plan = new KeepAwakeSchedule { IsOn = true, Weekdays = new[] { 6 }, Start = 22 * 60, End = 2 * 60 };
        Assert.IsTrue(plan.Contains(At(20, 23), Zone));
        Assert.IsTrue(plan.Contains(At(21, 1), Zone));
        Assert.IsFalse(plan.Contains(At(21, 3), Zone));
        Assert.IsFalse(plan.Contains(At(19, 23), Zone));
        Assert.AreEqual(At(21, 2), plan.NextChange(At(21, 1), Zone));
        Assert.AreEqual("周五 22:00–次日 2:00", plan.Summary);
    }

    [TestMethod]
    public void AllDayAndOff()
    {
        var allDay = new KeepAwakeSchedule { IsOn = true, Weekdays = Enumerable.Range(1, 7).ToArray(), AllDay = true };
        Assert.IsTrue(allDay.Contains(At(22, 12), Zone));
        Assert.AreEqual("每天 全天", allDay.Summary);
        Assert.IsNull(allDay.NextChange(At(22, 12), Zone), "每天全天：一直在时段里，半夜的接缝不算");
        var sunday = new KeepAwakeSchedule { IsOn = true, Weekdays = new[] { 1 }, AllDay = true };
        Assert.IsTrue(sunday.Contains(At(22, 23, 59), Zone));
        Assert.IsFalse(sunday.Contains(At(23, 0, 30), Zone));
        // 工作日全天：周一到周五连成一段，下一次变是周六 0 点（不是每个半夜）
        var workdays = new KeepAwakeSchedule { IsOn = true, AllDay = true };
        Assert.AreEqual(At(21, 0), workdays.NextChange(At(17, 12), Zone));
        // 开始等于结束（拨时间时两边短暂相等）不当全天：那天没有时段
        var blank = new KeepAwakeSchedule { IsOn = true, Start = 9 * 60, End = 9 * 60 };
        Assert.IsFalse(blank.Contains(At(16, 9), Zone));
        var off = new KeepAwakeSchedule();
        Assert.IsFalse(off.Contains(At(16, 10), Zone));
        Assert.IsNull(off.NextChange(At(16, 8), Zone));
        var noDays = new KeepAwakeSchedule { IsOn = true, Weekdays = Array.Empty<int>() };
        Assert.IsNull(noDays.NextChange(At(16, 8), Zone));
    }

    [TestMethod]
    public void ScheduleStorage()
    {
        // 读写：往返不变；读不出的回到默认；越界的夹回来；写法和 mac 的偏好里那份 JSON 逐字节一样（键按字母排）
        var plan = new KeepAwakeSchedule { IsOn = true, Weekdays = new[] { 7, 1 }, Start = 60, End = 120 };
        Assert.AreEqual(plan, KeepAwakeSchedule.Decode(plan.Encode()));
        Assert.AreEqual("""{"allDay":false,"end":120,"isOn":true,"start":60,"weekdays":[1,7]}""", plan.Encode());
        Assert.AreEqual(new KeepAwakeSchedule(), KeepAwakeSchedule.Decode(""));
        Assert.AreEqual(new KeepAwakeSchedule(), KeepAwakeSchedule.Decode("不是 JSON"));
        var wild = KeepAwakeSchedule.Decode("""{"isOn":true,"weekdays":[0,2,9],"start":-5,"end":99999}""");
        CollectionAssert.AreEqual(new[] { 2 }, wild.Weekdays.ToArray());
        Assert.AreEqual(0, wild.Start);
        Assert.AreEqual(24 * 60 - 1, wild.End);
        Assert.AreEqual("周末 1:00–2:00", plan.Summary);
        Assert.AreEqual("周一、周三 9:00–18:00", (new KeepAwakeSchedule { Weekdays = new[] { 4, 2 } }).Summary);
    }

    [TestMethod]
    public void ParsePhrases()
    {
        var now = At(16, 10);
        Assert.IsInstanceOfType<KeepAwakeParsed.Empty>(KeepAwakePlan.Parse("", now, Zone));
        Assert.IsInstanceOfType<KeepAwakeParsed.Indefinitely>(KeepAwakePlan.Parse("无限期", now, Zone));
        Assert.AreEqual(new KeepAwakeParsed.Until(now.AddHours(2), "2 小时"), KeepAwakePlan.Parse("2小时", now, Zone));
        Assert.AreEqual(new KeepAwakeParsed.Until(now.AddMinutes(90), "1 小时 30 分钟"), KeepAwakePlan.Parse("90m", now, Zone));
        Assert.AreEqual(new KeepAwakeParsed.Until(At(16, 18), "到 18:00"), KeepAwakePlan.Parse("到18点", now, Zone));
        Assert.AreEqual(new KeepAwakeParsed.Until(At(16, 18, 30), "到 18:30"), KeepAwakePlan.Parse("until 18:30", now, Zone));
        // 汉字数字跟着提醒的解析认（mac 2027-01-01）
        Assert.AreEqual(new KeepAwakeParsed.Until(now.AddMinutes(150), "2 小时 30 分钟"), KeepAwakePlan.Parse("两个半小时", now, Zone));
        Assert.AreEqual(new KeepAwakeParsed.Until(At(16, 18), "到 18:00"), KeepAwakePlan.Parse("到十八点", now, Zone));
        Assert.IsInstanceOfType<KeepAwakeParsed.Invalid>(KeepAwakePlan.Parse("喝水", now, Zone));
        Assert.IsInstanceOfType<KeepAwakeParsed.Invalid>(KeepAwakePlan.Parse("2小时 下载", now, Zone));
    }

    [TestMethod]
    public void Wording()
    {
        var now = At(16, 10);
        Assert.AreEqual("无限期", KeepAwakePlan.Remaining(null, now));
        Assert.AreEqual("还剩 1 小时 12 分", KeepAwakePlan.Remaining(now.AddMinutes(72), now));
        Assert.AreEqual("还剩 2 小时", KeepAwakePlan.Remaining(now.AddHours(2), now));
        Assert.AreEqual("还剩 42 分", KeepAwakePlan.Remaining(now.AddMinutes(42), now));
        Assert.AreEqual("还剩不到 1 分钟", KeepAwakePlan.Remaining(now.AddSeconds(30), now));
        Assert.AreEqual("18:05", KeepAwakePlan.Moment(At(16, 18, 5), now, Zone));
        Assert.AreEqual("明天 8:00", KeepAwakePlan.Moment(At(17, 8), now, Zone));
        Assert.AreEqual("2h", KeepAwakePlan.Query("awake 2h"));
        Assert.AreEqual("到18点", KeepAwakePlan.Query("Awake 到18点"));
        Assert.IsNull(KeepAwakePlan.Query("awake"));
        Assert.IsNull(KeepAwakePlan.Query("awakening"));
        // 中文关键词后面不打空格也认；只打关键词本身不算
        Assert.AreEqual("2小时", KeepAwakePlan.Query("保持唤醒2小时"));
        Assert.IsNull(KeepAwakePlan.Query("保持唤醒"));
    }

    [TestMethod]
    public void StoppedOffersToResume()
    {
        // 自动停掉手动那一段要说的（mac stoppedByLockOffersToResume）：原因没了、原来那一段还没过点的带「接着保持唤醒」
        var now = At(16, 10);
        var locked = new KeepAwakePause(KeepAwakePauseKind.Locked);
        var low = new KeepAwakePause(KeepAwakePauseKind.Battery, 20);
        Assert.AreEqual(("锁屏时停了保持唤醒", "要接着保持唤醒就再开一次", true), KeepAwakePlan.Stopped(locked, null, now.AddHours(2), now));
        Assert.AreEqual(("锁屏时停了保持唤醒", "要接着保持唤醒就再开一次", true), KeepAwakePlan.Stopped(locked, null, DateTime.MaxValue, now));
        Assert.IsFalse(KeepAwakePlan.Stopped(locked, null, now, now).Resumes, "锁着时就过了点");
        // 锁着屏时电量低停的，解锁时已经接上电源了
        Assert.AreEqual(("已停止保持唤醒", "电量低于 20%", true), KeepAwakePlan.Stopped(low, null, now.AddHours(2), now));
        // 原因还在：按了也开不起来，说怎么才能再开
        Assert.AreEqual(("已停止保持唤醒", "电量低于 20% · 接上电源后可以再开", false), KeepAwakePlan.Stopped(low, low, now.AddHours(2), now));
        Assert.AreEqual(("锁屏时停了保持唤醒", "电量低于 20% · 接上电源后可以再开", false), KeepAwakePlan.Stopped(locked, low, now.AddHours(2), now));
    }

    [TestMethod]
    public void LauncherRows()
    {
        // 「awake …」那几行：什么都没写列五档（目标各不相同）；开着时第一行是停止；认不出给提示
        var now = At(16, 10);
        var presets = KeepAwakeLauncher.Items("", null, now, Zone);
        CollectionAssert.AreEqual(
            new[] { "保持唤醒 30 分钟", "保持唤醒 1 小时", "保持唤醒 2 小时", "保持唤醒 5 小时", "保持唤醒 无限期" },
            presets.Select(item => item.Title).ToArray());
        Assert.AreEqual(presets.Count, presets.Select(item => item.Target).Distinct().Count());
        Assert.AreEqual("到 11:00", presets[1].Subtitle);
        Assert.AreEqual("直到你停止", presets[4].Subtitle);
        var running = KeepAwakeLauncher.Items("2小时", "还剩 42 分", now, Zone);
        CollectionAssert.AreEqual(new[] { "停止保持唤醒", "保持唤醒 2 小时" }, running.Select(item => item.Title).ToArray());
        Assert.AreEqual("保持唤醒中 · 还剩 42 分", running[0].Subtitle);
        Assert.AreEqual("2小时", running[1].Payload);
        var bad = KeepAwakeLauncher.Items("喝水", null, now, Zone);
        CollectionAssert.AreEqual(new[] { KeepAwakeLauncher.Prefix + "hint" }, bad.Select(item => item.Target).ToArray());
    }

    [TestMethod]
    public void PluginOffersNeedAWholeWordOrALongEnoughStart()
    {
        // 照 mac pluginOffers（Windows 只有保持唤醒一个插件，§0）
        var plugins = new[] { new PluginInfo("keepAwake", "保持唤醒", "不让电脑睡", new[] { "awake", "保持唤醒", "防息屏", "防止睡眠", "caffeinate" }) };
        List<string> Offered(string typed, params string[] added)
            => PluginOffers.For(typed, plugins, added.ToHashSet()).Select(item => item.Title).ToList();

        CollectionAssert.AreEqual(new[] { "添加「保持唤醒」插件" }, Offered("awake"));
        CollectionAssert.AreEqual(new[] { "添加「保持唤醒」插件" }, Offered("awake 2小时"));
        CollectionAssert.AreEqual(new[] { "添加「保持唤醒」插件" }, Offered("awak"));
        CollectionAssert.AreEqual(new[] { "添加「保持唤醒」插件" }, Offered("保持"));
        CollectionAssert.AreEqual(new[] { "添加「保持唤醒」插件" }, Offered("保持唤醒2小时"));
        Assert.AreEqual(0, Offered("ca").Count + Offered("aw").Count + Offered("safari").Count);
        Assert.AreEqual(0, Offered("awakening").Count, "英文的词后面紧跟字母不算");
        Assert.AreEqual(0, Offered("awake", "keepAwake").Count, "添加了就不出");
        Assert.AreEqual(PluginOffers.Prefix + "keepAwake", PluginOffers.For("防息屏", plugins, new HashSet<string>())[0].Target);
    }

    [TestMethod]
    public void AppTrigger()
    {
        // 期望值照 mac appTrigger（bundle id 换成 exe 名）：名单里正开着的按名单的顺序取第一个；exe 名不分大小写；没开着、名单空着是 null
        var running = new List<(string Exe, string Name)> { ("chrome.exe", "Google Chrome"), ("devenv.exe", "Visual Studio"), ("devenv.exe", "Visual Studio 2") };
        Assert.AreEqual("Visual Studio", KeepAwakePlan.Trigger(new[] { "devenv.exe" }, running)?.Name);
        Assert.AreEqual("Google Chrome", KeepAwakePlan.Trigger(new[] { "none.exe", "CHROME.EXE", "devenv.exe" }, running)?.Name);
        Assert.IsNull(KeepAwakePlan.Trigger(new[] { "none.exe" }, running));
        Assert.IsNull(KeepAwakePlan.Trigger(Array.Empty<string>(), running));
        Assert.IsNull(KeepAwakePlan.Trigger(new[] { "chrome.exe" }, new List<(string Exe, string Name)>()));
        // 本 App 自己（一直开着）不算
        Assert.IsNull(KeepAwakePlan.Trigger(new[] { "KittyTools.exe" }, new List<(string Exe, string Name)> { ("KittyTools.exe", "Kitty Tools") }, own: "kittytools.exe"));
    }

    [TestMethod]
    public void PauseReasons()
    {
        // 期望值照 mac pauseReasons（低电量模式 → 节能模式）：没给的 = 没锁、没开节能模式、没电池、屏幕也不熄、两个开关都开、阈值 20
        static KeepAwakePause? Pause(
            bool locked = false, bool saver = false, (bool Plugged, int Percent)? power = null, bool display = true,
            bool onLock = true, bool onBattery = true, int threshold = 20, bool paused = false)
            => KeepAwakePlan.Pause(locked, saver, power, display, onLock, onBattery, threshold, paused);
        var lockedPause = new KeepAwakePause(KeepAwakePauseKind.Locked);
        var saverPause = new KeepAwakePause(KeepAwakePauseKind.EnergySaver);
        var lowPause = new KeepAwakePause(KeepAwakePauseKind.Battery, 20);

        Assert.IsNull(Pause());
        Assert.AreEqual<KeepAwakePause?>(lockedPause, Pause(locked: true));
        Assert.IsNull(Pause(locked: true, onLock: false));
        Assert.IsNull(Pause(locked: true, display: false), "屏幕照常熄的那一档：熄屏就可能自己锁屏，不因为它停");
        Assert.AreEqual<KeepAwakePause?>(lockedPause, Pause(locked: true, saver: true, power: (false, 50)), "先说锁屏");

        // 节能模式：只在有电池、没接电源时
        Assert.AreEqual<KeepAwakePause?>(saverPause, Pause(saver: true, power: (false, 80)));
        Assert.IsNull(Pause(saver: true, power: (true, 80)));
        Assert.IsNull(Pause(saver: true), "没有电池的电脑不认");
        Assert.IsNull(Pause(saver: true, power: (false, 80), onBattery: false));

        // 电量低
        Assert.AreEqual<KeepAwakePause?>(lowPause, Pause(power: (false, 19)));
        Assert.IsNull(Pause(power: (false, 20)));
        Assert.IsNull(Pause(power: (true, 5)));
        Assert.AreEqual<KeepAwakePause?>(new KeepAwakePause(KeepAwakePauseKind.Battery, 50), Pause(power: (false, 40), threshold: 50));
        Assert.IsNull(Pause(power: (false, 5), onBattery: false));

        // 回差：停着时 20、21 还算低，22 才接着来；接上电源马上接着来
        Assert.AreEqual<KeepAwakePause?>(lowPause, Pause(power: (false, 20), paused: true));
        Assert.AreEqual<KeepAwakePause?>(lowPause, Pause(power: (false, 21), paused: true));
        Assert.IsNull(Pause(power: (false, 22), paused: true));
        Assert.IsNull(Pause(power: (true, 20), paused: true));

        Assert.AreEqual("电量低于 20%", lowPause.Reason);
        Assert.AreEqual("锁屏了", lockedPause.Reason);
        Assert.AreEqual("开着节能模式", saverPause.Reason);
        // 两个开关都关着时，什么情况下手动开都开得了（mac beginIgnoresPauseWhenSwitchedOff）
        Assert.IsNull(Pause(locked: true, saver: true, power: (false, 1), onLock: false, onBattery: false));
    }

    [TestMethod]
    public void StopOnLockIsOffUnlessTouched()
    {
        // mac lockWhileSessionRuns 的三种：没存过、关、开。Windows 的设置文件每一项都写着，「动过」看 SyncStoredKeys
        var touched = new[] { "ThemeName", KeepAwakePlan.StopOnLockField };
        Assert.IsFalse(KeepAwakePlan.StopOnLockAfterUpgrade(true, null), "很旧的版本：没有记录，当没碰过");
        Assert.IsFalse(KeepAwakePlan.StopOnLockAfterUpgrade(true, new[] { "ThemeName" }), "一直是原来的默认");
        Assert.IsTrue(KeepAwakePlan.StopOnLockAfterUpgrade(true, touched), "关过又自己打开的不变");
        Assert.IsFalse(KeepAwakePlan.StopOnLockAfterUpgrade(false, touched), "自己关掉的不变");
    }

    [TestMethod]
    public void PluggedInOnlyLockPauses()
    {
        // 期望值照 mac pluggedInOnlyLockPauses：接着电源时节能模式、电量低都不停，只有锁屏会
        static KeepAwakePause? Pause(bool locked, bool stopOnLock = true)
            => KeepAwakePlan.Pause(locked, true, (true, 5), true, stopOnLock, true, 50, pausedForBattery: true);
        Assert.IsNull(Pause(locked: false));
        Assert.AreEqual<KeepAwakePause?>(new KeepAwakePause(KeepAwakePauseKind.Locked), Pause(locked: true));
        Assert.IsNull(Pause(locked: true, stopOnLock: false));
    }

    [TestMethod]
    public void BatteryReadings()
    {
        // GetSystemPowerStatus 的三个字节：没有电池、读不出来的不认；接没接电源读不出来当成接着
        Assert.AreEqual<(bool Plugged, int Percent)?>((false, 57), KeepAwakePlan.Power(0, 0, 57));
        Assert.AreEqual<(bool Plugged, int Percent)?>((true, 100), KeepAwakePlan.Power(1, 1 | 8, 100));
        Assert.AreEqual<(bool Plugged, int Percent)?>((true, 40), KeepAwakePlan.Power(255, 0, 40));
        Assert.IsNull(KeepAwakePlan.Power(1, 128, 255), "台式机：没有电池");
        Assert.IsNull(KeepAwakePlan.Power(0, 255, 50), "电池标志读不出来");
        Assert.IsNull(KeepAwakePlan.Power(0, 0, 255), "电量读不出来");

        CollectionAssert.Contains(KeepAwakePlan.BatteryThresholds, 20);
        Assert.AreEqual(50, KeepAwakePlan.Threshold(50));
        Assert.AreEqual(20, KeepAwakePlan.Threshold(0));
        Assert.AreEqual(20, KeepAwakePlan.Threshold(25), "导入的、手改过的不在那几档里");
    }
}
