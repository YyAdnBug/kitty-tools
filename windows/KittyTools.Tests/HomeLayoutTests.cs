// PLAN-v10 §5 主界面：分节合并、折行、面板高、选中怎么移动、任务栏在哪条边、贴着托盘摆在哪（照 mac HomePanel 的单测）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class HomeLayoutTests
{
    /// <summary>一格（带快捷键：这些测排法的用整行高；不带快捷键的行矮一截另有一条测）。</summary>
    private static HomeTile Tile(string id) => new(id, id, string.Empty, "general", "Ctrl+1");

    private static HomeSection Section(string? title, params string[] ids) => new(title, ids.Select(Tile).ToList());

    [TestMethod]
    public void TileOriginFollowsSectionsAndRows()
    {
        // PLAN-v11 C2：选中高亮滑到的位置，和 Render 的排法一样（有标题让出标题高，第二个起没标题的让出 UntitledGap）。
        var sections = new[]
        {
            Section("剪贴板与启动器", "a", "b", "c", "d", "e", "f"),
            Section(null, "g", "h"),
        };
        var step = HomeLayout.TileWidth + HomeLayout.Gap;
        var row = HomeLayout.TileHeight + HomeLayout.Gap;
        var top = HomeLayout.Top + HomeLayout.TitleHeight;
        var height = HomeLayout.TileHeight;
        Assert.AreEqual((HomeLayout.Inset, top, height), HomeLayout.TileOrigin(sections, 0));
        Assert.AreEqual((HomeLayout.Inset + 4 * step, top, height), HomeLayout.TileOrigin(sections, 4));
        Assert.AreEqual((HomeLayout.Inset, top + row, height), HomeLayout.TileOrigin(sections, 5), "第 6 格折到第二行");
        var second = top + 2 * HomeLayout.TileHeight + HomeLayout.Gap + HomeLayout.UntitledGap;
        Assert.AreEqual((HomeLayout.Inset + step, second, height), HomeLayout.TileOrigin(sections, 7));
    }

    [TestMethod]
    public void RowsWithoutKeysAreShorter()
    {
        // mac HomeTests.rowsWithoutKeysAreShorter（产品体检 V4）：一行里有一格带快捷键就留那行小字，一格都没有就矮 KeyLine；
        // 选中高亮跟着这一行的高（TileOrigin 的第三项）
        var bare = new HomeTile("c", "c", string.Empty, "general");
        var sections = new[]
        {
            new HomeSection("截图", new[] { Tile("a"), Tile("b"), Tile("x"), Tile("y"), Tile("z"), bare }),
        };
        var rows = HomeLayout.Chunks(sections[0].Tiles);
        Assert.AreEqual(HomeLayout.TileHeight, HomeLayout.RowHeight(rows[0], HomeLayout.TileHeight), 1e-9);
        Assert.AreEqual(HomeLayout.TileHeight - HomeLayout.KeyLine, HomeLayout.RowHeight(rows[1], HomeLayout.TileHeight), 1e-9);
        var expected = HomeLayout.Top + HomeLayout.Bottom + HomeLayout.TitleHeight + HomeLayout.TileHeight + HomeLayout.Gap +
                       HomeLayout.TileHeight - HomeLayout.KeyLine + HomeLayout.BarHeight;
        Assert.AreEqual(expected, HomeLayout.Height(sections, 0), 1e-9);
        Assert.AreEqual(HomeLayout.TileHeight - HomeLayout.KeyLine, HomeLayout.TileOrigin(sections, 5).Height, 1e-9);
    }

    [TestMethod]
    public void LongNamesWrapTheWholePanel()
    {
        // mac HomeTests.longNamesWrapToTwoLines：一格的名字一行放不下，整块面板的格子都高一行；中文七个字缩一点就放得下、不折
        Assert.IsTrue(HomeLayout.FitsOneLine(7 * 12, isNew: false), "「划词翻译并替换」12 号字 84 宽");
        Assert.IsTrue(HomeLayout.FitsOneLine(7 * 12, isNew: true), "带「新」的圆点时缩到 0.85 放得下");
        Assert.IsFalse(HomeLayout.FitsOneLine(180, isNew: false), "Translate and Replace Selection");
        Assert.AreEqual(HomeLayout.TileHeight + HomeLayout.SecondLine, HomeLayout.TileHeightFor(true), 1e-9);
        var sections = new[] { Section(null, "a") };
        var wide = HomeLayout.TileHeightFor(true);
        Assert.AreEqual(HomeLayout.Top + HomeLayout.Bottom + wide + HomeLayout.BarHeight, HomeLayout.Height(sections, 0, tileHeight: wide), 1e-9);
        Assert.AreEqual(488, HomeLayout.Width, 1e-9, "面板宽同 mac（10 × 2 + 5 × 92 + 4 × 2）");
    }

    [TestMethod]
    public void SingleTileSectionsMergeIntoOneUntitledRow()
    {
        var sections = HomeLayout.Sections(new[]
        {
            Section("剪贴板与启动器", "clipboard", "launcher"),
            Section("翻译"),
            Section("截图", "screenshot"),
            Section("录屏", "record"),
        });
        Assert.AreEqual(2, sections.Count);
        Assert.AreEqual("剪贴板与启动器", sections[0].Title);
        Assert.IsNull(sections[1].Title);
        CollectionAssert.AreEqual(new[] { "screenshot", "record" }, sections[1].Tiles.Select(tile => tile.Id).ToArray());
    }

    [TestMethod]
    public void PluginsGoIntoTheirOwnTitledSectionAtTheEnd()
    {
        // REVIEW R88（mac Home.sections）：插件的格子收进最后一节「插件」，只有一个也带标题，不和单格的节并成一行
        var sections = HomeLayout.Sections(new[]
        {
            Section("剪贴板与启动器", "clipboard", "launcher"),
            new HomeSection("保持唤醒", new[] { Tile("keepAwake") }, Plugin: true),
            Section("提醒", "reminderNew"),
            Section("状态屏", "statusScreen"),
        });
        Assert.AreEqual(3, sections.Count);
        Assert.IsNull(sections[1].Title);
        CollectionAssert.AreEqual(new[] { "reminderNew", "statusScreen" }, sections[1].Tiles.Select(tile => tile.Id).ToArray());
        Assert.AreEqual(HomeLayout.PluginsTitle, sections[2].Title);
        CollectionAssert.AreEqual(new[] { "keepAwake" }, sections[2].Tiles.Select(tile => tile.Id).ToArray());
    }

    [TestMethod]
    public void SingleTileAfterTitledSectionStartsItsOwnRow()
    {
        var sections = HomeLayout.Sections(new[]
        {
            Section(null, "a"),
            Section("两格", "b", "c"),
            Section(null, "d"),
        });
        Assert.AreEqual(3, sections.Count);
        Assert.IsNull(sections[2].Title);
    }

    [TestMethod]
    public void RowsWrapPerSection()
    {
        var rows = HomeLayout.Rows(new[]
        {
            Section("七格", "1", "2", "3", "4", "5", "6", "7"),
            Section("两格", "8", "9"),
        });
        Assert.AreEqual(3, rows.Count);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, rows[0]);
        CollectionAssert.AreEqual(new[] { 5, 6 }, rows[1]);
        CollectionAssert.AreEqual(new[] { 7, 8 }, rows[2]);
    }

    [TestMethod]
    public void HeightCountsTitlesRowsNoteAndBar()
    {
        var sections = new[] { Section("七格", "1", "2", "3", "4", "5", "6", "7"), Section(null, "8") };
        var expected = HomeLayout.Top + HomeLayout.Bottom +
                       HomeLayout.TitleHeight + 2 * HomeLayout.TileHeight + HomeLayout.Gap +
                       HomeLayout.UntitledGap + HomeLayout.TileHeight +
                       HomeLayout.BarHeight;
        Assert.AreEqual(expected, HomeLayout.Height(sections, 0), 1e-9);
        Assert.AreEqual(expected + HomeLayout.NoteHeight, HomeLayout.Height(sections, 2), 1e-9);
    }

    [TestMethod]
    public void MovesWrapHorizontallyAndKeepColumnVertically()
    {
        // 第 0 行 0–4，第 1 行 5–6，第 2 行 7–8。
        var rows = new List<int[]> { new[] { 0, 1, 2, 3, 4 }, new[] { 5, 6 }, new[] { 7, 8 } };
        Assert.AreEqual(0, HomeLayout.Moved(null, HomeMove.Down, rows));
        Assert.AreEqual(8, HomeLayout.Moved(0, HomeMove.Left, rows));
        Assert.AreEqual(0, HomeLayout.Moved(8, HomeMove.Right, rows));
        // 第 4 格往下：下一行短，落在最后一格。
        Assert.AreEqual(6, HomeLayout.Moved(4, HomeMove.Down, rows));
        Assert.AreEqual(1, HomeLayout.Moved(6, HomeMove.Up, rows));
        Assert.AreEqual(2, HomeLayout.Moved(2, HomeMove.Up, rows));
        Assert.AreEqual(8, HomeLayout.Moved(8, HomeMove.Down, rows));
        Assert.IsNull(HomeLayout.Moved(null, HomeMove.Right, new List<int[]>()));
    }

    [TestMethod]
    public void EdgeFollowsWhereTheWorkAreaIsShorter()
    {
        var monitor = new WorkArea(0, 0, 1920, 1080);
        Assert.AreEqual(TaskbarEdge.Bottom, HomeLayout.Edge(monitor, new WorkArea(0, 0, 1920, 1032), 1800, 1060));
        Assert.AreEqual(TaskbarEdge.Top, HomeLayout.Edge(monitor, new WorkArea(0, 48, 1920, 1080), 1800, 20));
        Assert.AreEqual(TaskbarEdge.Left, HomeLayout.Edge(monitor, new WorkArea(60, 0, 1920, 1080), 30, 1000));
        Assert.AreEqual(TaskbarEdge.Right, HomeLayout.Edge(monitor, new WorkArea(0, 0, 1860, 1080), 1890, 1000));
        // 自动隐藏：工作区就是整块屏，按图标离哪条边近。
        Assert.AreEqual(TaskbarEdge.Bottom, HomeLayout.Edge(monitor, monitor, 1800, 1075));
    }

    [TestMethod]
    public void NearTrayHugsTheTaskbarAndTheIcon()
    {
        var work = new WorkArea(0, 0, 1920, 1032);
        // 底部任务栏，图标 1700–1724：右边对着图标右边，底边离任务栏 12。
        Assert.AreEqual((1724 - 548, 1032 - 12 - 400), HomeLayout.NearTray(work, TaskbarEdge.Bottom, 1700, 1040, 1724, 1064, 548, 400, 12));
        // 图标太靠左：夹回工作区。
        Assert.AreEqual((12, 1032 - 12 - 400), HomeLayout.NearTray(work, TaskbarEdge.Bottom, 100, 1040, 124, 1064, 548, 400, 12));
        // 左边的任务栏：左边离任务栏 12，底边对着图标底边。
        var left = new WorkArea(60, 0, 1920, 1080);
        Assert.AreEqual((72, 1000 - 400), HomeLayout.NearTray(left, TaskbarEdge.Left, 18, 976, 42, 1000, 548, 400, 12));
    }
}
