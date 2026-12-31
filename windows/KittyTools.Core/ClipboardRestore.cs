// 剪贴板「备份 → 写别的 → 还原」会不会丢东西（纯函数配单测；issue #68，用户 2026-12-04 拍板 D2）。
// 划词取字的 Ctrl+C 兜底、打关键词展开片段都要借剪贴板用一下再还原，备份只带得回文字、HTML、RTF、PNG、图、文件
// （App 的 ClipboardFormats.CaptureSnapshot）。剪贴板里没有文字和文件、却有程序自己的格式时（CAD 的图元、Excel 的图表、
// 邮件里复制的附件……），或者只放了元文件时（MATLAB 这类绘图软件的「复制图」：编号是系统的，不在注册格式里），
// 还原回去只剩一张图或什么都没有，所以这种时候不借：划词不发 Ctrl+C，片段不展开。
// 有文字时照旧借（Word 复制的一段字带着一堆自己的格式，还原回文字 + 格式够用，划词不能因为它就不走兜底）。
// ponytail: 只按格式名认，「无害」的那张表是猜的（OLE 给图片套的壳、浏览器复制图片带的来源记录）；认错了是划词少一次兜底、
// 片段少展开一次，不丢数据。真机上各程序放哪些格式量过之后（REVIEW R122）再补这张表。
namespace KittyTools.Core;

public static class ClipboardRestore
{
    /// <summary>备份带得回去的、或者丢了也不要紧的注册格式（不分大小写）。</summary>
    private static readonly HashSet<string> Harmless = new(StringComparer.OrdinalIgnoreCase)
    {
        // 备份带得回去
        "HTML Format",
        "Rich Text Format",
        "PNG",

        // 跟着文件 / 隐私标记走的
        "Preferred DropEffect",
        "ExcludeClipboardContentFromMonitorProcessing",
        "Clipboard Viewer Ignore",
        "CanIncludeInClipboardHistory",
        "CanUploadToCloudClipboard",

        // OLE 给一张图套的壳（画图这类程序复制的图带着它们），还原成图不丢东西
        "Ole Private Data",
        "Object Descriptor",
        "Embed Source",
        "Link Source",
        "Link Source Descriptor",
        "Native",
        "OwnerLink",
        "ObjectLink",
        "DataObject",
    };

    /// <summary>浏览器复制图片时带的来源记录：丢了不要紧。</summary>
    private static readonly string[] HarmlessPrefixes = { "Chromium ", "text/_moz_", "text/x-moz-url" };

    /// <summary>
    /// 借剪贴板用完还原，会不会丢东西。<paramref name="registeredNames"/> 是剪贴板里 0xC000 以上那些注册格式的名字
    /// （系统自带的文字、图这几种编号不用传）。<paramref name="metafileOnly"/>：有元文件、又没有位图（带着位图的还原成图，画图、浏览器都这样）。
    /// 有文字或文件时算不丢。
    /// </summary>
    public static bool Loses(bool hasText, bool hasFiles, IEnumerable<string> registeredNames, bool metafileOnly = false) =>
        !hasText && !hasFiles && (metafileOnly || registeredNames.Any(name =>
            !Harmless.Contains(name) &&
            !HarmlessPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))));
}
