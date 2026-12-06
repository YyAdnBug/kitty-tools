// 剪贴板保留策略（纯函数）：按保留天数、普通图片总占用决定这一轮删哪些条目。
// 收藏的不受两条影响；图片额度只算普通图片，从最旧的删起，最新的一张普通图片这一轮不删。
namespace KittyTools.Core;

public enum ClipKind
{
    Text,
    Image,
    Files,
}

/// <summary>清理计划需要知道的字段；调用方按复制时间新→旧传入。Favorite = 留下的（收藏 ∨ 片段，同 mac isRetained）。</summary>
public readonly record struct RetentionItem(
    string Id,
    ClipKind Kind,
    long CopiedAtMs,
    int ImageBytes,
    bool Favorite);

/// <summary>保留天数 0 = 永久；图片上限 0 = 不限。</summary>
public readonly record struct RetentionLimits(int MaxAgeDays, long ImageBudgetBytes)
{
    public long? MaxAgeMs => MaxAgeDays > 0 ? MaxAgeDays * 86_400_000L : null;
}

public static class Retention
{
    /// <summary>
    /// 用户明确留下的（收藏 ∨ 片段 ∨ 在收藏夹里，同 mac isRetained）：保留天数、图片占用、清空都不动它们，同步也只同步这些。
    /// 剪贴板库和同步那两处都调这一条（REVIEW R52：以前写了三份）。
    /// </summary>
    public static bool IsRetained(bool favorite, bool snippet, string? group) => favorite || snippet || group is not null;

    /// <summary>不再留下的条目是不是已经超过保留天数（取消收藏 / 移出片段后要不要进撤销栈，照 mac changeRetention）。</summary>
    public static bool IsExpired(long copiedAtMs, RetentionLimits limits, long nowMs)
        => limits.MaxAgeMs is { } maxAge && nowMs - copiedAtMs > maxAge;

    /// <summary>
    /// 返回这一轮要删的条目 id。items 必须按复制时间新→旧；同一毫秒按 id 无所谓，调用方排序时会带上 rowid。
    /// hoursOfDay 不做处理：保留天数按整 24 小时算。
    /// </summary>
    public static HashSet<string> Plan(
        IReadOnlyList<RetentionItem> items,
        RetentionLimits limits,
        long nowMs)
    {
        var doomed = new HashSet<string>(StringComparer.Ordinal);
        var ordinary = new List<RetentionItem>(items.Count);
        foreach (var item in items)
        {
            if (!item.Favorite)
            {
                ordinary.Add(item);
                if (limits.MaxAgeMs is { } maxAge && nowMs - item.CopiedAtMs > maxAge)
                {
                    doomed.Add(item.Id);
                }
            }
        }

        if (limits.ImageBudgetBytes <= 0)
        {
            return doomed;
        }

        // 还没被天数删掉的普通图片，新→旧。
        var images = new List<RetentionItem>();
        long total = 0;
        foreach (var item in ordinary)
        {
            if (item.Kind == ClipKind.Image && !doomed.Contains(item.Id))
            {
                images.Add(item);
                total += item.ImageBytes;
            }
        }

        // 最新的一张普通图片这一轮不删：从第二新的开始，按最旧的先删，直到额度够。
        for (var index = images.Count - 1; index >= 1 && total > limits.ImageBudgetBytes; index--)
        {
            var item = images[index];
            doomed.Add(item.Id);
            total -= item.ImageBytes;
        }

        return doomed;
    }

    /// <summary>
    /// 设置里改短保留期 / 改小图片占用之前那句确认（mac ClipboardTab.pruneWarning，第四轮体检 E4）：
    /// 会删掉几条普通历史（其中几张图片），收藏和片段不受影响。
    /// </summary>
    public static string PruneWarning(int items, int images)
    {
        // 整句一个键（同 mac 的三句，PLAN-v37 C）
        return images == 0 ? T("会删掉 {0} 条普通历史，收藏和片段不受影响。", items)
            : images == items ? T("会删掉 {0} 张普通历史里的图片，收藏和片段不受影响。", images)
            : T("会删掉 {0} 条普通历史（其中 {1} 张图片），收藏和片段不受影响。", items, images);
    }
}
