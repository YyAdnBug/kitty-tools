// 剪贴板列表的顺序（照 mac：copied_at DESC, rowid DESC，内存和库读回来的一致）。纯函数，配单测。
namespace KittyTools.Core;

/// <summary>点一下列表里的一行做什么（mac ClipboardPanelModel.click）。</summary>
public enum ClipClick
{
    Select,
    Check,
    Range,
    Paste,
}

public static class ClipOrder
{
    /// <summary>
    /// Ctrl 单击 = 勾选、Shift 单击 = 整段选；双击 = 粘贴；打开「单击条目直接粘贴」后不带修饰键的单击也是粘贴。
    /// 不是鼠标点的（读屏激活这一行，clicks = 0）照旧只选中（mac clickPastesOnlyWhenAsked）。
    /// </summary>
    public static ClipClick Click(bool control, bool shift, int clicks, bool pastesOnClick)
        => control ? ClipClick.Check
            : shift ? ClipClick.Range
            : clicks >= 2 || (clicks == 1 && pastesOnClick) ? ClipClick.Paste
            : ClipClick.Select;

    /// <summary>「置顶」那一组的分组键（PLAN-v39，mac toppedDay = distantFuture）：置顶的不属于哪一天。</summary>
    public const long ToppedDay = long.MaxValue;

    /// <summary>
    /// 置顶的挪到最前（PLAN-v39，mac toppedFirst）：先置顶的在上，同一刻置顶的照复制时间新→旧；别的条目照原来的顺序（稳定）。
    /// 没有置顶的原样返回（同一个列表）。
    /// </summary>
    public static IReadOnlyList<T> ToppedFirst<T>(IReadOnlyList<T> items, Func<T, long?> toppedAt, Func<T, long> copiedAt)
    {
        var topped = items.Where(item => toppedAt(item) is not null).ToList();
        if (topped.Count == 0)
        {
            return items;
        }

        // OrderBy 是稳定的：同一刻置顶、同一刻复制的照原来的先后
        var ordered = topped.OrderBy(item => toppedAt(item)!.Value).ThenByDescending(copiedAt).ToList();
        ordered.AddRange(items.Where(item => toppedAt(item) is null));
        return ordered;
    }

    /// <summary>开头连着几条是置顶的（ToppedFirst 排过以后，「置顶 · N」那一组有几条）。</summary>
    public static int ToppedCount<T>(IReadOnlyList<T> items, Func<T, long?> toppedAt)
    {
        var count = 0;
        while (count < items.Count && toppedAt(items[count]) is not null)
        {
            count++;
        }

        return count;
    }

    /// <summary>a 应该排在 b 前面（更新的在前；同一时刻 rowid 大的在前）。</summary>
    public static bool Before(long timeA, long idA, long timeB, long idB)
        => timeA != timeB ? timeA > timeB : idA > idB;

    /// <summary>把（time, id）插进按上面顺序排好的列表时该放的下标。</summary>
    public static int InsertIndex<T>(IReadOnlyList<T> items, Func<T, long> time, Func<T, long> id, long newTime, long newId)
    {
        int low = 0, high = items.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (Before(time(items[mid]), id(items[mid]), newTime, newId))
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }
}
