// 顶部胶囊的文件暂存（REVIEW R321；期望值照 mac IslandShelfTests，坐标从 y 向上换成 y 向下、路径换成 Windows 的写法）：
// 放进来的先后、去重、上限，认文件的路径，临时目录里的不收，在不在怎么算，「附近」在哪，放下说哪种效果，拖出去留不留，什么时候让它顶上来。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class IslandShelfTests
{
    private static void Same(string[] expected, List<string> actual) => CollectionAssert.AreEqual(expected, actual);

    /// <summary>新的一批排最前、照拖进来的先后；已经在架子上的挪到最前、只留一份；超过上限挤掉最旧的。</summary>
    [TestMethod]
    public void AddingKeepsNewestFirstWithoutDuplicates()
    {
        Same(new[] { "c", "d", "a", "b" }, IslandShelf.Adding(new[] { "c", "d" }, new[] { "a", "b" }));
        Same(new[] { "b", "e", "a", "c" }, IslandShelf.Adding(new[] { "b", "e" }, new[] { "a", "b", "c" }));
        Same(new[] { "x" }, IslandShelf.Adding(new[] { "x", "x" }, Array.Empty<string>()));
        Same(new[] { "n", "a", "b" }, IslandShelf.Adding(new[] { "n" }, new[] { "a", "b", "c" }, 3));
        Same(new[] { "a" }, IslandShelf.Adding(Array.Empty<string>(), new[] { "a" }));
        // Windows 的路径不分大小写
        Same(new[] { @"c:\A.txt" }, IslandShelf.Adding(new[] { @"c:\A.txt" }, new[] { @"C:\a.TXT" }));
        var many = Enumerable.Range(0, IslandShelf.Limit + 5).Select(i => $"{i}").ToArray();
        Same(many[..IslandShelf.Limit], IslandShelf.Adding(many, Array.Empty<string>()));
    }

    /// <summary>撤销清空：清掉的放回去，清空之后新放进来的照旧排在前面、不重复。</summary>
    [TestMethod]
    public void RestoreAfterClear()
        => Same(new[] { "c", "a", "b" }, IslandShelf.Adding(new[] { "c", "a" }, new[] { "a", "b" }));

    /// <summary>去掉 . 和 ..、不带末尾的分隔符（文件夹带不带都是同一个），盘根照旧；别的程序给的怪路径不收。</summary>
    [TestMethod]
    public void KeyNormalizesPaths()
    {
        Assert.AreEqual(@"C:\Users\me\a.pdf", IslandShelf.Key(@"C:\Users\me\a.pdf"));
        Assert.AreEqual(@"C:\Users\me\Folder", IslandShelf.Key(@"C:\Users\me\Folder\"));
        Assert.AreEqual(@"C:\Users\me\a b.txt", IslandShelf.Key(@"C:\Users\me\x\..\a b.txt"));
        Assert.AreEqual(@"C:\", IslandShelf.Key(@"C:\"));
        Assert.AreEqual(@"\\server\share\a.pdf", IslandShelf.Key(@"\\server\share\a.pdf"));
        Assert.IsNull(IslandShelf.Key(@"a.pdf"));
        Assert.IsNull(IslandShelf.Key(@"C:a.pdf"));
        Assert.IsNull(IslandShelf.Key(""));
        Assert.IsNull(IslandShelf.Key(null));
        Assert.IsNull(IslandShelf.Key("C:\\a\0b"));
    }

    /// <summary>临时目录里的（一次性副本）不收；名字只是开头一样的不算。</summary>
    [TestMethod]
    public void TemporaryCopiesAreRefused()
    {
        const string temporary = @"C:\Users\me\AppData\Local\Temp";
        Assert.IsTrue(IslandShelf.IsTemporary(@"C:\Users\me\AppData\Local\Temp\kitty-shots\a.png", temporary));
        Assert.IsTrue(IslandShelf.IsTemporary(@"c:\users\ME\appdata\local\temp\a.png", temporary + @"\"));
        Assert.IsFalse(IslandShelf.IsTemporary(@"C:\Users\me\AppData\Local\Temporary\a.png", temporary));
        Assert.IsFalse(IslandShelf.IsTemporary(@"C:\Users\me\Desktop\a.png", temporary));
    }

    /// <summary>靠近顶边正中：那一块本身、两边各 32 以内、下面 24 以内算；再远、或者别的屏上不算。</summary>
    [TestMethod]
    public void NearTheTopEdge()
    {
        var near = IslandShelf.Near(new PixelRect(650, 0, 212, 37), 1);
        Assert.IsTrue(IslandShelf.Contains(near, 756, 22));
        Assert.IsTrue(IslandShelf.Contains(near, 620, 22));
        Assert.IsTrue(IslandShelf.Contains(near, 890, 57));
        Assert.IsFalse(IslandShelf.Contains(near, 610, 22));
        Assert.IsFalse(IslandShelf.Contains(near, 756, 67));
        Assert.IsFalse(IslandShelf.Contains(near, 756, -1018));
    }

    [TestMethod]
    public void ZoneSitsAtTheTopOfTheWorkArea()
    {
        Assert.AreEqual(new PixelRect(860, 0, 200, 25), IslandShelf.Zone(new WorkArea(0, 0, 1920, 1040), 1));
        // 150% 的副屏：按它自己的缩放和位置
        Assert.AreEqual(new PixelRect(3050, 100, 300, 38), IslandShelf.Zone(new WorkArea(1920, 100, 4480, 1500), 1.5));
    }

    /// <summary>拖出去之后：没放成、按住 Ctrl / Alt 放下留着；挪走、放进别的程序拿掉。</summary>
    [TestMethod]
    public void KeepsAfterDragOnlyWhenHeldOrRefused()
    {
        Assert.IsTrue(IslandShelf.Keeps(ShelfDrop.None, held: false));
        Assert.IsTrue(IslandShelf.Keeps(ShelfDrop.Copy, held: true));
        Assert.IsFalse(IslandShelf.Keeps(ShelfDrop.Copy, held: false));
        Assert.IsFalse(IslandShelf.Keeps(ShelfDrop.Move, held: false));
        Assert.IsFalse(IslandShelf.Keeps(ShelfDrop.Link, held: false));
    }

    /// <summary>接拖进来的文件：只记位置，先说快捷方式，再退到复制；只肯移动的不收（收了资源管理器会删原件）。</summary>
    [TestMethod]
    public void DropEffectNeverMoves()
    {
        Assert.AreEqual(ShelfDrop.Link, IslandShelf.Effect(ShelfDrop.Copy | ShelfDrop.Move | ShelfDrop.Link));
        Assert.AreEqual(ShelfDrop.Link, IslandShelf.Effect(ShelfDrop.Copy | ShelfDrop.Link));
        Assert.AreEqual(ShelfDrop.Copy, IslandShelf.Effect(ShelfDrop.Copy | ShelfDrop.Move));
        Assert.AreEqual(ShelfDrop.None, IslandShelf.Effect(ShelfDrop.Move));
        Assert.AreEqual(ShelfDrop.None, IslandShelf.Effect(ShelfDrop.None));
    }

    /// <summary>让不让那一格顶上来：框选、全屏藏着时不；那一排开着就接；带按钮的提示、挂着的提醒、活动的卡片不顶；露在别的屏上时不。</summary>
    [TestMethod]
    public void WhenTheShelfMayTakeOver()
    {
        static bool Takes(bool suppressed = false, bool shelf = false, bool actions = false, bool pinned = false, bool card = false, bool elsewhere = false)
            => IslandShelf.Takes(suppressed, shelf, actions, pinned, card, elsewhere);

        Assert.IsTrue(Takes());
        Assert.IsFalse(Takes(suppressed: true));
        Assert.IsFalse(Takes(suppressed: true, shelf: true));
        Assert.IsTrue(Takes(shelf: true));
        Assert.IsFalse(Takes(actions: true));
        Assert.IsFalse(Takes(pinned: true));
        Assert.IsFalse(Takes(card: true));
        Assert.IsFalse(Takes(elsewhere: true));
        Assert.IsFalse(Takes(shelf: true, elsewhere: true));
    }

    /// <summary>只有「明说没有、盘又在」才算没了；盘没接上、网络断了留着；没权限看的当在。</summary>
    [TestMethod]
    public void OnlyMissingFilesOnMountedDrivesAreGone()
    {
        Assert.AreEqual(ShelfPresence.Gone, IslandShelf.Judge(new FileNotFoundException(), rootExists: true));
        Assert.AreEqual(ShelfPresence.Gone, IslandShelf.Judge(new DirectoryNotFoundException(), rootExists: true));
        Assert.AreEqual(ShelfPresence.Away, IslandShelf.Judge(new DirectoryNotFoundException(), rootExists: false));
        Assert.AreEqual(ShelfPresence.Away, IslandShelf.Judge(new IOException(), rootExists: true));
        Assert.AreEqual(ShelfPresence.Here, IslandShelf.Judge(new UnauthorizedAccessException(), rootExists: false));
    }

    /// <summary>真的文件系统：临时目录里建一个、删掉它；文件夹也认；没有的盘符是没接上。</summary>
    [TestMethod]
    public void ChecksRealFiles()
    {
        var folder = Directory.CreateTempSubdirectory("kitty-shelf-");
        try
        {
            var file = Path.Combine(folder.FullName, "a.txt");
            File.WriteAllText(file, string.Empty);
            Assert.AreEqual(ShelfPresence.Here, IslandShelf.Check(file));
            Assert.AreEqual(ShelfPresence.Here, IslandShelf.Check(folder.FullName));
            File.Delete(file);
            Assert.AreEqual(ShelfPresence.Gone, IslandShelf.Check(file));
            Assert.AreEqual(ShelfPresence.Gone, IslandShelf.Check(Path.Combine(folder.FullName, "没有的文件夹", "a.txt")));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        var used = DriveInfo.GetDrives().Select(drive => char.ToUpperInvariant(drive.Name[0])).ToHashSet();
        var free = Enumerable.Range('D', 23).Select(letter => (char)letter).FirstOrDefault(letter => !used.Contains(letter));
        if (free != default)
        {
            Assert.AreEqual(ShelfPresence.Away, IslandShelf.Check($@"{free}:\a.txt"));
        }
    }
}
