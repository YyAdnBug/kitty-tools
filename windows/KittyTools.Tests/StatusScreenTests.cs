// PLAN-v12 第 3 批：状态屏的纯逻辑（照 mac StatusScreenTests.swift 的口径）：状态列表的收拾和合并、和 mac 一样的 JSON、
// 退出判断（按住 Esc / 按住提示 2 秒，别的触碰取消）、退出密码（按扫描码认数字、错满 5 次收起）、小字、结束的一句话、眼睛探头。
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class StatusScreenTests
{
    private static StatusInput Down(int key, bool repeat = false, bool modifiers = false, int scan = 0)
        => new(StatusInputKind.KeyDown, key, scan, false, repeat, modifiers);

    private static StatusInput Up(int key) => new(StatusInputKind.KeyUp, key);

    [TestMethod]
    public void Sanitized_CleansTitlesDropsBadOnesAndCaps()
    {
        var presets = new List<StatusPreset?>
        {
            new() { Id = "a", Title = "  多行\n标题  ", Detail = "  ", Symbol = "hand.raised.fill", Style = "sign", Power = "awake", AutoEndMinutes = 7 },
            new() { Id = "b", Title = "   ", Style = "sign", Power = "awake" },
            new() { Id = "a", Title = "重复的 id", Style = "sign", Power = "awake" },
            new() { Id = "c", Title = "不认识的样式", Style = "blur", Power = "awake" },
            new() { Id = "d", Title = new string('长', 40), Detail = new string('说', 70), Symbol = "rocket", Style = "dim", Power = "displayOn" },
            null,
        };
        var result = StatusPresets.Sanitized(presets);
        Assert.AreEqual(2, result.Count);
        Assert.AreEqual("多行 标题", result[0].Title);
        Assert.IsNull(result[0].Detail);
        Assert.AreEqual("raised-hand", result[0].Symbol, "旧的系统符号名换成对应的表情");
        Assert.AreEqual(0, result[0].AutoEndMinutes, "不是可选值的当「不结束」");
        Assert.AreEqual(StatusPresets.MaxTitle, StatusPresets.Length(result[1].Title));
        Assert.AreEqual(StatusPresets.MaxDetail, StatusPresets.Length(result[1].Detail!));
        Assert.AreEqual("  多行\n标题  ", presets[0]!.Title, "不改传进来的");

        // 字形簇算一个字：emoji 不被从中间截开。
        var emoji = StatusPresets.Sanitized(new[] { new StatusPreset { Id = "e", Title = string.Concat(Enumerable.Repeat("👋🏽", 31)), Style = "sign", Power = "awake" } });
        Assert.AreEqual(30, StatusPresets.Length(emoji[0].Title));

        var many = Enumerable.Range(0, 30).Select(i => new StatusPreset { Id = $"id{i}", Title = $"t{i}" });
        Assert.AreEqual(StatusPresets.MaxCount, StatusPresets.Sanitized(many).Count);
    }

    [TestMethod]
    public void Load_FallsBackToBuiltIn()
    {
        // R123：自带的第四个「清洁键盘」（mac issue #60）
        CollectionAssert.AreEqual(new[] { "clean", "busy", "back", "keys" }, StatusPresets.Load(null).Select(p => p.Id).ToList());
        CollectionAssert.AreEqual(new[] { "clean", "busy", "back", "keys" }, StatusPresets.Load(new List<StatusPreset>()).Select(p => p.Id).ToList());
        var builtIn = StatusPresets.BuiltIn();
        Assert.AreEqual("blackout", builtIn[0].Style);
        Assert.AreEqual(5, builtIn[0].AutoEndMinutes);
        Assert.AreEqual("displayOn", builtIn[1].Power);
        Assert.AreEqual("电脑正在跑任务，别动键盘和鼠标", builtIn[1].Detail);
        Assert.AreEqual(StatusPresets.Clear, builtIn[3].Style);
        Assert.IsFalse(builtIn[3].BlocksPointer, "清洁键盘只拦键盘，鼠标留着按胶囊退出");
        Assert.AreEqual(5, builtIn[3].AutoEndMinutes);
    }

    [TestMethod]
    public void ListOperations()
    {
        var list = StatusPresets.Load(null);
        Assert.AreEqual(5, StatusPresets.Adding(StatusPresets.New("x"), list).Count);
        CollectionAssert.AreEqual(new[] { "busy", "clean", "back", "keys" }, StatusPresets.Moving("clean", 1, list).Select(p => p.Id).ToList());
        CollectionAssert.AreEqual(new[] { "clean", "busy", "back", "keys" }, StatusPresets.Moving("clean", -1, list).Select(p => p.Id).ToList());
        var one = StatusPresets.Removing("keys", StatusPresets.Removing("busy", StatusPresets.Removing("clean", list)));
        Assert.AreEqual(1, one.Count);
        Assert.AreEqual(1, StatusPresets.Removing("back", one).Count, "至少留一个");
        CollectionAssert.AreEqual(new[] { "back", "clean", "busy", "keys" }, StatusPresets.RestoringBuiltIns(one).Select(p => p.Id).ToList());
        Assert.IsTrue(StatusPresets.IsPristine(list[0]));
        var renamed = list[0].Copy();
        renamed.Title = "   ";
        Assert.AreEqual("清洁屏幕", StatusPresets.Updating(list, renamed)[0].Title, "标题删光了留着原来的");
        renamed.Title = "擦一下";
        Assert.IsFalse(StatusPresets.IsPristine(StatusPresets.Updating(list, renamed)[0]));
        Assert.AreEqual("还没填标题", StatusPresets.Problem(new StatusPreset { Title = " " }));
        Assert.IsNull(StatusPresets.Problem(list[1]));
    }

    [TestMethod]
    public void SummaryAndAutoEnd()
    {
        var list = StatusPresets.BuiltIn();
        Assert.AreEqual("熄屏 · 5 分钟后结束", StatusPresets.Summary(list[0]));
        Assert.AreEqual("透出 · 屏幕常亮", StatusPresets.Summary(list[1]));
        Assert.AreEqual("告示 · 不睡眠", StatusPresets.Summary(list[2]));
        Assert.AreEqual("不遮屏 · 5 分钟后结束", StatusPresets.Summary(list[3]));
        var quiet = list[2].Copy();
        quiet.ShowsTime = false;
        Assert.AreEqual("告示 · 不显示时间 · 不睡眠", StatusPresets.Summary(quiet));
        Assert.AreEqual("不结束", StatusPresets.AutoEndTitle(0));
        Assert.AreEqual("1 小时", StatusPresets.AutoEndTitle(60));
        Assert.AreEqual("15 分钟", StatusPresets.AutoEndTitle(15));
    }

    [TestMethod]
    public void Merged_UpdatesByIdKeepsLocalOnes()
    {
        var local = StatusPresets.Load(null);
        local.Add(new StatusPreset { Id = "mine", Title = "我的", Style = "sign", Power = "awake" });
        var incoming = new List<StatusPreset>
        {
            new() { Id = "back", Title = "外出", Style = "sign", Power = "awake" },
            new() { Id = "new", Title = "新来的", Style = "dim", Power = "normal" },
        };
        var merged = StatusPresets.Merged(incoming, local);
        CollectionAssert.AreEqual(new[] { "back", "new", "clean", "busy", "keys", "mine" }, merged.Select(p => p.Id).ToList());
        Assert.AreEqual("外出", merged[0].Title);
    }

    [TestMethod]
    public void Json_SameShapeAsMac()
    {
        // mac 的 Codable：没有说明时不写 detail；键名 camelCase。
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartArray();
            foreach (var preset in StatusPresets.BuiltIn())
            {
                StatusPresets.Write(writer, preset);
            }

            writer.WriteEndArray();
        }

        var text = Encoding.UTF8.GetString(stream.ToArray());
        StringAssert.StartsWith(text, "[{\"id\":\"clean\",\"title\":\"清洁屏幕\",\"symbol\":\"glowing-star\",\"style\":\"blackout\",\"power\":\"normal\",\"autoEndMinutes\":5}");
        using var document = JsonDocument.Parse(text);
        var read = StatusPresets.ReadList(document.RootElement)!;
        Assert.AreEqual(4, read.Count);
        Assert.IsTrue(read.Zip(StatusPresets.BuiltIn()).All(pair => pair.First.SameAs(pair.Second)));
        StringAssert.EndsWith(text,
            "{\"id\":\"keys\",\"title\":\"清洁键盘\",\"symbol\":\"glowing-star\",\"style\":\"dim\",\"power\":\"normal\",\"autoEndMinutes\":5,\"clear\":true,\"pointer\":false}]",
            "不遮屏写成透出 + clear、pointer（同 mac encode）");

        // mac 写出来的一条（detail 是 null、键顺序不同）也认；缺键、样式不认识的整组不要。
        using var mac = JsonDocument.Parse(
            "[{\"autoEndMinutes\":0,\"detail\":null,\"id\":\"A1\",\"power\":\"awake\",\"style\":\"dim\",\"symbol\":\"\",\"title\":\"开会\"}]");
        Assert.AreEqual("开会", StatusPresets.ReadList(mac.RootElement)![0].Title);
        using var missing = JsonDocument.Parse("[{\"id\":\"A1\",\"title\":\"t\",\"symbol\":\"\",\"style\":\"dim\",\"power\":\"awake\"}]");
        Assert.IsNull(StatusPresets.ReadList(missing.RootElement));
        using var unknown = JsonDocument.Parse("[{\"id\":\"A1\",\"title\":\"t\",\"symbol\":\"\",\"style\":\"blur\",\"power\":\"awake\",\"autoEndMinutes\":0}]");
        Assert.IsNull(StatusPresets.ReadList(unknown.RootElement));
    }

    [TestMethod]
    public void HeldKeys_LostReleaseStopsCountingAfterStale()
    {
        // R70：Ctrl+Alt+Del 进安全桌面再取消，Ctrl / Alt / Delete 的松开收不到。6 秒后按住 Esc 两秒照样能退出。
        var keys = new HeldKeys();
        var hold = new ExitHold();
        StatusInput Press(int key, long now)
        {
            var (repeat, modifiers) = keys.Press(key, now);
            return Down(key, repeat, modifiers);
        }

        hold.Handle(Press(0xA2, 0), 0); // 左 Ctrl
        hold.Handle(Press(0xA4, 10), 10); // 左 Alt
        hold.Handle(Press(0x2E, 20), 20); // Delete
        var early = Press(ExitHold.Escape, 1000);
        Assert.IsTrue(early.HasModifiers, "Ctrl 刚按下时 Esc 算带修饰键");
        hold.Handle(early, 1000);
        keys.Release(ExitHold.Escape);
        hold.Handle(Up(ExitHold.Escape), 1100);
        Assert.IsNull(hold.Holding);

        var first = Press(ExitHold.Escape, 6000);
        Assert.IsFalse(first.HasModifiers, "5 秒没动静的 Ctrl 不再算按着");
        Assert.IsFalse(first.IsRepeat);
        hold.Handle(first, 6000);
        for (var t = 6500L; t <= 8000; t += 500)
        {
            var again = Press(ExitHold.Escape, t);
            Assert.IsTrue(again.IsRepeat);
            hold.Handle(again, t);
        }

        Assert.IsTrue(hold.IsComplete(8000), "按住 Esc 两秒退出");
    }

    [TestMethod]
    public void HeldKeys_LostEscReleaseIsNotRepeatForever()
    {
        // 漏掉的是 Esc 自己的松开：5 秒后的下一下不算连发。
        var keys = new HeldKeys();
        Assert.IsFalse(keys.Press(ExitHold.Escape, 0).Repeat);
        Assert.IsTrue(keys.Press(ExitHold.Escape, 400).Repeat);
        Assert.IsFalse(keys.Press(ExitHold.Escape, 6000).Repeat);
        Assert.IsTrue(keys.Press(0x41, 6100).Repeat is false);
        keys.Press(0x10, 6200);
        Assert.IsTrue(keys.Press(0x41, 6300).Modifiers, "Shift 按着时字母带修饰键");
        keys.Release(0x10);
        Assert.IsFalse(keys.Press(0x42, 6400).Modifiers);
    }

    [TestMethod]
    public void LeakWatch_ReportsOnlyKeysThatWentDownWhileBlocked()
    {
        // PLAN-v72 §8：钩子被系统悄悄摘掉以后，按键会进系统的按键状态——每一下只报一次。
        var down = new HashSet<int> { 0x0D }; // 进来时正按着 Enter
        var watch = new LeakWatch();
        List<int> Check(bool buttons = true) => watch.Check(down.Contains, buttons);
        watch.Reset(down.Contains);
        Assert.AreEqual(0, Check().Count, "拦截起来之前就按着的不算漏");

        down.Add(ExitHold.Escape);
        CollectionAssert.AreEqual(new[] { ExitHold.Escape }, Check());
        Assert.AreEqual(0, Check().Count, "还按着的不重复报");
        down.Clear();
        Assert.AreEqual(0, Check().Count);
        down.Add(0x0D);
        CollectionAssert.AreEqual(new[] { 0x0D }, Check(), "松开过再按就是漏了");

        // 左 Shift 只报左边那个；自己补的那一下、只拦键盘时的鼠标键不报
        down.UnionWith(new[] { 0x10, 0xA0, ModifierRelease.TapVirtualKey, 0x01 });
        CollectionAssert.AreEqual(new[] { 0xA0 }, Check(buttons: false));
        down.Remove(0x01);
        Check();
        down.Add(0x01);
        CollectionAssert.AreEqual(new[] { 0x01 }, Check());
    }

    [TestMethod]
    public void ExitHold_EscHeldTwoSecondsCompletes()
    {
        var hold = new ExitHold();
        Assert.IsFalse(hold.Handle(Down(ExitHold.Escape), 0), "开始按住的那一下不算触碰");
        Assert.AreEqual(HoldSource.Key, hold.Holding!.Value.Source);
        Assert.IsFalse(hold.Handle(Down(ExitHold.Escape, repeat: true), 500), "连发不算、不重来");
        Assert.IsFalse(hold.IsComplete(1999));
        Assert.IsTrue(hold.IsComplete(2000));
        Assert.AreEqual(500, hold.Remaining(1500));
        Assert.IsTrue(hold.IsAnythingDown(2000));
        hold.Handle(Up(ExitHold.Escape), 2100);
        Assert.IsNull(hold.Holding);
        Assert.IsFalse(hold.IsAnythingDown(2100));
    }

    [TestMethod]
    public void ExitHold_OtherTouchesCancel()
    {
        var hold = new ExitHold();
        hold.Handle(Down(ExitHold.Escape), 0);
        Assert.IsTrue(hold.Handle(Down(0x41), 300), "别的键算一次触碰");
        Assert.IsNull(hold.Holding, "并且取消按住");

        // 按着别的键时按 Esc 不开始；带修饰键的 Esc 不开始。
        var other = new ExitHold();
        other.Handle(Down(0x41), 0);
        Assert.IsTrue(other.Handle(Down(ExitHold.Escape), 10));
        Assert.IsNull(other.Holding);
        var modified = new ExitHold();
        Assert.IsTrue(modified.Handle(Down(ExitHold.Escape, modifiers: true), 0));
        Assert.IsNull(modified.Holding);

        // 「按着」的键 5 秒没动静就不算了（松开那一下没收到）。
        var stale = new ExitHold();
        stale.Handle(Down(0x41), 0);
        Assert.IsFalse(stale.Handle(Down(ExitHold.Escape), 5001));
        Assert.IsNotNull(stale.Holding);

        // 鼠标键、别的鼠标键都取消；滚动不取消，每秒最多算一次触碰。
        var mouse = new ExitHold();
        mouse.Handle(Down(ExitHold.Escape), 0);
        Assert.IsTrue(mouse.Handle(new StatusInput(StatusInputKind.Scroll), 100));
        Assert.IsNotNull(mouse.Holding);
        Assert.IsFalse(mouse.Handle(new StatusInput(StatusInputKind.Scroll), 600));
        Assert.IsTrue(mouse.Handle(new StatusInput(StatusInputKind.Touch), 700));
        Assert.IsNull(mouse.Holding);
    }

    [TestMethod]
    public void ExitHold_MouseOnHint()
    {
        var hint = new List<PixelRect> { new(800, 900, 160, 50) };
        var hold = new ExitHold();
        Assert.IsTrue(hold.Handle(new StatusInput(StatusInputKind.LeftDown, X: 10, Y: 10), 0, hint), "点在别处是触碰");
        hold.Handle(new StatusInput(StatusInputKind.LeftUp), 50);
        Assert.IsFalse(hold.Handle(new StatusInput(StatusInputKind.LeftDown, X: 850, Y: 920), 100, hint));
        Assert.AreEqual(HoldSource.Mouse, hold.Holding!.Value.Source);
        Assert.IsTrue(hold.IsComplete(2100));
        hold.Handle(new StatusInput(StatusInputKind.LeftUp), 2200);
        Assert.IsNull(hold.Holding);
    }

    [TestMethod]
    public void Passcode_ParseProblemAndDigits()
    {
        Assert.IsNull(Passcode.Parse("123"));
        Assert.IsNull(Passcode.Parse("123456789"));
        Assert.IsNull(Passcode.Parse("12a4"));
        Assert.IsNull(Passcode.Parse("１２３４"), "全角数字不算");
        Assert.AreEqual(4, Passcode.Parse("0000")!.Length);
        Assert.AreEqual("密码是 4–8 位数字", Passcode.Problem("12", "12"));
        Assert.AreEqual("再输一次，两次要一样", Passcode.Problem("1234", "1235"));
        Assert.IsNull(Passcode.Problem("1234", "1234"));
        Assert.AreEqual(1, Passcode.Digit(0x02, false));
        Assert.AreEqual(0, Passcode.Digit(0x0B, false));
        Assert.AreEqual(7, Passcode.Digit(0x47, false), "小键盘 7");
        Assert.IsNull(Passcode.Digit(0x47, true), "带扩展标志的是 Home，不是 7");
        Assert.IsNull(Passcode.Digit(0x10, false));
    }

    [TestMethod]
    public void Passcode_Typing()
    {
        var passcode = Passcode.Parse("2580")!;
        StatusInput Digit(int scan) => Down(0x30 + scan, scan: scan);
        var now = 0L;
        Assert.AreEqual(PasscodeOutcome.Edited, passcode.Handle(Digit(0x03), now += 100));
        Assert.AreEqual(PasscodeOutcome.Ignored, passcode.Handle(Digit(0x03), now + 10), "50 ms 内同一个键是同一下");
        Assert.AreEqual(PasscodeOutcome.Edited, passcode.Handle(Down(0x08), now += 100), "Backspace 删一位");
        Assert.AreEqual(0, passcode.Typed);
        Assert.AreEqual(PasscodeOutcome.Ignored, passcode.Handle(Down(0x08), now += 100), "没得删");
        foreach (var scan in new[] { 0x03, 0x06, 0x09 })
        {
            Assert.AreEqual(PasscodeOutcome.Edited, passcode.Handle(Digit(scan), now += 100));
        }

        Assert.AreEqual(PasscodeOutcome.Matched, passcode.Handle(Digit(0x0B), now += 100));

        var wrong = Passcode.Parse("1111")!;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            for (var i = 0; i < 3; i++)
            {
                wrong.Handle(new StatusInput(StatusInputKind.KeyDown, 0x60 + i, 0x4F + i), now += 100);
            }

            var outcome = wrong.Handle(new StatusInput(StatusInputKind.KeyDown, 0x63, 0x51), now += 100);
            Assert.AreEqual(attempt == 5 ? PasscodeOutcome.GaveUp : PasscodeOutcome.Wrong, outcome);
            Assert.IsTrue(wrong.Missed);
        }

        Assert.AreEqual(5, wrong.Misses);
        Assert.AreEqual(PasscodeOutcome.Cancelled, wrong.Handle(Down(ExitHold.Escape), now += 100));
        Assert.AreEqual(PasscodeOutcome.Ignored, wrong.Handle(Down(ExitHold.Escape, modifiers: true), now += 100));
        Assert.AreEqual(PasscodeOutcome.Ignored, wrong.Handle(new StatusInput(StatusInputKind.LeftDown), now += 100));
    }

    [TestMethod]
    public void Wording()
    {
        Assert.AreEqual("5 秒", StatusScreenRules.Clock(5));
        Assert.AreEqual("3 分 05 秒", StatusScreenRules.Clock(185));
        Assert.AreEqual("1 小时 23 分 05 秒", StatusScreenRules.Clock(4985));
        Assert.AreEqual("14:02 开始 · 已 3 分 05 秒", StatusScreenRules.Footer("14:02", 185));
        Assert.AreEqual("14:02 开始 · 还剩 4 分 32 秒", StatusScreenRules.Footer("14:02", 28, 5));
        Assert.AreEqual("还剩 0 秒", StatusScreenRules.Footer("x", 9999, 5)[^6..]);
        Assert.AreEqual("持续不到 1 分钟", StatusScreenRules.Summary(StatusExitReason.Held, 30, 0, 0));
        Assert.AreEqual("持续 1 小时 23 分 · 挡下 12 次触碰", StatusScreenRules.Summary(StatusExitReason.Unlocked, 4985, 12, 0));
        Assert.AreEqual("到 5 分钟自动结束", StatusScreenRules.Summary(StatusExitReason.AutoEnd, 300, 0, 5));
        // 拦不住了才结束的只说为什么（mac revoked）
        Assert.AreEqual("前台换成了以管理员身份运行的程序，键盘拦不住", StatusScreenRules.Summary(StatusExitReason.Elevated, 4985, 12, 0));
        Assert.AreEqual("键盘鼠标的拦截断了，没能重新装上", StatusScreenRules.Summary(StatusExitReason.HookLost, 300, 0, 5));
        Assert.IsFalse(StatusScreenRules.LostBlock(StatusExitReason.AutoEnd));
        // 睡过了点：醒来按钟点看；没定的永远不到（期望值照 mac isOver）
        Assert.IsFalse(StatusScreenRules.IsOver(299, 5));
        Assert.IsTrue(StatusScreenRules.IsOver(300, 5));
        Assert.IsFalse(StatusScreenRules.IsOver(40_000, 0));
        Assert.AreEqual("按住 Esc 两秒，再输入密码退出", StatusScreenRules.ExitWording(true));
    }

    [TestMethod]
    public void Layout()
    {
        Assert.AreEqual(44, StatusScreenRules.TitleSize(400));
        Assert.AreEqual(96, StatusScreenRules.TitleSize(2000));
        Assert.AreEqual(67.5, StatusScreenRules.TitleSize(900), 1e-9);
        Assert.AreEqual((0.0, 0.0), StatusScreenRules.Drift(0));
        for (var minute = 0; minute < 200; minute++)
        {
            var (x, y) = StatusScreenRules.Drift(minute);
            Assert.IsTrue(Math.Abs(x) <= 12 && Math.Abs(y) <= 8);
        }

        // 150% 的 1920 × 1080 屏（物理像素 2880 × 1620）：148 × 40 DIP 的提示离底 56 DIP。
        var hint = StatusScreenRules.HintRect(new PixelRect(0, 0, 2880, 1620), 1.5);
        Assert.AreEqual(new PixelRect(1329, 1476, 222, 60), hint);
        Assert.AreEqual(new PixelRect(1317, 1464, 246, 84), StatusScreenRules.HintHitRect(new PixelRect(0, 0, 2880, 1620), 1.5));

        // 眼睛：两成在屏幕外。
        Assert.AreEqual((0.0, 1000 - 100 + 20.0), StatusScreenRules.EyesOrigin(1600, 1000, 100, new Peek(PeekEdge.Bottom, 0)));
        Assert.AreEqual((1600 - 100 + 20.0, 900.0), StatusScreenRules.EyesOrigin(1600, 1000, 100, new Peek(PeekEdge.Right, 1)));
        Assert.AreEqual((-20.0, 450.0), StatusScreenRules.EyesOrigin(1600, 1000, 100, new Peek(PeekEdge.Left, 0.5)));
    }

    [TestMethod]
    public void ClearCapsule_TopOfWorkAreaAndWhatLoads()
    {
        // PLAN-v29 Z1（mac clearStyleSession）：150% 的 1920 × 1080 屏、任务栏在底下（工作区高 1548）：展开 420 × 40 DIP，工作区顶边正中往下 8。
        var work = new WorkArea(0, 0, 2880, 1548);
        var expanded = StatusScreenRules.ClearRect(work, 1.5, StatusScreenRules.ClearWidth);
        Assert.AreEqual(new PixelRect(1125, 12, 630, 60), expanded);
        // 收着：只剩表情的 40 × 40，还在正中（按住它认的就是这一块）
        var collapsed = StatusScreenRules.ClearRect(work, 1.5, StatusScreenRules.ClearWidthDip(expanded: false, 300));
        Assert.AreEqual(new PixelRect(1410, 12, 60, 60), collapsed);
        Assert.AreEqual(expanded.X + expanded.Width / 2, collapsed.X + collapsed.Width / 2);
        // 任务栏在顶上：在它下面
        Assert.AreEqual(new PixelRect(1125, 84, 630, 60), StatusScreenRules.ClearRect(new WorkArea(0, 72, 2880, 1620), 1.5, 420));
        // 右边第二块屏（100%）：在那块屏的正中
        Assert.AreEqual(new PixelRect(3690, 8, 300, 40), StatusScreenRules.ClearRect(new WorkArea(2880, 0, 4800, 1032), 1, 300));
        // 宽度：展开夹在 40–420，收着一直是 40
        Assert.AreEqual(420, StatusScreenRules.ClearWidthDip(true, 600));
        Assert.AreEqual(40, StatusScreenRules.ClearWidthDip(true, 12));
        Assert.AreEqual(250.5, StatusScreenRules.ClearWidthDip(true, 250.5));
        Assert.AreEqual(40, StatusScreenRules.ClearWidthDip(false, 300));

        // 不冒眼睛、只加载自己的表情；动画不做时一个都不加载
        var keys = StatusPresets.BuiltIn()[3];
        Assert.AreEqual(StatusPresets.Clear, keys.Style);
        Assert.IsFalse(StatusScreenRules.Peeks(StatusPresets.Clear, true));
        CollectionAssert.AreEqual(new[] { "glowing-star" }, StatusScreenRules.EmojiToLoad(keys, true).ToList());
        Assert.AreEqual(0, StatusScreenRules.EmojiToLoad(keys, false).Count);
    }

    [TestMethod]
    public void RandomPeek_NeverSameEdgeTwiceAndClearsTheHint()
    {
        var random = new Random(7);
        PeekEdge? last = null;
        for (var i = 0; i < 2000; i++)
        {
            var peek = StatusScreenRules.RandomPeek(last, clearOfHint: true, random);
            Assert.AreNotEqual(last, peek.Edge);
            Assert.IsTrue(peek.Along is >= 0 and <= 1);
            if (peek.Edge == PeekEdge.Bottom)
            {
                Assert.IsFalse(peek.Along > StatusScreenRules.PeekMiddleLow && peek.Along < StatusScreenRules.PeekMiddleHigh, "底边正中留给退出提示");
            }

            last = peek.Edge;
        }
    }

    [TestMethod]
    public void WhatAnimatesAndLoads()
    {
        var list = StatusPresets.BuiltIn();
        Assert.IsTrue(StatusScreenRules.Animates(true, false));
        Assert.IsFalse(StatusScreenRules.Animates(true, true));
        Assert.IsFalse(StatusScreenRules.Peeks("blackout", true));
        Assert.IsTrue(StatusScreenRules.Peeks("dim", true), "透出也冒（PLAN-v72：眼睛画在一扇分层小窗里）");
        Assert.IsTrue(StatusScreenRules.Peeks("sign", true));
        Assert.AreEqual(0, StatusScreenRules.EmojiToLoad(list[0], true).Count, "熄屏什么都不显示");
        CollectionAssert.AreEqual(new[] { "raised-hand", "eyes" }, StatusScreenRules.EmojiToLoad(list[1], true).ToList());
        CollectionAssert.AreEqual(new[] { "alarm-clock", "eyes" }, StatusScreenRules.EmojiToLoad(list[2], true).ToList());
        Assert.AreEqual(0, StatusScreenRules.EmojiToLoad(list[2], false).Count);
        Assert.AreEqual(2, StatusScreenRules.DefaultIndex(list, "back"));
        Assert.AreEqual(0, StatusScreenRules.DefaultIndex(list, "gone"));
        Assert.AreEqual(0, StatusScreenRules.NextIndex(2, 3));
        Assert.AreEqual(28, StatusEmojiCatalog.Choices.Length);
        Assert.AreEqual(16, StatusEmojiCatalog.LegacyIds.Count);
        Assert.IsTrue(StatusEmojiCatalog.LegacyIds.All(StatusEmojiCatalog.Ids.Contains));
        Assert.IsTrue(StatusEmojiCatalog.NeedsPlate("busts", dark: true));
        Assert.IsFalse(StatusEmojiCatalog.NeedsPlate("busts", dark: false));
    }

    /// <summary>
    /// 同步的那一行和 mac 一字不差（PLAN-v12 第 7 批）：下面几行是在 Mac 上用 mac 的 StatusPreset 结构 + SyncRecords.encoder
    /// （sortedKeys、withoutEscapingSlashes）真编出来的（2026-11-05）；最后一条带引号、斜杠、反斜杠、表情和 U+007F（Swift 不转义它）。
    /// </summary>
    private static readonly string[] SyncGolden =
    {
        "{\"autoEndMinutes\":5,\"id\":\"clean\",\"power\":\"normal\",\"style\":\"blackout\",\"symbol\":\"glowing-star\",\"title\":\"清洁屏幕\"}",
        "{\"autoEndMinutes\":0,\"detail\":\"电脑正在跑任务，别动键盘和鼠标\",\"id\":\"busy\",\"power\":\"displayOn\",\"style\":\"dim\",\"symbol\":\"raised-hand\",\"title\":\"请勿触碰\"}",
        "{\"autoEndMinutes\":0,\"id\":\"back\",\"power\":\"awake\",\"style\":\"sign\",\"symbol\":\"alarm-clock\",\"title\":\"马上回来\"}",
        "{\"autoEndMinutes\":60,\"detail\":\"C:\\\\路径 🐱 \u007f\",\"id\":\"7F3A-B\",\"power\":\"normal\",\"style\":\"sign\",\"symbol\":\"\",\"title\":\"开会 \\\"Q4\\\" / 复盘 <ok> & 'x'\"}",
    };

    [TestMethod]
    public void Sync_MatchesMacAndPlans()
    {
        var builtIn = StatusPresets.BuiltIn();
        for (var index = 0; index < 3; index++)
        {
            Assert.AreEqual(SyncGolden[index], StatusPresets.Canonical(builtIn[index]), $"自带的第 {index + 1} 个");
        }

        Assert.AreEqual(ClearGolden[0], StatusPresets.Canonical(builtIn[3]), "自带的第 4 个（清洁键盘）");

        var custom = new StatusPreset
        {
            Id = "7F3A-B", Title = "开会 \"Q4\" / 复盘 <ok> & 'x'", Detail = "C:\\路径 🐱 \u007f", Symbol = string.Empty,
            Style = StatusPresets.Sign, Power = StatusPresets.Normal, AutoEndMinutes = 60,
        };
        Assert.AreEqual(SyncGolden[3], StatusPresets.Canonical(custom));
        Assert.AreEqual("7F3A-B", StatusPresetSync.Decode(SyncGolden[3])!.Id);
        Assert.AreEqual("清洁屏幕", StatusPresetSync.JoinKey(SyncGolden[0]));

        // 认不出的样式、多了个键：编回去不一样 = 更新的版本写的，不落。
        Assert.IsNull(StatusPresetSync.Decode(SyncGolden[0].Replace("\"blackout\"", "\"glass\"")));
        Assert.IsNull(StatusPresetSync.Decode(SyncGolden[0].Replace("{\"autoEndMinutes\"", "{\"zzz\":1,\"autoEndMinutes\"")));

        // 没存过：交出去的是自带的四个 + 顺序。
        var values = StatusPresetSync.Values(null);
        Assert.AreEqual(5, values.Count);
        Assert.AreEqual(SyncGolden[1], values["busy"]);
        Assert.AreEqual(ClearGolden[0], values["keys"]);
        Assert.AreEqual("[\"clean\",\"busy\",\"back\",\"keys\"]", values[SyncEngine.OrderID]);

        var changes = new Dictionary<string, string?>
        {
            ["clean"] = null,
            ["7F3A-B"] = SyncGolden[3],
            ["back"] = SyncGolden[2].Replace("马上回来", "午饭去了"),
            [SyncEngine.OrderID] = "[\"7F3A-B\",\"back\",\"busy\"]",
        };
        var planned = StatusPresetSync.Plan(changes, null, out var failure);
        Assert.IsNull(failure);
        // 顺序那条没提到的 keys 接在后面（SyncEngine.Arranged）
        CollectionAssert.AreEqual(new[] { "7F3A-B", "back", "busy", "keys" }, planned!.Select(preset => preset.Id).ToList());
        Assert.AreEqual("午饭去了", planned![1].Title);
        Assert.IsNull(StatusPresetSync.Plan(new Dictionary<string, string?> { ["x"] = "{" }, null, out failure));
        Assert.IsNotNull(failure);
    }

    /// <summary>
    /// R123：mac 0.10.5 的不遮屏、不显示时间（issue #60、#61）。下面几行是在 Mac 上照 mac StatusPreset.encode(to:)（origin/macos 5af12c37）+
    /// SyncRecords.encoder（sortedKeys、withoutEscapingSlashes）真编出来的（2026-12-06）：清洁键盘、拦鼠标的不遮屏、不显示时间的告示、
    /// 不显示时间且图标在 emoji 键的透出。
    /// </summary>
    private static readonly string[] ClearGolden =
    {
        "{\"autoEndMinutes\":5,\"clear\":true,\"id\":\"keys\",\"pointer\":false,\"power\":\"normal\",\"style\":\"dim\",\"symbol\":\"glowing-star\",\"title\":\"清洁键盘\"}",
        "{\"autoEndMinutes\":15,\"clear\":true,\"id\":\"C1\",\"pointer\":true,\"power\":\"awake\",\"style\":\"dim\",\"symbol\":\"\",\"title\":\"擦键盘 / 鼠标\"}",
        "{\"autoEndMinutes\":0,\"detail\":\"别打扰\",\"id\":\"T1\",\"power\":\"awake\",\"style\":\"sign\",\"symbol\":\"busts\",\"time\":false,\"title\":\"开会\"}",
        "{\"autoEndMinutes\":60,\"emoji\":\"cook\",\"id\":\"T2\",\"power\":\"normal\",\"style\":\"dim\",\"symbol\":\"\",\"time\":false,\"title\":\"午休\"}",
    };

    [TestMethod]
    public void Sync_ClearStyleAndHiddenTime_RoundTripWithMac()
    {
        // mac 编的四条：读得出、编回去逐字一样（不再整类停下）
        foreach (var golden in ClearGolden)
        {
            var preset = StatusPresetSync.Decode(golden);
            Assert.IsNotNull(preset, golden);
            Assert.AreEqual(golden, StatusPresets.Canonical(preset!));
        }

        var keys = StatusPresetSync.Decode(ClearGolden[0])!;
        Assert.AreEqual(StatusPresets.Clear, keys.Style, "style 写的 dim + clear:true = 不遮屏");
        Assert.IsFalse(keys.BlocksPointer);
        Assert.IsFalse(StatusPresets.StopsPointer(keys));
        Assert.IsTrue(StatusPresets.StopsPointer(StatusPresetSync.Decode(ClearGolden[1])!));
        Assert.IsTrue(StatusPresets.StopsPointer(StatusPresets.BuiltIn()[1]), "别的样式一直拦鼠标");
        var meeting = StatusPresetSync.Decode(ClearGolden[2])!;
        Assert.IsFalse(meeting.ShowsTime);
        Assert.IsFalse(StatusPresets.ShowsClock(meeting));
        Assert.IsTrue(StatusPresets.ShowsClock(StatusPresets.BuiltIn()[2]));
        Assert.IsFalse(StatusPresets.ShowsClock(StatusPresets.BuiltIn()[3]), "不遮屏的胶囊上没有时间");
        Assert.AreEqual("cook", StatusPresetSync.Decode(ClearGolden[3])!.Symbol);

        // 写错类型、多写了默认值（clear:false、time:true、不是不遮屏却写 pointer）：编回去不一样 = 读不懂，这一类先停（同 mac decodeExact）
        Assert.IsNull(StatusPresetSync.Decode(ClearGolden[0].Replace("\"clear\":true", "\"clear\":1")));
        Assert.IsNull(StatusPresetSync.Decode(ClearGolden[0].Replace("\"clear\":true", "\"clear\":false")));
        Assert.IsNull(StatusPresetSync.Decode(ClearGolden[2].Replace("\"time\":false", "\"time\":true")));
        Assert.IsNull(StatusPresetSync.Decode(SyncGolden[2].Replace("\"power\"", "\"pointer\":true,\"power\"")));

        // 收拾：只有不遮屏分拦不拦鼠标、只有告示和透出分显不显示时间（同 mac sanitized）
        var odd = new List<StatusPreset>
        {
            new() { Id = "a", Title = "熄屏", Style = StatusPresets.Blackout, Power = StatusPresets.Normal, BlocksPointer = false, ShowsTime = false },
            new() { Id = "b", Title = "不遮屏", Style = StatusPresets.Clear, Power = StatusPresets.Normal, BlocksPointer = false, ShowsTime = false },
            new() { Id = "c", Title = "透出", Style = StatusPresets.Dim, Power = StatusPresets.Normal, BlocksPointer = false, ShowsTime = false },
        };
        var cleaned = StatusPresets.Sanitized(odd);
        Assert.IsTrue(cleaned[0].BlocksPointer && cleaned[0].ShowsTime);
        Assert.IsTrue(!cleaned[1].BlocksPointer && cleaned[1].ShowsTime);
        Assert.IsTrue(cleaned[2].BlocksPointer && !cleaned[2].ShowsTime);

        // 导出文件里 style 直接写 clear 的也认（mac 的枚举认得 clear）
        using var direct = JsonDocument.Parse(
            "[{\"autoEndMinutes\":0,\"id\":\"D\",\"power\":\"normal\",\"style\":\"clear\",\"symbol\":\"\",\"title\":\"直接写\"}]");
        Assert.AreEqual(StatusPresets.Clear, StatusPresets.ReadList(direct.RootElement)![0].Style);
        Assert.AreEqual("屏幕照常显示，只拦键盘", StatusPresets.StyleExplanation(keys));
        Assert.AreEqual("屏幕照常显示，拦住键盘、鼠标和触控板", StatusPresets.StyleExplanation(StatusPresetSync.Decode(ClearGolden[1])!));
    }

    [TestMethod]
    public void Entrance_StaggersGlyphsThenRest()
    {
        // 4 个字：错开 0.045 s，最后一个字浮到一半（0.06 + 0.135 + 0.14）时说明和小字开始淡入，再 0.28 s 出场结束（mac StatusEntrance）。
        var entrance = new StatusEntrance(4);
        Assert.AreEqual(0.045, entrance.Step, 1e-12);
        Assert.AreEqual(0.335, entrance.RestStart, 1e-12);
        Assert.AreEqual(0.615, entrance.End, 1e-12);
        Assert.AreEqual(0.0, entrance.Glyph(0, 0.06));
        Assert.AreEqual(1, entrance.Glyph(0, 0.34), 1e-12);
        Assert.AreEqual(0.875, entrance.Glyph(3, 0.06 + 0.135 + 0.14), 1e-12);
        Assert.AreEqual(1, entrance.Glyph(9, 1), 1e-12, "多出来的字跟最后一个一起");

        // 30 个字：整个标题压在 0.9 s 内开始浮现；1 个字不错开。
        Assert.AreEqual(0.9 / 29, new StatusEntrance(30).Step, 1e-12);
        Assert.AreEqual(0.0, new StatusEntrance(1).Step);
    }

    /// <summary>
    /// 选状态的面板排版（PLAN-v38 块 7，期望值照 mac StatusScreenTests.pickerLayout）：一格 208 × 157；一行最多 4 张、多了折行；
    /// 面板宽至少两格；高超过屏幕给的上限就在面板里滚，上限再小也露出一整行。
    /// </summary>
    [TestMethod]
    public void PickerLayout_MatchesMac()
    {
        Assert.AreEqual((208.0, 157.0), StatusScreenRules.PickerCell);
        var oneRow = 16 * 2 + 157 + 36.0;
        Assert.AreEqual((1, 1, 456.0, 225.0, false), StatusScreenRules.PickerLayout(1, 2000));
        Assert.AreEqual((2, 1, 456.0, oneRow, false), StatusScreenRules.PickerLayout(2, 2000));
        Assert.AreEqual(672.0, StatusScreenRules.PickerLayout(3, 2000).Width);
        Assert.AreEqual(888.0, StatusScreenRules.PickerLayout(4, 2000).Width);
        var five = StatusScreenRules.PickerLayout(5, 2000);
        Assert.AreEqual((4, 2, 888.0), (five.Columns, five.Rows, five.Width));
        Assert.AreEqual(16 * 2 + 157 * 2 + 12 + 36.0, StatusScreenRules.PickerLayout(7, 2000).Height);
        Assert.AreEqual(3, StatusScreenRules.PickerLayout(9, 2000).Rows);
        var all = StatusScreenRules.PickerLayout(StatusPresets.MaxCount, 2000);
        Assert.AreEqual((5, 901.0, false), (all.Rows, all.Height, all.Scrolls), "上下内缩 32 + 5 行各 157 + 4 道行间 12 + 底栏 36");
        var shortScreen = StatusScreenRules.PickerLayout(20, 700);
        Assert.AreEqual((888.0, 700.0, true), (shortScreen.Width, shortScreen.Height, shortScreen.Scrolls));
        Assert.AreEqual((oneRow, true), (StatusScreenRules.PickerLayout(20, 100).Height, StatusScreenRules.PickerLayout(20, 100).Scrolls));
        Assert.IsFalse(StatusScreenRules.PickerLayout(4, oneRow).Scrolls);
        Assert.IsTrue(StatusScreenRules.PickerLayout(5, oneRow).Scrolls);
        Assert.AreEqual(StatusScreenRules.PickerLayout(1, 2000), StatusScreenRules.PickerLayout(0, 2000));
    }

    /// <summary>选中怎么移动（期望值照 mac StatusScreenTests.pickerMoves）：←→ 回绕；↑↓ 换行、到头不动；正下方没有卡片落在最后一张。</summary>
    [TestMethod]
    public void PickerMoves_MatchMac()
    {
        static int Moved(int selection, int dx, int dy, int count) => StatusScreenRules.PickerMoved(selection, dx, dy, count);

        // 7 张：第一行 0–3，第二行 4–6
        Assert.AreEqual(1, Moved(0, 1, 0, 7));
        Assert.AreEqual(4, Moved(3, 1, 0, 7));
        Assert.AreEqual(0, Moved(6, 1, 0, 7));
        Assert.AreEqual(6, Moved(0, -1, 0, 7));
        Assert.AreEqual(3, Moved(4, -1, 0, 7));
        Assert.AreEqual(4, Moved(0, 0, 1, 7));
        Assert.AreEqual(6, Moved(2, 0, 1, 7));
        Assert.AreEqual(6, Moved(3, 0, 1, 7), "正下方没有卡片：落在最后一张");
        Assert.AreEqual(5, Moved(5, 0, 1, 7), "已经在最后一行");
        Assert.AreEqual(1, Moved(1, 0, -1, 7), "已经在第一行");
        Assert.AreEqual(0, Moved(4, 0, -1, 7));
        Assert.AreEqual(2, Moved(6, 0, -1, 7));
        for (var index = 0; index < 3; index++)
        {
            Assert.AreEqual(index, Moved(index, 0, -1, 3));
            Assert.AreEqual(index, Moved(index, 0, 1, 3));
        }

        Assert.AreEqual(0, Moved(2, 1, 0, 3));
        Assert.AreEqual(2, Moved(0, -1, 0, 3));
        Assert.AreEqual(0, Moved(0, 1, 0, 1));
        Assert.AreEqual(0, Moved(0, 0, 1, 1));

        // 底栏「直接进入」后面的键帽写到有几张为止
        Assert.AreEqual("1", StatusScreenRules.PickerDigitsCap(1));
        Assert.AreEqual("1–3", StatusScreenRules.PickerDigitsCap(3));
        Assert.AreEqual("1–9", StatusScreenRules.PickerDigitsCap(9));
        Assert.AreEqual("1–9", StatusScreenRules.PickerDigitsCap(20));
    }

    /// <summary>
    /// 多到要滚时选中跟着露出来（PLAN-v45 块 7 复查，期望值照 mac StatusScreenTests 的 span / initialScroll 和 ListReveal.target）：
    /// 看得见的不滚；在下面的滚到它底下留一格内缩；往上回到顶的不到两倍内缩直接回 0；不滚的面板永远是 0。
    /// </summary>
    [TestMethod]
    public void PickerScroll_MatchesMac()
    {
        const double inset = 16;
        var cell = StatusScreenRules.PickerCell.Height;
        Assert.AreEqual((inset, inset + cell), StatusScreenRules.PickerSpan(0));
        Assert.AreEqual(StatusScreenRules.PickerSpan(0), StatusScreenRules.PickerSpan(3));
        Assert.AreEqual(inset + cell + 12, StatusScreenRules.PickerSpan(4).Top);

        var shortScreen = StatusScreenRules.PickerLayout(20, 700);
        Assert.AreEqual(0.0, StatusScreenRules.PickerInitialScroll(0, shortScreen.Height));
        Assert.AreEqual(0.0, StatusScreenRules.PickerInitialScroll(7, shortScreen.Height));
        var viewport = shortScreen.Height - StatusScreenRules.PickerBarHeight;
        var scrolled = StatusScreenRules.PickerSpan(19).Bottom + inset - viewport;
        Assert.AreEqual(scrolled, StatusScreenRules.PickerInitialScroll(19, shortScreen.Height));
        var all = StatusScreenRules.PickerLayout(StatusPresets.MaxCount, 2000);
        Assert.AreEqual(0.0, StatusScreenRules.PickerInitialScroll(19, all.Height));

        // 键盘换选中：看得见不滚；往下露出底；往上露出顶（顶上让出内缩），离顶不到两倍内缩回 0
        Assert.IsNull(StatusScreenRules.PickerReveal(4, 0, viewport));
        Assert.AreEqual<double?>(scrolled, StatusScreenRules.PickerReveal(19, 0, viewport));
        Assert.IsNull(StatusScreenRules.PickerReveal(8, scrolled, viewport), "第三行在滚过之后的可见区里");
        var second = StatusScreenRules.PickerSpan(4).Top;
        Assert.AreEqual<double?>(second - inset, StatusScreenRules.PickerReveal(4, scrolled, viewport));
        Assert.AreEqual<double?>(0.0, StatusScreenRules.PickerReveal(0, scrolled, viewport));
        Assert.IsNull(StatusScreenRules.PickerReveal(19, 0, 0), "可见区还没量到");
    }

    /// <summary>标题放不下两行时往小里缩（mac minimumScaleFactor(0.5)）：放得下不动；缩到放得下的最大字号；缩到一半还放不下就停在一半。</summary>
    [TestMethod]
    public void FitFontSize_ShrinksDownToHalf()
    {
        Assert.AreEqual(72.0, StatusScreenRules.FitFontSize(72, 0.5, _ => true));
        Assert.AreEqual(36.0, StatusScreenRules.FitFontSize(72, 0.5, _ => false));
        var fitted = StatusScreenRules.FitFontSize(72, 0.5, size => size <= 50);
        Assert.IsTrue(fitted is <= 50 and > 49.4, $"放得下的最大一档：{fitted}");
        Assert.AreEqual(0.0, StatusScreenRules.FitFontSize(0, 0.5, _ => false));
    }
}
