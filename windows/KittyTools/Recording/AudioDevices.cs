// 设置 › 录制「录哪个麦克风」的设备列表（PLAN-v11 F12）：WinRT 的 DeviceInformation 列出启用着的录音设备，
// Id 换成 WASAPI 的端点 Id（Core/AudioEndpoints），录屏、录音时 WasaCapture 按它打开。列不出来时只有「跟随系统」。
// 都在线程池上列、上次的记着（PLAN-v76）：驱动答得慢、蓝牙刚连上时要等一会儿。
// NameInUseAsync：这一次用的是哪一个的名字（录音控制条计时下面那一行，PLAN-v43 R226，mac 第七轮体检 N8）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Devices.Enumeration;

namespace KittyTools;

internal static class AudioDevices
{
    /// <summary>上次列出来的（这次运行还没列过是 null）：设置页打开先画它，不从空的开始（PLAN-v76，mac RecordTab）。</summary>
    public static IReadOnlyList<(string Id, string Name)>? Known { get; private set; }

    /// <summary>在线程池上列：驱动答得慢时界面不跟着等。</summary>
    public static async Task<IReadOnlyList<(string Id, string Name)>> MicrophonesAsync()
    {
        var devices = await Task.Run(() => ListAsync());
        Known = devices;
        return devices;
    }

    private static async Task<IReadOnlyList<(string Id, string Name)>> ListAsync()
    {
        var result = new List<(string Id, string Name)>();
        try
        {
            foreach (var device in await DeviceInformation.FindAllAsync(DeviceClass.AudioCapture))
            {
                if (device.IsEnabled && AudioEndpoints.EndpointId(device.Id) is { } id)
                {
                    result.Add((id, device.Name));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.devices-failed 0x{ex.HResult:X8}");
        }

        return result;
    }

    /// <summary>设备的枚举器名（PKEY_Device_EnumeratorName）：蓝牙的是 BTHENUM / BTHHFENUM。</summary>
    private const string EnumeratorKey = "{a45c254e-df1c-4efd-8020-67d146a850e0} 24";

    /// <summary>
    /// 这一次会用的麦克风叫什么、是不是蓝牙的（AudioEndpoints.InUse：选的连着就是它，不然是系统默认的输入）；列不出来、没有输入时 null。
    /// 系统默认的输入按 WASAPI 打开时那个角色认（eConsole = AudioDeviceRole.Default）。蓝牙按枚举器名认，读不到时看名字里有没有
    /// 「Hands-Free」「Bluetooth」「蓝牙」「免提」（PLAN-v43 C8，mac 提示「蓝牙耳机麦克风会变成通话音质」）。
    /// ponytail: 名字那条是兜底的猜法，读得到枚举器名就不用它。
    /// </summary>
    public static Task<(string Name, bool Bluetooth)?> InUseAsync(string? chosen) => Task.Run(() => FindInUseAsync(chosen));

    private static async Task<(string Name, bool Bluetooth)?> FindInUseAsync(string? chosen)
    {
        var devices = new List<(string Id, string Name, bool Bluetooth)>();
        try
        {
            foreach (var device in await DeviceInformation.FindAllAsync(
                         DeviceInformation.GetAqsFilterFromDeviceClass(DeviceClass.AudioCapture), new[] { EnumeratorKey }))
            {
                if (device.IsEnabled && AudioEndpoints.EndpointId(device.Id) is { } id)
                {
                    var enumerator = device.Properties.TryGetValue(EnumeratorKey, out var value) ? value as string : null;
                    devices.Add((id, device.Name, IsBluetooth(enumerator, device.Name)));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.devices-failed 0x{ex.HResult:X8}");
        }

        string? system = null;
        try
        {
            system = AudioEndpoints.EndpointId(
                Windows.Media.Devices.MediaDevice.GetDefaultAudioCaptureId(Windows.Media.Devices.AudioDeviceRole.Default));
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.default-input-failed 0x{ex.HResult:X8}");
        }

        var (inUse, _) = AudioEndpoints.InUse(chosen, devices.Select(device => device.Id), system);
        foreach (var device in devices)
        {
            if (string.Equals(device.Id, inUse, StringComparison.OrdinalIgnoreCase))
            {
                return (device.Name, device.Bluetooth);
            }
        }

        return null;
    }

    private static bool IsBluetooth(string? enumerator, string name)
        => enumerator?.StartsWith("BTH", StringComparison.OrdinalIgnoreCase) == true ||
           name.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase) ||
           name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
           name.Contains("蓝牙", StringComparison.Ordinal) || name.Contains("免提", StringComparison.Ordinal);

    /// <summary>这一次会用的麦克风叫什么（InUseAsync 的名字）。</summary>
    public static async Task<string?> NameInUseAsync(string? chosen)
        => (await InUseAsync(chosen))?.Name;

    /// <summary>
    /// 看着录音设备的插拔（PLAN-v26 V3）：列完一遍之后有加、删、启用 / 停用就调 changed（在后台线程）。看不了返回 null（列表就不自动变）。
    /// </summary>
    public static DeviceWatcher? Watch(Action changed)
    {
        try
        {
            var watcher = DeviceInformation.CreateWatcher(DeviceClass.AudioCapture);
            var ready = false;
            watcher.EnumerationCompleted += (_, _) => ready = true;
            watcher.Added += (_, _) =>
            {
                if (ready)
                {
                    changed();
                }
            };
            watcher.Removed += (_, _) => changed();
            watcher.Updated += (_, _) => changed();
            watcher.Start();
            return watcher;
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.devices-watch-failed 0x{ex.HResult:X8}");
            return null;
        }
    }

    public static void StopWatching(DeviceWatcher? watcher)
    {
        if (watcher is null)
        {
            return;
        }

        try
        {
            if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
            {
                watcher.Stop();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.devices-unwatch-failed 0x{ex.HResult:X8}");
        }
    }
}
