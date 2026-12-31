// 截图文件名的规则（Core ShotFileName）：期望值照 mac ScreenshotTests.fileNameRules，另加 Windows 的保留名。
using System.Text;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShotFileNameTests
{
    private static readonly DateTime Date = new(2026, 9, 4, 8, 5, 3);

    private static string Name(string? rule, string? app = "备忘录") => ShotFileName.Name(rule, Date, app);

    [TestMethod]
    public void FillsTheWords()
    {
        Assert.AreEqual("截图 2026-09-04 08.05.03", Name(""));
        Assert.AreEqual(Name(""), Name(null));
        Assert.AreEqual(Name(""), Name(ShotFileName.Standard));
        Assert.AreEqual("备忘录 2026-09-04", Name("{App} {date}"));
        Assert.AreEqual("20260904-080503", Name("{年}{month}{日}-{Hour}{分}{second}"));
        Assert.AreEqual("2026-09-04", Name("{App} {日期}", app: null));
        // 程序名里带花括号也不会再换一遍
        Assert.AreEqual("{日期}", Name("{App}", app: "{日期}"));
        foreach (var token in ShotFileName.Tokens)
        {
            Assert.IsFalse(Name("{" + token.Chinese + "}").Contains('{'));
            Assert.IsFalse(Name("{" + token.English + "}").Contains('{'));
            // 「插入」菜单填的是译文表里的词，得认得回来
            Assert.AreEqual(token.English, L10n.InEnglish(token.Id));
        }
    }

    [TestMethod]
    public void AlwaysAFileName()
    {
        Assert.AreEqual("a-b-c-d-{谁}", Name("a/b:c|d\n{谁}"));
        Assert.AreEqual("-..-x", Name("../../x"));
        Assert.AreEqual(Name(""), Name(" .. "));
        Assert.AreEqual(Name(""), Name("{App}", app: null));
        Assert.AreEqual(198, Encoding.UTF8.GetByteCount(Name(new string('长', 200))));
    }

    [TestMethod]
    public void NeverADeviceName()
    {
        Assert.AreEqual("CON-", Name("CON"));
        Assert.AreEqual("com1-.备份", Name("com1.备份"));
        Assert.AreEqual("nul-", Name("{App}", app: "nul"));
        Assert.AreEqual("console", Name("console"));
        Assert.AreEqual("COM10", Name("COM10"));
    }
}
