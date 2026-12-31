// 面板交互动画在屏上的逐帧自检（2026-12-12，0.6.0 真机反馈「动画不对」之后逐帧查）：`--motion-screen-test=<目录>`，只在测试档。
// 工作区整块先铺一层自己的绿色底板，依次演剪贴板（列表 / 卡片样式）、启动器、翻译浮窗、设置窗、主界面的各段交互；每段只抓那扇窗口
// 周围一块（ScreenStrip），从事件前一帧起逐帧拼成一张图（<段>.png，宽的按比例缩小），report.md 逐帧记：外框（和底板差得多的像素的范围）、
// 外框里的平均亮度、和这一段最后一帧差多少（平均亮度差，0 = 停稳）、内容相对最后一帧上下 / 左右错开几像素（外框里的边缘按亮度对齐找的）。
// 面板的状态都直接调键盘处理用的那几个方法（ClipboardPanel.MotionStep、LauncherPanel.Probe*、SettingsWindow 的 *ForProbe），不发合成按键 / 鼠标。
// KITTY_APP_THEME=dark|light 换深浅，KITTY_REDUCED_MOTION=1 看减弱动态效果，KITTY_MOTION_ONLY=clip,launcher 只跑名字以这些开头的段
// （calm-dim- 这样只点一块里的几段也行）。
// 底板被别的置顶窗口盖住时抓到的就是别的程序：那几张只在本机看，不推。跑完就退。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    public const string ArgumentPrefix = "--motion-screen-test";

    /// <summary>底板的颜色（亚克力盖上去之后和它差得多）。</summary>
    private static readonly (byte R, byte G, byte B) Ground = (40, 150, 90);

    private static readonly StringBuilder Report = new();
    private static readonly StringBuilder Summary = new();
    private static string _directory = string.Empty;
    private static WorkArea _work;
    private static Window? _backdrop;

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
        return Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-motion-screen") : path);
    }

    public static async Task RunAsync(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
        Report.Append("# 面板交互动画在屏上的逐帧\n\n")
            .Append($"深浅：{Theme.EffectiveTheme}；减弱动态效果：{Motion.Reduced}\n\n")
            .Append("外框 = 和底板颜色差 > 24 的像素的范围（抓的那块里的物理像素，左,上,右,下）；亮 = 外框里的平均亮度；")
            .Append("差 = 和这一段最后一帧的平均亮度差（0 = 停稳）；dy / dx = 外框里的边缘相对最后一帧错开几像素（负 = 偏上 / 偏左）。\n\n");
        var exitCode = 1;
        try
        {
            await Task.Delay(1500);
            var settings = SettingsService.Current;
            // 启动器不读浏览器的书签和历史（测试档也会拍进这台电脑真实的书签），只改内存里的设置
            settings.LauncherBookmarkBrowsers = new List<string>();
            settings.LauncherHistoryBrowsers = new List<string>();
            settings.PanelSqueezeEntrance = false;
            UiSnapshotProbe.SeedSampleClips();
            OverlayHost.KeepOpenForProbe = true;
            var display = Displays.AtCursor();
            _work = display.Work;
            _backdrop = ScreenStrip.ShowBackdrop(
                new RectInt32(_work.Left, _work.Top, _work.Width, _work.Height), ColorHelper.FromArgb(255, Ground.R, Ground.G, Ground.B));
            await Task.Delay(900);
            WatchForeground();

            if (WantedBlock("clip"))
            {
                await ClipboardAsync(cards: false);
            }

            if (WantedBlock("cards"))
            {
                await ClipboardAsync(cards: true);
            }

            if (WantedBlock("launcher"))
            {
                await LauncherAsync();
            }

            if (WantedBlock("launch-"))
            {
                await LaunchAsync();
            }

            if (WantedBlock("translate"))
            {
                await TranslateAsync();
            }

            if (WantedBlock("home"))
            {
                await HomeAsync();
            }

            if (WantedBlock("panel"))
            {
                await PanelAsync();
            }

            if (WantedBlock("history"))
            {
                await HistoryAsync();
            }

            if (WantedBlock("small"))
            {
                await SmallAsync();
            }

            if (WantedBlock("rec"))
            {
                await RecordingAsync();
            }

            if (WantedBlock("settings"))
            {
                await SettingsAsync();
            }

            if (WantedBlock("calm"))
            {
                await CalmAsync();
            }

            if (WantedBlock("notes"))
            {
                await NotesAsync();
            }

            if (WantedBlock("pin"))
            {
                await PinAsync();
            }

            if (WantedBlock("shot"))
            {
                await ShotAsync();
            }

            exitCode = 0;
        }
        catch (Exception ex)
        {
            Log.Error("motion-screen.failed", ex);
            Report.Append($"\n失败：{ex}\n");
        }
        finally
        {
            Report.Append("\n## 前台换过\n\n").Append(Foregrounds);
            File.WriteAllText(Path.Combine(directory, "report.md"), Summary.Insert(0, "## 一览\n\n| 段 | 帧 | 动了多久 ms | 停稳在 ms | dy 走过 | dx 走过 | 亮 最低 / 最高 |\n|---|---|---|---|---|---|---|\n")
                .Append('\n').Insert(0, Report.ToString()).ToString());
            _backdrop?.Close();
            Environment.Exit(exitCode);
        }
    }

    // ---- 剪贴板

    private static async Task ClipboardAsync(bool cards)
    {
        var prefix = cards ? "cards" : "clip";
        SettingsService.Current.ClipboardStyle = cards ? "cards" : "list";
        // 先开一次、量出窗口在哪（建 XAML 树的那一次不算），收起再录
        OverlayHost.Show(OverlayKind.Clipboard);
        await Task.Delay(700);
        var rect = WindowRect(OverlayHost.HandleForProbe);
        _subject = OverlayHost.HandleForProbe;
        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(500);
        // 列表样式：窗口四周留 24、下面再留 80（换范围长高）；卡片样式横跨整屏：前几段只抓左边 1400，取消置顶以后选中的那张回到右边，后面抓整宽
        var around = Inflate(rect, 24, 24, 24, cards ? 24 : 80);
        var left = cards ? around with { Width = Math.Min(around.Width, 1400) } : around;

        await SegmentAsync($"{prefix}-01-open", left, () => OverlayHost.Show(OverlayKind.Clipboard), 800);
        if (OverlayHost.VisibleClipboard is not { } panel)
        {
            Report.Append($"\n{prefix}：面板没开着（被别的窗口抢走了前台？），后面几段跳过。\n");
            return;
        }

        await SegmentAsync($"{prefix}-02-down", left, () => panel.MotionStep("down"), 500);
        await SegmentAsync($"{prefix}-03-down-x3", left, async () =>
        {
            for (var index = 0; index < 3; index++)
            {
                panel.MotionStep("down");
                await Task.Delay(70);
            }
        }, 600);
        await SegmentAsync($"{prefix}-04-held", left, async () =>
        {
            for (var index = 0; index < 4; index++)
            {
                panel.MotionStep("repeat");
                await Task.Delay(33);
            }
        }, 400);
        await SegmentAsync($"{prefix}-05-up", left, () => panel.MotionStep("up"), 500);
        await SegmentAsync($"{prefix}-06-top", left, () => panel.MotionStep("top"), 800);
        await SegmentAsync($"{prefix}-07-untop", around, () => panel.MotionStep("top"), 800);
        await SegmentAsync($"{prefix}-08-menu", around, () => panel.MotionStep("menu"), 500);
        await SegmentAsync($"{prefix}-09-submenu", around, () => panel.MotionStep("submenu"), 500);
        await SegmentAsync($"{prefix}-10-back", around, () => panel.MotionStep("back"), 400);
        await SegmentAsync($"{prefix}-11-menu-close", around, () => panel.MotionStep("close-menu"), 500);
        await SegmentAsync($"{prefix}-12-extend", around, async () =>
        {
            panel.MotionStep("extend");
            await Task.Delay(90);
            panel.MotionStep("extend");
        }, 500);
        await SegmentAsync($"{prefix}-13-uncheck", around, () => panel.MotionStep("uncheck"), 400);
        await SegmentAsync($"{prefix}-14-delete", around, () => panel.MotionStep("delete"), 800);
        await SegmentAsync($"{prefix}-15-undo", around, () => panel.MotionStep("undo"), 800);
        if (!cards)
        {
            await SegmentAsync($"{prefix}-16-favorites", around, () => panel.MotionStep("favorites"), 700);
            await SegmentAsync($"{prefix}-17-all", around, () => panel.MotionStep("all"), 700);
        }

        await ClipboardMoreAsync(panel, prefix, around);
        await SegmentAsync($"{prefix}-18-close", left, () => OverlayHost.Hide(restoreForeground: false), 400);
        await Task.Delay(300);
    }

    // ---- 启动器

    private static async Task LauncherAsync()
    {
        OverlayHost.Show(OverlayKind.Launcher);
        await Task.Delay(700);
        var rect = WindowRect(OverlayHost.HandleForProbe);
        _subject = OverlayHost.HandleForProbe;
        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(500);
        // 打了字面板往下长到十来行：下面留够
        var area = Inflate(rect, 24, 24, 24, 0) with { Height = Math.Min(620, _work.Bottom - Math.Max(_work.Top, rect.Y - 24)) };

        await SegmentAsync("launcher-01-open", area, () => OverlayHost.Show(OverlayKind.Launcher), 800);
        if (OverlayHost.VisibleLauncher is null)
        {
            Report.Append("\nlauncher：面板没开着，后面几段跳过。\n");
            return;
        }

        await SegmentAsync("launcher-02-type", area, () => TypeAsync("1+1"), 700);
        await SegmentAsync("launcher-03-retype", area, () => TypeAsync("1+12", from: "1+1"), 700);
        await SegmentAsync("launcher-04-clear", area, () => SetLauncher(string.Empty), 700);
        await SegmentAsync("launcher-05-timezone", area, () => TypeAsync("东京时间"), 800);
        await SegmentAsync("launcher-06-date", area, () => SetLauncher("30 天后"), 800);
        await SegmentAsync("launcher-07-settings", area, () => SetLauncher("外观"), 900);
        await SegmentAsync("launcher-08-down", area, () => OverlayHost.VisibleLauncher?.ProbeMove(1), 500);
        await SegmentAsync("launcher-09-down2", area, () => OverlayHost.VisibleLauncher?.ProbeMove(1), 500);
        await SegmentAsync("launcher-10-menu", area, () => OverlayHost.VisibleLauncher?.ProbeActions(), 600);
        await SegmentAsync("launcher-11-menu-close", area, () => OverlayHost.VisibleLauncher?.ProbeActions(), 600);
        await SegmentAsync("launcher-12-calc", area, () => SetLauncher("12*(3+4)"), 800);
        await SegmentAsync("launcher-13-close", area, () => OverlayHost.Hide(restoreForeground: false), 400);
        await Task.Delay(300);
    }

    /// <summary>一个字一个字地打（120 ms 一个，同 --launcher-script 的 type）；from 是已经打着的那一段。</summary>
    private static async Task TypeAsync(string text, string from = "")
    {
        for (var length = from.Length + 1; length <= text.Length; length++)
        {
            SetLauncher(text[..length]);
            await Task.Delay(120);
        }
    }

    private static void SetLauncher(string text) => OverlayHost.VisibleLauncher?.ProbeType(text);

    // ---- 共用

    /// <summary>被测的那扇窗口（底板之后提到最前面的）：没有就只提底板。</summary>
    private static IntPtr _subject;

    /// <summary>底板排到任务栏后面（卡片样式的升起、下沉走着的时候排在任务栏后面：底板在任务栏前面的话整段都被它盖住）。</summary>
    private static bool _backdropBehindTaskbar;

    /// <summary>
    /// 每段开始前把底板、再把被测的窗口提到置顶层的最前面（不激活）：别的程序（这台机器上是 Claude 桌面版）抢到前台、或者也置顶时会盖在底板上，
    /// 抓到的就是它的窗口。
    /// </summary>
    private static void Raise()
    {
        var flags = Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS.SWP_NOMOVE | Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                    Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
        var topmost = (Windows.Win32.Foundation.HWND)new IntPtr(-1);
        if (_backdrop is not null)
        {
            var taskbar = _backdropBehindTaskbar ? PanelEntrance.TaskbarAt(_work.Left + 1, _work.Top + 1) : IntPtr.Zero;
            Windows.Win32.PInvoke.SetWindowPos(
                (Windows.Win32.Foundation.HWND)WinRT.Interop.WindowNative.GetWindowHandle(_backdrop),
                taskbar != IntPtr.Zero ? (Windows.Win32.Foundation.HWND)taskbar : topmost, 0, 0, 0, 0, flags);
        }

        if (_subject != IntPtr.Zero)
        {
            Windows.Win32.PInvoke.SetWindowPos((Windows.Win32.Foundation.HWND)_subject, topmost, 0, 0, 0, 0, flags);
        }
    }

    private static readonly StringBuilder Foregrounds = new();

    /// <summary>
    /// 记下前台换成了谁（每 30 ms 看一次）：面板失去激活就收起，别的程序（别的会话的自检、用户自己）抢走前台时后面几段就录不到了，
    /// 报告末尾列出来好认是谁。只记进程名和窗口类名，不记标题。
    /// </summary>
    private static unsafe void WatchForeground()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var last = default(Windows.Win32.Foundation.HWND);
        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(30);
        timer.Tick += (_, _) =>
        {
            var foreground = Windows.Win32.PInvoke.GetForegroundWindow();
            if (foreground == last)
            {
                return;
            }

            last = foreground;
            uint pid = 0;
            Windows.Win32.PInvoke.GetWindowThreadProcessId(foreground, &pid);
            var buffer = stackalloc char[64];
            var length = Windows.Win32.PInvoke.GetClassName(foreground, buffer, 64);
            string name;
            try
            {
                name = pid == Environment.ProcessId ? "（自己）" : System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
            }
            catch
            {
                name = "?";
            }

            Foregrounds.Append($"- {watch.ElapsedMilliseconds} ms：{name}（{pid}）{new string(buffer, 0, Math.Max(0, length))}\n");
        };
        timer.Start();
    }

    /// <summary>
    /// 别的 Kitty 实例（别的会话的自检、Debug 版）：名字以 Kitty 开头、不是自己、不在 KITTY_MOTION_IGNORE 给的目录下（用户自己装的那份；
    /// 几个目录用分号隔开，比如别的会话一跑半小时的内存探针）。
    /// </summary>
    private static List<string> ForeignInstances()
    {
        var ignore = (Environment.GetEnvironmentVariable("KITTY_MOTION_IGNORE") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var found = new List<string>();
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId || !process.ProcessName.StartsWith("Kitty", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string? path = null;
                try
                {
                    path = process.MainModule?.FileName;
                }
                catch
                {
                    // 拿不到路径的照样算
                }

                if (path is not null && ignore.Any(directory => path.StartsWith(directory, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                found.Add($"{process.ProcessName} {process.Id}");
            }
        }

        return found;
    }

    /// <summary>这一块要不要进：点名整块（clip），或者点名里面几段（calm-dim-）。</summary>
    private static bool WantedBlock(string block)
        => Wanted(block) || Environment.GetEnvironmentVariable("KITTY_MOTION_ONLY")!
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(prefix => prefix.StartsWith(block, StringComparison.OrdinalIgnoreCase));

    private static bool Wanted(string name)
        => Environment.GetEnvironmentVariable("KITTY_MOTION_ONLY") is not { Length: > 0 } only ||
           only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
               .Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static RectInt32 WindowRect(IntPtr hwnd)
    {
        var window = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hwnd));
        return new RectInt32(window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height);
    }

    /// <summary>四周各放大一圈，夹进工作区（底板只铺了工作区）。</summary>
    private static RectInt32 Inflate(RectInt32 rect, int left, int top, int right, int bottom)
    {
        var x = Math.Max(_work.Left, rect.X - left);
        var y = Math.Max(_work.Top, rect.Y - top);
        var r = Math.Min(_work.Right, rect.X + rect.Width + right);
        var b = Math.Min(_work.Bottom, rect.Y + rect.Height + bottom);
        return new RectInt32(x, y, Math.Max(1, r - x), Math.Max(1, b - y));
    }

    private static Task SegmentAsync(string name, RectInt32 area, Action act, int holdMs)
        => SegmentAsync(name, area, () =>
        {
            act();
            return Task.CompletedTask;
        }, holdMs);

    /// <summary>
    /// 一段：抓 area 那块屏幕，先空等 150 ms（抓到事件前的那一帧），做 act，再等 holdMs，停下来逐帧量、拼图。
    /// </summary>
    private static async Task SegmentAsync(string name, RectInt32 area, Func<Task> act, int holdMs)
    {
        if (!Wanted(name))
        {
            return;
        }

        // 别的会话的自检实例在跑时它的窗口会盖进来：等它们都退了再录（最多 10 分钟）
        var waited = 0;
        while (ForeignInstances() is { Count: > 0 } && waited < 600)
        {
            await Task.Delay(2000);
            waited += 2;
        }

        Raise();
        List<ScreenStrip.Frame> frames;
        double at;
        int width, height;
        ScreenStrip strip;
        try
        {
            strip = ScreenStrip.Start(area);
        }
        catch (Exception ex)
        {
            // 抓屏偶尔起不来（RPC_E_DISCONNECTED，连着建了几十个 D3D 设备之后）：歇一下再试一次
            Log.Warn($"motion-screen.strip-failed {name} 0x{ex.HResult:X8}");
            GC.Collect();
            await Task.Delay(800);
            strip = ScreenStrip.Start(area);
        }

        using (strip)
        {
            await Task.Delay(150);
            at = strip.Now;
            await act();
            await Task.Delay(holdMs);
            frames = await strip.StopAsync();
            (width, height) = (strip.Width, strip.Height);
        }

        var foreign = ForeignInstances();
        try
        {
            await AnalyzeAsync(name, frames, at, width, height);
            if (waited > 0 || foreign.Count > 0)
            {
                Report.Append($"（这一段前等了 {waited} s 别的实例退出；录完时还有：{string.Join("、", foreign)}——有的话可能被盖住，单独重录）\n\n");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"motion-screen.analyze-failed {name} {ex.GetType().Name}");
            Report.Append($"\n## {name}\n\n量的时候出错：{ex.GetType().Name}\n");
        }

        frames.Clear();
        GC.Collect();
        // 每段录完就写一次：一整套太长、中途被停掉时，录好的那几段还在（跑完最后那次整个重写，带一览）
        File.WriteAllText(Path.Combine(_directory, "report.md"), Report.ToString());
    }
}
