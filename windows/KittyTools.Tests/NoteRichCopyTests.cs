// 从便签正文拷出去给别的程序的那两份（Core/Notes/NoteRichCopy，mac NoteTextView+Images.writeNoteSelection 的口径）：
// 纯文字里没有令牌和颜色标记，RTF 里是真的图。
using KittyTools.Core.Notes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class NoteRichCopyTests
{
    private const string Png = "![image|240](kitty-note-image://0D8F2A11-1B7C-4F26-9C41-2E3B4C5D6E7F.png)";
    private const string Gif = "![image](kitty-note-image://1D8F2A11-1B7C-4F26-9C41-2E3B4C5D6E7F.gif)";
    private const string Header = @"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil Segoe UI;}}\uc1\f0\fs20 ";

    [TestMethod]
    public void PlainTextLosesTokensAndColorsOnly()
    {
        Assert.AreEqual("# 看重要的\n[图片]\n**粗**", NoteRichCopy.Plain("# 看[重要]{red}的\n" + Png + "\n**粗**"));
        Assert.AreEqual("- [链接](https://example.com)", NoteRichCopy.Plain("- [链接](https://example.com)"));
    }

    [TestMethod]
    public void RtfCarriesTheRealPictures()
    {
        // 没有图：纯文字就够了
        Assert.IsNull(NoteRichCopy.Rtf("[重要]{red}", _ => null));
        // 花括号、反斜杠转义，换行是 \par，ASCII 以外的是 \u（有符号的 16 位）；GIF 写「[图片]」
        Assert.AreEqual(
            Header + @"a\{b\}\\c\u22909?\u-255?\par" + "\n" + @"{\pict\pngblip\picwgoal1500\pichgoal750 8950}[\u22270?\u29255?]}",
            NoteRichCopy.Rtf("a{b}\\c[好]{red}！\n" + Png + Gif, _ => (new byte[] { 0x89, 0x50 }, 100, 50)));
        // 读不到的图：那儿写「[图片]」
        Assert.AreEqual(Header + @"[\u22270?\u29255?]}", NoteRichCopy.Rtf(Png, _ => null));
        // 太大：不写这一份
        Assert.IsNull(NoteRichCopy.Rtf(Png, _ => (new byte[NoteRichCopy.MaxImageBytes + 1], 100, 50)));
    }
}
