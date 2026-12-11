// 别的程序是不是正在用麦克风（PLAN-v45 块 7 复查，mac Shell/OutputVolume.swift 的 InputDevice / InputWatch，mac 6e454d02 N6）：提醒的「开会、通话时」用。
// 读系统「设置 › 隐私和安全性 › 麦克风 › 最近的活动」背后的那份记录：HKCU\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\
// ConsentStore\microphone 下面每个商店应用一个子键、NonPackaged 下面每个桌面程序一个子键（exe 路径，「\」写成「#」），值 LastUsedTimeStart /
// LastUsedTimeStop（FILETIME）；停止时刻是 0 = 正在用。不开麦克风、不听声音、不要权限，同 mac 不碰音频设备。
// 不常驻：ReminderCenter 只在到点那一刻、压着提醒时每 5 秒读一次（一次是几十个注册表键）。怎么算在开会（排掉本 App、崩了的程序留下的 0、
// 挂断后 25 秒）在 Core ReminderCalls.InCall。
// 选 WASAPI 的捕获会话（IAudioSessionManager2 … AudioSessionStateActive）没选：要多四个 COM 接口、CsWin32 在 AOT 下的写法这边编不了核不了；
// 系统隐私页、任务栏上的麦克风图标读的也是这份记录。
// ponytail: 商店应用（新版 Teams 之类）崩了的话停止时刻一直是 0，会一直算在开会——认不出商店应用的进程还在不在；碰上了把它的那一行时刻改掉
// 或者重开那个应用。要准就换成按会话状态读（上面那条）。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Win32;

namespace KittyTools;

internal static class MicrophoneUse
{
    private const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

    /// <summary>本 App 在记录里那一行的子键名（录屏开着麦克风、录音时是它在用，不算开会）。</summary>
    private static readonly string? Own = Environment.ProcessPath is { } path ? ReminderCalls.NonPackagedKey(path) : null;

    /// <summary>现在算不算在开会（读不了记录当没在开会：宁可照常响）。</summary>
    public static bool InCall()
    {
        try
        {
            return ReminderCalls.InCall(Read(), Own, DateTime.UtcNow, Running);
        }
        catch (Exception ex)
        {
            Log.Warn($"reminder.microphone-read-failed {ex.GetType().Name}");
            return false;
        }
    }

    private static List<ReminderCalls.MicUse> Read()
    {
        var uses = new List<ReminderCalls.MicUse>();
        using var root = Registry.CurrentUser.OpenSubKey(Store, writable: false);
        if (root is null)
        {
            return uses;
        }

        Collect(root, packaged: true, uses);
        using var desktop = root.OpenSubKey("NonPackaged", writable: false);
        if (desktop is not null)
        {
            Collect(desktop, packaged: false, uses);
        }

        return uses;
    }

    private static void Collect(RegistryKey parent, bool packaged, List<ReminderCalls.MicUse> uses)
    {
        foreach (var name in parent.GetSubKeyNames())
        {
            if (packaged && name.Equals("NonPackaged", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using var key = parent.OpenSubKey(name, writable: false);
            if (key is not null)
            {
                uses.Add(new ReminderCalls.MicUse(name, packaged, Number(key.GetValue("LastUsedTimeStart")), Number(key.GetValue("LastUsedTimeStop"))));
            }
        }
    }

    private static long Number(object? value) => value switch
    {
        long number => number,
        int number => number,
        _ => 0,
    };

    /// <summary>桌面程序那一行的程序还在运行（按 exe 名找进程：同名的别的程序也算，宁可算在开会）。只在它说正在用时问。</summary>
    private static bool Running(string key)
    {
        var name = Path.GetFileNameWithoutExtension(key.Replace('#', '\\'));
        if (name.Length == 0)
        {
            return false;
        }

        var processes = Process.GetProcessesByName(name);
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }
}
