// issue #66「用 Win+V 打开剪贴板」的按键判断：只吞 Win+V 本身，自动重复和松开跟着吞，别的组合、Kitty 自己发的、别的键都放过；
// 别的程序注入的 Win+V 照样认（0.6.0 真机反馈）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class WinVKeyTests
{
    private const uint V = WinVKey.VkV;

    [TestMethod]
    public void WinVFiresOnceAndSwallowsRepeatAndRelease()
    {
        var keys = new WinVKey();
        Assert.AreEqual((true, true), keys.Feed(V, down: true, own: false, winDown: true, otherModifiersDown: false));
        Assert.AreEqual((true, false), keys.Feed(V, true, false, true, false), "按住不放的自动重复：吞、不再打开");
        Assert.AreEqual((true, false), keys.Feed(V, false, false, false, false), "先松了 Win 再松 V：V 的松开照样吞");
        Assert.AreEqual((false, false), keys.Feed(V, false, false, false, false), "再来一个松开不吞");
        Assert.AreEqual((true, true), keys.Feed(V, true, false, true, false), "下一次 Win+V 照样打开");
    }

    [TestMethod]
    public void OtherCombosAndKeysPassThrough()
    {
        var keys = new WinVKey();
        Assert.AreEqual((false, false), keys.Feed(V, true, false, winDown: false, otherModifiersDown: false), "单按 V 是打字");
        Assert.AreEqual((false, false), keys.Feed(V, false, false, false, false));
        Assert.AreEqual((false, false), keys.Feed(V, true, false, winDown: true, otherModifiersDown: true), "Win+Shift+V 这类留给系统");
        Assert.AreEqual((false, false), keys.Feed(V, false, false, true, true));
        Assert.AreEqual((false, false), keys.Feed(V, true, own: true, winDown: true, otherModifiersDown: false), "Kitty 自己发的放过");
        Assert.AreEqual((false, false), keys.Feed('C', true, false, true, false), "别的键不管");
    }

    [TestMethod]
    public void OwnKeysDoNotTouchTheSwallowedPress()
    {
        var keys = new WinVKey();
        Assert.AreEqual((true, true), keys.Feed(V, true, false, true, false));
        // 打开后马上回车粘贴：Kitty 发的 Ctrl+V 夹在中间，不算这一下的松开
        Assert.AreEqual((false, false), keys.Feed(V, true, own: true, winDown: true, otherModifiersDown: true));
        Assert.AreEqual((false, false), keys.Feed(V, false, own: true, winDown: true, otherModifiersDown: true));
        Assert.AreEqual((true, false), keys.Feed(V, false, false, true, false), "真正的松开照样吞");
    }
}
