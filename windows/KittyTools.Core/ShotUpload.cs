// 截图「上传并拷贝链接」的逻辑（PLAN-v51，照 mac Screenshot/ShotUpload.swift）：两种地方的配置、地址怎么拼、对象名、链接的三种样子、
// 出错归类、传和测试连接。入口、剪贴板、提示在 App 的 Screenshot/ShotUploader.cs；签名在 SigV4.cs；WebDAV 借同步的客户端
// （Sync/WebDav.cs），账号和文件夹单独一套，不和同步混用。
// - S3 兼容存储（AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO）：一次 PUT。地址两种：虚拟主机「存储桶.主机/对象名」，
//   路径风格「主机/存储桶/对象名」。填了「公开访问地址」（自定义域名、CDN，对着存储桶的根）链接用它拼，没填就是请求的那个地址。
// - WebDAV：先建好日期文件夹再 PUT。「公开访问地址」对着上传的那个文件夹，没填是文件在 WebDAV 上的地址（多半要登录才看得到）。
// - 对象名 = 前缀 / 年 / 月 / 日 / 时分秒-6 位随机.扩展名（本地时间；同一秒里撞上的概率约二十亿分之一）。
// - 跳转一律不跟（签过名的头不交给别的主机，client 是 AllowAutoRedirect = false）：3xx 认成「存储桶不在这个接入地址上」。
// - 日志只写种类和状态码（ShotUploadFailure.Logged），不写地址、系统给的原因；密钥只在内存里。
// - 录屏、录音、GIF（PLAN-v76，mac ShotUpload.Body.file）：从磁盘边读边传（UploadSource），时限放宽；链接的 Markdown / HTML 写法按扩展名换
//   （视频、录音不是图）。只手动传，不跟着「截完自动上传」。
// ponytail: 一次 PUT 传完，不分片、不后台续传，退出、断网就要从头传（S3 单次上限 5 GB，超了服务器回 EntityTooLarge）。真有人传几个 GB 再上分片上传。
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using KittyTools.Core.Sync;

namespace KittyTools.Core;

/// <summary>S3 兼容存储的配置（Secret 在凭据管理器 ShotUpload.S3SecretKey）。字段用 set：settings.json 里缺的键按默认读。</summary>
public sealed record ShotUploadS3
{
    public string Endpoint { get; set; } = string.Empty;

    public string Region { get; set; } = string.Empty;

    public string Bucket { get; set; } = string.Empty;

    public string AccessKeyId { get; set; } = string.Empty;

    public string Prefix { get; set; } = string.Empty;

    public string PublicUrl { get; set; } = string.Empty;

    public bool PathStyle { get; set; }

    /// <summary>接入地址：协议 + 主机 + 端口（没写协议按 https；路径、查询串不要）；认不出来是 null。</summary>
    [JsonIgnore]
    public string? Origin => ShotUpload.Origin(Endpoint);

    [JsonIgnore]
    public string BucketName => Bucket.Trim();

    [JsonIgnore]
    public string KeyId => AccessKeyId.Trim();

    /// <summary>没填按 us-east-1（AWS、MinIO 的默认；R2 填 auto）。</summary>
    [JsonIgnore]
    public string RegionName => Region.Trim() is { Length: > 0 } region ? region : "us-east-1";

    [JsonIgnore]
    public bool IsComplete => Origin is not null && BucketName.Length > 0 && KeyId.Length > 0;

    /// <summary>
    /// 实际按路径风格拼地址：勾了，或者虚拟主机拼不成的时候（同 AWS SDK）——接入地址是 IP（前面接不了存储桶名）、存储桶名做不了主机名
    /// （大写、下划线这些）、存储桶名带点又走 https（my.bucket.s3… 对不上 *.s3… 的通配证书）。
    /// </summary>
    [JsonIgnore]
    public bool UsesPathStyle
    {
        get
        {
            if (PathStyle || Origin is not { } origin)
            {
                return true;
            }

            var server = new Uri(origin);
            return server.HostNameType != UriHostNameType.Dns ||
                   !BucketName.Split('.').All(IsHostLabel) ||
                   (server.Scheme == Uri.UriSchemeHttps && BucketName.Contains('.'));
        }
    }

    /// <summary>
    /// 能当主机名里的一段：1–63 个小写字母、数字、「-」，两头不是「-」。不用 Uri.CheckHostName：它把大写、下划线也算合法，
    /// 拼好以后 Uri 又把主机名转成小写，MyPics 就成了 mypics——可能是别人的桶。
    /// </summary>
    private static bool IsHostLabel(string part)
        => part.Length is > 0 and <= 63 && part[0] != '-' && part[^1] != '-' &&
           part.All(letter => letter is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    /// <summary>存进设置的样子：接入地址只留协议、主机、端口，公开访问地址再留路径（用户名密码、查询串不进设置）；别的去掉两头空白。</summary>
    public ShotUploadS3 Normalized() => this with
    {
        Endpoint = Origin ?? Endpoint,
        Region = Region.Trim(),
        Bucket = BucketName,
        AccessKeyId = KeyId,
        Prefix = string.Join('/', ShotUpload.Folders(Prefix)),
        PublicUrl = ShotUpload.BaseUrl(PublicUrl) ?? string.Empty,
    };
}

/// <summary>WebDAV 的配置（密码在凭据管理器 ShotUpload.DavPasswordKey）。</summary>
public sealed record ShotUploadDav
{
    public string Address { get; set; } = string.Empty;

    public string User { get; set; } = string.Empty;

    public string Folder { get; set; } = string.Empty;

    public string PublicUrl { get; set; } = string.Empty;

    /// <summary>上传到的那个文件夹（以 / 结尾）：地址不是 http(s)://、文件夹里有 . / .. 时是 null。</summary>
    [JsonIgnore]
    public Uri? FolderUrl => WebDav.Folder(Address, Folder);

    [JsonIgnore]
    public string UserName => User.Trim();

    [JsonIgnore]
    public bool IsComplete => FolderUrl is not null && UserName.Length > 0;

    /// <summary>存进设置的样子：地址去掉用户名密码、查询串（同 S3），别的去掉两头空白。</summary>
    public ShotUploadDav Normalized() => this with
    {
        Address = ShotUpload.Stripped(Address),
        User = UserName,
        Folder = Folder.Trim(),
        PublicUrl = ShotUpload.BaseUrl(PublicUrl) ?? string.Empty,
    };

    /// <summary>和存着的那份是不是同一个服务器上的同一个账号（存着的密码能不能接着用）：换了文件夹不影响，换了主机、端口、用户名都要重填。</summary>
    public bool SameAccount(ShotUploadDav saved)
        => FolderUrl is { } mine && saved.FolderUrl is { } theirs && UserName == saved.UserName && WebDav.SameServer(mine, theirs);
}

/// <summary>配好、连同密钥的一份（上传那一刻从设置和凭据管理器拼出来）：S3 和 Dav 恰好有一个，都是填全了的。</summary>
public sealed record ShotUploadTarget(ShotUploadS3? S3, ShotUploadDav? Dav, string Secret)
{
    /// <summary>提示上说的「传到哪」：主机名。</summary>
    public string Host => S3?.Origin is { } origin ? new Uri(origin).Host : Dav?.FolderUrl?.Host ?? string.Empty;

    /// <summary>对象名前面的那段（S3 的前缀；WebDAV 的文件夹已经在地址里）。</summary>
    public string Prefix => S3?.Prefix ?? string.Empty;

    /// <summary>不让密钥跟着 ToString 进日志。</summary>
    public override string ToString() => nameof(ShotUploadTarget);
}

public enum ShotUploadError
{
    /// <summary>没填全、地址拼不出来。</summary>
    NotConfigured,

    /// <summary>S3 那条路连不上：原因借 WebDAV 客户端的说法（Dav）。</summary>
    Network,

    /// <summary>S3 回的错：状态码，和它 XML 里的 Code。</summary>
    Rejected,

    WebDav,

    /// <summary>录制的文件读不到（被移走了、盘拔了）。</summary>
    Unreadable,
}

public sealed record ShotUploadFailure(ShotUploadError Error, int Status = 0, string? Code = null, WebDavFailure? Dav = null)
{
    /// <summary>再试一次可能就好的 S3 错误（4xx 里也有：传得慢超时、服务器让慢点、钟差太多——这个要改电脑的时间，改设置没用）。</summary>
    private static readonly HashSet<string> Retryable = new(StringComparer.Ordinal)
    {
        "RequestTimeout", "RequestTimeTooSkewed", "SlowDown", "InternalError", "ServiceUnavailable", "OperationAborted",
    };

    /// <summary>提示、表单上的一句话（照 mac ShotUpload.Failure.message）。</summary>
    public string Message => Error switch
    {
        ShotUploadError.NotConfigured => T("上传的设置不全"),
        ShotUploadError.Rejected => Refused,
        ShotUploadError.Unreadable => T("读不到这个文件"),
        _ => (Dav ?? new WebDavFailure(WebDavError.Offline)).Message,
    };

    private string Refused => Code switch
    {
        "InvalidAccessKeyId" => T("没有这个 Access Key ID"),
        "SignatureDoesNotMatch" => T("Secret 不对，签名对不上"),
        "AccessDenied" => T("这对密钥没有写这个存储桶的权限"),
        "NoSuchBucket" => T("没有这个存储桶"),
        "AuthorizationHeaderMalformed" or "InvalidRegion" or "IllegalLocationConstraintException" => T("区域不对"),
        "PermanentRedirect" or "TemporaryRedirect" => T("存储桶不在这个接入地址上，看看区域和路径风格"),
        "RequestTimeTooSkewed" => T("这台电脑的时间和服务器差太多"),
        "EntityTooLarge" => T("文件太大，服务器不收"),
        null when Status is >= 300 and < 400 => T("存储桶不在这个接入地址上，看看区域和路径风格"),
        null => T("服务器出错（HTTP {0}）", Status),
        _ => T("服务器拒绝了（HTTP {0} · {1}）", Status, Code),
    };

    /// <summary>改设置才好的（地址、密钥、存储桶、权限、区域）：提示上给「打开设置」；连不上、服务器忙这种给「重试」。</summary>
    public bool NeedsSettings => Error switch
    {
        ShotUploadError.NotConfigured => true,
        ShotUploadError.Rejected => !Retryable.Contains(Code ?? string.Empty) && Status < 500 && Status is not (408 or 429),
        _ => Dav?.Error is WebDavError.Unauthorized or WebDavError.Forbidden or WebDavError.NotFound or WebDavError.Invalid
            or WebDavError.Exists or WebDavError.Moved,
    };

    /// <summary>日志里的一句：只有种类和状态码。</summary>
    public string Logged => Error switch
    {
        ShotUploadError.Rejected => $"http-{Status}-{Code ?? "none"}",
        ShotUploadError.WebDav when Dav is { } dav => dav.Status > 0 ? $"webdav-{dav.Error}-{dav.Status}" : $"webdav-{dav.Error}",
        _ => Error.ToString(),
    };
}

public sealed class ShotUploadException(ShotUploadFailure failure) : Exception(failure.Logged)
{
    public ShotUploadFailure Failure { get; } = failure;
}

public static partial class ShotUpload
{
    /// <summary>设置里「传到哪」存的值（同 mac）；没存过、认不出来都当 S3。</summary>
    public const string S3Service = "s3";

    public const string DavService = "webdav";

    /// <summary>密钥在凭据管理器里的名字（同 mac 钥匙串的；前缀由 Credentials.Target 加）。</summary>
    public const string S3SecretKey = "shotUpload.s3.secret";

    public const string DavPasswordKey = "shotUpload.webdav.password";

    /// <summary>这么久一点动静都没有算超时；一次上传最多这么久（同 mac URLSession 的那两个超时）。</summary>
    private const int IdleMilliseconds = 30_000;

    private const int LongestMilliseconds = 300_000;

    /// <summary>传录制的文件：几百 MB 传得久，传完服务器收拾也慢一些——2 分钟没动静才算超时，整个最多一天（同 mac fileSession）。</summary>
    private const int FileIdleMilliseconds = 120_000;

    private const int FileLongestMilliseconds = 24 * 3600 * 1000;

    /// <summary>传到哪（设置那一行的副标题）：S3「存储桶 · 主机」，WebDAV「主机/文件夹」；没填全是 null。不看凭据管理器：缺了密钥上传时再说。</summary>
    public static string? Destination(string? service, ShotUploadS3? s3, ShotUploadDav? dav)
    {
        if (service != DavService)
        {
            return s3 is { IsComplete: true, Origin: { } origin } ? s3.BucketName + " · " + new Uri(origin).Host : null;
        }

        if (dav is not { IsComplete: true, FolderUrl: { } folder })
        {
            return null;
        }

        var path = Uri.UnescapeDataString(folder.AbsolutePath).Trim('/');
        return path.Length == 0 ? folder.Host : folder.Host + "/" + path;
    }

    /// <summary>选的那一种 + 凭据管理器里的密钥；没填全、没存密钥是 null。</summary>
    public static ShotUploadTarget? Target(string? service, ShotUploadS3? s3, ShotUploadDav? dav, Func<string, string?> secret)
    {
        var usesDav = service == DavService;
        if (Destination(service, s3, dav) is null || secret(usesDav ? DavPasswordKey : S3SecretKey) is not { Length: > 0 } key)
        {
            return null;
        }

        return usesDav ? new ShotUploadTarget(null, dav, key) : new ShotUploadTarget(s3, null, key);
    }

    // ---- 地址（纯函数）----

    /// <summary>地址里写了用户名密码（https://me:pw@host，别的协议的也算）：不收，叫用户填到下面的框里（settings.json 里不留明文密码）。</summary>
    public static bool HasCredentials(string text) => Parsed(text) is { UserInfo.Length: > 0 };

    /// <summary>地址去掉用户名密码、查询串、片段（路径留着）；没写协议、认不出来的原样。</summary>
    public static string Stripped(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Contains("://", StringComparison.Ordinal) && Http(trimmed) is { } url ? Root(url) + url.AbsolutePath : trimmed;
    }

    /// <summary>填的地址 → 网址：没写协议按 https；只认 http(s)、要有主机；用户名密码、查询串、末尾的 / 去掉（路径留着：CDN 可能带一段路径）。</summary>
    public static string? BaseUrl(string text) => Http(text) is { } url ? Root(url) + url.AbsolutePath.TrimEnd('/') : null;

    /// <summary>同上，路径也去掉（S3 的接入地址）。</summary>
    public static string? Origin(string text) => Http(text) is { } url ? Root(url) : null;

    /// <summary>没写协议按 https；认不出来是 null。</summary>
    private static Uri? Parsed(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        return Uri.TryCreate(
            trimmed.Contains("://", StringComparison.Ordinal) ? trimmed : "https://" + trimmed, UriKind.Absolute, out var url) ? url : null;
    }

    private static Uri? Http(string text)
        => Parsed(text) is { Host.Length: > 0 } url && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps) ? url : null;

    /// <summary>协议 + 主机 + 端口（Uri.Authority 不带用户名密码；GetLeftPart 那个会带）。</summary>
    private static string Root(Uri url) => url.Scheme + "://" + url.Authority;

    /// <summary>前缀拆成一段段的文件夹名（空的、. 和 .. 去掉）。</summary>
    public static string[] Folders(string prefix)
        => prefix.Split('/').Select(part => part.Trim()).Where(part => part.Length > 0 && part is not ("." or "..")).ToArray();

    /// <summary>对象名（一段一段）：前缀 / 年 / 月 / 日 / 时分秒-随机.扩展名。date 是当地时间，extension 不带点。</summary>
    public static string[] ObjectKey(string prefix, DateTime date, string extension, string? tag = null)
    {
        string Part(string format) => date.ToString(format, CultureInfo.InvariantCulture);
        return [.. Folders(prefix), Part("yyyy"), Part("MM"), Part("dd"), $"{Part("HHmmss")}-{tag ?? RandomTag()}.{extension}"];
    }

    public static string RandomTag() => RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz0123456789", 6);

    /// <summary>对象名拼成网址里的路径：每段只留字母数字和 - . _ ~，别的 %XX（S3 的签名按它）；段之间 /。</summary>
    public static string Encoded(IEnumerable<string> key) => string.Join('/', key.Select(part => Uri.EscapeDataString(part)));

    /// <summary>PUT 到哪：路径风格「接入地址/存储桶/对象名」，虚拟主机「存储桶.主机/对象名」；没有接入地址、存储桶是 null。</summary>
    public static Uri? RequestUrl(ShotUploadS3 config, IReadOnlyList<string> key)
    {
        if (config.Origin is not { } origin || config.BucketName.Length == 0)
        {
            return null;
        }

        var server = new Uri(origin);
        var root = config.UsesPathStyle
            ? origin + "/" + Uri.EscapeDataString(config.BucketName)
            : server.Scheme + "://" + config.BucketName + "." + server.Authority;
        return Uri.TryCreate(root + "/" + Encoded(key), UriKind.Absolute, out var url) ? url : null;
    }

    /// <summary>拷进剪贴板的链接：填了公开访问地址拼它（对着存储桶的根），没填就是请求的地址。</summary>
    public static string? Link(ShotUploadS3 config, IReadOnlyList<string> key)
        => BaseUrl(config.PublicUrl) is { } root ? root + "/" + Encoded(key) : RequestUrl(config, key)?.AbsoluteUri;

    /// <summary>WebDAV 的链接：填了公开访问地址拼它（对着上传的那个文件夹），没填是文件在 WebDAV 上的地址。</summary>
    public static string? Link(ShotUploadDav config, IReadOnlyList<string> key)
        => BaseUrl(config.PublicUrl) is { } root ? root + "/" + Encoded(key) : config.FolderUrl is { } folder ? folder.AbsoluteUri + Encoded(key) : null;

    /// <summary>
    /// 「链接拷贝成」（设置 shotUploadFormat：url / markdown / html，同 mac；认不出来当网址）。截图、GIF 是图；录屏、录音没有图的写法：
    /// Markdown 给一个链接，HTML 给播放器（按扩展名认）。
    /// </summary>
    public static string LinkText(string? format, string link)
    {
        var name = link[(link.LastIndexOf('/') + 1)..];
        var kind = ContentType(name[(name.LastIndexOf('.') + 1)..]).Split('/')[0];
        var plays = kind is "video" or "audio";
        return format switch
        {
            "markdown" => plays ? $"[{name}]({link})" : $"![]({link})",
            "html" => plays ? $"<{kind} src=\"{link}\" controls></{kind}>" : $"<img src=\"{link}\">",
            _ => link,
        };
    }

    /// <summary>扩展名（小写、不带点）→ 内容类型。</summary>
    public static string ContentType(string extension) => extension switch
    {
        "png" => "image/png",
        "jpg" => "image/jpeg",
        "gif" => "image/gif",
        "mp4" => "video/mp4",
        "mov" => "video/quicktime",
        "m4a" => "audio/mp4",
        _ => "text/plain; charset=utf-8",
    };

    /// <summary>S3 出错时回的 XML 里的 Code（只认字母数字和 . _ -：它会进日志）。</summary>
    public static string? ErrorCode(byte[] body)
        => CodePattern().Match(Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, 4096))) is { Success: true } match
            ? match.Groups[1].Value
            : null;

    [GeneratedRegex("<Code>([A-Za-z0-9._-]{1,64})</Code>")]
    private static partial Regex CodePattern();

    // ---- 网络 ----

    public static Task<string> UploadAsync(
        byte[] data, IReadOnlyList<string> key, string type, ShotUploadTarget target, WebDavTransport transport,
        Action<int>? percent, CancellationToken cancel)
        => UploadAsync(UploadSource.Of(data), key, type, target, transport, percent, cancel);

    /// <summary>
    /// 传一份截图或一个文件，交回拷进剪贴板的链接。percent：传了百分之几，变了才报（在发请求的线程上调）。没成抛 ShotUploadException，用户取消抛
    /// OperationCanceledException。算哈希、签名都在调用的线程上：调用方放到主线程外。source 归调用方关。
    /// </summary>
    public static async Task<string> UploadAsync(
        UploadSource source, IReadOnlyList<string> key, string type, ShotUploadTarget target, WebDavTransport transport,
        Action<int>? percent, CancellationToken cancel)
    {
        var link = target.S3 is { } config ? Link(config, key) : target.Dav is { } dav ? Link(dav, key) : null;
        if (link is null)
        {
            throw new ShotUploadException(new ShotUploadFailure(ShotUploadError.NotConfigured));
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var started = Environment.TickCount64;
        var last = -1;
        var (idle, longest) = source.IsFile ? (FileIdleMilliseconds, FileLongestMilliseconds) : (IdleMilliseconds, LongestMilliseconds);

        // 有动静就从头数「多久没动静」；整个最多 longest
        void Alive()
        {
            try
            {
                limit.CancelAfter((int)Math.Clamp(longest - (Environment.TickCount64 - started), 0, idle));
            }
            catch (ObjectDisposedException)
            {
                // 服务器没等收完就回了：这一趟已经走完，剩下的那几块不用再数（同 WebDav.SendOnceAsync）
            }
        }

        void Sent(long bytes)
        {
            Alive();
            var now = (int)(bytes * 100 / Math.Max(1, source.Length));
            if (now != last)
            {
                last = now;
                percent?.Invoke(now);
            }
        }

        Alive();
        try
        {
            if (target.S3 is { } s3)
            {
                await SendAsync(transport.Basic, HttpMethod.Put, s3, target.Secret, key, source, type, Alive, Sent, limit.Token);
                return link;
            }

            var folder = new Uri(target.Dav!.FolderUrl!.AbsoluteUri + string.Concat(key.SkipLast(1).Select(part => Uri.EscapeDataString(part) + "/")));
            var server = new WebDav(new WebDavAccount(folder, target.Dav.UserName, target.Secret), transport, limit.Token);
            await server.MakeFoldersAsync();
            Alive();
            await server.PutAsync(new[] { key[key.Count - 1] }, source, type: type, sent: Sent);
            return link;
        }
        catch (WebDavException ex)
        {
            cancel.ThrowIfCancellationRequested();
            throw new ShotUploadException(new ShotUploadFailure(ShotUploadError.WebDav, Dav: ex.Failure));
        }
        catch (HttpRequestException ex)
        {
            cancel.ThrowIfCancellationRequested();
            throw new ShotUploadException(new ShotUploadFailure(ShotUploadError.Network, Dav: WebDav.Offline(ex)));
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new ShotUploadException(new ShotUploadFailure(ShotUploadError.Network, Dav: WebDav.NoReply()));
        }
    }

    /// <summary>测试连接：往前缀 / 文件夹里写一个小文件，再试着删掉（删不掉不管：有的钥匙只给写）。</summary>
    public static async Task TestAsync(ShotUploadTarget target, WebDavTransport transport, CancellationToken cancel)
    {
        string[] key = [.. Folders(target.Prefix), "kitty-tools-test.txt"];
        await UploadAsync("Kitty Tools"u8.ToArray(), key, ContentType("txt"), target, transport, null, cancel);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(IdleMilliseconds);
        try
        {
            if (target.S3 is { } s3)
            {
                await SendAsync(
                    transport.Basic, HttpMethod.Delete, s3, target.Secret, key, UploadSource.Of(Array.Empty<byte>()), null, null, null, limit.Token);
            }
            else if (target.Dav is { FolderUrl: { } folder } dav)
            {
                await new WebDav(new WebDavAccount(folder, dav.UserName, target.Secret), transport, limit.Token).DeleteAsync(key);
            }
        }
        catch (Exception ex) when (ex is ShotUploadException or WebDavException or HttpRequestException or OperationCanceledException)
        {
            // 写进去了就算连上，留下一个 11 字节的文件
        }
    }

    /// <summary>
    /// 发一个签好名的 S3 请求；2xx 以外的抛 Rejected。type 是 null 的不带正文（DELETE）。先把整个正文读一遍算哈希（签名里要），读不到就一个请求都不发；
    /// alive：算哈希时读了一块就调。
    /// </summary>
    private static async Task SendAsync(
        HttpMessageInvoker client, HttpMethod method, ShotUploadS3 config, string secret, IReadOnlyList<string> key,
        UploadSource body, string? type, Action? alive, Action<long>? sent, CancellationToken cancel)
    {
        var url = RequestUrl(config, key) ?? throw new ShotUploadException(new ShotUploadFailure(ShotUploadError.NotConfigured));
        var hash = await body.Sha256HexAsync(alive, cancel);
        using var request = new HttpRequestMessage(method, url);
        if (type is not null)
        {
            request.Content = new UploadContent(body, type, sent);
            // 先递请求头，服务器点头了再发正文：密钥、存储桶不对时服务器回完就断，HttpClient 要把正文写完才去读回应，只会看见「连接断了」
            request.Headers.ExpectContinue = true;
        }

        var signed = SigV4.Headers(
            method.Method, url, type, hash, config.KeyId, secret, config.RegionName, DateTimeOffset.UtcNow);
        foreach (var (name, value) in signed)
        {
            // 内容类型在正文上
            if (name != "content-type")
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        using var response = await client.SendAsync(request, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var answer = await response.Content.ReadAsByteArrayAsync(cancel);
            throw new ShotUploadException(new ShotUploadFailure(ShotUploadError.Rejected, (int)response.StatusCode, ErrorCode(answer)));
        }
    }
}

/// <summary>要传的正文：一块一块写出去，写一块报一次发了多少字节。</summary>
internal sealed class UploadContent : HttpContent
{
    private readonly UploadSource _source;
    private readonly Action<long>? _sent;

    public UploadContent(UploadSource source, string type, Action<long>? sent)
    {
        _source = source;
        _sent = sent;
        // 不过一遍解析：签名签的是这几个字，发出去的要一字不差
        Headers.TryAddWithoutValidation("Content-Type", type);
    }

    public bool IsFile => _source.IsFile;

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        => SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        => _source.ReadAsync(
            async (block, done) =>
            {
                await stream.WriteAsync(block, cancellationToken);
                _sent?.Invoke(done);
            }, cancellationToken);

    protected override bool TryComputeLength(out long length)
    {
        length = _source.Length;
        return true;
    }
}
