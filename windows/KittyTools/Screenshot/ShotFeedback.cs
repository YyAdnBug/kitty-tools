// 截完之后（PLAN-v9 S6、S7，照 mac 设置 › 截图）：快门声（默认开；拷贝、存储、钉图时响，截图翻译、识字不出声）和
// 「截完图放哪」（角落缩略图 / 都不要；都不要时照样进截图历史）。
// 声音用 C:\Windows\Media 里系统自带的「Windows Navigation Start.wav」（一声轻的咔嗒，不随包带素材，PLAN-v9 S6）；
// 系统静音时 PlaySound 自己不出声；全屏游戏、演示模式这些（SHQueryUserNotificationState 不是「接受通知」）不响。
// 「都不要」时照样飞到右下角、弹完角标停 0.9 秒自己滑走（ScreenshotCard 的 brief，同 mac；原来是闪一下白）。
// 「挂到晾衣绳上」（PLAN-v35 D4）时挂到屏幕顶上那一排（Clothesline）；挂不上（截图历史关着）当「都不要」（同 mac shotLanding）。
// ponytail: 「勿扰」开着时系统没有公开接口查，响不响照 SHQueryUserNotificationState。
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class ShotFeedback
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndFileName = 0x00020000;

    /// <summary>QUNS_ACCEPTS_NOTIFICATIONS：没有全屏、演示、安静时段。</summary>
    private const int AcceptsNotifications = 5;

    /// <summary>刚截完拷好的：快门声 + 卡片；没有卡片在角标上说结果时出提示（mac：卡片飞过去就不再说一遍，见 Delivered）。</summary>
    public static void Copied(byte[] png, PixelBounds origin, string detail)
    {
        if (!Delivered(png, origin))
        {
            ScreenshotOutput.ShowCopied(png, detail);
        }
    }

    /// <summary>刚截完存好的，同 Copied。</summary>
    public static void Saved(byte[] png, PixelBounds origin, string path)
    {
        if (!Delivered(png, origin, path))
        {
            ScreenshotOutput.ShowSaved(png, path);
        }
    }

    /// <summary>
    /// 快门声 + 角落缩略图 / 挂到晾衣绳上（「都不要」的停 0.9 秒滑走）。交回结果在不在卡片的角标上：绳子这会儿露不出来
    /// （别的程序全屏占着）、系统关了动画效果时不在，由调用方出提示。
    /// </summary>
    private static bool Delivered(byte[] png, PixelBounds origin, string? savedPath = null)
    {
        PlayShutter();
        var placement = SettingsService.Current.ShotPlacement;
        if (placement == "clothesline" && Clothesline.Peg(png, origin, savedPath))
        {
            return !Motion.Reduced && !Clothesline.CoveredAt(origin);
        }

        var brief = placement is "none" or "clothesline";
        if (brief && Motion.Reduced)
        {
            // 「都不要」又关了动画效果：不出卡片，只有提示（mac）
            return false;
        }

        ScreenshotCard.Show(png, origin, savedPath, brief);
        return !Motion.Reduced;
    }

    /// <summary>快门声：设置里关着、正在全屏 / 演示时不响；设置页的「试听」传 force。</summary>
    public static void PlayShutter(bool force = false)
    {
        if (!force && !SettingsService.Current.ScreenshotShutterSound)
        {
            return;
        }

        // 问系统在不在全屏、打开声音设备都可能卡上一会儿（声卡睡着、远程桌面）：不在 UI 线程上做，卡片飞过去的动画不顿（PLAN-v63，mac 快门声同样挪到后台）
        _ = Task.Run(() =>
        {
            try
            {
                var path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Windows Navigation Start.wav");
                if ((force || !Busy()) && File.Exists(path))
                {
                    PlaySound(path, IntPtr.Zero, SndAsync | SndNoDefault | SndFileName);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"shot.shutter-failed {ex.GetType().Name}");
            }
        });
    }

    private static bool Busy() => SHQueryUserNotificationState(out var state) == 0 && state != AcceptsNotifications;

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string sound, IntPtr module, uint flags);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
