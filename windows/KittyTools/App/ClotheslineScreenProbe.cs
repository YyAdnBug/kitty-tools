// 晾衣绳在屏上的逐帧自检（2026-12-12 用户真机测 0.6.0：出现时图片外面多一圈框、过一会儿才消失；截完图挂上去那一下的动画不对）：
// `--clothesline-screen-test=<目录>`，只在测试档。屏幕顶上左右两头各铺一块自己的纯色底板（晾衣绳从两头往中间挂），
// 自己画的两张假截图依次挂上去：① 横的一张（绳子从顶上掉下来、这张摆一下）；等它收起，② 竖的一张（两张一起掉下来、新的那张摆一下）；
// 再收起后 ③ 按快捷键那样叫出来（不挂新的）；然后取下全部，④ 截完图从底板里一块横的选区飞上来（落在左边）、⑤ 再从右边底板里一块竖的选区飞上来
// （2026-12-15 照 mac 飞，飞行卡片 ShotToss 每帧在哪也记下）；⑥ 换成角落缩略图，右下角一块底板里的选区飞到角落那张卡（隐身 → 落到了显形）。抓屏只读两块底板（ScreenStrip，不存整屏），每帧存进 frames\，
// report.md 里逐帧记底板上和底板颜色差得多的那一块的外框、每张卡窗口实际多大（DWM 画的那一圈，DWMWA_EXTENDED_FRAME_BOUNDS；
// 连看不见的边的窗口、客户区）和该多大、是不是正在摆（画在分层窗口里转）。
// 窗口自己的抓图看不到 DWM 给窗口的出场动画、窗口大小和内容对不上的那几帧，这里看得到。跑完就退。
// KITTY_APP_THEME=dark|light 换深浅，KITTY_REDUCED_MOTION=1 看关了动画效果。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Storage.Streams;
using Windows.UI;

namespace KittyTools;

internal static partial class ClotheslineScreenProbe
{
    public const string ArgumentPrefix = "--clothesline-screen-test";

    /// <summary>底板的颜色（和卡片、绳子、夹子都差得远）。</summary>
    private static readonly (byte R, byte G, byte B) Ground = (40, 150, 90);

    /// <summary>每块底板多宽（DIP）：一边挂一张卡（最宽 180）离屏幕边 44，再给阴影、外框留地方；多高（DIP）：④⑤ 起飞的选区也在底板里。</summary>
    private const double StripDip = 420;

    private const double TallDip = 600;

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
        return Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-clothesline-screen") : path);
    }

    /// <summary>每一帧时（UI 线程的 Rendering）每张卡的窗口：DWM 画的那一圈（物理像素）、该多大、露没露着。</summary>
    private sealed record Sample(
        double Ms, List<(string Id, WinRect Frame, WinRect Window, WinRect Client, int WantedWidth, int WantedHeight, bool Visible, bool Turning,
            ClotheslineLayerCard? Drawn)> Cards, WinRect Toss, WinRect Corner, bool CornerCloaked);

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var frames = Path.Combine(directory, "frames");
        Directory.CreateDirectory(frames);
        var report = new StringBuilder(
            "# 晾衣绳在屏上的逐帧\n\n外框 = 底板那块里和底板颜色差得多的像素（只算成片的：一列 / 一行至少 12 个，绳子那几像素粗的线不算）的范围" +
            "（底板里的物理像素，左,上,右,下）。卡片窗口 = DWM 画的那一圈（DWMWA_EXTENDED_FRAME_BOUNDS，换成底板里的坐标）、整扇窗口和客户区多大／卡片该多大。" +
            "（摆）= 这张正画在分层窗口里转。直框 = 正在转、窗口前后一帧都没挪的卡，它窗口矩形最外一圈像素里、落在转过的那张卡外面（多留 2 DIP）、颜色像 DWM 细边的有几个（转着的快照外面露出来的那圈直的框；没转的、正掉 / 正收的不算）。\n\n");
        var exitCode = 1;
        var backdrops = new List<Window>();
        // 时刻都用 QPC（毫秒）：抓到的帧带着系统合成它的时刻（ScreenStrip.Frame.Shown），到手要晚几帧，按到手的时刻对会对错
        static double Clock() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
        var samples = new List<Sample>();
        EventHandler<object> sampler = (_, _) => samples.Add(new Sample(Clock(), Clothesline.CardsForProbe
            .Select(card => (card.Id, VisibleFrame(card.Hwnd), WindowRect(card.Hwnd), ClientRect(card.Hwnd), card.Width, card.Height,
                IsWindowVisible(card.Hwnd), card.Turning, card.Drawn))
            .ToList(), ShotToss.HandleForProbe != IntPtr.Zero ? WindowRect(ShotToss.HandleForProbe) : default,
            ScreenshotCard.HandleForProbe != IntPtr.Zero ? WindowRect(ScreenshotCard.HandleForProbe) : default,
            ScreenshotCard.HandleForProbe != IntPtr.Zero && Cloaked(ScreenshotCard.HandleForProbe)));
        try
        {
            // 卡片设着「谁截图录屏都不进」：自检要抓得到它（同截图自检）
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
            SettingsService.Current.ShotHistory = true;
            SettingsService.Current.ShotPlacement = "clothesline";

            var display = Displays.AtCursor();
            var work = display.Work;
            var scale = display.Scale <= 0 ? 1 : display.Scale;
            var width = (int)Math.Ceiling(StripDip * scale);
            var height = (int)Math.Ceiling((ClotheslineLayout.PanelHeight(work.Width / scale) + 30) * scale);
            var tallHeight = (int)Math.Ceiling(TallDip * scale);
            var strips = new[]
            {
                ("左", new RectInt32(work.Left, work.Top, width, height)),
                ("右", new RectInt32(work.Right - width, work.Top, width, height)),
            };
            var tallLeft = new[] { ("左", new RectInt32(work.Left, work.Top, width, tallHeight)) };
            var tallRight = new[] { ("右", new RectInt32(work.Right - width, work.Top, width, tallHeight)) };
            var corner = new[] { ("角落", new RectInt32(work.Right - width, work.Bottom - tallHeight, width, tallHeight)) };
            foreach (var (_, area) in tallLeft.Concat(tallRight).Concat(corner))
            {
                backdrops.Add(ScreenStrip.ShowBackdrop(area, ColorHelper.FromArgb(255, Ground.R, Ground.G, Ground.B)));
            }

            await Task.Delay(900);
            report.Append($"屏幕缩放 {scale:0.##}，工作区 {work.Left},{work.Top},{work.Right},{work.Bottom}；每块底板 {width} × {tallHeight}（①–③ 只抓上面 {height} 高）。\n\n");
            CompositionTarget.Rendering += sampler;

            var center = (X: work.Left + work.Width / 2, Y: work.Top + work.Height / 2);
            var wide = await SamplePngAsync(1600, 900, Color.FromArgb(255, 0, 120, 212));
            var tall = await SamplePngAsync(760, 1100, Color.FromArgb(255, 216, 59, 1));

            async Task Segment(string name, Action action, int holdMs, IReadOnlyList<(string, RectInt32)>? areas = null)
            {
                var recorders = (areas ?? strips).Select(strip => (strip.Item1, strip.Item2, Strip: ScreenStrip.Start(strip.Item2), Started: Clock())).ToList();
                await Task.Delay(120);
                var at = Clock();
                action();
                await Task.Delay(holdMs);
                foreach (var (side, area, strip, started) in recorders)
                {
                    var part = await strip.StopAsync();
                    var rows = new StringBuilder("| ms | 外框 | 直框 | 飞 | 卡片窗口 |\n|---|---|---|---|---|\n");
                    var (turning, worstRing, framed, extraWidth, extraHeight) = (0, 0, 0, 0, 0);
                    foreach (var frame in part)
                    {
                        var shown = frame.Shown > 0 ? frame.Shown : started + frame.Ms;
                        var ms = shown - at;
                        if (ms < -30)
                        {
                            continue;
                        }

                        await ScreenStrip.SavePngAsync(Path.Combine(frames, $"{name}-{side}-{Math.Round(ms):0000}.png"), frame.Pixels, strip.Width, strip.Height);
                        var index = samples.FindLastIndex(sample => sample.Ms <= shown);
                        var here = index < 0 ? new() : samples[index].Cards
                            .Where(card => card.Visible && card.Window.Right > area.X && card.Window.Left < area.X + area.Width).ToList();
                        var ring = 0;
                        foreach (var card in here)
                        {
                            // 窗口这一帧前后挪过（正往下掉、往上收）就不数：对齐差一帧，窗口矩形就不是屏幕上那一圈了
                            var still = index > 0 && samples[index - 1].Cards.Any(other => other.Id == card.Id && Same(other.Window, card.Window)) &&
                                        (index + 1 >= samples.Count || samples[index + 1].Cards.Any(other => other.Id == card.Id && Same(other.Window, card.Window)));
                            if (card.Turning && still)
                            {
                                turning++;
                                ring += Ring(frame.Pixels, strip.Width, strip.Height, card.Window.Left - area.X, card.Window.Top - area.Y,
                                    card.Window.Right - area.X, card.Window.Bottom - area.Y, (x, y) => card.Drawn is not { } drawn ||
                                        !Covers(drawn, (x + area.X - work.Left) / scale, (y + area.Y - work.Top) / scale));
                            }
                            else if (card.Window.Top >= area.Y)
                            {
                                // 静止、整张露在工作区里：窗口比卡片多出来多少（DWM 的细边和阴影按整扇窗口画）
                                extraWidth = Math.Max(extraWidth, card.Window.Right - card.Window.Left - card.WantedWidth);
                                extraHeight = Math.Max(extraHeight, card.Window.Bottom - card.Window.Top - card.WantedHeight);
                            }
                        }

                        worstRing = Math.Max(worstRing, ring);
                        framed += ring >= 10 ? 1 : 0;
                        var cards = string.Join("；", here.Select(card => $"{(card.Turning ? "（摆）" : string.Empty)}" +
                            $"{card.Frame.Left - area.X},{card.Frame.Top - area.Y},{card.Frame.Right - area.X},{card.Frame.Bottom - area.Y}" +
                            $"（窗口 {card.Window.Right - card.Window.Left}×{card.Window.Bottom - card.Window.Top}，" +
                            $"客户区 {card.Client.Right}×{card.Client.Bottom}）／{card.WantedWidth}×{card.WantedHeight}"));
                        var toss = index < 0 || samples[index].Toss.Right <= samples[index].Toss.Left ? string.Empty
                            : $"{samples[index].Toss.Left - area.X},{samples[index].Toss.Top - area.Y},{samples[index].Toss.Right - area.X},{samples[index].Toss.Bottom - area.Y}";
                        if (index >= 0 && samples[index].Corner.Right > samples[index].Corner.Left)
                        {
                            var card = samples[index].Corner;
                            toss += $"；角落卡{(samples[index].CornerCloaked ? "（隐身）" : string.Empty)} {card.Left - area.X},{card.Top - area.Y},{card.Right - area.X},{card.Bottom - area.Y}";
                        }

                        rows.Append($"| {ms:0} | {Blob(frame.Pixels, strip.Width, strip.Height)} | {ring} | {toss} | {cards} |\n");
                    }

                    report.Append($"## {name}（{side}）\n\n{part.Count} 帧（frames\\{name}-{side}-<ms>.png）。" +
                                  $"静止时窗口比卡片多出 {extraWidth} × {extraHeight}；转着的卡 {turning} 帧次，露出直框（≥ 10 像素）的 {framed} 帧，最多 {worstRing} 像素。\n\n");
                    report.Append(rows).Append('\n');
                    strip.Dispose();
                }
            }

            async Task WaitHidden()
            {
                for (var waited = 0; waited < 6000 && Clothesline.ShownForProbe; waited += 100)
                {
                    await Task.Delay(100);
                }

                await Task.Delay(400);
            }

            await Segment("1-挂上横的", () => Peg(wide, 1600, 900, center), 3200);
            await WaitHidden();
            await Segment("2-挂上竖的", () => Peg(tall, 760, 1100, center), 3200);
            await WaitHidden();
            await Segment("3-叫出来", Clothesline.Toggle, 2200);
            Clothesline.Hide();
            await Task.Delay(400);

            // ④⑤ 截完图从选区飞上来：先取下全部（空绳），选区摆在底板中下部（选区那块在屏幕上是底板的绿，第一帧就是飞行卡片）
            Clothesline.Stop();
            await Task.Delay(300);
            var (wideWidth, wideHeight) = ((int)(320 * scale), (int)(180 * scale));
            var wideFrom = new PixelBounds(work.Left + (int)(70 * scale), work.Top + (int)(380 * scale), 0, 0);
            wideFrom = wideFrom with { Right = wideFrom.Left + wideWidth, Bottom = wideFrom.Top + wideHeight };
            await Segment("4-飞上来横的", () => Peg(wide, 1600, 900, wideFrom), 2400, tallLeft);
            var (tallWidth, tallHeightPixels) = ((int)(152 * scale), (int)(220 * scale));
            var tallFrom = new PixelBounds(work.Right - (int)(260 * scale), work.Top + (int)(340 * scale), 0, 0);
            tallFrom = tallFrom with { Right = tallFrom.Left + tallWidth, Bottom = tallFrom.Top + tallHeightPixels };
            await Segment("5-飞上来竖的", () => Peg(tall, 760, 1100, tallFrom), 2400, tallRight);
            Clothesline.Hide();
            await Task.Delay(400);

            // ⑥ 角落缩略图：选区在右下角那块底板的中上部，飞到右下角那张卡（直接调 ScreenshotCard.Show，不响快门声）
            Clothesline.Stop();
            SettingsService.Current.ShotPlacement = "card";
            var cornerFrom = new PixelBounds(work.Right - (int)(380 * scale), work.Bottom - (int)(560 * scale), 0, 0);
            cornerFrom = cornerFrom with { Right = cornerFrom.Left + wideWidth, Bottom = cornerFrom.Top + wideHeight };
            await Segment("6-飞到角落", () =>
            {
                _ = ShotHistory.RecordAsync(wide, 1600, 900, 1, ShotKind.Shot, frame: cornerFrom);
                ScreenshotCard.Show(wide, cornerFrom);
            }, 1600, corner);
            ScreenshotCard.CloseForProbe();
            SettingsService.Current.ShotPlacement = "clothesline";
            await Task.Delay(400);
            exitCode = 0;
        }
        catch (Exception ex)
        {
            Log.Error("clothesline-screen.failed", ex);
            report.Append($"\n失败：{ex.GetType().Name} {ex.Message}\n");
        }
        finally
        {
            CompositionTarget.Rendering -= sampler;
            File.WriteAllText(Path.Combine(directory, "report.md"), report.ToString());
            Clothesline.Stop();
            foreach (var backdrop in backdrops)
            {
                backdrop.Close();
            }

            Environment.Exit(exitCode);
        }
    }

    /// <summary>照截完图那样：记进截图历史（不等），挂上去（Clothesline 等它记好再挂，或者从选区 frame 飞上来）。</summary>
    private static void Peg(byte[] png, int width, int height, (int X, int Y) center)
        => Peg(png, width, height, new PixelBounds(center.X - width / 4, center.Y - height / 4, center.X + width / 4, center.Y + height / 4));

    private static void Peg(byte[] png, int width, int height, PixelBounds frame)
    {
        _ = ShotHistory.RecordAsync(png, width, height, 1, ShotKind.Shot, frame: frame);
        Log.Info($"clothesline-screen peg={Clothesline.Peg(png, frame)}");
    }

    /// <summary>一张假截图（只有自己画的色块）：浅底、一条标题栏、几行灰条、一块强调色。</summary>
    private static async Task<byte[]> SamplePngAsync(int width, int height, Color accent)
    {
        using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96);
        using (var ds = target.CreateDrawingSession())
        {
            ds.Clear(Color.FromArgb(255, 246, 247, 249));
            ds.FillRectangle(0, 0, width, height * 0.08f, accent);
            for (var row = 0; row < 8; row++)
            {
                ds.FillRoundedRectangle(
                    width * 0.06f, height * (0.16f + row * 0.09f), width * (0.42f + 0.06f * (row % 3)), height * 0.04f, 6, 6,
                    Color.FromArgb(255, 200, 205, 214));
            }

            ds.FillRoundedRectangle(width * 0.62f, height * 0.16f, width * 0.32f, height * 0.3f, 12, 12, accent);
        }

        using var stream = new InMemoryRandomAccessStream();
        await target.SaveAsync(stream, CanvasBitmapFileFormat.Png);
        var bytes = new byte[stream.Size];
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size);
        reader.ReadBytes(bytes);
        return bytes;
    }

    /// <summary>
    /// 窗口矩形最外一圈（底板里的坐标）里像 DWM 细边的像素有几个：比底板红得多（细边是灰的，盖在绿底上 R 抬到 55 以上）、
    /// 又不是卡片的浅色（R ≤ 140）、绿不过亮（≤ 160：卡片边缘的抗锯齿）；快照的投影、绳子都更暗，不算。
    /// </summary>
    private static int Ring(byte[] bgra, int width, int height, int left, int top, int right, int bottom, Func<int, int, bool> outside)
    {
        var count = 0;
        void Check(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height || !outside(x, y))
            {
                return;
            }

            var index = (y * width + x) * 4;
            var (red, green) = (bgra[index + 2], bgra[index + 1]);
            if (red is >= 55 and <= 140 && green <= 160)
            {
                count++;
            }
        }

        for (var x = left; x < right; x++)
        {
            Check(x, top);
            Check(x, bottom - 1);
        }

        for (var y = top + 1; y < bottom - 1; y++)
        {
            Check(left, y);
            Check(right - 1, y);
        }

        return count;
    }

    /// <summary>这一点（DIP，原点 = 工作区左上）在不在分层窗口里转着画的那张卡上（四周多算 2 DIP：快照自己的细边、抗锯齿）。</summary>
    private static bool Covers(ClotheslineLayerCard card, double x, double y)
    {
        const double margin = 2;
        var (sin, cos) = Math.SinCos(card.Angle);
        var (dx, dy) = (x - card.PivotX, y - card.PivotY);
        var (ux, uy) = (card.PivotX + dx * cos + dy * sin, card.PivotY - dx * sin + dy * cos);
        return ux >= card.Rect.X - margin && ux <= card.Rect.Right + margin && uy >= card.Rect.Y - margin && uy <= card.Rect.Bottom + margin;
    }

    /// <summary>成片的、和底板颜色差得多的那一块的范围：先挑至少 12 个这种像素的列，再在这些列里挑至少 12 个的行（绳子只有几像素粗，不算）。</summary>
    private static string Blob(byte[] bgra, int width, int height)
    {
        bool Off(int x, int y)
        {
            var index = (y * width + x) * 4;
            return Math.Abs(bgra[index + 2] - Ground.R) + Math.Abs(bgra[index + 1] - Ground.G) + Math.Abs(bgra[index] - Ground.B) > 24;
        }

        var columns = Enumerable.Range(0, width).Where(x => Enumerable.Range(0, height).Count(y => Off(x, y)) >= 12).ToList();
        if (columns.Count == 0)
        {
            return "—";
        }

        var (left, right) = (columns.Min(), columns.Max());
        var rows = Enumerable.Range(0, height).Where(y => Enumerable.Range(left, right - left + 1).Count(x => Off(x, y)) >= 12).ToList();
        return rows.Count == 0 ? "—" : $"{left},{rows.Min()},{right},{rows.Max()}";
    }

    private static WinRect VisibleFrame(IntPtr hwnd)
        => DwmGetWindowAttribute(hwnd, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out var rect, Marshal.SizeOf<WinRect>()) == 0 ? rect : default;

    private static bool Same(WinRect a, WinRect b) => a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

    private static bool Cloaked(IntPtr hwnd)
        => DwmGetWindowAttributeInt(hwnd, 14 /* DWMWA_CLOAKED */, out var cloaked, sizeof(int)) == 0 && cloaked != 0;

    private static WinRect WindowRect(IntPtr hwnd) => GetWindowRect(hwnd, out var rect) ? rect : default;

    private static WinRect ClientRect(IntPtr hwnd) => GetClientRect(hwnd, out var rect) ? rect : default;

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out WinRect value, int size);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static partial int DwmGetWindowAttributeInt(IntPtr hwnd, int attribute, out int value, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hwnd, out WinRect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr hwnd, out WinRect rect);
}
