// 剪贴板「编辑内容」「新建片段」对话框的正文（mac ClipboardPanelModel.canSave）。XAML 多行输入框里的换行一律是 \r，
// 存进库、粘出去、同步给 mac 之前要换回来：不换的话粘到别的程序里断行不对，也永远「和原文不一样」。纯函数，配单测。
namespace KittyTools.Core;

public static class ClipEdit
{
    /// <summary>输入框里的字换回原文用的换行：原文有 \r\n（从 Windows 程序里复制来的）就用 \r\n，别的（新写的片段、mac 同步来的）用 \n。</summary>
    public static string Text(string typed, string initial)
    {
        var text = Unified(typed);
        return initial.Contains("\r\n", StringComparison.Ordinal) ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text;
    }

    /// <summary>能不能保存：去掉空白不是空的，而且和原文不一样（换行的写法不算）。</summary>
    public static bool CanSave(string typed, string initial)
        => !string.IsNullOrWhiteSpace(typed) && IsChanged(typed, initial);

    /// <summary>和打开时的字不一样（换行的写法不算）：对话框里有没有没存的字也看它（PLAN-v76 R515）。</summary>
    public static bool IsChanged(string typed, string initial)
        => !string.Equals(Unified(typed), Unified(initial), StringComparison.Ordinal);

    private static string Unified(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}
