// 脚本头部 icon 写的 https 网址图标（PLAN-v41 复查 MD:76，照 mac ScriptIcons.fetch）的纯函数，配单测：
// 缓存文件名是网址的 SHA-256（不把网址原样当文件名），下下来的必须是认得的图片格式（看文件头，不靠服务器说的类型）、不超过 1 MB。
// 下载、读写缓存在 App 的 Launcher/ScriptIcons.cs。
using System.Security.Cryptography;
using System.Text;

namespace KittyTools.Core;

public static class ScriptIconCache
{
    /// <summary>网址图标最多 1 MB（mac remoteLimit）：边收边数，超了就不要。</summary>
    public const int RemoteLimit = 1 << 20;

    /// <summary>缓存的文件名：网址 UTF-8 的 SHA-256，小写十六进制。</summary>
    public static string CacheName(string url) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url)));

    /// <summary>是不是认得的图片（PNG、JPEG、GIF、BMP、ICO、TIFF、WebP），看文件头。</summary>
    public static bool IsImage(ReadOnlySpan<byte> data)
        => data.StartsWith(Png) || data.StartsWith(Jpeg) || data.StartsWith("GIF8"u8) || data.StartsWith("BM"u8) ||
           data.StartsWith(Ico) || data.StartsWith(TiffLittle) || data.StartsWith(TiffBig) ||
           (data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8));

    private static ReadOnlySpan<byte> Png => new byte[] { 0x89, 0x50, 0x4E, 0x47 };

    private static ReadOnlySpan<byte> Jpeg => new byte[] { 0xFF, 0xD8, 0xFF };

    private static ReadOnlySpan<byte> Ico => new byte[] { 0x00, 0x00, 0x01, 0x00 };

    private static ReadOnlySpan<byte> TiffLittle => new byte[] { 0x49, 0x49, 0x2A, 0x00 };

    private static ReadOnlySpan<byte> TiffBig => new byte[] { 0x4D, 0x4D, 0x00, 0x2A };
}
