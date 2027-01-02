// 设置同步的对照表（PLAN-v21 §1、第 1 批）：哪些设置跟着同步、记录编号是什么、Windows 的值和记录里的值怎么互换。
// - Shared（A、B 组）：和 mac 互认，编号 "pref:<mac 偏好键>"，值是 mac 那边的写法（mac Prefs.defaults 里那个键的类型和取值）；
//   走 settings 一类（等文件夹里有了 Mac 的那份才写，PLAN-v21 D3），在那之前也在 windows-settings 里走。
// - Windows 独有（C 组）：编号 "pref:<Windows 设置名>"、全局快捷键 "hotkey:<动作>"、截图工具栏的键 "shotkey:<键>"，只走 windows-settings。
// - 不在表里的（D 组 mac 独有、E 组留在本机）不同步；mac 的那几项在 settings 一类里原样透传（SettingsSync）。
// 收的时候先过 mac 收设置的那道检查（SettingsArchive.Kind.plist：整数 0…100 万、文字 4096 字、一组文字 1000 条每条 512 字），
// 再过 Windows 自己的取值（选项只认认得的那几个）；落不下的不落、进透传。发的时候也核一遍：对面落不下的不发（同 mac）。
// Field 是 App 那边绑定用的名字（AppSettings 的属性名；功能开关 "feature.<名>"；快捷键 "hotkey.<动作>"、"shotkey.<键>"），
// App/Storage/SettingsSyncFields.cs 一项一项接上读写。
namespace KittyTools.Core.Sync;

public sealed class SettingKey
{
    private readonly Func<SettingValue, SettingValue?> _outgoing;
    private readonly Func<SettingValue, SettingValue?> _incoming;

    internal SettingKey(string id, string field, SettingType type, bool shared,
        Func<SettingValue, SettingValue?> outgoing, Func<SettingValue, SettingValue?> incoming)
    {
        Id = id;
        Field = field;
        Type = type;
        Shared = shared;
        _outgoing = outgoing;
        _incoming = incoming;
    }

    /// <summary>同步记录的编号。</summary>
    public string Id { get; }

    /// <summary>App 那边的名字。</summary>
    public string Field { get; }

    /// <summary>Windows 这边的值的类型（App 读出来、写进去的就是这种）。</summary>
    public SettingType Type { get; }

    /// <summary>和 mac 互认（A、B 组）。</summary>
    public bool Shared { get; }

    /// <summary>本机的值 → 记录里的那一段；对面落不下的（超出 mac 的范围）给 null，不发。</summary>
    public string? Outgoing(SettingValue local)
        => local.Type == Type && _outgoing(local) is { } wire && SettingsSyncMap.FitsMac(wire) &&
           // mac 偏好里的文字（.string）只收 4096 字
           !(Shared && wire.Type == SettingType.Text && wire.Text.Length > SettingsSyncMap.MaxString)
            ? wire.Encode()
            : null;

    /// <summary>记录里的那一段 → 本机的值；解不开、不是这一版认得的写法、落不下的给 null（进透传）。</summary>
    public SettingValue? Incoming(string text)
        => SettingValue.Decode(text) is { } wire && SettingsSyncMap.FitsMac(wire) && _incoming(wire) is { } local &&
           local.Type == Type
            ? local
            : null;
}

public static class SettingsSyncMap
{
    public const string PrefPrefix = "pref:";
    public const string HotKeyPrefix = "hotkey:";
    public const string ShotKeyPrefix = "shotkey:";

    /// <summary>mac 收设置时的范围（SettingsArchive.Kind.plist）。</summary>
    public const long MaxInt = 1_000_000;
    public const int MaxString = 4096;
    public const int MaxText = 65_536;
    public const int MaxListCount = 1000;
    public const int MaxListItem = 512;

    private static readonly string[] Positions = { "top", "mouse", "last" };

    /// <summary>A、B 组：和 mac 互认。</summary>
    public static IReadOnlyList<SettingKey> Shared { get; } = BuildShared();

    /// <summary>C 组的设置（快捷键另算，见 HotKey / ShotKey）。</summary>
    public static IReadOnlyList<SettingKey> WindowsOnly { get; } = BuildWindowsOnly();

    private static readonly Dictionary<string, SettingKey> SharedById = Shared.ToDictionary(key => key.Id, StringComparer.Ordinal);
    private static readonly Dictionary<string, SettingKey> WindowsById = WindowsOnly.ToDictionary(key => key.Id, StringComparer.Ordinal);

    public static SettingKey? FindShared(string id) => SharedById.GetValueOrDefault(id);

    public static SettingKey? FindWindows(string id) => WindowsById.GetValueOrDefault(id);

    /// <summary>mac 收设置的那道检查（SettingsArchive.Kind.plist；.text 那种放宽到 64 KB 的这里统一按 64 KB 算，
    /// 4096 字那道在各个键自己的 Windows 取值里）。</summary>
    public static bool FitsMac(SettingValue value) => value.Type switch
    {
        SettingType.Int => value.Number is >= 0 and <= MaxInt,
        SettingType.Double => double.IsFinite(value.Real),
        SettingType.Text => value.Text.Length <= MaxText,
        SettingType.Texts => value.Texts.Count <= MaxListCount && value.Texts.All(item => item.Length <= MaxListItem),
        SettingType.Map => value.Map.Count <= MaxListCount && value.Map.All(pair => pair.Key.Length <= MaxListItem && pair.Value.Length <= MaxString),
        _ => true,
    };

    /// <summary>全局快捷键的那一条（windows-settings）：值是「Alt+C」这种写法（HotKeyRules.Format），清除了的是空字符串。
    /// 收的时候能不能当全局热键用由 App 判断（HotKeyRules），这里只管形状。</summary>
    public static SettingKey HotKey(string action)
        => new(HotKeyPrefix + action, "hotkey." + action, SettingType.Text, false, Same, ShortText);

    /// <summary>截图工具栏的一个键（windows-settings）：同上，ShotKeys 的写法。</summary>
    public static SettingKey ShotKey(string key)
        => new(ShotKeyPrefix + key, "shotkey." + key, SettingType.Text, false, Same, ShortText);

    private static List<SettingKey> BuildShared()
    {
        var keys = new List<SettingKey>();

        void Flag(string mac, string field) => keys.Add(new(PrefPrefix + mac, field, SettingType.Bool, true, Same, Same));

        void Number(string mac, string field) => keys.Add(new(PrefPrefix + mac, field, SettingType.Int, true, Same, Same));

        void Choice(string mac, string field, params string[] values)
            => keys.Add(new(PrefPrefix + mac, field, SettingType.Text, true, Same, value => values.Contains(value.Text) ? value : null));

        // 外观
        Choice("appearance", "Theme", "system", "light", "dark");
        // 强调色：同一套调色板（AccentPalette = mac AccentChoice）；Windows 旧的默认值 brand 就是品牌粉
        keys.Add(new(PrefPrefix + "accent", "Accent", SettingType.Text, true,
            value => value.Text == "brand" ? SettingValue.Of("pink") : value,
            value => value.Text is "system" or "blue" or "purple" or "pink" or "red" or "orange" or "yellow" or "green" or "graphite"
                ? value
                : null));
        Flag("updateAutoCheck", "AutoCheckUpdates");
        // 抢先体验（PLAN-v35 D5，mac e772f475 注册了默认值、跟着同步走）
        Flag("updateEarlyAccess", "UpdateEarlyAccess");
        Flag("panelSqueezeEntrance", "PanelSqueezeEntrance");
        // 触控板触感（PLAN-v63 §8）；mac 删掉了的 islandHaptics 照旧透传
        Flag("haptics", "Haptics");
        // 提示（PLAN-v29 G1，mac 0.10.5 a200851e：设置 › 通用「提示」，键照旧是 island… 那三个）
        Choice("islandNoticeLength", "NoticeLength", NoticeRules.Lengths);
        Flag("islandHidesInFullScreen", "NoticeHidesInFullScreen");
        Flag("islandHidesFromCapture", "NoticeHidesFromCapture");
        // 顶部胶囊上的正在播放和它的颜色（PLAN-v34，mac 刘海岛的「正在播放」，键照 mac）
        Flag("islandNowPlaying", "CapsuleNowPlaying");
        Choice("islandMediaColor", "CapsuleMediaColor", MediaRules.Colors);
        // 歌词（PLAN-v67，键照 mac）；「显示在」（islandDisplay）、跳动条听不听（islandLiveBars）两边都只在这台电脑
        Choice("islandLyrics", "IslandLyrics", IslandLyrics.Places);
        // 停在胶囊上自动展开、停多久（PLAN-v45 复查 C §7.5，mac 刘海岛的「停在刘海上自动展开」，键照 mac；读进来的夹进 0.1–3 秒，同 mac）
        Flag("islandHoverExpands", "IslandHoverExpands");
        // 左键点托盘图标做什么、图标单色还是彩色（PLAN-v54，mac 设置 › 通用 › 菜单栏；「在菜单栏显示图标」mac 留在本机、Windows 没有）
        Flag("homeOnLeftClick", "HomeOnLeftClick");
        Choice("statusItemStyle", "StatusItemStyle", "template", "color");
        keys.Add(new(PrefPrefix + "islandHoverDelay", "IslandHoverDelay", SettingType.Double, true, Same,
            value => double.IsFinite(value.Real) ? SettingValue.Of(Math.Clamp(value.Real, 0.1, 3)) : null));
        // 文件暂存（PLAN-v57 R322，键照 mac）；架子上有什么（islandShelfItems）只在这台电脑
        Flag("islandShelf", "IslandShelf");
        // 刘海岛（插件，PLAN-v61）：键照 mac；快捷动作的名字两边有两个不一样（识字、录屏），一行一行换
        Flag("islandNotchClicks", "IslandNotchClicks");
        Flag("islandShowsHistory", "IslandShowsHistory");
        foreach (var (mac, field) in new[] { ("islandActionOrder", "IslandActionOrder"), ("islandActionsOff", "IslandActionsOff") })
        {
            keys.Add(new(PrefPrefix + mac, field, SettingType.Text, true,
                value => SettingValue.Of(IslandRules.ToMac(value.Text)), value => SettingValue.Of(IslandRules.FromMac(value.Text))));
        }

        // 剪贴板
        Number("clipboardHistoryRetentionDays", "ClipboardRetentionDays");
        Number("clipboardImageCacheMaxMb", "ClipboardImageBudgetMB");
        Flag("clipboardBlockSensitive", "ClipboardBlockSensitive");
        Flag("clipboardPastePlainByDefault", "ClipboardPastePlain");
        Flag("clipboardImageOcr", "ClipboardImageOcr");
        Flag("clipboardClearOnExit", "ClipboardClearOnQuit");
        Flag("clipboardClearOnLock", "ClipboardClearOnLock");
        Flag("clipboardShowPreview", "ClipboardShowLens");
        Flag("clipboardImageRows", "ClipboardImageRows");
        Flag("clipboardSnippetExpand", "ClipboardSnippetExpand");
        Flag("clipboardLinkPreview", "LinkPreviews");
        Flag("clipboardPasteOnClick", "ClipboardPasteOnClick");
        Choice("clipboardPanelPosition", "ClipboardPanelPosition", Positions);
        // PLAN-v39（mac issue #88，注册了默认值、跟着同步）
        Choice("clipboardStyle", "ClipboardStyle", "list", "cards");
        // PLAN-v48（mac 0.12.0 3c77e725，注册了默认值 false、跟着同步）
        Flag("clipboardListTabs", "ClipboardListTabs");

        // 启动器
        Choice("launcherPanelPosition", "LauncherPanelPosition", Positions);
        Flag("launcherShowsFrequent", "LauncherShowsFrequent");
        Flag("launcherPathHidden", "LauncherPathHidden"); // PLAN-v69
        Flag("launcherFallbackAlways", "LauncherFallbackAlways");
        Flag("launcherRomanInput", "LauncherRomanInput");
        Flag("launcherScripts", "LauncherScripts");

        // 翻译
        Language("translateNativeLang", "TranslateFirstLanguage", keys);
        Language("translateForeignLang", "TranslateSecondLanguage", keys);
        // 浮窗顶上选的源 / 目标语言：mac 没注册默认值，存过才有；不认识的代码两边都当「自动」，照文字收
        keys.Add(new(PrefPrefix + "translateSourceLang", "TranslateSource", SettingType.Text, true, Same, ShortText));
        keys.Add(new(PrefPrefix + "translateTargetLang", "TranslateTarget", SettingType.Text, true, Same, ShortText));
        // 截图翻译盖回原图先用哪家（PLAN-v64，mac 0.12.1）：服务的 id，没设 = 按列表顺序；对面没有这个 id 就当没选过
        keys.Add(new(PrefPrefix + "translateOverlayService", "TranslateOverlayService", SettingType.Text, true, Same, ShortText));
        Flag("translateDeleteNewline", "TranslateJoinLines");
        Flag("autoCopy", "TranslateAutoCopy");
        Flag("translateCopyRecognized", "TranslateCopyRecognized");
        Flag("translateScreenshotOverlay", "TranslateScreenshotOverlay");
        Flag("translateHistoryEnabled", "TranslateHistoryEnabled");
        Number("translateHistoryLimit", "TranslateHistoryLimit");
        // 翻译浮窗：旧版存 pointer（REVIEW R83），发出去之前换成 mac 的 mouse
        keys.Add(new(PrefPrefix + "translatePanelPosition", "TranslateWindowPosition", SettingType.Text, true,
            value => SettingValue.Of(PanelPositions.Normalize(value.Text)), value => Positions.Contains(value.Text) ? value : null));
        Flag("translateClipboardMonitor", "CopyTranslate");
        Flag("translateCopyTwice", "TranslateCopyTwice");
        Flag("translateWordMode", "TranslateWordLookup");
        Flag("translateWordRecording", "TranslateWordRecording");
        Choice("translateWordAccent", "TranslateWordAccent", "us", "uk");
        keys.Add(new(PrefPrefix + "translateFontScale", "TranslateFontScale", SettingType.Double, true, Same,
            value => value.Real is >= 0.5 and <= 3 ? SettingValue.Of(value.Real) : null));
        // PLAN-v26 T4（mac 0.10.1）：读进来的夹到最近一档
        keys.Add(new(PrefPrefix + "translateSpeechSpeed", "TranslateSpeechSpeed", SettingType.Double, true, Same,
            value => double.IsFinite(value.Real) ? SettingValue.Of(SpeechSpeed.Nearest(value.Real)) : null));
        // 折起来的服务卡：mac 是换行隔开的一段文字，Windows 是一组服务 id
        keys.Add(new(PrefPrefix + "translateCollapsedServices", "TranslateCollapsedServices", SettingType.Texts, true,
            value => value.Texts.Any(id => id.Contains('\n')) ? null : SettingValue.Of(string.Join('\n', value.Texts)),
            value => value.Text.Length <= MaxString
                ? SettingValue.Of(value.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                : null));
        Flag("ocrJoinLines", "OcrJoinLines");

        // 截图
        Flag("screenshotShutterSound", "ScreenshotShutterSound");
        // 截完放哪：Windows 的「卡片」就是 mac 的「角落的缩略图」；晾衣绳两边同名（PLAN-v35 D4 起 Windows 也有）
        keys.Add(new(PrefPrefix + "screenshotPlacement", "ShotPlacement", SettingType.Text, true,
            value => value.Text switch { "card" => SettingValue.Of("corner"), "none" or "clothesline" => value, _ => null },
            value => value.Text switch { "corner" => SettingValue.Of("card"), "none" or "clothesline" => value, _ => null }));
        Choice("screenshotToolbarAlign", "ScreenshotToolbarAlign", "right", "center");
        Choice("screenshotCopyAs", "ScreenshotCopyAs", "image", "file");
        Choice("scrollCaptureSpeed", "ScrollCaptureSpeed", "slow", "normal", "fast");
        Flag("screenshotKeepsColors", "ScreenshotKeepsColors");
        Flag("captureFreezesPointerScreen", "CaptureFreezesPointerScreen"); // 2026-12-20，两边同名同义
        // PLAN-v26 S1–S3（mac 0.10.x）；截图圆角两边默认不一样（D5），不同步
        Flag("screenshotShowsHint", "ScreenshotShowsHint");
        Flag("screenshotFindsWebElements", "ScreenshotFindsWebElements");
        Flag("pinSelectsText", "PinSelectsText");
        Flag("pinHidesFrame", "PinHidesFrame"); // PLAN-v65（mac 27cc67f3）：钉图不带边框和阴影
        Choice("screenshotLoupe", "ScreenshotLoupe", "full", "loupe", "off");
        Flag("screenshotWindowShadow", "ScreenshotWindowShadow");
        keys.Add(new(PrefPrefix + "screenshotDelay", "ScreenshotDelay", SettingType.Int, true, Same,
            value => value.Number is 5 or 10 ? value : null));
        Flag("screenshotFindsElements", "ScreenshotFindsElements");
        Flag("shotHistory", "ShotHistory");
        Number("shotHistoryDays", "ShotHistoryDays");
        Number("shotHistoryMegabytes", "ShotHistoryMegabytes");
        // PLAN-v51（mac 0.12.0 dbb19d76）：只有「链接拷贝成」同步；传到哪、两套配置、截完自动上传留在本机（mac 没注册默认值）
        Choice("shotUploadFormat", "ShotUploadFormat", "url", "markdown", "html");
        // PLAN-v29 S5（mac 0.10.5 10921d2b）：存成 JPG、高缩放的屏按 100% 大小存
        Flag("screenshotSavesJPEG", "ScreenshotSavesJpeg");
        Flag("screenshotSavesOneX", "ScreenshotSavesOneX");
        // PLAN-v65（mac ba14e287）：截图文件名的规则；词两种语言都认（ShotFileName），语言不一样的电脑照样能用
        keys.Add(new(PrefPrefix + "screenshotFileName", "ScreenshotFileName", SettingType.Text, true, Same, ShortText));
        // PLAN-v50（mac 0.12.0）：在图上选字、晾衣绳从哪里叫出来、停多久（mac 0.11.0 存过 middle：认不得的原样透传，两边都按左半边用）
        Flag("screenshotPicksText", "ScreenshotPicksText");
        Choice("clotheslineReveal", "ClotheslineReveal", ClotheslineLayout.Reveals);
        keys.Add(new(PrefPrefix + "clotheslineRevealDelay", "ClotheslineRevealDelay", SettingType.Double, true, Same,
            value => value.Real is >= 0.1 and <= 3 ? SettingValue.Of(value.Real) : null));

        // 录制（要不要录麦克风、录音的来源、显示按键、叠加摄像头跟着这台电脑的授权走，留在本机，同 mac localKeys）
        Number("screenRecordFrameRate", "RecordFps");
        Number("screenRecordCountdown", "RecordCountdown");
        Flag("screenRecordShowsCursor", "RecordCursor");
        Choice("screenRecordSharpness", "RecordSharpness", "original", "standard");
        Flag("screenRecordKeysShortcutsOnly", "RecordKeysShortcutsOnly");
        Flag("screenRecordSystemAudio", "RecordSystemSound");
        // PLAN-v43 R224（mac 0.11.0 834b2e99，issue #73）：录制条上的「GIF」开关，mac 注册了默认值、跟着同步
        Flag("screenRecordGIF", "RecordGif");
        // PLAN-v76（mac 40e82989）：转成 GIF 做多大，设置和右键共用
        Choice("screenRecordGIFSize", "RecordGifSize", "small", "medium", "large");
        // PLAN-v52（mac 0.12.0 128effc9）：摄像头小窗的大小（开不开是 screenRecordCamera，留在本机）
        Choice("screenRecordCameraSize", "RecordCameraSize", "small", "medium", "large");
        Flag("screenRecordShowsClicks", "RecordClicks");
        Flag("audioRecordStartsImmediately", "RecordInstantStart");

        // 状态屏、提醒
        Flag("statusScreenExitHint", "StatusScreenExitHint");
        Flag("statusScreenHotKeyEntersFirst", "StatusScreenHotKeyEntersFirst");
        Flag("statusScreenAnimations", "StatusScreenAnimations");
        Number("remindersSnoozeMinutes", "RemindersSnoozeMinutes");
        // 开会、通话时那一档（PLAN-v45 块 7 复查，mac 6e454d02 N6）：两边意思一样——mac 开会时用的就是 remindersDuringFocus 这一档、
        // remindersDuringCalls 管开会算不算；Windows 没有专注模式，这一档只在开会时用。Windows 的设置页选「照常」只关 remindersDuringCalls、
        // 不改 remindersDuringFocus（Core ReminderCalls.Choose），mac 那边专注模式的档不会被它改成照常。mac 的 follow 是滤镜才有的值、不进偏好
        Choice("remindersDuringFocus", "RemindersDuringFocus", ReminderCalls.Styles);
        Flag("remindersDuringCalls", "RemindersDuringCalls");
        // R107：「自动下载动画表情」Windows 也有了，从 D 组（mac 独有、透传）挪过来（mac 注册了默认值、跟着同步）
        Flag("emojiPackDownloads", "EmojiPackDownloads");
        // App 快捷键（插件，PLAN-v32）：按不按住、按多久和 mac 互认；按哪个键两边的键不一样，归 C 组
        Flag("appShortcutsHold", "AppShortcutsHold");
        keys.Add(new(PrefPrefix + "appShortcutsDelay", "AppShortcutsDelay", SettingType.Int, true, Same,
            value => value.Number is 600 or 1000 or 2000 ? value : null));

        // 便签（放在哪块屏幕留在本机）
        Number("notesFontSize", "NotesFontSize");
        Flag("notesMarkdown", "NotesMarkdown");
        Choice("notesLineSpacing", "NotesLineSpacing", "compact", "standard", "relaxed");
        Flag("notesDeckEnabled", "NotesDeckEnabled");
        Choice("notesDeckEdge", "NotesDeckEdge", "left", "right");
        Choice("notesDeckStyle", "NotesDeckStyle", "tabs", "chips");
        Choice("notesDeckSize", "NotesDeckSize", "small", "standard", "large");
        Number("notesDeckSense", "NotesDeckSense");
        Flag("notesDeckAlwaysFanned", "NotesDeckAlwaysFanned");
        Flag("notesDeckHidesPill", "NotesDeckHidesPill");
        Flag("notesDeckPreview", "NotesDeckPreview");
        Flag("notesDeckOpensOnHover", "NotesDeckOpensOnHover");
        Flag("notesDeckOverFullScreen", "NotesDeckOverFullScreen");
        Choice("notesDeckNoteSize", "NotesDeckNoteSize", "small", "medium", "large", "extraLarge");
        // 平滑滚动、睡眠关蓝牙（插件，PLAN-v31，同 mac：程度、距离、两个开关同步；反向、屏幕边上的滚轮、添没添加留在本机，mac localKeys）
        keys.Add(new(PrefPrefix + "smoothScrollStrength", "SmoothScrollStrength", SettingType.Int, true, Same, value => value.Number <= 100 ? value : null));
        keys.Add(new(PrefPrefix + "smoothScrollSpeed", "SmoothScrollSpeed", SettingType.Int, true, Same,
            value => value.Number is >= ScrollSettings.MinSpeed and <= ScrollSettings.MaxSpeed ? value : null));
        // PLAN-v56（mac 0.12.0）：加速、左右、两个修饰键（mac 的 ⌥ / ⌃ 在 Windows 上是 Alt / Win）；保持唤醒的「自动停」（时段、名单照旧不同步）
        Flag("smoothScrollAccelerates", "SmoothScrollAccelerates");
        Flag("smoothScrollHorizontal", "SmoothScrollHorizontal");
        Choice("smoothScrollOptionAction", "SmoothScrollOptionAction", "raw", "fast", "slow");
        Choice("smoothScrollControlAction", "SmoothScrollControlAction", "raw", "fast", "slow");
        // PLAN-v74（mac 0.12.1）：滚动模式、按住 Ctrl（mac 的 ⌘）平滑缩放
        Choice("smoothScrollMode", "SmoothScrollMode", "classic", "soft");
        Flag("smoothScrollCommandZooms", "SmoothScrollCommandZooms");
        Flag("keepAwakeStopOnLock", "KeepAwakeStopOnLock");
        Flag("keepAwakeStopOnLowBattery", "KeepAwakeStopOnLowBattery");
        Number("keepAwakeBatteryThreshold", "KeepAwakeBatteryThreshold");
        Flag("bluetoothSnoozeLidOnly", "BluetoothSnoozeLidOnly");
        Flag("bluetoothSnoozeReopen", "BluetoothSnoozeReopen");
        // 窗口切换器（插件，PLAN-v55）：mac 归「程序坞预览」的 dockPreviewSwitcher*，看样子的十样两边意思一样、存的字也一样；
        // 不列的程序（exe 名）和「换掉系统的 Alt+Tab」归 C 组；两个插件（切换器、窗口布局）添没添加留在本机，同 mac Feature.syncsAddition = false
        Choice("dockPreviewSwitcherLook", "SwitcherLook", SwitcherOptions.Keys<SwitcherLook>());
        Choice("dockPreviewSwitcherSize", "SwitcherSize", SwitcherOptions.Keys<SwitcherSize>());
        Flag("dockPreviewSwitcherMerges", "SwitcherMerges");
        Flag("dockPreviewSwitcherPreview", "SwitcherPreview");
        Choice("dockPreviewSwitcherRelease", "SwitcherRelease", SwitcherOptions.Keys<SwitcherRelease>());
        Choice("dockPreviewSwitcherScreen", "SwitcherScreen", SwitcherOptions.Keys<SwitcherScreen>());
        Choice("dockPreviewSwitcherTucked", "SwitcherTucked", SwitcherOptions.Keys<SwitcherTucked>());
        Choice("dockPreviewSwitcherOrder", "SwitcherOrder", SwitcherOptions.Keys<SwitcherOrder>());
        Flag("dockPreviewSwitcherSpaces", "SwitcherSpaces");
        Flag("dockPreviewSwitcherScreens", "SwitcherScreens");
        // 资源管理器右键（插件，PLAN-v33，mac 访达右键）：每一项开不开、跳过的名单、解压后移到回收站和 mac 同步（意思一样）；
        // 添没添加留在本机（mac Feature.syncsAddition = false），「其他格式和选项…」上次选的是这台电脑的界面状态
        foreach (var item in Enum.GetValues<ExplorerItem>().Where(ExplorerMenuRules.InMac))
        {
            Flag(ExplorerMenuRules.MacKey(item), "FinderMenu" + ExplorerMenuRules.Key(item));
            // PLAN-v45：放不放第一层（mac finderMenuTop<名字>，注册了默认值）
            Flag(ExplorerMenuRules.TopKey(item), "FinderMenuTop" + ExplorerMenuRules.Key(item));
        }

        Flag("finderMenuIcons", "FinderMenuIcons");

        keys.Add(new(PrefPrefix + "finderCompressSkip", "FinderCompressSkip", SettingType.Text, true, Same, ShortText));
        Flag("finderTrashAfterExtract", "FinderTrashAfterExtract");

        // 功能开关：mac 的键 → Windows Features 里的键（录制 mac 叫 record）。截图在 Windows 上不能关、没有这个开关，和启动台、
        // 程序坞预览透传；访达右键（Windows 是资源管理器右键，PLAN-v33）添没添加两边都留在本机，也透传；保持唤醒 mac 0.9.0 拿掉了，归 C 组
        foreach (var (mac, windows) in new[]
                 {
                     ("clipboard", "clipboard"), ("launcher", "launcher"), ("translate", "translate"), ("record", "recording"),
                     ("notes", "notes"), ("reminders", "reminders"), ("statusScreen", "statusScreen"),
                     // 片段（PLAN-v29 C1，mac 0.10.6 Feature.snippets）
                     ("snippets", "snippets"),
                     // 刘海岛（PLAN-v61）
                     ("island", "island"),
                 })
        {
            keys.Add(new(PrefPrefix + "feature." + mac, "feature." + windows, SettingType.Bool, true, Same, Same));
        }

        return keys;
    }

    private static List<SettingKey> BuildWindowsOnly()
    {
        var keys = new List<SettingKey>();

        void Flag(string field) => keys.Add(new(PrefPrefix + field, field, SettingType.Bool, false, Same, Same));

        void List(string field) => keys.Add(new(PrefPrefix + field, field, SettingType.Texts, false, Same, Same));

        void Table(string field) => keys.Add(new(PrefPrefix + field, field, SettingType.Map, false, Same, Same));

        List("ClipboardExcludedApps");
        List("HotKeyBlockedApps");
        Flag("HotKeyBlockFullscreen");
        Table("LauncherCommandAliases");
        List("LauncherCommandsOff");
        Table("LauncherCommandHotKeys");
        Table("LauncherAppAliases");
        Flag("LauncherRecentPrograms");
        List("LauncherBookmarkBrowsers");
        List("LauncherHistoryBrowsers");
        Flag("ScreenshotCursor");
        Flag("CaptureHideDesktopIcons");
        Flag("UpdateInstallOnQuit");
        // NoticePosition（提示显示在底部还是顶部）2026-12-30 删了，一律顶部：旧版本发来的 pref:NoticePosition 当不认识的键原样透传
        // 顶部胶囊挂不挂录制计时、提醒倒数（PLAN-v34）：mac 刘海岛上一直挂、没有这两个开关，只在 Windows 之间
        Flag("CapsuleRecording");
        Flag("CapsuleReminder");
        // 刘海 / 胶囊、空闲时也显示（PLAN-v61）：mac 的「空闲时也显示」只管没有刘海的主显示器、默认关，意思不同，不互认
        keys.Add(new(PrefPrefix + "IslandShape", "IslandShape", SettingType.Text, false, Same,
            value => IslandRules.Shapes.Contains(value.Text) ? value : null));
        Flag("IslandAlwaysShown");
        // 保持唤醒：开关和「屏幕也不熄」同步，定时每台的作息不一样、不同步（PLAN-v20 D3）
        Flag("KeepAwakeDisplay");
        keys.Add(new(PrefPrefix + "feature.keepAwake", "feature.keepAwake", SettingType.Bool, false, Same, Same));
        // 主界面（PLAN-v29 M1 M2，mac homeOrder 那四个，存法同 mac：一行一个编号）：格子的编号两边不一样（mac 有启动台、刘海岛那些格子，
        // 录屏叫 screenRecord），只在 Windows 之间同步；编号照 C 组的规矩用 Windows 的设置名，不和 mac 透传过来的 pref:homeOrder 撞。
        // HomeIconStyle（单色图标）同 mac d59f21eb 删了：旧版本发来的 pref:HomeIconStyle 当不认识的键原样透传
        keys.Add(new(PrefPrefix + "HomeOrder", "HomeOrder", SettingType.Text, false, Same, Same));
        keys.Add(new(PrefPrefix + "HomeHidden", "HomeHidden", SettingType.Text, false, Same, Same));
        Flag("HomeGrouped");
        keys.Add(new(PrefPrefix + "HomeCommands", "HomeCommands", SettingType.Text, false, Same, Same));
        // 在这些应用里不展开片段（PLAN-v30 §1，mac clipboardSnippetExcluded）：exe 名，同「不记录」那张只在 Windows 之间（mac 存 bundle id）
        List("ClipboardSnippetExcluded");
        // 平滑滚动的停用名单（PLAN-v31）：存 exe 名，mac 存 bundle id，只在 Windows 之间同步
        List("SmoothScrollExcludedApps");
        // App 快捷键（插件，PLAN-v32）：按哪个键（Ctrl / Alt / Shift / Win，mac 是 ⌘ ⌥ ⌃ ⇧，对不上）和添加没添加，只在 Windows 之间
        keys.Add(new(PrefPrefix + "AppShortcutsHoldKey", "AppShortcutsHoldKey", SettingType.Text, false, Same,
            value => value.Text is "control" or "alt" or "shift" or "win" ? value : null));
        keys.Add(new(PrefPrefix + "feature.appShortcuts", "feature.appShortcuts", SettingType.Bool, false, Same, Same));
        // 窗口切换器（插件，PLAN-v55）：不列的程序存 exe 名（mac 存 bundle id）；换掉系统的 Alt+Tab 只在 Windows 之间同步——mac 那个
        // 换的是 ⌘Tab（dockPreviewReplaceCmdTab），在一边换掉系统的键不该把另一边的也换了
        List("SwitcherExcludedApps");
        Flag("SwitcherReplacesAltTab");
        // 资源管理器右键里 mac 要按住 ⌥ 才有、没有单独设置的两项（PLAN-v69 §3.11）
        foreach (var item in Enum.GetValues<ExplorerItem>().Where(item => !ExplorerMenuRules.InMac(item)))
        {
            Flag("FinderMenu" + ExplorerMenuRules.Key(item));
            Flag("FinderMenuTop" + ExplorerMenuRules.Key(item));
        }

        return keys;
    }

    private static void Language(string mac, string field, List<SettingKey> keys)
        => keys.Add(new(PrefPrefix + mac, field, SettingType.Text, true, Same,
            value => Langs.FromCode(value.Text) is not null ? value : null));

    private static SettingValue? Same(SettingValue value) => value;

    private static SettingValue? ShortText(SettingValue value) => value.Text.Length <= MaxString ? value : null;
}
