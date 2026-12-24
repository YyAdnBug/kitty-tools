// 停在卡片 / 钉图上临时接键盘之前看的三样（Core HoverKeys.Takes 的输入，mac HoverKeyPanel.mayTake）：
// - 最近一次真键盘按下是多久以前：借 ModifierTapListener 那一份键盘 Raw Input（有人订才登记，SendInput 发的键滤掉），
//   只在晾衣绳 / 角落卡 / 钉图露着时订（Watch），鼠标移动不算（GetLastInputInfo 连鼠标也算，指针在卡上一动就不拿）；
// - 指针下面是不是这扇窗口（WindowFromPoint 的顶层窗口）；
// - 键盘在不在本程序自己的别的窗口里（前台窗口是本进程的、又不是这几种卡片）。
// 另有 ReleaseAll：划词发合成 Ctrl+C 之前叫各家撤掉临时挂着的键。
using System.Runtime.InteropServices;
using KittyTools.Core;

namespace KittyTools;

internal static partial class KeyActivity
{
    private static readonly HashSet<object> Watchers = new();
    private static long _lastKey = long.MinValue / 2;

    /// <summary>露出 / 收起时调（UI 线程）：有人在看就订键盘的 Raw Input，都不看了才退订。</summary>
    public static void Watch(object owner, bool on)
    {
        var was = Watchers.Count > 0;
        if (on)
        {
            Watchers.Add(owner);
        }
        else
        {
            Watchers.Remove(owner);
        }

        var now = Watchers.Count > 0;
        if (now && !was)
        {
            ModifierTapListener.RawKey += OnKey;
        }
        else if (!now && was)
        {
            ModifierTapListener.RawKey -= OnKey;
        }
    }

    /// <summary>
    /// 停在卡片 / 钉图上临时挂着的键（RegisterHotKey 的 Ctrl+C 等）都撤掉：划词取词发合成 Ctrl+C 之前调（mac HoverKeyPanel.releaseAll：
    /// 不然那一下 Ctrl+C 落到卡片上，拷的是截图）。晾衣绳、角落卡、钉图各自订 Released。
    /// </summary>
    public static event Action? Released;

    public static void ReleaseAll() => Released?.Invoke();

    /// <summary>离最近一次真键盘按下过了多少毫秒（没订着时是很大的数：当成没打字）。</summary>
    public static long MsSinceKey => Environment.TickCount64 - _lastKey;

    /// <summary>这一刻能不能拿键盘：hwnd 是要拿的那扇窗口，own 认「这扇前台窗口也是卡片 / 钉图，不算本程序别的窗口」。</summary>
    public static bool MayTake(IntPtr hwnd, bool allowed, Func<IntPtr, bool>? own = null)
    {
        var foreground = GetForegroundWindow();
        uint pid = 0;
        if (foreground != IntPtr.Zero)
        {
            GetWindowThreadProcessId(foreground, out pid);
        }

        var inOwn = pid == (uint)Environment.ProcessId && foreground != hwnd && !(own?.Invoke(foreground) ?? false);
        return HoverKeys.Takes(allowed, IsUnderPointer(hwnd), MsSinceKey, inOwn);
    }

    /// <summary>真的光标下面最上层的顶层窗口是不是这一扇（钉图认「误报的离开」也用它，PLAN-v50）。</summary>
    public static bool IsUnderPointer(IntPtr hwnd)
        => GetCursorPos(out var cursor) && WindowFromPoint(cursor) is var under && under != IntPtr.Zero && GetAncestor(under, GaRoot) == hwnd;

    private static void OnKey(uint key, bool up)
    {
        if (!up)
        {
            _lastKey = Environment.TickCount64;
        }
    }

    private const uint GaRoot = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
