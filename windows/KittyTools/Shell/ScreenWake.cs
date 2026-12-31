// 这会儿有没有人看得见屏幕（PLAN-v67，mac Shell/ScreenWake.swift）：锁着、切到别的用户、显示器熄着都算没有。
// 用在：带按钮的提问（当场算没有选择，PublicLinks.Ask.cs）、跳动条听不听（NoticeAudio.cs）、歌词一句一句换（NowPlayingHost.cs）。
// 锁没锁每次现问（SessionLock）；显示器熄没熄系统会说（GUID_CONSOLE_DISPLAY_STATE，回调的那种登记，不用窗口），第一次用到时登记，登记那一刻
// 就会来一次现在的样子。都是用到时看一眼（提问每半秒、另两样每秒），不另发通知。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static unsafe partial class ScreenWake
{
    private static readonly Guid ConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    /// <summary>显示器熄着（0 关、1 开、2 变暗；变暗还看得见）。别的线程上写。</summary>
    private static volatile bool _dark;
    private static bool _listening;

    /// <summary>只在 UI 线程调。</summary>
    public static bool IsAwake
    {
        get
        {
            Listen();
            return !_dark && SessionLock.IsLocked() != true;
        }
    }

    /// <summary>登记一次，跟着进程走；登记不上就只看锁没锁。</summary>
    public static void Listen()
    {
        if (_listening)
        {
            return;
        }

        _listening = true;
        var guid = ConsoleDisplayState;
        // 登记跟着进程走，这一小块也不放（文档没说系统抄不抄一份）
        var parameters = (SubscribeParameters*)NativeMemory.Alloc((nuint)sizeof(SubscribeParameters));
        *parameters = new SubscribeParameters { Callback = &OnPower };
        var result = PowerSettingRegisterNotification(&guid, 2 /* DEVICE_NOTIFY_CALLBACK */, parameters, out _);
        if (result != 0)
        {
            Log.Warn($"notice.display-state-failed error={result}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static uint OnPower(void* context, uint type, void* setting)
    {
        // POWERBROADCAST_SETTING：Guid（16）、DataLength（4）、Data
        if (type == 0x8013 /* PBT_POWERSETTINGCHANGE */ && setting != null && *(Guid*)setting == ConsoleDisplayState && *(uint*)((byte*)setting + 16) >= 4)
        {
            _dark = *(uint*)((byte*)setting + 20) == 0;
        }

        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SubscribeParameters
    {
        public delegate* unmanaged[Stdcall]<void*, uint, void*, uint> Callback;
        public void* Context;
    }

    [LibraryImport("powrprof.dll")]
    private static partial uint PowerSettingRegisterNotification(Guid* setting, uint flags, void* recipient, out IntPtr handle);
}
