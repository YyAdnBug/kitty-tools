// 启动器打开东西的几种方式（PLAN-v9-launcher K2 / K9 / D7）：交给系统打开（ShellExecute）、以管理员身份运行、
// 在资源管理器中显示、用别的浏览器打开（注册表 StartMenuInternet 里登记了的、去掉默认的那个；mac 的 ⌘↩ 和「用 X 打开」）、
// 系统的「打开方式」对话框（SHOpenWithDialog）、移到回收站（能从回收站放回，不二次确认；PLAN-v30 起提示上能「撤销」：按删除记录挪回原处）、
// 在资源管理器里搜索（search-ms:）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Win32;

namespace KittyTools;

internal sealed record BrowserApp(string Name, string ExePath);

/// <summary>移到回收站的一项（PLAN-v30 §2）：原来的路径、回收站里的删除记录（$I）和东西本身（$R）。</summary>
internal sealed record RecycledItem(string Original, string Info, string Data);

internal static partial class LauncherOpeners
{
    /// <summary>用户在 UAC 框里点了「否」时 Start 返回的这一句（以管理员身份运行时调用方认出它就不提示）。</summary>
    public static string Cancelled => T("已取消");

    /// <summary>交给系统打开（应用、文件、网址、ms-settings:）。打不开返回给用户看的原因。</summary>
    public static string? Start(string target, string? verb = null)
    {
        try
        {
            var info = new ProcessStartInfo(target) { UseShellExecute = true };
            // 便携软件按当前目录找配置（PLAN-v18 §6 A6）：exe 在它自己的目录里启动；.lnk 不管（快捷方式自己写了起始位置）
            if (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(target) is { Length: > 0 } directory)
            {
                info.WorkingDirectory = directory;
            }
            if (verb is not null)
            {
                info.Verb = verb;
            }

            Process.Start(info);
            return null;
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // 用户在 UAC 框里点了「否」。
            return Cancelled;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.start-failed {ex.GetType().Name}");
            return verb == "runas" ? T("没能以管理员身份运行") : T("系统打不开它");
        }
    }

    public static void Reveal(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.reveal-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 在终端中打开（PLAN-v26 L2）：Windows 终端（wt.exe -d，装了才有）在那个文件夹开一个标签；没装就开 PowerShell，起始目录是它。
    /// 成功返回 null，不然是一句原因。
    /// </summary>
    public static string? OpenTerminal(string folder)
    {
        // 「C:\」末尾的反斜杠会把 wt 的引号吃掉：去掉末尾分隔符，根目录写成「C:\.」
        var trimmed = Path.TrimEndingDirectorySeparator(folder);
        var directory = trimmed.EndsWith(':') ? trimmed + @"\." : trimmed;
        try
        {
            var terminal = new ProcessStartInfo("wt.exe") { UseShellExecute = false };
            terminal.ArgumentList.Add("-d");
            terminal.ArgumentList.Add(directory);
            Process.Start(terminal)?.Dispose();
            return null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // 没装 Windows 终端：退到 PowerShell
        }

        try
        {
            Process.Start(new ProcessStartInfo("powershell.exe") { UseShellExecute = true, WorkingDirectory = folder })?.Dispose();
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.terminal-failed {ex.GetType().Name}");
            return T("系统打不开终端");
        }
    }

    /// <summary>Alt+Enter：在资源管理器里按文件名搜（mac ⌥↩ 在访达里用聚焦搜索），从用户文件夹开始。</summary>
    public static bool SearchInExplorer(string text)
    {
        try
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var uri = $"search-ms:query={Uri.EscapeDataString(text)}&crumb=location:{Uri.EscapeDataString(home)}";
            Process.Start(new ProcessStartInfo("explorer.exe", uri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.explorer-search-failed {ex.GetType().Name}");
            return false;
        }
    }

    private static List<BrowserApp>? _browsers;

    /// <summary>每次呼出清一次（这期间装 / 卸了浏览器的，下次呼出就对了）。</summary>
    public static void ForgetBrowsers() => _browsers = null;

    /// <summary>默认浏览器以外登记了的浏览器（mac otherBrowsers）。ponytail：按 exe 路径去重；登记了却已经卸掉的跳过。</summary>
    public static IReadOnlyList<BrowserApp> OtherBrowsers()
    {
        if (_browsers is { } cached)
        {
            return cached;
        }

        var result = new List<BrowserApp>();
        try
        {
            var defaultProgId = Registry.CurrentUser
                .OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice")
                ?.GetValue("ProgId") as string;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var clients = hive.OpenSubKey(@"SOFTWARE\Clients\StartMenuInternet");
                if (clients is null)
                {
                    continue;
                }

                foreach (var name in clients.GetSubKeyNames())
                {
                    using var key = clients.OpenSubKey(name);
                    var command = key?.OpenSubKey(@"shell\open\command")?.GetValue(null) as string;
                    var exe = ExeOf(command);
                    // Windows 11 上 IE 还登记着，但打开它会跳到 Edge：不算一个浏览器。
                    if (exe is null || !File.Exists(exe) || !seen.Add(exe) ||
                        Path.GetFileName(exe).Equals("iexplore.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var progId = key?.OpenSubKey(@"Capabilities\URLAssociations")?.GetValue("https") as string;
                    if (defaultProgId is not null && string.Equals(progId, defaultProgId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var display = key?.GetValue(null) as string;
                    result.Add(new BrowserApp(string.IsNullOrWhiteSpace(display) ? name : display, exe));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.browsers-list-failed {ex.GetType().Name}");
        }

        _browsers = result;
        return result;
    }

    /// <summary>注册表里的命令行（"C:\…\chrome.exe" --flag）→ exe 路径。</summary>
    private static string? ExeOf(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var text = command.Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            return end > 1 ? text[1..end] : null;
        }

        var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? text[..(exe + 4)] : null;
    }

    public static string? OpenWith(BrowserApp browser, string url)
    {
        try
        {
            var info = new ProcessStartInfo(browser.ExePath) { UseShellExecute = false };
            info.ArgumentList.Add(url);
            Process.Start(info);
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.open-with-failed {ex.GetType().Name}");
            return T("「{0}」打不开它", browser.Name);
        }
    }

    /// <summary>系统的「打开方式」对话框（D7：不像 mac 那样列 5 个应用）。</summary>
    public static void ShowOpenWith(string path)
    {
        var info = new OpenAsInfo
        {
            File = Marshal.StringToHGlobalUni(path),
            Class = IntPtr.Zero,
            // OAIF_ALLOW_REGISTRATION | OAIF_EXEC
            Flags = 0x1 | 0x4,
        };
        try
        {
            var result = SHOpenWithDialog(IntPtr.Zero, ref info);
            if (result != 0 && result != unchecked((int)0x800704C7))
            {
                Log.Warn($"launcher.open-with-dialog-failed 0x{result:X8}");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(info.File);
        }
    }

    /// <summary>
    /// 移到回收站（能放回，同 mac 不二次确认）；成功返回 null，否则原因。U 盘、网络文件夹没有回收站，那个接口会一声不出地直接删掉：先看，
    /// 没有就不删（PLAN-v76）。
    /// ponytail: 固定的盘上把回收站设成「不移到回收站」、或者东西大得放不下时，系统照样直接删
    /// </summary>
    public static string? Recycle(string path)
    {
        if (!HasBin(path))
        {
            return T("这块盘没有回收站");
        }

        try
        {
            if (Directory.Exists(path))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                    path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            else
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                    path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }

            return File.Exists(path) || Directory.Exists(path) ? T("它还在原处（可能正被别的程序打开着）") : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.recycle-failed {ex.GetType().Name}");
            return ex is UnauthorizedAccessException ? L10n.Id("launcher.noPermission", "没有权限") : T("它可能正被别的程序打开着");
        }
    }

    /// <summary>这个路径所在的盘有没有回收站：看盘的种类，不碰盘。</summary>
    internal static bool HasBin(string path)
    {
        try
        {
            return Path.GetPathRoot(path) is { Length: > 0 } root && new DriveInfo(root).DriveType is DriveType.Fixed or DriveType.Ram;
        }
        catch (ArgumentException)
        {
            // \\服务器\共享：不是盘符
            return false;
        }
    }

    /// <summary>
    /// Ctrl+K 里给不给「移到回收站」（PLAN-v30 §3，mac canTrash）：盘根、Windows / Program Files / ProgramData 里面的、用户文件夹和桌面、文档、下载这些
    /// 系统文件夹本身不给（路径模式能选中整个文件夹）。规则在 Core RecycleRecord.CanRecycle。
    /// </summary>
    public static bool CanRecycle(string path) => Core.RecycleRecord.CanRecycle(path, KeptFolders.Value, SystemTrees.Value);

    /// <summary>
    /// 资源管理器右键「移动到 ▸」给不给移（mac FileMoves.protection）：只拦盘根、系统的几棵树和用户文件夹、桌面这些本身，它们里面的不拦
    /// （没权限的系统自己会拒绝）。
    /// </summary>
    public static bool CanMove(string path) => Core.RecycleRecord.CanRecycle(path, KeptFolders.Value.Concat(SystemTrees.Value), Array.Empty<string>());

    private static readonly Lazy<string[]> KeptFolders = new(() =>
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var appData = Path.Combine(profile, "AppData");
        return new[]
        {
            profile,
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(profile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            appData,
            Path.Combine(appData, "Local"),
            Path.Combine(appData, "LocalLow"),
            Path.Combine(appData, "Roaming"),
        };
    });

    private static readonly Lazy<string[]> SystemTrees = new(() => new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    });

    /// <summary>
    /// 移到回收站，再在回收站的删除记录里找回它（PLAN-v30 §2：提示上的「撤销」用，照 mac 第五轮体检 U5①）。
    /// recycled 是 null = 删成了但找不到记录（东西太大被直接删了、记录读不出来），这时不给「撤销」。
    /// </summary>
    public static string? Recycle(string path, out RecycledItem? recycled)
    {
        recycled = null;
        var since = DateTime.UtcNow.AddSeconds(-2);
        if (Recycle(path) is { } problem)
        {
            return problem;
        }

        recycled = FindRecycled(path, since);
        Log.Info($"launcher.recycle undo={recycled is not null}");
        return null;
    }

    /// <summary>
    /// 在这块盘的回收站（&lt;盘&gt;\$Recycle.Bin\&lt;用户 SID&gt;\）里找刚才删的那一条：只读 since 之后写的 $I 记录（回收站里东西再多也只读几个），
    /// 原路径对上的最新一条（Core RecycleRecord.Pick）。
    /// </summary>
    private static RecycledItem? FindRecycled(string path, DateTime sinceUtc)
    {
        try
        {
            var full = Path.GetFullPath(path).TrimEnd('\\');
            var root = Path.GetPathRoot(full);
            var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
            if (string.IsNullOrEmpty(root) || sid is null)
            {
                return null;
            }

            var bin = new DirectoryInfo(Path.Combine(root, "$Recycle.Bin", sid));
            if (!bin.Exists)
            {
                return null;
            }

            var records = new List<(string, Core.RecycleRecord.Entry)>();
            foreach (var info in bin.EnumerateFiles("$I*"))
            {
                // 记录只有几百字节；大得离谱的不是记录
                if (info.LastWriteTimeUtc >= sinceUtc && info.Length <= 70_000 &&
                    Core.RecycleRecord.Parse(File.ReadAllBytes(info.FullName)) is { } entry)
                {
                    records.Add((info.Name, entry));
                }
            }

            return Core.RecycleRecord.Pick(records, full, sinceUtc) is { } name
                ? new RecycledItem(full, Path.Combine(bin.FullName, name), Path.Combine(bin.FullName, Core.RecycleRecord.DataName(name)!))
                : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.recycle-record-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>
    /// 「撤销」（PLAN-v30 §2，mac putBack）：把回收站里的那一项挪回原处、删掉删除记录（同回收站的「还原」）。
    /// 原处又有了同名的不覆盖；成功给 null，否则给用户看的原因。
    /// </summary>
    public static string? PutBack(RecycledItem item)
    {
        var isFolder = Directory.Exists(item.Data);
        if (Core.RecycleRecord.PutBackProblem(
                originalTaken: File.Exists(item.Original) || Directory.Exists(item.Original),
                stillInBin: isFolder || File.Exists(item.Data),
                parentExists: Path.GetDirectoryName(item.Original) is { } parent && Directory.Exists(parent)) is { } problem)
        {
            return problem;
        }

        try
        {
            // 同一块盘上，挪就是改名
            if (isFolder)
            {
                Directory.Move(item.Data, item.Original);
            }
            else
            {
                File.Move(item.Data, item.Original, overwrite: false);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.put-back-failed {ex.GetType().Name}");
            return File.Exists(item.Original) || Directory.Exists(item.Original) ? T("原处已经有同名的了，没有覆盖") : T("原来的文件夹写不了");
        }

        try
        {
            File.Delete(item.Info);
        }
        catch (Exception ex)
        {
            // 记录删不掉：回收站里会剩一条点不开的空记录，下次清空时没了
            Log.Warn($"launcher.put-back-record {ex.GetType().Name}");
        }

        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenAsInfo
    {
        public IntPtr File;
        public IntPtr Class;
        public int Flags;
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenWithDialog(IntPtr parent, ref OpenAsInfo info);
}
