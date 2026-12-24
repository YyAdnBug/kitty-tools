// 剪贴板透镜 / 放大预览的纯函数（配单测）：JSON 美化（mac 默认美化，体检 A10）、语法着色（照 mac PreviewView.swift 的
// SyntaxHighlight：数字、关键字、字符串、JSON 的键、注释）、颜色的四种写法和色块上用黑字还是白字（mac ColorCard）。
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public enum SyntaxKind : byte
{
    Plain,
    Number,
    Keyword,
    String,
    Key,
    Comment,
}

public static partial class ClipPreviewRules
{
    /// <summary>
    /// 只按名字猜是不是文件夹：没有扩展名的多半是（PLAN-v40 R203，mac 8dc4b540 E8 FileThumbnail.typeIcon）。界面线程上画图标时用它，
    /// 不去碰路径本身——文件在网络盘上、网络断了而盘还挂着时，看一眼在不在要等到超时（几十秒）。真的图标 / 缩略图在后台取。
    /// </summary>
    public static bool LooksLikeFolder(string path) => !Path.HasExtension(path.TrimEnd('\\', '/'));

    /// <summary>JSON 美化（缩进 2，中文不转义，对象的键照 mac 排序）；不是合法 JSON 时 null。</summary>
    public static string? PrettyJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 512_000)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
            {
                Indented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            }))
            {
                WriteSorted(writer, document.RootElement);
            }

            return System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>对象的键的次序（mac JSONSerialization 的 .sortedKeys，本机实测）：不分大小写、数字按大小（a2 在 a10 前），还一样时小写在前。</summary>
    private static readonly Comparer<string> KeyOrder = Comparer<string>.Create((a, b) =>
    {
        var compare = CultureInfo.InvariantCulture.CompareInfo;
        var order = compare.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        return order != 0 ? order : compare.Compare(a, b);
    });

    /// <summary>一层层写，对象的键排好序，数组的次序不动。最深 64 层（JsonDocument 自己拦着），递归够用。</summary>
    private static void WriteSorted(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(property => property.Name, KeyOrder))
                {
                    writer.WritePropertyName(property.Name);
                    WriteSorted(writer, property.Value);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteSorted(writer, item);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }

    /// <summary>
    /// 语法着色：返回连续的（起点、长度、种类）段，盖满整段文字（前 2 万字之后都是 Plain）。
    /// 后画的盖前画的（同 mac）：数字 → 关键字 → JSON 的字符串、键 / 代码的字符串和注释（一趟从左往右扫，先开始的赢）。
    /// </summary>
    public static List<(int Start, int Length, SyntaxKind Kind)> Highlight(string text, bool json)
    {
        var limit = Math.Min(text.Length, 20_000);
        var kinds = new SyntaxKind[text.Length];
        var sample = text[..limit];
        void Paint(Regex regex, SyntaxKind kind, int group = 0)
        {
            foreach (Match match in regex.Matches(sample))
            {
                var part = match.Groups[group];
                Array.Fill(kinds, kind, part.Index, part.Length);
            }
        }

        Paint(NumberPattern(), SyntaxKind.Number);
        Paint(json ? JsonWordPattern() : KeywordPattern(), SyntaxKind.Keyword);
        if (json)
        {
            Paint(JsonStringPattern(), SyntaxKind.String);
            Paint(JsonKeyPattern(), SyntaxKind.Key, group: 1);
        }
        else
        {
            foreach (Match match in CodeTokenPattern().Matches(sample))
            {
                Array.Fill(kinds, match.Value.StartsWith('/') ? SyntaxKind.Comment : SyntaxKind.String, match.Index, match.Length);
            }
        }

        var spans = new List<(int Start, int Length, SyntaxKind Kind)>();
        var start = 0;
        for (var index = 1; index <= kinds.Length; index++)
        {
            if (index == kinds.Length || kinds[index] != kinds[start])
            {
                spans.Add((start, index - start, kinds[start]));
                start = index;
            }
        }

        return spans;
    }

    /// <summary>
    /// 颜色的四种写法（透镜里的四枚值胶囊、放大卡）：#RRGGBB(AA)、rgb()、hsl() / hsla()、rgba()。
    /// 第 4 枚照拍板 D6 写 CSS 的 rgba（mac 是 SwiftUI 的 Color(...)）。
    /// </summary>
    public static string[] ColorValues(Rgba color)
    {
        var r = (int)Math.Round(color.Red * 255);
        var g = (int)Math.Round(color.Green * 255);
        var b = (int)Math.Round(color.Blue * 255);
        var translucent = color.Alpha < 1;
        var alpha = color.Alpha.ToString("0.00", CultureInfo.InvariantCulture);
        var (hue, saturation, lightness) = Hsl(color);
        var hsl = $"{hue}, {saturation}%, {lightness}%";
        return new[]
        {
            $"#{r:X2}{g:X2}{b:X2}" + (translucent ? $"{(int)Math.Round(color.Alpha * 255):X2}" : string.Empty),
            $"rgb({r}, {g}, {b})",
            translucent ? $"hsla({hsl}, {alpha})" : $"hsl({hsl})",
            $"rgba({r}, {g}, {b}, {alpha})",
        };
    }

    /// <summary>
    /// Ctrl+Y 放大卡的大小（DIP，照 mac QuickLookView.idealSize）：图片按原尺寸（像素 ÷ 缩放），放不下时等比缩小、窗口跟着
    /// 图片的比例走，最小 560 × 420；多个文件 720 × 520、单个 900 × 680；颜色 520 × 600；链接 760 × 620；
    /// 文本 / 代码宽 820、高按估出来的行数（一行约 21、一个字约 9 宽、正文约 760 宽）夹在 420–720。最后都夹进 limit。
    /// 图片四周的 52 × 134：卡内缩 6、图片区离卡边 12、图片四周再让 8，页眉 40、页脚 42；识别文字另加标题和间距约 30 + 文字区 OcrHeight。
    /// </summary>
    public static (double Width, double Height) QuickLookSize(
        ClipKind kind, ContentForm? form, string? text, int imageWidth, int imageHeight, bool hasOcr, int fileCount,
        double limitWidth, double limitHeight, double scale)
    {
        (double Width, double Height) size;
        switch (kind)
        {
            case ClipKind.Image:
            {
                var width = (imageWidth > 0 ? imageWidth : 1600) / scale;
                var height = (imageHeight > 0 ? imageHeight : 1000) / scale;
                var chromeWidth = 52.0;
                var chromeHeight = 134.0 + (hasOcr ? OcrHeight + 30 : 0);
                var fit = Math.Max(0, Math.Min(1, Math.Min((limitWidth - chromeWidth) / width, (limitHeight - chromeHeight) / height)));
                size = (Math.Max(width * fit + chromeWidth, 560), Math.Max(height * fit + chromeHeight, 420));
                break;
            }

            case ClipKind.Files:
                size = fileCount > 1 ? (720, 520) : (900, 680);
                break;
            default:
                if (form == ContentForm.Color)
                {
                    size = (520, 600);
                }
                else if (form == ContentForm.Link)
                {
                    size = (760, 620);
                }
                else
                {
                    var sample = text is { Length: > 20_000 } ? text[..20_000] : text ?? string.Empty;
                    var lines = sample.Split('\n').Sum(line => Math.Max(1, (int)Math.Ceiling(line.Length * 9 / 760.0)));
                    size = (820, Math.Min(Math.Max(lines * 21 + 130, 420), 720));
                }

                break;
        }

        return (Math.Min(size.Width, limitWidth), Math.Min(size.Height, limitHeight));
    }

    /// <summary>放大卡里图片下面识别文字区的最高高度（mac QuickLookView.ocrHeight）。</summary>
    public const double OcrHeight = 140;

    /// <summary>
    /// 图标的主色（照 mac AppIcons.average：来源程序图标、链接的网站图标）：bgra 是缩到 12 × 12 的采样（没预乘），跳过透明的和过亮、过暗的像素求平均，
    /// 饱和度 ×1.25 + 0.08、亮度 ×0.85 夹在 0.35–0.75（白字才读得清）。一个能用的像素都没有（纯黑、纯白的图标）时是 null，调用方用系统蓝。
    /// </summary>
    public static (byte R, byte G, byte B)? IconAccent(ReadOnlySpan<byte> bgra)
    {
        double red = 0, green = 0, blue = 0;
        var count = 0;
        for (var index = 0; index + 3 < bgra.Length; index += 4)
        {
            if (bgra[index + 3] <= 127)
            {
                continue;
            }

            double r = bgra[index + 2] / 255.0, g = bgra[index + 1] / 255.0, b = bgra[index] / 255.0;
            var luminance = 0.299 * r + 0.587 * g + 0.114 * b;
            if (luminance is <= 0.08 or >= 0.92)
            {
                continue;
            }

            red += r;
            green += g;
            blue += b;
            count++;
        }

        if (count == 0)
        {
            return null;
        }

        var (hue, saturation, brightness) = Hsb(red / count, green / count, blue / count);
        var (accentRed, accentGreen, accentBlue) = FromHsb(hue, Math.Min(1, saturation * 1.25 + 0.08), Math.Clamp(brightness * 0.85, 0.35, 0.75));
        return (ToByte(accentRed), ToByte(accentGreen), ToByte(accentBlue));
    }

    /// <summary>
    /// 放大卡页眉的底色（照 mac PreviewView.headerStyle；传进来的是 IconAccent 或系统蓝）：偏亮的（相对亮度 ≥ 0.3）用黑字，
    /// 其余白字，白字不到 4.5:1 时每次压暗 8% 直到够（最多 12 次）。
    /// </summary>
    public static (byte R, byte G, byte B, bool DarkText) HeaderStyle(byte red, byte green, byte blue)
        => Readable(red, green, blue, softness: 1);

    /// <summary>
    /// 卡片样式那张卡的色带（PLAN-v39，mac ClipCard.band，#88 S2）：同页眉那一套取色，饱和度再压到 0.6（一排几张都是满饱和的程序色太吵），
    /// 对比度规则同页眉。
    /// </summary>
    public static (byte R, byte G, byte B, bool DarkText) BandStyle(byte red, byte green, byte blue)
        => Readable(red, green, blue, softness: 0.6);

    private static (byte R, byte G, byte B, bool DarkText) Readable(byte red, byte green, byte blue, double softness)
    {
        var (hue, saturation, brightness) = Hsb(red / 255.0, green / 255.0, blue / 255.0);
        var (r, g, b) = FromHsb(hue, saturation * softness, brightness);
        if (Luminance(r, g, b) >= 0.3)
        {
            return (ToByte(r), ToByte(g), ToByte(b), true);
        }

        for (var step = 0; step < 12 && 1.05 / (Luminance(r, g, b) + 0.05) < 4.5; step++)
        {
            (r, g, b) = (r * 0.92, g * 0.92, b * 0.92);
        }

        return (ToByte(r), ToByte(g), ToByte(b), false);
    }

    private static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

    /// <summary>WCAG 的相对亮度。</summary>
    public static double Luminance(double r, double g, double b)
    {
        static double Linear(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }

    private static (double Hue, double Saturation, double Brightness) Hsb(double r, double g, double b)
    {
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        var hue = 0.0;
        if (delta > 1e-9)
        {
            hue = max == r ? (g - b) / delta % 6 : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
            hue = (hue * 60 + 360) % 360;
        }

        return (hue, max <= 0 ? 0 : delta / max, max);
    }

    private static (double R, double G, double B) FromHsb(double hue, double saturation, double brightness)
    {
        var chroma = brightness * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = brightness - chroma;
        var (r, g, b) = hue switch
        {
            < 60 => (chroma, x, 0.0),
            < 120 => (x, chroma, 0.0),
            < 180 => (0.0, chroma, x),
            < 240 => (0.0, x, chroma),
            < 300 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };
        return (r + m, g + m, b + m);
    }

    /// <summary>色块上的字用黑还是白：很透明时底下是浅色棋盘格，按浅色算（mac ColorCard.isLight）。</summary>
    public static bool IsLight(Rgba color)
        => color.Alpha < 0.5 || 0.299 * color.Red + 0.587 * color.Green + 0.114 * color.Blue > 0.62;

    private static (int Hue, int Saturation, int Lightness) Hsl(Rgba color)
    {
        var max = Math.Max(color.Red, Math.Max(color.Green, color.Blue));
        var min = Math.Min(color.Red, Math.Min(color.Green, color.Blue));
        var lightness = (max + min) / 2;
        var delta = max - min;
        double hue = 0, saturation = 0;
        if (delta > 1e-9)
        {
            saturation = delta / (1 - Math.Abs(2 * lightness - 1));
            hue = max == color.Red ? (color.Green - color.Blue) / delta % 6
                : max == color.Green ? (color.Blue - color.Red) / delta + 2
                : (color.Red - color.Green) / delta + 4;
            hue *= 60;
            if (hue < 0)
            {
                hue += 360;
            }
        }

        return ((int)Math.Round(hue) % 360, (int)Math.Round(saturation * 100), (int)Math.Round(lightness * 100));
    }

    [GeneratedRegex(@"-?\b\d+(\.\d+)?([eE][+-]?\d+)?\b")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"\b(true|false|null)\b")]
    private static partial Regex JsonWordPattern();

    [GeneratedRegex(@"\b(func|let|var|if|else|for|while|return|import|struct|class|enum|case|switch|true|false|nil|null|const|function|def|public|private|static|new|this|self|in|try|catch|async|await|guard|break|continue|type|interface|extends|package|fn|pub|use|mut|impl|match)\b")]
    private static partial Regex KeywordPattern();

    [GeneratedRegex(@"""(?:\\.|[^""\\\n])*""")]
    private static partial Regex JsonStringPattern();

    [GeneratedRegex(@"(""(?:\\.|[^""\\\n])*"")\s*:")]
    private static partial Regex JsonKeyPattern();

    [GeneratedRegex(@"""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*'|//[^\n]*|/\*[\s\S]*?\*/")]
    private static partial Regex CodeTokenPattern();

}
