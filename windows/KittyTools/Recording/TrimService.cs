// 录屏在 App 里修剪首尾的导出（PLAN-v43 R225，mac 第七轮体检 N5 fcbd7975 VideoExport.trim）：修剪窗口选好留下哪一段（秒），
// MediaComposition 里那一段（MediaClip.TrimTimeFromStart / TrimTimeFromEnd）按原片的编码设置（MediaEncodingProfile.CreateFromFileAsync，
// 码率按原片实际的）渲染成原文件旁边的「… 修剪版.mp4」（TrimRules.OutputPath，后缀存原文不翻），原文件不动；先写隐藏的临时名、做完再改名。
// 记进截图历史；从视频卡修剪的在角落叠一张修剪版的卡，从截图历史、晾衣绳修剪的不叠（同 mac）；进度、取消、结果在轻提示里，
// 结果「已修剪」+「0:42 → 0:15」。临时文件的路径记在设置里（TrimTempPath），中途退出的下次启动删掉（同 mac Prefs.compressingFiles）。
// 和 mac 不一样（PLAN-v43 §6）：mac 是原样拷贝（不重新编码，起点不在关键帧上时靠编辑表）；Windows 的编辑接口剪片段要重新编码一遍，
// 画质按原片码率、慢一些。转 GIF 用的是同一套 Windows.Media.Editing（GifService），没打包的桌面程序、AOT 下已经在用。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Foundation;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace KittyTools;

internal static class TrimService
{
    private static IAsyncOperationWithProgress<TranscodeFailureReason, double>? _running;

    public static bool IsRunning => _running is not null;

    /// <summary>
    /// 把 source 的 start–end 秒另存成「… 修剪版」；交回存成的文件，没成 / 取消是 null（提示已经出了）。
    /// showCard：从角落的视频卡修剪的，在角落叠一张修剪版的卡。
    /// </summary>
    public static async Task<string?> TrimAsync(string source, double start, double end, bool showCard)
    {
        if (IsRunning)
        {
            NoticeHost.Show(T("正在修剪…"), T("等这一轮做完"), NoticeTone.Warning);
            return null;
        }

        var final = TrimRules.OutputPath(source);
        var directory = Path.GetDirectoryName(final) ?? Path.GetTempPath();
        var temporary = Path.Combine(directory, $".kitty-trim-{Guid.NewGuid():N}.tmp{Path.GetExtension(source)}");
        var cancelled = false;
        try
        {
            var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            var cancel = new NoticeAction(T("取消"), () =>
            {
                cancelled = true;
                Cancel();
            });
            var shownPercent = 0;
            NoticeHost.ShowProgress(T("正在修剪…"), "0%", 0, cancel);
            var file = await StorageFile.GetFileFromPathAsync(source);
            var clip = await MediaClip.CreateFromFileAsync(file);
            var length = clip.OriginalDuration;
            clip.TrimTimeFromStart = TimeSpan.FromSeconds(start);
            clip.TrimTimeFromEnd = length - TimeSpan.FromSeconds(Math.Min(end, length.TotalSeconds));
            var composition = new MediaComposition();
            composition.Clips.Add(clip);

            // 编码照原片（分辨率、帧率、音轨），码率按原片实际的（同 CompressionService 的算法，只是不打折）
            var profile = await MediaEncodingProfile.CreateFromFileAsync(file);
            if (profile.Video is not null)
            {
                var video = await file.Properties.GetVideoPropertiesAsync();
                var seconds = Math.Max(1, video.Duration.TotalSeconds);
                var actual = (uint)(new FileInfo(source).Length * 8 / seconds);
                profile.Video.Bitrate = Math.Max(200_000u, actual == 0 ? video.Bitrate : actual);
            }

            SettingsService.Current.TrimTempPath = temporary;
            SettingsService.Save();
            var folder = await StorageFolder.GetFolderFromPathAsync(directory);
            var output = await folder.CreateFileAsync(Path.GetFileName(temporary), CreationCollisionOption.ReplaceExisting);
            var render = composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise, profile);
            _running = render;
            // 进度报的是百分数（0–100，同 MediaTranscoder），在后台线程来：切回界面线程再改；结束之后才到的不改。
            render.Progress = (_, progress) =>
            {
                var percent = (int)Math.Clamp(progress, 0, 100);
                if (percent == shownPercent)
                {
                    return;
                }

                shownPercent = percent;
                queue?.TryEnqueue(() =>
                {
                    if (_running is not null)
                    {
                        NoticeHost.ShowProgress(T("正在修剪…"), $"{percent}%", percent / 100.0, cancel);
                    }
                });
            };
            var failure = await render;
            _running = null;
            if (failure != TranscodeFailureReason.None || !File.Exists(temporary))
            {
                Log.Warn($"video.trim-failed reason={failure}");
                NoticeHost.Show(T("没能修剪"), T("这段录屏修剪不了"), NoticeTone.Error);
                return null;
            }

            // 改名时目标被占了（这期间别处存了同名的）就再起一个，不覆盖
            if (File.Exists(final))
            {
                final = TrimRules.OutputPath(source);
            }

            File.Move(temporary, final);
            var kept = (long)Math.Round(end - start);
            Log.Info($"video.trimmed size={new FileInfo(final).Length}");
            _ = ShotHistory.RecordFileAsync(final, ShotKind.Video);
            if (showCard)
            {
                ScreenshotCard.ShowFile(final, ShotKind.Video);
            }

            NoticeHost.Show(
                T("已修剪"),
                TrimRules.LengthChange((long)Math.Round(length.TotalSeconds), kept),
                NoticeTone.Normal,
                NoticeActions.Reveal(final), NoticeActions.Open(final));
            return final;
        }
        catch (Exception ex) when (cancelled || ex is OperationCanceledException or TaskCanceledException)
        {
            // 取消了：进度提示收起，不另说（同 mac）
            Log.Info("video.trim-cancelled");
            NoticeHost.HideNow();
            return null;
        }
        catch (Exception ex)
        {
            Log.Error("video.trim-failed", ex);
            NoticeHost.Show(T("没能修剪"), T("这段录屏修剪不了"), NoticeTone.Error);
            return null;
        }
        finally
        {
            _running = null;
            TryDelete(temporary);
            if (SettingsService.Current.TrimTempPath == temporary)
            {
                SettingsService.Current.TrimTempPath = null;
                SettingsService.Save();
            }
        }
    }

    /// <summary>上次修剪到一半退出留下的隐藏临时文件：启动时删掉（只删记下的那一个，名字得是 .kitty-trim- 开头的）。</summary>
    public static void CleanUpOnStartup()
    {
        if (SettingsService.Current.TrimTempPath is not { } leftover)
        {
            return;
        }

        if (Path.GetFileName(leftover).StartsWith(".kitty-trim-", StringComparison.Ordinal))
        {
            TryDelete(leftover);
        }

        SettingsService.Current.TrimTempPath = null;
        SettingsService.Save();
        Log.Info("video.trim-leftover-removed");
    }

    public static void Cancel()
    {
        try
        {
            _running?.Cancel();
        }
        catch
        {
            // 已经结束了。
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 留给系统清理。
        }
    }
}
