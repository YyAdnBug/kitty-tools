// 截图自检里剪贴板这一块后来加的画面（PLAN-v48）：搜索线右边的范围标签；clip-tabs-group 停在一个空收藏夹上，顺带看它的空状态。
// 状态在 ClipboardPanel.ApplyProbeState 里，
// 收藏夹用前面 clip-groups 那一步建的两个（工作、灵感），所以排在它后面跑。
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task RenderClipV48Async(Grid root, bool dark, string directory)
    {
        foreach (var state in new[] { "clip-tabs", "clip-tabs-group" })
        {
            await SafeRenderAsync(root, () => new ClipboardPanel(), state, dark, directory);
        }
    }
}
