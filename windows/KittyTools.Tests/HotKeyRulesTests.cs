// HotKeyRules 的单测：覆盖 PLAN §5.3 的每一条规则。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class HotKeyRulesTests
{
    [TestMethod]
    public void AltCIsAllowed()
    {
        Assert.IsTrue(HotKeyRules.Validate('C', HotKeyModifiers.Alt).Ok);
    }

    [TestMethod]
    public void AltSpaceAndAltEAndAltXAreAllowed()
    {
        Assert.IsTrue(HotKeyRules.Validate(HotKeyRules.VkSpace, HotKeyModifiers.Alt).Ok);
        Assert.IsTrue(HotKeyRules.Validate('E', HotKeyModifiers.Alt).Ok);
        Assert.IsTrue(HotKeyRules.Validate('X', HotKeyModifiers.Alt).Ok);
    }

    [TestMethod]
    public void FKeyAloneIsAllowed()
    {
        Assert.IsTrue(HotKeyRules.Validate(HotKeyRules.VkF1, HotKeyModifiers.None).Ok);
        Assert.IsTrue(HotKeyRules.Validate(HotKeyRules.VkF24, HotKeyModifiers.None).Ok);
    }

    [TestMethod]
    public void PlainLetterIsRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate('A', HotKeyModifiers.None).Ok);
    }

    [TestMethod]
    public void ShiftAloneIsRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate('A', HotKeyModifiers.Shift).Ok);
        Assert.IsFalse(HotKeyRules.Validate(HotKeyRules.VkF1, HotKeyModifiers.Shift).Ok);
    }

    [TestMethod]
    public void WinCombinationIsRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate('X', HotKeyModifiers.Win).Ok);
        Assert.IsTrue(HotKeyRules.Validate('X', HotKeyModifiers.Control | HotKeyModifiers.Win).Reason!.Contains("Win"));
    }

    [TestMethod]
    public void GenericCtrlKeysAreRejected()
    {
        foreach (var key in new uint[] { 'C', 'V', 'X', 'Z', 'Y', 'A', 'S', 'F', 'W', 'T', 'N', 'P' })
        {
            Assert.IsFalse(HotKeyRules.Validate(key, HotKeyModifiers.Control).Ok, ((char)key).ToString());
        }
    }

    [TestMethod]
    public void CtrlShiftGenericKeyIsStillRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate('C', HotKeyModifiers.Control | HotKeyModifiers.Shift).Ok);
    }

    /// <summary>issue #29：Ctrl+Alt 加通用键的字母不是通用快捷键（Ctrl+Alt+A 是很多截图工具的默认键），能设。</summary>
    [TestMethod]
    public void CtrlAltGenericKeyIsAllowed()
    {
        Assert.IsTrue(HotKeyRules.Validate('A', HotKeyModifiers.Control | HotKeyModifiers.Alt).Ok);
        Assert.IsTrue(HotKeyRules.Validate('C', HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift).Ok);
        Assert.IsFalse(HotKeyRules.Validate('A', HotKeyModifiers.Control).Ok);
    }

    [TestMethod]
    public void AltSystemKeysAreRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate(0x73, HotKeyModifiers.Alt).Ok); // F4
        Assert.IsFalse(HotKeyRules.Validate(HotKeyRules.VkTab, HotKeyModifiers.Alt).Ok);
        Assert.IsFalse(HotKeyRules.Validate(HotKeyRules.VkEscape, HotKeyModifiers.Alt).Ok);
    }

    [TestMethod]
    public void CtrlEscapeAndCtrlAltDeleteAreRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate(HotKeyRules.VkEscape, HotKeyModifiers.Control).Ok);
        Assert.IsFalse(HotKeyRules.Validate(HotKeyRules.VkDelete, HotKeyModifiers.Control | HotKeyModifiers.Alt).Ok);
    }

    [TestMethod]
    public void ModifierKeyItselfIsRejected()
    {
        Assert.IsFalse(HotKeyRules.Validate(0x11, HotKeyModifiers.Control).Ok);
        Assert.IsFalse(HotKeyRules.Validate(0x5B, HotKeyModifiers.Alt).Ok);
    }

    [TestMethod]
    public void FormatOrdersModifiers()
    {
        Assert.AreEqual("Ctrl+Alt+Shift+Space",
            HotKeyRules.Format(HotKeyRules.VkSpace, HotKeyModifiers.Shift | HotKeyModifiers.Alt | HotKeyModifiers.Control));
        Assert.AreEqual("Alt+C", HotKeyRules.Format('C', HotKeyModifiers.Alt));
        Assert.AreEqual("F9", HotKeyRules.Format(HotKeyRules.VkF1 + 8, HotKeyModifiers.None));
    }

    [TestMethod]
    public void KeyNamesAreReadable()
    {
        Assert.AreEqual("Space", HotKeyRules.KeyName(HotKeyRules.VkSpace));
        Assert.AreEqual("Enter", HotKeyRules.KeyName(HotKeyRules.VkReturn));
        Assert.AreEqual("Esc", HotKeyRules.KeyName(HotKeyRules.VkEscape));
        Assert.AreEqual("7", HotKeyRules.KeyName('7'));
        Assert.AreEqual("PageUp", HotKeyRules.KeyName(0x21));
    }

    /// <summary>给人看的写法：方向键是箭头，小键盘、媒体键有名字；名字里没有「+」（键帽按它拆）。</summary>
    [TestMethod]
    public void DisplayNamesKeys()
    {
        Assert.AreEqual("Alt+←", HotKeyRules.Display(HotKeyRules.VkLeft, HotKeyModifiers.Alt));
        Assert.AreEqual("Num 7", HotKeyRules.Display(0x67, HotKeyModifiers.None));
        Assert.AreEqual("Ctrl+Num ＋", HotKeyRules.Display(0x6B, HotKeyModifiers.Control));
        Assert.AreEqual("Play/Pause", HotKeyRules.Display(0xB3, HotKeyModifiers.None));
        Assert.AreEqual("Ctrl+C", HotKeyRules.Display('C', HotKeyModifiers.Control));
    }

    /// <summary>
    /// 键上印的字（PLAN-v73 R463，照 mac「Insert、英数、かな 显示名字」「别的布局按布局的字母显示」）：只改给人看的，存的写法不变。
    /// </summary>
    [TestMethod]
    public void DisplayFollowsTheKeyboard()
    {
        Assert.AreEqual("Alt+Insert", HotKeyRules.Display(0x2D, HotKeyModifiers.Alt));
        Assert.AreEqual("Alt+無変換", HotKeyRules.Display(0x1D, HotKeyModifiers.Alt));
        Assert.AreEqual("Alt+VK1D", HotKeyRules.Format(0x1D, HotKeyModifiers.Alt));
        Assert.AreEqual("Alt+;", HotKeyRules.Display(0xBA, HotKeyModifiers.Alt));
        try
        {
            // 德语键盘：0xBA 印着 ü，0xBB 印着 +（键帽按「+」拆，写全角）
            HotKeyRules.PrintedKey = key => key switch { 0xBA => 'ü', 0xBB => '+', _ => '\0' };
            Assert.AreEqual("Alt+Ü", HotKeyRules.Display(0xBA, HotKeyModifiers.Alt));
            Assert.AreEqual("Alt+＋", HotKeyRules.Display(0xBB, HotKeyModifiers.Alt));
            // 问不出来的照原来的写
            Assert.AreEqual("Alt+/", HotKeyRules.Display(0xBF, HotKeyModifiers.Alt));
            Assert.AreEqual("Alt+C", HotKeyRules.Display('C', HotKeyModifiers.Alt));
            Assert.AreEqual("Alt+;", HotKeyRules.Format(0xBA, HotKeyModifiers.Alt));
        }
        finally
        {
            HotKeyRules.PrintedKey = null;
        }
    }

    /// <summary>写出来的都读得回来；以前没名字、存成「VK24」的也照样认。</summary>
    [TestMethod]
    public void NamedKeysRoundTrip()
    {
        foreach (var key in new uint[] { 0x21, 0x22, 0x23, 0x24, 0x2C, 0x2D, HotKeyRules.VkDelete, 0xBB, 0x6B })
        {
            Assert.IsTrue(HotKeyRules.TryParse(HotKeyRules.Format(key, HotKeyModifiers.Control), out var read, out var modifiers), $"{key:X2}");
            Assert.AreEqual(key, read);
            Assert.AreEqual(HotKeyModifiers.Control, modifiers);
        }

        Assert.IsTrue(HotKeyRules.TryParse("Ctrl+VK24", out var home, out _));
        Assert.AreEqual(0x24u, home);
    }
}
