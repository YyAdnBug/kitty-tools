// AWS SigV4 签名（PLAN-v51，照 mac ShotUpload.SigV4；单测对着 AWS 文档公开的两组测试向量）：截图上传到 S3 兼容存储用。
// 规范请求 → 要签的串 → 用「AWS4 + Secret」一路 HMAC-SHA256 得到的钥匙签它。全是纯函数；Secret 只在内存里，不进日志。
// 哈希和 HMAC 用 TranslateSigning 里现成的。
using System.Globalization;
using System.Text;

namespace KittyTools.Core;

public static class SigV4
{
    /// <summary>20150830T123600Z。</summary>
    public static string Timestamp(DateTimeOffset date)
        => date.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    /// <summary>规范请求和签了哪些头：头名小写、值去掉两头空白（中间连着的空白并成一个），按名字排。path 是已经转义过的那份；不带查询串。</summary>
    public static (string Request, string SignedHeaders) CanonicalRequest(
        string method, string path, IReadOnlyDictionary<string, string> headers, string payloadHash)
    {
        var normalized = headers
            .Select(header => (
                Key: header.Key.ToLowerInvariant(),
                Value: string.Join(' ', header.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))))
            .OrderBy(header => header.Key, StringComparer.Ordinal)
            .ToList();
        var canonical = string.Concat(normalized.Select(header => header.Key + ":" + header.Value + "\n"));
        var signed = string.Join(';', normalized.Select(header => header.Key));
        return (string.Join('\n', method, path.Length == 0 ? "/" : path, string.Empty, canonical, signed, payloadHash), signed);
    }

    public static string StringToSign(string timestamp, string scope, string canonicalRequest)
        => string.Join('\n', "AWS4-HMAC-SHA256", timestamp, scope, TranslateSigning.Sha256Hex(canonicalRequest));

    /// <summary>签名：AWS4 + Secret → 日期 → 区域 → 服务 → aws4_request 一路 HMAC，最后签 stringToSign。</summary>
    public static string Signature(string secret, string day, string region, string service, string stringToSign)
    {
        var key = Encoding.UTF8.GetBytes("AWS4" + secret);
        foreach (var part in new[] { day, region, service, "aws4_request" })
        {
            key = TranslateSigning.HmacSha256(key, part);
        }

        return TranslateSigning.HmacHex(key, stringToSign);
    }

    /// <summary>
    /// 给 S3 签好的请求头：authorization、x-amz-date、x-amz-content-sha256，有内容类型时带 content-type。
    /// Host 由 HttpClient 照网址发，只参与签名、不在里面。
    /// </summary>
    public static Dictionary<string, string> Headers(
        string method, Uri url, string? contentType, string payloadHash, string accessKey, string secret, string region, DateTimeOffset date)
    {
        const string service = "s3";
        var stamp = Timestamp(date);
        var day = stamp[..8];
        // 照 HttpClient 发的 Host 写，差一个字签名就对不上：IPv6 带方括号、中文域名是 punycode、协议的默认端口省掉
        var host = url.HostNameType == UriHostNameType.IPv6 ? url.Host : url.IdnHost;
        if (!url.IsDefaultPort)
        {
            host += ":" + url.Port.ToString(CultureInfo.InvariantCulture);
        }

        var headers = new Dictionary<string, string>
        {
            ["host"] = host,
            ["x-amz-content-sha256"] = payloadHash,
            ["x-amz-date"] = stamp,
        };
        if (contentType is not null)
        {
            headers["content-type"] = contentType;
        }

        var (request, signed) = CanonicalRequest(method, url.AbsolutePath, headers, payloadHash);
        var scope = $"{day}/{region}/{service}/aws4_request";
        var signature = Signature(secret, day, region, service, StringToSign(stamp, scope, request));
        headers.Remove("host");
        headers["authorization"] = $"AWS4-HMAC-SHA256 Credential={accessKey}/{scope}, SignedHeaders={signed}, Signature={signature}";
        return headers;
    }
}
