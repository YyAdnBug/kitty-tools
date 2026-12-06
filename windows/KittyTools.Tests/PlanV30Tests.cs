// PLAN-v30 小项补齐的纯函数：回收站删除记录（§2）、读屏念选中的那一句（§3，期望值照 mac 的规则）。审查方在 Mac 上写的，没跑过。
using System.Buffers.Binary;
using System.Text;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV30Tests
{
    private static readonly DateTime Deleted = new(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>照 Windows 10 起的写法编一条 $I（版本 2）。</summary>
    private static byte[] Version2(string path, DateTime deletedUtc, long size = 1234)
    {
        var text = Encoding.Unicode.GetBytes(path + "\0");
        var data = new byte[28 + text.Length];
        BinaryPrimitives.WriteInt64LittleEndian(data, 2);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(8), size);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(16), deletedUtc.ToFileTimeUtc());
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(24), path.Length + 1);
        text.CopyTo(data, 28);
        return data;
    }

    /// <summary>Vista–8.1 的写法（版本 1：路径固定 260 个字符）。</summary>
    private static byte[] Version1(string path, DateTime deletedUtc)
    {
        var data = new byte[24 + 520];
        BinaryPrimitives.WriteInt64LittleEndian(data, 1);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(16), deletedUtc.ToFileTimeUtc());
        Encoding.Unicode.GetBytes(path).CopyTo(data, 24);
        return data;
    }

    [TestMethod]
    public void Recycle_ParsesBothVersions()
    {
        var entry = RecycleRecord.Parse(Version2(@"C:\Users\me\Desktop\报告 1.docx", Deleted));
        Assert.IsNotNull(entry);
        Assert.AreEqual(@"C:\Users\me\Desktop\报告 1.docx", entry.OriginalPath);
        Assert.AreEqual(Deleted, entry.DeletedUtc);

        var old = RecycleRecord.Parse(Version1(@"D:\照片\旧文件夹", Deleted));
        Assert.IsNotNull(old);
        Assert.AreEqual(@"D:\照片\旧文件夹", old.OriginalPath, "260 个字符补齐的 0 去掉");
    }

    [TestMethod]
    public void Recycle_RejectsBrokenRecords()
    {
        Assert.IsNull(RecycleRecord.Parse(Array.Empty<byte>()));
        Assert.IsNull(RecycleRecord.Parse(new byte[27]));
        var unknown = Version2(@"C:\a.txt", Deleted);
        BinaryPrimitives.WriteInt64LittleEndian(unknown, 3);
        Assert.IsNull(RecycleRecord.Parse(unknown), "认不出的版本");
        var cut = Version2(@"C:\a.txt", Deleted);
        Assert.IsNull(RecycleRecord.Parse(cut.AsSpan(0, cut.Length - 4)), "路径长度比文件还长");
        var huge = Version2(@"C:\a.txt", Deleted);
        BinaryPrimitives.WriteInt32LittleEndian(huge.AsSpan(24), int.MaxValue);
        Assert.IsNull(RecycleRecord.Parse(huge), "长度溢出不读");
        var noTime = Version2(@"C:\a.txt", Deleted);
        BinaryPrimitives.WriteInt64LittleEndian(noTime.AsSpan(16), -5);
        Assert.IsNull(RecycleRecord.Parse(noTime), "删除时刻读坏了");
        Assert.IsNull(RecycleRecord.Parse(Version2(string.Empty, Deleted)), "空路径");
    }

    [TestMethod]
    public void Recycle_PicksThisDeletion()
    {
        var since = Deleted.AddSeconds(-2);
        var records = new List<(string, RecycleRecord.Entry)>
        {
            // 同一个路径上个月删过一次：旧的不算
            ("$IAB12CD.txt", new RecycleRecord.Entry(@"C:\work\a.txt", Deleted.AddDays(-30))),
            ("$IZZ99XX.txt", new RecycleRecord.Entry(@"C:\work\b.txt", Deleted)),
            ("$IQW34ER.txt", new RecycleRecord.Entry(@"C:\WORK\A.TXT", Deleted.AddSeconds(1))),
            // 不是 $I 开头的（$R 自己）不认
            ("$RQW34ER.txt", new RecycleRecord.Entry(@"C:\work\a.txt", Deleted.AddSeconds(5))),
        };
        Assert.AreEqual("$IQW34ER.txt", RecycleRecord.Pick(records, @"C:\work\a.txt", since), "大小写不分，取这次的");
        Assert.AreEqual("$IZZ99XX.txt", RecycleRecord.Pick(records, @"C:\work\b.txt\", since), "末尾的 \\ 不算");
        Assert.IsNull(RecycleRecord.Pick(records, @"C:\work\c.txt", since));
        Assert.IsNull(RecycleRecord.Pick(records.Take(1), @"C:\work\a.txt", since), "只有以前删的那条");

        Assert.AreEqual("$RQW34ER.txt", RecycleRecord.DataName("$IQW34ER.txt"));
        Assert.AreEqual("$R0A1B2C", RecycleRecord.DataName("$I0A1B2C"), "文件夹没有扩展名");
        Assert.IsNull(RecycleRecord.DataName("desktop.ini"));
    }

    [TestMethod]
    public void Announce_TitleAndKind()
    {
        Assert.AreEqual("记事本，应用", SelectionAnnouncement.Text("记事本", "应用"));
        Assert.AreEqual("图片 1920×1080", SelectionAnnouncement.Text("图片 1920×1080", null), "图片不再说一遍种类");
        Assert.AreEqual("文本", SelectionAnnouncement.Text("  ", "文本"), "空标题只念种类");
        Assert.AreEqual(string.Empty, SelectionAnnouncement.Text(string.Empty, " "));
        var longTitle = new string('字', 150);
        Assert.AreEqual(new string('字', 100) + "，文本", SelectionAnnouncement.Text(longTitle, "文本"), "标题只念前 100 个字");
        var emoji = string.Concat(Enumerable.Repeat("👍", 120));
        Assert.AreEqual(string.Concat(Enumerable.Repeat("👍", 100)), SelectionAnnouncement.Text(emoji, null), "表情不劈开");
    }

    [TestMethod]
    public void Announce_ExcerptAndMenu()
    {
        Assert.AreEqual("你好", SelectionAnnouncement.Excerpt("  你好 \n"));
        Assert.AreEqual("第一行…", SelectionAnnouncement.Excerpt("第一行\r\n第二行"));
        Assert.AreEqual(new string('a', 24) + "…", SelectionAnnouncement.Excerpt(new string('a', 30)));
        Assert.AreEqual(new string('a', 24), SelectionAnnouncement.Excerpt(new string('a', 24)), "正好 24 个不加省略号");

        Assert.IsNull(SelectionAnnouncement.MenuDetail(null, false, false));
        Assert.AreEqual("子菜单", SelectionAnnouncement.MenuDetail(null, true, true), "子列表优先");
        Assert.AreEqual("#FF8800，已选中", SelectionAnnouncement.MenuDetail("#FF8800", false, true));
        Assert.AreEqual("Ctrl 点", SelectionAnnouncement.MenuDetail("Ctrl 点", false, false));
    }

    [TestMethod]
    public void Recycle_CanRecycleKeepsSystemFolders()
    {
        var keep = new[] { @"C:\Users\me", @"C:\Users\me\Desktop", @"C:\Users\me\OneDrive\文档", @"C:\Users\me\AppData\Roaming" };
        var system = new[] { @"C:\Windows", @"C:\Program Files", @"C:\ProgramData", string.Empty };
        Assert.IsTrue(RecycleRecord.CanRecycle(@"C:\Users\me\Desktop\报告.docx", keep, system), "桌面上的文件照常给");
        Assert.IsTrue(RecycleRecord.CanRecycle(@"D:\照片\2026", keep, system), "D 盘照常给（mac 只在主文件夹里给，这条不学）");
        Assert.IsTrue(RecycleRecord.CanRecycle(@"C:\Users\me\AppData\Roaming\SomeApp\cache", keep, system), "AppData 再往下一层的给");
        Assert.IsFalse(RecycleRecord.CanRecycle(@"c:\users\ME\desktop\", keep, system), "桌面本身（大小写、末尾的 \\ 不算）");
        Assert.IsFalse(RecycleRecord.CanRecycle(@"C:\Users\me", keep, system), "用户文件夹本身");
        Assert.IsFalse(RecycleRecord.CanRecycle(@"C:\Users\me\OneDrive\文档", keep, system), "挪到 OneDrive 里的文档本身");
        Assert.IsFalse(RecycleRecord.CanRecycle(@"C:\Program Files\App\app.exe", keep, system), "Program Files 里面的");
        Assert.IsFalse(RecycleRecord.CanRecycle(@"C:\Windows", keep, system));
        Assert.IsTrue(RecycleRecord.CanRecycle(@"C:\Windows.old2\a.txt", keep, system), "名字开头一样的别的文件夹不算在里面");
        Assert.IsFalse(RecycleRecord.CanRecycle(@"D:\", keep, system), "盘根");
        Assert.IsFalse(RecycleRecord.CanRecycle("  ", keep, system));
    }

    [TestMethod]
    public void Recycle_PutBackProblems()
    {
        Assert.IsNull(RecycleRecord.PutBackProblem(originalTaken: false, stillInBin: true, parentExists: true));
        Assert.AreEqual("原处已经有同名的了，没有覆盖", RecycleRecord.PutBackProblem(true, true, true));
        Assert.AreEqual("回收站里已经没有它了", RecycleRecord.PutBackProblem(false, false, true));
        Assert.AreEqual("原来的文件夹不在了", RecycleRecord.PutBackProblem(false, true, false));
    }
}
