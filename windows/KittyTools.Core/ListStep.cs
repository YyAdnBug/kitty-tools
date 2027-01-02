// 列表里按 ↑↓ 挪一格（PLAN-v76 panels R511，mac Style.listStep）：单按到头绕到另一头；按住连发到头就停——
// 不然按住 ↓ 想到底，一松手已经绕回中间不知道哪儿了。剪贴板、启动器、翻译历史三张列表共用；菜单那几个一直绕（mac 同）。
namespace KittyTools.Core;

public static class ListStep
{
    /// <summary>从 current 挪 by 格落在哪一行；count 是行数（大于 0），repeats：这一下是按住连发。</summary>
    public static int Next(int current, int by, int count, bool repeats)
    {
        var next = current + by;
        return repeats ? Math.Clamp(next, 0, count - 1) : ((next % count) + count) % count;
    }
}
