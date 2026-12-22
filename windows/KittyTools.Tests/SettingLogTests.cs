// 设置写进日志和诊断包的样子（Core SettingLog.cs）。期望值照搬 mac LogTests.swift 的 loggedValue、settingChanges、changedSettings。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingLogTests
{
    private static readonly HashSet<string> NoOptions = new(StringComparer.Ordinal);

    [TestMethod]
    public void ValuesAreSwitchesNumbersAndShortOptionsOnly()
    {
        Assert.AreEqual("on", SettingLog.Value(SettingValue.Of(true)));
        Assert.AreEqual("off", SettingLog.Value(SettingValue.Of(false)));
        Assert.AreEqual("7", SettingLog.Value(SettingValue.Of(7L)));
        Assert.AreEqual("0.25", SettingLog.Value(SettingValue.Of(0.25)));
        Assert.AreEqual("top", SettingLog.Value(SettingValue.Of("top")));
        Assert.AreEqual("com.apple.Safari", SettingLog.Value(SettingValue.Of("com.apple.Safari")));
        // 用户自己填的（默认是空的）、带空格斜杠汉字的、太长的不写原文
        Assert.AreEqual("<text>", SettingLog.Value(SettingValue.Of("yyandbug"), option: false));
        Assert.AreEqual("<text>", SettingLog.Value(SettingValue.Of("我的片段")));
        Assert.AreEqual("<text>", SettingLog.Value(SettingValue.Of(@"C:\Users\someone\Pictures")));
        Assert.AreEqual("<text>", SettingLog.Value(SettingValue.Of(new string('a', 33))));
        Assert.AreEqual("<changed>", SettingLog.Value(SettingValue.Of(new[] { "a", "b" })));
        Assert.AreEqual("<default>", SettingLog.Value(null));
    }

    [TestMethod]
    public void OnlyWhatChangedIsWritten()
    {
        var old = new Dictionary<string, SettingValue?> { ["b"] = SettingValue.Of(true), ["a"] = SettingValue.Of(false), ["c"] = SettingValue.Of(3L) };
        var now = new Dictionary<string, SettingValue?> { ["b"] = SettingValue.Of(true), ["a"] = SettingValue.Of(true), ["c"] = SettingValue.Of(4L) };
        CollectionAssert.AreEqual(new[] { "a = on", "c = 4" }, SettingLog.Changes(old, now, NoOptions).ToArray());
        Assert.AreEqual(0, SettingLog.Changes(now, now, NoOptions).Count);
        // 名单里换了一个（个数没变）也算改了
        CollectionAssert.AreEqual(
            new[] { "apps = <changed>" },
            SettingLog.Changes(
                new Dictionary<string, SettingValue?> { ["apps"] = SettingValue.Of(new[] { "a.exe" }) },
                new Dictionary<string, SettingValue?> { ["apps"] = SettingValue.Of(new[] { "b.exe" }) }, NoOptions).ToArray());
    }

    [TestMethod]
    public void HotKeysAreWrittenAsCombinations()
    {
        var now = new Dictionary<string, SettingValue?>
        {
            ["hotkey:clipboard"] = SettingValue.Of("Alt+C"), ["hotkey:translate"] = SettingValue.Of(string.Empty), ["shotkey:pin"] = null,
            ["position"] = SettingValue.Of("top"), ["alias"] = SettingValue.Of("yy"),
        };
        CollectionAssert.AreEqual(
            new[] { "alias = <text>", "hotkey:clipboard = Alt+C", "hotkey:translate = none", "position = top", "shotkey:pin = none" },
            SettingLog.Changes(new Dictionary<string, SettingValue?>(), now, new HashSet<string>(StringComparer.Ordinal) { "position" }).ToArray());
    }
}
