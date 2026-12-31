// 录屏的点按圈和按键胶囊的纯规则（PLAN-v52 复查，Core/RecordingOverlay.cs）：圈按着一直在、轻点至少 0.2 秒、放完就没；胶囊接着写、×n、
// 放不下丢左边、停手 1.6 秒从头开始；放在哪、字缩到几倍——期望值照 mac InputOverlayTests（那边原点在左下，这里换成左上）。
// 胶囊上写什么（全部按键 / 只显示快捷键，PLAN-v9 R4）也在这里。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class RecordingOverlayTests
{
    private const long T0 = 10_000;

    private static string Text(KeyStrip strip)
        => string.Join(" ", strip.Tokens.Select(token => token.Count > 1 ? $"{token.Name}×{token.Count}" : token.Name));

    // ---- 圈

    [TestMethod]
    public void RingStaysWhileHeld()
    {
        var held = new ClickRing(5, 6, 0, T0, 0);
        Assert.AreEqual(new RingLook(0.5, 1, 0), RecordingOverlay.RingAt(held, T0, reduced: false), "从 0.5 倍弹出来");
        var later = RecordingOverlay.RingAt(held, T0 + 10_000, reduced: false)!.Value;
        Assert.AreEqual(1, later.Scale, 0.001);
        Assert.AreEqual((1.0, 0.0), (later.Alpha, later.Ripple), "按着多久都在，没有涟漪");
    }

    [TestMethod]
    public void QuickTapShowsForAtLeastTwoTenths()
    {
        // 按下 20 毫秒就松开：等满 0.2 秒再收，涟漪到那时才出来
        var tap = new ClickRing(5, 6, 1, T0, T0 + 20);
        var before = RecordingOverlay.RingAt(tap, T0 + 199, reduced: false)!.Value;
        Assert.AreEqual((1.0, 0.0), (before.Alpha, before.Ripple));
        var fading = RecordingOverlay.RingAt(tap, T0 + 300, reduced: false)!.Value;
        Assert.IsTrue(fading.Alpha is > 0.1 and < 0.9, $"{fading.Alpha}");
        Assert.IsTrue(fading.Ripple is > 1.1 and < RecordingOverlay.RippleDiameter / RecordingOverlay.RingDiameter, $"{fading.Ripple}");
        Assert.IsNull(RecordingOverlay.RingAt(tap, T0 + 700, reduced: false), "放完了");
        // 按得久的：松开就开始收
        var press = new ClickRing(5, 6, 0, T0, T0 + 5000);
        Assert.AreEqual(1, RecordingOverlay.RingAt(press, T0 + 4999, reduced: false)!.Value.Alpha);
        Assert.IsNull(RecordingOverlay.RingAt(press, T0 + 5500, reduced: false));
    }

    [TestMethod]
    public void ReducedMotionOnlyFadesTheRing()
    {
        var tap = new ClickRing(5, 6, 0, T0, T0 + 20);
        Assert.AreEqual(new RingLook(1, 1, 0), RecordingOverlay.RingAt(tap, T0, reduced: true), "不弹");
        var fading = RecordingOverlay.RingAt(tap, T0 + 300, reduced: true)!.Value;
        Assert.AreEqual((1.0, 0.0), (fading.Scale, fading.Ripple), "没有涟漪");
        Assert.AreEqual(0.5, fading.Alpha, 1e-6, "0.2 秒淡掉，easeInOut 走到一半是一半");
        Assert.IsTrue(RecordingOverlay.RingAt(tap, T0 + 250, reduced: true)!.Value.Alpha > 0.8, "起步慢");
        Assert.IsNull(RecordingOverlay.RingAt(tap, T0 + 400, reduced: true));
    }

    // ---- 胶囊里的内容

    [TestMethod]
    public void KeysAppendRepeatAndStartOver()
    {
        var strip = new KeyStrip();
        strip.Press("Ctrl+C", repeat: false, T0);
        strip.Press("Ctrl+V", repeat: false, T0 + 300);
        strip.Press("Backspace", repeat: false, T0 + 600);
        for (var index = 1; index <= 4; index++)
        {
            strip.Press("Backspace", repeat: true, T0 + 600 + index * 30);
        }

        Assert.AreEqual("Ctrl+C Ctrl+V Backspace×5", Text(strip));
        Assert.AreEqual(T0, strip.ShownAt, "一直是同一颗胶囊");
        // 松开再按是新的一下，不并进去
        strip.Press("Backspace", repeat: false, T0 + 1000);
        Assert.AreEqual("Ctrl+C Ctrl+V Backspace×5 Backspace", Text(strip));
        // 最后一个不是它的重复（前面那一下没显示）照样追加
        strip.Press("A", repeat: true, T0 + 1100);
        Assert.AreEqual(5, strip.Tokens.Count);
        // 停手不满 1.6 秒接着写，满了从头开始
        strip.Press("B", repeat: false, T0 + 1100 + 1599);
        Assert.AreEqual(6, strip.Tokens.Count);
        strip.Press("C", repeat: false, T0 + 1100 + 1599 + 1600);
        Assert.AreEqual("C", Text(strip));
        Assert.AreEqual(T0 + 1100 + 1599 + 1600, strip.ShownAt);
    }

    [TestMethod]
    public void KeysDropFromTheLeft()
    {
        static double Tens(IReadOnlyList<KeyToken> tokens) => tokens.Count * 10;
        var strip = new KeyStrip();
        foreach (var name in new[] { "1", "2", "3", "4", "5" })
        {
            strip.Press(name, repeat: false, T0);
        }

        strip.Trim(50, Tens);
        Assert.AreEqual("1 2 3 4 5", Text(strip));
        strip.Trim(35, Tens);
        Assert.AreEqual("3 4 5", Text(strip));
        strip.Trim(5, Tens);
        Assert.AreEqual("5", Text(strip), "至少留最后一个");
    }

    [TestMethod]
    public void KeysFadeInAndOut()
    {
        var first = RecordingOverlay.KeysAt(T0, T0, T0, reduced: false)!.Value;
        Assert.AreEqual((0.9, 0.0), (first.Scale, first.Alpha));
        // 出来以后接着按：不重新弹
        Assert.AreEqual(1, RecordingOverlay.KeysAt(T0, T0 + 1500, T0 + 2000, reduced: false)!.Value.Alpha);
        Assert.AreEqual(1, RecordingOverlay.KeysAt(T0, T0, T0 + 1599, reduced: false)!.Value.Alpha);
        Assert.IsTrue(RecordingOverlay.KeysAt(T0, T0, T0 + 1700, reduced: false)!.Value.Alpha is > 0.1 and < 0.9);
        Assert.IsNull(RecordingOverlay.KeysAt(T0, T0, T0 + 2100, reduced: false));
        Assert.IsTrue(RecordingOverlay.KeysAt(T0, T0, T0 + 60, reduced: false)!.Value.Alpha > 0.6, "淡入是 easeOut：一半时间过了六成多");
        var reduced = RecordingOverlay.KeysAt(T0, T0, T0 + 100, reduced: true)!.Value;
        Assert.AreEqual(1, reduced.Scale, "减弱：只淡入");
        Assert.AreEqual(0.5, reduced.Alpha, 1e-6);
        Assert.IsNull(RecordingOverlay.KeysAt(T0, T0, T0 + 1800, reduced: true));
    }

    // ---- 胶囊放在哪（期望值照 mac）

    [TestMethod]
    public void KeysSitAtTheBottomCenter()
    {
        PixelRect Frame(double width, PixelRect region, double scale = 1)
            => RecordingOverlay.KeysFrame(width, RecordingOverlay.KeysBottom(region, default, scale), region, scale);

        Assert.AreEqual(new PixelRect(540, 522, 120, 46), Frame(120, new PixelRect(300, 200, 600, 400)), "离底 32、水平居中");
        Assert.AreEqual(new PixelRect(116, 744, 168, 46), Frame(400, new PixelRect(100, 736, 200, 64)), "矮的往下夹进区域里，窄的左右各留 16");
        Assert.AreEqual(752, Frame(120, new PixelRect(100, 750, 300, 50)).Y, "再矮就竖直居中");
        // 200% 的屏上整个两倍大
        Assert.AreEqual(new PixelRect(1280, 2004, 1280, 92), Frame(double.MaxValue, new PixelRect(0, 0, 3840, 2160), 2));
    }

    [TestMethod]
    public void KeysStayAboveTheBarInsideTheRegion()
    {
        // 整屏录制：控制条在区域里（工作区底部居中），胶囊放在它上面 24
        var screen = new PixelRect(0, 0, 1440, 900);
        Assert.AreEqual(786, RecordingOverlay.KeysBottom(screen, new PixelRect(620, 810, 200, 40), 1));
        Assert.AreEqual(772, RecordingOverlay.KeysBottom(screen, new PixelRect(620, 820, 200, 40), 2), "间距跟着缩放");
        // 控制条在区域外面：不管它
        Assert.AreEqual(568, RecordingOverlay.KeysBottom(new PixelRect(300, 200, 600, 400), new PixelRect(500, 608, 200, 40), 1));
    }

    [TestMethod]
    public void KeysWidthAndTextFit()
    {
        double Limit(int width) => RecordingOverlay.KeysWidthLimit(new PixelRect(0, 0, width, 400), 1);
        Assert.AreEqual(568, Limit(600));
        Assert.AreEqual(640, Limit(1440), "整屏时不拉成一长条");
        Assert.AreEqual(46, Limit(64), "再窄也有一个圆那么宽");
        Assert.AreEqual(1, RecordingOverlay.KeysTextScale(40, 120));
        Assert.AreEqual(1, RecordingOverlay.KeysTextScale(84, 120));
        Assert.AreEqual(0.75, RecordingOverlay.KeysTextScale(40, 46));
        Assert.AreEqual(0.25, RecordingOverlay.KeysTextScale(120, 46));
    }

    // ---- 写什么

    [TestMethod]
    public void KeycapsShowEverythingOrOnlyShortcuts()
    {
        const HotKeyModifiers All = HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift | HotKeyModifiers.Win;
        // 全部按键（默认）：打字也显示；组合键和快捷键页同一个写法
        Assert.AreEqual("A", RecordingOverlay.KeycapText('A', HotKeyModifiers.None, shortcutsOnly: false));
        Assert.AreEqual("Shift+A", RecordingOverlay.KeycapText('A', HotKeyModifiers.Shift, false));
        Assert.AreEqual("Ctrl+Alt+Shift+Win+K", RecordingOverlay.KeycapText('K', All, false));
        Assert.AreEqual("Ctrl+←", RecordingOverlay.KeycapText(HotKeyRules.VkLeft, HotKeyModifiers.Control, false));
        Assert.AreEqual("7", RecordingOverlay.KeycapText(0x67, HotKeyModifiers.None, false), "小键盘");
        Assert.AreEqual("PgDn", RecordingOverlay.KeycapText(0x22, HotKeyModifiers.None, false));
        // 只显示快捷键：Shift + 字母、单个字母不显示；Ctrl 组合、Esc、F 键显示
        Assert.IsNull(RecordingOverlay.KeycapText('A', HotKeyModifiers.None, shortcutsOnly: true));
        Assert.IsNull(RecordingOverlay.KeycapText('A', HotKeyModifiers.Shift, true));
        Assert.AreEqual("Ctrl+S", RecordingOverlay.KeycapText('S', HotKeyModifiers.Control, true));
        Assert.AreEqual("Esc", RecordingOverlay.KeycapText(HotKeyRules.VkEscape, HotKeyModifiers.None, true));
        Assert.AreEqual("F5", RecordingOverlay.KeycapText(0x74, HotKeyModifiers.None, true));
        // 修饰键本身、没有名字的键：都不显示
        Assert.IsNull(RecordingOverlay.KeycapText(0xA2, HotKeyModifiers.Control, false));
        Assert.IsNull(RecordingOverlay.KeycapText(0xE5, HotKeyModifiers.None, false));
    }
}
