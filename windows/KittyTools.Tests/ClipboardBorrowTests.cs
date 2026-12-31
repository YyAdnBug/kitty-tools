// 借剪贴板再放回的账、记文件还是记图、图片带着的网址、关键词会不会被输入法提前上屏一半（PLAN-v68）。期望值照 mac 41cd47d1
// （Shell/Paster.swift、Clipboard/ClipboardWatcher.swift prefersContent、SnippetExpand/SnippetExpander.swift mayCommitEarly）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ClipboardBorrowTests
{
    [TestMethod]
    public void SecondBorrowGetsTheFirstOriginal()
    {
        var borrow = new ClipboardBorrow<string>();
        Assert.IsNull(borrow.Held(10), "没借着");
        var first = borrow.Lend("用户的", 11);
        Assert.AreEqual("用户的", borrow.Held(11), "还没放回就又借：头一次存下的那份");
        var second = borrow.Lend(borrow.TakeOver(11)!.Value.Original, 12);
        Assert.IsFalse(borrow.IsCurrent(first), "又借了一次：上一次的等待作废");
        Assert.IsTrue(borrow.IsCurrent(second));
        Assert.AreEqual("用户的", borrow.Take(12));
        Assert.IsNull(borrow.Take(12), "放回过了");
        Assert.IsFalse(borrow.IsCurrent(second), "放回过了，那一轮的等待也作废");
    }

    [TestMethod]
    public void TakingOverKeepsTheDebt()
    {
        var borrow = new ClipboardBorrow<string>();
        Assert.IsNull(borrow.TakeOver(10), "没借着");
        var first = borrow.Lend("用户的", 11);
        var next = borrow.TakeOver(11)!.Value;
        Assert.AreEqual("用户的", next.Original);
        Assert.IsFalse(borrow.IsCurrent(first), "上一次的等待作废");
        Assert.IsTrue(borrow.IsCurrent(next.Round), "接手的那一位什么都没写就走了：到点照样放回");
        Assert.AreEqual("用户的", borrow.Take(11));

        borrow.Lend("用户的", 11);
        Assert.IsNull(borrow.TakeOver(12), "别人写过了：不给，账也清掉");
        Assert.IsNull(borrow.Take(11));
    }

    [TestMethod]
    public void FailedReturnStaysOnTheBooks()
    {
        var borrow = new ClipboardBorrow<string>();
        var first = borrow.Lend("用户的", 11);
        var due = borrow.Take(11)!;
        var again = borrow.Lend(due, 11);
        Assert.IsFalse(borrow.IsCurrent(first));
        Assert.IsTrue(borrow.IsCurrent(again), "剪贴板打不开：重新记上，过一会儿再试");
        Assert.AreEqual("用户的", borrow.Held(11), "这期间 {clipboard} 读到的还是用户那份");
        Assert.IsNull(borrow.Take(13), "等着再试的时候别人写过了：算了，留着别人的");
    }

    [TestMethod]
    public void SomeoneElsesCopyIsLeftAlone()
    {
        var borrow = new ClipboardBorrow<string>();
        borrow.Lend("用户的", 11);
        Assert.IsNull(borrow.Held(12), "别人写过了：不当成我们写的");
        Assert.IsNull(borrow.Take(12), "别人写过就不放回");
        Assert.IsNull(borrow.Take(11), "账也清了");
        borrow.Lend("用户的", 11);
        Assert.AreEqual("用户的", borrow.Take(11), "退出、粘贴队列要核对时马上放回");
    }

    [TestMethod]
    public void OneStillImageFileWithPixelsIsAnImage()
    {
        Assert.IsTrue(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\shot.png" }, hasText: false, hasImage: true), "截图工具、聊天软件");
        Assert.IsTrue(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\A.JPEG" }, hasText: false, hasImage: true), "不分大小写");
        Assert.IsFalse(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\shot.png" }, hasText: false, hasImage: false), "资源管理器复制的文件不带图");
        Assert.IsFalse(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\shot.png" }, hasText: true, hasImage: true), "带着字的照旧记文件");
        Assert.IsFalse(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\a.gif" }, hasText: false, hasImage: true), "gif 的图里只有一帧");
        Assert.IsFalse(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\a.png", @"C:\Temp\b.png" }, hasText: false, hasImage: true), "两个文件");
        Assert.IsFalse(ClipboardSourceRules.PrefersImage(new[] { @"C:\Temp\a.pdf" }, hasText: false, hasImage: true));
    }

    [TestMethod]
    public void TextThatIsOnlyTheImagesAddress()
    {
        Assert.IsTrue(ClipboardSourceRules.IsImageAddress(" https://example.com/a.png\n", "https://example.com/a.png"));
        Assert.IsTrue(ClipboardSourceRules.IsImageAddress("https://example.com/图.png", "https://example.com/%E5%9B%BE.png"), "转没转义都算");
        Assert.IsFalse(ClipboardSourceRules.IsImageAddress("看这张 https://example.com/a.png", "https://example.com/a.png"));
        Assert.IsFalse(ClipboardSourceRules.IsImageAddress("https://example.com/a.png", null), "没带网址的");
        Assert.IsFalse(ClipboardSourceRules.IsImageAddress(null, "https://example.com/a.png"));
        Assert.IsFalse(ClipboardSourceRules.IsImageAddress(string.Empty, string.Empty));
    }

    [TestMethod]
    public void KeywordsAnInputMethodMaySplit()
    {
        Assert.IsTrue(SnippetKeyword.MayCommitEarly("cap/"), "字母先上屏、最后那个符号后到");
        Assert.IsTrue(SnippetKeyword.MayCommitEarly(";a1"));
        Assert.IsFalse(SnippetKeyword.MayCommitEarly(";mail"), "以字母结尾的还在组字");
        Assert.IsFalse(SnippetKeyword.MayCommitEarly("//"), "全是符号的输入法不拦");
        Assert.IsFalse(SnippetKeyword.MayCommitEarly(";1"));
        Assert.IsFalse(SnippetKeyword.MayCommitEarly(string.Empty));
    }
}
