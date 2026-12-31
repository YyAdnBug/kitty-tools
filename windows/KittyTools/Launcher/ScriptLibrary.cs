// 脚本命令从哪来（PLAN-v18 L1，mac ScriptLibrary.swift）：数据目录里的默认文件夹 scripts，加上自己添加的文件夹（设置
// LauncherScriptFolders，这台电脑自己的路径，不导出；只读、不扫子文件夹）。自带的（D8）是 Core BuiltinTools，接在 Scripts 后面。
// 每次呼出启动器在后台重读一遍（几个小文件的开头，几毫秒；另加的文件夹可能在网络盘上，碰它的都不在界面线程），读完换上、
// 通知启动器按新的重搜；读的时候再要就这一遍读完再读一遍。读不成的记下原因（设置页列出来）。
// 几个文件夹各读各的，读完一个换上一个（PLAN-v69，mac cabaef73）：断了的网络盘上那个一直不回来，别的照样更新，它那几条留着上一次的。
// 不经过启动器就跑脚本的（快捷键、鼠标键、主界面格子、右键菜单）：刚重新打开时这里是空的，都等 RefreshAsync 读到那条再跑（ScriptWaits）。
// 写了 @kitty.finder 的是右键脚本（FinderScripts）：列在资源管理器右键里，不进启动器、命令表、鼠标键这些。
// 下载来的（:Zone.Identifier）先不给跑，第一次在启动器里看全文；它的网址图标、脚本文件夹外面的图片不用（能当信标）。
// 从剪贴板新建先看全文（ScriptTextWindow.ReviewNew），存进默认文件夹；默认文件夹第一次建时放两个样板（第 8 批）。
// ponytail: 每次呼出都整个重读，不比修改时间；脚本多到几百个、或文件夹在很慢的网络盘上时，改成按修改时间认。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class ScriptLibrary
{
    public sealed record Problem(string Path, ScriptProblem Kind);

    /// <summary>一个文件夹读到的一份。</summary>
    private sealed record Reading(
        List<ScriptCommand> Scripts, List<Problem> Problems, Dictionary<string, (DateTime Modified, byte[] Bytes)> Images);

    private static readonly object Gate = new();
    private static IReadOnlyList<ScriptCommand> _scripts = Array.Empty<ScriptCommand>();
    private static IReadOnlyList<ScriptCommand> _finder = Array.Empty<ScriptCommand>();
    private static IReadOnlyList<Problem> _problems = Array.Empty<Problem>();

    /// <summary>要读哪几个（最近一次 Refresh 时的）；下面几样都按文件夹记，动它们要拿着 Gate。</summary>
    private static IReadOnlyList<string> _folders = Array.Empty<string>();
    private static readonly Dictionary<string, Reading> Readings = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Task> Reads = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>读的时候又要读的（刚加了文件夹、导入、确认过）：这一遍读完再读一遍。</summary>
    private static readonly HashSet<string> Again = new(StringComparer.OrdinalIgnoreCase);
    private static DispatcherQueue? _dispatcher;

    /// <summary>读完换上之后（在界面线程上）：启动器开着时重搜、设置页重画。</summary>
    public static event Action? Changed;

    /// <summary>默认文件夹读过一遍了（另加的可能一直不回来，不等它们）。</summary>
    public static bool IsLoaded { get; private set; }

    /// <summary>另加的文件夹也都读过了：有一个卡着（断开的网络盘）就一直不是，给脚本设的快捷键先都注册着。</summary>
    public static bool IsComplete { get; private set; }

    public static string DefaultFolder => Path.Combine(Paths.DataDirectory, "scripts");

    /// <summary>自己的脚本在前，自带的命令（PLAN-v18 D8，BuiltinTools）在后：同一个关键词时用自己的。</summary>
    public static IReadOnlyList<ScriptCommand> Scripts
    {
        get
        {
            lock (Gate)
            {
                return _scripts.Concat(BuiltinTools.Commands).ToList();
            }
        }
    }

    /// <summary>写了 @kitty.finder 的（关着的也在；开没开看 LauncherCommandKeys.Settings）。</summary>
    public static IReadOnlyList<ScriptCommand> FinderScripts
    {
        get
        {
            lock (Gate)
            {
                return _finder;
            }
        }
    }

    public static IReadOnlyList<Problem> Problems
    {
        get
        {
            lock (Gate)
            {
                return _problems;
            }
        }
    }

    /// <summary>默认文件夹在前，再是自己加的（去重）。</summary>
    public static IReadOnlyList<string> Folders
        => new[] { DefaultFolder }.Concat(SettingsService.Current.LauncherScriptFolders ?? new List<string>())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>读完了、一个自己的脚本都没有（自带的不算）：设置里出「还没有自己的脚本」那一行。</summary>
    public static bool HasNoOwnScripts => IsLoaded && FinderScripts.Count == 0 && Scripts.All(script => script.IsBundled);

    /// <summary>默认文件夹，没有就建；第一次建的时候放两个样板（查天气、数字数，PLAN-v18 D8「另带 1–2 个 .ps1」）。</summary>
    public static string EnsureDefaultFolder() => EnsureFolder(DefaultFolder);

    /// <summary>同上，文件夹由调用方给（脚本自检在临时目录里验）。</summary>
    public static string EnsureFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
            foreach (var (name, text) in new[] { (ScriptTemplates.ExampleName, ScriptTemplates.Example), (ScriptTemplates.CountExampleName, ScriptTemplates.CountExample) })
            {
                try
                {
                    File.WriteAllBytes(Path.Combine(folder, name), ScriptTemplates.Bytes(text + "\n", ScriptLanguage.PowerShell));
                }
                catch (Exception ex)
                {
                    Log.Warn($"script.sample-failed {ex.GetType().Name}");
                }
            }
        }

        return folder;
    }

    /// <summary>存一段脚本（新建、从剪贴板新建、用例子新建）：默认文件夹里起一个没用过的名字；返回路径，写不进去是 null。</summary>
    public static string? Save(string text, string name, ScriptLanguage language)
    {
        try
        {
            var folder = EnsureDefaultFolder();
            var path = Path.Combine(folder, ScriptTemplates.FreeName(name, candidate => File.Exists(Path.Combine(folder, candidate))));
            File.WriteAllBytes(path, ScriptTemplates.Bytes(text, language));
            Refresh();
            return path;
        }
        catch (Exception ex)
        {
            Log.Warn($"script.save-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>用编辑器打开：文件自己的「编辑」（.ps1 默认是记事本或 ISE），没有就用记事本。不用「打开」——.ps1 / .cmd 双击就跑了。</summary>
    public static void Edit(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true, Verb = "edit" });
        }
        catch (Exception)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe") { ArgumentList = { path }, UseShellExecute = false });
            }
            catch (Exception ex)
            {
                Log.Warn($"script.edit-failed {ex.GetType().Name}");
            }
        }
    }

    /// <summary>装了 Python 启动器（py.exe）：Windows 目录、用户装的 Launcher 目录、PATH 里找。</summary>
    public static bool PythonAvailable()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "py.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Python\Launcher\py.exe"),
        }.Concat((ScriptRunner.RegistryPath() ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder.Trim(), "py.exe")));
        return candidates.Any(File.Exists);
    }

    /// <summary>后台重读一遍（脚本命令关着时不读）；哪个文件夹正在读，它就不重复起、读完再读一遍。</summary>
    public static void Refresh()
    {
        _dispatcher ??= DispatcherQueue.GetForCurrentThread();
        if (!SettingsService.Current.LauncherScripts)
        {
            return;
        }

        var folders = Folders;
        lock (Gate)
        {
            _folders = folders;
            foreach (var folder in folders)
            {
                if (!Load(folder))
                {
                    Again.Add(folder);
                }
            }
        }
    }

    /// <summary>
    /// 重读（正在读的那几个就等那一遍）、等读完，最多等 limit；要的已经读到了（isReady）就不等别的文件夹。给 false = 还有没读完的
    /// （在断开的网络盘上），那一遍接着读。.NET 的计时器不算睡着的时间：等的时候合了盖，醒来不会马上当成没反应。在界面线程上调。
    /// </summary>
    public static async Task<bool> RefreshAsync(TimeSpan limit, Func<bool> isReady)
    {
        _dispatcher ??= DispatcherQueue.GetForCurrentThread();
        if (!SettingsService.Current.LauncherScripts)
        {
            return true;
        }

        var folders = Folders;
        lock (Gate)
        {
            _folders = folders;
            foreach (var folder in folders)
            {
                Load(folder);
            }
        }

        var deadline = Task.Delay(limit);
        while (true)
        {
            Task[] reads;
            lock (Gate)
            {
                reads = folders.Select(folder => Reads.GetValueOrDefault(folder)).OfType<Task>().ToArray();
            }

            if (reads.Length == 0)
            {
                return true;
            }

            if (isReady() || deadline.IsCompleted)
            {
                return false;
            }

            await Task.WhenAny(reads.Append(deadline));
        }
    }

    /// <summary>起一遍（拿着 Gate 时调）；已经在读给 false。</summary>
    private static bool Load(string folder)
    {
        if (Reads.ContainsKey(folder))
        {
            return false;
        }

        Reads[folder] = Task.Run(() => Read(folder));
        return true;
    }

    private static void Read(string folder)
    {
        while (true)
        {
            Reading reading;
            try
            {
                var (scripts, problems) = Scan(new[] { folder }, PythonAvailable());
                Dictionary<string, (DateTime Modified, byte[] Bytes)> known;
                lock (Gate)
                {
                    known = _images;
                }

                reading = new Reading(scripts, problems, ReadImages(scripts, known));
            }
            catch (Exception ex)
            {
                Log.Warn($"script.read-failed {ex.GetType().Name}");
                reading = new Reading(new List<ScriptCommand>(), new List<Problem>(), new Dictionary<string, (DateTime Modified, byte[] Bytes)>());
            }

            bool changed;
            bool again;
            lock (Gate)
            {
                Readings[folder] = reading;
                changed = Publish();
                again = Again.Remove(folder);
                if (!again)
                {
                    Reads.Remove(folder);
                }
            }

            if (changed)
            {
                _dispatcher?.TryEnqueue(() => Changed?.Invoke());
            }

            if (!again)
            {
                return;
            }
        }
    }

    /// <summary>
    /// 把现有的几份合起来换上（拿着 Gate 时调）：默认文件夹、自己加的按顺序，同一个文件只留靠前的那条。有变化、几个文件夹第一遍都读完时给 true：
    /// 没读过时先注册着的脚本快捷键要按真有的收一遍。
    /// </summary>
    private static bool Publish()
    {
        var scripts = new List<ScriptCommand>();
        var finder = new List<ScriptCommand>();
        var problems = new List<Problem>();
        var images = new Dictionary<string, (DateTime Modified, byte[] Bytes)>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reading in _folders.Select(folder => Readings.GetValueOrDefault(folder)).OfType<Reading>())
        {
            foreach (var script in reading.Scripts.Where(script => seen.Add(script.Path)))
            {
                (script.Finder is null ? scripts : finder).Add(script);
            }

            problems.AddRange(reading.Problems.Where(problem => seen.Add(problem.Path)));
            foreach (var (path, image) in reading.Images)
            {
                images[path] = image;
            }
        }

        var loaded = _folders.Count > 0 && Readings.ContainsKey(_folders[0]);
        var complete = _folders.All(Readings.ContainsKey);
        var changed = loaded != IsLoaded || complete != IsComplete ||
                      !scripts.SequenceEqual(_scripts) || !finder.SequenceEqual(_finder) || !problems.SequenceEqual(_problems) ||
                      images.Count != _images.Count || images.Any(pair => !_images.TryGetValue(pair.Key, out var old) || old.Modified != pair.Value.Modified);
        _scripts = scripts;
        _finder = finder;
        _problems = problems;
        _images = images;
        IsLoaded = loaded;
        IsComplete = complete;
        return changed;
    }

    /// <summary>读几个文件夹的顶层（不进子文件夹）：一个文件一条命令，读不成的记原因。</summary>
    public static (List<ScriptCommand> Scripts, List<Problem> Problems) Scan(IEnumerable<string> folders, bool python)
    {
        var scripts = new List<ScriptCommand>();
        var problems = new List<Problem>();
        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(folder).OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex)
            {
                Log.Warn($"script.scan-failed {ex.GetType().Name}");
                continue;
            }

            foreach (var file in files)
            {
                string head;
                try
                {
                    head = ReadHead(file);
                }
                catch (Exception)
                {
                    if (ScriptCommand.InterpreterFor(file, true) is not null)
                    {
                        problems.Add(new Problem(file, ScriptProblem.Unreadable));
                    }

                    continue;
                }

                switch (ScriptCommand.Parse(head, file, python))
                {
                    case null:
                        break;
                    case { Problem: { } problem }:
                        problems.Add(new Problem(file, problem));
                        break;
                    case { Script: { } script }:
                        var downloaded = ScriptRunner.IsDownloaded(file);
                        scripts.Add(downloaded ? DropUntrustedIcons(script) with { IsDownloaded = true } : script);
                        break;
                }
            }
        }

        return (scripts, problems);
    }

    /// <summary>开头最多 8 KB。</summary>
    private static string ReadHead(string path)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[ScriptCommand.HeaderBytes];
        return Decode(buffer.AsSpan(0, stream.Read(buffer, 0, buffer.Length)));
    }

    /// <summary>脚本文件的字节 → 字：带 BOM 的按 BOM，合法的 UTF-8 按 UTF-8，不然按系统的 ANSI 代码页（GBK）；认不出的字节是「\uFFFD」。</summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0xFF, 0xFE }))
        {
            return Encoding.Unicode.GetString(bytes[2..]);
        }

        if (ScriptLaunch.LooksUtf8(bytes) || !bytes.ContainsAnyInRange((byte)0x80, (byte)0xFF))
        {
            return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
        }

        return Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage, EncoderFallback.ReplacementFallback,
            new DecoderReplacementFallback("\uFFFD")).GetString(bytes);
    }

    /// <summary>这条脚本此刻用的图标：深色下有 iconDark 用它（PLAN-v20 L1）。</summary>
    public static ScriptIcon? IconFor(ScriptCommand script)
        => Theme.EffectiveTheme == Microsoft.UI.Xaml.ElementTheme.Dark && script.IconDark is { } dark ? dark : script.Icon;

    private static Dictionary<string, (DateTime Modified, byte[] Bytes)> _images = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 头部 icon 写的图片（png / jpg / ico / bmp…）给启动器那一行（PLAN-v20 L1）：和脚本同一趟在后台读好的，这里只查，不碰盘
    /// （脚本文件夹可能在断了的网络盘上）。没有、超过 1 MB、读不了的是 null（行上照旧画脚本图标）。
    /// </summary>
    public static byte[]? ImageBytes(string path)
    {
        lock (Gate)
        {
            return _images.TryGetValue(path, out var image) ? image.Bytes : null;
        }
    }

    /// <summary>后台：各脚本的图片（亮、暗两张都要）；修改时间没变的用上一趟读的。</summary>
    private static Dictionary<string, (DateTime Modified, byte[] Bytes)> ReadImages(
        List<ScriptCommand> scripts, Dictionary<string, (DateTime Modified, byte[] Bytes)> known)
    {
        var images = new Dictionary<string, (DateTime Modified, byte[] Bytes)>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in scripts.SelectMany(script => new[] { script.Icon, script.IconDark }).OfType<ScriptIcon.Image>()
                     .Select(image => image.Path).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length <= 1024 * 1024)
                {
                    images[path] = known.TryGetValue(path, out var last) && last.Modified == info.LastWriteTimeUtc
                        ? last
                        : (info.LastWriteTimeUtc, File.ReadAllBytes(path));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 读不了的照旧画脚本图标
            }
        }

        return images;
    }

    /// <summary>下载来、还没看过的：网址图标、脚本文件夹外面的图片不用（mac dropUntrustedIcons）。</summary>
    private static ScriptCommand DropUntrustedIcons(ScriptCommand script)
    {
        ScriptIcon? Keep(ScriptIcon? icon) => icon switch
        {
            ScriptIcon.Remote => null,
            ScriptIcon.Image image when !string.Equals(Path.GetDirectoryName(image.Path), script.Folder, StringComparison.OrdinalIgnoreCase) => null,
            ScriptIcon.Image image when new FileInfo(image.Path).LinkTarget is not null => null,
            _ => icon,
        };
        return script with { Icon = Keep(script.Icon), IconDark = Keep(script.IconDark) };
    }
}
