// 图片编解码：剪贴板里的 DIB 转 PNG、PNG 转 CF_DIBV5 用的 DIB，都走 Windows 自带的
// Windows.Graphics.Imaging（不引第三方库）。WinRT 的异步 API 在后台线程上等，别在 UI 线程上阻塞等。
using System.Buffers.Binary;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace KittyTools;

internal readonly record struct DecodedImage(byte[] Png, int Width, int Height);

internal static class ImageCodec
{
    /// <summary>DIB（CF_DIB / CF_DIBV5 的字节）套一个 BITMAPFILEHEADER，交给系统解码，再编码成 PNG。</summary>
    public static async Task<DecodedImage?> DibToPngAsync(byte[] dib)
    {
        if (!TryWrapBmp(dib, out var bmp))
        {
            return null;
        }

        try
        {
            using var stream = await ToStreamAsync(bmp);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var png = await EncodePngAsync(decoder);
            return png is null ? null : new DecodedImage(png, (int)decoder.PixelWidth, (int)decoder.PixelHeight);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>已经是 PNG 的剪贴板内容：只读出尺寸，字节不改（避免二次编码）。</summary>
    public static async Task<DecodedImage?> ReadPngAsync(byte[] png)
    {
        try
        {
            using var stream = await ToStreamAsync(png);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            return new DecodedImage(png, (int)decoder.PixelWidth, (int)decoder.PixelHeight);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 任意系统认得的图片格式（PNG / JPEG / BMP / GIF / TIFF / WebP 扩展装了的话）→ PNG；本来就是 PNG 的字节不改。
    /// 「钉住剪贴板里的图」复制的是图片文件时用（PLAN-v9 F3）。
    /// upright：按照片里记的 EXIF 方向转正（资源管理器右键读图片文件，PLAN-v45 复查 A5，同 mac OCR.image(at:)：手机竖着拍的照片原始像素是横的）。
    /// ponytail: PNG 照旧原样返回、不看方向（PNG 里很少记方向）；要管时 upright 的 PNG 也走下面解码那条。
    /// </summary>
    public static async Task<DecodedImage?> AnyToPngAsync(byte[] data, bool upright = false)
    {
        try
        {
            using var stream = await ToStreamAsync(data);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            if (decoder.DecoderInformation?.CodecId == BitmapDecoder.PngDecoderId)
            {
                return new DecodedImage(data, (int)decoder.PixelWidth, (int)decoder.PixelHeight);
            }

            using var bitmap = upright
                ? await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
                    ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage)
                : await decoder.GetSoftwareBitmapAsync(
                    BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            using var output = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            encoder.SetSoftwareBitmap(bitmap);
            await encoder.FlushAsync();
            return new DecodedImage(await ReadAllAsync(output), bitmap.PixelWidth, bitmap.PixelHeight);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>PNG → BGRA 像素（自上而下）；钉图识字用。</summary>
    public static async Task<(byte[] Bgra, int Width, int Height)?> PngToBgraAsync(byte[] png)
    {
        try
        {
            using var stream = await ToStreamAsync(png);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight);
            var width = bitmap.PixelWidth;
            var height = bitmap.PixelHeight;
            var pixels = new byte[width * height * 4];
            var buffer = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
            bitmap.CopyToBuffer(buffer);
            using (var reader = DataReader.FromBuffer(buffer))
            {
                reader.ReadBytes(pixels);
            }

            return (pixels, width, height);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>BGRA 像素（自上而下）→ PNG；应用图标用。</summary>
    public static async Task<byte[]?> BgraToPngAsync(int width, int height, byte[] bgra)
    {
        try
        {
            var writer = new DataWriter();
            writer.WriteBytes(bgra);
            var buffer = writer.DetachBuffer();
            using var bitmap = new SoftwareBitmap(
                BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
            bitmap.CopyFromBuffer(buffer);
            using var output = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            encoder.SetSoftwareBitmap(bitmap);
            await encoder.FlushAsync();
            return await ReadAllAsync(output);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 等比缩到最长边 <paramref name="maxSide"/> 再编 PNG（截图历史的缩略图，PLAN-v8）；本来就小的原样返回。
    /// </summary>
    public static async Task<byte[]?> ScaledPngAsync(byte[] png, int maxSide)
    {
        try
        {
            using var stream = await ToStreamAsync(png);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var (width, height) = Core.ShotHistoryRules.ThumbnailSize(
                (int)decoder.PixelWidth, (int)decoder.PixelHeight, maxSide);
            if (width == decoder.PixelWidth && height == decoder.PixelHeight)
            {
                return png;
            }

            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            using var output = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            encoder.SetSoftwareBitmap(bitmap);
            encoder.BitmapTransform.ScaledWidth = (uint)width;
            encoder.BitmapTransform.ScaledHeight = (uint)height;
            encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
            await encoder.FlushAsync();
            return await ReadAllAsync(output);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// PNG → 截图存出去的那份（PLAN-v29 S5，Core.ShotFileFormat，同 mac ScreenshotOutput.encode）：按 100% 存时缩到 1 / scale（Fant，同缩略图）；
    /// JPG 时预乘的像素先铺白（不铺透明处是黑的）再编，质量 0.85。写不成给 null。别在 UI 线程上等。
    /// </summary>
    public static async Task<byte[]?> ExportAsync(byte[] png, Core.ShotFileFormat format, double scale)
    {
        try
        {
            using var stream = await ToStreamAsync(png);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            var (width, height) = format.Size(bitmap.PixelWidth, bitmap.PixelHeight, scale);
            SoftwareBitmap? flattened = null;
            try
            {
                if (format.Jpeg)
                {
                    var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                    var buffer = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
                    bitmap.CopyToBuffer(buffer);
                    using (var reader = DataReader.FromBuffer(buffer))
                    {
                        reader.ReadBytes(pixels);
                    }

                    Core.ShotFileFormat.FlattenOnWhite(pixels);
                    var writer = new DataWriter();
                    writer.WriteBytes(pixels);
                    flattened = new SoftwareBitmap(BitmapPixelFormat.Bgra8, bitmap.PixelWidth, bitmap.PixelHeight, BitmapAlphaMode.Ignore);
                    flattened.CopyFromBuffer(writer.DetachBuffer());
                }

                using var output = new InMemoryRandomAccessStream();
                var encoder = format.Jpeg
                    ? await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, new BitmapPropertySet
                    {
                        ["ImageQuality"] = new BitmapTypedValue(Core.ShotFileFormat.JpegQuality, Windows.Foundation.PropertyType.Single),
                    })
                    : await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
                encoder.SetSoftwareBitmap(flattened ?? bitmap);
                if (width != bitmap.PixelWidth || height != bitmap.PixelHeight)
                {
                    encoder.BitmapTransform.ScaledWidth = (uint)width;
                    encoder.BitmapTransform.ScaledHeight = (uint)height;
                    encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
                }

                await encoder.FlushAsync();
                return await ReadAllAsync(output);
            }
            finally
            {
                flattened?.Dispose();
            }
        }
        catch
        {
            return null;
        }
    }

    /// <summary>PNG → CF_DIBV5 的字节（32 位 BGRA、自下而上）。</summary>
    public static async Task<byte[]?> PngToDibAsync(byte[] png)
    {
        try
        {
            using var stream = await ToStreamAsync(png);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Straight);
            var width = bitmap.PixelWidth;
            var height = bitmap.PixelHeight;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            var buffer = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
            bitmap.CopyToBuffer(buffer);
            using (var reader = DataReader.FromBuffer(buffer))
            {
                reader.ReadBytes(pixels);
            }

            const int headerSize = 124; // BITMAPV5HEADER
            var dib = new byte[headerSize + pixels.Length];
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(0), headerSize);
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(4), width);
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(8), height);
            BinaryPrimitives.WriteInt16LittleEndian(dib.AsSpan(12), 1);
            BinaryPrimitives.WriteInt16LittleEndian(dib.AsSpan(14), 32);
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(16), 3); // BI_BITFIELDS
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(20), pixels.Length);
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(40), 0x00FF0000); // red mask
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(44), 0x0000FF00); // green mask
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(48), 0x000000FF); // blue mask
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(52), unchecked((int)0xFF000000)); // alpha mask
            BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(56), 0x73524742); // LCS_sRGB

            // DIB 的正高度是自下而上；SoftwareBitmap 的行是自上而下，倒着拷。
            for (var row = 0; row < height; row++)
            {
                pixels.AsSpan(row * stride, stride)
                    .CopyTo(dib.AsSpan(headerSize + (height - 1 - row) * stride, stride));
            }

            return dib;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> EncodePngAsync(BitmapDecoder decoder)
    {
        using var output = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
        using var bitmap = await decoder.GetSoftwareBitmapAsync();
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        return await ReadAllAsync(output);
    }

    /// <summary>
    /// 图片字节 → BitmapImage（REVIEW R52：钉图、角落卡、设置里的图标以前各写一份「写进内存流再 SetSource」）。
    /// decodeWidth > 0 时按这个宽（物理像素）解码，省内存。出错照常抛给调用方。UI 线程上调。
    /// </summary>
    public static async Task<Microsoft.UI.Xaml.Media.Imaging.BitmapImage> ToBitmapAsync(byte[] bytes, int decodeWidth = 0)
    {
        using var stream = await ToStreamAsync(bytes);
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        if (decodeWidth > 0)
        {
            bitmap.DecodePixelWidth = decodeWidth;
        }

        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    private static async Task<InMemoryRandomAccessStream> ToStreamAsync(byte[] bytes)
    {
        var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        return stream;
    }

    private static async Task<byte[]> ReadAllAsync(IRandomAccessStream stream)
    {
        stream.Seek(0);
        var size = (uint)stream.Size;
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync(size);
        var bytes = new byte[size];
        reader.ReadBytes(bytes);
        return bytes;
    }

    /// <summary>给 DIB 补 14 字节的 BITMAPFILEHEADER，让系统能当 .bmp 解。</summary>
    private static bool TryWrapBmp(byte[] dib, out byte[] bmp)
    {
        bmp = Array.Empty<byte>();
        if (dib.Length < 40)
        {
            return false;
        }

        var headerSize = BinaryPrimitives.ReadInt32LittleEndian(dib);
        if (headerSize < 40 || headerSize > 4096 || dib.Length < headerSize)
        {
            return false;
        }

        var bitCount = BinaryPrimitives.ReadInt16LittleEndian(dib.AsSpan(14));
        var compression = BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(16));
        var colorsUsed = BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(32));
        long paletteBytes = 0;
        if (bitCount is > 0 and <= 8)
        {
            var colors = colorsUsed > 0 && colorsUsed <= 256 ? colorsUsed : 1 << bitCount;
            paletteBytes = colors * 4L;
        }

        // BITMAPINFOHEADER 的 BI_BITFIELDS：三个掩码跟在头后面。
        if (compression == 3 && headerSize == 40 && bitCount is 16 or 32)
        {
            paletteBytes += 12;
        }

        var offset = 14 + headerSize + paletteBytes;
        if (offset > 14L + dib.Length)
        {
            return false;
        }

        bmp = new byte[14 + dib.Length];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(2), bmp.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10), (int)offset);
        dib.CopyTo(bmp, 14);
        return true;
    }
}
