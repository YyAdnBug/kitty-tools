// 划词取词时 UI Automation 读到的结果怎么算（PLAN-v41 R211，mac 11c0fc8a SelectionReader.outcome，issue #81；纯函数配单测）：
// 读到字就用；焦点在系统自己的输入框里、读成功了、选中的是空的 → 确定没选中，不发 Ctrl+C 白等（剪贴板一直不变时要等满 500 ms）；
// 读不到、焦点不是输入框（文档、网页区域、自绘的）报空可能只是没实现 → 照旧交给 Ctrl+C 兜底。
// 「系统自己的输入框」= 控件类型是编辑框 / 组合框，且框架是 Win32 / WinForms / WPF / XAML / DirectUI（mac 认 AXTextField / AXTextArea /
// AXComboBox）；Chromium、Electron、Firefox 的网页输入框框架是 Chrome / Gecko，不信它报的空。
namespace KittyTools.Core;

public enum SelectionReadKind
{
    /// <summary>读到了选中的字。</summary>
    Text,

    /// <summary>焦点在系统的输入框里、选中的是空的：确定没选中，不用 Ctrl+C 兜底。</summary>
    Empty,

    /// <summary>读不到、或者不是系统的输入框：交给 Ctrl+C 兜底。</summary>
    Unknown,
}

public static class SelectionRead
{
    /// <summary>UIA 的控件类型 id：编辑框（UIA_EditControlTypeId）、组合框（UIA_ComboBoxControlTypeId）。</summary>
    public const int EditControlType = 50004;

    public const int ComboBoxControlType = 50003;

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
            return SelectionReadKind.Text;
        }

        return controlType is EditControlType or ComboBoxControlType && framework is not null && TrustedFrameworks.Contains(framework)
            ? SelectionReadKind.Empty
            : SelectionReadKind.Unknown;
    }
}
