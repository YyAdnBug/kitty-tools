// PLAN-v69（启动器、资源管理器右键跟上 mac 0.12.1）的纯函数。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV69LauncherTests
{
    /// <summary>期望值照 mac LauncherTests（对标排查 launcher-A4）。</summary>
    [TestMethod]
    public void DecimalCommaRegions()
    {
        static string German(string text) => Calculator.Normalize(text, decimalComma: true);
        Assert.AreEqual("1.5*2", German("1,5*2"));
        Assert.AreEqual("1234.5+1", German("1.234,5+1"));
        Assert.AreEqual("3.14*2", German("3.14*2"));
        Assert.AreEqual("1.500*2", German("1.500*2"));
        Assert.AreEqual("1234567+1", German("1,234,567+1"));
        Assert.AreEqual("1299.5*2", German("1,299.5*2"));
        Assert.AreEqual("1.2.5+1", German("1.2,5+1"), "不成数：算不出，不给错的");
        Assert.AreEqual("1299*2", Calculator.Normalize("1,299*2", decimalComma: false));
    }

    /// <summary>期望值照 mac ScriptCommandTests.carriageReturnsOverwriteTheLine。</summary>
    [TestMethod]
    public void CarriageReturnsOverwriteTheLine()
    {
        Assert.AreEqual("100%\ndone\n", ScriptText.Clean("10%\r50%\r100%\ndone\n"));
        Assert.AreEqual("a\nb", ScriptText.Clean("a\r\nb\r"));
        Assert.AreEqual("go\n3/3", ScriptText.Clean("go\n\u001B[32m1/3\r\u001B[32m3/3\u001B[0m"));
        // tput sgr0 收颜色写的是 ESC ( B ESC [ m
        Assert.AreEqual("Title ok", ScriptText.Clean("\u001B[1mTitle\u001B(B\u001B[m ok"));
        Assert.AreEqual("go\n3/3", ScriptText.Clean("go\n1/3\r\u001B(B\u001B[m3/3\u001B7"));
        Assert.AreEqual("go\n50%", ScriptText.Clean("go\n50%\r\u001B(B"));
        Assert.AreEqual("Title ok", string.Concat(ScriptTerminal.Spans("\u001B[1mTitle\u001B(B\u001B[m ok").Select(span => span.Text)));
        Assert.AreEqual("a", ScriptTerminal.DroppingPartialEscape("a\u001B("));
        Assert.AreEqual("a\nb\nc\n", ScriptText.Clean("a\rb\rc\n"));
        Assert.AreEqual("go\n50%", ScriptText.Clean("go\n50%\r\u001B[0m"));
        Assert.AreEqual("go\n100%\n", ScriptText.Clean("go\n50%\r\u001B[K100%\n"));
        Assert.AreEqual("go\n100%\n", ScriptText.Clean("go\n50%\r\u001B[0m\r100%\n"));
        Assert.AreEqual("go\n中文\nb", ScriptText.CarriageReturns("go\n50%\r\r中文\r\r\nb"));
        Assert.AreEqual("\n\n", ScriptText.CarriageReturns("\r\n\r\n"));
        Assert.AreEqual("x", ScriptText.Clean("\u001B[38:2::255:0:0mx"));
    }

    /// <summary>很长的一行不按长度的平方涨（mac：20 万字几毫秒，给到 2 秒）。</summary>
    [TestMethod]
    public void LongLinesStayFast()
    {
        var page = new string('x', 200_000);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.AreEqual($"HTTP/2 200\nserver: x\n\n100%\n{page}\n", ScriptText.Clean($"HTTP/2 200\r\nserver: x\r\n\r\n50%\r100%\n{page}\n"));
        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(2), $"用了 {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>期望值照 mac ScriptCommandTests 的 ScriptScope 那几条。</summary>
    [TestMethod]
    public void ScopeMatches()
    {
        (string, bool) txt = ("txt", false), png = ("png", false), folder = (string.Empty, true);
        static bool Matches(string[] when, params (string, bool)[] selected) => ScriptScope.Matches(when, selected);
        Assert.IsTrue(Matches([]) && Matches([], txt, folder));
        Assert.IsTrue(Matches(["blank"]) && !Matches(["files"]));
        Assert.IsTrue(Matches(["files"], txt, png));
        Assert.IsFalse(Matches(["files"], txt, folder));
        Assert.IsTrue(Matches(["files", "folders"], txt, folder));
        Assert.IsTrue(Matches(["png"], png) && !Matches(["png"], png, txt));
        CollectionAssert.AreEqual(new[] { "files", "folders", "png", "jpg" }, ScriptScope.Parse("File, dir .PNG、jpg").ToArray());
        Assert.AreEqual(0, ScriptScope.Parse(" ").Count);
        Assert.AreEqual(0, ScriptScope.Parse("png any").Count);
        Assert.AreEqual("tar", ScriptScope.ExtensionOf(@"C:\a\b.TAR"));
    }

    [TestMethod]
    public void ScopeDirectory()
    {
        static string? Directory(params string[] paths) => ScriptScope.Directory(paths, path => !path.Contains('.'));
        Assert.AreEqual(@"C:\a\dir", Directory(@"C:\a\dir"), "只选中一个文件夹：就在它里面");
        Assert.AreEqual(@"C:\a", Directory(@"C:\a\dir", @"C:\a\x.txt"));
        Assert.AreEqual(@"C:\a", Directory(@"C:\a\x.txt"));
        Assert.IsNull(Directory());
    }

    /// <summary>照 mac parse：右键脚本不收参数，粘贴换成复制、列表换成看全部输出。</summary>
    [TestMethod]
    public void ParsesFinderScripts()
    {
        static ScriptCommand Parse(string head) => ScriptCommand.Parse(head, @"C:\s\a.ps1", pythonAvailable: false)!.Value.Script!;
        var script = Parse("# @kitty.title 转 WebP\n# @kitty.finder png jpg\n# @kitty.argument1 城市\n# @kitty.mode paste\n");
        CollectionAssert.AreEqual(new[] { "png", "jpg" }, script.Finder!.ToArray());
        Assert.AreEqual(0, script.Arguments.Count);
        Assert.AreEqual(ScriptMode.Copy, script.Mode);
        Assert.AreEqual(ScriptMode.Full, Parse("# @kitty.finder\n# @kitty.mode list\n").Mode);
        Assert.AreEqual(0, Parse("# @kitty.finder\n").Finder!.Count);
        Assert.IsNull(Parse("# @kitty.title a\n").Finder);
        Assert.AreNotEqual(Parse("# @kitty.finder png\n"), Parse("# @kitty.finder jpg\n"), "换了什么时候出要认得出来，不然菜单不跟着改");
        // 生成的模板自己读得回来
        foreach (var language in Enum.GetValues<ScriptLanguage>())
        {
            var text = ScriptTemplates.Template("数一数", null, ScriptMode.Copy, language, finder: true);
            var parsed = ScriptCommand.Parse(text, @"C:\s\a" + ScriptTemplates.Extension(language), pythonAvailable: true)!.Value.Script!;
            Assert.AreEqual("数一数", parsed.Title);
            Assert.AreEqual(0, parsed.Finder!.Count);
            Assert.AreEqual(ScriptMode.Copy, parsed.Mode);
            Assert.IsNull(parsed.Confirmation, "提示里举例的那一行不算");
        }
    }

    [TestMethod]
    public void HotKeyIdsRoundTrip()
    {
        foreach (var id in new[] { "app:exe:code.exe", "web:baidu", "action:status:busy" })
        {
            Assert.AreEqual(id, LauncherHotKeyItem.Parse(id)!.Value.Id);
        }

        Assert.AreEqual(new LauncherHotKeyItem(LauncherHotKeyKind.App, "exe:code.exe"), LauncherHotKeyItem.Parse("app:exe:code.exe"));
        foreach (var other in new[] { "builtin:kill", "system:lock", @"script:C:\a.ps1", "app:", "shortcut:x", "" })
        {
            Assert.IsNull(LauncherHotKeyItem.Parse(other), other);
        }
    }

    /// <summary>照 mac isStaleFile：新词还没查到、没自己挪过选中的第一条。</summary>
    [TestMethod]
    public void StaleFiles()
    {
        Assert.IsTrue(LauncherStale.IsStale("find\nreport", "find\nrep", movedSelection: false, isFirst: true));
        Assert.IsTrue(LauncherStale.IsStale("find\nreport", null, movedSelection: false, isFirst: true));
        Assert.IsFalse(LauncherStale.IsStale("find\nrep", "find\nrep", movedSelection: false, isFirst: true));
        Assert.IsFalse(LauncherStale.IsStale("find\nreport", "find\nrep", movedSelection: true, isFirst: true));
        Assert.IsFalse(LauncherStale.IsStale("find\nreport", "find\nrep", movedSelection: false, isFirst: false));
        Assert.IsFalse(LauncherStale.IsStale(null, null, movedSelection: false, isFirst: true));
    }

    /// <summary>
    /// 路径模式的面包屑固定在列表上面（mac pathHeaderStaysWhileScrolling）：不占列表里的位置、不编号，自己上下各缩 6、下面一条线；
    /// 目标离顶不到两倍内缩直接回顶（mac ListReveal.target）。
    /// </summary>
    [TestMethod]
    public void PinnedRowLayout()
    {
        var rows = Enumerable.Repeat(40.0, 42).ToArray();
        var layout = new LauncherListLayout(rows, Array.Empty<int>(), pinned: 1);
        Assert.AreEqual(0.0, layout.Top(0));
        Assert.AreEqual(0.0, layout.Top(1));
        Assert.AreEqual(40.0, layout.Top(2));
        Assert.AreEqual(41 * 40.0, layout.TotalHeight);
        // 一共还是 8.5 行，另加它自己的上下内缩和那条线；只有它一行时没有线
        Assert.AreEqual(56 + 13 + 12 + 8.5 * 40 + 36, LauncherListLayout.PanelHeight(rows, 0, showsEmpty: false, pinned: 1));
        Assert.AreEqual(56 + 12 + 40.0 + 36, LauncherListLayout.PanelHeight(new[] { 40.0 }, 0, showsEmpty: false, pinned: 1));
        Assert.AreEqual(8.5, LauncherListLayout.RowsFor(56 + 13 + 12 + 8.5 * 40 + 36, 0, 1));

        Assert.AreEqual(1, layout.FirstVisible(0));
        Assert.AreEqual(1, layout.FirstVisible(26));
        Assert.AreEqual(2, layout.FirstVisible(27));
        Assert.AreEqual(1, new LauncherListLayout(new[] { 40.0 }, Array.Empty<int>(), pinned: 1).FirstVisible(0));
        // 选中它：列表回到顶上
        Assert.AreEqual(0.0, layout.Reveal(0, 300, 200));
        Assert.IsNull(layout.Reveal(0, 0, 200));

        var few = rows.Take(6).ToArray();
        Assert.AreEqual(0.0, new LauncherListLayout(few, Array.Empty<int>()).Reveal(2, 0, 125), "6 + 120 + 6 − 125 = 7，不到 12：回顶");
        Assert.AreEqual(32.0, new LauncherListLayout(few, Array.Empty<int>()).Reveal(2, 0, 100));
    }

    /// <summary>自己的脚本写进注册表：放在哪一处 shell 下、扩展名写 AppliesTo、命令行带脚本的路径（照 mac 扩展 build 里那一段）。</summary>
    [TestMethod]
    public void ScriptsInTheMenu()
    {
        const string Exe = @"C:\k.exe";
        var scripts = new[]
        {
            new ExplorerScript(@"C:\s\all.ps1", "哪里都出 & 一个", Array.Empty<string>(), ExplorerMenuRules.ScriptIcon),
            new ExplorerScript(@"C:\s\webp.ps1", "转 WebP", new[] { "png", "jpg" }, ExplorerMenuRules.EmojiIcon("🖼️")),
            new ExplorerScript(@"C:\s\here.cmd", "只在空白处", new[] { "blank" }, ExplorerMenuRules.ScriptIcon),
            new ExplorerScript(@"C:\s\100%.cmd", "路径里有百分号", Array.Empty<string>(), ExplorerMenuRules.ScriptIcon),
        };
        var keys = ExplorerMenuRules.Layout("K", "Kitty Tools", Exe, item => item == ExplorerItem.Scripts ? ExplorerPlacement.Group : ExplorerPlacement.Off,
            true, new[] { ".zip" }, icon: key => key, scripts: scripts).ToDictionary(key => key.Path, key => key.Values);
        string[] Names(string root) => keys.Where(pair => pair.Key.StartsWith(root + @"\shell\12script", StringComparison.Ordinal) && pair.Value.ContainsKey("MUIVerb"))
            .Select(pair => pair.Value["MUIVerb"]).ToArray();
        CollectionAssert.AreEqual(new[] { "哪里都出 && 一个", "转 WebP" }, Names(@"*\shell\K_z"));
        CollectionAssert.AreEqual(new[] { "哪里都出 && 一个" }, Names(@"Directory\shell\K_z"));
        CollectionAssert.AreEqual(new[] { "哪里都出 && 一个", "只在空白处" }, Names(@"Directory\Background\shell\K_z"));
        Assert.AreEqual("System.FileExtension:=\".png\" OR System.FileExtension:=\".jpg\"", keys[@"*\shell\K_z\shell\12script01"]["AppliesTo"]);
        Assert.IsFalse(keys[@"*\shell\K_z\shell\12script00"].ContainsKey("AppliesTo"));
        Assert.AreEqual("\"C:\\k.exe\" --explorer script \"%1\" \"C:\\s\\webp.ps1\"", keys[@"*\shell\K_z\shell\12script01\command"][string.Empty]);
        Assert.AreEqual("\"C:\\k.exe\" --explorer script-here \"C:\\s\\here.cmd\" \"%V\"",
            keys[@"Directory\Background\shell\K_z\shell\12script01\command"][string.Empty]);
        // 图标的键认得回表情
        Assert.AreEqual("🖼️", ExplorerMenuRules.EmojiOf(keys[@"*\shell\K_z\shell\12script01"]["Icon"]));
        Assert.IsNull(ExplorerMenuRules.EmojiOf(ExplorerMenuRules.ScriptIcon));
        // 命令行、管道里带着脚本的路径
        Assert.AreEqual(@"C:\s\a.ps1", ExplorerRequest.Parse(new[] { "--explorer", "script", @"C:\a.txt", @"C:\s\a.ps1" })?.To);
        var request = new ExplorerRequest("script-here", new[] { @"C:\dir" }, @"C:\s\a.ps1");
        Assert.AreEqual(@"C:\s\a.ps1", ExplorerRequest.Decode(request.Encode().Split('\n').Skip(1).ToList())?.To);
    }

    /// <summary>菜单里的命令行交给系统拆一遍，解出来的还是那个文件夹、那条脚本：盘根的 %V 结尾是「\」，套引号后「\"」会被当成引号。</summary>
    [TestMethod]
    [DataRow(ExplorerMenuRules.ScriptHere, "%V", @"D:\")]
    [DataRow(ExplorerMenuRules.ScriptHere, "%V", @"D:\照片 2024")]
    [DataRow(ExplorerMenuRules.ScriptHere, "%V", @"\\nas\share")]
    [DataRow(ExplorerMenuRules.Script, "%1", @"D:\照片 2024\a b.png")]
    [DataRow(ExplorerMenuRules.NewText, "%V", @"D:\")]
    [DataRow(ExplorerMenuRules.MoveTo, "%1", @"D:\a.txt")]
    public void CommandLinesSurviveSplitting(string action, string placeholder, string path)
    {
        var to = action switch
        {
            ExplorerMenuRules.NewText => null,
            ExplorerMenuRules.MoveTo => @"E:\",
            _ => @"C:\my scripts\转换.cmd",
        };
        var line = ExplorerMenuRules.Command(@"C:\Program Files\Kitty Tools\KittyTools.exe", action, placeholder, to).Replace(placeholder, path);
        var request = ExplorerRequest.Parse(Split(line).Skip(1).ToList());
        Assert.AreEqual(action, request?.Action);
        CollectionAssert.AreEqual(new[] { path }, request!.Paths.ToArray());
        Assert.AreEqual(to, request.To);
    }

    /// <summary>系统自己的拆法（.NET 的 Main 收到的参数也是照它拆的）。</summary>
    private static List<string> Split(string line)
    {
        var list = CommandLineToArgvW(line, out var count);
        try
        {
            return Enumerable.Range(0, count).Select(index => Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, index * IntPtr.Size))!).ToList();
        }
        finally
        {
            Marshal.FreeHGlobal(list);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CommandLineToArgvW(string line, out int count);

    [TestMethod]
    public void NewMenuItems()
    {
        var keys = ExplorerMenuRules.Layout("K", "Kitty Tools", @"C:\k.exe", _ => ExplorerPlacement.Top, true, new[] { ".zip" }).ToDictionary(key => key.Path, key => key.Values);
        Assert.AreEqual("在旁边新建文本文件", keys[@"*\shell\K_b01newBeside"]["MUIVerb"]);
        Assert.AreEqual("新建文本文件到这个文件夹", keys[@"Directory\shell\K_b01newBeside"]["MUIVerb"]);
        Assert.AreEqual("Single", keys[@"Directory\shell\K_b01newBeside"]["MultiSelectModel"]);
        Assert.AreEqual(keys[@"*\shell\K_a04copyText"]["AppliesTo"], keys[@"*\shell\K_a04scanCode"]["AppliesTo"], "识别二维码只在图片上");
        Assert.AreEqual("图片才有", ExplorerMenuRules.Absence(ExplorerItem.ScanCode, ExplorerTarget.File));
        Assert.AreEqual("选中东西时才有", ExplorerMenuRules.Absence(ExplorerItem.NewBeside, ExplorerTarget.Blank));
        Assert.IsFalse(ExplorerMenuRules.DefaultOn(ExplorerItem.ScanCode));
        Assert.IsTrue(ExplorerMenuRules.DefaultOn(ExplorerItem.NewBeside) && !ExplorerMenuRules.DefaultTop(ExplorerItem.NewBeside));
    }

    /// <summary>照 mac FinderLinkTests 的 copiedTitle，「替身」换成「快捷方式」。</summary>
    [TestMethod]
    public void CopiedPathTitles()
    {
        Assert.AreEqual("已拷贝路径", ExplorerMenuRules.CopiedPathTitle(2, 0, 0));
        Assert.AreEqual("已拷贝原身的路径", ExplorerMenuRules.CopiedPathTitle(1, 1, 0));
        Assert.AreEqual("已拷贝路径，快捷方式换成了原身的", ExplorerMenuRules.CopiedPathTitle(3, 1, 0));
        Assert.AreEqual("已拷贝快捷方式自己的路径", ExplorerMenuRules.CopiedPathTitle(1, 0, 1));
        Assert.AreEqual("已拷贝路径，有的是快捷方式自己的", ExplorerMenuRules.CopiedPathTitle(3, 1, 1));
    }

    [TestMethod]
    public void ArchiveNames()
    {
        Assert.AreEqual(1, TarArchives.CaseClashes(new[] { "a/Readme.md", "a/README.MD", "a/", "b.txt", "__MACOSX/a/Read.me", "._b.txt" }));
        Assert.AreEqual(0, TarArchives.CaseClashes(new[] { "a.txt", "a.txt", "b/a.txt" }), "同一条追加了两遍不算");
        Assert.AreEqual("が.txt", TarArchives.Recomposed("か\u3099.txt"));
        Assert.AreEqual("한글", TarArchives.Recomposed("\u1112\u1161\u11AB\u1100\u1173\u11AF"));
        Assert.AreEqual("é", TarArchives.Recomposed("e\u0301"));
        Assert.IsNull(TarArchives.Recomposed("が.txt"));
        Assert.IsNull(TarArchives.Recomposed("照片 (2).zip"));
        Assert.IsNull(TarArchives.Recomposed("\uFA19社"), "兼容汉字不动");
    }

    /// <summary>同一个程序开着几份：一份一行、写进程号（mac appItem(pid:)）。</summary>
    [TestMethod]
    public void AppCopiesShowTheirPid()
    {
        static LauncherProcess App(int pid, string name) => new(pid, name, name, 0, Array.Empty<int>(), true, $@"C:\{name}.exe");
        var items = LauncherCommands.AppTargets(new[] { App(1, "Notes"), App(2, "Notes"), App(3, "Mail") }, foregroundPid: 2, "quit");
        CollectionAssert.AreEqual(new[] { "PID 2", "", "PID 1" }, items.Select(item => item.Subtitle).ToArray());
    }

    /// <summary>没打完的那段正好是一个文件夹（照 mac folder(named:)）。</summary>
    [TestMethod]
    public void FolderNamedExactly()
    {
        var entries = new[] { new PathBrowse.Entry("Docs", true, false), new PathBrowse.Entry("docs.txt", false, false), new PathBrowse.Entry("DOCS", true, false) };
        Assert.AreEqual("DOCS", PathBrowse.FolderNamed("DOCS", entries)?.Name, "先比大小写一样的");
        Assert.AreEqual("Docs", PathBrowse.FolderNamed("dOCS", entries)?.Name);
        Assert.IsNull(PathBrowse.FolderNamed("docs.txt", entries), "文件不算");
        Assert.IsNull(PathBrowse.FolderNamed("Doc", entries));
        Assert.IsNull(PathBrowse.FolderNamed(string.Empty, entries));
    }

    /// <summary>「识别二维码」的「打开 域名」（照 mac onlyWebLink / hostLabel）。</summary>
    [TestMethod]
    public void OnlyWebLinks()
    {
        Assert.AreEqual("https://a.com/x", ExplorerMenuRules.OnlyWebLink(new[] { "https://a.com/x", "WIFI:S:home;;" }));
        Assert.AreEqual("https://a.com/x", ExplorerMenuRules.OnlyWebLink(new[] { "https://a.com/x", " https://a.com/x " }));
        Assert.IsNull(ExplorerMenuRules.OnlyWebLink(new[] { "https://a.com", "https://b.com" }), "两个网址不知道开哪个");
        Assert.IsNull(ExplorerMenuRules.OnlyWebLink(new[] { "看 https://a.com" }), "整个码就是网址才算");
        Assert.IsNull(ExplorerMenuRules.OnlyWebLink(new[] { "ftp://a.com", "tel:110" }));
        Assert.AreEqual("a.com", ExplorerMenuRules.HostLabel("https://a.com/x"));
        Assert.AreEqual("xn--fiq228c.com", ExplorerMenuRules.HostLabel("https://中文.com/"), "长得像的假域名认得出");
        var label = ExplorerMenuRules.HostLabel("https://" + new string('a', 40) + ".evil.com/");
        Assert.AreEqual(30, label.Length);
        Assert.IsTrue(label.StartsWith('…') && label.EndsWith(".evil.com", StringComparison.Ordinal), "留后半截");
    }
}
