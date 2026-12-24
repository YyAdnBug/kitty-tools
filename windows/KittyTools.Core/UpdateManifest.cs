// 更新清单 windows-update.json（PLAN-v18 L12 ②，照 mac c006ea04 的 macos-update.json；issue #12）：一个静态文件，挂在固定的预发布
// release「windows-update」上（latest 永远是 mac 版，不能照 mac 读 releases/latest）。读它不走 GitHub API，不受没登录时每个 IP
// 每小时 60 次的限制——公司、学校共用一个出口时别人就替你用完了。build-release.ps1 生成它，发版时覆盖上传。
//
// 格式（**发布后只加新键**：已装的版本会读它；要改已有键的意思就换一个文件名，旧名字的照发）：
//   { "version": "0.2.0", "page": "https://github.com/.../releases/tag/windows-v0.2.0",
//     "build": "20261217.0630"（PLAN-v58 加的键：打包时的 UTC 时刻，同号的版本靠它分先后；可选，没有、不像都当没有构建号），
//     "summary": "这一版的摘要", "summaryEn": "…"（PLAN-v45 R243 加的两个键，可选：没有、类型不对都只是没有摘要，不连累这一版认不认），
//     "x64":   { "url": "https://github.com/.../releases/download/windows-v0.2.0/KittyTools-0.2.0-windows-x64.zip", "sha256": "…", "size": 123 },
//     "arm64": { … } }
// 解析（Parse）：缺字段、版本号不是数字和点、发布页不是 https、这个架构的 zip 名字对不上、sha256 不是 64 位十六进制、地址过不了白名单
// （白名单只认 https），都当「读不到」（null，调用方退回 API）。下载核清单里的 sha256（UpdatePlan.Sha256，PLAN-gitcode）；API 那条路照旧核
// zip 旁边的 .sha256。
//
// 测试版（抢先体验，PLAN-v58，mac 4c62bfb9 的 macos-beta.json）：同样的格式，挂在固定的预发布 release「windows-beta」上，build-beta.ps1
// 每发一版整个覆盖。build 必须有（没有整份不认），另有一个 commit（下一次发测试版时知道从哪个提交算起，App 不读）。包的文件名里没有版本号
// （每版都是同一个地址）。只在 GitHub（同 mac），所以不用签名；国内打不开 GitHub 的人开着也只收到正式版。
//
// GitCode 国内分发（PLAN-gitcode.md，mac 2026-11-25 拍板 W1）：国内打不开 GitHub，mac 的 publish-gitcode.sh 把每个 release 原样搬到
// GitCode（附件名一样、地址只差前缀，UpdateTrust.Mirror），GitCode 上的清单（GitCodeUrl）把地址换成 GitCode 的。Windows 包没有
// 代码签名，所以 GitCode 那份必须带签名（GitCodeUrl + ".sig"：ECDSA P-256 / SHA-256，DER 签名的 base64，mac 的 sign-manifest.swift
// 用只在用户钥匙串里的私钥签）且对得上写死的公钥（SigningKey）才认——签名覆盖整个文件，sha256 跟着可信，从哪个站下 zip 都一样安全。
// SigningKey 是空的时候 GitCode 那份一律不认（只走 GitHub，同以前）。
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

/// <summary>
/// 清单里这台电脑那个架构的那一版。HashUrl 是 zip 旁边的 .sha256（下载照旧核它）。Notes：这一版的摘要（按界面语言挑的、收拾好的一句，
/// UpdateNotes.Notes；PLAN-v45 R243），老清单、类型不对是 null。Build：包里的构建号（PLAN-v58），0.6.0 及以前的清单没有；Beta：测试版的清单。
/// </summary>
public sealed record UpdateOffer(
    string Version, string Page, string ZipUrl, string HashUrl, string AssetName, string Sha256, long Size, string? Notes = null,
    string? Build = null, bool Beta = false);

public static partial class UpdateManifest
{
    public const string FileName = "windows-update.json";

    /// <summary>固定的预发布 release 的 tag：只放这一个附件（网站和 mac 的检查都不认预发布）。</summary>
    public const string ReleaseTag = "windows-update";

    public const string Url = "https://github.com/YyAdnBug/kitty-tools/releases/download/" + ReleaseTag + "/" + FileName;

    /// <summary>GitCode 上同一个清单（publish-gitcode.sh 改写了地址、签了名）。GitCode 没有 releases/latest/download，同样挂在固定标签上。</summary>
    public const string GitCodeUrl = "https://gitcode.com/yyandbug/kitty-tools/releases/download/" + ReleaseTag + "/" + FileName;

    /// <summary>测试版的清单和它所在的固定预发布 release（mac betaManifestName / betaTag）。</summary>
    public const string BetaFileName = "windows-beta.json";

    public const string BetaTag = "windows-beta";

    public const string BetaUrl = "https://github.com/YyAdnBug/kitty-tools/releases/download/" + BetaTag + "/" + BetaFileName;

    /// <summary>签名文件 = 清单地址 + 这个后缀。</summary>
    public const string SignatureSuffix = ".sig";

    /// <summary>
    /// 验 GitCode 那份清单的公钥（SubjectPublicKeyInfo DER 的 base64，P-256）：用户在 Mac 上跑
    /// <c>swift macos/sign-manifest.swift new-key</c> 生成、私钥只在他的钥匙串里，公钥打印出来填在这里。空 = 不认 GitCode 的清单。
    /// </summary>
    public const string SigningKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEyJ4bUUE+3eJy2d5pKZ82I+SvBS+JQdA0Z959dN4kvwl699MSSmGhWwbM7e3EGTVjybVBB8gbPUTVLTtsLjfc9g==";

    /// <summary>GitCode 的发布页（上一次清单从 GitCode 来时「打开发布页」去这里）。</summary>
    public const string GitCodeReleasesPage = "https://gitcode.com/yyandbug/kitty-tools/releases";

    /// <summary>发布页（限流时指过去）。</summary>
    public const string ReleasesPage = "https://github.com/YyAdnBug/kitty-tools/releases";

    /// <summary>GitHub 限流时关于页、轻提示里说的话（同 mac Updater.apiFailure）。</summary>
    public const string RateLimitedText = "GitHub 限流了（这个网络查得太频繁），稍后再试或到发布页下载";

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)*$")]
    private static partial Regex VersionPattern();

    /// <summary>构建号：一到三段数字（mac 清单里的 build 同样的口径；打包脚本写「年月日.时分」）。</summary>
    [GeneratedRegex(@"^[0-9]+(\.[0-9]+){0,2}\z")]
    private static partial Regex BuildPattern();

    [GeneratedRegex(@"^[0-9a-f]{64}$")]
    private static partial Regex HashPattern();

    /// <summary>
    /// 清单的签名对不对得上公钥（publicKey 默认是 SigningKey；单测传测试向量）。签名是 sign-manifest.swift 写的：DER 编码的 ECDSA
    /// 签名再 base64，前后的空白不算。公钥空、签名不是 base64、对不上一律 false。
    /// </summary>
    public static bool VerifySignature(byte[] manifest, string? signature, string publicKey = SigningKey)
    {
        if (string.IsNullOrEmpty(publicKey) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.VerifyData(
                manifest, Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence);
        }
        // 公钥的点不在曲线上时 Windows 的 CNG 报 PlatformNotSupportedException（「曲线不支持」），同样算对不上
        catch (Exception ex) when (ex is FormatException or CryptographicException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    /// <summary>403 / 429：没登录的 API 每个 IP 每小时 60 次用完了。</summary>
    public static bool IsRateLimited(int status) => status is 403 or 429;

    /// <summary>
    /// 清单 → 这个架构（x64 / arm64）的那一版；不认的一律 null。allowed：下载地址白名单（正常 Release 是 UpdateTrust.IsAllowedDownloadUrl，
    /// 测试源下放行）。不比版本新旧：清单读到了就以它为准（同 mac），新不新调用方比。beta：读的是测试版那份（要有构建号、包名没有版本号）。
    /// </summary>
    public static UpdateOffer? Parse(string json, string architecture, Func<string, bool> allowed, bool english = false, bool beta = false)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                Text(root, "version") is not { } version || !VersionPattern().IsMatch(version) ||
                Text(root, "page") is not { } page || !IsHttps(page) ||
                !root.TryGetProperty(architecture, out var asset) || asset.ValueKind != JsonValueKind.Object ||
                Text(asset, "url") is not { } url ||
                Text(asset, "sha256")?.ToLowerInvariant() is not { } sha256 || !HashPattern().IsMatch(sha256) ||
                !asset.TryGetProperty("size", out var sizeValue) || !sizeValue.TryGetInt64(out var size) || size <= 0)
            {
                return null;
            }

            var name = beta ? BetaAssetName(architecture) : AssetName(version, architecture);
            var build = Text(root, "build") is { } text && BuildPattern().IsMatch(text) ? text : null;
            if (!url.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase) || !allowed(url) || (beta && build is null))
            {
                return null;
            }

            // 摘要（R243）：英文界面只用 summaryEn，没有就不显示（不退回中文，同 mac）
            return new UpdateOffer(version, page, url, url + ".sha256", name, sha256, size,
                UpdateNotes.Notes(Text(root, english ? "summaryEn" : "summary")), build, beta);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>zip 的资产名（和 build-release.ps1、发布列表里找资产用的是同一个）。</summary>
    public static string AssetName(string version, string architecture) => $"KittyTools-{version}-windows-{architecture}.zip";

    /// <summary>测试版的 zip（build-beta.ps1）：名字里没有版本号，每发一版覆盖同一个附件（带版本号的话覆盖不了、越积越多）。</summary>
    public static string BetaAssetName(string architecture) => AssetName("beta", architecture);

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsHttps(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
