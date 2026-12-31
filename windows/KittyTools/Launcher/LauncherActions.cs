// 启动器里本 App 自己的动作（PLAN-v9-launcher R12 = PLAN-v9 L8，照 mac LauncherItem.actions）：和托盘菜单同名同序——
// 剪贴板历史、粘贴下一条（排着粘贴队列时）、片段（PLAN-v29 C1）、暂停记录剪贴板（副标题写正在记录 / 已暂停）、忽略下一次复制（没暂停时）、
// 停止粘贴队列（排着时；PLAN-v40 起这一节的先后同 mac）｜输入翻译、复制即译（已开启 / 已关闭）｜截图、截图翻译、截取上次区域、
// 延时截图、长截图、识字、取色（长截图、取色 PLAN-v69 第二轮）、录屏、录音、钉住剪贴板里的图或文字、截图历史、隐藏 / 显示全部钉图和关闭全部钉图
// （有钉图时，PLAN-v9 S10）｜便签（快速记一条、新建便签、全部便签、
// 屏幕边缘的便签、记下选中的字 PLAN-v29 N1）｜打开主界面（PLAN-v10 §5）、设置、快捷键速查表、
// 关于 Kitty Tools、查看日志、导出诊断包（这两条只在启动器和 设置 › 关于，托盘菜单不加，PLAN-v58）、检查更新（有新版本时「更新到 x」）、退出 Kitty Tools。
// 关着的功能那一节不列（Feature）；启动器自己、划词翻译不列（点了启动器，原来的程序就不在前台了，取不到选中的字，同托盘 G1）。
// 记下选中的字照 mac 列着（PLAN-v29 N1）：启动器收起时把前台还给原来的程序，200 ms 后再取字（StartLater）——它要的只是那段字，不怕前台换过一次。
// 副标题只写「Kitty Tools」，英文名和拼音只进匹配；对得上全局快捷动作的，选中时右边显示它的键帽。
// 退出排在最后（同系统命令），避免回车误退；退出不记使用。老的 9 个 id 不改（使用记录按 id 累计）。
// 状态屏（PLAN-v12 N5，mac LauncherItem.statusPreset）：每个状态一行，id 是「statusScreen:」+ 状态的 id（收藏按它认），标题是状态的标题、
// 右侧小字「状态屏」，输标题、「状态屏」、拼音都搜得到；Enter 直接进入、不确认，所以同分时排在别的结果后面、也不记使用。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class LauncherActions
{
    public const string Clipboard = "action:clipboard";
    public const string PauseClipboard = "action:pause-clipboard";

    /// <summary>忽略下一次复制（PLAN-v40 R202，mac MenuExtra.skipNextCopy）：没暂停记录时列，等着时副标题「等着下一次复制」。</summary>
    public const string SkipNextCopy = "action:skip-next-copy";

    /// <summary>粘贴下一条、停止粘贴队列（PLAN-v40 R201，mac pasteNext / MenuExtra.stopPasteQueue）：只在排着粘贴队列时列。</summary>
    public const string PasteNext = "action:paste-next";

    public const string StopPasteQueue = "action:stop-paste-queue";

    /// <summary>片段（PLAN-v29 C1，mac 内置动作从全局动作表来）：同全局动作「片段」，呼出面板停在片段。</summary>
    public const string Snippets = "action:snippets";
    public const string Translate = "action:translate";
    public const string CopyTranslate = "action:copy-translate";
    public const string Screenshot = "action:screenshot";
    public const string ScreenshotTranslate = "action:screenshot-translate";
    public const string ScreenshotLast = "action:screenshot-last";
    public const string DelayedScreenshot = "action:delayed-screenshot";

    /// <summary>长截图、取色（mac 0.12.1 的全局动作）：同一个框选，一个框完直接转长截图，一个只有放大镜、点一下复制色值。</summary>
    public const string ScrollScreenshot = "action:scroll-screenshot";

    public const string PickColor = "action:pick-color";
    public const string Ocr = "action:ocr";
    public const string ShotHistory = "action:shot-history";

    /// <summary>晾衣绳（PLAN-v35 D4，mac 内置动作 clothesline）：出来 / 收起。</summary>
    public const string Shelf = "action:clothesline";
    public const string PinClipboard = "action:pin-clipboard";
    public const string PinsToggle = "action:pins-toggle";
    public const string PinsClose = "action:pins-close";
    public const string Record = "action:record";
    public const string Audio = "action:audio";
    public const string RecordPause = "action:record-pause";
    public const string NoteCapture = "action:note-capture";
    public const string NoteNew = "action:note-new";
    public const string NoteAll = "action:note-all";
    public const string NoteDeck = "action:note-deck";

    /// <summary>记下选中的字（PLAN-v29 N1，mac 内置动作 noteFromSelection）：启动器收起、前台还回去之后取字。</summary>
    public const string NoteFromSelection = "action:note-from-selection";
    public const string KeepAwake = "action:keep-awake";

    /// <summary>显示 App 快捷键（插件，PLAN-v32，mac 内置动作 appShortcuts）：启动器收起、前台还回去之后读那个程序的菜单。</summary>
    public const string AppShortcuts = "action:app-shortcuts";
    public const string Home = "action:home";
    /// <summary>顶部胶囊的文件暂存（PLAN-v57；Shelf 是晾衣绳）。</summary>
    public const string FileShelf = "action:file-shelf";

    /// <summary>打开刘海岛（插件，PLAN-v61）。</summary>
    public const string Island = "action:island";
    public const string Settings = "action:settings";
    public const string Shortcuts = "action:shortcuts";
    public const string About = "action:about";
    public const string Logs = "action:logs";
    public const string Diagnostics = "action:diagnostics";
    public const string Update = "action:update";
    public const string Quit = "action:quit";

    /// <summary>新建提醒、新建脚本、复制给 AI 的脚本写法说明（mac 内置动作 reminderNew、scripts-new、scripts-ai-guide，REVIEW R92）。</summary>
    public const string ReminderNew = "action:reminder-new";

    public const string ScriptNew = "action:scripts-new";

    public const string ScriptGuide = "action:scripts-ai-guide";

    /// <summary>窗口布局的一个动作（插件，PLAN-v55）：后面接动作名（WindowLayoutActions）。</summary>
    private const string WindowLayoutPrefix = "action:window:";

    /// <summary>状态屏的一个状态：后面接 StatusPreset.Id。</summary>
    public const string StatusPrefix = "statusScreen:";

    public static bool IsStatusPreset(string target) => target.StartsWith(StatusPrefix, StringComparison.Ordinal);

    /// <summary>
    /// 一个内置动作：标题（中文原文，显示时按界面语言翻；Id 是显式键）、别名（英文和几个中文说法，照 mac LauncherItem.aliases）、图标、家族色、
    /// 对得上的全局快捷动作。
    /// </summary>
    private sealed record Definition(
        string Target, string Title, string English, string Glyph, string Family, string? HotKey = null, string[]? Aliases = null,
        string? Id = null);

    /// <summary>按此刻的状态列（暂停没有、复制即译开没开、在不在录、有没有新版本、哪些功能开着）。</summary>
    public static List<LauncherItem> Items()
    {
        var runtime = ShellRuntime.Instance;
        var items = new List<LauncherItem>();
        if (Features.IsOn(Feature.Clipboard))
        {
            items.Add(Item(new(Clipboard, "剪贴板历史", "Clipboard History", FeatureIcons.Clipboard, "clipboard", HotKeyActions.Clipboard)));
            // 粘贴下一条（PLAN-v40 R201）：紧跟剪贴板历史，只在排着时列；搜「队列」「下一条」都找得到（mac 的搜索词）
            if (PasteQueueHost.IsActive)
            {
                items.Add(Item(new(PasteNext, "粘贴下一条", "Paste Next Queue Stack", Glyphs.Queue, "clipboard", HotKeyActions.PasteNext,
                    new[] { "粘贴队列", "下一条" })));
            }
        }

        // 片段排在剪贴板历史（和粘贴下一条）后面、暂停记录前面（PLAN-v40 R202 起同 mac：一节的动作在前，开关接在后面）
        if (Features.IsOn(Feature.Snippets))
        {
            items.Add(Item(new(Snippets, "片段", "Snippets Text Expansion Templates", FeatureIcons.Snippets, "clipboard", HotKeyActions.Snippets,
                Id: "settings.page.snippets")));
        }

        if (Features.IsOn(Feature.Clipboard))
        {
            items.Add(Item(
                new(PauseClipboard, "暂停记录剪贴板", "Pause Clipboard Recording", Glyphs.PauseCircle, "clipboard"),
                runtime?.Clipboard?.Paused == true ? T("已暂停") : T("正在记录")));
            // 忽略下一次复制（PLAN-v40 R202）：暂停着时没有意义，不列
            if (runtime?.Clipboard is { Paused: false } clipboard)
            {
                items.Add(Item(new(SkipNextCopy, "忽略下一次复制", "Ignore Next Copy Skip", Glyphs.Hide, "clipboard"),
                    clipboard.SkipsNextCopy ? T("等着下一次复制") : "Kitty Tools"));
            }

            if (PasteQueueHost.IsActive)
            {
                items.Add(Item(new(StopPasteQueue, "停止粘贴队列", "Stop Paste Queue", Glyphs.StopCircle, "clipboard")));
            }
        }

        if (Features.IsOn(Feature.Translate))
        {
            items.Add(Item(new(Translate, "输入翻译", "Translate Input", FeatureIcons.TranslateInput, "translate", HotKeyActions.InputTranslate)));
            // 截图翻译归翻译（mac HotKeyAction.feature / color），截图关着照样在（REVIEW R90）
            items.Add(Item(new(ScreenshotTranslate, "截图翻译", "Screenshot Translate", FeatureIcons.TranslateScreenshot, "translate",
                HotKeyActions.ScreenshotTranslate)));
            items.Add(Item(
                new(CopyTranslate, "复制即译", "Copy to Translate", Glyphs.Copy, "translate"),
                SettingsService.Current.CopyTranslate ? T("已开启") : T("已关闭")));
        }

        // 截图与录制的先后同 mac（截图、截取上次区域、延时截图、长截图、识字、取色、录屏、录音、钉住剪贴板里的图或文字、
        // 截图历史、晾衣绳、钉图两项，REVIEW R90）
        var screenshot = Features.IsOn(Feature.Screenshot);
        if (screenshot)
        {
            items.Add(Item(new(Screenshot, "截图", "Screenshot Capture", FeatureIcons.Screenshot, "capture", HotKeyActions.Screenshot,
                Id: "action.screenshot")));
            items.Add(Item(new(ScreenshotLast, "截取上次区域", "Capture Last Region", FeatureIcons.ScreenshotLast, "capture", HotKeyActions.ScreenshotLast)));
            items.Add(Item(new(DelayedScreenshot, "延时截图", "Delayed Screenshot Timer Self-timer 延时 定时 倒计时", Glyphs.Timer, "capture",
                HotKeyActions.DelayedScreenshot)));
            items.Add(Item(new(ScrollScreenshot, "长截图", "Scrolling Screenshot Long Full Page 滚动截图 滚动截屏 整页截图 长图", Glyphs.LongScreenshot,
                "capture", HotKeyActions.ScrollScreenshot)));
            items.Add(Item(new(Ocr, "识字", "OCR Recognize Text QR", FeatureIcons.ScreenshotText, "capture", HotKeyActions.Ocr)));
            items.Add(Item(new(PickColor, "取色", "Color Picker Eyedropper Hex 取色器 吸管 拾色 颜色 色值", Glyphs.Eyedropper, "capture",
                HotKeyActions.PickColor)));
        }

        if (Features.IsOn(Feature.Recording))
        {
            items.Add(Item(new(Record, RecordingHost.IsRecording ? "停止录屏" : "录屏", "Screen Recording Record Video", FeatureIcons.Record,
                "capture", HotKeyActions.Record)));
            items.Add(Item(new(Audio, AudioHost.IsRecording ? "停止录音" : "录音", "Audio Recording Record Voice Microphone",
                FeatureIcons.RecordAudio, "capture", HotKeyActions.Audio)));
            // 暂停 / 继续录制（PLAN-v26 V2）：在录屏或录音时才列
            var paused = RecordingHost.IsRecording ? RecordingHost.IsPaused : AudioHost.IsPaused;
            if (RecordingHost.IsRecording || (AudioHost.IsRecording && !AudioHost.IsArmed))
            {
                items.Add(Item(new(RecordPause, paused ? "继续录制" : "暂停录制", "Pause Resume Recording 暂停录屏 继续录屏 暂停录音 继续录音",
                    Glyphs.PauseCircle, "capture", HotKeyActions.RecordPause)));
            }
        }

        if (screenshot)
        {
            // 搜「钉图」「贴图」也找得到它（标题是「钉住…」；别家把钉文字叫贴图，mac 同）
            items.Add(Item(new(PinClipboard, "钉住剪贴板里的图或文字", "Pin Clipboard Image Text", FeatureIcons.Pin, "capture",
                HotKeyActions.PinClipboard, new[] { "钉图", "贴图" })));
            items.Add(Item(new(ShotHistory, "截图历史", "Screenshot History", FeatureIcons.ScreenshotHistory, "capture", HotKeyActions.ShotHistory)));
            items.Add(Item(new(Shelf, "晾衣绳", "Clothesline Screenshot Shelf", FeatureIcons.Clothesline, "capture", HotKeyActions.Clothesline,
                new[] { "截图", "截完图" })));
            if (PinHost.Count > 0)
            {
                items.Add(Item(new(PinsToggle, PinHost.AllHidden ? "显示全部钉图" : "隐藏全部钉图", "Show Hide All Pins",
                    Glyphs.Pin, "capture", HotKeyActions.PinsToggle, new[] { "隐藏钉图", "显示钉图", "贴图" })));
                items.Add(Item(new(PinsClose, "关闭全部钉图", "Close All Pins Unpin Dismiss", Glyphs.Unpin, "capture",
                    HotKeyActions.PinsClose, new[] { "关闭钉图", "取消钉图", "取消所有钉图", "一键关闭钉图", "贴图" })));
            }
        }

        // 便签（PLAN-v13，同 mac 启动器里那三项：名字和托盘、快捷键页同名）。
        if (Features.IsOn(Feature.Notes))
        {
            items.Add(Item(new(NoteCapture, "快速记一条", "Quick Note Capture 便签", FeatureIcons.NotesCapture, "notes", HotKeyActions.NoteCapture)));
            items.Add(Item(new(NoteNew, "新建便签", "New Note Sticky", FeatureIcons.NotesNew, "notes", HotKeyActions.NoteNew)));
            items.Add(Item(new(NoteAll, "全部便签", "All Notes Sticky", FeatureIcons.Notes, "notes", HotKeyActions.NoteAll)));
            items.Add(Item(new(NoteDeck, "屏幕边缘的便签", "Notes on Screen Edge Deck Sticky 便签 侧边", Glyphs.DockRight, "notes",
                HotKeyActions.NoteDeck)));
            // 搜「便签」「划词」「选中」都找得到（同 mac LauncherItem 给它的搜索词）
            items.Add(Item(new(NoteFromSelection, "记下选中的字", "Note Selected Text Selection", Glyphs.NoteFromSelection, "notes",
                HotKeyActions.NoteFromSelection, new[] { "便签", "划词", "选中", "记成便签" })));
        }

        // 提醒（mac 内置动作 reminderNew，排在状态屏前面）：同它的快捷键，打开启动器填好「提醒 」（REVIEW R92）
        if (Features.IsOn(Feature.Reminders))
        {
            items.Add(Item(new(ReminderNew, "新建提醒", "New Reminder Alarm Timer", FeatureIcons.Reminders, "reminders", HotKeyActions.ReminderNew)));
        }

        if (Features.IsOn(Feature.StatusScreen))
        {
            // 设置里开了「直接进入」时，第一个状态右边写状态屏的快捷键（按它进的就是这个）。
            var entersFirst = SettingsService.Current.StatusScreenHotKeyEntersFirst;
            var presets = StatusScreenHost.Presets;
            for (var index = 0; index < presets.Count; index++)
            {
                // 自带的状态没改过名的按界面语言显示（E 的 StatusPresets.DisplayTitle）；存的那份（中文）、「状态屏」和它们的拼音也进搜索名，中英都能搜到
                var stored = presets[index].Title;
                var item = Item(
                    new(StatusPrefix + presets[index].Id, StatusPresets.DisplayTitle(presets[index]), "Status Screen", FeatureIcons.StatusScreen,
                        "statusScreen", entersFirst && index == 0 ? HotKeyActions.StatusScreen : null, new[] { stored, "状态屏" }),
                    priority: 1, user: true);
                var symbol = presets[index].Symbol;
                items.Add(item with { Note = T("状态屏"), Emoji = symbol.Length > 0 ? symbol : null });
            }
        }

        // 保持唤醒（插件，PLAN-v20 K1）：只打关键词时是这一行（按一下开无限期、开着时停）；「awake 2小时」这类走 KeepAwakeLauncher
        if (Features.IsOn(Feature.KeepAwake))
        {
            items.Add(Item(new(KeepAwake, KeepAwakeHost.HasSession ? "停止保持唤醒" : "保持唤醒", "Keep Awake Caffeinate Caffeine Prevent Sleep",
                    FeatureIcons.KeepAwake, "keepAwake", HotKeyActions.KeepAwake, new[] { "awake", "防息屏", "防止睡眠", "不睡眠", "屏幕常亮" }),
                KeepAwakeHost.IsActive ? T("保持唤醒中 · {0}", KeepAwakeHost.Status()) : "Kitty Tools"));
        }

        // App 快捷键（插件，PLAN-v32）：读的是启动器收起后回到前台的那个程序
        if (Features.IsOn(Feature.AppShortcuts))
        {
            items.Add(Item(new(AppShortcuts, "显示 App 快捷键", "App Shortcuts Cheat Sheet Menu", FeatureIcons.AppShortcuts,
                "shortcut", HotKeyActions.AppShortcuts, new[] { "快捷键列表", "菜单快捷键", "cheatsheet" })));
        }

        // 窗口布局（插件，PLAN-v55）：摆的是启动器收起后回到前台的那扇窗口
        if (Features.IsOn(Feature.WindowLayout))
        {
            items.AddRange(WindowLayoutActions.All.Select(layout => Item(new(
                WindowLayoutPrefix + layout.Action, layout.Title, layout.English, WindowLayoutGlyphs.For(layout.Action), "windowLayout", layout.Action,
                new[] { layout.Aliases }))));
        }

        // 脚本命令的两条（mac LauncherItem.scriptActions）：脚本命令关着时不列
        if (Features.IsOn(Feature.Launcher) && SettingsService.Current.LauncherScripts)
        {
            items.Add(Item(new(ScriptNew, "新建脚本", "New Script Command 脚本命令", Glyphs.AddFilled, "launcher")));
            items.Add(Item(new(ScriptGuide, "复制脚本写法说明（给 AI）", "Copy Script Guide AI 脚本写法 提示词", Glyphs.ClipboardFilled, "launcher")));
        }

        // 刘海岛（插件，PLAN-v61，mac 内置动作 island）：打开那一张；文件暂存另列一行，直接看架子
        if (Features.IsOn(Feature.Island))
        {
            items.Add(Item(new(Island, "打开刘海岛", "Notch Dynamic Island Quick Actions", FeatureIcons.Island, "island", HotKeyActions.Island,
                new[] { "灵动岛", "快捷动作" })));
            if (SettingsService.Current.IslandShelf)
            {
                items.Add(Item(new(FileShelf, "文件暂存", "File Shelf Drop", Glyphs.Shelf, "island")));
            }
        }

        items.Add(Item(new(Home, "打开主界面", "Home Main Window Home Panel All Features 全部功能", FeatureIcons.Home, "general", HotKeyActions.Home)));
        items.Add(Item(new(Settings, "设置", "Settings Preferences", Glyphs.Settings, "general")));
        items.Add(Item(new(Shortcuts, "快捷键速查表", "Keyboard Shortcuts", Glyphs.Keyboard, "shortcut")));
        items.Add(Item(new(About, "关于 Kitty Tools", "About Kitty Tools", Glyphs.Info, "general")));
        items.Add(Item(new(Logs, "查看日志", "View Logs Log Viewer", Glyphs.FileSearch, "general")));
        items.Add(Item(new(Diagnostics, "导出诊断包", "Export Diagnostics Logs", Glyphs.Archive, "general")));
        items.Add(Item(new(Update, "检查更新", "Check for Updates", Glyphs.Update, "general"),
            // 行上没有悬停说明：原地换不了的原因写在副标题里
            subtitle: UpdateService.OfferedVersion is null ? "Kitty Tools" : AutoUpdater.Obstacle ?? "Kitty Tools",
            display: UpdateService.OfferedVersion is { } available ? UpdateTitle(available) : null));
        items.Add(Item(new(Quit, "退出 Kitty Tools", "Quit Kitty Tools", Glyphs.Shutdown, "general"), priority: 1));
        return items;
    }

    /// <summary>收藏、常用按 id 还原；关着的功能的动作还原不出来，收藏只是藏起来、不删（打开功能就回来，同 mac）。</summary>
    public static LauncherItem? Find(string target) => Items().FirstOrDefault(item => item.Target == target);

    // ---- 就地设快捷键（PLAN-v69，mac LauncherHotKeyItem .action）：没有全局动作的内置动作按编号认，编号去掉「action:」那一截

    /// <summary>
    /// 能设的那几条（mac MenuExtra + scriptActions）：归哪个功能（null = 不归哪个、一直有）、名字。此刻列不列看 Items（暂停着时没有「忽略下一次复制」）。
    /// 有全局动作的（钉图两项也是，PLAN-v65）不在这里，直接设全局快捷键。
    /// </summary>
    private static readonly Dictionary<string, (string Title, Feature? Feature)> Extras = new(StringComparer.Ordinal)
    {
        [PauseClipboard] = ("暂停记录剪贴板", Feature.Clipboard),
        [SkipNextCopy] = ("忽略下一次复制", Feature.Clipboard),
        [StopPasteQueue] = ("停止粘贴队列", Feature.Clipboard),
        [CopyTranslate] = ("复制即译", Feature.Translate),
        [FileShelf] = ("文件暂存", Feature.Island),
        [ScriptNew] = ("新建脚本", Feature.Launcher),
        [ScriptGuide] = ("复制脚本写法说明（给 AI）", Feature.Launcher),
        [Settings] = ("设置", null),
        [Shortcuts] = ("快捷键速查表", null),
        [About] = ("关于 Kitty Tools", null),
        [Logs] = ("查看日志", null),
        [Diagnostics] = ("导出诊断包", null),
        [Update] = ("检查更新", null),
        [Quit] = ("退出 Kitty Tools", null),
    };

    private const string ActionPrefix = "action:";

    /// <summary>快捷键编号里的那一段 → 动作的编号（状态屏的状态自己带前缀，别的都是 action:…）。</summary>
    public static string TargetOf(string value) => IsStatusPreset(value) ? value : ActionPrefix + value;

    /// <summary>能就地设快捷键的内置动作 → 快捷键编号里的那一段；不能设的 null。</summary>
    public static string? HotKeyValue(string target)
        => !IsKnown(target) ? null : IsStatusPreset(target) ? target : target[ActionPrefix.Length..];

    /// <summary>有这一条（功能关着、此刻没列出来的也算；删掉的状态不算）。</summary>
    public static bool IsKnown(string target) => IsStatusPreset(target) ? PresetFor(target) is not null : Extras.ContainsKey(target);

    /// <summary>它归的功能开着。</summary>
    public static bool FeatureIsOn(string target) => target switch
    {
        ScriptNew or ScriptGuide => SettingsService.Current.LauncherScripts,
        _ when IsStatusPreset(target) => Features.IsOn(Feature.StatusScreen),
        _ => Extras.GetValueOrDefault(target).Feature is not { } feature || Features.IsOn(feature),
    };

    /// <summary>给人看的名字；没有这一条给 null。</summary>
    public static string? TitleOf(string target)
        => IsStatusPreset(target) ? PresetFor(target) is { } preset ? StatusPresets.DisplayTitle(preset) : null
            : Extras.TryGetValue(target, out var extra) ? T(extra.Title)
            : null;

    private static StatusPreset? PresetFor(string target)
        => StatusScreenHost.Presets.FirstOrDefault(preset => preset.Id == target[StatusPrefix.Length..]);

    /// <summary>行里色块的家族色（mac：跟着菜单里所在那一节）。</summary>
    public static string FamilyOf(string target) => target switch
    {
        Clipboard or PauseClipboard or SkipNextCopy or PasteNext or StopPasteQueue => "clipboard",
        Snippets => "snippets",
        // 截图翻译归翻译（同快捷键页、托盘菜单，mac HotKeyAction.color）
        Translate or CopyTranslate or ScreenshotTranslate => "translate",
        Screenshot or ScreenshotLast or Ocr or ShotHistory or Shelf or PinClipboard or PinsToggle or PinsClose
            or Record or Audio => "capture",
        NoteCapture or NoteNew or NoteAll or NoteDeck or NoteFromSelection => "notes",
        ReminderNew => "reminders",
        DelayedScreenshot or ScrollScreenshot or PickColor or RecordPause => "capture",
        ScriptNew or ScriptGuide => "launcher",
        KeepAwake => "keepAwake",
        AppShortcuts => "shortcut",
        Island or FileShelf => "island",
        _ when KeepAwakeLauncher.IsKeepAwake(target) => "keepAwake",
        // 「添加…插件」那一行：那个插件的家族色（插件的键就是家族名，PLAN-v31）
        _ when target.StartsWith(PluginOffers.Prefix, StringComparison.Ordinal) => target[PluginOffers.Prefix.Length..],
        _ when IsStatusPreset(target) => "statusScreen",
        _ when target.StartsWith(WindowLayoutPrefix, StringComparison.Ordinal) => "windowLayout",
        _ when ReminderLauncher.IsReminder(target) => "reminders",
        _ => "general",
    };

    /// <summary>
    /// 行里色块的符号。对得上全局快捷动作的用和 mac 共用的功能图标（同快捷键页，mac HotKeyAction.symbol）；
    /// 其余（暂停记录、复制即译、钉图开关、设置、速查表、关于、更新、退出）是图标字体里的字，和托盘菜单里那一项同一个（mac MenuExtra.symbol）。
    /// 新加的动作这里和 FamilyOf 都要写：漏了是灰底的齿轮。
    /// </summary>
    public static string GlyphOf(string target) => target switch
    {
        Clipboard => FeatureIcons.Clipboard,
        PauseClipboard => Glyphs.PauseCircle,
        SkipNextCopy => Glyphs.Hide,
        PasteNext => Glyphs.Queue,
        StopPasteQueue => Glyphs.StopCircle,
        Snippets => FeatureIcons.Snippets,
        Translate => FeatureIcons.TranslateInput,
        CopyTranslate => Glyphs.Copy,
        Screenshot => FeatureIcons.Screenshot,
        // 自画的那套里没有计时器、暂停（mac 用系统符号 timer、pause.circle）：和截图、录屏分得开
        DelayedScreenshot => Glyphs.Timer,
        ScrollScreenshot => Glyphs.LongScreenshot,
        PickColor => Glyphs.Eyedropper,
        ScreenshotLast => FeatureIcons.ScreenshotLast,
        ScreenshotTranslate => FeatureIcons.TranslateScreenshot,
        Ocr => FeatureIcons.ScreenshotText,
        ShotHistory => FeatureIcons.ScreenshotHistory,
        Shelf => FeatureIcons.Clothesline,
        PinClipboard => FeatureIcons.Pin,
        PinsToggle => Glyphs.Pin,
        PinsClose => Glyphs.Unpin,
        Record => FeatureIcons.Record,
        RecordPause => Glyphs.PauseCircle,
        Audio => FeatureIcons.RecordAudio,
        FileShelf => Glyphs.Shelf,
        Island => FeatureIcons.Island,
        Shortcuts => Glyphs.Keyboard,
        Home => FeatureIcons.Home,
        NoteCapture => FeatureIcons.NotesCapture,
        NoteNew => FeatureIcons.NotesNew,
        NoteAll => FeatureIcons.Notes,
        NoteDeck => Glyphs.DockRight,
        NoteFromSelection => Glyphs.NoteFromSelection,
        ReminderNew => FeatureIcons.Reminders,
        ScriptNew => Glyphs.AddFilled,
        ScriptGuide => Glyphs.ClipboardFilled,
        KeepAwake => FeatureIcons.KeepAwake,
        AppShortcuts => FeatureIcons.AppShortcuts,
        _ when KeepAwakeLauncher.IsKeepAwake(target) => FeatureIcons.KeepAwake,
        _ when target.StartsWith(PluginOffers.Prefix, StringComparison.Ordinal) => target[PluginOffers.Prefix.Length..] switch
        {
            // 便签、提醒、状态屏（PLAN-v44 复查起是插件）、片段（PLAN-v48 起）
            "snippets" => FeatureIcons.Snippets,
            "notes" => FeatureIcons.Notes,
            "reminders" => FeatureIcons.Reminders,
            "statusScreen" => FeatureIcons.StatusScreen,
            "bluetoothSnooze" => FeatureIcons.BluetoothSnooze,
            "smoothScroll" => FeatureIcons.SmoothScroll,
            "appShortcuts" => FeatureIcons.AppShortcuts,
            "finderMenu" => FeatureIcons.FinderMenu,
            "windowSwitcher" => FeatureIcons.DockPreview,
            "windowLayout" => WindowLayoutGlyphs.Plugin,
            "island" => FeatureIcons.Island,
            _ => FeatureIcons.KeepAwake,
        },
        About => Glyphs.Info,
        Logs => Glyphs.FileSearch,
        Diagnostics => Glyphs.Archive,
        Update => Glyphs.Update,
        Quit => Glyphs.Shutdown,
        _ when IsStatusPreset(target) => FeatureIcons.StatusScreen,
        _ when target.StartsWith(WindowLayoutPrefix, StringComparison.Ordinal) => WindowLayoutGlyphs.For(target[WindowLayoutPrefix.Length..]),
        _ when ReminderLauncher.IsReminder(target) => FeatureIcons.Reminders,
        _ => Glyphs.Settings,
    };

    /// <summary>执行（启动器已经收起）。截图、录屏这类要拍屏幕的晚 200 ms 开始，免得拍到正在淡出的启动器。</summary>
    public static void Execute(string target)
    {
        var runtime = ShellRuntime.Instance;
        switch (target)
        {
            case Clipboard:
                OverlayHost.Show(OverlayKind.Clipboard);
                break;
            case PauseClipboard:
                runtime?.TogglePauseClipboard();
                break;
            case SkipNextCopy:
                runtime?.ToggleSkipNextCopy();
                break;
            case PasteNext:
                // 启动器收起、前台还回去之后再粘（PasteQueueHost 自己看前台是不是我们）
                PasteQueueHost.PasteNext();
                break;
            case StopPasteQueue:
                PasteQueueHost.StopByUser();
                break;
            case Snippets:
                OverlayHost.ShowSnippets(null);
                break;
            case Translate:
                TranslateHost.ShowInput();
                break;
            case CopyTranslate:
                runtime?.ToggleCopyTranslate();
                break;
            case Screenshot:
                StartLater(() => ScreenshotSession.Start(ScreenshotMode.Capture));
                break;
            case ScreenshotTranslate:
                StartLater(() => ScreenshotSession.Start(ScreenshotMode.Translate));
                break;
            case ScreenshotLast:
                StartLater(ScreenshotSession.StartLast);
                break;
            case DelayedScreenshot:
                DelayedShot.Toggle();
                break;
            case ScrollScreenshot:
                StartLater(() => ScreenshotSession.Start(ScreenshotMode.Capture, autoScroll: true));
                break;
            case PickColor:
                StartLater(() => ScreenshotSession.Start(ScreenshotMode.Capture, picksColor: true));
                break;
            case Ocr:
                StartLater(() => ScreenshotSession.Start(ScreenshotMode.Ocr));
                break;
            case ShotHistory:
                ShotHistoryWindow.ShowWindow();
                break;
            case Shelf:
                Clothesline.Toggle();
                break;
            case PinClipboard:
                _ = PinHost.PinClipboardAsync();
                break;
            case PinsToggle:
                PinHost.ToggleHidden();
                break;
            case PinsClose:
                PinHost.CloseAllByUser();
                break;
            case Record:
                StartLater(RecordingHost.Toggle);
                break;
            case Audio:
                AudioHost.Toggle();
                break;
            case RecordPause:
                RecordingHost.TogglePauseAny();
                break;
            case Home:
                HomePanel.ShowAtCursor();
                break;
            case FileShelf:
                StartLater(NoticeHost.ToggleBoard);
                break;
            case Island:
                // 先收起启动器、把前台还回去，再叫出那一张（它要拿键盘）
                StartLater(NoticeHost.ToggleBoard);
                break;
            case NoteCapture:
                NoteCaptureWindow.Toggle();
                break;
            case NoteNew:
                NotesHost.NewNote();
                break;
            case NoteDeck:
                // 先收起启动器、把前台还回去，再叫出那一列（它要拿键盘）
                StartLater(KittyTools.NoteDeck.Summon);
                break;
            case NoteAll:
                NotesWindow.ShowWindow();
                break;
            case NoteFromSelection:
                // 先收起启动器、把前台还给原来的程序，再取它选中的字
                StartLater(NotesHost.NoteFromSelection);
                break;
            case KeepAwake:
                KeepAwakeHost.Toggle();
                break;
            case AppShortcuts:
                // 先收起启动器、把前台还回去，再读那个程序的菜单
                StartLater(AppShortcutsHost.Toggle);
                break;
            case ReminderNew:
                runtime?.NewReminder();
                break;
            case ScriptNew:
                runtime?.NewScript();
                break;
            case ScriptGuide:
                Paster.WriteText(ScriptTemplates.AIGuide);
                NoticeHost.Show(T("已复制脚本写法说明"), T("贴给你常用的 AI、写上想做什么；它给的脚本到 设置 › 启动器 › 脚本命令「从剪贴板新建」"), NoticeTone.Success,
                    new NoticeAction(T("打开设置"), () => ShellRuntime.Instance?.ShowSettingsItem("launcher.scriptsAI"), Opens: true));
                break;
            case Settings:
                // 同 Ctrl+,：设置 › 启动器，停在「空搜索框里列出常用」（PLAN-v41，mac 内置「设置」，MAC-DIFF 那条去掉）
                runtime?.ShowSettingsItem("launcher.frequent");
                break;
            case Shortcuts:
                runtime?.ShowShortcutsSheet();
                break;
            case About:
                runtime?.ShowSettings(welcome: false, "about");
                break;
            case Logs:
                LogWindow.ShowWindow();
                break;
            case Diagnostics:
                _ = KittyTools.Diagnostics.ExportAsync();
                break;
            case Update:
                if (UpdateService.OfferedVersion is not null)
                {
                    RunUpdate();
                }
                else
                {
                    _ = UpdateService.CheckAsync(userInitiated: true);
                }

                break;
            case Quit:
                runtime?.Exit(installUpdate: true);
                break;
            default:
                if (IsStatusPreset(target))
                {
                    // 启动器先收起、键盘还回去，再盖上来。
                    StartLater(() => StatusScreenHost.Enter(target[StatusPrefix.Length..]));
                }
                else if (target.StartsWith(WindowLayoutPrefix, StringComparison.Ordinal))
                {
                    // 先收起启动器、把前台还给原来那扇窗口，再摆它
                    StartLater(() => WindowLayoutHost.Perform(target[WindowLayoutPrefix.Length..]));
                }

                break;
        }
    }

    /// <summary>
    /// 启动器先收起再开截图 / 录屏：同一拍里开的话，冻结帧和录制的第一帧会拍到启动器自己
    /// （以前这三项一直是「第 5 批接上」的占位，PLAN-v8 顺手接上）。
    /// </summary>
    private static async void StartLater(Action start)
    {
        await Task.Delay(200);
        start();
    }

    /// <summary>
    /// 每条动作的标题和搜索名（PLAN-v49 L3）：每打一个字这张五十来行的表都要按此刻的状态重列一遍，而折叠、转拼音、查英文都不便宜，
    /// 所以一条只算一次、之后共用（列表别就地改，要加就另拷一份）。界面语言要重新打开才换，不用跟着作废。
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string Title, List<string> Names, List<string> Initials)> Terms =
        new(StringComparer.Ordinal);

    /// <summary>有新版本时那一行和底栏那一枚写什么：「更新到 x」；这份程序原地换不了（装在写不进去的地方，mac Updater.obstacle）时「到发布页下载 x」。</summary>
    public static string UpdateTitle(string version)
        => AutoUpdater.Obstacle is null ? T("更新到 {0}", version) : T("到发布页下载 {0}", version);

    /// <summary>点了它：换不了的直接开发布页。后台正下着也照点（不看 IsBusy）：StartAsync 自己认，把进度亮出来、下好就装。</summary>
    public static void RunUpdate()
    {
        if (AutoUpdater.Obstacle is null)
        {
            _ = AutoUpdater.StartAsync();
        }
        else
        {
            UpdateService.OpenAvailable();
        }
    }

    /// <summary>
    /// 搜索中英都认（PLAN-v37 C，mac LauncherItem.action + searchTerms）：标题按界面语言（display 给了就用它，「更新到 x」），
    /// 中文原文和全拼、表里的英文、英文别名、中文别名（连全拼）都进搜索名。状态屏的状态是用户写的标题：不翻（user = true）。
    /// </summary>
    private static LauncherItem Item(
        Definition definition, string subtitle = "Kitty Tools", int priority = 0, string? display = null, bool user = false)
    {
        // 同一条动作的字不变就不重算：键是 id + 标题（录屏 / 停止录屏、用户改了名的状态各算各的）
        var (title, names, initials) = Terms.GetOrAdd(definition.Target + "\n" + definition.Title, _ =>
        {
            var aliases = new[] { definition.English }.Concat(definition.Aliases ?? System.Array.Empty<string>());
            if (!user)
            {
                return LauncherMatch.Localized(definition.Title, aliases, definition.Id);
            }

            var own = LauncherMatch.SearchTerms(definition.Title, null, null, aliases);
            return (definition.Title, own.Names, own.Initials);
        });
        return new LauncherItem
        {
            Kind = LauncherKind.Action,
            Target = definition.Target,
            Title = display ?? title,
            Subtitle = subtitle,
            Names = display is null ? names : names.Prepend(LauncherMatch.Fold(display)).Distinct().ToList(),
            Initials = initials,
            Priority = priority,
            HotKeyAction = definition.HotKey,
        };
    }
}
