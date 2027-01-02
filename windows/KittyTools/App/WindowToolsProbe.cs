// 窗口布局、窗口切换器的屏上自检（PLAN-v55，Windows 核验时加的）：`--window-tools-probe=<目录>`（只在测试档）。不发按键：
// 1. 起一个 PowerShell 进程，开三扇自己的窗口（普通的、最小 900 × 600 的、大小不许改也没有最大化钮的），挨个提到前台，十九个动作直接调
//    WindowLayoutHost.Perform，量系统说的「看得见的框」对不对（半屏、四分之一、三分之一、最大化、居中、还原）；
// 2. 切换器只列这三扇（appOnly，「松开修饰键后保持开着」），面板那一块照屏幕抓一张（活缩略图是另外的小窗，窗口自己的抓图里没有），
//    三种样式各一张；再试「快按一下」直接切到上一扇、换掉 Alt+Tab 的钩子装上和摘掉。
// 会抢前台约 20 秒，跑完把前台还给原来的窗口、关掉自己开的三扇、退出。结果写 report.md，图里只有这三扇。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class WindowToolsProbe
{
    public const string ArgumentPrefix = "--window-tools-probe";

    private const string Forms = """
        Add-Type -AssemblyName System.Windows.Forms,System.Drawing
        [Windows.Forms.Application]::EnableVisualStyles()
        function Show-Test($name, $x, $color) {
          $f = New-Object Windows.Forms.Form
          $f.Text = $name; $f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point $x, 160
          $f.Size = New-Object Drawing.Size 700, 420; $f.BackColor = [Drawing.Color]::FromName($color)
          $l = New-Object Windows.Forms.Label; $l.Text = $name; $l.AutoSize = $true; $l.Font = New-Object Drawing.Font 'Segoe UI', 28
          $l.Location = New-Object Drawing.Point 40, 40; $f.Controls.Add($l); $f
        }
        $a = Show-Test 'Kitty Probe Plain' 200 'LightSkyBlue'
        $b = Show-Test 'Kitty Probe Minimum' 500 'LightGreen'; $b.MinimumSize = New-Object Drawing.Size 1100, 600
        $c = Show-Test 'Kitty Probe Fixed' 800 'Khaki'; $c.FormBorderStyle = 'FixedSingle'; $c.MaximizeBox = $false
        $a.Show(); $b.Show(); $c.Show()
        $t = New-Object Windows.Forms.Timer; $t.Interval = 60000; $t.Add_Tick({ [Windows.Forms.Application]::Exit() }); $t.Start()
        [Windows.Forms.Application]::Run()
        """;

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
        return string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-window-tools-probe") : Path.GetFullPath(path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 窗口布局、窗口切换器（PLAN-v55）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        await Task.Delay(2500);
        var settings = SettingsService.Current;
        var front = (IntPtr)Foreground.Get();
        Process? forms = null;
        try
        {
            var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-EncodedCommand");
            start.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(Forms)));
            forms = Process.Start(start);
            var (plain, minimum, sized) = (IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            for (var tries = 0; tries < 60 && (plain == IntPtr.Zero || minimum == IntPtr.Zero || sized == IntPtr.Zero); tries++)
            {
                await Task.Delay(150);
                plain = FindWindowW(null, "Kitty Probe Plain");
                minimum = FindWindowW(null, "Kitty Probe Minimum");
                sized = FindWindowW(null, "Kitty Probe Fixed");
            }

            Check(plain != IntPtr.Zero && minimum != IntPtr.Zero && sized != IntPtr.Zero, "三扇试验窗口都开了");
            await LayoutAsync(plain, minimum, sized, Check, report);
            await SwitcherAsync(plain, minimum, sized, directory, Check, report);
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name} {ex.Message}");
        }
        finally
        {
            WindowSwitcherHost.Close();
            settings.SwitcherReplacesAltTab = false;
            try
            {
                // 只结束自己起的这一个
                forms?.Kill();
            }
            catch (InvalidOperationException)
            {
                // 已经自己退了
            }

            OpenWindows.Focus(front);
            report.Append($"\n**{(failures == 0 ? "全过" : $"{failures} 条不对")}**\n");
            await File.WriteAllTextAsync(Path.Combine(directory, "report.md"), report.ToString());
            Environment.Exit(0);
        }
    }

    private static async Task LayoutAsync(IntPtr plain, IntPtr minimum, IntPtr sized, Action<bool, string> check, StringBuilder report)
    {
        Features.Set(Feature.WindowLayout, true);
        await Task.Delay(400);
        var work = Displays.All()[0].Work;
        var (left, top, width, height) = ((double)work.Left, (double)work.Top, (double)work.Width, (double)work.Height);
        report.Append($"\n主屏工作区 {work.Left},{work.Top} {work.Width} × {work.Height}\n\n");

        async Task<RectInt32> DoAsync(IntPtr window, string action)
        {
            OpenWindows.Focus(window);
            await Task.Delay(120);
            if ((IntPtr)Foreground.Get() != window)
            {
                report.Append($"（{action}：试验窗口没到前台）\n");
            }

            WindowLayoutHost.Perform(action);
            await Task.Delay(350);
            return Visible(window);
        }

        bool Near(RectInt32 got, double x, double y, double w, double h)
            => Math.Abs(got.X - x) <= 1.5 && Math.Abs(got.Y - y) <= 1.5 && Math.Abs(got.Width - w) <= 1.5 && Math.Abs(got.Height - h) <= 1.5;

        var original = Visible(plain);
        foreach (var (action, x, y, w, h) in new[]
                 {
                     (WindowLayoutActions.LeftHalf, 0d, 0d, 1 / 2d, 1d), (WindowLayoutActions.RightHalf, 1 / 2d, 0d, 1 / 2d, 1d),
                     (WindowLayoutActions.TopHalf, 0d, 0d, 1d, 1 / 2d), (WindowLayoutActions.BottomHalf, 0d, 1 / 2d, 1d, 1 / 2d),
                     (WindowLayoutActions.TopLeft, 0d, 0d, 1 / 2d, 1 / 2d), (WindowLayoutActions.TopRight, 1 / 2d, 0d, 1 / 2d, 1 / 2d),
                     (WindowLayoutActions.BottomLeft, 0d, 1 / 2d, 1 / 2d, 1 / 2d), (WindowLayoutActions.BottomRight, 1 / 2d, 1 / 2d, 1 / 2d, 1 / 2d),
                     (WindowLayoutActions.FirstThird, 0d, 0d, 1 / 3d, 1d), (WindowLayoutActions.CenterThird, 1 / 3d, 0d, 1 / 3d, 1d),
                     (WindowLayoutActions.LastThird, 2 / 3d, 0d, 1 / 3d, 1d), (WindowLayoutActions.FirstTwoThirds, 0d, 0d, 2 / 3d, 1d),
                     (WindowLayoutActions.LastTwoThirds, 1 / 3d, 0d, 2 / 3d, 1d),
                 })
        {
            var got = await DoAsync(plain, action);
            check(Near(got, left + x * width, top + y * height, w * width, h * height), $"{action}：{Text(got)}");
        }

        var filled = await DoAsync(plain, WindowLayoutActions.Maximize);
        check(IsZoomed(plain) && Near(filled, left, top, width, height), $"最大化是系统的最大化：{Text(filled)}");
        var almost = await DoAsync(plain, WindowLayoutActions.AlmostMaximize);
        check(!IsZoomed(plain) && almost.Width < width && almost.X > left && Math.Abs(almost.X - left - (left + width - almost.X - almost.Width)) <= 2,
            $"几乎最大化：四周留边 {Text(almost)}");
        await DoAsync(plain, WindowLayoutActions.TopLeft);
        var centered = await DoAsync(plain, WindowLayoutActions.Center);
        check(Near(centered, left + width / 4, top + height / 4, width / 2, height / 2), $"居中、大小不变：{Text(centered)}");
        var back = await DoAsync(plain, WindowLayoutActions.Restore);
        check(Near(back, original.X, original.Y, original.Width, original.Height), $"还原到最早：{Text(back)}（原来 {Text(original)}）");

        var small = await DoAsync(minimum, WindowLayoutActions.LastThird);
        check(Math.Abs(small.X + small.Width - left - width) <= 1.5 && small.Width > width / 3, $"放不下三分之一的靠右贴着：{Text(small)}");
        small = await DoAsync(minimum, WindowLayoutActions.CenterThird);
        check(Math.Abs(small.X - left - (left + width - small.X - small.Width)) <= 2, $"放不下的在中间：{Text(small)}");
        var before = Visible(sized);
        var moved = await DoAsync(sized, WindowLayoutActions.RightHalf);
        check(moved.Width == before.Width && moved.Height == before.Height && Math.Abs(moved.X + moved.Width - left - width) <= 1.5,
            $"大小不许改的只挪、靠右：{Text(moved)}");
        var single = Displays.All().Count == 1;
        var stays = await DoAsync(plain, WindowLayoutActions.NextDisplay);
        check(!single || Near(stays, back.X, back.Y, back.Width, back.Height), single ? "只有一块屏：换屏不动" : $"换到下一块屏：{Text(stays)}");
        if (!single)
        {
            await DoAsync(plain, WindowLayoutActions.PreviousDisplay);
        }
    }

    private static async Task SwitcherAsync(
        IntPtr plain, IntPtr minimum, IntPtr sized, string directory, Action<bool, string> check, StringBuilder report)
    {
        report.Append('\n');
        var settings = SettingsService.Current;
        Features.Set(Feature.WindowSwitcher, true);
        await Task.Delay(400);
        // 先后：普通的最近用过，然后是固定的、最小尺寸的那扇
        foreach (var window in new[] { minimum, sized, plain })
        {
            OpenWindows.Focus(window);
            await Task.Delay(250);
        }

        var watch = Stopwatch.StartNew();
        var all = OpenWindows.List(settings.SwitcherExcludedApps);
        report.Append($"列一遍 {all.Count} 扇 {watch.ElapsedMilliseconds} ms\n");
        var ours = OpenWindows.Ordered(all).Where(entry => entry.Id == plain || entry.Id == minimum || entry.Id == sized).ToList();
        check(ours.Select(entry => (IntPtr)entry.Id).SequenceEqual(new[] { plain, sized, minimum }), "三扇都列得出来，按最近用过的先后");
        check(all.All(entry => !entry.AppName.Contains("Application Frame Host", StringComparison.OrdinalIgnoreCase)), "没有一扇写成商店应用的外壳");

        // 快按一下（没有按着的修饰键）：不弹面板，直接回上一扇
        settings.SwitcherRelease = "focus";
        var chord = new HotKeyChord(0xC0, HotKeyModifiers.Alt);
        WindowSwitcherHost.Trigger(SwitcherScope.FrontApp, chord, Environment.TickCount64);
        await Task.Delay(400);
        check(!WindowSwitcherHost.IsOpen && (IntPtr)Foreground.Get() == sized, "快按一下：直接到上一扇、不弹面板");
        WindowSwitcherHost.Trigger(SwitcherScope.FrontApp, chord, Environment.TickCount64);
        await Task.Delay(400);
        check((IntPtr)Foreground.Get() == plain, "再快按一下：回来");

        settings.SwitcherRelease = "stay";
        OpenWindows.Minimize(minimum);
        await Task.Delay(400);
        foreach (var look in new[] { "thumbnails", "icons", "titles" })
        {
            settings.SwitcherLook = look;
            OpenWindows.Focus(plain);
            await Task.Delay(200);
            WindowSwitcherHost.Trigger(SwitcherScope.FrontApp, chord, Environment.TickCount64);
            await Task.Delay(900);
            check(WindowSwitcherHost.IsOpen, $"{look}：保持开着");
            var area = Visible(WindowSwitcherHost.HandleForProbe);
            using (var strip = ScreenStrip.Start(area))
            {
                await Task.Delay(400);
                if (await strip.StopAsync() is { Count: > 0 } frames)
                {
                    await ScreenStrip.SavePngAsync(Path.Combine(directory, $"switcher-{look}.png"), frames[^1].Pixels, strip.Width, strip.Height);
                }
            }

            WindowSwitcherHost.Close();
            await Task.Delay(400);
            check(!WindowSwitcherHost.IsOpen && (IntPtr)Foreground.Get() == plain, $"{look}：收起，前台还是原来那扇 {Text(area)}");
        }

        settings.SwitcherLook = "thumbnails";
        settings.SwitcherReplacesAltTab = true;
        SettingsService.Save();
        await Task.Delay(500);
        settings.SwitcherReplacesAltTab = false;
        SettingsService.Save();
        await Task.Delay(1500);
        report.Append("换掉 Alt+Tab 开、关各一次：看日志 switcher.hook-on / switcher.hook-off 成对\n");
    }

    private static string Text(RectInt32 rect) => $"{rect.X},{rect.Y} {rect.Width} × {rect.Height}";

    /// <summary>系统说的看得见的框（DWM 扩展边框，物理像素）。</summary>
    private static RectInt32 Visible(IntPtr window)
        => DwmGetWindowAttribute(window, 9, out var rect, Marshal.SizeOf<Edges>()) == 0
            ? new RectInt32(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : default;

    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, int attribute, out Edges value, int size);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowW(string? type, string title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(IntPtr window);
}
