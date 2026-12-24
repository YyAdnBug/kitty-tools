// 截图自检（UiSnapshotProbe）里「input」那一块的画面（PLAN-v56）：快捷键页「鼠标按键」、平滑滚动整页、保持唤醒「自动停」、睡眠关蓝牙。
// 设置只在内存里改、拍完还原，中间不能存：存了外壳会真的装上鼠标钩子（同 settings-v44 那一段）；换页会存「上次停的页」，所以先把它
// 设成要去的那页。最后记一行钩子在不在。
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task ShootInputPagesAsync(SettingsWindow settings, bool dark, string directory)
    {
        if (!Paths.IsTestProfile || !Wanted("settings-v56"))
        {
            return;
        }

        var current = SettingsService.Current;
        var (features, lastPage, bindings) = (current.Features, current.SettingsLastPage, current.MouseButtonBindings);
        try
        {
            current.Features = new Dictionary<string, bool>(features ?? new Dictionary<string, bool>())
            {
                [Features.Key(Feature.SmoothScroll)] = true,
                [Features.Key(Feature.KeepAwake)] = true,
                [Features.Key(Feature.BluetoothSnooze)] = true,
            };
            // 五行：中键 = 剪贴板历史（下面有提醒那句）、侧键 4 = 发 Alt+←、侧键 5 = 任务视图、Ctrl+侧键 4 = 还没录的快捷键、Alt+侧键 5 = 启动器命令
            current.MouseButtonBindings = "3=action:clipboard\n4=keys:37.2\n5=system:missionControl\n4.1=keys:\n5.2=command:system:lock";
            current.SettingsLastPage = "hotkeys";
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
            settings.ShowPage(welcome: false, "hotkeys");
            settings.ShowHotKeyKindForProbe(Core.HotKeyKind.General);
            await Task.Delay(400);
            settings.ScrollToSectionForProbe(T("鼠标按键"));
            await Task.Delay(300);
            await ShootSettingsWindowAsync(settings, "settings-v56-mouse", dark, directory);

            foreach (var page in new[] { "smoothScroll", "keepAwake", "bluetoothSnooze" })
            {
                current.SettingsLastPage = page;
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1700));
                settings.ShowPage(welcome: false, page);
                settings.RebuildForProbe();
                await RenderWindowAsync(settings, "settings-v56-" + page, dark, directory);
            }

            Log.Info($"ui-snapshots v56 mouse-hook={MouseHook.IsRunning}");
        }
        finally
        {
            (current.Features, current.SettingsLastPage, current.MouseButtonBindings) = (features, lastPage, bindings);
        }
    }
}
