// 睡眠关蓝牙（插件，PLAN-v31 B1–B4，照 mac BluetoothSnooze/BluetoothSnooze.swift、Settings/BluetoothSnoozeTab.swift：a61fe002）的纯函数，
// 单测锁住（BluetoothSnoozeTests）。执行层（Windows.Devices.Radios、电源通知、合盖通知）在 App 的 BluetoothSnooze/。

namespace KittyTools.Core;

/// <summary>睡下去的那一刻：什么都不做、只留着「我们关掉的」那一笔、记下并关掉。</summary>
public enum BluetoothSleepStep
{
    Nothing,
    Keep,
    TurnOff,
}

public static class BluetoothSnoozeRules
{
    /// <summary>
    /// 睡下去的那一刻该不该关（同 mac shouldTurnOff）：蓝牙开着、没接外接显示器，且「只在合上盖子时关」关着、或者盖子确实合上了。
    /// </summary>
    public static bool ShouldTurnOff(bool lidOnly, bool lidClosed, bool externalDisplay, bool bluetoothOn)
        => bluetoothOn && !externalDisplay && (!lidOnly || lidClosed);

    /// <summary>
    /// 睡下去的那一刻做什么（mac sleepStep，对标排查 input-A3）。held：上次醒来叫它打开、还没看到开起来就又睡了（合盖马上又开、又合）——
    /// 读到的「关着」不算数，照样再关一次；这一次不用关的（接着外接屏、盖子开着）那一笔留着，醒来接着等它开起来。
    /// </summary>
    public static BluetoothSleepStep SleepStep(bool held, bool lidOnly, bool lidClosed, bool externalDisplay, bool bluetoothOn)
        => ShouldTurnOff(lidOnly, lidClosed, externalDisplay, bluetoothOn || held) ? BluetoothSleepStep.TurnOff
            : held ? BluetoothSleepStep.Keep : BluetoothSleepStep.Nothing;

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
            return T("还没关过");
        }

        var offText = Moment(off);
        if (held)
        {
            return reopen ? T("{0} 关掉，醒来会打开", offText) : T("{0} 关掉，醒来不会自动打开", offText);
        }

        if (onAt is not { } on || on < off)
        {
            return T("{0} 关掉", offText);
        }

        var onText = on.Date == off.Date ? L10n.Id("time.hourMinute", "{0:H:mm}", on) : Moment(on);
        return T("{0} 关掉，{1} 打开", offText, onText);
    }

    /// <summary>「12月7日 9:05」；英文「Dec 7 9:05 AM」（跟界面语言）。</summary>
    private static string Moment(DateTime time) => L10n.Id("bluetoothSnooze.moment", "{0:M月d日 H:mm}", time);
}
