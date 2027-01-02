// 全部便签窗口和打开的便签共用的规则和文字（PLAN-v13 第 5 批，照 mac Notes/NotesWindow.swift 的 NotesWindowModel 纯函数部分）：
// 三个视图（全部 / 归档 / 最近删除）谁属于谁、选中项跟着列表怎么变、各个操作的名字（工具栏、右键菜单、操作菜单同名）、
// 列表行右边的相对时间、底下那行小字（「改于 今天 09:12 · 128 字」/「删于 昨天 22:40 · 29 天后永久删除」）、字数怎么数。
namespace KittyTools.Core.Notes;

public enum NotesScope
{
    All,
    Archive,
    Trash,
}

public static class NotesWindowRules
{
    public static string NewTitle => T("新建便签");
    public static string DeleteTitle => T("删除");
    public static string RestoreTitle => T("放回");
    public static string EraseTitle => T("永久删除…");
    public static string EmptyTrashTitle => T("清空最近删除…");
    public static string ColorTitle => T("颜色");
    public static string TaskTitle => T("任务");
    public static string TaskHelp => T("任务：把这一行变成任务，或变回普通行（Ctrl+T）");
    public static string SettingsTitle => T("便签设置");
    public static string OpenInWindowTitle => T("在全部便签里打开");
    public static string SingleExportTitle => T("导出为 Markdown…");
    public static string OverLimitText => T("一条便签最多 1 MB，这次输入没有记进去");

    /// <summary>底行：编辑器里的图片和正文对不上，之后的改动交不出去（R73）。</summary>
    public static string UnsavedText => T("这条便签有改动没存上");

    /// <summary>底行：落盘失败、正在隔一会儿重试（R75，同 mac）。</summary>
    public static string SaveRetryText => T("没存上，正在重试");

    public static string ScopeTitle(NotesScope scope) => scope switch
    {
        NotesScope.All => T("全部"),
        NotesScope.Archive => T("归档"),
        _ => T("最近删除"),
    };

    /// <summary>分段里的说法：「最近删除」的英文全称放不下，用短的（mac segmentTitle）。</summary>
    public static string SegmentTitle(NotesScope scope)
        => scope == NotesScope.Trash ? L10n.Id("notes.scope.trash.short", "最近删除") : ScopeTitle(scope);

    public static string FloatTitle(bool isFloating, bool hasEdge = true)
        => isFloating ? (hasEdge ? T("收回边缘") : T("取消浮动")) : T("浮在屏幕上");

    public static string PinTitle(Note? note) => note?.IsPinned == true ? T("取消固定") : T("固定");

    public static string ArchiveTitle(Note? note) => note?.IsArchived == true ? T("取消归档") : T("归档");

    public static string ArchivedTitle(int count) => count > 1 ? T("已归档 {0} 条", count) : T("已归档");

    public static string DeletedTitle(int count) => count > 1 ? T("已删除 {0} 条", count) : T("已删除");

    public static bool Belongs(Note note, NotesScope scope) => scope switch
    {
        NotesScope.All => note.IsActive,
        NotesScope.Archive => note.DeletedAt is null && note.IsArchived,
        _ => note.DeletedAt is not null,
    };

    public static IReadOnlyList<Note> List(NoteBook book, NotesScope scope) => scope switch
    {
        NotesScope.All => book.Active,
        NotesScope.Archive => book.Archived,
        _ => book.Trashed,
    };

    /// <summary>「全部」按最近修改排（PLAN-v26 N4，mac notesWindowSort = modified）：固定的照旧在前，各自按「改于」从新到旧（同一刻按原来的顺序）。</summary>
    public static List<Note> ByModified(IEnumerable<Note> notes)
        => notes.Select((note, index) => (note, index))
            .OrderBy(pair => pair.note.IsPinned ? 0 : 1)
            .ThenByDescending(pair => pair.note.ModifiedAt)
            .ThenBy(pair => pair.index)
            .Select(pair => pair.note)
            .ToList();

    /// <summary>列表换了之后选中谁：原来那条还在就不动，不在了选第一条，空的就不选。</summary>
    public static string? SelectionKeeping(string? id, IReadOnlyList<string> ids)
        => id is not null && ids.Contains(id) ? id : ids.Count > 0 ? ids[0] : null;

    /// <summary>从搜索框里出来（↓、Enter）落在哪条：搜着时是第一条结果，没在搜就是选中的那条（mac firstResult，PLAN-v76 R524）。</summary>
    public static string? FirstResult(bool searching, string? selection, IReadOnlyList<string> ids)
        => searching ? ids.FirstOrDefault() : selection ?? ids.FirstOrDefault();

    /// <summary>几条从列表里拿走之后选中谁：最后一条拿走的下面第一条留下的，没有就上面最近的一条留下的；本来就不在列表里给 null
    /// （mac selection(afterRemoving:) / selection(afterRemovingAll:)）。</summary>
    public static string? SelectionAfterRemovingAll(IReadOnlyCollection<string> removed, IReadOnlyList<string> ids)
    {
        var last = -1;
        for (var index = 0; index < ids.Count; index++)
        {
            if (removed.Contains(ids[index]))
            {
                last = index;
            }
        }

        return last < 0 ? null : ids.Skip(last + 1).FirstOrDefault() ?? ids.Take(last).LastOrDefault(id => !removed.Contains(id));
    }

    /// <summary>列表行右边的相对时间：「现在」「3 分钟前」「2 小时前」「昨天」「3 天前」「上周」「2 周前」，再远是日期。
    /// 最近删除里看删的时间，别处看改的时间。</summary>
    // ponytail: mac 用系统的相对时间格式（zh-Hans，named）；这里照它的几档手写，更远的写「M 月 d 日」。
    public static string Ago(Note note, long now, TimeZoneInfo zone)
    {
        var date = note.DeletedAt ?? note.ModifiedAt;
        var seconds = Math.Max(now - date, 0) / 1000;
        if (seconds < 60)
        {
            return T("现在");
        }

        if (seconds < 3600)
        {
            return T("{0} 分钟前", seconds / 60);
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(Note.Date(date).UtcDateTime, zone);
        var today = TimeZoneInfo.ConvertTimeFromUtc(Note.Date(now).UtcDateTime, zone).Date;
        var days = (today - local.Date).Days;
        if (days <= 0)
        {
            return T("{0} 小时前", seconds / 3600);
        }

        return days switch
        {
            1 => T("昨天"),
            < 7 => T("{0} 天前", days),
            < 14 => T("上周"),
            < 30 => T("{0} 周前", days / 7),
            _ => local.Year == today.Year ? T("{0:M 月 d 日}", local) : T("{0:yyyy 年 M 月 d 日}", local),
        };
    }

    /// <summary>「今天 09:12」「昨天 22:40」，再早是「10 月 1 日（3 天前）」（mac SettingsBackup.when）。</summary>
    public static string When(long milliseconds, long now, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(Note.Date(milliseconds).UtcDateTime, zone);
        var current = TimeZoneInfo.ConvertTimeFromUtc(Note.Date(now).UtcDateTime, zone);
        var days = (current.Date - local.Date).Days;
        return days switch
        {
            <= 0 => L10n.Id("notes.when.today", "今天 {0:HH:mm}", local),
            1 => L10n.Id("notes.when.yesterday", "昨天 {0:HH:mm}", local),
            _ => BackupPlan.Describe(local.Date, current),
        };
    }

    /// <summary>底下那行小字里的字数：不算空白，不数图片的令牌、颜色的标记（\r\n 算一个）。</summary>
    public static int CharacterCount(string body)
    {
        var plain = NoteMarkdown.StrippingColors(NoteImages.Stripping(body.Replace("\r\n", "\n", StringComparison.Ordinal)));
        var count = 0;
        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(plain);
        while (enumerator.MoveNext())
        {
            var element = enumerator.GetTextElement();
            if (!(element.Length == 1 && char.IsWhiteSpace(element[0])))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>最底下那行小字：「改于 今天 09:12 · 128 字」；最近删除里是「删于 昨天 22:40 · 29 天后永久删除」。</summary>
    public static string Footnote(Note note, long now, TimeZoneInfo zone, int? count = null)
    {
        if (note.DeletedAt is not { } deleted)
        {
            return T("改于 {0} · {1} 字", When(note.ModifiedAt, now, zone), count ?? CharacterCount(note.Body));
        }

        var left = deleted + NoteBook.TrashDays * 86_400_000L - now;
        var days = (int)Math.Ceiling(left / 86_400_000.0);
        return days > 0 ? T("删于 {0} · {1} 天后永久删除", When(deleted, now, zone), days) : T("删于 {0} · 即将永久删除", When(deleted, now, zone));
    }
}
