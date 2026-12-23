// 剪贴板行首图标块用的几样图（PLAN-v9-clipboard D5）：来源程序的图标（按 exe 路径）、图片条目的缩略图（按条目 id）、链接的网站图标（按网址）。
// 都在后台取 / 解码到 24 DIP 的像素数，回 UI 线程再交给调用方；按最近用过的留 300 张（同 mac 行图标缓存 iconCount），
// 一张 24 DIP 的图几 KB，留满也就一两 MB。空闲回收不清它们（一屏十来张一起重做太贵，同 mac）。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class ClipIcons
{
    private const int Capacity = 300;

    /// <summary>图标块 24 DIP。</summary>
    private const double TileDip = 24;

    private static readonly Dictionary<string, LinkedListNode<(string Key, ImageSource? Image)>> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly LinkedList<(string Key, ImageSource? Image)> Recent = new();
    private static readonly Dictionary<string, List<Action<ImageSource>>> Pending = new(StringComparer.OrdinalIgnoreCase);

    private const string AppPrefix = "app:";

    /// <summary>图标取不到的程序（卸了、挪走了）：单独记着、不会被上面那 300 张挤掉——挤掉了又去取一遍、再说一次取不到，开着的列表就再重摆一次。</summary>
    private static readonly HashSet<string> Missing = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 有一个来源程序的图标刚知道取不到（程序删了，每个程序一次）：行右侧要改成写它的名字、标题列跟着变窄（ClipRowView.NamesSource），
    /// 开着的面板按新的情况重画一遍。
    /// </summary>
    public static event Action? AppIconMissing;

    /// <summary>
    /// 左边画不画得出来源程序的图标（mac AppIcons.icon != nil）：没有路径的（别的电脑上复制的）不行；有路径的先当取得到，取过了没有的（程序删了）不行。
    /// 只看记着的，不碰磁盘。
    /// </summary>
    public static bool HasAppIcon([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? exePath)
        => !string.IsNullOrEmpty(exePath) && Path.IsPathRooted(exePath) && !Missing.Contains(exePath);

    /// <summary>来源程序的图标；已经有就直接返回，没有就后台取、取到了回调（取不到的记下来，不再取）。</summary>
    public static ImageSource? AppIcon(string exePath, double scale, Action<ImageSource> ready)
        => Missing.Contains(exePath) ? null : Get(AppPrefix + exePath, ready, () =>
        {
            var png = ShellIcons.LoadPng(exePath, scale, TileDip);
            return Task.FromResult(png);
        });

    /// <summary>别的尺寸的程序 / 文件图标（卡片样式色带右上 40、文件卡 40，PLAN-v39），按尺寸各记一份。</summary>
    public static ImageSource? AppIcon(string exePath, double scale, double dip, Action<ImageSource> ready)
        => Get($"app{dip}:" + exePath, ready, () => Task.FromResult(ShellIcons.LoadPng(exePath, scale, dip)));

    /// <summary>图片条目的缩略图（图标块里铺满裁切；解码宽 72 px，同 mac iconPixel，高缩放屏按比例放大）。</summary>
    public static ImageSource? Thumbnail(long id, string path, double scale, Action<ImageSource> ready)
        => Get("img:" + id, ready, async () =>
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return await File.ReadAllBytesAsync(path);
        }, decodePixels: (int)Math.Round(72 * Math.Max(1, scale / 1.5)));

    /// <summary>列表里直接显示图片那一张（PLAN-v26 C2）：解码宽 = 图那一格的像素宽（调用方算好，最多 640），同一条不同宽各记一份。</summary>
    public static ImageSource? Strip(long id, string path, int pixelWidth, Action<ImageSource> ready)
        => Get($"strip:{id}:{pixelWidth}", ready, async () => File.Exists(path) ? await File.ReadAllBytesAsync(path) : null,
            decodePixels: Math.Clamp(pixelWidth, 16, 640));

    /// <summary>链接的网站图标（取过预览的，bytes 是 LinkPreviewService 记着的那份）：行首的角标 / 图标块用。</summary>
    public static ImageSource? Favicon(Uri link, byte[] bytes, Action<ImageSource> ready)
        => Get("site:" + link, ready, () => Task.FromResult<byte[]?>(bytes), decodePixels: 48);

    private static ImageSource? Get(string key, Action<ImageSource> ready, Func<Task<byte[]?>> load, int decodePixels = 0)
    {
        if (Cache.TryGetValue(key, out var node))
        {
            Recent.Remove(node);
            Recent.AddFirst(node);
            return node.Value.Image;
        }

        if (Pending.TryGetValue(key, out var waiting))
        {
            waiting.Add(ready);
            return null;
        }

        Pending[key] = new List<Action<ImageSource>> { ready };
        var queue = DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(async () =>
        {
            byte[]? bytes = null;
            try
            {
                bytes = await load();
            }
            catch (Exception ex)
            {
                Log.Warn($"clipboard.icon-failed {ex.GetType().Name}");
            }

            queue.TryEnqueue(() => _ = FinishAsync(key, bytes, decodePixels));
        });
        return null;
    }

    private static async Task FinishAsync(string key, byte[]? bytes, int decodePixels)
    {
        ImageSource? image = null;
        if (bytes is { Length: > 0 })
        {
            try
            {
                var bitmap = new BitmapImage();
                if (decodePixels > 0)
                {
                    bitmap.DecodePixelWidth = decodePixels;
                    bitmap.DecodePixelType = DecodePixelType.Physical;
                }

                using var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(bytes.AsBuffer());
                stream.Seek(0);
                await bitmap.SetSourceAsync(stream);
                image = bitmap;
            }
            catch (Exception ex)
            {
                Log.Warn($"clipboard.icon-decode-failed {ex.GetType().Name}");
            }
        }

        Remember(key, image);
        if (Pending.Remove(key, out var callbacks) && image is not null)
        {
            foreach (var callback in callbacks)
            {
                callback(image);
            }
        }

        if (image is null && key.StartsWith(AppPrefix, StringComparison.Ordinal) && Missing.Add(key[AppPrefix.Length..]))
        {
            AppIconMissing?.Invoke();
        }
    }

    private static void Remember(string key, ImageSource? image)
    {
        var node = Recent.AddFirst((key, image));
        Cache[key] = node;
        while (Recent.Count > Capacity && Recent.Last is { } oldest)
        {
            Recent.RemoveLast();
            Cache.Remove(oldest.Value.Key);
        }
    }

    /// <summary>条目删掉 / 图片换了：丢掉它的缩略图。</summary>
    public static void Forget(long id)
    {
        if (Cache.Remove("img:" + id, out var node))
        {
            Recent.Remove(node);
        }

        var prefix = $"strip:{id}:";
        foreach (var key in Cache.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).ToList())
        {
            if (Cache.Remove(key, out var strip))
            {
                Recent.Remove(strip);
            }
        }
    }
}
