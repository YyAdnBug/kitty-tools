// 遮罩里跟录屏摄像头有关的几样（PLAN-v52，照 mac SelectionView.syncCamera / recordBarPlacement 和 RecordBar 的摄像头开关）：
// 录制条上「摄像头」那颗的图、点小窗的 ✕ 时它跟着变回关、录制条此刻该在的位置（小窗让开它）。小窗什么时候出来、跟着选区走在 ScreenshotSession.Camera.cs。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>录制条多大（DIP）：量到过一次就用量到的，第一次框选时它还没露出来，先按这个估。</summary>
    private static Windows.Foundation.Size _recordBarSize = new(301, 40);

    /// <summary>录制条上各颗开关按设置重画一遍。</summary>
    private List<Action>? _recordToggles;

    /// <summary>正在拖出新的一框：这时的选区还不算定（mac isAdjusting 的反面），小窗先不跟。拖边、平移、调好了都算定了。</summary>
    internal bool IsDrawing => _drag == DragKind.Draw;

    /// <summary>录制条拖开过（开录后控制条接在它那里，RecordingHud.AnchorDragged）。</summary>
    internal bool RecordBarDragged => _session.Mode == ScreenshotMode.Record && _toolbarOrigin is not null;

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
    /// 「摄像头」的图（mac video.fill / video.slash.fill）：开 = 强调色的摄像机；关 = 栏上字色的摄像机压一道斜线（两套图标字体里都没有带斜线的，
    /// 自己画：左上到右下，两边各切出一条栏的底色的缝）——两态换形状，不只换颜色。录制条和录制控制条共用。
    /// </summary>
    internal static FrameworkElement CameraMark(bool on)
    {
        var camera = new FontIcon
        {
            Glyph = Glyphs.VideoFilled,
            FontSize = 16,
            Foreground = new SolidColorBrush(on ? Accent : Theme.Shot.HudLabel),
        };
        if (on)
        {
            return camera;
        }

        static Line Slash(Color color, double thickness) => new()
        {
            X1 = 2.5,
            Y1 = 2.5,
            X2 = 13.5,
            Y2 = 13.5,
            Stroke = new SolidColorBrush(color),
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };

        return new Grid
        {
            Width = 16,
            Height = 16,
            Children = { camera, Slash(Theme.Shot.HudBackground, 3.6), Slash(Theme.Shot.HudLabel, 1.3) },
        };
    }
}
