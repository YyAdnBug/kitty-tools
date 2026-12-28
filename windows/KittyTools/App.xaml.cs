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
            _runtime = ShellRuntime.Start();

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
