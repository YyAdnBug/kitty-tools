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

    /// <summary>每种语言基本拉丁字母以外的小写字母（非拉丁的取几个常见的）。</summary>
    private static readonly Dictionary<Lang, string> Letters = new()
    {
        [Lang.ZhHans] = "的一是在不了有和人这中大为上个国我以要他时来用们",
        [Lang.ZhHant] = "這個國們時來會對說學過還後長開問題點電話檔",
        [Lang.En] = "",
        [Lang.Ja] = "あいうえおかがきぎんアイウエオカガキギンー々",
        [Lang.Ko] = "가나다한글",
        [Lang.Fr] = "àâæçéèêëîïôœùûüÿ",
        [Lang.De] = "äöüß",
        // 倒感叹号「¡」字表里没有（倒问号有），会认成 i 或漏掉；是标点，不为它整个退回系统识字
        [Lang.Es] = "áéíñóúü¿",
        [Lang.Ru] = "абвгдежзийклмнопрстуфхцчшщъыьэюяё",
        [Lang.Pt] = "ãáâàçéêíõóôú",
        [Lang.It] = "àèéìòù",
        [Lang.Vi] = "ăâđêôơưếềệộớự",
        [Lang.Th] = "กขคงจ",
        [Lang.Id] = "",
        [Lang.Ms] = "",
        [Lang.Ar] = "ابتثج",
        [Lang.Tr] = "çğıöşü",
        [Lang.Hi] = "अआइकख",
        [Lang.Nl] = "éëïóöü",
        [Lang.Pl] = "ąćęłńóśźż",
        [Lang.Uk] = "абвгґдеєжзиіїйкл",
        [Lang.Sv] = "åäö",
        [Lang.Da] = "æøå",
        [Lang.Fi] = "äöå",
        [Lang.Nb] = "æøå",
        [Lang.Cs] = "áčďéěíňóřšťúůýž",
        [Lang.El] = "αβγδεζηθάέήίόύώ",
        [Lang.He] = "אבגדה",
        [Lang.Hu] = "áéíóöőúüű",
        [Lang.Ro] = "ăâîșț",
    };

    [TestMethod]
    public void BundledReads_MatchesTheLettersInTheDictionary()
    {
        var symbols = OcrCtc.Symbols(File.ReadAllText(Path.Combine(L10nTests.WindowsRoot(), "KittyTools", "Resources", "Ocr", "ppocrv6_small_dict.txt")));
        // 和模型的输出 18710 类对得上；全角空格在里面，两个 char 的 emoji 有 904 个
        Assert.AreEqual(18708, symbols.Length);
        Assert.AreEqual(904, symbols.Count(symbol => symbol.Length == 2));
        Assert.IsTrue(symbols.Contains("\u3000") && symbols.All(symbol => symbol.Length is 1 or 2));
        var known = symbols.ToHashSet();
        foreach (var lang in Enum.GetValues<Lang>())
        {
            var missing = string.Concat((Letters[lang] + "abcxyzABCXYZ0189").Where(letter => !known.Contains(letter.ToString())));
            Assert.AreEqual(missing.Length == 0, OcrLanguages.BundledReads(lang), $"{lang} 缺：{missing}");
        }
    }
}
