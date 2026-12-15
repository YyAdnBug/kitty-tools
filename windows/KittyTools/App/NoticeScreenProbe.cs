// 轻提示在屏上的逐帧自检（2026-12-08 用户：通知的动画生硬、不丝滑）：`--notice-screen-test=<目录>`，只在测试档。
// 屏幕底部中间先铺一块自己的绿色底板，轻提示依次：出现 → 悬停展开 → 合回 → 换内容 → 收起；抓屏只读底板那一块（ScreenStrip），
// 每段从事件前一帧起逐帧拼成一张图（<段>.png），report.md 里逐帧记卡片的外框（和底板颜色差得多的像素的范围）和平均亮度。
// 窗口自己的抓图看不到 DWM 给窗口的出场 / 收起、窗口改大小和内容错开的那几帧，这里看得到。跑完就退。
// KITTY_APP_THEME=dark|light 换深浅，KITTY_REDUCED_MOTION=1 看减弱动态效果；KITTY_NOTICE_TOP=1 按灵动岛样式（只改内存里的设置）录屏幕顶上，
// 底部、顶部都先走一遍出错晃一下、带缩略图的结果提示、挂着的提醒（催一下、撤下）；
// 后面再加活动胶囊几段：挂上录屏计时的胶囊 → 停上去鼓开 → 离开缩回 → 点开成卡片 → 合回胶囊 → 来一条提示顶替 → 提示收起回到胶囊 → 活动结束胶囊收起。
// 底板被别的置顶窗口盖住时抓到的就是别的程序：那几张只在本机看，不推。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace KittyTools;

internal static class NoticeScreenProbe
{
    public const string ArgumentPrefix = "--notice-screen-test";

    /// <summary>底板的颜色（BGR 分开比，亚克力盖上去之后差得多）。</summary>
    private static readonly (byte R, byte G, byte B) Ground = (40, 150, 90);

    /// <summary>每段从事件前多久、到事件后多久的帧拼进图里（ms）。</summary>
    private const double SheetFromMs = -20;

    private const double SheetToMs = 520;

    public static bool IsRequested(string[] args)
        => Paths.IsTestProfile && args.Any(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));

    public static string? DirectoryFrom(string[] args)
    {
        var argument = args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (argument is null)
        {
            return null;
        }

        var path = argument.Contains('=') ? argument[(argument.IndexOf('=') + 1)..] : string.Empty;
        return Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-notice-screen") : path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 轻提示在屏上的逐帧\n\n外框 = 和底板颜色差 > 24 的像素的范围（底板那块里的物理像素，左,上,右,下）；亮 = 外框里的平均亮度。\n\n");
        var exitCode = 1;
        Window? backdrop = null;
        try
        {
            // 活动胶囊一直设着「谁截图录屏都不进」：自检要录得到它（同录制条的截图自检）
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
            var top = Environment.GetEnvironmentVariable("KITTY_NOTICE_TOP") == "1";
            // 新装默认是顶部胶囊（0.6.0 起）：底部样式要明说，不然这一段录的是空底板（2026-12-12 屏上核验踩到）
            SettingsService.Current.NoticePosition = top ? "top" : "bottom";
            if (top)
            {
                SettingsService.Current.CapsuleRecording = true;
            }

            var display = Displays.AtCursor();
            var work = display.Work;
            var width = (int)(560 * display.Scale);
            var height = (int)(190 * display.Scale);
            var area = new RectInt32(work.Left + (work.Width - width) / 2, top ? work.Top : work.Bottom - height, width, height);
            backdrop = ScreenStrip.ShowBackdrop(area, ColorHelper.FromArgb(255, Ground.R, Ground.G, Ground.B));
            await Task.Delay(900);

            using var strip = ScreenStrip.Start(area);
            var events = new List<(string Name, double At)>();
            var states = new List<string>();
            async Task Step(string name, Action action, int holdMs)
            {
                events.Add((name, strip.Now));
                action();
                await Task.Delay(holdMs / 2);
                states.Add($"- {name} 中途：{NoticeHost.StateForProbe}");
                await Task.Delay(holdMs - holdMs / 2);
            }

            var file = Path.Combine(Path.GetTempPath(), "录音 2026-12-08 09.04.45.m4a");
            await Task.Delay(300);
            await Step("1-出现", () => NoticeHost.Show("录音已保存", "录音 2026-12-08 09.04.45.m4a", NoticeTone.Normal,
                NoticeActions.Reveal(file), NoticeActions.Open(file)), 1200);
            await Step("2-悬停展开", NoticeHost.ExpandForProbe, 1000);
            await Step("3-合回", NoticeHost.CollapseForProbe, 800);
            await Step("4-换内容", () => NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Normal), 900);
            await Step("5-收起", NoticeHost.HideForProbe, 700);
            // 2026-12-12 屏上核验加的：出错晃一下、带缩略图的结果提示、挂着的提醒（催一下、撤下）
            await Step("5a-出错晃一下", () => NoticeHost.Show("没能保存", "磁盘空间不够", NoticeTone.Error), 1200);
            await Step("5b-收起", NoticeHost.HideForProbe, 700);
            var thumb = await OverlayScreenProbe.ImageAsync(await ThumbPngAsync());
            await Step("5c-带图的结果提示", () => NoticeHost.ShowWithImage("已拷贝到剪贴板", "1280 × 800", NoticeTone.Normal, thumb,
                new NoticeAction("钉图", () => { })), 1300);
            await Step("5d-收起", NoticeHost.HideForProbe, 700);
            await Step("5e-挂着的提醒", () => NoticeHost.Pin("喝水", "10:30 的提醒", () => NoticeHost.Unpin(),
                new NoticeAction("完成", () => { }), new NoticeAction("稍后", () => { })), 1400);
            await Step("5f-催一下", NoticeHost.Nudge, 1100);
            await Step("5g-撤下", NoticeHost.Unpin, 900);
            if (top)
            {
                await Step("6-胶囊出现", () => NoticeHost.SetActivity(new CapsuleActivity("probe-record", CapsuleActivityKind.Record, "录屏中", Glyphs.Record)
                {
                    Tint = Theme.Argb(255, 255, 69, 58),
                    Reading = CapsuleReading.Since(DateTime.UtcNow.AddSeconds(-42)),
                    Actions = new[] { new NoticeAction("停止", () => { }), new NoticeAction("暂停", () => { }) },
                }), 1200);
                await Step("6a-胶囊鼓开", () => NoticeHost.PeekForProbe(true), 900);
                await Step("6b-胶囊缩回", () => NoticeHost.PeekForProbe(false), 900);
                await Step("6c-展开卡片", () => NoticeHost.ExpandActivityForProbe("probe-record"), 1100);
                await Step("6d-卡片合回胶囊", NoticeHost.HideForProbe, 1100);
                await Step("7-提示顶替胶囊", () => NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Normal), 1000);
                await Step("8-回到胶囊", NoticeHost.HideForProbe, 1000);
                await Step("9-胶囊收起", () => NoticeHost.EndActivity("probe-record"), 800);
            }

            var frames = await strip.StopAsync();
            report.Append("状态：\n\n" + string.Join("\n", states) + "\n\n");

            foreach (var (name, at) in events)
            {
                var part = frames.Where(frame => frame.Ms >= at + SheetFromMs && frame.Ms <= at + SheetToMs).ToList();
                await ScreenStrip.SaveSheetAsync(Path.Combine(directory, name + ".png"), part, strip.Width, strip.Height, 6);
                report.Append($"## {name}\n\n{part.Count} 帧（{name}.png，从左到右、从上到下）\n\n| ms | 外框 | 亮 |\n|---|---|---|\n");
                foreach (var frame in part)
                {
                    var (box, light) = Measure(frame.Pixels, strip.Width, strip.Height);
                    report.Append($"| {frame.Ms - at:0} | {box} | {light:0} |\n");
                }

                report.Append('\n');
            }

            exitCode = 0;
        }
        catch (Exception ex)
        {
            Log.Error("notice-screen.failed", ex);
            report.Append($"\n失败：{ex.GetType().Name} {ex.Message}\n");
        }
        finally
        {
            File.WriteAllText(Path.Combine(directory, "report.md"), report.ToString());
            backdrop?.Close();
            Environment.Exit(exitCode);
        }
    }

    /// <summary>结果提示上那张缩略图：蓝色渐变。</summary>
    private static async Task<byte[]> ThumbPngAsync()
    {
        const int width = 160, height = 100;
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                (pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]) = ((byte)(160 + x / 2), (byte)(80 + y), (byte)40, (byte)255);
            }
        }

        return await ImageCodec.BgraToPngAsync(width, height, pixels) ?? throw new InvalidOperationException("png");
    }

    /// <summary>和底板颜色差得多的像素的范围，和那一块的平均亮度；整块都是底板时是「—」。</summary>
    private static (string Box, double Light) Measure(byte[] bgra, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1;
        double sum = 0;
        var count = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                var (b, g, r) = (bgra[index], bgra[index + 1], bgra[index + 2]);
                if (Math.Abs(r - Ground.R) + Math.Abs(g - Ground.G) + Math.Abs(b - Ground.B) <= 24)
                {
                    continue;
                }

                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                sum += 0.299 * r + 0.587 * g + 0.114 * b;
                count++;
            }
        }

        return right < 0 ? ("—", 0) : ($"{left},{top},{right},{bottom}", sum / count);
    }
}
