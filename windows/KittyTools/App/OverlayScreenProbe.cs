// 浮层在屏上的逐帧自检（2026-12-12，0.6.0 真机反馈：顶部胶囊外面一块黑方块，核验时的截图自检抓的都是窗口自己，看不出透明处在屏幕上是黑的）：
// `--overlay-screen-test=<目录>`，只在测试档，要等 ShellRuntime 起来（便签、截图会话、状态屏都要它）。
// 每一段先在那个浮层要出现的地方铺一块自己的绿色底板（ScreenStrip.ShowBackdrop，置顶；本进程早就建好的置顶窗口——药丸、预热过的浮窗——
// 按原来的先后再提到它上面，之后新建的本来就在上面），只抓底板那一块屏幕，逐帧拼图（<段>-<事件>.png，缩小了的），
// report.md 里逐帧记：外框（和底板差得多的像素的范围）、外框四个角是不是底板（○ 是、● 不是：圆角外面一个方框时四角都是 ●）、
// 黑（三色都 < 24）白（三色都 > 232）各占整块的多少、外框里的平均亮度；一样的几帧并成一行。不发按键、不动鼠标，状态都用 *ForProbe 钩子摆。
// 段（KITTY_OVERLAY_ONLY=audio,record,... 只跑这几段）：audio 录音条（待录 → 录着 → 关）、record 录屏倒数和录制条（连选区边框）、
// card 截完的角落卡（出现 → 悬停 → 叠第二张 → 滑走）、video 录完的视频卡（KITTY_OVERLAY_VIDEO=<mp4>，没给就跳过）、pin 钉图（钉上 → 关；
// 图应正好盖在钉的位置，量图那一块的范围）、delayed 延时截图倒数（底部的进度提示）、shot 截图遮罩（冻结帧就是底板的绿：遮罩出现、两段式工具栏、
// 放大镜、关掉）、status 状态屏「不遮屏」（自检模式进：只吞带标记的注入事件，真的键盘鼠标照常放行）、deck 便签屏幕边缘那叠、float 浮动便签、
// capture 快速记一条 → 纸条飞进药丸（NoteFly 的透明舞台）、translate 翻译浮窗、home 主界面、appshortcuts App 快捷键面板、
// scroll 长截图的预览条（出现 → 第一张 → 拼上一段 → 关掉，再来一遍）。
// KITTY_APP_THEME=dark|light 换深浅；挡截图的几扇（录制条、角落卡、胶囊）靠 KITTY_HUD_CAPTURE=1 放开（这里自己设），真挡着时的样子只能用眼睛看。
// 底板被别的窗口盖住时抓到的就是别的程序：那几张只在本机看，不推。跑完就退。
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Storage.Streams;

namespace KittyTools;

internal static partial class OverlayScreenProbe
{
    public const string ArgumentPrefix = "--overlay-screen-test";

    /// <summary>底板的颜色（同 --notice-screen-test）。</summary>
    private static readonly (byte R, byte G, byte B) Ground = (40, 150, 90);

    /// <summary>每个事件最多往后拼多少毫秒的帧（到下一个事件为止）。</summary>
    private const double SheetToMs = 1100;

    private static readonly StringBuilder Report = new();
    private static string _directory = string.Empty;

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
        return Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-overlay-screen") : path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        _directory = directory;
        Report.Append("# 浮层在屏上的逐帧\n\n")
            .Append("外框 = 和底板颜色差 > 24 的像素的范围（底板那块里的物理像素，左,上,右,下）；角 = 外框四个角（左上、右上、左下、右下）是不是底板（○ 是 / ● 不是）；")
            .Append("黑 / 白 = 三色都 < 24 / 都 > 232 的像素占整块的多少；亮 = 外框里的平均亮度。一样的几帧并成一行（×n）。\n\n")
            .Append($"主题 {(Theme.EffectiveTheme == ElementTheme.Dark ? "深色" : "浅色")}，减弱动态效果 {(Motion.Reduced ? "开" : "关")}。\n\n");
        var exitCode = 1;
        try
        {
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
            // 只改内存里的设置：提示在底部、截完出角落卡
            SettingsService.Current.NoticePosition = "bottom";
            SettingsService.Current.ShotPlacement = "card";
            await Task.Delay(1500);
            var only = Environment.GetEnvironmentVariable("KITTY_OVERLAY_ONLY")?
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            // shotloop 会整屏连闪十次，只在点名时跑
            bool Wanted(string name) => only is null ? name != "shotloop" : only.Contains(name);
            var sections = new (string Name, Func<Task> Run)[]
            {
                ("audio", AudioAsync), ("record", RecordAsync), ("card", CardAsync), ("video", VideoAsync), ("pin", PinAsync),
                ("delayed", DelayedAsync), ("shot", ShotAsync), ("status", StatusAsync), ("deck", DeckAsync), ("float", FloatAsync),
                ("capture", CaptureAsync), ("translate", TranslateAsync), ("home", HomeAsync), ("appshortcuts", AppShortcutsAsync), ("scroll", ScrollAsync), ("shotloop", ShotLoopAsync),
            };
            foreach (var (name, run) in sections.Where(section => Wanted(section.Name)))
            {
                try
                {
                    await run();
                }
                catch (Exception ex)
                {
                    Log.Error($"overlay-screen.{name}-failed", ex);
                    Report.Append($"\n**{name} 中途出错**：{ex.GetType().Name} {ex.Message}\n\n");
                }

                await Task.Delay(400);
            }

            exitCode = 0;
        }
        catch (Exception ex)
        {
            Log.Error("overlay-screen.failed", ex);
            Report.Append($"\n失败：{ex.GetType().Name} {ex.Message}\n");
        }
        finally
        {
            Report.Append($"\n## 有一帧过半黑 / 白的段（{Flagged.Count}）\n\n")
                .Append(Flagged.Count == 0 ? "（没有）" : string.Join("\n", Flagged.Select(name => "- " + name))).Append('\n');
            File.WriteAllText(Path.Combine(directory, "report.md"), Report.ToString());
            NoteStore.Instance?.Flush();
            Environment.Exit(exitCode);
        }
    }

    // ---- 各段

    private static async Task AudioAsync()
    {
        var (work, scale) = Screen();
        var (width, height) = ((int)(900 * scale), (int)(220 * scale));
        await RecordAsync("audio", "录音条", new RectInt32(work.Left + (work.Width - width) / 2, work.Bottom - height, width, height), async take =>
        {
            await take.Step("1-待录出现", AudioHud.ShowPending, 1300);
            await take.Step("2-换成录着", AudioHud.MarkStarted, 1500);
            await take.Step("3-关掉", AudioHud.Hide, 900);
        });
    }

    private static async Task RecordAsync()
    {
        var (work, scale) = Screen();
        var (width, height) = ((int)(900 * scale), (int)(260 * scale));
        var area = new RectInt32(work.Left + (work.Width - width) / 2, work.Bottom - height, width, height);
        // 选区的底边落在底板上半截（同 --hud-close-test）：录制条摆在选区下方、整条在底板里，选区边框的下边也在
        var region = new PixelBounds(area.X + width / 4, area.Y - height, area.X + width * 3 / 4, area.Y + height / 4);
        await RecordAsync("record", "录屏倒数和录制条", area, async take =>
        {
            await take.Step("1-倒数出现", () =>
            {
                RecordingFrame.Show(region, counting: true);
                RecordingHud.ShowCountdown(region, 3);
            }, 1100);
            await take.Step("2-跳到2", () => RecordingHud.Countdown(2), 1000);
            await take.Step("3-跳到1", () => RecordingHud.Countdown(1), 1000);
            await take.Step("4-换成录制条", () =>
            {
                RecordingFrame.Show(region);
                RecordingHud.Show(region);
            }, 1500);
            await take.Step("5-关掉", () =>
            {
                RecordingHud.Hide();
                RecordingFrame.Hide();
            }, 900);
        });
    }

    private static async Task CardAsync()
    {
        var (work, scale) = Screen();
        var (width, height) = ((int)(560 * scale), (int)(560 * scale));
        // 横、方、竖三张（竖的那张窄：顶层窗口有最小宽，窗口会不会比图宽一截）；每张一种颜色，量图那一块和窗口可见的外框差多少
        // 再来一张很扁的（4:1，卡片 72 高）：窗口会不会被最小高撑高；它把最早那张挤走（每块屏最多三张）
        (byte R, byte G, byte B) wide = (60, 110, 220), square = (220, 120, 40), tall = (150, 80, 200), flat = (60, 180, 200);
        var png = await PatternPngAsync(1280, 800, wide);
        var second = await PatternPngAsync(800, 800, square);
        var third = await PatternPngAsync(300, 1200, tall);
        var fourth = await PatternPngAsync(1600, 400, flat);
        var area = new RectInt32(work.Right - width, work.Bottom - height, width, height);
        await RecordAsync("card", "截完的角落卡", area, async take =>
        {
            await take.Step("1-出现", () => ScreenshotCard.Show(png, new PixelBounds(200, 200, 1480, 1000)), 1500);
            await take.Step("2-悬停", ScreenshotCard.HoverForProbe, 900);
            await take.Step("3-叠第二张", () => ScreenshotCard.Show(second, new PixelBounds(300, 300, 1100, 1100)), 1500);
            await take.Step("3b-叠竖的一张", () => ScreenshotCard.Show(third, new PixelBounds(400, 100, 700, 1300)), 1500);
            await take.Step("3c-叠扁的一张", () => ScreenshotCard.Show(fourth, new PixelBounds(100, 400, 1700, 800)), 1500);
            await take.Step("4-滑走一张", ScreenshotCard.DismissForProbe, 1300);
            await take.Step("5-滑走另一张", ScreenshotCard.DismissForProbe, 1300);
            await take.Step("6-滑走最后一张", ScreenshotCard.DismissForProbe, 1300);
        }, (frames, take) =>
        {
            // 三张都停稳的那一帧（开始滑走之前）：每张图那一块的范围，原尺寸存一张 card-steady.png 对着窗口列表里的「可见」外框看
            var leaving = take.Events.First(step => step.Name.StartsWith("4-", StringComparison.Ordinal)).At;
            var steady = frames.LastOrDefault(frame => frame.Ms < leaving) ?? frames[^1];
            _ = ScreenStrip.SavePngAsync(Path.Combine(_directory, "card-steady.png"), steady.Pixels, area.Width, area.Height);
            return $"- 停稳时图那一块（card-steady.png）：横 {InkBox(steady.Pixels, area.Width, area.Height, wide)}；" +
                   $"方 {InkBox(steady.Pixels, area.Width, area.Height, square)}；竖 {InkBox(steady.Pixels, area.Width, area.Height, tall)}；" +
                   $"扁 {InkBox(steady.Pixels, area.Width, area.Height, flat)}\n";
        });
        ScreenshotCard.CloseForProbe();
    }

    private static async Task VideoAsync()
    {
        if (Environment.GetEnvironmentVariable("KITTY_OVERLAY_VIDEO") is not { Length: > 0 } video || !File.Exists(video))
        {
            Report.Append("## video 录完的视频卡\n\n没给 KITTY_OVERLAY_VIDEO，跳过。\n\n");
            return;
        }

        var (work, scale) = Screen();
        var (width, height) = ((int)(560 * scale), (int)(400 * scale));
        await RecordAsync("video", "录完的视频卡", new RectInt32(work.Right - width, work.Bottom - height, width, height), async take =>
        {
            await take.Step("1-出现", () => ScreenshotCard.ShowFile(video, ShotKind.Video), 1800);
            await take.Step("2-悬停", ScreenshotCard.HoverForProbe, 900);
            await take.Step("3-滑走", ScreenshotCard.DismissForProbe, 1300);
        });
        ScreenshotCard.CloseForProbe();
    }

    private static async Task PinAsync()
    {
        var (work, scale) = Screen();
        var (imageWidth, imageHeight) = ((int)(360 * scale), (int)(220 * scale));
        var bounds = new PixelBounds(work.Left + (work.Width - imageWidth) / 2, work.Top + (work.Height - imageHeight) / 2,
            work.Left + (work.Width + imageWidth) / 2, work.Top + (work.Height + imageHeight) / 2);
        var margin = (int)(60 * scale);
        var area = new RectInt32(bounds.Left - margin, bounds.Top - margin, imageWidth + 2 * margin, imageHeight + 2 * margin);
        var png = await PatternPngAsync(bounds.Width, bounds.Height, PinInk);
        await RecordAsync("pin", "钉图", area, async take =>
        {
            await take.Step("1-钉上", () => PinHost.Show(png, bounds), 1400);
            await take.Step("2-关掉", PinHost.CloseAll, 900);
        }, (frames, take) =>
        {
            // 图那一块（钉图的颜色）应该正好是钉的位置：拿关掉之前那一帧和期望的范围比
            var closing = take.Events[^1].At;
            var steady = frames.LastOrDefault(frame => frame.Ms < closing) ?? frames[^1];
            return $"- 图那一块：{InkBox(steady.Pixels, area.Width, area.Height, PinInk)}，期望 {margin},{margin},{margin + imageWidth - 1},{margin + imageHeight - 1}\n";
        });
    }

    /// <summary>长截图的预览条：出现、关掉那几帧黑不黑、白不白。喂进去的图是一整块蓝，和黑白都分得开。</summary>
    private static async Task ScrollAsync()
    {
        const int frameWidth = 800;
        const int frameHeight = 600;
        var (work, scale) = Screen();
        // 选区摆在正中，预览条在它右边（离 10、宽 216、和选区一样高）；底板只比预览条大一圈
        var (regionWidth, regionHeight) = ((int)(600 * scale), (int)(560 * scale));
        var region = new PixelBounds(work.Left + (work.Width - regionWidth) / 2, work.Top + (work.Height - regionHeight) / 2,
            work.Left + (work.Width + regionWidth) / 2, work.Top + (work.Height + regionHeight) / 2);
        var area = new RectInt32(region.Right, region.Top - (int)(10 * scale), (int)(236 * scale), regionHeight + (int)(20 * scale));

        // 往下滚：每一行颜色差一点点，接得上
        ScrollFrame FrameAt(int top)
        {
            var pixels = new int[frameWidth * frameHeight];
            for (var i = 0; i < pixels.Length; i++)
            {
                var y = top + i / frameWidth;
                pixels[i] = unchecked((int)0xFF000000) | (60 << 16) | ((90 + y * 7 % 40) << 8) | 220;
            }

            return new ScrollFrame(frameWidth, frameHeight, pixels);
        }

        await RecordAsync("scroll", "长截图的预览条", area, async take =>
        {
            for (var round = 1; round <= 2; round++)
            {
                var canvas = new ScrollCanvas(FrameAt(0));
                await take.Step($"{round}a-出现", () =>
                {
                    ScrollPreviewPanel.Show(region, ScrollSpeed.Normal);
                    ScrollPreviewPanel.ShowStatus(ScrollStatus.Of(armed: false, null, full: false, lost: false, auto: false, browsing: false), announce: false);
                }, 1000);
                await take.Step($"{round}b-第一张", () => ScrollPreviewPanel.Update(canvas), 700);
                await take.Step($"{round}c-拼上一段", () =>
                {
                    canvas.Append(FrameAt(300));
                    ScrollPreviewPanel.Update(canvas);
                }, 900);
                await take.Step($"{round}d-关掉", ScrollPreviewPanel.Hide, 800);
            }
        });
    }

    private static async Task DelayedAsync()
    {
        var (work, scale) = Screen();
        var (width, height) = ((int)(560 * scale), (int)(190 * scale));
        await RecordAsync("delayed", "延时截图倒数", new RectInt32(work.Left + (work.Width - width) / 2, work.Bottom - height, width, height), async take =>
        {
            try
            {
                await take.Step("1-开始倒数", DelayedShot.Toggle, 1100);
                await take.Step("2-跳一秒", () => { }, 900);
                await take.Step("3-取消", DelayedShot.Cancel, 1400);
                await take.Step("4-收起", NoticeHost.HideForProbe, 900);
            }
            finally
            {
                DelayedShot.Cancel();
            }
        });
    }

    private static async Task ShotAsync()
    {
        var (screen, monitor) = GroundFrozen();
        // 选区是主屏中间 0.3–0.7 × 0.25–0.6，工具栏在它下面
        var area = new RectInt32(monitor.Left + monitor.Width / 4, monitor.Top + monitor.Height / 5, monitor.Width / 2, monitor.Height * 11 / 20);
        SelectionOverlayWindow? overlay = null;
        await RecordAsync("shot", "截图遮罩", area, async take =>
        {
            try
            {
                await take.Step("1-遮罩出现", () => overlay = ScreenshotSession.StartSynthetic(screen), 1400);
                await take.Step("2-放大镜", () => overlay?.ProbeMagnifier(new PointD(monitor.Width * 0.62, monitor.Height * 0.3)), 900);
                await take.Step("3-放大镜收起", () => overlay?.ProbeMagnifier(null), 600);
                await take.Step("4-关掉", ScreenshotSession.FinishCurrent, 1000);
            }
            finally
            {
                ScreenshotSession.FinishCurrent();
            }
        });
    }

    /// <summary>
    /// 截图遮罩连开 KITTY_OVERLAY_SHOT_LOOPS 次（默认 10；只在 KITTY_OVERLAY_ONLY 点名 shotloop 时跑，会整屏闪那么多次）：
    /// 只抓选区左上角那一小块（框里是原样的绿、框外压暗），数有几次露面时先整块黑 / 白一帧。只存有一帧过半黑 / 白的那几段的拼图。
    /// </summary>
    private static async Task ShotLoopAsync()
    {
        var loops = int.TryParse(Environment.GetEnvironmentVariable("KITTY_OVERLAY_SHOT_LOOPS"), out var count) ? Math.Clamp(count, 1, 40) : 10;
        var (screen, monitor) = GroundFrozen();
        var area = new RectInt32(monitor.Left + monitor.Width * 3 / 10 - 160, monitor.Top + monitor.Height / 4 - 100, 320, 200);
        await RecordAsync($"shotloop", $"截图遮罩连开 {loops} 次", area, async take =>
        {
            try
            {
                for (var index = 1; index <= loops; index++)
                {
                    await take.Step($"{index:00}-开", () => ScreenshotSession.StartSynthetic(screen), 800);
                    await take.Step($"{index:00}-关", ScreenshotSession.FinishCurrent, 500);
                }
            }
            finally
            {
                ScreenshotSession.FinishCurrent();
            }
        }, sheets: false);
    }

    /// <summary>冻结帧整块是底板的绿：遮罩出现前后底下的画面不变，只多一层压暗、选区和工具栏；闪白 / 闪黑一眼看得出。</summary>
    private static (FrozenScreen Screen, WorkArea Monitor) GroundFrozen()
    {
        var monitor = Displays.MonitorBoundsAt(0, 0);
        var pixels = new byte[monitor.Width * monitor.Height * 4];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            (pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]) = (Ground.B, Ground.G, Ground.R, 255);
        }

        var screen = new FrozenScreen
        {
            Index = 0,
            Bounds = new PixelBounds(monitor.Left, monitor.Top, monitor.Right, monitor.Bottom),
            Scale = Displays.AtPoint(monitor.Left + 1, monitor.Top + 1).Scale,
            Bgra = pixels,
        };
        return (screen, monitor);
    }

    private static async Task StatusAsync()
    {
        var (work, scale) = Screen();
        var (width, height) = ((int)(720 * scale), (int)(200 * scale));
        var clear = StatusPresets.BuiltIn().First(preset => preset.Style == StatusPresets.Clear);
        await RecordAsync("status", "状态屏「不遮屏」", new RectInt32(work.Left + (work.Width - width) / 2, work.Top, width, height), async take =>
        {
            try
            {
                await take.Step("1-进入", () => StatusScreenHost.Enter(clear, probe: true), 3000);
                await take.Step("2-收成表情", () => { }, 1800);
                await take.Step("3-退出", () => StatusScreenHost.Exit(StatusExitReason.Held), 1000);
            }
            finally
            {
                if (StatusScreenHost.Active)
                {
                    StatusScreenHost.Exit(StatusExitReason.Held);
                }
            }
        });
    }

    private static async Task DeckAsync()
    {
        var ids = Notes();
        if (ids.Count < 2 || NoteDeck.ProbeBay is not { } bay)
        {
            Report.Append("## deck 便签屏幕边缘那叠\n\n那叠没建出来（便签库没开、屏幕边缘关着），跳过。\n\n");
            return;
        }

        var (work, scale) = Screen();
        var pill = bay.ProbeWindows().FirstOrDefault(part => part.Name.Contains("pill", StringComparison.OrdinalIgnoreCase)).Window;
        var center = pill is null ? work.Top + work.Height / 2 : pill.AppWindow.Position.Y + pill.AppWindow.Size.Height / 2;
        var right = pill is not null && pill.AppWindow.Position.X < work.Left + work.Width / 2;
        var (width, height) = ((int)(620 * scale), Math.Min(work.Height, (int)(980 * scale)));
        var top = Math.Clamp(center - height / 2, work.Top, work.Bottom - height);
        var area = new RectInt32(right ? work.Left : work.Right - width, top, width, height);
        NoteDeckBay.ProbeHold = true;
        try
        {
            await RecordAsync("deck", "便签屏幕边缘那叠", area, async take =>
            {
                await take.Step("1-静止", () => { }, 500);
                await take.Step("2-扇出", () => bay.PillEntered(altDown: false), 1300);
                await take.Step("3-预览", () => bay.Hover(ids[1], inside: true), 1100);
                await take.Step("4-打开", () =>
                {
                    bay.Hover(ids[1], inside: false);
                    bay.TapTab(ids[1]);
                }, 1500);
                await take.Step("5-回到那一列", () => bay.CloseSheet(byKeyboard: false), 1200);
                await take.Step("6-收回", () =>
                {
                    NoteDeckBay.ProbeHold = false;
                    bay.Send(NoteDeckEvent.Left);
                }, 1300);
            });
        }
        finally
        {
            NoteDeckBay.ProbeHold = false;
        }
    }

    private static async Task FloatAsync()
    {
        var ids = Notes();
        if (ids.Count < 4)
        {
            Report.Append("## float 浮动便签\n\n便签库没开，跳过。\n\n");
            return;
        }

        // 先浮一次量出它落在哪，收回；再在那儿铺底板录第二次（窗口每次新建，叠在底板上面）
        NoteFloats.Float(ids[3], from: null, dragging: false);
        await Task.Delay(1500);
        var window = NoteFloats.ProbeWindows.FirstOrDefault();
        if (window is null)
        {
            Report.Append("## float 浮动便签\n\n没浮出来，跳过。\n\n");
            return;
        }

        var (at, size) = (window.AppWindow.Position, window.AppWindow.Size);
        NoteFloats.Tuck(ids[3]);
        await Task.Delay(1500);
        var (work, scale) = Screen();
        var margin = (int)(60 * scale);
        var left = Math.Max(work.Left, at.X - margin);
        var top = Math.Max(work.Top, at.Y - margin);
        var area = new RectInt32(left, top, Math.Min(work.Right, at.X + size.Width + margin) - left, Math.Min(work.Bottom, at.Y + size.Height + margin) - top);
        await RecordAsync("float", "浮动便签", area, async take =>
        {
            await take.Step("1-浮出", () => NoteFloats.Float(ids[3], from: null, dragging: false), 1500);
            await take.Step("2-收回", () => NoteFloats.Tuck(ids[3]), 1500);
        });
    }

    private static async Task CaptureAsync()
    {
        if (Notes().Count == 0 || NoteDeck.ProbeBay is not { } bay)
        {
            Report.Append("## capture 快速记一条\n\n便签库没开、那叠没建出来，跳过。\n\n");
            return;
        }

        // 面板在屏幕上方正中（720 宽），纸条飞到边上的药丸：底板从面板左边铺到药丸那边、从顶上铺到药丸下面
        var (work, scale) = Screen();
        var pill = bay.ProbeWindows().FirstOrDefault(part => part.Name.Contains("pill", StringComparison.OrdinalIgnoreCase)).Window;
        var pillBottom = pill is null ? work.Top + work.Height / 2 : pill.AppWindow.Position.Y + pill.AppWindow.Size.Height;
        var pillLeft = pill is not null && pill.AppWindow.Position.X < work.Left + work.Width / 2;
        var half = (int)(400 * scale);
        var middle = work.Left + work.Width / 2;
        var area = pillLeft
            ? new RectInt32(work.Left, work.Top, middle + half - work.Left, Math.Min(work.Bottom, pillBottom + (int)(80 * scale)) - work.Top)
            : new RectInt32(middle - half, work.Top, work.Right - (middle - half), Math.Min(work.Bottom, pillBottom + (int)(80 * scale)) - work.Top);
        await RecordAsync("capture", "快速记一条飞进药丸", area, async take =>
        {
            await take.Step("1-面板出现", NoteCaptureWindow.Toggle, 1300);
            await take.Step("2-记下飞走", () => NoteCaptureWindow.SaveForProbe("飞进药丸", "屏上逐帧自检记的一条"), 1500);
            await take.Step("3-落定", () => { }, 900);
        });
    }

    private static async Task TranslateAsync()
    {
        Environment.SetEnvironmentVariable("KITTY_TRANSLATE_PASSIVE", "1");
        const string text = "The quick brown fox jumps over the lazy dog.";
        TranslateHost.ShowText(text);
        await Task.Delay(1500);
        if (TranslateHost.WindowForProbe is not { } window)
        {
            Report.Append("## translate 翻译浮窗\n\n没开出来，跳过。\n\n");
            return;
        }

        var area = Around(window, 60);
        TranslateHost.Hide();
        await Task.Delay(900);
        await RecordAsync("translate", "翻译浮窗", area, async take =>
        {
            await take.Step("1-出现", () => TranslateHost.ShowText(text), 1600);
            await take.Step("2-收起", () => TranslateHost.Hide(), 900);
        });
    }

    private static async Task HomeAsync()
    {
        HomePanel.ShowAtCursor();
        await Task.Delay(1200);
        if (HomePanel.HandleForProbe == IntPtr.Zero || !GetWindowRect(HomePanel.HandleForProbe, out var rect))
        {
            Report.Append("## home 主界面\n\n没开出来，跳过。\n\n");
            return;
        }

        HomePanel.Hide(restoreForeground: false);
        await Task.Delay(900);
        var margin = (int)(60 * Screen().Scale);
        var area = new RectInt32(rect.Left - margin, rect.Top - margin, rect.Right - rect.Left + 2 * margin, rect.Bottom - rect.Top + 2 * margin);
        await RecordAsync("home", "主界面", area, async take =>
        {
            await take.Step("1-出现", HomePanel.ShowAtCursor, 1300);
            await take.Step("2-收起", () => HomePanel.Hide(restoreForeground: false), 900);
        });
    }

    private static async Task AppShortcutsAsync()
    {
        var menu = new List<MenuShortcut>();
        void Add(string top, string title, string keys)
            => menu.Add(new MenuShortcut(top, Array.Empty<string>(), title, keys, new[] { top == "文件" ? 0 : 1, menu.Count })
            {
                Source = MenuSource.Classic,
                CommandId = (uint)(100 + menu.Count),
            });
        Add("文件", "新建", "Ctrl+N");
        Add("文件", "打开", "Ctrl+O");
        Add("文件", "保存", "Ctrl+S");
        Add("编辑", "撤销", "Ctrl+Z");
        Add("编辑", "复制", "Ctrl+C");
        Add("编辑", "粘贴", "Ctrl+V");
        var result = new MenuReader.Result(new MenuReading(menu), "记事本", null, null);
        var panel = new AppShortcutsWindow(_ => { }, () => { });
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(panel);
        panel.ShowPanel(result, IntPtr.Zero, "Ctrl", staying: false, openedByKey: false);
        await Task.Delay(1200);
        if (!GetWindowRect(hwnd, out var rect))
        {
            panel.Close();
            return;
        }

        panel.HidePanel(restoreForeground: false);
        await Task.Delay(900);
        var margin = (int)(60 * Screen().Scale);
        var area = new RectInt32(rect.Left - margin, rect.Top - margin, rect.Right - rect.Left + 2 * margin, rect.Bottom - rect.Top + 2 * margin);
        await RecordAsync("appshortcuts", "App 快捷键面板", area, async take =>
        {
            await take.Step("1-出现", () => panel.ShowPanel(result, IntPtr.Zero, "Ctrl", staying: false, openedByKey: false), 1300);
            await take.Step("2-收起", () => panel.HidePanel(restoreForeground: false), 900);
        });
        panel.Close();
    }

    // ---- 录一段

    /// <summary>这一段的几件事：每件记下发生的时刻；等完记一笔这一刻本进程哪几扇窗口露在底板上（类名、相对底板的范围）。</summary>
    private sealed class Take(ScreenStrip strip, RectInt32 area, IntPtr backdrop)
    {
        public List<(string Name, double At)> Events { get; } = new();

        public List<string> Windows { get; } = new();

        public async Task Step(string name, Action action, int holdMs)
        {
            Events.Add((name, strip.Now));
            action();
            await Task.Delay(holdMs);
            Windows.Add($"- {name} 末尾：{OwnWindowsOver(area, backdrop)}");
        }
    }

    private static async Task RecordAsync(string section, string title, RectInt32 area, Func<Take, Task> scenario, Func<List<ScreenStrip.Frame>, Take, string>? extra = null, bool sheets = true)
    {
        var bounds = Displays.MonitorBoundsAt(area.X + area.Width / 2, area.Y + area.Height / 2);
        var left = Math.Max(area.X, bounds.Left);
        var top = Math.Max(area.Y, bounds.Top);
        area = new RectInt32(left, top, Math.Min(area.X + area.Width, bounds.Right) - left, Math.Min(area.Y + area.Height, bounds.Bottom) - top);
        var backdrop = ScreenStrip.ShowBackdrop(area, ColorHelper.FromArgb(255, Ground.R, Ground.G, Ground.B));
        try
        {
            // 本进程早建好的置顶窗口（药丸、预热的浮窗，藏着的也算）提到底板上面：从最下面那扇往上提，彼此的先后不变。
            // 底板不置顶的话，我们的面板收起时把前台还给别的程序，那个程序就盖到底板上了（第一遍就这样，抓到的全是别的窗口）
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(backdrop);
            foreach (var own in Enumerable.Reverse(OwnTopmostWindows()).Where(own => own != hwnd))
            {
                SetWindowPos(own, new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200 /* NOSIZE NOMOVE NOACTIVATE NOOWNERZORDER */);
            }

            await Task.Delay(800);
            using var strip = ScreenStrip.Start(area);
            var take = new Take(strip, area, hwnd);
            await Task.Delay(150);
            await scenario(take);
            await Task.Delay(200);
            var frames = await strip.StopAsync();
            var (width, height) = (strip.Width, strip.Height);
            Report.Append($"## {section} {title}\n\n底板 {area.X},{area.Y} {width} × {height} px，共 {frames.Count} 帧\n\n")
                .Append("本进程露在底板上的窗口（类名 左,上,右,下，相对底板）：\n\n").Append(string.Join("\n", take.Windows)).Append("\n\n");
            if (extra is not null && frames.Count > 0)
            {
                Report.Append(extra(frames, take)).Append('\n');
            }

            for (var index = 0; index < take.Events.Count; index++)
            {
                var (name, at) = take.Events[index];
                var until = index + 1 < take.Events.Count ? take.Events[index + 1].At : double.MaxValue;
                var part = frames.Where(frame => frame.Ms >= at - 20 && frame.Ms < Math.Min(until, at + SheetToMs)).ToList();
                var file = $"{section}-{name}.png";
                // 连开的那种只存出事的那几段：有一帧过半是黑 / 白
                var flagged = part.Any(frame => Share(frame.Pixels, dark: true) > 0.5 || Share(frame.Pixels, dark: false) > 0.5);
                if (sheets || flagged)
                {
                    await SaveSheetAsync(Path.Combine(_directory, file), part, width, height);
                }

                if (flagged)
                {
                    Flagged.Add($"{section} {name}");
                }
                Report.Append($"### {name}\n\n{part.Count} 帧（{file}）\n\n| ms | 外框 | 角 | 黑 | 白 | 亮 |\n|---|---|---|---|---|---|\n");
                string? last = null;
                var repeat = 0;
                double firstMs = 0;
                void Flush()
                {
                    if (last is not null)
                    {
                        Report.Append($"| {firstMs:0}{(repeat > 1 ? $" ×{repeat}" : string.Empty)} | {last} |\n");
                    }
                }

                foreach (var frame in part)
                {
                    var row = Measure(frame.Pixels, width, height);
                    if (row == last)
                    {
                        repeat++;
                        continue;
                    }

                    Flush();
                    (last, repeat, firstMs) = (row, 1, frame.Ms - at);
                }

                Flush();
                Report.Append('\n');
            }
        }
        finally
        {
            backdrop.Close();
            await Task.Delay(300);
        }
    }

    /// <summary>一帧的一行：外框、四角、黑、白、亮（同样的几帧并成一行，所以亮度取整）。</summary>
    private static string Measure(byte[] bgra, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1, dark = 0, white = 0;
        double sum = 0;
        var count = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                var (b, g, r) = (bgra[index], bgra[index + 1], bgra[index + 2]);
                if (r < 24 && g < 24 && b < 24)
                {
                    dark++;
                }
                else if (r > 232 && g > 232 && b > 232)
                {
                    white++;
                }

                if (IsGround(b, g, r))
                {
                    continue;
                }

                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                sum += 0.299 * r + 0.587 * g + 0.114 * b;
                count++;
            }
        }

        var total = (double)(width * height);
        if (right < 0)
        {
            return $"— | | {dark / total:P1} | {white / total:P1} | 0";
        }

        bool Corner(int x, int y)
        {
            var index = (y * width + x) * 4;
            return IsGround(bgra[index], bgra[index + 1], bgra[index + 2]);
        }

        var corners = string.Concat(new[] { Corner(left, top), Corner(right, top), Corner(left, bottom), Corner(right, bottom) }.Select(open => open ? '○' : '●'));
        return $"{left},{top},{right},{bottom} | {corners} | {dark / total:P1} | {white / total:P1} | {sum / count:0}";
    }

    /// <summary>有一帧过半黑 / 白的那几段（报告末尾列出来）。</summary>
    private static readonly List<string> Flagged = new();

    /// <summary>三色都 &lt; 24（dark）/ 都 &gt; 232 的像素占多少。</summary>
    private static double Share(byte[] bgra, bool dark)
    {
        var hits = 0;
        for (var index = 0; index + 3 < bgra.Length; index += 4)
        {
            var (b, g, r) = (bgra[index], bgra[index + 1], bgra[index + 2]);
            if (dark ? r < 24 && g < 24 && b < 24 : r > 232 && g > 232 && b > 232)
            {
                hits++;
            }
        }

        return bgra.Length < 4 ? 0 : hits / (bgra.Length / 4.0);
    }

    private static bool IsGround(byte b, byte g, byte r)
        => Math.Abs(r - Ground.R) + Math.Abs(g - Ground.G) + Math.Abs(b - Ground.B) <= 24;

    /// <summary>钉图样图的颜色。</summary>
    private static readonly (byte R, byte G, byte B) PinInk = (200, 60, 160);

    /// <summary>和 ink 颜色接近的像素的范围（钉图那一块）。</summary>
    private static string InkBox(byte[] bgra, int width, int height, (byte R, byte G, byte B) ink)
    {
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                if (Math.Abs(bgra[index + 2] - ink.R) + Math.Abs(bgra[index + 1] - ink.G) + Math.Abs(bgra[index] - ink.B) <= 30)
                {
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                }
            }
        }

        return right < 0 ? "没找到" : $"{left},{top},{right},{bottom}";
    }

    /// <summary>几帧按时间排成一张图，每张缩到 ≤ 480 宽（每行 6 张、中间隔灰线）。</summary>
    private static async Task SaveSheetAsync(string path, IReadOnlyList<ScreenStrip.Frame> frames, int width, int height)
    {
        if (frames.Count == 0)
        {
            return;
        }

        const int columns = 6;
        const int gap = 4;
        var step = Math.Max(1, (width + 479) / 480);
        var (cellWidth, cellHeight) = (width / step, height / step);
        var rows = (frames.Count + columns - 1) / columns;
        var sheetWidth = columns * (cellWidth + gap) + gap;
        var sheetHeight = rows * (cellHeight + gap) + gap;
        var sheet = new byte[sheetWidth * sheetHeight * 4];
        Array.Fill(sheet, (byte)128);
        for (var index = 0; index < frames.Count; index++)
        {
            var cellLeft = gap + index % columns * (cellWidth + gap);
            var cellTop = gap + index / columns * (cellHeight + gap);
            var pixels = frames[index].Pixels;
            for (var y = 0; y < cellHeight; y++)
            {
                for (var x = 0; x < cellWidth; x++)
                {
                    System.Buffer.BlockCopy(pixels, ((y * step) * width + x * step) * 4, sheet, ((cellTop + y) * sheetWidth + cellLeft + x) * 4, 4);
                }
            }
        }

        await ScreenStrip.SavePngAsync(path, sheet, sheetWidth, sheetHeight);
    }

    // ---- 小件

    private static (WorkArea Work, double Scale) Screen()
    {
        var display = Displays.AtCursor();
        return (display.Work, display.Scale);
    }

    private static RectInt32 Around(Window window, double marginDip)
    {
        var margin = (int)(marginDip * Screen().Scale);
        var (at, size) = (window.AppWindow.Position, window.AppWindow.Size);
        return new RectInt32(at.X - margin, at.Y - margin, size.Width + 2 * margin, size.Height + 2 * margin);
    }

    /// <summary>测试档的便签库里放几条示例便签（同 --notes-ui-probe），返回编号；库没开时是空的。</summary>
    private static List<string> Notes() => NoteStore.Instance is { } store ? NotesUiProbe.Seed(store) : new List<string>();

    /// <summary>一张样图：纯色、四周一像素白边（钉图量边用）。</summary>
    private static async Task<byte[]> PatternPngAsync(int width, int height, (byte R, byte G, byte B) ink)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var edge = x == 0 || y == 0 || x == width - 1 || y == height - 1;
                var index = (y * width + x) * 4;
                (pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]) = edge ? ((byte)255, (byte)255, (byte)255, (byte)255) : (ink.B, ink.G, ink.R, (byte)255);
            }
        }

        return await ImageCodec.BgraToPngAsync(width, height, pixels) ?? throw new InvalidOperationException("png");
    }

    /// <summary>带图的结果提示用：PNG 变成 ImageSource。</summary>
    internal static async Task<BitmapImage> ImageAsync(byte[] png)
    {
        var image = new BitmapImage();
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer());
        stream.Seek(0);
        await image.SetSourceAsync(stream);
        return image;
    }

    private static readonly List<IntPtr> Found = new();

    /// <summary>本进程看得见（没藏、没隐身）、和底板有交集的顶层窗口：类名和相对底板的范围。</summary>
    private static unsafe string OwnWindowsOver(RectInt32 area, IntPtr backdrop)
    {
        Found.Clear();
        EnumWindows(&Collect, IntPtr.Zero);
        var parts = new List<string>();
        var name = stackalloc char[64];
        foreach (var hwnd in Found.Where(hwnd => hwnd != backdrop && IsWindowVisible(hwnd)))
        {
            var cloaked = 0;
            DwmGetWindowAttribute(hwnd, 14 /* DWMWA_CLOAKED */, &cloaked, sizeof(int));
            if (cloaked != 0 || !GetWindowRect(hwnd, out var rect) ||
                rect.Right <= area.X || rect.Bottom <= area.Y || rect.Left >= area.X + area.Width || rect.Top >= area.Y + area.Height)
            {
                continue;
            }

            var length = GetClassName(hwnd, name, 64);
            // 可见的外框（DWMWA_EXTENDED_FRAME_BOUNDS，不含看不见的拖拽边）：和图那一块比，看窗口比内容大多少
            var seen = rect;
            DwmGetWindowAttribute(hwnd, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, &seen, sizeof(Rect));
            parts.Add($"{new string(name, 0, length)} {rect.Left - area.X},{rect.Top - area.Y},{rect.Right - area.X},{rect.Bottom - area.Y}" +
                      $"（可见 {seen.Left - area.X},{seen.Top - area.Y},{seen.Right - area.X},{seen.Bottom - area.Y}）");
        }

        return parts.Count == 0 ? "（没有）" : string.Join("；", parts);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr hwnd, char* name, int length);

    [LibraryImport("dwmapi.dll")]
    private static unsafe partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, void* value, int size);

    /// <summary>本进程的置顶顶层窗口，按 z 序从上到下（EnumWindows 的顺序）。</summary>
    private static unsafe List<IntPtr> OwnTopmostWindows()
    {
        Found.Clear();
        EnumWindows(&Collect, IntPtr.Zero);
        return Found.Where(hwnd => (GetWindowLong(hwnd, -20 /* GWL_EXSTYLE */) & 0x00000008 /* WS_EX_TOPMOST */) != 0).ToList();
    }

    [UnmanagedCallersOnly]
    private static int Collect(IntPtr hwnd, IntPtr parameter)
    {
        GetWindowThreadProcessId(hwnd, out var process);
        if (process == (uint)Environment.ProcessId)
        {
            Found.Add(hwnd);
        }

        return 1;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool EnumWindows(delegate* unmanaged<IntPtr, IntPtr, int> callback, IntPtr parameter);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
}
