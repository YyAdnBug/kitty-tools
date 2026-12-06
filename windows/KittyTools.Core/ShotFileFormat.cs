// 截图存出去的文件长什么样（PLAN-v29 S5，照 mac 10921d2b ScreenshotOutput.Format）：设置 › 截图 › 高级「存成 JPG」「高缩放的屏按 100% 大小存」，
// 默认都关 = 原大小的 PNG。管落到盘上的那几份：存储、另存为、拖出去、拷贝成文件、共享；拷贝成图像只跟 100%（剪贴板里照旧放 PNG），
// 截图历史里留的原图不跟。JPG 质量 0.85（同 mac）、透明处铺白（FlattenOnWhite）。纯函数，配单测 PlanV29ScreenshotTests。
namespace KittyTools.Core;

public readonly record struct ShotFileFormat(bool Jpeg, bool OneX)
{
    /// <summary>JPG 的质量（同 mac jpegQuality）。</summary>
    public const float JpegQuality = 0.85f;

    public string Extension => Jpeg ? ".jpg" : ".png";

    /// <summary>另存为对话框里那一种类型的名字。</summary>
    public string TypeTitle => Jpeg ? T("JPG 图片") : T("PNG 图片");

    /// <summary>拷贝成图像时用的：只跟 100%（mac forClipboard）。</summary>
    public ShotFileFormat ForClipboard => new(false, OneX);

    /// <summary>拖出去的临时文件按格式分开放（kitty-shots\history\&lt;编号&gt;\&lt;这个&gt;）：换了设置不拿旧格式那份顶替。</summary>
    public string Folder => (Jpeg, OneX) switch
    {
        (true, true) => "jpg-1x",
        (true, false) => "jpg",
        (false, true) => "1x",
        _ => string.Empty,
    };

    /// <summary>scale（截图那块屏的显示缩放）下要不要重编：存 JPG，或按 100% 存且缩放大于 100%。用不着时原样给回 PNG。</summary>
    public bool Changes(double scale) => Jpeg || (OneX && scale > 1);

    /// <summary>存出去的长宽：按 100% 存时除以缩放（四舍五入、至少 1，150% 的 300 × 200 → 200 × 133），否则原样。</summary>
    public (int Width, int Height) Size(int width, int height, double scale)
        => OneX && scale > 1
            ? (Math.Max(1, (int)Math.Round(width / scale)), Math.Max(1, (int)Math.Round(height / scale)))
            : (width, height);

    /// <summary>
    /// 预乘过 alpha 的 BGRA 铺到白底上（JPG 没有透明，不铺的话透明处是黑的；截图圆角、窗口阴影）：每个颜色加上 255 − alpha，alpha 变 255。
    /// </summary>
    public static void FlattenOnWhite(Span<byte> premultipliedBgra)
    {
        for (var index = 0; index + 3 < premultipliedBgra.Length; index += 4)
        {
            var alpha = premultipliedBgra[index + 3];
            if (alpha == 255)
            {
                continue;
            }

            var white = 255 - alpha;
            premultipliedBgra[index] = (byte)Math.Min(255, premultipliedBgra[index] + white);
            premultipliedBgra[index + 1] = (byte)Math.Min(255, premultipliedBgra[index + 1] + white);
            premultipliedBgra[index + 2] = (byte)Math.Min(255, premultipliedBgra[index + 2] + white);
            premultipliedBgra[index + 3] = 255;
        }
    }
}
