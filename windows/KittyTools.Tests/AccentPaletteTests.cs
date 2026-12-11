// PLAN-v7 U5 的强调色表单测：8 档齐全、默认品牌粉、符号 / 文字的对比度够。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class AccentPaletteTests
{
    [TestMethod]
    public void HasEightUniqueAccentsAndPinkDefault()
    {
        Assert.AreEqual(8, AccentPalette.All.Count);
        Assert.AreEqual(8, AccentPalette.All.Select(item => item.Key).Distinct().Count());
        Assert.AreEqual("pink", AccentPalette.Default.Key);
        Assert.AreEqual(AccentPalette.Default, AccentPalette.FromSetting("brand", dark: false));
        Assert.AreEqual(AccentPalette.Default, AccentPalette.FromSetting("system", dark: true));
        Assert.AreEqual("blue", AccentPalette.FromSetting("blue", dark: false).Key);
        Assert.AreEqual(AccentPalette.Default, AccentPalette.FromSetting("nope", dark: false));
    }

    [TestMethod]
    public void SymbolOnEveryAccentHasEnoughContrast()
    {
        foreach (var accent in AccentPalette.All)
        {
            foreach (var dark in new[] { false, true })
            {
                var background = AccentPalette.Value(accent, dark);
                var foreground = AccentPalette.OnAccent(background);
                Assert.IsTrue(
                    AccentPalette.Contrast(background, foreground) >= 3.0,
                    $"{accent.Key} dark={dark} contrast={AccentPalette.Contrast(background, foreground):F2}");
            }
        }
    }

    [TestMethod]
    public void AccentTextReachesBodyContrast()
    {
        foreach (var accent in AccentPalette.All)
        {
            foreach (var dark in new[] { false, true })
            {
                var background = AccentPalette.Value(accent, dark);
                var text = AccentPalette.AccentText(background, dark);
                var page = dark ? 0x101010u : 0xFFFFFFu;
                Assert.IsTrue(
                    AccentPalette.Contrast(text, page) >= 4.5,
                    $"{accent.Key} dark={dark} contrast={AccentPalette.Contrast(text, page):F2}");
            }
        }
    }

    [TestMethod]
    public void RelativeLuminanceAndScaleAreSane()
    {
        Assert.AreEqual(0.0, AccentPalette.RelativeLuminance(0x000000), 0.0001);
        Assert.AreEqual(1.0, AccentPalette.RelativeLuminance(0xFFFFFF), 0.0001);
        Assert.AreEqual(0x808080u, AccentPalette.Scale(0xFFFFFF, 0.5019607843));
    }

    [TestMethod]
    public void TiersMatchMacAndScreenshotSymbolFollowsMacRule()
    {
        // mac Shell/Accent.swift fixed（块 4 复查 A1）：品牌粉深浅同值，截图 HUD 取深色那一档
        Assert.AreEqual(0xFF4D7Eu, AccentPalette.Value(AccentPalette.Default, dark: true));
        Assert.AreEqual(0xA550A7u, AccentPalette.Value(AccentPalette.Find("purple")!, dark: true));
        Assert.AreEqual(0xE0383Eu, AccentPalette.Value(AccentPalette.Find("red")!, dark: false));
        Assert.AreEqual(0x8C8C8Cu, AccentPalette.Value(AccentPalette.Find("graphite")!, dark: true));

        // mac onColor：白字够 3:1 就白（品牌粉 3.2、蓝 4.0），不够用 black 0.85
        Assert.AreEqual(0xFFFFFFFFu, AccentPalette.OnFill(0xFF4D7E));
        Assert.AreEqual(0xFFFFFFFFu, AccentPalette.OnFill(0x007AFF));
        Assert.AreEqual(0xD9000000u, AccentPalette.OnFill(0xF7821B));
        Assert.AreEqual(0xD9000000u, AccentPalette.OnFill(0xFFC600));
        Assert.AreEqual(0xFFFFFFFFu, AccentPalette.OnFill(0x8C8C8C));
        Assert.AreEqual(0xD9000000u, AccentPalette.OnFill(0x989898));
    }
}
