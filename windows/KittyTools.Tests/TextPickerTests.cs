// 识出来的字拖着选（PLAN-v50 §1，TextPicker）：钉图、截图框选共用的那一份状态。行为照 mac 的实况文本：单击不选、拖开才选、双击选词。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TextPickerTests
{
    private static TextPicker Loaded()
    {
        var picker = new TextPicker();
        picker.Load(new OcrLine[]
        {
            new("你好世界", new RectD(10, 10, 80, 20), new[]
            {
                new OcrWord("你", new RectD(10, 10, 20, 20)),
                new OcrWord("好", new RectD(30, 10, 20, 20)),
                new OcrWord("世", new RectD(50, 10, 20, 20)),
                new OcrWord("界", new RectD(70, 10, 20, 20)),
            }),
            new("hello big world", new RectD(10, 50, 150, 20), new[]
            {
                new OcrWord("hello", new RectD(10, 50, 50, 20)),
                new OcrWord("big", new RectD(70, 50, 30, 20)),
                new OcrWord("world", new RectD(110, 50, 50, 20)),
            }),
        });
        return picker;
    }

    /// <summary>两个字一个词（你好 / 世界），当系统的断词。</summary>
    private static (int Start, int Length) Pairs(string text, int index) => (index / 2 * 2, 2);

    [TestMethod]
    public void ClickAloneSelectsNothing()
    {
        var picker = Loaded();
        Assert.IsTrue(picker.Press(35, 20, 2));
        Assert.IsFalse(picker.Drag(36, 20, 3), "手抖不到 3 不算拖开");
        picker.Release();
        Assert.IsFalse(picker.HasSelection);
        Assert.AreEqual(string.Empty, picker.SelectedText);
    }

    [TestMethod]
    public void DragSelectsAcrossLines()
    {
        var picker = Loaded();
        picker.Press(55, 20, 2);
        Assert.IsTrue(picker.Drag(80, 60, 3));
        Assert.AreEqual("世界\nhello big", picker.SelectedText);
        Assert.IsTrue(picker.Drag(12, 12, 3), "倒着拖回去：按下的那个字一直在里面");
        Assert.AreEqual("你好世", picker.SelectedText);
        Assert.AreEqual(1, picker.SelectedBoxes.Count);
        picker.Release();
        Assert.IsFalse(picker.Drag(200, 60, 3), "松手以后不跟着指针走");
        Assert.AreEqual("你好世", picker.SelectedText);
    }

    [TestMethod]
    public void DoubleClickTakesWholeWord()
    {
        var picker = Loaded();
        Assert.IsTrue(picker.Press(75, 20, 2, doubled: true, Pairs));
        Assert.AreEqual("世界", picker.SelectedText, "中文按系统的断词选");
        picker.Drag(35, 20, 3);
        Assert.AreEqual("好世界", picker.SelectedText, "双击之后接着拖：那个词一直在里面");
        picker.Press(80, 60, 2, doubled: true, Pairs);
        Assert.AreEqual("big", picker.SelectedText, "西文一个框就是一个词，不问断词");
        picker.Press(75, 20, 2, doubled: true);
        Assert.AreEqual("界", picker.SelectedText, "没有断词时只选那一个字");
    }

    [TestMethod]
    public void BlankPressLeavesItToTheCaller()
    {
        var picker = Loaded();
        picker.SelectAll();
        Assert.IsFalse(picker.Press(300, 300, 2));
        Assert.IsTrue(picker.HasSelection, "空白处按下清不清归调用方");
        Assert.IsTrue(picker.Clear());
        Assert.IsFalse(picker.Clear(), "Esc 靠它分：先清选中，再按退出");
    }

    [TestMethod]
    public void AllTextAndLineBoxes()
    {
        var picker = Loaded();
        Assert.AreEqual("你好世界\nhello big world", picker.AllText);
        Assert.AreEqual(2, picker.LineBoxes.Count);
        picker.SelectLine(1);
        Assert.AreEqual("hello big world", picker.SelectedText);
        picker.Load(Array.Empty<OcrLine>());
        Assert.IsFalse(picker.HasWords);
        Assert.IsFalse(picker.HasSelection, "换了图，选中的不留");
        Assert.IsFalse(picker.OnText(35, 20, 2));
    }
}
