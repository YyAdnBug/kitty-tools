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

    /// <summary>刚截完：快门声 + 卡片，同时拷贝（copy 交回提示里该写的那一段，没成是 null，原样给回）。</summary>
    public static async Task<string?> Copied(byte[] png, PixelBounds origin, Func<Task<string?>> copy)
    {
        var (detail, told) = await DeliverAsync(png, origin, copy, _ => string.Empty);
        if (detail is not null && !told)
        {
            ScreenshotOutput.ShowCopied(png, detail);
        }

        return detail;
    }

    /// <summary>同 Copied，存成文件的（save 交回存到的路径，没成是 null）。</summary>
    public static async Task<string?> Saved(byte[] png, PixelBounds origin, Func<Task<string?>> save)
    {
        var (path, told) = await DeliverAsync(png, origin, save, saved => saved);
        if (path is not null && !told)
        {
            ScreenshotOutput.ShowSaved(png, path);
        }

        return path;
    }

    /// <summary>
    /// 遮罩一收就响快门、起飞，边飞边拷 / 存（PLAN-v63，mac captured 先飞、成了再 land）：角标等 store 有了结果才弹，没成的卡片不留。
    /// 不飞的（系统关了动画效果、录屏开着）成了才出卡片。Told：结果在卡片的角标上说了，不用再出提示（见 Delivered）。
    /// </summary>
    /// <param name="badge">store 交回的东西 → 角标：拷贝是 ""（✓），存储是路径。</param>
    private static async Task<(string? Stored, bool Told)> DeliverAsync(
        byte[] png, PixelBounds origin, Func<Task<string?>> store, Func<string, string> badge)
    {
        PlayShutter();
        var result = new TaskCompletionSource<string?>();
        var flies = !Motion.Reduced && !RecordingHost.IsRecording;
        var told = flies && Delivered(png, origin, result.Task);
        string? stored = null;
        try
        {
            stored = await store();
        }
        finally
        {
            result.SetResult(stored is null ? null : badge(stored));
        }

        return (stored, told || (stored is not null && !flies && Delivered(png, origin, result.Task)));
    }

    /// <summary>
    /// 角落缩略图 / 挂到晾衣绳上（「都不要」的停 0.9 秒滑走）。交回结果在不在卡片的角标上：绳子这会儿露不出来（别的程序全屏占着）、
    /// 系统关了动画效果时不在，由调用方出提示。
    /// </summary>
    private static bool Delivered(byte[] png, PixelBounds origin, Task<string?> storing)
    {
        var placement = SettingsService.Current.ShotPlacement;
        if (placement == "clothesline" && Clothesline.Peg(png, origin, storing))
        {
            return !Motion.Reduced && !Clothesline.CoveredAt(origin);
        }

        var brief = placement is "none" or "clothesline";
        if (brief && Motion.Reduced)
        {
            // 「都不要」又关了动画效果：不出卡片，只有提示（mac）
            return false;
        }

        ScreenshotCard.Show(png, origin, brief: brief, storing: storing);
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
