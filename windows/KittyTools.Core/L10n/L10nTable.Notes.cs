// 英文表的「Notes」区（PLAN-v37 §2）：E：便签、提醒、状态屏、插件、关于、欢迎引导、更新日志。
// 一条一个 ("中文原文", "English")，键和代码里 T("…") 的字一字不差（带参数的写 {0}）；复数写 {k|一个时|别的}，
// 显式 id 写 ("<族>.<名>", "English")。mac 表里已经有、英文也合适的不用再写；mac 的英文说的是 mac 的东西时在这里另写一条盖过去。
// 口气照 mac（TRANSLATION.md 四）：菜单项、按钮 Title Case，说明句首大写；引号 “ ”，撇号 ’；术语照五（Notes、Quick Note、Note Wall、
// Floating Note、Recently Deleted、Reminders、Snooze、Status Screen、Keep Awake、Bluetooth Sleep、Smooth Scrolling、App Shortcuts、Explorer Menu）。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Notes() =>
    [
        // ---- 便签：快速记一条 ----
        ("{0} 快速记一条", "{0} Quick Note"),
        ("新便签（Ctrl+1）", "New Note (Ctrl+1)"),
        ("{0}（Ctrl+{1}）", "{0} (Ctrl+{1})"),
        ("图片还没存好，稍等一下", "The image isn’t saved yet. Wait a moment"),
        ("去掉这张图", "Remove Image"),
        ("便签的数据打不开", "Can’t open the notes data"),

        // ---- 便签：屏幕边缘那叠、浮动便签 ----
        ("{0} 便签", "{0} Notes"),
        ("{0}（打开着）", "{0} (open)"),
        ("{0}（浮在屏幕上）", "{0} (floating)"),
        ("便签：鼠标靠过来展开，按住 Alt 拖动换位置", "Notes: move the pointer here to fan them out; hold Alt and drag to move"),
        ("还有 {0} 条，全部展开", "{0} more, show all"),
        ("在 设置 › 便签 › 屏幕边缘 里打开", "Turn it on in Settings › Notes › Screen Edge"),
        ("现在展开不了屏幕边缘的便签", "Can’t fan out the notes on the screen edge right now"),
        ("截图、录屏、状态屏结束后再试", "Try again after the screenshot, recording, or Status Screen ends"),

        // ---- 便签：编辑器 ----
        ("剪切", "Cut"),
        ("在这条便签里查找", "Find in This Note"),
        ("图片宽度", "Image Width"),
        ("拷贝图片", "Copy Image"),
        ("没能拷贝", "Couldn’t copy"),
        ("剪贴板被别的程序占着", "Another app is using the clipboard"),
        ("裁切", "Crop"),
        ("拖四个角改大小，按住框里挪，框外拖重新拉一个。原图留着，撤销能换回来。",
            "Drag the corners to resize, drag inside the frame to move it, or drag outside to draw a new one. The original is kept, so you can undo to get it back."),
        ("便签标题", "Note title"),
        ("便签设置…", "Note Settings…"),
        ("固定（Ctrl+P）", "Pin (Ctrl+P)"),
        ("{0}（Ctrl+P）", "{0} (Ctrl+P)"),
        ("操作（Ctrl+K）", "Actions (Ctrl+K)"),
        ("任务：把这一行变成任务，或变回普通行（Ctrl+T）", "Task: turn this line into a task, or back into a plain line (Ctrl+T)"),
        ("这条便签有改动没存上", "This note has changes that weren’t saved"),
        ("正在重试，先别关机或注销", "Retrying. Don’t shut down or sign out yet"),
        ("Ctrl+Z 撤销，或到「最近删除」里放回", "Press Ctrl+Z to undo, or put it back from Recently Deleted"),
        ("可以到全部便签的「最近删除」里放回", "You can put it back from Recently Deleted in All Notes"),

        // ---- 便签：全部便签窗口 ----
        ("搜索标题和正文", "Search titles and text"),
        ("便签墙：方向键挑一张，Enter 打开", "Note Wall: use the arrow keys to choose a note, then press Enter to open it"),
        ("{0}（Ctrl+N）", "{0} (Ctrl+N)"),
        ("在全部便签里打开", "Open in All Notes"),
        ("换颜色（Ctrl+. 换下一种）", "Change Color (Ctrl+. for the next one)"),
        ("排序：手动", "Sort: Manual"),
        ("排序：最近修改", "Sort: Recently Modified"),
        ("手动（能拖动排序）", "Manual (Drag to Reorder)"),
        ("换成列表", "Show as List"),
        ("换成便签墙", "Show as Note Wall"),
        ("在这里新建一条 · Ctrl+N", "Create one here · Ctrl+N"),
        ("在任何地方快速记一条 · {0}", "Quick Note from anywhere · {0}"),
        ("放回这 {0} 条", "{0|Put Back {0} Note|Put Back {0} Notes}"),
        ("永久删除这 {0} 条…", "{0|Delete {0} Note Permanently…|Delete {0} Notes Permanently…}"),
        ("归档这 {0} 条", "{0|Archive {0} Note|Archive {0} Notes}"),
        ("取消归档这 {0} 条", "{0|Unarchive {0} Note|Unarchive {0} Notes}"),
        ("删除这 {0} 条（Delete）", "{0|Delete {0} Note (Delete)|Delete {0} Notes (Delete)}"),
        ("取消选择（Esc）", "Deselect (Esc)"),
        ("在最近删除里留 {0} 天", "{0|Kept in Recently Deleted for {0} day|Kept in Recently Deleted for {0} days}"),
        ("它们会被永久删除，不能撤销。", "They’ll be deleted permanently. You can’t undo this."),
        ("其他", "Others"),
        ("上周", "Last week"),
        ("{0} 天前", "{0|{0} day ago|{0} days ago}"),
        ("{0} 周前", "{0|{0} week ago|{0} weeks ago}"),
        ("{0:M 月 d 日}", "{0:MMM d}"),
        ("{0:yyyy 年 M 月 d 日}", "{0:MMM d, yyyy}"),
        ("notes.when.today", "today at {0:t}"),
        ("notes.when.yesterday", "yesterday at {0:t}"),

        // ---- 便签：导出导入、备份 ----
        ("「{0}.md」写不进去（{1}）", "Couldn’t write “{0}.md” ({1})"),
        ("「{0}」写不进去（{1}）", "Couldn’t write “{0}” ({1})"),
        ("没能新建导出文件夹", "Couldn’t create the export folder"),
        ("没能新建导出文件夹（{0}）", "Couldn’t create the export folder ({0})"),
        ("在最近删除里", "They’re in Recently Deleted"),
        ("便签有改动没存上（{0}）。\n点「继续」退出的话，这些改动会丢。",
            "Some note changes weren’t saved ({0}).\nIf you click “Continue” to quit, these changes will be lost."),
        ("便签这次用不了，下次打开 Kitty Tools 时再试。剪贴板、翻译和别的功能不受影响。已经挪开的文件没有删，在数据目录的「damaged-日期-时间」文件夹里。",
            "Notes are unavailable this time. Kitty Tools tries again the next time it opens. Clipboard, Translate, and other features aren’t affected. The files that were moved aside weren’t deleted; they’re in a “damaged-date-time” folder in the data folder."),
        ("挪开的文件不会删，在数据目录里一个「damaged-日期-时间」的文件夹里。",
            "The moved files aren’t deleted. They’re in a “damaged-date-time” folder in the data folder."),
        ("选了重新开始，便签的文字之后还能导回来：到 设置 › 通用 点「从备份恢复」，选 {0}那份，只勾「便签」（{1} 条；图片和「最近删除」里的不在里面）。",
            "If you start over, you can bring the note text back later: in Settings › General, click “Restore from Backup”, choose the {0} backup, and check only “Notes” ({1|{1} note|{1} notes}; images and items in Recently Deleted aren’t included)."),
    ];
}
