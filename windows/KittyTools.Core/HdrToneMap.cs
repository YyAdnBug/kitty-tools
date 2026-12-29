// HDR 屏截图不过曝（2026-12-08 用户反馈「截图老是 HDR 过曝」）用的纯函数。
// Windows 开着 HDR 时桌面在 16 位浮点里合成（scRGB：线性、BT.709 原色、1.0 = 80 尼特），SDR 白在 SDRWhiteLevel / 1000
// （设置里的「SDR 内容亮度」，280 尼特时是 3.5）。GDI 抓屏和 WGC 的 8 位格式读出来时，普通 8 位窗口系统会换算对，
// 可按 HDR 画的内容（浮点交换链：HDR 视频、浏览器里的 HDR 图、游戏）是不除 SDR 白、直接截到 [0, 1]——2026-12-08 真开 HDR 实测
// （SDR 白 3.5 倍）：中灰 128 截出来 225，白以内的暗橙 243,149,89 成了 255,255,160，比白亮的全成白。这里拿 WGC 抓到的浮点帧
// （RGBA16F）按那块屏的 SDR 白除回来再编成 sRGB：白以内的原样回到屏幕上看到的 8 位值；比 SDR 白还亮的高光按最亮的那个通道
// 等比压到 1，色相不变（各通道各自截会把亮的橙红截成发白的黄）；负值（sRGB 色域外的颜色）夹到 0。
// ponytail: 高光只等比压、不做 BT.2390 那种柔和过渡——SDR 白就是 8 位的顶，留不出余量给高光；要高光层次得换成存 HDR 图（JXR / AVIF）。
namespace KittyTools.Core;

public static class HdrToneMap
{
    /// <summary>编码表的格数：线性 [0, 1] 等分成这么多格查 sRGB 8 位值（16 KB；格宽是最暗几档 sRGB 间距的五分之一，查表不会差一档）。</summary>
    private const int Steps = 16384;

    private static readonly byte[] Encoded = BuildTable();

    /// <summary>编码表的格数（录屏的 GPU 换算把同一张表传给着色器，两边出的 8 位值一样）。</summary>
    public const int EncodeSteps = Steps;

    /// <summary>编码表：第 i 格 = 线性 i / EncodeSteps 的 sRGB 8 位值，共 EncodeSteps + 1 格。</summary>
    public static ReadOnlySpan<byte> EncodeTable => Encoded;

    /// <summary>
    /// DISPLAYCONFIG_SDR_WHITE_LEVEL 的 SDRWhiteLevel（1000 = 80 尼特 = scRGB 的 1.0）→ SDR 白在 scRGB 里是几。
    /// 系统设置的滑块是 80–480 尼特（1000–6000）；读不到（0）、离谱的值按 1（不缩放，和改之前一样）。
    /// </summary>
    public static float WhiteScale(uint sdrWhiteLevel)
        => sdrWhiteLevel is >= 500 and <= 20000 ? sdrWhiteLevel / 1000f : 1f;

    /// <summary>
    /// 一行 RGBA16F（scRGB）→ 一行 BGRA8（sRGB，alpha 255）。<paramref name="whiteScale"/> 是这块屏的 SDR 白（<see cref="WhiteScale"/>）。
    /// rgba 每像素 4 个 Half，bgra 每像素 4 字节，像素数取两边少的那个。
    /// </summary>
    public static void ConvertRow(ReadOnlySpan<Half> rgba, float whiteScale, Span<byte> bgra)
    {
        var inverse = 1f / (whiteScale > 0 ? whiteScale : 1f);
        var pixels = Math.Min(rgba.Length / 4, bgra.Length / 4);
        for (var pixel = 0; pixel < pixels; pixel++)
        {
            var at = pixel * 4;
            var r = Scale((float)rgba[at], inverse);
            var g = Scale((float)rgba[at + 1], inverse);
            var b = Scale((float)rgba[at + 2], inverse);
            var peak = MathF.Max(r, MathF.Max(g, b));
            if (peak > 1f)
            {
                var down = 1f / peak;
                r *= down;
                g *= down;
                b *= down;
            }

            bgra[at] = Encode(b);
            bgra[at + 1] = Encode(g);
            bgra[at + 2] = Encode(r);
            bgra[at + 3] = 255;
        }
    }

    /// <summary>线性 [0, 1] → sRGB 8 位（超出范围的夹到两头）。</summary>
    public static byte Encode(float linear)
    {
        if (!(linear > 0f))
        {
            return 0;
        }

        return linear >= 1f ? (byte)255 : Encoded[(int)(linear * Steps + 0.5f)];
    }

    /// <summary>sRGB 8 位 → 线性 [0, 1]（标准的分段曲线；单测和自检拿它造「SDR 内容在 HDR 合成里是多少」）。</summary>
    public static float Decode(byte value)
    {
        var x = value / 255.0;
        return (float)(x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4));
    }

    /// <summary>除以 SDR 白；负值和 NaN 成 0，无穷大先收到 Half 的最大有限值（之后按最亮通道等比压回 1）。</summary>
    private static float Scale(float value, float inverse)
        => value > 0f ? MathF.Min(value, 65504f) * inverse : 0f;

    private static byte[] BuildTable()
    {
        var table = new byte[Steps + 1];
        for (var index = 0; index <= Steps; index++)
        {
            var x = (double)index / Steps;
            var srgb = x <= 0.0031308 ? x * 12.92 : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055;
            table[index] = (byte)Math.Clamp(Math.Round(srgb * 255), 0, 255);
        }

        return table;
    }
}
