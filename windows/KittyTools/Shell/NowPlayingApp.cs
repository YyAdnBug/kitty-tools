// 放歌的那个程序（PLAN-v67）：从系统媒体会话给的应用编号找到它的进程（跳动条听谁）、程序文件（没封面时画图标）、切过去（点封面）。
// 认名字的规矩在 Core MediaPlayers。日志不记是哪个程序。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static unsafe partial class NowPlayingApp
{
    private const string StoreKey = "aumid:";

    /// <summary>它最上面的那几个进程，在后台线程上叫（要翻一遍进程表；商店应用还要一个个问编号）。</summary>
    public static List<uint> Processes(string source)
    {
        var exe = MediaPlayers.ExeName(source);
        return MediaPlayers.Roots(ClipboardFormats.SnapshotProcesses(), (pid, name) => exe is not null
            ? string.Equals(name, exe, StringComparison.OrdinalIgnoreCase)
            : string.Equals(AppId(pid), source, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>程序文件在哪；认不出是 null。后台线程上叫。</summary>
    public static string? Executable(string source)
        => Processes(source).Select(pid => ClipboardFormats.ProcessImage(pid)).FirstOrDefault(path => path is not null);

    /// <summary>商店应用扫好的图标（启动器的那一张）；没有是 null。</summary>
    public static byte[]? StoreLogo(string source)
        => AppCatalog.Instance?.Apps.FirstOrDefault(item => string.Equals(item.AliasKey, StoreKey + source, StringComparison.OrdinalIgnoreCase))?.IconData;

    /// <summary>切到它：有窗口就把最上面的那扇换到前面，关到托盘里了就再开一次（播放器都会把窗口叫回来）。</summary>
    public static void Open(string source)
    {
        var exe = MediaPlayers.ExeName(source);
        foreach (var window in OpenWindows.List(Array.Empty<string>()))
        {
            var path = OpenWindows.AppFor(window.App)?.Exe;
            if (string.Equals(window.App, StoreKey + source, StringComparison.OrdinalIgnoreCase) ||
                (exe is not null && path is not null && string.Equals(Path.GetFileName(path), exe, StringComparison.OrdinalIgnoreCase)))
            {
                _ = OpenWindows.Focus(window.Id);
                Log.Info("nowplaying.open window=true");
                return;
            }
        }

        var target = exe is null ? @"shell:AppsFolder\" + source : Executable(source);
        Log.Info($"nowplaying.open window=false found={target is not null}");
        if (target is not null)
        {
            NoticeActions.Open(target).Run();
        }
    }

    /// <summary>打包的程序的应用编号；不是打包的、问不到是 null。</summary>
    private static string? AppId(uint pid)
    {
        var process = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, 0, pid);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = stackalloc char[256];
            var length = 256u;
            return GetApplicationUserModelId(process, &length, buffer) == 0 && length > 1 ? new string(buffer, 0, (int)length - 1) : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr OpenProcess(uint access, int inherit, uint pid);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll")]
    private static partial int GetApplicationUserModelId(IntPtr process, uint* length, char* id);
}
