// 长截图面板上状态行那句话（PLAN-v51，照 mac ScrollCapture.status）：每拼完一帧、每次操作后按当时的几个状态重新算一句，
// 不在各处各写一句（那样会漏说、会被马上盖掉、会过时）。先后：等着再按一次 Esc > 要停留的提示（截屏失败、到头了、开头那句）>
// 最长 > 对不上 > 往回看 > 操作说明；对不上（没到最长）盖过平常色的提示：停在「已经滚到底了」以后手动滚得太快，要看到橙字。
namespace KittyTools.Core;

/// <summary>平常（含滚到底、到最长这类正常结束）/ 要注意（截屏失败，橙色）/ 对不上（橙色，刚变成对不上时抖一下）/ 等着再按一次 Esc（危险色）。</summary>
public enum ScrollTone
{
    Normal,
    Warning,
    Lost,
    Danger,
}

/// <param name="Announces">变了时让读屏念出来（读屏的焦点多半不在面板上）；平常的操作说明不念。</param>
public sealed record ScrollStatus(string Text, ScrollTone Tone = ScrollTone.Normal, bool Announces = true)
{
    /// <param name="armed">按过一下 Esc，等着第二下。</param>
    /// <param name="notice">要停留的提示：接上新的一段、重新开自动滚动时清掉。</param>
    /// <param name="full">到最长了。</param>
    /// <param name="lost">这会儿对不上。</param>
    /// <param name="auto">自动滚动着。</param>
    /// <param name="browsing">在预览上往回看。</param>
    public static ScrollStatus Of(bool armed, ScrollStatus? notice, bool full, bool lost, bool auto, bool browsing)
    {
        if (armed)
        {
            return new(T("再按一次 Esc 放弃这张长图"), ScrollTone.Danger);
        }

        if (notice is not null && !(lost && !full && notice.Tone == ScrollTone.Normal))
        {
            return notice;
        }

        if (full)
        {
            return new(T("已经最长了，按 Enter 拷贝"));
        }

        if (lost)
        {
            return new(T("对不上了：往回滚一点，再慢慢滚"), ScrollTone.Lost);
        }

        if (browsing)
        {
            return new(T("双击预览回到最新"), Announces: false);
        }

        return new(auto ? T("自动滚动中，按空格或移出选区停止") : T("在选区里滚动，或按空格自动滚动"), Announces: false);
    }
}
