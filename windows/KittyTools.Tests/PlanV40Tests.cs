// PLAN-v40（块 2：剪贴板的转换、粘贴队列、暂停记录 ▸、第七轮体检第 1 批）的纯函数。期望值照 mac：TextTransformTests（a57ba750）、
// PasteQueueTests（b6e5cc9a）、StatusMenuLayoutTests 里排着队那一条。繁简换法 Core 里没有（App 用系统的 LCMapStringEx），这里喂一个假的查表，
// 只测「有汉字才换、换完一样的不给」这一层。审查方在 Mac 上写的，没跑过。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV40Tests
{
    /// <summary>假的繁简表：只认测试里用到的几个字。</summary>
    private static string? FakeChinese(string text, bool traditional)
    {
        var pairs = new[] { ('这', '這'), ('简', '簡'), ('体', '體'), ('繁', '繁') };
        return new string(text.Select(character =>
        {
            foreach (var (simple, full) in pairs)
            {
                if (traditional && character == simple)
                {
                    return full;
                }

                if (!traditional && character == full)
                {
                    return simple;
                }
            }

            return character;
        }).ToArray());
    }

    private static List<TextTransformKind> Kinds(string text) => TextTransform.Results(text, FakeChinese).Select(result => result.Kind).ToList();

    // ---- 转换（mac TextTransformTests）

    [TestMethod]
    public void CaseAndWhitespace()
    {
        Assert.AreEqual("HELLO, KITTY", TextTransform.Apply(TextTransformKind.Uppercase, "Hello, Kitty"));
        Assert.AreEqual("hello, kitty", TextTransform.Apply(TextTransformKind.Lowercase, "Hello, Kitty"));
        Assert.AreEqual("Hello Kitty Tools", TextTransform.Apply(TextTransformKind.Capitalized, "hello kitty tools"));
        // 前一个字不是有大小写的字母就大写，撇号不算断开（mac String.capitalized，复查员 2026-12-11 在 mac 上实测）
        Assert.AreEqual("Hello-World", TextTransform.Apply(TextTransformKind.Capitalized, "hello-world"));
        Assert.AreEqual("中文Abc Def", TextTransform.Apply(TextTransformKind.Capitalized, "中文abc def"));
        Assert.AreEqual("1St Place", TextTransform.Apply(TextTransformKind.Capitalized, "1st place"));
        Assert.AreEqual("Hello_World Foo/Bar", TextTransform.Apply(TextTransformKind.Capitalized, "hello_world foo/bar"));
        Assert.AreEqual("O'neil", TextTransform.Apply(TextTransformKind.Capitalized, "o'neil"));
        Assert.AreEqual("Abc", TextTransform.Apply(TextTransformKind.Capitalized, "ABC"));
        // 大写的一变多（mac uppercased()）
        Assert.AreEqual("STRASSE", TextTransform.Apply(TextTransformKind.Uppercase, "straße"));
        Assert.AreEqual("FINE", TextTransform.Apply(TextTransformKind.Uppercase, "ﬁne"));
        // 已经是那样的不给
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Uppercase, "ABC 123"));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Lowercase, "abc"));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Capitalized, "Hello World"));
        // 中文没有大小写：三项都不给
        var chinese = Kinds("你好世界");
        Assert.IsFalse(chinese.Any(kind => kind is TextTransformKind.Uppercase or TextTransformKind.Lowercase or TextTransformKind.Capitalized));
        // 每行去掉首尾空白、去掉空行；本来就干净的不给
        Assert.AreEqual("第一行\n第二行", TextTransform.Apply(TextTransformKind.Tidy, "  第一行  \n\n\t第二行\r\n   \n"));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Tidy, "a\nb"));
        // 合成一行：中文之间直接连、英文加空格；只有一行（空行不算）的不给
        Assert.AreEqual("第一行第二行", TextTransform.Apply(TextTransformKind.OneLine, "第一行\n第二行"));
        Assert.AreEqual("hello world", TextTransform.Apply(TextTransformKind.OneLine, "hello\n\n  world "));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.OneLine, "一行\n"));
    }

    [TestMethod]
    public void ChineseScripts()
    {
        Assert.AreEqual("這是簡體中文", TextTransform.Apply(TextTransformKind.Traditional, "这是简体中文", FakeChinese));
        Assert.AreEqual("这是简体中文", TextTransform.Apply(TextTransformKind.Simplified, "這是簡體中文", FakeChinese));
        // 简体的不给「繁体转简体」、繁体的不给「简体转繁体」，没有汉字的两个都不给（不去调系统）；换不了（null）的不给
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Simplified, "这是简体中文", FakeChinese));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Traditional, "這是簡體中文", FakeChinese));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Traditional, "Hello", (_, _) => throw new AssertFailedException("没有汉字不该调")));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.Traditional, "这是", null));
    }

    [TestMethod]
    public void Url()
    {
        Assert.AreEqual("a%20b%26c%3D%E4%B8%AD", TextTransform.Apply(TextTransformKind.UrlEncode, "a b&c=中"));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.UrlEncode, "hello-world_1.0~"));
        Assert.AreEqual("a b&c=中", TextTransform.Apply(TextTransformKind.UrlDecode, "a%20b%26c%3D%E4%B8%AD"));
        // 解不开（% 后面不是两位十六进制、解出来不是 UTF-8）、解了没变化的不给；加号不当空格
        Assert.IsNull(TextTransform.Apply(TextTransformKind.UrlDecode, "100%"));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.UrlDecode, "%E4%B8"));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.UrlDecode, "plain text"));
        Assert.AreEqual("a+b c", TextTransform.Apply(TextTransformKind.UrlDecode, "a+b%20c"));
    }

    [TestMethod]
    public void Base64()
    {
        Assert.AreEqual("S2l0dHkg5bel5YW3", TextTransform.Apply(TextTransformKind.Base64Encode, "Kitty 工具"));
        Assert.AreEqual("Kitty 工具", TextTransform.Apply(TextTransformKind.Base64Decode, "S2l0dHkg5bel5YW3"));
        // 换行折开的、网址安全的（- _）、补了 = 的短串
        Assert.AreEqual("Kitty 工具", TextTransform.Apply(TextTransformKind.Base64Decode, "S2l0dHkg\n5bel5YW3\n"));
        Assert.AreEqual("中文测试", TextTransform.Apply(TextTransformKind.Base64Decode, "5Lit5paH5rWL6K-V"));
        Assert.AreEqual("Hello World", TextTransform.Apply(TextTransformKind.Base64Decode, "SGVsbG8gV29ybGQ="));
        Assert.AreEqual("中文", TextTransform.Apply(TextTransformKind.Base64Decode, "5Lit5paH"));
        Assert.AreEqual("élève", TextTransform.Apply(TextTransformKind.Base64Decode, "w6lsw6h2ZQ=="));
        Assert.AreEqual("hi", TextTransform.Apply(TextTransformKind.Base64Decode, "aGk="));
        // JWT 的载荷（JSON，标点多）照样认
        Assert.AreEqual("{\"sub\":\"1234567890\",\"name\":\"John Doe\",\"iat\":1516239022}",
            TextTransform.Apply(TextTransformKind.Base64Decode, "eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ"));
        // 普通的词、数字也是「合法的 Base64」：没补 = 的不到 8 个字、第一个字后面没有大写字母的不认；解出来有不像人写的字、不是 UTF-8 的、
        // 有空格的（.NET 的 Base64 会跳过空格，mac 不认）、有字母表以外的字的都不认
        foreach (var text in new[]
                 {
                     "acme", "acid", "academy", "TWFu", "12345", "99999", "acerbity", "Christmas", "hello", "hello world", "12345678", "这不是",
                     "https://example.com", "S2l0 dHkg5bel5YW3",
                 })
        {
            Assert.IsNull(TextTransform.Apply(TextTransformKind.Base64Decode, text), text);
        }
    }

    [TestMethod]
    public void Json()
    {
        const string compact = "{\"b\":1,\"a\":[1,2],\"url\":\"https://x.com/a\"}";
        var pretty = TextTransform.Apply(TextTransformKind.PrettyJson, compact);
        // 照原文重排：键的顺序不动、缩进两格、冒号后一个空格；斜杠原样
        Assert.AreEqual("{\n  \"b\": 1,\n  \"a\": [\n    1,\n    2\n  ],\n  \"url\": \"https://x.com/a\"\n}", pretty);
        // 已经是一行的不给「压成一行」、排好的不给「排版」（和原文一样）
        Assert.IsNull(TextTransform.Apply(TextTransformKind.CompactJson, compact));
        Assert.IsNull(TextTransform.Apply(TextTransformKind.PrettyJson, pretty!));
        Assert.AreEqual(compact, TextTransform.Apply(TextTransformKind.CompactJson, pretty!));
        // 数字、重复的键、字符串里的结构符号和转义一个字不改；空的 {} [] 不拆开
        const string tricky = "{\"n\":0.1,\"m\":1e3,\"k\":1.10,\"a\":1,\"a\":2,\"s\":[\"{x}\",\"say \\\"hi\\\", ok\",\"a:b\",\"\\\\\"],\"e\":{},\"f\":[ ]}";
        Assert.AreEqual(string.Join('\n',
                "{",
                "  \"n\": 0.1,",
                "  \"m\": 1e3,",
                "  \"k\": 1.10,",
                "  \"a\": 1,",
                "  \"a\": 2,",
                "  \"s\": [",
                "    \"{x}\",",
                "    \"say \\\"hi\\\", ok\",",
                "    \"a:b\",",
                "    \"\\\\\"",
                "  ],",
                "  \"e\": {},",
                "  \"f\": []",
                "}"),
            TextTransform.Apply(TextTransformKind.PrettyJson, tricky));
        Assert.AreEqual("[1,2.50,{\"x\":null}]", TextTransform.Apply(TextTransformKind.CompactJson, "[ 1 ,\n 2.50 , {\"x\" : null} ]"));
        // 比 .NET 默认 64 层深的合法 JSON 照样排（放到 1000 层）
        var deep = new string('[', 100) + new string(']', 100);
        Assert.IsNotNull(TextTransform.Apply(TextTransformKind.PrettyJson, deep));
        // 不是 JSON、顶层不是对象或数组的不给
        foreach (var text in new[] { "{not json}", "123", "\"text\"", "[1, 2" })
        {
            Assert.IsNull(TextTransform.Apply(TextTransformKind.PrettyJson, text), text);
        }
    }

    /// <summary>一条英文文字给出来的几项和顺序；太长的、空的一项都不给。</summary>
    [TestMethod]
    public void ListsOnlyUsable()
    {
        CollectionAssert.AreEqual(
            new[] { TextTransformKind.Uppercase, TextTransformKind.Lowercase, TextTransformKind.UrlEncode, TextTransformKind.Base64Encode },
            Kinds("Hello Kitty"));
        Assert.AreEqual(0, Kinds(new string('a', TextTransform.MaxBytes + 1)).Count);
        Assert.AreEqual(0, Kinds(string.Empty).Count);
        Assert.IsFalse(TextTransform.Offers(new string('中', TextTransform.MaxBytes / 3 + 1)), "按 UTF-8 字节算");
        // 分节：大小写 | 空白 | 繁简 | URL | Base64 | JSON
        Assert.AreEqual(0, TextTransform.Section(TextTransformKind.Capitalized));
        Assert.AreEqual(4, TextTransform.Section(TextTransformKind.Base64Decode));
        Assert.AreEqual(5, TextTransform.Section(TextTransformKind.CompactJson));
    }

    // ---- 粘贴队列（mac PasteQueueTests）

    /// <summary>剪贴板里一直是下一次 Ctrl+V 会粘的那一条：粘一次往后挪一条，粘完最后一条结束（剪贴板留着它）。</summary>
    [TestMethod]
    public void QueueAdvancesAndFinishes()
    {
        var queue = new PasteQueue(3, 10);
        Assert.AreEqual("1 / 3", queue.Position);
        Assert.AreEqual(3, queue.Remaining);
        var steps = new List<(bool, PasteQueueStep)>();
        foreach (var written in new uint[] { 10, 11, 12 })
        {
            queue.Written = written;
            var pasted = queue.Paste();
            steps.Add((pasted, queue.Settle(written)));
            if (written == 10)
            {
                Assert.AreEqual("2 / 3", queue.Position);
                Assert.AreEqual(2, queue.Remaining);
                Assert.AreEqual(1, queue.Index);
            }
        }

        CollectionAssert.AreEqual(new[] { true, true, true }, steps.Select(step => step.Item1).ToArray());
        CollectionAssert.AreEqual(new[] { PasteQueueStep.Next, PasteQueueStep.Next, PasteQueueStep.Finished }, steps.Select(step => step.Item2).ToArray());
        Assert.AreEqual(2, queue.Index);
        Assert.AreEqual(1, queue.Remaining);
    }

    /// <summary>等目标程序读剪贴板的那一会儿里再按的 Ctrl+V 不算第二次；剪贴板被别人换了就停，不往后挪。</summary>
    [TestMethod]
    public void QueueIgnoresRepeatsAndStopsWhenReplaced()
    {
        var queue = new PasteQueue(2, 5);
        Assert.IsTrue(queue.Paste());
        Assert.IsFalse(queue.Paste());
        Assert.AreEqual(PasteQueueStep.Interrupted, queue.Settle(6));
        Assert.AreEqual(0, queue.Index);
        // 等完会清掉「正在等」（停不停由 App 那边定）
        Assert.IsTrue(queue.Paste());
    }

    /// <summary>Kitty 借了剪贴板又原样放回（划词取字、片段展开）：放回的是队列写的那一份才认，接着往后挪；放回的是别的、或者放回之后又被换了，照旧当成被换了。</summary>
    [TestMethod]
    public void QueueAdoptsOwnRestore()
    {
        var queue = new PasteQueue(3, 7);
        queue.Adopt((7, 9), 9);
        Assert.AreEqual(9u, queue.Written);
        queue.Paste();
        Assert.AreEqual(PasteQueueStep.Next, queue.Settle(9));
        queue.Written = 10;
        queue.Adopt((8, 12), 12);
        queue.Adopt((10, 11), 12);
        queue.Adopt(null, 12);
        Assert.AreEqual(10u, queue.Written);
    }

    /// <summary>提示第二行的摘要：第一行的前 24 个字，后面还有就加「…」。</summary>
    [TestMethod]
    public void QueueExcerpt()
    {
        Assert.AreEqual("第一条…", PasteQueue.Excerpt("第一条\n第二行"));
        Assert.AreEqual("二", PasteQueue.Excerpt("  二 "));
        Assert.AreEqual(new string('a', 24) + "…", PasteQueue.Excerpt(new string('a', 30)));
        // 按字素截：emoji 不切开（mac 按 Character 数）
        var faces = string.Concat(Enumerable.Repeat("😀", 30));
        Assert.AreEqual(string.Concat(Enumerable.Repeat("😀", 24)) + "…", PasteQueue.Excerpt(faces));
    }

    /// <summary>
    /// 只认真键盘的粘贴按下：Ctrl+V（带 Shift 也算，带 Alt / Win 不算）、Shift+Insert；按住不放的连发、别的键都不算；修饰键照这一路自己记；
    /// 和「粘贴下一条」绑的组合一样的不算。
    /// </summary>
    [TestMethod]
    public void RecognizesPasteKeys()
    {
        const uint v = 0x56;
        const uint insert = 0x2D;
        const uint control = 0x11;
        const uint shift = 0x10;
        const uint alt = 0x12;
        var keys = new PasteKeys();
        Assert.IsFalse(keys.Key(v, false), "只按 V");
        keys.Key(v, true);
        keys.Key(control, false);
        Assert.IsTrue(keys.Key(v, false));
        Assert.IsFalse(keys.Key(v, false), "按住不放的连发");
        keys.Key(v, true);
        keys.Key(control, false);
        Assert.IsTrue(keys.Key(v, false), "Ctrl 的连发不算一次新的按下，照样当按着");
        keys.Key(v, true);
        keys.Key(shift, false);
        Assert.IsTrue(keys.Key(v, false), "Ctrl+Shift+V 粘贴为纯文本也算");
        keys.Key(v, true);
        keys.Key(alt, false);
        Assert.IsFalse(keys.Key(v, false), "Ctrl+Alt 是 AltGr");
        keys.Key(v, true);
        keys.Key(alt, true);
        keys.Key(control, true);
        Assert.IsTrue(keys.Key(insert, false), "Shift+Insert");
        keys.Key(insert, true);
        keys.Key(control, false);
        Assert.IsFalse(keys.Key(insert, false), "Ctrl+Shift+Insert 不算");
        keys.Key(insert, true);
        keys.Key(shift, true);
        Assert.IsFalse(keys.Key(insert, false), "Ctrl+Insert 是复制");
        keys.Key(insert, true);
        Assert.IsFalse(keys.Key(0x43, false), "Ctrl+C");
        keys.Key(0x43, true);
        // 「粘贴下一条」绑在 Ctrl+Shift+V：那一下由热键发 Ctrl+V，这里不算
        keys.Ignored = (v, HotKeyModifiers.Control | HotKeyModifiers.Shift);
        keys.Key(shift, false);
        Assert.IsFalse(keys.Key(v, false));
        keys.Key(v, true);
        keys.Key(shift, true);
        Assert.IsTrue(keys.Key(v, false), "只按 Ctrl+V 照样算");
    }

    // ---- 托盘图标的角标、菜单项的符号（IconRaster）

    [TestMethod]
    public void RastersPathsAndDiscs()
    {
        // 一个 12×12 的正方形（24 格里的 6–18）铺在 8 像素上：中间全满、角上全空
        var square = PathData.Parse("F1 M6 6L18 6L18 18L6 18Z");
        var coverage = IconRaster.Path(square, 8);
        Assert.AreEqual(255, coverage[4 * 8 + 4]);
        Assert.AreEqual(0, coverage[0]);
        Assert.AreEqual(0, coverage[7 * 8 + 7]);
        // 没写 Z 的也当闭合
        Assert.AreEqual(255, IconRaster.Path(PathData.Parse("F1 M6 6L18 6L18 18L6 18"), 8)[4 * 8 + 4]);
        // 奇偶填充：套在里面的同向小方块是空的
        var ring = PathData.Parse("F0 M0 0L24 0L24 24L0 24Z M8 8L16 8L16 16L8 16Z");
        Assert.AreEqual(0, IconRaster.Path(ring, 24)[12 * 24 + 12]);
        Assert.AreEqual(255, IconRaster.Path(ring, 24)[2 * 24 + 2]);
        // 圆点：圆心满、边穿过的像素半满左右、外面空（半径 3.5，左边沿在 x = 1.5，正好劈开第 1 列）
        var disc = IconRaster.Disc(10, 5, 5, 3.5);
        Assert.AreEqual(255, disc[5 * 10 + 5]);
        Assert.AreEqual(0, disc[0]);
        Assert.IsTrue(disc[5 * 10 + 1] is > 0 and < 255, "边上抗锯齿");
        // 放在右下角（托盘图标的角标，PLAN-v54）：同一个正方形缩到 (4, 4) 起、每格 1/6 像素 → 占 5–7 像素
        var placed = IconRaster.Placed(square, 8, 4, 4, 1 / 6.0);
        Assert.AreEqual(255, placed[5 * 8 + 5]);
        Assert.AreEqual(0, placed[4 * 8 + 4]);
        Assert.AreEqual(0, placed[2 * 8 + 2]);
    }

    [TestMethod]
    public void ComposesColors()
    {
        // 透明底上盖一半覆盖度的红：直通 alpha 是纯红、alpha 一半；预乘的颜色也乘了一半
        var straight = new byte[4];
        IconRaster.Over(straight, new byte[] { 128 }, 255, 0, 0, premultiplied: false);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255, 128 }, straight);
        var premultiplied = new byte[4];
        IconRaster.Over(premultiplied, new byte[] { 128 }, 255, 0, 0, premultiplied: true);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 128, 128 }, premultiplied);
        // 不透明的蓝上整个盖白：白
        var blue = new byte[] { 255, 0, 0, 255 };
        IconRaster.Over(blue, new byte[] { 255 }, 255, 255, 255, premultiplied: false);
        CollectionAssert.AreEqual(new byte[] { 255, 255, 255, 255 }, blue);
        // 覆盖度 0 的不动
        var untouched = new byte[] { 1, 2, 3, 4 };
        IconRaster.Over(untouched, new byte[] { 0 }, 9, 9, 9, premultiplied: false);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, untouched);
        // 挖掉：只减 alpha（角标周围那一圈缝，PLAN-v54）
        var carved = new byte[] { 10, 20, 30, 200, 40, 50, 60, 255 };
        IconRaster.Erase(carved, new byte[] { 255, 0 });
        CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 0, 40, 50, 60, 255 }, carved);
    }

    /// <summary>托盘图标动画的一帧（PLAN-v74）：原大不透明就是原样；淡只动 alpha；缩小时四边空出来、颜色不混进黑。</summary>
    [TestMethod]
    public void DrawsTrayFrames()
    {
        var full = new byte[8 * 8 * 4];
        for (var index = 0; index < full.Length; index += 4)
        {
            (full[index], full[index + 1], full[index + 2], full[index + 3]) = (10, 20, 200, 255);
        }

        CollectionAssert.AreEqual(full, IconRaster.Frame(full, 8, 1, 1));
        var dim = IconRaster.Frame(full, 8, 1, 0.45);
        CollectionAssert.AreEqual(new byte[] { 10, 20, 200, 115 }, dim[..4]);
        var small = IconRaster.Frame(full, 8, 0.5, 1);
        Assert.AreEqual(0, small[3], "角上空了");
        CollectionAssert.AreEqual(new byte[] { 10, 20, 200, 255 }, small[((4 * 8 + 4) * 4)..((4 * 8 + 4) * 4 + 4)]);
        for (var index = 0; index < small.Length; index += 4)
        {
            Assert.IsTrue(small[index + 3] == 0 || small[index + 2] == 200, "边上半透明的也还是那个颜色");
        }
    }

    // ---- 托盘（mac StatusMenuLayoutTests.statusMenuWhileQueued）

    private static List<ActionSection> Everything()
        => ActionSections.Visible(
            _ => true,
            action => action switch
            {
                "clipboard" or "pasteNext" => "剪贴板",
                "snippets" => "片段",
                "launcher" => "启动器",
                "home" => null,
                _ => action,
            });

    /// <summary>排着时最上面一组是「粘贴下一条」「停止粘贴队列」；剪贴板与启动器那一节照旧只单列片段（不为它开子菜单）。</summary>
    [TestMethod]
    public void TrayWhileQueued()
    {
        var idle = TrayMenuLayout.Entries(new TrayMenuState(Everything()));
        Assert.IsFalse(idle.Contains(new TrayEntry(TrayEntryKind.Action, "pasteNext")));
        Assert.IsFalse(idle.Contains(new TrayEntry(TrayEntryKind.Extra, TrayMenuLayout.StopPasteQueue)));
        var queued = TrayMenuLayout.Entries(new TrayMenuState(Everything()) { PasteQueue = true });
        CollectionAssert.AreEqual(new[]
        {
            new TrayEntry(TrayEntryKind.Action, "pasteNext"), new TrayEntry(TrayEntryKind.Extra, TrayMenuLayout.StopPasteQueue),
            new TrayEntry(TrayEntryKind.Separator),
        }, queued.Take(3).ToList());
        Assert.IsTrue(queued.Contains(new TrayEntry(TrayEntryKind.Action, "snippets")));
        Assert.IsFalse(queued.Any(entry => entry.Kind == TrayEntryKind.Submenu && entry.Id == "剪贴板与启动器"));
        Assert.AreEqual(1, queued.Count(entry => entry == new TrayEntry(TrayEntryKind.Action, "pasteNext")));
    }

    // ---- 第七轮体检第 1 批（mac 8dc4b540）

    /// <summary>E8：界面线程上只按名字猜是不是文件夹（不碰路径）。</summary>
    [TestMethod]
    public void FolderGuessByName()
    {
        Assert.IsTrue(ClipPreviewRules.LooksLikeFolder(@"\\nas\share\照片"));
        Assert.IsTrue(ClipPreviewRules.LooksLikeFolder(@"D:\工作\"));
        Assert.IsFalse(ClipPreviewRules.LooksLikeFolder(@"\\nas\share\报告.docx"));
    }
}
