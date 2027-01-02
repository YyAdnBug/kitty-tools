// 截图、录屏、录音、GIF「上传并拷贝链接」（PLAN-v51，照 mac ShotUpload.run / deliver；录制的 PLAN-v76）：入口（角落缩略图、晾衣绳、截图历史、
// 钉图的右键，和截完自动上传）都到这里——拼出传到哪（设置 + 凭据管理器）、出进度提示、截图按存出去的格式编一份（录制的就是那个文件，
// 从磁盘边读边传）、交给 Core ShotUpload 传、把链接拷进剪贴板。录制的只手动传，不跟着「截完自动上传」。
// - 没配好：手动点的打开 设置 › 截图 › 上传，自动的只出一条提示，不替人开窗口。
// - 传完时剪贴板从开始到现在没被动过才写链接；动过（又截了一张、在别处拷了字）就不冲掉它，提示上给「拷贝链接」。
// - 几张一起传各传各的，提示上是最后开始的那张的进度和取消（ponytail: 前面那几张没有按钮能取消了，同 mac）。点 × 关掉了不再冒出来，
//   传完的结果照常出；中途来了别的提示：缩到刘海两边，没有两边可缩的等那一条走了再回来（NoticeHost.Hold，R540）。
// - 日志只写扩展名、字节数、出错的种类和状态码，不写地址、名字。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class ShotUploader
{
    /// <summary>最后开始的那一次：几张一起传时进度提示的标题一样，只有它改上面的百分比。</summary>
    private static CancellationTokenSource? _owner;

    /// <summary>传到哪（Core ShotUpload.Destination）；没填全是 null。不看凭据管理器。</summary>
    public static string? Destination
        => ShotUpload.Destination(
            SettingsService.Current.ShotUploadService, SettingsService.Current.ShotUploadS3, SettingsService.Current.ShotUploadWebDav);

    /// <summary>
    /// 截完自动上传：框选、长截图、上次区域拷贝或存储成功之后调（从截图历史打开改的、钉图、识字、截图翻译不调）。没打开、没填好不传。
    /// 晚一拍再开始：调用的地方后面还要收遮罩、出卡片和「已复制截图」，「正在上传…」排在它们后面。UI 线程上调。
    /// </summary>
    public static void Auto(byte[] png, double scale)
    {
        if (SettingsService.Current.ShotUploadAuto && Destination is not null)
        {
            DispatcherQueue.GetForCurrentThread().TryEnqueue(() => _ = RunAsync(png, scale, automatic: true));
        }
    }

    /// <summary>传一张截图、把链接拷进剪贴板。png 是编好的成品，scale 是截的那块屏的缩放（按 100% 存时要）。UI 线程上调。</summary>
    public static Task RunAsync(byte[] png, double scale, bool automatic = false)
    {
        // 格式按开始这一刻的
        var format = ScreenshotOutput.Format;
        return DeliverAsync(
            format.Extension.TrimStart('.'),
            () => PreviewAsync(png),
            async () => await ScreenshotOutput.ExportAsync(png, scale, format) is { } data ? UploadSource.Of(data) : null,
            () => _ = RunAsync(png, scale),
            automatic);
    }

    /// <summary>传一个录制的文件（录屏、录音、GIF），把链接拷进剪贴板（PLAN-v76，mac ShotUpload.run(file:)）。image 是提示左边的小图。UI 线程上调。</summary>
    public static Task RunFileAsync(string file, ImageSource? image)
        => DeliverAsync(
            Path.GetExtension(file).TrimStart('.').ToLowerInvariant(),
            () => Task.FromResult(image),
            () => Task.Run<UploadSource?>(() => UploadSource.Open(file)),
            () => _ = RunFileAsync(file, image),
            automatic: false);

    /// <param name="extension">传上去叫什么后缀（小写、不带点），内容类型和链接的写法也看它。</param>
    /// <param name="open">要传的正文；null = 没能编出来。</param>
    private static async Task DeliverAsync(
        string extension, Func<Task<ImageSource?>> loadPreview, Func<Task<UploadSource?>> open, Action retry, bool automatic)
    {
        if (!Features.IsOn(Feature.Screenshot))
        {
            return;
        }

        var settings = SettingsService.Current;
        if (ShotUpload.Target(settings.ShotUploadService, settings.ShotUploadS3, settings.ShotUploadWebDav,
                name => Credentials.Get(Credentials.Target(name))) is not { } target)
        {
            if (automatic)
            {
                NoticeHost.Show(T("没能自动上传"), T("上传的设置不全，到 设置 › 截图 › 上传 里填"), NoticeTone.Warning, SettingsAction());
            }
            else
            {
                OpenSettings();
            }

            return;
        }

        // 都按开始这一刻的：链接的样子、剪贴板
        var linkFormat = settings.ShotUploadFormat;
        var clipboard = ClipboardWriter.ContentSequence;
        var preview = loadPreview();
        var queue = DispatcherQueue.GetForCurrentThread();
        // 不 Dispose：提示上的「取消」晚点一下也不会碰到释放掉的对象（同 GifService）
        var cancel = new CancellationTokenSource();
        var stop = new NoticeAction(T("取消"), cancel.Cancel);
        _owner = cancel;
        // 占着：来了别的提示不把它收掉，那一条走了自己回来（R540）
        NoticeHost.Hold(T("正在上传…"));
        NoticeHost.ShowProgress(T("正在上传…"), target.Host, double.NaN, Glyphs.Up, stop);

        void Report(int percent) => queue.TryEnqueue(() =>
        {
            if (_owner == cancel && !cancel.IsCancellationRequested)
            {
                NoticeHost.UpdateProgress(T("正在上传…"), $"{target.Host} · {percent}%", percent / 100.0);
            }
        });

        // 出结果之前先放开（NoticeHost.Release）；后来又传了一张的，那条进行中归它，这里不动
        void Done()
        {
            if (_owner == cancel)
            {
                _owner = null;
                NoticeHost.Release(T("正在上传…"));
            }
        }

        try
        {
            using var source = await open();
            if (source is null)
            {
                Done();
                NoticeHost.Show(T("上传失败"), T("没能编码这张截图"), NoticeTone.Error);
                return;
            }

            cancel.Token.ThrowIfCancellationRequested();
            var key = ShotUpload.ObjectKey(target.Prefix, DateTime.Now, extension);
            // 哈希、签名、发都在线程池上
            var link = await Task.Run(() => ShotUpload.UploadAsync(
                source, key, ShotUpload.ContentType(extension), target, WebDavTransport.CreateForUpload(), Report, cancel.Token));
            Log.Info($"upload.done ext={extension} bytes={source.Length}");
            var image = await preview;
            var text = ShotUpload.LinkText(linkFormat, link);
            Done();
            if (ClipboardWriter.ContentSequence == clipboard)
            {
                Copy(text, link, image);
            }
            else
            {
                NoticeHost.ShowWithImage(T("已上传"), link, NoticeTone.Success, image, CopyAction(text, link, image));
            }
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            // 点了「取消」：不另说。提示上点的当场就收了，刘海那张卡片上点的、缩在两边的由下面收
        }
        catch (Exception ex)
        {
            var failure = (ex as ShotUploadException)?.Failure ?? new ShotUploadFailure(ShotUploadError.Network);
            Log.Warn($"upload.failed ext={extension} {failure.Logged} {ex.GetType().Name}");
            Done();
            NoticeHost.Show(T("上传失败"), failure.Message, NoticeTone.Error,
                failure.NeedsSettings ? SettingsAction() : new NoticeAction(T("重试"), retry));
        }
        finally
        {
            Done();
        }
    }

    /// <summary>链接写进剪贴板、记进剪贴板历史；剪贴板正被别的程序占着时链接别丢，提示上留着「拷贝链接」。</summary>
    private static void Copy(string text, string link, ImageSource? image)
    {
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error, CopyAction(text, link, image));
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        NoticeHost.ShowWithImage(T("链接已拷贝"), link, NoticeTone.Success, image);
    }

    private static NoticeAction CopyAction(string text, string link, ImageSource? image)
        => new(T("拷贝链接"), () => Copy(text, link, image));

    private static NoticeAction SettingsAction() => new(T("打开设置"), OpenSettings, Opens: true);

    private static void OpenSettings() => ShellRuntime.Instance?.ShowSettingsItem("screenshot.uploadService");

    /// <summary>提示左边的小图：开始传时就去解，解不出来就不带。</summary>
    private static async Task<ImageSource?> PreviewAsync(byte[] png)
    {
        try
        {
            return await ImageCodec.ToBitmapAsync(png, 64);
        }
        catch (Exception ex)
        {
            Log.Warn($"upload.preview-failed {ex.GetType().Name}");
            return null;
        }
    }
}
