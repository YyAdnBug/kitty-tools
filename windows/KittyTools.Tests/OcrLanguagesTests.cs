// 识字用哪种语言的引擎（OcrLanguages，REVIEW R478）：装了好几种时不许挑到读不了中文的那个。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrLanguagesTests
{
    private static string? Pick(Lang first, Lang second, bool readsSecond, params string[] available)
        => OcrLanguages.Pick(available, first, second, readsSecond);

    [TestMethod]
    public void ChineseBeatsEnglishWhateverTheOrder()
    {
        // 真机反馈：英文排在前面时挑到英文引擎，中文全是乱码
        Assert.AreEqual("zh-Hans-CN", Pick(Lang.ZhHans, Lang.En, false, "en-US", "zh-Hans-CN"));
        Assert.AreEqual("zh-Hans-CN", Pick(Lang.ZhHans, Lang.En, false, "zh-Hans-CN", "en-US"));
        Assert.AreEqual("zh-Hans-CN", Pick(Lang.En, Lang.ZhHans, false, "en-US", "ja", "zh-Hans-CN"), "英文系统新装：第一语言是英文");
    }

    [TestMethod]
    public void EnglishAloneIsNotEnoughForChinese()
    {
        Assert.IsNull(Pick(Lang.ZhHans, Lang.En, false, "en-US"));
        Assert.IsNull(Pick(Lang.En, Lang.ZhHans, true, "en-US"), "英文系统、但用户读中文");
        Assert.AreEqual("en-US", Pick(Lang.En, Lang.ZhHans, false, "en-US"), "第二语言只是默认值、用户不读中文：照常认英文");
        Assert.IsNull(Pick(Lang.ZhHans, Lang.En, false));
    }

    [TestMethod]
    public void ScriptsMatchFirstThenTheOtherChinese()
    {
        Assert.AreEqual("zh-Hant-TW", Pick(Lang.ZhHant, Lang.En, false, "en-US", "zh-Hans-CN", "zh-Hant-TW"));
        Assert.AreEqual("zh-Hans-CN", Pick(Lang.ZhHans, Lang.En, false, "zh-Hant-TW", "zh-Hans-CN"));
        Assert.AreEqual("zh-Hant-HK", Pick(Lang.ZhHans, Lang.En, false, "en-US", "zh-Hant-HK"));
    }

    [TestMethod]
    public void OtherLanguages()
    {
        Assert.AreEqual("ja", Pick(Lang.Ja, Lang.En, false, "en-US", "zh-Hans-CN", "ja"));
        Assert.IsNull(Pick(Lang.Ja, Lang.En, false, "en-US", "zh-Hans-CN"));
        Assert.AreEqual("fr-FR", Pick(Lang.Fr, Lang.En, false, "en-US", "fr-FR"));
        Assert.AreEqual("en-US", Pick(Lang.Fr, Lang.De, false, "ja", "en-US"), "都是拉丁字母：英文引擎也读得了");
        Assert.AreEqual("de-DE", Pick(Lang.Fr, Lang.En, false, "de-DE"));
        Assert.AreEqual("en-US", Pick(Lang.Th, Lang.En, false, "en-US"), "Windows 没有泰语的识字组件，不能叫人去装");
    }

    [TestMethod]
    public void MissingNamesTheOneToInstall()
    {
        Assert.AreEqual(Lang.ZhHans, OcrLanguages.Missing(Lang.ZhHans, Lang.En));
        Assert.AreEqual(Lang.ZhHans, OcrLanguages.Missing(Lang.En, Lang.ZhHans), "中文的引擎英文也认得，装它");
        Assert.AreEqual(Lang.Ja, OcrLanguages.Missing(Lang.Ja, Lang.ZhHans));
        Assert.AreEqual(Lang.En, OcrLanguages.Missing(Lang.En, Lang.Fr));
    }
}
