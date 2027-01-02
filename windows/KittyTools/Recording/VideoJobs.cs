// 一段视频同一时间只做一件事（PLAN-v43 R225，mac VideoJob「同一段同时只做一件」）：转 GIF、压缩、修剪按文件登记，
// 同一段正在做时再点，把正在做的那条进度再亮一次、写「这一段还没做完」、照样带「取消」（PLAN-v66，mac VideoJob.start；以前另出一条警告）；
// 不同的段各做各的（同 mac，压缩也是）。进度提示都从这里出：做到几分之几记在这儿，再亮的时候进度条不从头来。
// 写到一半的文件都放在 %TEMP%\kitty-video\ 里（不进录屏文件夹、资源管理器里看不见），做完再挪到正式的名字；
// 中途退出留下的启动时删掉（CleanUpOnStartup，同 mac Prefs.compressingFiles 记账删；正写着的跳过）。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class VideoJobs
{
    private sealed class Job(string title, string glyph, Action cancel)
    {
        public string Title { get; } = title;

        public string Glyph { get; } = glyph;

        public Action Cancel { get; } = cancel;

        public double Fraction { get; set; }

        public string Detail { get; set; } = "0%";
    }

    private static readonly Dictionary<string, Job> Running = new(StringComparer.OrdinalIgnoreCase);

    private static string Folder => Path.Combine(Path.GetTempPath(), "kitty-video");

    /// <summary>这一段正在转 GIF / 压缩 / 修剪。</summary>
    public static bool IsBusy(string path) => Running.ContainsKey(Key(path));

    /// <summary>
    /// 登记这一段、亮出进度（title 如「正在转成 GIF…」，glyph 是它自己的符号、进行中一直呼吸，cancel 是提示上的「取消」）；已经在做别的（或同一件）就把那一条再亮一次、
    /// 交回 false。界面线程上调。
    /// </summary>
    public static bool TryBegin(string path, string title, string glyph, Action cancel)
    {
        if (Running.TryGetValue(Key(path), out var busy))
        {
            NoticeHost.ShowProgress(busy.Title, T("这一段还没做完"), busy.Fraction, busy.Glyph, new NoticeAction(T("取消"), busy.Cancel));
            return false;
        }

        Running[Key(path)] = new Job(title, glyph, cancel);
        // 占着：来了别的提示不把它收掉，那一条走了自己回来（R540）
        NoticeHost.Hold(title);
        NoticeHost.ShowProgress(title, "0%", 0, glyph, new NoticeAction(T("取消"), cancel));
        return true;
    }

    /// <summary>走了一格（detail 如「只转前 60 秒 · 43%」，fraction 0–1）。界面线程上调；已经做完、取消了的不改。</summary>
    public static void Report(string path, string detail, double fraction)
    {
        if (Running.TryGetValue(Key(path), out var job))
        {
            (job.Detail, job.Fraction) = (detail, fraction);
            NoticeHost.UpdateProgress(job.Title, detail, fraction);
        }
    }

    /// <summary>
    /// 做完、没做成、取消了都要调，**在出结果提示之前**（NoticeHost.Release；先出结果的话它还占着，会把放在一边的另一件顶掉）；调第二次什么都不做。
    /// 还有别的段在做同一种活时，那条进行中留给它、「取消」换成它的。cancelled：取消了的，提示收起、不另说（同 mac）。
    /// </summary>
    public static void End(string path, bool cancelled = false)
    {
        if (!Running.Remove(Key(path), out var job))
        {
            return;
        }

        if (Running.Values.LastOrDefault(other => other.Title == job.Title) is { } rest)
        {
            NoticeHost.ShowProgress(rest.Title, rest.Detail, rest.Fraction, rest.Glyph, new NoticeAction(T("取消"), rest.Cancel));
        }
        else if (cancelled)
        {
            NoticeHost.HideIfShowing(job.Title);
        }
        else
        {
            NoticeHost.Release(job.Title);
        }
    }

    /// <summary>写到一半用的临时文件（kind 是 gif / trim / compress，extension 带点）。</summary>
    public static string Temporary(string kind, string extension)
    {
        Directory.CreateDirectory(Folder);
        return Path.Combine(Folder, $"{kind}-{Guid.NewGuid():N}{extension}");
    }

    /// <summary>启动时：上次没做完留下的临时文件删掉；正写着的（另一份 Kitty 开着）删不动就跳过。</summary>
    public static void CleanUpOnStartup()
    {
        if (!Directory.Exists(Folder))
        {
            return;
        }

        var removed = 0;
        foreach (var file in Directory.EnumerateFiles(Folder))
        {
            try
            {
                File.Delete(file);
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 别的进程正写着
            }
        }

        if (removed > 0)
        {
            Log.Info($"video.leftovers-removed count={removed}");
        }
    }

    /// <summary>
    /// 结果提示前面的小图（mac 结果岛的前导小图）：GIF 取第一帧（不动），视频取封面（截图历史同一张）；取不到 null（照旧画语气图标）。
    /// </summary>
    public static async Task<ImageSource?> PosterAsync(string path, bool gif)
    {
        try
        {
            var bitmap = new BitmapImage { DecodePixelHeight = 64 };
            if (gif)
            {
                bitmap.AutoPlay = false;
                var file = await StorageFile.GetFileFromPathAsync(path);
                using var stream = await file.OpenReadAsync();
                await bitmap.SetSourceAsync(stream);
                return bitmap;
            }

            if (await ShotHistory.VideoPosterAsync(path) is not { } png)
            {
                return null;
            }

            using var memory = new InMemoryRandomAccessStream();
            await memory.WriteAsync(png.AsBuffer());
            memory.Seek(0);
            await bitmap.SetSourceAsync(memory);
            return bitmap;
        }
        catch (Exception ex)
        {
            Log.Warn($"video.poster-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static string Key(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch
        {
            return path;
        }
    }
}
