// --ui-snapshots 里日志窗口那两张（PLAN-v58）：全部、只看问题（橙字、红字各一行）；每次浅深都新建一扇。
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task SafeRenderLogAsync(bool dark, string directory)
    {
        if (!Wanted("log"))
        {
            return;
        }

        try
        {
            Log.Warn("ui-snapshots.sample 不对劲的一行（自检写的）");
            Log.Error("ui-snapshots.sample 没做成的一行（自检写的）");
            foreach (var problems in new[] { false, true })
            {
                var window = LogWindow.OpenForProbe(problems);
                await RenderWindowAsync(window, problems ? "log-problems" : "log", dark, directory);
                window.Close();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"ui-snapshots log dark={dark} failed {ex.GetType().Name} {ex.Message}");
        }
    }
}
