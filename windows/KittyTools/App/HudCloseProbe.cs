// 控制条关掉那一下的逐帧自检（2026-12-08 用户：录音条关掉时先白一下再消失）：`--hud-close-test=<目录>`，只在测试档。
// 屏幕底部先铺一块自己的蓝色底板，录音条（待录、录着）、录屏条依次压在它上面；抓屏只读控制条那一块（ScreenStrip，不存整屏），
// 关掉前后逐帧数「白」像素（RGB 都 > 200）占多少。控制条上本来就有白字，关掉以后应该直接变成底板的蓝，中间不该冒出一大片白。
// 报告写到 <目录>\report.md，每条最白的那一帧存 PNG；跑完就退。
using System.Text;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class HudCloseProbe
{
    public const string ArgumentPrefix = "--hud-close-test";

    /// <summary>关之前录多久、关之后录多久（ms）。</summary>
    private const int BeforeMs = 400;

    private const int AfterMs = 1000;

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
        return Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-hud-close") : path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 控制条关掉那一下\n\n白 = RGB 都 > 200 的像素占控制条那一块的比例。「关之前」是关之前最白的一帧（白字），「关之后」是关掉以后最白的一帧。\n\n");
        var exitCode = 1;
        Window? backdrop = null;
        try
        {
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
            var display = Displays.AtCursor();
            var work = display.Work;
            var width = (int)(900 * display.Scale);
            var height = (int)(260 * display.Scale);
            var area = new RectInt32(work.Left + (work.Width - width) / 2, work.Bottom - height, width, height);
            backdrop = ScreenStrip.ShowBackdrop(area, ColorHelper.FromArgb(255, 30, 90, 200));
            await Task.Delay(900);

            report.Append(await MeasureAsync("录音条（待录）", AudioHud.ShowPending, () => AudioHud.HandleForProbe, AudioHud.Hide, directory, "audio-pending"));
            report.Append(await MeasureAsync("录音条（录着）", () => AudioHud.Show(), () => AudioHud.HandleForProbe, AudioHud.Hide, directory, "audio-recording"));
            // 选区的底边落在底板上半截：录屏条摆在选区下方、整条在底板里
            var region = new PixelBounds(area.X + width / 4, area.Y - height, area.X + width * 3 / 4, area.Y + height / 4);
            report.Append(await MeasureAsync("录屏条", () => RecordingHud.Show(region), () => RecordingHud.HandleForProbe, RecordingHud.Hide, directory, "record"));
            exitCode = 0;
        }
        catch (Exception ex)
        {
            Log.Error("hud-close.failed", ex);
            report.Append($"\n失败：{ex.GetType().Name} {ex.Message}\n");
        }
        finally
        {
            File.WriteAllText(Path.Combine(directory, "report.md"), report.ToString());
            backdrop?.Close();
            Environment.Exit(exitCode);
        }
    }

    private static async Task<string> MeasureAsync(
        string name, Action show, Func<IntPtr> handle, Action hide, string directory, string file)
    {
        show();
        await Task.Delay(900);
        var hwnd = (HWND)handle();
        if (hwnd == default || !PInvoke.GetWindowRect(hwnd, out var rect))
        {
            return $"- {name}：没出来\n";
        }

        using var strip = ScreenStrip.Start(new RectInt32(rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top));
        await Task.Delay(BeforeMs);
        var hiddenAt = strip.Now;
        hide();
        await Task.Delay(AfterMs);
        var frames = await strip.StopAsync();

        var before = frames.Where(frame => frame.Ms < hiddenAt).Select(frame => WhiteShare(frame.Pixels)).DefaultIfEmpty(0).Max();
        var after = frames.Where(frame => frame.Ms >= hiddenAt).Select(frame => (frame, White: WhiteShare(frame.Pixels))).ToList();
        var worst = after.Count > 0 ? after.MaxBy(sample => sample.White) : default;
        if (worst.frame is not null)
        {
            await ScreenStrip.SavePngAsync(Path.Combine(directory, $"{file}-worst.png"), worst.frame.Pixels, strip.Width, strip.Height);
        }

        var text = new StringBuilder($"## {name}\n\n- 窗口 {strip.Width}×{strip.Height} px，关之前 {frames.Count - after.Count} 帧、关之后 {after.Count} 帧\n");
        text.Append($"- 白：关之前最多 {before:P1}，关之后最多 {worst.White:P1}（{file}-worst.png）\n");
        text.Append("- 关之后逐帧（ms：白）：");
        text.Append(string.Join("，", after.Select(sample => $"{sample.frame.Ms - hiddenAt:0}：{sample.White:P0}")));
        text.Append("\n\n");
        return text.ToString();
    }

    /// <summary>RGB 都 > 200 的像素占多少（BGRA）。</summary>
    private static double WhiteShare(byte[] bgra)
    {
        var white = 0;
        for (var index = 0; index + 3 < bgra.Length; index += 4)
        {
            if (bgra[index] > 200 && bgra[index + 1] > 200 && bgra[index + 2] > 200)
            {
                white++;
            }
        }

        return bgra.Length < 4 ? 0 : white / (bgra.Length / 4.0);
    }
}
