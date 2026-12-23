// 截图自检里启动器和翻译这一块后来加的设置画面（PLAN-v49）：「搜索范围」空着 / 有文件夹（一个接着、一个没接上）、阿里云翻译的详情。
// 只出这几张：KITTY_SNAPSHOT_ONLY=settings-launcher-files,settings-translate-add。
// 浮窗那几张（translate-source-1 / -2 / -4 / -9 原文框几行高，translate-history-none / -nofavorites 猫趴在底边）在主文件那一排状态里，
// 摆法在 TranslateWindow.ShowProbe；启动器的应用行看 launcher-actions，译文卡片上的「在浮窗里看」看 shot-translate-card。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task ShootSettingsV49Async(SettingsWindow settings, bool dark, string directory)
    {
        if (!Paths.IsTestProfile)
        {
            return;
        }

        if (Wanted("settings-launcher-files"))
        {
            var folders = SettingsService.Current.LauncherFileFolders;
            // 系统自带的文件夹（截图里没有个人的东西）和一块没接上的盘
            foreach (var (name, list) in new (string, List<string>?)[]
                     {
                         ("settings-launcher-files-scope-empty", null),
                         ("settings-launcher-files-scope", new List<string> { @"C:\Windows\Web", @"Q:\Photos" }),
                     })
            {
                SettingsService.Current.LauncherFileFolders = list;
                settings.OpenSubpageForProbe("launcher", "fileScope");
                await Task.Delay(400);
                await ShootSettingsWindowAsync(settings, name, dark, directory);
            }

            SettingsService.Current.LauncherFileFolders = folders;
            settings.OpenSubpageForProbe("launcher", null);
        }

        if (Wanted("settings-translate-add") && TranslateServiceStore.Instance is { } store)
        {
            // 加一个空的阿里云拍它的详情（两个字段、「开通和密钥」一行、脚注），拍完拿掉
            var aliyun = store.AddBuiltin(TranslateKinds.Aliyun);
            settings.ShowPage(welcome: false, "translate", aliyun.Id);
            await Task.Delay(400);
            await ShootSettingsWindowAsync(settings, "settings-translate-add-aliyun", dark, directory);
            settings.ShowPage(welcome: false, "translate");
            store.Remove(aliyun.Id);
        }
    }
}
