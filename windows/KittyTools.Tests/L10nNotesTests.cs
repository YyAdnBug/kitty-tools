// PLAN-v37 E：英文界面下便签、提醒、状态屏、插件那几样纯函数的样子（照 mac 第 8a 批 Reminder.displayTitle / StatusPreset.displayTitle、
// KeepAwakePlan.summary、EmojiPack.englishName）。自带的东西存中文、显示时翻：中文界面一字不变（现有的中文断言都没改），英文界面翻；改过的原样。
// 切英文前把 CurrentCulture 定成 en-US（L10n.Culture 跟用户的英文区域，测试机可能是 en-GB），测完切回中文、还原。
using System.Globalization;
using KittyTools.Core;
using KittyTools.Core.Notes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class L10nNotesTests
{
    private CultureInfo? _culture;

    private void English()
    {
        _culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        L10n.Start(L10n.English, Array.Empty<string>());
    }

    /// <summary>ICU 72 起 en-US 的「9:00 AM」中间是窄不换行空格（U+202F），哪种都算对。</summary>
    private static string Plain(string text) => text.Replace('\u202F', ' ');

    [TestCleanup]
    public void BackToChinese()
    {
        if (_culture is not null)
        {
            CultureInfo.CurrentCulture = _culture;
        }

        L10n.Start(L10n.Chinese, Array.Empty<string>());
    }

    [TestMethod]
    public void ExampleRemindersShowTranslatedUntilChanged()
    {
        var water = Reminders.Examples().First(reminder => reminder.Id == "water");
        Assert.AreEqual("喝水", Reminders.DisplayTitle(water));

        English();
        Assert.AreEqual("喝水", water.Title, "存的照旧是中文");
        Assert.AreEqual("Drink Water", Reminders.DisplayTitle(water));
        var eyes = Reminders.Examples().First(reminder => reminder.Id == "eyes");
        Assert.AreEqual("Look at something 20 feet away for 20 seconds", Reminders.DisplayDetail(eyes));

        var changed = water.Copy();
        changed.Title = "Drink Tea";
        Assert.AreEqual("Drink Tea", Reminders.DisplayTitle(changed));
        Assert.IsFalse(Reminders.IsPristine(changed));

        // 英文界面里把标题改成英文写法：还算没改过（mac isPristine）
        var spelled = water.Copy();
        spelled.Title = "Drink Water";
        Assert.IsTrue(Reminders.IsPristine(spelled));
        Assert.AreEqual("Drink Water", Reminders.DisplayTitle(spelled));

        // 不是示例的 id，标题碰巧是「喝水」也不翻
        var mine = water.Copy();
        mine.Id = "mine";
        Assert.AreEqual("喝水", Reminders.DisplayTitle(mine));
    }

    [TestMethod]
    public void BuiltInStatusesShowTranslatedUntilChanged()
    {
        var busy = StatusPresets.BuiltIn().First(preset => preset.Id == "busy");
        Assert.AreEqual("请勿触碰", StatusPresets.DisplayTitle(busy));

        English();
        var shown = StatusPresets.Displayed(busy);
        Assert.AreEqual("busy", shown.Id);
        Assert.AreEqual("Do Not Touch", shown.Title);
        Assert.AreEqual("请勿触碰", busy.Title, "Displayed 拷一份，不改存的");
        Assert.IsTrue(StatusPresets.IsPristine(busy));

        var renamed = busy.Copy();
        renamed.Title = "Busy";
        Assert.AreEqual("Busy", StatusPresets.DisplayTitle(renamed));
        Assert.IsFalse(StatusPresets.IsPristine(renamed));

        var spelled = busy.Copy();
        spelled.Title = "Do Not Touch";
        spelled.Detail = StatusPresets.DisplayDetail(busy);
        Assert.IsTrue(StatusPresets.IsPristine(spelled));
    }

    [TestMethod]
    public void ReminderSummariesInEnglish()
    {
        var workdays = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Days = ReminderSchedule.Workdays.ToList(), Time = 9 * 60 };
        var interval = new ReminderSchedule
        {
            Kind = ReminderSchedule.Interval, Days = ReminderSchedule.Workdays.ToList(), Time = 9 * 60, Until = 18 * 60, Every = 60,
        };
        var allDay = new ReminderSchedule { Kind = ReminderSchedule.Interval, Time = 0, Until = 1440, Every = 20 };
        var monthly = new ReminderSchedule { Kind = ReminderSchedule.Monthly, Day = 1, Time = 9 * 60 };
        var now = new DateTime(2026, 11, 2, 2, 0, 0, DateTimeKind.Utc);

        // 中文：拆成前缀 + 整句之后和以前一字不差
        Assert.AreEqual("工作日 9:00", Reminders.ScheduleSummary(workdays, now, TimeZoneInfo.Utc));
        Assert.AreEqual("工作日 9:00–18:00 每 60 分钟", Reminders.ScheduleSummary(interval, now, TimeZoneInfo.Utc));
        Assert.AreEqual("每 20 分钟", Reminders.ScheduleSummary(allDay, now, TimeZoneInfo.Utc));
        Assert.AreEqual("每月 1 号 9:00", Reminders.ScheduleSummary(monthly, now, TimeZoneInfo.Utc));
        Assert.AreEqual("每周一、三、五", Reminders.DaysTitle(new[] { 2, 4, 6 }));
        Assert.AreEqual("24:00", Reminders.Clock(1440));

        English();
        Assert.AreEqual("Weekdays at 9:00 AM", Plain(Reminders.ScheduleSummary(workdays, now, TimeZoneInfo.Utc)));
        Assert.AreEqual("Weekdays 9:00 AM–6:00 PM, every 60 min", Plain(Reminders.ScheduleSummary(interval, now, TimeZoneInfo.Utc)));
        Assert.AreEqual("Every 20 min", Reminders.ScheduleSummary(allDay, now, TimeZoneInfo.Utc));
        Assert.AreEqual("Monthly on day 1 at 9:00 AM", Plain(Reminders.ScheduleSummary(monthly, now, TimeZoneInfo.Utc)));
        Assert.AreEqual("Every Mon, Wed, Fri", Reminders.DaysTitle(new[] { 2, 4, 6 }));
        Assert.AreEqual("midnight", Reminders.Clock(1440));
        Assert.AreEqual("Notice", Reminders.AlertTitle(Reminder.Light));
    }

    [TestMethod]
    public void KeepAwakeSummaryInEnglish()
    {
        var overnight = new KeepAwakeSchedule { IsOn = true, Weekdays = new[] { 6 }, Start = 22 * 60, End = 2 * 60 };
        Assert.AreEqual("周五 22:00–次日 2:00", overnight.Summary);

        English();
        Assert.AreEqual("Fri 10:00 PM–2:00 AM next day", Plain(overnight.Summary));
        Assert.AreEqual("Weekdays 9:00 AM–6:00 PM", Plain(new KeepAwakeSchedule { IsOn = true }.Summary));
        Assert.AreEqual("2 hours 30 minutes", KeepAwakePlan.Length(150));
        Assert.IsInstanceOfType<KeepAwakeParsed.Indefinitely>(KeepAwakePlan.Parse("indefinitely", DateTime.UtcNow, TimeZoneInfo.Utc));
    }

    [TestMethod]
    public void ExplorerReportsAndNamesInEnglish()
    {
        Assert.AreEqual("文本文件.txt", ExplorerMenuRules.NewTextName);

        English();
        Assert.AreEqual(("Moved to “Docs”", "“a.txt”"), ExplorerMenuRules.TransferReport(true, "Docs", new[] { @"D:\a.txt" }, 0, 0));
        Assert.AreEqual("2 copied, 1 failed", ExplorerMenuRules.TransferReport(false, "Docs", new[] { "a", "b" }, 0, 1).Title);
        Assert.AreEqual(("Stopped: 1 moved, 2 left in place", "To “Docs” · a.txt (No permission)"),
            ExplorerMenuRules.TransferReport(true, "Docs", new[] { "a" }, 0, 1, ExplorerMenuRules.Problems(new[] { ("a.txt", "No permission") }, 3), left: 2));
        Assert.AreEqual("3 paths", ExplorerMenuRules.CopiedDetail(new[] { "a", "b", "c" }, "路径"));
        Assert.AreEqual("Text File.txt", ExplorerMenuRules.NewTextName);
    }

    [TestMethod]
    public void EmojiPackNamesComeFromTheIdInEnglish()
    {
        var entry = new EmojiPackEntry("grinning-face", "😀", "people", "嘿嘿", Array.Empty<string>());
        Assert.AreEqual("嘿嘿", entry.DisplayName);

        English();
        Assert.AreEqual("Grinning face", entry.DisplayName);
        Assert.AreEqual(string.Empty, EmojiPackEntry.EnglishName(string.Empty));
    }

    [TestMethod]
    public void NoteSampleIsWrittenInTheLanguageOfTheMoment()
    {
        StringAssert.StartsWith(NoteSample.Body("右", "Alt + N"), "欢迎使用便签\n鼠标靠到屏幕右边缘");
        var english = NoteSample.Body("right", "Alt + N", english: true);
        StringAssert.StartsWith(english, "Welcome to Notes\nMove the pointer to the right edge");
        StringAssert.Contains(english, "Press Alt + N to jot something down");
    }
}
