// PLAN-v32 插件「App 快捷键」和启动器搜前台程序的菜单项的纯函数（期望值能搬的照搬 mac AppShortcutsTests / MenuSearchTests，
// 符号换成 Windows 的写法）：经典菜单文字拆标题和快捷键、快捷键写法统一、单独按住一个修饰键的状态机、分组和面板排版
// （排版的几组数在 Mac 上用同一套算法、Windows 的尺寸跑过一遍）、搜索、按修饰键筛、留住时按的组合、启动器那几行。
// 读菜单、执行（GetMenu、UI Automation、WM_COMMAND）不测。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class AppShortcutsTests
{
    private static MenuShortcut Item(string menu, IReadOnlyList<string> path, string title, string keys, params int[] location)
        => new(menu, path, title, keys, location);

    // ---- 菜单文字

    [TestMethod]
    public void ClassicMenuTextSplitsTitleAndKeys()
    {
        Assert.AreEqual(("Save", "Ctrl+S", false), MenuText.Classic("&Save\tCtrl+S"));
        Assert.AreEqual(("另存为", "Ctrl+Shift+S", true), MenuText.Classic("另存为(&A)...\tCtrl+Shift+S"));
        Assert.AreEqual(("Open", "Ctrl+O", true), MenuText.Classic("&Open…\tCtrl+O"));
        Assert.AreEqual(("Save & Exit", string.Empty, false), MenuText.Classic("Save && E&xit"));
        Assert.AreEqual(("Zoom In", "Ctrl++", false), MenuText.Classic("Zoom &In\tCtrl++"));
        Assert.AreEqual(("Find Next", "F3", false), MenuText.Classic("Find &Next\tF3"));
        Assert.AreEqual(("Delete", "Delete", false), MenuText.Classic("&Delete\tDel"));
        Assert.AreEqual(("Exit", "Alt+F4", false), MenuText.Classic("E&xit\tAlt+F4"));
        Assert.AreEqual(("文件", string.Empty, false), MenuText.Classic("文件(&F)"));
        // Tab 后面读不出来的：当没有快捷键
        Assert.AreEqual(("Mode", string.Empty, false), MenuText.Classic("Mode\t"));
    }

    [TestMethod]
    public void AcceleratorsAreNormalized()
    {
        Assert.AreEqual("Ctrl+Shift+S", MenuText.Accelerator("Strg+Umschalt+S"));
        Assert.AreEqual("Ctrl+Shift+S", MenuText.Accelerator("shift+ctrl+s"));
        Assert.AreEqual("Ctrl+Shift+N", MenuText.Accelerator("Ctrl + Shift + N"));
        Assert.AreEqual("Shift+Win+S", MenuText.Accelerator("Win+Shift+S"), "修饰键的先后同 HotKeyRules.Format");
        Assert.AreEqual("Ctrl+K Ctrl+S", MenuText.Accelerator("Ctrl+K, Ctrl+S"), "两段式中间一个空格");
        Assert.AreEqual("Ctrl+,", MenuText.Accelerator("Ctrl+,"), "逗号是主键");
        Assert.AreEqual("Ctrl+Num +", MenuText.Accelerator("Ctrl+Num +"));
        Assert.AreEqual("F5", MenuText.Accelerator("f5"));
        Assert.AreEqual("Ctrl+PageDown", MenuText.Accelerator("Ctrl+PgDn"));
        Assert.IsNull(MenuText.Accelerator("Ctrl"));
        Assert.IsNull(MenuText.Accelerator("  "));
    }

    [TestMethod]
    public void KeyPartsAndEllipsis()
    {
        var (modifiers, key) = MenuText.Split("Ctrl+Shift+S");
        CollectionAssert.AreEqual(new[] { "Ctrl", "Shift" }, modifiers.ToArray());
        Assert.AreEqual("S", key);
        Assert.AreEqual("+", MenuText.Split("Ctrl++").Key);
        Assert.AreEqual("Num +", MenuText.Split("Ctrl+Num +").Key);
        Assert.AreEqual(0, MenuText.Split("F6").Modifiers.Count);
        Assert.AreEqual("F6", MenuText.Split("F6").Key);
        Assert.IsTrue(MenuText.EndsWithEllipsis("Run…"));
        Assert.IsTrue(MenuText.EndsWithEllipsis("打开... "));
        Assert.IsFalse(MenuText.EndsWithEllipsis("Run"));
        Assert.AreEqual("Save As", MenuText.Cleaned("Save As…"));
        Assert.AreEqual("打开", MenuText.Cleaned("打开..."));
        var run = Item("Debug", Array.Empty<string>(), "Run", "F5", 8, 1) with { HasEllipsis = true };
        Assert.AreEqual("Run…", run.DisplayTitle);
        Assert.AreEqual("c:8.1", run.Id);
        Assert.AreEqual("a:8.1", (run with { Source = MenuSource.Automation }).Id);
        Assert.AreEqual("b:8.1", (run with { Source = MenuSource.Control }).Id);
        Assert.AreEqual("k:8.1", (run with { Source = MenuSource.Catalog }).Id);
    }

    [TestMethod]
    public void BothSourcesMergeWithoutDuplicates()
    {
        var none = Array.Empty<string>();
        var classic = new[] { Item("编辑", none, "复制", "Ctrl+C", 1, 0), Item("编辑", none, "粘贴", "Ctrl+V", 1, 1) };
        var automation = new[]
        {
            Item("编辑", none, "复制", "Ctrl+C", 1, 0) with { Source = MenuSource.Automation },
            Item("编辑", none, "全选", "Ctrl+A", 1, 2) with { Source = MenuSource.Automation },
        };
        var merged = MenuText.Merge(classic, automation);
        CollectionAssert.AreEqual(new[] { "复制", "粘贴", "全选" }, merged.Select(item => item.Title).ToArray());
        Assert.AreEqual(MenuSource.Classic, merged[0].Source);
    }

    // ---- 菜单读不到的程序（Windows 另加的两路，0.6.0 真机反馈「每个应用都读不到」；期望值是 Windows 11 资源管理器、画图在 UI Automation 里的原样）

    [TestMethod]
    public void LocalizedKeyNamesAndHints()
    {
        Assert.AreEqual("Alt+Left", MenuText.Accelerator("Alt+向左键"), "中文系统上 AcceleratorKey 的键名是翻过的");
        Assert.AreEqual("Alt+Up", MenuText.Accelerator("Alt + 向上键"));
        Assert.AreEqual("Ctrl+Plus", MenuText.Accelerator("Ctrl+plus"));
        Assert.AreEqual(("刷新“下载”", "F5"), MenuText.Hint("刷新“下载”(F5)"));
        Assert.AreEqual(("在窗口中显示每一项的相关信息。", "Ctrl+Alt+6"), MenuText.Hint("在窗口中显示每一项的相关信息。(Ctrl+Alt+6)"));
        Assert.AreEqual(("Cut", "Ctrl+X"), MenuText.Hint("Cut (Ctrl+X)"));
        Assert.AreEqual(("新建", "Ctrl+N"), MenuText.Hint("新建（Ctrl+N）"), "全角括号");
        Assert.AreEqual(("Bold", "Ctrl+B"), MenuText.Hint("Bold (Ctrl+B)\nMake your text bold."), "多行的看第一行");
        Assert.IsNull(MenuText.Hint("颜色 (2)"), "不带修饰键、不是 F 键的不算");
        Assert.IsNull(MenuText.Hint("Preview (beta)"));
        Assert.IsNull(MenuText.Hint("Esc 关闭 (Esc)"));
        Assert.IsNull(MenuText.Hint(null));
        Assert.AreEqual("剪切", MenuText.Cleaned("剪切​​"), "资源管理器的按钮名后面带零宽空格");
        Assert.IsTrue(MenuText.LooksLikeShortcut("F11"));
        Assert.IsTrue(MenuText.LooksLikeShortcut("Shift+F3"));
        Assert.IsFalse(MenuText.LooksLikeShortcut("Delete"));
    }

    [TestMethod]
    public void ButtonsWithShortcuts()
    {
        Assert.AreEqual(("后退", "Alt+Left"), MenuText.Control("后退", "Alt+向左键", "后退"));
        Assert.AreEqual(("上移到“scratchpad”", "Alt+Up"), MenuText.Control("上移到“scratchpad”(Alt + 向上键)", "Alt+向上键", "上移到“scratchpad”(Alt + 向上键)"),
            "名字末尾括着的快捷键去掉");
        Assert.AreEqual(("详细信息", "Ctrl+Alt+6"), MenuText.Control("详细信息", string.Empty, "在窗口中显示每一项的相关信息。(Ctrl+Alt+6)"),
            "没有 AcceleratorKey 的看提示");
        Assert.AreEqual(("保存", "Ctrl+S"), MenuText.Control("保存", "Ctrl+S", null));
        Assert.AreEqual(("Save", "Ctrl+S"), MenuText.Control(string.Empty, null, "Save (Ctrl+S)"), "名字是空的用提示的前半截");
        Assert.AreEqual(("Open", "Ctrl+O"), MenuText.Control("&Open…", "Ctrl+O", null));
        Assert.IsNull(MenuText.Control("剪切​​", string.Empty, "将所选项目移动到剪贴板。"), "没有快捷键的按钮不收");
        Assert.IsNull(MenuText.Control(string.Empty, "Ctrl+S", string.Empty), "没有标题的不收");
        Assert.IsNull(MenuText.Control("颜色 1: 黑色", null, null));
    }

    [TestMethod]
    public void CatalogForAppsWithoutReadableMenus()
    {
        foreach (var exe in new[] { "explorer.exe", "notepad.exe", "mspaint.exe", "chrome.exe", "msedge.exe", "brave.exe" })
        {
            var rows = AppShortcutsCatalog.For(exe);
            Assert.IsTrue(rows.Count >= 15, $"{exe}：{rows.Count} 条");
            Assert.IsTrue(AppShortcutsCatalog.Covers(exe));
            Assert.IsTrue(rows.All(row => row.Source == MenuSource.Catalog && row.Path.Count == 0 && row.Title.Length > 0 && row.Menu.Length > 0));
            Assert.AreEqual(rows.Count, rows.Select(row => row.Id).Distinct().Count(), $"{exe}：编号不重复");
            Assert.AreEqual(rows.Count, rows.Select(row => row.Keys).Distinct().Count(), $"{exe}：同一张表里一个组合只出现一次");
            foreach (var row in rows)
            {
                Assert.AreEqual(row.Keys, MenuText.Accelerator(row.Keys), $"{exe} {row.Title}：表里的写法就是统一后的写法");
                Assert.IsNotNull(MenuText.Chords(row.Keys), $"{exe} {row.Title}：{row.Keys} 按得出来");
            }
        }

        Assert.AreEqual(AppShortcutsCatalog.For("notepad.exe").Count, AppShortcutsCatalog.For("Notepad.EXE").Count, "exe 名不分大小写");
        Assert.AreEqual(0, AppShortcutsCatalog.For("code.exe").Count);
        Assert.AreEqual(0, AppShortcutsCatalog.For(null).Count);
        Assert.IsFalse(AppShortcutsCatalog.Covers("Weixin.exe"));
        var notepad = AppShortcutsCatalog.For("notepad.exe");
        Assert.AreEqual(("文件", "保存", "Ctrl+S"), notepad.Where(row => row.Title == "保存").Select(row => (row.Menu, row.Title, row.Keys)).Single());
        CollectionAssert.AreEqual(new[] { 2000, 2001, 2002 }, AppShortcutsLayout.Groups(notepad).Select(group => group.Id).ToArray(), "按表里的组分组");
    }

    [TestMethod]
    public void ThreeSourcesCombine()
    {
        var none = Array.Empty<string>();
        var menus = new[] { Item("编辑", none, "复制", "Ctrl+C", 1, 0) with { Source = MenuSource.Automation } };
        var catalog = new[]
        {
            Item("编辑", none, "剪切", "Ctrl+X", 0, 0) with { Source = MenuSource.Catalog },
            Item("编辑", none, "复制（表里的）", "Ctrl+C", 0, 1) with { Source = MenuSource.Catalog },
        };
        var controls = new[]
        {
            Item("窗口里的按钮", none, "保存", "Ctrl+S", 0, 0) with { Source = MenuSource.Control },
            Item("窗口里的按钮", none, "剪切（按钮）", "Ctrl+X", 0, 1) with { Source = MenuSource.Control },
            Item("窗口里的按钮", none, "又一个保存", "Ctrl+S", 0, 2) with { Source = MenuSource.Control },
            Item("窗口里的按钮", none, "刷新", "F5", 0, 3) with { Source = MenuSource.Control },
        };
        var all = MenuText.Combine(menus, catalog, controls);
        CollectionAssert.AreEqual(new[] { "复制", "剪切", "保存", "刷新" }, all.Select(item => item.Title).ToArray(),
            "程序自己的菜单为准；表里和菜单重的、按钮和前面重的、按钮之间重的都不要");
        var groups = AppShortcutsLayout.Groups(all);
        CollectionAssert.AreEqual(new[] { 1001, 2000, 3000 }, groups.Select(group => group.Id).ToArray(), "窗口里的按钮都在一组、排最后");
        Assert.AreEqual(2, groups[2].Items.Count);
        Assert.AreEqual("b:0.3", all[3].Id);
        Assert.AreEqual("k:0.0", all[1].Id);
        Assert.AreEqual(0, MenuText.Combine(Array.Empty<MenuShortcut>(), Array.Empty<MenuShortcut>(), Array.Empty<MenuShortcut>()).Count);
    }

    [TestMethod]
    public void ChordsForCatalogRows()
    {
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Control | HotKeyModifiers.Shift, 0x4Eu) }, MenuText.Chords("Ctrl+Shift+N")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Alt, 0x25u) }, MenuText.Chords("Alt+Left")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Control, 0xBBu) }, MenuText.Chords("Ctrl+Plus")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Control, 0xBDu) }, MenuText.Chords("Ctrl+Minus")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Control, 0x21u) }, MenuText.Chords("Ctrl+PageUp")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Shift, 0x2Eu) }, MenuText.Chords("Shift+Delete")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.None, 0x7Bu) }, MenuText.Chords("F12")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Alt, 0x24u) }, MenuText.Chords("Alt+Home")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Control, 0x30u) }, MenuText.Chords("Ctrl+0")!.ToArray());
        CollectionAssert.AreEqual(new[] { (HotKeyModifiers.Control, 0x4Bu), (HotKeyModifiers.Control, 0x53u) }, MenuText.Chords("Ctrl+K Ctrl+S")!.ToArray(),
            "两段式按两遍");
        Assert.IsNull(MenuText.Chords("Ctrl+Num +"), "读不出的键不按");
        Assert.IsNull(MenuText.Chords(string.Empty));
    }

    // ---- 按住哪个键、多久

    /// <summary>单独按住 Ctrl：别的修饰键、普通键掺进来就作废，全松开才重新算（mac commandHold）。</summary>
    [TestMethod]
    public void ControlHold()
    {
        var hold = new ModifierHold();
        HoldChange? Handle(long time, params HoldKey[] held) => hold.Handle(held, HoldKey.Control, time);

        Assert.AreEqual(new HoldChange(true, 1000), Handle(1000, HoldKey.Control));
        Assert.IsNull(Handle(1200, HoldKey.Control), "按住的自动重复、另一边的 Ctrl：还是同一次");
        Assert.AreEqual(new HoldChange(false, 2000), Handle(2000));
        Assert.IsNull(Handle(2100));
        // Ctrl+Shift：作废，松开 Shift 只剩 Ctrl 也不算，全松开后才重新算
        Assert.IsNull(Handle(3000, HoldKey.Shift, HoldKey.Control));
        Assert.IsNull(Handle(3100, HoldKey.Control));
        Assert.IsNull(Handle(3200));
        Assert.AreEqual(new HoldChange(true, 4000), Handle(4000, HoldKey.Control));
        // 按着时又按了 Alt：这一次结束
        Assert.AreEqual(new HoldChange(false, 4500), Handle(4500, HoldKey.Control, HoldKey.Alt));
        Assert.IsNull(Handle(4600, HoldKey.Control));
        Assert.IsNull(Handle(5000));
        // 按着时按了普通键（Ctrl+C）：这一次结束，松开 C 还按着 Ctrl 也不算
        Assert.AreEqual(new HoldChange(true, 6000), Handle(6000, HoldKey.Control));
        Assert.AreEqual(new HoldChange(false, 6200), hold.Interrupt(modifiersHeld: true, 6200));
        Assert.IsNull(Handle(6300, HoldKey.Control));
        Assert.IsNull(Handle(7000));
        Assert.AreEqual(new HoldChange(true, 8000), Handle(8000, HoldKey.Control));
        // 什么修饰键都没按着时按普通键：什么都不变
        Assert.IsNull(new ModifierHold().Interrupt(modifiersHeld: false, 1));
    }

    [TestMethod]
    public void OtherHoldKeysAndStoredValues()
    {
        var hold = new ModifierHold();
        Assert.IsNull(hold.Handle(new[] { HoldKey.Control }, HoldKey.Alt, 1), "换成 Alt 时单按 Ctrl 不算");
        Assert.IsNull(hold.Handle(Array.Empty<HoldKey>(), HoldKey.Alt, 2));
        Assert.AreEqual(new HoldChange(true, 3), hold.Handle(new[] { HoldKey.Alt }, HoldKey.Alt, 3));
        Assert.AreEqual(new HoldChange(false, 4), hold.Handle(new[] { HoldKey.Alt, HoldKey.Shift }, HoldKey.Alt, 4));
        Assert.IsNull(hold.Handle(Array.Empty<HoldKey>(), HoldKey.Alt, 5));
        Assert.AreEqual(new HoldChange(true, 6), hold.Handle(new[] { HoldKey.Win }, HoldKey.Win, 6));

        Assert.AreEqual(HoldKey.Alt, HoldKeys.Parse("alt"));
        Assert.AreEqual(HoldKey.Win, HoldKeys.Parse("win"));
        Assert.AreEqual(HoldKey.Control, HoldKeys.Parse("command"), "mac 的写法认不出：按 Ctrl");
        Assert.AreEqual(HoldKey.Control, HoldKeys.Parse(null));
        Assert.AreEqual("shift", HoldKeys.Key(HoldKey.Shift));
        Assert.AreEqual("Ctrl", HoldKeys.Name(HoldKey.Control));
        Assert.AreEqual(600, HoldKeys.Delay(600));
        Assert.AreEqual(2000, HoldKeys.Delay(2000));
        Assert.AreEqual(1000, HoldKeys.Delay(0));
        Assert.AreEqual(1000, HoldKeys.Delay(1500));
        Assert.AreEqual(HoldKey.Control, HoldKeys.FromVirtualKey(0xA3));
        Assert.AreEqual(HoldKey.Win, HoldKeys.FromVirtualKey(0x5C));
        Assert.AreEqual(HoldKey.Alt, HoldKeys.FromVirtualKey(0x12));
        Assert.IsNull(HoldKeys.FromVirtualKey(0x41));
    }

    // ---- 分组、各行

    [TestMethod]
    public void GroupsByTopMenu()
    {
        var none = Array.Empty<string>();
        var groups = AppShortcutsLayout.Groups(new[]
        {
            Item("文件", none, "新建", "Ctrl+N", 2, 0), Item("文件", none, "打开", "Ctrl+O", 2, 1),
            Item("编辑", none, "复制", "Ctrl+C", 3, 0), Item("编辑", none, "另一个编辑", "Ctrl+E", 5, 0),
            Item("编辑", none, "读屏读到的", "Ctrl+R", 3, 0) with { Source = MenuSource.Automation },
        });
        CollectionAssert.AreEqual(new[] { 2, 3, 5, 1003 }, groups.Select(group => group.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "文件", "编辑", "编辑", "编辑" }, groups.Select(group => group.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "新建", "打开" }, groups[0].Items.Select(item => item.Title).ToArray());
    }

    [TestMethod]
    public void LinesOfGroups()
    {
        var resize = new[] { "排列" };
        var groups = AppShortcutsLayout.Groups(new[]
        {
            Item("窗口", Array.Empty<string>(), "最小化", "Ctrl+M", 5, 0), Item("窗口", resize, "左", "Ctrl+1", 5, 1),
            Item("窗口", resize, "右", "Ctrl+2", 5, 2), Item("窗口", Array.Empty<string>(), "居中", "Ctrl+3", 5, 3),
            Item("窗口", resize, "上", "Ctrl+4", 5, 4),
        });
        var expected = new[]
        {
            MenuLine.Row(0, 0, false), MenuLine.Submenu(0, 1), MenuLine.Row(0, 1, true), MenuLine.Row(0, 2, true),
            MenuLine.Row(0, 3, false), MenuLine.Submenu(0, 4), MenuLine.Row(0, 4, true),
        };
        var lines = AppShortcutsLayout.Lines(groups);
        Assert.AreEqual(1, lines.Count);
        CollectionAssert.AreEqual(expected, lines[0].ToArray());
    }

    // ---- 排版

    private static List<IReadOnlyList<MenuLine>> Rows(params int[] counts)
        => counts.Select((count, group) => (IReadOnlyList<MenuLine>)Enumerable.Range(0, count).Select(item => MenuLine.Row(group, item, false)).ToList())
            .ToList();

    private static double Height(IReadOnlyList<MenuLine> column)
        => column.Select((line, index) => AppShortcutsLayout.LineHeight(line, index == 0)).Sum();

    /// <summary>一份排版守住的规矩（mac layout 的 check）。</summary>
    private static void Check(IReadOnlyList<IReadOnlyList<MenuLine>> columns, IReadOnlyList<IReadOnlyList<MenuLine>> input)
    {
        // 每一条都排上，先后不乱
        CollectionAssert.AreEqual(
            input.SelectMany(group => group).Where(line => line.IsItem).ToArray(),
            columns.SelectMany(column => column).Where(line => line.IsItem).ToArray());
        foreach (var column in columns)
        {
            // 栏顶是组名（接着排的写「续」），栏底不是组名、不是小标题
            Assert.IsTrue(column[0].IsMenu);
            Assert.IsFalse(column[^1].IsMenu);
            Assert.AreNotEqual(MenuLineKind.Submenu, column[^1].Kind, "栏底留了子菜单小标题");
            // 栏底那一组接到下一栏时，这一栏里至少留了 2 条
            var heading = column.ToList().FindLastIndex(line => line.IsMenu);
            var tail = column.Skip(heading + 1).Count(line => line.IsItem);
            Assert.IsTrue(tail >= 2 || tail == input[column[heading].Group].Count(line => line.IsItem));
        }

        // 接到下一栏的那一段不只 1 条（整组不到 3 条的除外）
        for (var index = 1; index < columns.Count; index++)
        {
            var column = columns[index];
            if (column[0] is { Kind: MenuLineKind.Menu, Flag: true } first)
            {
                var head = column.Skip(1).TakeWhile(line => !line.IsMenu).Count(line => line.IsItem);
                Assert.IsTrue(head >= 2 || input[first.Group].Count(line => line.IsItem) < 3);
            }
        }
    }

    /// <summary>
    /// 放得下就用最少的栏（只有一栏、又有两个菜单时分两栏）；放不下用最多的栏、竖着滚；组接到下一栏时栏顶写「续」；
    /// 栏底不留光杆组名、子菜单小标题；组尾不只剩 1 条（mac layout，屏幕 1470 × 920 换成 Windows 的尺寸后在 Mac 上跑过同一套数）。
    /// </summary>
    [TestMethod]
    public void Layout()
    {
        const double width = 1470;
        const double height = 920;
        const double baseWidth = AppShortcutsLayout.MinColumnWidth;

        var empty = AppShortcutsLayout.Make(Rows(), baseWidth, width, height);
        Assert.AreEqual(0, empty.Columns.Count);
        Assert.AreEqual(AppShortcutsLayout.EmptyWidth, empty.Width);
        Assert.AreEqual(AppShortcutsLayout.EmptyHeight, empty.Height);

        // 一组：一栏，被最窄宽度撑开，栏跟着放宽
        var one = AppShortcutsLayout.Make(Rows(5), baseWidth, width, height);
        Assert.AreEqual(1, one.Columns.Count);
        Assert.AreEqual(MenuLine.Heading(0, false), one.Columns[0][0]);
        Assert.AreEqual(AppShortcutsLayout.MinWidth, one.Width);
        Assert.IsTrue(one.ColumnWidth > baseWidth);
        Assert.AreEqual(AppShortcutsLayout.Padding * 2 + AppShortcutsLayout.Header + AppShortcutsLayout.RowHeight * 6, one.Height);
        Assert.IsFalse(one.Scrolls);

        // 两组 7 + 3 条：一栏放得下也分两栏
        Assert.AreEqual(2, AppShortcutsLayout.Make(Rows(7, 3), baseWidth, width, height).Columns.Count);

        // 八组 117 条（一组 30 条）：多栏、一屏放得下，各栏差不多一样高
        var finderInput = Rows(4, 30, 22, 25, 20, 10, 5, 1);
        var finder = AppShortcutsLayout.Make(finderInput, baseWidth, width, height);
        Assert.IsTrue(finder.Columns.Count > 1);
        Assert.IsFalse(finder.Scrolls);
        Assert.IsTrue(finder.Width <= width * 0.9);
        Assert.IsTrue(finder.Height <= height * 0.8);
        Check(finder.Columns, finderInput);
        var heights = finder.Columns.Take(finder.Columns.Count - 1).Select(column => Height(column)).ToList();
        Assert.IsTrue(heights.Max() - heights.Min() <= AppShortcutsLayout.RowHeight * 3);

        // 12 组 214 条：最多栏，竖着滚
        var bigInput = Rows(Enumerable.Repeat(14, 11).Append(60).ToArray());
        var big = AppShortcutsLayout.Make(bigInput, baseWidth, width, height);
        Assert.AreEqual(5, big.Columns.Count);
        Assert.IsTrue(big.Scrolls);
        Assert.IsTrue(big.Height <= height * 0.8);
        Check(big.Columns, bigInput);

        // 一组 30 条排进两栏：拆成两段，第二段栏顶写「续」
        var split = AppShortcutsLayout.Flow(Rows(30), 2);
        Assert.AreEqual(2, split.Columns.Count);
        Assert.AreEqual(MenuLine.Heading(0, true), split.Columns[1][0]);

        // 子菜单里的项接到下一栏：小标题再写一遍
        var nested = new List<IReadOnlyList<MenuLine>>
        {
            new[] { MenuLine.Submenu(0, 0) }.Concat(Enumerable.Range(0, 20).Select(item => MenuLine.Row(0, item, true))).ToList(),
        };
        var continued = AppShortcutsLayout.Flow(nested, 2);
        CollectionAssert.AreEqual(new[] { MenuLine.Heading(0, true), MenuLine.Submenu(0, 0) }, continued.Columns[1].Take(2).ToArray());

        // 组名下面只放得下 1 条时整组挪到下一栏；组尾只剩 1 条时前面拉 1 条下去
        foreach (var counts in new[] { new[] { 9, 2 }, new[] { 6, 6, 6 }, new[] { 10, 1, 10 }, new[] { 3, 3, 3, 3, 3 } })
        {
            for (var count = 2; count <= 3; count++)
            {
                var input = Rows(counts);
                Check(AppShortcutsLayout.Flow(input, count).Columns, input);
            }
        }
    }

    /// <summary>
    /// 子菜单的项接到下一栏：小标题写的是它自己那个子菜单的，一栏里不出两个一样的行（mac 2026-11-20 评审）；搜索结果少时排进最少的栏。
    /// </summary>
    [TestMethod]
    public void ContinuedSubmenuHeadingsAndFittingSearch()
    {
        var shortcuts = new[] { "A", "B", "B", "A" }
            .Select((path, index) => Item("显示", new[] { path }, $"第 {index} 项", $"Ctrl+{index}", 3, index))
            .Append(Item("窗口", Array.Empty<string>(), "最小化", "Ctrl+M", 4, 0))
            .ToList();
        var groups = AppShortcutsLayout.Groups(shortcuts);
        var lines = AppShortcutsLayout.Lines(groups);
        foreach (var count in new[] { 2, 3 })
        {
            foreach (var column in AppShortcutsLayout.Flow(lines, count).Columns)
            {
                Assert.AreEqual(column.Count, column.Distinct().Count());
                IReadOnlyList<string> heading = Array.Empty<string>();
                foreach (var line in column)
                {
                    if (line.Kind == MenuLineKind.Submenu)
                    {
                        heading = groups[line.Group].Items[line.Item].Path;
                    }
                    else if (line is { Kind: MenuLineKind.Item, Flag: true })
                    {
                        CollectionAssert.AreEqual(heading.ToArray(), groups[line.Group].Items[line.Item].Path.ToArray());
                    }
                }
            }
        }

        // 打开时多栏，搜到 3 条：一栏放得下就一栏，不摊成 2 + 1
        var many = Enumerable.Range(0, 120)
            .Select(index => Item($"菜单 {index / 20}", Array.Empty<string>(), index < 3 ? $"关闭 {index}" : $"第 {index} 项", "Ctrl+K", index / 20 + 1, index % 20))
            .ToList();
        var manyGroups = AppShortcutsLayout.Groups(many);
        var opened = AppShortcutsLayout.Make(AppShortcutsLayout.Lines(manyGroups), AppShortcutsLayout.MinColumnWidth, 1470, 920);
        Assert.IsTrue(opened.Columns.Count > 1);
        var found = AppShortcutsLayout.Filter(manyGroups, "关闭", MenuSearchKey.For);
        var fitted = AppShortcutsLayout.Fitting(AppShortcutsLayout.Lines(found), opened.Columns.Count, opened.Base, opened.Width, opened.Height);
        Assert.AreEqual(1, fitted.Columns.Count);
        Assert.AreEqual(opened.Width, fitted.Width, "搜索时面板大小不变");
        Assert.AreEqual(opened.Height, fitted.Height);
    }

    /// <summary>栏宽按最长的一行量，夹在 MinColumnWidth…MaxColumnWidth。</summary>
    [TestMethod]
    public void ColumnWidthFollowsLongestRow()
    {
        var none = Array.Empty<string>();
        var shortWidth = AppShortcutsLayout.BaseWidth(new[] { Item("文件", none, "新建", "Ctrl+N", 2, 0) }, AppShortcutsLayout.Estimate);
        Assert.AreEqual(AppShortcutsLayout.MinColumnWidth, shortWidth);
        var longWidth = AppShortcutsLayout.BaseWidth(new[]
        {
            Item("文件", none, "新建", "Ctrl+N", 2, 0), Item("编辑", none, "Paste and Match Style Long", "Ctrl+Alt+Shift+V", 3, 0),
        }, AppShortcutsLayout.Estimate);
        Assert.IsTrue(longWidth > shortWidth && longWidth <= AppShortcutsLayout.MaxColumnWidth);
        var huge = AppShortcutsLayout.BaseWidth(new[] { Item("文件", none, string.Concat(Enumerable.Repeat("很长", 40)), "Ctrl+N", 2, 0) },
            AppShortcutsLayout.Estimate);
        Assert.AreEqual(AppShortcutsLayout.MaxColumnWidth, huge);
    }

    // ---- 搜索、按修饰键筛、留住时按的组合

    /// <summary>每个词都对上某个名字的一段，或者首字母缩写的开头（中文认拼音）；没有对上的组整组去掉（mac searchAndSelection）。</summary>
    [TestMethod]
    public void SearchMatchesTitlesMenusAndPinyin()
    {
        var none = Array.Empty<string>();
        var groups = AppShortcutsLayout.Groups(new[]
        {
            Item("资源管理器", none, "清倒废纸篓", "Ctrl+Shift+Delete", 1, 0), Item("文件", none, "新建文件夹", "Ctrl+Shift+N", 2, 0),
            Item("文件", none, "移到废纸篓", "Delete", 2, 1), Item("编辑", none, "拷贝", "Ctrl+C", 3, 0),
        });
        string[] Titles(string query)
            => AppShortcutsLayout.Filter(groups, query, MenuSearchKey.For).SelectMany(group => group.Items).Select(item => item.Title).ToArray();

        CollectionAssert.AreEqual(new[] { "清倒废纸篓", "移到废纸篓" }, Titles("废纸篓"));
        CollectionAssert.AreEqual(new[] { "资源管理器", "文件" },
            AppShortcutsLayout.Filter(groups, "废纸篓", MenuSearchKey.For).Select(group => group.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "清倒废纸篓" }, Titles("qd"), "首字母");
        CollectionAssert.AreEqual(new[] { "新建文件夹" }, Titles("xinjian"), "全拼");
        CollectionAssert.AreEqual(new[] { "新建文件夹", "移到废纸篓" }, Titles("wenjian"), "菜单名也算");
        Assert.AreEqual(0, Titles("没有这个").Length);
        Assert.AreEqual(4, Titles(string.Empty).Length);
    }

    /// <summary>按着 Ctrl 时又按住的修饰键：只亮带着 Ctrl 和它们的；没按住别的都亮（mac litByHeldModifiers）。</summary>
    [TestMethod]
    public void LitByHeldModifiers()
    {
        static MenuShortcut Keys(string keys) => new("编辑", Array.Empty<string>(), keys, keys, new[] { 3, 0 });
        var none = new HashSet<string>();
        var shift = new HashSet<string> { "Shift" };
        var shiftAlt = new HashSet<string> { "Shift", "Alt" };
        Assert.IsTrue(AppShortcutsLayout.Lit(Keys("Ctrl+Z"), "Ctrl", none));
        Assert.IsTrue(AppShortcutsLayout.Lit(Keys("F5"), "Ctrl", none));
        Assert.IsTrue(AppShortcutsLayout.Lit(Keys("Ctrl+Shift+Z"), "Ctrl", shift));
        Assert.IsFalse(AppShortcutsLayout.Lit(Keys("Ctrl+Z"), "Ctrl", shift));
        Assert.IsFalse(AppShortcutsLayout.Lit(Keys("Alt+Shift+Z"), "Ctrl", shift));
        Assert.IsTrue(AppShortcutsLayout.Lit(Keys("Ctrl+Alt+Shift+V"), "Ctrl", shiftAlt));
        Assert.IsFalse(AppShortcutsLayout.Lit(Keys("Ctrl+Shift+V"), "Ctrl", shiftAlt));
        // 两段式看第一段；按住的是 Alt 时要带 Alt
        Assert.IsTrue(AppShortcutsLayout.Lit(Keys("Ctrl+Shift+K Ctrl+S"), "Ctrl", shift));
        Assert.IsTrue(AppShortcutsLayout.Lit(Keys("Alt+Shift+F"), "Alt", shift));
    }

    [TestMethod]
    public void KeysPressedWhileStaying()
    {
        CollectionAssert.AreEqual(new[] { "Ctrl+S" }, AppShortcutsLayout.Candidates(0x53, HotKeyModifiers.Control).ToArray());
        CollectionAssert.AreEqual(new[] { "Ctrl+=", "Ctrl++" }, AppShortcutsLayout.Candidates(0xBB, HotKeyModifiers.Control).ToArray());
        CollectionAssert.AreEqual(new[] { "Ctrl+VK6B", "Ctrl+Num +" }, AppShortcutsLayout.Candidates(0x6B, HotKeyModifiers.Control).ToArray());

        // 交给搜索框的：编辑文字、删词、Ctrl 方向键、Ctrl+W；别的 Ctrl 组合当程序的快捷键
        Assert.IsTrue(AppShortcutsLayout.EditsText(0x41, HotKeyModifiers.Control));
        Assert.IsTrue(AppShortcutsLayout.EditsText(0x56, HotKeyModifiers.Control));
        Assert.IsTrue(AppShortcutsLayout.EditsText(0x5A, HotKeyModifiers.Control | HotKeyModifiers.Shift));
        Assert.IsTrue(AppShortcutsLayout.EditsText(0x08, HotKeyModifiers.Control));
        Assert.IsTrue(AppShortcutsLayout.EditsText(0x25, HotKeyModifiers.Control | HotKeyModifiers.Shift));
        Assert.IsTrue(AppShortcutsLayout.EditsText(0x57, HotKeyModifiers.Control));
        Assert.IsFalse(AppShortcutsLayout.EditsText(0x53, HotKeyModifiers.Control));
        Assert.IsFalse(AppShortcutsLayout.EditsText(0x41, HotKeyModifiers.Control | HotKeyModifiers.Shift));
        Assert.IsFalse(AppShortcutsLayout.EditsText(0x08, HotKeyModifiers.Control | HotKeyModifiers.Alt));
    }

    // ---- 启动器搜菜单项（mac MenuSearchTests）

    private static readonly MenuShortcut[] Reading =
    {
        Item("文件", Array.Empty<string>(), "新建窗口", "Ctrl+N", 1, 0),
        Item("文件", Array.Empty<string>(), "导出为 PDF", string.Empty, 1, 5),
        Item("文件", new[] { "共享" }, "邮件", string.Empty, 1, 7, 0),
        Item("显示", Array.Empty<string>(), "显示标尺", "Ctrl+R", 3, 2),
        Item("Edit", Array.Empty<string>(), "Paste and Match Style", "Ctrl+Alt+Shift+V", 2, 4),
    };

    [TestMethod]
    public void MenuRowsCarryPathAndKeys()
    {
        var rows = MenuSearch.Rows(Reading, "预览", @"C:\Program Files\Viewer\viewer.exe");
        Assert.AreEqual(5, rows.Count);
        var mail = rows.Single(row => row.Item.Title == "邮件");
        Assert.AreEqual(LauncherKind.MenuItem, mail.Item.Kind);
        Assert.AreEqual("预览 › 文件 › 共享", mail.Item.Subtitle);
        Assert.AreEqual(MenuSearch.Prefix + "c:1.7.0", mail.Item.Target);
        Assert.AreEqual(@"C:\Program Files\Viewer\viewer.exe", mail.Item.IconPath);
        CollectionAssert.AreEqual(new[] { 1, 7, 0 }, mail.Shortcut.Location.ToArray());
        Assert.AreEqual("预览 › 显示 · Ctrl+R", rows.Single(row => row.Item.Title == "显示标尺").Item.Subtitle);
        Assert.IsFalse(mail.Item.Kind.IsRecorded());
    }

    /// <summary>认标题（中文认拼音全拼和首字母）；路径里的词要和标题里的词一起打，只打路径不列（不把整个文件菜单列出来）。</summary>
    [TestMethod]
    public void MenuSearchMatchesTitleAndPath()
    {
        var rows = MenuSearch.Rows(Reading, "预览", null);
        string[] Titles(string query) => MenuSearch.Matched(rows, query).Select(row => row.Item.Title).ToArray();

        CollectionAssert.AreEqual(new[] { "导出为 PDF" }, Titles("导出"));
        CollectionAssert.AreEqual(new[] { "导出为 PDF" }, Titles("pdf"));
        CollectionAssert.AreEqual(new[] { "显示标尺" }, Titles("biaochi"));
        CollectionAssert.AreEqual(new[] { "显示标尺" }, Titles("xsbc"));
        CollectionAssert.AreEqual(new[] { "Paste and Match Style" }, Titles("pams"));
        Assert.AreEqual(0, Titles("文件").Length);
        CollectionAssert.AreEqual(new[] { "邮件" }, Titles("共享 邮件"));
        CollectionAssert.AreEqual(new[] { "邮件" }, Titles("wenjian 邮件"));
        Assert.AreEqual(0, Titles("显示 邮件").Length);
        Assert.AreEqual(0, Titles(string.Empty).Length);
    }

    /// <summary>最多 Limit 行，分高的、标题短的在前；没有本地结果时菜单项排在兜底搜索后面。</summary>
    [TestMethod]
    public void MenuSearchLimitsAndPlaces()
    {
        var windows = Enumerable.Range(0, 8).Select(index => Item("窗口", Array.Empty<string>(), $"窗口 {index}", string.Empty, 4, index))
            .Append(Item("窗口", Array.Empty<string>(), "窗口", string.Empty, 4, 9))
            .ToList();
        var matched = MenuSearch.Matched(MenuSearch.Rows(windows, "资源管理器", null), "窗口");
        Assert.AreEqual(MenuSearch.Limit, matched.Count);
        Assert.AreEqual("窗口", matched[0].Item.Title);

        CollectionAssert.AreEqual(new[] { "search", "menu" }, MenuSearch.Place(Array.Empty<string>(), new[] { "menu" }, new[] { "search" }).ToArray());
        CollectionAssert.AreEqual(new[] { "app", "menu", "history", "search" },
            MenuSearch.Place(new[] { "app" }, new[] { "menu" }, new[] { "history", "search" }).ToArray());
    }
}
