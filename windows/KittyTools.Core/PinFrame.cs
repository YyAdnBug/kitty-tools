// 钉图开多大、开在哪（纯函数，配单测；照 mac PinBoard.restoredFrame，复查 B5）：宽照选区，高按图自己的宽高比重算，太高的等比缩到
// 可见区高度的 90%；顶边对齐选区、底边不出可见区。图和选区同比例（差不到一个像素）的照原样——框选截图、钉到鼠标旁边都是这样；
// 长截图（历史里记的是选区，图长得多）、带阴影的窗口截图（钉的是中间的窗口本体）不再被压扁。物理像素、y 朝下。
// Zoomed / Landed：缩放的一步（PLAN-v50，mac 0ff23d5a「连续缩放不漂」）。ShadowMargin：历史里、角落卡上的图是不是带阴影的窗口截图。
// ZoomRange / ZoomAt / FitsZoomButton：能缩到几倍、缩放滑块停在哪是几倍、多窄时收起缩放那颗圆钮（mac 09fd4633）。
// ResizeHandle / Resize / Dragged / MayNudge（PLAN-v65，照 mac PinPanel 的同名函数）：拖边拖角改大小、边拖边滚轮、方向键微调。
namespace KittyTools.Core;

public static class PinFrame
{
    public static (int Left, int Top, int Width, int Height) Restored(
        int pixelWidth, int pixelHeight, int left, int top, int width, int height, WorkArea visible)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0 || width <= 0 || height <= 0)
        {
            return (left, top, Math.Max(1, width), Math.Max(1, height));
        }

        var aspect = (double)pixelHeight / pixelWidth;
        double fitWidth = width;
        var fitHeight = width * aspect;
        if (Math.Abs(fitHeight - height) <= 1)
        {
            return (left, top, width, height);
        }

        var room = (visible.Bottom - visible.Top) * 0.9;
        if (room > 0 && fitHeight > room)
        {
            fitHeight = room;
            fitWidth = room / aspect;
        }

        var w = Math.Max(1, (int)Math.Round(fitWidth));
        var h = Math.Max(1, (int)Math.Round(fitHeight));
        return (left, Math.Min(top, visible.Bottom - h), w, h);
    }

    /// <summary>
    /// 缩放一步之后的框（PLAN-v50，mac PinView.zoom）：换成 width × height，anchor 那一点在屏幕上不动。**不取整**：窗口只落在整像素上，
    /// 每一步都从落下的框接着算的话，丢掉的零点几一路攒下来，捏几下钉图就漂走了——调用方记着这一份，下一步从它接着算。
    /// </summary>
    public static RectD Zoomed(RectD frame, double width, double height, double anchorX, double anchorY)
        => new(
            anchorX - (anchorX - frame.X) * width / Math.Max(1, frame.Width),
            anchorY - (anchorY - frame.Y) * height / Math.Max(1, frame.Height),
            width, height);

    /// <summary>能缩放到原大的几倍（mac zoomRange）：最小 10%、且宽高都不小于 24 DIP（原图本来更小就是原大），最大 5 倍。</summary>
    public static (double Low, double High) ZoomRange(double width, double height)
        => (Math.Max(Math.Min(1, Math.Max(0.1, 24 / Math.Max(1, width))), Math.Min(1, 24 / Math.Max(1, height))), 5);

    /// <summary>三颗圆钮（缩放、透明度、关闭）放得下吗：窄于 3 × 22 + 2 × 6 + 12 = 90 DIP 时收起缩放那颗（mac placeControls）。</summary>
    public static bool FitsZoomButton(double width) => width >= 3 * 22 + 2 * 6 + 12;

    /// <summary>缩放滑块停在 position 是几倍（mac PinSlider）：刻度是倍数的对数（每倍一样长，小倍数那头也好拖），按整数百分比设、不出范围。</summary>
    public static double ZoomAt(double position, (double Low, double High) range)
        => Math.Clamp(Math.Round(Math.Exp(position) * 100) / 100, range.Low, range.High);

    /// <summary>
    /// 这张图四周有没有窗口截图的阴影边：有就交回 margin，没有是 0。只有单独抓的那扇窗口（四周各多 margin 像素）会比当初框的那一块宽、高都多出
    /// 两条边；框选的一样大，长截图只多高，裁过的更小。差两个像素算取整（mac 在历史里另记一个 isWindow，这里不用动库）。
    /// </summary>
    public static int ShadowMargin(int pixelWidth, int pixelHeight, int width, int height, int margin)
        => margin > 0 && pixelWidth - width >= 2 * margin - 2 && pixelHeight - height >= 2 * margin - 2 ? margin : 0;

    /// <summary>窗口落在哪（四舍五入到整像素，至少 1 × 1）。</summary>
    public static (int Left, int Top, int Width, int Height) Landed(RectD frame)
        => ((int)Math.Round(frame.X), (int)Math.Round(frame.Y), Math.Max(1, (int)Math.Round(frame.Width)), Math.Max(1, (int)Math.Round(frame.Height)));

    /// <summary>
    /// 这一点按下是改大小吗（mac PinPanel.resizeHandle）：离边 6 点以内是边、离角 12 点以内是角；很小的钉图按短边的四分之一封顶，
    /// 中间一半还能拿来挪。point、rect 是像素，dip 是每点几个像素。
    /// </summary>
    public static SelectionHandle? ResizeHandle(PointD point, RectD rect, double dip = 1)
    {
        var most = Math.Min(rect.Width, rect.Height) / 4;
        SelectionHandle? Near(double inner) => RegionMath.HandleAt(point, rect, 4 * dip, Math.Min(inner * dip, most));

        return Near(12) is { } corner && IsCorner(corner) ? corner : Near(6);
    }

    private static bool IsCorner(SelectionHandle handle)
        => handle is SelectionHandle.TopLeft or SelectionHandle.TopRight or SelectionHandle.BottomLeft or SelectionHandle.BottomRight;

    /// <summary>
    /// 拖边、拖角到 point（mac PinPanel.resize）：保持宽高比，不动的是对边的中点 / 对角。拖角时取对角线上离指针最近的一点。
    /// Factor 总是正的（拖过了头是很小的一个数，最小多大归调用方管）。
    /// </summary>
    public static (double Factor, double AnchorX, double AnchorY) Resize(SelectionHandle handle, RectD rect, PointD point)
    {
        var held = handle.PointIn(rect);
        var (anchorX, anchorY) = (2 * rect.MidX - held.X, 2 * rect.MidY - held.Y);
        var (dx, dy) = (held.X - anchorX, held.Y - anchorY);
        var along = (point.X - anchorX) * dx + (point.Y - anchorY) * dy;
        return (Math.Max(along / Math.Max(1e-6, dx * dx + dy * dy), 0.001), anchorX, anchorY);
    }

    /// <summary>
    /// 拖着时钉图此刻在哪（mac PinPanel.dragged）：grip 是指针离它左上角多远，按着时按指针算，不看窗口报的（可能还没跟上）；没按着照窗口的。
    /// </summary>
    public static RectD Dragged(RectD frame, PointD? grip, PointD mouse)
        => grip is { } held ? frame with { X = mouse.X - held.X, Y = mouse.Y - held.Y } : frame;

    /// <summary>
    /// 方向键能不能挪到 next（mac PinView.nudge）：会从每块屏幕上都挪出去的那一下不动；已经在屏幕外的（那块屏拔了）照样能挪回来。
    /// 每块屏往里收 12 点才算看得见。
    /// </summary>
    public static bool MayNudge(RectD now, RectD next, IEnumerable<(RectD Bounds, double Dip)> screens)
    {
        var all = screens.ToList();
        bool Shows(RectD frame) => all.Any(screen =>
        {
            var inset = 12 * screen.Dip;
            return frame.X < screen.Bounds.Right - inset && screen.Bounds.X + inset < frame.Right &&
                   frame.Y < screen.Bounds.Bottom - inset && screen.Bounds.Y + inset < frame.Bottom;
        });

        return Shows(next) || !Shows(now);
    }

    /// <summary>以中心为准缩放（钉上时从 1.04 倍收回来、关掉时缩到 0.92，mac PinPanel.scaled）。</summary>
    public static RectD Scaled(RectD frame, double scale)
        => new(frame.MidX - frame.Width * scale / 2, frame.MidY - frame.Height * scale / 2, frame.Width * scale, frame.Height * scale);

    /// <summary>从 from 到 to 走了 progress（弹簧冲过头时可以大于 1）。</summary>
    public static RectD Lerp(RectD from, RectD to, double progress) => new(
        from.X + (to.X - from.X) * progress, from.Y + (to.Y - from.Y) * progress,
        from.Width + (to.Width - from.Width) * progress, from.Height + (to.Height - from.Height) * progress);
}
