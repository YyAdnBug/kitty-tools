// 阿里云机器翻译通用版（TranslateGeneral，API 版本 2018-10-12；PLAN-v49 T1，照 mac CloudProviders.swift 的 Aliyun）：
// AccessKey ID + Secret、ACS3-HMAC-SHA256（V3 签名），参数放表单正文（规范查询串是空的）。官方文档：每月前 100 万字符免费
// （主账号，子账号共享），超出按量计费；一次最多 5000 字符。时间、随机串由参数传入，单测的期望值照 mac（官方示例 + 独立的 Python 实现）。
// ponytail: 接入点写死华东 1（杭州）。国际站账号要新加坡（mt.ap-southeast-1）时再加「地域」：它决定请求发到哪，
// 要进 SettingsArchive 的 routing（只给阿里云这一种算，旧文件里的密钥才不会解不开）。
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace KittyTools.Core;

public static class AliyunTranslate
{
    public const string Host = "mt.cn-hangzhou.aliyuncs.com";

    /// <summary>一次最多多少个字（超了不发，直接说）。</summary>
    public const int Limit = 5000;

    public const string ContentType = "application/x-www-form-urlencoded";

    /// <summary>没成的原因：给用户看的话；配置类（橙字、只给「打开设置」）还是服务类（给「重试」）。</summary>
    public sealed record Problem(string Message, bool IsConfig);

    /// <summary>表单正文（字段的先后就是签名用的那份正文，改了要一起改单测）。</summary>
    public static byte[] Body(string text, string? from, string to) => TranslateSigning.Form(new[]
    {
        ("FormatType", "text"),
        ("Scene", "general"),
        ("SourceLanguage", Code(from)),
        ("TargetLanguage", Code(to)),
        ("SourceText", text),
    });

    /// <summary>这次请求的全部头：签名用的几个（名字小写）+ Authorization。</summary>
    public static Dictionary<string, string> Headers(
        string keyId, string keySecret, byte[] body, DateTimeOffset now, string nonce)
    {
        var headers = new Dictionary<string, string>
        {
            ["host"] = Host,
            ["content-type"] = ContentType,
            ["x-acs-action"] = "TranslateGeneral",
            ["x-acs-version"] = "2018-10-12",
            ["x-acs-date"] = now.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["x-acs-signature-nonce"] = nonce,
            ["x-acs-content-sha256"] = TranslateSigning.Sha256Hex(body),
        };
        headers["Authorization"] = Authorization(keyId, keySecret, string.Empty, headers);
        return headers;
    }

    /// <summary>
    /// ACS3-HMAC-SHA256：规范请求 = 方法、路径「/」、规范查询串、要签的头（名字小写排好、「名:值」各占一行）、头名用「;」连起来、
    /// 正文哈希（即 x-acs-content-sha256）；待签字符串 = 算法名 + 规范请求的 SHA-256；签名直接用 AccessKey Secret 做 HMAC-SHA256。
    /// </summary>
    public static string Authorization(
        string keyId, string keySecret, string query, IReadOnlyDictionary<string, string> signed)
    {
        var names = signed.Keys.Order(StringComparer.Ordinal).ToList();
        var signedHeaders = string.Join(';', names);
        var canonicalRequest = string.Join(
            '\n',
            "POST",
            "/",
            query,
            string.Concat(names.Select(name => $"{name}:{signed[name].Trim()}\n")),
            signedHeaders,
            signed.GetValueOrDefault("x-acs-content-sha256") ?? string.Empty);
        var stringToSign = "ACS3-HMAC-SHA256\n" + TranslateSigning.Sha256Hex(canonicalRequest);
        var signature = TranslateSigning.HmacHex(Encoding.UTF8.GetBytes(keySecret), stringToSign);
        return $"ACS3-HMAC-SHA256 Credential={keyId},SignedHeaders={signedHeaders},Signature={signature}";
    }

    /// <summary>语言码（官方「支持的语言及代码」）：繁体 zh-tw、挪威语 no；乌克兰语表里没有，照发 uk，不支持时服务说 10005。</summary>
    public static string Code(string? lang) => lang switch
    {
        null or "" => "auto",
        "zh-Hans" => "zh",
        "zh-Hant" => "zh-tw",
        "nb" => "no",
        _ => lang,
    };

    /// <summary>
    /// 回来的 JSON → 译文或者没成的原因（两个里恰好一个）：成功是 Code 200（数字）带 Data.Translated；网关的错（AccessKey、签名、限流）
    /// 是字符串的 Code、HTTP 4xx，机器翻译自己的错是 5 位数的 Code。没有 JSON 的（网关 5xx）按状态码报。
    /// </summary>
    public static (string? Text, Problem? Error) Read(int status, JsonElement? root)
    {
        string? code = null;
        string? message = null;
        if (root is { ValueKind: JsonValueKind.Object } body)
        {
            code = body.TryGetProperty("Code", out var value)
                ? value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number => value.GetRawText(),
                    _ => null,
                }
                : null;
            if (code == "200")
            {
                return (body.TryGetProperty("Data", out var data) && data.ValueKind == JsonValueKind.Object &&
                        data.TryGetProperty("Translated", out var text) && text.ValueKind == JsonValueKind.String
                    ? text.GetString() ?? string.Empty
                    : string.Empty, null);
            }

            message = body.TryGetProperty("Message", out var said) && said.ValueKind == JsonValueKind.String ? said.GetString() : null;
        }

        return (null, Describe(string.IsNullOrEmpty(code) ? status.ToString(CultureInfo.InvariantCulture) : code, message));
    }

    /// <summary>
    /// 错误码 → 用户看得懂的话：AccessKey、没开通、没权限、地域是配置错误（去设置）；欠费、限流、服务出错是服务类（重试，
    /// 唯一的服务时给「换一个免费服务」）。认不出的接上服务商的原话（前 160 字，不翻）。
    /// </summary>
    public static Problem Describe(string code, string? message)
    {
        static Problem Config(string text) => new(text, IsConfig: true);
        static Problem Service(string text) => new(text, IsConfig: false);

        return code switch
        {
            "InvalidAccessKeyId.NotFound" or "InvalidAccessKeyId.Inactive" or "InvalidAccessKeyId"
                => Config(T("阿里云的 AccessKey ID 不对或已停用")),
            "SignatureDoesNotMatch" or "IncompleteSignature" => Config(T("阿里云的 AccessKey Secret 不对")),
            "10010" => Config(T("这个阿里云账号还没有开通机器翻译，先到阿里云控制台开通")),
            "10009" or "Forbidden.RAM" or "Forbidden.NoPermission" or "NoPermission" or "Forbidden"
                => Config(T("这个 AccessKey 没有机器翻译的权限：RAM 用户要授权 AliyunMTFullAccess")),
            "10013" => Service(T("阿里云账号欠费，或者还没有开通机器翻译")),
            "10005" => Service(T("阿里云翻译不支持这个语言方向")),
            "10006" => Service(T("阿里云翻译认不出原文是哪种语言")),
            "10008" => Service(T("原文超过这个服务的长度上限（{0} 字）", Limit)),
            "10001" => Service(T("阿里云翻译请求超时，请重试")),
            "10002" or "10007" or "10011" or "10012" or "19999" => Service(T("阿里云翻译系统出错，请重试")),
            "InvalidTimeStamp.Expired" or "InvalidTimeStamp.Format" => Service(T("这台电脑的时间不准，校准后再试")),
            _ when code.StartsWith("Throttling", StringComparison.Ordinal) => Service(T("请求太频繁，稍后再试")),
            _ when code.Contains("Region", StringComparison.Ordinal)
                => Config(T("阿里云的地域不对：这里用的是华东 1（杭州）的接入点")),
            _ when message is { Length: > 0 } said
                => Service(T("阿里云翻译出错（错误码 {0}）：{1}", code, said.Length > 160 ? said[..160] : said)),
            _ => Service(T("阿里云翻译出错（错误码 {0}）", code)),
        };
    }
}
