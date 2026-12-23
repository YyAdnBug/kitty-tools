// 隐藏的顶层窗口：收 WM_HOTKEY、WM_CLIPBOARDUPDATE、托盘回调和 Everything 查询的回包（WM_COPYDATA，EverythingSearch）。
// 不用 HWND_MESSAGE（消息专用窗口收不到 TaskbarCreated 广播）。
// 窗口过程用 [UnmanagedCallersOnly] + 函数指针，不用委托封送。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe class HiddenWindow
{
    private const string ClassName = "KittyTools.HiddenWindow";
    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> WndProcPtr = &WndProc;

    private static HINSTANCE _instance;

    public static HWND Hwnd { get; private set; }

    public static uint TaskbarCreatedMessage { get; private set; }

    public static event Action<uint, WPARAM, LPARAM>? Message;

    public static bool Create()
    {
        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _instance = new HINSTANCE(module.Value);
        TaskbarCreatedMessage = PInvoke.RegisterWindowMessage("TaskbarCreated");

        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = WndProcPtr,
            hInstance = _instance,
        };

        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Error($"hidden.class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        // 置顶的（WS_EX_TOPMOST）：归它所有的文件框（长截图「另存为」、资源管理器右键「选择文件夹…」）跟着置顶，不会被固定着的面板盖住
        // （PLAN-v54，mac FilePanel：比面板高一层）。它自己看不见、没有大小，置不置顶别的都一样。
        Hwnd = Native.CreateWindowEx(0x00000008, ClassName, "KittyTools.Hidden", 0, 0, 0, 0, 0, default, default, _instance, (void*)0);
        if (Hwnd == default)
        {
            Log.Error($"hidden.create-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        PInvoke.AddClipboardFormatListener(Hwnd);
        // 锁屏 / 解锁的通知（第三版 §2.1：锁屏时看一眼今天备过没有）。注册不上时状态屏改成每 2 秒查一次锁没锁（REVIEW R79，SessionLock）；
        // 测试档里 KITTY_FAKE_NO_SESSION_NOTICES=1 当成注册不上，走那条路。
        SessionNotices = WtsRegisterSessionNotification((IntPtr)Hwnd.Value, 0) &&
                         !(Paths.IsTestProfile && Environment.GetEnvironmentVariable("KITTY_FAKE_NO_SESSION_NOTICES") == "1");
        if (!SessionNotices)
        {
            Log.Warn($"hidden.session-notices-failed {Marshal.GetLastWin32Error()}");
        }

        if (Paths.IsTestProfile)
        {
            // 自检档：兜底那条查询读得出来（R79；没锁时应当是 False）
            Log.Info($"hidden.session notices={SessionNotices} locked={SessionLock.IsLocked()?.ToString() ?? "unknown"}");
        }

        Log.Info("hidden.ready");
        return true;
    }

    /// <summary>
    /// 系统文件框归哪扇窗口所有（PLAN-v54，mac Shell/FilePanel：比浮层高一层）。文件框跟主人同一层：window 自己置顶的就归它；
    /// 不置顶的（全部便签、截图历史）归这扇看不见的置顶窗口，不然固定着的面板会盖住文件框。关掉之后调 AfterPicker。
    /// </summary>
    public static Microsoft.UI.WindowId PickerOwner(Microsoft.UI.WindowId window)
    {
        var hwnd = (HWND)Microsoft.UI.Win32Interop.GetWindowFromWindowId(window);
        if ((Native.GetWindowLong(hwnd, -20 /* GWL_EXSTYLE */) & 0x00000008 /* WS_EX_TOPMOST */) != 0)
        {
            return window;
        }

        // 文件框开在主人旁边：先跟 window 摆到一处（看不见，挪了不碍事），不然总开在主屏的左上角
        if (PInvoke.GetWindowRect(hwnd, out var frame))
        {
            Place(frame.left, frame.top, frame.right - frame.left, frame.bottom - frame.top);
        }

        return Microsoft.UI.Win32Interop.GetWindowIdFromWindow(Hwnd);
    }

    /// <summary>文件框关掉之后把前台还给 window：归这扇看不见的窗口所有时，系统不知道该回到哪一扇。</summary>
    public static void AfterPicker(Microsoft.UI.WindowId window)
    {
        Place(0, 0, 0, 0);
        var hwnd = (HWND)Microsoft.UI.Win32Interop.GetWindowFromWindowId(window);
        if (Foreground.Get() != hwnd)
        {
            Foreground.Restore(hwnd);
        }
    }

    private static void Place(int x, int y, int width, int height)
        => PInvoke.SetWindowPos(Hwnd, default, x, y, width, height, SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

    /// <summary>收得到锁屏 / 解锁的通知（WM_WTSSESSION_CHANGE）。</summary>
    public static bool SessionNotices { get; private set; }

    [DllImport("wtsapi32.dll", EntryPoint = "WTSRegisterSessionNotification", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WtsRegisterSessionNotification(IntPtr hwnd, uint flags);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (msg == TaskbarCreatedMessage && TaskbarCreatedMessage != 0)
            {
                Tray.ReAdd();
            }

            // Everything 的回包（PLAN-v25 第 3 批）：是正在等的那次就收下、答 TRUE；别的 WM_COPYDATA 照旧交给 DefWindowProc
            if (msg == EverythingSearch.WmCopyData && EverythingSearch.OnCopyData(wParam.Value, lParam.Value))
            {
                return new LRESULT(1);
            }

            Message?.Invoke(msg, wParam, lParam);
        }
        catch (Exception ex)
        {
            Log.Error($"wndproc.exception {ex}");
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }
}

// [LibraryImport] 只包 CreateWindowExW：CsWin32 在 allowMarshaling=false 下生成的
// CreateWindowEx 丢掉了 lpfnWndProc 参数（会按错误的参数个数调用），不能直接用。
// ponytail: 就这一处；CsWin32 修好后删掉。
internal static unsafe partial class Native
{
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    public static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateWindowExRaw(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        void* param);

    public static HWND CreateWindowEx(
        uint exStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        HWND parent,
        IntPtr menu,
        HINSTANCE instance,
        void* param)
        => (HWND)CreateWindowExRaw(exStyle, className, windowName, style, x, y, width, height, (IntPtr)parent.Value, menu, (IntPtr)instance.Value, param);
}
