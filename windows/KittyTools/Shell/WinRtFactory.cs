// 取一个 WinRT 类的工厂接口（按类名和接口编号）：投影里没有、CsWin32 也生成不了的接口用它，拿到以后自己按 vtable 调。
// 用在 ShotCursors（InputCursor 的 interop 接口）、Haptics（InputHapticsManager，比工程的 SDK 新）。

using System.Runtime.InteropServices;

namespace KittyTools;

internal static partial class WinRtFactory
{
    /// <summary>系统没有这个类（版本旧）时返回失败的 HRESULT，不抛。拿到的指针调用方自己 Release。</summary>
    public static unsafe int TryGet(string className, Guid iid, out IntPtr factory)
    {
        factory = IntPtr.Zero;
        var result = WindowsCreateString(className, (uint)className.Length, out var name);
        if (result < 0)
        {
            return result;
        }

        IntPtr found = IntPtr.Zero;
        result = RoGetActivationFactory(name, &iid, &found);
        WindowsDeleteString(name);
        factory = found;
        return result;
    }

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string source, uint length, out IntPtr text);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(IntPtr text);

    [LibraryImport("combase.dll")]
    private static unsafe partial int RoGetActivationFactory(IntPtr className, Guid* iid, IntPtr* factory);
}
