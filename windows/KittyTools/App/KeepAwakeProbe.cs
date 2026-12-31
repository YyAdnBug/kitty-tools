// 保持唤醒的自检（PLAN-v20 第 3 批，Windows 自己加的）：`--keep-awake-probe=<目录>`（只在测试档）。不发按键、不改系统设置：
// 在测试档里添加插件、开一段 / 停、换「屏幕也不熄」、开一段 3 秒的看它自己到点、开定时（每天全天）再关，每一步读一次系统的
// 执行状态（CallNtPowerInformation(SystemExecutionState)：ES_SYSTEM_REQUIRED 1、ES_DISPLAY_REQUIRED 2），看电源请求真的挂上、
// 真的撤掉。系统状态是全机的：别的程序（视频、下载）同时要着时「撤掉」那几步会看到它们的位，报告里照写。结果写 report.md，跑完就退。
// 自动停（PLAN-v56）：前面几步先关掉它（没插电、锁着屏的机器上不然开不了），最后用 KITTY_FAKE_BATTERY 装成没接电源的笔记本，看电量低时
// 手动那一段停掉、新开的不开、定时先停着，回到阈值 + 2 接着来。锁屏那一半真机按 Win+L 看。
// 最后一段：录音没存完时进、出状态屏，录音要的那份不被撤掉（不真录、不真进状态屏）。
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class KeepAwakeProbe
{
    public const string ArgumentPrefix = "--keep-awake-probe";

    public static bool IsRequested(string[] args)
        => Paths.IsTestProfile && args.Any(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));

    public static string? DirectoryFrom(string[] args)
    {
        var argument = args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (argument is null)
        {
            return null;
        }

        var path = argument.Contains('=') ? argument[(argument.IndexOf('=') + 1)..] : string.Empty;
        return string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-keep-awake-probe") : Path.GetFullPath(path);
    }

    /// <summary>界面线程自己要着的那几位（全机状态里混着别的程序的）：设一次会交回之前那份，再照原样设回去。</summary>
    private static uint Mine()
    {
        var mine = SetThreadExecutionState(0x80000000);
        RecordingSaves.KeepAwake();
        return mine;
    }

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint flags);

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 保持唤醒（PLAN-v20 第 3 批）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        await Task.Delay(1500);
        var settings = SettingsService.Current;
        var features = settings.Features is { } map ? new Dictionary<string, bool>(map) : null;
        var schedule = settings.KeepAwakeSchedule;
        var display = settings.KeepAwakeDisplay;
        var (stopOnLock, stopOnBattery, threshold) = (settings.KeepAwakeStopOnLock, settings.KeepAwakeStopOnLowBattery, settings.KeepAwakeBatteryThreshold);
        // 装成没接电源、剩这么多电（null = 真的电池），当场重算
        void Battery(string? percent)
        {
            Environment.SetEnvironmentVariable("KITTY_FAKE_BATTERY", percent);
            KeepAwakeHost.Evaluate(quiet: true);
        }

        try
        {
            settings.KeepAwakeStopOnLock = settings.KeepAwakeStopOnLowBattery = false;
            SettingsService.Save();
            var before = State();
            report.Append($"开始前系统的执行状态 0x{before:x}（别的程序要着的位会一直在）\n");
            if ((before & 3) != 0)
            {
                report.Append("**开始前别的程序已经要着这些位：挂上 / 撤掉那几步从全机状态上看不出，只说明请求建成了、没出错" +
                              "（日志 keep-awake.request，没有 create-failed / set-failed）。**\n");
            }

            report.Append('\n');
            Check(!KeepAwakeHost.IsRunning, "没添加插件时没在跑");
            Features.Set(Feature.KeepAwake, true);
            await Task.Delay(400);
            Check(KeepAwakeHost.IsRunning && !KeepAwakeHost.IsActive, "添加了插件：在跑、还没开");

            settings.KeepAwakeDisplay = true;
            SettingsService.Save();
            KeepAwakeHost.Begin(DateTime.UtcNow.AddMinutes(2), "2 分钟");
            await Task.Delay(300);
            var on = State();
            Check((on & 3) == 3, $"开一段（屏幕也不熄）：系统要求和屏幕要求都在（0x{on:x}），状态「{KeepAwakeHost.Status()}」");

            settings.KeepAwakeDisplay = false;
            SettingsService.Save();
            await Task.Delay(400);
            var systemOnly = State();
            Check((systemOnly & 1) == 1 && ((systemOnly & 2) == 0 || (before & 2) != 0),
                $"改成只防系统睡：只剩系统要求（0x{systemOnly:x}）");

            KeepAwakeHost.End();
            await Task.Delay(300);
            var off = State();
            Check(!KeepAwakeHost.IsActive && (off & 3) == (before & 3), $"停止：撤掉了（0x{off:x}）");

            KeepAwakeHost.Begin(DateTime.UtcNow.AddSeconds(3), "3 秒");
            await Task.Delay(500);
            Check(KeepAwakeHost.IsActive, "开一段 3 秒");
            await Task.Delay(3500);
            Check(!KeepAwakeHost.IsActive && (State() & 3) == (before & 3), "3 秒后自己到点、撤掉");

            settings.KeepAwakeSchedule = new KeepAwakeSchedule { IsOn = true, Weekdays = Enumerable.Range(1, 7).ToArray(), AllDay = true }.Encode();
            SettingsService.Save();
            await Task.Delay(400);
            Check(KeepAwakeHost.InSchedule && (State() & 1) == 1, $"定时（每天全天）：在时段里、系统要求在，状态「{KeepAwakeHost.Status()}」");
            settings.KeepAwakeSchedule = schedule;
            SettingsService.Save();
            await Task.Delay(400);
            Check(!KeepAwakeHost.InSchedule && (State() & 3) == (before & 3), "定时关掉：出了时段、撤掉");

            // 自动停：电量低（阈值 20%，回差 2 个百分点）
            settings.KeepAwakeStopOnLowBattery = true;
            settings.KeepAwakeBatteryThreshold = 20;
            SettingsService.Save();
            Battery("80");
            KeepAwakeHost.Begin(null, "无限期");
            await Task.Delay(300);
            Check(KeepAwakeHost.IsActive && (State() & 1) == 1, "没接电源、电量 80%：开得了");
            Battery("19");
            await Task.Delay(300);
            Check(!KeepAwakeHost.HasSession && !KeepAwakeHost.IsActive && (State() & 3) == (before & 3),
                $"电量 19%：手动那一段停掉、撤掉，原因「{KeepAwakeHost.Paused?.Reason}」");
            KeepAwakeHost.Begin(null, "无限期");
            Check(!KeepAwakeHost.HasSession, "电量 19%：新开一段不开");
            settings.KeepAwakeSchedule = new KeepAwakeSchedule { IsOn = true, Weekdays = Enumerable.Range(1, 7).ToArray(), AllDay = true }.Encode();
            SettingsService.Save();
            await Task.Delay(400);
            Check(KeepAwakeHost.InSchedule && !KeepAwakeHost.IsActive, $"停着时在时段里也不保持唤醒，状态「{KeepAwakeHost.Status()}」");
            Battery("21");
            Check(!KeepAwakeHost.IsActive, "电量回到 21%：还停着");
            Battery("22");
            Check(KeepAwakeHost.IsActive && KeepAwakeHost.Paused is null, "电量回到 22%：定时接着来");
            Battery(null);
            settings.KeepAwakeStopOnLowBattery = false;
            settings.KeepAwakeSchedule = schedule;
            SettingsService.Save();
            await Task.Delay(400);

            KeepAwakeHost.Begin(null, "无限期");
            await Task.Delay(300);
            Features.Set(Feature.KeepAwake, false);
            await Task.Delay(400);
            Check(!KeepAwakeHost.IsRunning && (State() & 3) == (before & 3), "开着无限期时移除插件：停掉、撤掉");

            // 录制和状态屏在同一个线程上各要各的（R477）：后退出的那个不能把先前那个的撤掉
            var file = RecordingFile.In(directory, audio: true, fragmented: false);
            var saving = RecordingSaves.WaitAsync(file, screen: false);
            await Task.Delay(200);
            Check((Mine() & 3) == 1, $"录音没存完：只要系统不睡（0x{Mine():x}）");
            StatusScreenHost.SetPowerForProbe(StatusPresets.DisplayOn);
            Check((Mine() & 3) == 3, $"再进「屏幕常亮」的状态屏：两样都要（0x{Mine():x}）");
            StatusScreenHost.SetPowerForProbe(string.Empty);
            Check((Mine() & 3) == 1, $"退出状态屏：录音那份还在（0x{Mine():x}）");
            file.Discard();
            file.Settle(empty: true);
            await saving;
            Check((Mine() & 3) == 0, $"录音存完：撤掉（0x{Mine():x}）");
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            KeepAwakeHost.Stop();
            settings.Features = features;
            settings.KeepAwakeSchedule = schedule;
            settings.KeepAwakeDisplay = display;
            (settings.KeepAwakeStopOnLock, settings.KeepAwakeStopOnLowBattery, settings.KeepAwakeBatteryThreshold) = (stopOnLock, stopOnBattery, threshold);
            SettingsService.Save();
        }

        report.Append(failures == 0 ? "\n全部通过。\n" : $"\n{failures} 项不对。\n");
        await File.WriteAllTextAsync(Path.Combine(directory, "report.md"), report.ToString());
        Log.Info($"keep-awake-probe done failures={failures}");
        Environment.Exit(failures == 0 ? 0 : 1);
    }

    /// <summary>系统此刻的执行状态（ES_* 位）。</summary>
    private static unsafe uint State()
    {
        uint state = 0;
        return CallNtPowerInformation(16 /* SystemExecutionState */, null, 0, &state, sizeof(uint)) == 0 ? state : 0xFFFFFFFF;
    }

    [LibraryImport("powrprof.dll")]
    private static unsafe partial int CallNtPowerInformation(int level, void* input, uint inputLength, void* output, uint outputLength);
}
