// 回收站的删除记录（PLAN-v30 §2，照 mac 0.10.1 第五轮体检 U5①「移到废纸篓后刘海上能撤销」，mac LauncherModel+QuickLook.swift putBack）：
// Windows 把东西移到回收站时，在那块盘的 $Recycle.Bin\<用户 SID>\ 下写一对：$R<六位>.<扩展名> 是东西本身（文件夹也是），
// $I<同样的六位>.<扩展名> 是删除记录（原来的完整路径、删除时刻）。「撤销」= 找到这次删的那条记录，把 $R 挪回原处、删掉 $I
// （回收站里「还原」做的也是这件事）。这里只管解析记录、挑这次的那一条（纯函数配单测），读写盘在 App 的 LauncherOpeners。
// $I 的格式（取证资料里公开的，微软没写进文档）：
// - 版本 1（Vista–8.1）：0 版本号 1（int64）｜8 大小（int64）｜16 删除时刻（FILETIME，UTC）｜24 路径，260 个 UTF-16、0 结尾补齐；
// - 版本 2（Windows 10 起）：0 版本号 2｜8 大小｜16 删除时刻｜24 路径长度（字符数，含结尾的 0，int32）｜28 路径 UTF-16。
// ponytail: 认不出的版本、读不出的记录当没找到——不给「撤销」，东西照样在回收站里能手动还原；微软改了格式再加一支。
using System.Buffers.Binary;
using System.Text;

namespace KittyTools.Core;

public static class RecycleRecord
{
    /// <summary>一条删除记录：原来的完整路径、删除时刻（UTC）。</summary>
    public sealed record Entry(string OriginalPath, DateTime DeletedUtc);

    /// <summary>路径最多多少个字符（Windows 长路径的上限；再长的当读坏了）。</summary>
    private const int MaxPathChars = 32767;

    /// <summary>解析一个 $I 文件的内容；格式不对、版本认不出给 null。</summary>
    public static Entry? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 28)
        {
            return null;
        }

        var version = BinaryPrimitives.ReadInt64LittleEndian(data);
        var fileTime = BinaryPrimitives.ReadInt64LittleEndian(data[16..]);
        if (fileTime <= 0 || fileTime > DateTime.MaxValue.ToFileTimeUtc())
        {
            return null;
        }

        ReadOnlySpan<byte> raw;
        switch (version)
        {
            case 1:
                if (data.Length < 24 + 520)
                {
                    return null;
                }

                raw = data.Slice(24, 520);
                break;
            case 2:
                var length = BinaryPrimitives.ReadInt32LittleEndian(data[24..]);
                if (length <= 0 || length > MaxPathChars + 1 || data.Length < 28 + (long)length * 2)
                {
                    return null;
                }

                raw = data.Slice(28, length * 2);
                break;
            default:
                return null;
        }

        var path = Encoding.Unicode.GetString(raw);
        var end = path.IndexOf('\0');
        if (end >= 0)
        {
            path = path[..end];
        }

        return path.Length == 0 ? null : new Entry(path, DateTime.FromFileTimeUtc(fileTime));
    }

    /// <summary>$I 记录对应的 $R（东西本身）叫什么；不是 $I 开头的给 null。</summary>
    public static string? DataName(string infoName)
        => infoName.StartsWith("$I", StringComparison.OrdinalIgnoreCase) && infoName.Length > 2 ? "$R" + infoName[2..] : null;

    /// <summary>
    /// 这次删的是哪一条（给记录文件的名字）：原路径一样（不分大小写，末尾的 \ 不算）、删除时刻不早于 sinceUtc 的里面最新的那条；
    /// 同一个路径以前删过几次的旧记录不算。没有给 null。
    /// </summary>
    public static string? Pick(IEnumerable<(string Name, Entry Entry)> records, string originalPath, DateTime sinceUtc)
    {
        var wanted = originalPath.TrimEnd('\\');
        string? best = null;
        var bestTime = DateTime.MinValue;
        foreach (var (name, entry) in records)
        {
            if (entry.DeletedUtc >= sinceUtc && entry.DeletedUtc >= bestTime &&
                string.Equals(entry.OriginalPath.TrimEnd('\\'), wanted, StringComparison.OrdinalIgnoreCase) && DataName(name) is not null)
            {
                best = name;
                bestTime = entry.DeletedUtc;
            }
        }

        return best;
    }

    /// <summary>
    /// 启动器给不给「移到回收站」（PLAN-v30 §3，照 mac 0.10.1 canTrash 的意思换成 Windows 的）：盘根、系统的几棵树（systemTrees：Windows、
    /// Program Files、ProgramData）里面的、用户文件夹和它的系统文件夹本身（keep：用户文件夹、桌面、文档、下载、图片、音乐、视频、AppData 和它下面那三个）不给。
    /// mac 只在主文件夹里给；Windows 的人常把东西放在 D 盘，这条不学。按输入的路径比（不分大小写、末尾的 \ 不算），不解开链接（ponytail，同 mac）。
    /// </summary>
    public static bool CanRecycle(string path, IEnumerable<string> keep, IEnumerable<string> systemTrees)
    {
        var target = Normalized(path);
        // 「C:」这种盘根、空的不给
        if (target.Length <= 2)
        {
            return false;
        }

        foreach (var tree in systemTrees)
        {
            var folder = Normalized(tree);
            if (folder.Length > 0 && (target.Equals(folder, StringComparison.OrdinalIgnoreCase) ||
                                      target.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        return !keep.Any(folder => Normalized(folder) is { Length: > 0 } kept && target.Equals(kept, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalized(string path) => path.Trim().TrimEnd('\\', '/');

    /// <summary>
    /// 「撤销」放不回去时说什么（mac putBack 的三种说法）：原处又有了同名的（不覆盖）、回收站里已经没有它了（清空过 / 手动还原过）、
    /// 原来的文件夹不在了；都不是（挪的时候出错）是写不了。都好好的给 null（可以挪）。说法跟界面语言。
    /// </summary>
    public static string? PutBackProblem(bool originalTaken, bool stillInBin, bool parentExists)
        => originalTaken ? T("原处已经有同名的了，没有覆盖")
            : !stillInBin ? T("回收站里已经没有它了")
            : !parentExists ? T("原来的文件夹不在了")
            : null;
}
