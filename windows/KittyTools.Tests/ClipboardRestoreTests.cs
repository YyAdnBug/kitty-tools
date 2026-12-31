// issue #68 D2：借剪贴板用完还原会不会丢东西——CAD 图元、Excel 图表、邮件附件这类丢，画图的图、浏览器的图、带文字的、文件不丢。
// 格式名是照常见程序写的样子，没在真机上量过（REVIEW R122 量了再补）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ClipboardRestoreTests
{
    [TestMethod]
    public void AppOwnPayloadWithoutTextIsLost()
    {
        Assert.IsTrue(ClipboardRestore.Loses(false, false, new[] { "AutoCAD.r25", "Embed Source", "Object Descriptor" }), "CAD 图元");
        Assert.IsTrue(ClipboardRestore.Loses(false, false, new[] { "Art::GVML ClipFormat", "PNG" }), "表格里的图表");
        Assert.IsTrue(ClipboardRestore.Loses(false, false, new[] { "FileGroupDescriptorW", "FileContents" }), "邮件里复制的附件（不是真文件）");
        Assert.IsTrue(ClipboardRestore.Loses(false, false, Array.Empty<string>(), metafileOnly: true), "只有元文件：绘图软件的「复制图」");
    }

    [TestMethod]
    public void ImagesTextAndFilesAreKept()
    {
        Assert.IsFalse(ClipboardRestore.Loses(false, false, new[] { "Embed Source", "Object Descriptor", "Ole Private Data" }), "画图复制的图：OLE 的壳");
        Assert.IsFalse(ClipboardRestore.Loses(false, false, new[] { "HTML Format", "Chromium internal source URL", "PNG" }), "浏览器复制的图");
        Assert.IsFalse(ClipboardRestore.Loses(true, false, new[] { "Rich Text Format Without Objects", "Link Source" }), "带文字的照旧借");
        Assert.IsFalse(ClipboardRestore.Loses(false, true, new[] { "Shell IDList Array", "Preferred DropEffect" }), "文件");
        Assert.IsFalse(ClipboardRestore.Loses(false, false, Array.Empty<string>()), "空的、只有系统格式的");
        Assert.IsFalse(ClipboardRestore.Loses(false, false, new[] { "html format" }), "不分大小写");
        Assert.IsFalse(ClipboardRestore.Loses(true, false, Array.Empty<string>(), metafileOnly: true), "带文字的照旧借");
    }
}
