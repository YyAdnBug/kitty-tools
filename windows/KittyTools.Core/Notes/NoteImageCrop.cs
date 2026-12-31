// 便签图片裁切的几何（mac Notes/NoteImageCrop.swift 的 enum NoteImageCrop）：有哪几档比例、换一档时框怎么放、拖把手到最小边、交出去的像素框。
// 拖边拖角、锁比例、越过对边翻过去用截图框选那一套（RegionMath）。坐标是转正之后的像素、左上角原点（mac 是左下角，交出去才翻；
// NoteImageStore.CropAsync 要的就是左上角，这里不用翻）。界面在 NoteImageCropLayer。
namespace KittyTools.Core.Notes;

public static class NoteImageCrop
{
    /// <summary>框至少这么多像素（图本身更小就按图）。</summary>
    public const double MinPixels = 16;

    /// <summary>比例（宽 / 高；null = 自由）。「原比例」按这张图算。</summary>
    public static IReadOnlyList<(string Title, double? Value)> Ratios(double width, double height) => new (string, double?)[]
    {
        (T("自由"), null),
        (T("原比例"), width / Math.Max(height, 1)),
        ("1:1", 1),
        ("4:3", 4.0 / 3),
        ("3:4", 3.0 / 4),
        ("16:9", 16.0 / 9),
        ("9:16", 9.0 / 16),
    };

    /// <summary>选了一个比例：这个比例下整张图里放得下的最大的框，中心尽量对着现在的框（夹进整张图）。反复换比例不会越换越小。</summary>
    public static RectD Fitted(double ratio, RectD around, RectD bounds)
    {
        var width = bounds.Width;
        var height = width / ratio;
        if (height > bounds.Height)
        {
            height = bounds.Height;
            width = height * ratio;
        }

        return new RectD(
            Math.Min(Math.Max(around.MidX - width / 2, bounds.X), bounds.Right - width),
            Math.Min(Math.Max(around.MidY - height / 2, bounds.Y), bounds.Bottom - height), width, height);
    }

    /// <summary>拖把手：从按下时的框 start 出发，把手管的边移到 point；小过最小边就停在上一个（current）。</summary>
    public static RectD Resized(RectD start, RectD current, SelectionHandle handle, PointD point, RectD bounds, double? ratio)
    {
        var next = RegionMath.Resized(start, handle, point, bounds, ratio);
        return next.Width >= Math.Min(MinPixels, bounds.Width) - 0.01 && next.Height >= Math.Min(MinPixels, bounds.Height) - 0.01 ? next : current;
    }

    /// <summary>交出去的像素框：四条边各自取整、夹进整张图。就是整张图（没裁）或者取整后没了给 null。</summary>
    public static (int X, int Y, int Width, int Height)? PixelRect(RectD rect, int imageWidth, int imageHeight)
    {
        static int Edge(double value, int limit) => (int)Math.Min(Math.Max(Math.Round(value, MidpointRounding.AwayFromZero), 0), limit);

        var (left, right) = (Edge(rect.X, imageWidth), Edge(rect.Right, imageWidth));
        var (top, bottom) = (Edge(rect.Y, imageHeight), Edge(rect.Bottom, imageHeight));
        if (right - left < 1 || bottom - top < 1 || (left == 0 && top == 0 && right == imageWidth && bottom == imageHeight))
        {
            return null;
        }

        return (left, top, right - left, bottom - top);
    }
}
