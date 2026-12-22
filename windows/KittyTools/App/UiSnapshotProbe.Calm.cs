// --ui-snapshots 里主界面、第一次打开、插件页、托盘图标那几张（PLAN-v54）：主界面的几种排法、引导按过之后的两屏、每个插件的介绍页，
// 托盘图标各档和状态屏菜单里的表情各排成一张。文件名都以 calm- 开头（KITTY_SNAPSHOT_ONLY=calm-）。主界面平常的样子、引导刚打开那一眼、
// 设置 › 通用 › 托盘 在 home-*、settings-v44-onboarding、settings-v28-* 里已经有，这里不重拍；英文的设 KITTY_LANGUAGE=en 整个再跑一遍。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task SaveCalmAsync(string directory)
    {
        if (Wanted("calm-tray"))
        {
            try
            {
                await SaveCalmTrayAsync(directory);
            }
            catch (Exception ex)
            {
                Log.Warn($"ui-snapshots calm-tray failed {ex.GetType().Name}");
            }
        }

        // 下面几张要在内存里改排法、功能开关（拍完换回去、中间不存），引导会记做到哪一屏：只在测试档拍
        if (!Paths.IsTestProfile)
        {
            return;
        }

        foreach (var dark in new[] { false, true })
        {
            try
            {
                SettingsService.Current.Theme = dark ? "dark" : "light";
                SettingsService.Save();
                if (Wanted("calm-home"))
                {
                    await SaveCalmHomeAsync(dark ? "dark" : "light", directory);
                }

                if (Wanted("calm-onboarding") || Wanted("calm-plugin"))
                {
                    await SaveCalmSettingsAsync(dark, directory);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"ui-snapshots calm dark={dark} failed {ex.GetType().Name}");
            }
        }
    }

    /// <summary>主界面：选中一个小字、不分组、常用只剩两个（平均铺开）、全藏光了、关着两个功能（最下面多一行）。</summary>
    private static async Task SaveCalmHomeAsync(string look, string directory)
    {
        var settings = SettingsService.Current;
        var saved = (settings.HomeFavorites, settings.HomeHidden, settings.HomeGrouped, settings.Features);
        void Restore() => (settings.HomeFavorites, settings.HomeHidden, settings.HomeGrouped, settings.Features) = saved;

        async Task Shoot(string name, Action? then = null)
        {
            HomePanel.ShowAtCursor();
            await Task.Delay(900);
            then?.Invoke();
            await Task.Delay(400);
            await WindowShot.SaveAsync(HomePanel.HandleForProbe, Path.Combine(directory, $"calm-home-{name}-{look}.png"));
            HomePanel.Hide(restoreForeground: false);
            await Task.Delay(300);
            Restore();
        }

        try
        {
            await Shoot("selected", () =>
            {
                HomePanel.ProbeMove(HomeMove.Down);
                HomePanel.ProbeMove(HomeMove.Down);
                HomePanel.ProbeMove(HomeMove.Right);
            });
            settings.HomeGrouped = false;
            await Shoot("flat");
            settings.HomeFavorites = HotKeyActions.Clipboard + "\n" + HotKeyActions.Screenshot;
            await Shoot("two");
            settings.HomeFavorites = string.Empty;
            settings.HomeHidden = HomeLayout.HiddenText(HomeTiles.Catalog().Select(tile => tile.Id));
            await Shoot("empty");
            settings.Features = new Dictionary<string, bool>(settings.Features ?? new Dictionary<string, bool>())
            {
                [KittyTools.Features.Key(Feature.Translate)] = false,
                [KittyTools.Features.Key(Feature.Recording)] = false,
            };
            await Shoot("off");
        }
        finally
        {
            Restore();
        }
    }

    /// <summary>
    /// 引导第一屏按过之后（开心的猫、✓、换了的那一句）、第二屏（第一屏按过的那一行已经打着 ✓，再按一个）；每个插件没添加时的介绍页，顶上那张图也在里面。
    /// </summary>
    private static async Task SaveCalmSettingsAsync(bool dark, string directory)
    {
        var settings = SettingsService.Current;
        var saved = (settings.Features, settings.SettingsLastPage);
        var window = new SettingsWindow();
        try
        {
            if (Wanted("calm-onboarding"))
            {
                window.ShowPage(welcome: true);
                await Task.Delay(1500);
                window.TickOnboardingForProbe(HotKeyActions.Clipboard);
                await Task.Delay(700);
                await ShootSettingsWindowAsync(window, "calm-onboarding-pressed", dark, directory);
                window.AdvanceOnboardingForProbe();
                await Task.Delay(900);
                window.TickOnboardingForProbe(HotKeyActions.Launcher);
                await ShootSettingsWindowAsync(window, "calm-onboarding-more", dark, directory);
                window.CloseOnboardingForSmoke();
                await Task.Delay(400);
            }

            if (Wanted("calm-plugin"))
            {
                // 换页会存「上次停的页」：先设成要去的那页，中间就不存设置（存了外壳会照这份开关起停后台）
                settings.SettingsLastPage = "plugins";
                settings.Features = new Dictionary<string, bool>(settings.Features ?? new Dictionary<string, bool>());
                foreach (var plugin in KittyTools.Features.Plugins)
                {
                    settings.Features[KittyTools.Features.Key(plugin)] = false;
                }

                window.ShowPage(welcome: false, "plugins");
                foreach (var plugin in KittyTools.Features.Plugins)
                {
                    var key = KittyTools.Features.Key(plugin);
                    window.FocusPlugin(key);
                    await ShootSettingsWindowAsync(window, "calm-plugin-" + key, dark, directory);
                }
            }
        }
        finally
        {
            (settings.Features, settings.SettingsLastPage) = saved;
            window.AppWindow.Hide();
        }
    }

    /// <summary>
    /// 托盘图标（calm-tray-icons.png）：浅任务栏上的黑剪影、深任务栏上的白剪影、彩色的浅 / 深各一段，段里一行一个大小（16 / 20 / 24 / 32），
    /// 一列一种角标（没有、有新版本、录制、状态屏、粘贴队列剩 3 / 12、暂停 + 有新版本）。状态屏菜单里的表情（calm-tray-emoji.png）：浅、深两段，
    /// 一样四个大小；自带的、深色下垫浅底的、系统表情、表情包里的都有。
    /// </summary>
    private static async Task SaveCalmTrayAsync(string directory)
    {
        var sizes = new[] { 16, 20, 24, 32 };
        var accent = Theme.AccentColor;
        var badges = new (TrayBadge Badge, int Count, Windows.UI.Color? Update)[]
        {
            (TrayBadge.None, 0, null), (TrayBadge.None, 0, accent), (TrayBadge.Recording, 0, null), (TrayBadge.StatusScreen, 0, null),
            (TrayBadge.Queue, 3, null), (TrayBadge.Queue, 12, null), (TrayBadge.Paused, 0, accent),
        };
        var looks = new (byte Back, bool Color, Windows.UI.Color Ink)[]
        {
            (243, false, Theme.Argb(255, 26, 26, 26)), (28, false, Theme.Argb(255, 255, 255, 255)), (243, true, default), (28, true, default),
        };
        await SaveSheetAsync(
            Path.Combine(directory, "calm-tray-icons.png"),
            looks.SelectMany(look => sizes.Select(size => (look.Back, size,
                badges.Select(badge => Tray.PixelsForProbe(size, look.Color, look.Ink, badge.Badge, badge.Count, badge.Update)).ToList()))).ToList(),
            premultiplied: false);

        var symbols = new[] { "raised-hand", "glowing-star", "alarm-clock", "busts", "black-cat", "\u2615", "\U0001F469\u200D\U0001F4BB", "pack:orange-heart" };
        await SaveSheetAsync(
            Path.Combine(directory, "calm-tray-emoji.png"),
            new[] { false, true }.SelectMany(dark => sizes.Select(size => (dark ? (byte)44 : (byte)249, size,
                symbols.Select(symbol => StatusEmoji.MenuPixels(symbol, size, dark)).ToList()))).ToList(),
            premultiplied: true);
    }

    /// <summary>一行一行的方形小图（BGRA）铺在各自的灰底上、放大 4 倍（不插值）排成一张 PNG：每格 40 像素、图摆在正中，画不出的那一格空着。</summary>
    private static async Task SaveSheetAsync(string path, List<(byte Back, int Side, List<byte[]?> Icons)> rows, bool premultiplied)
    {
        const int cell = 40;
        const int zoom = 4;
        var width = rows.Max(row => row.Icons.Count) * cell * zoom;
        var height = rows.Count * cell * zoom;
        var sheet = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            var (back, side, icons) = rows[y / zoom / cell];
            var inset = (cell - side) / 2;
            var top = (y / zoom % cell) - inset;
            for (var x = 0; x < width; x++)
            {
                var at = ((y * width) + x) * 4;
                sheet[at] = sheet[at + 1] = sheet[at + 2] = back;
                sheet[at + 3] = 255;
                var column = x / zoom / cell;
                var left = (x / zoom % cell) - inset;
                if (top < 0 || top >= side || left < 0 || left >= side || column >= icons.Count || icons[column] is not { } icon)
                {
                    continue;
                }

                var from = ((top * side) + left) * 4;
                var alpha = icon[from + 3];
                for (var channel = 0; channel < 3; channel++)
                {
                    var color = premultiplied ? icon[from + channel] : icon[from + channel] * alpha / 255;
                    sheet[at + channel] = (byte)(color + (back * (255 - alpha) / 255));
                }
            }
        }

        if (await ImageCodec.BgraToPngAsync(width, height, sheet) is { } png)
        {
            File.WriteAllBytes(path, png);
        }
    }
}
