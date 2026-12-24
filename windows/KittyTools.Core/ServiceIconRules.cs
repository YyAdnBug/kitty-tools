// 翻译服务的官网图标（PLAN-v41 复查 MD:106，照 mac Translate/ServiceIcons.swift 和 Clipboard/LinkPreview.swift 的纯函数；单测
// ServiceIconRulesTests 期望值照 mac TranslateTests.siteInference / cacheFileAndCorners、LinkPreviewTests）：
// 内置 logo 认不出的自建 AI 服务（Azure 除外）和没有内置 logo 的哔哩哔哩 Index、阿里云，按服务地址推出官网（可注册域名 → https://它/）；
// 本机 / 内网 / IP 地址不取。取图（App 层的 ServiceIcons）：首页 <head> 里 apple-touch-icon 优先、再 icon 里声明最大的，
// 都没有用 /favicon.ico；缩到长边 128 存起来，满 7 天显示时后台重取一次。
using System.Net;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class ServiceIconRules
{
    /// <summary>存下来的图标长边（mac maxPixel）。</summary>
    public const int MaxPixel = 128;

    /// <summary>首页只读到 &lt;/head&gt; 或这么多字节；图标超过这么多不要（mac LinkPreview 的 512_000）。</summary>
    public const int MaxPageBytes = 512_000;

    public const int MaxIconBytes = 512_000;

    /// <summary>缓存满这么久，显示时在后台重取一次（失败留着旧图）。</summary>
    public static readonly TimeSpan RefreshAge = TimeSpan.FromDays(7);

    /// <summary>哔哩哔哩 Index 的接口（App 层 BiliIndexProvider.Endpoint 的前半段；Core 拿不到那边，抄一份，只用来推官网）。</summary>
    public const string BiliIndexEndpoint = "https://index-translate.bilibili.com/v1";

    /// <summary>
    /// 服务的官网（mac ServiceIcons.site(for:)）：只给内置 logo 认不出的自建 AI 服务（Azure 除外）和哔哩哔哩 Index、阿里云，
    /// 地址的主机取可注册域名 → https://它/；本机 / 内网 / IP 地址没有（null，用色块）。
    /// </summary>
    public static Uri? Site(string kind, string? protocol, string? baseUrl, string name)
    {
        var aiProtocol = AiEndpoint.ParseProtocol(protocol);
        var url = kind switch
        {
            "bilibili" => new Uri(BiliIndexEndpoint),
            // 接口在 aliyuncs.com，那里没有网站图标：从官网取（mac 同）
            "aliyun" => new Uri("https://aliyun.com/"),
            "ai" when aiProtocol != AiProtocol.Azure && ServiceBadge.Logo(kind, protocol, baseUrl, name) is null
                => AiEndpoint.Resolve(baseUrl ?? string.Empty, aiProtocol),
            _ => null,
        };
        return url is not null && RegistrableDomain(url.IdnHost) is { } domain ? new Uri($"https://{domain}/") : null;
    }

    /// <summary>
    /// 可注册域名（mac registrableDomain）：去掉 api. 这类子域，取最后两段（com.cn、co.uk 这类两段的公共后缀取三段）。
    /// IP、localhost、单段主机名、内网后缀（IsPublicHttp 不放行的）没有。
    /// ponytail: 两段的公共后缀只列了常见的几个（同 mac），不是完整的公共后缀表；没列的会少取一段，要准再内置公共后缀表。
    /// </summary>
    public static string? RegistrableDomain(string host)
    {
        host = host.ToLowerInvariant().Trim('.');
        var labels = host.Split('.');
        if (!Uri.TryCreate($"https://{host}/", UriKind.Absolute, out var url) || !IsPublicHttp(url) ||
            labels[^1].All(char.IsAsciiDigit))
        {
            return null;
        }

        var count = SecondLevelSuffixes.Contains(string.Join('.', labels[^Math.Min(2, labels.Length)..])) ? 3 : 2;
        return labels.Length >= count ? string.Join('.', labels[^count..]) : null;
    }

    private static readonly HashSet<string> SecondLevelSuffixes = new(StringComparer.Ordinal)
    {
        "com.cn", "net.cn", "org.cn", "gov.cn", "edu.cn", "ac.cn", "com.hk", "com.tw", "co.uk",
        "org.uk", "co.jp", "ne.jp", "or.jp", "co.kr", "com.au", "com.sg", "com.br", "co.in",
    };

    /// <summary>
    /// 公网的 http(s)（mac LinkPreview.isPublicHTTP）：本机、内网（单段主机名、.local 等后缀、私有 / 链路本地 / CGNAT IPv4、
    /// 所有 IPv6 字面量）、带账号密码的都不算。取首页、取图标、每一跳跳转都查它。
    /// ponytail: 不防「公网域名解析到内网」（同 mac），要防得自己解析 DNS 再连 IP。
    /// </summary>
    public static bool IsPublicHttp(Uri url)
    {
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(url.UserInfo))
        {
            return false;
        }

        var host = url.IdnHost.ToLowerInvariant().Trim('.');
        if (host.Length == 0 || host.Contains(':'))
        {
            return false;
        }

        var labels = host.Split('.');
        if (labels.Length < 2 ||
            PrivateSuffixes.Any(suffix => host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal)))
        {
            return false;
        }

        // 全是数字（含 0x 十六进制）的主机名是 IP 字面量：只放行规范写法的公网 IPv4
        if (labels.All(label => NumericLabel().IsMatch(label)))
        {
            if (labels.Length != 4 || labels.Any(label => label != "0" && label.StartsWith('0')))
            {
                return false;
            }

            var octets = new int[4];
            for (var index = 0; index < 4; index++)
            {
                if (!byte.TryParse(labels[index], out var octet))
                {
                    return false;
                }

                octets[index] = octet;
            }

            var (a, b) = (octets[0], octets[1]);
            if (a is 0 or 10 or 127 || a >= 224 || (a == 169 && b == 254) || (a == 192 && b == 168) ||
                (a == 172 && b is >= 16 and <= 31) || (a == 100 && b is >= 64 and <= 127))
            {
                return false;
            }
        }

        return true;
    }

    private static readonly string[] PrivateSuffixes =
    {
        "localhost", "local", "localdomain", "internal", "intranet", "lan", "home", "corp", "home.arpa", "test", "invalid",
    };

    /// <summary>
    /// 首页 &lt;head&gt; 里声明的图标（mac LinkPreview.parse 的 icons）：apple-touch-icon 在前，同一种里 sizes 声明得大的在前
    /// （没写算 0），其余按网页里的顺序；SVG 跳过（系统解不了），相对地址按 page 补全，只要 http(s)。
    /// </summary>
    public static List<Uri> IconCandidates(string html, Uri page)
    {
        var end = html.IndexOf("</head", StringComparison.OrdinalIgnoreCase);
        var head = end >= 0 ? html[..end] : html;
        var icons = new List<(int Priority, int Size, int Order, Uri Url)>();
        foreach (Match tag in LinkTag().Matches(head))
        {
            var attributes = Attributes(tag.Value);
            if (!attributes.TryGetValue("rel", out var relText) || !attributes.TryGetValue("href", out var href) ||
                href.Trim().EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(attributes.GetValueOrDefault("type"), "image/svg+xml", StringComparison.OrdinalIgnoreCase) ||
                !Uri.TryCreate(page, WebUtility.HtmlDecode(href).Trim(), out var url) ||
                (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            {
                continue;
            }

            var rel = relText.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var size = attributes.TryGetValue("sizes", out var sizes)
                ? Sizes().Matches(sizes).Select(match => int.TryParse(match.Groups[1].Value, out var side) ? side : 0)
                    .DefaultIfEmpty(0).Max()
                : 0;
            if (rel.Contains("apple-touch-icon") || rel.Contains("apple-touch-icon-precomposed"))
            {
                icons.Add((0, size, icons.Count, url));
            }
            else if (rel.Contains("icon"))
            {
                icons.Add((1, size, icons.Count, url));
            }
        }

        return icons.OrderBy(icon => icon.Priority).ThenByDescending(icon => icon.Size).ThenBy(icon => icon.Order)
            .Select(icon => icon.Url).ToList();
    }

    /// <summary>没有缓存、或缓存满 7 天了，该（重）取（mac load：修改时间离现在不到 7 天就不取）。</summary>
    public static bool NeedsRefresh(DateTime? modifiedUtc, DateTime nowUtc)
        => modifiedUtc is not { } modified || nowUtc - modified >= RefreshAge;

    /// <summary>磁盘缓存的文件名：&lt;官网主机&gt;.png（mac file(for:)）。</summary>
    public static string FileName(string host) => host + ".png";

    /// <summary>
    /// 四角有一个不是实的（alpha &lt; 50%）就算透明底：垫白底、四周留 14%；四角都实 = 满版带底色，直接裁圆角（mac hasTransparentCorners）。
    /// 像素是 BGRA（预乘不预乘都行，只看 alpha），自上而下；尺寸不对当透明底。
    /// </summary>
    public static bool HasTransparentCorners(byte[] bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || bgra.Length < width * height * 4)
        {
            return true;
        }

        var corners = new[] { (0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1) };
        return corners.Any(corner => bgra[((corner.Item2 * width) + corner.Item1) * 4 + 3] < 128);
    }

    /// <summary>标签属性：名字转小写，同名取第一个（mac LinkPreview.attributes）。</summary>
    private static Dictionary<string, string> Attributes(string tag)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in Attribute().Matches(tag))
        {
            var name = match.Groups[1].Value.ToLowerInvariant();
            if (!result.ContainsKey(name))
            {
                result[name] = match.Groups[2].Success ? match.Groups[2].Value
                    : match.Groups[3].Success ? match.Groups[3].Value
                    : match.Groups[4].Value;
            }
        }

        return result;
    }

    [GeneratedRegex("^([0-9]+|0x[0-9a-f]+)$")]
    private static partial Regex NumericLabel();

    [GeneratedRegex(@"<link\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LinkTag();

    [GeneratedRegex(@"([A-Za-z_:][-A-Za-z0-9_:.]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s""'=<>`]+))")]
    private static partial Regex Attribute();

    [GeneratedRegex(@"(\d+)[xX]\d+")]
    private static partial Regex Sizes();
}
