namespace KittyTools.Core;

/// <summary>
/// 设置里行很多的表分几批建（mac LauncherCommandsPage.limit：「命令和别名」有几十行输入框、录制框和开关）：第一屏先建 first 行，
/// 剩下的均分、每批最多 size 行，别为最后一行单独排一次版。
/// </summary>
public static class SettingsBatches
{
    /// <summary>每批几行，加起来正好是 total；total 是 0 时没有批。</summary>
    public static IReadOnlyList<int> Rows(int total, int first, int size)
    {
        if (total <= first)
        {
            return total > 0 ? new[] { total } : Array.Empty<int>();
        }

        var rest = total - first;
        var batches = (rest + size - 1) / size;
        return Enumerable.Range(0, batches).Select(index => rest / batches + (index < rest % batches ? 1 : 0)).Prepend(first).ToArray();
    }
}
