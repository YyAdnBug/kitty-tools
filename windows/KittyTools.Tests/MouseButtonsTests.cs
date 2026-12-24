// 鼠标中键、侧键当快捷键（PLAN-v56，期望值照 mac MouseButtonsTests；修饰键的位换成 Windows 的：Ctrl 1、Alt 2、Shift 4、Win 8）：
// 键和修饰键的写法、设置里那一段、按下抬起成对吞、哪个程序让出哪几颗、设置页列哪几行和橙字、速查表的按法、系统动作发的键。
// 钩子和做那一下在 App 里，真机核对（HANDTEST）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class MouseButtonsTests
{
    private static readonly string[] Actions = { "clipboard", "launcher", "screenshot" };

    private static MouseButton Button(int number, HotKeyModifiers modifiers = HotKeyModifiers.None) => new(number, modifiers);

    private static MouseButtonBindings Parse(string text) => MouseButtonBindings.Parse(text, Actions);

    [TestMethod]
    public void OnlyMiddleAndLaterButtons()
    {
        Assert.AreEqual(Button(3), MouseButton.Of(3));
        Assert.AreEqual(Button(4, HotKeyModifiers.Alt), MouseButton.Of(4, HotKeyModifiers.Alt));
        Assert.IsNull(MouseButton.Of(1));
        Assert.IsNull(MouseButton.Of(2));
        Assert.IsNull(MouseButton.Of(33));
        Assert.IsNull(MouseButton.Of(4, (HotKeyModifiers)16));
    }

    [TestMethod]
    public void KeysRoundTrip()
    {
        foreach (var key in new[] { "3", "4", "5", "9", "4.2", "3.5" })
        {
            Assert.AreEqual(key, MouseButton.Parse(key)?.Key);
        }

        // 左右键、超出的号、不认识的修饰键位、乱写的都不认
        foreach (var key in new[] { "1", "2", "33", "4.16", "4.", "x", "4.2.1", "" })
        {
            Assert.IsNull(MouseButton.Parse(key), key);
        }
    }

    [TestMethod]
    public void Names()
    {
        Assert.AreEqual("中键", Button(3).Display);
        Assert.AreEqual("侧键 4", Button(4).Display);
        Assert.AreEqual("Ctrl+Alt+侧键 5", Button(5, HotKeyModifiers.Alt | HotKeyModifiers.Control).Display);
        Assert.AreEqual("鼠标键 6", Button(6).Display);
        // 按键号排，同一颗键不带修饰键的在前
        CollectionAssert.AreEqual(
            new[] { Button(3), Button(4), Button(4, HotKeyModifiers.Alt), Button(5) },
            new[] { Button(5), Button(4, HotKeyModifiers.Alt), Button(3), Button(4) }.Order().ToArray());
    }

    [TestMethod]
    public void BindingsParseAndWriteBack()
    {
        var bindings = Parse(string.Join("\n",
            "5=command:system:lock", "4=action:clipboard", "4=action:launcher", "3.2=keys:87.1",
            "9=system:mute", "nonsense", "77=action:clipboard", "4.1=action:nothing"));
        Assert.AreEqual(MouseTarget.ForAction("clipboard"), bindings[Button(4)], "同一颗写了两行只认第一行");
        Assert.AreEqual(MouseTarget.ForCommand("system:lock"), bindings[Button(5)]);
        Assert.AreEqual(MouseTarget.ForKeys('W', HotKeyModifiers.Control), bindings[Button(3, HotKeyModifiers.Alt)]);
        Assert.AreEqual(MouseTarget.ForSystem(MouseSystemActions.Mute), bindings[Button(9)]);
        CollectionAssert.AreEqual(
            new[] { Button(3, HotKeyModifiers.Alt), Button(4), Button(5), Button(9) }, bindings.Buttons.ToArray());
        // 写回：认得的按键号排，认不出的照原来的先后在后面
        Assert.AreEqual(
            "3.2=keys:87.1\n4=action:clipboard\n5=command:system:lock\n9=system:mute\n77=action:clipboard\n4.1=action:nothing",
            bindings.Text);
        // 改一颗
        bindings[Button(9)] = MouseTarget.ForAction("launcher");
        bindings[Button(4)] = null;
        bindings[Button(5)] = MouseTarget.ForSystem(MouseSystemActions.TaskView);
        CollectionAssert.AreEqual(new[] { Button(3, HotKeyModifiers.Alt), Button(5), Button(9) }, bindings.Buttons.ToArray());
        StringAssert.Contains(bindings.Text, "5=system:missionControl");
        StringAssert.Contains(bindings.Text, "9=action:launcher");
        // 认不出的那一行在它那颗键改了之后一起换掉
        bindings[Button(4, HotKeyModifiers.Control)] = MouseTarget.ForAction("screenshot");
        Assert.IsFalse(bindings.Text.Contains("nothing", StringComparison.Ordinal));

        // 选了「发送快捷键」还没录：存着，但不听
        var unrecorded = Parse("4=keys:\n5=system:fullscreen");
        Assert.AreEqual(MouseTarget.Unrecorded, unrecorded[Button(4)]);
        Assert.AreEqual("4=keys:\n5=system:fullscreen", unrecorded.Text);
        CollectionAssert.AreEqual(new[] { Button(5) }, unrecorded.Active(_ => true).Keys.ToArray());
        Assert.AreEqual(0, unrecorded.Active(_ => false).Count, "功能关着的存着、不听");
        Assert.AreEqual(string.Empty, Parse("").Text);
        Assert.AreEqual(string.Empty, MouseButtonBindings.Parse(null, Actions).Text);
        // 同一颗键换个写法也只认第一行（写回时不丢第一行）
        var twice = Parse("4.0=action:clipboard\n4=action:launcher");
        Assert.AreEqual(MouseTarget.ForAction("clipboard"), twice[Button(4)]);
        Assert.AreEqual("4=action:clipboard", twice.Text);
    }

    [TestMethod]
    public void BadTargetsAreKeptAsTheyAre()
    {
        // 键码超界、位不认识、少一截、没见过的种类：不认，原样留着
        foreach (var line in new[] { "4=keys:0.1", "4=keys:255.1", "4=keys:87.16", "4=keys:87", "4=keys:x.1", "4=command:", "4=system:nope", "4=later:x", "4=plain" })
        {
            var bindings = Parse(line);
            Assert.AreEqual(0, bindings.Buttons.Count, line);
            Assert.AreEqual(line, bindings.Text);
        }

        // 最多看前 64 行
        var many = string.Join("\n", Enumerable.Range(0, 80).Select(index => $"x{index}=action:clipboard"));
        Assert.AreEqual(MouseButtonBindings.MaxLines, Parse(many).Text.Split('\n').Length);
    }

    /// <summary>录好发送的快捷键、菜单里选了一项：从设置现读、只改那一颗、写回。</summary>
    [TestMethod]
    public void ChangeWritesOneButton()
    {
        var right = MouseTarget.ForKeys(HotKeyRules.VkRight, HotKeyModifiers.Control);
        var text = MouseButtonBindings.Change("4=action:clipboard", Button(5), right, Actions);
        Assert.AreEqual("4=action:clipboard\n5=keys:39.1", text);
        Assert.AreEqual("4=action:clipboard", MouseButtonBindings.Change(text, Button(5), null, Actions));
    }

    /// <summary>吞了按下就吞它的抬起，放了按下就整次放行；上一次的抬起丢了，下一次按下重新算。</summary>
    [TestMethod]
    public void PressesArePaired()
    {
        var capture = new MouseCapture();
        Assert.IsTrue(capture.Down(4, takes: true));
        Assert.IsTrue(capture.Up(4));
        Assert.IsFalse(capture.Up(4), "抬过了，没头的抬起放行");
        Assert.IsFalse(capture.Down(3, takes: false));
        Assert.IsFalse(capture.Up(3));
        // 抬起丢了：下一次按下不归 Kitty，这一次的抬起放行（不白吞）
        Assert.IsTrue(capture.Down(5, takes: true));
        Assert.IsFalse(capture.Down(5, takes: false));
        Assert.IsFalse(capture.Up(5));
        // 两颗一起按着，各认各的
        Assert.IsTrue(capture.Down(3, takes: true));
        Assert.IsTrue(capture.Down(32, takes: true));
        Assert.IsTrue(capture.Up(3));
        Assert.IsFalse(capture.IsEmpty);
        Assert.IsTrue(capture.Up(32));
        Assert.IsTrue(capture.IsEmpty);
    }

    [TestMethod]
    public void YieldsFollowBlockListAndBuiltIns()
    {
        var blocked = new[] { "chrome.exe|clipboard", "blender.exe", "notes.exe|nothing" };
        var clipboard = MouseTarget.ForAction("clipboard");
        var launcher = MouseTarget.ForAction("launcher");
        var command = MouseTarget.ForCommand("system:lock");
        var keys = MouseTarget.ForKeys('W', HotKeyModifiers.Control);
        var mute = MouseTarget.ForSystem(MouseSystemActions.Mute);
        bool Yields(string? exe, MouseTarget target, bool game = false)
            => MouseButtonRules.Yields(exe, target, blocked, Actions, game);
        // 只停一个动作：只让出设成它的那颗；命令、发送快捷键、系统动作只跟「全部」
        Assert.IsTrue(Yields("chrome.exe", clipboard));
        Assert.IsTrue(Yields("Chrome.EXE", clipboard), "不分大小写");
        foreach (var target in new[] { launcher, command, keys, mute })
        {
            Assert.IsFalse(Yields("chrome.exe", target));
        }

        foreach (var target in new[] { clipboard, launcher, command, keys, mute })
        {
            Assert.IsTrue(Yields("blender.exe", target));
            Assert.IsFalse(Yields("notepad.exe", target));
            // 虚拟机、远程桌面、全屏游戏：全让出
            Assert.IsTrue(Yields("vmware.exe", target));
            Assert.IsTrue(Yields("mstsc.exe", target));
            Assert.IsTrue(Yields("notepad.exe", target, game: true));
            // 名单里那一条停的动作都认不出：当没停；读不到程序名（以管理员身份运行的）：当没停
            Assert.IsFalse(Yields("notes.exe", target));
            Assert.IsFalse(Yields(null, target));
        }
    }

    [TestMethod]
    public void SectionRows()
    {
        var bindings = Parse("4=action:clipboard\n7.2=action:launcher");
        CollectionAssert.AreEqual(
            new[] { Button(3), Button(4), Button(5), Button(7, HotKeyModifiers.Alt) },
            MouseButtonRules.Rows(bindings.Buttons, null).ToArray());
        CollectionAssert.AreEqual(
            new[] { Button(3), Button(4), Button(4, HotKeyModifiers.Control), Button(5), Button(7, HotKeyModifiers.Alt) },
            MouseButtonRules.Rows(bindings.Buttons, Button(4, HotKeyModifiers.Control)).ToArray());
        Assert.AreEqual(3, MouseButtonRules.Rows(Array.Empty<MouseButton>(), Button(3)).Count);
    }

    [TestMethod]
    public void SectionWarning()
    {
        // 没设键：什么都不说
        Assert.IsNull(MouseButtonRules.Warning(failed: true, new[] { "X" }, bound: false));
        Assert.IsNull(MouseButtonRules.Warning(failed: false, Array.Empty<string>(), bound: true));
        var both = MouseButtonRules.Warning(failed: true, new[] { "A", "B" }, bound: true)!;
        StringAssert.Contains(both, "「A」「B」");
        Assert.AreEqual(2, both.Split('\n').Length);
    }

    [TestMethod]
    public void CheatSheetListsMouseButtons()
    {
        var bindings = Parse("4=action:clipboard\n5=action:launcher\n3.2=action:clipboard\n6=command:clipboard");
        CollectionAssert.AreEqual(new[] { "Alt+中键", "侧键 4" }, MouseButtonRules.KeysOf("clipboard", bindings).ToArray());
        Assert.AreEqual(0, MouseButtonRules.KeysOf("screenshot", bindings).Count());
    }

    /// <summary>每个系统动作都有名字；除了打开截图工具都是发一个组合，写法照着看得懂。</summary>
    [TestMethod]
    public void SystemActionsSendTheirChords()
    {
        var chords = MouseSystemActions.All.Select(id => MouseSystemActions.Chord(id) is { } chord
            ? HotKeyRules.Format(chord.Key, chord.Modifiers) : "-").ToArray();
        CollectionAssert.AreEqual(
            new[] { "VKAD", "Shift+Win+S", "Win+PrtScn", "-", "F11", "Win+Tab", "Win+D", "Ctrl+Win+Left", "Ctrl+Win+Right" }, chords);
        foreach (var id in MouseSystemActions.All)
        {
            Assert.AreNotEqual(id, MouseSystemActions.Title(id));
            Assert.AreEqual(MouseTarget.ForSystem(id), MouseTarget.Parse("system:" + id, Actions));
        }
    }
}
