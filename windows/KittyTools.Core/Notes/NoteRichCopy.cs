// 从便签正文里拷一段出去时给别的程序的那两份（mac NoteTextView+Images.writeNoteSelection / richText）：
// - 纯文字：图写「[图片]」、去掉颜色的标记；别的 Markdown 标记照旧（那是用户自己打的）。存的形式里的令牌、「]{red}」不给别的程序看见。
// - 夹着图时另有一份 RTF（Word、写字板、邮件、聊天工具认的）：字同上，图是真的图。mac 写的是 RTFD，Windows 上对应的是带 \pict 的 RTF。
//   只带字体、不带颜色：便签的墨跟着外观变，写进去会按当时的外观定死。
// 贴回便签不走这里，照存的形式（App 的 NoteClipboard）。
using System.Globalization;
using System.Text;

namespace KittyTools.Core.Notes;

public static class NoteRichCopy
{
    /// <summary>几张图加起来超过这么多就不写 RTF，只写字。
    /// ponytail: RTF 里的图是十六进制的字，拼在界面线程上，16 MB 的图是 32 MB 的字；要放开就挪到后台拼。</summary>
    public const int MaxImageBytes = 16 * 1024 * 1024;

    private const char ObjectChar = '\uFFFC';

    /// <summary>给别的程序的纯文字。</summary>
    public static string Plain(string stored)
        => Bare(stored).Replace(ObjectChar.ToString(), NoteImages.Placeholder, StringComparison.Ordinal);

    /// <summary>带图的那一份；没有图、图太大是 null（只写纯文字就够了）。</summary>
    /// <param name="load">一张图的原文件和显示的大小（DIP）；读不到给 null，那儿写「[图片]」。</param>
    public static string? Rtf(string stored, Func<NoteImages.Image, (byte[] Bytes, int Width, int Height)?> load)
    {
        var images = NoteImages.Matches(stored);
        if (images.Count == 0)
        {
            return null;
        }

        var rtf = new StringBuilder(@"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil Segoe UI;}}\uc1\f0\fs20 ");
        var (index, total) = (0, 0L);
        foreach (var ch in Bare(stored))
        {
            if (ch != ObjectChar || index >= images.Count)
            {
                Append(rtf, ch);
                continue;
            }

            var image = images[index++].Image;
            // ponytail: RTF 只收 PNG 和 JPEG；GIF、HEIC 写「[图片]」，要给就先转成 PNG（那一步是异步的）
            var blip = image.Ext switch
            {
                "png" => "pngblip",
                "jpg" or "jpeg" => "jpegblip",
                _ => null,
            };
            if (blip is null || load(image) is not { } picture)
            {
                foreach (var letter in NoteImages.Placeholder)
                {
                    Append(rtf, letter);
                }

                continue;
            }

            total += picture.Bytes.Length;
            if (total > MaxImageBytes)
            {
                return null;
            }

            // 大小的单位是 twip（1/1440 英寸）：一个 DIP 是 15
            rtf.Append(CultureInfo.InvariantCulture, $@"{{\pict\{blip}\picwgoal{picture.Width * 15}\pichgoal{picture.Height * 15} ")
                .Append(Convert.ToHexString(picture.Bytes)).Append('}');
        }

        return rtf.Append('}').ToString();
    }

    /// <summary>每张图换成一个 U+FFFC、去掉颜色标记之后的字（先换图：颜色里夹着图时标记照样认得出）。</summary>
    private static string Bare(string stored) => NoteMarkdown.StrippingColors(NoteImages.Replace(stored, ObjectChar.ToString()));

    /// <summary>一个字写进 RTF：反斜杠、花括号转义，换行是 \par，ASCII 以外的是 \u（有符号的 16 位，认不得它的程序看后面那个问号）。</summary>
    private static void Append(StringBuilder rtf, char ch)
    {
        switch (ch)
        {
            case '\\' or '{' or '}':
                rtf.Append('\\').Append(ch);
                break;
            case '\n':
                rtf.Append("\\par\n");
                break;
            case '\t':
                rtf.Append("\\tab ");
                break;
            case >= ' ' and < '\u007F':
                rtf.Append(ch);
                break;
            case >= '\u0080':
                rtf.Append(CultureInfo.InvariantCulture, $"\\u{unchecked((short)ch)}?");
                break;
        }
    }
}
