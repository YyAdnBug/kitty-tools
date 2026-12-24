// 关于页的更新日志（PLAN-v16 G1，mac 02e74ee1 的 AboutTab.firstExpanded，纯函数配单测）：一开始只展开当前版本，
// 别的折叠成一行；changelog 里没有当前版本号（开发中的新版本）就展开最新那条（列表最新在前）。「已更新到 x」那条提示也从这里取这一版的摘要。
using System.Text.Json;

namespace KittyTools.Core;

public static class ChangelogRules
{
    public static string? FirstExpanded(IReadOnlyList<string> versions, string current)
        => versions.Contains(current) ? current : versions.Count > 0 ? versions[0] : null;

    /// <summary>changelog.json 里 version 这一版的摘要：英文界面用 summaryEn，没有就中文（同关于页）；没有这一版（开发中的、测试版）是 null。</summary>
    public static string? Summary(string json, string version, bool english)
    {
        using var document = JsonDocument.Parse(json);
        foreach (var entry in document.RootElement.GetProperty("entries").EnumerateArray())
        {
            if (entry.GetProperty("version").GetString() == version)
            {
                return english && entry.TryGetProperty("summaryEn", out var translated) && translated.GetString() is { Length: > 0 } text
                    ? text
                    : entry.GetProperty("summary").GetString();
            }
        }

        return null;
    }

    /// <summary>折叠那一行的读屏名：版本、日期和「已展开 / 已折叠」。</summary>
    public static string AccessibleName(string version, string date, bool current, bool expanded)
        => string.Join(L10n.Id("list.separator", "，"),
            new[] { version, current ? T("当前版本") : null, date, expanded ? T("已展开") : T("已折叠") }.OfType<string>());
}
