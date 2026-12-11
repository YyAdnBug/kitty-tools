// 文件大小写成「29.3 MB」（PLAN-v43，mac ByteCountFormatStyle(.file)：按 1000 进位）：转 GIF、压缩、修剪的结果提示用。纯函数，配单测。
namespace KittyTools.Core;

public static class Sizes
{
    /// <summary>不到 1 MB 写整数 KB（至少 1）、不到 1 GB 写一位小数的 MB，再往上 GB。</summary>
    public static string Text(long bytes)
    {
        bytes = Math.Max(0, bytes);
        if (bytes < 1_000_000)
        {
            return $"{Math.Max(1, (long)Math.Round(bytes / 1000.0, MidpointRounding.AwayFromZero))} KB";
        }

        return bytes < 1_000_000_000
            ? (bytes / 1_000_000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB"
            : (bytes / 1_000_000_000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB";
    }
}
