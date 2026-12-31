// PLAN-v37 B：设置区 Core 里改成按界面语言出字的几处，英文界面下的样子（中文的断言在原来的测试里，一条没改）。
// - SyncAttention.Classify 跟翻好的常量比（同步停下的那句话是按界面语言出的）；
// - 备份清单的名字、数据库打不开时的日期（{0:M 月 d 日} 的格式项、单复数）；
// - SettingsSummary / SettingsChoices 的行尾和选项。
// 单测默认是中文；切英文的每个测试最后切回中文（同 L10nTests）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static KittyTools.Core.Loc;

namespace KittyTools.Tests;

[TestClass]
public sealed class L10nSettingsTests
{
    [TestInitialize]
    public void English() => L10n.Start(L10n.English, Array.Empty<string>());

    [TestCleanup]
    public void BackToChinese() => L10n.Start(L10n.Chinese, Array.Empty<string>());

    [TestMethod]
    public void SyncStopsAreClassifiedInEnglish()
    {
        // 停下的那句是 T(常量)：英文界面里跟翻好的比，照样认出「要你处理」的那两种
        Assert.AreEqual(SyncAttention.Newer, SyncAttention.Classify(T(SyncRunner.NewerFormat)));
        Assert.AreEqual(SyncAttention.Newer, SyncAttention.Classify(T(ClipSync.Unreadable)));
        Assert.AreEqual(SyncAttention.NotTheFolder, SyncAttention.Classify(T(SyncRunner.ForeignFolder)));
        Assert.AreNotEqual(SyncRunner.NewerFormat, T(SyncRunner.NewerFormat), "常量在英文表里要有英文");
        Assert.IsNull(SyncAttention.Classify(T("同步文件夹还没下载完")));
    }

    [TestMethod]
    public void BackupNamesUseEnglishDates()
    {
        var now = new DateTime(2026, 10, 8, 16, 0, 0);
        // 文件名照旧认中文的前缀（永远不翻），显示的名字按界面语言
        Assert.AreEqual("Oct 8 (Today)", ImportReview.BackupTitle("Kitty Tools 自动备份 2026-10-08.json", now));
        Assert.AreEqual("Oct 7 (Yesterday)", ImportReview.BackupTitle("Kitty Tools 自动备份 2026-10-07.json", now));
        Assert.AreEqual("Oct 3 (5 days ago)", ImportReview.BackupTitle("Kitty Tools 自动备份 2026-10-03.json", now));
        StringAssert.StartsWith(ImportReview.BackupTitle("Kitty Tools 导入前 2026-10-08 15.30.12.json", now), "Before Import · Oct 8 (Today) ");
        Assert.AreEqual("Oct 7 (Yesterday)", BackupPlan.Describe(now.AddDays(-1), now));
        var (title, _, buttons) = BackupPlan.Wording("x", now.AddDays(-1), lost: false, @"C:\data", settingsDay: null, now);
        Assert.AreEqual("Data can’t be opened", title);
        Assert.AreEqual(3, buttons.Length);
    }

    [TestMethod]
    public void SummariesAndChoicesInEnglish()
    {
        Assert.AreEqual("Off", SettingsSummary.ShotHistory(false, 30, 2048).Text);
        Assert.AreEqual("30 days · 2 GB", SettingsSummary.ShotHistory(true, 30, 2048).Text);
        Assert.AreEqual("1 day · 2 GB", SettingsSummary.ShotHistory(true, 1, 2048).Text);
        Assert.AreEqual(new SettingsSummary.RowValue("1 has a problem", true), SettingsSummary.Scripts(true, 5, 1));
        Assert.AreEqual("1 alias", SettingsSummary.Apps(1).Text);
        Assert.AreEqual("2 aliases", SettingsSummary.Apps(2).Text);
        Assert.AreEqual("When Kitty Tools Quits", AutoClearChoice.Titles[1]);
        // 选项是每次现取的属性：切回中文马上是中文
        L10n.Start(L10n.Chinese, Array.Empty<string>());
        Assert.AreEqual("退出 Kitty Tools 时", AutoClearChoice.Titles[1]);
    }
}
