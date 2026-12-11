// 繁简转换（PLAN-v40 R200，剪贴板 Ctrl+K「转换 ›」用；mac 用 ICU 的 Hans-Hant / Hant-Hans 转写）：系统的 LCMapStringEx
// （LCMAP_SIMPLIFIED_CHINESE / LCMAP_TRADITIONAL_CHINESE），不加包、不带词库。
// ponytail: 系统这一招是一个字一个字地换（ICU 也是字表），一对多的字（发 → 發 / 髮）取系统默认那个，词级的说法（软件 → 軟體）不换；要准得带词库。
using System.Runtime.InteropServices;

namespace KittyTools;

internal static unsafe partial class ChineseScript
{
    private const uint LcmapSimplifiedChinese = 0x02000000;
    private const uint LcmapTraditionalChinese = 0x04000000;

    /// <summary>换成繁体（traditional）或简体；系统换不了是 null。</summary>
    public static string? Convert(string text, bool traditional)
    {
        if (text.Length == 0)
        {
            return null;
        }

        var flags = traditional ? LcmapTraditionalChinese : LcmapSimplifiedChinese;
        fixed (char* source = text)
        {
            var length = LCMapStringEx("zh-CN", flags, source, text.Length, null, 0, 0, 0, 0);
            if (length <= 0)
            {
                return null;
            }

            var buffer = new char[length];
            fixed (char* target = buffer)
            {
                var written = LCMapStringEx("zh-CN", flags, source, text.Length, target, length, 0, 0, 0);
                return written > 0 ? new string(target, 0, written) : null;
            }
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "LCMapStringEx", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int LCMapStringEx(
        string locale, uint flags, char* source, int sourceLength, char* destination, int destinationLength, nint version, nint reserved, nint sortHandle);
}
