// PLAN-v26 G1：设置页「恢复默认」动哪几项——按页分，保留期、占用上限、历史开关、自己攒的列表不动。
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsResetTests
{
    private static readonly string[] Ids =
    {
        "clipboardHistoryRetentionDays", "clipboardImageCacheMaxMb", "clipboardBlockSensitive", "clipboardImageRows", "ClipboardExcludedApps",
        "translateHistoryLimit", "translateHistoryEnabled", "translateWordMode", "autoCopy", "shotHistory", "shotHistoryDays",
        "shotHistoryMegabytes", "screenshotShowsHint", "ScreenshotCursor", "launcherScripts", "LauncherCommandsOff", "notesFontSize",
    };

    [TestMethod]
    public void KeepsRetentionAndLists()
    {
        CollectionAssert.AreEqual(new[] { "clipboardBlockSensitive", "clipboardImageRows" }, SettingsReset.KeysFor("clipboard", Ids));
        CollectionAssert.AreEqual(new[] { "translateWordMode", "autoCopy" }, SettingsReset.KeysFor("translate", Ids));
        CollectionAssert.AreEqual(new[] { "screenshotShowsHint", "ScreenshotCursor" }, SettingsReset.KeysFor("screenshot", Ids), "截图历史的保留和开关不动");
        CollectionAssert.AreEqual(new[] { "launcherScripts" }, SettingsReset.KeysFor("launcher", Ids), "命令表不动");
        Assert.AreEqual(0, SettingsReset.KeysFor("general", Ids).Count, "通用页没有");
    }

    /// <summary>恢复默认只动真改过的，撤销只写回还是默认值的（mac SettingsIndexTests.resetRemovesOnlyChangedAndRestores）。</summary>
    [TestMethod]
    public void ResetRemovesOnlyChangedAndUndoSkipsLaterEdits()
    {
        var defaults = new Dictionary<string, string> { ["cursor"] = "off", ["align"] = "right", ["loupe"] = "on", ["days"] = "7" };
        // 没存过 = 默认值；days 不在这次管的键里
        var stored = new Dictionary<string, string> { ["cursor"] = "on", ["align"] = "center", ["loupe"] = "on", ["days"] = "9" };
        string? Read(string key) => stored.GetValueOrDefault(key) ?? defaults.GetValueOrDefault(key);
        string? Fallback(string key) => defaults.GetValueOrDefault(key);
        string[] keys = { "cursor", "align", "loupe", "missing" };

        var before = SettingsReset.Changed<string>(keys, Read, Fallback);
        CollectionAssert.AreEqual(new[] { "cursor", "align" }, before.Select(entry => entry.Key).ToArray(), "存着但等于默认的、读不到的不算");
        foreach (var (key, _) in before)
        {
            stored.Remove(key);
        }

        Assert.AreEqual(0, SettingsReset.Changed<string>(keys, Read, Fallback).Count, "恢复完一个都不剩");
        Assert.AreEqual("9", stored["days"], "不在这次管的键里的不动");
        CollectionAssert.AreEqual(before, SettingsReset.Undoable<string>(before, Read, Fallback), "没再动过：全写回");

        // 恢复默认之后又改了一项再点「撤销」：又改的那项不被盖回去，别的照样回来
        stored["align"] = "left";
        var back = SettingsReset.Undoable<string>(before, Read, Fallback);
        CollectionAssert.AreEqual(new[] { ("cursor", "on") }, back);
    }
}
