// 诊断包（PLAN-v58，照 mac App/Diagnostics.swift，4329292c 日志方案 D1）：一个 zip，里面一个同名文件夹装三样——logs\（kitty-*.log，
// 只抄四列的新格式的行：0.6.0 及以前写的旧行里有带账户名的路径和异常原话，而这个包是要贴到公开的问题里的）、
// environment.txt（环境信息、每块屏、这台电脑的状态、资源管理器右键登记的情况、改过的设置）、crashes.txt（最近 7 天最多 5 次闪退的摘要，加上系统「Application Error」
// 事件里记的：没有托管异常的崩溃只有那里看得到）。不带 crash-*.log 原文：最后一行是异常原话，可能有路径和用户的字。
// 文件里的标题写英文：给开发者看的，不翻。这里只拼字、读事件、写 zip（只碰传进来的文件夹），配单测 DiagnosticsPackageTests；
// 什么时候导、存到哪、收哪些东西在 App/Diagnostics.cs。
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace KittyTools.Core;

public static class DiagnosticsPackage
{
    /// <summary>闪退只收最近几天的、最多几次（mac CrashReport.recent 同）。</summary>
    public const int CrashDays = 7;

    public const int MaxCrashes = 5;

    /// <summary>包的名字（不带 .zip，里面的文件夹同名）：「Kitty Tools 诊断 2026-12-14 1530」。</summary>
    public static string BaseName(DateTime now) => T("Kitty Tools 诊断 {0}", now.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture));

    /// <summary>environment.txt（mac environmentText）：环境信息那几行，下面每组一个标题、一行一样。explorerMenu 空着就没有那一节。</summary>
    public static string Environment(
        string info, IReadOnlyList<string> screens, IReadOnlyList<string> state, IReadOnlyList<string> settings, IReadOnlyList<string>? explorerMenu = null)
        => string.Join('\n', new[] { info, string.Empty, "Screens:" }
            .Concat(screens)
            .Append(string.Empty).Append("State:").Concat(state)
            .Concat(explorerMenu is { Count: > 0 } ? explorerMenu.Prepend("Explorer menu:").Prepend(string.Empty) : Array.Empty<string>())
            .Append(string.Empty).Append($"Changed settings ({settings.Count}):").Concat(settings)) + "\n";

    /// <summary>
    /// 「Explorer menu」一节里从注册表查到的（PLAN-v76，mac finderExtensionLines）：三处各登记了几项、几条命令，命令指着的是正在跑的这个、别的一份、
    /// 还是已经不在了的（便携版挪了文件夹、删了旧的），别的名字的（Dev 版、自检留下的）几项。只有种类和数字：命令行里有路径和账户名，不往外写。
    /// </summary>
    public static IReadOnlyList<string> ExplorerMenu(IReadOnlyList<MenuEntry> found, string exe, Func<string, bool> exists)
    {
        var ours = found.Where(entry => entry.Ours).ToList();
        var targets = ours.SelectMany(entry => entry.Commands).Select(ExplorerMenuRules.CommandExe).ToList();
        var self = targets.Count(target => string.Equals(target, exe, StringComparison.OrdinalIgnoreCase));
        var missing = targets.Count(target => target is null || !exists(target));
        return Enum.GetValues<ExplorerMenuRules.Context>()
            .Select(place => $"{place.ToString().ToLowerInvariant()}: {ours.Count(entry => entry.Place == place)} entries, " +
                $"{ours.Where(entry => entry.Place == place).Sum(entry => entry.Commands.Count)} commands")
            .Append($"commands point to: this app {self}, missing {missing}, another copy {targets.Count - self - missing}")
            .Append($"entries under other Kitty Tools names: {found.Count - ours.Count}")
            .ToList();
    }

    /// <summary>
    /// crashes.txt（mac crashText）：一次闪退一段——「异常 · 那一版」和前几帧，段与段空一行；后面接系统记下的，一次一行。
    /// </summary>
    public static string Crashes(IReadOnlyList<FeedbackLink.Crash> recorded, IReadOnlyList<string> system)
    {
        if (recorded.Count == 0 && system.Count == 0)
        {
            return $"No crashes in the last {CrashDays} days.\n";
        }

        var parts = recorded.Select(crash => string.Join('\n', crash.Frames.Prepend($"{crash.Exception} · {crash.Version}"))).ToList();
        if (system.Count > 0)
        {
            parts.Add(string.Join('\n', system.Prepend("Recorded by Windows (Application Error):")));
        }

        return string.Join("\n\n", parts) + "\n";
    }

    /// <summary>
    /// 系统「应用程序」日志里的崩溃（Application Error，编号 1000；wevtutil … /f:xml /e:Events 的输出）→ 一次一行：时刻、那一版、
    /// 出错的模块和它的版本、异常代码、偏移。字段按顺序认（0 程序 1 版本 3 模块 4 模块版本 6 异常代码 7 偏移，Windows 10 没有字段名）；
    /// 10、11 是程序和模块的完整路径，不要。只收 exe 自己的；读不懂的给空的。
    /// </summary>
    public static IReadOnlyList<string> SystemCrashes(string xml, string exe)
    {
        var found = new List<string>();
        var data = new List<string>();
        var time = string.Empty;
        try
        {
            using var text = new StringReader(xml);
            using var reader = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var more = reader.Read();
            while (more)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Event")
                {
                    data.Clear();
                    time = string.Empty;
                }
                else if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "TimeCreated")
                {
                    time = LocalTime(reader.GetAttribute("SystemTime"));
                }
                else if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "Data")
                {
                    // 读完就停在 </Data> 后面那个节点上，不用再往前走一步
                    data.Add(reader.ReadElementContentAsString());
                    continue;
                }
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "Event" && data.Count > 7 &&
                    string.Equals(data[0], exe, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add($"{time} · {data[1]} · {data[3]} {data[4]} · {data[6]} at {data[7]}");
                }

                more = reader.Read();
            }
        }
        catch (XmlException)
        {
            // 写到一半（超时停掉的）：前面读出来的照用
        }

        return found;
    }

    /// <summary>
    /// 打包，返回 zip 的完整路径。logs 里只拿 kitty-*.log（写日志的那一头开着今天那份，要共享着读）；同名的已经有了（一分钟里导了两次）加个号；
    /// 写到一半出错时不留半个包。在线程池里调。
    /// </summary>
    public static string Write(string folder, string name, string logs, string environment, string crashes)
    {
        var path = Path.Combine(folder, name + ".zip");
        for (var copy = 2; File.Exists(path); copy++)
        {
            path = Path.Combine(folder, $"{name} {copy}.zip");
        }

        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (file)
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                foreach (var log in Directory.Exists(logs) ? Directory.GetFiles(logs, "kitty-*.log") : Array.Empty<string>())
                {
                    AddLog(zip, $"{name}/logs/{Path.GetFileName(log)}", log);
                }

                AddText(zip, $"{name}/environment.txt", environment);
                AddText(zip, $"{name}/crashes.txt", crashes);
            }
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        return path;
    }

    private static void AddLog(ZipArchive zip, string entryName, string log)
    {
        FileStream source;
        try
        {
            source = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 刚好过期清掉了、被别的程序锁着：少这一份，别的照带
            return;
        }

        // 升级那天新旧两种行在同一个文件里，只能一行一行筛
        using var reader = new StreamReader(source);
        using var writer = new StreamWriter(zip.CreateEntry(entryName).Open());
        while (reader.ReadLine() is { } line)
        {
            if (LogLine.IsCurrent(line))
            {
                writer.WriteLine(line);
            }
        }
    }

    private static void AddText(ZipArchive zip, string entryName, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(entryName).Open(), Encoding.UTF8);
        writer.Write(content);
    }

    private static string LocalTime(string? utc)
        => DateTimeOffset.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            ? time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : "?";
}
