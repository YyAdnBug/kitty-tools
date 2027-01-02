// PLAN-v21 第 1 批：设置同步的对照表、值的写法、透传 / 改的时刻 / 存过的键。
// mac 那边的写法照 SyncRecords.encoder（CanonicalJson）；mac 的 NoteSyncerTests 里出现过的几行（"16"、"5000000"、
// {"keyCode":0,"modifiers":2048}、"pref:新版本才有的设置"）原样拿来当输入。MacKeys 是 mac origin/macos 58f15ee3 的
// Prefs.defaults（加上 SettingsArchive.kinds 另加的源 / 目标语言）里的全部键名——对照表里的 mac 键必须都在里面。
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsSyncTests
{
    private static readonly HashSet<string> MacKeys = new(StringComparer.Ordinal)
    {
        "appearance", "accent", "statusItemVisible", "dockIconOnTahoe", "statusItemStyle", "clipboardHideOnUnfocus",
        "launcherBrowserBookmarks", "launcherBrowserHistory", "launcherFallbackAlways", "launcherShowsFrequent",
        "launcherRomanInput", "launcherScripts", "launcherCommandAliases", "launcherAppAliases", "launcherCommandsOff",
        "launcherCommandHotKeys", "hotKeyBlockedApps", "launchpadColumns", "launchpadRows", "launchpadLayout",
        "launchpadPinchGesture", "launchpadPinchSense", "launchpadCorner", "dockPreviewDelay", "dockPreviewCmdTab",
        "finderOpenWithApps", "panelSqueezeEntrance", "haptics", "floatingPinned", "updateAutoCheck", "clipboardHistoryRetentionDays",
        "clipboardImageCacheMaxMb", "clipboardExcludedBundleIDs", "clipboardBlockSensitive", "clipboardPastePlainByDefault",
        "clipboardImageOcr", "clipboardClearOnExit", "clipboardClearOnLock", "clipboardShowPreview", "clipboardLinkPreview",
        "clipboardPasteOnClick", "clipboardPanelPosition", "clipboardStyle", "clipboardListTabs", "launcherPanelPosition", "translateNativeLang",
        "translateForeignLang", "translateDeleteNewline", "autoCopy", "translateCopyRecognized", "translateScreenshotOverlay",
        "translateHistoryEnabled", "translateHistoryLimit", "translatePanelPosition", "translateClipboardMonitor", "translateCopyTwice",
        "translateSystemDictionary", "translateWordMode", "translateWordRecording", "translateWordAccent",
        "translateFontScale", "translateSpeechSpeed", "clipboardImageRows", "clipboardSnippetExpand",
        "screenshotShowsHint", "screenshotLoupe", "screenshotWindowShadow", "screenshotDelay", "screenshotFindsWebElements", "pinSelectsText", "pinHidesFrame", "translateCollapsedServices", "ocrJoinLines", "screenshotShutterSound", "screenshotPlacement",
        "screenshotToolbarAlign", "screenshotCopyAs", "scrollCaptureSpeed", "screenshotKeepsColors", "screenshotFindsElements",
        "captureFreezesPointerScreen", // mac 2026-12-20（claude/freeze-one-screen）
        "shotHistory", "shotHistoryDays", "shotHistoryMegabytes", "screenRecordFrameRate", "screenRecordCountdown",
        "screenRecordShowsCursor", "screenRecordSharpness", "screenRecordCodec", "screenRecordKeysShortcutsOnly",
        "screenRecordSystemAudio", "screenRecordMicrophone", "screenRecordShowsClicks", "screenRecordShowsKeys",
        "audioRecordSource", "audioRecordStartsImmediately", "statusScreenExitHint", "statusScreenHotKeyEntersFirst",
        "statusScreenAnimations", "remindersSnoozeMinutes", "emojiPackDownloads", "notesFontSize", "notesMarkdown",
        "notesLineSpacing", "notesDeckEnabled", "notesDeckEdge", "notesDeckDisplay", "notesDeckStyle", "notesDeckSize",
        "notesDeckSense", "notesDeckAlwaysFanned", "notesDeckHidesPill", "notesDeckPreview", "notesDeckOpensOnHover",
        "notesDeckOverFullScreen", "notesDeckNoteSize", "finderMenuGrouped", "finderCompressSkip",
        "translateSourceLang", "translateTargetLang", "translateOverlayService",
        "shotUploadFormat", // mac 0.12.0 Prefs.defaults（PLAN-v51）
        "screenshotSavesJPEG", "screenshotSavesOneX", "screenshotFileName", // mac 0.10.5 Prefs.defaults（PLAN-v29 S5）
        "screenshotPicksText", "clotheslineReveal", "clotheslineRevealDelay", // mac 0.12.0 Prefs.defaults（PLAN-v50）
        "islandNoticeLength", "islandHidesInFullScreen", "islandHidesFromCapture", // mac Prefs.defaults，0.10.5 起在 通用「提示」（PLAN-v29 G1）
        "feature.clipboard", "feature.launcher", "feature.translate", "feature.screenshot", "feature.record",
        "feature.notes", "feature.reminders", "feature.statusScreen", "feature.launchpad", "feature.dockPreview",
        "feature.finderMenu", "feature.island",
        // mac 0.10.6（6d16abd9）：片段成了单独的功能
        "feature.snippets",
        // mac 0.10.0 两个插件的设置（Prefs.defaults；PLAN-v31）
        "smoothScrollStrength", "smoothScrollSpeed", "bluetoothSnoozeLidOnly", "bluetoothSnoozeReopen",
        // mac 0.12.0（PLAN-v56）：平滑滚动的加速、左右、两个修饰键，保持唤醒的「自动停」
        "smoothScrollAccelerates", "smoothScrollHorizontal", "smoothScrollOptionAction", "smoothScrollControlAction",
        "smoothScrollMode", "smoothScrollCommandZooms", // mac 0.12.1（PLAN-v74）
        "keepAwakeStopOnLock", "keepAwakeStopOnLowBattery", "keepAwakeBatteryThreshold",
        // mac 刘海岛的正在播放和它的颜色（Prefs.defaults；PLAN-v34 顶部胶囊）
        "islandNowPlaying", "islandMediaColor", "islandHoverExpands", "islandHoverDelay",
        // mac 0.10.5 e772f475 抢先体验（PLAN-v35）
        "updateEarlyAccess",
        // mac 0.10.0 App 快捷键插件（Prefs.defaults，PLAN-v32）
        "appShortcutsHold", "appShortcutsDelay",
        // mac 访达右键每一项的开关（FinderMenuItem.prefsKey，注册了默认值）和解压后移到废纸篓（PLAN-v33；finderCompressSkip 上面早就有）
        "finderMenuNewFile", "finderMenuCopyPath", "finderMenuCopyName", "finderMenuCopyText", "finderMenuTransfer", "finderMenuCompress",
        "finderMenuExtract", "finderTrashAfterExtract",
        // mac 0.11.0 834b2e99 录制条的「GIF」开关（PLAN-v43）
        "screenRecordGIF",
        "screenRecordGIFSize", // mac 40e82989（PLAN-v76）
        // mac 0.11.0 访达右键下一版（9aa606bc、10d837a8、5647cab4；PLAN-v45）：复制到、两项图片的、每一项放不放第一层、菜单图标
        "finderMenuCopyTo", "finderMenuTranslateText", "finderMenuPin",
        "finderMenuTopNewFile", "finderMenuTopCopyPath", "finderMenuTopCopyName", "finderMenuTopCopyText", "finderMenuTopTransfer",
        "finderMenuTopCompress", "finderMenuTopExtract", "finderMenuTopCopyTo", "finderMenuTopTranslateText", "finderMenuTopPin",
        "finderMenuIcons",
        // mac 0.12.1（PLAN-v69）：识别二维码、选中时也能新建、自己的脚本；启动器路径模式列不列隐藏的
        "finderMenuScanCode", "finderMenuNewBeside", "finderMenuScripts",
        "finderMenuTopScanCode", "finderMenuTopNewBeside", "finderMenuTopScripts", "launcherPathHidden",
        // mac 6e454d02 N6（Prefs.defaults）：专注模式那一档、开会也算（PLAN-v45 块 7 复查：Windows 用它们做「开会、通话时」）
        "remindersDuringFocus", "remindersDuringCalls",
        // mac 0.12.0 128effc9 录屏叠加摄像头（Prefs.defaults，PLAN-v52）
        "screenRecordCamera", "screenRecordCameraSize",
        // mac 0.12.0 刘海岛的文件暂存（4476fd27；PLAN-v57）
        "islandShelf", "islandNotchClicks", "islandShowsHistory", "islandActionOrder", "islandActionsOff", "feature.island",
        "islandLyrics", // mac 0.12.1 正在播放的歌词（9f51efbe；PLAN-v67）
        // mac 0.12.0 切换窗口（Prefs.defaults，f50c5fbe；PLAN-v55 窗口切换器）
        "dockPreviewSwitcherSize", "dockPreviewSwitcherLook", "dockPreviewSwitcherMerges", "dockPreviewSwitcherTitles",
        "dockPreviewSwitcherBadges", "dockPreviewSwitcherDelay", "dockPreviewSwitcherPreview", "dockPreviewSwitcherRelease",
        "dockPreviewSwitcherScreen", "dockPreviewSwitcherTucked", "dockPreviewSwitcherOrder", "dockPreviewSwitcherSpaces",
        "dockPreviewSwitcherScreens", "dockPreviewSwitcherWindowless", "dockPreviewSwitcherExcluded",
        // mac 0.12.0 左键点菜单栏图标打开主界面还是弹菜单（Prefs.defaults，PLAN-v54；statusItemStyle 上面早就有）
        "homeOnLeftClick",
    };

    /// <summary>mac SettingsSync.localKeys（留在本机）：对照表里不该有。</summary>
    private static readonly string[] MacLocalKeys =
    {
        // PLAN-v51：截图上传传到哪、两套配置、截完自动上传（mac 没注册默认值，不导出、不同步）
        "shotUploadService", "shotUploadS3", "shotUploadWebDAV", "shotUploadAuto",
        "launchpadColumns", "launchpadRows", "launchpadPinchGesture", "launchpadPinchSense", "launchpadCorner",
        "feature.launchpad", "screenRecordMicrophone", "audioRecordSource", "screenRecordShowsKeys", "feature.dockPreview",
        "feature.finderMenu", "notesDeckDisplay", "statusItemVisible", "clipboardHideOnUnfocus", "floatingPinned",
        "statusScreenPresets", "reminders",
        // PLAN-v49：启动器「搜索范围」里另加的文件夹（mac 不注册默认值：路径跟着这台电脑的盘）
        "launcherFileFolders",
        // PLAN-v57：文件暂存架子上有什么（路径）
        "islandShelfItems",
        // PLAN-v31：平滑滚动的反向、屏幕边上的滚轮，两个插件添没添加（mac Feature.syncsAddition = false）
        "smoothScrollReverseVertical", "smoothScrollReverseHorizontal", "smoothScrollEdgeLeft", "smoothScrollEdgeRight",
        "smoothScrollEdgeTop", "smoothScrollEdgeBottom", "feature.smoothScroll", "feature.bluetoothSnooze",
        // PLAN-v52：开不开摄像头跟着这台电脑的摄像头和授权
        "screenRecordCamera",
        // PLAN-v56：鼠标按键跟着这台电脑的鼠标；保持唤醒的时段、名单
        "mouseButtonBindings", "keepAwakeSchedule", "keepAwakeApps",
    };

    [TestMethod]
    public void MapCoversRealMacKeysOnly()
    {
        var ids = SettingsSyncMap.Shared.Select(key => key.Id).ToList();
        Assert.AreEqual(183, ids.Count, "PLAN-v76 多了 screenRecordGIFSize；PLAN-v63 §8 多了 haptics；PLAN-v74 平滑滚动多了 smoothScrollMode、smoothScrollCommandZooms；PLAN-v67 多了 islandLyrics；PLAN-v64 多了 translateOverlayService；PLAN-v65 多了 pinHidesFrame、screenshotFileName；PLAN-v69 多了 launcherPathHidden、finderMenuScanCode、finderMenuNewBeside、finderMenuScripts 和它们三个 finderMenuTop…；PLAN-v61 刘海岛多了 islandNotchClicks、islandShowsHistory、islandActionOrder、islandActionsOff、feature.island；PLAN-v21 §1 A、B 组（含 8 个功能开关；R107 起多了 emojiPackDownloads；PLAN-v26 多了 translateSpeechSpeed、clipboardImageRows、clipboardSnippetExpand、截图的六项；PLAN-v29 多了 translateCopyTwice、feature.snippets、screenshotSavesJPEG、screenshotSavesOneX、提示的三项 island…；PLAN-v31 多了 smoothScrollStrength、smoothScrollSpeed、bluetoothSnoozeLidOnly、bluetoothSnoozeReopen；PLAN-v34 多了 islandNowPlaying、islandMediaColor；PLAN-v35 多了 updateEarlyAccess；PLAN-v32 多了 appShortcutsHold、appShortcutsDelay；PLAN-v33 多了访达右键的七个 finderMenu…、finderCompressSkip、finderTrashAfterExtract；PLAN-v39 多了 clipboardStyle；PLAN-v43 多了 screenRecordGIF；PLAN-v45 多了 finderMenuCopyTo、finderMenuTranslateText、finderMenuPin、十个 finderMenuTop…、finderMenuIcons；块 7 复查多了 remindersDuringFocus、remindersDuringCalls、islandHoverExpands、islandHoverDelay；PLAN-v44 块 6 设置窗没加没减；2026-12-20 多了 captureFreezesPointerScreen；PLAN-v48 多了 clipboardListTabs；PLAN-v50 多了 screenshotPicksText、clotheslineReveal、clotheslineRevealDelay；PLAN-v52 多了 screenRecordCameraSize）；PLAN-v57 多了 islandShelf；PLAN-v51 多了 shotUploadFormat；PLAN-v56 多了 smoothScrollAccelerates、smoothScrollHorizontal、smoothScrollOptionAction、smoothScrollControlAction、keepAwakeStopOnLock、keepAwakeStopOnLowBattery、keepAwakeBatteryThreshold；PLAN-v55 多了 dockPreviewSwitcher… 十项；PLAN-v54 多了 homeOnLeftClick、statusItemStyle");
        Assert.AreEqual(33, SettingsSyncMap.WindowsOnly.Count, "PLAN-v69 §3.11 多了资源管理器右键 mac 没有单独设置的两项（各带放不放第一层，四个）；PLAN-v61 多了 IslandShape、IslandAlwaysShown；C 组（快捷键另算；PLAN-v27 多的 NoticePosition 2026-12-30 删了；PLAN-v29 多了主界面的四个（原来五个：HomeIconStyle 块 7 复查 A21 同 mac d59f21eb 去掉了，PLAN-v44 块 6 也删了那一行）；PLAN-v30 多了 ClipboardSnippetExcluded；PLAN-v31 多了 SmoothScrollExcludedApps；PLAN-v34 多了 CapsuleRecording、CapsuleReminder；PLAN-v32 多了 AppShortcutsHoldKey、feature.appShortcuts；PLAN-v44 块 6 没加没减）；PLAN-v55 多了 SwitcherExcludedApps、SwitcherReplacesAltTab");
        CollectionAssert.AllItemsAreUnique(ids);
        CollectionAssert.AllItemsAreUnique(SettingsSyncMap.Shared.Select(key => key.Field).ToList());
        foreach (var key in SettingsSyncMap.Shared)
        {
            Assert.IsTrue(key.Shared);
            StringAssert.StartsWith(key.Id, SettingsSyncMap.PrefPrefix);
            Assert.IsTrue(MacKeys.Contains(key.Id[SettingsSyncMap.PrefPrefix.Length..]), $"{key.Id} 不是 mac 的偏好键");
        }

        foreach (var local in MacLocalKeys)
        {
            Assert.IsNull(SettingsSyncMap.FindShared(SettingsSyncMap.PrefPrefix + local), $"{local} mac 留在本机");
        }

        // Windows 独有的那几项和 mac 的键不撞名（windows-settings 里两种编号放在一起）
        foreach (var key in SettingsSyncMap.WindowsOnly)
        {
            Assert.IsFalse(key.Shared);
            Assert.IsNull(SettingsSyncMap.FindShared(key.Id), key.Id);
            Assert.IsFalse(MacKeys.Contains(key.Id[SettingsSyncMap.PrefPrefix.Length..]), key.Id);
        }
    }

    [TestMethod]
    public void ValuesWriteLikeTheMacEncoder()
    {
        Assert.AreEqual("true", SettingValue.Of(true).Encode());
        Assert.AreEqual("16", SettingValue.Of(16L).Encode());
        Assert.AreEqual("1", SettingValue.Of(1.0)!.Encode(), "整数值的小数写成整数（mac JSONEncoder）");
        Assert.AreEqual("1.25", SettingValue.Of(1.25)!.Encode());
        Assert.AreEqual("\"top\"", SettingValue.Of("top").Encode());
        // 非 ASCII、斜杠原样；引号、反斜杠、换行短写法，别的控制字符 \u00xx
        Assert.AreEqual("\"中文/a\\\"b\\\\c\\nd\\u001f\"", SettingValue.Of("中文/a\"b\\c\nd\u001f").Encode());
        Assert.AreEqual("[\"a\",\"b\"]", SettingValue.Of(new[] { "a", "b" }).Encode());
        Assert.AreEqual("{\"a\":\"2\",\"b\":\"1\"}",
            SettingValue.Of(new Dictionary<string, string> { ["b"] = "1", ["a"] = "2" }).Encode(), "键排好序");
        Assert.IsNull(SettingValue.Of(double.NaN));

        foreach (var text in new[] { "true", "false", "16", "1.25", "\"top\"", "[\"a\",\"b\"]", "[]", "{\"a\":\"2\"}", "\"\"" })
        {
            Assert.AreEqual(text, SettingValue.Decode(text)?.Encode(), text);
        }

        // 编回去不一字不差的当解不开（mac decodeExact）
        foreach (var text in new[] { " true", "1.0", "16 ", "{\"b\":\"1\",\"a\":\"2\"}", "[1]", "{\"a\":1}", "null", "\"\\/\"", "{\"bool\":{\"_0\":true}}", "" })
        {
            Assert.IsNull(SettingValue.Decode(text), text);
        }
    }

    [TestMethod]
    public void KeysConvertBothWays()
    {
        var accent = SettingsSyncMap.FindShared("pref:accent")!;
        Assert.AreEqual("\"pink\"", accent.Outgoing(SettingValue.Of("brand")), "Windows 旧的默认值 brand 就是品牌粉");
        Assert.AreEqual("\"graphite\"", accent.Outgoing(SettingValue.Of("graphite")));
        Assert.AreEqual(SettingValue.Of("system"), accent.Incoming("\"system\""));
        Assert.IsNull(accent.Incoming("\"rainbow\""));

        var placement = SettingsSyncMap.FindShared("pref:screenshotPlacement")!;
        Assert.AreEqual("\"corner\"", placement.Outgoing(SettingValue.Of("card")));
        Assert.AreEqual(SettingValue.Of("card"), placement.Incoming("\"corner\""));
        Assert.AreEqual(SettingValue.Of("none"), placement.Incoming("\"none\""));
        // PLAN-v35 D4 起 Windows 也有晾衣绳（原来断言它落不下）：两边同名
        Assert.AreEqual(SettingValue.Of("clothesline"), placement.Incoming("\"clothesline\""));
        Assert.AreEqual("\"clothesline\"", placement.Outgoing(SettingValue.Of("clothesline")));
        Assert.IsNull(placement.Incoming("\"rope\""), "不认识的落不下");

        var collapsed = SettingsSyncMap.FindShared("pref:translateCollapsedServices")!;
        Assert.AreEqual("\"zhipu\\nopenai\"", collapsed.Outgoing(SettingValue.Of(new[] { "zhipu", "openai" })), "mac 是换行隔开的一段");
        Assert.AreEqual(SettingValue.Of(new[] { "zhipu", "openai" }), collapsed.Incoming("\"zhipu\\nopenai\""));
        Assert.AreEqual(SettingValue.Of(Array.Empty<string>()), collapsed.Incoming("\"\""));

        var scale = SettingsSyncMap.FindShared("pref:translateFontScale")!;
        Assert.AreEqual(SettingValue.Of(1.0), scale.Incoming("1"), "mac 把 1.0 写成 1");
        Assert.AreEqual("1.25", scale.Outgoing(SettingValue.Of(1.25)!));
        Assert.IsNull(scale.Incoming("9"));

        var native = SettingsSyncMap.FindShared("pref:translateNativeLang")!;
        Assert.AreEqual(SettingValue.Of("zh-Hans"), native.Incoming("\"zh-Hans\""));
        Assert.IsNull(native.Incoming("\"klingon\""));

        var size = SettingsSyncMap.FindShared("pref:notesFontSize")!;
        Assert.AreEqual(SettingValue.Of(16L), size.Incoming("16"));
        Assert.IsNull(size.Incoming("5000000"), "超出 mac 收设置的范围（mac 的单测里就是这一行）");
        Assert.IsNull(size.Incoming("true"), "类型不对");
        Assert.IsNull(size.Outgoing(SettingValue.Of(5_000_000L)), "对面落不下的不发");
        Assert.IsNull(size.Outgoing(SettingValue.Of(true)), "Windows 这边的类型不对也不发");

        var theme = SettingsSyncMap.FindShared("pref:appearance")!;
        Assert.AreEqual("Theme", theme.Field);
        Assert.IsNull(theme.Incoming("\"sepia\""));
        Assert.AreEqual("Accent", accent.Field);
        Assert.AreEqual("feature.recording", SettingsSyncMap.FindShared("pref:feature.record")!.Field, "Windows 的录制叫 recording");
        Assert.IsNull(SettingsSyncMap.FindShared("pref:feature.screenshot"), "截图在 Windows 上没有开关：透传");
        Assert.IsNull(SettingsSyncMap.FindShared("pref:feature.keepAwake"), "mac 0.9.0 拿掉了保持唤醒：Windows 独有");
        Assert.IsNotNull(SettingsSyncMap.FindWindows("pref:feature.keepAwake"));

        var hotKey = SettingsSyncMap.HotKey("clipboard");
        Assert.AreEqual("hotkey:clipboard", hotKey.Id);
        Assert.AreEqual("\"Alt+C\"", hotKey.Outgoing(SettingValue.Of("Alt+C")));
        Assert.AreEqual(SettingValue.Of(string.Empty), hotKey.Incoming("\"\""), "清除了的也是一条");
        Assert.IsNull(hotKey.Incoming("{\"keyCode\":0,\"modifiers\":2048}"), "mac 的写法：这边落不下");
    }

    [TestMethod]
    public void OnlyStoredKeysAreSent()
    {
        var size = SettingsSyncMap.FindShared("pref:notesFontSize")!;
        var theme = SettingsSyncMap.FindShared("pref:appearance")!;
        var source = SettingsSyncMap.FindShared("pref:translateSourceLang")!;
        var stored = new HashSet<string>(StringComparer.Ordinal);
        var readings = new[]
        {
            new SettingReading(size, SettingValue.Of(15L), SettingValue.Of(15L)),
            new SettingReading(theme, SettingValue.Of("dark"), SettingValue.Of("system")),
            new SettingReading(source, null, null),
        };
        var own = SettingsSync.Own(readings, stored);
        CollectionAssert.AreEquivalent(new[] { "pref:appearance" }, own.Keys.ToList(), "和默认一样、从没改过的不发");
        Assert.AreEqual("\"dark\"", own["pref:appearance"]);
        CollectionAssert.AreEquivalent(new[] { "Theme" }, stored.ToList());

        // 改回默认值还是存过（mac 也是）：照发
        readings[1] = readings[1] with { Value = SettingValue.Of("system") };
        own = SettingsSync.Own(readings, stored);
        Assert.AreEqual("\"system\"", own["pref:appearance"]);
    }

    [TestMethod]
    public void ChangesWinPassthroughAndKeepTimes()
    {
        var known = new Dictionary<string, string> { ["pref:notesFontSize"] = "15" };
        var own = new Dictionary<string, string> { ["pref:notesFontSize"] = "15", ["pref:appearance"] = "\"dark\"" };
        var passthrough = new Dictionary<string, string> { ["pref:notesFontSize"] = "5000000", ["pref:新版本才有的设置"] = "true" };
        var times = new Dictionary<string, long> { ["pref:gone"] = 1 };

        // 交出去的：透传着的那几项是透传的那份（mac：交本机的旧值就把新版本写的翻回去）
        var values = SettingsSync.Values(own, passthrough);
        Assert.AreEqual("5000000", values["pref:notesFontSize"]);
        Assert.AreEqual("true", values["pref:新版本才有的设置"]);

        Assert.IsTrue(SettingsSync.Record(known, own, passthrough, times, now: 100));
        Assert.AreEqual(100, times["pref:appearance"]);
        Assert.IsFalse(times.ContainsKey("pref:notesFontSize"), "没变的不记");
        Assert.IsFalse(times.ContainsKey("pref:gone"), "本机和透传里都没有了的不再记");
        Assert.AreEqual("5000000", passthrough["pref:notesFontSize"], "本机没改它：透传留着");

        // 本机自己又改了它：换成本机的，透传的扔掉
        var changed = new Dictionary<string, string>(own) { ["pref:notesFontSize"] = "16" };
        Assert.IsTrue(SettingsSync.Record(own, changed, passthrough, times, now: 200));
        Assert.IsFalse(passthrough.ContainsKey("pref:notesFontSize"));
        Assert.AreEqual("16", SettingsSync.Values(changed, passthrough)["pref:notesFontSize"]);
        Assert.AreEqual(200, times["pref:notesFontSize"]);
        Assert.IsFalse(SettingsSync.Record(changed, changed, passthrough, times, now: 300));

        SettingsSync.Landed(new Dictionary<string, string?> { ["pref:notesFontSize"] = "17" }, times);
        Assert.IsFalse(times.ContainsKey("pref:notesFontSize"), "同步落下去的那几项清掉它们的时刻");
    }

    [TestMethod]
    public void PlanLandsWhatItKnowsAndPassesTheRest()
    {
        var changes = new Dictionary<string, string?>
        {
            ["pref:notesFontSize"] = "17",
            ["pref:appearance"] = null,
            ["pref:新版本才有的设置"] = "true",
            ["hotkey:noteAll"] = "{\"keyCode\":0,\"modifiers\":2048}",
            // 落不下的取值（PLAN-v35 之前用的是 "clothesline"，Windows 有了晾衣绳以后换成一个谁都不认的）
            ["pref:screenshotPlacement"] = "\"rope\"",
            ["pref:launchpadColumns"] = "9",
            ["pref:老的"] = null,
        };
        var passthrough = new Dictionary<string, string> { ["pref:老的"] = "1" };
        var plan = SettingsSync.Plan(changes, SettingsSyncMap.FindShared, passthrough, windowsKind: false, sharedFrozen: false);
        Assert.AreEqual(2, plan.Writes.Count);
        Assert.AreEqual(SettingValue.Of(17L), plan.Writes.Single(write => write.Key.Field == "NotesFontSize").Value);
        Assert.IsNull(plan.Writes.Single(write => write.Key.Field == "Theme").Value, "对面改回默认 = 本机也回到默认");
        CollectionAssert.AreEquivalent(
            new[] { "pref:新版本才有的设置", "hotkey:noteAll", "pref:screenshotPlacement", "pref:launchpadColumns" },
            plan.Passthrough.Keys.ToList(), "不认识的、mac 独有的、落不下的原样存着；删了的跟着删");
        Assert.AreEqual("{\"keyCode\":0,\"modifiers\":2048}", plan.Passthrough["hotkey:noteAll"]);

        // App 再核一遍不收的（不能当全局热键用的组合）：进透传
        var hotKey = SettingsSyncMap.HotKey("clipboard");
        plan = SettingsSync.Plan(new Dictionary<string, string?> { [hotKey.Id] = "\"A\"" },
            id => id == hotKey.Id ? hotKey : null, new Dictionary<string, string>(), windowsKind: true, sharedFrozen: false,
            accept: (_, value) => value.Text.Contains('+'));
        Assert.AreEqual(0, plan.Writes.Count);
        Assert.AreEqual("\"A\"", plan.Passthrough[hotKey.Id]);
    }

    [TestMethod]
    public void WindowsKindFreezesSharedKeysOnceAMacIsThere()
    {
        SettingKey? Find(string id) => SettingsSyncMap.FindShared(id) ?? SettingsSyncMap.FindWindows(id);
        var changes = new Dictionary<string, string?>
        {
            ["pref:notesFontSize"] = "17",
            ["pref:appearance"] = null,
            ["pref:LauncherRecentPrograms"] = "false",
            ["pref:ClipboardExcludedApps"] = null,
        };

        // 还没有 Mac：共有的值照落，共有的删除不落（这一类里只会是「改走 settings」那一刻留下的墓碑）
        var plan = SettingsSync.Plan(changes, Find, new Dictionary<string, string>(), windowsKind: true, sharedFrozen: false);
        CollectionAssert.AreEquivalent(new[] { "NotesFontSize", "LauncherRecentPrograms", "ClipboardExcludedApps" },
            plan.Writes.Select(write => write.Key.Field).ToList());
        Assert.IsNull(plan.Writes.Single(write => write.Key.Field == "ClipboardExcludedApps").Value, "Windows 独有的删除照落");

        // 有了 Mac：共有的只认 settings 一类，这里一项都不落、也不透传
        plan = SettingsSync.Plan(changes, Find, new Dictionary<string, string>(), windowsKind: true, sharedFrozen: true);
        CollectionAssert.AreEquivalent(new[] { "LauncherRecentPrograms", "ClipboardExcludedApps" },
            plan.Writes.Select(write => write.Key.Field).ToList());
        Assert.AreEqual(0, plan.Passthrough.Count);
    }

    [TestMethod]
    public void ClashNamesTheFirstPair()
    {
        Assert.AreEqual(("clipboard", "launcher"), SettingsSync.Clash(new Dictionary<string, string>
        {
            ["clipboard"] = "Alt+C",
            ["home"] = string.Empty,
            ["launcher"] = "alt+c",
        }.OrderBy(pair => pair.Key)));
        Assert.IsNull(SettingsSync.Clash(new Dictionary<string, string> { ["a"] = "", ["b"] = "" }));
    }
}
