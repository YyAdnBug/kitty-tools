// PLAN-v29 第 9 批（通用、设置、关于，G1–G10）：提示停多久和全屏时藏不藏（mac IslandOptionsTests.errorsAndExplainedWarningsStayLonger、
// pinnedReminderNeverHidesInFullScreen，a200851e）、新装的几项（mac LocalizationTests.seedsTranslateLanguagesOnNewInstall、
// BrowsersTests.seedsNewInstallDefaults，ed4e96ca）、闪退记录读回来（Windows 自己的 crash-*.log 格式，mac CrashReportTests 的口径）、
// 「提示」三行登记、同步、恢复默认。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV29GeneralTests
{
    /// <summary>一条提示停多久（mac 产品体检 D4）：出错 6 秒（原来不带按钮 3）、带说明的警告 4（原来 2）；别的照旧。期望值照搬 mac。</summary>
    [TestMethod]
    public void ErrorsAndExplainedWarningsStayLonger()
    {
        Assert.AreEqual(6, NoticeRules.Dwell(error: true, warning: false, hasDetail: false, hasActions: false));
        Assert.AreEqual(6, NoticeRules.Dwell(error: true, warning: false, hasDetail: true, hasActions: true));
        Assert.AreEqual(4, NoticeRules.Dwell(error: false, warning: true, hasDetail: true, hasActions: false));
        Assert.AreEqual(1.4, NoticeRules.Dwell(error: false, warning: true, hasDetail: false, hasActions: false));
        Assert.AreEqual(6, NoticeRules.Dwell(error: false, warning: true, hasDetail: true, hasActions: true));
        Assert.AreEqual(2, NoticeRules.Dwell(error: false, warning: false, hasDetail: true, hasActions: false));
        Assert.AreEqual(1.4, NoticeRules.Dwell(error: false, warning: false, hasDetail: false, hasActions: false));
        Assert.AreEqual(6, NoticeRules.Dwell(error: false, warning: false, hasDetail: false, hasActions: true));
    }

    /// <summary>「提示停多久」三档乘在上面（mac DwellLength.scale）；进行中的 60 秒兜底不乘；认不出的按标准。</summary>
    [TestMethod]
    public void NoticeLengthScalesEverythingButProgress()
    {
        CollectionAssert.AreEqual(new[] { "short", "standard", "long" }, NoticeRules.Lengths);
        Assert.AreEqual(0.6, NoticeRules.Scale("short"));
        Assert.AreEqual(1, NoticeRules.Scale("standard"));
        Assert.AreEqual(1.8, NoticeRules.Scale("long"));
        Assert.AreEqual(1, NoticeRules.Scale(null));
        Assert.AreEqual(1, NoticeRules.Scale("medium"));
        Assert.AreEqual(6 * 1.8, NoticeRules.Seconds(false, error: true, warning: false, hasDetail: false, hasActions: false, length: "long"), 1e-9);
        Assert.AreEqual(1.4 * 0.6, NoticeRules.Seconds(false, error: false, warning: false, hasDetail: false, hasActions: false, length: "short"), 1e-9);
        foreach (var length in NoticeRules.Lengths)
        {
            Assert.AreEqual(60, NoticeRules.Seconds(true, error: false, warning: false, hasDetail: true, hasActions: true, length: length));
        }
    }

    /// <summary>
    /// 全屏时藏不藏（mac pinnedReminderNeverHidesInFullScreen 的 Windows 版：岛的屏换成提示所在的那块屏、全屏的屏换成前台窗口盖不盖满它）。
    /// </summary>
    [TestMethod]
    public void HidesOnlyOnTheFullScreenScreenAndNeverForPins()
    {
        var main = new WorkArea(0, 0, 2560, 1440);
        var external = new WorkArea(2560, 0, 4480, 1080);
        // 前台盖满提示所在的那块屏：藏——主屏、外接屏都一样（mac 产品体检 D4：原来只认刘海屏）
        Assert.IsTrue(NoticeRules.HidesInFullScreen(true, main, main, pinned: false));
        Assert.IsTrue(NoticeRules.HidesInFullScreen(true, external, external, pinned: false));
        // 游戏的窗口比屏还大一圈也算
        Assert.IsTrue(NoticeRules.HidesInFullScreen(true, new WorkArea(-8, -8, 2568, 1448), main, pinned: false));
        // 挂着的提醒照常（issue #51）；开关关着照常
        Assert.IsFalse(NoticeRules.HidesInFullScreen(true, main, main, pinned: true));
        Assert.IsFalse(NoticeRules.HidesInFullScreen(false, main, main, pinned: false));
        // 全屏的是别的屏、前台是桌面 / 我们自己（null）、最大化的窗口只到任务栏上沿：照常
        Assert.IsFalse(NoticeRules.HidesInFullScreen(true, external, main, pinned: false));
        Assert.IsFalse(NoticeRules.HidesInFullScreen(true, null, main, pinned: false));
        Assert.IsFalse(NoticeRules.HidesInFullScreen(true, new WorkArea(0, 0, 2560, 1392), main, pinned: false));
    }

    /// <summary>「提示」三行：登记在通用页外面、键和 mac 互认、通用 · 高级的恢复默认不再管它。</summary>
    [TestMethod]
    public void NoticeRowsLiveOnTheGeneralPage()
    {
        foreach (var id in new[] { "general.noticeLength", "general.hidesInFullScreen", "general.hidesFromCapture" })
        {
            var item = SettingsIndex.Find(id);
            Assert.IsNotNull(item, id);
            Assert.AreEqual("general", item.Page, id);
            Assert.IsNull(item.Sub, id);
        }

        Assert.AreEqual("NoticeLength", SettingsSyncMap.FindShared("pref:islandNoticeLength")!.Field);
        Assert.AreEqual("NoticeHidesInFullScreen", SettingsSyncMap.FindShared("pref:islandHidesInFullScreen")!.Field);
        Assert.AreEqual("NoticeHidesFromCapture", SettingsSyncMap.FindShared("pref:islandHidesFromCapture")!.Field);
        // 「提示显示在」2026-12-30 删了：旧版本发来的当不认识的键
        Assert.IsNull(SettingsIndex.Find("general.notice"));
        Assert.IsNull(SettingsSyncMap.FindShared("pref:NoticePosition"));
        Assert.IsNull(SettingsSyncMap.FindWindows("pref:NoticePosition"));
        // 停多久只收认得的三档
        var length = SettingsSyncMap.FindShared("pref:islandNoticeLength")!;
        Assert.IsNotNull(length.Incoming(SettingValue.Of("long").Encode()));
        Assert.IsNull(length.Incoming(SettingValue.Of("forever").Encode()));
        CollectionAssert.AreEqual(new[] { "PanelSqueezeEntrance" }, SettingsIndex.ResetKeys("general", SettingsIndex.Advanced));
    }

    /// <summary>
    /// 新装翻译语言（mac seedsTranslateLanguagesOnNewInstall，期望值照搬）：第一语言跟系统语言列表里最靠前、支持的那一种，第二语言英语
    /// （第一语言是英语时简体中文）；推出来就是默认值、一种都不支持的不写（null）。
    /// </summary>
    [TestMethod]
    public void SeedsTranslateLanguagesFromSystem()
    {
        string?[] Pair(params string[] system)
            => NewInstallDefaults.TranslateLanguages(system) is { } pair ? new[] { pair.First, pair.Second } : new string?[] { null, null };

        // 简体中文（不管后面有没有英语）：就是默认值，不写
        Assert.IsNull(NewInstallDefaults.TranslateLanguages(new[] { "zh-Hans-CN", "en-CN" }));
        Assert.IsNull(NewInstallDefaults.TranslateLanguages(new[] { "zh-Hans-CN" }));
        Assert.IsNull(NewInstallDefaults.TranslateLanguages(new[] { "zh-CN" }), "Windows 的写法常不带书写体");
        // 繁体：写明的书写体、按地区补的都算
        CollectionAssert.AreEqual(new[] { "zh-Hant", "en" }, Pair("zh-Hant-TW"));
        CollectionAssert.AreEqual(new[] { "zh-Hant", "en" }, Pair("zh-HK", "en-HK"));
        CollectionAssert.AreEqual(new[] { "zh-Hant", "en" }, Pair("zh-TW"));
        // 英语：第二语言简体中文
        CollectionAssert.AreEqual(new[] { "en", "zh-Hans" }, Pair("en-CN", "zh-Hans-CN"));
        CollectionAssert.AreEqual(new[] { "en", "zh-Hans" }, Pair("en-US"));
        // 德语、德语 + 英语、日语 + 英语：第一语言是它，第二语言英语
        CollectionAssert.AreEqual(new[] { "de", "en" }, Pair("de-DE"));
        CollectionAssert.AreEqual(new[] { "de", "en" }, Pair("de-DE", "en-US"));
        CollectionAssert.AreEqual(new[] { "ja", "en" }, Pair("ja-JP", "en-US"));
        // 每种支持的语言自己的代号都认得回来；旧写法、no、nn 归过去
        foreach (var lang in Enum.GetValues<Lang>())
        {
            Assert.AreEqual(lang, NewInstallDefaults.SystemLanguage(lang.Code()), lang.Code());
        }

        CollectionAssert.AreEqual(new[] { "nb", "en" }, Pair("no-NO"));
        CollectionAssert.AreEqual(new[] { "nb", "en" }, Pair("nn-NO"));
        // 粤语按书写体：繁体是繁体中文；简体是简体中文（= 默认值，不写）
        CollectionAssert.AreEqual(new[] { "zh-Hant", "en" }, Pair("yue-Hant-HK"));
        Assert.AreEqual(Lang.ZhHans, NewInstallDefaults.SystemLanguage("yue-Hans-CN"));
        Assert.IsNull(NewInstallDefaults.TranslateLanguages(new[] { "yue-Hans-CN", "en-US" }));
        CollectionAssert.AreEqual(new[] { "id", "en" }, Pair("in-ID"));
        // 系统第一语言不支持：跳过它看下一种；一种都不支持就不写
        CollectionAssert.AreEqual(new[] { "es", "en" }, Pair("ca-ES", "es-ES"));
        Assert.IsNull(NewInstallDefaults.TranslateLanguages(new[] { "ca-ES" }));
        Assert.IsNull(NewInstallDefaults.TranslateLanguages(Array.Empty<string>()));
        Assert.IsNull(NewInstallDefaults.SystemLanguage(""));
    }

    /// <summary>
    /// 新装书签（mac seedsNewInstallDefaults 的书签那半，换成 Windows 的表和默认 Edge + Chrome）：Chrome + 默认浏览器那一家、按表的顺序；
    /// 推出来就是默认（Edge 是默认浏览器）、认不出的不写。
    /// </summary>
    [TestMethod]
    public void SeedsBookmarksForTheDefaultBrowser()
    {
        var table = new[] { "edge", "chrome", "firefox", "brave", "vivaldi", "opera" };
        var registered = new[] { "edge", "chrome" };
        Assert.IsNull(NewInstallDefaults.BookmarkBrowsers("edge", table, registered), "默认浏览器是 Edge：和默认一样，不写");
        CollectionAssert.AreEqual(new[] { "chrome", "firefox" }, NewInstallDefaults.BookmarkBrowsers("firefox", table, registered));
        CollectionAssert.AreEqual(new[] { "chrome", "brave" }, NewInstallDefaults.BookmarkBrowsers("brave", table, registered));
        CollectionAssert.AreEqual(new[] { "chrome" }, NewInstallDefaults.BookmarkBrowsers("chrome", table, registered), "默认就是 Chrome：只开 Chrome");
        Assert.IsNull(NewInstallDefaults.BookmarkBrowsers(null, table, registered));
        Assert.IsNull(NewInstallDefaults.BookmarkBrowsers("arc", table, registered));
        // 这两个是常量（MSTEST0032）；留着是为了有人改新装的保留天数、截图翻译的那一项时这里先红。
#pragma warning disable MSTEST0032
        Assert.AreEqual(30, NewInstallDefaults.ClipboardRetentionDays);
        Assert.IsTrue(NewInstallDefaults.TranslateScreenshotOverlay);
#pragma warning restore MSTEST0032

        // 注册表里的 ProgId → 表里那一家
        Assert.AreEqual("edge", NewInstallDefaults.BrowserFromProgId("MSEdgeHTM"));
        Assert.AreEqual("chrome", NewInstallDefaults.BrowserFromProgId("ChromeHTML"));
        Assert.AreEqual("firefox", NewInstallDefaults.BrowserFromProgId("FirefoxURL-308046B0AF4A39CB"));
        Assert.AreEqual("brave", NewInstallDefaults.BrowserFromProgId("BraveHTML"));
        Assert.AreEqual("vivaldi", NewInstallDefaults.BrowserFromProgId("VivaldiHTM.KUTQU6ENG3LTNR4RNHVXYSWHGI"));
        Assert.AreEqual("opera", NewInstallDefaults.BrowserFromProgId("OperaStable"));
        Assert.IsNull(NewInstallDefaults.BrowserFromProgId("MSEdgeBHTML"), "测试版的数据目录不在表里");
        Assert.IsNull(NewInstallDefaults.BrowserFromProgId("IE.HTTPS"));
        Assert.IsNull(NewInstallDefaults.BrowserFromProgId(null));
    }

    /// <summary>新装默认开的功能（mac A5）：录制也开；插件不在里面。</summary>
    [TestMethod]
    public void NewInstallTurnsRecordingOn()
    {
        var seeded = SettingsSidebar.SeedNewInstall(new[] { "clipboard", "snippets", "launcher", "translate", "screenshot", "recording", "notes", "reminders", "statusScreen" }, null);
        // 片段 PLAN-v48 起是插件（mac 0.12.0 d10dcf0d）：新装明写成关
        CollectionAssert.AreEquivalent(new[] { "clipboard", "launcher", "translate", "screenshot", "recording" },
            seeded.Where(pair => pair.Value).Select(pair => pair.Key).ToArray());
    }

    private const string CrashSample = """
        time: 2026-12-06T21:03:11.0000000+08:00
        stage: xaml
        version: 0.6.0
        os: Microsoft Windows NT 10.0.26100.0
        exception: System.NullReferenceException
        stack:
           at KittyTools.ClipboardPanel.OnSelect(Int32 index) in C:\Users\someone\src\kitty-tools\windows\KittyTools\Clipboard\ClipboardPanel.cs:line 812
           at KittyTools.ClipboardPanel.<>c__DisplayClass12_0.<Build>b__3(Object _, RoutedEventArgs _) in C:\Users\someone\src\ClipboardPanel.cs:line 240
        --- End of stack trace from previous location ---
           at KittyTools.OverlayHost.Show() + 0x1c
           at KittyTools.Frame3()
           at KittyTools.Frame4()
           at KittyTools.Frame5()
           at KittyTools.Frame6()
           at KittyTools.Frame7()
           at KittyTools.Frame8()
           at KittyTools.Frame9()
           at KittyTools.Frame10()
           at KittyTools.Frame11()
        message: Object reference not set to an instance of an object.
           at C:\Users\someone\secret.txt
        """;

    /// <summary>闪退记录读回来（PLAN-v29 G6）：异常类型、版本、前 10 帧（序号 + 方法，去掉源文件路径和行号，AOT 的偏移照留），message 不读。</summary>
    [TestMethod]
    public void ReadsCrashLogWithoutPaths()
    {
        var crash = CrashLogText.Parse(CrashSample);
        Assert.IsNotNull(crash);
        Assert.AreEqual("System.NullReferenceException", crash.Exception);
        Assert.AreEqual("0.6.0", crash.Version);
        Assert.AreEqual(CrashLogText.MaxFrames, crash.Frames.Count);
        Assert.AreEqual("0  KittyTools.ClipboardPanel.OnSelect(Int32 index)", crash.Frames[0]);
        Assert.AreEqual("2  KittyTools.OverlayHost.Show() + 0x1c", crash.Frames[2]);
        Assert.AreEqual("9  KittyTools.Frame9()", crash.Frames[9]);
        Assert.IsFalse(crash.Frames.Any(frame => frame.Contains(@"C:\") || frame.Contains("someone") || frame.Contains("line ")), "不带路径");
        Assert.IsFalse(crash.Frames.Any(frame => frame.Contains("End of stack trace")));

        // 进反馈页：+ 编成 %2B，没有路径
        var url = FeedbackLink.IssueUrl("0.6.1", "版本：Kitty Tools 0.6.1", crash);
        var decoded = Uri.UnescapeDataString(url);
        StringAssert.Contains(decoded, "闪退：System.NullReferenceException，版本 0.6.0");
        Assert.IsFalse(decoded.Contains("someone") || decoded.Contains("Object reference"), "路径、message 不进反馈页");

        // 更新走 GitCode 时「拷贝崩溃信息」拷的那一段（mac crashText，5e563b04 U5）：标题、空一行、同一份正文，帧不砍
        var text = FeedbackLink.CrashText("0.6.1", "版本：Kitty Tools 0.6.1", crash);
        Assert.IsTrue(text.StartsWith("[Windows 0.6.1] System.NullReferenceException\n\n版本：Kitty Tools 0.6.1\n\n", StringComparison.Ordinal), text);
        Assert.IsTrue(crash.Frames.All(frame => text.Contains(frame, StringComparison.Ordinal)), "帧一条不少");
        StringAssert.Contains(text, "闪退：System.NullReferenceException，版本 0.6.0");
        Assert.IsFalse(text.Contains("someone") || text.Contains("Object reference"), "路径、message 不拷");
        StringAssert.StartsWith(FeedbackLink.CrashText("0.6.1", "环境", null), "[Windows 0.6.1] \n\n环境\n\n");
    }

    [TestMethod]
    public void CrashFramesAreCutAt140()
    {
        var name = "KittyTools." + new string('A', 300) + "()";
        var crash = CrashLogText.Parse($"exception: System.InvalidOperationException\nversion: 0.5.0.0\nstack:\n   at {name}\n")!;
        Assert.AreEqual(CrashLogText.MaxFrameLength, crash.Frames[0].Length);
        Assert.IsTrue(crash.Frames[0].EndsWith('…'));
        Assert.AreEqual("0.5.0", crash.Version, "旧记录四段的版本按三段写");
    }

    /// <summary>旧写法（message 在调用栈前面）照样读；说明里像「exception:」的行顶不掉真的那一行；不是闪退记录的给 null。</summary>
    [TestMethod]
    public void ReadsOldCrashLogsAndRejectsOthers()
    {
        var old = "time: x\nstage: task\nversion: 0.4.0.0\nos: y\nexception: System.IO.IOException\nmessage: exception: Fake\n" +
                  "stack:\r\n   at KittyTools.Storage.Save() in D:\\a\\b.cs:line 3\r\n";
        var crash = CrashLogText.Parse(old)!;
        Assert.AreEqual("System.IO.IOException", crash.Exception);
        Assert.AreEqual("0.4.0", crash.Version);
        CollectionAssert.AreEqual(new[] { "0  KittyTools.Storage.Save()" }, crash.Frames.ToArray());

        Assert.IsNull(CrashLogText.Parse("exception: (null)\nstack:\n"));
        Assert.IsNull(CrashLogText.Parse("随便一段字"));
        Assert.AreEqual(0, CrashLogText.Parse("exception: System.Exception\nstack:\n")!.Frames.Count);
        Assert.AreEqual("?", CrashLogText.Parse("exception: System.Exception\n")!.Version);
    }
}
