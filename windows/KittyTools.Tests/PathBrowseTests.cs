// PLAN-v26 L1：启动器路径模式的纯函数（PathBrowse）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PathBrowseTests
{
    private static string? Variable(string name) => name.Equals("USERPROFILE", StringComparison.OrdinalIgnoreCase) ? @"C:\Users\me" : null;

    private static PathBrowse.Parsed? Parse(string text) => PathBrowse.Parse(text, @"C:\Users\me", Variable);

    private static string? Up(string text) => PathBrowse.Up(text, @"C:\Users\me");

    [TestMethod]
    public void RecognizesWindowsPrefixes()
    {
        Assert.AreEqual(new PathBrowse.Parsed(@"~\", @"C:\Users\me\", string.Empty), Parse("~"), "单独一个 ~（mac request(for:)）");
        Assert.AreEqual(new PathBrowse.Parsed(@"C:\Windows\", @"C:\Windows\", "sys"), Parse(@"C:\Windows\sys"));
        Assert.AreEqual(new PathBrowse.Parsed(@"d:\", @"d:\", string.Empty), Parse("d:/"), "斜杠也认");
        Assert.AreEqual(new PathBrowse.Parsed(@"~\Doc\", @"C:\Users\me\Doc\", "a"), Parse(@"~\Doc\a"));
        Assert.AreEqual(new PathBrowse.Parsed(@"%userprofile%\", @"C:\Users\me\", string.Empty), Parse(@"%userprofile%\"));
        Assert.AreEqual(@"\\nas\share\", Parse(@"\\nas\share\x")?.Folder);
        Assert.IsTrue(Parse(@"\\nas\share\x")!.Value.IsNetwork);
        Assert.AreEqual(@"C:\a\b\", Parse(@"C:\a\\b\")?.Folder, "连着的分隔符并成一个");
    }

    [TestMethod]
    public void NotPaths()
    {
        Assert.IsNull(Parse("windows"));
        Assert.IsNull(Parse("C:"), "只打盘符还不列");
        Assert.IsNull(Parse(@"%NOPE%\x"), "没有这个变量");
        Assert.IsNull(Parse(@"\\nas"), "只打了服务器名");
        Assert.IsNull(Parse(@"\\nas\share"), "共享名还没打完");
        Assert.IsNull(Parse("1/2"), "除法不是路径");
    }

    /// <summary>期望值照 mac PathBrowserTests.picksVisibleAndMatching（foldersFirst: true：资源管理器总是文件夹在前）。</summary>
    [TestMethod]
    public void PicksVisibleAndMatching()
    {
        var entries = PathBrowse.Sorted(new[]
        {
            new PathBrowse.Entry("usr", true, true), new PathBrowse.Entry("Users", true, false),
            new PathBrowse.Entry(".zshrc", false, true), new PathBrowse.Entry("bin", true, true),
            new PathBrowse.Entry("Applications", true, false), new PathBrowse.Entry("my-users.txt", false, false),
        });
        string[] Names(string partial, bool showsHidden = true, string folder = @"C:\")
            => PathBrowse.Pick(entries, partial, folder, showsHidden).Entries.Select(entry => entry.Name).ToArray();
        var all = new[] { "Applications", "bin", "Users", "usr", ".zshrc", "my-users.txt" };
        CollectionAssert.AreEqual(all, Names(string.Empty), "隐藏的排在原位");
        CollectionAssert.AreEqual(new[] { "Applications", "Users", "my-users.txt" }, Names(string.Empty, showsHidden: false), "关了眼睛就不列");
        Assert.IsTrue(PathBrowse.HasHidden(entries));
        CollectionAssert.AreEqual(new[] { "Users", "usr" }, Names("u"), "一个字只比开头，在全部里找");
        CollectionAssert.AreEqual(new[] { "Users", "usr", "my-users.txt" }, Names("us"), "开头对上的在前，中间对上的在后");
        Assert.AreEqual(0, Names("sr").Length, "中间对上的不带隐藏项");
        CollectionAssert.AreEqual(new[] { "usr" }, Names("sr", folder: @"C:\Users\me\.config\"), "在隐藏文件夹里除外");
        CollectionAssert.AreEqual(new[] { ".zshrc" }, Names("."));
    }

    [TestMethod]
    public void ProtectedFilesOnlyWhenTyped()
    {
        var clutter = new[]
        {
            new PathBrowse.Entry("a.txt", false, false), new PathBrowse.Entry("desktop.ini", false, true, IsSystem: true),
        };
        var plain = PathBrowse.Pick(clutter, string.Empty, @"C:\tmp\");
        Assert.AreEqual(1, plain.Total, "系统保护的没打字时不列、不算数");
        Assert.IsFalse(PathBrowse.HasHidden(clutter));
        Assert.AreEqual("desktop.ini", PathBrowse.Pick(clutter, "des", @"C:\tmp\").Entries.Single().Name, "打了字找得到");
        Assert.IsTrue(PathBrowse.IsHidden("desktop.ini", FileAttributes.Hidden | FileAttributes.System));
        Assert.IsTrue(PathBrowse.IsProtected(FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive));
        Assert.IsFalse(PathBrowse.IsProtected(FileAttributes.Hidden));
        Assert.IsTrue(PathBrowse.IsHidden(".vs", FileAttributes.Directory));
        Assert.IsFalse(PathBrowse.IsHidden("a", FileAttributes.Normal));
    }

    [TestMethod]
    public void SortsNumbersBySize()
    {
        CollectionAssert.AreEqual(new[] { "a2", "a10", "b", "z.txt" }, PathBrowse.Sorted(new[]
        {
            new PathBrowse.Entry("z.txt", false, false), new PathBrowse.Entry("a10", true, false),
            new PathBrowse.Entry("b", true, false), new PathBrowse.Entry("a2", true, false),
        }).Select(entry => entry.Name).ToArray());
    }

    [TestMethod]
    public void PicksUpToTheLimitAndCountsTheRest()
    {
        // mac PathBrowser.pick：最多 200 行，另报一共对上几项（「还有 N 项」那一行用）
        var entries = Enumerable.Range(0, 320).Select(i => new PathBrowse.Entry($"f{i:000}.txt", false, false)).ToList();
        var (picked, total) = PathBrowse.Pick(entries, string.Empty, @"C:\");
#pragma warning disable MSTEST0032 // 常量：钉住 mac 的 200，改了要有意
        Assert.AreEqual(200, PathBrowse.Limit);
#pragma warning restore MSTEST0032
        Assert.AreEqual(PathBrowse.Limit, picked.Count);
        Assert.AreEqual(320, total);
        Assert.AreEqual("f000.txt", picked[0].Name);
        var (some, count) = PathBrowse.Pick(entries, "f01", @"C:\");
        Assert.AreEqual(10, some.Count);
        Assert.AreEqual(10, count);
    }

    /// <summary>照 mac crumbsWalkUp，换成 Windows 的路径。</summary>
    [TestMethod]
    public void CrumbsWalkUp()
    {
        static PathBrowse.Crumb[] Crumbs(string folder) => PathBrowse.Crumbs(folder, @"C:\Users\me").ToArray();
        CollectionAssert.AreEqual(new[] { new PathBrowse.Crumb("C:", @"C:\") }, Crumbs(@"C:\"));
        CollectionAssert.AreEqual(new[]
        {
            new PathBrowse.Crumb("D:", @"D:\"), new PathBrowse.Crumb("a", @"D:\a\"), new PathBrowse.Crumb("b c", @"D:\a\b c\"),
        }, Crumbs(@"D:\a\b c\"));
        CollectionAssert.AreEqual(new[]
        {
            new PathBrowse.Crumb("C:", @"C:\"), new PathBrowse.Crumb("Users", @"C:\Users\"), new PathBrowse.Crumb("me", @"~\"),
            new PathBrowse.Crumb(".local", @"~\.local\"),
        }, Crumbs(@"C:\Users\me\.local\"), "用户文件夹里的写成 ~，和自己输的一样");
        CollectionAssert.AreEqual(new[]
        {
            new PathBrowse.Crumb(@"\\nas\share", @"\\nas\share\"), new PathBrowse.Crumb("dir", @"\\nas\share\dir\"),
        }, Crumbs(@"\\nas\share\dir\"));
    }

    /// <summary>
    /// 回到上一级时选中来的那一支（照 mac branch 的期望值）：隔几级也是上一级里的那一项；往下走、同一级、名字只是开头一样的都不算。
    /// </summary>
    [TestMethod]
    public void BranchCameFrom()
    {
        Assert.AreEqual(@"C:\Users\me", PathBrowse.Branch(@"C:\Users\me\", @"C:\Users\"));
        Assert.AreEqual(@"C:\Users", PathBrowse.Branch(@"C:\Users\me\Doc", @"C:\"));
        Assert.AreEqual(@"C:\Users\me", PathBrowse.Branch(@"c:\users\me\", @"C:\Users\"), "上一级的写法不一样也认");
        Assert.IsNull(PathBrowse.Branch(@"C:\Users\", @"C:\Users\me\"));
        Assert.IsNull(PathBrowse.Branch(@"C:\Users\", @"C:\Users\"));
        Assert.IsNull(PathBrowse.Branch(@"C:\Users2\", @"C:\Users\"));
    }

    /// <summary>Backspace 退一级只在路径以 \ 结尾时；~\ 和根照常删字（按住不放能清空）。</summary>
    [TestMethod]
    public void BackspaceGoesUp()
    {
        foreach (var (query, goesUp) in new[]
        {
            (@"C:\Users\", true), ("C:/Users/", true), (@"~\Doc\", true), (@"\\nas\share\dir\", true), (@"C:\Users", false), (@"C:\", false),
            (@"~\", false), ("~", false), (@"\\nas\share\", false), ("alpine", false),
        })
        {
            Assert.AreEqual(goesUp, PathBrowse.GoesUpOnDelete(query, @"C:\Users\me"), query);
        }
    }

    [TestMethod]
    public void LocationDropsTrailingSeparator()
    {
        Assert.AreEqual(@"C:\Windows", PathBrowse.Location(@"C:\Windows\"));
        Assert.AreEqual(@"C:\", PathBrowse.Location(@"C:\"));
        Assert.AreEqual(@"\\nas\share", PathBrowse.Location(@"\\nas\share\"));
    }

    [TestMethod]
    public void CompletionKeepsTypedForm()
    {
        var parsed = Parse(@"~\Doc\a")!.Value;
        Assert.AreEqual(@"~\Doc\Apps\", PathBrowse.Completion(parsed.Typed, new PathBrowse.Entry("Apps", true, false)));
        Assert.AreEqual(@"~\Doc\a.txt", PathBrowse.Completion(parsed.Typed, new PathBrowse.Entry("a.txt", false, false)));
    }

    [TestMethod]
    public void PowerShellQuoting()
    {
        Assert.AreEqual(@"'C:\Program Files\a'", PathBrowse.PowerShellQuoted(@"C:\Program Files\a"));
        Assert.AreEqual(@"'C:\it''s $HOME`x'", PathBrowse.PowerShellQuoted(@"C:\it's $HOME`x"));
    }

    [TestMethod]
    public void UpStopsAtRoot()
    {
        Assert.AreEqual(@"C:\Windows\", Up(@"C:\Windows\sys"), "先去掉没打完的");
        Assert.AreEqual(@"C:\", Up(@"C:\Windows\"));
        Assert.IsNull(Up(@"C:\"));
        Assert.AreEqual(@"~\", Up(@"~\Documents\"));
        Assert.AreEqual(@"C:\Users\", Up(@"~\"), "换成展开的写法往上走（mac parentQuery）");
        Assert.AreEqual(@"C:\Users\", Up("~"));
        Assert.AreEqual(@"\\nas\share\", Up(@"\\nas\share\dir\"));
        Assert.IsNull(Up(@"\\nas\share\"));
        Assert.IsNull(Up("hello"));
    }
}
