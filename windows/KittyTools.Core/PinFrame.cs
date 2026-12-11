// 钉图开多大、开在哪（纯函数，配单测；照 mac PinBoard.restoredFrame，复查 B5）：宽照选区，高按图自己的宽高比重算，太高的等比缩到
// 可见区高度的 90%；顶边对齐选区、底边不出可见区。图和选区同比例（差不到一个像素）的照原样——框选截图、钉到鼠标旁边都是这样；
// 长截图（历史里记的是选区，图长得多）、带阴影的窗口截图（钉的是中间的窗口本体）不再被压扁。物理像素、y 朝下。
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
}
