// 系统在不在窗口下面画阴影（系统属性 › 性能选项 ›「在窗口下显示阴影」）。
// 自己画的快照（晾衣绳上摆着的卡、飞去角落的那张）停稳以后要换成真的窗口，窗口的阴影是 DWM 画的：系统关了阴影时快照也不画，
// 不然交接那一帧影子忽然没了（2026-12-31 屏上自检抓到的）。
using System.Runtime.InteropServices;

namespace KittyTools;

internal static partial class SystemShadow
{
    /// <summary>读不到当开着（系统的默认）。</summary>
    public static bool On => !SystemParametersInfo(0x1024 /* SPI_GETDROPSHADOW */, 0, out var on, 0) || on != 0;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint parameter, out int value, uint update);
}
