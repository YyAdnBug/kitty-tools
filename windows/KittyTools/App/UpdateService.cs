// 检查更新：读 GitHub releases（只认 windows-v*、非草稿；预发布只在开着抢先体验时认），启动后一次、之后每天一次；
// 有新版只轻提示一次（每个版本一次），托盘「检查更新」变成「更新到 x.y.z」。
// PLAN-v11 F7（mac X11）：能「跳过这个版本」（托盘、主界面、启动器底栏不再挂着，更新的版本出来照常）；
// 开着「后台下好、退出时安装」时，发现新版本就在后台下好（AutoUpdater.PrepareInBackgroundAsync），退出时装上。
// 每日检查跑在线程池上，所以检查的后半段（改设置、通知、改托盘）一律回 UI 线程（第二版 §2 第 1 条）。
// PLAN-v18 L12（mac c006ea04，issue #12）：先读固定预发布 release 上的更新清单 windows-update.json（Core UpdateManifest，不走 API、
// 不占次数），读不到（还没传、网络问题、解不出来）再读 API 的发布列表；API 回 403 / 429 时说「GitHub 限流了」、指到发布页。
// GitCode 国内分发（PLAN-gitcode.md）：国内打不开 GitHub。GitHub 和 GitCode 的清单一起问，先回来、认得出的那份为准（FirstManifestAsync）；
// GitCode 那份要签名对得上 UpdateManifest.SigningKey 才认（Windows 包没有代码签名，不能凭 GitCode 说了算）。下载核清单里的 sha256，
// zip 没下成换另一个站（UpdateHttp.DownloadWithMirrorAsync）；「打开发布页」跟着上一次先回来的那个站。
// 先回来的那个站记在数据目录的 update-site 里（同 mac Prefs.updateSite：跟着这台电脑的网络，不进设置、不导出不同步；没有 = GitHub）：
// 启动 8 秒「上次意外退出了」出来时第一次检查还没跑，也知道这台多半打不开 GitHub（CrashLog 换成「拷贝崩溃信息」，mac 5e563b04 U5）。
// 抢先体验（PLAN-v35 D5，mac e772f475 产品体检 P1，设置 › 关于，默认关）：开着时清单之外总再读一次发布列表、连 windows-v* 的预发布一起挑
// 版本号最大的，和清单那份取新的（Core UpdateReleases，配单测）；关着时和以前逐字一样。查的途中拨了开关按新口径重查（SettledAsync）；
// 关着时预发布不算数（OfferedVersion、后台下载、退出时安装都按 Counts）；拨掉的那一刻（ShellRuntime 存设置后 → EarlyAccessChanged，
// 设置页、同步、导入改的都走那里）扔掉手上发现的、下好的预发布，再查一次。版本号认「-」后缀（正在跑的这一版读 exe 的 ProductVersion）。
// 调试开关：KITTY_UPDATE_FEED 指向一个本地 JSON 文件或 URL，用它代替 GitHub 的发布列表；KITTY_UPDATE_MANIFEST 同样代替清单
// （设了 KITTY_UPDATE_FEED 而没设它时不读清单，测试不碰真地址）。
// 这个开关、以及 http:// / file:// / 本地路径只在 Debug 或 --update-test 下认（REVIEW R1）；
// 正常 Release 只认 GitHub 的 https 地址（白名单在 Core 的 UpdateTrust，配单测）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class UpdateService
{
    private const string DefaultFeed = UpdateTrust.FeedUrl + "?per_page=20";

    private static Timer? _timer;
    private static bool _started;
    private static Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;

    public static string? AvailableVersion { get; private set; }

    /// <summary>托盘、主界面、启动器底栏挂不挂「更新到 x」：有新版本、而且没被「跳过这个版本」跳过（关于页照样写有新版本）。</summary>
    public static string? OfferedVersion
        => AvailableVersion is { } version && version != SettingsService.Current.UpdateSkippedVersion &&
           UpdateReleases.Counts(AvailablePrerelease, SettingsService.Current.UpdateEarlyAccess)
            ? version
            : null;

    /// <summary>这一版改了什么（清单里的摘要，PLAN-v45 R243）：关于页、「有新版本」提示露一句；发布列表那条路、老清单没有。</summary>
    public static string? AvailableNotes { get; private set; }

    /// <summary>发现的那一版是 GitHub 上的预发布（抢先体验，PLAN-v35 D5）：抢先体验关着时它不算数。</summary>
    public static bool AvailablePrerelease { get; private set; }

    /// <summary>跳过现在这个新版本（关于页、「有新版本」提示上的按钮）。</summary>
    public static void SkipAvailable()
    {
        if (AvailableVersion is not { } version)
        {
            return;
        }

        SettingsService.Current.UpdateSkippedVersion = version;
        SettingsService.Save();
        // 后台已经下好的这一版也不留了：退出时不会装它，留着只占地方、关于页还会写「已下好」。
        AutoUpdater.DiscardReady(version);
        Log.Info($"update.skip version={version}");
        Notify();
    }

    /// <summary>关于页「已跳过新版本 x」后面的「取消跳过」（mac Updater.unskip）：托盘、主界面、启动器底栏重新挂「更新到 x」，开着「退出时安装」的接着在后台下。</summary>
    public static void UnskipAvailable()
    {
        SettingsService.Current.UpdateSkippedVersion = null;
        SettingsService.Save();
        Log.Info("update.unskip");
        _ = AutoUpdater.PrepareInBackgroundAsync();
        Notify();
    }

    public static string? AvailableUrl { get; private set; }

    /// <summary>对应架构的 zip 和它的 .sha256（App 内自动更新用，第二版 §5）。</summary>
    public static string? AvailableZipUrl { get; private set; }

    public static string? AvailableHashUrl { get; private set; }

    /// <summary>zip 的资产名（按它去 .sha256 里找哈希）。</summary>
    public static string? AvailableAssetName { get; private set; }

    /// <summary>清单里写的 zip 的 sha256（PLAN-gitcode：有它就只核它）；API 那条路没有。</summary>
    public static string? AvailableSha256 { get; private set; }

    /// <summary>上一次清单先回来的站：0 还没读过 update-site，1 GitHub，2 GitCode（线程池、UI 线程都读写，整数一次写完）。</summary>
    private static int _site;

    /// <summary>
    /// 上一次清单是 GitCode 那份先回来的（「打开发布页」去 GitCode、闪退后给「拷贝崩溃信息」）。只在读到清单时记（同 mac Site.remember），
    /// 清单都没读到、走了发布列表的不改。
    /// </summary>
    internal static bool FromGitCode
    {
        get
        {
            if (Volatile.Read(ref _site) == 0)
            {
                var gitCode = false;
                try
                {
                    gitCode = File.Exists(SiteFile) && File.ReadAllText(SiteFile).Trim() == "gitcode";
                }
                catch (Exception ex)
                {
                    Log.Warn($"update.site-unreadable {ex.GetType().Name}");
                }

                Volatile.Write(ref _site, gitCode ? 2 : 1);
            }

            return Volatile.Read(ref _site) == 2;
        }
    }

    private static string SiteFile => Path.Combine(Paths.DataDirectory, "update-site");

    private static void RememberSite(bool gitCode)
    {
        if (gitCode == FromGitCode)
        {
            return;
        }

        Volatile.Write(ref _site, gitCode ? 2 : 1);
        try
        {
            File.WriteAllText(SiteFile, gitCode ? "gitcode" : "github");
        }
        catch (Exception ex)
        {
            Log.Warn($"update.site-unsaved {ex.GetType().Name}");
        }
    }

    public static event Action? Changed;

    /// <summary>本地假发布列表（KITTY_UPDATE_FEED）：验证每日检查会走线程池那条路。</summary>
    public static bool UsingLocalFeed { get; private set; }

    /// <summary>上一次检查没成（网络不通、发布列表读不出来）：设置 › 关于 把结果写在页上，不另弹提示（同 mac）。</summary>
    public static bool LastCheckFailed { get; private set; }

    /// <summary>上一次没成是因为 GitHub 限流（403 / 429）。</summary>
    public static bool LastCheckRateLimited { get; private set; }

    /// <summary>这台电脑的架构在资产名里的写法。</summary>
    private static string Architecture => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture switch
    {
        System.Runtime.InteropServices.Architecture.Arm64 => "arm64",
        _ => "x64",
    };

    public static void Initialize(Microsoft.UI.Dispatching.DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public static void StartDaily()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _timer = new Timer(_ => _ = CheckAsync(userInitiated: false), null,
            TimeSpan.FromSeconds(12), TimeSpan.FromDays(1));
    }

    public static void Configure(bool enabled)
    {
        if (enabled)
        {
            StartDaily();
            return;
        }

        _timer?.Dispose();
        _timer = null;
        _started = false;
    }

    public static async Task CheckAsync(bool userInitiated)
    {
        try
        {
            var feed = Environment.GetEnvironmentVariable("KITTY_UPDATE_FEED");
            if (!string.IsNullOrWhiteSpace(feed) && !UpdateHttp.TestMode)
            {
                // Release 正常启动：测试用的发布列表不认（R1 的验收：日志里写一行就够）。
                Log.Warn("update.feed-ignored 忽略测试用的发布列表（只在 Debug 或 --update-test 下生效）");
                feed = null;
            }

            UsingLocalFeed = !string.IsNullOrWhiteSpace(feed);
            var current = CurrentVersion();
            var manifestUrl = UpdateHttp.TestMode && Environment.GetEnvironmentVariable("KITTY_UPDATE_MANIFEST") is { Length: > 0 } testManifest
                ? testManifest
                : UsingLocalFeed ? null : UpdateManifest.Url;
            var list = string.IsNullOrWhiteSpace(feed) ? DefaultFeed : feed;
            var (found, early) = await UpdateReleases.SettledAsync(
                () => SettingsService.Current.UpdateEarlyAccess,
                earlyAccess => UpdateReleases.LatestAsync(
                    earlyAccess,
                    () => manifestUrl == UpdateManifest.Url
                        ? FirstManifestAsync()
                        : manifestUrl is null
                            ? Task.FromResult<UpdateOffer?>(null)
                            : ReadManifestAsync(manifestUrl, signed: false, CancellationToken.None),
                    () => UpdateHttp.GetFeedAsync(list),
                    Architecture,
                    AllowedAsset));
            var newer = found is not null && UpdateReleases.IsNewer(found.Version, current);
            Log.Info($"update.check newer={newer} version={found?.Version ?? "none"} source={(found?.FromManifest == true ? "manifest" : "api")} " +
                     $"early={early} prerelease={found?.Prerelease == true} localFeed={UsingLocalFeed} gitcode={FromGitCode}");
            LastCheckFailed = false;
            LastCheckRateLimited = false;
            ApplyResult(newer, found, current, userInitiated);
        }
        catch (Exception ex)
        {
            LastCheckFailed = true;
            LastCheckRateLimited = ex is UpdateHttp.UpdateRateLimitedException;
            Log.Warn($"update.check-failed {ex.GetType().Name}");
            if (userInitiated && LastCheckRateLimited)
            {
                NotifyUser(T("检查更新失败"), T(UpdateManifest.RateLimitedText), NoticeTone.Error,
                    new NoticeAction(T("打开发布页"), OpenReleasesPage));
            }
            else if (userInitiated)
            {
                NotifyUser(T("检查更新失败"), T("网络不通或 GitHub 暂时打不开"), NoticeTone.Error);
            }
        }
    }

    /// <summary>
    /// GitHub 和 GitCode 的清单一起问，先回来、认得出的那份为准，另一个取消；先回来的认不出就等另一个（PLAN-gitcode）。
    /// 先回来的不比这一版新时另一个再等 5 秒，它的新就用它的（Core UpdateReleases.FirstManifestAsync：GitCode 镜像没传上新版时不挡住 GitHub 的）。
    /// SigningKey 还没填时只问 GitHub。
    /// </summary>
    private static async Task<UpdateOffer?> FirstManifestAsync()
    {
        var (offer, fromGitCode) = await UpdateReleases.FirstManifestAsync(
            token => ReadManifestAsync(UpdateManifest.Url, signed: false, token),
            UpdateManifest.SigningKey.Length > 0 ? token => ReadManifestAsync(UpdateManifest.GitCodeUrl, signed: true, token) : null,
            CurrentVersion(),
            TimeSpan.FromSeconds(5));
        if (offer is not null)
        {
            RememberSite(fromGitCode);
        }

        return offer;
    }

    /// <summary>
    /// 读更新清单：读不到、解不出来、这个架构没有都是 null（退回 API）。signed：要带对得上 SigningKey 的签名（GitCode 那份），
    /// 签名按下载下来的原始字节验。
    /// </summary>
    private static async Task<UpdateOffer?> ReadManifestAsync(string url, bool signed, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await UpdateHttp.GetBytesAsync(url, cancellationToken);
            if (signed)
            {
                var signature = await UpdateHttp.GetTextAsync(url + UpdateManifest.SignatureSuffix, cancellationToken);
                if (!UpdateManifest.VerifySignature(bytes, signature))
                {
                    Log.Warn("update.manifest-bad-signature");
                    return null;
                }
            }

            var json = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            var offer = UpdateManifest.Parse(json, Architecture, address => UpdateHttp.TestMode || UpdateTrust.IsAllowedDownloadUrl(address),
                english: Core.L10n.IsEnglish);
            if (offer is null)
            {
                Log.Warn("update.manifest-unreadable");
            }

            return offer;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 另一个站先给了答案、这边被取消了：不是没读到（以前记成 manifest-missing TaskCanceledException，真机日志里天天一条）
            return null;
        }
        catch (Exception ex)
        {
            Log.Info($"update.manifest-missing {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>Kitty Tools 的发布页（限流时去那里下载）：上一次清单从 GitCode 先回来就去 GitCode 的（记在 update-site，跨重启）。</summary>
    public static void OpenReleasesPage()
    {
        try
        {
            var page = FromGitCode ? UpdateManifest.GitCodeReleasesPage : UpdateManifest.ReleasesPage;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn($"update.open-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 检查出来的结果只在 UI 线程落地：改设置、轻提示、托盘菜单文本都要 UI 线程；
    /// 这一步以前留在线程池上，第一次真的发现新版本时全部热键会失效（第二版 §2 第 1 条）。
    /// </summary>
    private static void ApplyResult(bool newer, UpdateFound? found, string current, bool userInitiated)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.HasThreadAccess)
        {
            dispatcher.TryEnqueue(() => ApplyResult(newer, found, current, userInitiated));
            return;
        }

        // 查完落地这一刻抢先体验又关了（SettledAsync 之后、回到 UI 线程之前拨的）：预发布当没有
        if (found is { Prerelease: true } && !SettingsService.Current.UpdateEarlyAccess)
        {
            newer = false;
        }

        var bestVersion = found?.Version;
        AvailableVersion = newer ? bestVersion : null;
        AvailableUrl = newer ? found!.Page : null;
        AvailableZipUrl = newer ? found!.ZipUrl : null;
        AvailableHashUrl = newer ? found!.HashUrl : null;
        AvailableAssetName = newer ? found!.AssetName : null;
        AvailableSha256 = newer ? found!.Sha256 : null;
        AvailablePrerelease = newer && found!.Prerelease;
        AvailableNotes = newer ? found!.Notes : null;
        Notify();
        var skipped = newer && bestVersion == SettingsService.Current.UpdateSkippedVersion;
        // 定时检查每个版本只提示一次、跳过的不提；自己点「检查更新」每次都说（mac check(.menu) 同一个 availableDetail、同一组按钮）
        if (newer && bestVersion is not null &&
            (userInitiated || (!skipped && SettingsService.Current.NotifiedUpdateVersion != bestVersion)))
        {
            SettingsService.Current.NotifiedUpdateVersion = bestVersion;
            SettingsService.Save();
            // 摘要在前（PLAN-v45 R243，mac availableDetail）：先说改了什么，再接着那句；跳过了的只说怎么取消跳过、不带摘要（摘要不能把「怎么办」挤掉）
            var detail = skipped
                ? T("已跳过这个版本，到 设置 › 关于 里能取消跳过")
                : UpdateNotes.Detail(AvailableNotes,
                    AvailablePrerelease ? T("Kitty Tools {0} 已发布（抢先体验）", bestVersion) : T("Kitty Tools {0} 已发布", bestVersion));
            var update = new NoticeAction(T("更新"), () => _ = AutoUpdater.StartAsync());
            NotifyUser(T("有新版本"), detail, NoticeTone.Normal,
                skipped ? new[] { update } : new[] { update, new NoticeAction(T("跳过这个版本"), SkipAvailable) });
        }
        else if (userInitiated && !newer)
        {
            NotifyUser(T("已是最新版本"), current, NoticeTone.Normal);
        }

        // 后台下好、退出时装（PLAN-v11 F7）：跳过的不下；设置关着、装在没有写权限的目录时 AutoUpdater 自己不做。
        if (newer && !skipped)
        {
            _ = AutoUpdater.PrepareInBackgroundAsync();
        }

        // 手测自动更新用：KITTY_UPDATE_APPLY=1 时直接走下载 / 校验 / 替换（假发布列表配本地 zip）。
        // 和测试用的发布列表一样，只在 Debug 或 --update-test 下认（R1）。
        if (newer && UpdateHttp.TestMode && Environment.GetEnvironmentVariable("KITTY_UPDATE_APPLY") == "1")
        {
            _ = AutoUpdater.StartAsync();
        }
    }

    /// <summary>发布列表里的下载地址过不过白名单（R1：正常 Release 宁可不自动更新，也不去别处拿 zip；测试源下放行）。</summary>
    private static bool AllowedAsset(string url)
    {
        if (UpdateHttp.TestMode || UpdateTrust.IsAllowedDownloadUrl(url))
        {
            return true;
        }

        Log.Warn("update.untrusted-asset");
        return false;
    }

    /// <summary>
    /// 正在跑的这一版（PLAN-v35）：exe 的 ProductVersion 去掉「+提交号」，预发布带着「-beta.1」；读不出来用程序集版本的三段。
    /// </summary>
    internal static string CurrentVersion()
    {
        var fallback = typeof(UpdateService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        try
        {
            return Environment.ProcessPath is { } path
                ? UpdateReleases.Running(System.Diagnostics.FileVersionInfo.GetVersionInfo(path).ProductVersion, fallback)
                : fallback;
        }
        catch (Exception ex)
        {
            Log.Warn($"update.version-unreadable {ex.GetType().Name}");
            return fallback;
        }
    }

    /// <summary>
    /// 抢先体验拨了（ShellRuntime 存设置后看到它变了才调：设置页、同步、导入改的都走这里；mac Updater.defaultsChanged）：
    /// 关掉时手上的预发布当没有——发现的那一版收起（托盘、主界面、关于页跟着变）、后台下好 / 正在下的扔掉（退出时不装）；
    /// 开着「自动检查更新」时按新口径再查一次（没开的等用户自己点「检查更新」）。正在装的不管（用户自己点的）。
    /// </summary>
    public static void EarlyAccessChanged(bool on)
    {
        if (!on)
        {
            AutoUpdater.DropPrerelease();
            if (AvailablePrerelease)
            {
                Log.Info($"update.prerelease-dropped version={AvailableVersion}");
                AvailableVersion = AvailableUrl = AvailableZipUrl = AvailableHashUrl = AvailableAssetName = AvailableSha256 = null;
                AvailablePrerelease = false;
                Notify();
            }
        }

        if (SettingsService.Current.AutoCheckUpdates)
        {
            _ = CheckAsync(userInitiated: false);
        }
    }

    public static void OpenAvailable()
    {
        if (AvailableUrl is null)
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AvailableUrl)
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"update.open-failed {ex.GetType().Name}");
        }
    }

    private static void NotifyUser(string title, string detail, NoticeTone tone, params NoticeAction[] actions)
    {
        if (_dispatcher is null || _dispatcher.HasThreadAccess)
        {
            NoticeHost.Show(title, detail, tone, actions);
        }
        else
        {
            _dispatcher.TryEnqueue(() => NoticeHost.Show(title, detail, tone, actions));
        }
    }

    /// <summary>下载开始 / 结束时 AutoUpdater 调：开着的关于页跟着换成进度 + 「取消」或回到「有新版本」。</summary>
    internal static void NotifyChanged() => Notify();

    private static void Notify()
    {
        if (_dispatcher is null)
        {
            Changed?.Invoke();
            return;
        }

        _dispatcher.TryEnqueue(() => Changed?.Invoke());
    }
}
