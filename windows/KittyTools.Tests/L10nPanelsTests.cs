// PLAN-v37 C：启动器和设置搜索认英文（mac 拍板 D7「搜索中英都认」），计算器、汇率、网页搜索预设在英文界面里的样子。
// 期望值照 mac LauncherTests.swift 的 LauncherLanguageTests（多语言第 6 批）：actionsMatchBothLanguages、calculatorUnitsInEnglish、
// currencyExampleWorksInBothLanguages、webSearchPresetsTranslateOnlyWhenUntouched。
// 单测默认是中文；切英文的测试最后切回中文（MSTest 这里不并行跑，同 L10nTests）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static KittyTools.Core.Loc;

namespace KittyTools.Tests;

[TestClass]
public sealed class L10nPanelsTests
{
    [TestCleanup]
    public void BackToChinese() => L10n.Start(L10n.Chinese, Array.Empty<string>());

    private static void English() => L10n.Start(L10n.English, Array.Empty<string>());

    private static LauncherItem Item((string Title, List<string> Names, List<string> Initials) terms)
        => new() { Kind = LauncherKind.Action, Target = "x", Title = terms.Title, Names = terms.Names, Initials = terms.Initials };

    private static bool Matches(string query, LauncherItem item) => LauncherMatch.Score(query, item) > 0;

    [TestMethod]
    public void SearchFormsHoldBothLanguages()
    {
        CollectionAssert.AreEqual(new[] { "剪贴板", "Clipboard" }, L10n.SearchForms("剪贴板").ToArray());
        Assert.AreEqual("剪贴板 Clipboard", L10n.SearchText("剪贴板"));
        // 表里没有英文的只有中文
        CollectionAssert.AreEqual(new[] { "表里没有这一句" }, L10n.SearchForms("表里没有这一句").ToArray());
        English();
        CollectionAssert.AreEqual(new[] { "Clipboard", "剪贴板" }, L10n.SearchForms("剪贴板").ToArray());
        // 显式键：当前语言、中文、英文按 id 取
        CollectionAssert.AreEqual(new[] { "Take Screenshot", "截图" }, L10n.SearchForms("截图", "action.screenshot").ToArray());
    }

    [TestMethod]
    public void ActionsMatchBothLanguages()
    {
        // 中文界面：没写英文别名的「截图历史」，打它的英文标题也找得到（英文来自表）
        var chinese = Item(LauncherMatch.Localized("截图历史"));
        Assert.AreEqual("截图历史", chinese.Title);
        Assert.IsTrue(Matches("screenshot history", chinese));
        Assert.IsTrue(Matches("jietu", chinese));

        // 英文界面：标题是英文，中文原文、全拼、首字母照样进搜索名
        English();
        var english = Item(LauncherMatch.Localized("截图历史"));
        Assert.AreEqual("Screenshot History", english.Title);
        foreach (var query in new[] { "截图历史", "jietulishi", "jtls", "screenshot" })
        {
            Assert.IsTrue(Matches(query, english), query);
        }

        // 显式键：动作「截图」是 Take Screenshot，打「截图」、全拼、英文都认；别名（中文的连全拼）照旧进来
        var shot = Item(LauncherMatch.Localized("截图", new[] { "Screenshot Capture", "钉图" }, "action.screenshot"));
        Assert.AreEqual("Take Screenshot", shot.Title);
        foreach (var query in new[] { "截图", "jietu", "take screenshot", "capture", "钉图", "dingtu" })
        {
            Assert.IsTrue(Matches(query, shot), query);
        }
    }

    [TestMethod]
    public void UserTitlesStayAsTheyAre()
    {
        // 用户自己起的名字（chinese 是 null）：按标题和它的全拼，不查表
        var (names, initials) = LauncherMatch.SearchTerms("我的状态", null, null, new[] { "Status Screen" });
        CollectionAssert.Contains(names, "我的状态");
        CollectionAssert.Contains(names, "wodezhuangtai");
        CollectionAssert.Contains(names, "status screen");
        CollectionAssert.Contains(initials, "ss");
        CollectionAssert.Contains(initials, "wdzt");
    }

    [TestMethod]
    public void CalculatorUnitsInEnglish()
    {
        Assert.AreEqual("2 天", Calculator.Convert("48 h to 天", english: false)?.Display);
        Assert.AreEqual("2 d", Calculator.Convert("48 h to 天", english: true)?.Display);
        Assert.AreEqual("1,000 g", Calculator.Convert("2 斤 to g", english: true)?.Display);
        Assert.AreEqual("2 jin", Calculator.Convert("1 kg to 斤", english: true)?.Payload);
        // 英文写的市制单位也认（英文界面 Tab 写回去的能接着换算）
        Assert.AreEqual("1,000 g", Calculator.Convert("2 jin to g")?.Display);
        Assert.AreEqual("666.6667 m²", Calculator.Convert("1 mu to m2")?.Payload);
        // 不传就看界面语言
        English();
        Assert.AreEqual("2 d", Calculator.Convert("48 h to 天")?.Display);
    }

    [TestMethod]
    public void CurrencyExampleWorksInBothLanguages()
    {
        Assert.AreEqual("100 美元 转 日元", ExchangeRates.Example);
        foreach (var example in new[] { "100 美元 转 日元", "100 USD to JPY" })
        {
            Assert.AreEqual(new ExchangeRates.Request(100, "USD", "JPY"), ExchangeRates.RequestFor(example), example);
        }

        // 货币名按界面语言；补全进去的中文名一直是中文
        Assert.AreEqual("人民币", ExchangeRates.Name("CNY"));
        English();
        Assert.AreEqual("100 USD to JPY", ExchangeRates.Example);
        Assert.AreEqual("Chinese Yuan", ExchangeRates.Name("CNY"));
        Assert.AreEqual("人民币", ExchangeRates.ChineseName("CNY"));
        // 英文界面的候选：标题是英文名，副标题只写代码
        var yen = ExchangeRates.Suggestions("100 usd to japa").FirstOrDefault(item => item.Target.EndsWith("JPY", StringComparison.Ordinal));
        Assert.IsNotNull(yen);
        Assert.AreEqual("Japanese Yen", yen.Title);
        Assert.AreEqual("JPY", yen.Subtitle);
    }

    [TestMethod]
    public void WebSearchPresetsTranslateOnlyWhenUntouched()
    {
        var baidu = WebSearch.Defaults().First(engine => engine.Id == "baidu");
        Assert.AreEqual("百度", WebSearch.DisplayName(baidu));
        English();
        Assert.AreEqual("Baidu", WebSearch.DisplayName(baidu));
        var names = WebSearch.SearchNames(baidu).ToList();
        CollectionAssert.Contains(names, "百度");
        CollectionAssert.Contains(names, "Baidu");
        // 改过名字的、品牌名本来就是英文的照存的写
        var renamed = new SearchEngine { Id = "baidu", Name = "我的百度", Keyword = "bd", UrlTemplate = baidu.UrlTemplate };
        Assert.AreEqual("我的百度", WebSearch.DisplayName(renamed));
        Assert.AreEqual("Google", WebSearch.DisplayName(WebSearch.Defaults().First(engine => engine.Id == "google")));
        // 存的名字不跟着语言变（默认列表全 App 一套）
        CollectionAssert.Contains(WebSearch.Defaults().Select(engine => engine.Name).ToList(), "百度");
    }

    [TestMethod]
    public void SettingsPagesMatchBothLanguages()
    {
        var hidden = new HashSet<string>();
        English();
        var pages = new[]
        {
            SettingsSearch.Page("general", "通用", T("通用"), new[] { "外观" }),
            SettingsSearch.Page("clipboard", "剪贴板", T("剪贴板"), new[] { "历史" }),
            SettingsSearch.Page("screenshot", "截图", T("截图"), Array.Empty<string>()),
        };
        Assert.AreEqual("Clipboard", pages[1].Title);
        // 英文界面里打中文、全拼、英文都停得到那一页；关键词也认英文
        foreach (var query in new[] { "剪贴板", "jiantieban", "clipboard" })
        {
            Assert.AreEqual("clipboard", SettingsSearch.PageFor(pages, query, "general", hidden), query);
        }

        Assert.AreEqual("general", SettingsSearch.PageFor(pages, "外观", "screenshot", hidden));
        Assert.AreEqual("general", SettingsSearch.PageFor(pages, "appearance", "screenshot", hidden));
        CollectionAssert.AreEqual(new[] { "screenshot" }, SettingsSearch.Matching(pages, "截图", hidden));
    }

    [TestMethod]
    public void SettingsRowsMatchBothLanguages()
    {
        // 设置里的一行：英文界面里打中文标题照样排在第一档（mac SettingsItem.titles）
        var row = SettingsIndex.Items.First(item => item.Title == "强调色");
        English();
        Assert.AreEqual(0, SettingsIndex.Rank(row, "强调色"));
        Assert.AreEqual(0, SettingsIndex.Rank(row, "accent"));
    }

    [TestMethod]
    public void LauncherKindsUseMacExplicitKeys()
    {
        Assert.AreEqual("应用", PanelFooterText.LauncherKindName(LauncherKind.App, string.Empty));
        Assert.AreEqual("确认清空回收站", PanelFooterText.LauncherVerb(LauncherKind.Command, "x", armed: true, "清空回收站").Text);
        English();
        Assert.AreEqual("App", PanelFooterText.LauncherKindName(LauncherKind.App, string.Empty));
        Assert.AreEqual("Settings", PanelFooterText.LauncherKindName(LauncherKind.Setting, string.Empty));
        Assert.AreEqual("System", PanelFooterText.LauncherKindName(LauncherKind.Command, string.Empty));
        Assert.AreEqual("Command", PanelFooterText.LauncherKindName(LauncherKind.Action, string.Empty));
        Assert.AreEqual("Folder", LauncherText.FileKindTitle(@"C:\Users\", folder: true));
        Assert.AreEqual("3 days ago", LauncherText.RelativeTime(0, 3L * 24 * 3600 * 1000));
        Assert.AreEqual("1 hour ago", LauncherText.RelativeTime(0, 3600 * 1000));
    }
}
