// 挑哪一版、新不新、算不算数（PLAN-v35 D5「抢先体验」，照 mac e772f475 产品体检 P1 的 App/Updater.swift：latest(earlyAccess:)、
// settledLatest、withPrereleases、release(from:prereleases:)、isNewer、counts、installsPrepared；纯函数配单测 UpdateEarlyAccessTests）。
// - 抢先体验关着：和以前逐字一样——读到清单就用它，读不到才读 API 的发布列表，列表里的预发布跳过。
// - 开着：清单只跟着正式版走，预发布只在 API 的列表里，所以清单之外总再读一次列表、连预发布一起挑版本号最大的，和清单那份比、取新的
//   （一样新取清单那份：带校验值）；列表没读成（限流、连不上、解不出来）就用清单那份，清单也没有才照旧报错。
// - 只认 windows-v* 的 tag：mac 的预发布（macos-v*）、挂清单的固定预发布「windows-update」都不算。
// - 版本号认「-」后缀（0.7.0-beta.1）：先比「-」前面，一样时没后缀的（正式版）新，都有后缀再按数字比后缀（beta.10 比 beta.9 新）。
//   预发布的包：Directory.Build.props 的 Version 写 0.7.0-beta.1（程序集版本是 0.7.0，ProductVersion 带着后缀），tag windows-v0.7.0-beta.1。
// ponytail: GitCode 镜像上没有预发布（同 mac），国内打不开 GitHub 的人开着也只收到正式版；要给他们就在 GitCode 另挂一份预发布的清单、这里一起问。
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

/// <summary>查到的那一版：清单那份（FromManifest，带 sha256、不是预发布）或者发布列表里挑出来的（预发布只会从这里来）。</summary>
public sealed record UpdateFound(
    string Version, string? Page, string? ZipUrl, string? HashUrl, string? AssetName, string? Sha256, bool Prerelease, bool FromManifest,
    string? Notes = null)
{
    /// <summary>清单那份带着摘要（PLAN-v45 R243）；发布列表那份没有。</summary>
    public static UpdateFound From(UpdateOffer offer)
        => new(offer.Version, offer.Page, offer.ZipUrl, offer.HashUrl, offer.AssetName, offer.Sha256, false, true, offer.Notes);
}

/// <summary>
/// 一版的编号（PLAN-v58，照 mac AboutTab.version / build / versionName）：三段的版本号，加上打包时的 UTC 时刻「年月日.时分」（构建号，只增不减）。
/// </summary>
public sealed record AppVersion(string Version, string? Build = null, bool Beta = false)
{
    /// <summary>界面上写的、跳过和提示过记的那个名字：正式版只有版本号，测试版带上构建号（同号的测试版一天好几版）。</summary>
    public string Name => Beta && Build is not null ? $"{Version} ({Build})" : Version;
}

public static partial class UpdateReleases
{
    public const string TagPrefix = "windows-v";

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)*(-[0-9A-Za-z][0-9A-Za-z.]*)?$")]
    private static partial Regex VersionPattern();

    /// <summary>认得的版本号：数字和点，后面可以跟一段「-字母数字点」的预发布后缀。</summary>
    public static bool IsVersion(string text) => VersionPattern().IsMatch(text);

    /// <summary>「-」前面那一段（0.7.0-beta.1 → 0.7.0）：程序集版本只有这一段，解压出来的包按它核对。</summary>
    public static string CoreOf(string version)
    {
        var cut = version.IndexOf('-');
        return cut < 0 ? version : version[..cut];
    }

    /// <summary>
    /// version 比 current 新吗（mac Updater.isNewer）：按数字逐段比（0.1.10 比 0.1.9 新）；「-」后面是预发布的后缀——先比前面，一样时没后缀的
    /// （正式版）新，都有后缀再按数字比后缀。两边都不带后缀时整串按数字比。
    /// </summary>
    public static bool IsNewer(string version, string current)
    {
        var (core, suffix) = Split(version);
        var (currentCore, currentSuffix) = Split(current);
        if (suffix is null && currentSuffix is null)
        {
            return NaturalOrder.Instance.Compare(version, current) > 0;
        }

        var byCore = NaturalOrder.Instance.Compare(core, currentCore);
        if (byCore != 0)
        {
            return byCore > 0;
        }

        if (suffix is null)
        {
            return true;
        }

        return currentSuffix is not null && NaturalOrder.Instance.Compare(suffix, currentSuffix) > 0;

        static (string Core, string? Suffix) Split(string text)
        {
            var cut = text.IndexOf('-');
            return cut < 0 ? (text, null) : (text[..cut], text[(cut + 1)..]);
        }
    }

    [GeneratedRegex(@"^([0-9]+(?:\.[0-9]+)*)(?:\+(?:([0-9]{8}\.[0-9]{4})(?![0-9])(\.beta)?)?.*)?$")]
    private static partial Regex ProductVersionPattern();

    /// <summary>
    /// 正在跑的是哪一版：exe 的 ProductVersion（= InformationalVersion）。打包脚本写成「0.7.0+20261217.0630」，测试版后面再带「.beta」
    /// （build-release.ps1、build-beta.ps1）；0.6.0 及以前、自己编的是「+提交号」，当没有构建号。读不出、不像版本号时用 fallback（程序集版本的三段）。
    /// </summary>
    public static AppVersion Running(string? productVersion, string fallback)
    {
        var match = ProductVersionPattern().Match(productVersion?.Trim() ?? string.Empty);
        return match.Success
            ? new AppVersion(match.Groups[1].Value, match.Groups[2].Success ? match.Groups[2].Value : null, match.Groups[3].Success)
            : new AppVersion(fallback);
    }

    /// <summary>
    /// GitHub 的发布列表（JSON 数组）→ 版本号最大的那一版（mac release(from:prereleases:)）：草稿跳过，预发布除非 prereleases 也跳过，
    /// tag 不是 windows-v* 或者后面不像版本号的跳过。这台架构的 zip 和它旁边的 .sha256 按资产名找、地址过 allowed（白名单），找不到就是 null
    /// （照旧提示有新版本、点「更新」时去发布页）。不是数组时抛 InvalidOperationException，JSON 解不开抛 JsonException（调用方当「没查成」）。
    /// </summary>
    public static UpdateFound? Pick(string json, string architecture, bool prereleases, Func<string, bool> allowed)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("发布列表格式不对");
        }

        UpdateFound? best = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object || Flag(release, "draft"))
            {
                continue;
            }

            var prerelease = Flag(release, "prerelease");
            if (prerelease && !prereleases)
            {
                continue;
            }

            var tag = Text(release, "tag_name");
            if (tag is null || !tag.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var version = tag[TagPrefix.Length..];
            if (!IsVersion(version) || (best is not null && !IsNewer(version, best.Version)))
            {
                continue;
            }

            var (zip, hash, name) = AssetsFor(release, version, architecture, allowed);
            best = new UpdateFound(version, Text(release, "html_url"), zip, hash, name, null, prerelease, false);
        }

        return best;
    }

    /// <summary>
    /// 查一次（mac latest(earlyAccess:)）：manifest 读清单（读不到给 null，不抛），list 读发布列表的原文（限流、连不上就抛）。
    /// 关着：清单有就用它、不碰列表；没有才读列表（不收预发布），列表的错照抛。开着：两个都读，取新的；列表没成用清单，清单也没有才抛。
    /// </summary>
    public static async Task<UpdateFound?> LatestAsync(
        bool earlyAccess,
        Func<Task<UpdateOffer?>> manifest,
        Func<Task<string>> list,
        string architecture,
        Func<string, bool> allowed)
    {
        var offer = await manifest();
        if (!earlyAccess)
        {
            return offer is not null ? UpdateFound.From(offer) : Pick(await list(), architecture, prereleases: false, allowed);
        }

        UpdateFound? listed;
        try
        {
            listed = Pick(await list(), architecture, prereleases: true, allowed);
        }
        catch (Exception) when (offer is not null)
        {
            return UpdateFound.From(offer);
        }

        if (offer is null)
        {
            return listed;
        }

        return listed is not null && IsNewer(listed.Version, offer.Version) ? listed : UpdateFound.From(offer);
    }

    /// <summary>
    /// 两个站的清单一起问（PLAN-gitcode，mac firstManifest）：先回来、认得出、比正在跑的这一版新的那份为准，另一个取消；先回来的认不出就等另一个。
    /// 先回来的认得出、却不比这一版新（那个站还没传上新版）：另一个最多再等 grace，它的更新就用它的，不然用手上这份
    /// （0.6.0 真机：GitCode 镜像停在 0.4.0、总是它先回，GitHub 上的 0.5.0 四天没提示过；mac ponytail 写好的升级路径）。
    /// 给回那一份、是不是 mirror 给的。fetch 抛出来的当没读到。
    /// </summary>
    public static async Task<(UpdateOffer? Offer, bool FromMirror)> FirstManifestAsync(
        Func<CancellationToken, Task<UpdateOffer?>> primary,
        Func<CancellationToken, Task<UpdateOffer?>>? mirror,
        string current,
        TimeSpan grace)
    {
        using var cancel = new CancellationTokenSource();
        var fromPrimary = Ask(primary, cancel.Token);
        var asking = new List<Task<UpdateOffer?>> { fromPrimary };
        if (mirror is not null)
        {
            asking.Add(Ask(mirror, cancel.Token));
        }

        UpdateOffer? held = null;
        var heldFromMirror = false;
        while (asking.Count > 0)
        {
            var next = Task.WhenAny(asking);
            if (held is not null && await Task.WhenAny(next, Task.Delay(grace, cancel.Token)) != next)
            {
                break;
            }

            var done = await next;
            asking.Remove(done);
            if (await done is not { } offer)
            {
                continue;
            }

            if (IsNewer(offer.Version, current))
            {
                cancel.Cancel();
                return (offer, done != fromPrimary);
            }

            if (held is null || IsNewer(offer.Version, held.Version))
            {
                held = offer;
                heldFromMirror = done != fromPrimary;
            }
        }

        cancel.Cancel();
        return (held, held is not null && heldFromMirror);

        static async Task<UpdateOffer?> Ask(Func<CancellationToken, Task<UpdateOffer?>> fetch, CancellationToken token)
        {
            try
            {
                return await fetch(token);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// 按当下的抢先体验查（mac settledLatest）：查的这一阵开关拨了（设置页、同步、导入），这次的结果不算，按新口径再查，直到查前查后一样；
    /// 给回结果和查它时开没开。
    /// </summary>
    public static async Task<(UpdateFound? Found, bool EarlyAccess)> SettledAsync(
        Func<bool> earlyAccess, Func<bool, Task<UpdateFound?>> latest)
    {
        var early = earlyAccess();
        var found = await latest(early);
        while (earlyAccess() != early)
        {
            early = earlyAccess();
            found = await latest(early);
        }

        return (found, early);
    }

    /// <summary>算不算数（mac counts）：抢先体验关着时预发布当没有（提示、托盘、关于页、下载、退出时安装都按这个）。</summary>
    public static bool Counts(bool prerelease, bool earlyAccess) => !prerelease || earlyAccess;

    /// <summary>
    /// 退出时装不装后台下好的那一版（mac installsPrepared）：和眼下发现的是同一版、开着「退出时安装」、没跳过，是预发布的话抢先体验还得开着。
    /// </summary>
    public static bool InstallsPrepared(
        string? readyVersion, bool readyPrerelease, string? availableVersion, string? skipped, bool installOnQuit, bool earlyAccess)
        => readyVersion is not null && readyVersion == availableVersion && Counts(readyPrerelease, earlyAccess) &&
           installOnQuit && readyVersion != skipped;

    private static (string? Zip, string? Hash, string? Name) AssetsFor(
        JsonElement release, string version, string architecture, Func<string, bool> allowed)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return (null, null, null);
        }

        var wanted = UpdateManifest.AssetName(version, architecture);
        string? zip = null;
        string? hash = null;
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object || Text(asset, "name") is not { } name ||
                Text(asset, "browser_download_url") is not { } url || !allowed(url))
            {
                continue;
            }

            if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase))
            {
                zip = url;
            }
            else if (string.Equals(name, wanted + ".sha256", StringComparison.OrdinalIgnoreCase))
            {
                hash = url;
            }
        }

        return (zip, hash, zip is null ? null : wanted);
    }

    private static bool Flag(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
