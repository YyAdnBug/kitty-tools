// 设置同步的读写（PLAN-v21 第 2 批）：Core 的对照表（SettingsSyncMap）里每一项在 Settings 上怎么读、怎么写。
// 读出来的是 Windows 这边的值（换算在 Core）；写 null = 回到本机默认（新装时的那个值，Defaults）。
// 功能开关存在 Features 表里（没存过 = 本机默认）；全局快捷键存在 HotKeys 里（「Alt+C」这种写法，没设 = 空字符串）；
// 截图工具栏的键存在 ScreenshotKeys 里（没存过 = 默认，空字符串 = 清除了，同 ShotKeys）。
// 对照表里有、这里没接上的会被 Missing 列出来（--sync-settings-probe 和 Debug 启动时查）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class SettingsSyncFields
{
    private sealed record Field(Func<Settings, SettingValue?> Get, Action<Settings, SettingValue?> Set);

    private static readonly Dictionary<string, Field> Fields = Build();

    /// <summary>新装时的设置（默认值从这里读）。</summary>
    private static readonly Settings Defaults = CreateDefaults();

    /// <summary>windows-settings 里的全部：Shared + WindowsOnly + 每个全局快捷键 + 截图工具栏的每个键。</summary>
    public static IReadOnlyList<SettingKey> WindowsKeys { get; } = SettingsSyncMap.Shared
        .Concat(SettingsSyncMap.WindowsOnly)
        .Concat(SettingsDefaults.DefaultHotKeys.Select(entry => SettingsSyncMap.HotKey(entry.Action)))
        .Concat(ShotKeys.All.Select(entry => SettingsSyncMap.ShotKey(entry.Id)))
        .ToList();

    private static readonly Dictionary<string, SettingKey> WindowsById = WindowsKeys.ToDictionary(key => key.Id, StringComparer.Ordinal);

    public static SettingKey? FindWindows(string id) => WindowsById.GetValueOrDefault(id);

    /// <summary>对照表里有、没接上读写的（应当是空的）。</summary>
    public static IEnumerable<string> Missing => WindowsKeys.Where(key => !Fields.ContainsKey(key.Field)).Select(key => key.Field);

    public static SettingValue? Read(Settings settings, SettingKey key)
        => Fields.TryGetValue(key.Field, out var field) ? field.Get(settings) : null;

    public static SettingValue? Default(SettingKey key) => Read(Defaults, key);

    /// <summary>写一项；null = 回到本机默认。</summary>
    public static void Write(Settings settings, SettingKey key, SettingValue? value)
    {
        if (Fields.TryGetValue(key.Field, out var field))
        {
            field.Set(settings, value);
        }
    }

    /// <summary>按 App 的设置名读一项（设置页「恢复默认」用，PLAN-v28 X5；没接上的是 null）。</summary>
    public static SettingValue? ReadField(Settings settings, string field)
        => Fields.TryGetValue(field, out var found) ? found.Get(settings) : null;

    public static SettingValue? DefaultField(string field) => ReadField(Defaults, field);

    /// <summary>按设置名写一项；null = 回到本机默认。</summary>
    public static void WriteField(Settings settings, string field, SettingValue? value)
    {
        if (Fields.TryGetValue(field, out var found))
        {
            found.Set(settings, value);
        }
    }

    private static Settings CreateDefaults()
    {
        var settings = new Settings();
        SettingsDefaults.Apply(settings);
        return settings;
    }

    private static Dictionary<string, Field> Build()
    {
        var fields = new Dictionary<string, Field>(StringComparer.Ordinal);

        void Flag(string name, Func<Settings, bool> get, Action<Settings, bool> set)
            => fields[name] = new(settings => SettingValue.Of(get(settings)),
                (settings, value) => set(settings, value?.Flag ?? get(Defaults)));

        void Number(string name, Func<Settings, int> get, Action<Settings, int> set)
            => fields[name] = new(settings => SettingValue.Of(get(settings)),
                (settings, value) => set(settings, value is null ? get(Defaults) : (int)value.Number));

        void Text(string name, Func<Settings, string?> get, Action<Settings, string?> set)
            => fields[name] = new(settings => get(settings) is { } text ? SettingValue.Of(text) : null,
                (settings, value) => set(settings, value is null ? get(Defaults) : value.Text));

        void List(string name, Func<Settings, List<string>?> get, Action<Settings, List<string>?> set)
            => fields[name] = new(settings => get(settings) is { } list ? SettingValue.Of(list) : null,
                (settings, value) => set(settings, value is null ? get(Defaults)?.ToList() : value.Texts.ToList()));

        void Table(string name, Func<Settings, Dictionary<string, string>?> get, Action<Settings, Dictionary<string, string>?> set)
            => fields[name] = new(settings => get(settings) is { } map ? SettingValue.Of(map) : null,
                (settings, value) => set(settings, value is null
                    ? get(Defaults) is { } fallback ? new Dictionary<string, string>(fallback) : null
                    : new Dictionary<string, string>(value.Map)));

        // 外观、通用
        Text("Theme", s => s.Theme, (s, v) => s.Theme = v ?? "system");
        Text("Accent", s => s.Accent, (s, v) => s.Accent = v ?? "brand");
        Flag("AutoCheckUpdates", s => s.AutoCheckUpdates, (s, v) => s.AutoCheckUpdates = v);
        Flag("PanelSqueezeEntrance", s => s.PanelSqueezeEntrance, (s, v) => s.PanelSqueezeEntrance = v);
        Flag("Haptics", s => s.Haptics, (s, v) => s.Haptics = v);
        Flag("UpdateInstallOnQuit", s => s.UpdateInstallOnQuit, (s, v) => s.UpdateInstallOnQuit = v);
        Flag("UpdateEarlyAccess", s => s.UpdateEarlyAccess, (s, v) => s.UpdateEarlyAccess = v);
        // 主界面（PLAN-v29 M1 M2）：一行一个编号的字照存，读的时候 HomeLayout.Ids 再过一遍
        Text("HomeOrder", s => s.HomeOrder, (s, v) => s.HomeOrder = v ?? string.Empty);
        Text("HomeHidden", s => s.HomeHidden, (s, v) => s.HomeHidden = v ?? string.Empty);
        Flag("HomeGrouped", s => s.HomeGrouped, (s, v) => s.HomeGrouped = v);
        Text("HomeCommands", s => s.HomeCommands, (s, v) => s.HomeCommands = v ?? string.Empty);
        // 左键点托盘图标、图标样式（PLAN-v54，键照 mac）：认不出的样式按单色
        Flag("HomeOnLeftClick", s => s.HomeOnLeftClick, (s, v) => s.HomeOnLeftClick = v);
        Text("StatusItemStyle", s => s.StatusItemStyle, (s, v) => s.StatusItemStyle = v is "color" ? v : "template");
        // 提示（PLAN-v29 G1，键照 mac）：停多久认不出的按标准
        Text("NoticeLength", s => s.NoticeLength, (s, v) => s.NoticeLength = v is "short" or "long" ? v : "standard");
        Flag("NoticeHidesInFullScreen", s => s.NoticeHidesInFullScreen, (s, v) => s.NoticeHidesInFullScreen = v);
        Flag("NoticeHidesFromCapture", s => s.NoticeHidesFromCapture, (s, v) => s.NoticeHidesFromCapture = v);
        // 顶部胶囊的活动（PLAN-v34）：颜色认不出的按封面
        Flag("CapsuleRecording", s => s.CapsuleRecording, (s, v) => s.CapsuleRecording = v);
        Flag("CapsuleReminder", s => s.CapsuleReminder, (s, v) => s.CapsuleReminder = v);
        Flag("CapsuleNowPlaying", s => s.CapsuleNowPlaying, (s, v) => s.CapsuleNowPlaying = v);
        // 「显示在」、跳动条听不听只在这台电脑（不在对照表里），设置页「恢复默认」用
        Text("IslandDisplay", s => s.IslandDisplay, (s, v) => s.IslandDisplay = v == "all" ? "all" : "main");
        Flag("IslandLiveBars", s => s.IslandLiveBars, (s, v) => s.IslandLiveBars = v);
        Text("IslandLyrics", s => s.IslandLyrics, (s, v) => s.IslandLyrics = v is "card" or "always" ? v : "off");
        Text("CapsuleMediaColor", s => s.CapsuleMediaColor, (s, v) => s.CapsuleMediaColor = v is "accent" or "white" ? v : "artwork");
        // 停在胶囊上自动展开、停多久（PLAN-v45 复查 C §7.5，mac islandHoverExpands / islandHoverDelay）：读进来的夹进 0.1–3 秒，同 mac
        Flag("IslandHoverExpands", s => s.IslandHoverExpands, (s, v) => s.IslandHoverExpands = v);
        fields["IslandHoverDelay"] = new(s => SettingValue.Of(s.IslandHoverDelay),
            (s, v) => s.IslandHoverDelay = Math.Clamp(v?.Real ?? Defaults.IslandHoverDelay, 0.1, 3));
        Flag("IslandShelf", s => s.IslandShelf, (s, v) => s.IslandShelf = v);
        // 刘海岛（PLAN-v61）：先后和关掉的照存，读的时候 IslandRules 再过一遍
        Text("IslandShape", s => s.IslandShape, (s, v) => s.IslandShape = v is IslandRules.Capsule ? v : IslandRules.Notch);
        Flag("IslandAlwaysShown", s => s.IslandAlwaysShown, (s, v) => s.IslandAlwaysShown = v);
        Flag("IslandNotchClicks", s => s.IslandNotchClicks, (s, v) => s.IslandNotchClicks = v);
        Flag("IslandShowsHistory", s => s.IslandShowsHistory, (s, v) => s.IslandShowsHistory = v);
        Text("IslandActionOrder", s => s.IslandActionOrder, (s, v) => s.IslandActionOrder = v ?? string.Empty);
        Text("IslandActionsOff", s => s.IslandActionsOff, (s, v) => s.IslandActionsOff = v ?? string.Empty);

        // 剪贴板
        Number("ClipboardRetentionDays", s => s.ClipboardRetentionDays, (s, v) => s.ClipboardRetentionDays = v);
        Number("ClipboardImageBudgetMB", s => s.ClipboardImageBudgetMB, (s, v) => s.ClipboardImageBudgetMB = v);
        Flag("ClipboardBlockSensitive", s => s.ClipboardBlockSensitive, (s, v) => s.ClipboardBlockSensitive = v);
        Flag("ClipboardPastePlain", s => s.ClipboardPastePlain, (s, v) => s.ClipboardPastePlain = v);
        Flag("ClipboardImageOcr", s => s.ClipboardImageOcr, (s, v) => s.ClipboardImageOcr = v);
        Flag("ClipboardClearOnQuit", s => s.ClipboardClearOnQuit, (s, v) => s.ClipboardClearOnQuit = v);
        Flag("ClipboardClearOnLock", s => s.ClipboardClearOnLock, (s, v) => s.ClipboardClearOnLock = v);
        Flag("ClipboardShowLens", s => s.ClipboardShowLens, (s, v) => s.ClipboardShowLens = v);
        Flag("ClipboardImageRows", s => s.ClipboardImageRows, (s, v) => s.ClipboardImageRows = v);
        Flag("ClipboardSnippetExpand", s => s.ClipboardSnippetExpand, (s, v) => s.ClipboardSnippetExpand = v);
        Flag("LinkPreviews", s => s.LinkPreviews, (s, v) => s.LinkPreviews = v);
        Flag("ClipboardPasteOnClick", s => s.ClipboardPasteOnClick, (s, v) => s.ClipboardPasteOnClick = v);
        Text("ClipboardPanelPosition", s => s.ClipboardPanelPosition, (s, v) => s.ClipboardPanelPosition = v ?? "top");
        Text("ClipboardStyle", s => s.ClipboardStyle, (s, v) => s.ClipboardStyle = v == "cards" ? "cards" : "list");
        Flag("ClipboardListTabs", s => s.ClipboardListTabs, (s, v) => s.ClipboardListTabs = v);
        List("ClipboardExcludedApps", s => s.ClipboardExcludedApps, (s, v) => s.ClipboardExcludedApps = v ?? new List<string>());
        List("ClipboardSnippetExcluded", s => s.ClipboardSnippetExcluded, (s, v) => s.ClipboardSnippetExcluded = v ?? new List<string>());

        // 启动器
        Text("LauncherPanelPosition", s => s.LauncherPanelPosition, (s, v) => s.LauncherPanelPosition = v ?? "top");
        Flag("LauncherShowsFrequent", s => s.LauncherShowsFrequent, (s, v) => s.LauncherShowsFrequent = v);
        Flag("LauncherFallbackAlways", s => s.LauncherFallbackAlways, (s, v) => s.LauncherFallbackAlways = v);
        Flag("LauncherRomanInput", s => s.LauncherRomanInput, (s, v) => s.LauncherRomanInput = v);
        Flag("LauncherScripts", s => s.LauncherScripts, (s, v) => s.LauncherScripts = v);
        Flag("LauncherRecentPrograms", s => s.LauncherRecentPrograms, (s, v) => s.LauncherRecentPrograms = v);
        Table("LauncherCommandAliases", s => s.LauncherCommandAliases, (s, v) => s.LauncherCommandAliases = v);
        List("LauncherCommandsOff", s => s.LauncherCommandsOff, (s, v) => s.LauncherCommandsOff = v);
        Table("LauncherCommandHotKeys", s => s.LauncherCommandHotKeys, (s, v) => s.LauncherCommandHotKeys = v);
        Table("LauncherAppAliases", s => s.LauncherAppAliases, (s, v) => s.LauncherAppAliases = v);
        List("LauncherBookmarkBrowsers", s => s.LauncherBookmarkBrowsers, (s, v) => s.LauncherBookmarkBrowsers = v);
        List("LauncherHistoryBrowsers", s => s.LauncherHistoryBrowsers, (s, v) => s.LauncherHistoryBrowsers = v);
        List("HotKeyBlockedApps", s => s.HotKeyBlockedApps, (s, v) => s.HotKeyBlockedApps = v ?? new List<string>());
        Flag("HotKeyBlockFullscreen", s => s.HotKeyBlockFullscreen, (s, v) => s.HotKeyBlockFullscreen = v);

        // 翻译
        Text("TranslateFirstLanguage", s => s.TranslateFirstLanguage, (s, v) => s.TranslateFirstLanguage = v);
        Text("TranslateSecondLanguage", s => s.TranslateSecondLanguage, (s, v) => s.TranslateSecondLanguage = v);
        Text("TranslateSource", s => s.TranslateSource, (s, v) => s.TranslateSource = v);
        Text("TranslateTarget", s => s.TranslateTarget, (s, v) => s.TranslateTarget = v);
        Text("TranslateOverlayService", s => s.TranslateOverlayService, (s, v) => s.TranslateOverlayService = v);
        Flag("TranslateJoinLines", s => s.TranslateJoinLines, (s, v) => s.TranslateJoinLines = v);
        Flag("TranslateAutoCopy", s => s.TranslateAutoCopy, (s, v) => s.TranslateAutoCopy = v);
        Flag("TranslateCopyRecognized", s => s.TranslateCopyRecognized, (s, v) => s.TranslateCopyRecognized = v);
        Flag("TranslateScreenshotOverlay", s => s.TranslateScreenshotOverlay, (s, v) => s.TranslateScreenshotOverlay = v);
        Flag("TranslateHistoryEnabled", s => s.TranslateHistoryEnabled, (s, v) => s.TranslateHistoryEnabled = v);
        Number("TranslateHistoryLimit", s => s.TranslateHistoryLimit, (s, v) => s.TranslateHistoryLimit = v);
        Text("TranslateWindowPosition", s => s.TranslateWindowPosition, (s, v) => s.TranslateWindowPosition = v ?? "top");
        Flag("CopyTranslate", s => s.CopyTranslate, (s, v) => s.CopyTranslate = v);
        Flag("TranslateCopyTwice", s => s.TranslateCopyTwice, (s, v) => s.TranslateCopyTwice = v);
        Flag("TranslateWordLookup", s => s.TranslateWordLookup, (s, v) => s.TranslateWordLookup = v);
        Flag("TranslateWordRecording", s => s.TranslateWordRecording, (s, v) => s.TranslateWordRecording = v);
        Text("TranslateWordAccent", s => s.TranslateWordAccent, (s, v) => s.TranslateWordAccent = v ?? "us");
        fields["TranslateFontScale"] = new(s => SettingValue.Of(s.TranslateFontScale),
            (s, v) => s.TranslateFontScale = v?.Real ?? Defaults.TranslateFontScale);
        fields["TranslateSpeechSpeed"] = new(s => SettingValue.Of(SpeechSpeed.Nearest(s.TranslateSpeechSpeed)),
            (s, v) => s.TranslateSpeechSpeed = SpeechSpeed.Nearest(v?.Real ?? Defaults.TranslateSpeechSpeed));
        List("TranslateCollapsedServices", s => s.TranslateCollapsedServices ?? new List<string>(),
            (s, v) => s.TranslateCollapsedServices = v is { Count: > 0 } ? v : null);
        Flag("OcrJoinLines", s => s.OcrJoinLines, (s, v) => s.OcrJoinLines = v);

        // 截图
        Flag("ScreenshotShutterSound", s => s.ScreenshotShutterSound, (s, v) => s.ScreenshotShutterSound = v);
        Text("ShotPlacement", s => s.ShotPlacement, (s, v) => s.ShotPlacement = v ?? "card");
        Text("ScreenshotToolbarAlign", s => s.ScreenshotToolbarAlign, (s, v) => s.ScreenshotToolbarAlign = v ?? "right");
        Text("ScreenshotCopyAs", s => s.ScreenshotCopyAs, (s, v) => s.ScreenshotCopyAs = v ?? "image");
        Text("ScrollCaptureSpeed", s => s.ScrollCaptureSpeed, (s, v) => s.ScrollCaptureSpeed = v ?? "normal");
        Flag("ScreenshotKeepsColors", s => s.ScreenshotKeepsColors, (s, v) => s.ScreenshotKeepsColors = v);
        Flag("CaptureFreezesPointerScreen", s => s.CaptureFreezesPointerScreen, (s, v) => s.CaptureFreezesPointerScreen = v);
        Flag("ScreenshotShowsHint", s => s.ScreenshotShowsHint, (s, v) => s.ScreenshotShowsHint = v);
        Flag("ScreenshotFindsWebElements", s => s.ScreenshotFindsWebElements, (s, v) => s.ScreenshotFindsWebElements = v);
        Flag("PinSelectsText", s => s.PinSelectsText, (s, v) => s.PinSelectsText = v);
        Flag("PinHidesFrame", s => s.PinHidesFrame, (s, v) => s.PinHidesFrame = v);
        Text("ScreenshotLoupe", s => s.ScreenshotLoupe, (s, v) => s.ScreenshotLoupe = v ?? "full");
        Flag("ScreenshotWindowShadow", s => s.ScreenshotWindowShadow, (s, v) => s.ScreenshotWindowShadow = v);
        Number("ScreenshotDelay", s => s.ScreenshotDelay, (s, v) => s.ScreenshotDelay = v);
        Flag("ScreenshotFindsElements", s => s.ScreenshotFindsElements, (s, v) => s.ScreenshotFindsElements = v);
        Flag("ShotHistory", s => s.ShotHistory, (s, v) => s.ShotHistory = v);
        Number("ShotHistoryDays", s => s.ShotHistoryDays, (s, v) => s.ShotHistoryDays = v);
        Number("ShotHistoryMegabytes", s => s.ShotHistoryMegabytes, (s, v) => s.ShotHistoryMegabytes = v);
        Flag("ScreenshotSavesJpeg", s => s.ScreenshotSavesJpeg, (s, v) => s.ScreenshotSavesJpeg = v);
        Flag("ScreenshotSavesOneX", s => s.ScreenshotSavesOneX, (s, v) => s.ScreenshotSavesOneX = v);
        Text("ScreenshotFileName", s => s.ScreenshotFileName, (s, v) => s.ScreenshotFileName = v ?? string.Empty);
        Flag("ScreenshotPicksText", s => s.ScreenshotPicksText, (s, v) => s.ScreenshotPicksText = v);
        Text("ClotheslineReveal", s => s.ClotheslineReveal, (s, v) => s.ClotheslineReveal = v ?? "left");
        fields["ClotheslineRevealDelay"] = new(s => SettingValue.Of(s.ClotheslineRevealDelay),
            (s, v) => s.ClotheslineRevealDelay = v?.Real ?? Defaults.ClotheslineRevealDelay);
        Flag("ScreenshotCursor", s => s.ScreenshotCursor, (s, v) => s.ScreenshotCursor = v);
        Flag("CaptureHideDesktopIcons", s => s.CaptureHideDesktopIcons, (s, v) => s.CaptureHideDesktopIcons = v);
        Text("ShotUploadFormat", s => s.ShotUploadFormat, (s, v) => s.ShotUploadFormat = v ?? "url");

        // 录制
        Number("RecordFps", s => s.RecordFps, (s, v) => s.RecordFps = v);
        Number("RecordCountdown", s => s.RecordCountdown, (s, v) => s.RecordCountdown = v);
        Flag("RecordCursor", s => s.RecordCursor, (s, v) => s.RecordCursor = v);
        Text("RecordSharpness", s => s.RecordSharpness, (s, v) => s.RecordSharpness = v ?? "original");
        Flag("RecordKeysShortcutsOnly", s => s.RecordKeysShortcutsOnly, (s, v) => s.RecordKeysShortcutsOnly = v);
        Flag("RecordSystemSound", s => s.RecordSystemSound, (s, v) => s.RecordSystemSound = v);
        Flag("RecordGif", s => s.RecordGif, (s, v) => s.RecordGif = v);
        Text("RecordGifSize", s => s.RecordGifSize, (s, v) => s.RecordGifSize = v ?? "medium");
        Text("RecordCameraSize", s => s.RecordCameraSize, (s, v) => s.RecordCameraSize = v ?? "medium");
        Flag("RecordClicks", s => s.RecordClicks, (s, v) => s.RecordClicks = v);
        Flag("RecordInstantStart", s => s.RecordInstantStart, (s, v) => s.RecordInstantStart = v);

        // 状态屏、提醒、保持唤醒
        Flag("StatusScreenExitHint", s => s.StatusScreenExitHint, (s, v) => s.StatusScreenExitHint = v);
        Flag("StatusScreenHotKeyEntersFirst", s => s.StatusScreenHotKeyEntersFirst, (s, v) => s.StatusScreenHotKeyEntersFirst = v);
        Flag("StatusScreenAnimations", s => s.StatusScreenAnimations, (s, v) => s.StatusScreenAnimations = v);
        Number("RemindersSnoozeMinutes", s => s.RemindersSnoozeMinutes, (s, v) => s.RemindersSnoozeMinutes = v);
        // PLAN-v45 块 7 复查：开会、通话时那一档（mac remindersDuringFocus / remindersDuringCalls）
        Text("RemindersDuringFocus", s => s.RemindersDuringFocus, (s, v) => s.RemindersDuringFocus = v ?? ReminderCalls.Light);
        Flag("RemindersDuringCalls", s => s.RemindersDuringCalls, (s, v) => s.RemindersDuringCalls = v);
        Flag("EmojiPackDownloads", s => s.EmojiPackDownloads, (s, v) => s.EmojiPackDownloads = v);
        Flag("KeepAwakeDisplay", s => s.KeepAwakeDisplay, (s, v) => s.KeepAwakeDisplay = v);
        Flag("KeepAwakeStopOnLock", s => s.KeepAwakeStopOnLock, (s, v) => s.KeepAwakeStopOnLock = v);
        Flag("KeepAwakeStopOnLowBattery", s => s.KeepAwakeStopOnLowBattery, (s, v) => s.KeepAwakeStopOnLowBattery = v);
        Number("KeepAwakeBatteryThreshold", s => s.KeepAwakeBatteryThreshold, (s, v) => s.KeepAwakeBatteryThreshold = v);
        // App 快捷键（插件，PLAN-v32）
        Flag("AppShortcutsHold", s => s.AppShortcutsHold, (s, v) => s.AppShortcutsHold = v);
        Number("AppShortcutsDelay", s => s.AppShortcutsDelay, (s, v) => s.AppShortcutsDelay = v);
        Text("AppShortcutsHoldKey", s => s.AppShortcutsHoldKey, (s, v) => s.AppShortcutsHoldKey = v ?? "control");

        // 平滑滚动、睡眠关蓝牙（插件，PLAN-v31）
        Number("SmoothScrollStrength", s => s.SmoothScrollStrength, (s, v) => s.SmoothScrollStrength = v);
        Number("SmoothScrollSpeed", s => s.SmoothScrollSpeed, (s, v) => s.SmoothScrollSpeed = v);
        Flag("SmoothScrollAccelerates", s => s.SmoothScrollAccelerates, (s, v) => s.SmoothScrollAccelerates = v);
        Flag("SmoothScrollHorizontal", s => s.SmoothScrollHorizontal, (s, v) => s.SmoothScrollHorizontal = v);
        Text("SmoothScrollOptionAction", s => s.SmoothScrollOptionAction, (s, v) => s.SmoothScrollOptionAction = v ?? "raw");
        Text("SmoothScrollControlAction", s => s.SmoothScrollControlAction, (s, v) => s.SmoothScrollControlAction = v ?? "raw");
        Text("SmoothScrollMode", s => s.SmoothScrollMode, (s, v) => s.SmoothScrollMode = v ?? "classic");
        Flag("SmoothScrollCommandZooms", s => s.SmoothScrollCommandZooms, (s, v) => s.SmoothScrollCommandZooms = v);
        List("SmoothScrollExcludedApps", s => s.SmoothScrollExcludedApps, (s, v) => s.SmoothScrollExcludedApps = v ?? new List<string>());
        Flag("BluetoothSnoozeLidOnly", s => s.BluetoothSnoozeLidOnly, (s, v) => s.BluetoothSnoozeLidOnly = v);
        Flag("BluetoothSnoozeReopen", s => s.BluetoothSnoozeReopen, (s, v) => s.BluetoothSnoozeReopen = v);

        // 窗口切换器（插件，PLAN-v55）：认不出的字读的时候按默认（Core SwitcherOptions.Parse），这里照存
        Text("SwitcherLook", s => s.SwitcherLook, (s, v) => s.SwitcherLook = v ?? Defaults.SwitcherLook);
        Text("SwitcherSize", s => s.SwitcherSize, (s, v) => s.SwitcherSize = v ?? Defaults.SwitcherSize);
        Flag("SwitcherMerges", s => s.SwitcherMerges, (s, v) => s.SwitcherMerges = v);
        Flag("SwitcherPreview", s => s.SwitcherPreview, (s, v) => s.SwitcherPreview = v);
        Text("SwitcherRelease", s => s.SwitcherRelease, (s, v) => s.SwitcherRelease = v ?? Defaults.SwitcherRelease);
        Text("SwitcherScreen", s => s.SwitcherScreen, (s, v) => s.SwitcherScreen = v ?? Defaults.SwitcherScreen);
        Text("SwitcherTucked", s => s.SwitcherTucked, (s, v) => s.SwitcherTucked = v ?? Defaults.SwitcherTucked);
        Text("SwitcherOrder", s => s.SwitcherOrder, (s, v) => s.SwitcherOrder = v ?? Defaults.SwitcherOrder);
        Flag("SwitcherSpaces", s => s.SwitcherSpaces, (s, v) => s.SwitcherSpaces = v);
        Flag("SwitcherScreens", s => s.SwitcherScreens, (s, v) => s.SwitcherScreens = v);
        List("SwitcherExcludedApps", s => s.SwitcherExcludedApps, (s, v) => s.SwitcherExcludedApps = v ?? new List<string>());
        Flag("SwitcherReplacesAltTab", s => s.SwitcherReplacesAltTab, (s, v) => s.SwitcherReplacesAltTab = v);

        // 资源管理器右键（插件，PLAN-v33）
        Flag("FinderMenuNewFile", s => s.FinderMenuNewFile, (s, v) => s.FinderMenuNewFile = v);
        Flag("FinderMenuCopyPath", s => s.FinderMenuCopyPath, (s, v) => s.FinderMenuCopyPath = v);
        Flag("FinderMenuCopyName", s => s.FinderMenuCopyName, (s, v) => s.FinderMenuCopyName = v);
        Flag("FinderMenuCopyText", s => s.FinderMenuCopyText, (s, v) => s.FinderMenuCopyText = v);
        Flag("FinderMenuTransfer", s => s.FinderMenuTransfer, (s, v) => s.FinderMenuTransfer = v);
        Flag("FinderMenuCompress", s => s.FinderMenuCompress, (s, v) => s.FinderMenuCompress = v);
        Flag("FinderMenuExtract", s => s.FinderMenuExtract, (s, v) => s.FinderMenuExtract = v);
        // PLAN-v45：后加的三项、每一项放不放第一层、菜单图标
        Flag("FinderMenuCopyTo", s => s.FinderMenuCopyTo, (s, v) => s.FinderMenuCopyTo = v);
        Flag("FinderMenuTranslateText", s => s.FinderMenuTranslateText, (s, v) => s.FinderMenuTranslateText = v);
        Flag("FinderMenuPin", s => s.FinderMenuPin, (s, v) => s.FinderMenuPin = v);
        // PLAN-v69：识别二维码、选中时也能新建、自己的脚本；启动器路径模式的隐藏项
        Flag("FinderMenuScanCode", s => s.FinderMenuScanCode, (s, v) => s.FinderMenuScanCode = v);
        Flag("FinderMenuNewBeside", s => s.FinderMenuNewBeside, (s, v) => s.FinderMenuNewBeside = v);
        Flag("FinderMenuScripts", s => s.FinderMenuScripts, (s, v) => s.FinderMenuScripts = v);
        // 只有 Windows 有的两项（PLAN-v69 §3.11，C 组）
        Flag("FinderMenuCopyShellPath", s => s.FinderMenuCopyShellPath, (s, v) => s.FinderMenuCopyShellPath = v);
        Flag("FinderMenuCopyStem", s => s.FinderMenuCopyStem, (s, v) => s.FinderMenuCopyStem = v);
        Flag("LauncherPathHidden", s => s.LauncherPathHidden, (s, v) => s.LauncherPathHidden = v);
        foreach (var item in Enum.GetValues<ExplorerItem>())
        {
            var each = item;
            Flag("FinderMenuTop" + ExplorerMenuRules.Key(each), s => ExplorerMenuHost.IsTop(s, each), (s, v) => ExplorerMenuHost.PutTop(s, each, v));
        }

        Flag("FinderMenuIcons", s => s.FinderMenuIcons, (s, v) => s.FinderMenuIcons = v);
        Text("FinderCompressSkip", s => s.FinderCompressSkip, (s, v) => s.FinderCompressSkip = v ?? string.Empty);
        Flag("FinderTrashAfterExtract", s => s.FinderTrashAfterExtract, (s, v) => s.FinderTrashAfterExtract = v);

        // 便签
        Number("NotesFontSize", s => s.NotesFontSize, (s, v) => s.NotesFontSize = v);
        Flag("NotesMarkdown", s => s.NotesMarkdown, (s, v) => s.NotesMarkdown = v);
        Text("NotesLineSpacing", s => s.NotesLineSpacing, (s, v) => s.NotesLineSpacing = v ?? "standard");
        Flag("NotesDeckEnabled", s => s.NotesDeckEnabled, (s, v) => s.NotesDeckEnabled = v);
        Text("NotesDeckEdge", s => s.NotesDeckEdge, (s, v) => s.NotesDeckEdge = v ?? "right");
        Text("NotesDeckStyle", s => s.NotesDeckStyle, (s, v) => s.NotesDeckStyle = v ?? "tabs");
        Text("NotesDeckSize", s => s.NotesDeckSize, (s, v) => s.NotesDeckSize = v ?? "standard");
        Number("NotesDeckSense", s => s.NotesDeckSense, (s, v) => s.NotesDeckSense = v);
        Flag("NotesDeckAlwaysFanned", s => s.NotesDeckAlwaysFanned, (s, v) => s.NotesDeckAlwaysFanned = v);
        Flag("NotesDeckHidesPill", s => s.NotesDeckHidesPill, (s, v) => s.NotesDeckHidesPill = v);
        Flag("NotesDeckPreview", s => s.NotesDeckPreview, (s, v) => s.NotesDeckPreview = v);
        Flag("NotesDeckOpensOnHover", s => s.NotesDeckOpensOnHover, (s, v) => s.NotesDeckOpensOnHover = v);
        Flag("NotesDeckOverFullScreen", s => s.NotesDeckOverFullScreen, (s, v) => s.NotesDeckOverFullScreen = v);
        Text("NotesDeckNoteSize", s => s.NotesDeckNoteSize, (s, v) => s.NotesDeckNoteSize = v ?? "medium");

        // 不同步、只给设置页「恢复默认」用的（PLAN-v28 X5：跟着这台电脑的授权、设备走，同 mac localKeys；不在对照表里，同步碰不到它们）
        Flag("RecordKeys", s => s.RecordKeys, (s, v) => s.RecordKeys = v);
        Flag("RecordMicrophone", s => s.RecordMicrophone, (s, v) => s.RecordMicrophone = v);
        Text("AudioSource", s => s.AudioSource, (s, v) => s.AudioSource = v ?? "microphone");
        Flag("LauncherUseEverything", s => s.LauncherUseEverything, (s, v) => s.LauncherUseEverything = v);
        fields["ScreenshotCornerRadius"] = new(s => SettingValue.Of(s.ScreenshotCornerRadius),
            (s, v) => s.ScreenshotCornerRadius = v?.Real ?? Defaults.ScreenshotCornerRadius);

        // 功能开关：没存过 = 本机默认（Features.DefaultOn：功能和便签、提醒、状态屏开着，别的插件没添加）；写 null = 删掉这一项
        foreach (var feature in Enum.GetValues<Feature>())
        {
            var key = Features.Key(feature);
            var fallback = Features.DefaultOn(feature);
            fields["feature." + key] = new(
                s => SettingValue.Of(s.Features is { } map && map.TryGetValue(key, out var on) ? on : fallback),
                (s, v) =>
                {
                    if (v is null)
                    {
                        s.Features?.Remove(key);
                    }
                    else
                    {
                        s.Features ??= new Dictionary<string, bool>();
                        s.Features[key] = v.Flag;
                    }
                });
        }

        // 全局快捷键
        foreach (var entry in SettingsDefaults.DefaultHotKeys)
        {
            var action = entry.Action;
            fields["hotkey." + action] = new(
                s => SettingValue.Of(Display(SettingsDefaults.BindingFor(s, action))),
                (s, v) =>
                {
                    if (v is null)
                    {
                        SettingsDefaults.ResetBinding(s, action);
                    }
                    else if (v.Text.Length == 0)
                    {
                        SettingsDefaults.SetBinding(s, action, new HotKeyBinding(0, HotKeyModifiers.None));
                    }
                    else if (HotKeyRules.TryParse(v.Text, out var key, out var modifiers))
                    {
                        SettingsDefaults.SetBinding(s, action, new HotKeyBinding(key, modifiers));
                    }
                });
        }

        // 截图工具栏的键
        foreach (var entry in ShotKeys.All)
        {
            var id = entry.Id;
            fields["shotkey." + id] = new(
                s => SettingValue.Of(ShotKeys.Current(id, s.ScreenshotKeys)?.Display ?? string.Empty),
                (s, v) =>
                {
                    var binding = v is null
                        ? entry.Default
                        : HotKeyRules.TryParse(v.Text, out var key, out var modifiers) ? new ShotKeyBinding(key, modifiers) : (ShotKeyBinding?)null;
                    var stored = ShotKeys.Set(s.ScreenshotKeys, id, binding);
                    s.ScreenshotKeys = stored.Count == 0 ? null : stored;
                });
        }

        return fields;
    }

    private static string Display(HotKeyBinding binding)
        => binding.VirtualKey == 0 ? string.Empty : HotKeyRules.Format(binding.VirtualKey, binding.Modifiers);

    /// <summary>收到的快捷键能不能落：空的（清除）照落；全局快捷键要能注册（HotKeyRules.Validate），截图的键要是能用的（ShotKeys.IsUsable）。</summary>
    public static bool Accept(SettingKey key, SettingValue value)
    {
        if (key.Id.StartsWith(SettingsSyncMap.HotKeyPrefix, StringComparison.Ordinal))
        {
            return value.Text.Length == 0 ||
                   (HotKeyRules.TryParse(value.Text, out var vk, out var modifiers) && HotKeyRules.Validate(vk, modifiers).Ok);
        }

        if (key.Id.StartsWith(SettingsSyncMap.ShotKeyPrefix, StringComparison.Ordinal))
        {
            return value.Text.Length == 0 ||
                   (HotKeyRules.TryParse(value.Text, out var vk, out var modifiers) && ShotKeys.IsUsable(new ShotKeyBinding(vk, modifiers)));
        }

        return true;
    }
}
