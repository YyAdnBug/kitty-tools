// 轻提示在屏上的逐帧自检（2026-12-08 用户：通知的动画生硬、不丝滑）：`--notice-screen-test=<目录>`，只在测试档。
// 屏幕顶部中间先铺一块自己的绿色底板，轻提示依次：出现 → 悬停展开 → 合回 → 换内容 → 收起；抓屏只读底板那一块（ScreenStrip），
// 每段从事件前一帧起逐帧拼成一张图（<段>.png），report.md 里逐帧记卡片的外框（和底板颜色差得多的像素的范围）和平均亮度。
// 窗口自己的抓图看不到 DWM 给窗口的出场 / 收起、窗口改大小和内容错开的那几帧，这里看得到。跑完就退。
// KITTY_APP_THEME=dark|light 换深浅，KITTY_REDUCED_MOTION=1 看减弱动态效果。
// 接着走一遍出错晃一下、带缩略图的结果提示、挂着的提醒（催一下、撤下）；
// 后面再加活动胶囊几段：挂上录屏计时的胶囊 → 停上去鼓开 → 离开缩回 → 点开成卡片 → 合回胶囊 → 来一条提示顶替 → 提示收起回到胶囊 → 活动结束胶囊收起。
// 最后是刘海岛（PLAN-v61，N 开头）：一直显示的空刘海、鼓起、快捷动作、提示、进行中缩到两边、触控板。KITTY_ISLAND_SHAPE=capsule 换成胶囊形态。
// KITTY_NOTICE_STEPS=R 只看识字慢时的「识别中…」（PLAN-v59、PLAN-v64，SlowReadsAsync）；KITTY_NOTICE_ISLAND=0 是刘海岛关着时。
// 底板被别的置顶窗口盖住时抓到的就是别的程序：那几张只在本机看，不推。
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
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

    /// <summary>触控板两指推：每 16 ms 一格，每格 points 点，共 count 格。</summary>
    private static async Task SwipeAsync(double points, int count)
    {
        for (var index = 0; index < count; index++)
        {
            NoticeHost.SwipeForProbe(points);
            await Task.Delay(16);
        }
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
            SettingsService.Current.CapsuleRecording = true;
            var shape = Environment.GetEnvironmentVariable("KITTY_ISLAND_SHAPE");
            SettingsService.Current.IslandShape = shape == IslandRules.Capsule ? IslandRules.Capsule : IslandRules.Notch;
            // 1–9 那几段看的是不常驻时怎么出、怎么收；常驻的在后面 N 开头的几段
            SettingsService.Current.IslandAlwaysShown = false;
            NoticeHost.ActivitySettingsChangedForProbe();

            var display = Displays.AtCursor();
            var work = display.Work;
            var width = (int)(560 * display.Scale);
            var height = (int)(230 * display.Scale);
            var area = new RectInt32(work.Left + (work.Width - width) / 2, work.Top, width, height);
            backdrop = ScreenStrip.ShowBackdrop(area, ColorHelper.FromArgb(255, Ground.R, Ground.G, Ground.B));
            await Task.Delay(900);

            if (Environment.GetEnvironmentVariable("KITTY_NOTICE_STEPS") == "R")
            {
                await SlowReadsAsync(area, WinRT.Interop.WindowNative.GetWindowHandle(backdrop), directory, report);
                exitCode = 0;
                return;
            }

            using var strip = ScreenStrip.Start(area);
            var events = new List<(string Name, double At)>();
            var states = new List<string>();
            // KITTY_NOTICE_STEPS=M：只跑名字以它开头的几段（只改了一处时不用录整套）
            var only = Environment.GetEnvironmentVariable("KITTY_NOTICE_STEPS") ?? string.Empty;
            async Task Step(string name, Action action, int holdMs)
            {
                if (!name.StartsWith(only, StringComparison.Ordinal))
                {
                    return;
                }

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
            // PLAN-v61：一直显示
            await Step("N1-常驻露出来", () =>
            {
                SettingsService.Current.IslandAlwaysShown = true;
                NoticeHost.ActivitySettingsChangedForProbe();
            }, 1000);
            await Step("N2-停上去鼓起", () => NoticeHost.PeekForProbe(true), 800);
            await Step("N3-离开缩回", () => NoticeHost.PeekForProbe(false), 800);
            await Step("N4-点开快捷动作", () => NoticeHost.BoardForProbe("tap"), 1200);
            await Step("N5-键盘选一个", () => NoticeHost.BoardForProbe("select"), 600);
            await Step("N6-再点收起", () => NoticeHost.BoardForProbe("tap"), 1000);
            await Step("N7-提示从刘海里长出来", () => NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Normal), 1100);
            await Step("N8-提示收回空刘海", NoticeHost.HideForProbe, 1000);
            await Step("N9-进行中", () => NoticeHost.ShowProgress("正在转成 GIF", "42%", 0.42), 1000);
            await Step("N10-缩到两边", () => NoticeHost.BoardForProbe("tuck"), 1000);
            await Step("N11-进行中收掉", () => NoticeHost.HideIfShowing("正在转成 GIF"), 900);
            await Step("N12-录制从空刘海长出", () => NoticeHost.SetActivity(new CapsuleActivity("probe-record", CapsuleActivityKind.Record, "录屏中", Glyphs.Record)
            {
                Tint = Theme.Argb(255, 255, 69, 58),
                Reading = CapsuleReading.Since(DateTime.UtcNow.AddSeconds(-4000)),
                Actions = new[] { new NoticeAction("停止", () => { }), new NoticeAction("暂停", () => { }) },
            }), 1100);
            await Step("N13-点开录制", () => NoticeHost.BoardForProbe("tap"), 1200);
            await Step("N14-再点到快捷动作", () => NoticeHost.BoardForProbe("turn"), 1200);
            await Step("N15-收回两边", NoticeHost.HideForProbe, 1000);
            // 触控板：一格一格推下来，再推回去
            await Step("N16-两指往下拉开", () => _ = SwipeAsync(8, 14), 1500);
            await Step("N17-两指往上推回", () => _ = SwipeAsync(-8, 14), 1500);
            await Step("N18-录制结束回到空刘海", () => NoticeHost.EndActivity("probe-record"), 1000);
            // 正在播放：换歌翻封面、停上去跳动条换成播放钮、放不下的歌名来回滚；做成了的对勾弹一下
            var red = Cover(0xFFE5484D, 0xFF7A1F24);
            var blue = Cover(0xFF3E8BFF, 0xFF123A7A);
            const string longTitle = "一首名字特别长、卡片上怎么也放不下、要来回滚着看的歌（现场版 · 2026 重新混音）";
            await Step("M1-开始放歌", () =>
            {
                SettingsService.Current.IslandAlwaysShown = true;
                SettingsService.Current.CapsuleNowPlaying = true;
                NoticeHost.ActivitySettingsChangedForProbe();
                Play("第一首", red);
            }, 1200);
            await Step("M2-停上去换成播放钮", () => NoticeHost.PeekForProbe(true), 800);
            await Step("M3-离开换回跳动条", () => NoticeHost.PeekForProbe(false), 800);
            await Step("M4-两边的封面翻面", () => Play("第二首", blue), 3200);
            await Step("M5-展开播放卡片", () => NoticeHost.ExpandActivityForProbe("probe-media"), 1100);
            await Step("M6-卡片的封面翻面", () => Play(longTitle, red), 1100);
            await Step("M7-歌名先停着", () => { }, 1300);
            await Step("M7b-歌名在滚", () => { }, 2600);
            await Step("M7c-滚到尾", () => { }, 2600);
            await Step("M7d-停上去进度条变粗", () => NoticeHost.HoverCardForProbe(true), 900);
            await Step("M7e-离开变回来", () => NoticeHost.HoverCardForProbe(false), 700);
            await Step("M7f-滑动切歌封面闪箭头", () => NoticeHost.BoardForProbe("skip"), 700); // 离开满 2 秒卡片会自己收，别等到那时
            await Step("M8-卡片收起", NoticeHost.HideForProbe, 1000);
            await Step("M9-成功的对勾弹一下", () => NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Success), 1100);
            await Step("M10-收掉", () => { NoticeHost.HideForProbe(); NoticeHost.EndActivity("probe-media"); }, 900);
            // PLAN-v67：两件事同时露、别的程序的任务、换歌垂一行、歌词一句换一句、带按钮问的那张
            await Step("V1-放歌时开始录屏（左边外面多一格）", () =>
            {
                Play("第一首", red);
                NoticeHost.SetActivity(new CapsuleActivity("probe-record", CapsuleActivityKind.Record, "录屏中", Glyphs.Record) { Tint = Theme.Argb(255, 255, 69, 58) });
            }, 1300);
            await Step("V2-录完（封面回到左边）", () => NoticeHost.EndActivity("probe-record"), 1000);
            await Step("V3-换歌垂一行", () => NoticeHost.PeekTrack("第二首", "艺人"), 1200);
            await Step("V4-垂着的换成歌词", () => NoticeHost.SingLine("这一句正在唱", 4), 900);
            await Step("V5-换下一句", () => NoticeHost.SingLine("接着是下一句", 4), 900);
            await Step("V6-歌词收起", () => NoticeHost.SingLine(null, 0), 900);
            await Step("V7-别的程序的任务", () =>
            {
                NoticeHost.EndActivity("probe-media");
                Work(0.2);
            }, 1100);
            await Step("V8-进度往前走", () => Work(0.8), 700);
            await Step("V9-自己展开成卡片（先缩一下再弹开）", () => NoticeHost.ExpandActivityForProbe("probe-work"), 1200);
            await Step("V10-合回两边", NoticeHost.HideForProbe, 1000);
            await Step("V11-带按钮问的那张", () => NoticeHost.PinQuestion(new NoticeQuestion(
                "「记事本」在问你", "要推送到主分支吗？", "git push origin main", "回答会交还给「记事本」", new[] { "允许", "拒绝" },
                new NoticeSource("记事本", Path.Combine(Environment.SystemDirectory, "notepad.exe")), _ => { }, () => { }, () => { })), 1800);
            await Step("V12-答完收起", () => { NoticeHost.UnpinQuestion(); NoticeHost.EndActivity("probe-work"); }, 1000);
            // 复查改的（PLAN-v67 §8）：换回挂着的提醒不闪、合回一行多出来的是淡掉的、收到一半来新的接着弹、内容进出带模糊
            await Step("V13-挂着提醒", () => NoticeHost.Pin("喝水", "10:30 的提醒，说明长一点，停上去才看得全", NoticeHost.Unpin,
                new NoticeAction("知道了", () => { }), new NoticeAction("稍后", () => { })), 1100);
            await Step("V14-提醒挂着时来一条", () => NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Success), 1000);
            await Step("V15-那条收起，原地换回提醒", NoticeHost.HideForProbe, 1000);
            await Step("V16-停上去长出说明", NoticeHost.ExpandForProbe, 900);
            await Step("V17-离开，说明淡掉", NoticeHost.CollapseForProbe, 900);
            await Step("V18-撤下，退到一半来新的", () => _ = InterruptAsync(), 1500);
            await Step("V19-停上去，一行和卡片交叉淡变", NoticeHost.ExpandForProbe, 900);
            await Step("V20-收掉", NoticeHost.HideForProbe, 900);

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

    /// <summary>
    /// 识字慢时的「识别中…」：每种情形从开始认到提示收干净，每 20 ms 记一次露着哪一条、有没有被盖住（变了才写）；抓到的帧每种拼一张图，
    /// 挑开始、0.3 秒后、缩到两边、换成结果前后那几帧。一种单独抓一段：一直抓着的话，呼吸的图标让每帧都存，几十秒就是几个 G。
    /// 「空闲时也显示」照新装的开着。头两种是真的引擎，后面几种拿等一会儿代替。
    /// </summary>
    private static async Task SlowReadsAsync(RectInt32 area, IntPtr ground, string directory, StringBuilder report)
    {
        var island = Environment.GetEnvironmentVariable("KITTY_NOTICE_ISLAND") != "0";
        (SettingsService.Current.Features ??= new Dictionary<string, bool>())[Features.Key(Feature.Island)] = island;
        SettingsService.Current.IslandAlwaysShown = Environment.GetEnvironmentVariable("KITTY_NOTICE_IDLE") != "0";
        NoticeHost.ActivitySettingsChangedForProbe();
        var dense = OcrProbe.DrawDense();
        var small = OcrProbe.DrawSample(640, 180);
        await OcrService.RecognizeAsync(small.Bgra, small.Width, small.Height);
        await Task.Delay(600);
        static double Now() => System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        static void Copied((string Text, IReadOnlyList<OcrLine> Lines) read)
            => TextProofWindow.NotifyCopied(read.Text, Task.FromResult<byte[]?>(null), 1, 1, read.Lines);
        static async Task<(string, IReadOnlyList<OcrLine>)> Wait(int milliseconds, bool fails = false)
        {
            await Task.Delay(milliseconds);
            return fails ? throw new InvalidOperationException("probe") : ("认出来的一句话", Array.Empty<OcrLine>());
        }

        async Task Case(string name, Func<Task<(string, IReadOnlyList<OcrLine>)>> work, Action<(string, IReadOnlyList<OcrLine>)> finish, CancellationToken token = default)
        {
            using var strip = ScreenStrip.Start(area);
            await Task.Delay(200);
            var seen = new List<(double At, string What)>();
            var from = Now();
            var over = false;
            var done = 0.0;
            async Task RunAsync()
            {
                try
                {
                    var read = await OcrService.SayIfSlowAsync(work(), token);
                    done = Now();
                    finish(read);
                }
                catch (InvalidOperationException)
                {
                    done = Now();
                    OcrService.ShowFailed();
                }

                over = true;
            }

            var running = RunAsync();
            var stall = 0.0;
            var tick = Now();
            // 收干净、再等 0.6 秒才算完；最多 40 秒（一直不收就看得出来）
            for (var idle = 0.0; Now() - from < 40_000 && !(over && idle > 600);)
            {
                var (title, tucked, covered) = NoticeHost.ShowingForProbe(ground);
                var what = title.Length == 0 ? string.Empty : $"{(tucked ? "缩在两边" : "露着")}「{title}」{(covered ? "（被盖住）" : string.Empty)}";
                if (seen.Count == 0 || seen[^1].What != what)
                {
                    seen.Add((Now(), what));
                }

                idle = what.Length == 0 && over ? Now() - seen[^1].At : 0;
                await Task.Delay(20);
                stall = Math.Max(stall, Now() - tick);
                tick = Now();
            }

            await running;
            var frames = await strip.StopAsync();
            report.Append($"## {name}\n\n认了 {done - from:0} ms，UI 线程最长一次卡了 {stall:0} ms，抓到 {frames.Count} 帧。露着的（从开始认算起）：\n\n");
            foreach (var (at, what) in seen)
            {
                report.Append($"- {at - from:0} ms {(what.Length == 0 ? "没有" : what)}\n");
            }

            report.Append('\n');
            // 每个时刻屏上的样子 = 它之前最后合成的那一帧（不动就没有新帧）
            var length = done - from;
            var picks = new[] { 100, 350, 450, 700, 2000, 3150, 3400, 4000, length - 50, length + 60, length + 150, length + 400 }
                .Where(at => at <= length + 400).Distinct().Order()
                .Select(at => frames.LastOrDefault(frame => frame.Shown <= from + at)).OfType<ScreenStrip.Frame>().ToList();
            await ScreenStrip.SaveSheetAsync(Path.Combine(directory, name.Replace(' ', '-') + ".png"), picks, strip.Width, strip.Height, 4);
        }

        await Case("R1-整屏密字", () => OcrService.RecognizeAsync(dense.Bgra, dense.Width, dense.Height), Copied);
        await Case("R2-小图", () => OcrService.RecognizeAsync(small.Bgra, small.Width, small.Height), Copied);
        await Case("R3-0.4 秒，拷贝", () => Wait(400), Copied);
        await Case("R4-0.4 秒，交给翻译浮窗", () => Wait(400), _ => OcrService.HideSlowNotice());
        await Case("R5-0.6 秒，交给翻译浮窗", () => Wait(600), _ => OcrService.HideSlowNotice());
        await Case("R6-4.5 秒，交给翻译浮窗", () => Wait(4500), _ => OcrService.HideSlowNotice());
        await Case("R7-1.5 秒，没有字", () => Wait(1500), _ => NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning));

        // 缩到两边以后别处来了一条：那条走了要再出来（不能认到一半就没了）
        async Task<(string, IReadOnlyList<OcrLine>)> Interrupted()
        {
            await Task.Delay(4200);
            NoticeHost.Show("图片已保存", "桌面", NoticeTone.Success);
            return await Wait(5000);
        }

        await Case("R8-认到一半来了别的提示", Interrupted, Copied);
        await Case("R9-4.5 秒，失败", () => Wait(4500, fails: true), _ => { });
        using var cancel = new CancellationTokenSource();
        // 同产品里：取消是在 UI 线程上点的（带时限的 CTS 在线程池上叫，碰不了控件）
        async Task<(string, IReadOnlyList<OcrLine>)> Cancelled()
        {
            await Task.Delay(2000);
            cancel.Cancel();
            return await Wait(1000);
        }

        await Case("R10-认到 2 秒取消", Cancelled, _ => { }, cancel.Token);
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

    /// <summary>撤下提醒，退场走到一半（150 毫秒）来一条新的：形体应该从眼下的大小接着弹，不闪。</summary>
    private static async Task InterruptAsync()
    {
        NoticeHost.Unpin();
        await Task.Delay(150);
        NoticeHost.Show("图片已保存", "桌面", NoticeTone.Success, new NoticeAction("打开", () => { }, Opens: true));
    }

    /// <summary>别的程序挂上来的一件事（V7 起）。</summary>
    private static void Work(double fraction)
        => NoticeHost.SetActivity(new CapsuleActivity("probe-work", CapsuleActivityKind.External, "正在备份", Glyphs.More)
        {
            Detail = "3 / 4", Reading = CapsuleReading.Of(fraction), Fraction = fraction,
            Source = new NoticeSource("记事本", Path.Combine(Environment.SystemDirectory, "notepad.exe")), Mute = () => { },
        });

    private static void Play(string title, ImageSource cover)
        => NoticeHost.SetActivity(new CapsuleActivity("probe-media", CapsuleActivityKind.Media, title, NoticeHost.MusicGlyph)
        {
            Detail = "艺人 · 播放器",
            Media = new CapsuleMedia(
                new MediaSnapshot
                {
                    Title = title, Artist = "艺人", App = "播放器", Duration = 240, Elapsed = 65, Timestamp = DateTime.UtcNow, Rate = 1,
                    IsPlaying = true, CanPrevious = true, CanNext = true, CanSeek = true, CanToggle = true,
                },
                cover, Theme.Argb(255, 255, 159, 10), _ => { }, _ => { }),
        });

    /// <summary>假封面：左半边亮、右半边暗，翻面时看得出转到哪了。</summary>
    private static WriteableBitmap Cover(uint left, uint right)
    {
        const int side = 104;
        var bytes = new byte[side * side * 4];
        for (var index = 0; index < side * side; index++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(index * 4), index % side < side / 2 ? left : right);
        }

        var image = new WriteableBitmap(side, side);
        using var stream = image.PixelBuffer.AsStream();
        stream.Write(bytes);
        return image;
    }
}
