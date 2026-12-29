// 自检档（Debug，或 Release 带 KITTY_PROBE_PROFILE）：`--capture-probe=cursor|icons|icons-crash|hdr|hdr-content|hdr-record|hdr-record-switch|hdr-at:x,y;…|wallpaper|blink`，只写日志（grep `capture-probe`），
// 不存任何屏幕内容（冻结帧里是用户桌面上的东西）。
// cursor：同一时刻带 / 不带指针各截一次，比出两帧不一样的像素框在哪、多大（应当只在指针那一小块）；
// icons：藏起桌面图标前后、放手以后，图标列表窗口可见不可见，各截一次比出变了多少像素；
// （这两样和截图走同一条路：屏开着 HDR 时抓的是 HdrCapture 那一路。）
// icons-crash：藏起来以后不放手直接结束进程（模拟闪退），下次启动看日志里有没有 desktop-icons.recovered。
// hdr（2026-12-08 HDR 过曝）：每块屏 BitBlt 和 HdrCapture 各截一次，记两边用时、逐像素差多少、平均亮度，
// 再从两边都没截到顶的像素反推 BitBlt 那边被放大了几倍（和系统报的 SDR 白比）；长截图那一路开着连读几次的用时。
// hdr-content：屏幕左上角开一扇不抢焦点的小窗（约 5 秒），用 16 位浮点交换链画六块已知亮度的色块（中灰、SDR 白、两倍白、
// 比白亮四倍的橙和天蓝、白以内的暗橙），BitBlt、WGC 8 位、HdrCapture 各抓一次，记每块中心的颜色和按 HdrToneMap 算的期望值。
// hdr-at:x,y;x,y：屏上这几个点（物理像素）BitBlt 和冻结帧各截到什么颜色——拿真的 HDR 内容（浏览器里的 HDR 图）核时用。
// hdr-content 还会在第一块色块上盖一扇录屏用的那种浮层（分层窗口），连拍五次：录屏那条拍得到它，冻结帧、长截图拍不到（让开以后才开 HdrCapture）。
// 没开 HDR 的屏加 KITTY_HDR_FORCE=1 也走 HdrCapture（SDR 白当 1）：平均亮度一样、倍数 1.00；差的约 2% 在半透明（任务栏亚克力）
// 和抗锯齿的边上——WGC 的浮点帧按线性光混色，SDR 屏的 8 位合成按 gamma 混（真开着 HDR 时屏幕本身就是线性混的，浮点帧才是对的）。
// 2026-12-08 真开 HDR（SDR 白 3.5 倍）：hdr 里普通窗口 BitBlt / WGC 8 位 / HdrCapture 三家平均亮度一样；hdr-content 里 BitBlt 和
// WGC 8 位把中灰 128 截成 225、暗橙截成浅黄、亮色全成白，HdrCapture 和窗口截图带阴影六块全对。
// hdr-record、hdr-record-switch：HDR 屏上的录屏（GPU 换算）、录到一半开关 HDR，见 HdrRecordProbe.cs。
// 会让桌面图标消失约半秒。
// wallpaper、blink：第三方壁纸拍不拍得到、三种抓法各花多久、指针闪不闪（issue #121），在 CaptureProbe.Wallpaper.cs。
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class CaptureProbe
{
    public const string ArgumentPrefix = "--capture-probe=";

    public static async Task RunAsync(string mode)
    {
        await Task.Delay(800);
        switch (mode)
        {
            case "cursor":
            {
                var plain = ScreenCapture.CaptureAll(hdr: true);
                var withCursor = ScreenCapture.CaptureAll(withCursor: true, hdr: true);
                Windows.Win32.PInvoke.GetCursorPos(out var at);
                for (var index = 0; index < Math.Min(plain.Count, withCursor.Count); index++)
                {
                    // 只比指针附近 ±64 px：两次截之间屏幕上别处在动（时钟、视频）不算。
                    var screen = plain[index];
                    var near = new PixelBounds(at.X - 64, at.Y - 64, at.X + 64, at.Y + 64);
                    var (count, box) = Diff(screen, withCursor[index], near);
                    Log.Info($"capture-probe cursor screen={index} cursorInside={screen.Bounds.Contains(at.X, at.Y)} " +
                             $"changedNear={count} box={box} cursor={at.X - screen.Bounds.Left},{at.Y - screen.Bounds.Top}");
                }

                break;
            }

            case "icons":
            {
                var before = ScreenCapture.CaptureAll(hdr: true);
                var visibleBefore = DesktopIcons.FolderViewVisibleForProbe();
                List<FrozenScreen> during;
                bool? visibleDuring;
                using (DesktopIcons.Hide())
                {
                    visibleDuring = DesktopIcons.FolderViewVisibleForProbe();
                    during = ScreenCapture.CaptureAll(hdr: true);
                }

                var visibleAfter = DesktopIcons.FolderViewVisibleForProbe();
                await Task.Delay(300);
                var after = ScreenCapture.CaptureAll(hdr: true);
                for (var index = 0; index < before.Count; index++)
                {
                    Log.Info($"capture-probe icons screen={index} hiddenChanged={Diff(before[index], during[index]).Count} " +
                             $"restoredChanged={Diff(before[index], after[index]).Count}");
                }

                Log.Info($"capture-probe icons visible before={visibleBefore} during={visibleDuring} after={visibleAfter} " +
                         $"marker={File.Exists(Path.Combine(Paths.DataDirectory, "desktop-icons-hidden"))}");
                break;
            }

            case "hdr":
            {
                for (var round = 0; round < 2; round++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var plain = ScreenCapture.CaptureAll();
                    var gdiMs = watch.Elapsed.TotalMilliseconds;
                    watch.Restart();
                    var mapped = ScreenCapture.CaptureAll(hdr: true);
                    var hdrMs = watch.Elapsed.TotalMilliseconds;
                    var again = ScreenCapture.CaptureAll();
                    Log.Info($"capture-probe hdr round={round} gdi={gdiMs:F1}ms hdr={hdrMs:F1}ms screens={plain.Count}/{mapped.Count}");
                    for (var index = 0; index < Math.Min(plain.Count, again.Count); index++)
                    {
                        // 两次 BitBlt 自己比：差的地方是两次之间在动的（拿来认 BitBlt 和 HdrCapture 的差是不是同一处）
                        Log.Info($"capture-probe hdr gdi-vs-gdi screen={index} " + Compare(plain[index].Bgra, again[index].Bgra, plain[index].Width));
                    }

                    for (var index = 0; index < Math.Min(plain.Count, mapped.Count); index++)
                    {
                        var screen = plain[index];
                        var white = HdrCapture.WhiteScaleAt(screen.Bounds.Left + screen.Width / 2, screen.Bounds.Top + screen.Height / 2);
                        Log.Info($"capture-probe hdr screen={index} {screen.Width}x{screen.Height} white={white?.ToString("F2") ?? "sdr"} " +
                                 Compare(screen.Bgra, mapped[index].Bgra, screen.Width));
                    }
                }

                // WGC 的 8 位读法（窗口截图带阴影、录屏原来就这么抓）：和 BitBlt 比亮不亮
                foreach (var screen in ScreenCapture.CaptureAll())
                {
                    IntPtr monitor = Windows.Win32.PInvoke.MonitorFromPoint(
                        new System.Drawing.Point(screen.Bounds.Left + screen.Width / 2, screen.Bounds.Top + screen.Height / 2),
                        Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
                    var eight = await Wgc8Async(monitor, screen.Width, screen.Height);
                    Log.Info($"capture-probe hdr wgc8-vs-gdi screen={screen.Index} " +
                             (eight is null ? "no frame" : Compare(screen.Bgra, eight, screen.Width)));
                }

                // 连着截 15 次（每次建、关一个 D3D 设备和一路 WGC），收一次垃圾，看内存回不回去
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                var process = System.Diagnostics.Process.GetCurrentProcess();
                for (var batch = 0; batch < 6; batch++)
                {
                    process.Refresh();
                    var before = process.PrivateMemorySize64;
                    for (var shot = 0; shot < 15; shot++)
                    {
                        _ = ScreenCapture.CaptureAll(hdr: true);
                    }

                    process.Refresh();
                    var during = process.PrivateMemorySize64;
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    await Task.Delay(500);
                    process.Refresh();
                    Log.Info($"capture-probe hdr repeat=15 batch={batch} private before={before >> 20}MB after15={during >> 20}MB " +
                             $"afterGc={process.PrivateMemorySize64 >> 20}MB");
                }

                // 长截图：一路开着，选区读几次（第一次含等第一帧）
                var area = ScreenCapture.Monitors().FirstOrDefault().Bounds;
                var rect = new PixelBounds(area.Left + area.Width / 4, area.Top + area.Height / 4,
                    area.Left + area.Width * 3 / 4, area.Top + area.Height * 3 / 4);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                using (var stream = HdrCapture.OpenAt(rect))
                {
                    var openMs = clock.Elapsed.TotalMilliseconds;
                    var reads = new List<string>();
                    for (var read = 0; read < 5 && stream is not null; read++)
                    {
                        clock.Restart();
                        var ok = stream.Read(rect) is not null;
                        reads.Add($"{clock.Elapsed.TotalMilliseconds:F1}{(ok ? "" : "!")}");
                        await Task.Delay(50);
                    }

                    Log.Info($"capture-probe hdr stream {rect.Width}x{rect.Height} opened={stream is not null} open={openMs:F1}ms " +
                             $"reads={string.Join(",", reads)}");
                }

                break;
            }

            case "hdr-content":
            {
                var area = new PixelBounds(40, 40, 40 + 720, 40 + 160);
                var white = HdrCapture.WhiteScaleAt(area.Left + 10, area.Top + 10) ?? 1f;
                var colors = HdrPatches;
                var (window, chain, scale) = await PatchWindowAsync(area, white);
                using var chainScope = chain;
                await Task.Delay(700);
                var gdi = ScreenCapture.CaptureRegion(area);
                IntPtr monitor = Windows.Win32.PInvoke.MonitorFromPoint(
                    new System.Drawing.Point(area.Left + 10, area.Top + 10), Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
                var monitorBounds = ScreenCapture.Monitors().First(item => item.Bounds.Contains(area.Left, area.Top)).Bounds;
                var eight = await Wgc8Async(monitor, monitorBounds.Width, monitorBounds.Height);
                byte[]? mapped;
                using (var hdr = HdrCapture.OpenAt(area))
                {
                    mapped = hdr?.Read(area);
                }

                // 单击窗口截图带阴影那条（WindowShadowShot）：出的 PNG 四周留了阴影的边，色块从边里面开始
                byte[]? shadowed = null;
                var margin = (int)Math.Round(32 * scale);
                if (await WindowShadowShot.CaptureAsync(WinRT.Interop.WindowNative.GetWindowHandle(window), scale) is { } png)
                {
                    using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                    await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(png));
                    stream.Seek(0);
                    var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
                    using var bitmap = await decoder.GetSoftwareBitmapAsync(
                        Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Straight);
                    var full = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                    bitmap.CopyToBuffer(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(full));
                    shadowed = new byte[area.Width * area.Height * 4];
                    for (var row = 0; row < area.Height && margin + row < bitmap.PixelHeight; row++)
                    {
                        Buffer.BlockCopy(full, ((margin + row) * bitmap.PixelWidth + margin) * 4, shadowed, row * area.Width * 4,
                            Math.Min(area.Width, bitmap.PixelWidth - margin) * 4);
                    }
                }

                // 按截图快捷键走的那条（整屏冻结帧）
                FrozenScreen? Frozen(bool recording = false) => ScreenCapture.CaptureAll(recording: recording, hdr: true)
                    .FirstOrDefault(item => item.Bounds.Contains(area.Left, area.Top));
                string At(FrozenScreen? screen, int patch)
                {
                    if (screen is null)
                    {
                        return "-";
                    }

                    var (r, g, b) = screen.ColorAt(
                        area.Left - screen.Bounds.Left + (int)((patch + 0.5) * area.Width / colors.Length), area.Top - screen.Bounds.Top + area.Height / 2);
                    return $"{r},{g},{b}";
                }

                var frozen = Frozen();

                // 录屏时盖在屏上的浮层（分层窗口，点按圈那种）压住第一块色块：录屏那条拍得到它（说明真盖上了），冻结帧、长截图拍不到。连着几次，看先后有没有赶上
                var layer = new LayeredLayer();
                var cover = new Core.PixelRect(area.Left, area.Top, area.Width / colors.Length, area.Height);
                layer.Paint(cover, cover, "cover", ds => ds.Clear(Windows.UI.Color.FromArgb(255, 255, 0, 255)));
                var covered = new List<string>();
                for (var round = 0; round < 5; round++)
                {
                    CaptureCover.Show();
                    await Task.Delay(200);
                    var shown = At(Frozen(recording: true), 0);
                    var still = At(Frozen(), 0);
                    await Task.Delay(200);
                    ScreenCapture.MakeWay(area);
                    byte[]? band;
                    using (var stream = HdrCapture.OpenAt(area))
                    {
                        band = stream is null ? ScreenCapture.CaptureRegion(area) : stream.Read(area);
                    }

                    covered.Add($"{shown}/{still}/{Rgb(band, (area.Height / 2 * area.Width + area.Width / colors.Length / 2) * 4)}");
                }

                CaptureCover.Show();
                layer.Close();
                window.Close();
                Log.Info("capture-probe hdr-content cover recording/frozen/scroll " + string.Join(' ', covered));
                Log.Info($"capture-probe hdr-content white={white:F2} scale={scale:F2}");
                for (var index = 0; index < colors.Length; index++)
                {
                    var x = (int)((index + 0.5) * area.Width / colors.Length);
                    var y = area.Height / 2;
                    var expected = ExpectedPatch(index, white);
                    Log.Info($"capture-probe hdr-content patch={index} expected={Rgb(expected, 0)} gdi={Rgb(gdi, (y * area.Width + x) * 4)} " +
                             $"wgc8={Rgb(eight, ((area.Top + y - monitorBounds.Top) * monitorBounds.Width + area.Left + x - monitorBounds.Left) * 4)} " +
                             $"hdr={Rgb(mapped, (y * area.Width + x) * 4)} frozen={At(frozen, index)} shadowShot={Rgb(shadowed, (y * area.Width + x) * 4)}");
                }

                break;
            }

            // 屏上几个点的颜色：旧读法和按截图快捷键走的那条各是多少（屏幕物理像素，「hdr-at:x,y;x,y」）
            case var points when points.StartsWith("hdr-at:", StringComparison.Ordinal):
            {
                var plain = ScreenCapture.CaptureAll();
                var frozen = ScreenCapture.CaptureAll(hdr: true);
                foreach (var point in points["hdr-at:".Length..].Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = point.Split(',');
                    var (x, y) = (int.Parse(parts[0]), int.Parse(parts[1]));
                    string At(List<FrozenScreen> screens) => screens.FirstOrDefault(item => item.Bounds.Contains(x, y)) is { } screen
                        ? screen.HexAt(x - screen.Bounds.Left, y - screen.Bounds.Top)
                        : "-";
                    Log.Info($"capture-probe hdr-at {x},{y} white={HdrCapture.WhiteScaleAt(x, y)?.ToString("F2") ?? "sdr"} gdi={At(plain)} frozen={At(frozen)}");
                }

                break;
            }

            case "hdr-record":
                await HdrRecordProbe.RunAsync();
                break;

            case "hdr-record-switch":
                await HdrRecordProbe.SwitchAsync();
                break;

            case "icons-crash":
                _ = DesktopIcons.Hide();
                Log.Info($"capture-probe icons-crash visible={DesktopIcons.FolderViewVisibleForProbe()}");
                Environment.Exit(9);
                return;

            case "wallpaper":
                await WallpaperAsync();
                break;

            case "blink":
                await BlinkAsync();
                break;
        }

        Environment.Exit(0);
    }

    internal static string Rgb(byte[]? bgra, int offset)
        => bgra is null || offset < 0 || offset + 2 >= bgra.Length ? "-" : $"{bgra[offset + 2]},{bgra[offset + 1]},{bgra[offset]}";

    /// <summary>hdr-content / hdr-record 的六块色块（以 SDR 白为 1）：中灰、SDR 白、两倍白、比白亮四倍的橙和天蓝、白以内的暗橙。</summary>
    internal static readonly System.Numerics.Vector3[] HdrPatches =
    {
        new(Core.HdrToneMap.Decode(128)),
        new(1f),
        new(2f),
        new(4f, 2f, 0.5f),
        new(0.5f, 1.5f, 4f),
        new(0.9f, 0.3f, 0.1f),
    };

    /// <summary>第 index 块色块按 HdrToneMap 换算出来该是什么（BGRA）。</summary>
    internal static byte[] ExpectedPatch(int index, float white)
    {
        var color = HdrPatches[index] * white;
        var expected = new byte[4];
        Core.HdrToneMap.ConvertRow(new[] { (Half)color.X, (Half)color.Y, (Half)color.Z, (Half)1f }, white, expected);
        return expected;
    }

    /// <summary>
    /// 在 area（物理像素）开一扇不抢焦点、置顶、没边框的窗，用 16 位浮点交换链画一排色块（HdrPatches × white，scRGB）。
    /// 调用方用完关窗、释放交换链。
    /// </summary>
    internal static async Task<(Microsoft.UI.Xaml.Window Window, Microsoft.Graphics.Canvas.CanvasSwapChain Chain, double Scale)> PatchWindowAsync(
        PixelBounds area, float white)
    {
        var panel = new Microsoft.Graphics.Canvas.UI.Xaml.CanvasSwapChainPanel();
        var window = new Microsoft.UI.Xaml.Window { Title = Paths.ProductName + " HDR patches", Content = panel };
        if (window.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = true;
        }

        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.Left, area.Top, area.Width, area.Height));
        window.AppWindow.Show(false);
        await Task.Delay(400);
        var scale = panel.XamlRoot?.RasterizationScale ?? 1.0;
        var device = Microsoft.Graphics.Canvas.CanvasDevice.GetSharedDevice();
        var chain = new Microsoft.Graphics.Canvas.CanvasSwapChain(
            device, (float)(area.Width / scale), (float)(area.Height / scale), (float)(96 * scale),
            Windows.Graphics.DirectX.DirectXPixelFormat.R16G16B16A16Float, 2, Microsoft.Graphics.Canvas.CanvasAlphaMode.Ignore);
        panel.SwapChain = chain;
        DrawPatches(chain, white, 0);
        return (window, chain, scale);
    }

    /// <summary>把色块画进交换链、交上去；shift（DIP）让色块往右挪、末尾那块绕回最左（整屏录的时候每帧都变）。</summary>
    internal static void DrawPatches(Microsoft.Graphics.Canvas.CanvasSwapChain chain, float white, float shift)
    {
        var size = chain.Size;
        var cell = (float)(size.Width / HdrPatches.Length);
        using (var ds = chain.CreateDrawingSession(Windows.UI.Color.FromArgb(255, 0, 0, 0)))
        {
            for (var index = 0; index < HdrPatches.Length; index++)
            {
                using var brush = Microsoft.Graphics.Canvas.Brushes.CanvasSolidColorBrush.CreateHdr(
                    ds, new System.Numerics.Vector4(HdrPatches[index] * white, 1f));
                var left = (index * cell + shift) % (float)size.Width;
                ds.FillRectangle(left, 0, cell, (float)size.Height, brush);
                if (left + cell > size.Width)
                {
                    ds.FillRectangle(left - (float)size.Width, 0, cell, (float)size.Height, brush);
                }
            }
        }

        chain.Present();
    }

    /// <summary>整块屏用 WGC 的 B8G8R8A8 抓一帧（原来窗口截图带阴影、录屏的读法）→ BGRA；尺寸对不上、3 秒没帧返回 null。</summary>
    private static async Task<byte[]?> Wgc8Async(IntPtr monitor, int width, int height)
    {
        using var context = D3DContext.Create(out _);
        if (context is null || WgcInterop.ForMonitor(monitor) is not { } item || item.Size.Width != width || item.Size.Height != height)
        {
            return null;
        }

        var arrived = new TaskCompletionSource<Windows.Graphics.Imaging.SoftwareBitmap>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var pool = Windows.Graphics.Capture.Direct3D11CaptureFramePool.CreateFreeThreaded(
            context.WinRt, Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
        pool.FrameArrived += async (sender, _) =>
        {
            try
            {
                using var frame = sender.TryGetNextFrame();
                if (frame is not null && !arrived.Task.IsCompleted)
                {
                    using var surface = frame.Surface;
                    arrived.TrySetResult(await Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromSurfaceAsync(
                        surface, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied));
                }
            }
            catch (Exception ex)
            {
                arrived.TrySetException(ex);
            }
        };
        using var session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        try
        {
            session.IsBorderRequired = false;
        }
        catch
        {
            // Windows 10
        }

        session.StartCapture();
        if (await Task.WhenAny(arrived.Task, Task.Delay(3000)) != arrived.Task)
        {
            return null;
        }

        using var bitmap = await arrived.Task;
        var bytes = new byte[width * height * 4];
        bitmap.CopyToBuffer(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(bytes));
        return bytes;
    }

    /// <summary>
    /// BitBlt 那张和 HdrCapture 那张：通道差超过 1 的像素占多少、最大差、两边平均亮度（0–255）、
    /// 两边都没到顶（HdrCapture 20–200、BitBlt &lt; 250）的像素里 BitBlt 的线性值是 HdrCapture 的几倍（中位数，HDR 开着时应当约等于 SDR 白）。
    /// </summary>
    private static string Compare(byte[] gdi, byte[] hdr, int width)
    {
        if (gdi.Length != hdr.Length || gdi.Length == 0)
        {
            return $"size {gdi.Length}/{hdr.Length}";
        }

        long differ = 0, gdiSum = 0, hdrSum = 0;
        var maxDelta = 0;
        var ratios = new List<float>();
        for (var offset = 0; offset < gdi.Length; offset += 4)
        {
            var delta = 0;
            for (var channel = 0; channel < 3; channel++)
            {
                delta = Math.Max(delta, Math.Abs(gdi[offset + channel] - hdr[offset + channel]));
            }

            maxDelta = Math.Max(maxDelta, delta);
            differ += delta > 1 ? 1 : 0;
            gdiSum += gdi[offset + 1];
            hdrSum += hdr[offset + 1];
            // 每 97 个像素取一个绿通道，够估倍数
            if (offset / 4 % 97 == 0 && hdr[offset + 1] is >= 20 and <= 200 && gdi[offset + 1] < 250)
            {
                ratios.Add(Core.HdrToneMap.Decode(gdi[offset + 1]) / Core.HdrToneMap.Decode(hdr[offset + 1]));
            }
        }

        var pixels = gdi.Length / 4;
        // 差的像素在哪（屏幕分 8 × 8 格，差得多的格子）：两次截之间在动的地方（时钟、正在刷新的窗口）
        var cells = new int[64];
        for (var offset = 0; offset < gdi.Length; offset += 4)
        {
            if (Math.Abs(gdi[offset + 1] - hdr[offset + 1]) > 1 || Math.Abs(gdi[offset + 2] - hdr[offset + 2]) > 1)
            {
                var pixel = offset / 4;
                cells[Math.Min(7, pixel % width * 8 / width) + Math.Min(7, pixel / width * 8 / (pixels / width)) * 8]++;
            }
        }

        var hot = string.Join(" ", cells.Select((count, cell) => (count, cell)).Where(item => item.count > pixels / 64 / 100)
            .OrderByDescending(item => item.count).Take(6).Select(item => $"{item.cell % 8},{item.cell / 8}:{item.count * 6400.0 / pixels:F0}%"));
        ratios.Sort();
        var ratio = ratios.Count > 0 ? ratios[ratios.Count / 2].ToString("F2") : "-";
        return $"differ={differ * 100.0 / pixels:F2}% maxDelta={maxDelta} meanGdi={gdiSum / (double)pixels:F1} " +
               $"meanHdr={hdrSum / (double)pixels:F1} ratio={ratio} samples={ratios.Count} cells={hot}";
    }

    private static (int Count, string Box) Diff(FrozenScreen a, FrozenScreen b, PixelBounds? only = null)
    {
        if (a.Bgra.Length != b.Bgra.Length)
        {
            return (-1, "size");
        }

        var count = 0;
        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var offset = 0; offset < a.Bgra.Length; offset += 4)
        {
            if (a.Bgra[offset] == b.Bgra[offset] && a.Bgra[offset + 1] == b.Bgra[offset + 1] &&
                a.Bgra[offset + 2] == b.Bgra[offset + 2])
            {
                continue;
            }

            var pixel = offset / 4;
            var x = pixel % a.Width;
            var y = pixel / a.Width;
            if (only is { } area && !area.Contains(x + a.Bounds.Left, y + a.Bounds.Top))
            {
                continue;
            }

            count++;
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x);
            bottom = Math.Max(bottom, y);
        }

        return (count, count == 0 ? "-" : $"{left},{top} {right - left + 1}x{bottom - top + 1}");
    }
}
