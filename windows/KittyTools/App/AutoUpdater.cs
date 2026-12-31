// App 内自动更新（第二版 §5）：下载 zip → 核 sha256 → 解压 → 覆盖安装目录（正在运行的 exe / DLL 先改名成 *.old）→ 带 --updated 重启自己 →
// 新进程删掉 *.old。任何一步失败都回到原样：校验失败不覆盖、覆盖失败回滚（逻辑在 Core 的 UpdateFlow / UpdateInstaller，配单测）。
// 安装目录没有写权限（装在 Program Files）就不自动更新，给「到发布页下载」并说明原因。
//
// 一次只有一条（RunAsync），前台后台同一条路，都解压到 updates\ready-<哪一版>：
// - 前台（用户点了「更新」，StartAsync）：进度写在提示上（从关于页点的写在页上），下完接着装、装好重开；
// - 后台（PLAN-v11 F7，mac X11，PrepareInBackgroundAsync）：开着「在后台下载新版本，退出时安装」时，发现新版本就悄悄下好、解压好（Ready），
//   托盘退出时装上（InstallReadyOnExit），下次打开就是新版本。界面照旧是「有新版本」（mac prepare 不改 state）；这时点了「更新」就转成前台，
//   接着下、下好直接装。关机 / 注销时不装：装到一半被系统结束会留下半新半旧的文件。
// 校验、解压、覆盖是同步的重活，都在线程池上跑，界面和热键不卡；这里的状态只在 UI 线程上改（进度那一个整数除外）。
// 下载能取消（第四轮体检 E23）：取消只收掉进度、回到「有新版本」，下次先试另一个站（mac flipped，多半是这个站慢）；下完了就不能停。
//
// REVIEW R1：下载和 .sha256 都走 UpdateHttp（逐跳白名单，只有 Debug / --update-test 才认测试地址）。
// REVIEW R2：拉起新进程之后走 ShellRuntime.Exit()，提交删除、注销热键、删托盘图标。
// REVIEW R3：流式写到 updates\<文件名>.partial，写完才改名；失败 / 取消 / 校验不过都删掉半成品。
// 抢先体验（PLAN-v58 测试版频道）：同号的测试版一天好几版，「是哪一版」一律按带构建号的 UpdateFound.Name 认，解压出来的 exe 连构建号一起核。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class AutoUpdater
{
    /// <summary>正在下 / 正在装的那一版；没在忙是 null。</summary>
    private static UpdateFound? _working;

    /// <summary>这一次是后台悄悄下着的；用户这时点了「更新」就改成 false：接着下，下好直接装上重开。</summary>
    private static bool _background;

    /// <summary>从关于页点的：页上自己有进度条和「取消」，不再弹一条一样的提示（mac 的 trigger .page）。</summary>
    private static bool _fromPage;

    /// <summary>下载进度（0–100，-1 表示还不知道总大小）：100 = 下完了，在校验、解压、覆盖。</summary>
    private static int _progressPercent = -1;

    /// <summary>上次下着自己取消了：这次先试另一个站（mac flipped）。</summary>
    private static bool _flipped;

    /// <summary>UI 线程：进度回调来自线程池，改轻提示要切回来（PLAN-v7 §3.4）。</summary>
    private static Microsoft.UI.Dispatching.DispatcherQueue? _queue;

    /// <summary>这一次的取消；没在忙是 null。</summary>
    private static CancellationTokenSource? _cancel;

    /// <summary>最近一次 RunAsync（自己接住所有异常）：叫停了还没收完尾的，再开始之前先等它。</summary>
    private static Task _run = Task.CompletedTask;

    /// <summary>正在覆盖安装目录；这时候要退出得等它（FinishInstalling）。</summary>
    private static Task<UpdateFlowResult>? _installing;

    /// <summary>装了更新的标记（里面是版本号）：下次启动看到它就清 *.old。</summary>
    private const string InstalledMarker = "installed-on-quit.txt";

    /// <summary>
    /// 正在装：下好、装好就会自己重新打开。后台悄悄下着的不算——界面照旧写「有新版本」、能点「更新」。
    /// 托盘、主界面、启动器、关于页靠它换成进度；录制靠它挡着（正在更新时不开录，装好会重新打开、录到一半会被收掉）。
    /// </summary>
    public static bool IsBusy => _working is not null && !_background;

    /// <summary>下载进度 0–100，-1 表示还不知道总大小：关于页那条进度条用；到 100 就不能取消了。</summary>
    public static int ProgressPercent => _progressPercent;

    /// <summary>后台下好、等着装的那一版和解压出来的「Kitty Tools」文件夹（PLAN-v11 F7）。</summary>
    public static (UpdateFound Found, string Entry)? Ready { get; private set; }

    /// <summary>上次没装上的原因（关于页「有新版本」下面红字写着，mac failure）：再点一次更新、再查成一次就清掉。</summary>
    public static string? LastFailure { get; internal set; }

    /// <summary>录着（含倒数）时不更新（mac Updater.blocker）：装好要重新打开，录到一半会被收掉。录音待录不算在录；停下以后还在存的算。</summary>
    public static bool Blocked => RecordingHost.IsRecording || RecordingCountdown.Active || (AudioHost.IsRecording && !AudioHost.IsArmed) || RecordingSaves.Busy;

    /// <summary>下载中托盘菜单那一项的文字（R3，点它就是取消）；没在下、下完了在装是 null（托盘照旧写「更新到 x…」，点了把进度再亮一次）。</summary>
    public static string? ProgressMenuText
        => !IsBusy || _progressPercent >= 100 ? null : _progressPercent < 0 ? T("正在下载…") : T("正在下载 {0}%", _progressPercent);

    /// <summary>关于页进度条后面那句（mac installingLine）。</summary>
    public static string ProgressText => _progressPercent switch
    {
        < 0 => T("正在更新到 {0}…", _working?.Name),
        < 100 => T("正在下载 {0} · {1}%", _working?.Name, _progressPercent),
        _ => T("正在安装 {0}…", _working?.Name),
    };

    private static string ProgressTitle(UpdateFound found) => T("正在更新到 {0}…", found.Name);

    private static string ReadyDirectory(string version) => Path.Combine(Paths.UpdatesDirectory, "ready-" + version);

    /// <summary>取消正在下的更新（进度提示的「取消」、托盘那一项、关于页）；下完了、已经在覆盖的不能停。</summary>
    public static void Cancel()
    {
        if (IsBusy && _installing is null && _cancel is { IsCancellationRequested: false } cancel)
        {
            Log.Info("update.cancel");
            cancel.Cancel();
        }
    }

    /// <summary>
    /// 更新：下载（后台下好的不用再下）、装上、重新打开。已经在装的把进度再亮一次；后台正下着的转成前台。
    /// fromPage：关于页点的，进度写在页上、不弹提示（没成的提示照出）。
    /// </summary>
    public static async Task StartAsync(bool fromPage = false)
    {
        await StoppedAsync();
        // 点的是早先那条提示上的「更新」：那一版已经装好了，只差重新打开
        if (Installed is not null)
        {
            ShowInstalled();
            return;
        }

        if (IsBusy)
        {
            _fromPage = fromPage;
            ShowProgress();
            return;
        }

        if (Blocked)
        {
            NoticeHost.Show(T("录制结束后再更新"), string.Empty, NoticeTone.Warning);
            return;
        }

        if (_working is not null)
        {
            _background = false;
            _fromPage = fromPage;
            LastFailure = null;
            ShowProgress();
            UpdateService.NotifyChanged();
            return;
        }

        // 手上没有新版本了（点的是早先那条提示上的「更新」）、抢先体验关着时的测试版：当没点（mac install 开头那道拦）
        if (UpdateService.Available is not { } found || !UpdateReleases.Counts(found.Prerelease, SettingsService.Current.UpdateEarlyAccess))
        {
            return;
        }

        if (found.Plan is not { } plan)
        {
            NoticeHost.Show(T("没有可用的更新包"), T("打开发布页手动下载"), NoticeTone.Warning);
            UpdateService.OpenAvailable();
            return;
        }

        if (InstallDirectory() is not { } installDir || !UpdateInstaller.CanWriteInstallDirectory(installDir))
        {
            Log.Warn("update.install-dir-readonly");
            // 直接给「到发布页下载」和原因（PLAN-v26 G3，mac 92a057af），不替用户开浏览器；各处的入口也跟着改（Obstacle）
            _canReplace = false;
            ShowFailure(UpdateFailure.Kind.Permission);
            UpdateService.NotifyChanged();
            return;
        }

        _fromPage = fromPage;
        LastFailure = null;
        await (_run = RunAsync(found, plan, installDir, background: false));
    }

    /// <summary>
    /// 后台下好（PLAN-v11 F7，mac prepare）：有新版本、没跳过、开着「在后台下载新版本，退出时安装」、安装目录写得进时，下载、校验、解压到
    /// updates\ready-x，不动安装目录、不弹进度。失败、叫停都只记日志。和「自动检查更新」无关（手动查到的也下）。
    /// </summary>
    public static async Task PrepareInBackgroundAsync()
    {
        await StoppedAsync();
        if (_working is null && SettingsService.Current.UpdateInstallOnQuit &&
            UpdateService.OfferedVersion is { } version && Ready?.Found.Name != version &&
            UpdateService.Available is { Plan: { } plan } found &&
            InstallDirectory() is { } installDir && UpdateInstaller.CanWriteInstallDirectory(installDir))
        {
            await (_run = RunAsync(found, plan, installDir, background: true));
        }
    }

    /// <summary>
    /// 后台那一份不要了（mac stopPreparing + discardReady）：正悄悄下着的叫停、下好的删掉；keep：是这一版就留着。跳过这个版本、
    /// 关掉「退出时安装」、关掉抢先体验、又查到更新的一版或者这一版撤了，都走这里。正在装的不管（用户自己点的）。
    /// </summary>
    public static void StopPreparing(string? keep = null)
    {
        if (_background && _working?.Name != keep)
        {
            _cancel?.Cancel();
        }

        if (Ready is { } ready && ready.Found.Name != keep)
        {
            Ready = null;
            TryDeleteDirectory(ReadyDirectory(ready.Found.Name));
            // 日志可记 Name：哪一版（版本号，测试版带构建号；下面几处同）
            Log.Info($"update.ready-discarded version={ready.Found.Name}");
        }
    }

    /// <summary>刚叫停的那一次还在收尾（删半成品）就等它；没有就马上往下走。</summary>
    private static Task StoppedAsync() => _cancel is { IsCancellationRequested: true } ? _run : Task.CompletedTask;

    /// <summary>一次更新从头到尾（background 见文件头）；异常都在这里接住，收尾完界面回到「有新版本」。</summary>
    private static async Task RunAsync(UpdateFound found, UpdatePlan plan, string installDir, bool background)
    {
        using var cancel = new CancellationTokenSource();
        _working = found;
        _background = background;
        _progressPercent = Ready?.Found.Name == found.Name ? 100 : -1;
        _queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _cancel = cancel;
        ShowProgress();
        UpdateService.NotifyChanged();
        var staging = ReadyDirectory(found.Name);
        var recheck = false;
        try
        {
            if (await PipelineAsync(found, plan, installDir, staging, cancel.Token) is not { } failed)
            {
                return;
            }

            if (_background)
            {
                Log.Warn($"update.prepare-failed step={failed.Step} kind={failed.Kind}");
                return;
            }

            ReportFailure(found, failed, installDir);
            // 多半是读清单之后又发了一版测试版（同一个地址覆盖上传）：马上重查一次，再点就是新的那版
            recheck = found.Prerelease && failed.Step == UpdateStep.Hash;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            if (_background)
            {
                Log.Info("update.prepare-cancelled");
            }
            else
            {
                // 自己取消的：不另说「已取消」，进度收掉就行（mac downloadCancelled）
                _flipped = !_flipped;
                NoticeHost.HideIfShowing(ProgressTitle(found));
            }
        }
        catch (Exception ex)
        {
            Log.Error("update.failed", ex);
            if (!_background)
            {
                ShowFailure(UpdateFailure.Classify(ex));
            }
        }
        finally
        {
            // 收尾的这一下又点了「更新」、「重试」：StoppedAsync 靠它等着，别当成还在装
            cancel.Cancel();
            if (Ready?.Found.Name != found.Name)
            {
                await Task.Run(() => TryDeleteDirectory(staging));
            }

            _working = null;
            _background = false;
            _progressPercent = -1;
            _cancel = null;
            UpdateService.NotifyChanged();
        }

        if (recheck)
        {
            _ = UpdateService.CheckAsync(userInitiated: false);
        }
    }

    /// <summary>下好 → 后台的停在这里等退出，前台的装上、重开。没成返回停在哪一步，成了是 null。</summary>
    private static async Task<UpdateFlowResult?> PipelineAsync(
        UpdateFound found, UpdatePlan plan, string installDir, string staging, CancellationToken cancellationToken)
    {
        string entry;
        if (Ready is { } ready && ready.Found.Name == found.Name)
        {
            // 后台已经下好这一版（F7）：不用再下
            Log.Info($"update.start version={found.Name} ready=True");
            entry = ready.Entry;
            Ready = null;
        }
        else
        {
            Log.Info(_background ? $"update.prepare version={found.Name}" : $"update.start version={found.Name} ready=False");
            var mirrorFirst = !_background && _flipped;
            var prepared = await Task.Run(
                () =>
                {
                    Directory.CreateDirectory(Paths.UpdatesDirectory);
                    UpdateHttp.CleanupPartialFiles(Paths.UpdatesDirectory);
                    TryDeleteDirectory(staging);
                    return UpdateFlow.PrepareAsync(
                        plan,
                        Paths.UpdatesDirectory,
                        staging,
                        (url, path, progress, token) => UpdateHttp.DownloadWithMirrorAsync(url, path, progress, mirrorFirst, token),
                        UpdateHttp.GetTextAsync,
                        UpdateFlow.ReadVersion,
                        OnProgress,
                        cancellationToken);
                },
                cancellationToken);
            // 校验、解压那一两秒里叫停的（跳过了、关了「退出时安装」）
            cancellationToken.ThrowIfCancellationRequested();
            if (prepared is not { Ok: true, EntryDirectory: { } directory })
            {
                return prepared;
            }

            entry = directory;
        }

        if (_background)
        {
            // 再核一遍（mac prepare）：同步、导入也会改这几项，那时没人来叫停
            if (UpdateService.OfferedVersion == found.Name && SettingsService.Current.UpdateInstallOnQuit)
            {
                Ready = (found, entry);
                Log.Info($"update.ready version={found.Name}");
            }

            return null;
        }

        _progressPercent = 100;
        ShowProgress();
        UpdateService.NotifyChanged();
        _installing = Task.Run(() => UpdateFlow.Install(entry, installDir));
        var installed = await _installing;
        _installing = null;
        if (!installed.Ok)
        {
            return installed;
        }

        // 装的这一两秒里点了「退出」：FinishInstalling 等它装完、留好标记了，别再拉起来
        if (!cancellationToken.IsCancellationRequested)
        {
            await RelaunchAsync(installDir, found, installed.Installed.Count);
        }

        return null;
    }

    /// <summary>
    /// 装好了：改「设置 › 应用」里的登记、带 --updated 拉起新版本、走正常的退出流程。起不来（刚换上的 exe 正被扫着，报 5 / 32）隔半秒
    /// 再试，最多 20 次（PLAN-v73 R465，mac c7352cc5）；都不成就接着用，说一声退出再打开就是新版本。
    /// </summary>
    private static async Task RelaunchAsync(string installDir, UpdateFound found, int count)
    {
        Log.Info($"update.installed files={count} version={found.Name}");
        // R38 / PLAN-setup-inno I12：安装程序装的，把「设置 › 应用」里的登记跟上新版本（只写版本号，安装程序拿它比新旧）。
        SetupRecord.AfterUpdate(installDir, found.Version);
        // 没拉起来、用户自己再打开的那次没有 --updated：靠它清 *.old
        LeaveMarker(found);
        await ReopenAsync(Path.Combine(installDir, "KittyTools.exe"), found.Name);
    }

    /// <summary>
    /// 装好了、没能自己重开的那一版（mac .installed）：关于页写「已装好」和「现在重新打开」；别处不再提「更新到 x」、不再查（OfferedVersion、
    /// CheckAsync）——再装一遍会撞上还在跑的自己（KittyTools.exe.old），报没装成。
    /// </summary>
    public static string? Installed => _installed?.Name;

    private static (string Exe, string Name)? _installed;

    /// <summary>点了「现在重新打开」，正在试（最多 20 次、每次隔半秒）：关于页写「正在重新打开…」，挡住连点。</summary>
    public static bool IsReopening { get; private set; }

    /// <summary>关于页的「现在重新打开」：再走一遍重开。试的时候 Installed 还在，别处不会又变回「有新版本」。</summary>
    public static async void Reopen()
    {
        if (_installed is not { } installed || IsReopening)
        {
            return;
        }

        // 关于页点的：又取消了的话页上写着，不另弹
        _fromPage = true;
        IsReopening = true;
        UpdateService.NotifyChanged();
        try
        {
            await ReopenAsync(installed.Exe, installed.Name);
        }
        catch (Exception ex)
        {
            Log.Error("update.reopen-failed", ex);
        }

        // 走到这里 = 没退成（退出的话进程已经在收尾，画不画都一样）
        IsReopening = false;
        UpdateService.NotifyChanged();
    }

    /// <summary>「新版本 x 已装好」：没能自己重开、退出被取消、装好以后又点「检查更新」「更新」都说这一句（mac showInstalled）。</summary>
    public static void ShowInstalled()
    {
        if (_installed is { } installed)
        {
            NoticeHost.Show(T("新版本 {0} 已装好", installed.Name), T("退出后重新打开即生效"), NoticeTone.Success);
        }
    }

    private static async Task ReopenAsync(string exe, string name)
    {
        // 便签有改动落不下去、选了「取消」：不退、也不起新的（mac quitCancelled）。要在让出单实例、拉起新进程之前问——
        // 起了再问，取消以后就是新旧两个一起跑、同时写一份数据
        if (!NotesHost.ConfirmQuit())
        {
            Log.Warn("update.reopen-cancelled");
            _installed = (exe, name);
            UpdateService.NotifyChanged();
            if (!_fromPage)
            {
                ShowInstalled();
            }

            return;
        }

        // 先把互斥量和转发服务让出来，不然新进程会以为自己才是第二个实例、转发完就退出。
        SingleInstance.Release();
        TryDeleteFile(RelaunchRecord);
        for (var tries = 0; tries < UpdateRelaunch.Tries; tries++)
        {
            if (tries > 0)
            {
                await Task.Delay(UpdateRelaunch.Pause);
            }

            Note($"try {DateTimeOffset.UtcNow.ToUnixTimeSeconds()}", create: tries == 0);
            try
            {
                Process.Start(new ProcessStartInfo(exe, "--updated") { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Note($"exit {ex.NativeErrorCode}");
                Log.Warn($"update.reopen-retry code={ex.NativeErrorCode}");
                continue;
            }

            Note("exit 0");
            // R2：走正常的退出流程（提交剪贴板删除、注销热键、删托盘图标），不要直接 Exit：
            // 直接退会留下托盘图标，鼠标移过去才消失。
            ExitApplication();
            return;
        }

        Log.Error("update.reopen-failed");
        // 旧的接着跑：把单实例拿回来；拿不回来 = 用户已经自己打开了新的，这个退掉
        if (!SingleInstance.TryStart())
        {
            ExitApplication();
            return;
        }

        _installed = (exe, name);
        UpdateService.NotifyChanged();
        ShowInstalled();
    }

    /// <summary>重新打开的每一步记在这里（Core UpdateRelaunch），新开的读完就删。</summary>
    private static string RelaunchRecord => Path.Combine(Paths.UpdatesDirectory, "relaunch");

    /// <summary>记一行；只是尽量写。新的已经读走删掉了就不再写回来。</summary>
    private static void Note(string line, bool create = false)
    {
        try
        {
            if (create || File.Exists(RelaunchRecord))
            {
                File.AppendAllText(RelaunchRecord, line + "\n");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 记不下来不碍事。
        }
    }

    /// <summary>上次是自己退出重开的：记一行开得顺不顺，记录删掉（mac Updater.reportRelaunch）。</summary>
    private static void ReportRelaunch()
    {
        try
        {
            if (!File.Exists(RelaunchRecord))
            {
                return;
            }

            var opened = UpdateRelaunch.Read(File.ReadAllText(RelaunchRecord), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            TryDeleteFile(RelaunchRecord);
            var after = opened.Seconds?.ToString() ?? "-";
            var codes = string.Join(',', opened.Codes);
            if (opened.Result == RelaunchResult.Reopened)
            {
                Log.Info($"update.reopen result={opened.Result} after={after}s failures={opened.Failures} codes={codes}");
            }
            else
            {
                Log.Warn($"update.reopen result={opened.Result} after={after}s failures={opened.Failures} codes={codes}");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"update.reopen-record-failed {ex.GetType().Name}");
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 删不掉下次再删。
        }
    }

    /// <summary>
    /// 退出前（ShellRuntime.FinishSession，关机 / 注销也是）：正在覆盖安装目录就等它做完——进程这时候走掉会留下半新半旧的文件。
    /// 还在下载、解压的不用等，旧版本没动过。
    /// </summary>
    public static void FinishInstalling()
    {
        if (_installing is not { } installing || _working is not { } found || InstallDirectory() is not { } installDir)
        {
            return;
        }

        // PipelineAsync 装完那一截排在退出后面：看到叫停了就不再重开
        _cancel?.Cancel();
        if (installing.Wait(TimeSpan.FromSeconds(30)) && installing.Result.Ok)
        {
            MarkInstalled(installDir, found, installing.Result.Installed.Count);
        }
    }

    /// <summary>
    /// 托盘退出时（ShellRuntime.FinishSession）把后台下好的那一版装上，下次打开就是新版本（PLAN-v11 F7）。
    /// 设置关了、版本被跳过了、这一版撤了（又查过一次、没有它了）时不装；装不上就算了，旧版本照用（UpdateInstaller 自己回滚）。
    /// </summary>
    public static void InstallReadyOnExit()
    {
        // 是测试版的话抢先体验还得开着（Core UpdateReleases.InstallsPrepared）
        if (Ready is not { } ready || InstallDirectory() is not { } installDir ||
            !UpdateReleases.InstallsPrepared(
                ready.Found, UpdateService.AvailableVersion,
                SettingsService.Current.UpdateSkippedVersion, SettingsService.Current.UpdateInstallOnQuit,
                SettingsService.Current.UpdateEarlyAccess))
        {
            return;
        }

        Ready = null;
        // 开着的这一阵用户自己用安装包装过：盘上那份已经一样新或者更新，别换回去（mac installPrepared）
        if (UpdateFlow.ReadVersion(Path.Combine(installDir, "KittyTools.exe")) is { } onDisk && !UpdateReleases.IsNewer(ready.Found, onDisk))
        {
            Log.Info($"update.quit-install-skipped on-disk={onDisk.Name}");
            return;
        }

        var result = UpdateFlow.Install(ready.Entry, installDir);
        if (!result.Ok)
        {
            // 日志可记 Error：UpdateFlow 写好的原因（异常类型和错误码），不带路径
            Log.Error($"update.quit-install-failed {result.Error}");
            return;
        }

        MarkInstalled(installDir, ready.Found, result.Installed.Count);
    }

    /// <summary>退出时装好的：改「设置 › 应用」里的登记，留下标记（下次启动看到它就清 *.old）。</summary>
    private static void MarkInstalled(string installDir, UpdateFound found, int count)
    {
        SetupRecord.AfterUpdate(installDir, found.Version);
        LeaveMarker(found);
        Log.Info($"update.installed-on-quit files={count} version={found.Name}");
    }

    private static void LeaveMarker(UpdateFound found)
    {
        try
        {
            File.WriteAllText(Path.Combine(Paths.UpdatesDirectory, InstalledMarker), found.Name);
        }
        catch (Exception ex)
        {
            Log.Warn($"update.marker-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 自己重开的那次旧程序多半还没退干净，它占着的二十来个文件（几十 MB）当时删不掉：隔 10 秒再删一次，最多 6 次；
    /// 还有就把标记留着，下次启动接着清。
    /// </summary>
    private static async void RemoveRest(string installDir, string marker)
    {
        try
        {
            File.WriteAllText(marker, UpdateService.CurrentVersion());
            for (var tries = 1; tries <= 6; tries++)
            {
                await Task.Delay(TimeSpan.FromSeconds(10));
                if (IsBusy)
                {
                    // 又在装下一版了：那些 *.old 是它回滚要用的，别动
                    break;
                }

                if (await Task.Run(() =>
                    {
                        UpdateInstaller.RemoveOldFiles(installDir);
                        return UpdateInstaller.HasOldFiles(installDir);
                    }))
                {
                    continue;
                }

                File.Delete(marker);
                SetupRecord.RefreshSize(installDir);
                Log.Info($"update.old-files-removed tries={tries}");
                return;
            }

            Log.Warn("update.old-files-left");
        }
        catch (Exception ex)
        {
            Log.Warn($"update.old-files-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 每次启动：带 --updated 启动、或者上次退出时装了更新（标记文件在）→ 清 *.old；版本号和上次打开时不一样（App 内更新、安装包都算，
    /// 同号的测试版不算）→ 说一次「已更新到 x」；顺手删掉上次下好却没装的 updates\ready-*（版本可能已经过时，下次检查再下）。
    /// </summary>
    public static void AfterLaunch(bool updated)
    {
        ReportRelaunch();
        var marker = Path.Combine(Paths.UpdatesDirectory, InstalledMarker);
        var installedOnQuit = File.Exists(marker);
        if (installedOnQuit)
        {
            try
            {
                File.Delete(marker);
            }
            catch
            {
                // 删不掉下次再清一遍 *.old，不碍事。
            }
        }

        if ((updated || installedOnQuit) && InstallDirectory() is { } installDir)
        {
            var removed = UpdateInstaller.RemoveOldFiles(installDir);
            SetupRecord.RefreshSize(installDir);
            Log.Info($"update.relaunched version={UpdateService.CurrentVersion()} removed-old={removed}");
            if (UpdateInstaller.HasOldFiles(installDir))
            {
                RemoveRest(installDir, marker);
            }
        }

        if (WhatsNewHost.Upgraded)
        {
            // 这一版改了什么（mac AppDelegate+Startup：更新日志里这一版摘要的开头）；升级时替用户保持了中文的（PLAN-v37 A）接一句能换成英文
            var detail = new[]
            {
                ReleaseSummary() is { } summary ? SelectionAnnouncement.Excerpt(summary) : null,
                SettingsService.KeptChinese ? T("现在也有英文界面了，在 设置 › 通用「语言」里换") : null,
            };
            NoticeHost.ShowWith(T("已更新到 {0}", WhatsNewHost.Version), L10n.Clauses(detail.OfType<string>()), NoticeTone.Success, Glyphs.Sparkles, null,
                NoticeActions.AppSettings("about", T("看更新了什么")));
        }

        try
        {
            if (Directory.Exists(Paths.UpdatesDirectory))
            {
                foreach (var directory in Directory.EnumerateDirectories(Paths.UpdatesDirectory, "ready-*"))
                {
                    TryDeleteDirectory(directory);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"update.ready-cleanup-failed {ex.GetType().Name}");
        }
    }

    private static string? ReleaseSummary()
    {
        try
        {
            return ChangelogRules.Summary(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Resources", "changelog.json")), WhatsNewHost.Version, L10n.IsEnglish);
        }
        catch (Exception ex)
        {
            Log.Error("changelog.read-failed", ex);
            return null;
        }
    }

    /// <summary>R2：更新完走正常的退出流程；没有壳（理论上不会）时退回 Application.Exit。</summary>
    private static void ExitApplication()
    {
        if (ShellRuntime.Instance is { } runtime)
        {
            // 便签在拉起新进程之前问过了（ReopenAsync）：这时候再问、再取消就晚了
            runtime.Exit(confirmed: true);
        }
        else
        {
            Microsoft.UI.Xaml.Application.Current.Exit();
        }
    }

    private static bool? _canReplace;

    /// <summary>
    /// 原地换不了的原因（mac Updater.obstacle）：安装目录写不进去（装在 Program Files、只读的盘）时给「到发布页下载」和这句；能换是 null。
    /// 写一个探测文件看一次，一次运行里记住（关于页每次重画都问，安装目录的权限运行中不会变；真点「更新」时另看一次）。
    /// </summary>
    public static string? Obstacle
    {
        get
        {
            _canReplace ??= InstallDirectory() is { } directory && UpdateInstaller.CanWriteInstallDirectory(directory);
            return _canReplace == true ? null : UpdateFailure.Message(UpdateFailure.Kind.Permission).Detail;
        }
    }

    private static string? InstallDirectory()
    {
        var exe = Paths.ExecutablePath;
        return string.IsNullOrEmpty(exe) ? null : Path.GetDirectoryName(exe);
    }

    /// <summary>流水线停在哪一步 → 怎么说、给哪颗按钮（mac：网络问题给「重试」，磁盘满只说腾空间，别的重试也不会好、给发布页）；日志里留原始错误。</summary>
    private static void ReportFailure(UpdateFound found, UpdateFlowResult result, string installDir)
    {
        // 解压、覆盖没成时磁盘快满了也算磁盘满（mac failureKind 的 lowOnSpace）
        var kind = (result.Step is UpdateStep.Extract or UpdateStep.Install) && IsLowOnSpace(installDir)
            ? UpdateFailure.Kind.DiskFull
            : result.Kind;
        var page = new NoticeAction(T("到发布页下载"), UpdateService.OpenAvailable, Opens: true);
        // 日志可记 Error：UpdateFlow 写好的原因（异常类型和错误码、对不上的版本号、几个文件），不带路径
        switch (result.Step)
        {
            case UpdateStep.Hash when kind == UpdateFailure.Kind.Other:
                Log.Error($"update.hash-mismatch {result.Error}");
                Fail(found, T("更新包下载得不完整（校验值对不上），请重试"), RetryAction);
                break;
            case UpdateStep.Entry:
                Log.Error("update.entry-missing");
                Fail(found, T("更新包里没有 KittyTools.exe，已放弃（旧版本没动）"), page);
                break;
            case UpdateStep.Version:
                Log.Error($"update.version-mismatch {result.Error}");
                Fail(found, T("更新包的版本对不上，已放弃（旧版本没动）"), page);
                break;
            case UpdateStep.Install when kind != UpdateFailure.Kind.DiskFull:
                Log.Error($"update.install-failed {result.Error}");
                Fail(found, T("覆盖安装失败，已回到原版本"), page);
                break;
            default:
                Log.Error($"update.{result.Step.ToString().ToLowerInvariant()} failed {result.Error}");
                // 这几步写不进的是 updates 文件夹，不是安装目录：不说「改不了安装目录里的文件」
                ShowFailure(kind == UpdateFailure.Kind.Permission ? UpdateFailure.Kind.Other : kind);
                break;
        }
    }

    private static void Fail(UpdateFound found, string message, NoticeAction action)
    {
        LastFailure = message;
        NoticeHost.Show(T("没能更新到 {0}", found.Name), message, NoticeTone.Error, action);
    }

    /// <summary>更新没成（G3）：网络问题给「重试」，别的给「到发布页下载」（磁盘满只说腾空间）。</summary>
    private static void ShowFailure(UpdateFailure.Kind kind)
    {
        LastFailure = UpdateFailure.Line(kind);
        var (title, detail) = UpdateFailure.Message(kind);
        Log.Warn($"update.failure kind={kind}");
        switch (kind)
        {
            case UpdateFailure.Kind.Network:
                NoticeHost.Show(title, detail, NoticeTone.Error, RetryAction);
                break;
            case UpdateFailure.Kind.DiskFull:
                NoticeHost.Show(title, detail, NoticeTone.Error);
                break;
            default:
                NoticeHost.Show(title, detail, NoticeTone.Error,
                    new NoticeAction(T("到发布页下载"), UpdateService.OpenAvailable, Opens: true));
                break;
        }
    }

    /// <summary>
    /// 更新包那个盘、装着的那个盘，有一个剩得不到 300 MB（mac isLowOnSpace）。
    /// ponytail: 定死 300 MB（解压、覆盖各要放一份）；包变大了再按包的大小算
    /// </summary>
    private static bool IsLowOnSpace(string installDir)
    {
        foreach (var folder in new[] { Paths.UpdatesDirectory, installDir })
        {
            try
            {
                if (Path.GetPathRoot(folder) is { Length: > 0 } root && new DriveInfo(root).AvailableFreeSpace < 300_000_000)
                {
                    return true;
                }
            }
            catch
            {
                // 网络路径问不到剩多少：当够。
            }
        }

        return false;
    }

    /// <summary>R3：下载进度（调用来自线程池，只写一个整数）；整百分点变了才切回 UI 线程改提示。</summary>
    private static void OnProgress(long received, long? total)
    {
        if (total is not > 0)
        {
            return;
        }

        var percent = (int)Math.Clamp(received * 100 / total.Value, 0, 100);
        if (percent != _progressPercent)
        {
            _progressPercent = percent;
            _queue?.TryEnqueue(() => ShowProgress(step: true));
        }
    }

    /// <summary>
    /// 把进度写在提示上（mac showInstalling）：同一条原地改，下完了不带「取消」。后台下着的、关于页点的、已经叫停的不出。
    /// step：下载走了一格，只动进度条（被 × 关掉的不再弹出来）；下完那一下照旧整条换，好去掉「取消」。
    /// </summary>
    private static void ShowProgress(bool step = false)
    {
        if (!IsBusy || _fromPage || _working is not { } found || _cancel is { IsCancellationRequested: true })
        {
            return;
        }

        var percent = _progressPercent;
        var detail = percent switch
        {
            < 0 => T("装好会自动重新打开"),
            < 100 => T("已下载 {0}%", percent),
            _ => T("正在安装，装好会自动重新打开"),
        };
        if (step && percent is >= 0 and < 100)
        {
            NoticeHost.UpdateProgress(ProgressTitle(found), detail, percent / 100.0);
            return;
        }

        NoticeHost.ShowProgress(ProgressTitle(found), detail, percent < 0 ? double.NaN : percent / 100.0, Glyphs.Download,
            percent < 100 ? new[] { new NoticeAction(T("取消"), Cancel) } : Array.Empty<NoticeAction>());
    }

    // 每次现取（界面语言在 L10n.Start 才定，静态字段可能更早建好）
    private static NoticeAction RetryAction => new(T("重试"), () => _ = StartAsync());

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // 临时目录删不掉就算了。
        }
    }
}
