// PLAN-v45 块 7 复查：提醒的「开会、通话时」（Core ReminderCalls，照 mac 6e454d02 N6）。期望值照 mac SystemFocusTests 的
// callsCountAsFocus / callNeedsSomeoneElseOnTheMicrophone / callDebounce 和 ReminderCenterTests 的 focusOutcome / heldBack / audible 口径；
// Windows 没有专注模式和滤镜那两支，麦克风认的是系统隐私记录（停止时刻 0 = 正在用、停下不到 25 秒照算），不是 CoreAudio 的进程。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ReminderCallsTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 2, 0, 0, DateTimeKind.Utc);

    private static long At(double secondsAgo) => Now.AddSeconds(-secondsAgo).ToFileTimeUtc();

    /// <summary>设置那一档：没开「开会算」是照常；读不出来的按 light；照常 = 关掉开关、mac 专注模式那一档不动。</summary>
    [TestMethod]
    public void Setting_TwoKeysMakeOneChoice()
    {
        Assert.AreEqual(ReminderCalls.Light, ReminderCalls.Setting(true, "light"));
        Assert.AreEqual(ReminderCalls.Hold, ReminderCalls.Setting(true, "hold"));
        Assert.AreEqual(ReminderCalls.Normal, ReminderCalls.Setting(true, "normal"));
        Assert.AreEqual(ReminderCalls.Normal, ReminderCalls.Setting(false, "hold"), "开会不算：照常");
        Assert.AreEqual(ReminderCalls.Light, ReminderCalls.Setting(true, "follow"), "mac 的 follow 兜底同挂图标");
        Assert.AreEqual(ReminderCalls.Light, ReminderCalls.Setting(true, null));

        Assert.AreEqual((true, (string?)"hold"), ReminderCalls.Choose(ReminderCalls.Hold, "light"));
        Assert.AreEqual((true, (string?)"light"), ReminderCalls.Choose(ReminderCalls.Light, "normal"));
        Assert.AreEqual((false, (string?)"hold"), ReminderCalls.Choose(ReminderCalls.Normal, "hold"), "选照常只关开关，mac 专注模式的档留着");
        foreach (var style in ReminderCalls.Styles)
        {
            var (calls, stored) = ReminderCalls.Choose(style, "hold");
            Assert.AreEqual(style, ReminderCalls.Setting(calls, stored), "选了什么读回来就是什么");
        }
    }

    /// <summary>mac callsCountAsFocus（没开专注模式的那几行）：开会时按设置那一档，没在开会照常。</summary>
    [TestMethod]
    public void Effective_OnlyWhileInCall()
    {
        Assert.AreEqual(ReminderCalls.Light, ReminderCalls.Effective(true, "light", inCall: true));
        Assert.AreEqual(ReminderCalls.Hold, ReminderCalls.Effective(true, "hold", inCall: true));
        Assert.AreEqual(ReminderCalls.Normal, ReminderCalls.Effective(true, "normal", inCall: true));
        Assert.AreEqual(ReminderCalls.Normal, ReminderCalls.Effective(true, "hold", inCall: false));
        Assert.AreEqual(ReminderCalls.Normal, ReminderCalls.Effective(false, "hold", inCall: true));
    }

    /// <summary>mac focusOutcome：挂得上就压着；挂不上的 light 照弹、不出声；两种都让间隔类歇着；hold 一直压着。</summary>
    [TestMethod]
    public void Outcome_MatchesMac()
    {
        Assert.AreEqual((false, false, false), ReminderCalls.Outcome(ReminderCalls.Normal, canPin: true));
        Assert.AreEqual((true, false, true), ReminderCalls.Outcome(ReminderCalls.Light, canPin: true));
        Assert.AreEqual((false, true, true), ReminderCalls.Outcome(ReminderCalls.Light, canPin: false));
        Assert.AreEqual((true, false, true), ReminderCalls.Outcome(ReminderCalls.Hold, canPin: false));
    }

    /// <summary>mac heldBack / audible：开了「开会、通话时也照常提醒」的不压着、照样出声。</summary>
    [TestMethod]
    public void HeldBackAndAudible_SkipUrgentOnes()
    {
        var plain = new Reminder { Id = "a", Title = "喝水" };
        var urgent = new Reminder { Id = "b", Title = "吃药", DuringFocus = true };
        var list = new List<Reminder> { plain, urgent };
        CollectionAssert.AreEqual(new[] { "a" }, ReminderCalls.HeldBack(new[] { "a", "b" }, list, holds: true));
        Assert.AreEqual(0, ReminderCalls.HeldBack(new[] { "a", "b" }, list, holds: false).Count);
        CollectionAssert.AreEqual(new[] { "x" }, ReminderCalls.HeldBack(new[] { "x" }, list, holds: true), "列表里找不到的照压着（同 mac != true）");
        CollectionAssert.AreEqual(new[] { urgent }, ReminderCalls.Audible(list, silent: true));
        CollectionAssert.AreEqual(list, ReminderCalls.Audible(list, silent: false));
    }

    /// <summary>
    /// 算不算在开会（mac callNeedsSomeoneElseOnTheMicrophone + callDebounce）：别的程序正在用；本 App 自己不算；没开始过的、桌面程序崩了
    /// 留下的 0 不算；停下不到 25 秒照算、满 25 秒不算；停止早于开始的那一行不认。
    /// </summary>
    [TestMethod]
    public void InCall_FromPrivacyRecords()
    {
        const string own = @"C:#Program Files#Kitty Tools#KittyTools.exe";
        const string zoom = @"C:#Users#me#AppData#Roaming#Zoom#bin#Zoom.exe";
        bool Running(string key) => key == zoom;
        bool InCall(params ReminderCalls.MicUse[] uses) => ReminderCalls.InCall(uses, own, Now, Running);

        Assert.IsFalse(InCall());
        Assert.IsTrue(InCall(new ReminderCalls.MicUse(zoom, false, At(60), 0)), "桌面程序正在用");
        Assert.IsTrue(InCall(new ReminderCalls.MicUse("MSTeams_8wekyb3d8bbwe", true, At(60), 0)), "商店应用正在用（认不出在不在运行，照算）");
        Assert.IsFalse(InCall(new ReminderCalls.MicUse(own.ToUpperInvariant(), false, At(60), 0)), "本 App 自己录音不算（不分大小写）");
        Assert.IsFalse(InCall(new ReminderCalls.MicUse(@"C:#Old#Crashed.exe", false, At(600), 0)), "崩了的程序留下的 0：它没在运行");
        Assert.IsFalse(InCall(new ReminderCalls.MicUse(zoom, false, 0, 0)), "没用过");
        Assert.IsTrue(InCall(new ReminderCalls.MicUse(zoom, false, At(600), At(10))), "挂断 10 秒：还算在开会");
        Assert.IsTrue(InCall(new ReminderCalls.MicUse(zoom, false, At(600), At(24.9))));
        Assert.IsFalse(InCall(new ReminderCalls.MicUse(zoom, false, At(600), At(25))), "连着 25 秒没人用：开完了");
        Assert.IsTrue(InCall(new ReminderCalls.MicUse(zoom, false, At(600), At(-30))), "停止时刻比现在晚（钟往回调过）：算刚停");
        Assert.IsFalse(InCall(new ReminderCalls.MicUse(zoom, false, At(10), At(20))), "停止早于开始：不认");
        Assert.IsTrue(
            InCall(new ReminderCalls.MicUse(own, false, At(60), 0), new ReminderCalls.MicUse("MSTeams_8wekyb3d8bbwe", true, At(30), 0)),
            "自己在录的时候来了电话：照样认得出");
        Assert.AreEqual(own, ReminderCalls.NonPackagedKey(@"C:\Program Files\Kitty Tools\KittyTools.exe"));
    }

    /// <summary>mac FocusSection.status 里开会那几句；没在开会 / 照常是「现在照常提醒」。</summary>
    [TestMethod]
    public void Status_SaysWhatHappensNow()
    {
        Assert.AreEqual("现在：正在开会，到点的提醒只挂在顶部胶囊上", ReminderCalls.Status(ReminderCalls.Light, canPin: true));
        Assert.AreEqual("现在：正在开会，到点的提醒不出声", ReminderCalls.Status(ReminderCalls.Light, canPin: false));
        Assert.AreEqual("现在：正在开会，到点的提醒等开完再响", ReminderCalls.Status(ReminderCalls.Hold, canPin: true));
        Assert.AreEqual("现在照常提醒", ReminderCalls.Status(ReminderCalls.Normal, canPin: true));
    }

    /// <summary>ReminderCheck.Check 的 focus（mac 同名参数，B6）：开会时没开「开会、通话时也照常提醒」的间隔类歇着、不攒；一次性的照常算到点。</summary>
    [TestMethod]
    public void Check_IntervalsRestDuringCalls()
    {
        var zone = TimeZoneInfo.Utc;
        var interval = new Reminder
        {
            Id = "i",
            Title = "喝水",
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Days = ReminderSchedule.AllDays.ToList(), Time = 0, Until = 1440, Every = 30 },
        };
        var urgent = new Reminder
        {
            Id = "u",
            Title = "看一眼",
            DuringFocus = true,
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Days = ReminderSchedule.AllDays.ToList(), Time = 0, Until = 1440, Every = 30 },
        };
        var once = new Reminder { Id = "o", Title = "开会", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(Now) } };
        var list = new List<Reminder> { interval, urgent, once };
        var state = ReminderCheck.Reconciled(new ReminderState(), list, Now.AddHours(-1));
        var anchors = new Dictionary<string, DateTime> { ["i"] = Now.AddMinutes(-31), ["u"] = Now.AddMinutes(-31) };
        var none = new HashSet<string>();

        var calm = ReminderCheck.Check(list, state, anchors, none, Now.AddMinutes(1), zone);
        CollectionAssert.AreEquivalent(new[] { "i", "u", "o" }, calm.Fire);
        var call = ReminderCheck.Check(list, state, anchors, none, Now.AddMinutes(1), zone, focus: true);
        CollectionAssert.AreEquivalent(new[] { "u", "o" }, call.Fire, "开会时普通的间隔提醒歇着；要紧的、一次性的照算到点（压不压着是执行层的事）");
        state.Snoozed["i"] = ReminderTime.FromUtc(Now);
        call = ReminderCheck.Check(list, state, anchors, none, Now.AddMinutes(1), zone, focus: true);
        CollectionAssert.Contains(call.Fire, "i", "推过的到点照算（同离开电脑）");
    }
}
