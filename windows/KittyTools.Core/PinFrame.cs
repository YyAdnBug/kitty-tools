// 钉图开多大、开在哪（纯函数，配单测；照 mac PinBoard.restoredFrame，复查 B5）：宽照选区，高按图自己的宽高比重算，太高的等比缩到
// 可见区高度的 90%；顶边对齐选区、底边不出可见区。图和选区同比例（差不到一个像素）的照原样——框选截图、钉到鼠标旁边都是这样；
// 长截图（历史里记的是选区，图长得多）、带阴影的窗口截图（钉的是中间的窗口本体）不再被压扁。物理像素、y 朝下。
// Zoomed / Landed：缩放的一步（PLAN-v50，mac 0ff23d5a「连续缩放不漂」）。ShadowMargin：历史里、角落卡上的图是不是带阴影的窗口截图。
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

    /// <summary>
    /// 这张图四周有没有窗口截图的阴影边：有就交回 margin，没有是 0。只有单独抓的那扇窗口（四周各多 margin 像素）会比当初框的那一块宽、高都多出
    /// 两条边；框选的一样大，长截图只多高，裁过的更小。差两个像素算取整（mac 在历史里另记一个 isWindow，这里不用动库）。
    /// </summary>
    public static int ShadowMargin(int pixelWidth, int pixelHeight, int width, int height, int margin)
        => margin > 0 && pixelWidth - width >= 2 * margin - 2 && pixelHeight - height >= 2 * margin - 2 ? margin : 0;

    /// <summary>窗口落在哪（四舍五入到整像素，至少 1 × 1）。</summary>
    public static (int Left, int Top, int Width, int Height) Landed(RectD frame)
        => ((int)Math.Round(frame.X), (int)Math.Round(frame.Y), Math.Max(1, (int)Math.Round(frame.Width)), Math.Max(1, (int)Math.Round(frame.Height)));
}
