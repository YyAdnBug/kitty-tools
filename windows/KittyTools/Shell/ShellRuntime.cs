// 壳的运行时：隐藏窗口、托盘、热键、浮层、轻提示、设置窗和单实例转发。
// 第 1 批只把壳做齐；各模块的入口先给轻提示，面板内容是占位。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.Win32;

namespace KittyTools;

internal sealed class ShellRuntime
{
    private Window? _keeper;
    private SettingsWindow? _settingsWindow;

    /// <summary>SettingsProbe（PLAN-v23）看设置窗用。</summary>
    internal SettingsWindow? SettingsWindowForProbe => _settingsWindow;
    private string _hotKeySignature = string.Empty;
    /// <summary>上次按哪份停用名单 / 全屏开关算的规则（变了才重算）。</summary>
    private string _blockSignature = string.Empty;
    private string? _appearanceSignature;
    private string? _featureSignature;
    private ClipPanelMode _clipMode;

    public static ShellRuntime? Instance { get; private set; }

    public HotKeyManager HotKeys { get; } = new();

    public ClipboardService? Clipboard { get; private set; }

    public static ShellRuntime Start()
    {
        var runtime = new ShellRuntime();
        Instance = runtime;
        IdleReclaimer.Register(runtime.ReleaseSettingsIfHidden);
        runtime.Initialize();
        return runtime;
    }

    private void Initialize()
    {
        var fakeDpi = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--fake-dpi=", StringComparison.OrdinalIgnoreCase));
        if (fakeDpi is not null && int.TryParse(fakeDpi["--fake-dpi=".Length..], out var percent) && percent > 0)
        {
            Displays.FakeScale = percent / 100.0;
            Log.Info($"dpi.fake {percent}%");
        }

        // WinUI 3 在最后一个 XAML 窗口关闭时会结束进程；常驻托盘要留一个永不关闭的
        // 隐藏窗口。它不激活、不进任务栏和 Alt+Tab，只负责把 XAML 生命周期撑住。
        _keeper = new Window { Title = Paths.ProductName };
        _keeper.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(-32000, -32000, 1, 1));
        _keeper.AppWindow.IsShownInSwitchers = false;

        if (!HiddenWindow.Create())
        {
            Application.Current.Exit();
            return;
        }

        try
        {
            // 打不开时问用户：用备份 / 重新开始 / 退出（第三版 §2.1）。REVIEW R64 B：不在这里同步等对话框，
            // 界面起来以后再问（Recovery.AskAndRepairAsync），选完会重启自己；这一次要库的功能先不起，别的照常。
            var database = Recovery.OpenWithRecovery();
            if (database is null)
            {
                DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = Recovery.AskAndRepairAsync());
            }
            else
            {
                Clipboard = ClipboardService.Start(database, new ImageStore(Paths.ImagesDirectory));
                Clipboard.Suspended = !Features.IsOn(Feature.Clipboard);
                // 「忽略下一次复制」用掉了（PLAN-v40 R202）：顶部说一声
                Clipboard.SkippedNext += () => NoticeHost.Show(T("这一次复制没有记录"), T("之后照常记录"), NoticeTone.Normal);
                // 自检用：不记剪贴板（同步冒烟、内存探针这类不该把用户此刻复制的东西录进测试库）。
                Clipboard.Paused = Paths.IsTestProfile && Environment.GetCommandLineArgs()
                    .Contains("--clipboard-paused", StringComparer.OrdinalIgnoreCase);
                TranslationHistory.Start(database);
                ShotHistory.Start(database, DispatcherQueue.GetForCurrentThread()!);
                Clothesline.Restore();
                OcrQueue.Start(DispatcherQueue.GetForCurrentThread()!);
            }
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.start-failed", ex);
            NoticeHost.Show(T("剪贴板历史用不了"), T("数据库打不开，其它功能不受影响"), NoticeTone.Error);
        }

        ScheduleBackup();

        TranslateServiceStore.Start(SettingsService.Current);
        TranslateHost.Initialize();

        PublicLinks.Apply();

        HiddenWindow.Message += OnHiddenMessage;
        Tray.Add();
        RecordingHost.Changed += Tray.Refresh;
        AudioHost.Changed += Tray.Refresh;
        SettingsService.Changed += Tray.Refresh;
        NoticeHost.StartActivities();
        HotKeys.Pressed += OnHotKey;
        _clipMode = new ClipPanelMode(Features.IsOn(Feature.Clipboard), false);
        RegisterHotKeys();

        HotKeyBlocker.Start();
        MouseButtonsHost.Apply();
        SettingsService.Changed += OnSettingsChanged;
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        SingleInstance.StartServer(() =>
            dispatcher?.TryEnqueue(HomePanel.ShowAtCursor));
        PublicLinks.ReceivePending();

        Log.Info("shell.ready");
        ShellLog.Start(dispatcher!);
        Theme.VerifyThemeResources();

        // 上次录到一半的文件（第四版闪退恢复）。
        // 上次截图 / 录屏时藏了桌面图标、没来得及显示回来（闪退、被结束）：先显示回来（PLAN-v11 F6）。
        DesktopIcons.RecoverAfterCrash();
        _ = RecordingHost.RecoverOnStartupAsync();
        _ = AudioHost.RecoverOnStartupAsync();
        VideoJobs.CleanUpOnStartup();

        // REVIEW R11：截图卡片拖出去的临时 PNG 启动时清空（用时生成，不在每次拖出后删）。
        try
        {
            var temp = Path.Combine(Path.GetTempPath(), "kitty-shots");
            if (Directory.Exists(temp))
            {
                foreach (var file in Directory.EnumerateFiles(temp, "*.png"))
                {
                    File.Delete(file);
                }

                // 截图历史拖出去 / 一起拷贝的那几份（每条一个子文件夹，免得同一秒截的重名），
                // 和截图拷成文件的那些（PLAN-v15，每次一个子文件夹）。
                foreach (var sub in new[] { "history", "copy" })
                {
                    var folder = Path.Combine(temp, sub);
                    if (Directory.Exists(folder))
                    {
                        Directory.Delete(folder, recursive: true);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.temp-cleanup-failed {ex.GetType().Name}");
        }

        // 启动 3 秒后预建浮层 / 翻译浮窗：第一次按热键不用再建 XAML 树（第二版 §4.2）。
        DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
        {
            await Task.Delay(3000);
            // 开始菜单快捷方式（第 7 批）：每次都要用 COM 解析一遍 .lnk，放在启动路径上冷启动中位数 107 ms，
            // 挪到这里之后 77 ms（REVIEW R27）。
            StartMenuShortcut.Ensure();
            if (Features.IsOn(Feature.Clipboard))
            {
                OverlayHost.Prewarm();
            }

            if (Features.IsOn(Feature.Translate))
            {
                TranslateHost.Prewarm();
            }
        });

        var onboarding = !Paths.IsTestProfile ||
                         Environment.GetCommandLineArgs().Contains("--smoke", StringComparer.OrdinalIgnoreCase) ||
                         Environment.GetEnvironmentVariable("KITTY_ONBOARDING") == "1";
        // 上次没走完（中途退出、重启）的接着开，从做到的那一屏起（mac showWelcomeIfNeeded）
        var resumed = SettingsService.Current.OnboardingScreen is not null;
        if ((SettingsService.FirstRun || resumed) && onboarding)
        {
            Log.Info($"onboarding.shown resumed={resumed}");
            ShowSettings(welcome: true);
        }
    }

    /// <param name="service">翻译服务的 id：直达设置 › 翻译里那个服务的详情（翻译错误卡的「打开设置」）。</param>
    /// <summary>page 不给 = 设置窗上次停在的那一页（同 mac 记住上次的页）。</summary>
    private static async Task RecordTranslateAsync(string directory)
    {
        await Task.Delay(200);
        if (TranslateHost.WindowForProbe is not { } window)
        {
            Environment.Exit(2);
            return;
        }

        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var seconds = double.TryParse(Environment.GetEnvironmentVariable("KITTY_COMET_RECORD_SECONDS"), out var value) ? value : 6;
        var video = WgcRecorder.StartWindow(handle, 60, Path.Combine(directory, "video"), false, false, out _, out _);
        await WindowShot.RecordRawAsync(handle, Path.Combine(directory, "raw"), seconds);
        Log.Info($"comet.record-live video={video?.Stop()}");
        video?.Dispose();
        await WindowShot.SaveAsync(handle, Path.Combine(directory, "after.png"));
        Environment.Exit(0);
    }

    public void ShowSettings(bool welcome, string? page = null, string? service = null)
    {
        OverlayHost.Hide(restoreForeground: false);
        if (_settingsWindow is null || _settingsWindow.IsClosed)
        {
            var window = new SettingsWindow();
            // 用户点 × 关掉时也放掉引用（REVIEW R27：之前要等下次打开设置才放，整棵页面一直占着），两分钟后空闲回收。
            void OnClosed(object sender, WindowEventArgs args)
            {
                window.Closed -= OnClosed;
                if (ReferenceEquals(_settingsWindow, window))
                {
                    _settingsWindow = null;
                }

                IdleReclaimer.Schedule();
            }

            window.Closed += OnClosed;
            _settingsWindow = window;
        }

        _settingsWindow.ShowPage(welcome, page, service);
    }

    /// <summary>打开设置、直达一行（PLAN-v28 X9：剪贴板面板的齿轮、翻译浮窗「设置…」这些），落到那一行描两秒。</summary>
    public void ShowSettingsItem(string id)
    {
        ShowSettings(welcome: false, SettingsIndex.Find(id)?.Page);
        _settingsWindow?.ShowItem(id);
    }

    /// <summary>打开设置、推进一个子页（不描边）：同步停了、「管理…」功能、便签那叠右键「设置」这些。</summary>
    public void ShowSettingsSubpage(string page, string sub)
    {
        ShowSettings(welcome: false, page);
        _settingsWindow?.ShowSubpage(page, sub);
    }

    /// <summary>空闲回收（G2）：设置窗藏着就真的关掉、丢掉引用；再开时重建。</summary>
    private void ReleaseSettingsIfHidden()
    {
        if (_settingsWindow is { IsClosed: false } window && !window.AppWindow.IsVisible)
        {
            _settingsWindow = null;
            window.Release();
            Log.Info("settings.released");
        }
    }

    public void ShowShortcutsSheet()
    {
        ShowSettings(welcome: false, "hotkeys");
        _settingsWindow?.ShowShortcutsSheet();
    }

    /// <summary>关掉设置窗（内存探针、自动更新重启前用）。</summary>
    public void CloseSettings()
    {
        try
        {
            // 同用户点 ×：藏起来，空闲两分钟后真的放掉（PLAN-v26 G2；以前 R34 移到屏幕外一直留着，关掉两分钟后还多约 10 MB）
            if (_settingsWindow is { } window)
            {
                window.AppWindow.Hide();
                IdleReclaimer.Schedule();
            }
        }
        catch
        {
            // 已经隐藏的跳过。
        }
    }

    /// <summary>quiet：不弹轻提示（主界面里切，结果就在格子上，PLAN-v10 §5）。</summary>
    public void ToggleCopyTranslate(bool quiet = false)
    {
        SettingsService.Current.CopyTranslate = !SettingsService.Current.CopyTranslate;
        SettingsService.Save();
        if (!quiet)
        {
            var on = SettingsService.Current.CopyTranslate;
            NoticeHost.Show(on ? T("已开启复制即译") : T("已关闭复制即译"), on ? T("复制文字后会弹出翻译") : string.Empty, NoticeTone.Normal,
                new NoticeAction(T("撤销"), () => ToggleCopyTranslate()));
        }
    }

    /// <summary>暂停记录选了时长（15 分钟 / 1 小时）时到点恢复的计时和那一刻（UTC）；手动恢复、再暂停时取消（PLAN-v40 R202，mac clipboardResume）。</summary>
    private CancellationTokenSource? _clipboardResume;
    private DateTime? _clipboardResumeAt;

    /// <summary>
    /// 暂停 / 恢复记录剪贴板（托盘、启动器）：不存盘，重启后自动恢复记录（免得忘了关）。没暂停时 = 暂停到手动恢复；暂停着时 = 恢复，
    /// 「撤销」接着暂停到原来那一刻（定时暂停没到点的话，mac togglePauseRecording）。
    /// </summary>
    public void TogglePauseClipboard(bool quiet = false)
    {
        if (Clipboard is not { } clipboard || !Features.IsOn(Feature.Clipboard))
        {
            return;
        }

        if (!clipboard.Paused)
        {
            PauseClipboard(null, quiet);
            return;
        }

        TimeSpan? remaining = _clipboardResumeAt is { } at && at > DateTime.UtcNow ? at - DateTime.UtcNow : null;
        SetClipboardPaused(false);
        if (!quiet)
        {
            NoticeHost.Show(T("已恢复记录剪贴板"), string.Empty, NoticeTone.Normal, new NoticeAction(T("撤销"), () => PauseClipboard(remaining)));
        }
    }

    /// <summary>
    /// 暂停一段（托盘「暂停记录剪贴板 ▸ 15 分钟 / 1 小时 / 直到我恢复」，PLAN-v40 R202，mac 8dc4b540 U6 pauseRecording(for:)）：到点自己恢复、顶部说一声。
    /// duration 是 null = 直到恢复。
    /// </summary>
    public void PauseClipboard(TimeSpan? duration, bool quiet = false)
    {
        if (Clipboard is null || !Features.IsOn(Feature.Clipboard))
        {
            return;
        }

        SetClipboardPaused(true);
        _clipboardResume?.Cancel();
        _clipboardResume = null;
        _clipboardResumeAt = null;
        if (duration is { } span)
        {
            var at = DateTime.UtcNow + span;
            _clipboardResumeAt = at;
            _clipboardResume = new CancellationTokenSource();
            _ = ResumeClipboardAtAsync(at, _clipboardResume.Token);
        }

        if (quiet)
        {
            return;
        }

        var detail = _clipboardResumeAt is { } resumes
            ? T("复制的内容不进历史，{0:t} 自动恢复", resumes.ToLocalTime())
            : T("复制的内容不进历史，再点一次恢复");
        NoticeHost.Show(T("已暂停记录剪贴板"), detail, NoticeTone.Normal, new NoticeAction(T("撤销"), () =>
        {
            if (Clipboard?.Paused == true)
            {
                SetClipboardPaused(false);
            }
        }));
    }

    /// <summary>暂停记录的几处一起设（采集、托盘图标）：暂停时清掉「忽略下一次复制」，恢复时取消到点恢复的计时（mac setRecordingPaused）。</summary>
    private void SetClipboardPaused(bool paused)
    {
        if (Clipboard is not { } clipboard)
        {
            return;
        }

        clipboard.Paused = paused;
        if (paused)
        {
            clipboard.SkipsNextCopy = false;
        }
        else
        {
            _clipboardResume?.Cancel();
            _clipboardResume = null;
            _clipboardResumeAt = null;
        }

        Tray.Refresh();
    }

    /// <summary>
    /// 到点恢复。mac 用连续时钟（睡着的时间也算：合上盖子一小时，醒来就该恢复了）；Windows 的计时器睡眠时不走，所以按墙上的时间、
    /// 每分钟最多看一次，醒来时（WM_POWERBROADCAST）另外当场看一次（ResumeClipboardIfDue）。
    /// </summary>
    private async Task ResumeClipboardAtAsync(DateTime at, CancellationToken token)
    {
        try
        {
            while (DateTime.UtcNow < at)
            {
                var wait = Math.Clamp((at - DateTime.UtcNow).TotalMilliseconds, 1, 60_000);
                await Task.Delay(TimeSpan.FromMilliseconds(wait), token);
            }
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || Clipboard?.Paused != true)
        {
            return;
        }

        SetClipboardPaused(false);
        NoticeHost.Show(T("已恢复记录剪贴板"), T("暂停的时间到了"), NoticeTone.Normal);
    }

    /// <summary>醒来时当场看一眼定时暂停到点没有（PLAN-v40 C6）：睡着的时间也算，到了就恢复，不等每分钟那一下。</summary>
    private void ResumeClipboardIfDue()
    {
        if (_clipboardResumeAt is { } at && DateTime.UtcNow >= at && Clipboard?.Paused == true)
        {
            SetClipboardPaused(false);
            NoticeHost.Show(T("已恢复记录剪贴板"), T("暂停的时间到了"), NoticeTone.Normal);
        }
    }

    /// <summary>「忽略下一次复制」（托盘「暂停记录剪贴板 ▸」第一项、启动器，PLAN-v40 R202，mac toggleSkipNextCopy）：要复制一条密码时用，复制完自己恢复；再点一次取消。</summary>
    public void ToggleSkipNextCopy()
    {
        if (Clipboard is not { } clipboard || !Features.IsOn(Feature.Clipboard) || clipboard.Paused)
        {
            return;
        }

        clipboard.SkipsNextCopy = !clipboard.SkipsNextCopy;
        if (!clipboard.SkipsNextCopy)
        {
            NoticeHost.Show(T("照常记录剪贴板"), string.Empty, NoticeTone.Normal);
            return;
        }

        NoticeHost.Show(T("下一次复制不记录"), T("复制一次之后照常记录"), NoticeTone.Normal,
            new NoticeAction(T("撤销"), () => clipboard.SkipsNextCopy = false));
    }

    public void OpenClipboard()
    {
        if (!Features.IsOn(Feature.Clipboard))
        {
            NoticeHost.Show(T("剪贴板已关闭"), T("到 设置 › 通用 › 功能 里打开"), NoticeTone.Warning,
                NoticeActions.AppSettings("general"));
            return;
        }

        OverlayHost.Show(OverlayKind.Clipboard);
    }

    private void ApplyFeatures()
    {
        if (Clipboard is { } clipboard)
        {
            clipboard.Suspended = !Features.IsOn(Feature.Clipboard);
            if (clipboard.Suspended)
            {
                clipboard.SkipsNextCopy = false;
            }
        }

        if (!Features.IsOn(Feature.Clipboard))
        {
            PasteQueueHost.StopQuietly();
        }

        Tray.Refresh();

        Log.Info(
            "features " + string.Join(
                ' ',
                Enum.GetValues<Feature>().Select(feature => $"{Features.Key(feature)}={Features.IsOn(feature)}")));

        if (Features.IsOn(Feature.Screenshot))
        {
            ShotHistory.Instance?.ScheduleText();
        }
        else
        {
            DelayedShot.Cancel();
            PinHost.CloseAll();
            ShotHistoryWindow.CloseIfOpen();
            LongAnnotateWindow.CloseIfOpen();
        }

        var clipMode = new ClipPanelMode(Features.IsOn(Feature.Clipboard), false);
        if (clipMode != _clipMode)
        {
            _clipMode = clipMode;
            OverlayHost.HideKind(OverlayKind.Clipboard);
        }

        if (!Features.IsOn(Feature.Translate))
        {
            TranslateHost.Hide(restoreForeground: false);
        }

        MouseButtonsHost.Apply();
        WhatsNewHost.TouchPlugins();
    }

    internal static void ScheduleBackup()
    {
        ScreenshotOutput.PurgeStaleTemp(DateTime.UtcNow);
        var directory = Paths.DataDirectory;

        if (Recovery.Needed is not null)
        {
            return;
        }
        string? dailyPath = null;
        SettingsArchive? archive = null;
        var daily = SettingsService.Current.DailyBackup;
        var copyFolder = daily ? SettingsService.Current.BackupCopyFolder : null;
        try
        {
            dailyPath = daily ? ArchiveService.DailyPathIfMissing() : null;
            if (dailyPath is not null)
            {
                archive = ArchiveService.Build(Enum.GetValues<ArchiveSection>(), password: null);
            }
            else if (daily)
            {
                ArchiveService.DailyProblem = null;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"backup.snapshot-failed {ex.GetType().Name}");
            ArchiveService.DailyProblem = T("没能备份：内容编不出来");
        }

        _ = Task.Run(() =>
        {
            try
            {
                Backup.Run(directory, DateTime.Now);
                if (dailyPath is not null && archive is not null)
                {
                    ArchiveService.DailyProblem = ArchiveService.WriteDaily(dailyPath, archive) is null
                        ? T("没能备份：写不进数据目录（盘满了，或者文件被占着）")
                        : null;
                }

                if (!string.IsNullOrEmpty(copyFolder))
                {
                    ArchiveService.CopyProblem = ArchiveService.CopyLatestDaily(copyFolder);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"backup.task-failed {ex.GetType().Name}");
            }
        });
    }

    public void ShowNotice(string title, string detail, NoticeTone tone = NoticeTone.Normal)
        => NoticeHost.Show(title, detail, tone);

    public void PrepareForUninstall()
    {
        Log.Info("uninstall.prepare");
        Clipboard?.Stop();
        Clipboard = null;
        HotKeyBlocker.Stop();
        HotKeys.UnregisterAll();
        Tray.Remove();
        Log.Shutdown();
    }

    public void Exit(bool installUpdate = false, bool relaunch = false)
    {
        Log.Info("app.exit");
        FinishSession(installUpdate);
        HotKeyBlocker.Stop();
        HotKeys.UnregisterAll();
        Tray.Remove();
        if (relaunch)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Paths.ExecutablePath, "--restarted")
                {
                    UseShellExecute = false,
                });
            }
            catch (Exception ex)
            {
                // 起不来就只退出：用户自己再打开也一样（同 mac 起不了那个 sh 就不退——这里已经收尾到一半，退干净更稳）
                Log.Warn($"app.relaunch-failed {ex.GetType().Name}");
            }
        }

        Application.Current.Exit();

        // REVIEW R53：Application.Exit 关窗时总会漏掉一扇（预建的浮层，或者显式关了浮层以后是撑生命周期的 _keeper），
        // 消息循环不结束，进程带着互斥量留在后台：安装程序的 --quit 等不到它退，下次启动也被转发给这个没界面的进程。
        // 上面该收尾的都做完了，2 秒后还在就直接结束本进程。
        // ponytail: 没找到漏关的根因；以后 Application.Exit 能可靠退出了，这个兜底就不会触发。
        var fallback = new Thread(() =>
        {
            Thread.Sleep(2000);
            Log.Warn("app.exit-forced");
            Environment.Exit(0);
        })
        {
            IsBackground = true,
            Name = "KittyTools.ExitFallback",
        };
        fallback.Start();
    }

    /// <summary>
    /// 退出前的收尾（托盘退出、装完更新重启、关机 / 注销都走这里）：录着的录屏 / 录音先停下保存（第四轮体检 E23），
    /// 提交撤销栈里的删除，开着「退出时清空」就清普通历史（收藏、片段、收藏夹里的不清，mac）。都是同步的，做完才返回。
    /// installUpdate：把后台下好的更新装上（PLAN-v11 F7）；关机 / 注销时不装（装到一半被系统结束会留下半新半旧的文件）。
    /// </summary>
    private void FinishSession(bool installUpdate)
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        if (_settingsWindow is { IsClosed: false } settingsWindow)
        {
            settingsWindow.RememberLastPage();
        }

        try
        {
            if (RecordingHost.IsRecording)
            {
                Log.Info("record.exit-stop");
                RecordingHost.Stop();
            }

            if (AudioHost.IsRecording)
            {
                Log.Info("audio.exit-stop");
                AudioHost.Stop();
            }
        }
        catch (Exception ex)
        {
            Log.Error("record.exit-stop-failed", ex);
        }

        Clipboard?.CommitDeletion();
        if (SettingsService.Current.ClipboardClearOnQuit && Clipboard?.Store is { } quitting)
        {
            Log.Info($"clipboard.cleared-on-quit count={quitting.ClearOrdinary()}");
        }
    }

    private bool _finished;

    private void OnHiddenMessage(uint msg, Windows.Win32.Foundation.WPARAM wParam, Windows.Win32.Foundation.LPARAM lParam)
    {
        const uint WmWtsSessionChange = 0x02B1;
        const uint WmPowerBroadcast = 0x0218;
        const uint WmDisplayChange = 0x007E;
        const uint WmTimeChange = 0x001E;
        ShellLog.OnMessage(msg, wParam.Value);
        if (msg == PInvoke.WM_HOTKEY)
        {
            // 临时 Esc（录屏倒数、延时截图倒数、录音待录条、指针停着的角落卡和晾衣绳，叠成一摞交给最后挂的那个，PLAN-v43 R229）
            if (EscapeKey.Handle((int)wParam.Value))
            {
                return;
            }

            // 指针停在角落缩略图上时临时挂的 Ctrl+C / Ctrl+S（PLAN-v26 S5；它的 Esc 在上面那一摞里）。
            if (ScreenshotCard.HandleKey((int)wParam.Value))
            {
                return;
            }

            // 指针停在晾衣绳的一张卡上时临时挂的 Ctrl+C / Ctrl+S / 空格 / ⌫ / Delete / Ctrl+Z（PLAN-v35 D4、PLAN-v42；它的 Esc 在上面那一摞里）
            if (Clothesline.HandleKey((int)wParam.Value))
            {
                return;
            }

            // 长截图期间 Enter 是临时注册的（第三版 §7；Esc 走 EscapeKeyWatch，PLAN-v11 M13）。
            if (ScrollingCapture.Active && (int)wParam.Value == ScrollingCapture.EnterId)
            {
                ScrollingCapture.Complete();
                return;
            }

            HotKeys.OnHotKey((int)wParam.Value);
        }
        else if (msg == PInvoke.WM_CLIPBOARDUPDATE)
        {
            Clipboard?.OnClipboardUpdate();
        }
        else if (msg == PInvoke.WM_ENDSESSION && wParam.Value != 0)
        {
            // 关机 / 注销：这条消息处理完系统随时会结束进程，Exit() 走不到（第四轮体检 E5）。收尾同步做完再返回；
            // WM_QUERYENDSESSION 交给 DefWindowProc（同意结束），不拦关机。
            Log.Info($"app.end-session flags=0x{lParam.Value:x}");
            FinishSession(installUpdate: false);
        }
        else if (msg == Tray.CallbackMessage)
        {
            Tray.OnCallback(msg, wParam, lParam);
        }
        else if (msg == WmWtsSessionChange)
        {
            if (wParam.Value == 7)
            {
                StopRecordingForSession(locking: true);
                if (SettingsService.Current.ClipboardClearOnLock && Clipboard?.Store is { } locked)
                {
                    OverlayHost.Hide(restoreForeground: false);
                    Log.Info($"clipboard.cleared-on-lock count={locked.ClearOrdinary()}");
                }

                TranslateCoordinator.ForgetCache();
                ScheduleBackup();
            }
            else if (wParam.Value == 8)
            {
                RecordCamera.Resume();
                ScheduleBackup();
                WinVHook.Refresh();
            }
        }
        else if (msg == WmDisplayChange)
        {
            ScreenshotSession.DisplaysChanged();
            RecordingCountdown.DisplaysChanged();
            RecordingHost.DisplaysChanged();
            NoticeHost.DisplaysChanged();
        }
        else if (msg == 0x001A /* WM_SETTINGCHANGE */)
        {
            Tray.Refresh();
            if (wParam.Value == 0x002F /* SPI_SETWORKAREA */)
            {
                NoticeHost.DisplaysChanged();
            }
            else if (wParam.Value == 0x1043 /* SPI_SETCLIENTAREAANIMATION */)
            {
                Motion.Refresh();
            }
        }
        else if (msg == WmPowerBroadcast && wParam.Value is 7 or 0x12)
        {
            if (wParam.Value == 7 && SessionLock.IsLocked() != true)
            {
                RecordCamera.Resume();
            }

            ScheduleBackup();
            ResumeClipboardIfDue();
            WinVHook.Refresh();
        }
        else if (msg == WmPowerBroadcast && wParam.Value == 4)
        {
            StopRecordingForSession(locking: false);
        }
    }

    /// <summary>
    /// 锁屏 / 睡眠：录屏停止并保存（第四版）。录音照 mac（PLAN-v9 R11）：睡眠一律停；锁屏时只录麦克风的照录
    /// （会议录音常常录到锁屏），录了系统声音的停（mac 录系统声音走录屏管线，锁屏就断）。
    /// 暂停着的不停（PLAN-v52，mac keepsPaused，拍板 Q2）：什么都没在录，回来接着录；录屏的摄像头停掉（没人在看时灯不亮着），
    /// 小窗画占位，继续、解锁、醒来时再开。倒数中就是取消（同 mac：不在锁屏界面上开录）。
    /// </summary>
    private static void StopRecordingForSession(bool locking)
    {
        RecordingCountdown.Cancel();
        // 原因同 mac（「锁屏时已自动停止」「睡眠前已自动停止」），提示是「已保存已录的部分」
        var reason = locking ? T("锁屏时已自动停止") : T("睡眠前已自动停止");
        if (RecordingHost.IsPaused)
        {
            RecordCamera.Suspend();
        }
        else if (RecordingHost.IsRecording)
        {
            Log.Info("record.session-stop");
            RecordingHost.StopFor(reason);
        }

        if (AudioHost.IsRecording && !AudioHost.IsPaused && (!locking || AudioHost.RecordsSystemAudio))
        {
            Log.Info("audio.session-stop");
            AudioHost.StopFor(reason);
        }
    }

    private void OnHotKey(string action)
    {
        if (!Features.IsOnFor(action))
        {
            return;
        }

        if (LeavesOpener(action))
        {
            return;
        }

        if (HotKeys.CurrentPress is not null)
        {
            Log.Info($"hotkey.pressed {action} keys={HotKeys.ShortcutFor(action) ?? "-"}");
        }
        else
        {
            Log.Info($"app.action {action}");
        }

        WhatsNewHost.Touch(action);

        switch (action)
        {
            case HotKeyActions.Clipboard:
                OverlayHost.Toggle(OverlayKind.Clipboard);
                break;
            case HotKeyActions.SelectionTranslate:
                TranslateHost.ShowSelection(HotKeys.CurrentPress);
                break;
            case HotKeyActions.InputTranslate:
                TranslateHost.ToggleInput(HotKeys.CurrentPress);
                break;
            case HotKeyActions.ScreenshotTranslate:
                ScreenshotSession.Start(ScreenshotMode.Translate);
                break;
            case HotKeyActions.Screenshot:
                ScreenshotSession.Start(ScreenshotMode.Capture);
                break;
            case HotKeyActions.ScreenshotLast:
                ScreenshotSession.StartLast();
                break;
            case HotKeyActions.DelayedScreenshot:
                DelayedShot.Toggle();
                break;
            case HotKeyActions.Record:
                RecordingHost.Toggle();
                break;
            case HotKeyActions.Ocr:
                ScreenshotSession.Start(ScreenshotMode.Ocr);
                break;
            case HotKeyActions.ShotHistory:
                ShotHistoryWindow.ShowWindow();
                break;
            case HotKeyActions.Clothesline:
                Clothesline.Toggle();
                break;
            case HotKeyActions.TranslateReplace:
                TranslateHost.TranslateAndReplace();
                break;
            case HotKeyActions.Audio:
                AudioHost.Toggle();
                break;
            case HotKeyActions.RecordPause:
                RecordingHost.TogglePauseAny();
                break;
            case HotKeyActions.PinClipboard:
                _ = PinHost.PinClipboardAsync();
                break;
            case HotKeyActions.Home:
                HomePanel.Toggle();
                break;
            case HotKeyActions.PasteNext:
                PasteQueueHost.PasteNext();
                break;
        }
    }

    internal void RunAction(string action) => OnHotKey(action);

    /// <summary>
    /// 托盘菜单、主界面开着时按的快捷键：收起它、把前台还给原来的窗口，再从头做这一下（交回 true）；都没开着是 false。
    /// 从主界面点的，它已经收了；菜单开着时按截图家族、录屏不收菜单（OnHotKey 里写了为什么）。
    /// </summary>
    private bool LeavesOpener(string action)
    {
        if (action != HotKeyActions.Home && HomePanel.IsVisible)
        {
            HomePanel.Hide(restoreForeground: true);
            Settled(action, () => OnHotKey(action));
            return true;
        }

        return TrayMenu.IsOpen && action is not (HotKeyActions.Screenshot or HotKeyActions.ScreenshotLast or
                   HotKeyActions.ScreenshotTranslate or HotKeyActions.Ocr or HotKeyActions.Record) &&
               TrayMenu.CloseThen(() =>
               {
                   Foreground.Restore(HotKeyBlocker.FrontBefore);
                   Settled(action, () => OnHotKey(action));
               });
    }

    /// <summary>
    /// 托盘菜单、主界面收了、前台还给原来的窗口之后再做 run：要拍屏幕的等菜单 / 面板从屏上退掉（系统菜单选中项的淡出约 0.25 s），免得拍进冻结帧；
    /// 要读、要粘那扇窗口的等它接住焦点；别的当场做。
    /// </summary>
    internal static async void Settled(string action, Action run)
    {
        var wait = action switch
        {
            HotKeyActions.Screenshot or HotKeyActions.ScreenshotLast or HotKeyActions.Ocr or HotKeyActions.ScreenshotTranslate => 300,
            HotKeyActions.Record when !RecordingHost.IsRecording => 300,
            HotKeyActions.SelectionTranslate or HotKeyActions.TranslateReplace or HotKeyActions.PasteNext => 180,
            _ => 0,
        };
        if (wait > 0)
        {
            await Task.Delay(wait);
        }

        run();
    }

    private void OnSettingsChanged()
    {
        var signature = HotKeySignature(SettingsService.Current);
        if (signature != _hotKeySignature)
        {
            RegisterHotKeys();
        }

        var blocks = string.Join('\n', SettingsService.Current.HotKeyBlockedApps) + "\n" + SettingsService.Current.HotKeyBlockFullscreen;
        if (blocks != _blockSignature)
        {
            _blockSignature = blocks;
            HotKeyBlocker.Refresh();
        }

        MouseButtonsHost.Apply();

        var appearance = AppearanceSignature(SettingsService.Current);
        var features = FeatureSignature();
        if (appearance != _appearanceSignature)
        {
            _appearanceSignature = appearance;
            _featureSignature = features;
            Theme.ApplyAccent();
            ApplyFeatures();
            _settingsWindow?.RefreshTheme();
        }
        else
        {
            if (features != _featureSignature)
            {
                _featureSignature = features;
                ApplyFeatures();
            }

            _settingsWindow?.MarkStale();
        }

        TranslateHost.ApplyCopyTranslate();
    }

    private static string AppearanceSignature(Settings settings) => settings.Theme + "|" + settings.Accent;

    private static string FeatureSignature()
        => string.Concat(Enum.GetValues<Feature>().Select(feature => Features.IsOn(feature) ? '1' : '0'));

    private void RegisterHotKeys()
    {
        HotKeys.RegisterAll(SettingsService.Current);
        _hotKeySignature = HotKeySignature(SettingsService.Current);
    }

    private static string HotKeySignature(Settings settings)
        => string.Join(
            '|',
            Enum.GetValues<Feature>().Select(feature => $"{feature}:{Features.IsOn(feature)}")
                .Concat(settings.HotKeys
                    .OrderBy(hotkey => hotkey.Action, StringComparer.Ordinal)
                    .Select(hotkey => $"{hotkey.Action}:{hotkey.Modifiers}:{hotkey.VirtualKey}"))
                .Append($"winv:{settings.ClipboardWinV}"));
}
