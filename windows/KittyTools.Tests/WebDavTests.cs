// PLAN-v19 V1：WebDAV 客户端（Core/Sync/WebDav.cs）的纯函数和出错分类，照 mac WebDAVTests：地址拼法、文件夹里一项的网址、
// multistatus 的几种写法（Apache、反向代理后面的整个网址、乱码、带 DTD 的）、HTTP 日期、状态码 → 出错、Retry-After 两种写法、
// 401 带 Digest 挑战时换 Digest 的 client、断网、跳转、「30 秒没动静」才断。
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class WebDavTests
{
    /// <summary>每个请求都回同一个样子的假 handler（Digest 那条用）。</summary>
    private sealed class Canned(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Seen { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen.Add(request);
            return Task.FromResult(reply(request));
        }
    }

    private static string Temp()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kitty-webdav-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    [TestMethod]
    public void FolderUrl()
    {
        Assert.AreEqual(
            "https://dav.example.com/dav/Kitty%20Tools%20%E5%90%8C%E6%AD%A5/",
            WebDav.Folder("https://dav.example.com/dav", "Kitty Tools 同步")?.AbsoluteUri);
        Assert.AreEqual(
            "https://dav.example.com/dav/a/b/",
            WebDav.Folder("  https://user:pw@dav.example.com/dav/?x=1#y  ", "/a//b/")?.AbsoluteUri,
            "地址里的用户名密码、查询串扔掉，文件夹的空段跳过");
        Assert.AreEqual("http://192.168.1.2:5005/", WebDav.Folder("http://192.168.1.2:5005", string.Empty)?.AbsoluteUri);
        Assert.IsNull(WebDav.Folder("dav.example.com", "x"), "没写 http(s)://");
        Assert.IsNull(WebDav.Folder("ftp://dav.example.com/", "x"));
        Assert.IsNull(WebDav.Folder("https://dav.example.com/", "../别处"), "文件夹里不许有 . / ..");
    }

    /// <summary>被转到别的主机时说是哪台（只写主机名，不带路径和账号）；还是同一台、没说转到哪的照旧。</summary>
    [TestMethod]
    public void RedirectNamesTheOtherHost()
    {
        var from = new Uri("https://dav.example.com/dav/sync/");
        Assert.AreEqual(
            "连不上服务器：转到了 files.example.net:8443，请直接填这个地址",
            WebDavFailure.Redirected(302, from, new Uri("https://me:pw@files.example.net:8443/login?next=x")).Message);
        foreach (var same in new[] { new Uri("https://DAV.example.com/other/"), new Uri("/other/", UriKind.Relative), null })
        {
            var failure = WebDavFailure.Redirected(301, from, same);
            Assert.AreEqual(WebDavError.Moved, failure.Error);
            Assert.AreEqual("服务器让改用别的地址，检查地址是不是写全了", failure.Message);
        }
    }

    [TestMethod]
    public void ItemUrl()
    {
        var dav = new WebDav(FakeDav.Account(), new WebDavTransport(new HttpClient()));
        Assert.AreEqual("https://dav.test/dav/devices/ABC/notes/X.md", dav.Url(new[] { "devices", "ABC", "notes", "X.md" }).AbsoluteUri);
        Assert.AreEqual("https://dav.test/dav/devices/", dav.Url(new[] { "devices" }, folder: true).AbsoluteUri);
        Assert.AreEqual("https://dav.test/dav/", dav.Url(Array.Empty<string>(), folder: true).AbsoluteUri);
        Assert.AreEqual("https://dav.test/dav/a%20b%23c%3F.md", dav.Url(new[] { "a b#c?.md" }).AbsoluteUri);
    }

    [TestMethod]
    public void ParsesApacheStyle()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <D:multistatus xmlns:D="DAV:" xmlns:ns0="DAV:">
            <D:response xmlns:lp1="DAV:" xmlns:lp2="http://apache.org/dav/props/">
            <D:href>/dav/sync/</D:href>
            <D:propstat><D:prop><lp1:resourcetype><D:collection/></lp1:resourcetype>
            <lp1:getlastmodified>Fri, 13 Nov 2026 03:30:46 GMT</lp1:getlastmodified><D:getetag>"1000-5d1"</D:getetag></D:prop>
            <D:status>HTTP/1.1 200 OK</D:status></D:propstat>
            </D:response>
            <D:response xmlns:lp1="DAV:">
            <D:href>/dav/sync/kitty-notes-sync.json</D:href>
            <D:propstat><D:prop><lp1:resourcetype/><lp1:getcontentlength>87</lp1:getcontentlength>
            <lp1:getetag>"57-5d2"</lp1:getetag><lp1:getlastmodified>Fri, 13 Nov 2026 03:30:46 GMT</lp1:getlastmodified></D:prop>
            <D:status>HTTP/1.1 200 OK</D:status></D:propstat>
            <D:propstat><D:prop><D:getcontentlength>999</D:getcontentlength><D:quota/></D:prop>
            <D:status>HTTP/1.1 404 Not Found</D:status></D:propstat>
            </D:response>
            <D:response><D:href>/dav/sync/devices/</D:href>
            <D:propstat><D:prop><D:resourcetype><D:collection/></D:resourcetype></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
            </D:response>
            <D:response><D:href>/dav/sync/%E5%90%8C%E6%AD%A5%20x.md</D:href>
            <D:propstat><D:prop><D:getcontentlength>3</D:getcontentlength></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
            </D:response>
            </D:multistatus>
            """;
        var items = WebDav.ParseListing(Encoding.UTF8.GetBytes(xml), new Uri("https://dav.example.com/dav/sync/"));
        Assert.IsNotNull(items);
        CollectionAssert.AreEqual(
            new[] { "kitty-notes-sync.json", "devices", "同步 x.md" }, items.Select(item => item.Name).ToArray());
        var marker = items[0];
        Assert.IsFalse(marker.IsFolder);
        Assert.AreEqual("\"57-5d2\"", marker.ETag);
        Assert.AreEqual(87L, marker.Size, "404 那组 propstat 里的不算");
        Assert.AreEqual(new DateTimeOffset(2026, 11, 13, 3, 30, 46, TimeSpan.Zero), marker.Modified);
        Assert.IsTrue(items[1].IsFolder);
    }

    [TestMethod]
    public void ParsesAbsoluteHrefsBehindProxy()
    {
        // 前面隔着改路径的反向代理：href 是整个网址、路径和请求的对不上——第一项是同名文件夹就当自己
        const string xml = """
            <?xml version="1.0"?>
            <d:multistatus xmlns:d="DAV:">
            <d:response><d:href>https://cloud.example.com/remote.php/dav/files/kitty/sync/</d:href>
            <d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>
            <d:response><d:href>https://cloud.example.com/remote.php/dav/files/kitty/sync/a.md</d:href>
            <d:propstat><d:prop><d:getetag>W/"x"</d:getetag><d:getcontentlength>5</d:getcontentlength></d:prop></d:propstat></d:response>
            </d:multistatus>
            """;
        var items = WebDav.ParseListing(Encoding.UTF8.GetBytes(xml), new Uri("https://dav.example.com/dav/sync/"));
        Assert.IsNotNull(items);
        Assert.AreEqual(1, items.Count);
        Assert.AreEqual("a.md", items[0].Name);
        Assert.AreEqual("W/\"x\"", items[0].ETag, "没写状态的 propstat 当成 200");
        Assert.AreEqual(5L, items[0].Size);
    }

    [TestMethod]
    public void RejectsGarbage()
    {
        var folder = new Uri("https://dav.example.com/dav/");
        Assert.IsNull(WebDav.ParseListing(Encoding.UTF8.GetBytes("这不是 XML"), folder));
        Assert.IsNull(WebDav.ParseListing(Encoding.UTF8.GetBytes("<html><body>登录</body></html>"), folder), "根不是 multistatus");
        const string entity = """
            <?xml version="1.0"?>
            <!DOCTYPE d:multistatus [<!ENTITY x SYSTEM "file:///etc/passwd">]>
            <d:multistatus xmlns:d="DAV:"><d:response><d:href>&x;</d:href></d:response></d:multistatus>
            """;
        Assert.IsNull(WebDav.ParseListing(Encoding.UTF8.GetBytes(entity), folder), "带 DTD 的一律不认");
    }

    [TestMethod]
    public void HttpDate()
    {
        Assert.AreEqual(new DateTimeOffset(2026, 11, 13, 3, 30, 46, TimeSpan.Zero), WebDav.HttpDate("Fri, 13 Nov 2026 03:30:46 GMT"));
        Assert.IsNull(WebDav.HttpDate("2026-11-13T03:30:46Z"));
        Assert.IsNull(WebDav.HttpDate(string.Empty));
    }

    [TestMethod]
    public void Failures()
    {
        Assert.AreEqual(WebDavError.Unauthorized, WebDavFailure.FromStatus(401).Error);
        Assert.AreEqual(WebDavError.Forbidden, WebDavFailure.FromStatus(403).Error);
        Assert.AreEqual(WebDavError.NotFound, WebDavFailure.FromStatus(404).Error);
        Assert.AreEqual(WebDavError.Exists, WebDavFailure.FromStatus(412).Error);
        Assert.AreEqual(WebDavError.Busy, WebDavFailure.FromStatus(429).Error);
        Assert.AreEqual(TimeSpan.FromSeconds(60), WebDavFailure.FromStatus(503, TimeSpan.FromSeconds(60)).RetryAfter);
        Assert.AreEqual(WebDavError.Full, WebDavFailure.FromStatus(507).Error);
        Assert.AreEqual(WebDavError.Moved, WebDavFailure.FromStatus(301).Error);
        Assert.AreEqual("服务器出错（HTTP 500）", WebDavFailure.FromStatus(500).Message);
        Assert.AreEqual("连不上服务器：找不到这个服务器", new WebDavFailure(WebDavError.Offline, "找不到这个服务器").Message);
        Assert.AreEqual(nameof(WebDavAccount), FakeDav.Account().ToString(), "账号的 ToString 不带密码");
    }

    [TestMethod]
    public void RetryAfterBothForms()
    {
        var root = Temp();
        try
        {
            var server = new FakeDav(root);
            var reply = new RetryConditionHeaderValue(TimeSpan.FromSeconds(120));
            server.Intercept = (_, _) =>
            {
                var busy = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                busy.Headers.RetryAfter = reply;
                return busy;
            };
            var seconds = Assert.ThrowsExactly<WebDavException>(() => server.Dav().ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
            Assert.AreEqual(WebDavError.Busy, seconds.Failure.Error);
            Assert.AreEqual(TimeSpan.FromSeconds(120), seconds.Failure.RetryAfter);

            reply = new RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddMinutes(10));
            var date = Assert.ThrowsExactly<WebDavException>(() => server.Dav().ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
            Assert.IsTrue(date.Failure.RetryAfter > TimeSpan.FromMinutes(9) && date.Failure.RetryAfter <= TimeSpan.FromMinutes(10));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void SwitchesToDigestWhenAsked()
    {
        var basic = new Canned(_ =>
        {
            var refused = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            refused.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Digest", "realm=\"dav\", nonce=\"1\""));
            return refused;
        });
        var digest = new Canned(_ => new HttpResponseMessage((HttpStatusCode)207)
        {
            Content = new StringContent("<d:multistatus xmlns:d=\"DAV:\"/>", Encoding.UTF8, "application/xml"),
        });
        var made = 0;
        var transport = new WebDavTransport(new HttpClient(basic), _ =>
        {
            made++;
            return new HttpClient(digest, disposeHandler: false);
        });
        var dav = new WebDav(FakeDav.Account(), transport);
        Assert.IsNotNull(dav.ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
        Assert.IsNotNull(dav.ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
        Assert.AreEqual(1, basic.Seen.Count, "换成 Digest 之后这个账号都走它");
        Assert.AreEqual(2, digest.Seen.Count);
        Assert.AreEqual(1, made);
        Assert.IsNull(digest.Seen[0].Headers.Authorization, "Digest 的 client 自己答挑战，不先带 Basic");

        // 换了密码：重建
        var other = new WebDav(FakeDav.Account(password: "another"), transport);
        Assert.IsNotNull(other.ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
        Assert.AreEqual(2, made);
    }

    /// <summary>
    /// 时限是「这么久没有动静」，不是整个请求从头到尾（mac timeoutIntervalForRequest；原来 HttpClient.Timeout 30 秒连正文一起算，大图永远传不完）：
    /// 一直在收、一直在送的，总时间超过时限也不断；停住不动的到点就断，说「很久没回应」。
    /// </summary>
    [TestMethod]
    public async Task TimeLimitCountsSilenceNotTheWholeRequest()
    {
        var idle = TimeSpan.FromSeconds(2);
        var step = TimeSpan.FromMilliseconds(250);
        var body = new byte[12 * (64 << 10)];
        Random.Shared.NextBytes(body);
        WebDav Dav(HttpMessageHandler handler, TimeSpan limit) => new(FakeDav.Account(), new WebDavTransport(new HttpClient(handler), idle: limit));

        // 收、送各十二块、每块隔 0.25 秒：整个 3 秒
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var download = Dav(new Canned(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SlowStream(body, step)) }), idle)
            .GetAsync(new[] { "a.png" });
        var slow = new SlowServer(step);
        var upload = Dav(slow, idle).PutAsync(new[] { "a.png" }, body);
        await Task.WhenAll(download, upload);
        Assert.IsTrue(clock.Elapsed > idle, "总时间比时限长，才算验到了");
        CollectionAssert.AreEqual(body, await download);
        CollectionAssert.AreEqual(body, slow.Received.ToArray());

        // 停住不动
        var silent = Dav(
            new Canned(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SlowStream(body, TimeSpan.FromMinutes(5))) }),
            TimeSpan.FromMilliseconds(200));
        var stopped = await Assert.ThrowsExactlyAsync<WebDavException>(() => silent.GetAsync(new[] { "a.png" }));
        Assert.AreEqual(WebDavError.Offline, stopped.Failure.Error);
        Assert.AreEqual("服务器很久没回应", stopped.Failure.Reason);
    }

    /// <summary>收到一半断了：当没连上（连接中途断了），不是半截内容。</summary>
    [TestMethod]
    public void DroppedDownloadIsOffline()
    {
        var dav = new WebDav(FakeDav.Account(), new WebDavTransport(new HttpClient(
            new Canned(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SlowStream(new byte[1000], TimeSpan.Zero, breaks: true)) }))));
        var failure = Assert.ThrowsExactly<WebDavException>(() => dav.GetAsync(new[] { "a.png" }).GetAwaiter().GetResult()).Failure;
        Assert.AreEqual(WebDavError.Offline, failure.Error);
    }

    /// <summary>慢慢给的正文：一次一块（64 KB）、每块之前等一会儿；breaks：给完就断。</summary>
    private sealed class SlowStream(byte[] data, TimeSpan delay, bool breaks = false) : Stream
    {
        private int _at;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => _at; set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_at == data.Length)
            {
                return breaks ? throw new IOException("断了") : 0;
            }

            await Task.Delay(delay, cancellationToken);
            var count = Math.Min(Math.Min(buffer.Length, 64 << 10), data.Length - _at);
            data.AsMemory(_at, count).CopyTo(buffer);
            _at += count;
            return count;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }
    }

    /// <summary>慢慢收的服务器：每收一块等一会儿，收完回 201。</summary>
    private sealed class SlowServer(TimeSpan delay) : HttpMessageHandler
    {
        public MemoryStream Received { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await using var sink = new SlowSink(Received, delay);
            await request.Content!.CopyToAsync(sink, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        }
    }

    private sealed class SlowSink(MemoryStream target, TimeSpan delay) : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => target.Length;

        public override long Position { get => target.Position; set => throw new NotSupportedException(); }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(delay, cancellationToken);
            target.Write(buffer.Span);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }
    }

    /// <summary>
    /// 连不上的原因照 mac 分开说：连接中途断了、证书过期、证书不受信任、加密没建成（PLAN-v51 复查第 5 条）。
    /// 证书哪里不对 .NET 只写在内层异常的文字里；裁掉异常文字的包里剩下资源名和参数。
    /// </summary>
    [TestMethod]
    public void OfflineReasons()
    {
        const string expired = "服务器的证书过期了或者还没生效（也可能是这台电脑的时间不对）";
        const string untrusted = "服务器的证书不受信任（自己签的证书要先装进「受信任的根证书颁发机构」）";
        static string Reason(HttpRequestError error, Exception? inner = null) => WebDav.Reason(new HttpRequestException(error, "x", inner));
        static string Refused(string text) => Reason(HttpRequestError.SecureConnectionError, new AuthenticationException(text));

        Assert.AreEqual("找不到这个服务器", Reason(HttpRequestError.NameResolutionError, new SocketException((int)SocketError.HostNotFound)));
        Assert.AreEqual("服务器没开或者端口不对", Reason(HttpRequestError.ConnectionError, new SocketException((int)SocketError.ConnectionRefused)));
        Assert.AreEqual("连接中途断了", Reason(HttpRequestError.ResponseEnded));
        Assert.AreEqual(
            "连接中途断了", Reason(HttpRequestError.Unknown, new IOException("x", new SocketException((int)SocketError.ConnectionReset))));
        Assert.AreEqual(expired, Refused("The remote certificate is invalid because of errors in the certificate chain: NotTimeValid"));
        Assert.AreEqual(expired, Refused("net_ssl_io_cert_chain_validation, NotTimeValid"));
        Assert.AreEqual(untrusted, Refused("The remote certificate is invalid because of errors in the certificate chain: UntrustedRoot"));
        Assert.AreEqual(untrusted, Refused("The remote certificate is invalid according to the validation procedure: RemoteCertificateNameMismatch"));
        Assert.AreEqual(untrusted, Refused("net_ssl_io_cert_chain_validation, PartialChain"));
        Assert.AreEqual("加密连接没建成", Refused("Authentication failed, see inner exception."));
        Assert.AreEqual("加密连接没建成", Reason(HttpRequestError.SecureConnectionError, new IOException("eof")));
        Assert.AreEqual("网络出错", Reason(HttpRequestError.Unknown));
    }

    [TestMethod]
    public void WrongPasswordOfflineAndMoved()
    {
        var root = Temp();
        try
        {
            var server = new FakeDav(root);
            var wrong = Assert.ThrowsExactly<WebDavException>(
                () => server.Dav(password: "nope").ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
            Assert.AreEqual(WebDavError.Unauthorized, wrong.Failure.Error);

            server.Offline = true;
            var offline = Assert.ThrowsExactly<WebDavException>(
                () => server.Dav().ListAsync(Array.Empty<string>()).GetAwaiter().GetResult());
            Assert.AreEqual(WebDavError.Offline, offline.Failure.Error);
            Assert.IsFalse(offline.Failure.Message.Contains("dav.test", StringComparison.Ordinal), "出错的话里不带主机名");

            server.Offline = false;
            server.Intercept = (_, _) =>
            {
                var moved = new HttpResponseMessage(HttpStatusCode.MovedPermanently);
                moved.Headers.Location = new Uri("https://elsewhere.test/dav/");
                return moved;
            };
            var redirected = Assert.ThrowsExactly<WebDavException>(
                () => server.Dav().GetAsync(new[] { "a.md" }).GetAwaiter().GetResult());
            Assert.AreEqual(WebDavError.Moved, redirected.Failure.Error);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
