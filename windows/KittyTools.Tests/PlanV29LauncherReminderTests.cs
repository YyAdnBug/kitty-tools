// PLAN-v29 第 8 批（启动器、提醒、便签）的纯函数：首页先列系统记的应用（mac LauncherBatch5Tests.emptyHistoryShowsMostUsedApps，a200851e）、
// 中文叫法接空格当关键词（mac SystemCommandsTests.spokenKeywords / spokenKeywordsYieldToApps，18347b49）、撤销「知道了」放回原处
// （mac ReminderTests.undoPutsRemindersBack，4322f41d）。期望值照搬 mac，Windows 没有的（eject、访达）换成 Windows 的叫法。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV29LauncherReminderTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("UTC+8", TimeSpan.FromHours(8), "UTC+8", "UTC+8");

    /// <summary>当地 2026-11-day hour:minute（同 ReminderTests.At，mac ReminderTests.at）。</summary>
    private static DateTime At(int day, int hour, int minute = 0)
        => new DateTime(2026, 11, day, hour, minute, 0, DateTimeKind.Utc).AddHours(-8);

    private static LauncherItem App(string name, long use)
        => new() { Kind = LauncherKind.App, Target = $@"C:\Apps\{name}.exe", Title = name, SystemUse = use };

    // ---- L1 首页

    [TestMethod]
    public void MostUsedAppsSkipsNeverUsedAndSelf()
    {
        var apps = Enumerable.Range(1, 10).Select(index => App($"App{index}", index)).ToList();
        var never = App("Never", 0);
        CollectionAssert.AreEqual(new[] { apps[9], apps[8], apps[7] }, LauncherHome.MostUsedApps(apps.Append(never), 3, null));
        CollectionAssert.AreEqual(apps.AsEnumerable().Reverse().Take(8).ToList(), LauncherHome.MostUsedApps(apps.Append(never), 8, null));
        // 本 App 自己不列：按目标认，也按解析出来的 exe 认（开始菜单里的快捷方式），不分大小写
        Assert.AreEqual(apps[8], LauncherHome.MostUsedApps(apps, 8, apps[9].Target).First());
        var shortcut = apps[9] with { Target = @"C:\Start Menu\App10.lnk", ResolvedExe = apps[9].Target };
        Assert.AreEqual(apps[8], LauncherHome.MostUsedApps(new[] { shortcut, apps[8] }, 8, apps[9].Target.ToUpperInvariant()).First());
        // 同分按标题；不是应用的不列
        var b = App("B", 5);
        var a = App("A", 5);
        var action = new LauncherItem { Kind = LauncherKind.Action, Target = "action:x", Title = "X", SystemUse = 9 };
        CollectionAssert.AreEqual(new[] { a, b }, LauncherHome.MostUsedApps(new[] { b, action, a }, 8, null));
        Assert.AreEqual(0, LauncherHome.MostUsedApps(apps, 0, null).Count);
    }

    // ---- L2 中文叫法接空格

    /// <summary>带汉字的叫法后面接空格换成关键词；全拼、不接空格的、关掉的、别名改过 / 清空的不换。</summary>
    [TestMethod]
    public void SpokenKeywords()
    {
        var none = LauncherCommandSettings.Empty;
        string? Spoken(string query) => LauncherCommandTable.Spoken(query, none);
        Assert.AreEqual("quit 微信", Spoken("退出 微信"));
        Assert.AreEqual("quit ", Spoken("退出 "));
        Assert.AreEqual("forcequit 微信", Spoken("强制退出 微信"));
        Assert.AreEqual("hide 资源管理器", Spoken("隐藏应用 资源管理器"));
        Assert.AreEqual("hide 记事本", Spoken("最小化 记事本"), "Windows 的 hide 是最小化，两种叫法都认");
        Assert.AreEqual("kill node", Spoken("进程 node"));
        Assert.AreEqual("port 3000", Spoken("端口 3000"));
        Assert.AreEqual("open 报告", Spoken("文件 报告"));
        Assert.AreEqual("find 报告 2025", Spoken("查找文件 报告 2025"));
        Assert.AreEqual("find\u3000报告", Spoken("在资源管理器中显示\u3000报告"), "全角空格也算");
        // 弹出：Windows 没有 eject（PLAN-v9-launcher D4）
        foreach (var query in new[] { "退出", "退出微信", "tuichu 微信", "wenjian 报告", "quit 微信", "打开 报告", " 文件 报告", "弹出 U盘" })
        {
            Assert.IsNull(Spoken(query), query);
        }

        Assert.IsNull(LauncherCommandTable.Spoken("退出 微信", none.WithOn("builtin:quit", false)));
        Assert.IsNull(LauncherCommandTable.Spoken("退出 微信", none.WithAlias("builtin:quit", "q", "quit")));
        Assert.IsNull(LauncherCommandTable.Spoken("文件 报告", none.WithAlias("builtin:open", string.Empty, "open")));
        // 改的是别的命令：不影响这一条
        Assert.AreEqual("kill x", LauncherCommandTable.Spoken("进程 x", none.WithAlias("builtin:quit", "q", "quit")));
        // 换成关键词以后交给原来那一套
        Assert.AreEqual((LauncherMode.Port, "3000"), LauncherCommands.Classify(Spoken("端口 3000")!));
        Assert.AreEqual((LauncherMode.Quit, string.Empty), LauncherCommands.Classify(Spoken("退出 ")!));
        Assert.AreEqual((LauncherMode.FileSearch, "季度"), LauncherCommands.Classify(Spoken("文件 季度")!));
        // 用户把 hide 的别名改成「退出」：先过 Canonical，「退出 微信」是最小化（听用户的），Spoken 不再改它
        var hideAlias = none.WithAlias("builtin:hide", "退出", "hide");
        var (canonical, _) = LauncherCommandTable.Canonical("退出 微信", hideAlias);
        Assert.AreEqual("hide 微信", canonical);
        Assert.IsNull(LauncherCommandTable.Spoken(canonical, hideAlias));
    }

    // ---- E2 撤销「知道了」

    private static Reminder Once(string id)
        => new() { Id = id, Title = id, Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(At(2, 9)) } };

    private static List<string> Ids(IEnumerable<Reminder> list) => list.Select(reminder => reminder.Id).ToList();

    /// <summary>原样放回原来的位置，已经有同一个编号的、满 50 条之后的不放；推后过的连推到的时刻一起回来。</summary>
    [TestMethod]
    public void UndoPutsRemindersBack()
    {
        var list = new[] { "a", "c", "e" }.Select(Once).ToList();
        CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, Ids(Reminders.Restoring(new[] { (1, Once("b")), (3, Once("d")) }, list)));
        CollectionAssert.AreEqual(new[] { "a", "c", "e", "z" }, Ids(Reminders.Restoring(new[] { (9, Once("z")) }, list)));
        CollectionAssert.AreEqual(new[] { "a", "c", "e" }, Ids(Reminders.Restoring(new[] { (0, Once("a")) }, list)));
        var rich = Once("f");
        rich.Detail = "带上周报";
        rich.Sound = Reminder.SoundSpeak;
        Assert.IsTrue(Reminders.Restoring(new[] { (0, rich) }, list)[0].SameAs(rich));
        var full = Enumerable.Range(0, Reminders.MaxCount).Select(index => Once($"r{index}")).ToList();
        Assert.AreEqual(Reminders.MaxCount, Reminders.Restoring(new[] { (0, Once("x")) }, full).Count);

        // 推后过的（推到 10:10、10:03 点了「知道了」）撤销后照旧 10:10 才响，不是回到 10:00 当场响（mac 评审那一条）
        var call = new Reminder
        {
            Id = "c", Title = "c", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(At(2, 10)) },
        };
        var state = new ReminderState();
        state.Marks["c"] = new ReminderMark { At = ReminderTime.FromUtc(At(2, 9)), Schedule = call.Schedule.Copy() };
        state.Snoozed["c"] = ReminderTime.FromUtc(At(2, 10, 10));
        var now = At(2, 10, 3);
        var ids = new HashSet<string>(StringComparer.Ordinal) { "c" };
        var part = state.Records(ids);
        var removed = ReminderCheck.Reconciled(state, Array.Empty<Reminder>(), now);
        Assert.IsFalse(removed.Snoozed.ContainsKey("c"));
        var undone = ReminderCheck.Reconciled(removed.Restoring(part, ids), new[] { call }, now);
        var anchors = new Dictionary<string, DateTime>();
        Assert.AreEqual(At(2, 10, 10), ReminderCheck.Due(call, undone, anchors, Zone));
        var result = ReminderCheck.Check(new[] { call }, undone, anchors, new HashSet<string>(), now, Zone);
        Assert.AreEqual(0, result.Fire.Count + result.Missed.Count);
        Assert.AreEqual(At(2, 10, 10), result.Next);
        // 只放回 ids 里的：别的记录不带过去
        Assert.AreEqual(0, state.Records(new HashSet<string> { "x" }).Marks.Count);
    }
}
