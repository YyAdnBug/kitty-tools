// 剪贴板来源过滤（纯函数）：设置里「不记录的应用」按 exe 名比，不分大小写。
// 允许写 KeePass 或 KeePass.exe；带路径的只取文件名。
// 还有「同时放了好几样时记哪一样」（PLAN-v68，mac ClipboardWatcher.prefersContent、Paster.isImageWithAddress）。
namespace KittyTools.Core;

public static class ClipboardSourceRules
{
    /// <summary>文件和图一起来时认成图的扩展名（mac：png、jpeg、tiff、heic、bmp；gif 不算，图里只有一帧）。</summary>
    private static readonly string[] StillImages = { ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".heic", ".bmp" };

    /// <summary>
    /// 剪贴板里有文件、又有图：文件是不是只是陪衬（截图工具、聊天软件把临时文件和图一起放进来；只记路径的话，临时文件一清就什么都没了）。
    /// 只有一个静态图文件、带着图、没有文字才算；资源管理器复制的文件不带图。
    /// </summary>
    public static bool PrefersImage(IReadOnlyList<string> files, bool hasText, bool hasImage)
        => hasImage && !hasText && files.Count == 1 &&
           StillImages.Contains(Path.GetExtension(files[0]), StringComparer.OrdinalIgnoreCase);

    /// <summary>「复制图片」：带的那段字只是这张图的网址（<paramref name="address"/> 是剪贴板里单独放的网址格式）——是图，不是文字。</summary>
    public static bool IsImageAddress(string? text, string? address)
    {
        if (string.IsNullOrEmpty(address) || text?.Trim() is not { Length: > 0 } shown)
        {
            return false;
        }

        return shown == address || Uri.UnescapeDataString(shown) == Uri.UnescapeDataString(address);
    }

    public static bool IsExcluded(string? executablePath, IEnumerable<string> excluded)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        var fileName = Path.GetFileName(executablePath);
        var bareName = Path.GetFileNameWithoutExtension(executablePath);
        foreach (var entry in excluded)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                continue;
            }

            var probe = entry.Trim();
            if (string.Equals(fileName, probe, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(bareName, probe, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fileName, probe + ".exe", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
