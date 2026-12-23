// PLAN-v48（剪贴板面板跟上 mac 0.12.0、片段改成插件）的纯函数。期望值照 mac：ClipShelfTests（3c77e725 开着范围标签时的断言）、
// ClipRowTests / StyleTests 里行尾时间那几条（19290123）、HomeTests 和 SettingsListTests（d10dcf0d）。审查方在 Mac 上写的，没跑过。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV48Tests
{
    // ---- 列表样式的范围标签

    /// <summary>
    /// 搜索线右边的标签和输入框怎么分：搜索线 720 去掉左右 18 和线头 32 剩 652，分法同卡片样式的顶栏（mac ClipShelfView.middle）——
    /// 输入框留够 260，从后往前收收藏夹；拖到最窄时整组收成一个按钮。
    /// </summary>
    [TestMethod]
    public void ListTabsShareTheSearchLine()
    {
        Assert.AreEqual(652.0, ClipShelfLayout.ListRoom(720));
        var groups = new HashSet<int> { 2, 3 };
        var widths = new double[] { 70, 70, 90, 90, 70 };
        var usual = ClipShelfLayout.Middle(ClipShelfLayout.ListRoom(720), widths, groups);
        CollectionAssert.AreEqual(new[] { 0, 1, 4 }, usual.Shown.ToArray());
        Assert.IsTrue(usual.More);
        Assert.AreEqual(350.0, usual.Search);
        // 没有收藏夹：三个都摆得下
        var plain = ClipShelfLayout.Middle(ClipShelfLayout.ListRoom(720), new double[] { 70, 70, 70 }, new HashSet<int>());
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, plain.Shown.ToArray());
        Assert.IsFalse(plain.More);
        Assert.AreEqual(422.0, plain.Search);
        // 拖到 600：收了收藏夹还不到 260，整组收成一个写着当前标签的按钮
        var narrow = ClipShelfLayout.Middle(ClipShelfLayout.ListRoom(600), widths, groups, current: 1);
        Assert.AreEqual(0, narrow.Shown.Count);
        Assert.IsTrue(narrow.More);
    }

    // ---- 行右边只写时间

    /// <summary>期望值照 mac ContentFormTests 的 shortTime：现在是 2026-09-25 14:30。</summary>
    [TestMethod]
    public void ShortTimesLikeMac()
    {
        var now = Local(2026, 9, 25, 14, 30);
        Assert.AreEqual("刚刚", ClipTime.Short(now.AddSeconds(-3), now));
        // 比现在还晚（别的电脑钟快）也是「刚刚」
        Assert.AreEqual("刚刚", ClipTime.Short(now.AddSeconds(100), now));
        Assert.AreEqual("30秒", ClipTime.Short(now.AddSeconds(-30), now));
        // 去掉零头：59 分 40 秒不进成 60 分钟
        Assert.AreEqual("59分钟", ClipTime.Short(now.AddSeconds(-(59 * 60 + 40)), now));
        Assert.AreEqual("09:05", ClipTime.Short(Local(2026, 9, 25, 9, 5), now));
        Assert.AreEqual("昨天", ClipTime.Short(Local(2026, 9, 24, 23, 0), now));
        Assert.AreEqual("9月23日", ClipTime.Short(Local(2026, 9, 23, 12, 0), now));
        Assert.AreEqual("2025年12月31日", ClipTime.Short(Local(2025, 12, 31, 12, 0), now));
        // 刚过午夜：先看隔了多久再看日子
        Assert.AreEqual("15分钟", ClipTime.Short(Local(2026, 9, 24, 23, 50), Local(2026, 9, 25, 0, 5)));
    }

    private static DateTimeOffset Local(int year, int month, int day, int hour, int minute)
        => new(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Local));

    /// <summary>来源只说一次：左边看得到来源的图标就不写名字（期望值照 mac namesSource 那几条）。</summary>
    [TestMethod]
    public void NamesTheSourceOnlyWithoutItsIcon()
    {
        Assert.IsTrue(ClipLens.NamesSource(null, "画图", ClipKind.Text, ContentForm.Color, picture: false, hasIcon: true), "颜色的左边是色块");
        Assert.IsFalse(ClipLens.NamesSource(null, "Edge", ClipKind.Text, null, picture: false, hasIcon: true));
        Assert.IsTrue(ClipLens.NamesSource(null, "Edge", ClipKind.Text, null, picture: false, hasIcon: false), "程序删了、别的电脑上复制的");
        Assert.IsTrue(ClipLens.NamesSource(null, "画图", ClipKind.Image, null, picture: false, hasIcon: true), "左边是缩略图");
        Assert.IsFalse(ClipLens.NamesSource(null, "画图", ClipKind.Image, null, picture: true, hasIcon: true), "图另占一格，左边是来源图标");
        Assert.IsFalse(ClipLens.NamesSource("客户地址", "Edge", ClipKind.Text, null, picture: false, hasIcon: false), "有备注只写备注");
        Assert.IsFalse(ClipLens.NamesSource(null, null, ClipKind.Text, null, picture: false, hasIcon: false));
    }

    /// <summary>右侧只有时间时标题列多 128：同 mac 的 352 / 480，字宽按 14 号算（mac 13 号是 36 个字，这里 34 个）。</summary>
    [TestMethod]
    public void OnlyTheTimeLeavesMoreRoomForTheTitle()
    {
        static double Measure(string text) => text.Length * 14.0;
        Assert.AreEqual(352.0, ClipLens.TitleRoom(onlyTime: false));
        Assert.AreEqual(480.0, ClipLens.TitleRoom(onlyTime: true));
        Assert.IsTrue(ClipLens.ShowsWholeText(new string('字', 34), false, false, false, onlyTime: true, Measure));
        Assert.IsFalse(ClipLens.ShowsWholeText(new string('字', 35), false, false, false, onlyTime: true, Measure));
        Assert.IsFalse(ClipLens.ShowsWholeText(new string('字', 26), false, false, false, onlyTime: false, Measure));
    }

    // ---- 图片行选中时在原地长大

    /// <summary>图片行展开：行头是上面 8 + 108 高的图，没有正文区，一共 146（比没展开的 64 多 82，盖在透镜预留 158 里）。</summary>
    [TestMethod]
    public void PictureRowsGrowInPlace()
    {
        Assert.AreEqual(116.0, ClipLens.HeadOf(ClipKind.Image, imageRows: true));
        Assert.AreEqual(40.0, ClipLens.HeadOf(ClipKind.Image, imageRows: false));
        Assert.AreEqual(40.0, ClipLens.HeadOf(ClipKind.Text, imageRows: true));
        Assert.AreEqual(0.0, ClipLens.BodyHeight(ClipKind.Image, null, null, false, imageRows: true));
        Assert.AreEqual(146.0, ClipLens.Height(ClipKind.Image, null, null, false, imageRows: true));
        Assert.AreEqual(178.0, ClipLens.Height(ClipKind.Image, null, null, false));
        Assert.IsTrue(ClipLens.Height(ClipKind.Image, null, null, false, imageRows: true) - ClipLens.ImageRow <= ClipLens.Reserve);
        // 窗口的高按每行的高累加：三行里一张图多 24
        Assert.AreEqual(PanelMetrics.ClipboardHeightFor(3, 1) + 24, PanelMetrics.ClipboardHeightFor(3, 1, taller: 24));
    }

    // ---- 放大预览

    /// <summary>期望值照 mac quickLookSizeFollowsImageRatio（1512 × 876 可见区的 90%、屏幕倍率 2）：识别文字那一段是标题和间距 30 + 文字区 140。</summary>
    [TestMethod]
    public void QuickLookSizesLikeMac()
    {
        static (double Width, double Height) Size(int width, int height, bool ocr)
            => ClipPreviewRules.QuickLookSize(ClipKind.Image, null, null, width, height, ocr, 0, 1360, 788, 2);
        Assert.AreEqual((852.0, 534.0), Size(1600, 800, ocr: false));
        // 整屏截图带识别文字：被高度卡住，窗口跟着图片的比例窄下来
        Near(887, 788, Size(3420, 1982, ocr: true));
        // 手机长图：窗口是最窄的 560，图在里面居中
        Near(560, 788, Size(857, 1761, ocr: true));
        // 被宽度卡住的长条：高跟着缩，不小于 420
        Near(1360, 420, Size(8000, 400, ocr: false));
        // 屏幕放得下就是原尺寸
        Assert.AreEqual((1762.0, 1125.0),
            ClipPreviewRules.QuickLookSize(ClipKind.Image, null, null, 3420, 1982, false, 0, 4000, 4000, 2));

        static void Near(double width, double height, (double Width, double Height) size)
        {
            Assert.AreEqual(width, size.Width, 0.5);
            Assert.AreEqual(height, size.Height, 0.5);
        }
    }

    /// <summary>图标的主色（mac AppIcons.average）：透明的、近白、近黑的像素不算，剩下的求平均再加一点饱和、压一点亮度；一个能用的都没有就是 null（调用方用系统蓝）。</summary>
    [TestMethod]
    public void IconAccentSkipsPaperAndInk()
    {
        // 每个像素是 蓝 绿 红 透明度
        Assert.AreEqual(((byte)191, (byte)0, (byte)0), ClipPreviewRules.IconAccent(new byte[] { 0, 0, 255, 255 }));
        Assert.AreEqual(((byte)191, (byte)0, (byte)0),
            ClipPreviewRules.IconAccent(new byte[] { 0, 0, 255, 255, 255, 0, 0, 20, 255, 255, 255, 255 }), "透明的蓝和白底不掺进来");
        Assert.AreEqual(((byte)109, (byte)100, (byte)100), ClipPreviewRules.IconAccent(new byte[] { 128, 128, 128, 255 }));
        Assert.IsNull(ClipPreviewRules.IconAccent(new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 }));
        Assert.IsNull(ClipPreviewRules.IconAccent(Array.Empty<byte>()));
    }

    // ---- 对话框

    /// <summary>XAML 多行输入框里的换行是 \r：存之前换回原文用的那种，没改过的不算改。</summary>
    [TestMethod]
    public void EditedTextKeepsItsLineBreaks()
    {
        Assert.AreEqual("一\n二", ClipEdit.Text("一\r二", string.Empty), "新写的片段");
        Assert.AreEqual("一\n三", ClipEdit.Text("一\r三", "一\n二"), "mac 同步来的");
        Assert.AreEqual("一\r\n三", ClipEdit.Text("一\r三", "一\r\n二"), "从 Windows 程序里复制来的");
        Assert.IsFalse(ClipEdit.CanSave("一\r二", "一\r\n二"), "只是换行的写法不一样");
        Assert.IsFalse(ClipEdit.CanSave("一\r二", "一\n二"));
        Assert.IsFalse(ClipEdit.CanSave(" \r ", string.Empty), "空白的不能存");
        Assert.IsTrue(ClipEdit.CanSave("一\r三", "一\r\n二"));
        Assert.IsTrue(ClipEdit.CanSave("一", string.Empty));
    }

    /// <summary>「管理收藏夹」拖着换位置：走过半行就算下一格，夹在头尾之间；经过的那几行往反方向让一格。</summary>
    [TestMethod]
    public void DraggedGroupsMakeWay()
    {
        Assert.AreEqual(1, ClipGroups.DropIndex(1, 13.9, 5));
        Assert.AreEqual(2, ClipGroups.DropIndex(1, 14, 5));
        Assert.AreEqual(0, ClipGroups.DropIndex(1, -14, 5));
        Assert.AreEqual(4, ClipGroups.DropIndex(1, 1000, 5));
        Assert.AreEqual(0, ClipGroups.DropIndex(1, -1000, 5));
        CollectionAssert.AreEqual(new[] { 0.0, 0.0, -28.0, -28.0, 0.0 }, Enumerable.Range(0, 5).Select(index => ClipGroups.MakeWay(index, 1, 3)).ToArray());
        CollectionAssert.AreEqual(new[] { 0.0, 28.0, 28.0, 0.0, 0.0 }, Enumerable.Range(0, 5).Select(index => ClipGroups.MakeWay(index, 3, 1)).ToArray());
        CollectionAssert.AreEqual(new[] { 0.0, 0.0, 0.0 }, Enumerable.Range(0, 3).Select(index => ClipGroups.MakeWay(index, 1, 1)).ToArray());
    }

    // ---- 片段改成插件

    /// <summary>
    /// 一节算功能的还是插件的看它原本打头的那一项（mac HotKeyAction.sectionLead、HomeTests）：剪贴板关着时「片段与启动器」打头的是片段（插件），
    /// 照旧算「剪贴板与启动器」那一节，不挪进「插件」；便签、保持唤醒各自打头的就是自己的功能。
    /// </summary>
    [TestMethod]
    public void SectionsAreJudgedByTheirLead()
    {
        Assert.AreEqual("clipboard", ActionSections.Lead("snippets"));
        Assert.AreEqual("clipboard", ActionSections.Lead("launcher"));
        Assert.AreEqual("noteCapture", ActionSections.Lead("noteAll"));
        Assert.AreEqual("keepAwake", ActionSections.Lead("keepAwake"));
        Assert.AreEqual("新动作", ActionSections.Lead("新动作"));
    }

    /// <summary>片段是插件里最前面的一个、归「记录与提醒」；三条「能做什么」照 mac（Windows 说「程序」）。</summary>
    [TestMethod]
    public void SnippetsLeadThePlugins()
    {
        Assert.AreEqual("snippets", PluginCatalog.Keys[0]);
        Assert.AreEqual("记录与提醒", PluginCatalog.Group("snippets"));
        Assert.AreEqual(3, PluginCatalog.Points("snippets").Count);
        Assert.IsTrue(PluginCatalog.SyncsAddition("snippets"));
    }

    /// <summary>设置里那一行：默认关，和 mac 同一个键，跟着导出和同步。</summary>
    [TestMethod]
    public void ListTabsSettingIsShared()
    {
        var key = SettingsSyncMap.Shared.Single(item => item.Id == "clipboardListTabs");
        Assert.AreEqual("ClipboardListTabs", key.Field);
        Assert.AreEqual("clipboard.listTabs", SettingsIndex.Items.Single(item => item.Title == "搜索框右边显示收藏和收藏夹").Id);
    }

    // ---- 放大预览、透镜

    /// <summary>JSON 美化后的键照 mac 排（不分大小写、数字按大小、同一个字母小写在前），里层也排，数组不动。</summary>
    [TestMethod]
    public void PrettyJsonSortsKeysLikeMac()
    {
        var pretty = ClipPreviewRules.PrettyJson("{\"b\":{\"z\":1,\"y\":2},\"a10\":[3,1],\"A\":4,\"a2\":5,\"a\":6}")!;
        CollectionAssert.AreEqual(
            new[] { "a", "A", "a2", "a10", "b", "y", "z" },
            System.Text.RegularExpressions.Regex.Matches(pretty, "\"(\\w+)\":").Select(match => match.Groups[1].Value).ToArray());
        StringAssert.Contains(System.Text.RegularExpressions.Regex.Replace(pretty, "\\s", string.Empty), "\"a10\":[3,1]");
    }

    /// <summary>从中间截到正好放得下：文件名的扩展名看得见。</summary>
    [TestMethod]
    public void MiddleEllipsisFitsWidth()
    {
        const string name = "2026 年度预算和明年计划（最终版）.xlsx";
        Assert.AreEqual(name, LauncherText.MiddleEllipsis(name, _ => true));
        var cut = LauncherText.MiddleEllipsis(name, text => text.Length <= 15);
        Assert.AreEqual(15, cut.Length);
        Assert.IsTrue(cut.StartsWith("2026", StringComparison.Ordinal) && cut.EndsWith(".xlsx", StringComparison.Ordinal), cut);
        Assert.AreEqual("ab…ef", LauncherText.MiddleEllipsis("abcdef", _ => false));
    }

    // ---- 浮起的菜单多高

    /// <summary>超过 8.5 行时截在某一行的一半，有分节线也露出半行（mac menuHeightShowsHalfRow；分节线那边 8.5，这边 9）。</summary>
    [TestMethod]
    public void MenuHeightShowsHalfRow()
    {
        const double row = PaletteLayout.RowHeight;
        var plain = new int[12];
        Assert.AreEqual(row * 8.5, PaletteLayout.Height(plain));
        Assert.AreEqual(row * 3, PaletteLayout.Height(plain[..3]));
        Assert.AreEqual(row, PaletteLayout.Height(Array.Empty<int>()));
        var sectioned = Enumerable.Range(0, 12).Select(index => index / 3).ToArray();
        Assert.AreEqual(row * 6 + 9, PaletteLayout.Height(sectioned[..6]));
        // 8 行 + 2 条分节线 = 242 > 238：第 8 行只露一半
        Assert.AreEqual(row * 7 + 9 * 2 + row / 2, PaletteLayout.Height(sectioned));
        // 8 行后接分节线：第 9 行从 233 开始，半行到 247 超了 238，截在第 8 行的一半
        Assert.AreEqual(row * 7 + row / 2, PaletteLayout.Height(Enumerable.Range(0, 12).Select(index => index < 8 ? 0 : 1).ToArray()));
        for (var split = 1; split < 12; split++)
        {
            Assert.IsTrue(PaletteLayout.Height(Enumerable.Range(0, 12).Select(index => index < split ? 0 : 1).ToArray()) <= row * 8.5);
        }

        // 子列表：「‹ 标题」和它下面的线（37）连同滚动区不比第一级高
        Assert.IsTrue(PaletteLayout.Height(plain, header: true) + row + 9 <= row * 8.5);
    }
}
