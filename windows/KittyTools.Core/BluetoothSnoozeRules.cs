// 睡眠关蓝牙（插件，PLAN-v31 B1–B4，照 mac BluetoothSnooze/BluetoothSnooze.swift、Settings/BluetoothSnoozeTab.swift：a61fe002）的纯函数，
// 单测锁住（BluetoothSnoozeTests）。执行层（Windows.Devices.Radios、电源通知、合盖通知）在 App 的 BluetoothSnooze/。
using System.Globalization;

namespace KittyTools.Core;

public static class BluetoothSnoozeRules
{
    /// <summary>
    /// 睡下去的那一刻该不该关（同 mac shouldTurnOff）：蓝牙开着、没接外接显示器，且「只在合上盖子时关」关着、或者盖子确实合上了。
    /// </summary>
    public static bool ShouldTurnOff(bool lidOnly, bool lidClosed, bool externalDisplay, bool bluetoothOn)
        => bluetoothOn && !externalDisplay && (!lidOnly || lidClosed);

    /// <summary>DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL（0x80000000）、DISPLAYPORT_EMBEDDED（11）、UDI_EMBEDDED（13）：电脑自己的屏。</summary>
    public static bool IsBuiltIn(int outputTechnology) => outputTechnology is int.MinValue or 11 or 13; // int.MinValue = 0x80000000

    /// <summary>亮着的屏里有没有不是电脑自己的（同 mac CGDisplayIsBuiltin == 0：投屏、无线显示也算）。</summary>
    public static bool HasExternalDisplay(IEnumerable<int> activeOutputTechnologies)
        => activeOutputTechnologies.Any(technology => !IsBuiltIn(technology));

    /// <summary>
    /// 设置页「上次」那一行（同 mac BluetoothSnoozeTab.history）：还关着 / 关、开的时刻 / 还没关过。时刻是本地时间；
    /// held：关了还没打开（「醒来时重新打开」开着就是「醒来会打开」）。
    /// </summary>
    public static string History(bool held, bool reopen, DateTime? offAt, DateTime? onAt)
    {
        if (offAt is not { } off)
        {
            return "还没关过";
        }

        var offText = Moment(off);
        if (held)
        {
            return reopen ? $"{offText} 关掉，醒来会打开" : $"{offText} 关掉，醒来不会自动打开";
        }

        if (onAt is not { } on || on < off)
        {
            return $"{offText} 关掉";
        }

        var onText = on.Date == off.Date ? on.ToString("H:mm", CultureInfo.InvariantCulture) : Moment(on);
        return $"{offText} 关掉，{onText} 打开";
    }

    private static string Moment(DateTime time) => time.ToString("M'月'd'日' H:mm", CultureInfo.InvariantCulture);
}
