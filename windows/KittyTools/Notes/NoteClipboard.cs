// 从便签正文里拷出去的那一段：给别的程序的是去掉颜色标记的字、真的图（Core NoteRichCopy、ClipboardWriter），贴回便签的是存的形式——
// 图引用同一个文件、颜色留着（mac 在剪贴板上多写一份自家类型 note-text）。
// Windows 不多写格式，在这里记着「剪贴板序号是这个时，里面就是便签里拷的这一段」：剪贴板上多一个别人不认识的格式，划词取字、片段展开
// 借剪贴板时会当成放不回去的东西、不肯借（Core ClipboardRestore.Loses），借完放回时也带不回它。
// 剪贴板历史照旧自己记：一次拷贝一条，记的是给别的程序的那一份（同 mac）——从历史里再贴回便签就只有那一份里的东西。
// ponytail: 只在这次运行里有用，重新打开 App 之后贴回便签的只有字；要跨重启再写自家格式（ClipboardRestore 的名单、ClipboardSnapshot 都要认它）。
using KittyTools.Core.Notes;
using Windows.Win32;

namespace KittyTools;

internal static class NoteClipboard
{
    /// <summary>Plain：写给别的程序的字（只写了图是 null）；Stored：存的形式。</summary>
    private readonly record struct Copied(uint Sequence, string? Plain, string Stored);

    private static Copied? _copied;

    /// <summary>剪贴板里现在是便签里拷的那一段：它的存的形式；不是（或者和纯文字一样，照平常的粘就行）是 null。</summary>
    public static string? Stored
    {
        get
        {
            if (_copied is not { } copied)
            {
                return null;
            }

            var now = PInvoke.GetClipboardSequenceNumber();
            if (now == copied.Sequence)
            {
                return copied.Stored;
            }

            // 中间划过词、展开过片段：剪贴板借走又原样放回，序号变了、东西还是它（借过不止一次的看字）
            return ClipboardFormats.Restored is { } back && back.To == now &&
                (back.From == copied.Sequence || (copied.Plain is { } plain && plain == ClipboardFormats.CurrentText()))
                    ? copied.Stored
                    : null;
        }
    }

    /// <summary>写一段字；rtf：夹着图时给认富文本的程序的那一份。</summary>
    public static bool WriteText(string stored, string? rtf)
    {
        var plain = NoteRichCopy.Plain(stored);
        var written = ClipboardWriter.WriteText(plain, rtf: rtf);
        _copied = written && plain != stored ? new Copied(PInvoke.GetClipboardSequenceNumber(), plain, stored) : null;
        return written;
    }

    /// <summary>
    /// 写一张图：别的程序拿到的只有图、没有字（同时有字和图时多数程序先拿字，贴出来就是「[图片]」）。png 要转一会儿，这会儿就贴回便签的
    /// 先按存的形式给。png 是 null（文件不在了）时退回写字。转图的这一会儿剪贴板里换了别的（哪个程序拷的都算）、或者又拷了便签里的
    /// 另一段：不盖掉后来的，交回 null。
    /// </summary>
    public static async Task<bool?> WriteImageAsync(string stored, Task<byte[]?> png)
    {
        var waiting = new Copied(PInvoke.GetClipboardSequenceNumber(), null, stored);
        _copied = waiting;
        if (await png is not { } bytes)
        {
            return Overtaken() ? null : WriteText(stored, rtf: null);
        }

        var prepared = await ClipboardWriter.PrepareImageAsync(bytes);
        if (Overtaken())
        {
            return null;
        }

        var written = ClipboardWriter.WriteImagePng(prepared.Png, prepared.Dib);
        _copied = written ? waiting with { Sequence = PInvoke.GetClipboardSequenceNumber() } : null;
        return written;

        bool Overtaken() => _copied != waiting || PInvoke.GetClipboardSequenceNumber() != waiting.Sequence;
    }
}
