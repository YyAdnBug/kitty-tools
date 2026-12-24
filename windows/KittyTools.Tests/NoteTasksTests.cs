// 便签里的任务和列表（Core/Notes/NoteTasks.cs）的单测，照 mac NoteTasksTests.swift：认标记、Ctrl+T 切换（mac ⌘T）、选区跟着替换挪、
// 回车续行和空项退出、Tab / Shift+Tab 缩进、打「- [ ]」的自动转换、和 Markdown 互转、任务进度、有序列表跟上编号，期望值原样。
// 跳过的：spansOfALine、dirtyLinesCoverTheEdit、pendingMergesEdits（NoteStyles：正文编辑器一行要哪些样式、要重排哪几行，Windows 在编辑器里）；
// sampleNoteAndTitlesStillWork 里示例便签那一半（NoteSample），标题和摘要那一半留着。
using KittyTools.Core.Notes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class NoteTasksTests
{
    private static NoteRange Range(int location, int length = 0) => new(location, length);

    private static NoteTasks.Lead TaskLead(NoteTaskState state) => new(NoteTasks.LeadKind.Task, state);

    private static NoteTasks.Lead Bullet(char symbol) => new(NoteTasks.LeadKind.Bullet, Symbol: symbol);

    private static NoteTasks.Lead Ordered(int number, char symbol) => new(NoteTasks.LeadKind.Ordered, Symbol: symbol, Number: number);

    /// <summary>把一次改动套到 text 上（从后往前换），返回改完的文字。</summary>
    private static string? Applied(NoteTasks.Change? change, string text) => change?.Apply(text);

    // ---- 认标记 ----

    [TestMethod]
    public void PrefixesOfTasks()
    {
        var open = NoteTasks.PrefixOf("☐ 周报");
        Assert.AreEqual(TaskLead(NoteTaskState.Todo), open?.Lead);
        Assert.AreEqual(0, open?.Indent);
        Assert.AreEqual(2, open?.ContentStart);
        var done = NoteTasks.PrefixOf("  \t☑ 订会议室");
        Assert.AreEqual(TaskLead(NoteTaskState.Done), done?.Lead);
        Assert.AreEqual(3, done?.Indent);
        Assert.AreEqual(5, done?.ContentStart);
        // 方框在行尾（后面的空格没了）也算；后面直接跟字的不算
        var bare = NoteTasks.PrefixOf("☐");
        Assert.AreEqual(TaskLead(NoteTaskState.Todo), bare?.Lead);
        Assert.IsFalse(bare?.HasSpace ?? true);
        Assert.AreEqual(1, bare?.ContentStart);
        Assert.IsNull(NoteTasks.PrefixOf("☐周报"));
        Assert.IsNull(NoteTasks.PrefixOf("☑\t周报"));
        // 行中间的方框不算
        Assert.IsNull(NoteTasks.PrefixOf("记得 ☐ 周报"));
        Assert.IsNull(NoteTasks.Box("a ☑ b"));
        Assert.AreEqual(0, NoteTasks.Box("☐ a"));
        Assert.AreEqual(4, NoteTasks.Box("    ☑"));
        Assert.IsNull(NoteTasks.Box("- a"));
        Assert.IsNull(NoteTasks.Box(string.Empty));
        Assert.AreEqual('☑', NoteTasks.Flipped('☐'));
        Assert.AreEqual('☐', NoteTasks.Flipped('☑'));
    }

    [TestMethod]
    public void PrefixesOfLists()
    {
        Assert.AreEqual(Bullet('-'), NoteTasks.PrefixOf("- 牛奶")?.Lead);
        Assert.AreEqual(Bullet('*'), NoteTasks.PrefixOf("  * 鸡蛋")?.Lead);
        Assert.AreEqual(Bullet('+'), NoteTasks.PrefixOf("+ ")?.Lead);
        // 符号后面要有空格：「-5」「**粗**」「---」都不是列表
        Assert.IsNull(NoteTasks.PrefixOf("-5 度"));
        Assert.IsNull(NoteTasks.PrefixOf("**粗**"));
        Assert.IsNull(NoteTasks.PrefixOf("---"));
        Assert.IsNull(NoteTasks.PrefixOf("-"));
        var ordered = NoteTasks.PrefixOf(" 12. 第十二");
        Assert.AreEqual(Ordered(12, '.'), ordered?.Lead);
        Assert.AreEqual(3, ordered?.MarkerLength);
        Assert.AreEqual(5, ordered?.ContentStart);
        Assert.AreEqual(Ordered(3, ')'), NoteTasks.PrefixOf("3) 第三")?.Lead);
        // 「2026.」后面没空格、十位以上的一长串数字、空行、普通行
        Assert.IsNull(NoteTasks.PrefixOf("2026.10"));
        Assert.IsNull(NoteTasks.PrefixOf("1."));
        Assert.IsNull(NoteTasks.PrefixOf("1234567890. 太长"));
        Assert.IsNull(NoteTasks.PrefixOf(string.Empty));
        Assert.IsNull(NoteTasks.PrefixOf("   "));
        Assert.IsNull(NoteTasks.PrefixOf("普通的一行"));
    }

    // ---- Ctrl+T ----

    [TestMethod]
    public void ToggleSingleLine()
    {
        // 普通行 → 任务：光标跟着往后让；光标在行首时落到方框后面
        var change = NoteTasks.Toggle("周报", Range(1));
        Assert.AreEqual("☐ 周报", Applied(change, "周报"));
        Assert.AreEqual(Range(3), change?.Selection);
        Assert.AreEqual(Range(2), NoteTasks.Toggle("周报", Range(0))?.Selection);
        // 保留缩进
        change = NoteTasks.Toggle("  周报", Range(4));
        Assert.AreEqual("  ☐ 周报", Applied(change, "  周报"));
        Assert.AreEqual(Range(6), change?.Selection);
        // 任务（做完没做完都一样）→ 普通行
        change = NoteTasks.Toggle("☐ 周报", Range(4));
        Assert.AreEqual("周报", Applied(change, "☐ 周报"));
        Assert.AreEqual(Range(2), change?.Selection);
        change = NoteTasks.Toggle("\t☑ 周报", Range(1));
        Assert.AreEqual("\t周报", Applied(change, "\t☑ 周报"));
        Assert.AreEqual(Range(1), change?.Selection);
        // 光标夹在方框和空格中间：收到行首
        Assert.AreEqual(Range(0), NoteTasks.Toggle("☐ 周报", Range(1))?.Selection);
        // 无序列表项：符号换成方框
        change = NoteTasks.Toggle("- 牛奶", Range(4));
        Assert.AreEqual("☐ 牛奶", Applied(change, "- 牛奶"));
        Assert.AreEqual(Range(4), change?.Selection);
        Assert.AreEqual("  ☐ 鸡蛋", Applied(NoteTasks.Toggle("  * 鸡蛋", Range(0)), "  * 鸡蛋"));
        // 有序的保留序号
        Assert.AreEqual("☐ 1. 第一", Applied(NoteTasks.Toggle("1. 第一", Range(0)), "1. 第一"));
        // 空行：先按 Ctrl+T 再打字
        change = NoteTasks.Toggle(string.Empty, Range(0));
        Assert.AreEqual("☐ ", Applied(change, string.Empty));
        Assert.AreEqual(Range(2), change?.Selection);
        Assert.AreEqual("  ☐ ", Applied(NoteTasks.Toggle("  ", Range(2)), "  "));
        // 方框在行尾（没有空格）也去得掉
        Assert.AreEqual(string.Empty, Applied(NoteTasks.Toggle("☐", Range(1)), "☐"));
    }

    [TestMethod]
    public void ToggleSeveralLines()
    {
        // 有一行还不是任务：都变成任务（已经是的不动、空行不动）
        const string mixed = "周报\n☑ 订会议室\n\n- 报销单";
        var change = NoteTasks.Toggle(mixed, Range(0, mixed.Length));
        Assert.AreEqual("☐ 周报\n☑ 订会议室\n\n☐ 报销单", Applied(change, mixed));
        // 选区照旧盖着这几行（开头不挪，末尾跟着变长）
        Assert.AreEqual(Range(0, mixed.Length + 2), change?.Selection);
        // 都是任务：都去掉
        const string tasks = "☐ 周报\n  ☑ 订会议室\n☐ 报销单";
        change = NoteTasks.Toggle(tasks, Range(2, 10));
        Assert.AreEqual("周报\n  订会议室\n报销单", Applied(change, tasks));
        Assert.AreEqual(Range(0, 8), change?.Selection);
        // 选了好几行、全是空行：没有可改的
        Assert.IsNull(NoteTasks.Toggle("\n\n", Range(0, 2)));
        // 替换是从前到后、互不相交的
        var ranges = NoteTasks.Toggle(mixed, Range(0, 3))?.Replacements.Select(replacement => replacement.Range).ToList();
        CollectionAssert.AreEqual(new[] { Range(0), Range(11, 1) }, ranges);
        // Windows 换行也分得开
        Assert.AreEqual("☐ a\r\n☐ b", Applied(NoteTasks.Toggle("a\r\nb", Range(0, 4)), "a\r\nb"));
    }

    [TestMethod]
    public void SelectionFollowsReplacements()
    {
        var insert = new[] { new NoteTasks.Replacement(Range(2), "☐ ") };
        // 光标在插入点前面不动、正好在插入点上挪到后面、在后面跟着让
        Assert.AreEqual(Range(1), NoteTasks.Mapped(Range(1), insert));
        Assert.AreEqual(Range(4), NoteTasks.Mapped(Range(2), insert));
        Assert.AreEqual(Range(7), NoteTasks.Mapped(Range(5), insert));
        // 一段选区的开头正好在插入点上：不挪，选区变长
        Assert.AreEqual(Range(2, 5), NoteTasks.Mapped(Range(2, 3), insert));
        var remove = new[] { new NoteTasks.Replacement(Range(2, 2), string.Empty) };
        Assert.AreEqual(Range(2), NoteTasks.Mapped(Range(3), remove));
        Assert.AreEqual(Range(2), NoteTasks.Mapped(Range(4), remove));
        Assert.AreEqual(Range(1, 4), NoteTasks.Mapped(Range(1, 6), remove));
    }

    // ---- 回车、Tab、自动转换 ----

    [TestMethod]
    public void NewlineContinuesLists()
    {
        // 任务：下一行带「☐ 」（做完的那行续出来的也是没做完的），保留缩进
        var change = NoteTasks.Newline("☐ 周报", 4);
        Assert.AreEqual("☐ 周报\n☐ ", Applied(change, "☐ 周报"));
        Assert.AreEqual(Range(7), change?.Selection);
        Assert.AreEqual("  ☑ 订会议室\n  ☐ ", Applied(NoteTasks.Newline("  ☑ 订会议室", 8), "  ☑ 订会议室"));
        // 光标在中间：后半句带到新的一条上
        change = NoteTasks.Newline("☐ 周报和月报", 4);
        Assert.AreEqual("☐ 周报\n☐ 和月报", Applied(change, "☐ 周报和月报"));
        Assert.AreEqual(Range(7), change?.Selection);
        // 无序：同一个符号；有序：下一个数字、同一种分隔
        Assert.AreEqual("* 牛奶\n* ", Applied(NoteTasks.Newline("* 牛奶", 4), "* 牛奶"));
        Assert.AreEqual("\t- 牛奶\n\t- ", Applied(NoteTasks.Newline("\t- 牛奶", 5), "\t- 牛奶"));
        Assert.AreEqual("9. 九\n10. ", Applied(NoteTasks.Newline("9. 九", 4), "9. 九"));
        Assert.AreEqual("1) 一\n2) ", Applied(NoteTasks.Newline("1) 一", 4), "1) 一"));
        // 不是列表行、光标还在标记前面：照常换行
        Assert.IsNull(NoteTasks.Newline("普通的一行", 3));
        Assert.IsNull(NoteTasks.Newline("☐ 周报", 0));
        Assert.IsNull(NoteTasks.Newline("  ☐ 周报", 3));
        Assert.IsNull(NoteTasks.Newline("☐ 周报", 99));
    }

    [TestMethod]
    public void NewlineOnAnEmptyItemLeavesTheList()
    {
        // 空任务、空列表项：去掉标记（留着缩进），光标在缩进后面
        var change = NoteTasks.Newline("☐ ", 2);
        Assert.AreEqual(string.Empty, Applied(change, "☐ "));
        Assert.AreEqual(Range(0), change?.Selection);
        change = NoteTasks.Newline("  - ", 4);
        Assert.AreEqual("  ", Applied(change, "  - "));
        Assert.AreEqual(Range(2), change?.Selection);
        Assert.AreEqual(string.Empty, Applied(NoteTasks.Newline("3. ", 3), "3. "));
        Assert.AreEqual(string.Empty, Applied(NoteTasks.Newline("☑", 1), "☑"));
        // 后面只有空白也算空的
        Assert.AreEqual(string.Empty, Applied(NoteTasks.Newline("☐   ", 3), "☐   "));
    }

    [TestMethod]
    public void TabIndentsListLines()
    {
        var change = NoteTasks.Indent("☐ 周报", 4, outdent: false);
        Assert.AreEqual("  ☐ 周报", Applied(change, "☐ 周报"));
        Assert.AreEqual(Range(6), change?.Selection);
        Assert.AreEqual("  - a", Applied(NoteTasks.Indent("- a", 0, outdent: false), "- a"));
        Assert.AreEqual("  1. a", Applied(NoteTasks.Indent("1. a", 0, outdent: false), "1. a"));
        // 退回：两个空格；只有一个就退一个；行首是 Tab 退那一个 Tab
        change = NoteTasks.Indent("    ☐ 周报", 8, outdent: true);
        Assert.AreEqual("  ☐ 周报", Applied(change, "    ☐ 周报"));
        Assert.AreEqual(Range(6), change?.Selection);
        change = NoteTasks.Indent(" ☐ 周报", 0, outdent: true);
        Assert.AreEqual("☐ 周报", Applied(change, " ☐ 周报"));
        Assert.AreEqual(Range(0), change?.Selection);
        Assert.AreEqual("- a", Applied(NoteTasks.Indent("\t- a", 4, outdent: true), "\t- a"));
        // 没有缩进可退：这一下吞掉，什么都不改
        change = NoteTasks.Indent("☐ 周报", 2, outdent: true);
        Assert.AreEqual(0, change?.Replacements.Count);
        Assert.AreEqual(Range(2), change?.Selection);
        // 别的行：照常（Tab 是制表符）
        Assert.IsNull(NoteTasks.Indent("普通的一行", 0, outdent: false));
        Assert.IsNull(NoteTasks.Indent(string.Empty, 0, outdent: true));
    }

    [TestMethod]
    public void ShorthandBecomesABox()
    {
        var change = NoteTasks.Shorthand("- [ ]", 5);
        Assert.AreEqual("☐ ", Applied(change, "- [ ]"));
        Assert.AreEqual(Range(2), change?.Selection);
        Assert.AreEqual("☐ ", Applied(NoteTasks.Shorthand("* [ ]", 5), "* [ ]"));
        Assert.AreEqual("☑ ", Applied(NoteTasks.Shorthand("- [x]", 5), "- [x]"));
        Assert.AreEqual("☑ ", Applied(NoteTasks.Shorthand("+ [X]", 5), "+ [X]"));
        // 保留缩进；后面已经有字也行
        change = NoteTasks.Shorthand("  - [ ]周报", 7);
        Assert.AreEqual("  ☐ 周报", Applied(change, "  - [ ]周报"));
        Assert.AreEqual(Range(4), change?.Selection);
        // 不在行首、光标不紧跟在后面、括号里是别的：不转
        Assert.IsNull(NoteTasks.Shorthand("a - [ ]", 7));
        Assert.IsNull(NoteTasks.Shorthand("- [ ]", 4));
        Assert.IsNull(NoteTasks.Shorthand("- [y]", 5));
        Assert.IsNull(NoteTasks.Shorthand("-[ ] ", 5));
        Assert.IsNull(NoteTasks.Shorthand(string.Empty, 0));
    }

    // ---- Markdown ----

    [TestMethod]
    public void MarkdownRoundTrips()
    {
        const string body = "周五前交的东西\n☐ 周报\n  ☑ 订会议室\r\n\t☐\n记得 ☐ 不算\n☐后面没空格\n";
        var markdown = NoteTasks.MarkdownFromBody(body);
        Assert.AreEqual("周五前交的东西\n- [ ] 周报\n  - [x] 订会议室\r\n\t- [ ]\n记得 ☐ 不算\n☐后面没空格\n", markdown);
        Assert.AreEqual(body, NoteTasks.BodyFromMarkdown(markdown));
        // 别的写法的 Markdown 任务也认；不是任务的不动
        const string foreign = "* [ ] 甲\n+ [X] 乙\n- [ ]丙\n- [] 丁\n- 普通列表\n  - [x]";
        var converted = NoteTasks.BodyFromMarkdown(foreign);
        Assert.AreEqual("☐ 甲\n☑ 乙\n- [ ]丙\n- [] 丁\n- 普通列表\n  ☑", converted);
        // 再转回去是规整过的写法，之后往返不变
        var canonical = NoteTasks.MarkdownFromBody(converted);
        Assert.AreEqual("- [ ] 甲\n- [x] 乙\n- [ ]丙\n- [] 丁\n- 普通列表\n  - [x]", canonical);
        Assert.AreEqual(canonical, NoteTasks.MarkdownFromBody(NoteTasks.BodyFromMarkdown(canonical)));
        Assert.AreEqual(string.Empty, NoteTasks.MarkdownFromBody(string.Empty));
        Assert.AreEqual(string.Empty, NoteTasks.BodyFromMarkdown(string.Empty));
    }

    // ---- 有序列表跟上编号（mac renumber…，PLAN-v57 R326）----

    /// <summary>把 text 的一段换成 inserted，再套上 Renumber 算出的编号（编号的位置都在改之后的正文里）。</summary>
    private static string Renumbered(string text, int location, int length, string inserted)
    {
        var replacements = NoteTasks.Renumber(text, Range(location, length), inserted);
        var changed = text.Remove(location, length).Insert(location, inserted);
        return new NoteTasks.Change(replacements, Range(0)).Apply(changed);
    }

    [TestMethod]
    public void RenumberAfterInsertAndDelete()
    {
        const string list = "1. a\n2. b\n3. c";
        // 回车续出一项（NoteTasks.Newline 插的就是「\n2. 」）：后面的往后挪
        Assert.AreEqual("1. a\n2. \n3. b\n4. c", Renumbered(list, 4, 0, "\n2. "));
        // 删掉中间一行、删掉开头一行：后面的接上
        Assert.AreEqual("1. a\n2. c", Renumbered(list, 5, 5, string.Empty));
        Assert.AreEqual("1. b\n2. c", Renumbered(list, 0, 5, string.Empty));
        // 把两行并成一行（在「2.」那一行行首退格）
        Assert.AreEqual("1. a2. b\n2. c", Renumbered(list, 4, 1, string.Empty));
        // 在一项后面插一个空行：下面那项不变（空行断开，但它前面那项还在）
        Assert.AreEqual("1. a\n\n2. b\n3. c", Renumbered(list, 4, 0, "\n"));
        // 空项上回车退出列表（标记换成空）：后面那项回到原来的号
        Assert.AreEqual("1. a\n\n2. c", Renumbered("1. a\n2. \n3. c", 5, 3, string.Empty));
        // 位数变了也对：9 → 10、10 → 11
        Assert.AreEqual("8. a\n9. \n10. b\n11. c", Renumbered("8. a\n9. b\n10. c", 4, 0, "\n9. "));
    }

    [TestMethod]
    public void RenumberKeepsWhatWasTyped()
    {
        // 手打的序号照用，后面的接着它
        Assert.AreEqual("1. a\n7. b\n8. c", Renumbered("1. a\n2. b\n3. c", 5, 1, "7"));
        // 只在内容里打字：不动（编得不连续的列表照旧）
        Assert.AreEqual("1. ax\n5. b\n9. c", Renumbered("1. a\n5. b\n9. c", 4, 0, "x"));
        Assert.AreEqual(0, NoteTasks.Renumber("1. a\n5. b", Range(1), string.Empty).Count);
        // 粘进来的项照用它们自己的号，后面的接着
        Assert.AreEqual("1. a\n1. x\n2. y\n3. b", Renumbered("1. a\n2. b", 5, 0, "1. x\n2. y\n"));
    }

    [TestMethod]
    public void RenumberGroups()
    {
        // 子列表各编各的，大项接着大项
        Assert.AreEqual("1. a\n2. \n  1. x\n  2. y\n3. b", Renumbered("1. a\n  1. x\n  2. y\n2. b", 4, 0, "\n2. "));
        // Shift+Tab 把子项退成大项：它接着上一项，原来的兄弟成了它的子项、从 1 起，后面的大项往后挪
        Assert.AreEqual("1. a\n2. x\n  1. y\n3. b", Renumbered("1. a\n  1. x\n  2. y\n2. b", 5, 2, string.Empty));
        // 空行、段落、无序项断开
        Assert.AreEqual("1. a\n2. \n\n2. b", Renumbered("1. a\n\n2. b", 4, 0, "\n2. "));
        Assert.AreEqual("1. a\n2. \n段落\n2. b", Renumbered("1. a\n段落\n2. b", 4, 0, "\n2. "));
        Assert.AreEqual("1. a\n2. \n- x\n2. b", Renumbered("1. a\n- x\n2. b", 4, 0, "\n2. "));
        // 续写的段落（缩进更深）不断开
        Assert.AreEqual("   续\n1. b", Renumbered("1. a\n   续\n2. b", 0, 5, string.Empty));
        // 「1)」这种也认
        Assert.AreEqual("1) a\n2) \n3) b", Renumbered("1) a\n2) b", 4, 0, "\n2) "));
    }

    /// <summary>删掉的子项的编号不漏到别的大项底下；只重编这次碰到的那几层；前导零照原来的位数；Tab 缩进成新子列表的第一项从 1 起。</summary>
    [TestMethod]
    public void RenumberOnlyTouchedLevels()
    {
        // 删掉「1. a」底下的子项：「2. b」底下故意从 3 起的子列表不动
        Assert.AreEqual("1. a\n2. b\n   3. p\n   4. q", Renumbered("1. a\n   1. x\n2. b\n   3. p\n   4. q", 5, 8, string.Empty));
        // 同一个子列表里删掉头一项：后面的照旧从 1 起
        Assert.AreEqual("1. a\n   1. y", Renumbered("1. a\n   1. x\n   2. y", 5, 8, string.Empty));
        // 在大项后面回车：没碰过的子列表（5、7）不动
        Assert.AreEqual("1. a\n2. \n3. b\n   5. x\n   7. y\n4. c", Renumbered("1. a\n2. b\n   5. x\n   7. y\n3. c", 4, 0, "\n2. "));
        // 删掉一个大项：它底下的子列表接到上一项底下、原样不动
        Assert.AreEqual("1. a\n   5. x\n   7. y\n2. c", Renumbered("1. a\n2. b\n   5. x\n   7. y\n3. c", 5, 5, string.Empty));
        // 删掉开头的大项：它底下的子列表不动，下一个大项从 1 起
        Assert.AreEqual("   1. x\n1. b\n   3. p", Renumbered("1. a\n   1. x\n2. b\n   3. p", 0, 5, string.Empty));
        // 前导零
        Assert.AreEqual("01. a\n02. \n03. b\n04. c", Renumbered("01. a\n02. b\n03. c", 5, 0, "\n02. "));
        Assert.AreEqual("09. a\n10. \n11. b", Renumbered("09. a\n10. b", 5, 0, "\n10. "));
        Assert.AreEqual("\n02. ", NoteTasks.Newline("01. a", 5)?.Replacements[0].Text);
        Assert.AreEqual("\n10. ", NoteTasks.Newline("9. a", 4)?.Replacements[0].Text);
        // Tab：成了新子列表的第一项从 1 起；底下原来的子项接着它
        Assert.AreEqual("1. a\n  1. b\n2. c", Renumbered("1. a\n2. b\n3. c", 5, 0, "  "));
        Assert.AreEqual("1. a\n  1. b\n  2. x\n2. c", Renumbered("1. a\n2. b\n  1. x\n3. c", 5, 0, "  "));
        // 缩进到已有的子列表后面：接着它
        Assert.AreEqual("1. a\n  1. x\n  2. b\n2. c", Renumbered("1. a\n  1. x\n2. b\n3. c", 12, 0, "  "));
        // 删掉夹在中间的段落：两组并成一组
        Assert.AreEqual("1. a\n2. b", Renumbered("1. a\n段\n1. b", 5, 2, string.Empty));
    }

    [TestMethod]
    public void RenumberLeavesCodeBlocksAlone()
    {
        Assert.AreEqual(0, NoteTasks.Renumber("```\n1. a\n2. b\n```", Range(8), "\n2. ").Count);
        // 列表紧挨着围栏：也不动（看到的几行里有围栏）
        Assert.AreEqual(0, NoteTasks.Renumber("1. a\n2. b\n```", Range(4), "\n2. ").Count);
    }

    /// <summary>Windows 的编号晚一拍才落（RichEdit 正在改字时不能再动它）：中间又打了字，跟着挪；碰到了要换的那几个数字就作废。</summary>
    [TestMethod]
    public void PendingNumbersFollowTheNextEdit()
    {
        // 「1. a\n2. \n2. b\n3. c」里要把后两个编号换成 3、4，还没落下时在「2. 」后面打了一个 x
        var numbers = NoteTasks.Renumber("1. a\n2. b\n3. c", Range(4), "\n2. ");
        CollectionAssert.AreEqual(new[] { Range(9, 1), Range(14, 1) }, numbers.Select(number => number.Range).ToArray());
        var moved = NoteTasks.Shifted(numbers, Range(8), 1);
        CollectionAssert.AreEqual(new[] { Range(10, 1), Range(15, 1) }, moved.Select(number => number.Range).ToArray());
        Assert.AreEqual("1. a\n2. x\n3. b\n4. c", new NoteTasks.Change(moved, Range(0)).Apply("1. a\n2. x\n2. b\n3. c"));
        // 在它们后面改：不动；碰到其中一个（紧挨着也算）：整份作废，那次改字自己重算
        CollectionAssert.AreEqual(numbers.ToArray(), NoteTasks.Shifted(numbers, Range(18), 3).ToArray());
        Assert.AreEqual(0, NoteTasks.Shifted(numbers, Range(9), 1).Count);
        Assert.AreEqual(0, NoteTasks.Shifted(numbers, Range(12, 4), 0).Count);
    }

    // ---- 进度 ----

    [TestMethod]
    public void ProgressCountsTasks()
    {
        Assert.IsNull(NoteTasks.Progress(string.Empty));
        Assert.IsNull(NoteTasks.Progress("没有任务\n- 列表"));
        const string body = "周五前交的东西\n☐ 周报\n☐ 报销单\n☑ 订会议室\n下午三点";
        Assert.AreEqual((1, 3), NoteTasks.Progress(body));
        // 缩进的算；行中间的、后面没空格的不算；方框在行尾、在文末都算；各种换行（U+2028 写成转义，原字符在 C# 源码里算换行）
        const string tricky = "  ☑ 一\r\n\t☑\n记得 ☐ 不算\n☐不算\r☐ 二\u2028☑";
        var progress = NoteTasks.Progress(tricky);
        Assert.AreEqual((3, 4), progress);
        // 和认标记的口径是同一个：逐行数出来一样
        var (done, total) = (0, 0);
        foreach (var (start, contentsEnd, _) in NoteText.Lines(tricky))
        {
            if (NoteTasks.PrefixOf(tricky[start..contentsEnd]) is { Lead.Kind: NoteTasks.LeadKind.Task } prefix)
            {
                total++;
                if (prefix.Lead.State == NoteTaskState.Done)
                {
                    done++;
                }
            }
        }

        Assert.AreEqual((done, total), progress);
        var note = new Note { Id = "n", Body = body };
        Assert.AreEqual((1, 3), note.TaskProgress);
        Assert.AreEqual("1 / 3", Note.ProgressText((1, 3)));
        Assert.AreEqual("任务完成 1 项，共 3 项", Note.ProgressSpoken((1, 3)));
    }

    // ---- 标题、摘要 ----

    /// <summary>标题和摘要不带方框（mac sampleNoteAndTitlesStillWork 后一半）。</summary>
    [TestMethod]
    public void TitlesSkipTheBoxes()
    {
        var note = new Note { Id = "n", Body = "☐ 周报\n☑ 订会议室\n下午三点" };
        Assert.AreEqual("周报", note.DisplayTitle);
        Assert.AreEqual("订会议室 下午三点", note.Preview);
    }
}
