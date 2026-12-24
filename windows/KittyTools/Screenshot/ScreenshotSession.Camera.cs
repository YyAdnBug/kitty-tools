// 框选时的摄像头小窗（PLAN-v52，照 mac SelectionView.syncCamera、SelectionSession.showCamera / hideCamera / finish 和
// AppDelegate.frozenSelection 的 isPassive）：录屏模式、录制条上开着摄像头、选区定了（松了手）就摆到选区右下角、跟着走，压着录制条就抬到它上面；
// 哪块屏都没有选区了先藏起来（摄像头不停，选好了接着用）；关了就收。框选结束：开录的留给录屏接着用，别的收掉——只收这次框选自己摆出来的。
// 录屏中截图：小窗浮在遮罩上面、不接鼠标（从它上面开始的框选不该变成拖小窗），截完放开。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class ScreenshotSession
{
    /// <summary>这次框选摆出来过小窗。</summary>
    private bool _showsCamera;

    /// <summary>录屏那边的小窗，这次截图期间不接鼠标。</summary>
    private bool _cameraPassive;

    /// <summary>开录了：小窗留给录屏（BeginRecordingSelection）。</summary>
    private bool _handsCameraOver;

    /// <summary>录屏模式的遮罩每次重画完都来看一眼（SelectionOverlayWindow.HookCamera）：没变时什么都不做。</summary>
    public void SyncCamera()
    {
        if (_finished || Mode != ScreenshotMode.Record)
        {
            return;
        }

        if (!SettingsService.Current.RecordCamera)
        {
            if (_showsCamera)
            {
                _showsCamera = false;
                RecordCamera.OnDismiss = null;
                RecordCamera.Close();
            }

            return;
        }

        if (HasSelection && SelectionScreen is { } screen && !_overlays.Any(overlay => overlay.IsDrawing) &&
            _overlays.FirstOrDefault(overlay => overlay.Screen == screen) is { } owner)
        {
            if (!_showsCamera)
            {
                _showsCamera = true;
                RecordCamera.OnDismiss = () =>
                {
                    foreach (var overlay in _overlays)
                    {
                        overlay.CameraDismissed();
                    }
                };
            }

            var region = GlobalRect(screen, Selection);
            var work = Displays.AtPoint(screen.Bounds.Left + screen.Width / 2, screen.Bounds.Top + screen.Height / 2).Work;
            RecordCamera.Follow(
                new PixelRect(region.Left, region.Top, region.Width, region.Height), work, Math.Max(1, screen.Scale), owner.RecordBarFrame());
        }
        else if (_showsCamera)
        {
            RecordCamera.Hide();
        }
    }

    /// <summary>
    /// 遮罩都出来了（ShowOverlays）：录着屏截图时小窗不接鼠标（摄像头还在开、小窗没出来的也先说好）；哪扇遮罩拿了前台都会盖到小窗上面，
    /// 再提回来（mac 小窗的层级本来就比遮罩高）。
    /// </summary>
    private void CameraOverlaysShown()
    {
        if (Mode != ScreenshotMode.Record && (RecordCamera.IsShown || RecordCamera.IsOpening))
        {
            _cameraPassive = true;
            RecordCamera.SetPassive(true);
        }

        foreach (var overlay in _overlays)
        {
            WindowRelease.OnActivated(overlay, _ => CameraBubble.Raise());
        }

        CameraBubble.Raise();
    }

    /// <summary>框选结束（Finish）：放开鼠标；自己摆出来的小窗，开录的留着、别的收掉。</summary>
    private void FinishCamera()
    {
        if (_cameraPassive)
        {
            RecordCamera.SetPassive(false);
        }

        if (!_showsCamera)
        {
            return;
        }

        RecordCamera.OnDismiss = null;
        if (!_handsCameraOver)
        {
            RecordCamera.Close();
        }
    }
}
