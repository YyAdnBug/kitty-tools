// 录屏在 App 里修剪首尾的导出（PLAN-v43 R225，mac 第七轮体检 N5 fcbd7975 VideoExport.trim）：修剪窗口选好留下哪一段（秒），
// MediaComposition 里那一段（MediaClip.TrimTimeFromStart / TrimTimeFromEnd）按原片的编码设置（MediaEncodingProfile.CreateFromFileAsync，
// 码率按原片实际的）渲染成原文件旁边的「… 修剪版.mp4」（TrimRules.OutputPath，后缀存原文不翻），原文件不动。
// 一段同时只做一件、不同的段各剪各的（VideoJobs，同 mac VideoJob）；写在 %TEMP%\kitty-video\ 里，做完挪成正式的名字（不覆盖），
// 中途退出的下次启动删（VideoJobs.CleanUpOnStartup）。记进截图历史；从视频卡修剪的在角落叠一张修剪版的卡，从截图历史、晾衣绳修剪的不叠（同 mac）；
// 进度、取消、结果在轻提示里，结果「已修剪」+「0:42 → 0:15」。
// 和 mac 不一样（PLAN-v43 §6）：mac 原样拷贝、起点不在关键帧上时靠编辑表从起点开始放；Windows 用 Media Foundation 原样拷贝（Mp4Remux 那套
// SourceReader + SinkWriter）起点只能落在前一个关键帧、写不出编辑表，剪出来开头会多出最多一个关键帧间隔（录屏常常好几秒）——
// 所以重新编码，起点、终点都准，代价是慢一些、画质按原片码率重编一遍。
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
    /// <summary>正在剪的几段（托盘、自检看有没有在剪）。</summary>
    private static int _running;

    public static bool IsRunning => _running > 0;

    /// <summary>
    /// 把 source 的 start–end 秒另存成「… 修剪版」；交回存成的文件，没成 / 取消 / 这一段正忙是 null（提示已经出了）。
    /// showCard：从角落的视频卡、晾衣绳上修剪的，照「截完图放哪」多一张修剪版的卡（截图历史窗口里修剪的只进历史）。
    /// </summary>
    public static async Task<string?> TrimAsync(string source, double start, double end, bool showCard)
    {
        var cancel = new CancellationTokenSource();
        IAsyncOperationWithProgress<TranscodeFailureReason, double>? render = null;
        void Cancel()
        {
            cancel.Cancel();
            try
            {
                render?.Cancel();
            }
            catch
            {
                // 已经结束了。
            }
        }

        // 先登记再 await（同一段在等的空档里再点会被挡住）
        if (!VideoJobs.TryBegin(source, T("正在修剪…"), Glyphs.Cut, Cancel))
        {
            return null;
        }

        _running++;
        var temporary = VideoJobs.Temporary("trim", Path.GetExtension(source));
        try
        {
            var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            var shownPercent = 0;
            // 进度回调见过的最大值（日志里核 0–100 还是 0–1）
            var progressMax = 0.0;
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

            cancel.Token.ThrowIfCancellationRequested();
            var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(temporary)!);
            var output = await folder.CreateFileAsync(Path.GetFileName(temporary), CreationCollisionOption.ReplaceExisting);
            cancel.Token.ThrowIfCancellationRequested();
            render = composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise, profile);
            // 进度报的是百分数（0–100，同 MediaTranscoder），在后台线程来：切回界面线程再改；取消之后才到的不改。
            render.Progress = (_, progress) =>
            {
                progressMax = Math.Max(progressMax, progress);
                var percent = (int)Math.Clamp(progress, 0, 100);
                if (percent == shownPercent)
                {
                    return;
                }

                shownPercent = percent;
                queue?.TryEnqueue(() =>
                {
                    if (!cancel.IsCancellationRequested)
                    {
                        VideoJobs.Report(source, $"{percent}%", percent / 100.0);
                    }
                });
            };
            var failure = await render;
            cancel.Token.ThrowIfCancellationRequested();
            if (failure != TranscodeFailureReason.None || !File.Exists(temporary))
            {
                Log.Warn($"video.trim-failed reason={failure}");
                VideoJobs.End(source);
                NoticeHost.Show(T("没能修剪"), T("这段录屏修剪不了"), NoticeTone.Error);
                return null;
            }

            // 名字到最后才挑（这期间别处存了同名的就接着编号），不覆盖
            var final = TrimRules.OutputPath(source);
            await Task.Run(() => File.Move(temporary, final));
            var kept = (long)Math.Round(end - start);
            Log.Info($"video.trimmed size={new FileInfo(final).Length} progress-max={progressMax:0.##}");
            _ = ShotHistory.RecordFileAsync(final, ShotKind.Video);
            if (showCard)
            {
                ScreenshotCard.ShowFile(final, ShotKind.Video);
            }

            // 结果带修剪版的封面小图（mac 结果岛的前导小图）
            var poster = await VideoJobs.PosterAsync(final, gif: false);
            VideoJobs.End(source);
            NoticeHost.ShowWithImage(
                T("已修剪"),
                TrimRules.LengthChange((long)Math.Round(length.TotalSeconds), kept),
                NoticeTone.Success,
                poster,
                NoticeActions.Reveal(final), NoticeActions.Open(final));
            return final;
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            // 取消了：进度提示收起，不另说（同 mac）
            Log.Info("video.trim-cancelled");
            VideoJobs.End(source, cancelled: true);
            return null;
        }
        catch (Exception ex)
        {
            Log.Error("video.trim-failed", ex);
            VideoJobs.End(source);
            NoticeHost.Show(T("没能修剪"), T("这段录屏修剪不了"), NoticeTone.Error);
            return null;
        }
        finally
        {
            _running--;
            // cancel 不 Dispose：进度提示上的「取消」晚点一下也不会碰到释放掉的对象（它不占系统资源）
            VideoJobs.End(source);
            TryDelete(temporary);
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
            // 下次启动 VideoJobs.CleanUpOnStartup 清。
        }
    }
}
