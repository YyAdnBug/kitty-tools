// 录屏压缩（PLAN-v6 第 3 批）：MediaTranscoder 把 MP4 重编一遍，码率降到原来的 45%（目标 < 60%）；
// 分辨率 / 帧率 / 音轨不变，输出「原名 压缩版.mp4」。进度写在 CompressionService.Progress，托盘那一项显示「压缩中 43%」。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Foundation;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace KittyTools;

internal static class CompressionService
{
    private static IAsyncActionWithProgress<double>? _running;

    public static double Progress { get; private set; }

    public static bool IsRunning => _running is not null;

    /// <summary>正在压的那一段（修剪窗口认「这一段还没做完」，PLAN-v43）；没在压是 null。</summary>
    public static string? Source { get; private set; }

    public static async Task<string?> CompressLastAsync()
    {
        var path = RecordingHost.LastPath;
        if (path is null || !File.Exists(path))
        {
            NoticeHost.Show(T("没有可压缩的录屏"), T("先录一段"), NoticeTone.Warning);
            return null;
        }

        return await CompressAsync(path);
    }

    public static async Task<string?> CompressAsync(string source)
    {
        if (IsRunning)
        {
            NoticeHost.Show(T("正在压缩"), T("等这一轮做完"), NoticeTone.Warning);
            return null;
        }

        var original = new FileInfo(source).Length;
        var final = CompressionRules.OutputPath(source);
        var temporary = Path.Combine(
            Path.GetDirectoryName(final) ?? ".", $".kitty-compress-{Guid.NewGuid():N}.tmp.mp4");
        Progress = 0;
        Source = source;
        try
        {
            // 报得出百分比：轻提示带细进度条（PLAN-v7 §3.4）。进度回调在后台线程，切回 UI 线程再改；
            // 压缩结束（_running 清空）之后才到的回调不再改，免得盖掉结果提示。
            var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            var shownPercent = 0;
            var cancel = new NoticeAction(T("取消"), Cancel);
            NoticeHost.ShowProgress(T("正在压缩录屏"), T("目标不超过原文件的 60% · {0}%", 0), 0, cancel);
            var file = await StorageFile.GetFileFromPathAsync(source);
            var profile = await MediaEncodingProfile.CreateFromFileAsync(file);
            var video = await file.Properties.GetVideoPropertiesAsync();
            if (profile.Video is not null)
            {
                var seconds = Math.Max(1, video.Duration.TotalSeconds);
                var actual = (uint)(original * 8 / seconds);
                var sourceBitrate = actual == 0 ? video.Bitrate : actual;
                profile.Video.Bitrate = Math.Max(
                    200_000u, (uint)(sourceBitrate * CompressionRules.BitrateRatio));
                Log.Info($"video.compress-profile source={sourceBitrate} profile={profile.Video.Bitrate}");
            }

            var audio = MediaEncodingProfile.CreateM4a(AudioEncodingQuality.Medium);
            profile.Audio ??= audio.Audio;
            profile.Audio.Bitrate = 160_000;
            profile.Audio.SampleRate = 48_000;
            profile.Audio.ChannelCount = 2;

            var folder = await StorageFolder.GetFolderFromPathAsync(
                Path.GetDirectoryName(temporary) ?? Path.GetTempPath());
            var output = await folder.CreateFileAsync(
                Path.GetFileName(temporary), CreationCollisionOption.ReplaceExisting);
            var transcoder = new MediaTranscoder();
            var prepared = await transcoder.PrepareFileTranscodeAsync(file, output, profile);
            if (!prepared.CanTranscode)
            {
                NoticeHost.Show(T("没能压缩"), T("这台机器不支持重新编码这个文件"), NoticeTone.Error);
                return null;
            }

            var action = prepared.TranscodeAsync();
            _running = action;
            // TranscodeAsync 报的是百分数（0–100，见 learn.microsoft.com「Transcode media files」），
            // Progress 存 0–1（托盘菜单按 Progress * 100 显示）。
            action.Progress = (_, progress) =>
            {
                Progress = Math.Clamp(progress / 100, 0, 1);
                var percent = (int)Math.Clamp(progress, 0, 100);
                Log.Info($"video.compress-progress {percent}");
                if (percent != shownPercent)
                {
                    shownPercent = percent;
                    queue?.TryEnqueue(() =>
                    {
                        if (_running is not null)
                        {
                            NoticeHost.ShowProgress(
                                T("正在压缩录屏"), T("目标不超过原文件的 60% · {0}%", percent), percent / 100.0, cancel);
                        }
                    });
                }
            };
            await action;
            _running = null;
            if (!File.Exists(temporary))
            {
                NoticeHost.Show(T("没能压缩"), T("转码没有写出文件"), NoticeTone.Error);
                return null;
            }

            if (File.Exists(final))
            {
                File.Delete(final);
            }

            File.Move(temporary, final, overwrite: true);
            var size = new FileInfo(final).Length;
            var percent = original == 0 ? 0 : size * 100 / original;
            Log.Info($"video.compressed from={original} to={size} percent={percent}");
            _ = ShotHistory.RecordFileAsync(final, ShotKind.Video);
            ScreenshotCard.ShowFile(final, ShotKind.Video);
            NoticeHost.Show(
                T("压缩完成"),
                T("{0:F1} MB（原来的 {1}%）· {2}", size / 1024.0 / 1024.0, percent, Path.GetFileName(final)),
                CompressionRules.IsSmallEnough(original, size) ? NoticeTone.Normal : NoticeTone.Warning,
                NoticeActions.Reveal(final), NoticeActions.Open(final));
            return final;
        }
        catch (Exception ex)
        {
            Log.Error("video.compress-failed", ex);
            NoticeHost.Show(T("没能压缩"), T("转码失败，详情看日志"), NoticeTone.Error);
            return null;
        }
        finally
        {
            _running = null;
            Progress = 0;
            Source = null;
            TryDelete(temporary);
        }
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
