// 截图历史的网格里拖几张出去时，跟着指针走的那一叠（PLAN-v65，mac ShotHistoryModel.dragPreview + ClipDrag 的 .pile）：
// 拖的那几张的缩略图缩到卡片大小（168 × 112 以内，不放大）、圆角 10、里侧一圈 1.5 的白边，摞在一起、后面的各自歪一点，按住的在最上面、
// 以指针为中心；不止一张时右上角一枚条数。最多画 8 张，再多也是摞在同一处看不出来。一张缩略图都没有（录音）时交回 null，照旧用系统截的那张卡。
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Text;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.UI;

namespace KittyTools;

internal static class ShotHistoryPile
{
    private const int Limit = 8;

    /// <summary>第几张歪多少度（系统的「摞起来」在 mac 上是随机的，这里定死：每次拖都一样）。</summary>
    private static readonly float[] Tilts = { 0, -5, 4, -8, 7, -3, 6, -6 };

    /// <summary>画布（DIP）：168 × 112 歪 8 度也装得下，再给右上角的条数留一点。</summary>
    private const float Width = 204;

    private const float Height = 156;

    public static async Task<(SoftwareBitmap Bitmap, Point Anchor)?> DrawAsync(IReadOnlyList<ShotItem> items, double scale)
    {
        var pictures = new List<(CanvasBitmap Bitmap, double Scale)>();
        try
        {
            var device = CanvasDevice.GetSharedDevice();
            foreach (var item in items.Take(Limit))
            {
                var path = ShotHistory.ThumbnailPath(item.Id);
                if (File.Exists(path))
                {
                    pictures.Add((await CanvasBitmap.LoadAsync(device, path, 96), item.Scale));
                }
            }

            if (pictures.Count == 0)
            {
                return null;
            }

            using var target = new CanvasRenderTarget(device, Width, Height, (float)(96 * scale));
            using (var ds = target.CreateDrawingSession())
            {
                ds.Clear(Color.FromArgb(0, 0, 0, 0));
                var center = new Vector2(Width / 2, Height / 2);
                Rect top = default;
                for (var index = pictures.Count - 1; index >= 0; index--)
                {
                    var (bitmap, shotScale) = pictures[index];
                    var width = bitmap.SizeInPixels.Width / Math.Max(1, shotScale);
                    var height = bitmap.SizeInPixels.Height / Math.Max(1, shotScale);
                    var fit = Math.Min(1, Math.Min(168 / width, 112 / height));
                    width *= fit;
                    height *= fit;
                    top = new Rect(center.X - width / 2, center.Y - height / 2, width, height);
                    ds.Transform = Matrix3x2.CreateRotation(Tilts[index] * MathF.PI / 180, center);
                    using var shape = CanvasGeometry.CreateRoundedRectangle(device, top, 10, 10);
                    using (ds.CreateLayer(1, shape))
                    {
                        ds.DrawImage(bitmap, top);
                        // 裁在形状里面，看得见的是里侧那 1.5
                        ds.DrawGeometry(shape, Color.FromArgb(217, 255, 255, 255), 3);
                    }
                }

                ds.Transform = Matrix3x2.Identity;
                if (items.Count > 1)
                {
                    DrawCount(ds, items.Count, (float)top.Right, (float)top.Top);
                }
            }

            var size = target.SizeInPixels;
            var picture = SoftwareBitmap.CreateCopyFromBuffer(
                target.GetPixelBytes().AsBuffer(), BitmapPixelFormat.Bgra8, (int)size.Width, (int)size.Height, BitmapAlphaMode.Premultiplied);
            picture.DpiX = 96 * scale;
            picture.DpiY = 96 * scale;
            return (picture, new Point(Width / 2, Height / 2));
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.drag-pile-failed {ex.GetType().Name}");
            return null;
        }
        finally
        {
            foreach (var (bitmap, _) in pictures)
            {
                bitmap.Dispose();
            }
        }
    }

    /// <summary>条数：强调色胶囊骑在最上面那张的右上角（mac 是系统画的红色角标）。</summary>
    private static void DrawCount(CanvasDrawingSession ds, int count, float right, float top)
    {
        var text = count.ToString(CultureInfo.CurrentCulture);
        var width = Math.Max(20, 12 + 8 * text.Length);
        var rect = new Rect(Math.Min(Width - width, right - width / 2.0), Math.Max(0, top - 10), width, 20);
        ds.FillRoundedRectangle(rect, 10, 10, Theme.AccentColor);
        using var format = new CanvasTextFormat
        {
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = CanvasHorizontalAlignment.Center,
            VerticalAlignment = CanvasVerticalAlignment.Center,
        };
        ds.DrawText(text, rect, Theme.OnAccentColor, format);
    }
}
