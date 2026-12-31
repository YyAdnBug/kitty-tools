// 内存探针：窗口关掉以后对象放没放掉（2026-12-25，手测 3829 之后把别的窗口也量一遍）。
// KITTY_MEMORY_PROBE=1 KITTY_MEMORY_PROBE_WINDOWS=N：下面每一种窗口开、关 N 遍，强制回收后数建了几扇、还活着几扇，
// 写进日志（grep `memprobe.window`）。最后关的那一扇常常要等下一次开关才放，所以活着 1 扇算放掉了，跟着 N 涨才是漏。
// KITTY_MEMORY_PROBE_ONLY=card,pin 只量这几种（几种分开、同时跑快得多，各用各的测试档：Debug 是 KITTY_DEV_SUFFIX，Release 是 KITTY_PROBE_PROFILE）。窗口会真的出现、有的会拿前台；便签、录屏都写在测试档自己的目录里。
// 数得到的只有建窗口时调过 Watch 的；加了会关掉的新窗口，在构造函数里调一句。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static partial class MemoryProbe
{
    private static readonly bool WatchesWindows = Requested && Environment.GetEnvironmentVariable("KITTY_MEMORY_PROBE_WINDOWS") is { Length: > 0 };

    private static readonly List<(string Name, WeakReference Window)> Watched = new();

    /// <summary>窗口（或者拿着它的那个对象）建好时登记一下；不在量的时候什么都不做。</summary>
    public static void Watch(object window)
    {
        if (WatchesWindows)
        {
            Watched.Add((window.GetType().Name, new WeakReference(window)));
        }
    }

    private static async Task ProbeWindowsAsync(int rounds)
    {
        // 会往便签库里写示例、改「屏幕边缘」的设置：只在另起的测试档里跑，公用的 .Dev 也不行
        if (Paths.DataFolderName is "KittyTools" or "KittyTools.Dev")
        {
            Log.Warn("memprobe.windows-needs-probe-profile");
            return;
        }

        var pixels = ProbeBgra(480, 300);
        var png = await Task.Run(() => ImageCodec.BgraToPngAsync(480, 300, pixels)) ?? throw new InvalidDataException();
        var origin = new PixelBounds(300, 300, 780, 600);
        var ids = NoteStore.Instance is { } store ? NotesUiProbe.Seed(store) : new List<string>();
        var video = string.Empty;
        var steps = new (string Name, Func<Task> Run)[]
        {
            ("card", async () =>
            {
                ScreenshotCard.Show(png, origin);
                await Task.Delay(1500);
                ScreenshotCard.DismissForProbe();
                await Task.Delay(600);
            }),
            ("pin", async () =>
            {
                PinHost.Show(png, origin);
                await Task.Delay(600);
                PinHost.CloseAll();
                await Task.Delay(500);
            }),
            ("float", async () =>
            {
                NoteFloats.Float(ids[3], from: null, dragging: false);
                await Task.Delay(900);
                NoteFloats.Tuck(ids[3]);
                await Task.Delay(300);
            }),
            ("deck", () => ProbeDeckAsync(ids[1])),
            ("notes", async () =>
            {
                NotesWindow.ShowNote(ids[2]);
                await Task.Delay(900);
                CloseLikeUser(NotesWindow.ProbeInstance);
                await Task.Delay(600);
            }),
            ("capture", async () =>
            {
                NoteCaptureWindow.Toggle();
                await Task.Delay(500);
                NoteCaptureWindow.HideIfOpen();
                await Task.Delay(300);
            }),
            ("history", async () =>
            {
                ShotHistoryWindow.ShowWindow();
                await Task.Delay(800);
                CloseLikeUser(ShotHistoryWindow.CurrentForProbe);
                await Task.Delay(800);
            }),
            ("log", async () =>
            {
                LogWindow.ShowWindow();
                await Task.Delay(1300);
                CloseLikeUser(LogWindow.CurrentForProbe);
                await Task.Delay(800);
            }),
            ("trim", async () =>
            {
                await VideoTrimWindow.ShowAsync(video);
                await Task.Delay(1500);
                CloseLikeUser(VideoTrimWindow.OpenedForProbe(video));
                await Task.Delay(500);
            }),
            ("overlay", async () =>
            {
                ScreenshotSession.Start(ScreenshotMode.Capture);
                await Task.Delay(900);
                ScreenshotSession.FinishCurrent();
                await Task.Delay(300);
            }),
            ("long", async () =>
            {
                LongAnnotateWindow.Open(ProbeBgra(480, 300), 480, 300, 1, Array.Empty<Annotation>(), null, png);
                await Task.Delay(900);
                LongAnnotateWindow.CloseIfOpen();
                await Task.Delay(300);
            }),
            ("hud", async () =>
            {
                RecordingHud.Show(origin);
                await Task.Delay(700);
                RecordingHud.Hide();
                AudioHud.ShowPending();
                await Task.Delay(700);
                AudioHud.Hide();
                await Task.Delay(300);
            }),
            ("scroll", async () =>
            {
                ScrollPreviewPanel.Show(origin, ScrollSpeed.Normal);
                ScrollPreviewPanel.Update(new ScrollCanvas(new ScrollFrame(480, 300, new int[480 * 300])));
                await Task.Delay(700);
                ScrollPreviewPanel.Hide();
                await Task.Delay(300);
            }),
            ("camera", async () =>
            {
                var controls = new CameraControls(_ => { }, () => { }, _ => { });
                controls.Select(CameraSize.Medium);
                controls.Place(new PixelRect(400, 400, 200, 200));
                controls.Show();
                await Task.Delay(500);
                controls.Close();
                await Task.Delay(300);
            }),
            ("switcher", async () =>
            {
                var display = Displays.AtPoint(0, 0);
                var options = new SwitcherOptions { Look = SwitcherLook.Icons };
                var entries = Array.Empty<SwitcherEntry>();
                var plan = SwitcherLayout.Plan(Array.Empty<SwitcherBox>(), options, 800, 500);
                var panel = new WindowSwitcherPanel();
                panel.Open(display.Work, display.Scale,
                    new SwitcherScene(entries, plan, SwitcherLayout.Arrange(plan, SwitcherLook.Icons, false), options, new Dictionary<string, int>(), -1, false));
                await Task.Delay(600);
                panel.Vanish(fades: false);
                panel.Finish();
                panel.Close();
                await Task.Delay(300);
            }),
            ("clothes", async () =>
            {
                SettingsService.Current.ShotHistory = true;
                SettingsService.Current.ShotPlacement = "clothesline";
                // 每遍一份新的字节：历史按字节数组认是哪一条
                var shot0 = png.ToArray();
                await ShotHistory.RecordAsync(shot0, 480, 300, 1, ShotKind.Shot);
                Clothesline.Peg(shot0, origin);
                await Task.Delay(1500);
                if (Clothesline.PeggedShots().FirstOrDefault() is { } shot)
                {
                    ClotheslinePreview.Show(shot, Displays.AtPoint(0, 0), 200);
                    await Task.Delay(600);
                    ClotheslinePreview.Close();
                    Clothesline.Unpeg(shot.Id);
                }

                await Task.Delay(900);
            }),
            ("script", async () =>
            {
                ScriptTextWindow.ReviewNew("probe", "echo probe", "1", () => { });
                await Task.Delay(500);
                CloseLikeUser(ScriptTextWindow.LastForProbe?.Target as Microsoft.UI.Xaml.Window);
                await Task.Delay(400);
            }),
        };
        var only = Environment.GetEnvironmentVariable("KITTY_MEMORY_PROBE_ONLY")?.Split(',');
        foreach (var (name, run) in steps)
        {
            if (only is not null && !only.Contains(name))
            {
                continue;
            }

            try
            {
                if (name == "trim")
                {
                    video = await RecordForTrimAsync() ?? string.Empty;
                }

                Watched.Clear();
                await CollectAsync();
                Report($"window-{name}-before");
                for (var round = 0; round < rounds; round++)
                {
                    await run();
                }

                await CollectAsync();
                Report($"window-{name}-after");
                foreach (var group in Watched.GroupBy(item => item.Name))
                {
                    Log.Info($"memprobe.window step={name} type={group.Key} made={group.Count()} alive={group.Count(item => item.Window.IsAlive)}");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"memprobe.window-failed step={name}", ex);
            }
        }

        if (video.Length > 0)
        {
            Directory.Delete(Path.GetDirectoryName(video)!, recursive: true);
        }
    }

    /// <summary>那叠：扇出 → 预览卡 → 打开一条 → 收起，再把「屏幕边缘」关掉（四扇窗口都关），打开。</summary>
    private static async Task ProbeDeckAsync(string id)
    {
        SettingsService.Current.NotesDeckEnabled = true;
        NoteDeck.Refresh();
        await Task.Delay(400);
        NoteDeckBay.ProbeHold = true;
        if (NoteDeck.ProbeBay is { } bay)
        {
            bay.PillEntered(altDown: false);
            await Task.Delay(600);
            bay.Hover(id, inside: true);
            await Task.Delay(700);
            bay.Hover(id, inside: false);
            bay.TapTab(id);
            await Task.Delay(700);
            bay.CloseSheet(byKeyboard: true);
            await Task.Delay(400);
        }

        NoteDeckBay.ProbeHold = false;
        SettingsService.Current.NotesDeckEnabled = false;
        NoteDeck.Refresh();
        await Task.Delay(300);
    }

    /// <summary>同点 ×：给自己的窗口发 WM_CLOSE（不是合成鼠标）。</summary>
    private static void CloseLikeUser(Microsoft.UI.Xaml.Window? window)
    {
        if (window is not null)
        {
            PInvoke.PostMessage(new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window)), 0x0010 /* WM_CLOSE */, default, default);
        }
    }

    private static async Task CollectAsync()
    {
        for (var pass = 0; pass < 4; pass++)
        {
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            await Task.Delay(400);
        }
    }

    private static byte[] ProbeBgra(int width, int height)
    {
        var bgra = new byte[width * height * 4];
        for (var index = 0; index < bgra.Length; index += 4)
        {
            bgra[index] = (byte)(index / 4 % width * 255 / width);
            bgra[index + 1] = 0x4D;
            bgra[index + 2] = 0xFF;
            bgra[index + 3] = 0xFF;
        }

        return bgra;
    }

    /// <summary>录 2 秒探针自己开的小窗口（R16：不录桌面），给修剪窗口用。</summary>
    private static async Task<string?> RecordForTrimAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kitty-memprobe-trim-" + Guid.NewGuid().ToString("N"));
        var window = new Microsoft.UI.Xaml.Window
        {
            Title = Paths.ProductName + " memprobe",
            Content = new Microsoft.UI.Xaml.Controls.Grid
            {
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x7E, 0x4D, 0xFF)),
            },
        };
        try
        {
            window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(40, 40, 640, 360));
            window.AppWindow.Show(false);
            await Task.Delay(800);
            var recorder = WgcRecorder.StartWindow(
                WinRT.Interop.WindowNative.GetWindowHandle(window), 30, folder, systemAudio: false, microphone: false, out var error, out _);
            if (recorder is null)
            {
                Log.Warn($"memprobe.record-failed {error}");
                return null;
            }

            await Task.Delay(2000);
            var path = await Task.Run(recorder.Stop);
            recorder.Dispose();
            return path;
        }
        finally
        {
            window.Close();
        }
    }
}
