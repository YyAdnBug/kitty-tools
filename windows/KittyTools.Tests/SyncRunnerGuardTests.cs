// PLAN-v71 §8 复查（同步那几条）：执行层「宁可停下来、宁可不删」的几道关，整轮地测（临时文件夹，不碰真的）。
// - 记着的库编号和标记对不上、文件夹被清空了：停，一个字节都不写（mac NoteSyncFolder.check 的 notTheFolder）；
// - 读文件夹的这一会儿换了文件夹、关了同步：这一轮作废；写之前文件夹没了：不替它建回来；
// - 共用的图：谁的 device.json 读不出来、有文件刚改过，这一轮一张不删（mac NoteSyncDisk.read 的 unsettled）；
// - 恢复的是开同步之前的备份（本机记的轮数是 0）也认得出库被退回去了；
// - 一类没写成不连累别的；别的电脑的那份读不出来，这一类先不合。
using KittyTools.Core.Notes;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SyncRunnerGuardTests
{
    private const long T0 = 1_760_000_000_123;
    private const long Day = 86_400_000;

    /// <summary>文件夹里每个文件的相对路径和内容：前后一样 = 一个字节都没动。</summary>
    private static string Dump(string folder)
        => string.Join("\n", Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(folder, path) + "|" + Convert.ToBase64String(File.ReadAllBytes(path))));

    private static string MarkerPath(string folder) => Path.Combine(folder, SyncFolderRules.MarkerFile);

    [TestMethod]
    public void ReplacedOrEmptiedFolderStops()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var clips = new MemoryClipSource();
        clips.Add("本机的一条");
        var node = new SyncNode("WIN-A", temp.Sub("a"), clips);
        long now = T0;
        Assert.AreEqual("idle", node.Round(folder, ref now).State);
        var mine = node.Device.Library;
        Assert.IsNotNull(mine);

        // 换成了别人的库（文件夹被换掉、两台各建了一个）：不合进去
        var other = MemoryClipSource.NewUid();
        File.WriteAllText(MarkerPath(folder), SyncFolderRules.Marker(other));
        clips.Add("又记了一条");
        var before = Dump(folder);
        var replaced = node.Round(folder, ref now);
        Assert.AreEqual("stopped", replaced.State);
        Assert.AreEqual(SyncRunner.ReplacedFolder, replaced.Message);
        Assert.AreEqual(SyncAttention.NotTheFolder, SyncAttention.Classify(replaced.Message));
        Assert.IsFalse(replaced.FolderOk, "连服务器时这一轮什么都不送");
        Assert.AreEqual(before, Dump(folder), "一个字节都不写");
        Assert.AreEqual(mine, node.Device.Library);

        // 被清空了：不自己新建一个库
        foreach (var entry in Directory.EnumerateDirectories(folder))
        {
            Directory.Delete(entry, recursive: true);
        }

        File.Delete(MarkerPath(folder));
        var emptied = node.Round(folder, ref now);
        Assert.AreEqual(SyncRunner.ReplacedFolder, emptied.Message);
        Assert.IsFalse(Directory.EnumerateFileSystemEntries(folder).Any());

        // 用户停止同步再重新选（Syncer 清掉记着的编号）：空的就新建，有标记的就用那个
        node.Device.SetLibrary(null);
        Assert.AreEqual("idle", node.Round(folder, ref now).State);
        Assert.AreNotEqual(mine, node.Device.Library);
        node.Device.SetLibrary(null);
        File.WriteAllText(MarkerPath(folder), SyncFolderRules.Marker(other));
        Assert.AreEqual("idle", node.Round(folder, ref now).State);
        Assert.AreEqual(other, node.Device.Library);
    }

    [TestMethod]
    public void UnreadableOrNewerMarkerIsNotAReplacedFolder()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var node = new SyncNode("WIN-A", temp.Sub("a"), new MemoryClipSource());
        long now = T0;
        node.Round(folder, ref now);
        var marker = File.ReadAllText(MarkerPath(folder));

        File.WriteAllText(MarkerPath(folder), marker[..(marker.Length / 2)]);
        Assert.AreEqual("同步文件夹还没下载完", node.Round(folder, ref now).Message, "写到一半的等它");
        File.WriteAllText(MarkerPath(folder), marker.Replace("\"format\":1", "\"format\":2"));
        Assert.AreEqual(SyncRunner.NewerFormat, node.Round(folder, ref now).Message);
        File.WriteAllText(MarkerPath(folder), marker);
        Assert.AreEqual("idle", node.Round(folder, ref now).State, "好了自己接着合");
    }

    [TestMethod]
    public void SwitchingFoldersWhileReadingDropsTheRound()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var clips = new MemoryClipSource();
        clips.Add("一条");
        var device = new MemoryDevice();
        var result = new SyncRunner(device, new ISyncSource[] { clips }, "WIN-A")
            .RunAsync(folder, new Dictionary<string, int>(), T0, current: () => false).GetAwaiter().GetResult();
        Assert.IsTrue(result.Unsettled);
        Assert.IsFalse(result.FolderOk);
        Assert.IsNull(device.Library, "不把旧文件夹的库编号记到新文件夹头上");
        Assert.AreEqual(0, Directory.EnumerateFileSystemEntries(folder).Count());
    }

    [TestMethod]
    public void VanishedFolderIsNotRecreated()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var clips = new MemoryClipSource();
        clips.Add("一条");
        var device = new MemoryDevice();
        SyncRoundResult Round(Func<bool>? current) => new SyncRunner(device, new ISyncSource[] { clips }, "WIN-A")
            .RunAsync(folder, new Dictionary<string, int>(), T0, current: current).GetAwaiter().GetResult();
        Assert.AreEqual("idle", Round(null).State);
        clips.Add("又一条");
        // 读完、写之前盘被拔了
        var result = Round(() =>
        {
            Directory.Delete(folder, recursive: true);
            return true;
        });
        Assert.AreEqual("stopped", result.State);
        Assert.AreEqual("文件夹不在了", result.Message);
        Assert.IsFalse(Directory.Exists(folder));
    }

    [TestMethod]
    public void OneFailedKindDoesNotHoldTheOthers()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var clips = new MemoryClipSource();
        var engines = new MemoryValueSource(EngineSync.Kind, _ => null);
        var node = new SyncNode("WIN-A", temp.Sub("a"), clips, engines);
        long now = T0;
        node.Round(folder, ref now);
        clips.Add("写不进去的");
        var written = MemoryClipSource.NewUid();
        engines.Map[written] = "{\"name\":\"x\"}";
        // 同名的地方摆一个文件夹：这一份写不成
        var clipsPath = Path.Combine(folder, SyncDisk.KindPath("WIN-A", ClipSync.Kind));
        File.Delete(clipsPath);
        Directory.CreateDirectory(Path.Combine(clipsPath, "x"));
        var devicePath = Path.Combine(folder, SyncDisk.DevicePath("WIN-A"));
        var device = File.ReadAllText(devicePath);
        var result = node.Round(folder, ref now);
        Assert.AreEqual("同步文件夹写不进去", result.Message);
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder, SyncDisk.KindPath("WIN-A", EngineSync.Kind))), written);
        Assert.AreEqual(device, File.ReadAllText(devicePath), "device.json 最后写：前面有没成的就不写");
    }

    [TestMethod]
    public void UnreadablePeerStopsThatKindOnly()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var peer = new SyncNode("MAC-B", temp.Sub("b"), new MemoryClipSource(), new MemoryValueSource(EngineSync.Kind, _ => null));
        peer.Source<MemoryClipSource>().Add("对面的");
        peer.Source<MemoryValueSource>().Map[MemoryClipSource.NewUid()] = "{\"name\":\"对面的引擎\"}";
        long now = T0;
        peer.Round(folder, ref now);
        var peerClips = Path.Combine(folder, SyncDisk.KindPath("MAC-B", ClipSync.Kind));
        var good = File.ReadAllText(peerClips);
        File.WriteAllText(peerClips, good[..(good.Length / 2)]);

        var node = new SyncNode("WIN-A", temp.Sub("a"), new MemoryClipSource(), new MemoryValueSource(EngineSync.Kind, _ => null));
        node.Source<MemoryClipSource>().Add("本机的");
        var result = node.Round(folder, ref now);
        Assert.AreEqual("stopped", result.State);
        Assert.AreEqual("「MAC-B」那份同步记录还读不出来（多半是还没下载完），读到了自己接着同步", result.Message);
        Assert.IsNull(node.Source<MemoryClipSource>().LedgerText, "这一类没合：没存账本");
        Assert.IsFalse(File.Exists(Path.Combine(folder, SyncDisk.KindPath("WIN-A", ClipSync.Kind))));
        Assert.AreEqual(1, node.Source<MemoryValueSource>().Map.Count, "别的几类照合");

        File.WriteAllText(peerClips, good);
        Assert.AreEqual("idle", node.Round(folder, ref now).State);
        Assert.AreEqual(2, node.Source<MemoryClipSource>().Rows.Count);
    }

    [TestMethod]
    public void BackupFromBeforeSyncIsARollback()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var node = new SyncNode("WIN-A", temp.Sub("a"), new MemoryClipSource());
        node.Source<MemoryClipSource>().Add("一条");
        var early = node.Save();
        long now = T0;
        node.Round(folder, ref now);
        Assert.IsTrue(node.Device.Epoch > 0);
        node.Load(early);
        Assert.AreEqual(0, node.Device.Epoch);
        Assert.IsTrue(node.Round(folder, ref now).Rotated);
        Assert.AreNotEqual("WIN-A", node.Device.Id);
    }

    [TestMethod]
    public void ListDevicesTellsNoneFromUnlistable()
    {
        using var temp = new TempFolder();
        var disk = new SyncDisk(temp.Sub("sync"));
        Assert.AreEqual(0, disk.ListDevices()!.Count, "还没有 devices/");
        File.WriteAllText(Path.Combine(disk.Root, SyncFolderRules.DevicesFolder), "x");
        Assert.IsNull(disk.ListDevices(), "有却列不出来");
        Assert.AreEqual(0, disk.DeviceIds().Count);
        Assert.IsNull(new SyncDisk(Path.Combine(temp.Path, "nope")).ListDevices(), "整个文件夹没了不算「没有别的电脑」");
    }

    /// <summary>共用的图：早就没人引用、满了期限，也要这一轮整个文件夹都读得清楚才删——删的是用户云盘里的文件。</summary>
    [TestMethod]
    public void SharedImagesAreOnlyDeletedWhenEverythingIsClear()
    {
        using var temp = new TempFolder();
        var folder = temp.Sub("sync");
        var images = temp.Sub("notes-images");
        var book = new NoteBook(() => "WIN-A");
        book.Create(T0, "一条");
        var orphan = new NoteImages.Image(Guid.NewGuid(), "png", null).FileName;
        var ledger = NoteSyncFolder.LedgerText(new Dictionary<string, long>(StringComparer.Ordinal) { [orphan] = T0 - 40 * Day });
        var part = new NoteSyncPart
        {
            Flush = () =>
            {
                book.Saved();
                return true;
            },
            Notes = () => book.All.ToList(),
            Erased = () => new Dictionary<string, NoteSync.Tombstone>(book.Erased, StringComparer.Ordinal),
            Editing = () => new HashSet<string>(StringComparer.Ordinal),
            SwitchDevice = (_, _, _) => throw new AssertFailedException("不该换编号"),
            Apply = (merges, tombstones) =>
            {
                book.ApplySync(merges, tombstones);
                return true;
            },
            ImagesDirectory = images,
            ReadLedger = () => ledger,
            WriteLedger = text => ledger = text,
            Zone = TimeZoneInfo.Utc,
        };
        var device = new MemoryDevice();
        SyncRoundResult Round(bool incomplete = false)
        {
            var result = new SyncRunner(device, Array.Empty<ISyncSource>(), "WIN-A", notes: part)
                .RunAsync(folder, new Dictionary<string, int>(), T0 + 100, incomplete).GetAwaiter().GetResult();
            Assert.AreNotEqual("stopped", result.State, result.Message);
            return result;
        }

        void Age()
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-1));
            }
        }

        var shared = Path.Combine(folder, NoteSyncFolder.ImagesName, orphan);
        Round();
        // 头一轮图还不在文件夹里，账上那一条被清掉了：重新记成早就没人引用
        ledger = NoteSyncFolder.LedgerText(new Dictionary<string, long>(StringComparer.Ordinal) { [orphan] = T0 - 40 * Day });
        Directory.CreateDirectory(Path.GetDirectoryName(shared)!);
        var other = Path.Combine(folder, SyncDisk.DevicePath("MAC-B"));
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        File.WriteAllText(other, SyncFolderRules.DeviceJson(3, "Mac"));
        File.WriteAllBytes(shared, new byte[] { 0x89, 0x50, 0x4E, 0x47 });

        // 刚写的（不到 2 秒）
        Assert.IsTrue(Round().Unsettled);
        Assert.IsTrue(File.Exists(shared), "有文件刚改过：不删");

        // 别的电脑的 device.json 读不出来
        File.WriteAllText(other, "{");
        Age();
        Assert.IsTrue(Round().Unsettled);
        Assert.IsTrue(File.Exists(shared), "认不清那台：不删");

        // 时间比现在还晚（那台的钟快）
        File.WriteAllText(other, SyncFolderRules.DeviceJson(3, "Mac"));
        Age();
        File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddHours(5));
        Round();
        Assert.IsTrue(File.Exists(shared), "写着以后的时刻：不删");

        // 连服务器时这一轮没拿全
        Age();
        Round(incomplete: true);
        Assert.IsTrue(File.Exists(shared), "没拿全：不删");

        // 都读清楚了才删
        Age();
        Round();
        Assert.IsFalse(File.Exists(shared));
    }
}
