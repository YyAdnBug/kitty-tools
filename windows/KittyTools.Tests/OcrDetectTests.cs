// 识字第一步的后处理（PLAN-v59 §3.2）：手画的概率图 → 框、外扩、排序、抠图。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrDetectTests
{
    private const int MapWidth = 320;
    private const int MapHeight = 160;

    /// <summary>以 (centerX, centerY) 为中心、斜 degrees 度的一块填上 value。</summary>
    private static void Fill(float[] map, double centerX, double centerY, double width, double height, double degrees = 0, float value = 0.9f)
    {
        var (cos, sin) = (Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180));
        for (var y = 0; y < MapHeight; y++)
        {
            for (var x = 0; x < MapWidth; x++)
            {
                var (dx, dy) = (x - centerX, y - centerY);
                if (Math.Abs(dx * cos + dy * sin) <= width / 2 && Math.Abs(dy * cos - dx * sin) <= height / 2)
                {
                    map[y * MapWidth + x] = value;
                }
            }
        }
    }

    private static List<OcrQuad> Boxes(float[] map, int scale = 1) => OcrDetect.Boxes(map, MapWidth, MapHeight, MapWidth * scale, MapHeight * scale);

    [TestMethod]
    public void InputSize_SnapsTo32AndCapsTheLongSide()
    {
        Assert.AreEqual((640, 320), OcrDetect.InputSize(640, 320));
        Assert.AreEqual((640, 320), OcrDetect.InputSize(650, 310));
        // 短边不足 64 放大到 64
        Assert.AreEqual((320, 64), OcrDetect.InputSize(160, 32));
        Assert.AreEqual((4000, 512), OcrDetect.InputSize(8000, 1000));
        Assert.AreEqual((64, 64), OcrDetect.InputSize(1, 1));
        // 再极端也不能是 0
        var (w, h) = OcrDetect.InputSize(20000, 3);
        Assert.IsTrue(w is > 0 and <= 4000 && h == 32);
    }

    [TestMethod]
    public void Input_IsNormalizedBgrPlanes()
    {
        var data = OcrDetect.Input([255, 0, 128, 255, 0, 255, 0, 255], 2, 1);
        Assert.AreEqual(6, data.Length);
        Assert.AreEqual((1 - 0.485) / 0.229, data[0], 1e-4);
        Assert.AreEqual(-0.485 / 0.229, data[1], 1e-4);
        Assert.AreEqual(-0.456 / 0.224, data[2], 1e-4);
        Assert.AreEqual((1 - 0.456) / 0.224, data[3], 1e-4);
        Assert.AreEqual((128 / 255.0 - 0.406) / 0.225, data[4], 1e-4);
    }

    [TestMethod]
    public void Boxes_GrowsAStraightLineByTheUnclipAmount()
    {
        var map = new float[MapWidth * MapHeight];
        Fill(map, 100, 50, 120, 10);
        var box = Boxes(map).Single();
        // 像素 40–160 × 45–55：宽 120、高 10，每边扩 120 × 10 × 1.4 ÷ 260 = 6.46
        Assert.AreEqual(new RectD(34, 39, 132, 22), box.Bounds);
        Assert.AreEqual(box.TopLeft.Y, box.TopRight.Y);
        // 概率图比原图小一半：框按比例放回去
        Assert.AreEqual(new RectD(67, 77, 266, 46), Boxes(map, 2).Single().Bounds);
    }

    [TestMethod]
    public void Boxes_FollowsATiltedLine()
    {
        var map = new float[MapWidth * MapHeight];
        Fill(map, 160, 80, 240, 14, degrees: 3);
        var box = Boxes(map).Single();
        var angle = Math.Atan2(box.TopRight.Y - box.TopLeft.Y, box.TopRight.X - box.TopLeft.X) * 180 / Math.PI;
        Assert.AreEqual(3, angle, 0.5);
        // 摆正以后的高是字的高 + 两边外扩（不是斜着的外接矩形那么高）
        Assert.AreEqual(14 + 2 * 9.3, box.Height, 2.5);
        Assert.IsTrue(box.Bounds.Height > box.Height + 8);
        Assert.IsTrue(box.TopLeft.X < box.TopRight.X && box.TopLeft.Y < box.BottomLeft.Y);
    }

    [TestMethod]
    public void Boxes_KeepsNeighborsApartAndDropsNoise()
    {
        var map = new float[MapWidth * MapHeight];
        Fill(map, 60, 40, 80, 10);
        Fill(map, 160, 40, 80, 10);
        // 太小
        Fill(map, 250, 40, 2, 2);
        // 太淡：过了像素的门槛 0.2，没过框的门槛 0.45
        Fill(map, 100, 100, 120, 10, value: 0.3f);
        var boxes = OcrDetect.Sort(Boxes(map));
        Assert.AreEqual(2, boxes.Count);
        Assert.IsTrue(boxes[0].Bounds.Right < boxes[1].Bounds.X);
        Assert.AreEqual(0, Boxes(new float[MapWidth * MapHeight]).Count);
    }

    [TestMethod]
    public void Boxes_StayInsideTheImage()
    {
        var map = new float[MapWidth * MapHeight];
        Fill(map, 0, 0, 200, 20);
        var bounds = Boxes(map).Single().Bounds;
        Assert.AreEqual(0, bounds.X);
        Assert.AreEqual(0, bounds.Y);
        Array.Fill(map, 0.9f);
        Assert.AreEqual(new RectD(0, 0, MapWidth, MapHeight), Boxes(map).Single().Bounds);
    }

    private static OcrQuad Straight(double x, double y, double width = 40, double height = 20)
        => new(new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height));

    [TestMethod]
    public void Sort_ReadsRowsLeftToRight()
    {
        // 第二行右边那块比左边高 6 像素：还是同一行
        var sorted = OcrDetect.Sort([Straight(200, 54), Straight(10, 60), Straight(100, 0), Straight(10, 4), Straight(0, 100)]);
        CollectionAssert.AreEqual(
            new[] { (10.0, 4.0), (100, 0), (10, 60), (200, 54), (0, 100) },
            sorted.Select(box => (box.TopLeft.X, box.TopLeft.Y)).ToArray());
    }

    [TestMethod]
    public void MinAreaRect_HandlesDegenerateInput()
    {
        Assert.AreEqual(new RectD(5, 5, 0, 0), OcrDetect.MinAreaRect([new(5, 5)]).Bounds);
        Assert.AreEqual(new RectD(1, 2, 3, 0), OcrDetect.MinAreaRect([new(1, 2), new(4, 2)]).Bounds);
        // 一条线上的点：面积 0，也要给出四个角
        Assert.AreEqual(3, OcrDetect.MinAreaRect([new(0, 0), new(1, 0), new(2, 0), new(3, 0)]).Width);
    }

    [TestMethod]
    public void Crop_CopiesStraightBoxesAndTurnsTiltedOnes()
    {
        const int width = 40, height = 30;
        var bgra = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bgra[(y * width + x) * 4] = (byte)x;
                bgra[(y * width + x) * 4 + 1] = (byte)y;
            }
        }

        var (crop, w, h) = OcrDetect.Crop(bgra, width, height, Straight(5, 6, 20, 10));
        Assert.AreEqual((20, 10), (w, h));
        Assert.AreEqual((5, 6), ((int)crop[0], (int)crop[1]));
        Assert.AreEqual((24, 15), ((int)crop[^4], (int)crop[^3]));

        // 斜的：抠出来的大小是摆正以后的，左上角的像素就在框的左上角旁边
        var tilted = new OcrQuad(new(8, 4), new(28, 8), new(26, 18), new(6, 14));
        (crop, w, h) = OcrDetect.Crop(bgra, width, height, tilted);
        Assert.AreEqual((20, 10), (w, h));
        Assert.AreEqual(8, crop[0], 1);
        Assert.AreEqual(4, crop[1], 1);
        Assert.AreEqual(26, crop[^4], 1);
        Assert.AreEqual(17, crop[^3], 1);
        // 伸到图外的不越界
        Assert.AreEqual(30 * 40 * 4, OcrDetect.Crop(bgra, width, height, Straight(30, 20, 30, 40)).Bgra.Length);
    }

    [TestMethod]
    public void Map_TurnsCropPixelsBackIntoImagePixels()
    {
        Assert.AreEqual(new RectD(15, 24, 10, 5), Straight(10, 20, 40, 20).Map(5, 4, 15, 9, 40, 20));
        // 斜框取外接矩形
        var bounds = new OcrQuad(new(0, 0), new(100, 10), new(98, 30), new(-2, 20)).Map(0, 0, 50, 10, 100, 20);
        Assert.AreEqual(-1, bounds.X, 1e-9);
        Assert.AreEqual(0, bounds.Y, 1e-9);
        Assert.AreEqual(15, bounds.Bottom, 1e-9);
    }
}
