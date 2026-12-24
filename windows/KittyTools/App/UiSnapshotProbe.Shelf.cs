// --ui-snapshots：顶部胶囊的文件暂存（PLAN-v57 R321）：挂着个数的胶囊、那一排（带一个没接上的）、松手的那一格（亮着）、空着。
// 架子只在内存里摆（ShelfStore.ShowForProbe），不写设置、不碰盘；调用方已经把提示切到屏幕顶部、活动都收干净了。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task SaveShelfAsync(string directory)
    {
        var shelf = SettingsService.Current.IslandShelf;
        SettingsService.Current.IslandShelf = true;
        // Windows 自带的几个：每台机器上都有，图标不一样。最后一个当成在没接上的盘上
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        ShelfStore.ShowForProbe(new[]
        {
            (Path.Combine(windows, "notepad.exe"), ShelfPresence.Here),
            (Path.Combine(windows, "Web"), ShelfPresence.Here),
            (Path.Combine(windows, "win.ini"), ShelfPresence.Here),
            (@"X:\Quarterly report final v3.pptx", ShelfPresence.Away),
        });
        NoticeHost.SyncShelfForProbe();
        await Task.Delay(900);
        await SaveCapsuleAsync("shelf-wings.png");
        NoticeHost.ReceiveShelfForProbe(targeted: true);
        await Task.Delay(900);
        await SaveCapsuleAsync("shelf-slot.png");
        NoticeHost.ReceiveShelfForProbe(targeted: null);
        await Task.Delay(600);
        NoticeHost.ExpandActivityForProbe("shelf");
        await Task.Delay(1200);
        await SaveCapsuleAsync("shelf-row.png");
        ShelfStore.ShowForProbe(Array.Empty<(string, ShelfPresence)>());
        NoticeHost.SyncShelfForProbe();
        await Task.Delay(700);
        await SaveCapsuleAsync("shelf-empty.png");
        NoticeHost.HideNow();
        SettingsService.Current.IslandShelf = shelf;
        ShelfStore.ShowForProbe(null);
        NoticeHost.SyncShelfForProbe();
        await Task.Delay(300);

        Task SaveCapsuleAsync(string name) => WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, name));
    }
}
