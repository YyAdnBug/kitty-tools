// 界面截图自检里摄像头小窗的几张（PLAN-v52）：三档占位、点按圈和按键胶囊（都画在画布上，不建窗口）；自检档里再用假画面（KITTY_FAKE_CAMERA=pattern，不开真的摄像头）
// 把小窗真的摆出来，拍录制条开着摄像头、小窗（左蓝右粉 = 已经左右翻转）、悬停控件、录制控制条开 / 关。图都以 camera- 开头，
// 只跑这几张：KITTY_SNAPSHOT_ONLY=camera。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task SaveCameraAsync(string directory)
    {
        if (!Wanted("camera"))
        {
            return;
        }

        foreach (var size in Enum.GetValues<CameraSize>())
        {
            using var bubble = CameraBubble.RenderForProbe(size, 2, symbol: true);
            await bubble.SaveAsync(Path.Combine(directory, $"camera-bubble-{RecordCameraRules.Key(size)}.png"), CanvasBitmapFileFormat.Png);
        }

        await SaveInputMarksAsync(directory);
        if (!Paths.IsTestProfile)
        {
            return;
        }

        const string fake = "KITTY_FAKE_CAMERA";
        var settings = SettingsService.Current;
        var (before, on) = (Environment.GetEnvironmentVariable(fake), settings.RecordCamera);
        Environment.SetEnvironmentVariable(fake, "pattern");
        settings.RecordCamera = true;
        try
        {
            if (ScreenshotSession.StartSynthetic() is { } overlay)
            {
                await Task.Delay(700);
                overlay.ShowProbeChrome(1);
                await Task.Delay(1200);
                await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "camera-record-bar.png"));
                await WindowShot.SaveAsync(CameraBubble.Handle, Path.Combine(directory, "camera-bubble-live.png"));
                CameraBubble.Hovered?.Invoke(true);
                await Task.Delay(500);
                await WindowShot.SaveAsync(RecordCamera.ControlsHandle, Path.Combine(directory, "camera-controls.png"));
                ScreenshotSession.FinishCurrent();
            }

            var region = new PixelBounds(200, 200, 1000, 700);
            RecordingHud.Show(region);
            await Task.Delay(600);
            await WindowShot.SaveAsync(RecordingHud.HandleForProbe, Path.Combine(directory, "camera-hud-off.png"));
            var display = Displays.AtPoint(600, 450);
            RecordCamera.Follow(new PixelRect(200, 200, 800, 500), display.Work, display.Scale);
            await Task.Delay(600);
            await WindowShot.SaveAsync(RecordingHud.HandleForProbe, Path.Combine(directory, "camera-hud-on.png"));
        }
        finally
        {
            RecordCamera.Close();
            RecordingHud.Hide();
            settings.RecordCamera = on;
            Environment.SetEnvironmentVariable(fake, before);
        }
    }

    /// <summary>
    /// 录屏的点按圈和按键胶囊（InputMarks）：每行从左到右是刚按下、按着、松开后的三拍，三行是左键、右键、深底上的左键；下面两颗胶囊，
    /// 左边那颗的选区很窄、整行字缩小了。
    /// </summary>
    private static async Task SaveInputMarksAsync(string directory)
    {
        const double scale = 2;
        using var canvas = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), 1600, 900, 96);
        using (var ds = canvas.CreateDrawingSession())
        {
            ds.Clear(Windows.UI.Color.FromArgb(255, 245, 245, 247));
            ds.FillRectangle(0, 440, 1600, 460, Windows.UI.Color.FromArgb(255, 30, 30, 32));
            var moments = new (long Now, long UpAt)[] { (40, 0), (500, 0), (240, 20), (300, 20), (380, 20) };
            for (var index = 0; index < moments.Length * 3; index++)
            {
                var (row, (now, upAt)) = (index / moments.Length, moments[index % moments.Length]);
                var ring = new ClickRing(180 + index % moments.Length * 310, 120 + row * 210, row == 1 ? 1 : 0, 0, upAt);
                if (RecordingOverlay.RingAt(ring, now, reduced: false) is { } look)
                {
                    InputMarks.DrawRing(ds, ring, look, scale, Theme.Shot.Accent);
                }
            }

            foreach (var (area, tokens) in new[]
            {
                (new PixelRect(500, 0, 1100, 900), new KeyToken[] { new("Ctrl+Shift+S", 1), new("←", 12), new("Esc", 1) }),
                (new PixelRect(100, 640, 260, 260), new KeyToken[] { new("Ctrl+Alt+Shift+F12", 1) }),
            })
            {
                var bar = new KeyBar(tokens, 0, 0, InputMarks.TextWidth(tokens), 64, Theme.Shot.HudStroke, Theme.Shot.HudStrokeWidth);
                InputMarks.DrawBar(ds, bar, new KeysLook(1, 1), InputMarks.BarFrame(bar, area, scale), scale);
            }
        }

        await canvas.SaveAsync(Path.Combine(directory, "camera-input.png"), CanvasBitmapFileFormat.Png);
    }
}
