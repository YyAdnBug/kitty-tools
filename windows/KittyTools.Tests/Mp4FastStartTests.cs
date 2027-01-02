// 上传前把 MP4 的目录挪到开头（Core/Mp4FastStart，PLAN-v76；照 mac VideoExportTests.fastStartMovesHeaderToFront）：拿手拼的小 MP4 验——
// 目录到了开头、总长不变、两种位置表指着的还是原来那几块、原文件不动；已经在开头的、坏的、不是录制文件的不挪。
using System.Buffers.Binary;
using System.Text;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class Mp4FastStartTests
{
    private static byte[] Box(string type, params byte[][] parts)
    {
        var body = parts.SelectMany(part => part).ToArray();
        var box = new byte[8 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(box, box.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(box, 4);
        body.CopyTo(box, 8);
        return box;
    }

    /// <summary>一条轨：只有位置表那一路盒子，前面垫一个别的盒子。</summary>
    private static byte[] Track(bool wide, params long[] offsets)
    {
        var table = new byte[8 + offsets.Length * (wide ? 8 : 4)];
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(4), offsets.Length);
        for (var index = 0; index < offsets.Length; index++)
        {
            if (wide)
            {
                BinaryPrimitives.WriteInt64BigEndian(table.AsSpan(8 + index * 8), offsets[index]);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(table.AsSpan(8 + index * 4), (uint)offsets[index]);
            }
        }

        var tables = Box("stbl", Box("stsd", new byte[20]), Box(wide ? "co64" : "stco", table));
        return Box("trak", Box("tkhd", new byte[12]), Box("mdia", Box("minf", tables)));
    }

    /// <summary>ftyp + mdat（1000 个字节）+ moov + free：画面从第 24 个字节起，两条轨各指着两块。</summary>
    private static byte[] Movie()
    {
        var media = new byte[1000];
        for (var index = 0; index < media.Length; index++)
        {
            media[index] = (byte)(index % 251);
        }

        var start = Box("ftyp", new byte[8]);
        var movie = Box("moov", Box("mvhd", new byte[30]), Track(false, 24, 424), Track(true, 224, 824));
        return start.Concat(Box("mdat", media)).Concat(movie).Concat(Box("free", new byte[5])).ToArray();
    }

    private static Mp4FastStart.Moved? Plan(byte[] file)
        => Mp4FastStart.Plan(file.Length, (offset, buffer) =>
        {
            var count = (int)Math.Min(buffer.Length, Math.Max(0, file.Length - offset));
            Array.Copy(file, offset, buffer, 0, count);
            return count;
        });

    private static async Task<byte[]> ReadAsync(string path)
    {
        using var source = UploadSource.Open(path);
        using var all = new MemoryStream();
        await source.ReadAsync((block, _) => all.WriteAsync(block), CancellationToken.None);
        Assert.AreEqual(source.Length, all.Length);
        return all.ToArray();
    }

    [TestMethod]
    public async Task HeaderMovesToFront()
    {
        var root = Path.Combine(Path.GetTempPath(), "kitty-fast-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var before = Movie();
            var path = Path.Combine(root, "录屏 合成.mp4");
            await File.WriteAllBytesAsync(path, before);
            var after = await ReadAsync(path);
            Assert.AreEqual(before.Length, after.Length);
            Assert.AreEqual("moov", Encoding.ASCII.GetString(after, 16 + 4, 4), "目录紧跟在 ftyp 后面");
            var length = BinaryPrimitives.ReadInt32BigEndian(after.AsSpan(16));
            Assert.AreEqual("mdat", Encoding.ASCII.GetString(after, 16 + length + 4, 4));
            Assert.AreEqual("free", Encoding.ASCII.GetString(after, after.Length - 9, 4), "目录后面的照样跟着");

            // 两张位置表：往后推了目录那么长，指着的还是原来那几个字节
            var text = Encoding.Latin1.GetString(after);
            var narrow = text.IndexOf("stco", StringComparison.Ordinal) + 12;
            var wide = text.IndexOf("co64", StringComparison.Ordinal) + 12;
            CollectionAssert.AreEqual(
                new long[] { 24 + length, 424 + length, 224 + length, 824 + length },
                new[]
                {
                    BinaryPrimitives.ReadUInt32BigEndian(after.AsSpan(narrow)), BinaryPrimitives.ReadUInt32BigEndian(after.AsSpan(narrow + 4)),
                    BinaryPrimitives.ReadInt64BigEndian(after.AsSpan(wide)), BinaryPrimitives.ReadInt64BigEndian(after.AsSpan(wide + 8)),
                });
            Assert.AreEqual(before[424], after[424 + length]);
            CollectionAssert.AreEqual(before, await File.ReadAllBytesAsync(path), "原文件不动");

            // 已经在开头的不再挪；别的扩展名不看
            Assert.IsNull(Plan(after));
            var gif = Path.Combine(root, "a.gif");
            await File.WriteAllBytesAsync(gif, before);
            CollectionAssert.AreEqual(before, await ReadAsync(gif));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>坏文件、看不懂的目录：不挪，也不会一直转、不抛错。</summary>
    [TestMethod]
    public void BrokenFilesAreLeftAlone()
    {
        Assert.IsNotNull(Plan(Movie()));
        Assert.IsNull(Plan(new byte[4096]));
        Assert.IsNull(Plan(Array.Empty<byte>()));
        Assert.IsNull(Plan(Movie()[..1100]), "目录只有半截");
        Assert.IsNull(Plan(Box("mdat", new byte[64]).Concat(Box("moov", Box("cmov", new byte[64]))).ToArray()), "目录压缩过，没有位置表");
        // 位置表写的条数比盒子大
        var broken = Movie();
        var table = Encoding.Latin1.GetString(broken).IndexOf("stco", StringComparison.Ordinal);
        broken[table + 8] = 0xFF;
        Assert.IsNull(Plan(broken));
        // 分段写的（录到一半停电的那种）目录本来就在前面
        Assert.IsNull(Plan(Box("mdat", new byte[8]).Concat(Box("moof", new byte[8])).Concat(Movie()[1024..]).ToArray()));
    }
}
