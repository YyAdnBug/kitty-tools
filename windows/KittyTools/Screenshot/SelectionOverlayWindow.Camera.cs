// 遮罩里跟录屏摄像头有关的几样（PLAN-v52，照 mac SelectionView.syncCamera / recordBarPlacement 和 RecordBar 的摄像头开关）：
// 录制条上「摄像头」那颗的图、点小窗的 ✕ 时它跟着变回关、录制条此刻该在的位置（小窗让开它）。小窗什么时候出来、跟着选区走在 ScreenshotSession.Camera.cs。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>录制条多大（DIP）：量到过一次就用量到的，第一次框选时它还没露出来，先按这个估。</summary>
    private static Windows.Foundation.Size _recordBarSize = new(301, 40);

    /// <summary>录制条上各颗开关按设置重画一遍。</summary>
    private List<Action>? _recordToggles;

    /// <summary>正在拖出新的一框：这时的选区还不算定（mac isAdjusting 的反面），小窗先不跟。拖边、平移、调好了都算定了。</summary>
    internal bool IsDrawing => _drag == DragKind.Draw;

    /// <summary>录制条建好时接上：选区、开关一变就会重画，每次画完看一眼小窗该在哪（排到这一帧后面：画到一半不建窗口）。</summary>
    private void HookCamera(List<Action> toggles)
    {
        _recordToggles = toggles;
        _canvas.Draw += OnDrawnForCamera;
        Closed += (_, _) => _canvas.Draw -= OnDrawnForCamera;
    }

    private void OnDrawnForCamera(CanvasControl sender, CanvasDrawEventArgs args) => DispatcherQueue.TryEnqueue(_session.SyncCamera);

    /// <summary>点小窗的 ✕ 关掉了摄像头：录制条那颗跟着变回关。</summary>
    internal void CameraDismissed()
    {
        foreach (var apply in _recordToggles ?? new List<Action>())
        {
            apply();
        }

        if (_key)
        {
            Announce(T("摄像头：关"));
        }
    }

    /// <summary>
    /// 录制条此刻该在的位置（屏幕物理像素）：拖选区时它淡出、松手后 40 毫秒才长出来，按这里现算的小窗才跟得上（算法同 PositionToolbar）。
    /// </summary>
    internal PixelRect RecordBarFrame()
    {
        if (_toolbar.Visibility == Visibility.Visible && _toolbar.DesiredSize.Width > 0)
        {
            _recordBarSize = _toolbar.DesiredSize;
        }

        var (width, height) = (_recordBarSize.Width, _recordBarSize.Height);
        var dip = ToDip(VisiblePart(_session.Selection));
        var selection = new RectD(dip.X, dip.Y, dip.Width, dip.Height);
        var (screenWidth, screenHeight) = (_screen.Width / _scale, _screen.Height / _scale);
        var (x, y, _) = _toolbarOrigin is { } dragged
            ? SelectionChrome.DraggedToolbar(dragged.X, dragged.Y, width, height, selection, screenWidth, screenHeight)
            : SelectionChrome.Toolbar(
                selection, width, height, 0, screenWidth, screenHeight,
                alignRight: SettingsService.Current.ScreenshotToolbarAlign != "center");
        return new PixelRect(
            _screen.Bounds.Left + (int)Math.Round(x * _scale), _screen.Bounds.Top + (int)Math.Round(y * _scale),
            (int)Math.Round(width * _scale), (int)Math.Round(height * _scale));
    }

    /// <summary>
    /// 「摄像头」的图（mac video.fill / video.slash.fill）：开 = 强调色的摄像机；关 = 栏上字色的，多一道左上到右下的斜线——两态换形状，不只换颜色。
    /// 两套图标字体里都没有带斜线的，两态都自己画，机身和镜头是同一副，换的时候不跳。录制条和录制控制条共用。
    /// </summary>
    internal static FrameworkElement CameraMark(bool on)
    {
        // 16 × 16 的框：机身 10 × 10 落在整像素上（100% 也利落）、镜头隔 1。关着的机身沿斜线切成两半，斜线两边各空出 1.1——
        // 真的空着，底下是什么颜色（栏、悬停底）都透得出来
        const string lens = "M12 6.4L14.3 4.4C15.05 3.75 16 4.1 16 5L16 11C16 11.9 15.05 12.25 14.3 11.6L12 9.6Z";
        const string whole = "M3.2 3L8.8 3C10.02 3 11 3.98 11 5.2L11 10.8C11 12.02 10.02 13 8.8 13L3.2 13C1.98 13 1 12.02 1 10.8L1 5.2C1 3.98 1.98 3 3.2 3Z";
        const string halves =
            "M3.47 3L8.8 3C10.02 3 11 3.98 11 5.2L11 10.53Z " +
            "M1 5.47L8.53 13L3.2 13C1.98 13 1 12.02 1 10.8Z";
        const string slash =
            "M1.16 2.24L11.76 12.84C12.01 13.09 12.01 13.51 11.76 13.76C11.51 14.01 11.09 14.01 10.84 13.76L0.24 3.16C0 2.91 0 2.49 0.24 2.24C0.49 1.99 0.91 1.99 1.16 2.24Z";
        return new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = KindTile.Geometry(on ? $"F1 {whole} {lens}" : $"F1 {halves} {slash} {lens}"),
            Fill = new SolidColorBrush(on ? Accent : Theme.Shot.HudLabel),
            Width = 16,
            Height = 16,
            Stretch = Stretch.None,
        };
    }
}
