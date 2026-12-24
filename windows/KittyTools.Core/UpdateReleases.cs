// 挑哪一版、新不新、算不算数（PLAN-v58 测试版频道，照 mac 4c62bfb9 的 App/Updater.swift：isNewer、latest(earlyAccess:)、firstManifest、
// settledLatest、counts、installsPrepared、interval；纯函数配单测 UpdateEarlyAccessTests、RealDeviceLogTests，期望值照抄）。
// - 新旧：先按数字逐段比版本号，一样时比构建号——打包脚本写进 exe 的 UTC 时刻「年月日.时分」，只增不减。测试版一天几版、版本号不动，
//   靠它分先后；同号的正式版比它的测试版晚打包，所以也比它新：测试版用户自动回到正式版，没有「转正」这一步。
// - 测试版只在一个固定标签的预发布 release（windows-beta）上，里面一份测试版的清单 + 最新的包，每发一版整个覆盖（build-beta.ps1）。
// - 抢先体验关着：读到正式版的清单就用它，读不到才读 API 的发布列表；不问测试版的清单。列表里的草稿、预发布一律跳过。
// - 开着：两份清单一起问，取新的（一样新取正式版）；正式版那头一个都没问到、有测试版时用测试版，不报错。
// ponytail: GitCode 镜像上没有测试版（同 mac），国内打不开 GitHub 的人开着也只收到正式版；要给他们就在 GitCode 另挂一份签过名的测试版清单、这里一起问。
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

/// <summary>查到的那一版：清单那份（FromManifest，带 sha256）或者发布列表里挑出来的（没有构建号、没有摘要）。Prerelease：测试版。</summary>
public sealed record UpdateFound(
    string Version, string? Page, string? ZipUrl, string? HashUrl, string? AssetName, string? Sha256, bool Prerelease, bool FromManifest,
    string? Notes = null, string? Build = null)
{
    public static UpdateFound From(UpdateOffer offer)
        => new(offer.Version, offer.Page, offer.ZipUrl, offer.HashUrl, offer.AssetName, offer.Sha256, offer.Beta, true, offer.Notes, offer.Build);

    /// <summary>界面上怎么写、跳过 / 提示过 / 下好了按什么记（mac Release.name）：正式版就是版本号，测试版带上构建号。</summary>
    public string Name => new AppVersion(Version, Build, Prerelease).Name;

    /// <summary>下载、核对要用的；没有这台架构的 zip（发布列表里没挑到）时是 null，去发布页。</summary>
    public UpdatePlan? Plan => ZipUrl is null || AssetName is null ? null : new UpdatePlan(Version, ZipUrl, HashUrl, AssetName, Sha256, Build);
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

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)*\z")]
    private static partial Regex VersionPattern();

    /// <summary>定时检查隔多久（mac interval）：正式版一天一次；开着抢先体验 4 小时一次（测试版一天可能好几版，清单是静态文件、不限流）。</summary>
    public static TimeSpan Interval(bool earlyAccess) => TimeSpan.FromSeconds(earlyAccess ? 14_400 : 86_400);

    /// <summary>
    /// 新不新（mac Updater.isNewer）：版本号按数字逐段比（0.1.10 比 0.1.9 新）；一样时比构建号。哪边没有构建号（0.6.0 及以前的清单、
    /// API 那条路、自己编的）就当一样。
    /// </summary>
    public static bool IsNewer(string version, string? build, string current, string? currentBuild)
    {
        var order = NaturalOrder.Instance.Compare(version, current);
        return order != 0
            ? order > 0
            : build is not null && currentBuild is not null && NaturalOrder.Instance.Compare(build, currentBuild) > 0;
    }

    public static bool IsNewer(UpdateFound found, UpdateFound other) => IsNewer(found.Version, found.Build, other.Version, other.Build);

    public static bool IsNewer(UpdateFound found, AppVersion running) => IsNewer(found.Version, found.Build, running.Version, running.Build);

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
    /// GitHub 的发布列表（JSON 数组）→ 版本号最大的那一版（mac release(from:)）：草稿、预发布跳过（测试版只从它的清单读），
    /// tag 不是 windows-v* 或者后面不像版本号的跳过。这台架构的 zip 和它旁边的 .sha256 按资产名找、地址过 allowed（白名单），找不到就是 null
    /// （照旧提示有新版本、点「更新」时去发布页）。不是数组时抛 InvalidOperationException，JSON 解不开抛 JsonException（调用方当「没查成」）。
    /// </summary>
    public static UpdateFound? Pick(string json, string architecture, Func<string, bool> allowed)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("发布列表格式不对");
        }

        UpdateFound? best = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object || Flag(release, "draft") || Flag(release, "prerelease"))
            {
                continue;
            }

            var tag = Text(release, "tag_name");
            if (tag is null || !tag.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var version = tag[TagPrefix.Length..];
            if (!VersionPattern().IsMatch(version) || (best is not null && !IsNewer(version, null, best.Version, null)))
            {
                continue;
            }

            var (zip, hash, name) = AssetsFor(release, version, architecture, allowed);
            best = new UpdateFound(version, Text(release, "html_url"), zip, hash, name, null, false, false);
        }

        return best;
    }

    /// <summary>
    /// 查一次（mac latest(earlyAccess:)）：manifest、beta 读两份清单（读不到给 null，不抛），list 读发布列表的原文（限流、连不上就抛）。
    /// 关着：不问 beta；正式版的清单有就用它，没有才读列表，列表的错照抛。开着：两份一起问、取新的（一样新取正式版）；正式版那头
    /// 清单没读到、列表也没成时，有测试版就用它，没有才抛。
    /// </summary>
    public static async Task<UpdateFound?> LatestAsync(
        bool earlyAccess,
        Func<Task<UpdateOffer?>> manifest,
        Func<Task<UpdateOffer?>> beta,
        Func<Task<string>> list,
        string architecture,
        Func<string, bool> allowed)
    {
        var asking = earlyAccess ? beta() : null;
        var stable = await manifest() is { } offer ? UpdateFound.From(offer) : null;
        var early = asking is not null && await asking is { } test ? UpdateFound.From(test) : null;
        if (stable is null)
        {
            try
            {
                stable = Pick(await list(), architecture, allowed);
            }
            catch (Exception) when (early is not null)
            {
                // 正式版那头一个都没问到、有测试版：就用它，不算没查成（同 mac）
            }
        }

        return early is not null && (stable is null || IsNewer(early, stable)) ? early : stable;
    }

    /// <summary>
    /// 两个站的清单一起问（PLAN-gitcode，mac firstManifest d1c4865f）：头一份认得出的到了，再等另一个站至多 grace，两份都到取新的
    /// （一样新用先到的那份）；另一个没在 grace 里回（国内 GitHub 卡着）就用头一份、取消它。先回来的认不出就等另一个、不限 grace，
    /// 都不行是 null。为什么总是等：GitCode 那份比 GitHub 晚传（0.6.0 真机：镜像停在 0.4.0、总是它先回，GitHub 上的 0.5.0 四天没提示过；
    /// 也包住「先回来的比这一版新、却不是最新的」）。给回那一份、是不是 mirror 给的。fetch 抛出来的当没读到。
    /// </summary>
    public static async Task<(UpdateOffer? Offer, bool FromMirror)> FirstManifestAsync(
        Func<CancellationToken, Task<UpdateOffer?>> primary,
        Func<CancellationToken, Task<UpdateOffer?>>? mirror,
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
            if (await done is { } offer && (held is null || IsNewer(offer.Version, offer.Build, held.Version, held.Build)))
            {
                held = offer;
                heldFromMirror = done != fromPrimary;
            }
        }

        cancel.Cancel();
        return (held, heldFromMirror);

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

    /// <summary>算不算数（mac counts）：抢先体验关着时测试版当没有（提示、托盘、关于页、下载、退出时安装都按这个）。</summary>
    public static bool Counts(bool prerelease, bool earlyAccess) => !prerelease || earlyAccess;

    /// <summary>
    /// 退出时装不装后台下好的那一版（mac installsPrepared）：和眼下发现的是同一版（按 Name：同号的测试版靠构建号分）、开着「退出时安装」、
    /// 没跳过，是测试版的话抢先体验还得开着。
    /// </summary>
    public static bool InstallsPrepared(UpdateFound? ready, string? available, string? skipped, bool installOnQuit, bool earlyAccess)
        => ready is not null && ready.Name == available && Counts(ready.Prerelease, earlyAccess) && installOnQuit && ready.Name != skipped;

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
