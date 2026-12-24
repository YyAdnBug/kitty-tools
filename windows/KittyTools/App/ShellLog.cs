// 外壳的日志（PLAN-v58，照 mac App/AppDelegate+Logging.swift，37912b21）：接好线之后记一行环境、一行屏幕，之后锁屏 / 解锁、睡下 / 醒来、
// 接拔屏幕、改时间、设置改动各记一行——「刚才怎么了」先看这几行。只有事件和数字：设置只写键名和开关 / 数字 / 短选项（Core SettingLog），
// 自己写的文字记成 <text>；显示器的名字不记。诊断包的 environment.txt 也从这里拿环境、屏幕和改过的设置（Diagnostics）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static class ShellLog
{
    private sealed record Tracked(string Name, Func<Settings, SettingValue?> Read);

    /// <summary>跟着这台电脑、不在同步表里的那些设置（mac 的 localKeys 也照记）；窗口位置、上次区域这类状态不算设置。</summary>
    private static readonly Tracked[] Local =
    {
        new("InterfaceLanguage", s => SettingValue.Of(s.InterfaceLanguage)),
        new("DailyBackup", s => SettingValue.Of(s.DailyBackup)),
        new("ClipboardWinV", s => SettingValue.Of(s.ClipboardWinV)),
        new("ExternalNotices", s => SettingValue.Of(s.ExternalNotices)),
        new("SyncEnabled", s => SettingValue.Of(s.SyncEnabled)),
        new("SyncNotes", s => SettingValue.Of(s.SyncNotes)),
        new("SyncClips", s => SettingValue.Of(s.SyncClips)),
        new("SyncVocabulary", s => SettingValue.Of(s.SyncVocabulary)),
        new("SyncEngines", s => SettingValue.Of(s.SyncEngines)),
        new("SyncServices", s => SettingValue.Of(s.SyncServices)),
        new("SyncStatuses", s => SettingValue.Of(s.SyncStatuses)),
        new("SyncReminders", s => SettingValue.Of(s.SyncReminders)),
        new("SyncSettings", s => s.SyncSettings is { } on ? SettingValue.Of(on) : null),
        new("SyncLauncher", s => s.SyncLauncher is { } on ? SettingValue.Of(on) : null),
        new("RecordKeys", s => SettingValue.Of(s.RecordKeys)),
        new("RecordMicrophone", s => SettingValue.Of(s.RecordMicrophone)),
        new("RecordMicrophoneDevice", s => SettingValue.Of(s.RecordMicrophoneDevice ?? string.Empty)),
        new("AudioSource", s => SettingValue.Of(s.AudioSource)),
        new("ScreenshotCornerRadius", s => SettingValue.Of(s.ScreenshotCornerRadius)),
        new("ShotUploadAuto", s => SettingValue.Of(s.ShotUploadAuto)),
        new("ShotUploadService", s => SettingValue.Of(s.ShotUploadService ?? string.Empty)),
        new("LauncherUseEverything", s => SettingValue.Of(s.LauncherUseEverything)),
        // 是路径：只记加了几个
        new("LauncherFileFolders", s => SettingValue.Of(s.LauncherFileFolders?.Count ?? 0)),
        new("NotesDeckDisplay", s => SettingValue.Of(s.NotesDeckDisplay)),
        new("KeepAwakeSchedule", s => SettingValue.Of(s.KeepAwakeSchedule ?? string.Empty)),
        new("KeepAwakeApps", s => SettingValue.Of(s.KeepAwakeApps)),
        new("MouseButtonBindings", s => SettingValue.Of(s.MouseButtonBindings)),
        new("SmoothScrollReverseVertical", s => SettingValue.Of(s.SmoothScrollReverseVertical)),
        new("SmoothScrollReverseHorizontal", s => SettingValue.Of(s.SmoothScrollReverseHorizontal)),
        new("SmoothScrollEdgeLeft", s => SettingValue.Of(s.SmoothScrollEdgeLeft)),
        new("SmoothScrollEdgeRight", s => SettingValue.Of(s.SmoothScrollEdgeRight)),
        new("SmoothScrollEdgeTop", s => SettingValue.Of(s.SmoothScrollEdgeTop)),
        new("SmoothScrollEdgeBottom", s => SettingValue.Of(s.SmoothScrollEdgeBottom)),
    };

    /// <summary>记哪些设置：同步表里的全部，加上 Local。</summary>
    private static readonly Tracked[] All = SettingsSyncFields.WindowsKeys
        .Select(key => new Tracked(SettingLog.Name(key), settings => SettingsSyncFields.Read(settings, key)))
        .Concat(Local)
        .ToArray();

    private static readonly Dictionary<string, SettingValue?> Defaults = Snapshot(FreshSettings());

    /// <summary>选项：默认值是一个非空的串的那些键。</summary>
    private static readonly HashSet<string> Options =
        Defaults.Where(pair => pair.Value is { Text.Length: > 0 }).Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);

    private static Dictionary<string, SettingValue?> _known = new(StringComparer.Ordinal);

    /// <summary>外壳接好线之后调一次（ShellRuntime.Initialize 末尾，在 UI 线程）。</summary>
    public static void Start(DispatcherQueue dispatcher)
    {
        Log.Info($"app.environment {string.Join(' ', Facts())} features={string.Join(',', Features.EnabledKeys)}");
        Log.Info($"app.screens {ScreenLine()}");

        _known = Snapshot(SettingsService.Current);
        // 停手半秒再比：拖滑块时每一步都存一次，只记最后那个数。
        // ponytail: 改完半秒内就退出的那一下记不到；真查得到那么细再在退出时补比一次。
        var settle = dispatcher.CreateTimer();
        settle.Interval = TimeSpan.FromMilliseconds(500);
        settle.IsRepeating = false;
        settle.Tick += (_, _) => LogSettings();
        SettingsService.Changed += () =>
        {
            settle.Stop();
            settle.Start();
        };
    }

    /// <summary>隐藏窗口收到的系统消息：锁屏、切走、睡醒、接拔屏幕、改时间各一行；别的消息不管。</summary>
    public static void OnMessage(uint msg, nuint value)
    {
        switch (msg)
        {
            case 0x02B1: // WM_WTSSESSION_CHANGE
                var change = value switch
                {
                    1 => "console-connect",
                    2 => "console-disconnect",
                    3 => "remote-connect",
                    4 => "remote-disconnect",
                    7 => "lock",
                    8 => "unlock",
                    _ => value.ToString(),
                };
                Log.Info($"system.session {change}");
                break;
            case 0x0218 when value is 4 or 7 or 0x12: // WM_POWERBROADCAST：睡下、醒来、自己醒来；电量变了（0x0A）这些不记
                Log.Info($"system.power {(value == 4 ? "suspend" : value == 7 ? "resume" : "resume-automatic")}");
                break;
            case 0x001E: // WM_TIMECHANGE
                Log.Info("system.time-changed");
                break;
            case 0x007E: // WM_DISPLAYCHANGE
                Log.Info($"app.screens-changed {ScreenLine()}");
                break;
        }
    }

    /// <summary>这次跑在什么环境里：界面语言、安装版还是 zip、是不是管理员、是不是远程桌面、开不开机启动、系统让不让用麦克风。</summary>
    internal static IReadOnlyList<string> Facts() => new[]
    {
        $"ui={(L10n.IsEnglish ? "en" : "zh-Hans")}",
        $"install={(SetupRecord.IsInstalled ? "setup" : "zip")}",
        $"admin={YesNo(Environment.IsPrivilegedProcess)}",
        $"remote={YesNo(PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_REMOTESESSION) != 0)}",
        $"autostart={YesNo(Autostart.IsEnabled())}",
        $"microphone={YesNo(SettingsWindow.MicrophoneAllowed())}",
    };

    internal static string YesNo(bool value) => value ? "yes" : "no";

    /// <summary>每块屏「#0 main 2560x1440 150%」，主显示器在最前。</summary>
    internal static IReadOnlyList<string> Screens()
        => Displays.All()
            .Select((screen, index) => $"#{index}{(screen.Primary ? " main" : string.Empty)} {screen.Bounds.Width}x{screen.Bounds.Height} {screen.Scale * 100:F0}%")
            .ToList();

    /// <summary>和默认不一样的设置，一行一个（诊断包）。</summary>
    internal static IReadOnlyList<string> ChangedSettings() => SettingLog.Changes(Defaults, Snapshot(SettingsService.Current), Options);

    private static string ScreenLine()
    {
        var screens = Screens();
        return $"count={screens.Count} {string.Join(" · ", screens)}";
    }

    private static void LogSettings()
    {
        var now = Snapshot(SettingsService.Current);
        foreach (var change in SettingLog.Changes(_known, now, Options))
        {
            Log.Info($"settings.changed {change}");
        }

        _known = now;
    }

    private static Dictionary<string, SettingValue?> Snapshot(Settings settings)
    {
        var values = new Dictionary<string, SettingValue?>(StringComparer.Ordinal);
        foreach (var item in All)
        {
            values[item.Name] = item.Read(settings);
        }

        return values;
    }

    private static Settings FreshSettings()
    {
        var settings = new Settings();
        SettingsDefaults.Apply(settings);
        return settings;
    }
}
