// 读屏念出键盘换了的选中，念什么（PLAN-v30 §3，照 mac 0.10.1 第五轮体检 A1：Island.announceSettled、ActionMenu.announce、Island.excerpt）。
// 启动器、剪贴板、翻译历史和 Ctrl+K 菜单的焦点一直在搜索框里，↑↓ 换了选中读屏看不到；讲述人这类读屏开着时说一句「标题，种类」。
// 什么时候念、怎么节流在 App 的 Shell/ScreenReader.cs。纯函数配单测。
using System.Globalization;

namespace KittyTools.Core;

public static class SelectionAnnouncement
{
    /// <summary>标题只念前这么多个字（mac prefix(100)）。</summary>
    public const int TitleLimit = 100;

    /// <summary>摘录只取第一行前这么多个字（mac Island.excerpt）。</summary>
    public const int ExcerptLimit = 24;

    /// <summary>两段字之间的分隔（mac Island.comma 显式键 list.separator：中文「，」，英文「, 」）。</summary>
    public static string Comma => L10n.Id("list.separator", "，");

    /// <summary>念的那一句：标题（前 100 个字）和说明用「，」连起来，空的段不念；两段都空给空串（不念）。</summary>
    public static string Text(string title, string? detail)
    {
        var parts = new[] { Prefix(title.Trim(), TitleLimit), detail?.Trim() ?? string.Empty };
        return string.Join(Comma, parts.Where(part => part.Length > 0));
    }

    /// <summary>一段长字的开头（翻译历史念译文用，mac Island.excerpt）：去掉首尾空白，第一行前 24 个字，后面还有就加「…」。</summary>
    public static string Excerpt(string text)
    {
        var trimmed = text.Trim();
        var line = trimmed.Split('\n', 2)[0].TrimEnd('\r');
        var head = Prefix(line, ExcerptLimit);
        return head.Length < trimmed.Length ? head + "…" : head;
    }

    /// <summary>
    /// Ctrl+K 菜单里一行的说明（mac ActionMenu.announce）：右边那行小字，再加状态——带子列表的「子菜单」，勾着的「已选中」。
    /// 都没有给 null。
    /// </summary>
    public static string? MenuDetail(string? detail, bool submenu, bool isChecked)
    {
        var state = submenu ? T("子菜单") : isChecked ? T("已选中") : null;
        var parts = new[] { detail, state }.Where(part => !string.IsNullOrEmpty(part)).ToList();
        return parts.Count == 0 ? null : string.Join(Comma, parts);
    }

    /// <summary>前 n 个字（按用户看到的字算：表情、组合字不劈开）。</summary>
    private static string Prefix(string text, int limit)
    {
        var info = new StringInfo(text);
        return info.LengthInTextElements <= limit ? text : info.SubstringByTextElements(0, limit);
    }
}
