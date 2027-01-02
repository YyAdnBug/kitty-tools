// MP4 / M4A 的目录（moov 盒子）写在文件末尾时，上传前把它挪到开头（PLAN-v76，mac VideoExport.movieHeaderComesLast / fastStarted）：
// 在末尾的话，网页要把整段下完才放得了。录屏、录音、压缩、修剪存出来的都是这样（系统写 MP4 时默认先写画面、最后写目录）。
// mac 拷一份临时文件再传；这里不拷：只把目录读进内存、改好里面的位置（stco / co64：每一块画面、声音在文件第几个字节，往后推目录那么长），
// 传的时候按「前面的 + 目录 + 画面声音 + 剩下的」拼着发（UploadSource），原文件不动、不占盘。
// 看不懂的一律不挪、照原样传：只是网页上要等下完才能放。
using System.Buffers.Binary;

namespace KittyTools.Core;

public static class Mp4FastStart
{
    /// <summary>目录最大读多少：一小时的录屏不到 2 MB，大得离谱的不挪。</summary>
    private const long MaxHeader = 64 << 20;

    /// <summary>目录里一层层往下找的盒子，位置表在最里面那层。</summary>
    private static readonly string[] Nest = { "trak", "mdia", "minf", "stbl" };

    /// <summary>挪好的样子：Header 插在 Insert 那里，原来的 Start 到 End 跳过去；总长不变。</summary>
    public sealed record Moved(byte[] Header, long Insert, long Start, long End);

    /// <summary>目录要不要挪、挪成什么样；已经在开头、不是 MP4、看不懂是 null。read：从第几个字节读满一块，给读到了几个字节。</summary>
    public static Moved? Plan(long length, Func<long, byte[], int> read)
    {
        // 先碰到画面声音（mdat）、后碰到目录才要挪
        var insert = -1L;
        var head = new byte[16];
        var offset = 0L;
        for (var count = 0; count < 64 && length - offset >= 8; count++)
        {
            var got = read(offset, head);
            if (got < 8)
            {
                return null;
            }

            long size = BinaryPrimitives.ReadUInt32BigEndian(head);
            var start = 8;
            if (size == 1)
            {
                // 长度写在后面 8 个字节里（大过 4 GB 的）
                size = got < 16 ? 0 : BinaryPrimitives.ReadInt64BigEndian(head.AsSpan(8));
                start = 16;
            }

            // 0 = 一直到文件末尾（后面不会再有目录）；比头还短、伸出文件外的是坏的
            if (size < start || size > length - offset)
            {
                return null;
            }

            if (Is(head, "mdat") && insert < 0)
            {
                insert = offset;
            }
            else if (Is(head, "moof"))
            {
                return null;
            }
            else if (Is(head, "moov"))
            {
                return insert < 0 || size > MaxHeader ? null : Move(offset, (int)size, start, insert, read);
            }

            offset += size;
        }

        return null;
    }

    private static Moved? Move(long start, int size, int head, long insert, Func<long, byte[], int> read)
    {
        var header = new byte[size];
        if (read(start, header) != size)
        {
            return null;
        }

        var tables = 0;
        // 一张位置表都没有（目录是压缩过的）：改不了就不挪
        return Shift(header.AsSpan(head), 0, insert, start, size, ref tables) && tables > 0
            ? new Moved(header, insert, start, start + size)
            : null;
    }

    /// <summary>往下找到每一条轨的位置表改掉；有一处看不懂就 false。</summary>
    private static bool Shift(Span<byte> body, int level, long from, long to, int by, ref int tables)
    {
        while (body.Length >= 8)
        {
            var size = BinaryPrimitives.ReadUInt32BigEndian(body);
            if (size < 8 || size > body.Length)
            {
                return false;
            }

            var box = body[..(int)size];
            if (level < Nest.Length)
            {
                if (Is(box, Nest[level]) && !Shift(box[8..], level + 1, from, to, by, ref tables))
                {
                    return false;
                }
            }
            else if (Is(box, "stco") || Is(box, "co64"))
            {
                if (!ShiftTable(box, from, to, by))
                {
                    return false;
                }

                tables++;
            }

            body = body[(int)size..];
        }

        return true;
    }

    /// <summary>位置表：4 字节版本和标志、4 字节几条、然后一条条的位置（stco 4 字节、co64 8 字节）。from 到 to 之间的往后推 by。</summary>
    private static bool ShiftTable(Span<byte> box, long from, long to, int by)
    {
        var wide = Is(box, "co64");
        var width = wide ? 8 : 4;
        if (box.Length < 16)
        {
            return false;
        }

        var count = BinaryPrimitives.ReadUInt32BigEndian(box[12..]);
        if (count > (box.Length - 16) / width)
        {
            return false;
        }

        for (var index = 0; index < count; index++)
        {
            var entry = box.Slice(16 + index * width, width);
            var at = wide ? BinaryPrimitives.ReadInt64BigEndian(entry) : BinaryPrimitives.ReadUInt32BigEndian(entry);
            if (at < from || at >= to)
            {
                continue;
            }

            at += by;
            if (wide)
            {
                BinaryPrimitives.WriteInt64BigEndian(entry, at);
            }
            else if (at <= uint.MaxValue)
            {
                BinaryPrimitives.WriteUInt32BigEndian(entry, (uint)at);
            }
            else
            {
                // 正好挨着 4 GB：4 个字节放不下了，不挪
                return false;
            }
        }

        return true;
    }

    /// <summary>这个盒子（开头 4 字节长度、4 字节名字）叫不叫 name。</summary>
    private static bool Is(ReadOnlySpan<byte> box, string name)
        => box[4] == name[0] && box[5] == name[1] && box[6] == name[2] && box[7] == name[3];
}
