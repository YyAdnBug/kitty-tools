// 翻译服务的官网图标（PLAN-v41 复查 MD:106，照 mac Translate/ServiceIcons.swift）：内置 logo 认不出的自建 AI 服务（Azure 除外）
// 和没有内置 logo 的哔哩哔哩 Index、阿里云（和手动加过同一地址的 AI 服务共用一份缓存），按服务地址推出官网（Core ServiceIconRules.Site：
// opencode.ai/zen/go → https://opencode.ai/，api.foo.com → https://foo.com/）取网站图标，缩到长边 128 存进数据目录的
// ServiceIcons\<官网主机>.png。懒取：设置页或翻译卡片要显示这个服务时（ServiceTile）才取，取的时候是字母色块、到了淡入；
// 有缓存就不再取，满 7 天显示时在后台重取一次（失败留着旧图）；本次运行里每个主机只试一次，取不到（断网、网站没有图标）
// 就一直是色块、不报错，下次启动再试。本机 / 内网 / IP 地址不取（Ollama 走内置 logo）。
// 不加设置开关、不看剪贴板「链接预览」开关：只访问用户自己配置的服务所在的官网（mac-translate §2）。
// 下载照 mac LinkPreview.siteIcon：首页 <head> 里 apple-touch-icon 优先、再 icon 里声明最大的，都没有用 /favicon.ico，最多试两张；
// 不收发 Cookie，首页读到 </head> 或 512 KB，图标只收图片、不超过 512 KB，连接 3 秒 / 整次 10 秒超时，每一跳跳转都按公网规则查。
// 日志只写异常类型，不写地址。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class ServiceIcons
{
    /// <summary>取到的图标：PNG 字节（每块方块自己解码，不跨窗口共用一张位图）和要不要垫白底（四角透明 = 只有图形）。</summary>
    internal sealed record Icon(byte[] Png, bool OnPlate);

    private sealed record Fetched(Uri Url, string? Html, byte[]? Bytes);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, Icon> Memory = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Task<Icon?>> Reads = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Task<bool>> Loads = new(StringComparer.Ordinal);
    private static readonly HttpClient Http = CreateClient();
    private static readonly bool Offline = UiSnapshotProbe.IsRequested(Environment.GetCommandLineArgs());

    public static string Folder => Path.Combine(Paths.DataDirectory, "ServiceIcons");

    public static string FileFor(string host) => Path.Combine(Folder, ServiceIconRules.FileName(host));

    /// <summary>这个服务要用官网图标时的官网主机；内置 logo 认得出的、本机 / 内网的给 null。</summary>
    public static string? HostFor(TranslateServiceConfig service)
        => ServiceIconRules.Site(service.Kind, service.Protocol, service.BaseUrl, service.Name)?.IdnHost;

    /// <summary>内存里已有的（同步，ServiceTile 建方块时先看它）。</summary>
    public static Icon? Cached(string host)
    {
        lock (Gate)
        {
            return Memory.GetValueOrDefault(host);
        }
    }

    public static bool HasFile(string host) => File.Exists(FileFor(host));

    /// <summary>读磁盘缓存（每个主机读一次、记住）：没有文件、解不开给 null。</summary>
    public static Task<Icon?> ReadAsync(string host)
    {
        lock (Gate)
        {
            if (Memory.TryGetValue(host, out var icon))
            {
                return Task.FromResult<Icon?>(icon);
            }

            if (!Reads.TryGetValue(host, out var task))
            {
                task = ReadFileAsync(host);
                Reads[host] = task;
            }

            return task;
        }
    }

    /// <summary>
    /// 显示时调（ServiceTile）：没有缓存或缓存满 7 天才联网取；本次运行里每个主机只取一次（几块方块同时要同一个主机时等同一次）。
    /// 取到新图返回 true（已经换进内存）；没取、没取到返回 false。不抛异常。
    /// </summary>
    public static Task<bool> LoadAsync(string host)
    {
        // UI 截图自检不联网（同 mac 截图自检把 fetch 换成不联网的）：只用已有的缓存，没有就是色块
        if (Offline)
        {
            return Task.FromResult(false);
        }

        lock (Gate)
        {
            if (Loads.TryGetValue(host, out var running))
            {
                return running;
            }
        }

        var file = FileFor(host);
        DateTime? modified = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : null;
        if (!ServiceIconRules.NeedsRefresh(modified, DateTime.UtcNow))
        {
            return Task.FromResult(false);
        }

        lock (Gate)
        {
            if (!Loads.TryGetValue(host, out var task))
            {
                task = FetchAsync(host);
                Loads[host] = task;
            }

            return task;
        }
    }

    private static async Task<Icon?> ReadFileAsync(string host)
    {
        try
        {
            var file = FileFor(host);
            if (!File.Exists(file))
            {
                return null;
            }

            var png = await File.ReadAllBytesAsync(file);
            if (await ImageCodec.PngToBgraAsync(png) is not { } pixels)
            {
                return null;
            }

            var icon = new Icon(png, ServiceIconRules.HasTransparentCorners(pixels.Bgra, pixels.Width, pixels.Height));
            lock (Gate)
            {
                // 读的时候联网那份先到了：留新的
                return Memory.TryAdd(host, icon) ? icon : Memory[host];
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"serviceicon.read-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static async Task<bool> FetchAsync(string host)
    {
        try
        {
            var icon = await Task.Run(() => DownloadAsync(new Uri($"https://{host}/")));
            if (icon is null)
            {
                return false;
            }

            try
            {
                // 先写临时名再换过去：写到一半的不会被下次当成缓存读
                Directory.CreateDirectory(Folder);
                var file = FileFor(host);
                var temp = file + ".tmp";
                await File.WriteAllBytesAsync(temp, icon.Png);
                File.Move(temp, file, overwrite: true);
            }
            catch (Exception ex)
            {
                // 写不进缓存也照样显示，下次启动再取
                Log.Warn($"serviceicon.save-failed {ex.GetType().Name}");
            }

            lock (Gate)
            {
                Memory[host] = icon;
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"serviceicon.failed {ex.GetType().Name}");
            return false;
        }
    }

    /// <summary>后台线程上：首页 → 声明的图标（最多两张）→ 缩到长边 128 的 PNG。取不到给 null。</summary>
    private static async Task<Icon?> DownloadAsync(Uri site)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        if (await GetAsync(site, page: true, timeout.Token) is not { } page)
        {
            return null;
        }

        var icons = page.Html is { } html ? ServiceIconRules.IconCandidates(html, page.Url) : new List<Uri>();
        if (icons.Count == 0)
        {
            icons.Add(new Uri(page.Url, "/favicon.ico"));
        }

        foreach (var url in icons.Take(2))
        {
            using var each = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            if (await GetAsync(url, page: false, each.Token) is { Bytes: { Length: > 0 } bytes } &&
                await ThumbnailAsync(bytes) is { } icon)
            {
                return icon;
            }
        }

        return null;
    }

    /// <summary>
    /// 取一个地址，自己跟跳转（最多 5 跳，每一跳都查）。首页：连不上给 null；不是 2xx / 不是网页 / 太大的给一个没有 HTML 的结果
    /// （退到 /favicon.ico）。图标：只收图片、不超过 512 KB，不对给 null。
    /// </summary>
    private static async Task<Fetched?> GetAsync(Uri uri, bool page, CancellationToken cancellationToken)
    {
        try
        {
            var current = uri;
            for (var hop = 0; hop <= 5; hop++)
            {
                // 图标只查公网（mac：子资源只查 isPublicHTTP，CDN 的长哈希文件名照取）；首页和它的跳转还不能像一次性令牌
                if (!ServiceIconRules.IsPublicHttp(current) || (page && !LinkPreviewRules.CanFetch(current)))
                {
                    return null;
                }

                using var response = await Http.GetAsync(current, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
                {
                    current = new Uri(current, location);
                    continue;
                }

                var mime = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? string.Empty;
                var isImage = mime.StartsWith("image/", StringComparison.Ordinal) ||
                              current.AbsolutePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);
                var isHtml = mime is "text/html" or "application/xhtml+xml";
                var limit = page ? ServiceIconRules.MaxPageBytes : ServiceIconRules.MaxIconBytes;
                if (!response.IsSuccessStatusCode || (page ? !isHtml : !isImage) ||
                    response.Content.Headers.ContentLength > limit)
                {
                    return page ? new Fetched(current, null, null) : null;
                }

                var bytes = await ReadBodyAsync(response, limit, page, cancellationToken);
                if (bytes is null)
                {
                    return page ? new Fetched(current, null, null) : null;
                }

                return page
                    ? new Fetched(current, System.Text.Encoding.UTF8.GetString(bytes), null)
                    : new Fetched(current, null, bytes);
            }

            return null;
        }
        catch (Exception ex)
        {
            Log.Warn($"serviceicon.fetch-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>按块读正文：首页读到 &lt;/head 或上限就停（截断照用）；图标超过上限不要（null）。</summary>
    private static async Task<byte[]?> ReadBodyAsync(
        HttpResponseMessage response, int limit, bool stopsAtHeadEnd, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var memory = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read <= 0)
            {
                break;
            }

            var from = (int)Math.Max(0, memory.Length - 5);
            memory.Write(chunk, 0, read);
            if (memory.Length > limit)
            {
                if (!stopsAtHeadEnd)
                {
                    return null;
                }

                memory.SetLength(limit);
                break;
            }

            if (stopsAtHeadEnd && memory.GetBuffer().AsSpan(from, (int)memory.Length - from).IndexOf("</head"u8) >= 0)
            {
                break;
            }
        }

        return memory.ToArray();
    }

    /// <summary>解码（.ico 里有几张时取最大的那张）→ 缩到长边 128（Fant，只缩不放）→ PNG；顺便看四角透不透明。解不开给 null。</summary>
    private static async Task<Icon?> ThumbnailAsync(byte[] data)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(data);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var frame = await decoder.GetFrameAsync(0);
            for (uint index = 1; index < decoder.FrameCount; index++)
            {
                var other = await decoder.GetFrameAsync(index);
                if ((long)other.PixelWidth * other.PixelHeight > (long)frame.PixelWidth * frame.PixelHeight)
                {
                    frame = other;
                }
            }

            var (width, height) = ShotHistoryRules.ThumbnailSize(
                (int)frame.PixelWidth, (int)frame.PixelHeight, ServiceIconRules.MaxPixel);
            var pixels = await frame.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                new BitmapTransform
                {
                    ScaledWidth = (uint)width,
                    ScaledHeight = (uint)height,
                    InterpolationMode = BitmapInterpolationMode.Fant,
                },
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);
            var bgra = pixels.DetachPixelData();
            return await ImageCodec.BgraToPngAsync(width, height, bgra) is { } png
                ? new Icon(png, ServiceIconRules.HasTransparentCorners(bgra, width, height))
                : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"serviceicon.decode-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            // 跳转自己跟（GetAsync），每一跳都按公网规则查
            AllowAutoRedirect = false,
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(3),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("KittyTools/0.3 (+https://github.com/YyAdnBug/kitty-tools)");
        return client;
    }
}
