// 录屏转 GIF（PLAN-v6 第 3 批；PLAN-v43 R224 照 mac VideoExport）：MediaComposition 从 MP4 按帧率一张张抽（宽不超过这一档、高取偶数，
// 最多前 60 秒，GifRules），每帧八叉树量化成 ≤ 256 色 + 局部调色板，交给 GifWriter 流式写出循环 GIF。
// 小 / 中 / 大三档（PLAN-v76）：设置 › 录制「GIF 大小」，右键「转成 GIF ▸」选一档就记住；转的是开始那一刻记着的。量化和写帧在线程池上
// （大的一帧一百多万个像素，留在界面上会一顿一顿的）。
// 一段同时只做一件、不同的段各转各的（VideoJobs，同 mac）；写到 %TEMP%\kitty-video\ 里，转好挪成「<原名>.gif」（重名加序号，不覆盖）。
// 进度写在 GifService.Progress（最近报的那一段）；托盘那一项显示「转 GIF 43%」；进度提示上能取消（只取消这一段）。
// 录制条开着「GIF」时停下后也走这里（mac 0.11.0 issue #73）：note 是先说的一句（录满 1 分钟自动停了）；转不成 / 取消交回 null，
// RecordingHost 把录像照常存成录屏。
// 提示的话照 mac VideoJob.gif：进度「正在转成 GIF…」+ 百分比（超过 60 秒的先说「只转前 60 秒」），好了「已存成 GIF」+ 大小，
// 转不成「没能转成 GIF」+ 原因，取消了进度提示收起、不另说。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class GifService
{
    /// <summary>正在转的几段，各自的取消。</summary>
    private static readonly Dictionary<string, CancellationTokenSource> Jobs = new(StringComparer.OrdinalIgnoreCase);

    public static double Progress { get; private set; }

    /// <summary>现在记着的是哪一档（设置 RecordGifSize）。</summary>
    public static GifSize Size => GifRules.Size(SettingsService.Current.RecordGifSize);

    /// <summary>
    /// 右键「转成 GIF ▸」（卡片、晾衣绳、截图历史共用，mac ShelfCard.gifMenu）：三档，打勾的是上次那档；选一档就记住、按它转。
    /// </summary>
    public static MenuFlyoutSubItem Menu(Action convert)
    {
        var menu = new MenuFlyoutSubItem { Text = T("转成 GIF") };
        foreach (var size in Enum.GetValues<GifSize>())
        {
            var item = new ToggleMenuFlyoutItem { Text = GifRules.MenuTitle(size), IsChecked = size == Size };
            item.Click += (_, _) =>
            {
                SettingsService.Current.RecordGifSize = GifRules.Key(size);
                SettingsService.Save();
                convert();
            };
            menu.Items.Add(item);
        }

        return menu;
    }

    public static bool IsRunning => Jobs.Count > 0;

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

    /// <summary>
    /// 把 source 转成同名 .gif；交回存成的文件，转不成 / 取消 / 这一段正忙是 null（提示已经出了）。
    /// showCard：做好的照「截完图放哪」出一张卡 / 挂上晾衣绳；从截图历史窗口转的只进历史（mac fc2d046f）。
    /// </summary>
    public static async Task<string?> ConvertAsync(string source, string? note = null, bool showCard = true)
    {
        var cancel = new CancellationTokenSource();
        if (!VideoJobs.TryBegin(source, T("正在转成 GIF…"), Glyphs.Gif, cancel.Cancel))
        {
            return null;
        }

        Jobs[source] = cancel;
        Progress = 0;
        // 进度那一行（mac ShelfCard.progressDetail）：先说的那一句（录满 1 分钟、只转前 60 秒）+ 百分比
        var longNote = note;
        string Detail(int percent) => longNote is null ? $"{percent}%" : $"{longNote} · {percent}%";
        var temporary = VideoJobs.Temporary("gif", ".gif");
        try
        {
            // 这个循环在 UI 线程上，直接报
            VideoJobs.Report(source, Detail(0), 0);
            var shownPercent = 0;
            var file = await StorageFile.GetFileFromPathAsync(source);
            var clip = await MediaClip.CreateFromFileAsync(file);
            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            var properties = clip.GetVideoEncodingProperties();
            if (properties.Width == 0 || properties.Height == 0)
            {
                throw new InvalidDataException(T("视频里没有画面"));
            }

            if (longNote is null && clip.OriginalDuration.TotalSeconds > GifRules.MaxSeconds)
            {
                longNote = T("只转前 60 秒");
            }

            // 读一次记着：转到一半换了档不管
            var size = Size;
            var target = GifRules.TargetSize((int)properties.Width, (int)properties.Height, size);
            var frames = GifRules.FrameCount(clip.OriginalDuration.TotalSeconds, size);
            if (frames == 0)
            {
                throw new InvalidDataException(T("视频里没有画面"));
            }

            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var writer = new GifWriter(stream, target.Width, target.Height, GifRules.FrameDelay(size)))
            {
                for (var index = 0; index < frames; index++)
                {
                    cancel.Token.ThrowIfCancellationRequested();
                    var secondsAt = index / (double)GifRules.Fps(size);
                    using var image = await composition.GetThumbnailAsync(
                        TimeSpan.FromSeconds(secondsAt), target.Width, target.Height,
                        VideoFramePrecision.NearestFrame);
                    var bgra = await DecodeAsync(image, target.Width, target.Height);
                    if (bgra is null)
                    {
                        // 少一帧时间轴就短一截，录成 GIF 的那条路接着还会删掉原来的录像：有一帧解不出来就算没转成（复查 6，同 mac）
                        Log.Warn($"video.gif-frame-lost index={index} of={frames}");
                        throw new InvalidDataException(T("没能写入 GIF 文件"));
                    }

                    await Task.Run(() =>
                    {
                        var (indices, palette) = OctreeQuantizer.Quantize(bgra, target.Width, target.Height);
                        writer.AddFrameWithPalette(indices, palette);
                    });
                    Progress = (double)(index + 1) / frames;
                    var percent = (int)(Progress * 100);
                    if (percent != shownPercent && !cancel.IsCancellationRequested)
                    {
                        shownPercent = percent;
                        VideoJobs.Report(source, Detail(percent), Progress);
                    }
                }

                cancel.Token.ThrowIfCancellationRequested();
                if (writer.Frames == 0)
                {
                    throw new InvalidDataException(T("没能写入 GIF 文件"));
                }

                writer.Finish();
            }

            // 存成「<原名>.gif」，重名加序号（同 mac savedURL），不覆盖别人的文件
            var final = GifRules.OutputPath(source);
            await Task.Run(() => File.Move(temporary, final));
            var bytes = new FileInfo(final).Length;
            Log.Info($"video.gif size={GifRules.Key(size)} bytes={bytes}");
            _ = ShotHistory.RecordFileAsync(final, ShotKind.Gif);
            if (showCard)
            {
                ScreenshotCard.ShowFile(final, ShotKind.Gif);
            }

            // 结果带第一帧的小图（mac 结果岛的前导小图）
            var poster = await VideoJobs.PosterAsync(final, gif: true);
            VideoJobs.End(source);
            NoticeHost.ShowWithImage(T("已存成 GIF"), longNote is null ? Sizes.Text(bytes) : $"{longNote} · {Sizes.Text(bytes)}", NoticeTone.Success,
                poster, NoticeActions.Reveal(final), NoticeActions.Open(final));
            return final;
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            // 取消了：进度提示收起，不另说（同 mac）
            VideoJobs.End(source, cancelled: true);
            return null;
        }
        catch (Exception ex)
        {
            Log.Error("video.gif-failed", ex);
            VideoJobs.End(source);
            NoticeHost.Show(T("没能转成 GIF"), ex is InvalidDataException ? ex.Message : T("解码 / 编码失败，详情看日志"), NoticeTone.Error);
            return null;
        }
        finally
        {
            Jobs.Remove(source);
            // cancel 不 Dispose：进度提示上的「取消」晚点一下也不会碰到释放掉的对象（它不占系统资源）
            VideoJobs.End(source);
            if (Jobs.Count == 0)
            {
                Progress = 0;
            }

            TryDelete(temporary);
        }
    }

    /// <summary>只取消这一段（角落卡被关掉时取消它自己起的那一次，PLAN-v42 A13；并 PLAN-v38 时加的）。</summary>
    public static void Cancel(string source)
    {
        if (Jobs.TryGetValue(source, out var job))
        {
            try
            {
                job.Cancel();
            }
            catch
            {
                // 已经结束了。
            }
        }
    }

    /// <summary>取消正在转的全部（托盘那一项）。</summary>
    public static void Cancel()
    {
        foreach (var job in Jobs.Values.ToList())
        {
            try
            {
                job.Cancel();
            }
            catch
            {
                // 已经结束了。
            }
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
