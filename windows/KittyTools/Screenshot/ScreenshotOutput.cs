// 截图输出：裁出选区的像素、编 PNG、复制（PNG + CF_DIBV5，同时记进剪贴板历史；设置 › 截图「截图拷贝为」选了 PNG 文件时
// 剪贴板里只放一个文件，PLAN-v15）、快速保存（系统的「屏幕截图」文件夹，设置里可改）、另存为（Windows App SDK 的 FileSavePicker）、
// 拖出去 / 拷成文件用的临时文件夹 %TEMP%\kitty-shots 的清理。
// 存成 JPG / 高缩放的屏按 100% 存（PLAN-v29 S5，mac 10921d2b，Core ShotFileFormat）：截图那条路上照旧先编一份原样的 PNG（历史、钉图、
// 改标注要它），落到盘上的那一刻（存储、另存为、拷贝成文件、拖出去、共享）才按 Format 换（ExportAsync）；拷贝成图像只跟 100%、照旧 PNG。
// scale 是截的那块屏的显示缩放（框选那块屏、历史条目记的、长截图时那块屏、角落卡和钉图所在那块屏）。
// 结果的提示左边带一张小图（PLAN-v50，mac Island.thumbnail）：拷贝、存储、另存为都从这里出（ShowCopied / ShowSaved）；刚截完、有卡片飞过去
// 在角标上说了结果的不再出（ShotFeedback）。
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static partial class ScreenshotOutput
{
    public static PixelBounds SelectionPixels(FrozenScreen screen, Core.RectD selection)
    {
        var rect = Core.RegionMath.PixelRect(selection, 1, screen.Width, screen.Height);
        return new PixelBounds(
            (int)Math.Round(rect.X), (int)Math.Round(rect.Y),
            (int)Math.Round(rect.Right), (int)Math.Round(rect.Bottom));
    }

    /// <summary>
    /// 复制一张已经编好的 PNG，宽高由调用方给：长截图拼出来的那张比选区高得多，
    /// 不能按选区算（REVIEW R62：以前剪贴板历史、预览角标、「已复制截图」都写选区的大小）。
    /// 截图里的每一种「拷贝」都走这里（框选、长截图、长图标注、角落缩略图、钉图、截图历史的单条；PLAN-v15，同 mac copyPNG）：
    /// 设置 › 截图「截图拷贝为」选了 PNG 文件时剪贴板里只放这个文件（CF_HDROP，同在资源管理器里复制一个文件——只搬文字和文件的
    /// 跨电脑剪贴板也传得过去），写不成就照旧放图像；剪贴板历史两种都记成图片（临时文件清掉以后这条照样能用）。
    /// title / source / showSize：提示的标题、剪贴板历史的来源、提示里写不写尺寸（拷成文件时写文件名）。
    /// existingFile：已经有的成品文件（截图历史拖出去的那份），拷成文件时直接用它，不另写临时文件。
    /// scale：截的那块屏的显示缩放（按 100% 存时拷成的文件、图像都缩回去；剪贴板历史里记的照旧是原图）。
    /// preview：提示左边的小图（截图历史给现成的缩略图；没给就从 png 解）。
    /// </summary>
    public static async Task<bool> CopyPngAsync(
        byte[] png, int width, int height, string? title = null, string? source = null,
        bool showSize = true, string? existingFile = null, double scale = 1, BitmapImage? preview = null)
    {
        if (await CopyQuietlyAsync(png, width, height, source, showSize, existingFile, scale) is not { } detail)
        {
            return false;
        }

        ShowCopied(png, detail, title, preview);
        return true;
    }

    /// <summary>同 CopyPngAsync，成了不出提示：交回提示里该写的那一段（尺寸 / 文件名）；没拷成给 null（出错的提示照出）。</summary>
    public static async Task<string?> CopyQuietlyAsync(
        byte[] png, int width, int height, string? source = null, bool showSize = true, string? existingFile = null, double scale = 1)
    {
        // 默认值只能是常量（PLAN-v37 §3）：没给就是来源「截图」，按现在的界面语言（剪贴板历史里记的来源是记下那一刻的语言）
        source ??= T("截图");
        string? file = null;
        if (SettingsService.Current.ScreenshotCopyAs == "file")
        {
            file = existingFile is not null && File.Exists(existingFile) ? existingFile : await WriteTempFileAsync(png, scale);
        }

        var clipboard = Format.ForClipboard;
        bool written;
        if (file is not null)
        {
            written = ClipboardWriter.WriteFiles(new[] { file });
        }
        else
        {
            // PNG 原样当场进剪贴板，DIB 延迟渲染（PLAN-v42 复查 A5，mac 4e49d698 ②：长截图「已复制」不再等转 DIB 的那一秒多）。
            // 按 100% 存时先缩（缩不成就放原图）。
            var image = await ExportAsync(png, scale, clipboard) ?? png;
            written = ClipboardWriter.WriteImagePngDeferred(image);
        }

        if (!written)
        {
            // REVIEW R63：剪贴板被别的程序占着时以前什么都不显示。
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            Log.Warn("screenshot.copy-failed");
            return null;
        }

        var service = ClipboardService.Instance;
        service?.MarkOwnWrite();
        if (service is not null)
        {
            _ = service.Store.RecordImageAsync(png, width, height, null, source);
        }

        Log.Info($"screenshot.copy ok=true {width}x{height} file={file is not null}");
        var shown = clipboard.Size(width, height, scale);
        return file is not null ? Path.GetFileName(file) : showSize ? $"{shown.Width} × {shown.Height}" : string.Empty;
    }

    /// <summary>「已复制截图」+ 尺寸 / 文件名，左边是那张图。</summary>
    internal static void ShowCopied(byte[] png, string detail, string? title = null, BitmapImage? preview = null)
        => NoticeHost.ShowWithImage(title ?? T("已复制截图"), detail, NoticeTone.Success, preview ?? NoticeImage(png));

    /// <summary>「已保存到「桌面」」+ 文件名，左边是那张图（mac FlyCard.Badge.saved 的字；文件夹写资源管理器里的名字）。</summary>
    internal static void ShowSaved(byte[] png, string path, string? title = null)
        => NoticeHost.ShowWithImage(
            title ?? T("已保存到「{0}」", ShellIcons.DisplayName(Path.GetDirectoryName(path) ?? path)), Path.GetFileName(path), NoticeTone.Success,
            NoticeImage(png), NoticeActions.Reveal(path), NoticeActions.Open(path));

    /// <summary>提示左边的小图：先交回、解好了自己显出来，不为它多等（长截图解一遍要几百毫秒）；解不出就是空着的一格。</summary>
    internal static BitmapImage NoticeImage(byte[] png)
    {
        var image = new BitmapImage { DecodePixelWidth = 64 };
        _ = FillAsync();
        return image;

        async Task FillAsync()
        {
            try
            {
                using var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(png.AsBuffer());
                stream.Seek(0);
                await image.SetSourceAsync(stream);
            }
            catch (Exception ex)
            {
                Log.Warn($"screenshot.notice-image-failed {ex.GetType().Name}");
            }
        }
    }

    /// <summary>提示左边的小图，从现成的缩略图文件读；文件不在给 null。</summary>
    internal static BitmapImage? NoticeImage(string path)
        // 不走图片缓存：改过标注的那条换了图、路径没变
        => File.Exists(path)
            ? new BitmapImage { CreateOptions = BitmapCreateOptions.IgnoreImageCache, DecodePixelWidth = 64, UriSource = new Uri(path) }
            : null;

    /// <summary>拖出去、拷成文件用的临时文件夹（启动时清空，ShellRuntime；每日维护时删一天以前的，PurgeStaleTemp）。</summary>
    internal static string TempFolder => Path.Combine(Path.GetTempPath(), "kitty-shots");

    /// <summary>存出去的文件长什么样（PLAN-v29 S5）：设置 › 截图 › 高级「存成 JPG」「高缩放的屏按 100% 大小存」。</summary>
    public static ShotFileFormat Format
        => new(SettingsService.Current.ScreenshotSavesJpeg, SettingsService.Current.ScreenshotSavesOneX);

    /// <summary>
    /// 编好的 PNG → 按 format 存出去的那份（PLAN-v29 S5）：用不着重编时原样给回；要重编的在线程池里解、缩、编（ImageCodec.ExportAsync）。
    /// 写不成给 null。
    /// </summary>
    public static Task<byte[]?> ExportAsync(byte[] png, double scale, ShotFileFormat format)
        => format.Changes(scale)
            ? Task.Run(() => ImageCodec.ExportAsync(png, format, scale))
            : Task.FromResult<byte[]?>(png);

    /// <summary>
    /// 拷成文件、角落卡拖出去 / 双击打开、共享时的那一份：kitty-shots\copy\&lt;编号&gt;\截图 日期 时间.png（存成 JPG 时 .jpg，按 Format 换），
    /// 每次一个新子文件夹（同一秒拷两次不撞名）。**用的时候不删**：对方可能过一会儿才粘（跨电脑的剪贴板工具粘的那一刻才来读）。
    /// 写不成给 null（拷贝时调用方改放图像）。
    /// </summary>
    internal static async Task<string?> WriteTempFileAsync(byte[] png, double scale)
    {
        try
        {
            var format = Format;
            if (await ExportAsync(png, scale, format) is not { } data)
            {
                Log.Warn("screenshot.copy-file-export-failed");
                return null;
            }

            var folder = Path.Combine(TempFolder, "copy", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileStem(DateTime.Now, AppFor(png)) + format.Extension);
            await File.WriteAllBytesAsync(path, data);
            return path;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.copy-file-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>
    /// 每日维护时清 kitty-shots（PLAN-v15：托盘程序一开几周，只靠启动时清空会越攒越多）：一天以前的删掉——第一层的 PNG
    /// （以前角落缩略图拖出去的；PLAN-v29 起也放 copy 下）、history \ copy 下的子文件夹（截图历史拖出去的、拷成文件的、共享的）。
    /// 正被别的程序读着删不掉的跳过。
    /// </summary>
    public static void PurgeStaleTemp(DateTime nowUtc)
    {
        try
        {
            var root = TempFolder;
            if (!Directory.Exists(root))
            {
                return;
            }

            var entries = Directory.EnumerateFiles(root, "*.png")
                .Select(path => (path, File.GetLastWriteTimeUtc(path)))
                .ToList();
            foreach (var sub in new[] { "history", "copy" })
            {
                var folder = Path.Combine(root, sub);
                if (Directory.Exists(folder))
                {
                    entries.AddRange(Directory.EnumerateDirectories(folder)
                        .Select(path => (path, Directory.GetLastWriteTimeUtc(path))));
                }
            }

            foreach (var path in Core.ShotHistoryRules.StaleTemp(entries, nowUtc))
            {
                try
                {
                    if (Directory.Exists(path))
                    {
                        Directory.Delete(path, recursive: true);
                    }
                    else
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn($"screenshot.temp-purge-skipped {ex.GetType().Name}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.temp-purge-failed {ex.GetType().Name}");
        }
    }

    /// <summary>快速存储的文件夹（设置里没选过 = 系统的「屏幕截图」文件夹）。</summary>
    public static string SaveFolder => string.IsNullOrWhiteSpace(SettingsService.Current.ScreenshotSaveFolder)
        ? DefaultFolder()
        : SettingsService.Current.ScreenshotSaveFolder!;

    private static (string Folder, string Name) _saveFolderName;

    /// <summary>
    /// 那个文件夹在资源管理器里的名字（「桌面」不是「Desktop」）。工具栏一出来就要用：网络盘上的不去问系统（盘连不上时会卡住截图），写路径
    /// 最后一段；问过的记着。
    /// </summary>
    public static string SaveFolderName
    {
        get
        {
            var folder = SaveFolder;
            if (_saveFolderName.Folder != folder)
            {
                _saveFolderName = (folder, FolderName(folder));
            }

            return _saveFolderName.Name;
        }
    }

    /// <summary>文件夹在资源管理器里的名字；网络盘上的不去问，写路径最后一段。截图历史「已存到「X」」也用它。</summary>
    public static string FolderName(string folder)
    {
        var last = Path.GetFileName(folder.TrimEnd('\\', '/'));
        return OnNetwork(folder) ? last.Length > 0 ? last : folder : ShellIcons.DisplayName(folder);
    }

    /// <summary>快速存储叫「存储到「桌面」」（mac saveTitle：写「存储到…」像会弹框，其实直接存）。工具栏、菜单、钉图、截图历史都用它。</summary>
    public static string SaveTitle => T("存储到「{0}」", SaveFolderName);

    private static bool OnNetwork(string folder)
        => Path.GetPathRoot(folder) is not { Length: > 0 } root || root.StartsWith(@"\\", StringComparison.Ordinal) ||
           new DriveInfo(root).DriveType == DriveType.Network; // 只问 GetDriveType，不碰盘本身

    /// <summary>
    /// 没存成（快速存储、另存为；mac savePNG）：这张图改放进剪贴板，别就这么丢了，提示里说明白；剪贴板也放不进去才只说没能保存。
    /// change：没有写权限，给一颗「更改保存位置」（另存为是当场自己选的地方，不给）。
    /// </summary>
    private static async Task SaveFailedAsync(byte[] png, double scale, string reason, bool change = false)
    {
        if (await ImageCodec.ReadPngAsync(png) is not { } image ||
            await CopyQuietlyAsync(png, image.Width, image.Height, scale: scale) is null)
        {
            NoticeHost.Show(T("没能保存"), reason, NoticeTone.Error);
            return;
        }

        NoticeHost.Show(T("保存失败，截图已复制到剪贴板"), reason, NoticeTone.Warning, change
            ? new[] { new NoticeAction(T("更改保存位置"), () => ShellRuntime.Instance?.ShowSettingsItem("screenshot.saveFolder"), Opens: true) }
            : Array.Empty<NoticeAction>());
    }

    /// <summary>
    /// quiet：存成了不出提示（截图历史一起存好几张时最后只说一句；刚截完的由卡片的角标说，ShotFeedback）；出错照样提示（SaveFailedAsync）。
    /// 存的是 Format 那样的（PLAN-v29 S5：存成 JPG、按 100% 存，scale 是截的那块屏的显示缩放）。
    /// app：文件名里「App」填谁（截图历史给记下来的那个）；没给就是截的时候在用的程序，再没有就是现在的前台程序。
    /// </summary>
    public static async Task<string?> QuickSavePngAsync(byte[] png, bool quiet = false, double scale = 1, string? app = null)
    {
        var folder = SaveFolder;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.folder-failed", ex);
            await SaveFailedAsync(png, scale, T("截图文件夹创建不了"), change: ex is UnauthorizedAccessException);
            return null;
        }

        var format = Format;
        if (await ExportAsync(png, scale, format) is not { } data)
        {
            Log.Warn("screenshot.save-export-failed");
            await SaveFailedAsync(png, scale, T("图片转不成{0}", format.TypeTitle));
            return null;
        }

        var path = UniquePath(folder, FileStem(DateTime.Now, app ?? AppFor(png)) + format.Extension);
        try
        {
            await File.WriteAllBytesAsync(path, data);
            Log.Info($"screenshot.saved kb={data.Length >> 10}");
            if (!quiet)
            {
                ShowSaved(png, path);
            }

            return path;
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.save-failed", ex);
            await SaveFailedAsync(png, scale, T("文件写不进去"), change: ex is UnauthorizedAccessException);
            return null;
        }
    }

    /// <summary>另存为，从自家的窗口里点的（钉图、截图历史）：不置顶的窗口借置顶的隐藏窗口当主人，关掉以后前台还给它（HiddenWindow.PickerOwner）。
    /// 指针停在钉图上点的，前台本来是别的程序：还给那个程序，不把钉图提成前台。</summary>
    public static async Task<string?> SavePngAsAsync(
        Microsoft.UI.Windowing.AppWindow appWindow, byte[] png, double scale = 1, string? app = null)
    {
        var id = appWindow.Id;
        var front = Foreground.Get();
        var path = await SavePngAsAsync(HiddenWindow.PickerOwner(id), png, scale, app);
        HiddenWindow.AfterPicker(front == default ? id : Microsoft.UI.Win32Interop.GetWindowIdFromWindow(front));
        return path;
    }

    /// <summary>
    /// 另存为，盖着屏幕的窗口先收了的（框选、长截图、标注窗口；mac Shell/FilePanel）：对话框归看不见的消息窗口所有。它开在主人旁边，
    /// 先把主人挪到 near（截的那一块、标注窗口那块屏）上，不然总开在主屏左上角；关掉以后前台还给原来那个程序。
    /// </summary>
    public static async Task<string?> SavePngAsAsync(PixelBounds near, byte[] png, double scale = 1, string? app = null)
    {
        var front = Foreground.Get();
        PlaceOwner(near);
        var path = await SavePngAsAsync(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(HiddenWindow.Hwnd), png, scale, app);
        PlaceOwner(default);
        // 主人看不见，系统可能把前台给了钉图这些自家的窗口；已经切到别的程序的不动
        var now = Foreground.Get();
        if (now != front && (now == default || Foreground.IsOurs(now)))
        {
            Foreground.Restore(front);
        }

        return path;

        static void PlaceOwner(PixelBounds at)
            => PInvoke.SetWindowPos(
                HiddenWindow.Hwnd, default, at.Left, at.Top, at.Width, at.Height,
                SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }

    /// <summary>
    /// 另存为：对话框挂在 owner 这扇窗口上。存的是 Format 那样的，对话框只给那一种类型（PLAN-v29 S5，同 mac）。
    /// </summary>
    private static async Task<string?> SavePngAsAsync(Microsoft.UI.WindowId owner, byte[] png, double scale, string? app)
    {
        try
        {
            var format = Format;
            var picker = new FileSavePicker(owner)
            {
                SuggestedFileName = FileStem(DateTime.Now, app ?? AppFor(png)),
                DefaultFileExtension = format.Extension,
            };
            picker.FileTypeChoices.Add(format.TypeTitle, new List<string> { format.Extension });
            var result = await picker.PickSaveFileAsync();
            if (result is null || string.IsNullOrEmpty(result.Path))
            {
                Log.Info("screenshot.save-as cancelled");
                SaveAsCancelled = true;
                return null;
            }

            if (await ExportAsync(png, scale, format) is not { } data)
            {
                await SaveFailedAsync(png, scale, T("图片转不成{0}", format.TypeTitle));
                return null;
            }

            Log.Info($"screenshot.save-as kb={data.Length >> 10}");
            await File.WriteAllBytesAsync(result.Path, data);
            ShowSaved(png, result.Path, T("已保存"));
            return result.Path;
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.save-as-failed", ex);
            await SaveFailedAsync(png, scale, ErrorText.For(ex));
            return null;
        }
    }

    /// <summary>上一次「另存为」是用户点了取消（PLAN-v63）：调用的人先清掉它再问，和没写成分得开——没写成的自己说过了。</summary>
    internal static bool SaveAsCancelled { get; set; }

    public static string DefaultFolder()
    {
        try
        {
            var id = new Guid("b7bede81-df94-4682-a7d8-57a52620b86f"); // FOLDERID_Screenshots
            if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var pointer) == 0 && pointer != IntPtr.Zero)
            {
                try
                {
                    var path = Marshal.PtrToStringUni(pointer);
                    if (!string.IsNullOrEmpty(path))
                    {
                        return path;
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pointer);
                }
            }
        }
        catch
        {
            // 取不到就用图片目录下的 Screenshots。
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
    }

    /// <summary>存出去的截图叫什么（不带扩展名）：照设置 › 截图 › 高级「截图文件名」的规则（Core ShotFileName），留空是「截图 2026-10-25 18.15.46」。</summary>
    internal static string FileStem(DateTime date, string? app)
        => ShotFileName.Name(SettingsService.Current.ScreenshotFileName, date, app);

    /// <summary>这张图截的时候在用哪个程序（截图历史收下时记的）；没经过历史的（钉着的剪贴板图、文字卡）是现在的前台程序，自家的不算。</summary>
    private static string? AppFor(byte[] png) => ShotHistory.SourceFor(png) ?? ScreenshotSession.ForegroundAppName();

    /// <summary>同名的后面加「 2」「 3」（mac 同；原来是「 (2)」）。</summary>
    private static string UniquePath(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        if (!File.Exists(path))
        {
            return path;
        }

        var extension = Path.GetExtension(fileName);
        var name = Path.GetFileNameWithoutExtension(fileName);
        for (var index = 2; index < 1000; index++)
        {
            path = Path.Combine(folder, $"{name} {index}{extension}");
            if (!File.Exists(path))
            {
                return path;
            }
        }

        return Path.Combine(folder, $"{name} {Guid.NewGuid():N}{extension}");
    }

    [LibraryImport("shell32.dll", EntryPoint = "SHGetKnownFolderPath")]
    private static partial int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
