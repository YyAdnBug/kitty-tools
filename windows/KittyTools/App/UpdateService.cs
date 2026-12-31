// 检查更新：启动 10 秒后看一次、之后每半小时醒一次看到没到点（正式版一天一次，开着抢先体验 4 小时一次；没查成的半小时后再试，睡醒了马上看，
// PLAN-v58，mac Updater.start）；有新版只轻提示一次（每个版本一次），托盘「检查更新」变成「更新到 x.y.z」。
// PLAN-v11 F7（mac X11）：能「跳过这个版本」（托盘、主界面、启动器底栏不再挂着，更新的版本出来照常）；
// 开着「后台下好、退出时安装」时，发现新版本就在后台下好（AutoUpdater.PrepareInBackgroundAsync），退出时装上。
// 检查从头到尾只在 UI 线程上起、落（定时器在线程池上，先切回来）：改设置、提示、托盘都要 UI 线程，留在线程池上全部热键会失效（第二版 §2
// 第 1 条）；联网、解清单、验签在线程池上跑。检查到哪一步全 App 一份（State，mac Updater.state）：关于页照它画，托盘、定时、页上查的都算；
// 一次只查一回，查着的时候托盘又点了「检查更新…」就等这一次的结果。
// PLAN-v18 L12（mac c006ea04，issue #12）：先读固定预发布 release 上的更新清单 windows-update.json（Core UpdateManifest，不走 API、
// 不占次数），读不到（还没传、网络问题、解不出来）再读 API 的发布列表；API 回 403 / 429 时说「GitHub 限流了」、指到发布页。
// GitCode 国内分发（PLAN-gitcode.md）：国内打不开 GitHub。GitHub 和 GitCode 的清单一起问，头一份到了再等另一份至多 2 秒、取新的（FirstManifestAsync）；
// GitCode 那份要签名对得上 UpdateManifest.SigningKey 才认（Windows 包没有代码签名，不能凭 GitCode 说了算）。下载核清单里的 sha256，
// zip 没下成换另一个站（UpdateHttp.DownloadWithMirrorAsync）；「打开发布页」跟着上一次先回来的那个站。
// 先回来的那个站记在数据目录的 update-site 里（同 mac Prefs.updateSite：跟着这台电脑的网络，不进设置、不导出不同步；没有 = GitHub）：
// 启动 8 秒「上次意外退出了」出来时第一次检查还没跑，也知道这台多半打不开 GitHub（CrashLog 换成「拷贝崩溃信息」，mac 5e563b04 U5）。
// 抢先体验 = 测试版频道（设置 › 关于，默认关；PLAN-v58，mac 4c62bfb9，原来是 PLAN-v35 D5 那种「-beta.1」的预发布）：测试版只在固定标签
// windows-beta 的 release 上，一份测试版的清单 + 最新的包，每发一版整个覆盖。开着时两份清单一起问、取新的，关着时不问它；新旧按「版本号，
// 一样再比构建号」（Core UpdateReleases，配单测）；界面上写成「版本号 (构建号)」，跳过、提示过、下好了也按它记（UpdateFound.Name）。
// 查的途中拨了开关按新口径重查（SettledAsync）；关着时测试版不算数（OfferedVersion、后台下载、退出时安装都按 Counts）；拨掉的那一刻
// （ShellRuntime 存设置后 → EarlyAccessChanged，设置页、同步、导入改的都走那里）扔掉手上发现的、下好的测试版，再查一次；已经装上的不降级，
// 等同号或更新的正式版出来自然回去。
// 调试开关：KITTY_UPDATE_FEED 指向一个本地 JSON 文件或 URL，用它代替 GitHub 的发布列表；KITTY_UPDATE_MANIFEST、KITTY_UPDATE_BETA 同样代替
// 正式版、测试版的清单（设了 KITTY_UPDATE_FEED 而没设它们时不读清单，测试不碰真地址；清单里的包地址测试时能写 file://）。
// 这个开关、以及 http:// / file:// / 本地路径只在 Debug 或 --update-test 下认（REVIEW R1）；
// 正常 Release 只认 GitHub 的 https 地址（白名单在 Core 的 UpdateTrust，配单测）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class UpdateService
{
    private const string DefaultFeed = UpdateTrust.FeedUrl + "?per_page=20";

    private static readonly TimeSpan FirstLook = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(30);

    private static Timer? _timer;

    /// <summary>上一次查成的时刻（Environment.TickCount64，谁点的都算）；0 = 这次打开还没查成过。</summary>
    private static long _checkedAt;

    private static Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;

    /// <summary>发现的新版本（只在 UI 线程上换，ApplyResult）；没有是 null。</summary>
    public static UpdateFound? Available { get; private set; }

    /// <summary>发现的新版本怎么写：正式版是版本号，测试版带构建号（跳过、提示过也按它记）。</summary>
    public static string? AvailableVersion => Available?.Name;

    /// <summary>
    /// 托盘、主界面、启动器底栏挂不挂「更新到 x」：有新版本、而且没被「跳过这个版本」跳过（关于页照样写有新版本）；
    /// 已经装好、只差重新打开时也没有（mac available(_:after: .installed)），后台下载跟着它，也不会把装好的那一版再下一遍。
    /// </summary>
    public static string? OfferedVersion
        => AutoUpdater.Installed is null && Available is { } found && found.Name != SettingsService.Current.UpdateSkippedVersion &&
           UpdateReleases.Counts(found.Prerelease, SettingsService.Current.UpdateEarlyAccess)
            ? found.Name
            : null;

    /// <summary>这一版改了什么（清单里的摘要，PLAN-v45 R243）：关于页、「有新版本」提示露一句；发布列表那条路、老清单没有。</summary>
    public static string? AvailableNotes => Available?.Notes;

    /// <summary>跳过现在这个新版本（关于页、「有新版本」提示上的按钮）。</summary>
    public static void SkipAvailable()
    {
        if (AvailableVersion is not { } version)
        {
            return;
        }

        SettingsService.Current.UpdateSkippedVersion = version;
        SettingsService.Save();
        Log.Info($"update.skip version={version}");
        // 后台正下着的、下好的这一版都不要了：退出时不会装它，留着只占地方、关于页还会写「已下好」；屏上那条「有新版本」也收起
        AutoUpdater.StopPreparing();
        NoticeHost.HideIfShowing(T("有新版本 {0}", version));
        NotifyChanged();
    }

    /// <summary>关于页「已跳过新版本 x」后面的「取消跳过」（mac Updater.unskip）：托盘、主界面、启动器底栏重新挂「更新到 x」，开着「退出时安装」的接着在后台下。</summary>
    public static void UnskipAvailable()
    {
        SettingsService.Current.UpdateSkippedVersion = null;
        SettingsService.Save();
        Log.Info("update.unskip");
        _ = AutoUpdater.PrepareInBackgroundAsync();
        NotifyChanged();
    }

    /// <summary>上一次用上的清单所在的站：0 还没读过 update-site，1 GitHub，2 GitCode（线程池、UI 线程都读写，整数一次写完）。</summary>
    private static int _site;

    /// <summary>
    /// 上一次用上的清单是 GitCode 那份（一样新时是先回来的那个站；「打开发布页」去 GitCode、闪退后给「拷贝崩溃信息」）。只在读到正式版的清单时记
    /// （同 mac Site.remember），清单都没读到、走了发布列表的不改；测试版的清单只在 GitHub，不算。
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

    /// <summary>检查更新到哪一步（mac Updater.State 里没有新版本的那几种；有新版本看 Available，正在装看 AutoUpdater.IsBusy）。</summary>
    public enum CheckState
    {
        Idle,
        Checking,
        UpToDate,
        Failed,
    }

    /// <summary>检查更新到哪一步：全 App 一份，关于页照它画；变了发 Changed。</summary>
    public static CheckState State { get; private set; }

    /// <summary>State 是 Failed 时为什么（Core UpdateFailure.CheckReason）。</summary>
    public static string? LastCheckError { get; private set; }

    /// <summary>正查着的时候托盘 / 启动器又点了「检查更新…」：这一次的结果用提示说（mac menuWaiting）。</summary>
    private static bool _menuWaiting;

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

    /// <summary>自动检查更新开着就定时看，关着停掉。</summary>
    public static void Configure(bool enabled)
    {
        _timer?.Dispose();
        _timer = enabled ? new Timer(_ => CheckIfDue(), null, FirstLook, LookEvery) : null;
    }

    /// <summary>睡醒了（ShellRuntime）：计时器不算睡着的时间，10 秒后就看到没到点（刚醒网络多半还没连上）。</summary>
    public static void Resumed() => _timer?.Change(FirstLook, LookEvery);

    /// <summary>离上一次查成够久了才查；间隔现读，拨了抢先体验马上按新的算。</summary>
    private static void CheckIfDue()
    {
        var last = Volatile.Read(ref _checkedAt);
        if (last == 0 ||
            Environment.TickCount64 - last >= UpdateReleases.Interval(SettingsService.Current.UpdateEarlyAccess).TotalMilliseconds)
        {
            _dispatcher?.TryEnqueue(() => _ = CheckAsync(userInitiated: false));
        }
    }

    /// <summary>
    /// 查一次（只在 UI 线程上调）。userInitiated：托盘、启动器里点的，结果都用提示说；fromPage：关于页点的，结果写在页上、不弹提示
    /// （mac Trigger.page）；都不是 = 定时的，只在发现新版本时提示、每个版本一次。正在装的不查（托盘点的把进度再亮一次）；
    /// 已经有一次在路上的不另起。
    /// </summary>
    public static async Task CheckAsync(bool userInitiated, bool fromPage = false)
    {
        if (AutoUpdater.IsBusy)
        {
            if (userInitiated)
            {
                await AutoUpdater.StartAsync();
            }

            return;
        }

        // 已经装好、只差重新打开：不再查，点了菜单的说一声（mac check .installed）
        if (AutoUpdater.Installed is not null)
        {
            if (userInitiated)
            {
                AutoUpdater.ShowInstalled();
            }

            return;
        }

        if (State == CheckState.Checking)
        {
            _menuWaiting |= userInitiated;
            return;
        }

        var previous = State;
        SetState(CheckState.Checking);
        var trigger = userInitiated ? "menu" : fromPage ? "page" : "schedule";
        UpdateFound? found = null;
        string? error = null;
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
            var manifestUrl = ManifestUrl("KITTY_UPDATE_MANIFEST", UpdateManifest.Url);
            var betaUrl = ManifestUrl("KITTY_UPDATE_BETA", UpdateManifest.BetaUrl);
            var list = string.IsNullOrWhiteSpace(feed) ? DefaultFeed : feed;
            var (latest, early) = await Task.Run(() => UpdateReleases.SettledAsync(
                () => SettingsService.Current.UpdateEarlyAccess,
                earlyAccess => UpdateReleases.LatestAsync(
                    earlyAccess,
                    () => manifestUrl == UpdateManifest.Url
                        ? FirstManifestAsync()
                        : manifestUrl is null
                            ? Task.FromResult<UpdateOffer?>(null)
                            : ReadManifestAsync(manifestUrl, signed: false, CancellationToken.None),
                    () => betaUrl is null
                        ? Task.FromResult<UpdateOffer?>(null)
                        : ReadManifestAsync(betaUrl, signed: false, CancellationToken.None, beta: true),
                    () => UpdateHttp.GetFeedAsync(list),
                    Architecture,
                    AllowedAsset)));
            Volatile.Write(ref _checkedAt, Environment.TickCount64);
            var newer = latest is not null && UpdateReleases.IsNewer(latest, FeedbackInfo.App);
            // 日志可记 Name：哪一版（版本号，测试版带构建号）
            Log.Info($"update.check trigger={trigger} newer={newer} version={latest?.Name ?? "none"} running={CurrentVersion()} " +
                     $"source={(latest?.FromManifest == true ? "manifest" : "api")} early={early} prerelease={latest?.Prerelease == true} " +
                     $"localFeed={UsingLocalFeed} gitcode={FromGitCode}");
            found = newer ? latest : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"update.check-failed trigger={trigger} {ex.GetType().Name}");
            error = UpdateFailure.CheckReason(ex);
        }

        var tell = userInitiated || _menuWaiting;
        _menuWaiting = false;
        if (AutoUpdater.IsBusy || AutoUpdater.Installed is not null)
        {
            // 查着的时候点了「更新到 x」（入口在复查期间留着）：已经在装了、装好了，这次的结果不要（mac）
            SetState(CheckState.Idle);
            return;
        }

        if (error is null)
        {
            ApplyResult(found, tell, fromPage);
            return;
        }

        // 已经发现的新版本不因为这次没查成就丢掉；定时的没查成不在关于页报错（没人点过），以前报的也收掉（同 mac）
        SetState(
            Available is not null ? CheckState.Idle
            : userInitiated || fromPage ? CheckState.Failed
            : previous == CheckState.Failed ? CheckState.Idle : previous,
            error);
        if (tell)
        {
            NoticeHost.Show(T("检查更新失败"), error, NoticeTone.Error,
                new NoticeAction(T("重试"), () => _ = CheckAsync(userInitiated: true)));
        }
    }

    private static void SetState(CheckState state, string? error = null)
    {
        State = state;
        LastCheckError = error;
        NotifyChanged();
    }

    /// <summary>清单从哪读：测试时能用环境变量换成本地文件；用着本地假发布列表、又没给清单的不读（null）。</summary>
    private static string? ManifestUrl(string variable, string url)
        => UpdateHttp.TestMode && Environment.GetEnvironmentVariable(variable) is { Length: > 0 } test
            ? test
            : UsingLocalFeed ? null : url;

    /// <summary>
    /// GitHub 和 GitCode 的清单一起问：头一份认得出的到了，再等另一个站至多 2 秒、取新的（Core UpdateReleases.FirstManifestAsync，
    /// mac 同样的规则和时间）；先回来的认不出就等另一个。SigningKey 还没填时只问 GitHub。
    /// </summary>
    private static async Task<UpdateOffer?> FirstManifestAsync()
    {
        var (offer, fromGitCode) = await UpdateReleases.FirstManifestAsync(
            token => ReadManifestAsync(UpdateManifest.Url, signed: false, token),
            UpdateManifest.SigningKey.Length > 0 ? token => ReadManifestAsync(UpdateManifest.GitCodeUrl, signed: true, token) : null,
            TimeSpan.FromSeconds(2));
        if (offer is not null)
        {
            RememberSite(fromGitCode);
        }

        return offer;
    }

    /// <summary>
    /// 读更新清单：读不到、解不出来、这个架构没有都是 null（退回 API）。signed：要带对得上 SigningKey 的签名（GitCode 那份），
    /// 签名按下载下来的原始字节验。beta：测试版的那份（只在 GitHub，不用签名；还没发过测试版时是 404，记一行 manifest-missing）。
    /// </summary>
    private static async Task<UpdateOffer?> ReadManifestAsync(string url, bool signed, CancellationToken cancellationToken, bool beta = false)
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
                english: Core.L10n.IsEnglish, beta: beta);
            if (offer is null)
            {
                Log.Warn($"update.manifest-unreadable beta={beta}");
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
            Log.Info($"update.manifest-missing beta={beta} {ex.GetType().Name}");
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

    /// <summary>查成了：记下、该提示的提示、该在后台下的下起来。found：比正在跑的新的那一版，没有是 null；tell：托盘、启动器在等结果。</summary>
    private static void ApplyResult(UpdateFound? found, bool tell, bool fromPage)
    {
        // 查完落地这一刻抢先体验又关了（SettledAsync 之后、回到 UI 线程之前拨的）：测试版当没有
        Available = found is not null && UpdateReleases.Counts(found.Prerelease, SettingsService.Current.UpdateEarlyAccess) ? found : null;
        var version = AvailableVersion;
        // 上次没装上的原因只留到下一次查成（mac：可能是几天前的事，磁盘早腾出来了）；后台正下着的、下好的不是这一版（又出了新的、撤了）就不要了
        AutoUpdater.LastFailure = null;
        AutoUpdater.StopPreparing(keep: version);
        SetState(version is null ? CheckState.UpToDate : CheckState.Idle);
        var skipped = version is not null && version == SettingsService.Current.UpdateSkippedVersion;
        // 定时检查每个版本只提示一次、跳过的不提；自己点「检查更新」每次都说（mac check(.menu) 同一个 availableDetail、同一组按钮）；
        // 关于页点的写在页上，不提示、也不算提示过
        if (version is not null && (tell || (!fromPage && !skipped && SettingsService.Current.NotifiedUpdateVersion != version)))
        {
            SettingsService.Current.NotifiedUpdateVersion = version;
            SettingsService.Save();
            // 摘要在前（PLAN-v45 R243，mac availableDetail）：先说改了什么，再说以后到哪里更新；跳过了的只说怎么取消跳过、换不了原地的只写原因
            // （按钮是「打开发布页」），都不带摘要：不能把「怎么办」挤掉
            var obstacle = AutoUpdater.Obstacle;
            var detail = obstacle ?? (skipped
                ? T("已跳过这个版本，到 设置 › 关于 里能取消跳过")
                : UpdateNotes.Detail(AvailableNotes, T("右键托盘图标，选「更新到 {0}」", version)));
            var update = obstacle is null
                ? new NoticeAction(T("更新"), () => _ = AutoUpdater.StartAsync())
                : new NoticeAction(T("打开发布页"), OpenAvailable, Opens: true);
            NoticeHost.ShowWith(T("有新版本 {0}", version), detail, NoticeTone.Normal, Glyphs.Download, null,
                skipped ? new[] { update } : new[] { update, new NoticeAction(T("跳过这个版本"), SkipAvailable) });
        }
        else if (tell && version is null)
        {
            NoticeHost.Show(T("已是最新版本"), T("当前 {0}", CurrentVersion()), NoticeTone.Success);
        }

        // 后台下好、退出时装（PLAN-v11 F7）：跳过的、设置关着的、装在没有写权限的目录的 AutoUpdater 自己不做。
        _ = AutoUpdater.PrepareInBackgroundAsync();

        // 手测自动更新用：KITTY_UPDATE_APPLY=1 时直接走下载 / 校验 / 替换（假发布列表配本地 zip）。
        // 和测试用的发布列表一样，只在 Debug 或 --update-test 下认（R1）。
        if (version is not null && UpdateHttp.TestMode && Environment.GetEnvironmentVariable("KITTY_UPDATE_APPLY") == "1")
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

    /// <summary>正在跑的这一版怎么写：正式版是版本号，测试版带构建号（mac AboutTab.versionName）。</summary>
    internal static string CurrentVersion() => FeedbackInfo.App.Name;

    /// <summary>
    /// 抢先体验拨了（ShellRuntime 存设置后看到它变了才调：设置页、同步、导入改的都走这里；mac Updater.defaultsChanged）：
    /// 关掉时手上的测试版当没有——发现的那一版收起（托盘、主界面、关于页跟着变）、后台下好 / 正在下的扔掉（退出时不装）；
    /// 开着「自动检查更新」时按新口径再查一次（没开的等用户自己点「检查更新」）。正在装的不管（用户自己点的）。
    /// </summary>
    public static void EarlyAccessChanged(bool on)
    {
        if (!on && Available is { Prerelease: true })
        {
            Log.Info($"update.prerelease-dropped version={AvailableVersion}");
            Available = null;
            AutoUpdater.StopPreparing();
            NotifyChanged();
        }

        if (SettingsService.Current.AutoCheckUpdates)
        {
            _ = CheckAsync(userInitiated: false);
        }
    }

    /// <summary>发现的那一版的发布页；手上没有了（正装着的时候关了抢先体验、又没装上）就开发布页的首页。</summary>
    public static void OpenAvailable()
    {
        if (Available?.Page is not { } page)
        {
            OpenReleasesPage();
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page)
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"update.open-failed {ex.GetType().Name}");
        }
    }

    /// <summary>检查、下载、安装走到下一步了：开着的关于页、主界面跟着换。</summary>
    internal static void NotifyChanged()
    {
        if (_dispatcher is null)
        {
            Changed?.Invoke();
            return;
        }

        _dispatcher.TryEnqueue(() => Changed?.Invoke());
    }
}
