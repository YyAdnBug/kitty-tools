// 划词取词时 UI Automation 读到的结果怎么算（PLAN-v41 R211，mac 11c0fc8a SelectionReader.outcome，issue #81；纯函数配单测）：
// 读到字就用；焦点在系统自己的输入框里、读成功了、选中的是空的 → 确定没选中，不发 Ctrl+C 白等（剪贴板一直不变时要等满 500 ms）；
// 读不到、焦点不是输入框（文档、网页区域、自绘的）报空可能只是没实现 → 照旧交给 Ctrl+C 兜底。
// 「系统自己的输入框」= 控件类型是编辑框 / 组合框，且框架是 Win32 / WinForms / WPF / XAML / DirectUI（mac 认 AXTextField / AXTextArea /
// AXComboBox）；Chromium、Electron、Firefox 的网页输入框框架是 Chrome / Gecko，不信它报的空。
// 0.12.1 起（PLAN-v70 R429 R430，期望值照 mac SelectionReaderTests）：网页里的长选区段落会丢的先 Ctrl+C（Web）；Ctrl+C 拷来的是文件、
// 是编辑器没选中时拷的整行，不算选中的字（IsNotSelection）；译文粘回去之前核对选中的还是不是原来那段（StillSelects）。
using System.Text;

namespace KittyTools.Core;

public enum SelectionReadKind
{
    /// <summary>读到了选中的字。</summary>
    Text,

    /// <summary>焦点在系统的输入框里、选中的是空的：确定没选中，不用 Ctrl+C 兜底。</summary>
    Empty,

    /// <summary>读不到、或者不是系统的输入框：交给 Ctrl+C 兜底。</summary>
    Unknown,

    /// <summary>读到了，但段落之间的换行丢了（Firefox 的网页）：先 Ctrl+C，拿不到再用读到的。</summary>
    Web,
}

public static class SelectionRead
{
    /// <summary>UIA 的控件类型 id：编辑框（UIA_EditControlTypeId）、组合框（UIA_ComboBoxControlTypeId）。</summary>
    public const int EditControlType = 50004;

    public const int ComboBoxControlType = 50003;

    /// <summary>文档（UIA_DocumentControlTypeId）：网页的正文。</summary>
    public const int DocumentControlType = 50030;

    /// <summary>
    /// 网页往剪贴板放自定义数据的格式名（VS Code 一家是网页做的，「没选中、拷的是整行」写在这里面）。
    /// </summary>
    public const string WebCustomData = "Chromium Web Custom MIME Data Format";

    /// <summary>没选中时拷整行的编辑器另放的空格式，有它就是整行：Visual Studio；用 Scintilla 做的编辑器（Notepad++ 这些）两个都放。</summary>
    public static readonly string[] LineCopyFormats = { "VisualStudioEditorOperationsLineCutCopyClipboardTag", "MSDEVLineSelect" };

    /// <summary>发了 Ctrl+C 最多等剪贴板动多久（毫秒）：UIA 读成功了、只是报的「没选中」信不过（网页、自绘的编辑器）的少等一半。</summary>
    public static int CopyWait(string? selected) => selected is null ? 500 : 250;

    /// <summary>报空信得过的 UIA 框架（CurrentFrameworkId）。</summary>
    private static readonly HashSet<string> TrustedFrameworks = new(StringComparer.OrdinalIgnoreCase)
    {
        "Win32", "WinForm", "WPF", "XAML", "DirectUI",
    };

    /// <param name="controlType">焦点元素的控件类型 id（读不到 null）。</param>
    /// <param name="framework">焦点元素的框架 id（读不到 null）。</param>
    /// <param name="selected">TextPattern 读成功时选中的字（有文字模式、没选中是 ""）；读失败 null。</param>
    public static SelectionReadKind Outcome(int? controlType, string? framework, string? selected)
    {
        if (selected is null)
        {
            return SelectionReadKind.Unknown;
        }

        if (!string.IsNullOrWhiteSpace(selected))
        {
            // Firefox 的网页把几段直接接在一起给（Chrome 一家带着段落的换行）：不止一个词、里面又没有换行的先 Ctrl+C
            return controlType == DocumentControlType && framework == "Gecko" && !IsWord(selected) && !selected.AsSpan().ContainsAny('\n', '\r')
                ? SelectionReadKind.Web
                : SelectionReadKind.Text;
        }

        return controlType is EditControlType or ComboBoxControlType && framework is not null && TrustedFrameworks.Contains(framework)
            ? SelectionReadKind.Empty
            : SelectionReadKind.Unknown;
    }

    /// <summary>网页里就选了一个词（不长、没有空白）：不会有段落，读到的直接用。</summary>
    private static bool IsWord(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= 12 && !trimmed.Any(char.IsWhiteSpace);
    }

    /// <summary>
    /// Ctrl+C 拷来的网页自定义数据说「没选中，这是整行」（VS Code 一家：vscode-editor-data 里的 isFromEmptySelection）。数据是一段
    /// JSON 包在 UTF-16 里，不解包、直接找那几个字节；拷的字里碰巧有这一句时引号是转义过的，对不上。
    /// ponytail: JetBrains 一家没有记号，没选中时拷的整行照样会拿去翻（mac 同）。
    /// </summary>
    public static bool IsEmptyEditorSelection(ReadOnlySpan<byte> data)
    {
        const string mark = "\"isFromEmptySelection\":true";
        return data.IndexOf(Encoding.Unicode.GetBytes(mark)) >= 0 || data.IndexOf(Encoding.UTF8.GetBytes(mark)) >= 0;
    }

    /// <summary>
    /// 译文粘回去之前：现在选中的还是原来那段吗。空白不算（Ctrl+C 拿到的和 UIA 读到的，换行、不换行空格常常不一样）；没选中了 = 变了；
    /// 读不到的、网页里的照旧粘。
    /// </summary>
    public static bool StillSelects(string source, SelectionReadKind kind, string? now) => kind switch
    {
        SelectionReadKind.Text => Packed(source) == Packed(now ?? string.Empty),
        SelectionReadKind.Empty => false,
        _ => true,
    };

    private static string Packed(string text) => string.Concat(text.Where(letter => !char.IsWhiteSpace(letter)));
}
