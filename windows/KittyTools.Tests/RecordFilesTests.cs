// 录像、录音的文件名和「进行中」那一列（PLAN-v66 第二轮，复查 1、3、4）：认错一次就是一段录像找不回来。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class RecordFilesTests
{
    [TestMethod]
    public void 临时文件认得出_正式的名字不当成临时的()
    {
        var temporary = @"D:\录像\" + RecordFiles.TemporaryName(Guid.NewGuid());
        Assert.IsTrue(RecordFiles.IsTemporary(temporary));
        Assert.IsFalse(RecordFiles.IsTemporary(@"D:\录像\录屏 2026-12-31 10.00.00.mp4"));
        Assert.IsFalse(RecordFiles.IsTemporary(@"D:\.录像\录屏.tmp.mp4"));
        // 转存到一半的不是临时文件（不能拿它当源），名字跟着临时文件走
        var staging = RecordFiles.Staging(temporary);
        Assert.IsFalse(RecordFiles.IsTemporary(staging));
        Assert.AreEqual(temporary[..^".tmp.mp4".Length] + ".remux.mp4", staging);
    }

    [TestMethod]
    public void 重名的接着编号()
    {
        var taken = new HashSet<string> { "/a/录屏.mp4", "/a/录屏 (2).mp4" };
        Assert.AreEqual("/a/录屏 (3).mp4", RecordFiles.Unique("/a/录屏.mp4", taken.Contains));
        Assert.AreEqual("/a/录音.m4a", RecordFiles.Unique("/a/录音.m4a", taken.Contains));
    }

    [TestMethod]
    public void 上次没存完的_文件夹不在就记着_文件没了才划掉()
    {
        var temporary = "/a/" + RecordFiles.TemporaryName(Guid.NewGuid());
        Assert.AreEqual(RecordLeftover.Settle, RecordFiles.Next(temporary, fileExists: true, folderExists: true));
        Assert.AreEqual(RecordLeftover.Adopt, RecordFiles.Next("/a/录屏.mp4", fileExists: true, folderExists: true));
        Assert.AreEqual(RecordLeftover.Wait, RecordFiles.Next(temporary, fileExists: false, folderExists: false));
        Assert.AreEqual(RecordLeftover.Drop, RecordFiles.Next(temporary, fileExists: false, folderExists: true));
    }

    [TestMethod]
    public void 进行中是一列_再录一段不盖掉没存成的()
    {
        var pending = RecordFiles.Add(RecordFiles.Add(null, "/a/1"), "/a/2");
        CollectionAssert.AreEqual(new[] { "/a/1", "/a/2" }, pending);
        CollectionAssert.AreEqual(new[] { "/a/2", "/A/1" }, RecordFiles.Add(pending, "/A/1"));
        CollectionAssert.AreEqual(new[] { "/a/2" }, RecordFiles.Remove(pending, "/a/1"));
        Assert.IsEmpty(RecordFiles.Remove(null, "/a/1"));

        for (var index = 0; index < RecordFiles.MaxPending + 3; index++)
        {
            pending = RecordFiles.Add(pending, $"/b/{index}");
        }

        Assert.HasCount(RecordFiles.MaxPending, pending);
        Assert.AreEqual($"/b/{RecordFiles.MaxPending + 2}", pending[^1]);
    }
}
