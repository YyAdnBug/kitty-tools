// 启动器「搜索范围」里另加的文件夹（PLAN-v49 L2；Core FileScope、FileSearchFilter.IsExcluded）。
// 期望值照 mac FileSearchTests（folderScopes / excludedPaths，issue #107）换成 Windows 的写法：/Volumes/SSD ↔ E:\，/Volumes/Work Disk/Projects ↔ F:\Projects，
// ~/Library/Notes ↔ AppData 里的 Notes。和 mac 不一样的两处：平常就搜整个索引（没加进来的盘上的文件不滤），整块盘照原来的规矩（Program Files 不要）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class FileScopeTests
{
    private const string Home = @"C:\Users\yy";

    private static readonly string[] Folders = { @"E:\", @"F:\Projects", Home + @"\AppData\Notes" };

    private static bool Kept(string path, params string[] folders) => !FileSearchFilter.IsExcluded(path, @"C:\", folders);

    [TestMethod]
    public void AddedFoldersKeepTheirFiles()
    {
        foreach (var path in new[]
                 {
                     @"E:\a.pdf", @"E:\deep\er\b.md", @"F:\Projects\x\build", Home + @"\AppData\Notes\n.txt", Home + @"\Downloads\a.dmg",
                 })
        {
            Assert.IsTrue(Kept(path, Folders), path);
        }

        foreach (var path in new[]
                 {
                     @"E:\app\node_modules\x.js", Home + @"\AppData\Local\x.db", @"C:\Program Files\Safari\Safari.exe", Home + @"\AppData\Notes\build\x.o",
                 })
        {
            Assert.IsFalse(Kept(path, Folders), path);
        }

        // 点名要的系统位置里也搜得到；没加时照旧不要
        Assert.IsTrue(Kept(@"C:\Program Files\Tools\readme.txt", @"C:\Program Files\Tools"));
        Assert.IsFalse(Kept(@"C:\Program Files\Tools\readme.txt"));
        // 整块盘照原来的规矩：盘根下的 Program Files、系统盘的 Windows 不要（mac 加了「/」时主目录里也照主目录的规矩）
        Assert.IsFalse(Kept(@"E:\Program Files\App\readme.txt", @"E:\"));
        Assert.IsFalse(Kept(@"C:\Windows\System32\notepad.exe", @"C:\"));
        // 点开头的文件夹本身加进来时，它下面的算
        Assert.IsTrue(Kept(Home + @"\.config\app\settings.json", Home + @"\.config"));
    }

    // mac scopes：没挂着的跳过、已在别的里面的不重复、盖住别的的换掉它们
    [TestMethod]
    public void ScopesSkipDisconnectedAndNested()
    {
        var drives = new[] { @"C:\", @"E:\" };
        CollectionAssert.AreEqual(new[] { @"E:\Work", Home + @"\Code", @"C:\Data" },
            FileScope.Scopes(new[] { @"E:\Work", @"G:\x", Home + @"\Code", @"C:\Data" }, drives, @"C:\"));
        CollectionAssert.AreEqual(new[] { @"E:\" }, FileScope.Scopes(new[] { @"E:\Work", @"E:\" }, drives, @"C:\"));
        CollectionAssert.AreEqual(new[] { @"C:\Users" }, FileScope.Scopes(new[] { Home, @"C:\Users", @"c:\users\" }, drives, @"C:\"));
        // 在别的里面、但那边平常不要它：扫大的那个进不去，得单独留着
        CollectionAssert.AreEqual(new[] { Home, Home + @"\AppData\Notes" },
            FileScope.Scopes(new[] { Home, Home + @"\AppData\Notes", Home + @"\Code" }, drives, @"C:\"));
        // 网络路径没有盘符：当它连着
        CollectionAssert.AreEqual(new[] { @"\\nas\share" }, FileScope.Scopes(new[] { @"\\nas\share\" }, drives, @"C:\"));
    }

    [TestMethod]
    public void NamesAndSpelling()
    {
        Assert.AreEqual(@"E:\", FileScope.Normalize("E:/"));
        Assert.AreEqual(@"E:\Work", FileScope.Normalize(@" E:\Work\ "));
        Assert.AreEqual(@"E:\", FileScope.Name(@"E:\"));
        Assert.AreEqual("Work", FileScope.Name(@"E:\Work"));
        Assert.IsTrue(FileScope.IsConnected(@"e:\Work", new[] { @"E:\" }));
        Assert.IsFalse(FileScope.IsConnected(@"G:\", new[] { @"E:\" }));
        Assert.IsTrue(FileScope.Contains(@"E:\", @"e:\a"));
        Assert.IsFalse(FileScope.Contains(@"E:\Work", @"E:\Workshop\a"));
        Assert.AreEqual(@"C:\a\b", FileScope.Root(@"C:\a\b\c.txt", new[] { @"C:\a", @"C:\a\b", @"C:\" }), "最深的那个；整块盘不算");
        Assert.IsNull(FileScope.Root(@"C:\a", new[] { @"C:\a" }), "它自己不算在里面");
    }

    // mac SettingsIndexTests.usersWordsFindTheRow（issue #107 里的说法）
    [TestMethod]
    public void SettingsSearchFindsTheUsersWords()
    {
        var pages = SettingsIndex.PageTitles.Keys.ToList();
        foreach (var word in new[] { "外接盘", "移动硬盘", "自定义目录" })
        {
            Assert.AreEqual("launcher.fileFolders", SettingsIndex.Matching(word, pages)[0].Id, word);
        }

        Assert.AreEqual("launcher.fileScope", SettingsIndex.Matching("搜索范围", pages)[0].Id);
        Assert.AreEqual("启动器 › 搜索范围", SettingsIndex.Location(SettingsIndex.Find("launcher.fileFolders")!));
    }
}
