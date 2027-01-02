// mac 0.10.6 之后删掉或改了说法、Windows 还在用的那一句的英文（PLAN-v47 重新从 mac 0.12.0 导表时留下的）。
// 哪一句在 Windows 上也不用了，就从这里删掉；一条都不剩时把文件和 Parts 里那一行一起删。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Kept() =>
    [
        // mac 0.12.1（bc65341e）删掉、Windows 这会儿还在用的（PLAN-v62；各块换掉说法时顺手删）
        ("封面的颜色：跟着每首歌的封面变", "Artwork color follows each song’s artwork"),
        ("译文按原来的位置盖回图上", "Placed over the original text"),
        ("在翻译浮窗里看，能对比几个服务", "In the translation panel, to compare services"),
        // mac 18e6ef90（0.12.1 之后那几批）删掉、Windows 这会儿还在用的（PLAN-v76；各块换掉说法时顺手删）
        ("已撤销，{0} 条不会被清理", "{0|Undone. {0} item won’t be cleaned up|Undone. {0} items won’t be cleaned up}"),
        ("放弃录音（不保存）", "Discard recording (not saved)"),
        ("再点一次放弃，不会保存", "Click again to discard without saving"),
        ("放弃录制（不保存）", "Discard recording (not saved)"),
        ("保持唤醒的自动停参考了 KeepingYouAwake（MIT 许可，只借思路）", "Keep Awake’s auto stop is inspired by KeepingYouAwake (MIT License, ideas only)"),
        ("平滑滚动的部分做法参考了 Mos（CC BY-NC 4.0，只借思路）", "Parts of Smooth Scrolling are inspired by Mos (CC BY-NC 4.0, ideas only)"),
        ("网址可以直接打开；Markdown 和 HTML 贴进文档、网页就是一张图。", "A URL opens directly; Markdown and HTML show up as an image when pasted into a document or web page."),
        ("截图原样传上去、不加密，拿到链接的人都看得到。", "Screenshots are uploaded as-is, unencrypted; anyone with the link can see them."),
        ("状态屏的动画表情来自 Microsoft Fluent Emoji（MIT 许可）", "Animated emoji on the Status Screen come from Microsoft Fluent Emoji (MIT License)"),
        ("许可全文", "Full License"),
        ("便签的交互参考了 Noty（MIT 许可）", "Notes interactions are based on Noty (MIT License)"),
        ("窗口布局的位置算法改写自 Rectangle（MIT 许可）", "Window Layout’s placement math is adapted from Rectangle (MIT License)"),
        ("十种标注工具（再按一次收起）", "The ten annotation tools (press again to put away)"),
        ("十种标注工具，各自的键见「截图 · 标注」（再按一次收起）", "The ten annotation tools; see “Screenshot · Annotate” for each key (press again to put away)"),
    ];
}
