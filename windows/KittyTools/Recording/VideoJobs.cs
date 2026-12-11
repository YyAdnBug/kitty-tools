// 一段视频同一时间只做一件事（PLAN-v43 R225，mac VideoJob「同一段同时只做一件」）：转 GIF、压缩、修剪按文件登记，
// 同一段正在做时再点说「这一段还没做完」；不同的段各做各的（转 GIF、修剪不再全 App 一次一段，同 mac）。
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
    private static readonly HashSet<string> Busy = new(StringComparer.OrdinalIgnoreCase);

    private static string Folder => Path.Combine(Path.GetTempPath(), "kitty-video");

    /// <summary>这一段正在转 GIF / 压缩 / 修剪。</summary>
    public static bool IsBusy(string path) => Busy.Contains(Key(path));

    /// <summary>登记这一段；已经在做别的（或同一件）就说「这一段还没做完」、交回 false。界面线程上调。</summary>
    public static bool TryBegin(string path)
    {
        if (Busy.Add(Key(path)))
        {
            return true;
        }

        NoticeHost.Show(T("这一段还没做完"), Path.GetFileName(path), NoticeTone.Warning);
        return false;
    }

    public static void End(string path) => Busy.Remove(Key(path));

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
