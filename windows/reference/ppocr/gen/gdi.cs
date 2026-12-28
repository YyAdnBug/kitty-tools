// GDI+ 生成三张：ClearType 彩边字（13），拍照样的纸质通知（14、15）。PowerShell 5.1 Add-Type 编译调用。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

public static class Gdi
{
    public static void ClearType(string path, string[] lines, string[] backs)
    {
        using (var bmp = new Bitmap(520, 40 + lines.Length * 40, PixelFormat.Format24bppRgb))
        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Microsoft YaHei", 14, GraphicsUnit.Pixel))
        {
            g.Clear(Color.FromArgb(0xED, 0xED, 0xED));
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            for (var i = 0; i < lines.Length; i++)
            {
                var size = g.MeasureString(lines[i], font);
                var y = 20 + i * 40;
                using (var b = new SolidBrush(ColorTranslator.FromHtml(backs[i])))
                {
                    g.FillRectangle(b, 16, y, size.Width + 20, 30);
                }
                g.DrawString(lines[i], font, Brushes.Black, 26, y + 6);
            }
            bmp.Save(path, ImageFormat.Png);
        }
    }

    public static void Photo(string path, string[] lines, float fontPx, float angle, float blur, int seed, int width, int height)
    {
        using (var paper = new Bitmap(width, height, PixelFormat.Format24bppRgb))
        {
            using (var g = Graphics.FromImage(paper))
            using (var font = new Font("SimHei", fontPx, GraphicsUnit.Pixel))
            using (var title = new Font("SimHei", fontPx * 1.4f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                // 不均匀的光：左上亮、右下暗
                using (var lg = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(246, 243, 232), Color.FromArgb(196, 190, 172), 35f))
                {
                    g.FillRectangle(lg, 0, 0, width, height);
                }
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.TranslateTransform(width / 2f, height / 2f);
                g.RotateTransform(angle);
                g.TranslateTransform(-width / 2f, -height / 2f);
                var ink = new SolidBrush(Color.FromArgb(48, 44, 40));
                var y = fontPx * 1.6f;
                for (var i = 0; i < lines.Length; i++)
                {
                    var f = i == 0 ? title : font;
                    var w = g.MeasureString(lines[i], f).Width;
                    var x = i == 0 ? (width - w) / 2 : fontPx * 1.8f;
                    g.DrawString(lines[i], f, ink, x, y);
                    y += (i == 0 ? 2.2f : 1.75f) * fontPx;
                }
            }

            // 糊：缩小再放大
            var sw = (int)(width * blur);
            var sh = (int)(height * blur);
            using (var small = new Bitmap(sw, sh, PixelFormat.Format24bppRgb))
            using (var result = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.DrawImage(paper, 0, 0, sw, sh);
                }
                using (var g = Graphics.FromImage(result))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.DrawImage(small, 0, 0, width, height);
                }

                // 噪点
                var data = result.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
                var bytes = new byte[data.Stride * height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                var rng = new Random(seed);
                for (var i = 0; i < bytes.Length; i++)
                {
                    var v = bytes[i] + (rng.NextDouble() + rng.NextDouble() + rng.NextDouble() - 1.5) * 18;
                    bytes[i] = (byte)Math.Max(0, Math.Min(255, v));
                }
                Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
                result.UnlockBits(data);
                result.Save(path, ImageFormat.Png);
            }
        }
    }
}
