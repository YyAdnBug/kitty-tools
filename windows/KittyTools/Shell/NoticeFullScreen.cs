// 某块屏是不是被全屏的程序占着（PLAN-v67，mac Shell/IslandFullScreen.swift）：刘海岛空着、两边挂着东西时一律让开；提示看「全屏时藏起来」。
// 从最上面往下数这块屏上的窗口，第一扇普通窗口盖满整块屏、而且没有边框才算（Core NoticeRules.IsFullScreen）。每块屏各看各的：
// 前台在另一块屏上时，放着全屏视频的那块照样算；任务栏自动隐藏时放大到底的普通窗口不算。
// 不看的：任务栏、藏着 / 最小化 / 别的桌面上的、工具窗口（输入法、菜单、小浮层）、有主人的（对话框，数到它的主人）、我们自己置顶的那些。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static unsafe partial class NoticeFullScreen
{
    private const int StyleIndex = -16;
    private const int ExtendedStyleIndex = -20;
    private const long Caption = 0x00C00000;
    private const long Topmost = 0x8;
    private const long ToolWindow = 0x80;
    private const long Transparent = 0x20;
    private const long NoActivate = 0x08000000;

    /// <summary>screen 是整块屏（物理像素，含任务栏那条）。</summary>
    public static bool Covers(WorkArea screen)
    {
        var windows = new List<NoticeRules.ScreenWindow>();
        // ponytail: 上限 500 扇：窗口在数的时候被别的程序换了先后，GetWindow 可能绕回来
        var hwnd = GetTopWindow(IntPtr.Zero);
        for (var count = 0; hwnd != IntPtr.Zero && count < 500; count++)
        {
            if (Read(hwnd) is { } window)
            {
                windows.Add(window);
            }

            hwnd = GetWindow(hwnd, 2 /* GW_HWNDNEXT */);
        }

        return NoticeRules.IsFullScreen(windows, screen);
    }

    private static NoticeRules.ScreenWindow? Read(IntPtr hwnd)
    {
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || GetWindow(hwnd, 4 /* GW_OWNER */) != IntPtr.Zero)
        {
            return null;
        }

        var extended = (long)GetWindowLongPtr(hwnd, ExtendedStyleIndex);
        var ours = Foreground.IsOurs(new HWND(hwnd));
        var buffer = stackalloc char[32];
        var name = new string(buffer, 0, Math.Max(0, PInvoke.GetClassName(new HWND(hwnd), buffer, 32)));
        if (name is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" || (ours && (extended & Topmost) != 0))
        {
            return null;
        }

        var desktop = name is "Progman" or "WorkerW";
        if (!desktop && (extended & (ToolWindow | Transparent | NoActivate)) != 0)
        {
            return null;
        }

        int cloaked;
        if (DwmGetWindowAttribute(hwnd, 14 /* DWMWA_CLOAKED */, &cloaked, sizeof(int)) == 0 && cloaked != 0)
        {
            return null;
        }

        FrameRect frame;
        if (DwmGetWindowAttribute(hwnd, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, &frame, sizeof(FrameRect)) != 0 || frame.Right <= frame.Left)
        {
            return null;
        }

        // 只看放大着的：任务栏自动隐藏时放大到底也盖满整块屏，可标题栏还在；真全屏的（浏览器、播放器、游戏）没有标题栏或者不是放大着的
        var framed = IsZoomed(hwnd) && ((long)GetWindowLongPtr(hwnd, StyleIndex) & Caption) == Caption;
        return new NoticeRules.ScreenWindow(new WorkArea(frame.Left, frame.Top, frame.Right, frame.Bottom), framed, desktop || ours);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FrameRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetTopWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr hwnd, uint command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(IntPtr hwnd);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(IntPtr hwnd, int index);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, void* value, int size);
}
