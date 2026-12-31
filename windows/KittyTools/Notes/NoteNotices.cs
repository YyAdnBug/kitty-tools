// 便签删了 / 归档了之后底部那句（REVIEW R99，照 mac NotesWindow / NoteSheetModel）：6 秒内连着删的合成「已删除 N 条」、按钮「放回」一起放回；
// 连着归档的合成「已归档 N 条」、按钮「取消归档」。全部便签窗口、打开的便签、屏幕边缘那叠共用这一份（各处连着删也合在一起）。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class NoteNotices
{
    /// <summary>这么久以内的算「连着」（同 mac）。</summary>
    private const long MergeMilliseconds = 6000;

    private static readonly List<string> Deleted = new();
    private static long _deletedAt;

    private static readonly List<string> Archived = new();
    private static long _archivedAt;

    /// <param name="undoKey">这个窗口里 Ctrl+Z 也能撤销时写进说明（全部便签窗口）。</param>
    public static void ShowDeleted(string id, bool undoKey)
    {
        // 这一串里已经放回 / 永久删了的不算（mac deletions.add().filter）
        var ids = Merge(Deleted, ref _deletedAt, id).Where(each => NoteStore.Instance?.Book.Find(each)?.DeletedAt is not null).ToList();
        NoticeHost.ShowWith(NotesWindowRules.DeletedTitle(ids.Count),
            undoKey ? T("Ctrl+Z 撤销，或到「最近删除」里放回") : T("到「全部便签」的「最近删除」里放回"), NoticeTone.Success, Glyphs.Delete, null,
            new NoticeAction(T("放回"), () =>
            {
                var back = Restored(ids, note => note.DeletedAt is not null, (store, each) => store.Restore(each));
                Deleted.Clear();
                Back(back, undoKey, archived: false, first => T("已放回「{0}」", first), count => T("已放回 {0} 条", count));
            }));
    }

    /// <param name="undoKey">同 ShowDeleted。</param>
    public static void ShowArchived(string id, bool undoKey)
    {
        var ids = Merge(Archived, ref _archivedAt, id)
            .Where(each => NoteStore.Instance?.Book.Find(each) is { DeletedAt: null, IsArchived: true }).ToList();
        NoticeHost.ShowWith(NotesWindowRules.ArchivedTitle(ids.Count),
            undoKey ? T("Ctrl+Z 撤销，或到「归档」里找回") : T("到「全部便签」的「归档」里找回"), NoticeTone.Success, Glyphs.Archive, null,
            new NoticeAction(T("取消归档"), () =>
            {
                var back = Restored(ids, note => note is { DeletedAt: null, IsArchived: true }, (store, each) => store.SetArchived(each, false, toFront: false));
                Archived.Clear();
                Back(back, undoKey, archived: true, first => T("已取消归档「{0}」", first), count => T("已取消归档 {0} 条", count));
            }));
    }

    /// <summary>这几条里还是那个样子的放回去；返回放回了哪几条。</summary>
    private static List<string> Restored(List<string> ids, Func<Note, bool> still, Action<NoteStore, string> put)
    {
        if (NoteStore.Instance is not { } store)
        {
            return new List<string>();
        }

        var back = ids.Where(each => store.Book.Find(each) is { } note && still(note)).ToList();
        foreach (var each in back)
        {
            put(store, each);
        }

        return back;
    }

    /// <summary>全部便签窗口里多选一起删的 / 一起归档的那一批（mac deleteTargets / archiveTargets）：按钮整批放回，不和连着删的合在一起。</summary>
    public static void ShowBatch(IReadOnlyList<string> ids, bool archived)
        => NoticeHost.ShowWith(archived ? NotesWindowRules.ArchivedTitle(ids.Count) : NotesWindowRules.DeletedTitle(ids.Count),
            archived ? T("Ctrl+Z 撤销，或到「归档」里找回") : T("Ctrl+Z 撤销，或到「最近删除」里放回"), NoticeTone.Success, archived ? Glyphs.Archive : Glyphs.Delete, null,
            new NoticeAction(archived ? T("取消归档") : T("放回"), () =>
            {
                if (NoteStore.Instance is not { } store)
                {
                    return;
                }

                var back = ids.Where(id => store.Book.Find(id) is { } note && (archived ? note is { DeletedAt: null, IsArchived: true } : note.DeletedAt is not null)).ToList();
                store.Batch(back, (book, id, now) => archived ? book.SetArchived(id, false, now, toFront: false) : book.Restore(id, now));
                NotesWindow.PutBack(back, archived);
            }));

    /// <summary>放回以后：全部便签窗口里选中放回的那条（结果就在列表上，不另说）；从那叠、浮动便签删的屏幕上看不出来，说一句（同 mac）。</summary>
    private static void Back(List<string> back, bool visible, bool archived, Func<string, string> one, Func<int, string> many)
    {
        if (visible)
        {
            NotesWindow.PutBack(back, archived);
            return;
        }

        if (back.Count == 0 || NoteStore.Instance?.Book.Find(back[0]) is not { } first)
        {
            return;
        }

        NoticeHost.ShowWith(back.Count > 1 ? many(back.Count) : one(first.DisplayTitle), string.Empty, NoticeTone.Success, Glyphs.Undo, null);
    }

    /// <summary>读屏开着时从 from 这儿念一句（结果就在眼前、不出提示的那几样：固定、换颜色、浮出来、收回；mac Island.announce）。</summary>
    public static void Announce(FrameworkElement from, string text)
    {
        if (!ScreenReader.IsOn)
        {
            return;
        }

        try
        {
            var peer = FrameworkElementAutomationPeer.FromElement(from) ?? FrameworkElementAutomationPeer.CreatePeerForElement(from);
            // Border、Grid 自己没有读屏对象：借里面第一个有的
            peer ??= VisualTreeHelper.GetChildrenCount(from) > 0 && VisualTreeHelper.GetChild(from, 0) is FrameworkElement child
                ? FrameworkElementAutomationPeer.CreatePeerForElement(child)
                : null;
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, text, "notes.action");
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.announce-failed {ex.GetType().Name}");
        }
    }

    private static List<string> Merge(List<string> recent, ref long at, string id)
    {
        var now = Environment.TickCount64;
        if (now - at > MergeMilliseconds)
        {
            recent.Clear();
        }

        at = now;
        if (!recent.Contains(id))
        {
            recent.Add(id);
        }

        return recent.ToList();
    }
}
