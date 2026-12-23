// 自动更新的网络层（REVIEW R1、R3）：自己逐跳处理跳转、每一跳都过白名单；下载流式写 .partial。
//
// 正常运行的 Release 版只认 UpdateTrust 里的 GitHub https 地址；KITTY_UPDATE_FEED、file://、
// 本地路径、http:// 只在 Debug 构建或带 --update-test 启动时才认（UpdateTrust.AllowTestSources）。
// 下载先写 <文件名>.partial，写完才改名；失败、取消、校验不过都删掉半成品（R3）。
// 日志里不写 URL、不写请求头。
using System.Net;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class UpdateHttp
{
#if DEBUG
    private const bool IsDebugBuild = true;
#else
    private const bool IsDebugBuild = false;
#endif

    private const int MaxRedirects = 5;

    /// <summary>发布列表、清单、签名、.sha256：连同正文 15 秒没回完就算这个站不通（mac Updater.fetch 也是 15 秒）。</summary>
    private static readonly TimeSpan FeedTimeout = TimeSpan.FromSeconds(15);

    /// <summary>更新包：只管到响应头；正文 60 秒没来数据就断在 Core UpdateDownload（mac URLSession 的默认超时也是 60 秒）。</summary>
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(60);

    /// <summary>这一轮允不允许测试用的地址（Debug 或 --update-test）。</summary>
    public static bool TestMode { get; } =
        UpdateTrust.AllowTestSources(IsDebugBuild, Environment.GetCommandLineArgs());

    /// <summary>读发布列表（GitHub API）。</summary>
    public static async Task<string> GetFeedAsync(string feed, CancellationToken cancellationToken = default)
    {
        EnsureTrusted(feed, isFeed: true);
        if (IsLocalSource(feed))
        {
            return await File.ReadAllTextAsync(LocalPath(feed), cancellationToken);
        }

        using var client = NewClient(FeedTimeout);
        using var response = await SendAsync(client, feed, HttpCompletionOption.ResponseContentRead, cancellationToken);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    /// <summary>读 .sha256 的文本（和 zip 一样只认白名单里的地址）。</summary>
    public static async Task<string> GetTextAsync(string url, CancellationToken cancellationToken = default)
    {
        EnsureTrusted(url, isFeed: false);
        if (IsLocalSource(url))
        {
            return await File.ReadAllTextAsync(LocalPath(url), cancellationToken);
        }

        using var client = NewClient(FeedTimeout);
        using var response = await SendAsync(client, url, HttpCompletionOption.ResponseContentRead, cancellationToken);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    /// <summary>读原始字节（GitCode 那份清单要按字节验签名，PLAN-gitcode）；和 zip 一样只认白名单里的地址。</summary>
    public static async Task<byte[]> GetBytesAsync(string url, CancellationToken cancellationToken = default)
    {
        EnsureTrusted(url, isFeed: false);
        if (IsLocalSource(url))
        {
            return await File.ReadAllBytesAsync(LocalPath(url), cancellationToken);
        }

        using var client = NewClient(FeedTimeout);
        using var response = await SendAsync(client, url, HttpCompletionOption.ResponseContentRead, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    /// <summary>
    /// 先从 <paramref name="url"/> 下，没下成（取消除外）再从另一个站上的同名文件下（GitHub ↔ GitCode，UpdateTrust.Mirror，
    /// PLAN-gitcode）。只给 zip 用：zip 核的是清单里的 sha256，从哪个站下都一样；.sha256 不换站。
    /// mirrorFirst：两个站反过来试（上次下着自己取消了，多半是这个站慢，mac sources(of:flipped:)）。
    /// </summary>
    public static async Task DownloadWithMirrorAsync(
        string url,
        string path,
        Action<long, long?>? progress,
        bool mirrorFirst,
        CancellationToken cancellationToken)
    {
        var mirror = UpdateTrust.Mirror(url);
        var (first, second) = mirrorFirst && mirror is not null ? (mirror, url) : (url, mirror);
        try
        {
            await DownloadAsync(first, path, progress, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && second is not null)
        {
            Log.Info($"update.download-mirror {ex.GetType().Name}");
            await DownloadAsync(second, path, progress, cancellationToken);
        }
    }

    /// <summary>
    /// 流式下载到 <paramref name="path"/>：先写 path + ".partial"，成功才改名。
    /// <paramref name="progress"/> 收到「已下载字节 / 总字节（可能不知道）」。
    /// </summary>
    public static async Task DownloadAsync(
        string url,
        string path,
        Action<long, long?>? progress,
        CancellationToken cancellationToken = default)
    {
        EnsureTrusted(url, isFeed: false);
        if (IsLocalSource(url))
        {
            var local = LocalPath(url);
            await UpdateDownload.WriteAsync(
                path, _ => Task.FromResult<Stream>(File.OpenRead(local)), progress, cancellationToken);
            return;
        }

        using var client = NewClient(DownloadTimeout);
        using var response = await SendAsync(client, url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var total = response.Content.Headers.ContentLength;
        await UpdateDownload.WriteAsync(
            path,
            async ct =>
            {
                var stream = await response.Content.ReadAsStreamAsync(ct);
                return new ResponseStream(stream, total);
            },
            progress,
            cancellationToken,
            knownTotal: total);
    }

    /// <summary>下载 / 校验途中失败时删掉半成品（R3 的验收：断网后 updates\ 里没有残留）。</summary>
    public static void TryDelete(string path) => UpdateDownload.TryDelete(path);

    /// <summary>把 updates\ 里上次留下的半成品清掉（启动时调一次）。</summary>
    public static void CleanupPartialFiles(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(directory, "*.partial"))
            {
                TryDelete(file);
            }
        }
        catch
        {
            // 目录没有权限之类的，忽略。
        }
    }

    private static HttpClient NewClient(TimeSpan timeout)
    {
        // 自己处理跳转：自动跳转会让每一跳都跳过白名单检查。
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("KittyTools-Windows");
        return client;
    }

    /// <summary>发出去、自己跟跳转。completion：小文件连正文一起等（HttpClient.Timeout 就管得到正文），更新包只等到响应头。</summary>
    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string url,
        HttpCompletionOption completion,
        CancellationToken cancellationToken)
    {
        var current = url;
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            var response = await client.GetAsync(current, completion, cancellationToken);
            if (IsRedirect(response.StatusCode))
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location is null)
                {
                    throw new HttpRequestException("redirect-without-location");
                }

                // 转义原样保留（ToString 会把 %20 还原成空格，真 GitHub 的跳转地址过不了白名单，见 NextHop）。
                current = UpdateTrust.NextHop(current, location);
                // 跳转之后的每一跳也按同一张表查（R1）。
                EnsureTrusted(current, isFeed: false);
                continue;
            }

            // 状态码不对的抛 HttpRequestException（带 StatusCode）：403 / 429 是限流，界面上怎么说见 Core UpdateFailure.CheckReason（PLAN-v18 L12 ①）
            response.EnsureSuccessStatusCode();
            return response;
        }

        throw new HttpRequestException("too-many-redirects");
    }

    private static bool IsRedirect(HttpStatusCode status)
        => status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    /// <summary>包一层响应流，让 Core 的 WriteAsync 用 await using 关掉它。</summary>
    private sealed class ResponseStream(Stream inner, long? total) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => total ?? 0;

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
            => inner.ReadAsync(buffer, cancellationToken);

        public override Task<int> ReadAsync(
            byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => inner.ReadAsync(buffer, offset, count, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync();
            await base.DisposeAsync();
        }
    }

    private static bool IsLocalSource(string url)
        => url.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
           || !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
           && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static string LocalPath(string url)
        => url.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ? new Uri(url).LocalPath : url;

    /// <summary>白名单检查：测试模式下放行，正常 Release 只认 GitHub 的 https 地址。</summary>
    private static void EnsureTrusted(string url, bool isFeed)
    {
        if (TestMode)
        {
            return;
        }

        var allowed = isFeed ? UpdateTrust.IsAllowedFeedUrl(url) : UpdateTrust.IsAllowedDownloadUrl(url);
        if (!allowed)
        {
            Log.Warn("update.untrusted-url");
            throw new InvalidOperationException("update-untrusted-url");
        }
    }
}
