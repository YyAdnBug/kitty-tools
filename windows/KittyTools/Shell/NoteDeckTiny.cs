using System.Runtime.InteropServices;
using Windows.Graphics;

namespace KittyTools;

/// <summary>放开 WinUI 窗口的最小宽高限制，并可选去掉系统非客户区细边框。</summary>
internal static unsafe partial class NoteDeckTiny
{
    private const uint WmGetMinMaxInfo = 0x0024;
    private const uint WmNcCalcSize = 0x0083;

    /// <param name="frameless">false：只放开最小宽，系统的细边框和圆角留着。</param>
    public static void Allow(IntPtr hwnd, bool frameless = true) => SetWindowSubclass(hwnd, &Proc, 1, frameless ? 1u : 0u);

    /// <summary>摆位置和大小；被系统最小宽拦住时带着 SWP_NOSENDCHANGING 再摆一次。</summary>
    public static void MoveAndResize(Microsoft.UI.Windowing.AppWindow window, IntPtr hwnd, RectInt32 frame)
    {
        window.MoveAndResize(frame);
        if (window.Size.Width != frame.Width || window.Size.Height != frame.Height)
        {
            SetWindowPos(hwnd, IntPtr.Zero, frame.X, frame.Y, frame.Width, frame.Height, 0x0004 | 0x0010 | 0x0400 /* NOZORDER NOACTIVATE NOSENDCHANGING */);
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr Proc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data)
    {
        if (message == WmNcCalcSize && wParam != IntPtr.Zero && data != UIntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var result = DefSubclassProc(hwnd, message, wParam, lParam);
        if (message == WmGetMinMaxInfo && lParam != IntPtr.Zero)
        {
            var info = (int*)lParam;
            info[6] = 1;
            info[7] = 1;
        }

        return result;
    }

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(
        IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, UIntPtr, UIntPtr, IntPtr> proc, nuint id, nuint data);

    [LibraryImport("comctl32.dll")]
    private static partial IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
