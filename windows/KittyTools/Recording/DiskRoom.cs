// 存录像的那块盘还够不够写（PLAN-v66，mac ScreenRecorder.isLowOnDisk）：录屏、录音录着时每 5 秒看一次，剩不到 1 GB 就停下保存。
// 问的是正在写的那个文件夹本身（GetDiskFreeSpaceEx）：网络共享（\\电脑\文件夹）、挂在文件夹里的外接盘都认得。以前拿路径开头的盘符问，
// 网络共享问不出来，挂在 C:\ 底下的盘问到的是 C 盘。两个口径怎么取在 Core 的 RecorderRules.HasRoom。
// 录着时在线程池上问：网络盘断了、睡着了要等好几秒，不能卡住界面。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class DiskRoom
{
    private static bool _checking;

    /// <summary>看一眼 file 所在的盘；上一次还没回来的不再问（当够）。UI 线程上调。</summary>
    public static async Task<bool> IsLowAsync(string file)
    {
        if (_checking || Path.GetDirectoryName(Path.GetFullPath(file)) is not { } folder)
        {
            return false;
        }

        _checking = true;
        try
        {
            return await Task.Run(() => IsLow(folder));
        }
        finally
        {
            _checking = false;
        }
    }

    /// <summary>folder 所在的盘剩不到 1 GB；问不出来的当够。</summary>
    public static bool IsLow(string folder)
    {
        // 网络共享要以反斜杠结尾，别的多一个也不碍事
        if (!GetDiskFreeSpaceEx(folder.TrimEnd('\\') + "\\", out var available, out _, out var total))
        {
            Log.Warn($"record.disk-check {Marshal.GetLastWin32Error()}");
            return false;
        }

        static long Clamp(ulong bytes) => (long)Math.Min(bytes, long.MaxValue);
        return !RecorderRules.HasRoom(Clamp(available), Clamp(total));
    }

    /// <summary>available：这个用户还能写多少（有配额的算配额）；total：整块盘还剩多少。</summary>
    [LibraryImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDiskFreeSpaceEx(string folder, out ulong available, out ulong size, out ulong total);
}
