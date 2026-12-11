// 录屏转 GIF（PLAN-v6 第 3 批）：MediaComposition 从 MP4 按 10 fps 抽帧（长边 800），
// 每帧八叉树量化成 ≤ 256 色 + 局部调色板，交给 GifWriter 流式写出循环 GIF。
// 进度写在 GifService.Progress；托盘那一项显示「转 GIF 43%」；能取消。
// 录制条开着「GIF」时停下后也走这里（PLAN-v43 R224，mac 0.11.0 issue #73）：note 是先说的一句（录满 1 分钟自动停了），
// fromRecording 时转不成 / 取消不自己出提示、交回 null，由 RecordingHost 把录像照常存成录屏并说一声。
// 提示的话照 mac VideoJob.gif（PLAN-v43 §7）：进度「正在转成 GIF…」+ 百分比（超过 60 秒的先说「只转前 60 秒」），好了「已存成 GIF」+ 大小，
// 转不成「没能转成 GIF」，取消了进度提示收起、不另说。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class GifService
{
    private static CancellationTokenSource? _cancel;

    public static double Progress { get; private set; }

    public static bool IsRunning => _cancel is not null;

    /// <summary>正在转的那一段（修剪窗口认「这一段还没做完」）；没在转是 null。</summary>
    public static string? Source { get; private set; }

    public static async Task<string?> ConvertLastAsync()
    {
        var path = RecordingHost.LastPath;
        if (path is null || !File.Exists(path))
        {
            NoticeHost.Show(T("没有可转换的录屏"), T("先录一段"), NoticeTone.Warning);
            return null;
        }

        return await ConvertAsync(path);
    }

    public static async Task<string?> ConvertAsync(string source, string? note = null, bool fromRecording = false)
    {
        if (IsRunning)
        {
            if (!fromRecording)
            {
                NoticeHost.Show(T("正在转成 GIF…"),
                    string.Equals(Source, source, StringComparison.OrdinalIgnoreCase) ? T("这一段还没做完") : T("等这一轮做完"),
                    NoticeTone.Warning);
            }

            return null;
        }

        // 进度那一行（mac ShelfCard.progressDetail）：先说的那一句（录满 1 分钟、只转前 60 秒）+ 百分比
        var longNote = note;
        string Detail(int percent) => longNote is null ? $"{percent}%" : $"{longNote} · {percent}%";

        _cancel = new CancellationTokenSource();
        Source = source;
        Progress = 0;
        var final = Path.ChangeExtension(source, ".gif");
        var temporary = final + ".tmp";
        try
        {
            // 报得出百分比：轻提示带细进度条（PLAN-v7 §3.4），这个循环在 UI 线程上，直接调。
            var cancel = new NoticeAction(T("取消"), Cancel);
            NoticeHost.ShowProgress(T("正在转成 GIF…"), Detail(0), 0, cancel);
            var shownPercent = 0;
            var file = await StorageFile.GetFileFromPathAsync(source);
            var clip = await MediaClip.CreateFromFileAsync(file);
            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            var properties = clip.GetVideoEncodingProperties();
            if (longNote is null && clip.OriginalDuration.TotalSeconds > GifRules.MaxSeconds)
            {
                longNote = T("只转前 60 秒");
            }

            var target = GifRules.TargetSize((int)properties.Width, (int)properties.Height);
            var seconds = Math.Min(GifRules.MaxSeconds, clip.OriginalDuration.TotalSeconds);
            var frames = Math.Max(1, (int)(seconds * GifRules.TargetFps));
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var writer = new GifWriter(stream, target.Width, target.Height, 100 / GifRules.TargetFps))
            {
                for (var index = 0; index <= frames; index++)
                {
                    _cancel.Token.ThrowIfCancellationRequested();
                    var secondsAt = index / (double)GifRules.TargetFps;
                    using var image = await composition.GetThumbnailAsync(
                        TimeSpan.FromSeconds(secondsAt), target.Width, target.Height,
                        VideoFramePrecision.NearestFrame);
                    var bgra = await DecodeAsync(image, target.Width, target.Height);
                    if (bgra is null)
                    {
                        continue;
                    }

                    var (indices, palette) = OctreeQuantizer.Quantize(bgra, target.Width, target.Height);
                    writer.AddFrameWithPalette(indices, palette);
                    Progress = (double)index / frames;
                    var percent = (int)(Progress * 100);
                    if (percent != shownPercent)
                    {
                        shownPercent = percent;
                        NoticeHost.ShowProgress(T("正在转成 GIF…"), Detail(percent), Progress, cancel);
                    }
                    if (writer.Frames >= GifRules.MaxFrames(GifRules.TargetFps))
                    {
                        break;
                    }
                }

                writer.Finish();
            }

            if (File.Exists(final))
            {
                File.Delete(final);
            }

            File.Move(temporary, final, overwrite: true);
            var size = new FileInfo(final).Length;
            Log.Info($"video.gif {Path.GetFileName(final)} size={size}");
            _ = ShotHistory.RecordFileAsync(final, ShotKind.Gif);
            ScreenshotCard.ShowFile(final, ShotKind.Gif);
            var bytes = size < 1024 * 1024 ? $"{Math.Max(1, size / 1024)} KB" : $"{size / 1024.0 / 1024.0:F1} MB";
            NoticeHost.Show(T("已存成 GIF"), longNote is null ? bytes : $"{longNote} · {bytes}", NoticeTone.Normal,
                NoticeActions.Reveal(final), NoticeActions.Open(final));
            return final;
        }
        catch (OperationCanceledException)
        {
            // 取消了：进度提示收起，不另说（同 mac）
            NoticeHost.HideNow();
            return null;
        }
        catch (Exception ex)
        {
            Log.Error("video.gif-failed", ex);
            if (!fromRecording)
            {
                NoticeHost.Show(T("没能转成 GIF"), T("解码 / 编码失败，详情看日志"), NoticeTone.Error);
            }

            return null;
        }
        finally
        {
            _cancel?.Dispose();
            _cancel = null;
            Source = null;
            Progress = 0;
            TryDelete(temporary);
        }
    }

    public static void Cancel()
    {
        try
        {
            _cancel?.Cancel();
        }
        catch
        {
            // 已经结束了。
        }
    }

    private static async Task<byte[]?> DecodeAsync(IRandomAccessStreamWithContentType image, int width, int height)
    {
        try
        {
            var decoder = await BitmapDecoder.CreateAsync(image);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
            var buffer = new Windows.Storage.Streams.Buffer((uint)(width * height * 4));
            bitmap.CopyToBuffer(buffer);
            return buffer.ToArray();
        }
        catch (Exception ex)
        {
            Log.Warn($"video.gif-decode {ex.GetType().Name}");
            return null;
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
