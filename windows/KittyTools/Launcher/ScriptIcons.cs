// 脚本头部 icon 写的 https 网址图标（PLAN-v41 复查 MD:76，照 mac ScriptIcons.fetch）：第一次要画时在后台取一次——
// 数据目录 script-icons\ 里有缓存（按网址的 SHA-256 起名）就读缓存，没有才下载：只认 https（跳到 http 的不要）、状态 200、
// 整次 10 秒、边收边数不超过 1 MB、文件头是认得的图片，存进缓存，以后不再联网（网址改了才是另一张）。
// 取不到的这次运行里不再试（mac requested）；取到了叫启动器重画一次。下载来、还没看过的脚本不带网址图标（ScriptLibrary.DropUntrustedIcons）。
// 日志里不写网址。
using System.Net;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class ScriptIcons
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler { UseCookies = false })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    /// <summary>取过的（null = 取不到）；只在界面线程上碰。</summary>
    private static readonly Dictionary<string, byte[]?> Loaded = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Requested = new(StringComparer.Ordinal);

    public static string Folder => Path.Combine(Paths.DataDirectory, "script-icons");

    /// <summary>取到了的图片字节；还没取过就在后台取一次，取到了在界面线程上调 loaded。界面线程调。</summary>
    public static byte[]? Remote(string url, Action loaded)
    {
        if (Loaded.TryGetValue(url, out var bytes))
        {
            return bytes;
        }

        if (!Requested.Add(url))
        {
            return null;
        }

        var queue = DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(() => FetchAsync(url)).ContinueWith(task => queue?.TryEnqueue(() =>
        {
            var data = task.IsCompletedSuccessfully ? task.Result : null;
            Loaded[url] = data;
            if (data is not null)
            {
                loaded();
            }
        }), TaskScheduler.Default);
        return null;
    }

    private static async Task<byte[]?> FetchAsync(string url)
    {
        var file = Path.Combine(Folder, ScriptIconCache.CacheName(url));
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length <= ScriptIconCache.RemoteLimit &&
                await File.ReadAllBytesAsync(file) is var cached && ScriptIconCache.IsImage(cached))
            {
                return cached;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"script.icon-cache {ex.GetType().Name}");
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (response.StatusCode != HttpStatusCode.OK || response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps ||
                response.Content.Headers.ContentLength > ScriptIconCache.RemoteLimit)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(chunk, cts.Token)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > ScriptIconCache.RemoteLimit)
                {
                    return null;
                }
            }

            var data = buffer.ToArray();
            if (!ScriptIconCache.IsImage(data))
            {
                return null;
            }

            // 先写临时名再改名：写到一半的不会被下次当成缓存
            Directory.CreateDirectory(Folder);
            var temporary = file + ".part";
            await File.WriteAllBytesAsync(temporary, data);
            File.Move(temporary, file, overwrite: true);
            return data;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            Log.Warn($"script.icon-download {ex.GetType().Name}");
            return null;
        }
    }
}
