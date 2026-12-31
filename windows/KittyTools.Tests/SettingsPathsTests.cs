// PLAN-v73 R457：说明里写到的「设置 › …」认成按钮（mac SettingsPathsTests 的期望值 + Windows 的系统设置路径）。
// 最后一条把 App、Core 里写到路径的每一句都过一遍：以后写了认不出来的路径这里会红，补进 SettingsPaths.SystemPages 或者把字写对。
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsPathsTests
{
    [TestCleanup]
    public void BackToChinese() => L10n.Start(L10n.Chinese, Array.Empty<string>());

    private static SettingsPathLink Only(string text)
    {
        var links = SettingsPaths.Links(text);
        Assert.AreEqual(1, links.Count, text);
        return links[0];
    }

    [TestMethod]
    public void OwnPagesAndRows()
    {
        Assert.AreEqual(new SettingsPathLink("快捷键", Page: "hotkeys"), Only("快捷键默认没设，到 设置 › 快捷键 里设。"));
        Assert.AreEqual("screenshot.placement", Only("挂上去（设置 › 截图「截完图放哪」）").SettingId);
        Assert.AreEqual("截完图放哪", Only("挂上去（设置 › 截图「截完图放哪」）").Name);
        // 子页落到它的第一行；「›「」的写法也认
        Assert.AreEqual(SettingsIndex.In("general", "sync").First().Id, Only("看 设置 › 通用 › 同步 里").SettingId);
        // 页上有一行和子页同名的，落在那一行（mac ownEntries 先登记行，同一条路径子页不再登记）
        Assert.AreEqual("launcher.fileScope", Only("也能在 设置 › 启动器 ›「搜索范围」里另加").SettingId);
        // 行名对不上时退到那一页
        Assert.AreEqual("reminders", Only("跟着 设置 › 提醒 › 开会、通话时 那一档。").Page);
    }

    [TestMethod]
    public void SystemPages()
    {
        var microphone = Only("要在 设置 › 隐私和安全性 › 麦克风 里允许桌面应用。");
        Assert.AreEqual("ms-settings:privacy-microphone", microphone.Uri);
        Assert.AreEqual("麦克风", microphone.Name);
        Assert.IsTrue(microphone.IsSystem);
        Assert.AreEqual("ms-settings:clipboard", Only("不用的话到 Windows 设置 › 系统 › 剪贴板 里关掉。").Uri, "不是本 App 的「剪贴板」页");
        Assert.AreEqual("ms-settings:startupapps", Only("在 设置 › 应用 › 启动 里打开 Kitty Tools").Uri);
    }

    [TestMethod]
    public void OrderDuplicatesAndNothing()
    {
        var links = SettingsPaths.Links("先到 设置 › 插件 里添加，再到 设置 › 快捷键 里设；设置 › 插件 里也能移除");
        CollectionAssert.AreEqual(new[] { "plugins", "hotkeys" }, links.Select(link => link.Page).ToArray());
        Assert.AreEqual(0, SettingsPaths.Links("打开设置，选一个").Count);
        Assert.AreEqual(0, SettingsPaths.Links("设置 › 没有这一页").Count);
        Assert.AreEqual(0, SettingsPaths.Links("文件 › 打开").Count);
        Assert.AreEqual(0, SettingsPaths.Links(null).Count);
    }

    [TestMethod]
    public void HiddenRowsFallBackToTheirPage()
        => Assert.AreEqual("screenshot", SettingsPaths.Links("设置 › 截图「截完图放哪」", item => item.Id != "screenshot.placement")[0].Page);

    [TestMethod]
    public void EnglishText()
    {
        L10n.Start(L10n.English, Array.Empty<string>());
        Assert.AreEqual("hotkeys", Only("any app and can be changed in Settings › Shortcuts").Page);
        Assert.AreEqual("ms-settings:privacy-microphone", Only("allow desktop apps in Settings › Privacy & security › Microphone").Uri);
        Assert.AreEqual("screenshot.placement", Only("take them (Settings › Screenshot › “After Capture”)").SettingId);
    }

    [TestMethod]
    public void EveryPathInTheSourceIsKnown()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, ".."));
        var unknown = new List<string>();
        foreach (var folder in new[] { "KittyTools", "KittyTools.Core" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains("L10nTable", StringComparison.Ordinal) || file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var line in File.ReadLines(file))
                {
                    if (line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    // 一句里的每一处「设置 › …」各自认：前面的截掉再看第一条对不对
                    foreach (Match literal in Regex.Matches(line, "T\\(\"((?:[^\"\\\\]|\\\\.)*)\""))
                    {
                        foreach (Match path in Regex.Matches(literal.Groups[1].Value, "设置 › (?!\\{)"))
                        {
                            var tail = literal.Groups[1].Value[path.Index..];
                            var next = tail.IndexOf("设置 › ", 1, StringComparison.Ordinal);
                            if (SettingsPaths.Links(next < 0 ? tail : tail[..next]).Count == 0)
                            {
                                unknown.Add(tail[..Math.Min(tail.Length, 30)]);
                            }
                        }
                    }
                }
            }
        }

        Assert.AreEqual(0, unknown.Count, string.Join("\n", unknown));
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
