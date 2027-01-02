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
    private bool? _autoCheck;

    /// <summary>上次照着办的「抢先体验」（PLAN-v35 D5）：存设置后比它看拨没拨。</summary>
    private bool _earlyAccess;

    /// <summary>剪贴板面板上次按哪两个开关呼出的样子（PLAN-v29 C1）：两个开关有一个变了就收起面板。</summary>
    private ClipPanelMode _clipMode;

    /// <summary>上次看时开着的、有数据要同步的功能（PLAN-v29 G8）：打开其中一个就马上同步一轮。</summary>
    private HashSet<Feature> _syncedOn = new();

    public static ShellRuntime? Instance { get; private set; }

    public HotKeyManager HotKeys { get; } = new();

    public ClipboardService? Clipboard { get; private set; }

    public static ShellRuntime Start()
    {
        var runtime = new ShellRuntime();
        Instance = runtime;
        IdleReclaimer.Register(runtime.ReleaseSettingsIfHidden);
        IdleReclaimer.Register(PaddleOcr.Release);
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
                Clipboard.SkippedNext += () => NoticeHost.ShowWith(T("这一次复制没有记录"), T("之后照常记录"), NoticeTone.Normal, Glyphs.Hide, null);
                // 自检用：不记剪贴板（同步冒烟、内存探针这类不该把用户此刻复制的东西录进测试库）。
                Clipboard.Paused = Paths.IsTestProfile && Environment.GetCommandLineArgs()
                    .Contains("--clipboard-paused", StringComparer.OrdinalIgnoreCase);
                // 翻译历史和生词本用同一个库（第三版 §3.1）。
                TranslationHistory.Start(database);
                LauncherFavorites.Start(database);
                // 截图历史（PLAN-v8）：同一个库的 shots 表，图在 <数据目录>\shots\。
                ShotHistory.Start(database, DispatcherQueue.GetForCurrentThread()!);
                // 晾衣绳上次挂着的挂回去（PLAN-v42 R217，mac 4e49d698 跨重启）：不出来、不摇
                Clothesline.Restore();
                // 同步（第五版）：本机编号、账本和执行层。
                var syncDevice = SyncDevice.Start(database);
                var syncLedger = SyncLedger.Start(database);
                // 设置的两本账（PLAN-v21）：要在第一轮同步之前起来
                SettingsSyncState.Start(syncLedger, DispatcherQueue.GetForCurrentThread()!);
                // 开着同步就马上合一轮；定时器由 Syncer 自己开 / 停（设置里后来才打开也会转起来）。
                _ = Syncer.Start(syncDevice, syncLedger, DispatcherQueue.GetForCurrentThread()!).RoundAsync();
                // 图片的后台识字排队（第三版 §5）。
                OcrQueue.Start(DispatcherQueue.GetForCurrentThread()!);
                // 打关键词展开片段（PLAN-v26 C5）：片段的关键词一变就重看要不要听键盘
                if (ClipboardService.Instance?.Store is { } snippetStore)
                {
                    snippetStore.Changed += SnippetTyping.Refresh;
                }

                SnippetTyping.Refresh();
            }
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.start-failed", ex);
            NoticeHost.Show(T("剪贴板历史用不了"), T("数据库打不开，其它功能不受影响"), NoticeTone.Error);
        }

        // 便签（PLAN-v13）：单独的库，和剪贴板的库互不相干——那边打不开这边照样起。数据层不跟着功能开关走。
        // R72：便签起不来（某块屏算出怪值、一张坏图……）不能让整个 App 每次启动都退出，那样连设置都打不开、关不掉它。
        try
        {
            NotesHost.Start(DispatcherQueue.GetForCurrentThread()!);
        }
        catch (Exception ex)
        {
            Log.Error("notes.start-failed", ex);
            NoticeHost.Show(T("便签这次用不了"), T("启动时出了错，其它功能不受影响"), NoticeTone.Error);
        }

        // 每日备份：启动时、锁屏 / 解锁、睡眠唤醒各看一眼今天备过没有（不另加定时器）。
        ScheduleBackup();

        TranslateServiceStore.Start(SettingsService.Current);
        TranslateHost.Initialize();
        if (Clipboard is not null)
        {
            LauncherUsageStore.Start(Clipboard.Database);
        }

        var catalog = AppCatalog.Start();
        // 自检（PLAN-v27 B1）：等这一轮应用扫完，几个系统工具的词各搜一次，日志记第一条是谁（launcher.apps-probe），不弹界面
        if (Environment.GetCommandLineArgs().Contains("--launcher-apps-probe", StringComparer.OrdinalIgnoreCase))
        {
            void Probe()
            {
                // 启动时先用缓存发的那一次不算（缓存是旧版本扫的名字）
                if (!catalog.HasScanned)
                {
                    return;
                }

                catalog.Changed -= Probe;
                foreach (var word in new[]
                         {
                             "cmd", "命令提示符", "command prompt", "powershell", "pwsh", "wt", "terminal", "regedit", "taskmgr",
                             "control", "msconfig", "services", "explorer", "calc", "paint", "notepad",
                         })
                {
                    var hits = LauncherMatch.Rank(catalog.Apps, word);
                    // 日志可记 Title：--apps-probe 才跑，拿固定的词查这台电脑的应用列表
                    // 日志可记 Subtitle：同上
                    Log.Info($"launcher.apps-probe word={word} hits={hits.Count} first={(hits.Count > 0 ? hits[0].Title : "none")} " +
                             $"subtitle={(hits.Count > 0 ? hits[0].Subtitle : string.Empty)}");
                }

                Log.Info($"launcher.apps-probe total={catalog.Apps.Count}");
            }

            catalog.Changed += Probe;
            catalog.Rescan();
        }

        LauncherModel.Start();
        // 提醒（PLAN-v12 N6）：起停跟着功能开关（ApplyFeatures）。
        if (Features.IsOn(Feature.Reminders))
        {
            // R72：同便签，提醒起不来不挡整个 App。
            try
            {
                ReminderCenter.Start();
            }
            catch (Exception ex)
            {
                Log.Error("reminder.start-failed", ex);
                NoticeHost.Show(T("提醒这次用不了"), T("启动时出了错，其它功能不受影响"), NoticeTone.Error);
            }
        }

        // 保持唤醒（插件，PLAN-v20 K1）：添加了才跑；起停跟着 ApplyFeatures
        if (Features.IsOn(Feature.KeepAwake))
        {
            KeepAwakeHost.Start();
        }

        // 睡眠关蓝牙、平滑滚动（插件，PLAN-v31）：添加了才跑；起停跟着 ApplyFeatures
        BluetoothSnoozeHost.Apply();
        SmoothScrollHost.Apply();
        // 资源管理器右键（插件，PLAN-v33）：添加了写菜单（先问一次系统 tar），没添加删掉上次留下的
        ExplorerMenuHost.Apply();
        // 其他 App 发来的提示（PLAN-v45）：开着时登记 kittytools:// 网址，关着删掉上次留下的
        PublicLinks.Apply();
        // 窗口布局、窗口切换器（插件，PLAN-v55）：添加了才看放大镜和键盘布局、才记窗口用过的先后；快捷键注册不注册在 HotKeyManager
        WindowLayoutHost.Apply();
        WindowSwitcherHost.Apply();

        // App 快捷键（插件，PLAN-v32）：添加了才听键盘；起停跟着 ApplyFeatures
        if (Features.IsOn(Feature.AppShortcuts))
        {
            AppShortcutsHost.Start();
        }

        HiddenWindow.Message += OnHiddenMessage;
        Tray.Add();
        // 托盘图标跟着录制 / 暂停记录换（PLAN-v11 F9），跟着图标样式、有新版本换（PLAN-v54）
        RecordingHost.Changed += Tray.Refresh;
        AudioHost.Changed += Tray.Refresh;
        SettingsService.Changed += Tray.Refresh;
        UpdateService.Changed += Tray.Refresh;
        // 顶部胶囊的活动（PLAN-v34）：听录屏录音、设置的变化，按设置起正在播放
        NoticeHost.StartActivities();
        HotKeys.Pressed += OnHotKey;
        _clipMode = new ClipPanelMode(Features.IsOn(Feature.Clipboard), Features.IsOn(Feature.Snippets));
        _syncedOn = SyncedFeaturesOn();
        // 启动器每条命令的快捷键（PLAN-v18 L3）
        HotKeys.CommandPressed += command =>
        {
            WindowSwitcherHost.Close();
            LauncherCommandKeys.Run(command);
        };
        RegisterHotKeys();
        // 脚本每读完一遍，它们的快捷键跟着来的、走的换；给脚本录过快捷键、还没读过（启动器还没打开过）时现在就在后台读
        ScriptLibrary.Changed += HotKeys.ReregisterIfCommandsChanged;
        // 给应用设的快捷键（PLAN-v69）：应用目录扫完一遍，装上、卸掉的跟着换
        catalog.Changed += HotKeys.ReregisterIfCommandsChanged;
        if (!ScriptLibrary.IsLoaded &&
            SettingsService.Current.LauncherCommandHotKeys?.Keys.Any(id => id.StartsWith("script:", StringComparison.Ordinal)) == true)
        {
            ScriptLibrary.Refresh();
        }

        // 按应用停用快捷键（PLAN-v17）：前台一变按名单注销 / 注册
        HotKeyBlocker.Start();
        // 鼠标中键、侧键当快捷键（PLAN-v56）：设了才接
        MouseButtonsHost.Apply();
        SettingsService.Changed += OnSettingsChanged;
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        UpdateService.Initialize(dispatcher!);
        _autoCheck = SettingsService.Current.AutoCheckUpdates;
        _earlyAccess = SettingsService.Current.UpdateEarlyAccess;
        UpdateService.Configure(SettingsService.Current.AutoCheckUpdates);
        // 第二次启动：打开主界面（PLAN-v10 §5，以前是打开设置）。
        SingleInstance.StartServer(() =>
            dispatcher?.TryEnqueue(HomePanel.ShowAtCursor));
        // 这次是资源管理器右键起的：管道开了（别的几样会转进来）再交那一样，攒成一批
        ExplorerMenuHost.ReceivePending();
        // 这次是公开网址起的：同上
        PublicLinks.ReceivePending();

        Log.Info("shell.ready");
        ShellLog.Start(dispatcher!);
        Theme.VerifyThemeResources();

        // 上次录到一半的文件（第四版闪退恢复）。
        // 上次截图 / 录屏时藏了桌面图标、没来得及显示回来（闪退、被结束）：先显示回来（PLAN-v11 F6）。
        DesktopIcons.RecoverAfterCrash();
        _ = RecordingSaves.RecoverAsync();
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
            if (Features.IsOn(Feature.Clipboard) || Features.IsOn(Feature.Snippets) || Features.IsOn(Feature.Launcher))
            {
                OverlayHost.Prewarm();
            }

            if (Features.IsOn(Feature.Launcher))
            {
                LauncherModel.Instance?.Prewarm();
            }

            if (Features.IsOn(Feature.Translate))
            {
                TranslateHost.Prewarm();
            }
        });

        if (MemoryProbe.Requested)
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(MemoryProbe.Run);
        }
        // 调试用：满屏测试图案窗口（PLAN-v6 §0：录屏验证只录它）。发布版也保留，方便验收。
        if (Environment.GetCommandLineArgs().Contains("--test-pattern", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(TestPatternWindow.Show);
        }

        // 调试用：开测试图案、录 N 秒、关窗；只录自己的窗口。发布版也保留，方便验收。
        var recordTestArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--record-test=", StringComparison.OrdinalIgnoreCase));
        if (recordTestArg is not null && int.TryParse(recordTestArg["--record-test=".Length..], out var testSeconds))
        {
            var fpsArg = Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith("--record-fps=", StringComparison.OrdinalIgnoreCase));
            if (fpsArg is not null && int.TryParse(fpsArg["--record-fps=".Length..], out var testFps))
            {
                SettingsService.Current.RecordFps = Math.Clamp(testFps, RecorderRules.MinFps, RecorderRules.MaxFps);
            }

            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                // 自检产物只写临时目录，不碰用户设置的保存位置。
                SettingsService.Current.RecordDirectory = Path.Combine(Path.GetTempPath(), "kitty-v6-record");
                if (Environment.GetCommandLineArgs().Contains("--record-no-audio", StringComparer.OrdinalIgnoreCase))
                {
                    SettingsService.Current.RecordSystemSound = false;
                    SettingsService.Current.RecordMicrophone = false;
                }

                TestPatternWindow.Show();
                await Task.Delay(1200);
                // PLAN-v66 R391：--record-size=1235x801 先把图案窗改成这么大再录（宽高是奇数的窗口不该走缩放）
                var sizeArg = Environment.GetCommandLineArgs()
                    .FirstOrDefault(arg => arg.StartsWith("--record-size=", StringComparison.OrdinalIgnoreCase))?["--record-size=".Length..].Split('x');
                if (sizeArg is { Length: 2 } && int.TryParse(sizeArg[0], out var patternWidth) && int.TryParse(sizeArg[1], out var patternHeight))
                {
                    TestPatternWindow.Resize(patternWidth, patternHeight);
                    await Task.Delay(600);
                }

                var handle = TestPatternWindow.Handle;
                if (handle != IntPtr.Zero)
                {
                    RecordingHost.StartWindow(handle);
                    TestPatternWindow.Activate();
                }
                else
                {
                    RecordingHost.StartRegion(TestPatternWindow.PrimaryBounds());
                }

                RecordCamera.ToggleForProbe();
                var effects = Environment.GetCommandLineArgs()
                    .Contains("--record-effects", StringComparer.OrdinalIgnoreCase);
                var resizeTest = Environment.GetCommandLineArgs()
                    .Contains("--record-resize", StringComparer.OrdinalIgnoreCase);
                // R24：第 20–40 秒停掉提示音，看静音 20 秒之后音画还对不对得上（要 --record-test ≥ 45）。
                var silenceTest = Environment.GetCommandLineArgs()
                    .Contains("--sync-silence", StringComparer.OrdinalIgnoreCase) && testSeconds >= 45;
                // PLAN-v26 V4：--record-pause=<第几秒>,<停几秒>，中途暂停一段再继续，看暂停前后音画差是不是一样、文件时长不含暂停
                var pauseArg = Environment.GetCommandLineArgs()
                    .FirstOrDefault(arg => arg.StartsWith("--record-pause=", StringComparison.OrdinalIgnoreCase))?["--record-pause=".Length..].Split(',');
                var pauseAt = pauseArg is { Length: 2 } && int.TryParse(pauseArg[0], out var at) ? at * 1000L : -1;
                var pauseFor = pauseArg is { Length: 2 } && int.TryParse(pauseArg[1], out var span) ? span * 1000L : 0;
                var pausedOnce = false;
                var startedAt = Environment.TickCount64;
                var shrunk = false;
                var restored = false;
                var silenced = false;
                var unsilenced = false;
                var deadline = startedAt + Math.Clamp(testSeconds, 1, 600) * 1000;
                while (Environment.TickCount64 < deadline)
                {
                    if (effects)
                    {
                        RecordingEffects.InjectDemo(2560, 1440);
                    }

                    if (resizeTest)
                    {
                        var elapsed = Environment.TickCount64 - startedAt;
                        if (!shrunk && elapsed > 1500)
                        {
                            shrunk = true;
                            TestPatternWindow.Resize(900, 600);
                        }
                        else if (shrunk && !restored && elapsed > 3000)
                        {
                            restored = true;
                            var bounds = TestPatternWindow.PrimaryBounds();
                            TestPatternWindow.Resize(bounds.Width, bounds.Height);
                        }
                    }

                    if (silenceTest)
                    {
                        var elapsed = Environment.TickCount64 - startedAt;
                        if (!silenced && elapsed > 20_000)
                        {
                            silenced = true;
                            TestPatternWindow.PauseTone();
                        }
                        else if (silenced && !unsilenced && elapsed > 40_000)
                        {
                            unsilenced = true;
                            TestPatternWindow.ResumeTone();
                        }
                    }

                    if (pauseAt >= 0)
                    {
                        var elapsed = Environment.TickCount64 - startedAt;
                        if (!pausedOnce && !RecordingHost.IsPaused && elapsed > pauseAt)
                        {
                            pausedOnce = true;
                            RecordingHost.TogglePause();
                        }
                        else if (RecordingHost.IsPaused && elapsed > pauseAt + pauseFor)
                        {
                            RecordingHost.TogglePause();
                        }
                    }

                    await Task.Delay(pauseAt >= 0 ? 100 : 500);
                }

                RecordingHost.Stop();
                await Task.Delay(300);
                TestPatternWindow.Close();
            });
        }

        // 自检档（Debug，或 Release 带 KITTY_PROBE_PROFILE）：带一段原文直接开翻译浮窗，量 Release 下等待 / 流式的 CPU 用。
        // KITTY_TRANSLATE_PASSIVE=1 走不激活的那条路（同剪贴板里的翻译），不抢用户的焦点。
        var translateArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--translate-text=", StringComparison.OrdinalIgnoreCase));
        if (translateArg is not null && Paths.IsTestProfile)
        {
            var text = translateArg["--translate-text=".Length..];
            var passive = Environment.GetEnvironmentVariable("KITTY_TRANSLATE_PASSIVE") == "1";
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() =>
            {
                if (passive)
                {
                    TranslateHost.ShowTextKeepOverlay(text);
                }
                else
                {
                    TranslateHost.ShowText(text);
                }

                // 录翻译浮窗流式出字（彗星边框、卡片长高，HANDTEST 808–811）：逐帧原始像素 + 一段 mp4，只抓这一扇窗口，录完退出。
                if (Environment.GetEnvironmentVariable("KITTY_COMET_RECORD_LIVE") is { Length: > 0 } directory)
                {
                    _ = RecordTranslateAsync(directory);
                }
            });
        }

        // 自检档：照脚本操作启动器（打字、挪选中、Enter、收起），量 UI 线程卡没卡（LauncherProbe）。
        var launcherScript = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(LauncherProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (launcherScript is not null && Paths.IsTestProfile)
        {
            var script = launcherScript[LauncherProbe.ArgumentPrefix.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = LauncherProbe.RunAsync(script));
        }

        // 自检档：截图带指针、隐藏桌面图标、第三方壁纸拍不拍得到（CaptureProbe，只写日志）。
        var captureProbe = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(CaptureProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (captureProbe is not null && Paths.IsTestProfile)
        {
            var mode = captureProbe[CaptureProbe.ArgumentPrefix.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = CaptureProbe.RunAsync(mode));
        }

        // 自检档：几块屏时截图遮罩卡不卡（ShotPerfProbe，issue #80，只写日志）。
        var shotPerf = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(ShotPerfProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (shotPerf is not null && Paths.IsTestProfile)
        {
            var spec = shotPerf[ShotPerfProbe.ArgumentPrefix.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = ShotPerfProbe.RunAsync(spec));
        }

        // 自检档：录屏后内存回不回落（RecordMemoryProbe，只写日志）。
        var recordMemory = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(RecordMemoryProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (recordMemory is not null && Paths.IsTestProfile &&
            int.TryParse(recordMemory[RecordMemoryProbe.ArgumentPrefix.Length..], out var recordMemoryTimes))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = RecordMemoryProbe.RunAsync(Math.Clamp(recordMemoryTimes, 1, 20)));
        }

        // 自检档：截图样式托盘换工具的动效录一段短视频（ToolbarAnimationProbe）。
        var toolbarAnim = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(ToolbarAnimationProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (toolbarAnim is not null && Paths.IsTestProfile)
        {
            var folder = toolbarAnim[ToolbarAnimationProbe.ArgumentPrefix.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = ToolbarAnimationProbe.RunAsync(folder));
        }

        // 自检档：状态屏三种样式各进一次（只拦带标记的注入事件，真的键盘鼠标照常放行；屏幕会被盖住约 15 秒）。
        var statusProbe = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(StatusScreenHost.ProbeArgument, StringComparison.OrdinalIgnoreCase));
        if (statusProbe is not null && Paths.IsTestProfile)
        {
            var folder = statusProbe[StatusScreenHost.ProbeArgument.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = StatusScreenHost.RunProbeAsync(folder));
        }

        // 自检档：主界面高亮滑动录一段短视频（HomeSlideProbe）。
        var homeSlide = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(HomeSlideProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (homeSlide is not null && Paths.IsTestProfile)
        {
            var folder = homeSlide[HomeSlideProbe.ArgumentPrefix.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = HomeSlideProbe.RunAsync(folder));
        }

#if DEBUG
        if (Environment.GetCommandLineArgs().Contains("--tray-menu", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(Tray.ShowMenu);
        }

        // 截图自检用：不录屏，只把录制条摆出来（配 KITTY_HUD_CAPTURE=1 才截得到它）。
        if (Environment.GetCommandLineArgs().Contains("--record-hud", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => RecordingHud.Show(new PixelBounds(200, 200, 1000, 700)));
        }

        // R76 自检：「卸载并删除数据」之前的那一步停完之后，数据目录里还有没有被自己占着的文件（只看能不能独占打开，不真删）。
        // 结果写 %TEMP%\kitty-uninstall-probe.txt（日志那时已经关了），退出码 0 = 全放开了、4 = 还有占着的。
        if (Environment.GetCommandLineArgs().Contains("--uninstall-probe", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                await Task.Delay(3000);
                PrepareForUninstall();
                var locked = new List<string>();
                foreach (var file in Directory.EnumerateFiles(Paths.DataDirectory, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    }
                    catch (IOException)
                    {
                        locked.Add(Path.GetRelativePath(Paths.DataDirectory, file));
                    }
                }

                File.WriteAllText(Path.Combine(Path.GetTempPath(), "kitty-uninstall-probe.txt"), $"locked={locked.Count}\n" + string.Join("\n", locked));
                Environment.Exit(locked.Count == 0 ? 0 : 4);
            });
        }

        // PLAN-v17 自检：按应用停用快捷键（不动前台、不发按键：假装前台换成某个 exe，看哪些动作注册着、注册 / 注销用了多久）。
        // 只在测试档；结果写 %TEMP%\kitty-hotkey-block-probe.txt，退出码 0 = 全对、5 = 有不对的。
        if (Paths.IsTestProfile && Environment.GetCommandLineArgs().Contains("--hotkey-block-probe", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                await Task.Delay(2000);
                var report = HotKeyBlocker.RunProbe();
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "kitty-hotkey-block-probe.txt"), report.Text);
                Environment.Exit(report.Ok ? 0 : 5);
            });
        }

        // 截图自检用：打开设置、弹出卸载对话框（REVIEW R30 补第六版截图；只看，不点）。
        if (Environment.GetCommandLineArgs().Contains("--uninstall-dialog", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                ShowSettings(welcome: false);
                await Task.Delay(800);
                _settingsWindow?.ShowUninstallDialogForSnapshot();
            });
        }

        // 调试用：看轻提示胶囊的样子（截图 / 手测用，不影响正常启动）。
        if (Environment.GetCommandLineArgs().Contains("--notice", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Normal));
        }

        // 调试用：看带按钮的提示（PLAN-v8 第 5 批验收：悬停展开 / 点按钮 / 点胶囊）。
        if (Environment.GetCommandLineArgs().Contains("--notice-buttons", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => NoticeHost.Show(
                "录屏已保存",
                "录屏 2026-10-26 23.15.08.mp4 · 1 分 23 秒，存在「视频 › Kitty Tools」，鼠标停上来能看到这一整段说明",
                NoticeTone.Normal,
                new NoticeAction("在资源管理器中显示", () => Log.Info("notice-buttons reveal"), Opens: true),
                new NoticeAction("打开", () => Log.Info("notice-buttons open"), Opens: true),
                new NoticeAction("撤销", () => NoticeHost.Show("已撤销", string.Empty, NoticeTone.Normal))));
        }

        if (Environment.GetCommandLineArgs().Contains("--notice-error", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => NoticeHost.Show("更新失败", "旧版本还能正常用，详情看日志", NoticeTone.Error));
        }

        // 调试用：跳过热键直接打开剪贴板面板（热键被别的实例占着时也能看界面）。
        if (Environment.GetCommandLineArgs().Contains("--clipboard-panel", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(OpenClipboard);
        }

        // 调试用：直接走「截取上次区域」（先手动把 ScreenshotLast* 写进设置）。
        if (Environment.GetCommandLineArgs().Contains("--screenshot-last", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(ScreenshotSession.StartLast);
        }

        // 调试 / 自检：把已有的录屏转成 GIF（PLAN-v6 第 3 批）。
        var gifArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--gif=", StringComparison.OrdinalIgnoreCase));
        if (gifArg is not null)
        {
            var path = gifArg["--gif=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = GifService.ConvertAsync(path));
        }

        // 调试 / 自检：压缩一个已有的录屏（第四版第 3 批）。
        var compressArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--compress=", StringComparison.OrdinalIgnoreCase));
        if (compressArg is not null)
        {
            var path = compressArg["--compress=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = CompressionService.CompressAsync(path));
        }

        // 自检：压缩 / 转 GIF 中途取消（--video-cancel-probe=目录，HANDTEST 4139、4140），只在测试档，跑完就退。
        if (Paths.IsTestProfile && Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith(VideoCancelProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase)) is { } cancelProbe)
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => _ = VideoCancelProbe.RunAsync(Path.GetFullPath(cancelProbe[VideoCancelProbe.ArgumentPrefix.Length..])));
        }

        // 调试 / 自检：录 4 秒整屏，报告写进给定目录（第四版第 1 批的验收用）。
        var probeArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--record-probe=", StringComparison.OrdinalIgnoreCase));
        if (probeArg is not null)
        {
            var folder = probeArg["--record-probe=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = RecordingProbe.RunAsync(folder));
        }


        var framesArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith(VideoFrameDump.ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (framesArg is not null)
        {
            var argument = framesArg[VideoFrameDump.ArgumentPrefix.Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                await VideoFrameDump.RunAsync(argument);
                // 只是自检：不走 Application.Exit（会漏关窗、进程留着，R53），直接结束。
                Environment.Exit(0);
            });
        }

        var syncArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--sync-probe=", StringComparison.OrdinalIgnoreCase));
        if (syncArg is not null)
        {
            var path = syncArg["--sync-probe=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                await SyncProbe.RunAsync(path);
                Application.Current.Exit();
            });
        }


#if DEBUG
        // 调试用：长图标注自检（--long-annotate-probe=行数，图出到 --long-annotate-dir= 或临时目录，HANDTEST 759 / 763）。
        var longProbeArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--long-annotate-probe=", StringComparison.OrdinalIgnoreCase));
        if (longProbeArg is not null && int.TryParse(longProbeArg["--long-annotate-probe=".Length..], out var longRows))
        {
            var dirArg = Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith("--long-annotate-dir=", StringComparison.OrdinalIgnoreCase));
            var dir = dirArg?["--long-annotate-dir=".Length..] ?? Path.Combine(Path.GetTempPath(), "kitty-long-annotate");
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                // 先过一遍长截图的预览面板和「都不要」闪一下（HANDTEST 742 / 751–752），再开长图标注。
                await ScrollPreviewPanel.ProbeAsync(dir);
                await LongAnnotateWindow.ProbeAsync(Math.Clamp(longRows, 100, ScrollStitcher.MaxOutputHeight), dir);
            });
        }

        // 调试用：截图历史里改标注存回去（--shot-history-probe=目录，HANDTEST 4153–4155、4169、4170），只在测试档，跑完就退。
        if (Paths.IsTestProfile && Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith(LongAnnotateWindow.HistoryProbePrefix, StringComparison.OrdinalIgnoreCase)) is { } historyProbe)
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => _ = LongAnnotateWindow.ProbeHistoryAsync(Path.GetFullPath(historyProbe[LongAnnotateWindow.HistoryProbePrefix.Length..])));
        }

        // 调试用：直接开录屏的选区遮罩（截图 / 手测 Alt+R 的界面）。
        if (Environment.GetCommandLineArgs().Contains("--record-select", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => ScreenshotSession.Start(ScreenshotMode.Record));
        }

        // 调试：读一个音频 / 视频文件的时长（MediaPlayer），验证录音 / 压缩产物能解码。
        var checkArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--media-check=", StringComparison.OrdinalIgnoreCase));
        if (checkArg is not null)
        {
            var path = checkArg["--media-check=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                try
                {
                    using var player = new Windows.Media.Playback.MediaPlayer
                    {
                        Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(path)),
                    };
                    await Task.Delay(1500);
                    Log.Info($"media.check duration={player.NaturalDuration.TotalSeconds:F2}s");
                    var audio = await AudioWavProbe.CheckAsync(path);
                    Log.Info(
                        $"media.check-audio peak={audio.Peak:F3} bursts={audio.Bursts} " +
                        $"frames={audio.Frames} gap={audio.MinGap:F3}-{audio.MaxGap:F3}s " +
                        $"error={audio.Error ?? "-"}");
                }
                catch (Exception ex)
                {
                    Log.Warn($"media.check-failed {ex.GetType().Name}");
                }
            });
        }

        // 调试：浏览器历史 / Firefox 书签（R20）。
        if (Environment.GetCommandLineArgs().Contains("--history", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                // 调试开关：所有装了的浏览器书签和历史都读（不看设置里的开关）。
                var all = Browsers.Installed().Select(browser => browser.Id).ToList();
                await BrowserIndex.RefreshAsync(all, all);
                Log.Info($"history.debug bookmarks={BrowserIndex.Bookmarks.Count} history={BrowserIndex.History.Count}");
            });
        }

        if (Environment.GetCommandLineArgs().Contains("--a11y-audit", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                ShowSettings(welcome: false);
                await Task.Delay(700);
                foreach (var page in new[] { "general", "clipboard", "snippets", "launcher", "translate", "screenshot", "record", "notes", "reminders", "statusScreen", "plugins", "hotkeys", "about" })
                {
                    _settingsWindow?.ShowPage(welcome: false, page);
                    await Task.Delay(400);
                    _settingsWindow?.AuditAccessibility(page);
                }

                // PLAN-v28：子页、「高级」也走一遍（推进行、ⓘ、恢复默认）
                foreach (var (page, sub) in SettingsWindow.PlacesForProbe().Where(place => place.Sub is not null))
                {
                    _settingsWindow?.OpenSubpageForProbe(page, sub);
                    await Task.Delay(400);
                    _settingsWindow?.AuditAccessibility(page + "-" + sub);
                }

                OverlayHost.Show(OverlayKind.Clipboard);
                await Task.Delay(600);
                OverlayHost.AuditAccessibility();
                OverlayHost.Show(OverlayKind.Launcher);
                await Task.Delay(600);
                OverlayHost.AuditAccessibility();
                OverlayHost.Hide(restoreForeground: false);
                TranslateHost.ShowInput();
                await Task.Delay(600);
                TranslateHost.AuditAccessibility();
                TranslateHost.Hide();
                ScreenshotSession.Start(ScreenshotMode.Capture);
                await Task.Delay(900);
                ScreenshotSession.AuditAccessibility();
                ScreenshotSession.FinishCurrent();
            });
        }

        // R33：5000 条剪贴板按键到布局更新的耗时（用 KITTY_PROBE_PROFILE 独立数据）。
        if (Environment.GetCommandLineArgs().Contains("--clip-scroll-test", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                try
                {
                    if (ClipboardService.Instance?.Store is { } store)
                    {
                        var clips = new List<(string Text, bool Favorite, DateTimeOffset? CopiedAt)>();
                        var now = DateTimeOffset.UtcNow;
                        for (var index = 0; index < 5000; index++)
                        {
                            clips.Add((string.Concat("R33 样本 ", index.ToString(), "：一段普通剪贴板文本。"), false,
                                now.AddSeconds(-index)));
                        }

                        store.AdoptTextClips(clips);
                    }

                    OverlayHost.Show(OverlayKind.Clipboard);
                    await Task.Delay(1500);
                    var panel = ClipboardPanel.Current;
                    if (panel is not null)
                    {
                        var result = panel.MeasureSelection(150);
                        Log.Info($"clip.scroll median={result.Median:F1}ms p95={result.P95:F1}ms n={result.Count}");
                    }

                    OverlayHost.Hide(restoreForeground: false);
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Log.Error("clip.scroll-failed", ex);
                    Environment.Exit(1);
                }
            });
        }
        // REVIEW R31：发布包的启动冒烟。设置七页、面板、翻译、截图遮罩、录音条都打开一遍；
        // 任何一步抛异常 / 进程崩掉都会让 build-release.ps1 拿到非 0。
        // 调试 / 自检：文件搜索（R17）的耗时和结果数。
        var fileSearchArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--file-search=", StringComparison.OrdinalIgnoreCase));
        if (fileSearchArg is not null)
        {
            var word = fileSearchArg["--file-search=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var outcome = await FileSearch.SearchAsync(
                    word, SettingsService.Current.LauncherUseEverything, FileSearch.Folders(), firstBatch: null, CancellationToken.None);
                Log.Info($"files.search-debug source={outcome.Source} hits={outcome.Paths.Count} hint={outcome.Hint?.Target ?? "none"} ms={watch.ElapsedMilliseconds}");
            });
        }

        // 自检（PLAN-v25）：Windows 搜索的状态（服务、索引目录、哪些常用文件夹 / 本地盘不在索引里）记一行日志；
        // Everything 找没找到、版本、一次查询的耗时和条数。都不弹界面。
        if (Environment.GetCommandLineArgs().Contains("--file-search-status", StringComparer.OrdinalIgnoreCase))
        {
            _ = Task.Run(() =>
            {
                SearchIndexStatus.Forget();
                var status = SearchIndexStatus.Get();
                // 日志可记 Text：--file-search-status 才跑，是设置里说索引状态的那一句
                Log.Info($"files.status-debug {FileSearchHints.Status(status).Text}");
            });
        }

        // `--everything-probe=<词>` 换掉默认的 jpg；folders= 是回包里带文件夹 / 盘标志的条数（核对 EverythingIpc.ItemFolder / ItemDrive）
        var everythingArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.Equals("--everything-probe", StringComparison.OrdinalIgnoreCase) ||
                                   arg.StartsWith("--everything-probe=", StringComparison.OrdinalIgnoreCase));
        if (everythingArg is not null)
        {
            var word = everythingArg.Length > "--everything-probe=".Length ? everythingArg["--everything-probe=".Length..] : "jpg";
            _ = Task.Run(async () =>
            {
                var version = EverythingSearch.RunningVersion();
                Log.Info($"everything.probe version={version ?? "none"}");
                if (version is not null)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var hits = await EverythingSearch.SearchAsync(new[] { word }, CancellationToken.None);
                    Log.Info($"everything.probe query={(hits is null ? "failed" : "ok")} hits={hits?.Count ?? 0} " +
                             $"folders={hits?.Count(hit => hit.IsFolder) ?? 0} ms={watch.ElapsedMilliseconds}");
                }
            });
        }

        // 调试：打印端口表的前几行（R18）。
        if (Environment.GetCommandLineArgs().Contains("--ports", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() =>
            {
                var rows = PortTable.Read();
                Log.Info($"ports.count={rows.Count} first={string.Join(';', rows.Take(5).Select(row => $"{row.Protocol} {row.Local}:{row.Port} pid={row.Pid}"))}");
            });
        }

        // 调试用：自动录 N 秒声音，手测托盘 / 文件。
        var audioUiArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--audio-rec-ui=", StringComparison.OrdinalIgnoreCase));
        if (audioUiArg is not null && int.TryParse(audioUiArg["--audio-rec-ui=".Length..], out var audioSeconds))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                AudioHost.Start();
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(audioSeconds, 1, 60)));
                AudioHost.Stop();
            });
        }

        // 调试用：WGC + D3D11 自检（PLAN-v6 第 1 批），抓主屏 2 秒后写日志。
        if (Environment.GetCommandLineArgs().Contains("--wgc-probe", StringComparer.OrdinalIgnoreCase))
        {
            var waitForPattern = Environment.GetCommandLineArgs()
                .Contains("--test-pattern", StringComparer.OrdinalIgnoreCase);
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                if (waitForPattern)
                {
                    await Task.Delay(2000);
                }

                WgcSelfTest.Run();
            });
        }

        // 调试用：从录好的 MP4 抽一帧缩略图（看帧号 / 效果）。
        var thumbArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--thumb=", StringComparison.OrdinalIgnoreCase));
        if (thumbArg is not null)
        {
            var path = thumbArg["--thumb=".Length..];
            var atArg = Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith("--thumb-at=", StringComparison.OrdinalIgnoreCase));
            var at = atArg is not null && double.TryParse(atArg["--thumb-at=".Length..], out var parsed) ? parsed : 1;
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
                await VideoThumb.RunAsync(path, at, Path.ChangeExtension(path, $".thumb-{at:F1}.png")));
        }

        // 调试用：自动录 N 秒（手测托盘 / 轻提示 / 保存目录，不用真的按热键）。
        var recordUiArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--record-ui=", StringComparison.OrdinalIgnoreCase));
        if (recordUiArg is not null && int.TryParse(recordUiArg["--record-ui=".Length..], out var seconds))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                RecordingHost.StartRegion(new PixelBounds(0, 0, 2560, 1440));
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 60)));
                RecordingHost.Stop();
            });
        }

        // 调试用：直接录一块固定区域 N 秒（不经过遮罩 / 倒数），验区域裁剪和文件头。
        var regionArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--record-region=", StringComparison.OrdinalIgnoreCase));
        if (regionArg is not null && int.TryParse(regionArg["--record-region=".Length..], out var regionSeconds))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                RecordingHost.StartRegion(new PixelBounds(100, 100, 900, 700));
                RecordCamera.ToggleForProbe();
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(regionSeconds, 1, 60)));
                RecordingHost.Stop();
            });
        }

        // 调试用：塞一条示例片段（截图 / 手测片段、备注和收藏夹）。
        if (Environment.GetCommandLineArgs().Contains("--seed-snippet", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() =>
            {
                ClipboardService.Instance?.Store.AddSnippet(
                    "Hello {cursor}world — {date} {time}", "示例片段（自动填日期）");
            });
        }
#endif

        // 调试用：打开面板时带一个搜索词。
        var queryArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--clipboard-query=", StringComparison.OrdinalIgnoreCase));
        if (queryArg is not null)
        {
            var query = queryArg["--clipboard-query=".Length..];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => OverlayHost.SetClipboardQuery(query));
        }

        // 调试用：直接打开设置里的某一页，比如 --settings=clipboard。
        var settingsArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--settings=", StringComparison.OrdinalIgnoreCase));
        if (settingsArg is not null)
        {
            var page = settingsArg["--settings=".Length..];
            var scrollArg = Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith("--settings-scroll=", StringComparison.OrdinalIgnoreCase));
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                ShowSettings(welcome: false, page);
                if (scrollArg is not null && double.TryParse(scrollArg["--settings-scroll=".Length..], out var offset))
                {
                    await Task.Delay(600);
                    _settingsWindow?.ScrollForSnapshot(offset);
                }
            });
        }

        // 调试用：直接打开翻译浮窗，带文字时自动翻。
        if (Environment.GetCommandLineArgs().Contains("--translate", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => TranslateHost.ShowInput());
        }

        if (Environment.GetCommandLineArgs().Contains("--selection", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => TranslateHost.ShowSelection());
        }

        if (Environment.GetCommandLineArgs().Contains("--ocr", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => ScreenshotSession.Start(ScreenshotMode.Ocr));
        }

        if (Environment.GetCommandLineArgs().Contains("--screenshot-translate", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => ScreenshotSession.Start(ScreenshotMode.Translate));
        }

        if (Environment.GetCommandLineArgs().Contains("--update-check", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = UpdateService.CheckAsync(userInitiated: true));
        }
        if (Environment.GetCommandLineArgs().Contains("--screenshot", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => ScreenshotSession.Start(ScreenshotMode.Capture));
        }

        if (Environment.GetCommandLineArgs().Contains("--launcher", StringComparer.OrdinalIgnoreCase))
        {
            var launcherQuery = Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith("--launcher-query=", StringComparison.OrdinalIgnoreCase));
            var launcherMode = Environment.GetCommandLineArgs()
                .FirstOrDefault(arg => arg.StartsWith("--launcher-mode=", StringComparison.OrdinalIgnoreCase));
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() =>
            {
                OverlayHost.Show(OverlayKind.Launcher);
                if (launcherQuery is not null)
                {
                    var value = launcherQuery["--launcher-query=".Length..];
                    if (launcherMode is not null)
                    {
                        value = launcherMode["--launcher-mode=".Length..] + " " + value;
                    }

                    OverlayHost.SetLauncherQuery(value);
                }
            });
        }

        if (Environment.GetCommandLineArgs().Contains("--dump-icon", StringComparer.OrdinalIgnoreCase))
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(6000);
                var app = AppCatalog.Instance?.Apps.FirstOrDefault(
                              item => item.Title.Contains("Chrome", StringComparison.OrdinalIgnoreCase))
                          ?? AppCatalog.Instance?.Apps.FirstOrDefault(item => item.IconData is { Length: > 0 });
                if (app?.IconData is { } bytes)
                {
                    var path = Path.Combine(Paths.DataDirectory, "icon-dump.png");
                    await File.WriteAllBytesAsync(path, bytes);
                    Log.Info($"launcher.icon-dump bytes={bytes.Length}");
                }
            });
        }

        if (Environment.GetCommandLineArgs().Contains("--cred-smoke", StringComparer.OrdinalIgnoreCase))
        {
            var written = Credentials.Set("smoke-test", "credential-value");
            var read = Credentials.Get("smoke-test") == "credential-value";
            var deleted = Credentials.Delete("smoke-test");
            Log.Info($"cred.smoke write={written} read={read} delete={deleted}");
        }
#endif

        // 自检：修剪一个已有的录屏（PLAN-v43 R225），--trim=<文件>|<起始秒>|<结束秒>；只在测试档认，发布版也留着（核 MediaComposition 在 AOT 下能跑）。
        var trimArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--trim=", StringComparison.OrdinalIgnoreCase))?["--trim=".Length..].Split('|');
        if (Paths.IsTestProfile && trimArg is { Length: 3 } &&
            double.TryParse(trimArg[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var trimStart) &&
            double.TryParse(trimArg[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var trimEnd))
        {
            var path = trimArg[0];
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = TrimService.TrimAsync(path, trimStart, trimEnd, showCard: false));
        }

        // 自检：打开修剪窗口、抓一张就关，--trim-window=<文件>|<PNG>；同 --trim 只在测试档认、发布版也留着（播放器和胶片条在 AOT 下能不能出来）。
        var trimWindowArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(arg => arg.StartsWith("--trim-window=", StringComparison.OrdinalIgnoreCase))?["--trim-window=".Length..].Split('|');
        if (Paths.IsTestProfile && trimWindowArg is { Length: 2 })
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = VideoTrimWindow.ProbeAsync(trimWindowArg[0], trimWindowArg[1]));
        }

        if (Environment.GetCommandLineArgs().Contains("--smoke", StringComparer.OrdinalIgnoreCase))
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(async () =>
            {
                try
                {
                    // R69：新档（build-release.ps1 每次删掉 smoke 档）第一次打开一定弹欢迎引导。
                    if (SettingsService.FirstRun)
                    {
                        for (var waited = 0; waited < 5000 && !SettingsWindow.FirstRunOnboardingShown; waited += 100)
                        {
                            await Task.Delay(100);
                        }

                        Log.Info($"smoke.onboarding shown={SettingsWindow.FirstRunOnboardingShown}");
                        if (!SettingsWindow.FirstRunOnboardingShown)
                        {
                            Environment.Exit(3);
                        }

                        _settingsWindow?.CloseOnboardingForSmoke();
                        await Task.Delay(300);
                    }

                    Log.Info("smoke.settings");
                    ShowSettings(welcome: false);
                    foreach (var page in new[] { "general", "clipboard", "snippets", "launcher", "translate", "screenshot", "record", "notes", "reminders", "statusScreen", "plugins", "hotkeys", "about" })
                    {
                        Log.Info($"smoke.settings.{page}");
                        _settingsWindow?.ShowPage(welcome: false, page);
                        await Task.Delay(250);
                    }

                    CloseSettings();
                    OverlayHost.Show(OverlayKind.Clipboard);
                    await Task.Delay(250);
                    OverlayHost.Show(OverlayKind.Launcher);
                    await Task.Delay(250);
                    OverlayHost.Hide(restoreForeground: false);
                    TranslateHost.ShowInput();
                    await Task.Delay(250);
                    TranslateHost.Hide();
                    ScreenshotSession.Start(ScreenshotMode.Capture);
                    await Task.Delay(500);
                    ScreenshotSession.FinishCurrent();
                    AudioHud.ShowPending();
                    await Task.Delay(250);
                    AudioHud.Hide();
                    // 识字的模型、onnxruntime.dll、VC++ 运行库都进了包、真认得出字（PLAN-v59 §3.7）：不行 exit 6，缺了哪样看日志里异常的类型
                    if (!await OcrProbe.SampleReadsAsync())
                    {
                        Environment.Exit(OcrProbe.FailedExitCode);
                    }

                    Log.Info("smoke.ok");
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Log.Error("smoke.failed", ex);
                    Environment.Exit(1);
                }
            });
        }

        // 自动更新换上新版本后带 --updated 启动、或者上次退出时装了后台下好的更新：清理 *.old 并提示一次
        // （第二版 §5、PLAN-v11 F7）；顺手删掉上次下好没装的。
        var updated = Environment.GetCommandLineArgs().Contains("--updated", StringComparer.OrdinalIgnoreCase);
        DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() =>
        {
            AutoUpdater.AfterLaunch(updated);
            // 放在「已更新到」之后：顶部只有一条，警告不能被它盖掉（同 mac）
            HotKeys.WarnFailures();
        });

        // 自检档（Dev / 探针档）的新档只在 --smoke（查 R69）或 KITTY_ONBOARDING=1 时弹引导：内存探针量的是「只有托盘」，
        // 截图自检的设置页不能被引导盖住（R69 修好之前这几样一直是在没有引导的新档上量、拍的）。正常的档照弹。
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
        // 固定着的也收（mac hidePanels：打开设置、打开全部便签）
        OverlayHost.Hide(restoreForeground: false);
        TranslateHost.Hide(restoreForeground: false);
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

    /// <summary>启动器 Ctrl+K「改别名…」（PLAN-v20 L2）：打开 设置 › 启动器 › 命令和别名，滚到那一行。</summary>
    public void FocusCommand(string id)
    {
        ShowSettings(welcome: false, "launcher");
        _settingsWindow?.FocusCommand(id);
    }

    /// <summary>启动器「添加…插件」那一行（PLAN-v20 K2；PLAN-v44 复查照 mac showPlugin）：打开 设置 › 插件 里那个插件的介绍页。</summary>
    public void FocusPlugin(string key)
    {
        ShowSettings(welcome: false, "plugins");
        _settingsWindow?.FocusPlugin(key);
    }

    /// <summary>启动器的「新建脚本」（mac scripts-new，REVIEW R92）：打开 设置 › 启动器 › 脚本命令，弹新建脚本的小表单。</summary>
    /// <summary>打开 设置 › 提醒 里的那一条（mac openReminder，REVIEW R100）：托盘「下一个」、启动器 Ctrl+Enter、「提醒建好了」的「编辑」。</summary>
    public void OpenReminder(string id)
    {
        ShowSettings(welcome: false, "reminders");
        _settingsWindow?.OpenReminder(id);
    }

    /// <summary>
    /// 打开 设置 › 提醒、推进一条预填好还没存的（启动器「提醒 每天9点 吃药」，PLAN-v29 E1，mac openNewReminder）：点「添加」才存。
    /// 满了同 AddAndAnnounce 先说、不推进（不然点「添加」存不进去也没人说）。
    /// </summary>
    public void OpenNewReminder(Reminder draft)
    {
        if (!Features.IsOn(Feature.Reminders))
        {
            return;
        }

        if (Reminders.Load(SettingsService.Current.Reminders).Count >= Reminders.MaxCount)
        {
            NoticeHost.Show(T("提醒已经满了"), T("最多 {0} 条，先到 设置 › 提醒 里删掉几条", Reminders.MaxCount), NoticeTone.Warning);
            return;
        }

        ShowSettings(welcome: false, "reminders");
        _settingsWindow?.OpenNewReminder(draft);
    }

    public void NewScript()
    {
        ShowSettings(welcome: false, "launcher");
        _settingsWindow?.NewScriptFromLauncher();
    }

    /// <summary>启动器的「快捷键速查表」（PLAN-v9-launcher R12）：打开设置窗，在上面弹速查表。</summary>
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
            NoticeHost.ShowWith(on ? T("已开启复制即译") : T("已关闭复制即译"), on ? T("复制文字后会弹出翻译") : string.Empty, NoticeTone.Normal, on ? Glyphs.TextTranslateFilled : Glyphs.TextTranslate, null,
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
            NoticeHost.ShowWith(T("已恢复记录剪贴板"), string.Empty, NoticeTone.Normal, Glyphs.PlayCircle, null, new NoticeAction(T("撤销"), () => PauseClipboard(remaining)));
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
        NoticeHost.ShowWith(T("已暂停记录剪贴板"), detail, NoticeTone.Normal, Glyphs.PauseCircle, null, new NoticeAction(T("撤销"), () =>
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
        NoticeHost.ShowWith(T("已恢复记录剪贴板"), T("暂停的时间到了"), NoticeTone.Normal, Glyphs.PlayCircle, null);
    }

    /// <summary>醒来时当场看一眼定时暂停到点没有（PLAN-v40 C6）：睡着的时间也算，到了就恢复，不等每分钟那一下。</summary>
    private void ResumeClipboardIfDue()
    {
        if (_clipboardResumeAt is { } at && DateTime.UtcNow >= at && Clipboard?.Paused == true)
        {
            SetClipboardPaused(false);
            NoticeHost.ShowWith(T("已恢复记录剪贴板"), T("暂停的时间到了"), NoticeTone.Normal, Glyphs.PlayCircle, null);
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
            NoticeHost.ShowWith(T("照常记录剪贴板"), string.Empty, NoticeTone.Normal, Glyphs.ClipboardHistory, null);
            return;
        }

        NoticeHost.ShowWith(T("下一次复制不记录"), T("复制一次之后照常记录"), NoticeTone.Normal, Glyphs.Hide, null,
            new NoticeAction(T("撤销"), () => clipboard.SkipsNextCopy = false));
    }

    public void OpenClipboard()
    {
        // 剪贴板关着、片段开着时照样开（面板里只剩片段，PLAN-v29 C1）：两个都关着才说
        if (!Features.IsOn(Feature.Clipboard) && !Features.IsOn(Feature.Snippets))
        {
            NoticeHost.Show(T("剪贴板已关闭"), T("到 设置 › 通用 › 功能 里打开"), NoticeTone.Warning,
                NoticeActions.AppSettings("general"));
            return;
        }

        OverlayHost.Show(OverlayKind.Clipboard);
    }

    /// <summary>
    /// 设置 › 片段「新建片段…」、点设了关键词的一行（PLAN-v29 C1，mac AppDelegate.editSnippet，003b3778 B4）：
    /// 呼出剪贴板面板停在片段，弹面板里现成的「编辑片段」/「新建片段」，不在设置窗里另写一个编辑器。id 是 null = 新建。
    /// </summary>
    public void EditSnippet(long? id)
    {
        OverlayHost.ShowSnippets(null);
        OverlayHost.VisibleClipboard?.EditSnippet(id);
    }

    /// <summary>功能开关改了：停 / 起后台工作、收起被关掉的那块浮层（第三版 §2.3）。</summary>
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

        // 粘贴队列是剪贴板的：关掉剪贴板就停（不说，功能都关了；PLAN-v40 R201）
        if (!Features.IsOn(Feature.Clipboard))
        {
            PasteQueueHost.StopQuietly();
        }

        // 关掉剪贴板功能时暂停角标也撤掉（暂停只对开着的剪贴板有意义）。
        Tray.Refresh();

        Log.Info(
            "features " + string.Join(
                ' ',
                Enum.GetValues<Feature>().Select(feature => $"{Features.Key(feature)}={Features.IsOn(feature)}")));

        // 截图功能开着：截图历史里还没识过字的闲下来接着补（PLAN-v42 R216，mac applyFeatures 打开截图时排一轮）
        if (Features.IsOn(Feature.Screenshot))
        {
            ShotHistory.Instance?.ScheduleText();
        }
        else
        {
            // 关掉截图：正在倒数的延时截图、钉图、截图历史窗口、长图标注、对照原图改字都收（mac applyFeatures；晾衣绳自己看着，Clothesline.Tick）
            DelayedShot.Cancel();
            PinHost.CloseAll();
            ShotHistoryWindow.CloseIfOpen();
            LongAnnotateWindow.CloseIfOpen();
            TextProofWindow.CloseAll();
        }

        // 剪贴板、片段有一个拨了就收起剪贴板面板（PLAN-v29 C1，同 mac：面板的样子是呼出时按两个开关定的）；
        // 拨别的功能不收（只剩片段的面板要能开着）
        var clipMode = new ClipPanelMode(Features.IsOn(Feature.Clipboard), Features.IsOn(Feature.Snippets));
        if (clipMode != _clipMode)
        {
            _clipMode = clipMode;
            OverlayHost.HideKind(OverlayKind.Clipboard);
        }

        if (!Features.IsOn(Feature.Launcher))
        {
            OverlayHost.HideKind(OverlayKind.Launcher);
        }

        if (!Features.IsOn(Feature.Translate))
        {
            TranslateHost.Hide(restoreForeground: false, ends: true);
        }

        if (Features.IsOn(Feature.Reminders))
        {
            ReminderCenter.Start();
        }
        else
        {
            ReminderCenter.Stop();
        }

        // 保持唤醒（插件，PLAN-v20 K1）：添加了才跑
        if (Features.IsOn(Feature.KeepAwake))
        {
            KeepAwakeHost.Start();
        }
        else
        {
            KeepAwakeHost.Stop();
        }

        // 睡眠关蓝牙、平滑滚动（插件，PLAN-v31）：添加了才跑，移除了停（没变不动）
        BluetoothSnoozeHost.Apply();
        var addsScroll = Features.IsOn(Feature.SmoothScroll) && SmoothScrollHost.Status == SmoothScrollHost.HookStatus.Off;
        SmoothScrollHost.Apply();
        if (addsScroll)
        {
            SmoothScrollHost.WarnOtherTools();
        }

        // 鼠标按键（PLAN-v56）：设的动作所在的功能关了就不接那一颗
        MouseButtonsHost.Apply();
        // App 快捷键（插件，PLAN-v32）
        if (Features.IsOn(Feature.AppShortcuts))
        {
            AppShortcutsHost.Start();
        }
        else
        {
            AppShortcutsHost.Stop();
        }
        // 资源管理器右键（插件，PLAN-v33）：添加了写菜单，移除了删干净
        ExplorerMenuHost.Apply();
        // 窗口布局、窗口切换器（插件，PLAN-v55）：移除了忘掉记的账
        WindowLayoutHost.Apply();
        WindowSwitcherHost.Apply();

        NotesHost.ApplyFeature();

        // 开着同步时打开一个有数据要同步的功能：马上同步一轮（PLAN-v29 G8，mac 1df3d20b：关着的功能那部分一轮里跳过，打开那一刻补上，
        // 不等下一轮）
        var synced = SyncedFeaturesOn();
        if (!synced.IsSubsetOf(_syncedOn) && Syncer.Instance is { Enabled: true } syncer)
        {
            _ = syncer.RoundAsync();
        }

        _syncedOn = synced;
        // 新插件添加了就算看过，「新」各处一起没（mac applyFeatures 末尾的 WhatsNew.touch(plugin:)）
        WhatsNewHost.TouchPlugins();
    }

    /// <summary>开着的、有数据要同步的功能（同步每一类跟着哪个功能，见 Storage/SyncFolder.cs；mac AppDelegate.syncFeatures）。</summary>
    private static HashSet<Feature> SyncedFeaturesOn()
        => new[] { Feature.Clipboard, Feature.Snippets, Feature.Translate, Feature.Launcher, Feature.Notes, Feature.Reminders, Feature.StatusScreen }
            .Where(Features.IsOn)
            .ToHashSet();

    /// <summary>后台跑一次每日备份（今天备过就直接返回）。</summary>
    /// <summary>每日备份（启动、解锁、唤醒时；设置页开了「每天自动备份」、选了另存的文件夹时也调一次）。</summary>
    internal static void ScheduleBackup()
    {
        // 便签：先把攒着的打字落下去、做当天的到期清理（UI 线程），备份在下面的线程池里。便签库和剪贴板的库互不相干：
        // 剪贴板的库等着恢复时便签照常落盘、清理、备份（PLAN-v13 复查）。
        NotesHost.Flush();
        NotesHost.Maintain();
        // 拖出去、拷成文件的临时文件：启动时整个清空，一直开着不退的在这里删一天以前的（PLAN-v15）。
        ScreenshotOutput.PurgeStaleTemp(DateTime.UtcNow);
        var directory = Paths.DataDirectory;

        // 库打不开、还没问用户怎么恢复的时候不备份：别拿坏的库顶掉好的备份。
        if (Recovery.Needed is not null)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    NotesHost.BackupIfDue(directory, DateTime.Now);
                }
                catch (Exception ex)
                {
                    Log.Error("backup.notes-failed", ex);
                }
            });
            return;
        }
        // 设置与数据的每日自动备份（第三版 §2.2），和数据库备份同一个 backups 文件夹。
        // REVIEW R47：快照在 UI 线程上取（剪贴板列表、翻译历史的库连接只许 UI 线程碰），后台只管写文件；
        // 以前整个在线程池上做，碰上正在复制东西就「集合已修改」，当天那份没备成。
        string? dailyPath = null;
        SettingsArchive? archive = null;
        // PLAN-v9 G2：「每天自动备份」关着时只备数据库（那份是打不开时恢复用的），设置与数据那份不写。
        var daily = SettingsService.Current.DailyBackup;
        var copyFolder = daily ? SettingsService.Current.BackupCopyFolder : null;
        try
        {
            dailyPath = daily ? ArchiveService.DailyPathIfMissing() : null;
            if (dailyPath is not null)
            {
                archive = ArchiveService.Build(Enum.GetValues<ArchiveSection>(), password: null);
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
                // 数据库那份自己开连接，照旧在后台。
                Backup.Run(directory, DateTime.Now);
                NotesHost.BackupIfDue(directory, DateTime.Now);
                if (dailyPath is not null && archive is not null)
                {
                    // 没写成的原因、哪一类太多没带给设置页（mac backUpLocal 记进 settingsBackupProblem）
                    ArchiveService.DailyProblem = ArchiveService.WriteDaily(dailyPath, archive);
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

    /// <summary>
    /// 卸载并删除数据之前：停采集、同步、更新、热键，关掉数据库和日志（REVIEW R25）。
    /// 之后这个进程只剩退出，不能再读写数据目录。
    /// </summary>
    public void PrepareForUninstall()
    {
        Log.Info("uninstall.prepare");
        Clipboard?.Stop();
        Clipboard = null;
        // R76：便签库（连接和 -wal 还开着）、提醒也停掉，不然回收站挪不动整个数据目录（同当年 R25）。
        NoteStore.Instance?.Flush();
        NoteStore.Instance?.Dispose();
        ReminderCenter.Stop();
        Syncer.StopAll();
        UpdateService.Configure(false);
        HotKeyBlocker.Stop();
        HotKeys.UnregisterAll();
        Tray.Remove();
        Log.Shutdown();
    }

    /// <summary>
    /// 退出。installUpdate：用户自己点的「退出」（托盘、主界面、启动器）才把后台下好的更新装上（PLAN-v11 F7）；
    /// 安装程序 / 卸载叫退（--quit）、数据库恢复后重开、更新后重开都不装：装进马上要被覆盖或删掉的目录只会留下 *.old。
    /// relaunch：退出后再打开一个（换了界面语言的「现在重新打开」，PLAN-v37）：便签问过、收尾做完才起新进程，新进程带 --restarted
    /// 等这个放掉单实例（同数据库恢复后重开）；便签那一问选了取消就都不做。
    /// confirmed：便签已经问过了（更新后重开：新进程起来之前就得问完，AutoUpdater.ReopenAsync）。
    /// </summary>
    public void Exit(bool installUpdate = false, bool relaunch = false, bool confirmed = false)
    {
        // 便签有改动落不下去：先问（同 mac）；选了取消就不退
        if (!confirmed && !NotesHost.ConfirmQuit())
        {
            return;
        }

        Log.Info("app.exit");
        // 还在跑的脚本一起停（PLAN-v69）
        ScriptHost.StopAll();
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
        // 「每隔一阵」的提醒数到哪儿：更新重开、退出再开不到 5 分钟的接着数（PLAN-v57 R325）。
        ReminderCenter.RememberCounting();
        // 设置窗停在哪一页：换页时不写，退出前补记一次（PLAN-v53）
        if (_settingsWindow is { IsClosed: false } settingsWindow)
        {
            settingsWindow.RememberLastPage();
        }

        // 状态屏：当场撤拦截、收窗口（不出「已结束」的提示）。
        StatusScreenHost.Exit(Core.StatusExitReason.Quit);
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

            // 停下以后是录制线程自己存的：等它们存好（上一段还没存完的也在里面）
            RecordingSaves.FinishOnExit();
        }
        catch (Exception ex)
        {
            Log.Error("record.exit-stop-failed", ex);
        }

        // 便签：快速记一条的草稿、攒着的打字落下去（落不下去的，NoteStore 自己记着原因；关机时没法再问）。
        NoteCaptureWindow.Flush();
        NotesHost.Flush();
        // 片段展开借着的剪贴板还没放回去就退出：现在放回，打不开就多试一会儿（过了这一次就没机会了）
        ClipboardFormats.ReturnBorrowed(quitting: true);
        Clipboard?.CommitDeletion();
        // 截图历史里刚删的：不能撤销了，图一起删掉（PLAN-v65）
        ShotHistory.Instance?.ForgetRemoved(quitting: true);
        if (SettingsService.Current.ClipboardClearOnQuit && Clipboard?.Store is { } quitting)
        {
            Log.Info($"clipboard.cleared-on-quit count={quitting.ClearOrdinary()}");
        }

        // 正在覆盖安装目录的（点了「更新」又点「退出」、关机）等它做完再走
        AutoUpdater.FinishInstalling();
        if (installUpdate)
        {
            AutoUpdater.InstallReadyOnExit();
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
            // 7 = 锁屏：录屏停掉并保存，录音只录麦克风时照录（R11）；8 = 解锁时看一眼今天的备份。
            // 状态屏：锁屏时让开（窗口收起、拦截暂停），解锁就结束（PLAN-v12 N5）。
            if (wParam.Value == 7)
            {
                WindowSwitcherHost.Close();
                StatusScreenHost.Locked();
                ReminderCenter.Locked();
                StopRecordingForSession(locking: true);
                if (SettingsService.Current.ClipboardClearOnLock && Clipboard?.Store is { } locked)
                {
                    // 锁屏时清空普通历史（先提交撤销栈；收藏、片段、收藏夹里的不清，mac）。
                    OverlayHost.Hide(restoreForeground: false);
                    Log.Info($"clipboard.cleared-on-lock count={locked.ClearOrdinary()}");
                }

                // 翻译浮窗的短时缓存锁屏就清（PLAN-v29 T1，同 mac：只是少请求一次，不看剪贴板那个开关）
                TranslateCoordinator.ForgetCache();
                ScheduleBackup();
            }
            else if (wParam.Value == 8)
            {
                StatusScreenHost.Unlocked();
                ReminderCenter.Unlocked();
                RecordCamera.Resume();
                ScheduleBackup();
                // Win+V、Alt+Tab 的钩子换一个新的（锁着时系统可能因为超时把它摘了，不通知）
                WinVHook.Refresh();
                SwitcherHook.Refresh();
            }
        }
        else if (msg == WmDisplayChange)
        {
            // 显示器插拔、改分辨率：状态屏按现在的屏幕重摆（没在状态屏里什么都不做）；便签屏幕边缘那叠也重摆；正在框选的截图退出；
            // 开着的窗口切换器收起。
            WindowSwitcherHost.Close();
            StatusScreenHost.OnDisplaysChanged();
            // 全屏提醒、边框也按现在的屏重摆（PLAN-v26 E1，mac E13）
            ReminderScreen.DisplaysChanged();
            ReminderGlow.DisplaysChanged();
            NoteDeck.Refresh();
            ScreenshotSession.DisplaysChanged();
            RecordingCountdown.DisplaysChanged();
            RecordingHost.DisplaysChanged();
            // 提示、顶部胶囊：系统挪这扇工具窗不一定挪对，1 秒、3 秒后各按现在的屏重摆（PLAN-v45 R246，mac issue #84）
            NoticeHost.DisplaysChanged();
        }
        else if (msg == 0x001A /* WM_SETTINGCHANGE */)
        {
            // 任务栏换了深浅（ImmersiveColorSet）、开关了高对比度：单色的托盘图标重画（没变什么都不做，PLAN-v54）
            Tray.Refresh();
            if (wParam.Value == 0x002F /* SPI_SETWORKAREA */)
            {
                // 任务栏挪了、自动隐藏开关了：工作区变了，那叠贴着它的边重摆；提示、顶部胶囊同样重摆（PLAN-v45 R246）
                NoteDeck.Refresh();
                NoticeHost.DisplaysChanged();
            }
            else if (wParam.Value == 0x1043 /* SPI_SETCLIENTAREAANIMATION */)
            {
                // 系统设置 › 辅助功能 › 视觉效果「动画效果」拨了：马上跟上（以前要开一次设置窗才重读，PLAN-v57 R323）
                Motion.Refresh();
            }
        }
        else if (msg == 0x0219 /* WM_DEVICECHANGE */ && (uint)wParam.Value is 0x8000 or 0x8004 && ShelfStore.Items.Count > 0)
        {
            // 插上 / 拔掉 U 盘、外接盘（DBT_DEVICEARRIVAL / DBT_DEVICEREMOVECOMPLETE）：暂存里在那块盘上的文件变淡、亮起来（PLAN-v76 R541）
            ShelfStore.Refresh();
        }
        else if (msg == WmTimeChange)
        {
            // 改了系统时间、时区：提醒把记在「将来」的时刻收回来再看一遍；保持唤醒重算到点和时段。
            ReminderCenter.ClockChanged();
            KeepAwakeHost.Evaluate();
        }
        else if (msg == WmPowerBroadcast && wParam.Value is 7 or 0x12)
        {
            // 7 = 从睡眠唤醒（PBT_APMRESUMESUSPEND）、0x12 = 自动唤醒。
            // 醒来还锁着的等解锁再开摄像头（没人在看时灯不亮着）；醒来不用登录的这时就开
            if (wParam.Value == 7 && SessionLock.IsLocked() != true)
            {
                RecordCamera.Resume();
            }

            ScheduleBackup();
            ReminderCenter.Resumed();
            KeepAwakeHost.Evaluate();
            ResumeClipboardIfDue();
            UpdateService.Resumed();
            _ = Syncer.Instance?.RoundAsync();
            WinVHook.Refresh();
            SwitcherHook.Refresh();
        }
        else if (msg == WmPowerBroadcast && wParam.Value == 4)
        {
            // PBT_APMSUSPEND：睡之前把录屏 / 录音收尾，便签落盘；「每隔一阵」的提醒记下从哪一刻离开（PLAN-v57 R325）。
            ReminderCenter.Suspending();
            StopRecordingForSession(locking: false);
            NotesHost.Flush();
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
        // 功能关掉了就什么都不做（热键本来也没注册，保险）。状态屏里也不响应（键盘本来就被拦着，保险）。
        if (!Features.IsOnFor(action) || StatusScreenHost.Active)
        {
            return;
        }

        // 托盘菜单开着时按的（块 4 复查 A10，mac 2b023154 HotKeyAction.freezesScreen）：截图、截取上次区域、截图翻译、识字、录屏照常派发
        // （冻结帧拍进菜单，ScreenshotSession 冻完再收菜单）；别的先收起菜单、等它的模态循环退出再做——不然启动器、剪贴板在菜单
        // 拿着键鼠时弹出，延时截图数完时菜单还开着会被拍进去。主界面开着时按的也先收起它（mac run(_:byKey:)）：它拿着前台，不收的话剪贴板只能复制、
        // 划词翻译取不到字、截图里带着它
        if (LeavesOpener(action))
        {
            return;
        }

        // 按的快捷键，还是从托盘、主界面、启动器来的（PLAN-v58，mac AppDelegate.perform）
        if (HotKeys.CurrentPress is not null)
        {
            Log.Info($"hotkey.pressed {action} keys={HotKeys.ShortcutFor(action) ?? "-"}");
        }
        else
        {
            Log.Info($"app.action {action}");
        }

        WhatsNewHost.Touch(action);
        if (Features.ForHotKey(action) != Feature.WindowSwitcher)
        {
            // 窗口切换器开着时按了别的快捷键：它先收起、不切（PLAN-v55，同 mac）
            WindowSwitcherHost.Close();
        }

        switch (action)
        {
            case HotKeyActions.Clipboard:
                OverlayHost.Toggle(OverlayKind.Clipboard);
                break;
            case HotKeyActions.Launcher:
                OverlayHost.Toggle(OverlayKind.Launcher);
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
            case HotKeyActions.Island:
                NoticeHost.ToggleBoard();
                break;
            case HotKeyActions.DelayedScreenshot:
                DelayedShot.Toggle();
                break;
            case HotKeyActions.ScrollScreenshot:
                ScreenshotSession.Start(ScreenshotMode.Capture, autoScroll: true);
                break;
            case HotKeyActions.PickColor:
                ScreenshotSession.Start(ScreenshotMode.Capture, picksColor: true);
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
            case HotKeyActions.PinsToggle:
                PinHost.ToggleHidden();
                break;
            case HotKeyActions.PinsClose:
                PinHost.CloseAllByUser();
                break;
            case HotKeyActions.Home:
                HomePanel.Toggle();
                break;
            case HotKeyActions.StatusScreen:
                StatusPicker.ToggleOrEnterFirst();
                break;
            case HotKeyActions.ReminderNew:
                NewReminder();
                break;
            case HotKeyActions.KeepAwake:
                KeepAwakeHost.Toggle();
                break;
            case HotKeyActions.AppShortcuts:
                AppShortcutsHost.Toggle();
                break;
            case HotKeyActions.NoteCapture:
                NoteCaptureWindow.Toggle();
                break;
            case HotKeyActions.NoteNew:
                NotesHost.NewNote();
                break;
            case HotKeyActions.NoteAll:
                NotesWindow.ShowWindow();
                break;
            case HotKeyActions.NoteDeck:
                NoteDeck.Summon();
                break;
            case HotKeyActions.Snippets:
                // 片段（PLAN-v29 C1）：呼出面板停在片段，开着且停在片段时收起
                OverlayHost.ToggleSnippets();
                break;
            case HotKeyActions.PasteNext:
                // 粘贴下一条（PLAN-v40 R201）：排着粘贴队列时粘出这一条再换；没排着时说怎么排
                PasteQueueHost.PasteNext();
                break;
            case HotKeyActions.NoteFromSelection:
                // 记下选中的字（PLAN-v29 N1）：取字同划词翻译，记成一条便签
                NotesHost.NoteFromSelection();
                break;
            case HotKeyActions.WindowSwitcher or HotKeyActions.WindowSwitcherApp or HotKeyActions.WindowSwitcherScreen:
                // 窗口切换器（插件，PLAN-v55）：按快捷键打开的，松开它的修饰键就切过去；从别处点的（鼠标按键）没有要松开的键，一直开着
                var opener = HotKeys.CurrentPress is null ? default : SettingsDefaults.EffectiveBinding(SettingsService.Current, action);
                WindowSwitcherHost.Trigger(
                    action switch
                    {
                        HotKeyActions.WindowSwitcherApp => SwitcherScope.FrontApp,
                        HotKeyActions.WindowSwitcherScreen => SwitcherScope.Screen,
                        _ => SwitcherScope.All,
                    },
                    new HotKeyChord(opener.VirtualKey, opener.Modifiers),
                    HotKeys.CurrentPress?.PressedMs ?? Environment.TickCount64);
                break;
            case var layout when WindowLayoutActions.Contains(layout):
                // 窗口布局的十九个动作（插件，PLAN-v55）：摆前台那扇窗口
                WindowLayoutHost.Perform(layout);
                break;
        }
    }

    /// <summary>
    /// 新建提醒（PLAN-v12 N6，mac reminderNew）：打开启动器填好「提醒 」（英文界面是 remind），接着写时间和内容；启动器关着时打开 设置 › 提醒。
    /// 托盘、主界面的「新建提醒…」也走这里。
    /// </summary>
    internal void NewReminder()
    {
        if (Features.IsOn(Feature.Launcher))
        {
            // 英文界面填英文的关键词（mac newReminder，两个都认）
            OverlayHost.ShowLauncher(L10n.IsEnglish ? "remind " : "提醒 ");
        }
        else
        {
            ShowSettings(welcome: false, "reminders");
        }
    }

    /// <summary>主界面点一格：和按它的快捷键做同一件事（PLAN-v10 §5）。</summary>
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
                   HotKeyActions.ScreenshotTranslate or HotKeyActions.Ocr or HotKeyActions.Record or HotKeyActions.ScrollScreenshot
                   or HotKeyActions.PickColor) &&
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
            HotKeyActions.Screenshot or HotKeyActions.ScreenshotLast or HotKeyActions.Ocr or HotKeyActions.ScreenshotTranslate
                or HotKeyActions.ScrollScreenshot or HotKeyActions.PickColor => 300,
            HotKeyActions.Record when !RecordingHost.IsRecording => 300,
            HotKeyActions.SelectionTranslate or HotKeyActions.TranslateReplace or HotKeyActions.NoteFromSelection or HotKeyActions.PasteNext => 180,
            _ => 0,
        };
        if (wait > 0)
        {
            await Task.Delay(wait);
        }

        run();
    }

    private string? _awakeSignature;

    private void OnSettingsChanged()
    {
        SnippetTyping.Refresh();
        // 只在热键真的变了时才重注册：每次保存都清空重注册的话，别的设置一改热键也会短暂失效
        // （第二版 §2 第 1 条）。
        var signature = HotKeySignature(SettingsService.Current);
        if (signature != _hotKeySignature)
        {
            RegisterHotKeys();
        }

        // 停用名单、全屏开关一改（设置页、托盘那一项、导入）当场按此刻的前台重算（PLAN-v18 L10 ②）
        var blocks = string.Join('\n', SettingsService.Current.HotKeyBlockedApps) + "\n" + SettingsService.Current.HotKeyBlockFullscreen;
        if (blocks != _blockSignature)
        {
            _blockSignature = blocks;
            HotKeyBlocker.Refresh();
        }

        // 保持唤醒的定时、屏幕熄不熄、自动停（PLAN-v56）改了：当场重算（定时被改了引起的进出不说，KeepAwakeHost 自己认）
        var awake = SettingsService.Current.KeepAwakeSchedule + "|" + SettingsService.Current.KeepAwakeDisplay + "|" +
                    SettingsService.Current.KeepAwakeStopOnLock + "|" + SettingsService.Current.KeepAwakeStopOnLowBattery + "|" +
                    SettingsService.Current.KeepAwakeBatteryThreshold + "|" + string.Join(",", SettingsService.Current.KeepAwakeApps);
        if (awake != _awakeSignature)
        {
            _awakeSignature = awake;
            KeepAwakeHost.Evaluate();
        }

        // App 快捷键「按住一个键叫出来」开关：该听键盘就订、不该听就退订（PLAN-v32）
        AppShortcutsHost.Apply();
        // 鼠标按键（PLAN-v56）：设的键、停用名单变了跟上
        MouseButtonsHost.Apply();

        if (_autoCheck != SettingsService.Current.AutoCheckUpdates)
        {
            _autoCheck = SettingsService.Current.AutoCheckUpdates;
            UpdateService.Configure(SettingsService.Current.AutoCheckUpdates);
        }

        // 抢先体验拨了（设置页、同步、导入）：手上的测试版按新口径收起、再查一次
        if (_earlyAccess != SettingsService.Current.UpdateEarlyAccess)
        {
            _earlyAccess = SettingsService.Current.UpdateEarlyAccess;
            UpdateService.EarlyAccessChanged(_earlyAccess);
        }

        // REVIEW R44：外观、强调色真的变了，才换强调色资源、重建设置页；别的保存（每次截图记上次区域、
        // 翻译窗收起记位置……）以前也整页重建，设置窗关着（只是隐藏）也照建。
        // 功能开关变了只停 / 起后台工作，设置页不重建：开关就在当前页上、已经拨过去了（以前也算进外观，
        // 一拨整页重建，所有开关都闪一下，2026-10-29 用户反馈）。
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
        // 便签屏幕边缘那叠：设置里那几项真变了才重摆（导入、同步换了设置也走这里）。
        NoteDeck.SettingsChanged();
    }

    private static string AppearanceSignature(Settings settings) => settings.Theme + "|" + settings.Accent;

    private static string FeatureSignature()
        => string.Concat(Enum.GetValues<Feature>().Select(feature => Features.IsOn(feature) ? '1' : '0'));

    /// <summary>重注册全部热键，并记下这次用的绑定组合（用来判断下次保存要不要重注册）。</summary>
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
                // 命令的快捷键和命令的开关（关掉的命令不注册它的键）
                .Concat((settings.LauncherCommandHotKeys ?? new Dictionary<string, string>())
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => $"{pair.Key}={pair.Value}"))
                .Concat(settings.LauncherCommandsOff ?? new List<string>())
                .Append($"scripts:{settings.LauncherScripts}")
                // 用 Win+V 打开剪贴板（issue #66）、换掉系统的 Alt+Tab（PLAN-v55）：一改就重注册，钩子跟着 RegisterAll 起停
                .Append($"winv:{settings.ClipboardWinV}")
                .Append($"alttab:{settings.SwitcherReplacesAltTab}"));
}
