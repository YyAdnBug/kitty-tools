// 第 1 批的壳：单实例、设置、托盘、热键、浮层和轻提示。各模块后续接上。
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;

namespace KittyTools;

public partial class App : Application
{
    private ShellRuntime? _runtime;

    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => CrashLog.Record("appdomain", e.ExceptionObject as Exception);
        // 原生层抛上来的只有「未指定的错误」，e.Message 里常有真正的原因（找不到的资源键之类）：写进崩溃记录的 message，不进日志
        UnhandledException += (_, e) => CrashLog.Record("xaml", e.Exception, e.Message);
#if DEBUG
        // 日志可记 Message：只在 Debug 版里编进去，是 XAML 说的哪个资源键、第几行没找到
        DebugSettings.XamlResourceReferenceFailed += (_, e) => Log.Warn("xaml.resource-failed " + e.Message);
#endif
        TaskScheduler.UnobservedTaskException += (_, e) => CrashLog.Record("task", e.Exception);
        // 自检档里 KITTY_APP_THEME=dark / light 把 App 的主题定死，当作系统是深色 / 浅色（不用去改系统设置）：
        // WinUI 自己的主题画刷按它解，外观设置和系统不一致时的颜色问题要靠它看（HANDTEST 805–807）。
        if (Paths.IsTestProfile && Environment.GetEnvironmentVariable("KITTY_APP_THEME") is { } appTheme)
        {
            if (appTheme == "dark")
            {
                RequestedTheme = ApplicationTheme.Dark;
            }
            else if (appTheme == "light")
            {
                RequestedTheme = ApplicationTheme.Light;
            }
        }

        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            CrashLog.Record("initialize", ex);
            throw;
        }
    }

    private static void LogCrash(string stage, Exception? ex) => CrashLog.Record(stage, ex);

    /// <summary>
    /// 界面语言（PLAN-v37 A，Core L10n）：Settings.Load 之后、第一次取字之前定下，这次运行不再变（同 mac：改了要重新打开）。
    /// 测试档里 KITTY_LANGUAGE=en / zh-Hans 能临时指定（截图自检出英文图，同 mac -testLanguage），不改设置、设置页也不提示重新打开。
    /// 查不到英文的字测试档里记一次日志（l10n.missing），正式版不记。
    /// </summary>
    private static void StartLanguage()
    {
        var stored = Core.L10n.Normalize(SettingsService.Current.InterfaceLanguage);
        SettingsService.LanguageAtLaunch = stored;
        var choice = Paths.IsTestProfile && Environment.GetEnvironmentVariable("KITTY_LANGUAGE") is { Length: > 0 } forced ? forced : stored;
        Core.L10n.Start(choice, SettingsService.SystemLanguages());
        if (Paths.IsTestProfile)
        {
            Core.L10n.Missing = key => Log.Info("l10n.missing " + key.Replace('\n', ' '));
            // R169：读到的系统首选语言（GlobalizationPreferences，只有语言代码），和 设置 › 时间和语言 里的先后对一下
            Log.Info($"app.system-languages {string.Join(",", SettingsService.SystemLanguages())}");
        }

        Log.Info($"app.language {(Core.L10n.IsEnglish ? "en" : "zh-Hans")} stored={stored}");
        if (Paths.IsTestProfile && Core.L10n.IsEnglish)
        {
            // R168：第一次查英文时才建那张表（约 4800 条，Debug 下还要 JIT 那个很大的方法），量一下多久
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _ = T("剪贴板");
            Log.Info($"l10n.table-built ms={watch.ElapsedMilliseconds}");
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Log.Initialize();
            SettingsService.Load();
            StartLanguage();
            // 新功能标记（PLAN-v16 G3）：记「看过这一版」之前先按上次运行的版本记账（新装不标）
            WhatsNewHost.Adopt();
            CrashLog.CheckOnStartup();
            Theme.ApplyAccent();
            Theme.WatchSystemAccent();
            XamlProbe.Run();
            var commandLine = Environment.GetCommandLineArgs();
            if (HeightAnimationProbe.IsRequested(commandLine))
            {
                // R12 的高度动画逐帧自检：只开自己的无边框窗口，跑完写报告就退。
                var directory = HeightAnimationProbe.DirectoryFrom(commandLine);
                if (directory is not null)
                {
                    _ = HeightAnimationProbe.RunAsync(directory);
                    return;
                }
            }

            if (NoticeAnimationProbe.IsRequested(commandLine))
            {
                // PLAN-v7 第 3 批：轻提示长出 / 换内容 / 抖 / 缩回的逐帧自检，只抓自己的提示窗口，跑完就退。
                var directory = NoticeAnimationProbe.DirectoryFrom(commandLine);
                if (directory is not null)
                {
                    _ = NoticeAnimationProbe.RunAsync(directory);
                    return;
                }
            }

            if (HudCloseProbe.IsRequested(commandLine) && HudCloseProbe.DirectoryFrom(commandLine) is { } hudClose)
            {
                // 2026-12-08：录音 / 录屏控制条关掉那一下逐帧量有没有白一下（只在测试档，只读控制条那一块），跑完就退。
                _ = HudCloseProbe.RunAsync(hudClose);
                return;
            }

            if (NoticeScreenProbe.IsRequested(commandLine) && NoticeScreenProbe.DirectoryFrom(commandLine) is { } noticeScreen)
            {
                // 2026-12-08：轻提示出现 / 展开 / 合回 / 换内容 / 收起在屏上逐帧（只在测试档，只读底板那一块），跑完就退。
                _ = NoticeScreenProbe.RunAsync(noticeScreen);
                return;
            }

            _runtime = ShellRuntime.Start();
            if (MotionScreenProbe.IsRequested(commandLine) && MotionScreenProbe.DirectoryFrom(commandLine) is { } motionScreen)
            {
                // 2026-12-12：各面板交互动画在屏上逐帧（只在测试档，只读底板上那一块），跑完就退。要等 ShellRuntime 起来。
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = MotionScreenProbe.RunAsync(motionScreen));
                return;
            }

            if (UiSnapshotProbe.IsRequested(commandLine))
            {
                // PLAN-v7 §2.4：离屏出图，跑完就退；不影响正常启动。
                var directory = UiSnapshotProbe.DirectoryFrom(commandLine);
                if (directory is not null)
                {
                    _ = UiSnapshotProbe.RunAsync(directory);
                    return;
                }
            }

            if (ClotheslineScreenProbe.IsRequested(commandLine) && ClotheslineScreenProbe.DirectoryFrom(commandLine) is { } clothesline)
            {
                // 2026-12-12：晾衣绳挂上去、出来、摆在屏上逐帧（只在测试档，只读自己的底板那两块），跑完就退。
                _ = ClotheslineScreenProbe.RunAsync(clothesline);
                return;
            }

            if (OverlayScreenProbe.IsRequested(commandLine) && OverlayScreenProbe.DirectoryFrom(commandLine) is { } overlayScreen)
            {
                // 2026-12-12：各浮层（录制条、角落卡、钉图、截图遮罩、状态屏胶囊、便签那叠 / 浮动 / 飞进药丸、几块面板）在屏上逐帧
                // （只在测试档，只读底板那一块），跑完就退。
                _ = OverlayScreenProbe.RunAsync(overlayScreen);
                return;
            }

            if (NotesUiProbe.IsRequested(commandLine) && NotesUiProbe.DirectoryFrom(commandLine) is { } notesProbe)
            {
                // PLAN-v13 第 5–7 批：便签各扇窗的截图自检（只在测试档），跑完就退。
                _ = NotesUiProbe.RunAsync(notesProbe);
                return;
            }

            if (NoteEditorProbe.IsRequested(commandLine) && NoteEditorProbe.DirectoryFrom(commandLine) is { } noteProbe)
            {
                // PLAN-v13 第 4 批：便签正文编辑器那 7 条 RichEdit 行为的自检（只在测试档），跑完就退。
                _ = NoteEditorProbe.RunAsync(noteProbe);
                return;
            }

            if (CopyFileProbe.IsRequested(commandLine) && CopyFileProbe.DirectoryFrom(commandLine) is { } copyProbe)
            {
                // PLAN-v15：截图拷贝为文件的自检（只在测试档），跑完就退。
                _ = CopyFileProbe.RunAsync(copyProbe);
                return;
            }

            if (PanelResizeProbe.IsRequested(commandLine) && PanelResizeProbe.DirectoryFrom(commandLine) is { } resizeProbe)
            {
                // PLAN-v16 第 1 批：拖边改大小的自检（只在测试档），跑完就退。
                _ = PanelResizeProbe.RunAsync(resizeProbe);
                return;
            }

            if (ListTopProbe.DirectoryFrom(commandLine) is { } listTop)
            {
                // 2026-12-31：面板每次呼出列表都要在最顶上（只在测试档），跑完就退。
                _ = ListTopProbe.RunAsync(listTop);
                return;
            }

            if (TranslateAppendProbe.DirectoryFrom(commandLine) is { } appendProbe)
            {
                // PLAN-v60：增量翻译、附加请求参数的自检（只在测试档，要先起本机的假服务），跑完就退。
                _ = TranslateAppendProbe.RunAsync(appendProbe);
                return;
            }

            if (OcrProbe.DirectoryFrom(commandLine) is { } ocrProbe)
            {
                // PLAN-v59 §3.7：识字的回归（只在测试档），跑完就退。
                _ = OcrProbe.RunAsync(ocrProbe);
                return;
            }

            if (OverlayTranslateProbe.IsRequested(commandLine) && OverlayTranslateProbe.DirectoryFrom(commandLine) is { } overlayProbe)
            {
                // PLAN-v16 第 2 批：截图翻译原位覆盖、文字钉图的自检（只在测试档），跑完就退。
                _ = OverlayTranslateProbe.RunAsync(overlayProbe);
                return;
            }

#if DEBUG
            if (commandLine.FirstOrDefault(arg => arg.StartsWith(IconOutlineProbe.ArgumentPrefix, StringComparison.OrdinalIgnoreCase)) is { } outline)
            {
                // PLAN-v20 K3：功能图标的路径数据（只在 Debug），写完就退。
                IconOutlineProbe.Run(outline[IconOutlineProbe.ArgumentPrefix.Length..]);
                return;
            }
#endif

            if (KeepAwakeProbe.IsRequested(commandLine) && KeepAwakeProbe.DirectoryFrom(commandLine) is { } awakeProbe)
            {
                // PLAN-v20 第 3 批：保持唤醒真的挂上 / 撤掉电源请求（只在测试档），跑完就退。要等 ShellRuntime 起来，不 return。
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = KeepAwakeProbe.RunAsync(awakeProbe));
            }

            if (WindowToolsProbe.IsRequested(commandLine) && WindowToolsProbe.DirectoryFrom(commandLine) is { } windowTools)
            {
                // PLAN-v55：窗口布局摆自己开的三扇窗口、切换器只列这三扇（只在测试档），跑完就退。要等 ShellRuntime 起来，不 return。
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = WindowToolsProbe.RunAsync(windowTools));
            }

            if (PlatformProbe.IsRequested(commandLine) && PlatformProbe.DirectoryFrom(commandLine) is { } platformProbe)
            {
                // 0.6.0 核验：亮度、读菜单、媒体会话、无线电、表情包下载、右键菜单的注册表（只在测试档），跑完就退。要等 ShellRuntime 起来，不 return。
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = PlatformProbe.RunAsync(platformProbe, PlatformProbe.OnlyFrom(commandLine)));
            }

            if (SettingsProbe.IsRequested(commandLine) && SettingsProbe.DirectoryFrom(commandLine) is { } settingsProbe)
            {
                // PLAN-v23：设置窗交互（只在测试档），跑完就退。要等 ShellRuntime 起来，不 return。
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => _ = SettingsProbe.RunAsync(settingsProbe));
            }

            if (ElementProbe.IsRequested(commandLine) && ElementProbe.DirectoryFrom(commandLine) is { } elementProbe)
            {
                // PLAN-v20 第 6 批：框选时悬停识别元素（只在测试档），跑完就退。
                _ = ElementProbe.RunAsync(elementProbe);
                return;
            }

            if (ScrollBandProbe.IsRequested(commandLine) && ScrollBandProbe.DirectoryFrom(commandLine) is { } scrollProbe)
            {
                // PLAN-v20 第 1 批：长截图框住页面里的一小块滚动区（只在测试档），跑完就退。
                _ = ScrollBandProbe.RunAsync(scrollProbe);
                return;
            }

            if (ScriptProbe.IsRequested(commandLine) && ScriptProbe.DirectoryFrom(commandLine) is { } scriptProbe)
            {
                // PLAN-v18 L1：脚本命令实跑的自检（只在测试档），跑完就退。
                _ = ScriptProbe.RunAsync(scriptProbe);
                return;
            }

            if (SettingsSyncProbe.IsRequested(commandLine) && SettingsSyncProbe.DirectoryFrom(commandLine) is { } settingsSyncProbe)
            {
                // PLAN-v21 第 2 批：设置同步在临时文件夹里走几轮真的同步（只在测试档），跑完就退。
                _ = SettingsSyncProbe.RunAsync(settingsSyncProbe);
                return;
            }

            if (PinTextProbe.DirectoryFrom(commandLine) is { } pinTextProbe)
            {
                // PLAN-v26 S8：钉一张文字卡、认字、全选和选一行，抓下钉图（只在测试档），跑完就退。
                _ = PinTextProbe.RunAsync(pinTextProbe);
                return;
            }

            if (WindowShadowProbe.DirectoryFrom(commandLine) is { } shadowProbe)
            {
                // PLAN-v26 S3：单独抓设置窗、带阴影出图，量四角和阴影（只在测试档），跑完就退。
                _ = WindowShadowProbe.RunAsync(shadowProbe);
                return;
            }

            if (TranslateLiveProbe.IsRequested(commandLine) && TranslateLiveProbe.DirectoryFrom(commandLine) is { } translateProbe)
            {
                // PLAN-v26 第 3 批：内置智谱真的翻 30 种语言、长文分段、讲解和附加要求（只在测试档），跑完就退。
                _ = TranslateLiveProbe.RunAsync(translateProbe);
                return;
            }

            if (SyncServerProbe.IsRequested(commandLine) && SyncServerProbe.DirectoryFrom(commandLine) is { } syncProbe)
            {
                // PLAN-v19 核验：连本机测试 WebDAV 服务器走几轮真的同步（只在测试档），跑完就退。
                _ = SyncServerProbe.RunAsync(syncProbe);
                return;
            }

            if (ReminderSoundProbe.IsRequested(commandLine) && ReminderSoundProbe.DirectoryFrom(commandLine) is { } soundProbe)
            {
                // PLAN-v16 第 4 批：提醒提示音文件的自检（只在测试档），跑完就退。
                _ = ReminderSoundProbe.RunAsync(soundProbe);
                return;
            }

            if (Environment.GetCommandLineArgs().Contains("--crash-test=native", StringComparer.OrdinalIgnoreCase))
            {
                // 我们的崩溃记录接不到的那种（PLAN-v58）：只有系统的「应用程序」日志里有，诊断包的 crashes.txt 要能带上
                Environment.FailFast("--crash-test=native");
            }

            if (Environment.GetCommandLineArgs().Contains("--crash-test", StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("--crash-test");
            }
        }
        catch (Exception ex)
        {
            LogCrash("launched", ex);
            throw;
        }
    }
}
