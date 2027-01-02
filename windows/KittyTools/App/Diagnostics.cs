// 导出诊断包（PLAN-v58，照 mac AppDelegate.exportDiagnostics + App/Diagnostics.swift，4329292c 日志方案 D1 D2）：一个 zip 存到桌面、
// 在资源管理器里选中，不自动上传——用户自己拖进 GitHub 的问题里。里面装什么见 Core DiagnosticsPackage。
// 四个入口：设置 › 关于「导出诊断包…」「反馈问题」、日志窗口、启动器，还有闪退后提示上的按钮（CrashLog.Offer）。
// 界面线程只读屏幕和设置；问系统、拷日志、压缩都在线程池上。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class Diagnostics
{
    /// <summary>
    /// 导出、说一声、选中它。then：导完接着做的（打开反馈页、拷贝崩溃信息），成没成都做，参数是导出来没有。界面线程上调。
    /// </summary>
    public static async Task ExportAsync(Action<bool>? then = null)
    {
        NoticeHost.ShowProgress(T("正在导出诊断包…"), string.Empty, double.NaN, Glyphs.ArchiveFilled);
        var exported = false;
        try
        {
            var info = FeedbackInfo.Environment();
            var screens = ShellLog.Screens();
            var state = ShellLog.Facts();
            var settings = ShellLog.ChangedSettings();
            var menu = ExplorerMenuHost.DiagnosticsState();
            var zip = await Task.Run(() => Write(info, screens, state, settings, menu));
            exported = true;
            Log.Info($"app.diagnostics kb={new FileInfo(zip).Length >> 10} feedback={ShellLog.YesNo(then is not null)}");
            NoticeActions.RevealInExplorer(zip);
            NoticeHost.ShowWith(T("已导出诊断包"), Path.GetFileName(zip), NoticeTone.Success, Glyphs.ArchiveFilled, null, NoticeActions.Reveal(zip));
        }
        catch (Exception ex)
        {
            Log.Error("app.diagnostics-failed", ex);
            NoticeHost.Show(T("没能导出诊断包"), ErrorText.For(ex), NoticeTone.Error);
        }

        then?.Invoke(exported);
    }

    /// <summary>桌面写不进去（重定向到断开的网络盘、被「受控文件夹访问」挡着）就放临时文件夹，照样选中。</summary>
    private static string Write(
        string info, IReadOnlyList<string> screens, IReadOnlyList<string> state, IReadOnlyList<string> settings, IReadOnlyList<string> menu)
    {
        var now = DateTime.Now;
        var name = DiagnosticsPackage.BaseName(now);
        var more = state
            .Append($"windows-search={SearchIndexStatus.Get().Service}")
            .ToList();
        var environment = DiagnosticsPackage.Environment(info, screens, more, settings, menu.Concat(ExplorerMenuHost.Registered()).ToList());
        var crashes = DiagnosticsPackage.Crashes(Recorded(now), FromWindows());
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (desktop.Length > 0)
        {
            try
            {
                return DiagnosticsPackage.Write(desktop, name, Paths.LogsDirectory, environment, crashes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"app.diagnostics-desktop {ex.GetType().Name}");
            }
        }

        return DiagnosticsPackage.Write(Path.GetTempPath(), name, Paths.LogsDirectory, environment, crashes);
    }

    /// <summary>自己记下的闪退（crash-*.log），最近的在前；后台任务没人接的异常进程没退，不算。读不了就不带。</summary>
    private static IReadOnlyList<FeedbackLink.Crash> Recorded(DateTime now)
    {
        try
        {
            return new DirectoryInfo(Paths.LogsDirectory).GetFiles("crash-*.log")
                .Where(file => file.LastWriteTime > now.AddDays(-DiagnosticsPackage.CrashDays))
                .OrderByDescending(file => file.LastWriteTime)
                .Select(file => File.ReadAllText(file.FullName))
                .Where(CrashLogText.EndedProcess)
                .Select(CrashLogText.Parse)
                .OfType<FeedbackLink.Crash>()
                .Take(DiagnosticsPackage.MaxCrashes)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"app.crash-files {ex.GetType().Name}");
            return Array.Empty<FeedbackLink.Crash>();
        }
    }

    /// <summary>
    /// 系统「应用程序」日志里本程序的崩溃：原生崩溃（访问违例、快速失败）自己来不及记，只有那里有。用系统自带的 wevtutil 读（普通权限能读），
    /// 5 秒没读完、读不到就不带。
    /// </summary>
    private static IReadOnlyList<string> FromWindows()
    {
        var exe = Path.GetFileName(Paths.ExecutablePath);
        try
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "wevtutil.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            };
            var recent = $"TimeCreated[timediff(@SystemTime) <= {DiagnosticsPackage.CrashDays * 86_400_000L}]";
            start.ArgumentList.Add("qe");
            start.ArgumentList.Add("Application");
            start.ArgumentList.Add($"/q:*[System[Provider[@Name='Application Error'] and EventID=1000 and {recent}] and EventData[Data='{exe}']]");
            start.ArgumentList.Add("/f:xml");
            start.ArgumentList.Add("/e:Events");
            start.ArgumentList.Add("/rd:true");
            start.ArgumentList.Add($"/c:{DiagnosticsPackage.MaxCrashes}");
            using var process = Process.Start(start);
            if (process is null)
            {
                return Array.Empty<string>();
            }

            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(5000))
            {
                process.Kill();
                Log.Warn("app.system-crashes timeout");
                return Array.Empty<string>();
            }

            return DiagnosticsPackage.SystemCrashes(output.Result, exe);
        }
        catch (Exception ex)
        {
            Log.Warn($"app.system-crashes {ex.GetType().Name}");
            return Array.Empty<string>();
        }
    }
}
