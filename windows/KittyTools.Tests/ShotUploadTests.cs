// 截图上传（PLAN-v51）：前 13 个照 mac ShotUploadTests（名字和期望值一样）——SigV4 对着 AWS 文档公开的测试向量核对规范请求、stringToSign、
// 签名；对象名、链接的拼法（路径风格 / 虚拟主机 / 公开访问地址、WebDAV）、三种拷贝格式、S3 的出错、配置读出来的「传到哪」。
// 后 3 个是 Windows 加的：两条路拿假服务器真走一遍（发了什么、进度、跳转不跟、取消、测试连接）；录制的文件从磁盘传照 mac uploadsFilesFromDisk。
// 不发真请求，不碰凭据管理器和用户设置。
using System.Net;
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShotUploadTests
{
    /// <summary>假的 S3：记下每个请求和正文，照 reply 回。</summary>
    private sealed class FakeS3(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        public List<string> Log { get; } = new();

        public byte[] Body { get; private set; } = Array.Empty<byte>();

        public string Type { get; private set; } = string.Empty;

        public string Authorization { get; private set; } = string.Empty;

        /// <summary>签名用的正文哈希。</summary>
        public string Hash { get; private set; } = string.Empty;

        public WebDavTransport Transport() => new(new HttpClient(this, disposeHandler: false));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // 真的 SocketsHttpHandler 也先看一眼
            cancellationToken.ThrowIfCancellationRequested();
            Log.Add($"{request.Method.Method} {request.RequestUri!.AbsoluteUri}");
            if (request.Headers.NonValidated.TryGetValues("Authorization", out var authorization))
            {
                Authorization = authorization.ToString();
            }

            if (request.Headers.NonValidated.TryGetValues("x-amz-content-sha256", out var hash))
            {
                Hash = hash.ToString();
            }

            if (request.Content is { } content)
            {
                Body = await content.ReadAsByteArrayAsync(cancellationToken);
                Type = content.Headers.NonValidated["Content-Type"].ToString();
            }

            return reply(request);
        }
    }

    private static ShotUploadTarget Bucket(string publicUrl = "")
        => new(new ShotUploadS3 { Endpoint = "https://s3.example.com", Bucket = "pics", AccessKeyId = "AKID", PublicUrl = publicUrl }, null, "secret");

    /// <summary>SigV4 测试套件 get-vanilla（AKIDEXAMPLE、us-east-1、service、2015-08-30 12:36:00 UTC）。</summary>
    [TestMethod]
    public void GetVanillaVector()
    {
        const string emptyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";
        var (request, signed) = SigV4.CanonicalRequest(
            "GET", "/",
            new Dictionary<string, string> { ["Host"] = "example.amazonaws.com", ["X-Amz-Date"] = "20150830T123600Z" },
            emptyHash);
        Assert.AreEqual(
            "GET\n/\n\nhost:example.amazonaws.com\nx-amz-date:20150830T123600Z\n\nhost;x-amz-date\n" + emptyHash, request);
        Assert.AreEqual("host;x-amz-date", signed);
        Assert.AreEqual("bb579772317eb040ac9ed261061d46c1f17a8133879d6129b6e1c25292927e63", TranslateSigning.Sha256Hex(request));
        const string scope = "20150830/us-east-1/service/aws4_request";
        var toSign = SigV4.StringToSign("20150830T123600Z", scope, request);
        Assert.AreEqual(
            $"AWS4-HMAC-SHA256\n20150830T123600Z\n{scope}\nbb579772317eb040ac9ed261061d46c1f17a8133879d6129b6e1c25292927e63", toSign);
        Assert.AreEqual(
            "5fa00fa31553b73ebf1942676e86291e8372ff2a2260956d9b8aae1d763fbf31",
            SigV4.Signature("wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY", "20150830", "us-east-1", "service", toSign));
        Assert.AreEqual("20150830T123600Z", SigV4.Timestamp(DateTimeOffset.FromUnixTimeSeconds(1_440_938_160)));
    }

    /// <summary>S3 文档「签名计算示例」的 PUT Object（examplebucket、/test$file.text、"Welcome to Amazon S3."）。</summary>
    [TestMethod]
    public void S3PutObjectVector()
    {
        var hash = TranslateSigning.Sha256Hex(Encoding.UTF8.GetBytes("Welcome to Amazon S3."));
        Assert.AreEqual("44ce7dd67c959e0d3524ffac1771dfbba87d2b6b4b4e99e42034a8b803f8b072", hash);
        // 对象名里的 $ 转义成 %24（字母数字和 - . _ ~ 以外的都转）
        Assert.AreEqual("test%24file.text", ShotUpload.Encoded(new[] { "test$file.text" }));
        var (request, signed) = SigV4.CanonicalRequest(
            "PUT", "/test%24file.text",
            new Dictionary<string, string>
            {
                ["Date"] = "Fri, 24 May 2013 00:00:00 GMT",
                ["Host"] = "examplebucket.s3.amazonaws.com",
                ["x-amz-content-sha256"] = hash,
                ["x-amz-date"] = "20130524T000000Z",
                ["x-amz-storage-class"] = "REDUCED_REDUNDANCY",
            },
            hash);
        Assert.AreEqual("date;host;x-amz-content-sha256;x-amz-date;x-amz-storage-class", signed);
        Assert.AreEqual("9e0e90d9c76de8fa5b200d8c849cd5b8dc7a3be3951ddb7f6a76b4158342019d", TranslateSigning.Sha256Hex(request));
        var toSign = SigV4.StringToSign("20130524T000000Z", "20130524/us-east-1/s3/aws4_request", request);
        Assert.AreEqual(
            "98ad721746da40c64f1a55b78f14c238d841ea1380cd77a1b5971af0ece108bd",
            SigV4.Signature("wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY", "20130524", "us-east-1", "s3", toSign));
    }

    /// <summary>拼好的请求头：签了内容类型、主机（带端口）、哈希、时间；authorization 和同一套函数算出来的一致；Host 不放进请求头。</summary>
    [TestMethod]
    public void SignedHeaders()
    {
        var headers = SigV4.Headers(
            "PUT", new Uri("http://127.0.0.1:9000/shots/a%20b.png"), "image/png", "abc", "AKID", "secret", "auto",
            DateTimeOffset.FromUnixTimeSeconds(1_440_938_160));
        Assert.IsFalse(headers.ContainsKey("host"));
        Assert.AreEqual("20150830T123600Z", headers["x-amz-date"]);
        Assert.AreEqual("abc", headers["x-amz-content-sha256"]);
        var (request, signed) = SigV4.CanonicalRequest(
            "PUT", "/shots/a%20b.png",
            new Dictionary<string, string>
            {
                ["host"] = "127.0.0.1:9000",
                ["content-type"] = "image/png",
                ["x-amz-content-sha256"] = "abc",
                ["x-amz-date"] = "20150830T123600Z",
            },
            "abc");
        Assert.AreEqual("content-type;host;x-amz-content-sha256;x-amz-date", signed);
        const string scope = "20150830/auto/s3/aws4_request";
        var signature = SigV4.Signature("secret", "20150830", "auto", "s3", SigV4.StringToSign("20150830T123600Z", scope, request));
        Assert.AreEqual(
            $"AWS4-HMAC-SHA256 Credential=AKID/{scope}, SignedHeaders={signed}, Signature={signature}", headers["authorization"]);
    }

    /// <summary>对象名：前缀（去掉空段、. 和 ..）/ 年 / 月 / 日 / 时分秒-随机.扩展名，按给的那个当地时间。</summary>
    [TestMethod]
    public void ObjectKey()
    {
        var date = DateTimeOffset.FromUnixTimeSeconds(1_797_694_212).UtcDateTime; // 2026-12-19 15:30:12 UTC
        CollectionAssert.AreEqual(
            new[] { "shots", "a", "2026", "12", "19", "153012-k3x9q2.png" },
            ShotUpload.ObjectKey(" /shots//a/../ ", date, "png", "k3x9q2"));
        CollectionAssert.AreEqual(
            new[] { "2026", "12", "19", "153012-abcdef.jpg" }, ShotUpload.ObjectKey(string.Empty, date, "jpg", "abcdef"));
        var tag = ShotUpload.RandomTag();
        Assert.AreEqual(6, tag.Length);
        Assert.IsTrue(tag.All(letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter)));
        Assert.AreEqual("%E6%88%AA%E5%9B%BE%201/a%2Bb", ShotUpload.Encoded(new[] { "截图 1", "a+b" }));
    }

    /// <summary>
    /// 请求的地址和链接：虚拟主机（存储桶.主机）/ 路径风格（主机/存储桶）、没写协议按 https、端口留着；
    /// 填了公开访问地址链接拼它（末尾的 / 去掉、路径留着）。
    /// </summary>
    [TestMethod]
    public void S3Links()
    {
        var key = new[] { "shots", "2026", "a b.png" };
        var config = new ShotUploadS3
        {
            Endpoint = "s3.us-east-1.amazonaws.com/ignored?x=1", Bucket = " pics ", AccessKeyId = "AKID",
        };
        Assert.IsTrue(config.IsComplete);
        Assert.AreEqual("us-east-1", config.RegionName);
        Assert.AreEqual(
            "https://pics.s3.us-east-1.amazonaws.com/shots/2026/a%20b.png", ShotUpload.RequestUrl(config, key)?.AbsoluteUri);
        Assert.AreEqual(ShotUpload.RequestUrl(config, key)?.AbsoluteUri, ShotUpload.Link(config, key));
        config.Endpoint = "http://minio.local:9000";
        config.PathStyle = true;
        Assert.AreEqual("http://minio.local:9000/pics/shots/2026/a%20b.png", ShotUpload.RequestUrl(config, key)?.AbsoluteUri);
        config.PublicUrl = "cdn.example.com/img/";
        Assert.AreEqual("https://cdn.example.com/img/shots/2026/a%20b.png", ShotUpload.Link(config, key));
        // 填不全：没有接入地址 / 存储桶 / Access Key ID
        Assert.IsFalse(new ShotUploadS3 { Endpoint = "ftp://x", Bucket = "b", AccessKeyId = "k" }.IsComplete);
        Assert.IsFalse(new ShotUploadS3 { Endpoint = "https://x", Bucket = " ", AccessKeyId = "k" }.IsComplete);
        Assert.IsNull(ShotUpload.RequestUrl(new ShotUploadS3(), key));
    }

    /// <summary>
    /// 虚拟主机拼不成时自动按路径风格（同 AWS SDK）：存储桶名带点又走 https（证书对不上）、接入地址是 IP；
    /// IPv6 字面地址的方括号留着，签名的 Host 也带方括号。Windows 另查：存储桶名做不了主机名的一段。
    /// </summary>
    [TestMethod]
    public void PathStyleFallbacks()
    {
        var key = new[] { "a.png" };
        var dotted = new ShotUploadS3 { Endpoint = "https://s3.example.com", Bucket = "my.pics", AccessKeyId = "AKID" };
        Assert.IsTrue(dotted.UsesPathStyle);
        Assert.AreEqual("https://s3.example.com/my.pics/a.png", ShotUpload.RequestUrl(dotted, key)?.AbsoluteUri);
        dotted.Endpoint = "http://s3.example.com";
        Assert.IsFalse(dotted.UsesPathStyle);
        Assert.AreEqual("http://my.pics.s3.example.com/a.png", ShotUpload.RequestUrl(dotted, key)?.AbsoluteUri);
        var ipv4 = new ShotUploadS3 { Endpoint = "http://192.168.1.9:9000", Bucket = "pics", AccessKeyId = "k" };
        Assert.AreEqual("http://192.168.1.9:9000/pics/a.png", ShotUpload.RequestUrl(ipv4, key)?.AbsoluteUri);
        var ipv6 = new ShotUploadS3 { Endpoint = "http://[::1]:9000", Bucket = "pics", AccessKeyId = "k" };
        var url = ShotUpload.RequestUrl(ipv6, key);
        Assert.IsNotNull(url);
        Assert.AreEqual("http://[::1]:9000/pics/a.png", url.AbsoluteUri);
        var headers = SigV4.Headers("PUT", url, null, "abc", "k", "s", "us-east-1", DateTimeOffset.UnixEpoch);
        var (request, _) = SigV4.CanonicalRequest(
            "PUT", "/pics/a.png",
            new Dictionary<string, string>
            {
                ["host"] = "[::1]:9000", ["x-amz-content-sha256"] = "abc", ["x-amz-date"] = "19700101T000000Z",
            },
            "abc");
        var signature = SigV4.Signature(
            "s", "19700101", "us-east-1", "s3",
            SigV4.StringToSign("19700101T000000Z", "19700101/us-east-1/s3/aws4_request", request));
        StringAssert.EndsWith(headers["authorization"], "Signature=" + signature);

        // 大写、下划线做不了主机名：拼进主机的话 Uri 转成小写，就传到别人的 mypics 里去了
        foreach (var bucket in new[] { "MyPics", "my_pics" })
        {
            var odd = new ShotUploadS3 { Endpoint = "https://s3.example.com", Bucket = bucket, AccessKeyId = "k" };
            Assert.IsTrue(odd.UsesPathStyle);
            Assert.AreEqual($"https://s3.example.com/{bucket}/a.png", ShotUpload.RequestUrl(odd, key)?.AbsoluteUri);
        }

        // 带 / 的存储桶名：拼进主机会变成连到另一台主机
        var slashed = new ShotUploadS3 { Endpoint = "https://s3.example.com", Bucket = "evil.test/pics", AccessKeyId = "k" };
        Assert.AreEqual("https://s3.example.com/evil.test%2Fpics/a.png", ShotUpload.RequestUrl(slashed, key)?.AbsoluteUri);
    }

    /// <summary>存进设置之前：地址里的用户名密码、查询串去掉（settings.json 里不留明文密钥）；带用户名密码的表单不收（HasCredentials）。</summary>
    [TestMethod]
    public void NormalizedBeforeStoring()
    {
        Assert.IsTrue(ShotUpload.HasCredentials("https://me:pw@dav.example.com/dav/"));
        Assert.IsTrue(ShotUpload.HasCredentials("me@dav.example.com"));
        Assert.IsTrue(ShotUpload.HasCredentials("ftp://me:pw@dav.example.com"), "不看协议（同 mac）");
        Assert.IsFalse(ShotUpload.HasCredentials("https://dav.example.com/dav/?a=1"));
        var s3 = new ShotUploadS3
        {
            Endpoint = " https://me:pw@s3.example.com/x?token=1 ", Region = " auto ", Bucket = " pics ", AccessKeyId = " AKID ",
            Prefix = "/shots//2026/", PublicUrl = "cdn.example.com/img/?token=abc",
        }.Normalized();
        Assert.AreEqual("https://s3.example.com", s3.Endpoint);
        Assert.AreEqual("https://cdn.example.com/img", s3.PublicUrl);
        Assert.AreEqual("auto", s3.Region);
        Assert.AreEqual("pics", s3.Bucket);
        Assert.AreEqual("AKID", s3.AccessKeyId);
        Assert.AreEqual("shots/2026", s3.Prefix);
        var dav = new ShotUploadDav
        {
            Address = "https://me:pw@dav.example.com/dav/?token=1#x", User = " me ", Folder = " 图 ",
        }.Normalized();
        Assert.AreEqual("https://dav.example.com/dav/", dav.Address);
        Assert.AreEqual("me", dav.User);
        Assert.AreEqual("图", dav.Folder);
        Assert.AreEqual(string.Empty, dav.PublicUrl);
    }

    /// <summary>
    /// 凭据管理器里的 WebDAV 密码只给同一个服务器上的同一个账号接着用：换主机、端口、用户名、https 降成 http 都要重填；
    /// http 升到 https 算同一个（WebDav.SameServer）。
    /// </summary>
    [TestMethod]
    public void DavPasswordStaysWithItsServer()
    {
        var saved = new ShotUploadDav { Address = "http://dav.example.com/dav/", User = "me", Folder = "a" };
        Assert.IsTrue((saved with { Folder = "b" }).SameAccount(saved));
        var secure = saved with { Folder = "b", Address = "https://dav.example.com/dav/" };
        Assert.IsTrue(secure.SameAccount(saved));
        Assert.IsFalse(saved.SameAccount(secure), "https 存着、改成 http：降级不算");
        Assert.IsFalse((saved with { Address = "https://evil.example.com/dav/" }).SameAccount(saved));
        Assert.IsFalse((saved with { Address = "http://dav.example.com:8080/dav/" }).SameAccount(saved));
        Assert.IsFalse((saved with { User = "you" }).SameAccount(saved));
        Assert.IsFalse(new ShotUploadDav().SameAccount(new ShotUploadDav()));
    }

    /// <summary>settings.json 里缺键（以后加了字段、旧版本存的）照样读得出来，缺的按默认；算出来的那几样不写进去。</summary>
    [TestMethod]
    public void DecodesMissingKeys()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var s3 = JsonSerializer.Deserialize<ShotUploadS3>("{\"endpoint\":\"https://s3.example.com\",\"bucket\":\"pics\"}", options)!;
        Assert.AreEqual("https://s3.example.com", s3.Endpoint);
        Assert.AreEqual("pics", s3.Bucket);
        Assert.AreEqual(string.Empty, s3.AccessKeyId);
        Assert.IsFalse(s3.PathStyle);
        var dav = JsonSerializer.Deserialize<ShotUploadDav>("{\"user\":\"me\"}", options)!;
        Assert.AreEqual("me", dav.User);
        Assert.AreEqual(string.Empty, dav.Address);
        // 存出去再读回来一样
        var full = new ShotUploadS3
        {
            Endpoint = "e", Region = "r", Bucket = "b", AccessKeyId = "k", Prefix = "p", PublicUrl = "u", PathStyle = true,
        };
        var json = JsonSerializer.Serialize(full, options);
        Assert.AreEqual(full, JsonSerializer.Deserialize<ShotUploadS3>(json, options));
        Assert.AreEqual(
            "{\"endpoint\":\"e\",\"region\":\"r\",\"bucket\":\"b\",\"accessKeyId\":\"k\",\"prefix\":\"p\",\"publicUrl\":\"u\",\"pathStyle\":true}", json);
    }

    /// <summary>WebDAV：链接是文件在服务器上的地址；填了公开访问地址拼它（对着上传的那个文件夹）。</summary>
    [TestMethod]
    public void DavLinks()
    {
        var key = new[] { "2026", "12", "19", "153012-abcdef.png" };
        var config = new ShotUploadDav { Address = "https://dav.example.com/remote.php/dav/", User = "me", Folder = "Kitty Tools" };
        Assert.IsTrue(config.IsComplete);
        Assert.AreEqual(
            "https://dav.example.com/remote.php/dav/Kitty%20Tools/2026/12/19/153012-abcdef.png", ShotUpload.Link(config, key));
        config.PublicUrl = "https://img.example.com/";
        Assert.AreEqual("https://img.example.com/2026/12/19/153012-abcdef.png", ShotUpload.Link(config, key));
        Assert.IsFalse(new ShotUploadDav { Address = "dav.example.com", User = "me" }.IsComplete);
        Assert.IsFalse(new ShotUploadDav { Address = "https://dav.example.com", User = " " }.IsComplete);
    }

    [TestMethod]
    public void LinkFormats()
    {
        const string link = "https://img.example.com/a.png";
        Assert.AreEqual("https://img.example.com/a.png", ShotUpload.LinkText("url", link));
        Assert.AreEqual("![](https://img.example.com/a.png)", ShotUpload.LinkText("markdown", link));
        Assert.AreEqual("<img src=\"https://img.example.com/a.png\">", ShotUpload.LinkText("html", link));
        Assert.AreEqual(link, ShotUpload.LinkText(null, link), "没存过当网址");
        Assert.AreEqual(link, ShotUpload.LinkText("别的", link), "认不出来当网址");
        Assert.AreEqual("image/png", ShotUpload.ContentType("png"));
        Assert.AreEqual("image/jpeg", ShotUpload.ContentType("jpg"));
        // 录制的（PLAN-v76）：GIF 还是图；录屏、录音给链接和播放器
        Assert.AreEqual("![](https://img.example.com/a.gif)", ShotUpload.LinkText("markdown", "https://img.example.com/a.gif"));
        const string video = "https://img.example.com/a.mp4";
        Assert.AreEqual(video, ShotUpload.LinkText("url", video));
        Assert.AreEqual("[a.mp4](https://img.example.com/a.mp4)", ShotUpload.LinkText("markdown", video));
        Assert.AreEqual("<video src=\"https://img.example.com/a.mp4\" controls></video>", ShotUpload.LinkText("html", video));
        Assert.AreEqual(
            "<audio src=\"https://img.example.com/a.m4a\" controls></audio>", ShotUpload.LinkText("html", "https://img.example.com/a.m4a"));
    }

    /// <summary>S3 出错时 XML 里的 Code → 一句话；改设置才好的给「打开设置」，连不上、服务器忙给「重试」。</summary>
    [TestMethod]
    public void Failures()
    {
        static ShotUploadFailure Rejected(int status, string? code) => new(ShotUploadError.Rejected, status, code);
        static ShotUploadFailure Dav(WebDavError error) => new(ShotUploadError.WebDav, Dav: new WebDavFailure(error));

        Assert.AreEqual(
            "SignatureDoesNotMatch",
            ShotUpload.ErrorCode(Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\"?><Error><Code>SignatureDoesNotMatch</Code><Message>…</Message></Error>")));
        Assert.IsNull(ShotUpload.ErrorCode(Encoding.UTF8.GetBytes("<html>nope</html>")));
        Assert.IsTrue(Rejected(403, "SignatureDoesNotMatch").NeedsSettings);
        Assert.AreEqual("Secret 不对，签名对不上", Rejected(403, "SignatureDoesNotMatch").Message);
        Assert.IsFalse(Rejected(503, "SlowDown").NeedsSettings);
        Assert.IsFalse(Rejected(403, "RequestTimeTooSkewed").NeedsSettings);
        Assert.IsFalse(Rejected(400, "RequestTimeout").NeedsSettings);
        Assert.IsTrue(Rejected(400, "InvalidArgument").NeedsSettings);
        Assert.IsFalse(new ShotUploadFailure(ShotUploadError.Network, Dav: new WebDavFailure(WebDavError.Offline)).NeedsSettings);
        Assert.IsTrue(Dav(WebDavError.Unauthorized).NeedsSettings);
        Assert.IsFalse(Dav(WebDavError.Busy).NeedsSettings);
        var unreadable = new ShotUploadFailure(ShotUploadError.Unreadable);
        Assert.AreEqual("读不到这个文件", unreadable.Message);
        Assert.IsFalse(unreadable.NeedsSettings, "给「重试」");
    }

    /// <summary>设置里的配置 → 传到哪；凭据管理器里没有密钥时拼不出目标（注入的取密钥函数，不碰真的凭据管理器）。</summary>
    [TestMethod]
    public void DestinationAndTarget()
    {
        var s3 = new ShotUploadS3 { Endpoint = "https://s3.example.com", Bucket = "pics", AccessKeyId = "AKID" };
        var dav = new ShotUploadDav { Address = "https://dav.example.com/dav/", User = "me", Folder = "图" };
        Assert.AreEqual("pics · s3.example.com", ShotUpload.Destination("s3", s3, null));
        Assert.AreEqual("pics · s3.example.com", ShotUpload.Destination(null, s3, dav), "没存过 = S3");
        Assert.AreEqual("dav.example.com/dav/图", ShotUpload.Destination("webdav", s3, dav));
        Assert.IsNull(ShotUpload.Destination("webdav", s3, null));
        Assert.IsNull(ShotUpload.Destination("s3", null, dav));

        Assert.IsNull(ShotUpload.Target("s3", s3, dav, _ => null));
        var target = ShotUpload.Target("s3", s3, dav, name => name == ShotUpload.S3SecretKey ? "secret" : null);
        Assert.IsNotNull(target);
        Assert.AreEqual("s3.example.com", target.Host);
        Assert.IsNull(target.Dav);
        Assert.IsNull(ShotUpload.Target("webdav", s3, null, _ => "pw"));
        Assert.IsNotNull(ShotUpload.Target("webdav", null, dav, name => name == ShotUpload.DavPasswordKey ? "pw" : null));
        Assert.IsFalse(target.ToString().Contains("secret", StringComparison.Ordinal), "密钥不跟着 ToString 走");
    }

    /// <summary>S3 那条路：发到哪、签了名、正文和内容类型一字不差、百分比变了才报；测试连接写一个小文件再删掉。</summary>
    [TestMethod]
    public async Task S3UploadAndTest()
    {
        var server = new FakeS3(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var data = new byte[200_000];
        data[199_999] = 7;
        var percents = new List<int>();
        var link = await ShotUpload.UploadAsync(
            data, new[] { "2026", "a b.png" }, "image/png", Bucket("cdn.example.com"), server.Transport(), percents.Add, CancellationToken.None);
        Assert.AreEqual("https://cdn.example.com/2026/a%20b.png", link);
        CollectionAssert.AreEqual(new[] { "PUT https://pics.s3.example.com/2026/a%20b.png" }, server.Log);
        CollectionAssert.AreEqual(data, server.Body);
        Assert.AreEqual("image/png", server.Type);
        StringAssert.StartsWith(server.Authorization, "AWS4-HMAC-SHA256 Credential=AKID/");
        CollectionAssert.AreEqual(new[] { 32, 65, 98, 100 }, percents, "一块 64 KB");

        server.Log.Clear();
        await ShotUpload.TestAsync(Bucket(), server.Transport(), CancellationToken.None);
        CollectionAssert.AreEqual(
            new[] { "PUT https://pics.s3.example.com/kitty-tools-test.txt", "DELETE https://pics.s3.example.com/kitty-tools-test.txt" },
            server.Log);
        Assert.AreEqual("text/plain; charset=utf-8", server.Type);
        Assert.AreEqual("Kitty Tools", Encoding.UTF8.GetString(server.Body));
    }

    /// <summary>S3 那条路没成的：认得出 Code、跳转不跟、连不上不带主机名、取消不算出错。</summary>
    [TestMethod]
    public async Task S3UploadFailures()
    {
        Task<string> Upload(FakeS3 server, CancellationToken token = default)
            => ShotUpload.UploadAsync(new byte[] { 1 }, new[] { "a.png" }, "image/png", Bucket(), server.Transport(), null, token);

        var refused = await Assert.ThrowsExactlyAsync<ShotUploadException>(() => Upload(new FakeS3(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("<Error><Code>AccessDenied</Code></Error>"),
        })));
        Assert.AreEqual(new ShotUploadFailure(ShotUploadError.Rejected, 403, "AccessDenied"), refused.Failure);

        var elsewhere = new FakeS3(_ =>
        {
            var moved = new HttpResponseMessage(HttpStatusCode.TemporaryRedirect);
            moved.Headers.Location = new Uri("https://elsewhere.test/a.png");
            return moved;
        });
        var redirected = await Assert.ThrowsExactlyAsync<ShotUploadException>(() => Upload(elsewhere));
        Assert.AreEqual(1, elsewhere.Log.Count, "认成设置不对，不接着往那边发");
        Assert.AreEqual("存储桶不在这个接入地址上，看看区域和路径风格", redirected.Failure.Message);
        Assert.IsTrue(redirected.Failure.NeedsSettings);

        var offline = await Assert.ThrowsExactlyAsync<ShotUploadException>(
            () => Upload(new FakeS3(_ => throw new HttpRequestException(HttpRequestError.ConnectionError, "s3.example.com refused"))));
        Assert.AreEqual(ShotUploadError.Network, offline.Failure.Error);
        Assert.IsFalse(offline.Failure.Message.Contains("example.com", StringComparison.Ordinal), "出错的话里不带主机名");

        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Upload(new FakeS3(_ => new HttpResponseMessage(HttpStatusCode.OK)), cancel.Token));
    }

    /// <summary>WebDAV 那条路：先建好日期文件夹（有了就是一次 405）再 PUT；测试连接只在文件夹里写一个小文件再删掉；密码不对去设置里改。</summary>
    [TestMethod]
    public async Task DavUploadAndTest()
    {
        var root = Path.Combine(Path.GetTempPath(), "kitty-upload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var server = new FakeDav(root);
            var target = new ShotUploadTarget(
                null, new ShotUploadDav { Address = "https://dav.test/dav/", User = FakeDav.User, Folder = "Kitty Tools" }, FakeDav.Password);
            var data = Encoding.UTF8.GetBytes("png");
            var percents = new List<int>();
            var link = await ShotUpload.UploadAsync(
                data, new[] { "2026", "12", "19", "a.png" }, "image/png", target, server.Transport(), percents.Add, CancellationToken.None);
            Assert.AreEqual("https://dav.test/dav/Kitty%20Tools/2026/12/19/a.png", link);
            CollectionAssert.AreEqual(data, File.ReadAllBytes(Path.Combine(root, "Kitty Tools", "2026", "12", "19", "a.png")));
            CollectionAssert.AreEqual(new[] { 100 }, percents);

            server.ClearLog();
            await ShotUpload.UploadAsync(
                data, new[] { "2026", "12", "19", "b.png" }, "image/png", target, server.Transport(), null, CancellationToken.None);
            CollectionAssert.AreEqual(
                new[] { "MKCOL Kitty Tools/2026/12/19", "PUT Kitty Tools/2026/12/19/b.png" }, server.Requests());

            server.ClearLog();
            await ShotUpload.TestAsync(target, server.Transport(), CancellationToken.None);
            CollectionAssert.AreEqual(
                new[] { "MKCOL Kitty Tools", "PUT Kitty Tools/kitty-tools-test.txt", "DELETE Kitty Tools/kitty-tools-test.txt" },
                server.Requests());

            var wrong = await Assert.ThrowsExactlyAsync<ShotUploadException>(
                () => ShotUpload.TestAsync(target with { Secret = "nope" }, server.Transport(), CancellationToken.None));
            Assert.AreEqual(WebDavError.Unauthorized, wrong.Failure.Dav?.Error);
            Assert.IsTrue(wrong.Failure.NeedsSettings);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>录制的文件从磁盘传（PLAN-v76）：服务器收到的字节一个不差，S3 签名里的哈希是文件内容的；文件没了说读不到、一个请求都不发。</summary>
    [TestMethod]
    public async Task UploadsFilesFromDisk()
    {
        var root = Path.Combine(Path.GetTempPath(), "kitty-upload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var bytes = new byte[3_000_000];
            for (var index = 0; index < bytes.Length; index++)
            {
                bytes[index] = unchecked((byte)(index * 31));
            }

            var file = Path.Combine(root, "录屏 a.mp4");
            await File.WriteAllBytesAsync(file, bytes);

            var dav = new FakeDav(Path.Combine(root, "dav"));
            var target = new ShotUploadTarget(null, new ShotUploadDav { Address = "https://dav.test/dav/", User = FakeDav.User }, FakeDav.Password);
            Directory.CreateDirectory(Path.Combine(root, "dav"));
            using (var source = UploadSource.Open(file))
            {
                var link = await ShotUpload.UploadAsync(
                    source, new[] { "2026", "a.mp4" }, "video/mp4", target, dav.Transport(), null, CancellationToken.None);
                Assert.AreEqual("https://dav.test/dav/2026/a.mp4", link);
            }

            CollectionAssert.AreEqual(bytes, await File.ReadAllBytesAsync(Path.Combine(root, "dav", "2026", "a.mp4")));

            var s3 = new FakeS3(_ => new HttpResponseMessage(HttpStatusCode.OK));
            var percents = new List<int>();
            using (var source = UploadSource.Open(file))
            {
                Assert.IsTrue(source.IsFile);
                Assert.AreEqual(3_000_000, source.Length);
                await ShotUpload.UploadAsync(source, new[] { "a.mp4" }, "video/mp4", Bucket(), s3.Transport(), percents.Add, CancellationToken.None);
            }

            CollectionAssert.AreEqual(new[] { "PUT https://pics.s3.example.com/a.mp4" }, s3.Log);
            CollectionAssert.AreEqual(bytes, s3.Body);
            Assert.AreEqual("video/mp4", s3.Type);
            Assert.AreEqual(TranslateSigning.Sha256Hex(bytes), s3.Hash);
            Assert.AreEqual(100, percents[^1]);
            CollectionAssert.AreEqual(percents.Distinct().Order().ToList(), percents, "只往上走，同一个百分比不报两遍");

            File.Delete(file);
            var gone = Assert.ThrowsExactly<ShotUploadException>(() => UploadSource.Open(file));
            Assert.AreEqual(ShotUploadError.Unreadable, gone.Failure.Error);
            Assert.AreEqual(1, s3.Log.Count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
