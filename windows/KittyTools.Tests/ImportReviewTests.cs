// PLAN-v9 G2 G3：导入前要先说的几句、翻译服务的地址、备份清单里的名字。
using System.Text.Json;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ImportReviewTests
{
    [TestMethod]
    public void DailyDayOnlyForTheDailyCopies()
    {
        Assert.AreEqual(new DateTime(2026, 10, 8), ImportReview.DailyDay(@"Kitty Tools 自动备份 2026-10-08.json"));
        Assert.IsNull(ImportReview.DailyDay("Kitty Tools 自动备份 2026-10-08 3F9A.json"), "另存到别处的带编号，不算");
        Assert.IsNull(ImportReview.DailyDay("Kitty Tools 导入前 2026-10-08 15.30.12.json"));
    }

    private static SettingsArchive Archive(string preferences, string platform = SettingsArchive.WindowsPlatform)
    {
        using var document = JsonDocument.Parse(preferences);
        return new SettingsArchive
        {
            Platform = platform,
            Preferences = document.RootElement.EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.Clone()),
        };
    }

    private static List<string> Cuts(string file, string current) => ImportReview.HistoryCuts(Archive(file), Archive(current));

    private static List<string> Losses(string file, string current) => ImportReview.PrivacyLosses(Archive(file), Archive(current));

    [TestMethod]
    public void WarnsWhenHistoryIsKeptShorter()
    {
        var cuts = Cuts(
            """{"clipboardRetentionDays": 7, "clipboardImageBudgetMB": 200, "pref:translateHistoryLimit": "100", "pref:clipboardClearOnExit": "true", "pref:clipboardClearOnLock": "true"}""",
            """{"clipboardRetentionDays": 30, "clipboardImageBudgetMB": 500, "pref:translateHistoryLimit": "0", "pref:clipboardClearOnExit": "false", "pref:clipboardClearOnLock": "true"}""");
        Assert.AreEqual(4, cuts.Count);
        StringAssert.Contains(cuts[0], "7 天");
        StringAssert.Contains(cuts[1], "200 MB");
        StringAssert.Contains(cuts[2], "100 条"); // 本机不限（0）、文件有上限：也算变少
        StringAssert.Contains(cuts[3], "退出"); // 锁屏那一项本机本来就开着：不说

        // 留得更久、改成不限、文件里没有这一项：不说
        Assert.AreEqual(0, Cuts("""{"clipboardRetentionDays": 30}""", """{"clipboardRetentionDays": 7}""").Count);
        Assert.AreEqual(0, Cuts("""{"clipboardRetentionDays": 0}""", """{"clipboardRetentionDays": 7}""").Count);
        Assert.AreEqual(0, Cuts("""{"theme": "dark"}""", """{"clipboardRetentionDays": 7}""").Count);
        // 新旧两种写法不一样（改过的文件）：哪一份会变少都说
        Assert.AreEqual(1, Cuts("""{"clipboardRetentionDays": 30, "pref:clipboardHistoryRetentionDays": "1"}""", """{"clipboardRetentionDays": 30}""").Count);
    }

    [TestMethod]
    public void WarnsWhenPrivacyGetsWeaker()
    {
        const string Current = """
            {"clipboardBlockSensitive": true, "clipboardExcludedApps": ["KeePass.exe", "1password.exe"], "copyTranslate": false, "emojiPackDownloads": false,
             "pref:feature.clipboard": "false", "pref:feature.translate": "true", "pref:updateEarlyAccess": "false"}
            """;
        var losses = Losses(
            """
            {"clipboardBlockSensitive": false, "clipboardExcludedApps": ["keepass.exe"], "copyTranslate": true, "emojiPackDownloads": true,
             "pref:feature.clipboard": "true", "pref:updateEarlyAccess": "true"}
            """, Current);
        Assert.AreEqual(6, losses.Count);
        StringAssert.Contains(losses[0], "疑似密钥");
        StringAssert.Contains(losses[1], "1 个应用");
        StringAssert.Contains(losses[2], "开始记录剪贴板");
        StringAssert.Contains(losses[3], "复制即译");
        StringAssert.Contains(losses[4], "表情");
        StringAssert.Contains(losses[5], "抢先体验");

        // 歌词从不显示变成显示（PLAN-v67）；本来就开着的、关掉的不说
        Assert.AreEqual(1, Losses("""{"pref:islandLyrics": "\"always\""}""", """{"pref:islandLyrics": "\"off\""}""").Count);
        Assert.AreEqual(0, Losses("""{"pref:islandLyrics": "\"always\""}""", """{"pref:islandLyrics": "\"card\""}""").Count);
        Assert.AreEqual(0, Losses("""{"pref:islandLyrics": "\"off\""}""", """{"pref:islandLyrics": "\"card\""}""").Count);

        // 和现在一样、比现在严：不说
        Assert.AreEqual(0, Losses(Current, Current).Count);
        Assert.AreEqual(0, Losses("""{"clipboardBlockSensitive": true}""", """{"clipboardBlockSensitive": false}""").Count);
        // 本机本来就关着「不记录疑似密钥」：不说
        Assert.AreEqual(0, Losses("""{"clipboardBlockSensitive": false}""", """{"clipboardBlockSensitive": false}""").Count);
        // 复制即译早就开着、只是翻译关着：文件把翻译打开也算
        Assert.AreEqual(1, Losses("""{"pref:feature.translate": "true"}""", """{"copyTranslate": true, "pref:feature.translate": "false"}""").Count);
        Assert.AreEqual(0, Losses("""{"copyTranslate": true}""", """{"copyTranslate": false, "pref:feature.translate": "false"}""").Count);
    }

    [TestMethod]
    public void ListsPluginsTheImportAdds()
    {
        var added = ImportReview.AddedPlugins(
            Archive("""{"pref:feature.notes": "true", "pref:feature.reminders": "true", "pref:feature.keepAwake": "false", "pref:feature.clipboard": "true"}"""),
            Archive("""{"pref:feature.notes": "false", "pref:feature.reminders": "true", "pref:feature.keepAwake": "true", "pref:feature.clipboard": "false"}"""));
        CollectionAssert.AreEqual(new[] { "notes" }, added); // 剪贴板是功能，不算插件
    }

    [TestMethod]
    public void MacSettingsAreNotImportedSoNoWarnings()
    {
        var archive = Archive("""{"clipboardRetentionDays": 1, "clipboardBlockSensitive": false}""", platform: "mac");
        var current = Archive("""{"clipboardRetentionDays": 30, "clipboardBlockSensitive": true}""");
        Assert.AreEqual(0, ImportReview.HistoryCuts(archive, current).Count);
        Assert.AreEqual(0, ImportReview.PrivacyLosses(archive, current).Count);
        Assert.AreEqual(0, ImportReview.AddedPlugins(archive, current).Count);
    }

    [TestMethod]
    public void ListsHostsOnceEnabledFirst()
    {
        var archive = new SettingsArchive
        {
            TranslateServices = new List<SettingsArchive.ArchiveService>
            {
                new() { Id = "off", BaseUrl = "http://192.168.1.5:11434" },
                new() { Id = "a", IsEnabled = true, BaseUrl = "https://llm.example.com/v1" },
                new() { Id = "b", IsEnabled = true, BaseUrl = " https://LLM.example.com/v2 " },
                new() { Id = "c", BaseUrl = null },
                // 看着像官方的地址，真的主机在后面
                new() { Id = "d", IsEnabled = true, BaseUrl = "https://api.openai.com@evil.example/v1" },
                // 认不出主机的原样列出来
                new() { Id = "e", IsEnabled = true, BaseUrl = "llm.local/v1" },
            },
        };
        CollectionAssert.AreEqual(
            new[] { "llm.example.com", "evil.example", "llm.local/v1", "192.168.1.5:11434" }, ImportReview.Addresses(archive));
        Assert.AreEqual(0, ImportReview.Addresses(new SettingsArchive()).Count);
    }

    [TestMethod]
    public void BackupTitles()
    {
        var now = new DateTime(2026, 10, 8, 16, 0, 0);
        Assert.AreEqual("10 月 8 日（今天）", ImportReview.BackupTitle("Kitty Tools 自动备份 2026-10-08.json", now));
        Assert.AreEqual("10 月 7 日（昨天）", ImportReview.BackupTitle(@"C:\x\Kitty Tools 自动备份 2026-10-07.json", now));
        Assert.AreEqual("10 月 3 日（5 天前）", ImportReview.BackupTitle("Kitty Tools 自动备份 2026-10-03.json", now));
        Assert.AreEqual("导入前 · 10 月 8 日（今天） 15:30", ImportReview.BackupTitle("Kitty Tools 导入前 2026-10-08 15.30.12.json", now));
        Assert.IsNull(ImportReview.BackupTitle("kitty-2026-10-08.sqlite3", now));
    }
}
