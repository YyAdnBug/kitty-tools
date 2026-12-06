// 插件「资源管理器右键」（PLAN-v33，照 mac 访达右键：KittyToolsFinder/FinderMenu.swift 画菜单、FinderMenu/FinderLink.swift 收动作，1407f417 起）。
// - Apply：添加了就把菜单写进 HKCU\Software\Classes（ExplorerMenuRules.Layout；先问一次系统 tar 能做什么），移除了删干净（只写 HKCU、不要管理员）；
//   设置改了（哪几项出现）、exe 换了地方（便携版挪了文件夹）就重写，没变不碰注册表。写完 SHChangeNotify 让资源管理器重读。
//   菜单项的名字跟界面语言（ExplorerMenuRules.Layout 里 T，PLAN-v37 E，同 mac 访达右键跟语言）：换了语言要重新打开，重新打开后第一次 Apply
//   _written 是 null，照样整个重写一遍，注册表里就是新语言的字。
// - Receive：右键起的「KittyTools.exe --explorer 动作 "%1"」一样一个进程，都经单实例管道转到这里（第一个起来的那个自己的那份在 Pending），
//   攒 0.3 秒（ExplorerMenuRules.BatchMilliseconds：上一个转来之后这么久没有新的）合成一批再做。插件没添加时交过来的不做、说一声。
// - 拷贝路径 / 名称、新建文本文件、拷贝图中文字在这里；移动复制在 ExplorerFiles，压缩解压在 ExplorerArchives，排队和进度在 ExplorerQueue，
//   对话框在 ExplorerDialogs。日志只记动作和个数，不记路径。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;

namespace KittyTools;

internal static partial class ExplorerMenuHost
{
    private const string Classes = @"Software\Classes";

    /// <summary>这一次启动就是右键起的（第一个进程自己那一样）：外壳起好、管道开了以后交给 Receive。</summary>
    public static ExplorerRequest? Pending { get; set; }

    /// <summary>这台电脑的 tar 能做什么（问出来之前、问不出来按 Windows 10 那一版）。</summary>
    public static TarCaps Caps { get; private set; } = TarCaps.Baseline;

    /// <summary>tar --version 问过了（设置页说「正在检查…」用）。</summary>
    public static bool Probed { get; private set; }

    /// <summary>系统里没有 tar.exe（被删了、精简版系统）：压缩解压那几项不出。</summary>
    public static bool TarMissing { get; private set; }

    /// <summary>问完 tar 了：设置页正看着就重画。</summary>
    public static event Action? Changed;

    public static string TarPath => Path.Combine(Environment.SystemDirectory, "tar.exe");

    private static bool _probing;
    private static bool _hooked;

    /// <summary>注册表里现在是哪一版（Layout 拼成的一串；空 = 删干净了；null = 这次启动还没碰过）。</summary>
    private static string? _written;

    private static readonly Dictionary<string, List<string>> Batch = new(StringComparer.Ordinal);
    private static DispatcherQueueTimer? _timer;

    /// <summary>启动时、功能开关改了、设置改了：添加着就写（没变不写），移除了删掉。只在 UI 线程调。</summary>
    public static void Apply()
    {
        if (!_hooked)
        {
            _hooked = true;
            SettingsService.Changed += Apply;
        }

        if (!Features.IsOn(Feature.FinderMenu))
        {
            // 这次启动第一次看（_written 是 null）也删一遍：上次没来得及删的（闪退、被结束）不留着
            if (_written != string.Empty)
            {
                Remove();
                _written = string.Empty;
            }

            return;
        }

        if (!Probed)
        {
            if (!_probing)
            {
                _probing = true;
                _ = ProbeAsync();
            }

            return;
        }

        Write();
    }

    /// <summary>问一次 tar --version（另起进程、在线程池里，几十毫秒），问完写菜单。</summary>
    private static async Task ProbeAsync()
    {
        var (missing, text) = await Task.Run<(bool Missing, string? Text)>(() =>
        {
            if (!File.Exists(TarPath))
            {
                return (true, null);
            }

            try
            {
                var start = new ProcessStartInfo(TarPath)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                start.ArgumentList.Add("--version");
                using var process = Process.Start(start);
                if (process is null)
                {
                    return (false, null);
                }

                var output = process.StandardOutput.ReadToEndAsync();
                process.StandardError.ReadToEnd();
                if (!process.WaitForExit(5000))
                {
                    process.Kill();
                    return (false, null);
                }

                return (false, output.Result);
            }
            catch (Exception ex)
            {
                Log.Warn($"explorer.tar-probe-failed {ex.GetType().Name}");
                return (false, null);
            }
        });
        TarMissing = missing;
        Caps = TarCaps.Parse(text) ?? TarCaps.Baseline;
        Probed = true;
        Log.Info($"explorer.tar missing={missing} version={Caps.Major}.{Caps.Minor} lzma={Caps.Lzma} bz2={Caps.Bz2} zstd={Caps.Zstd}");
        Changed?.Invoke();
        Apply();
    }

    /// <summary>某一项开没开（键同 mac finderMenu&lt;名字&gt;）。</summary>
    public static bool IsOn(ExplorerItem item) => IsOn(SettingsService.Current, item);

    public static void Set(ExplorerItem item, bool on)
    {
        Put(SettingsService.Current, item, on);
        SettingsService.Save();
    }

    /// <summary>读某一份设置（导出、导入用的那一份不一定是当前的）。</summary>
    public static bool IsOn(Settings settings, ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => settings.FinderMenuNewFile,
        ExplorerItem.CopyPath => settings.FinderMenuCopyPath,
        ExplorerItem.CopyName => settings.FinderMenuCopyName,
        ExplorerItem.CopyText => settings.FinderMenuCopyText,
        ExplorerItem.Transfer => settings.FinderMenuTransfer,
        ExplorerItem.Compress => settings.FinderMenuCompress,
        _ => settings.FinderMenuExtract,
    };

    /// <summary>改某一份设置（不存）。</summary>
    public static void Put(Settings settings, ExplorerItem item, bool on)
    {
        switch (item)
        {
            case ExplorerItem.NewFile:
                settings.FinderMenuNewFile = on;
                break;
            case ExplorerItem.CopyPath:
                settings.FinderMenuCopyPath = on;
                break;
            case ExplorerItem.CopyName:
                settings.FinderMenuCopyName = on;
                break;
            case ExplorerItem.CopyText:
                settings.FinderMenuCopyText = on;
                break;
            case ExplorerItem.Transfer:
                settings.FinderMenuTransfer = on;
                break;
            case ExplorerItem.Compress:
                settings.FinderMenuCompress = on;
                break;
            default:
                settings.FinderMenuExtract = on;
                break;
        }
    }

    private static void Write()
    {
        var on = Enum.GetValues<ExplorerItem>().Where(IsOn).ToHashSet();
        if (TarMissing)
        {
            on.Remove(ExplorerItem.Compress);
            on.Remove(ExplorerItem.Extract);
        }

        var keys = ExplorerMenuRules.Layout(Paths.RunValueName, Paths.ProductName, Paths.ExecutablePath, on,
            TarArchives.Writable(Caps).Contains(ArchiveFormat.SevenZip), TarArchives.ExtractExtensions(Caps));
        var signature = string.Join('\n', keys.SelectMany(key => key.Values.Select(pair => key.Path + "|" + pair.Key + "=" + pair.Value)));
        if (signature == _written)
        {
            return;
        }

        try
        {
            DeleteKeys();
            using var classes = Registry.CurrentUser.CreateSubKey(Classes, writable: true);
            foreach (var key in keys)
            {
                using var sub = classes.CreateSubKey(key.Path, writable: true);
                foreach (var (name, value) in key.Values)
                {
                    sub.SetValue(name, value, RegistryValueKind.String);
                }
            }

            _written = signature;
            Log.Info($"explorer.menu-written keys={keys.Count}");
        }
        catch (Exception ex)
        {
            Log.Warn($"explorer.menu-write-failed {ex.GetType().Name}");
        }

        Notify();
    }

    /// <summary>删掉三处的菜单（插件移除、卸载时；UninstallCleanup 在 WinUI 之前调，这里不碰设置和界面）。</summary>
    public static bool Remove()
    {
        var ok = DeleteKeys();
        Notify();
        return ok;
    }

    private static bool DeleteKeys()
    {
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(Classes, writable: true);
            if (classes is null)
            {
                return true;
            }

            foreach (var context in Enum.GetValues<ExplorerMenuRules.Context>())
            {
                classes.DeleteSubKeyTree(ExplorerMenuRules.ShellKey(context) + @"\" + Paths.RunValueName, throwOnMissingSubKey: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"explorer.menu-remove-failed {ex.GetType().Name}");
            return false;
        }
    }

    /// <summary>告诉资源管理器关联变了（SHCNE_ASSOCCHANGED）：开着的窗口里右键也跟上。</summary>
    private static void Notify() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0 /* SHCNF_IDLIST */, IntPtr.Zero, IntPtr.Zero);

    // MARK: 收请求

    /// <summary>外壳起好、管道开了：这次启动自己带来的那一样也交进来。</summary>
    public static void ReceivePending()
    {
        if (Pending is { } request)
        {
            Pending = null;
            Receive(request);
        }
    }

    /// <summary>管道转来的一份（UI 线程）：并进同一个动作的那一批，0.3 秒没有新的就做。</summary>
    public static void Receive(ExplorerRequest request)
    {
        if (!Batch.TryGetValue(request.Action, out var paths))
        {
            Batch[request.Action] = paths = new List<string>();
        }

        foreach (var path in request.Paths)
        {
            if (paths.Count < ExplorerMenuRules.MaxItems + 1 && !paths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(path);
            }
        }

        if (_timer is null)
        {
            _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(ExplorerMenuRules.BatchMilliseconds);
            _timer.IsRepeating = false;
            _timer.Tick += (_, _) => Flush();
        }

        _timer.Stop();
        _timer.Start();
    }

    private static void Flush()
    {
        var batch = Batch.ToList();
        Batch.Clear();
        foreach (var (action, paths) in batch)
        {
            Run(action, paths);
        }
    }

    private static void Run(string action, List<string> paths)
    {
        Log.Info($"explorer.run {action} count={paths.Count}");
        if (!Features.IsOn(Feature.FinderMenu))
        {
            NoticeHost.Show(T("资源管理器右键没添加"), T("在 设置 › 插件 里添加后再用"), NoticeTone.Warning, NoticeActions.AppSettings("plugins"));
            Apply();
            return;
        }

        if (paths.Count > ExplorerMenuRules.MaxItems)
        {
            NoticeHost.Show(T("一次最多 {0} 项", ExplorerMenuRules.MaxItems), T("少选一些再右键"), NoticeTone.Warning);
            return;
        }

        if (ItemFor(action) is { } item && !IsOn(item))
        {
            // 菜单还没跟上设置（刚关掉这一项）：同 mac 那一句
            NoticeHost.Show(T("这一项没做成"), T("设置刚改过的话，再右键一次"), NoticeTone.Warning);
            Apply();
            return;
        }

        switch (action)
        {
            case ExplorerMenuRules.CopyPath:
                Copy(ExplorerMenuRules.PathText(paths), T("已拷贝路径"), ExplorerMenuRules.CopiedDetail(paths, "路径"));
                break;
            case ExplorerMenuRules.CopyName:
                var names = ExplorerMenuRules.NameText(paths);
                Copy(names, T("已拷贝名称"), paths.Count == 1 ? names : T("{0} 个名称", paths.Count));
                break;
            case ExplorerMenuRules.NewText:
                NewTextFile(paths[0]);
                break;
            case ExplorerMenuRules.CopyText:
                _ = CopyImageTextAsync(paths);
                break;
            case ExplorerMenuRules.MoveTo or ExplorerMenuRules.CopyTo:
                _ = ExplorerFiles.ChooseAndTransferAsync(paths, move: action == ExplorerMenuRules.MoveTo);
                break;
            case ExplorerMenuRules.Zip:
                _ = ExplorerArchives.CompressAsync(paths, new ExplorerArchives.Choice(ArchiveFormat.Zip));
                break;
            case ExplorerMenuRules.TarGz:
                _ = ExplorerArchives.CompressAsync(paths, new ExplorerArchives.Choice(ArchiveFormat.TarGz));
                break;
            case ExplorerMenuRules.SevenZip:
                _ = ExplorerArchives.CompressAsync(paths, new ExplorerArchives.Choice(ArchiveFormat.SevenZip));
                break;
            case ExplorerMenuRules.CompressMore:
                _ = ExplorerArchives.CompressWithOptionsAsync(paths);
                break;
            case ExplorerMenuRules.ExtractHere:
                ExplorerArchives.Extract(paths, into: null);
                break;
            case ExplorerMenuRules.ExtractTo:
                _ = ExplorerArchives.ChooseAndExtractAsync(paths);
                break;
        }
    }

    private static ExplorerItem? ItemFor(string action) => action switch
    {
        ExplorerMenuRules.CopyPath => ExplorerItem.CopyPath,
        ExplorerMenuRules.CopyName => ExplorerItem.CopyName,
        ExplorerMenuRules.CopyText => ExplorerItem.CopyText,
        ExplorerMenuRules.NewText => ExplorerItem.NewFile,
        ExplorerMenuRules.MoveTo or ExplorerMenuRules.CopyTo => ExplorerItem.Transfer,
        ExplorerMenuRules.ExtractHere or ExplorerMenuRules.ExtractTo => ExplorerItem.Extract,
        ExplorerMenuRules.Zip or ExplorerMenuRules.TarGz or ExplorerMenuRules.SevenZip or ExplorerMenuRules.CompressMore => ExplorerItem.Compress,
        _ => null,
    };

    // MARK: 拷贝、新建

    /// <summary>拷进剪贴板、记进剪贴板历史（mac Paster.write(record: true)），底部说一声（拷贝是转一手做的，资源管理器那边看不出成没成）。</summary>
    private static void Copy(string text, string title, string detail)
    {
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        NoticeHost.Show(title, LauncherText.MiddleEllipsis(detail, 80), NoticeTone.Normal);
    }

    /// <summary>
    /// 空白处「新建文本文件」（mac NewFile.create 的「文本文件」）：建一个空的「文本文件.txt」（重名加「 (2)」），在资源管理器里选中它、进改名
    /// （SHOpenFolderAndSelectItems 的 OFASI_EDIT，同资源管理器自己的「新建」）。
    /// </summary>
    private static void NewTextFile(string folder)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var name = ExplorerMenuRules.FreeName(ExplorerMenuRules.NewTextName, candidate => Exists(Path.Combine(folder, candidate)));
                var path = Path.Combine(folder, name);
                using (new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                {
                }

                SelectForRename(path);
                return;
            }
            catch (IOException) when (attempt < 2 && Directory.Exists(folder))
            {
                // 算完名字到建之间别人占了：再找一个
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"explorer.new-file-failed {ex.GetType().Name}");
                NoticeHost.Show(T("没能新建文件"), ex is UnauthorizedAccessException ? T("没有权限写这个位置") : T("这个位置写不了"), NoticeTone.Error);
                return;
            }
        }
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>在资源管理器里选中它、进改名（打开着那个文件夹的窗口就用它）。选不中也不要紧：文件建好了。</summary>
    private static void SelectForRename(string path)
    {
        var folder = ILCreateFromPath(Path.GetDirectoryName(path) ?? path);
        var item = ILCreateFromPath(path);
        try
        {
            if (folder != IntPtr.Zero && item != IntPtr.Zero)
            {
                var result = SHOpenFolderAndSelectItems(folder, 1, new[] { item }, 0x0001 /* OFASI_EDIT */);
                if (result < 0)
                {
                    Log.Warn($"explorer.select-failed 0x{result:X8}");
                }
            }
        }
        finally
        {
            if (item != IntPtr.Zero)
            {
                ILFree(item);
            }

            if (folder != IntPtr.Zero)
            {
                ILFree(folder);
            }
        }
    }

    /// <summary>
    /// 「拷贝图中文字」（mac FinderLink copyImageText，2026-11-17 拍板 C1）：走现有的识字（OcrService）。一张图先认码（有二维码就拷它的内容，
    /// 同截图识字 R105）；几张图的字按顺序接起来、空一行隔开。不是图片的跳过（级联子菜单里的 AppliesTo 不管用时会交过来）。
    /// </summary>
    private static async Task CopyImageTextAsync(List<string> paths)
    {
        var images = paths.Where(path => File.Exists(path) &&
                                         ExplorerMenuRules.ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)).ToList();
        if (images.Count == 0)
        {
            NoticeHost.Show(T("选中的不是图片"), T("右键 PNG、JPG 这类图片再试"), NoticeTone.Warning);
            return;
        }

        var texts = new List<string>();
        foreach (var path in images.Take(20))
        {
            byte[] bytes;
            try
            {
                // 太大的图不读（解成像素要好几百 MB）
                if (new FileInfo(path).Length > 64L * 1024 * 1024)
                {
                    continue;
                }

                bytes = await File.ReadAllBytesAsync(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (await ImageCodec.PngToBgraAsync(bytes) is not { } image)
            {
                continue;
            }

            // 只选了一张：有二维码 / 条码就拷码的内容（它自己说一声），不再识字
            if (images.Count == 1 && await OcrService.CopyBarcodesAsync(image.Bgra, image.Width, image.Height))
            {
                return;
            }

            if (!OcrService.HasEngine)
            {
                NoticeHost.Show(T("没装中文识字组件"), T("设置 › 时间和语言 › 语言和区域 › 中文 › 语言选项 › 光学字符识别"), NoticeTone.Warning,
                    NoticeActions.SystemSettings("ms-settings:regionlanguage"));
                return;
            }

            try
            {
                var (text, _) = await OcrService.RecognizeAsync(image.Bgra, image.Width, image.Height, joined: SettingsService.Current.OcrJoinLines);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    texts.Add(text.Trim());
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"explorer.ocr-failed {ex.GetType().Name}");
            }
        }

        if (texts.Count == 0)
        {
            NoticeHost.Show(T("没有识别到文字"), images.Count == 1 ? string.Empty : T("{0} 张图里都没有认出字", images.Count), NoticeTone.Warning);
            return;
        }

        var joined = string.Join("\r\n\r\n", texts);
        if (!ClipboardWriter.WriteText(joined))
        {
            NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(joined);
        var preview = joined.Replace('\r', ' ').Replace('\n', ' ').Trim();
        NoticeHost.Show(T("已复制识别的文字"), preview.Length > 30 ? preview[..30] + "…" : preview, NoticeTone.Normal);
    }

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    [LibraryImport("shell32.dll", EntryPoint = "ILCreateFromPathW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr ILCreateFromPath(string path);

    [LibraryImport("shell32.dll")]
    private static partial void ILFree(IntPtr pidl);

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(IntPtr folder, uint count, [In] IntPtr[] items, uint flags);
}
