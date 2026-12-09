// 自检档（Debug，或 Release 带 KITTY_PROBE_PROFILE）：`--shot-perf-probe=<宽x高,宽x高,…>` 量截图遮罩在几块屏时卡不卡（issue #80）。
// 第一块是主屏（真实大小、遮罩真的盖在屏幕上），后面几块按给的大小排在主屏右边——这台机器没有那几块屏，那几扇遮罩摆在屏幕外面：
// 窗口照样建、照样画（UI 线程和 Win2D 的活一样多），只是没有屏幕把它合成出来。冻结帧是合成的灰底色块，不含屏幕内容。
// 不合成输入、不挪真的光标：假光标走遮罩的 ProbePointer（同 PointerMoved 那条路），每帧挪 4 下（约 240 Hz 的鼠标）。
// 几段各 3 秒：idle（不动）、hover-last（最后一块屏上转圈）、hover-0（主屏上转圈）、drag-0（主屏上拖框）、drag-span（从主屏拖到第二块屏）。
// 每段一行日志 shot-probe：帧数和帧间隔（p50 / p95 / 最长、超过 25 ms 的几帧）、UI 线程卡顿（后台每 10 ms 排一个空操作，最长等了多久）、
// UI 线程 / 整个进程每秒用了多少 CPU、分配和 GC（哪一刻收的）、最忙的几个线程从哪个模块起的、每块屏的遮罩画了几次、画的时候 UI 线程花了多少。
// 启动后先等 20 秒（启动后的后台活过去），之后约 20 秒盖着主屏、拿着键盘焦点。KITTY_SHOT_PHASES=hover-0,drag-0 只跑列出的几段。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static partial class ShotPerfProbe
{
    public const string ArgumentPrefix = "--shot-perf-probe=";

    private static long _stallTicks;

    public static async Task RunAsync(string spec)
    {
        // 等启动后的后台活（检查更新、扫应用列表这些，十几秒内陆续跑完）过去再量，不然它们的 GC 会算到截图头上
        await Task.Delay(TimeSpan.FromSeconds(20));
        var screens = Screens(spec);
        Log.Info("shot-probe screens " + string.Join(' ', screens.Select(screen =>
            $"{screen.Bounds.Left},{screen.Bounds.Top},{screen.Width}x{screen.Height}@{screen.Scale:0.##}")));
        if (ScreenshotSession.StartProbe(screens) is not { } session)
        {
            Log.Info("shot-probe busy");
            Environment.Exit(2);
            return;
        }

        var began = session.BeganAt;
        var overlays = session.Overlays;
        for (var wait = 0; wait < 100 && overlays.Any(overlay => overlay.ProbeStats.ShownAt == 0); wait++)
        {
            await Task.Delay(50);
        }

        Log.Info("shot-probe startup " + string.Join(' ', overlays.Select((overlay, index) =>
            $"s{index}={(overlay.ProbeStats.ShownAt == 0 ? -1 : overlay.ProbeStats.ShownAt - began)}ms")));
        await Task.Delay(500);

        var dispatcher = DispatcherQueue.GetForCurrentThread();
        using var stop = new CancellationTokenSource();
        _ = Task.Run(() => WatchAsync(dispatcher, stop.Token));

        var first = screens[0].Bounds;
        var last = screens[^1].Bounds;
        await PhaseAsync("idle", session, null, _ => null);
        if (screens.Count > 1)
        {
            await PhaseAsync("hover-last", session, null, t => Circle(last, t));
        }

        // 在主屏上转完圈键盘就到了主屏（同真的用法：先挪过去再按下），下面两段从主屏按下
        await PhaseAsync("hover-0", session, null, t => Circle(first, t));

        await PhaseAsync("drag-0", session, (first.Left + 300, first.Top + 300), t => Wander(first, t));
        if (screens.Count > 1)
        {
            var second = screens[1].Bounds;
            // 从主屏靠右的地方按下，拖到第二块屏里来回晃（选区跨两块屏）
            await PhaseAsync("drag-span", session, (first.Right - 400, first.Top + 300),
                t => ((int)(second.Left + 200 + 150 * Math.Sin(t * Math.PI * 2)), (int)(second.Top + 500 + 150 * Math.Cos(t * Math.PI * 2))));
        }

        stop.Cancel();
        ScreenshotSession.FinishCurrent();
        await Task.Delay(300);
        Log.Info("shot-probe done");
        Environment.Exit(0);
    }

    /// <summary>主屏真实的范围和缩放，后面几块按 spec 排在它右边（顶对齐、缩放 1）。</summary>
    private static List<FrozenScreen> Screens(string spec)
    {
        var (primary, scale) = ScreenCapture.Monitors().FirstOrDefault(item => item.Bounds.Left == 0 && item.Bounds.Top == 0);
        var result = new List<FrozenScreen> { Frame(0, primary, Math.Max(1, scale)) };
        var left = primary.Right;
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            var size = part.Split('x');
            if (size.Length != 2 || !int.TryParse(size[0], out var width) || !int.TryParse(size[1], out var height))
            {
                continue;
            }

            result.Add(Frame(result.Count, new PixelBounds(left, 0, left + width, height), 1));
            left += width;
        }

        return result;
    }

    /// <summary>灰底上几条横带（不含屏幕内容）。</summary>
    private static FrozenScreen Frame(int index, PixelBounds bounds, double scale)
    {
        var bgra = new byte[bounds.Width * bounds.Height * 4];
        var pixels = MemoryMarshal.Cast<byte, uint>(bgra.AsSpan());
        pixels.Fill(0xFF2B2D33);
        for (var band = 0; band < 6; band++)
        {
            var top = bounds.Height * (band * 2 + 1) / 13;
            pixels.Slice(top * bounds.Width, bounds.Height / 13 * bounds.Width).Fill(band % 2 == 0 ? 0xFF3A3C44u : 0xFFE8E8ECu);
        }

        return new FrozenScreen { Index = index, Bounds = bounds, Scale = scale, Bgra = bgra };
    }

    private static (int X, int Y)? Circle(PixelBounds screen, double t)
        => ((int)(screen.Left + screen.Width / 2 + 300 * Math.Cos(t * Math.PI * 2)),
            (int)(screen.Top + screen.Height / 2 + 300 * Math.Sin(t * Math.PI * 2)));

    private static (int X, int Y)? Wander(PixelBounds screen, double t)
        => ((int)(screen.Left + screen.Width * (0.55 + 0.25 * Math.Sin(t * Math.PI * 2))),
            (int)(screen.Top + screen.Height * (0.55 + 0.25 * Math.Cos(t * Math.PI * 3))));

    /// <summary>
    /// 一段 3 秒：每帧（CompositionTarget.Rendering）把假光标沿 path 挪 4 下，光标所在屏（拖着时按下那块屏）的遮罩收到 PointerMoved；
    /// press 不是 null 时先在那里按下、最后松手。path 给 null = 不动。
    /// </summary>
    private static async Task PhaseAsync(string name, ScreenshotSession session, (int X, int Y)? press, Func<double, (int X, int Y)?> path)
    {
        // 只跑 KITTY_SHOT_PHASES 里列的几段（逗号隔开；没设 = 全跑）
        if (Environment.GetEnvironmentVariable("KITTY_SHOT_PHASES") is { Length: > 0 } only && !only.Split(',').Contains(name))
        {
            return;
        }

        const double seconds = 3;
        const int steps = 4;
        var overlays = session.Overlays;
        SelectionOverlayWindow? dragging = null;
        if (press is { } at)
        {
            Point(overlays, at.X, at.Y, null);
            dragging = Under(overlays, at.X, at.Y);
            dragging?.ProbePress();
        }

        var before = overlays.Select(overlay => overlay.ProbeStats).ToList();
        var intervals = new List<double>();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var lastFrame = 0.0;
        var moves = 0;
        var thread = ThreadCpu();
        var process = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        var threads = Threads();
        var allocated = GC.GetTotalAllocatedBytes();
        var collections = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        Interlocked.Exchange(ref _stallTicks, 0);
        var done = new TaskCompletionSource();
        var lastGen2 = GC.CollectionCount(2);
        var gcAt = new List<int>();
        var uiAllocated = GC.GetAllocatedBytesForCurrentThread();

        void OnRendering(object? sender, object args)
        {
            var now = watch.Elapsed.TotalMilliseconds;
            if (lastFrame > 0)
            {
                intervals.Add(now - lastFrame);
            }

            lastFrame = now;
            var gen2 = GC.CollectionCount(2);
            if (gen2 != lastGen2)
            {
                lastGen2 = gen2;
                gcAt.Add((int)now);
            }

            if (now >= seconds * 1000)
            {
                CompositionTarget.Rendering -= OnRendering;
                done.TrySetResult();
                return;
            }

            for (var step = 0; step < steps; step++)
            {
                if (path((now + step * 16.7 / steps) / 1000) is not { } point)
                {
                    break;
                }

                Point(overlays, point.X, point.Y, dragging ?? Under(overlays, point.X, point.Y));
                moves++;
            }
        }

        CompositionTarget.Rendering += OnRendering;
        await done.Task;
        var elapsed = watch.Elapsed.TotalSeconds;
        var threadMs = (ThreadCpu() - thread) / 10_000.0;
        var processMs = (System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - process).TotalMilliseconds;
        var busiest = Busiest(threads, Threads(), elapsed);
        var allocatedMb = (GC.GetTotalAllocatedBytes() - allocated) / 1048576.0 / elapsed;
        var gcs = $"{GC.CollectionCount(0) - collections.Item1}/{GC.CollectionCount(1) - collections.Item2}/{GC.CollectionCount(2) - collections.Item3}";
        var stallMs = Interlocked.Read(ref _stallTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        dragging?.ProbeRelease();
        var draws = overlays.Select((overlay, index) =>
        {
            var (count, ticks, _) = overlay.ProbeStats;
            var drawMs = (ticks - before[index].DrawTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            return $"s{index}={count - before[index].Draws}/{drawMs:0}ms";
        });
        intervals.Sort();
        double Percentile(double p) => intervals.Count == 0 ? 0 : intervals[Math.Min(intervals.Count - 1, (int)(intervals.Count * p))];
        Log.Info($"shot-probe phase={name} frames={intervals.Count + 1} fps={(intervals.Count + 1) / elapsed:0} " +
                 $"p50={Percentile(0.5):0.0} p95={Percentile(0.95):0.0} max={(intervals.Count == 0 ? 0 : intervals[^1]):0.0} " +
                 $"slow={intervals.Count(interval => interval > 25)} stall={stallMs:0} moves={moves} " +
                 $"uiCpu={threadMs / elapsed:0}ms/s cpu={processMs / elapsed:0}ms/s alloc={allocatedMb:0.0}MB/s " +
                 $"uiAlloc={(GC.GetAllocatedBytesForCurrentThread() - uiAllocated) / 1048576.0 / elapsed:0.0}MB/s gc={gcs} gcAt={string.Join(',', gcAt)} " +
                 $"last={LastGc()} draws {string.Join(' ', draws)} threads {busiest}");
        // 两段之间清掉选区、放下光标，等排着的重画跑完
        session.ClearSelection();
        await Task.Delay(500);
    }

    /// <summary>最近一次 GC：第几代（c = 压缩过）、内存负载 / 高负载线、堆多大（MB）。</summary>
    private static string LastGc()
    {
        var info = GC.GetGCMemoryInfo(GCKind.Any);
        return $"g{info.Generation}{(info.Compacted ? "c" : "")}:load={info.MemoryLoadBytes / 1048576}/{info.HighMemoryLoadThresholdBytes / 1048576}" +
               $":heap={info.HeapSizeBytes / 1048576}";
    }

    /// <summary>各线程到现在用了多少 CPU（线程号 → 毫秒）。</summary>
    private static Dictionary<int, double> Threads()
    {
        var result = new Dictionary<int, double>();
        foreach (System.Diagnostics.ProcessThread item in System.Diagnostics.Process.GetCurrentProcess().Threads)
        {
            try
            {
                result[item.Id] = item.TotalProcessorTime.TotalMilliseconds;
            }
            catch (Exception)
            {
                // 线程刚退出
            }
        }

        return result;
    }

    /// <summary>这一段里最忙的 4 个线程：模块名（线程入口落在哪个 dll）和每秒毫秒。</summary>
    private static string Busiest(Dictionary<int, double> before, Dictionary<int, double> after, double seconds)
        => string.Join(' ', after
            .Select(pair => (pair.Key, Ms: pair.Value - before.GetValueOrDefault(pair.Key)))
            .OrderByDescending(item => item.Ms).Take(4)
            .Select(item => $"{item.Key}:{ThreadModule(item.Key)}={item.Ms / seconds:0}"));

    /// <summary>线程从哪个模块起的（入口地址落在哪个 dll：NtQueryInformationThread 的 Win32 起始地址），认不出写 ?。</summary>
    private static unsafe string ThreadModule(int id)
    {
        var handle = OpenThread(0x0040 /* THREAD_QUERY_INFORMATION */, false, (uint)id);
        if (handle == IntPtr.Zero)
        {
            return "?";
        }

        try
        {
            IntPtr start;
            if (NtQueryInformationThread(handle, 9 /* ThreadQuerySetWin32StartAddress */, &start, IntPtr.Size, IntPtr.Zero) != 0)
            {
                return "?";
            }

            foreach (System.Diagnostics.ProcessModule module in System.Diagnostics.Process.GetCurrentProcess().Modules)
            {
                if ((long)start >= (long)module.BaseAddress && (long)start < (long)module.BaseAddress + module.ModuleMemorySize)
                {
                    return module.ModuleName ?? "?";
                }
            }

            return $"0x{(long)start:X}";
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [LibraryImport("ntdll.dll")]
    private static unsafe partial int NtQueryInformationThread(IntPtr thread, int kind, void* information, int length, IntPtr returned);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint id);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);

    /// <summary>每扇遮罩都当成光标在 (x, y)（它们的 20 ms 轮询读这个）；target 那扇再收一次 PointerMoved。</summary>
    private static void Point(IReadOnlyList<SelectionOverlayWindow> overlays, int x, int y, SelectionOverlayWindow? target)
    {
        foreach (var overlay in overlays)
        {
            overlay.ProbePointer(x, y, moved: overlay == target);
        }
    }

    private static SelectionOverlayWindow? Under(IReadOnlyList<SelectionOverlayWindow> overlays, int x, int y)
        => overlays.FirstOrDefault(overlay => overlay.ScreenBounds.Contains(x, y));

    /// <summary>后台每 10 ms 往 UI 线程排一个空操作，记从排进去到跑起来最长等了多久（Stopwatch 刻度）。</summary>
    private static async Task WatchAsync(DispatcherQueue dispatcher, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var queued = System.Diagnostics.Stopwatch.GetTimestamp();
            var ran = new TaskCompletionSource();
            dispatcher.TryEnqueue(DispatcherQueuePriority.Normal, () => ran.TrySetResult());
            await ran.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ContinueWith(_ => { });
            var waited = System.Diagnostics.Stopwatch.GetTimestamp() - queued;
            long current;
            do
            {
                current = Interlocked.Read(ref _stallTicks);
            }
            while (waited > current && Interlocked.CompareExchange(ref _stallTicks, waited, current) != current);

            await Task.Delay(10, CancellationToken.None);
        }
    }

    /// <summary>UI 线程到现在用了多少 CPU（100 ns）。</summary>
    private static long ThreadCpu()
        => GetThreadTimes(GetCurrentThread(), out _, out _, out var kernel, out var user) ? kernel + user : 0;

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentThread();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetThreadTimes(IntPtr thread, out long creation, out long exit, out long kernel, out long user);
}
