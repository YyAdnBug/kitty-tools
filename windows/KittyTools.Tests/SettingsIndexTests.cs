// PLAN-v28 X3 X5 X7：设置项登记表（每一项都挂在页面上、只挂一次；键都是认得的设置；搜索的排序和上限）、
// 恢复默认只取改过的键、三个合并的下拉（两个键的全部组合读一遍，每对旧 → 新只写变了的那个）、推进行的状态。
// PLAN-v53：删掉了的选项只在改过时列、快捷键页的四类、行很多的表怎么分批。
using System.Text.RegularExpressions;
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsIndexTests
{
    /// <summary>不在同步对照表里、只给恢复默认用的那几个（App SettingsSyncFields 里接上的）。</summary>
    private static readonly HashSet<string> LocalKeys = new(StringComparer.Ordinal)
    {
        "RecordKeys", "RecordMicrophone", "AudioSource", "LauncherUseEverything", "ScreenshotCornerRadius",
        // 便签那叠放在哪块屏（mac localKeys 里的「便签放在哪块屏」）：不同步，登记它是照 mac 的 notes.deckDisplay（PLAN-v44 复查 B9）
        "NotesDeckDisplay",
        // 刘海岛「显示在」「跳动条跟着声音跳」（PLAN-v67 R406）：只导出、不同步（同 mac）
        "IslandDisplay", "IslandLiveBars",
    };

    private static readonly string[] SidebarPages =
    {
        "general", "clipboard", "launcher", "translate", "screenshot", "record", "snippets", "notes", "reminders", "statusScreen", "keepAwake", "hotkeys", "about",
        // PLAN-v31 两个插件的页
        "bluetoothSnooze", "smoothScroll",
        // PLAN-v32
        "appShortcuts",
        // PLAN-v33
        "finderMenu",
        // PLAN-v55
        "windowSwitcher", "windowLayout",
        // PLAN-v61
        "island",
    };

    [TestMethod]
    public void IdsAreUniqueAndPagesKnown()
    {
        var ids = SettingsIndex.Items.Select(item => item.Id).ToList();
        Assert.AreEqual(ids.Count, ids.Distinct().Count(), "id 不重复");
        foreach (var item in SettingsIndex.Items)
        {
            Assert.IsTrue(SettingsIndex.PageTitles.ContainsKey(item.Page), item.Id);
            Assert.IsTrue(item.Id.StartsWith(item.Page + ".", StringComparison.Ordinal), item.Id);
            Assert.IsTrue(item.Sub is null || item.Sub == SettingsIndex.Advanced || SettingsIndex.Subpage(item.Page, item.Sub) is not null,
                $"{item.Id} 的子页 {item.Sub} 没登记");
        }
    }

    [TestMethod]
    public void EveryPageAndSubpageHasRows()
    {
        foreach (var page in SidebarPages)
        {
            Assert.IsTrue(SettingsIndex.Items.Any(item => item.Page == page), page);
        }

        // 新的子页（PLAN-v28 X2 六个、PLAN-v53 框选与截取和翻译服务，PLAN-v49 v51 v55 各一个）都有行。资源管理器右键「压缩时跳过」同 mac 只登记页上那一行（finderMenu.compressSkip，PLAN-v44 复查）
        foreach (var (page, sub) in new[]
                 {
                     ("general", "permissions"), ("general", "sync"), ("general", "backup"), ("screenshot", "capture"), ("screenshot", "history"),
                     ("translate", "services"), ("translate", "lookup"), ("translate", "history"), ("notes", "deck"),
                     ("launcher", "fileScope"), ("screenshot", "upload"), ("windowSwitcher", "windows"), ("island", "media"),
                 })
        {
            Assert.IsTrue(SettingsIndex.In(page, sub).Any(), $"{page}.{sub}");
        }
    }

    [TestMethod]
    public void KeysAreKnownSettings()
    {
        var known = SettingsSyncMap.Shared.Concat(SettingsSyncMap.WindowsOnly).Select(key => key.Field).ToHashSet(StringComparer.Ordinal);
        foreach (var item in SettingsIndex.Items)
        {
            foreach (var key in item.Keys)
            {
                Assert.IsTrue(known.Contains(key) || LocalKeys.Contains(key), $"{item.Id}：{key} 不是认得的设置");
            }
        }
    }

    [TestMethod]
    public void ResetNeverTouchesLimitsOrFeatures()
    {
        var places = SettingsIndex.Items.Select(item => (item.Page, item.Sub)).Distinct();
        foreach (var (page, sub) in places)
        {
            foreach (var key in SettingsIndex.ResetKeys(page, sub))
            {
                Assert.IsFalse(SettingsIndex.Limits.Contains(key), $"{page}.{sub}：{key}");
                Assert.IsFalse(key.StartsWith("feature.", StringComparison.Ordinal), key);
                // 旧规矩（PLAN-v26 G1）照样成立：保留期、占用、历史开关不跟着恢复——截图历史、翻译历史的开关除外：它们只关「记不记」，不删东西（同 mac）
                Assert.IsFalse(key.Contains("Retention", StringComparison.OrdinalIgnoreCase) || key.Contains("Megabytes", StringComparison.OrdinalIgnoreCase), key);
            }
        }

        // PLAN-v44（同 mac 44d44fe1）：透镜、图片行、链接预览、面板位置都在页上的第一组，「剪贴板 · 高级」只剩面板大小和识字
        CollectionAssert.AreEqual(new[] { "ClipboardImageOcr" },
            SettingsIndex.ResetKeys("clipboard", SettingsIndex.Advanced));
        CollectionAssert.AreEqual(new[] { "ShotHistory" }, SettingsIndex.ResetKeys("screenshot", "history"), "两个上限不进恢复默认");
        CollectionAssert.AreEqual(new[] { "TranslateHistoryEnabled" }, SettingsIndex.ResetKeys("translate", "history"), "条数不进");
        // PLAN-v53（同 mac）：框的时候看到什么、截下来的图长什么样都在「框选与截取」，「截图 · 高级」管存成什么、倒数、识字、钉图
        CollectionAssert.IsSubsetOf(new[] { "ScreenshotSavesJpeg", "ScreenshotSavesOneX", "ScreenshotDelay", "OcrJoinLines", "PinSelectsText" },
            SettingsIndex.ResetKeys("screenshot", SettingsIndex.Advanced));
        CollectionAssert.AreEqual(new[]
        {
            "ScreenshotLoupe", "ScreenshotToolbarAlign", "ScreenshotFindsElements", "ScreenshotFindsWebElements", "ScreenshotKeepsColors", "CaptureFreezesPointerScreen",
            "ScreenshotShowsHint", "ScreenshotCornerRadius", "ScreenshotWindowShadow", "ScreenshotCursor", "CaptureHideDesktopIcons",
        }, SettingsIndex.ResetKeys("screenshot", "capture"));
        Assert.AreEqual(0, SettingsIndex.ResetKeys("translate", "services").Count, "服务是用户自己攒的列表");
    }

    /// <summary>
    /// 删掉了的选项（PLAN-v53，mac SettingsIndexTests.retiredRowsShowOnlyWhenChanged、retiredRowsAreWrapped、pageKeywordsDropRetiredRows）：
    /// 没改过的不列、改过的列；每一项都登记了设置；页面上那一行都经 RetiredRow 建（漏了的话页面照旧列、搜索里却没有）；页的搜索词里没有它们的叫法。
    /// </summary>
    [TestMethod]
    public void RetiredRowsShowOnlyWhenChanged()
    {
        CollectionAssert.IsSubsetOf(new[]
        {
            "island.mediaColor", "island.hoverDelay", "translate.historyLimit", "notes.deckPreview", "statusScreen.animations", "statusScreen.exitHint",
            // PLAN-v73（mac 3f5dfef9）
            "general.squeeze", "translate.overlay", "screenshot.picksText", "screenshot.clotheslineDelay",
        }, SettingsIndex.Retired.ToArray());
        var source = SettingsSource();
        foreach (var id in SettingsIndex.Retired)
        {
            var item = SettingsIndex.Find(id) ?? throw new AssertFailedException($"{id} 不在登记表里");
            Assert.IsTrue(item.Keys.Count > 0, $"{id} 没登记设置");
            Assert.IsFalse(SettingsIndex.IsListed(item, _ => false), id);
            Assert.IsTrue(SettingsIndex.IsListed(item, key => key == item.Keys[0]), id);
            Assert.IsTrue(source.Contains($"RetiredRow(\"{id}\"", StringComparison.Ordinal), $"{id} 没经 RetiredRow 建");
        }

        Assert.IsTrue(SettingsIndex.IsListed(SettingsIndex.Find("island.recording")!, _ => false), "没删的一直列");
        // 没改过的人搜它们的叫法，不会被带到一个找不到那一行的页
        foreach (var (word, page) in new[] { ("出场", "statusScreen"), ("悬停预览", "notes"), ("历史最多保留", "translate"), ("停多久展开", "general"), ("挤压", "general"), ("盖回", "translate"), ("选字", "translate"), ("停多久", "screenshot") })
        {
            Assert.IsFalse(SettingsIndex.PageWords(page).Any(text => text.Contains(word, StringComparison.Ordinal)), $"搜「{word}」还列着 {page}");
        }
    }

    /// <summary>
    /// 快捷键页分四类（PLAN-v53，mac SettingsIndexTests.hotkeysKinds）：功能照侧栏的组归类，不归哪个功能的在通用；
    /// 空了的一类不出，通用一直有，截图开着时截图与录制至少有「截图时」两组。
    /// </summary>
    [TestMethod]
    public void HotKeyKindsFollowTheSidebar()
    {
        Assert.AreEqual(HotKeyKind.General, HotKeyKinds.Of(null));
        Assert.AreEqual(HotKeyKind.Text, HotKeyKinds.Of("clipboard"), "片段那一项跟着打头的剪贴板");
        Assert.AreEqual(HotKeyKind.Text, HotKeyKinds.Of("translate"));
        Assert.AreEqual(HotKeyKind.Capture, HotKeyKinds.Of("screenshot"));
        Assert.AreEqual(HotKeyKind.Capture, HotKeyKinds.Of("record"));
        Assert.AreEqual(HotKeyKind.Plugins, HotKeyKinds.Of("notes"));
        Assert.AreEqual(HotKeyKind.Plugins, HotKeyKinds.Of("keepAwake"));
        Assert.AreEqual(HotKeyKind.Capture, HotKeyKinds.OfItem("hotkeys.shotTools"));
        Assert.AreEqual(HotKeyKind.Capture, HotKeyKinds.OfItem("hotkeys.shotOutput"));
        Assert.AreEqual(HotKeyKind.Capture, HotKeyKinds.OfItem("hotkeys.pinsClose"));
        Assert.AreEqual(HotKeyKind.General, HotKeyKinds.OfItem("hotkeys.blocked"));
        Assert.AreEqual(HotKeyKind.General, HotKeyKinds.OfItem("hotkeys.custom"));

        CollectionAssert.AreEqual(new[] { HotKeyKind.Text, HotKeyKind.General }, HotKeyKinds.Shown(new[] { HotKeyKind.Text }, screenshotOn: false));
        CollectionAssert.AreEqual(new[] { HotKeyKind.Capture, HotKeyKind.General }, HotKeyKinds.Shown(Array.Empty<HotKeyKind>(), screenshotOn: true));
        CollectionAssert.AreEqual(new[] { HotKeyKind.Text, HotKeyKind.Capture, HotKeyKind.Plugins, HotKeyKind.General },
            HotKeyKinds.Shown(new[] { HotKeyKind.Plugins, HotKeyKind.Capture, HotKeyKind.Text }, screenshotOn: false), "先后固定");
    }

    /// <summary>登记了的每一项在设置窗里都有人挂（搜到了点进去才到得了那一行）；快捷键页的直接写成 Anchor("…")。扫源码：挂的地方在 App 工程，单测够不着。</summary>
    [TestMethod]
    public void EveryItemIsAnchoredSomewhere()
    {
        var source = string.Concat(Directory.GetFiles(Path.Combine(L10nTests.WindowsRoot(), "KittyTools", "Settings"), "*.cs")
            .Where(file => !file.EndsWith("SettingsWindow.Find.cs", StringComparison.Ordinal))
            .Select(File.ReadAllText));
        var missing = SettingsIndex.Items.Select(item => item.Id)
            .Where(id => !source.Contains((id.StartsWith("hotkeys.", StringComparison.Ordinal) ? "Anchor(" : string.Empty) + "\"" + id + "\"", StringComparison.Ordinal));
        Assert.AreEqual(string.Empty, string.Join(", ", missing));
    }

    /// <summary>行很多的表分批建（PLAN-v53，mac LauncherCommandsPage.limit）：第一屏先建，剩下的均分，不为最后一行单独排一次版。</summary>
    [TestMethod]
    public void BatchesSpreadTheRest()
    {
        CollectionAssert.AreEqual(new[] { 8, 5, 5, 5, 5, 5, 4 }, SettingsBatches.Rows(37, 8, 5).ToArray());
        CollectionAssert.AreEqual(new[] { 8, 3, 3 }, SettingsBatches.Rows(14, 8, 5).ToArray(), "不是 5 和 1");
        CollectionAssert.AreEqual(new[] { 8 }, SettingsBatches.Rows(8, 8, 5).ToArray());
        CollectionAssert.AreEqual(new[] { 3 }, SettingsBatches.Rows(3, 8, 5).ToArray());
        Assert.AreEqual(0, SettingsBatches.Rows(0, 8, 5).Count);
        for (var total = 0; total < 80; total++)
        {
            var rows = SettingsBatches.Rows(total, 8, 5);
            Assert.AreEqual(total, rows.Sum(), $"{total} 行");
            Assert.IsTrue(rows.Skip(1).All(count => count is >= 1 and <= 5), $"{total} 行");
        }
    }

    /// <summary>读 App 的源码：每一项都挂在页面上、只挂一次（OpenItem / ShowItem 这些直达调用不算）。</summary>
    [TestMethod]
    public void EveryItemIsAnchoredOnce()
    {
        var text = SettingsSource();
        var direct = new Regex(@"(?:OpenItem|ShowItem|ShowSettingsItem)\(\s*""[^""]+""");
        text = direct.Replace(text, string.Empty);
        foreach (var item in SettingsIndex.Items)
        {
            var count = Regex.Matches(text, "\"" + Regex.Escape(item.Id) + "\"").Count;
            Assert.AreEqual(1, count, $"{item.Id} 在 Settings 的源码里出现了 {count} 次");
        }
    }

    [TestMethod]
    public void SearchRanksTitleThenKeywords()
    {
        var pages = SidebarPages;
        // 标题打头的排在前面：「面板位置」三处都是打头，按侧栏页序：剪贴板、启动器
        var hits = SettingsIndex.Matching("面板位置", pages);
        Assert.AreEqual("clipboard.panelPosition", hits[0].Id);
        Assert.AreEqual("launcher.panelPosition", hits[1].Id);
        // 「透镜」：标题里有
        Assert.AreEqual("clipboard.lens", SettingsIndex.Matching("透镜", pages)[0].Id);
        // 只在搜索词里：「OCR」
        Assert.AreEqual("clipboard.ocr", SettingsIndex.Matching("OCR", pages)[0].Id);
        // 标题打头 > 标题里有 > 搜索词里有
        var history = SettingsIndex.Matching("历史", pages);
        Assert.AreEqual(0, SettingsIndex.Rank(history[0], "历史"));
        Assert.IsTrue(history.Zip(history.Skip(1)).All(pair => SettingsIndex.Rank(pair.First, "历史") <= SettingsIndex.Rank(pair.Second, "历史")));
        // 最多 12 条
        Assert.AreEqual(SettingsIndex.ResultLimit, SettingsIndex.Matching("的", pages).Count, "对上的多于 12 条时只列 12 条");
        Assert.AreEqual(3, SettingsIndex.Matching("的", pages, limit: 3).Count);
        // 空的、只有空白的不出
        Assert.AreEqual(0, SettingsIndex.Matching("  ", pages).Count);
        // 侧栏里没有的页（没添加的插件）的行不出
        Assert.IsFalse(SettingsIndex.Matching("屏幕也不熄", pages.Where(page => page != "keepAwake").ToList()).Any());
        // 这会儿没有的行不出
        Assert.IsFalse(SettingsIndex.Matching("显示器", pages, item => item.Id != "notes.deckDisplay").Any(item => item.Id == "notes.deckDisplay"));
    }

    /// <summary>
    /// 英文界面里按英文词搜得到（PLAN-v44 复查：mac 每行一串英文搜索词 search.&lt;id&gt;，原来中文词逐个查表几乎查不到）；
    /// 中文界面里打英文同样认（搜索中英都认）。「语言」那一行的英文是 Language，不是翻译页那组的 Languages。
    /// </summary>
    [TestMethod]
    public void EnglishWordsFindTheRow()
    {
        var cases = new (string Query, string Id)[]
        {
            ("Theme", "general.appearance"), ("Startup", "general.login"), ("lock", "clipboard.autoClear"),
            ("exclude", "clipboard.excludedApps"), ("Youdao", "translate.services"), ("timer", "reminders.list"),
            ("QR", "screenshot.joinLines"), ("Pill", "notes.deckRest"), ("fallback", "launcher.webSearch"),
            // id 和 mac 不一样的、Windows 独有的
            ("Text Expansion", "snippets.expand"), ("Toasts", "general.noticeLength"), ("OneDrive", "general.sync"),
        };
        try
        {
            foreach (var english in new[] { true, false })
            {
                L10n.Start(english ? L10n.English : L10n.Chinese, Array.Empty<string>());
                foreach (var (query, id) in cases)
                {
                    Assert.IsTrue(SettingsIndex.Matching(query, SidebarPages, limit: int.MaxValue).Any(item => item.Id == id), $"{query} → {id}（英文界面：{english}）");
                }
            }

            L10n.Start(L10n.English, Array.Empty<string>());
            var language = SettingsIndex.Find("general.language")!;
            Assert.AreEqual("Language", SettingsIndex.DisplayTitle(language));
            Assert.AreEqual(0, SettingsIndex.Rank(language, "Language"));
            Assert.IsTrue(SettingsIndex.EnglishWords(SettingsIndex.Find("general.appearance")!).Contains("Theme"));
        }
        finally
        {
            L10n.Start(L10n.Chinese, Array.Empty<string>());
        }
    }

    /// <summary>用户照自己的话搜得到（mac usersWordsFindTheRow，PLAN-v54）：格子全关了、左键还开空面板的那位要的是「一键关闭」。</summary>
    [TestMethod]
    public void UsersWordsFindTheTrayRows()
    {
        Assert.AreEqual("general.homeClick", SettingsIndex.Matching("一键关闭", SidebarPages)[0].Id);
        Assert.AreEqual("general.homeClick", SettingsIndex.Matching("左键菜单", SidebarPages)[0].Id);
        Assert.AreEqual("general.iconStyle", SettingsIndex.Matching("剪影", SidebarPages)[0].Id);
        Assert.IsTrue(SettingsIndex.Matching("主界面", SidebarPages).Any(item => item.Id == "general.homeTiles"));
        Assert.AreEqual("通用 › 托盘", SettingsIndex.Location(SettingsIndex.Find("general.homeTiles")!));
    }

    /// <summary>录制那两件（PLAN-v76，mac usersWordsFindTheRow）：嫌 GIF 糊、太大，想要录屏的链接。</summary>
    [TestMethod]
    public void UsersWordsFindTheRecordingRows()
    {
        Assert.AreEqual("record.gifSize", SettingsIndex.Matching("动图", SidebarPages)[0].Id);
        Assert.IsTrue(SettingsIndex.Matching("文件太大", SidebarPages).Any(item => item.Id == "record.gifSize"));
        Assert.IsTrue(SettingsIndex.Matching("录屏上传", SidebarPages).Any(item => item.Id == "screenshot.uploadService"));
    }

    [TestMethod]
    public void SubpageAndAdvancedNamesFindTheirFirstRow()
    {
        Assert.AreEqual("screenshot.history", SettingsIndex.Matching("截图历史", SidebarPages).First(item => item.Page == "screenshot").Id);
        // 「剪贴板 · 高级」的第一行是面板大小（PLAN-v44：透镜挪出来了，同 mac SettingsPlacesTests 换成面板大小）
        Assert.IsTrue(SettingsIndex.Words(SettingsIndex.Find("clipboard.panelSize")!).Contains("高级"));
        Assert.IsFalse(SettingsIndex.Words(SettingsIndex.Find("clipboard.ocr")!).Contains("高级"), "只算第一行");
        Assert.IsTrue(SettingsIndex.PageWords("clipboard").Contains("透镜"), "页的词带上它的行");
    }

    /// <summary>X10：带一节的新功能条目都对得上登记表里同一页的一行（行挪进子页、高级以后标记跟着走、推进行 / 「高级」也挂）。</summary>
    [TestMethod]
    public void WhatsNewSectionsMatchRows()
    {
        foreach (var entry in WhatsNew.Entries.Where(entry => entry.Section is not null && entry.Page is not null))
        {
            Assert.IsTrue(SettingsIndex.Items.Any(item => item.Page == entry.Page && item.Title == entry.Section) ||
                          SettingsIndex.Subpages.Any(subpage => subpage.Page == entry.Page && subpage.Title == entry.Section),
                $"新功能 {entry.Id} 的「{entry.Section}」不在 {entry.Page} 的登记表里");
        }
    }

    [TestMethod]
    public void Locations()
    {
        Assert.AreEqual("剪贴板 · 高级", SettingsIndex.Location(SettingsIndex.Find("clipboard.panelSize")!));
        Assert.AreEqual("截图 › 截图历史", SettingsIndex.Location(SettingsIndex.Find("screenshot.historyDays")!));
        Assert.AreEqual("剪贴板", SettingsIndex.Location(SettingsIndex.Find("clipboard.pastePlain")!));
        // PLAN-v53
        Assert.AreEqual("截图 › 框选与截取", SettingsIndex.Location(SettingsIndex.Find("screenshot.corners")!));
        Assert.AreEqual("翻译 › 翻译服务", SettingsIndex.Location(SettingsIndex.Find("translate.services")!));
        Assert.AreEqual("截图 · 高级", SettingsIndex.Location(SettingsIndex.Find("screenshot.jpeg")!));
        Assert.AreEqual("scripts", SettingsIndex.Parent("launcher", "script-guide"));
        Assert.IsNull(SettingsIndex.Parent("translate", "history"));
    }

    [TestMethod]
    public void ResetTakesOnlyChangedKeys()
    {
        var current = new Dictionary<string, SettingValue>
        {
            ["A"] = SettingValue.Of(true), ["B"] = SettingValue.Of("top"), ["C"] = SettingValue.Of(30L),
        };
        var defaults = new Dictionary<string, SettingValue>
        {
            ["A"] = SettingValue.Of(false), ["B"] = SettingValue.Of("top"), ["C"] = SettingValue.Of(7L),
        };
        var changed = SettingsReset.Changed(new[] { "A", "B", "C", "Unknown" }, key => current.GetValueOrDefault(key), key => defaults.GetValueOrDefault(key));
        CollectionAssert.AreEqual(new[] { "A", "C" }, changed.Select(entry => entry.Key).ToList(), "没改过的、没接上的不算");
        // 写回默认之后再算一遍：一个都没有（按钮灰着）
        foreach (var (key, _) in changed)
        {
            current[key] = defaults[key];
        }

        Assert.AreEqual(0, SettingsReset.Changed(new[] { "A", "B", "C" }, key => current.GetValueOrDefault(key), key => defaults.GetValueOrDefault(key)).Count);
        // 撤销：原样写回，逐键和原来一样
        foreach (var (key, value) in changed)
        {
            current[key] = value;
        }

        Assert.AreEqual(SettingValue.Of(true), current["A"]);
        Assert.AreEqual(SettingValue.Of(30L), current["C"]);
    }

    [TestMethod]
    public void AutoClearReadsAndWritesOnlyChangedKey()
    {
        foreach (var quit in new[] { false, true })
        {
            foreach (var locked in new[] { false, true })
            {
                var index = AutoClearChoice.Index(quit, locked);
                Assert.AreEqual(quit, index is 1 or 3);
                Assert.AreEqual(locked, index is 2 or 3);
                for (var next = 0; next < AutoClearChoice.Titles.Length; next++)
                {
                    var (q, l) = AutoClearChoice.Writes(quit, locked, next);
                    var newQuit = q ?? quit;
                    var newLock = l ?? locked;
                    Assert.AreEqual(next, AutoClearChoice.Index(newQuit, newLock), $"{quit}/{locked} → {next}");
                    Assert.IsTrue(q is null || q != quit, "没变的不写");
                    Assert.IsTrue(l is null || l != locked, "没变的不写");
                }
            }
        }
    }

    /// <summary>PLAN-v44 复查 B6：剪贴板保留天数不在档位上的规整到往上最近的一档，超过一年算永久（同 mac Prefs 迁移）。</summary>
    [TestMethod]
    public void RetentionSnapsToNextChoice()
    {
        foreach (var days in RetentionChoice.Days)
        {
            Assert.AreEqual(days, RetentionChoice.Normalize(days), "档位上的不动");
        }

        Assert.AreEqual(7, RetentionChoice.Normalize(3));
        Assert.AreEqual(30, RetentionChoice.Normalize(14));
        Assert.AreEqual(365, RetentionChoice.Normalize(200));
        Assert.AreEqual(0, RetentionChoice.Normalize(400), "超过一年算永久");
        Assert.AreEqual(1, RetentionChoice.Normalize(-5));
    }

    [TestMethod]
    public void ElementChoiceLeavesWebKeyWhenOff()
    {
        Assert.AreEqual(0, ElementChoice.Index(false, true), "窗口里的关着一律算关");
        foreach (var finds in new[] { false, true })
        {
            foreach (var web in new[] { false, true })
            {
                for (var next = 0; next < ElementChoice.Titles.Length; next++)
                {
                    var (f, w) = ElementChoice.Writes(finds, web, next);
                    Assert.AreEqual(next, ElementChoice.Index(f ?? finds, w ?? web), $"{finds}/{web} → {next}");
                    Assert.IsTrue(f is null || f != finds);
                    Assert.IsTrue(w is null || w != web);
                    if (next == 0)
                    {
                        Assert.IsNull(w, "选「关」不动网页那个键");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void WordVoiceHasFourChoices()
    {
        foreach (var recording in new[] { false, true })
        {
            foreach (var accent in new[] { "us", "uk" })
            {
                var index = WordVoiceChoice.Index(recording, accent);
                Assert.AreEqual(recording, index < 2);
                Assert.AreEqual(accent == "uk", index % 2 == 1);
                for (var next = 0; next < WordVoiceChoice.Titles.Length; next++)
                {
                    var (r, a) = WordVoiceChoice.Writes(recording, accent, next);
                    Assert.AreEqual(next, WordVoiceChoice.Index(r ?? recording, a ?? accent), $"{recording}/{accent} → {next}");
                    Assert.IsTrue(r is null || r != recording);
                    Assert.IsTrue(a is null || a != accent);
                }
            }
        }
    }

    [TestMethod]
    public void PushRowValues()
    {
        var now = new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9));
        Assert.AreEqual(new SettingsSummary.RowValue("关"), SettingsSummary.Sync(false, "idle", 0, now));
        Assert.AreEqual(new SettingsSummary.RowValue("停了", true), SettingsSummary.Sync(true, "stopped", 0, now));
        Assert.AreEqual(new SettingsSummary.RowValue("等你确认", true), SettingsSummary.Sync(true, "confirm", 0, now));
        Assert.AreEqual(new SettingsSummary.RowValue("正在同步…"), SettingsSummary.Sync(true, "syncing", 0, now));
        Assert.AreEqual("12 分钟前", SettingsSummary.Sync(true, "idle", now.AddMinutes(-12).ToUnixTimeMilliseconds(), now).Text);
        Assert.AreEqual("昨天", SettingsSummary.Ago(now.AddDays(-1), now));
        Assert.AreEqual("11月3日", SettingsSummary.Ago(new DateTimeOffset(2026, 11, 3, 8, 0, 0, now.Offset), now));

        var today = new DateTime(2026, 11, 27, 9, 30, 0);
        Assert.AreEqual("今天 09:12", SettingsSummary.Backup(true, today.Date.AddHours(9).AddMinutes(12), false, today).Text);
        Assert.AreEqual("自动备份关着", SettingsSummary.Backup(false, null, true, today).Text);
        Assert.AreEqual(new SettingsSummary.RowValue("没备成", true), SettingsSummary.Backup(true, today, true, today));

        Assert.AreEqual("30 天 · 2 GB", SettingsSummary.ShotHistory(true, 30, 2048).Text);
        Assert.AreEqual("一直留着 · 不限", SettingsSummary.ShotHistory(true, 0, 0).Text);
        Assert.AreEqual("关", SettingsSummary.ShotHistory(false, 30, 2048).Text);
        Assert.AreEqual("最多 5000 条", SettingsSummary.TranslateHistory(true, 5000).Text);
        Assert.AreEqual("不限", SettingsSummary.TranslateHistory(true, 0).Text);
        Assert.AreEqual("词典 · 真人英音", SettingsSummary.Lookup(true, 1).Text);
        Assert.AreEqual(new SettingsSummary.RowValue("2 个有问题", true), SettingsSummary.Scripts(true, 5, 2));
        Assert.AreEqual("开着 · 左边", SettingsSummary.Deck(true, "left").Text);
        Assert.AreEqual("关", SettingsSummary.Deck(false, "left").Text);
        // PLAN-v53，mac SettingsListTests.translateServicesValue
        var none = Array.Empty<string>();
        Assert.AreEqual(new SettingsSummary.RowValue("智谱、DeepL"), SettingsSummary.Services(new[] { "智谱", "DeepL" }, none));
        Assert.AreEqual(new SettingsSummary.RowValue("智谱、DeepL、有道 等 4 个"), SettingsSummary.Services(new[] { "智谱", "DeepL", "有道", "Google" }, none));
        Assert.AreEqual(new SettingsSummary.RowValue("一个都没开", true), SettingsSummary.Services(none, none));
        Assert.AreEqual(new SettingsSummary.RowValue("DeepL 缺配置", true), SettingsSummary.Services(new[] { "智谱", "DeepL" }, new[] { "DeepL" }));
        Assert.AreEqual(new SettingsSummary.RowValue("2 个服务缺配置", true), SettingsSummary.Services(new[] { "智谱", "DeepL", "Google" }, new[] { "DeepL", "Google" }));
        Assert.AreEqual("圆角 8 点 · 工具栏靠右", SettingsSummary.Capture(8, "right").Text);
        Assert.AreEqual("直角 · 工具栏居中", SettingsSummary.Capture(0, "center").Text);
        // 行尾的字不超过 10 个（中文）
        foreach (var value in new[] { SettingsSummary.Lookup(true, 3), SettingsSummary.ShotHistory(true, 0, 0), SettingsSummary.Sync(true, "confirm", 0, now) })
        {
            Assert.IsTrue(value.Text.Length <= 10, value.Text);
        }
    }

    /// <summary>设置窗的全部源码（SettingsWindow.Find.cs 是落到哪一行的那几条规则，不是页面上的行，不算）。</summary>
    private static string SettingsSource()
        => string.Join("\n", Directory.GetFiles(SettingsFolder(), "*.cs")
            .Where(path => Path.GetFileName(path) != "SettingsWindow.Find.cs")
            .Select(File.ReadAllText));

    private static string SettingsFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "KittyTools", "Settings");
            if (File.Exists(Path.Combine(candidate, "SettingsWindow.cs")))
            {
                return candidate;
            }
        }

        throw new AssertFailedException("找不到 KittyTools/Settings");
    }
}
