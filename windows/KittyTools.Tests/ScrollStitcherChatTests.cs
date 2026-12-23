// 长截图拼接单测（PLAN-v29 S1，mac issue #57「长截图一直对不上」）：照 mac ScrollStitcherChatTests.swift 逐行搬样本和期望值——合成一页像
// 电脑版聊天程序的对话（纯色底、左右两边的气泡和扁平头像、居中的时间条、图片消息，上面固定的标题栏、下面固定的输入框（光标在闪）、
// 对话那一栏右边的浮动滚动条）；选区三种：只有对话、左边多框了不动的会话列表、右边多框进去一截桌面（滚动条落进比较的列）。按不均匀的位移
// （整像素、越滚越慢的惯性、半像素）往下、往上滚，每一帧都要接上；整像素的长图逐像素核对对话那一栏。另有一条条一模一样的消息（00b7b6c2）、
// 失焦整扇压暗后重取第一帧（fd2dcd42），和 mac ScrollStitcherTests.swift 里的（吸顶栏 + 闪烁的页脚往下、往上翻、滚太快对不上后往回滚接着拼、
// 悬停高亮不算对不上、整页重复时取重叠最多的）。
// PLAN-v51 C1 补上 ScrollStitcherTests.swift 剩下的：行哈希认得出每一位、整屏高的选区一步半屏、先算好再接和当场接一样、没动和小变化、
// 小数像素滚动、电脑上的移动端网页（两边留白、旁边开着不动的面板）、滚太快以后在拼好的长图里找回位置、滚到底的回弹、往回滚不丢有字的行、
// 到最长了那一帧整帧不接。0.12.0 那几步的单测在 ScrollStitcherRewriteTests，量「在动的那一块」的在 ScrollBandTests，预览取哪一段的在 ScrollPreviewTests。
// 样本照 mac 逐行生成（SplitMix64；Swift 的 rounded() = MidpointRounding.AwayFromZero），BGRA 字节按小端拷成 int（同 ScrollingCapture）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ScrollStitcherChatTests
{
    /// <summary>对话那一栏宽、会话列表宽、整帧高；标题栏、输入框高；右边不比的滚动条宽。</summary>
    private const int ChatWidth = 360;
    private const int SidebarWidth = 120;
    private const int Height = 420;
    private const int Title = 36;
    private const int Input = 90;
    private const int Scrollbar = 8;
    private const int ChatRows = Height - Title - Input;
    private const int PageRows = 4000;

    /// <summary>
    /// 选区框了哪些：只有对话那一栏；左边多框了一栏不动的会话列表（点了整个窗口）；右边多框进去一截桌面
    /// （对话那一栏的浮动滚动条因此落在比较的列里，不在右边排除掉的那一条里）。
    /// </summary>
    public enum Selection
    {
        Chat,
        Sidebar,
        Desktop,
    }

    /// <summary>固定种子的 SplitMix64（同 mac 测试的 ChatGenerator）。</summary>
    private sealed class Rng(ulong state)
    {
        private ulong _state = state;

        public ulong Next()
        {
            _state += 0x9E3779B97F4A7C15;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }

    /// <summary>对话页（只有对话那一栏，BGRA）：4000 行。</summary>
    private static readonly byte[] ChatPage = BuildChatPage();

    private static byte[] BuildChatPage()
    {
        var rng = new Rng(57);
        var bytes = new byte[ChatWidth * 4 * PageRows];
        void Paint(int y0, int y1, int x0, int x1, (int B, int G, int R) color)
        {
            for (var y = y0; y < y1 && y < PageRows; y++)
            {
                for (var x = Math.Max(x0, 0); x < x1 && x < ChatWidth; x++)
                {
                    var index = (y * ChatWidth + x) * 4;
                    bytes[index] = (byte)color.B;
                    bytes[index + 1] = (byte)color.G;
                    bytes[index + 2] = (byte)color.R;
                    bytes[index + 3] = 255;
                }
            }
        }

        // 一行「字」：随机的深色点（字形）。
        void Glyphs(int y0, int y1, int x0, int x1)
        {
            for (var y = y0; y < y1 && y < PageRows; y++)
            {
                for (var x = x0; x < x1 && x < ChatWidth; x++)
                {
                    if (rng.Next() % 4 == 0)
                    {
                        var gray = (int)(rng.Next() % 120);
                        Paint(y, y + 1, x, x + 1, (gray, gray, gray));
                    }
                }
            }
        }

        (int B, int G, int R) white = (255, 255, 255), green = (105, 236, 149);
        // 三个人的头像：纯色方块里一个浅色方块（扁平头像，块里很多行一模一样）。
        (int B, int G, int R)[] avatars = [(200, 120, 60), (80, 160, 220), (140, 140, 140)];
        Paint(0, PageRows, 0, ChatWidth, (245, 245, 245));
        var top = 16;
        var message = 0;
        while (top < PageRows - 200)
        {
            if (message % 5 == 0)
            {
                // 时间条：居中一小段灰字。
                Glyphs(top + 4, top + 14, ChatWidth / 2 - 30, ChatWidth / 2 + 30);
                top += 30;
            }

            message++;
            var mine = rng.Next() % 3 == 0;
            const int avatar = 28;
            var ax = mine ? ChatWidth - 12 - avatar : 12;
            var who = mine ? 0 : 1 + (int)(rng.Next() % 2);
            Paint(top, top + avatar, ax, ax + avatar, avatars[who]);
            Paint(top + 8, top + 20, ax + 8, ax + 20, white);
            if (rng.Next() % 7 == 0)
            {
                // 图片消息：一块渐变加噪点。
                var imageLeft = mine ? ax - 8 - 120 : ax + avatar + 8;
                for (var row = 0; row < 90; row++)
                {
                    for (var column = 0; column < 120; column++)
                    {
                        var value = (row * 2 + column) % 200 + (int)(rng.Next() % 30);
                        Paint(top + row, top + row + 1, imageLeft + column, imageLeft + column + 1, (value, value / 2 + 60, 255 - value));
                    }
                }

                top += 90 + 16;
                continue;
            }

            var lines = 1 + (int)(rng.Next() % 4);
            var width = lines > 1 ? 220 : 60 + (int)(rng.Next() % 160);
            var left = mine ? ax - 8 - width : ax + avatar + 8;
            var bubble = lines * 20 + 16;
            Paint(top, top + bubble, left, left + width, mine ? green : white);
            for (var line = 0; line < lines; line++)
            {
                var lineTop = top + 8 + line * 20 + 3;
                var end = line == lines - 1 ? left + 10 + (int)(rng.Next() % (ulong)(width - 20)) : left + width - 10;
                Glyphs(lineTop, lineTop + 14, left + 10, Math.Max(end, left + 20));
            }

            top += Math.Max(bubble, avatar) + 16;
        }

        return bytes;
    }

    /// <summary>对话那一栏左边从第几列起、整帧多宽。</summary>
    private static (int Left, int Width) Columns(Selection selection) => selection switch
    {
        Selection.Chat => (0, ChatWidth),
        Selection.Sidebar => (SidebarWidth, SidebarWidth + ChatWidth),
        _ => (0, ChatWidth + 40),
    };

    /// <summary>
    /// 滚到 offset 的一帧（可以是小数：半像素那一帧每行是相邻两行的平均，像按小数位置重画的字）；caret：输入框里的光标亮着；
    /// dimmed：整扇压暗到 78%（失焦时整扇压暗的程序那样）。
    /// </summary>
    private static ScrollFrame ChatFrame(double offset, Selection selection, bool caret, bool dimmed = false)
    {
        var (left, width) = Columns(selection);
        var right = left + ChatWidth;
        var bytes = new byte[width * 4 * Height];
        Array.Fill(bytes, (byte)255);
        void Set(int x, int y, int value)
        {
            var index = (y * width + x) * 4;
            bytes[index] = bytes[index + 1] = bytes[index + 2] = (byte)value;
        }

        void Fill(int y0, int y1, int x0, int x1, int value)
        {
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    Set(x, y, value);
                }
            }
        }

        var rng = new Rng(7);
        if (selection == Selection.Sidebar)
        {
            // 会话列表：一条 60 行，头像 + 两行字，第二条选中。
            Fill(0, Height, 0, left, 232);
            for (var item = 0; item < Height / 60; item++)
            {
                var itemTop = item * 60;
                if (item == 1)
                {
                    Fill(itemTop, itemTop + 60, 0, left, 210);
                }

                Fill(itemTop + 12, itemTop + 48, 8, 44, 80 + item * 20);
                for (var y = itemTop + 16; y < itemTop + 26; y++)
                {
                    for (var x = 52; x < 110; x++)
                    {
                        if (rng.Next() % 3 == 0)
                        {
                            Set(x, y, 40);
                        }
                    }
                }

                for (var y = itemTop + 34; y < itemTop + 42; y++)
                {
                    for (var x = 52; x < 100; x++)
                    {
                        if (rng.Next() % 4 == 0)
                        {
                            Set(x, y, 140);
                        }
                    }
                }
            }
        }

        if (selection == Selection.Desktop)
        {
            // 桌面：一块有起伏的壁纸。
            for (var y = 0; y < Height; y++)
            {
                for (var x = right; x < width; x++)
                {
                    Set(x, y, 90 + (x * 7 + y * 3) % 60 + (int)(rng.Next() % 9));
                }
            }
        }

        // 标题栏和它下面的分隔线。
        Fill(0, Title, left, right, 238);
        for (var y = 12; y < 24; y++)
        {
            for (var x = left + 16; x < left + 90; x++)
            {
                if (rng.Next() % 3 == 0)
                {
                    Set(x, y, 30);
                }
            }
        }

        Fill(Title - 1, Title, left, right, 220);
        // 对话。
        var whole = (int)offset;
        var fraction = offset - whole;
        const int rowBytes = ChatWidth * 4;
        for (var y = 0; y < ChatRows; y++)
        {
            var row = whole + y;
            for (var x = 0; x < ChatWidth; x++)
            {
                for (var channel = 0; channel < 3; channel++)
                {
                    double a = ChatPage[row * rowBytes + x * 4 + channel];
                    double b = ChatPage[(row + 1) * rowBytes + x * 4 + channel];
                    bytes[((Title + y) * width + left + x) * 4 + channel] =
                        (byte)Math.Round(a * (1 - fraction) + b * fraction, MidpointRounding.AwayFromZero);
                }
            }
        }

        // 浮动滚动条：对话那一栏最右边，跟着滚的位置走。
        var knob = Title + whole * (ChatRows - 60) / (PageRows - ChatRows);
        Fill(knob, knob + 60, right - 6, right - 2, 160);
        // 输入框：分隔线、一排工具图标、光标。
        const int inputTop = Height - Input;
        Fill(inputTop, Height, left, right, 255);
        Fill(inputTop, inputTop + 1, left, right, 220);
        for (var icon = 0; icon < 5; icon++)
        {
            var iconLeft = left + 14 + icon * 26;
            Fill(inputTop + 10, inputTop + 26, iconLeft, iconLeft + 16, 120);
        }

        if (caret)
        {
            Fill(inputTop + 40, inputTop + 58, left + 16, left + 18, 0);
        }

        if (dimmed)
        {
            for (var index = 0; index < bytes.Length; index++)
            {
                if (index % 4 != 3)
                {
                    bytes[index] = (byte)(bytes[index] * 0.78);
                }
            }
        }

        return Frame(bytes, width);
    }

    /// <summary>BGRA 字节 → 一帧（右边 Scrollbar 宽不比）。</summary>
    private static ScrollFrame Frame(byte[] bytes, int width)
    {
        var pixels = new int[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, pixels, 0, bytes.Length);
        return new ScrollFrame(width, pixels.Length / width, pixels, Scrollbar);
    }

    /// <summary>按 offsets 一帧帧喂进去（第 n 帧光标亮不亮轮着来），每一帧都要接上。</summary>
    private static ScrollCanvas StitchChat(double[] offsets, Selection selection)
    {
        var canvas = new ScrollCanvas(ChatFrame(offsets[0], selection, caret: false));
        for (var index = 1; index < offsets.Length; index++)
        {
            Assert.IsTrue(
                canvas.Append(ChatFrame(offsets[index], selection, caret: index % 2 == 1)),
                $"{selection} 滚到 {offsets[index]} 没接上：{canvas.Step} {string.Join(", ", canvas.LastAttempts)}");
        }

        return canvas;
    }

    /// <summary>
    /// 整像素滚动拼出来的长图逐像素核对对话那一栏（会话列表、桌面、滚动条那几列跟着各帧走，不核对）：
    /// 最上面那帧的标题栏 + 对话 [top, bottom) + 最下面那帧的输入框。
    /// </summary>
    private static void ExpectChat(ScrollCanvas canvas, Selection selection, int top, int bottom, bool lastCaret)
    {
        var result = canvas.Compose();
        var rows = bottom - top + Title + Input;
        Assert.AreEqual(rows, result.Height, $"{selection} 长图高");
        var (left, width) = Columns(selection);
        var topFrame = ChatFrame(top, selection, caret: false);
        var bottomFrame = ChatFrame(bottom - ChatRows, selection, lastCaret);
        var mismatched = 0;
        var first = -1;
        for (var y = 0; y < rows; y++)
        {
            for (var x = left; x < left + ChatWidth - 8; x++)
            {
                var want = y < Title
                    ? topFrame.Pixels[y * width + x]
                    : y >= rows - Input
                        ? bottomFrame.Pixels[(Height - (rows - y)) * width + x]
                        : BitConverter.ToInt32(ChatPage, ((top + y - Title) * ChatWidth + x - left) * 4);
                if (result.Pixels[y * width + x] != want)
                {
                    mismatched++;
                    first = first < 0 ? y : first;
                    break;
                }
            }
        }

        Assert.AreEqual(0, mismatched, $"{selection} 第一处不一致在第 {first} 行，共 {mismatched} 行");
    }

    /// <summary>往下翻、手在触控板上一甩越滚越慢；位移不均匀，有 1 行的也有半屏的。</summary>
    private static readonly double[] Down = [100, 113, 160, 165, 255, 286, 330, 331, 400, 512, 560, 610, 700];

    private static readonly double[] Inertia = [100, 180, 240, 285, 318, 342, 360, 372, 380, 385, 388, 389];

    [TestMethod]
    [DataRow(Selection.Chat)]
    [DataRow(Selection.Sidebar)]
    [DataRow(Selection.Desktop)]
    public void StitchesChatWindow(Selection selection)
    {
        // 选区里有不跟着滚、又有内容的竖条（会话列表、桌面、比较区里的浮动滚动条）时整行一行都对不上：按段投票接上，往上翻（聊天记录）也一样。
        foreach (var offsets in new[] { Down, Inertia })
        {
            var lastCaret = (offsets.Length - 1) % 2 == 1;
            ExpectChat(StitchChat(offsets, selection), selection, (int)offsets[0], (int)offsets[^1] + ChatRows, lastCaret);
            var up = Enumerable.Reverse(offsets).Select(offset => offset + 600).ToArray();
            ExpectChat(StitchChat(up, selection), selection, (int)up[^1], (int)up[0] + ChatRows, lastCaret: false);
        }
    }

    [TestMethod]
    [DataRow(Selection.Chat)]
    [DataRow(Selection.Sidebar)]
    [DataRow(Selection.Desktop)]
    public void RelocatesAfterScrollingTooFast(Selection selection)
    {
        // 滚太快和上一帧没有重叠（对不上），再滚回已经拼过、但和上一帧也不重叠的地方：在拼好的长图里按段找回位置接着拼。
        var canvas = StitchChat([100, 300, 500, 700], selection);
        ExpectKept(canvas, ChatFrame(1500, selection, caret: false), ScrollStep.Lost);
        ExpectGrown(canvas, ChatFrame(150, selection, caret: true), 0);
        Assert.IsTrue(canvas.Append(ChatFrame(190, selection, caret: false)), $"找回位置后接着滚没接上：{string.Join(", ", canvas.LastAttempts)}");
        Assert.AreEqual(700 - 100 + Height, canvas.Height);
    }

    [TestMethod]
    [DataRow(Selection.Chat)]
    [DataRow(Selection.Sidebar)]
    [DataRow(Selection.Desktop)]
    public void StitchesChatAtHalfPixels(Selection selection)
    {
        // 停在小数位置的滚动：上一帧是糊开的、这一帧是实的（或反过来）都要接上，往上翻也一样；每道半像素的接缝最多差半行。
        double[] half = [100, 113.5, 160, 165.5, 255, 286.5, 330, 331.5, 400, 512.5, 560];
        foreach (var offsets in new[] { half, Enumerable.Reverse(half).Select(offset => offset + 600).ToArray() })
        {
            var canvas = StitchChat(offsets, selection);
            var span = (int)Math.Abs(offsets[^1] - offsets[0]);
            Assert.IsTrue(Math.Abs(canvas.Height - (span + Height)) <= 5, $"{selection} 长图 {canvas.Height} 行，应约 {span + Height}");
        }
    }

    [TestMethod]
    public void RestartsWhenTheWindowDimsBeforeScrolling()
    {
        // fd2dcd42：失焦时整扇压暗的程序，长截图的第一帧截在压暗之前，之后每一帧都对不上。还没开始滚、也没拼上过东西时拿压暗后的那一帧
        // 重新当第一帧，接着滚就一路接上，长图是压暗后的样子。
        var canvas = new ScrollCanvas(ChatFrame(100, Selection.Chat, caret: false));
        var dim = ChatFrame(100, Selection.Chat, caret: false, dimmed: true);
        ExpectKept(canvas, dim, ScrollStep.Lost, "整扇压暗是对不上，不是没动");
        Assert.IsTrue(ScrollPacer.Restarts(ScrollStep.Lost, hasScrolled: false, stitched: false));
        Assert.IsFalse(ScrollPacer.Restarts(ScrollStep.Lost, hasScrolled: true, stitched: false));
        Assert.IsFalse(ScrollPacer.Restarts(ScrollStep.Lost, hasScrolled: false, stitched: true));
        Assert.IsFalse(ScrollPacer.Restarts(ScrollStep.Unchanged, hasScrolled: false, stitched: false));
        canvas = new ScrollCanvas(dim);
        foreach (var offset in new[] { 160.0, 250, 330 })
        {
            Assert.IsTrue(
                canvas.Append(ChatFrame(offset, Selection.Chat, caret: false, dimmed: true)),
                $"重取第一帧后滚到 {offset} 没接上：{string.Join(", ", canvas.LastAttempts)}");
        }

        Assert.AreEqual(330 - 100 + Height, canvas.Height);
        Assert.AreEqual(0, canvas.Top);
    }

    /// <summary>
    /// 一条条一模一样的消息（同一个头像、同样大的气泡，一条 112 行），每条只有一个不同的字，字每帧都画得有一两级不一样
    /// （小数位置上的抗锯齿）：头像在错开整数条的位置上也逐字节对得上，字逐字节哪儿都对不上。
    /// </summary>
    private const int Pitch = 112;
    private const int LetterRows = 2000;

    /// <summary>第几行第几列是不是字。</summary>
    private static readonly bool[] LetterInk = BuildLetterInk();

    private static bool[] BuildLetterInk()
    {
        var ink = new bool[ChatWidth * LetterRows];
        var top = 16;
        var message = 0UL;
        while (top + Pitch < LetterRows)
        {
            var rng = new Rng(900 + message);
            for (var row = top + 10; row < top + 26; row++)
            {
                for (var x = 276; x < 292; x++)
                {
                    if (rng.Next() % 3 == 0)
                    {
                        ink[row * ChatWidth + x] = true;
                    }
                }
            }

            top += Pitch;
            message++;
        }

        return ink;
    }

    private static ScrollFrame LetterFrame(int offset, int seed)
    {
        var pixels = new int[ChatWidth * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < ChatWidth; x++)
            {
                var value = y < Title ? 50 : y >= Height - Input ? 40 : 30;
                if (y >= Title && y < Height - Input)
                {
                    var row = offset + y - Title;
                    var message = (row - 16) % Pitch;
                    if (row >= 16 && message < 36 && x >= 260 && x < 308)
                    {
                        value = 90;
                    }

                    if (row >= 16 && message < 64 && x >= 300 && x < 348)
                    {
                        value = 100 + (message * 17 + x * 5) % 80;
                    }

                    if (LetterInk[row * ChatWidth + x])
                    {
                        value = 200 + (seed * 3 + x * 7 + y * 13) % 5;
                    }
                }

                pixels[y * ChatWidth + x] = unchecked((int)0xFF000000) | value << 16 | value << 8 | value;
            }
        }

        return new ScrollFrame(ChatWidth, Height, pixels, Scrollbar);
    }

    [TestMethod]
    public void StitchesRepeatedMessages()
    {
        // 00b7b6c2（微信真帧）：投票分不出对的位移和错开一条消息的，原来一直报对不上；也会投给错开一条的那个，长图里多出、少掉几条。
        // 现在挑出候选逐段比字差多少。
        int[] down = [100, 130, 170, 200, 250, 290, 330, 400, 440, 500, 570, 600, 640];
        foreach (var offsets in new[] { down, Enumerable.Reverse(down).Select(offset => offset + 500).ToArray() })
        {
            var canvas = new ScrollCanvas(LetterFrame(offsets[0], 0));
            for (var index = 1; index < offsets.Length; index++)
            {
                Assert.IsTrue(
                    canvas.Append(LetterFrame(offsets[index], index)),
                    $"从 {offsets[0]} 滚到 {offsets[index]} 没接上：{string.Join(", ", canvas.LastAttempts)}");
            }

            Assert.AreEqual(Math.Abs(offsets[^1] - offsets[0]) + Height, canvas.Height, $"从 {offsets[0]} 滚到 {offsets[^1]}");
        }
    }

    // —— 下面照 mac ScrollStitcherTests.swift：长页面每 20 行里 14 行「文字」（每行随机墨点）、6 行空白，帧上盖固定的吸顶栏、
    // 带闪烁光标的页脚和随滚动移动的滚动条。

    private const int PageWidth = 120;
    private const int PageHeight = 200;
    private const int Header = 24;
    private const int Footer = 30;

    private static readonly byte[] TextPage = BuildTextPage();

    private static byte[] BuildTextPage()
    {
        var rng = new Rng(42);
        var bytes = new byte[PageWidth * 4 * 3000];
        Array.Fill(bytes, (byte)255);
        for (var y = 0; y < 3000; y++)
        {
            if (y % 20 >= 14)
            {
                continue;
            }

            for (var x = 4; x < PageWidth - Scrollbar - 4; x++)
            {
                if (rng.Next() % 5 == 0)
                {
                    var gray = (byte)(rng.Next() % 160);
                    var index = (y * PageWidth + x) * 4;
                    bytes[index] = bytes[index + 1] = bytes[index + 2] = gray;
                }
            }
        }

        return bytes;
    }

    /// <summary>滚到 offset 的一帧（BGRA，rows 行高）：chrome 时盖上吸顶栏和页脚（caret：页脚里的光标亮着），右边画滚动条。</summary>
    private static byte[] TextBytes(int offset, bool caret = false, int rows = PageHeight, bool chrome = true)
    {
        const int rowBytes = PageWidth * 4;
        var bytes = TextPage.AsSpan(offset * rowBytes, rows * rowBytes).ToArray();
        void Fill(int y0, int y1, int x0, int x1, byte value)
        {
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    var index = (y * PageWidth + x) * 4;
                    bytes[index] = bytes[index + 1] = bytes[index + 2] = value;
                }
            }
        }

        if (chrome)
        {
            Fill(0, Header, 0, PageWidth, 60);
            Fill(8, 14, 10, 50, 230);
            Fill(rows - Footer, rows, 0, PageWidth, 235);
            Fill(rows - Footer + 6, rows - 6, 10, 100, 255);
            if (caret)
            {
                Fill(rows - Footer + 9, rows - 9, 14, 16, 0);
            }
        }

        var knob = offset * (rows - 40) / 2800;
        Fill(knob, knob + 40, PageWidth - 6, PageWidth - 2, 120);
        return bytes;
    }

    private static ScrollFrame TextFrame(int offset, bool caret = false) => Frame(TextBytes(offset, caret), PageWidth);

    /// <summary>接上了，长图多了 grown 行（负的是少了）。</summary>
    private static void ExpectGrown(ScrollCanvas canvas, ScrollFrame next, int grown)
    {
        var before = canvas.Height;
        Assert.IsTrue(canvas.Append(next), $"没接上：{canvas.Step} {string.Join(", ", canvas.LastAttempts)}");
        Assert.AreEqual(grown, canvas.Height - before, string.Join(", ", canvas.LastAttempts));
    }

    /// <summary>没接上，原因是 step；长图不变。</summary>
    private static void ExpectKept(ScrollCanvas canvas, ScrollFrame next, ScrollStep step, string what = "")
    {
        var before = canvas.Height;
        Assert.IsFalse(canvas.Append(next), $"{what} 接上了：{string.Join(", ", canvas.LastAttempts)}");
        Assert.AreEqual(step, canvas.Step, $"{what} {string.Join(", ", canvas.LastAttempts)}");
        Assert.AreEqual(before, canvas.Height, what);
    }

    /// <summary>期望的长图：最上面那帧的吸顶栏 + 页面 [top + Header, bottom − Footer) + 最下面那帧的页脚；滚动条那几列不核对。</summary>
    private static void ExpectText(ScrollCanvas canvas, int top, int bottom, byte[] topFrame, byte[] bottomFrame, bool chrome = true)
    {
        var result = canvas.Compose();
        Assert.AreEqual(bottom - top, result.Height);
        const int rowBytes = PageWidth * 4;
        var (header, footer) = chrome ? (Header, Footer) : (0, 0);
        var want = new byte[result.Height * rowBytes];
        topFrame.AsSpan(0, header * rowBytes).CopyTo(want);
        TextPage.AsSpan((top + header) * rowBytes, (bottom - footer - top - header) * rowBytes).CopyTo(want.AsSpan(header * rowBytes));
        bottomFrame.AsSpan(bottomFrame.Length - footer * rowBytes).CopyTo(want.AsSpan((result.Height - footer) * rowBytes));
        var wanted = new int[want.Length / 4];
        Buffer.BlockCopy(want, 0, wanted, 0, want.Length);
        for (var y = 0; y < result.Height; y++)
        {
            for (var x = 0; x < PageWidth - Scrollbar; x++)
            {
                if (result.Pixels[y * PageWidth + x] != wanted[y * PageWidth + x])
                {
                    Assert.Fail($"第一处不一致在第 {y} 行");
                }
            }
        }
    }

    [TestMethod]
    public void StitchesDownWithHeaderAndBlinkingFooter()
    {
        // 步长不一：小步、大步（重叠只剩一点）、1 像素；光标每帧闪一下（页脚不能估小）。
        var first = TextBytes(100);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        var last = first;
        foreach (var (offset, index) in new[] { 103, 140, 230, 231, 330, 420, 470 }.Select((value, at) => (value, at)))
        {
            last = TextBytes(offset, caret: index % 2 == 0);
            var before = canvas.Height;
            Assert.IsTrue(canvas.Append(Frame(last, PageWidth)), $"滚到 {offset} 没对上：{string.Join(", ", canvas.LastAttempts)}");
            Assert.IsTrue(canvas.Height > before, $"滚到 {offset} 没长");
        }

        ExpectText(canvas, 100, 470 + PageHeight, first, last);
    }

    [TestMethod]
    public void StitchesLargeRegionAtMaxLead()
    {
        // 整屏那么高的选区，每步滚出自动滚动允许的最大领先（半个选区高）或差一点：吸顶栏、闪烁的页脚照样一步步接上、逐像素对得上。
        const int rows = 1400;
        const int lead = (int)(rows * ScrollPacer.MaxLead);
        var first = TextBytes(0, rows: rows);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        var last = first;
        foreach (var (offset, index) in new[] { lead, lead + lead - 37, 1600 }.Select((value, at) => (value, at)))
        {
            last = TextBytes(offset, caret: index % 2 == 0, rows);
            Assert.IsTrue(canvas.Append(Frame(last, PageWidth)), $"滚到 {offset} 没对上：{string.Join(", ", canvas.LastAttempts)}");
        }

        ExpectText(canvas, 0, 1600 + rows, first, last);
    }

    [TestMethod]
    public void StitchesUpLikeAChatHistory()
    {
        // 往上拼：最上面是最后一帧的吸顶栏，最下面还是第一帧的页脚。
        var first = TextBytes(1500, caret: true);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        var last = first;
        foreach (var (offset, index) in new[] { 1450, 1380, 1379, 1300, 1210 }.Select((value, at) => (value, at)))
        {
            last = TextBytes(offset, caret: index % 2 == 1);
            Assert.IsTrue(canvas.Append(Frame(last, PageWidth)), $"滚到 {offset} 没对上：{string.Join(", ", canvas.LastAttempts)}");
        }

        Assert.AreEqual(ScrollDirection.Up, canvas.Grown);
        ExpectText(canvas, 1210, 1500 + PageHeight, last, first);
    }

    [TestMethod]
    public void RecoversAfterScrollingTooFast()
    {
        // 一下滚出一整屏：没有重叠，不接、不算没动；往回滚到和上一帧有重叠的地方，接着往下拼。
        var first = TextBytes(0);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        ExpectGrown(canvas, TextFrame(80), 80);
        ExpectKept(canvas, TextFrame(400), ScrollStep.Lost);
        var last = TextBytes(200);
        ExpectGrown(canvas, Frame(last, PageWidth), 120);
        ExpectText(canvas, 0, 200 + PageHeight, first, last);
    }

    /// <summary>鼠标悬停的高亮：rows 这几行的白底变成浅灰（字还在），像列表里光标下的那一行。</summary>
    private static byte[] Hovered(byte[] frame, int from, int to)
    {
        var bytes = (byte[])frame.Clone();
        for (var index = from * PageWidth * 4; index < to * PageWidth * 4; index++)
        {
            if (bytes[index] == 255 && index % 4 != 3)
            {
                bytes[index] = 236;
            }
        }

        return bytes;
    }

    [TestMethod]
    public void HoverHighlightIsNotLost()
    {
        // 列表上每滚一下停住，光标下那行的高亮就换一次——没滚、原地变了十几二十行（超过一成），不算对不上。
        var first = TextBytes(300);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        ExpectKept(canvas, Frame(Hovered(first, 60, 90), PageWidth), ScrollStep.Unchanged, "悬停高亮算没动");
        // 带着高亮接着滚，照样接得上。
        var next = TextBytes(340);
        ExpectGrown(canvas, Frame(Hovered(next, 120, 150), PageWidth), 40);
        // 停住后高亮从一行换到另一行：两处都变了（60 行，三成）。
        ExpectKept(canvas, Frame(Hovered(next, 40, 70), PageWidth), ScrollStep.Unchanged, "高亮换了一行算没动");
        // 真滚出一整屏（原地不变的只剩吸顶栏和页脚）还是对不上。
        ExpectKept(canvas, TextFrame(900), ScrollStep.Lost, "滚出一整屏是对不上");
    }

    [TestMethod]
    public void IgnoresStillFramesAndSmallChanges()
    {
        // 原样、只有光标闪了一下都算没动。
        var canvas = new ScrollCanvas(TextFrame(300));
        ExpectKept(canvas, TextFrame(300), ScrollStep.Unchanged);
        ExpectKept(canvas, TextFrame(300, caret: true), ScrollStep.Unchanged);
        // 往上滚接在顶上；再滚回来，在已经拼好的范围里，只挪位置。
        ExpectGrown(canvas, TextFrame(250), 50);
        ExpectGrown(canvas, TextFrame(280), 0);
    }

    [TestMethod]
    public void RelocatesInsideTheCanvas()
    {
        // 往下拼到 400，一下滚回 100（和上一帧没有重叠）：在已经拼好的长图里找到位置，不报对不上；
        // 再一下滚到 450（和上一帧还是没有重叠，但压着长图的下沿）：从长图上接着往下拼。
        var first = TextBytes(0);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        foreach (var offset in new[] { 80, 160, 240, 320, 400 })
        {
            ExpectGrown(canvas, TextFrame(offset), 80);
        }

        ExpectGrown(canvas, TextFrame(100), 0);
        ExpectGrown(canvas, TextFrame(150), 0);
        var last = TextBytes(450, caret: true);
        ExpectGrown(canvas, Frame(last, PageWidth), 50);
        ExpectText(canvas, 0, 450 + PageHeight, first, last);
        // 从 100 一下滚到只压着长图下沿一小截的地方（能比的行不到这一帧的四分之一）：不接，宁可报对不上；往回滚一点、压得多了就接上。
        ExpectGrown(canvas, TextFrame(100), 0);
        ExpectKept(canvas, TextFrame(570), ScrollStep.Lost);
        ExpectGrown(canvas, TextFrame(520), 70);

        // 往上翻的那头一样：滚到长图上面一点，从长图顶上接着往上拼。Top 跟着往负数走，预览往回看的位置靠它换算。
        var bottomFrame = TextBytes(1500);
        var upward = new ScrollCanvas(Frame(bottomFrame, PageWidth));
        foreach (var offset in new[] { 1420, 1340, 1260 })
        {
            ExpectGrown(upward, TextFrame(offset), 80);
        }

        ExpectGrown(upward, TextFrame(1500), 0);
        var topFrame = TextBytes(1200);
        ExpectGrown(upward, Frame(topFrame, PageWidth), 60);
        Assert.AreEqual(ScrollDirection.Up, upward.Grown);
        Assert.AreEqual(1200 - 1500, upward.Top);
        ExpectText(upward, 1200, 1500 + PageHeight, topFrame, bottomFrame);
    }

    /// <summary>页面到第 end 行就完了，再往下是滚过头露出来的纯色底。</summary>
    private static ScrollFrame Overscrolled(int offset, int end, bool chrome = false)
    {
        const int rowBytes = PageWidth * 4;
        var bytes = TextBytes(offset, chrome: chrome);
        // 内容区（吸顶栏以下、页脚以上）里页面第 end 行以下的那几行。
        var bottom = PageHeight - (chrome ? Footer : 0);
        var blank = Math.Min(Math.Max(offset + bottom - end, 0), bottom - (chrome ? Header : 0));
        for (var index = (bottom - blank) * rowBytes; index < bottom * rowBytes; index++)
        {
            bytes[index] = (byte)(index % 4 == 3 ? 255 : 236);
        }

        return Frame(bytes, PageWidth);
    }

    [TestMethod]
    public void TrimsOverscrollAfterBounce()
    {
        // 滚过头 60 行，弹回 20，再弹回原位：露出来的纯色底一行都不留。
        var first = TextBytes(500, chrome: false);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        ExpectGrown(canvas, Overscrolled(560, end: 700), 60);
        ExpectGrown(canvas, Overscrolled(540, end: 700), -20);
        ExpectGrown(canvas, Overscrolled(500, end: 700), -40);
        ExpectText(canvas, 500, 700, first, first, chrome: false);
    }

    [TestMethod]
    public void TrimsMultiFrameBounceWithFooter()
    {
        // 40 毫秒一帧的真实回弹：越界 20、35、42 行，再弹回 30、15、5、0；带页脚。
        const int end = 1000;
        const int rest = end - PageHeight + Footer;
        var first = TextBytes(rest - 120);
        var canvas = new ScrollCanvas(Frame(first, PageWidth));
        foreach (var over in new[] { -60, 20, 35, 42, 30, 15, 5, 0 })
        {
            Assert.IsTrue(
                canvas.Append(Overscrolled(rest + over, end, chrome: true)), $"越界 {over} 没对上：{string.Join(", ", canvas.LastAttempts)}");
        }

        ExpectText(canvas, rest - 120, end + Footer, first, TextBytes(rest));
    }

    [TestMethod]
    public void KeepsInkWhenScrollingBackALittle()
    {
        // 往下拼一段后往回滚 1–8 行：长图末尾要丢的行只有全是空白才能丢，有字的一行都不能少。
        for (var start = 100; start < 140; start += 3)
        {
            for (var back = 1; back <= 8; back++)
            {
                var first = TextBytes(start);
                var canvas = new ScrollCanvas(Frame(first, PageWidth));
                var grownTo = start + 60;
                canvas.Append(TextFrame(grownTo));
                var last = TextBytes(grownTo - back);
                canvas.Append(Frame(last, PageWidth));
                for (var row = start + canvas.Height - Footer; row < grownTo + PageHeight - Footer; row++)
                {
                    Assert.IsTrue(
                        TextPage.AsSpan(row * PageWidth * 4, PageWidth * 4).IndexOfAnyExcept((byte)255) < 0,
                        $"从 {start} 拼到 {grownTo} 再回滚 {back} 行，丢了有字的行");
                }

                ExpectText(canvas, start, start + canvas.Height, first, last);
            }
        }
    }

    [TestMethod]
    public void StopsAtMaxHeight()
    {
        // 接上就超过最长了：整帧不接，图停在原来那么长；在已经拼好的范围里往回滚照样认得出在哪。
        var canvas = new ScrollCanvas(TextFrame(0), 300);
        ExpectGrown(canvas, TextFrame(90), 90);
        ExpectKept(canvas, TextFrame(180), ScrollStep.Full);
        Assert.AreEqual(290, canvas.Height);
        ExpectGrown(canvas, TextFrame(40), 0);

        // 宽的选区按像素数算（最多 4000 万个），窄的是 30000 行。
        Assert.AreEqual(30000, new ScrollCanvas(new ScrollFrame(1000, 2, new int[2000])).MaxHeight);
        Assert.AreEqual(10000, new ScrollCanvas(new ScrollFrame(4000, 2, new int[8000])).MaxHeight);
    }

    [TestMethod]
    public void FramesPreparedOffMainStitchTheSame()
    {
        // 会话在线程池上算帧、找位移，回到 UI 线程再接：每一帧的结果和拼出来的长图，和当场算的一模一样；准备时不动画布。
        var first = Frame(TextBytes(100), PageWidth);
        var (direct, prepared) = (new ScrollCanvas(first), new ScrollCanvas(first));
        foreach (var (offset, index) in new[] { 103, 140, 140, 230, 90, 330, 470, 1200 }.Select((value, at) => (value, at)))
        {
            var bytes = TextBytes(offset, caret: index % 2 == 0);
            var before = prepared.Height;
            var step = Task.Run(() => prepared.Prepare(Frame(bytes, PageWidth))).GetAwaiter().GetResult();
            Assert.AreEqual(before, prepared.Height, $"滚到 {offset}：准备时不动画布");
            Assert.AreEqual(direct.Append(Frame(bytes, PageWidth)), prepared.Apply(step), $"滚到 {offset}");
            Assert.AreEqual(direct.Step, prepared.Step, $"滚到 {offset}");
            Assert.AreEqual(direct.Height, prepared.Height, $"滚到 {offset}");
        }

        CollectionAssert.AreEqual(direct.Compose().Pixels, prepared.Compose().Pixels);
        // 大小不对的帧：算对不上，图不变。
        var height = prepared.Height;
        var wrong = prepared.Prepare(Frame(new byte[PageWidth / 2 * 4 * PageHeight], PageWidth / 2));
        Assert.IsFalse(prepared.Apply(wrong));
        Assert.AreEqual(ScrollStep.Lost, prepared.Step);
        Assert.AreEqual(height, prepared.Height);
    }

    [TestMethod]
    public void RowHashSeesEveryByte()
    {
        // 一行 37 个像素里任何一个字节、最高或最低那一位变了，行哈希都不一样；同样的一行在帧里哪个位置都一样。
        const int width = 37;
        var bytes = new byte[width * 4];
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = unchecked((byte)(index * 73 + 11));
        }

        // 不留滚动条那几列，整行都算。
        static uint[] Hashes(byte[] rows)
        {
            var pixels = new int[rows.Length / 4];
            Buffer.BlockCopy(rows, 0, pixels, 0, rows.Length);
            return new ScrollFrame(width, pixels.Length / width, pixels).Hashes;
        }

        var seen = new HashSet<uint> { Hashes(bytes)[0] };
        Assert.AreEqual(Hashes(bytes)[0], Hashes([.. bytes, .. bytes])[1]);
        for (var index = 0; index < bytes.Length; index++)
        {
            foreach (var bit in new[] { 1, 128 })
            {
                bytes[index] ^= (byte)bit;
                seen.Add(Hashes(bytes)[0]);
                bytes[index] ^= (byte)bit;
            }
        }

        Assert.AreEqual(1 + bytes.Length * 2, seen.Count);
    }

    /// <summary>像文字的页面：每 20 行一行字，每列随机有一笔竖画（起止行、深浅随机），上下相邻的行大多一样。一个像素一个灰度。</summary>
    private static readonly byte[] Strokes = BuildStrokes();

    private static byte[] BuildStrokes()
    {
        var rng = new Rng(7);
        var gray = new byte[PageWidth * 1000];
        Array.Fill(gray, (byte)255);
        for (var line = 0; line < 50; line++)
        {
            for (var x = 4; x < PageWidth - Scrollbar - 4; x++)
            {
                if (rng.Next() % 3 != 0)
                {
                    continue;
                }

                var start = (int)(rng.Next() % 6);
                var length = 3 + (int)(rng.Next() % 4);
                var value = (byte)(rng.Next() % 120);
                for (var y = line * 20 + start; y < line * 20 + start + length; y++)
                {
                    gray[y * PageWidth + x] = value;
                }
            }
        }

        return gray;
    }

    /// <summary>
    /// 滚到 offset 的一帧（可以带半像素：每行是相邻两行的平均，像网页按小数位置重画的字）。mobile：电脑上的移动端网页，中间一栏是这一页、
    /// 两边灰底留白；panel：右边再盖一块原地不动、有字的面板（开着的开发者工具）。
    /// </summary>
    private static ScrollFrame StrokesFrame(double offset, bool mobile = false, bool panel = false)
    {
        var top = (int)offset;
        var mixed = offset != top;
        var width = mobile ? 360 : PageWidth;
        var column = mobile ? 100 : 0;
        var pixels = new int[width * PageHeight];
        for (var y = 0; y < PageHeight; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var value = 236;
                if (x >= column && x < column + PageWidth)
                {
                    var index = (top + y) * PageWidth + x - column;
                    value = mixed ? (Strokes[index] + Strokes[index + PageWidth]) / 2 : Strokes[index];
                }
                else if (panel && x is >= 260 and < 350 && (x * 7 + y / 9 * 13) % 5 == 0 && y % 9 < 6)
                {
                    value = 90;
                }

                pixels[y * width + x] = unchecked((int)0xFF000000) | value * 0x010101;
            }
        }

        return new ScrollFrame(width, PageHeight, pixels, Scrollbar);
    }

    /// <summary>整像素、半像素交替着滚：每一帧都要接上，长度差不出一两行；一下滚出一整屏照样对不上，不误接。</summary>
    private static void StitchStrokes(bool mobile, bool panel)
    {
        var canvas = new ScrollCanvas(StrokesFrame(100, mobile, panel));
        foreach (var offset in new[] { 130.5, 161, 191.5, 236, 270.5 })
        {
            var before = canvas.Height;
            Assert.IsTrue(canvas.Append(StrokesFrame(offset, mobile, panel)), $"滚到 {offset} 没对上：{string.Join(", ", canvas.LastAttempts)}");
            Assert.IsTrue(canvas.Height > before, $"滚到 {offset} 没长");
        }

        Assert.IsTrue(Math.Abs(canvas.Height - (270 + PageHeight - 100)) <= 2, $"长图 {canvas.Height} 行");
        ExpectKept(canvas, StrokesFrame(600.5, mobile, panel), ScrollStep.Lost);
    }

    [TestMethod]
    public void StitchesFractionalScrolling() => StitchStrokes(mobile: false, panel: false);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void StitchesMobileLayoutBesideStillColumns(bool panel) => StitchStrokes(mobile: true, panel);

    [TestMethod]
    public void RepeatingContentTakesTheLargestOverlap()
    {
        // 整页都是同一小段（周期 20 行）重复：往哪个整周期位移都一模一样，分不出滚了几个周期。取重叠最多的那个（长图看着是接上的，
        // 只是少了几段一样的）；自动滚动时只在它滚的方向里取：往下长 7 行、往上长 13 行。
        const int rowBytes = PageWidth * 4;
        var count = PageHeight / 20 + 10;
        var repeated = new byte[count * 20 * rowBytes];
        for (var tile = 0; tile < count; tile++)
        {
            TextPage.AsSpan(0, 20 * rowBytes).CopyTo(repeated.AsSpan(tile * 20 * rowBytes));
        }

        ScrollFrame At(int offset) => Frame(repeated.AsSpan(offset * rowBytes, PageHeight * rowBytes).ToArray(), PageWidth);
        foreach (var (direction, grown) in new (ScrollDirection?, int)[] { (null, 7), (ScrollDirection.Down, 7), (ScrollDirection.Up, 13) })
        {
            var canvas = new ScrollCanvas(At(0));
            Assert.IsTrue(canvas.Append(At(47), direction), $"{direction}：{string.Join(", ", canvas.LastAttempts)}");
            Assert.AreEqual(PageHeight + grown, canvas.Height, $"{direction}：{string.Join(", ", canvas.LastAttempts)}");
        }
    }
}
