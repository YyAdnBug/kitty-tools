// 前台与顶层应用窗口判断（供快捷键防打扰、主界面回切、粘贴队列恢复前台使用）。
using System.Runtime.InteropServices;

namespace KittyTools;

internal static unsafe partial class RunningProcesses
{
    private const int GwOwner = 4;
    private const int GwlExStyle = -20;
    private const long WsExTopmost = 0x00000008;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExAppWindow = 0x00040000;

    /// <summary>不算「应用窗口」的类名：任务栏、桌面、开始菜单那几扇。</summary>
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "Windows.UI.Core.CoreWindow",
        "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
    };

    private static IntPtr _firstWindow;

    /// <summary>是不是任务栏、桌面、托盘溢出区这些「壳」的窗口。</summary>
    public static bool IsShellWindow(IntPtr hwnd)
    {
        char* buffer = stackalloc char[64];
        var length = hwnd == IntPtr.Zero ? 0 : GetClassNameW(hwnd, buffer, 64);
        return length > 0 && ShellClasses.Contains(new string(buffer, 0, length));
    }

    /// <summary>这扇窗口在屏上（看得见、没最小化、没被藏到别的虚拟桌面）。</summary>
    public static bool IsOnScreen(IntPtr hwnd)
        => IsWindowVisible(hwnd) && !IsIconic(hwnd) &&
           (DwmGetWindowAttribute(hwnd, 14, out var cloaked, sizeof(int)) != 0 || cloaked == 0);

    /// <summary>本 App 的一扇窗口是不是浮层（置顶或不上任务栏）。</summary>
    public static bool IsPanel(IntPtr hwnd) => ((long)GetWindowLongPtrW(hwnd, GwlExStyle) & (WsExToolWindow | WsExTopmost)) != 0;

    /// <summary>z 序里最上面那扇应用窗口，没有返回 0。</summary>
    public static IntPtr TopAppWindow()
    {
        lock (ShellClasses)
        {
            _firstWindow = IntPtr.Zero;
            var callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&CollectFirst;
            EnumWindows(callback, IntPtr.Zero);
            var found = _firstWindow;
            _firstWindow = IntPtr.Zero;
            return found;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static int CollectFirst(IntPtr hwnd, IntPtr data)
    {
        try
        {
            if (!IsWindowVisible(hwnd) || GetWindow(hwnd, GwOwner) != IntPtr.Zero)
            {
                return 1;
            }

            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == (uint)Environment.ProcessId)
            {
                return 1;
            }

            var style = (long)GetWindowLongPtrW(hwnd, GwlExStyle);
            if ((style & WsExToolWindow) != 0 && (style & WsExAppWindow) == 0)
            {
                return 1;
            }

            if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            {
                return 1;
            }

            if (GetWindowTextLengthW(hwnd) == 0)
            {
                return 1;
            }

            char* buffer = stackalloc char[64];
            var length = GetClassNameW(hwnd, buffer, 64);
            if (length > 0 && ShellClasses.Contains(new string(buffer, 0, length)))
            {
                return 1;
            }

            _firstWindow = hwnd;
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int EnumWindows(IntPtr callback, IntPtr data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindowLongPtrW(IntPtr hwnd, int index);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextLengthW(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial int GetClassNameW(IntPtr hwnd, char* name, int capacity);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
