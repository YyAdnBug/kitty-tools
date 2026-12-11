// 快捷键叫出翻译浮窗（PLAN-v41 R211 R212，mac issue #81）：划词取词什么时候不用 Ctrl+C 兜底（期望值照 mac SelectionReaderTests，
// AXRole 换成 UIA 的控件类型 + 框架）、慢了记的那句（照 mac TranslateLatencyNoteTests：150 ms 以下不记，分段写）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TranslateHotkeyTests
{
    private const int Document = 50030;
    private const int Pane = 50033;

    // mac: emptySelectionInTextInputSkipsCopy()
    [TestMethod]
    public void EmptySelectionInTextInputSkipsCopy()
    {
        foreach (var framework in new[] { "Win32", "WinForm", "WPF", "XAML", "DirectUI" })
        {
            foreach (var type in new[] { SelectionRead.EditControlType, SelectionRead.ComboBoxControlType })
            {
                Assert.AreEqual(SelectionReadKind.Empty, SelectionRead.Outcome(type, framework, string.Empty), $"{type} {framework}");
                Assert.AreEqual(SelectionReadKind.Empty, SelectionRead.Outcome(type, framework, " \n"), $"{type} {framework}");
            }
        }
    }

    // mac: otherCasesFallBackToCopy()
    [TestMethod]
    public void OtherCasesFallBackToCopy()
    {
        // UIA 读不到（没有文字模式）
        Assert.AreEqual(SelectionReadKind.Unknown, SelectionRead.Outcome(SelectionRead.EditControlType, "Win32", null));
        // 报空但不是输入框：可能只是没实现（文档、面板）
        Assert.AreEqual(SelectionReadKind.Unknown, SelectionRead.Outcome(Document, "Win32", string.Empty));
        Assert.AreEqual(SelectionReadKind.Unknown, SelectionRead.Outcome(Pane, "XAML", string.Empty));
        // 网页里的输入框（Chromium / Electron、Firefox）报空不信
        Assert.AreEqual(SelectionReadKind.Unknown, SelectionRead.Outcome(SelectionRead.EditControlType, "Chrome", string.Empty));
        Assert.AreEqual(SelectionReadKind.Unknown, SelectionRead.Outcome(SelectionRead.EditControlType, "Gecko", string.Empty));
        // 焦点元素是什么读不出来
        Assert.AreEqual(SelectionReadKind.Unknown, SelectionRead.Outcome(null, null, string.Empty));
    }

    // mac: selectedTextIsUsedAsIs()
    [TestMethod]
    public void SelectedTextIsUsedAsIs()
    {
        Assert.AreEqual(SelectionReadKind.Text, SelectionRead.Outcome(Document, "Chrome", " hello "));
        Assert.AreEqual(SelectionReadKind.Text, SelectionRead.Outcome(null, null, "你好"));
    }

    // mac: TranslateLatencyNoteTests
    [TestMethod]
    public void SlowPressesAreSplit()
    {
        var press = new HotKeyPress(100_000, 100_010);
        Assert.IsNull(HotKeyLatency.Note(press, null, 100_149));
        Assert.AreEqual(
            "total=180ms key-to-handler=10ms handler-to-shown=170ms",
            HotKeyLatency.Note(press, null, 100_180));
        Assert.AreEqual(
            "total=700ms key-to-handler=10ms reading=600ms handler-to-shown=690ms",
            HotKeyLatency.Note(press, 600, 100_700));
    }
}
