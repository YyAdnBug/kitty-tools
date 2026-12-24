// 睡眠关蓝牙（插件，PLAN-v31 B1–B4，照 mac BluetoothSnooze/BluetoothSnooze.swift：a61fe002）：电脑睡下去时关掉蓝牙，醒来再打开——放在包里时
// 蓝牙鼠标 / 键盘不会把它弄醒，睡着的电脑也不会去抢手机连着的耳机。取舍同 mac：
// - 什么时候关：「只在合上盖子时关」（默认开）；关掉它就每次睡眠都关。都是接着外接显示器时不关（BluetoothSnoozeRules.ShouldTurnOff）。
//   睡眠用现有的电源通知（WM_POWERBROADCAST PBT_APMSUSPEND，HiddenWindow 上），合没合盖用 RegisterPowerSettingNotification
//   (GUID_LIDSWITCH_STATE_CHANGE)：注册时系统先报一次现在的状态，之后每次开合报一次。外接显示器看 QueryDisplayConfig 里亮着的路径
//   有没有不是电脑自己的屏（BluetoothSnoozeRules.HasExternalDisplay）。
//   ponytail: 开着盖子先睡着、之后才合上的，那一次没有睡前通知，不关（同 mac；要每次都关就关掉「只在合上盖子时」）。
// - 「醒来时重新打开蓝牙」（默认开）：只打开我们关掉的——关之前在设置里记一笔（BluetoothSnoozeHeld，先记再关），醒来（PBT_APMRESUMEAUTOMATIC /
//   PBT_APMRESUMESUSPEND）、插件启动（睡着时退出 / 重启过）、插件移除时看这一笔；用户本来就关着的不碰。关机不管。
//   醒来打开后 5 秒还没开就再试一次，再 5 秒还没开，底部轻提示说一声（mac 刘海岛）。
// - 开关蓝牙用 Windows.Devices.Radios（Radio.RequestAccessAsync / GetRadiosAsync / SetStateAsync，同 设置 › 蓝牙 的开关）。
//   没有包身份的桌面程序也能用（PowerShell 里常见的那段开关蓝牙的脚本就是这么调的）；要的是 设置 › 隐私和安全性 › 无线电
//   「允许应用控制设备无线电」开着，关着时 RequestAccessAsync 给 DeniedByUser，这个插件什么都不做，设置页「去打开」。
//   只认 RadioKind.Bluetooth；它是 Disabled（被系统 / 驱动停用）或这台电脑没有蓝牙时也什么都不做。
// - 只在有盖子的电脑上出现（GetPwrCapabilities 的 LidPresent；mac 只在 MacBook 上有）：Features.IsAvailable。
// ponytail: 睡前通知系统不等我们（大约 2 秒），SetStateAsync 发出去不等它回来；实测关不及时再改成在 PBT_APMSUSPEND 里等它最多一秒半。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Devices.Radios;

namespace KittyTools;

internal static partial class BluetoothSnoozeHost
{
    private static readonly Guid LidSwitchStateChange = new("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");

    private static bool _running;
    private static bool _hooked;
    private static IntPtr _lidNotification;
    private static bool _lidClosed;
    private static Radio? _radio;
    private static int _generation;

    /// <summary>这台电脑有没有盖子（启动时算一次；台式机没有这个插件）。</summary>
    public static readonly bool HasLid = ReadHasLid();

    /// <summary>「允许应用控制设备无线电」给没给（null = 还没问过）；这台电脑有没有蓝牙（null = 还没找）。</summary>
    public static RadioAccessStatus? Access { get; private set; }

    public static bool? HasBluetooth { get; private set; }

    /// <summary>授权、找蓝牙的结果变了（设置页跟着换「权限」那一组）。</summary>
    public static event Action? Changed;

    /// <summary>照插件开关起 / 停（启动时、功能开关变了时）。</summary>
    public static unsafe void Apply()
    {
        if (Features.IsOn(Feature.BluetoothSnooze) && HasLid)
        {
            Start();
        }
        else
        {
            Stop();
        }
    }

    private static unsafe void Start()
    {
        if (_running)
        {
            return;
        }

        _running = true;
        if (!_hooked)
        {
            _hooked = true;
            HiddenWindow.Message += OnMessage;
        }

        // 注册合盖通知：系统马上报一次现在的状态
        var guid = LidSwitchStateChange;
        _lidNotification = RegisterPowerSettingNotification((IntPtr)HiddenWindow.Hwnd.Value, &guid, 0 /* DEVICE_NOTIFY_WINDOW_HANDLE */);
        Log.Info($"bluetooth-snooze.start lid={_lidNotification != IntPtr.Zero}");
        _ = PrepareAsync(restore: true);
    }

    private static unsafe void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        _generation++;
        if (_lidNotification != IntPtr.Zero)
        {
            UnregisterPowerSettingNotification(_lidNotification);
            _lidNotification = IntPtr.Zero;
        }

        // 插件移除时：我们关掉的先打开（开着「醒来时重新打开」时）
        _ = RestoreAsync(check: false);
        Log.Info("bluetooth-snooze.stop");
    }

    /// <summary>
    /// 问一次授权、找到蓝牙那个无线电（插件起来时一次；看着插件页、它自己那一页时，设置窗每次回到前台再问一次）：结果变了才发 Changed、
    /// 才记日志。restore：顺手看上次关了还没打开的。
    /// </summary>
    public static async Task PrepareAsync(bool restore = false)
    {
        var before = (Access, HasBluetooth);
        try
        {
            // 要在 UI 线程上调（文档：第一次会问用户）
            Access = await Radio.RequestAccessAsync();
            var radios = await Radio.GetRadiosAsync();
            _radio = radios.FirstOrDefault(radio => radio.Kind == RadioKind.Bluetooth);
            HasBluetooth = _radio is not null;
        }
        catch (Exception ex)
        {
            Log.Warn($"bluetooth-snooze.prepare-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        }

        if (before != (Access, HasBluetooth))
        {
            Log.Info($"bluetooth-snooze.prepare access={Access} radio={HasBluetooth}");
            Changed?.Invoke();
        }

        if (restore)
        {
            await RestoreAsync(check: true);
        }
    }

    /// <summary>能动蓝牙：授权给了、找到了那个无线电。</summary>
    private static bool Ready => Access == RadioAccessStatus.Allowed && _radio is not null;

    private static unsafe void OnMessage(uint message, Windows.Win32.Foundation.WPARAM wParam, Windows.Win32.Foundation.LPARAM lParam)
    {
        if (!_running || message != 0x0218 /* WM_POWERBROADCAST */)
        {
            return;
        }

        switch ((uint)wParam.Value)
        {
            case 0x8013: // PBT_POWERSETTINGCHANGE：POWERBROADCAST_SETTING { Guid; uint DataLength; byte Data[] }
                var setting = (byte*)lParam.Value;
                if (setting is not null && *(Guid*)setting == LidSwitchStateChange && *(uint*)(setting + 16) >= 4)
                {
                    _lidClosed = *(uint*)(setting + 20) == 0; // 0 = 合上，1 = 打开
                }

                break;
            case 4: // PBT_APMSUSPEND
                WillSleep();
                break;
            case 7 or 0x12: // PBT_APMRESUMESUSPEND / PBT_APMRESUMEAUTOMATIC（两个都可能来：RestoreAsync 第二次时那一笔已经清了）
                _ = RestoreAsync(check: true);
                break;
        }
    }

    private static unsafe void WillSleep()
    {
        _generation++; // 醒来后的核对（5 秒后看开没开）不再接着
        var settings = SettingsService.Current;
        if (!Ready || _radio is not { } radio)
        {
            return;
        }

        var on = radio.State == RadioState.On;
        var external = BluetoothSnoozeRules.HasExternalDisplay(ActiveOutputTechnologies());
        if (!BluetoothSnoozeRules.ShouldTurnOff(settings.BluetoothSnoozeLidOnly, _lidClosed, external, on))
        {
            Log.Info($"bluetooth-snooze.keep lid={_lidClosed} external={external} on={on}");
            return;
        }

        // 先记再关：关了没记上 = 醒来不开
        settings.BluetoothSnoozeHeld = true;
        settings.BluetoothSnoozeOffAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        SettingsService.Save();
        _ = radio.SetStateAsync(RadioState.Off);
        Log.Info("bluetooth-snooze.off");
    }

    /// <summary>上次是我们关的：清掉那一笔；开着「醒来时重新打开」就打开（check：之后 5 秒、10 秒各看一次开没开）。</summary>
    private static async Task RestoreAsync(bool check)
    {
        var settings = SettingsService.Current;
        if (!settings.BluetoothSnoozeHeld || !Ready || _radio is not { } radio)
        {
            return;
        }

        settings.BluetoothSnoozeHeld = false;
        // 关了「醒来时重新打开」：这一笔清掉就完了，蓝牙一直关着等你自己开
        if (!settings.BluetoothSnoozeReopen)
        {
            SettingsService.Save();
            return;
        }

        settings.BluetoothSnoozeOnAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        SettingsService.Save();
        // 用户在这之前自己打开了就什么都不用做
        if (radio.State != RadioState.Off)
        {
            return;
        }

        var generation = ++_generation;
        await TurnOnAsync(radio);
        if (!check)
        {
            return;
        }

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            if (generation != _generation || radio.State != RadioState.Off)
            {
                return;
            }

            if (attempt == 0)
            {
                await TurnOnAsync(radio);
            }
            else
            {
                NoticeHost.Show(T("蓝牙没能重新打开"), T("在 设置 › 蓝牙和设备 里打开"), NoticeTone.Warning,
                    NoticeActions.SystemSettings("ms-settings:bluetooth"));
            }
        }
    }

    private static async Task TurnOnAsync(Radio radio)
    {
        try
        {
            var result = await radio.SetStateAsync(RadioState.On);
            Log.Info($"bluetooth-snooze.on {result}");
        }
        catch (Exception ex)
        {
            Log.Warn($"bluetooth-snooze.on-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        }
    }

    /// <summary>亮着的屏的输出方式（DISPLAYCONFIG_PATH_INFO.targetInfo.outputTechnology；读不到是空的 = 当成没接外接屏）。</summary>
    /// <summary>自检（PlatformProbe）：现在接着的屏的连接类型（DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY），只读。</summary>
    public static List<int> OutputTechnologiesForProbe() => ActiveOutputTechnologies();

    private static unsafe List<int> ActiveOutputTechnologies()
    {
        const uint OnlyActivePaths = 0x2; // QDC_ONLY_ACTIVE_PATHS
        const int PathSize = 72; // sizeof(DISPLAYCONFIG_PATH_INFO)
        const int ModeSize = 64; // sizeof(DISPLAYCONFIG_MODE_INFO)
        const int TechnologyOffset = 36; // sourceInfo 20 字节 + targetInfo 里 adapterId 8、id 4、modeInfoIdx 4
        var result = new List<int>();
        if (GetDisplayConfigBufferSizes(OnlyActivePaths, out var pathCount, out var modeCount) != 0 || pathCount == 0)
        {
            return result;
        }

        var paths = new byte[pathCount * PathSize];
        var modes = new byte[Math.Max(1, modeCount) * ModeSize];
        fixed (byte* pathBuffer = paths)
        fixed (byte* modeBuffer = modes)
        {
            if (QueryDisplayConfig(OnlyActivePaths, ref pathCount, pathBuffer, ref modeCount, modeBuffer, IntPtr.Zero) != 0)
            {
                return result;
            }

            for (var i = 0; i < pathCount; i++)
            {
                result.Add(*(int*)(pathBuffer + i * PathSize + TechnologyOffset));
            }
        }

        return result;
    }

    /// <summary>GetPwrCapabilities 的 LidPresent（SYSTEM_POWER_CAPABILITIES 第 3 个字节）。</summary>
    private static unsafe bool ReadHasLid()
    {
        try
        {
            var capabilities = stackalloc byte[128]; // 结构体 76 字节，留足
            return GetPwrCapabilities(capabilities) != 0 && capabilities[2] != 0;
        }
        catch
        {
            return false;
        }
    }

    [LibraryImport("powrprof.dll")]
    private static unsafe partial byte GetPwrCapabilities(byte* capabilities);

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr RegisterPowerSettingNotification(IntPtr recipient, Guid* setting, uint flags);

    [LibraryImport("user32.dll")]
    private static unsafe partial int UnregisterPowerSettingNotification(IntPtr handle);

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [LibraryImport("user32.dll")]
    private static unsafe partial int QueryDisplayConfig(uint flags, ref uint pathCount, byte* paths, ref uint modeCount, byte* modes, IntPtr topology);
}
