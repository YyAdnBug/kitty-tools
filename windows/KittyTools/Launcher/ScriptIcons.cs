// 脚本头部 icon 写的 https 网址图标（PLAN-v41 复查 MD:76，照 mac ScriptIcons.fetch）：第一次要画时在后台取一次——
// 数据目录 script-icons\ 里有缓存（按网址的 SHA-256 起名）就读缓存，没有才下载：只认 https（跳到 http 的不要）、状态 200、
// 整次 10 秒、边收边数不超过 1 MB、文件头是认得的图片，存进缓存，以后不再联网（网址改了才是另一张）。
// 取不到的这次运行里不再试（mac requested）、记下原因给设置里那一行写（Failure）；有结果了叫画它的重画一次。下载来、还没看过的脚本不带网址图标（ScriptLibrary.DropUntrustedIcons）。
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

    /// <summary>取过的：图，或者取不到的原因；只在界面线程上碰。</summary>
    private static readonly Dictionary<string, (byte[]? Bytes, string? Failure)> Loaded = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Requested = new(StringComparer.Ordinal);

    public static string Folder => Path.Combine(Paths.DataDirectory, "script-icons");

    /// <summary>取不到的原因（mac ScriptIcons.failure(for:)）；取到了、还没取是 null。</summary>
    public static string? Failure(string url) => Loaded.TryGetValue(url, out var icon) ? icon.Failure : null;

    /// <summary>取到了的图片字节；还没取过就在后台取一次，有结果了（取到、取不到都算）在界面线程上调 loaded。界面线程调。</summary>
    public static byte[]? Remote(string url, Action loaded)
    {
        if (Loaded.TryGetValue(url, out var icon))
        {
            return icon.Bytes;
        }

        if (!Requested.Add(url))
        {
            return null;
        }

        var queue = DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(() => FetchAsync(url)).ContinueWith(task => queue?.TryEnqueue(() =>
        {
            Loaded[url] = task.IsCompletedSuccessfully ? task.Result : (null, NoDownload);
            loaded();
        }), TaskScheduler.Default);
        return null;
    }

    private static string NoDownload => T("图标下载不下来：网址不对或没联网");

    private static async Task<(byte[]? Bytes, string? Failure)> FetchAsync(string url)
    {
        var file = Path.Combine(Folder, ScriptIconCache.CacheName(url));
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length <= ScriptIconCache.RemoteLimit &&
                await File.ReadAllBytesAsync(file) is var cached && ScriptIconCache.IsImage(cached))
            {
                return (cached, null);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"script.icon-cache {ex.GetType().Name}");
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return (null, NoDownload);
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (response.StatusCode != HttpStatusCode.OK || response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps)
            {
                return (null, NoDownload);
            }

            if (response.Content.Headers.ContentLength > ScriptIconCache.RemoteLimit)
            {
                return (null, T("图标太大（最多 1 MB）"));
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
                    return (null, T("图标太大（最多 1 MB）"));
                }
            }

            var data = buffer.ToArray();
            if (!ScriptIconCache.IsImage(data))
            {
                return (null, T("图标不是图片"));
            }

            // 先写临时名再改名：写到一半的不会被下次当成缓存
            Directory.CreateDirectory(Folder);
            var temporary = file + ".part";
            await File.WriteAllBytesAsync(temporary, data);
            File.Move(temporary, file, overwrite: true);
            return (data, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            Log.Warn($"script.icon-download {ex.GetType().Name}");
            return (null, NoDownload);
        }
    }
}
