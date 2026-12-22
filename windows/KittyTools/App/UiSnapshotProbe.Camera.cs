// 界面截图自检里摄像头小窗的几张（PLAN-v52）：三档占位（画在画布上，不建窗口）；自检档里再用假画面（KITTY_FAKE_CAMERA=pattern，不开真的摄像头）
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
}
