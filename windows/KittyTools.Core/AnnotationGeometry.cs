// 截图标注的模型和几何（纯函数，配单测 AnnotationGeometryTests；照 mac Annotation.swift，PLAN-v9-annotate §1–§5）：
// 11 种工具的元数据、样式（调色板下标 / 粗细档 / 选项）、拖出来的形状和 Shift 约束、外框、点中、手柄、改大小、
// 箭头 / 直线的弯曲、挪动、复制、序号编号、画的层次。画法（Win2D）在 App 的 Screenshot/Annotation.cs。
// 坐标是遮罩里这块屏的物理像素、原点左上（mac 是点、原点左下：手柄的上下、复制的偏移方向跟着翻过来）；
// 线宽、字号、容差这些尺寸按 DIP 定（同 mac 的点），用的时候乘 unit（每 DIP 几像素，就是这块屏的缩放）。
namespace KittyTools.Core;

public readonly record struct VectorD(double X, double Y)
{
    public static readonly VectorD Zero = new(0, 0);
}

/// <summary>顺序就是工具栏顺序和数字键（1–9、0，第十一个是 M）。名字小写后进了截图历史的 JSON，以后别改。</summary>
public enum AnnotationKind
{
    Rectangle,
    Ellipse,
    Arrow,
    Line,
    Pen,
    Highlighter,
    Text,
    Counter,
    Mosaic,
    Spotlight,
    Magnifier,
}

/// <summary>选中标注的调整手柄：矩形类四角，线类两端，箭头、直线还有弧线中点（Bend，拖它弯曲）。</summary>
public enum AnnotationHandle
{
    Start,
    End,
    Bend,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,

    // 矩形类四条边的中点（PLAN-v18 S14）
    Top,
    Right,
    Bottom,
    Left,
}

/// <summary>标注的颜色（内容色，不随深浅色、强调色变；mac Annotation.Palette）。</summary>
public static class AnnotationPalette
{
    public const int Pink = 0;
    public const int Red = 1;
    public const int Yellow = 3;
    public const int White = 7;

    /// <summary>品牌粉、红、橙、黄、绿、蓝、黑、白（ARGB）。</summary>
    public static readonly uint[] Argb =
    {
        0xFFFF4D7E, 0xFFFF3B30, 0xFFFF9500, 0xFFFFCC00, 0xFF34C759, 0xFF007AFF, 0xFF000000, 0xFFFFFFFF,
    };

    /// <summary>色名（中文，静态表）：显示时 T(...)。</summary>
    public static readonly string[] Titles = { "粉", "红", "橙", "黄", "绿", "蓝", "黑", "白" };

    public static uint ArgbOf(int index) => Argb[Math.Clamp(index, 0, Argb.Length - 1)];

    /// <summary>压在这个颜色上的字（底色文字、序号）：黄、白上用黑字，其余白字。</summary>
    public static uint InkOf(int index) => index is Yellow or White ? 0xFF000000 : 0xFFFFFFFF;

    /// <summary>旧数据只存了 ARGB：找最近的那个颜色。</summary>
    public static int Nearest(uint argb)
    {
        var best = Red;
        var bestDistance = long.MaxValue;
        for (var index = 0; index < Argb.Length; index++)
        {
            long dr = (int)((argb >> 16) & 0xFF) - (int)((Argb[index] >> 16) & 0xFF);
            long dg = (int)((argb >> 8) & 0xFF) - (int)((Argb[index] >> 8) & 0xFF);
            long db = (int)(argb & 0xFF) - (int)(Argb[index] & 0xFF);
            var distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = index;
            }
        }

        return best;
    }
}

/// <summary>线的样子（矩形、椭圆、箭头、直线；PLAN-v63，mac Style.dashed / dotted，二选一）。名字和数字进了磁盘，别改。</summary>
public enum AnnotationDash
{
    Solid,
    Dashed,
    Dotted,
}

/// <summary>
/// Color 是 AnnotationPalette 的下标，Weight 是 0–2 的档（细 / 中 / 粗），Option 是 OptionTitles 的下标。
/// 三个可选的（PLAN-v18 S15 S18 S19，mac fontSize / custom / diameter）：没有它们的旧标注、截图历史、记住的样式照原来三档，一个像素不变。
/// </summary>
public readonly record struct AnnotationStyle(int Color, int Weight, int Option)
{
    /// <summary>文字的字号（DIP，S15）；null = 按三档 14 / 20 / 28。</summary>
    public double? TextSize { get; init; }

    /// <summary>拖角改过的序号直径（DIP，S19）；null = 按三档 20 / 26 / 34。点托盘上的三档会清掉它。</summary>
    public double? Diameter { get; init; }

    /// <summary>吸管取的、「更多样式」调出来的颜色（0xRRGGBB，S18）；null = 用 Color 那个预设色。</summary>
    public int? Custom { get; init; }

    /// <summary>虚线 / 点线（PLAN-v63）。</summary>
    public AnnotationDash Dash { get; init; }

    /// <summary>
    /// 「更多样式」调的粗细（DIP：线宽、荧光笔的高；荧光笔贴着字行画时是那行字的高，PLAN-v63）；null = 按三档。点托盘上的三档会清掉它。
    /// </summary>
    public double? Width { get; init; }

    /// <summary>不透明度 0.1–1（PLAN-v63）；null = 不调：荧光笔 0.45，别的不透明。</summary>
    public double? Opacity { get; init; }

    public double AlphaFor(AnnotationKind kind) => Opacity ?? (kind == AnnotationKind.Highlighter ? 0.45 : 1);

    /// <summary>回到三档里的一档：拖出来、调出来的大小都清掉（mac pick）。</summary>
    public AnnotationStyle Picked(int weight) => this with { Weight = weight, Diameter = null, Width = null };

    /// <summary>点「虚线」/「点线」：再点一下回到实线（mac toggleDash）。</summary>
    public AnnotationStyle DashToggled(AnnotationDash dash) => this with { Dash = Dash == dash ? AnnotationDash.Solid : dash };

    /// <summary>
    /// 改了选中的那条标注之后，记成这个工具的样式（mac remembered(after:)）：这次没动粗细，就不把它自己的粗细带走
    /// （荧光笔贴着字行时那条的高是字给的，不是用户选的）。kept 是这个工具原来记着的。
    /// </summary>
    public AnnotationStyle RememberedAfter(AnnotationStyle old, AnnotationStyle kept)
        => Width is not null && Width == old.Width ? this with { Width = kept.Width } : this;

    /// <summary>文字托盘里的字号档位（A− / A+ 走相邻的，点数字弹出的菜单列这些；同 mac）。</summary>
    public static readonly double[] FontSizes = { 12, 14, 16, 20, 24, 32, 40, 56, 72 };

    public const double MinDiameter = 14;

    public const double MaxDiameter = 160;

    /// <summary>画出来的颜色（ARGB）：取过色就是取的那个，否则是预设色。</summary>
    public uint PaintArgb => Custom is { } rgb ? 0xFF000000u | (uint)(rgb & 0xFFFFFF) : AnnotationPalette.ArgbOf(Color);

    /// <summary>压在这个颜色上的字（底色文字、序号）：预设色同 AnnotationPalette.InkOf，取的颜色按亮度，亮的用黑字。</summary>
    public uint InkArgb => Custom is { } rgb ? (Luminance(rgb) > 0.6 ? 0xFF000000u : 0xFFFFFFFFu) : AnnotationPalette.InkOf(Color);

    /// <summary>「描边」文字的外描边用黑的（白字、很亮的取色）；别的用白的。</summary>
    public bool OutlinesDark => Custom is { } rgb ? Luminance(rgb) > 0.85 : Color == AnnotationPalette.White;

    /// <summary>画出来的颜色的色相、饱和度、亮度，都是 0–1（「更多样式」的三条滑杆从这里起；灰色的色相是 0）。</summary>
    public (double Hue, double Saturation, double Brightness) Hsb
    {
        get
        {
            var color = System.Drawing.Color.FromArgb(unchecked((int)PaintArgb));
            double high = Math.Max(color.R, Math.Max(color.G, color.B));
            double low = Math.Min(color.R, Math.Min(color.G, color.B));
            return (color.GetHue() / 360.0, high == 0 ? 0 : (high - low) / high, high / 255);
        }
    }

    private static double Luminance(int rgb)
        => (0.299 * ((rgb >> 16) & 0xFF) + 0.587 * ((rgb >> 8) & 0xFF) + 0.114 * (rgb & 0xFF)) / 255;

    /// <summary>
    /// 往大（step &gt; 0）/ 往小换一档（S15，mac stepped）：文字换字号（不在档位上的先落到相邻的那档），拖角改过大小的序号按 1.25 倍一档，
    /// 别的换三档（到头不动）；打码的「涂黑」没有强弱，原样返回。A− / A+、Ctrl+= / Ctrl+-、滚轮都走这里。
    /// </summary>
    public AnnotationStyle Stepped(int step, AnnotationKind kind)
    {
        if (step == 0 || AnnotationKinds.BlacksOut(kind, this))
        {
            return this;
        }

        if (kind == AnnotationKind.Text)
        {
            var size = FontSize;
            return this with
            {
                TextSize = step > 0
                    ? FontSizes.FirstOrDefault(value => value > size, FontSizes[^1])
                    : FontSizes.LastOrDefault(value => value < size, FontSizes[0]),
            };
        }

        if (kind == AnnotationKind.Counter && Diameter is { } diameter)
        {
            return this with { Diameter = Math.Clamp(Math.Round(diameter * Math.Pow(1.25, Math.Sign(step))), MinDiameter, MaxDiameter) };
        }

        if (Width is { } width && AnnotationKinds.WidthRange(kind) is { } range)
        {
            // 调过粗细的：同序号，按 1.25 倍一档，取整到半点
            var scaled = Math.Round(width * Math.Pow(1.25, Math.Sign(step)) * 2, MidpointRounding.AwayFromZero) / 2;
            return this with { Width = Math.Clamp(scaled, range.Low, range.High) };
        }

        return this with { Weight = Math.Clamp(Weight + Math.Sign(step), 0, 2) };
    }

    /// <summary>第一次用：红色中号。</summary>
    public static readonly AnnotationStyle Default = new(AnnotationPalette.Red, 1, 0);

    /// <summary>这个工具第一次用的样式：荧光笔黄色，打码是模糊（mac e378bbe6），其余红色中号。</summary>
    public static AnnotationStyle DefaultFor(AnnotationKind kind) => kind switch
    {
        AnnotationKind.Highlighter => Default with { Color = AnnotationPalette.Yellow },
        AnnotationKind.Mosaic => Default with { Option = 1 },
        _ => Default,
    };

    private int Index => Math.Clamp(Weight, 0, 2);

    public double LineWidth => Width ?? Index switch { 0 => 2, 1 => 4, _ => 6 };

    /// <summary>文字实际用的字号。</summary>
    public double FontSize => TextSize ?? Index switch { 0 => 14, 1 => 20, _ => 28 };

    /// <summary>打码「像素」每格的边长。</summary>
    public double MosaicBlock => Index switch { 0 => 6, 1 => 10, _ => 16 };

    /// <summary>打码「模糊」的半径（DIP，高斯的 2σ；PLAN-v18 S16 / mac e378bbe6：弱档也要让 14 pt 的正文认不出）。格子边长是它的一半。</summary>
    public double BlurRadius => Index switch { 0 => 8, 1 => 12, _ => 18 };

    /// <summary>序号实际的直径。</summary>
    public double CounterDiameter => Diameter ?? Index switch { 0 => 20, 1 => 26, _ => 34 };

    public double HighlighterHeight => Width ?? Index switch { 0 => 12, 1 => 18, _ => 26 };

    /// <summary>聚光灯外面压暗的程度。</summary>
    public double SpotlightDim => Index switch { 0 => 0.35, 1 => 0.5, _ => 0.65 };

    /// <summary>局部放大放大几倍（PLAN-v76-shot）：镜片的边粗细不跟着三档走。</summary>
    public double Zoom => Index switch { 0 => 1.5, 1 => 2, _ => 3 };

    /// <summary>旧数据只存了线宽（2 / 3 / 5 / 8 那四档）：换成最近的档。</summary>
    public static int WeightFromWidth(double width) => width < 2.5 ? 0 : width <= 5 ? 1 : 2;

    /// <summary>
    /// 每个工具记住的样式（PLAN-v9-annotate Y8，mac Style.remembered）：存在设置的 ScreenshotToolStyles 里，
    /// 键是工具的存盘名、值是「颜色,粗细,选项」，有可选字段时后面再跟「,字号,直径,取色」（空的就是没有；S15 S18 S19），
    /// 再有自调的粗细、不透明度、虚线时跟「,粗细,不透明度,线型」（PLAN-v63；旧版本读到九段的当没记过）。
    /// 没记过、记坏了的用 DefaultFor。
    /// </summary>
    public static AnnotationStyle Remembered(IReadOnlyDictionary<string, string>? saved, AnnotationKind kind)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        if (saved is not null && saved.TryGetValue(AnnotationKinds.StorageName(kind), out var text))
        {
            var parts = text.Split(',');
            if (parts.Length is 3 or 6 or 9 &&
                int.TryParse(parts[0], culture, out var color) &&
                int.TryParse(parts[1], culture, out var weight) &&
                int.TryParse(parts[2], culture, out var option) &&
                color is >= 0 and < 8 && weight is >= 0 and <= 2 &&
                option >= 0 && option < Math.Max(1, AnnotationKinds.OptionTitles(kind).Length))
            {
                var style = new AnnotationStyle(color, weight, option);
                if (parts.Length >= 6)
                {
                    style = style with
                    {
                        TextSize = double.TryParse(parts[3], culture, out var size) && size is >= 6 and <= 200 ? size : null,
                        Diameter = double.TryParse(parts[4], culture, out var diameter) ? Math.Clamp(diameter, MinDiameter, MaxDiameter) : null,
                        Custom = int.TryParse(parts[5], culture, out var custom) && custom is >= 0 and <= 0xFFFFFF ? custom : null,
                    };
                }

                if (parts.Length == 9)
                {
                    style = style with
                    {
                        Width = double.TryParse(parts[6], culture, out var width) && AnnotationKinds.WidthRange(kind) is { } range
                            ? Math.Clamp(width, range.Low, range.High) : null,
                        Opacity = double.TryParse(parts[7], culture, out var opacity) ? Math.Clamp(opacity, 0.1, 1) : null,
                        Dash = int.TryParse(parts[8], culture, out var dash) && dash is 1 or 2 ? (AnnotationDash)dash : AnnotationDash.Solid,
                    };
                }

                return style;
            }
        }

        return DefaultFor(kind);
    }

    public static void Remember(IDictionary<string, string> saved, AnnotationKind kind, AnnotationStyle style)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var text = string.Create(culture, $"{style.Color},{style.Weight},{style.Option}");
        var finer = style.Width is not null || style.Opacity is not null || style.Dash != AnnotationDash.Solid;
        if (finer || style.TextSize is not null || style.Diameter is not null || style.Custom is not null)
        {
            text += string.Create(culture, $",{style.TextSize},{style.Diameter},{style.Custom}");
        }

        if (finer)
        {
            text += string.Create(culture, $",{style.Width},{style.Opacity},{(int)style.Dash}");
        }

        saved[AnnotationKinds.StorageName(kind)] = text;
    }
}

public static class AnnotationKinds
{
    public static readonly AnnotationKind[] All = Enum.GetValues<AnnotationKind>();

    /// <summary>工具名（中文；ShotKeys.All 静态表也用它）：显示时 T(...)。下面的 OptionTitles / WeightTitles、AnnotationPalette.Titles 同样。</summary>
    public static string Title(AnnotationKind kind) => kind switch
    {
        AnnotationKind.Rectangle => "矩形",
        AnnotationKind.Ellipse => "椭圆",
        AnnotationKind.Arrow => "箭头",
        AnnotationKind.Line => "直线",
        AnnotationKind.Pen => "画笔",
        AnnotationKind.Highlighter => "荧光笔",
        AnnotationKind.Text => "文字",
        AnnotationKind.Counter => "序号",
        AnnotationKind.Mosaic => "打码", // PLAN-v18 S16：马赛克和模糊合成一个工具（存盘名 mosaic、option 的值不变）
        AnnotationKind.Spotlight => "聚光灯",
        _ => "局部放大", // 「放大镜」在界面上是框选时取色的那块
    };

    /// <summary>数字键：第 10 个是 0；数字用完了，局部放大是 M。</summary>
    public static string Key(AnnotationKind kind) => kind == AnnotationKind.Magnifier
        ? "M"
        : (((int)kind + 1) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>存盘的名字（截图历史 JSON 的 tool）。</summary>
    public static string StorageName(AnnotationKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>认不得的名字（以后加的工具、数字）返回 null。</summary>
    public static AnnotationKind? Parse(string? name)
    {
        foreach (var kind in All)
        {
            if (string.Equals(StorageName(kind), name, StringComparison.OrdinalIgnoreCase))
            {
                return kind;
            }
        }

        return null;
    }

    /// <summary>马赛克、聚光灯没有颜色（托盘不出色点）。</summary>
    public static bool HasColor(AnnotationKind kind) => kind is not (AnnotationKind.Mosaic or AnnotationKind.Spotlight);

    /// <summary>拖出来的；文字、序号是单击放置。</summary>
    public static bool IsDragDrawn(AnnotationKind kind) => kind is not (AnnotationKind.Text or AnnotationKind.Counter);

    /// <summary>样式托盘的选项分段（Style.Option 是下标）；空 = 没有选项。</summary>
    public static string[] OptionTitles(AnnotationKind kind) => kind switch
    {
        // 不透明（PLAN-v50，mac 02e7fa01）：同色不透明的底 + 描边，当色块用；它是能挪开的标注，不算打码。旧版本读到它画成空心
        AnnotationKind.Rectangle or AnnotationKind.Ellipse => new[] { "空心", "实心", "不透明" },
        AnnotationKind.Text => new[] { "无底", "描边", "底色" },
        // 涂黑（PLAN-v50，mac 80a58550）：纯黑块，导出、历史里那一块不留原图的像素
        AnnotationKind.Mosaic => new[] { "像素", "模糊", "涂黑" },
        AnnotationKind.Arrow => new[] { "单头", "双头" }, // PLAN-v18 S18（mac 43b0248e）
        AnnotationKind.Spotlight => new[] { "矩形", "椭圆" }, // PLAN-v63（mac 14def841）：亮着的那块是圆角矩形还是椭圆
        AnnotationKind.Magnifier => new[] { "圆形", "方形" },
        _ => Array.Empty<string>(),
    };

    /// <summary>托盘上选项从左到右的顺序（OptionTitles 的下标，下标存进了磁盘不能换）：打码把模糊排前面、涂黑在最后（mac optionOrder）。</summary>
    public static int[] OptionOrder(AnnotationKind kind)
        => kind == AnnotationKind.Mosaic ? new[] { 1, 0, 2 } : Enumerable.Range(0, OptionTitles(kind).Length).ToArray();

    /// <summary>打码的「涂黑」（选项 2）：纯黑块，没有强弱——托盘上三档灰掉，滚轮不换档（mac blacksOut）。</summary>
    public static bool BlacksOut(AnnotationKind kind, AnnotationStyle style) => kind == AnnotationKind.Mosaic && style.Option == 2;

    /// <summary>能画成虚线的（PLAN-v63，mac hasDash；托盘末尾多「虚线」「点线」两颗）。</summary>
    public static bool HasDash(AnnotationKind kind)
        => kind is AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Arrow or AnnotationKind.Line;

    /// <summary>这个样式画成虚线看得出来：不透明的矩形、椭圆边和底同色，照实线画（托盘上两颗灰掉，mac canDash）。</summary>
    public static bool CanDash(AnnotationKind kind, AnnotationStyle style)
        => HasDash(kind) && (kind is AnnotationKind.Arrow or AnnotationKind.Line || style.Option != 2);

    /// <summary>「更多样式」里粗细能调的范围（DIP；荧光笔是高）；不画线的 null（文字有字号、序号拖角改大小）。</summary>
    public static (double Low, double High)? WidthRange(AnnotationKind kind) => kind switch
    {
        AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Pen => (1, 20),
        AnnotationKind.Highlighter => (8, 60),
        _ => null,
    };

    public static string[] WeightTitles(AnnotationKind kind) => kind switch
    {
        AnnotationKind.Text => new[] { "小", "中", "大" },
        AnnotationKind.Spotlight => new[] { "浅", "中", "深" },
        AnnotationKind.Mosaic => new[] { "弱", "中", "强" },
        AnnotationKind.Magnifier => new[] { "1.5×", "2×", "3×" },
        _ => new[] { "细", "中", "粗" },
    };
}

/// <summary>
/// 一条标注（不可变：改一下就是一条新的、Id 不变，撤销栈存的是列表的浅拷贝）。哪几个字段有用看 Kind：
/// 矩形 / 椭圆 / 马赛克 / 聚光灯用 Rect；箭头 / 直线用 From、To、Bend，荧光笔用 From、To；画笔用 Points；
/// 文字用 Rect（左上角 + App 量出来的文字框大小）和 Text；序号用 From（圆心）和 Number；局部放大用 Rect（镜片）和 From（放大哪里的中心）。
/// </summary>
public sealed record Annotation
{
    /// <summary>阴影最远能画到的地方（DIP，mac shadowReach）。</summary>
    public const double ShadowReach = 8;

    /// <summary>「底色」文字的色块在文字框左右各留 6、上下各留 2。</summary>
    public const double PlatePaddingX = 6;

    public const double PlatePaddingY = 2;

    /// <summary>弯曲手柄离弦不到这么远（DIP）就拉直。</summary>
    public const double StraightSnap = 4;

    /// <summary>弧线中点沿弦最多偏离弦中点多少（弦长为单位）：¼ 时弧线在弦上的投影从头到尾单调，不会拐过端点再折回来。</summary>
    public const double MaxAlong = 0.25;

    public Guid Id { get; init; } = Guid.NewGuid();

    public AnnotationKind Kind { get; init; }

    public AnnotationStyle Style { get; init; } = AnnotationStyle.Default;

    public RectD Rect { get; init; }

    public PointD From { get; init; }

    public PointD To { get; init; }

    /// <summary>弯箭头 / 弯直线的弧线中点离弦中点的偏移，按弦记：X 沿弦（From → To）、Y 在弦的法向，单位是弦长；Zero = 直的。</summary>
    public VectorD Bend { get; init; }

    public IReadOnlyList<PointD> Points { get; init; } = Array.Empty<PointD>();

    public string Text { get; init; } = string.Empty;

    public int Number { get; init; }

    public bool Equals(Annotation? other)
        => other is not null && Id == other.Id && Kind == other.Kind && Style == other.Style && Rect == other.Rect &&
           From == other.From && To == other.To && Bend == other.Bend && Text == other.Text &&
           Number == other.Number && Points.SequenceEqual(other.Points);

    public override int GetHashCode() => HashCode.Combine(Id, Kind, Rect, From, To);

    private bool IsBox => Kind is AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Mosaic or
        AnnotationKind.Spotlight;

    private bool IsSegment => Kind is AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter;

    /// <summary>只有矩形、椭圆用：实心、不透明都认整块。</summary>
    private bool Filled => Style.Option != 0;

    // MARK: 待在框里（PLAN-v63，mac f6ccface：屏上看见的标注和拷贝出来的一样）

    /// <summary>形状本身占的范围，不含线宽、箭头留的边（mac core）。</summary>
    private RectD Core(double unit) => Kind switch
    {
        AnnotationKind.Arrow or AnnotationKind.Line => CurveBox(From, To, Bend),
        AnnotationKind.Highlighter => Box(From, To),
        AnnotationKind.Pen or AnnotationKind.Text or AnnotationKind.Counter => Bounds(unit),
        _ => Rect,
    };

    /// <summary>
    /// 在 area（选区、裁剪框或整张图）里能画到哪：矩形、椭圆、箭头、直线往里让半个线宽（贴着边停住时线是整条的），序号让出半径；
    /// 别的就是 area。area 太小让不出来时不让。
    /// </summary>
    public static RectD Room(AnnotationKind kind, AnnotationStyle style, RectD area, double unit)
    {
        var inset = unit * kind switch
        {
            AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Arrow or AnnotationKind.Line => style.LineWidth / 2,
            AnnotationKind.Counter => style.CounterDiameter / 2 + 1, // 白描边一半在圆外
            AnnotationKind.Magnifier => LensBorder / 2,
            _ => 0,
        };
        return area.Width <= inset * 2 || area.Height <= inset * 2 ? area : Inflate(area, -inset);
    }

    public static PointD Limited(PointD point, RectD room)
        => new(Math.Clamp(point.X, room.X, room.Right), Math.Clamp(point.Y, room.Y, room.Bottom));

    /// <summary>方向不变，缩短到终点落在 room 里（start 要在 room 里；Shift 的 45° 线贴边时角度不能变）。</summary>
    private static PointD Shortened(PointD start, PointD end, RectD room)
    {
        // 差不到 0.01 的不算出去：水平线的 sin 不是整 0，起点又正好在边上时会被缩成一个点
        static double Fraction(double from, double to, double low, double high)
            => to > high + 0.01 ? (high - from) / (to - from) : to < low - 0.01 ? (low - from) / (to - from) : 1;
        var t = Math.Max(0, Math.Min(
            Fraction(start.X, end.X, room.X, room.Right), Fraction(start.Y, end.Y, room.Y, room.Bottom)));
        return new PointD(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t);
    }

    /// <summary>
    /// 挪、复制之后至少留 8 DIP 在 area 里：框外不画，整个挪出去的话取消选中就看不见、也点不中了。够的原样返回。
    /// ponytail: 按外框算，斜线、椭圆只剩外框的角在里面时还是看不见（Ctrl+Z 能退回来）；要准就按画出来的线算（同 mac）。
    /// </summary>
    public Annotation Kept(RectD area, double unit)
    {
        var box = Core(unit);
        double Shift(double low, double high, double from, double to)
        {
            var keep = Math.Min(8 * unit, (to - from) / 2);
            return Math.Max(from + keep - high, 0) + Math.Min(to - keep - low, 0);
        }

        var dx = Shift(box.X, box.Right, area.X, area.Right);
        var dy = Shift(box.Y, box.Bottom, area.Y, area.Bottom);
        return dx == 0 && dy == 0 ? this : Moved(dx, dy);
    }

    /// <summary>
    /// 选中框画多大（不含外扩的 3 DIP）：有手柄的是整个外框（伸到框外的照样抓得住、拖得回来）；文字、画笔没有手柄，只框看得见的那一块，
    /// 整个在外面时才画全。
    /// </summary>
    public RectD Outline(RectD area, double unit)
    {
        var bounds = Bounds(unit);
        if (Kind is not (AnnotationKind.Text or AnnotationKind.Pen))
        {
            return bounds;
        }

        var visible = RectD.FromLtrb(
            Math.Max(bounds.X, area.X), Math.Max(bounds.Y, area.Y), Math.Min(bounds.Right, area.Right), Math.Min(bounds.Bottom, area.Bottom));
        return visible.Width > 0 && visible.Height > 0 ? visible : bounds;
    }

    /// <summary>
    /// 点中了哪条：area 里是最上面那条；area 外什么都没画，只认选中的那条画着选中框的地方——别的看不见，不能挡着在框外重新框。
    /// </summary>
    public static Annotation? Hit(IReadOnlyList<Annotation> annotations, PointD point, RectD area, Guid? selected, double unit)
    {
        if (area.Contains(point))
        {
            return Topmost(annotations, point, unit);
        }

        var chosen = annotations.FirstOrDefault(annotation => annotation.Id == selected);
        return chosen is not null && Inflate(chosen.Outline(area, unit), 4 * unit).Contains(point) && chosen.Contains(point, unit)
            ? chosen : null;
    }

    /// <summary>单击放下的序号，编号接着现有最大的；贴着 area 的边点时往里挪到整个圆都在里面。</summary>
    public static Annotation Counter(PointD point, AnnotationStyle style, IEnumerable<Annotation> annotations, RectD area, double unit)
        => new()
        {
            Kind = AnnotationKind.Counter,
            Style = style,
            From = Limited(point, Room(AnnotationKind.Counter, style, area, unit)),
            Number = NextCounter(annotations),
        };

    /// <summary>这条标注把底下的字整个盖住的地方（打码、不透明的矩形和椭圆）：截图翻译不认、不往里排译文。调成半透明的不算（mac cover）。</summary>
    public RectD? Cover => Kind switch
    {
        AnnotationKind.Mosaic => Rect,
        AnnotationKind.Rectangle or AnnotationKind.Ellipse when Style.Option == 2 && Style.AlphaFor(Kind) >= 1 => Rect,
        _ => null,
    };

    // MARK: 局部放大（PLAN-v76-shot，mac 截图和录制补四样）

    /// <summary>刚画出来的镜片多大；镜片的边、原来那一块的边（DIP）：不跟着三档走，三档是放大几倍。</summary>
    public const double LensSide = 140;

    public const double LensBorder = 3;

    public const double SourceBorder = 2;

    /// <summary>「方形」的镜片带一点圆角：短边的十分之一；「圆形」的是 null。</summary>
    public double? LensRadius(RectD rect) => Style.Option == 1 ? Math.Min(rect.Width, rect.Height) * 0.1 : null;

    /// <summary>镜片里放大的是哪一块：镜片大小 ÷ 倍数，中心在 From。</summary>
    private RectD Magnified => new(
        From.X - Rect.Width / Style.Zoom / 2, From.Y - Rect.Height / Style.Zoom / 2, Rect.Width / Style.Zoom, Rect.Height / Style.Zoom);

    /// <summary>
    /// 画的时候放大哪一块：贴着 area（出图的那一块：选区）的边点的往里挪到放得满——框外的像素不进镜片（历史里存的原图只有框里的，
    /// 接着改标注时画出来要一样）。ponytail: 画完又把选区缩到不含放大的那一块时，镜片里换成离它最近的框里的一块（同 mac）。
    /// </summary>
    public RectD MagnifiedIn(RectD area) => RegionMath.Moved(Magnified, 0, 0, area);

    /// <summary>原来那一块要不要描一圈、连一条线到镜片：放大的地方在 area 里，也没被镜片整个盖着。</summary>
    public bool ShowsSource(RectD area) => area.Contains(From) && !Covers(Rect, MagnifiedIn(area));

    private static bool Covers(RectD outer, RectD inner)
        => inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    /// <summary>点在镜片形状里：圆形按椭圆，方形按圆角矩形。</summary>
    private bool LensContains(RectD rect, PointD point)
    {
        if (!rect.Contains(point))
        {
            return false;
        }

        // 圆角矩形：夹到圆角圆心围成的框里，离那一点不超过圆角；椭圆是圆角 = 半宽、半高
        var (rx, ry) = LensRadius(rect) is { } radius ? (radius, radius) : (rect.Width / 2, rect.Height / 2);
        var dx = point.X - Math.Clamp(point.X, rect.X + rx, Math.Max(rect.X + rx, rect.Right - rx));
        var dy = point.Y - Math.Clamp(point.Y, rect.Y + ry, Math.Max(rect.Y + ry, rect.Bottom - ry));
        return Square(dx / Math.Max(rx, 0.01)) + Square(dy / Math.Max(ry, 0.01)) <= 1;
    }

    // MARK: 几何

    /// <summary>画出来占的范围（含线宽、箭头，不含阴影），用来画选中框、点中文字和马赛克。局部放大只算镜片（裁剪后留不留也看它）。</summary>
    public RectD Bounds(double unit)
    {
        var width = Style.LineWidth * unit;
        switch (Kind)
        {
            case AnnotationKind.Rectangle or AnnotationKind.Ellipse:
                return Inflate(Rect, width / 2);
            case AnnotationKind.Arrow:
                return Inflate(CurveBox(From, To, Bend), Math.Max(ArrowWing(From, To, width, Bend), width));
            case AnnotationKind.Line:
                return Inflate(CurveBox(From, To, Bend), width / 2);
            case AnnotationKind.Highlighter:
                return Inflate(Box(From, To), Style.HighlighterHeight * unit / 2);
            case AnnotationKind.Pen:
                if (Points.Count == 0)
                {
                    return default;
                }

                return Inflate(
                    RectD.FromLtrb(
                        Points.Min(point => point.X), Points.Min(point => point.Y),
                        Points.Max(point => point.X), Points.Max(point => point.Y)),
                    width / 2);
            case AnnotationKind.Text:
                // 有的字形会画出文字框：按字号留边（至少盖住底色块），局部重画不留残影
                return Inflate(Rect, Math.Max(Style.FontSize / 3, PlatePaddingX) * unit);
            case AnnotationKind.Counter:
            {
                var radius = (Style.CounterDiameter / 2 + 1) * unit; // 白描边一半在圆外
                return new RectD(From.X - radius, From.Y - radius, radius * 2, radius * 2);
            }
            case AnnotationKind.Magnifier:
                return Inflate(Rect, LensBorder / 2 * unit);
            default:
                return Rect;
        }
    }

    /// <summary>连阴影一起占的范围（马赛克、荧光笔、聚光灯没有阴影；局部放大的不含原来那一块的圈和连线——这边整层重画，没人按它算脏区）。</summary>
    public RectD DrawBounds(double unit)
        => Kind is AnnotationKind.Mosaic or AnnotationKind.Highlighter or AnnotationKind.Spotlight
            ? Bounds(unit)
            : Inflate(Bounds(unit), ShadowReach * unit);

    /// <summary>
    /// 点中它没有：空心矩形 / 椭圆和聚光灯只认边线（里面点不中，免得挡住下面的标注、聚光灯里还要接着画），
    /// 线类认线（箭头连箭头），实心形状、文字、序号、马赛克认整块。tolerance 是 DIP。
    /// </summary>
    public bool Contains(PointD point, double unit, double tolerance = 4)
    {
        var width = Style.LineWidth * unit;
        var slack = tolerance * unit;
        switch (Kind)
        {
            case AnnotationKind.Rectangle when Filled:
                return Inflate(Rect, width / 2 + slack).Contains(point);
            case AnnotationKind.Rectangle:
                return OnEdge(point, Rect, width / 2 + slack);
            case AnnotationKind.Spotlight:
                return OnEdge(point, Rect, slack + 2 * unit);
            case AnnotationKind.Ellipse:
            {
                var rx = Math.Max(Rect.Width / 2, 0.5);
                var ry = Math.Max(Rect.Height / 2, 0.5);
                var k = Math.Sqrt(Square((point.X - Rect.MidX) / rx) + Square((point.Y - Rect.MidY) / ry));
                // 到椭圆线的距离按短半轴近似（长轴两端偏宽容）
                var distance = (k - 1) * Math.Min(rx, ry);
                return Filled ? distance <= width / 2 + slack : Math.Abs(distance) <= width / 2 + slack;
            }
            case AnnotationKind.Arrow or AnnotationKind.Line:
            {
                // 先按外框排除：每次鼠标移动都要问一遍所有标注，弯的逐段量距离很慢
                if (!Inflate(Bounds(unit), slack).Contains(point))
                {
                    return false;
                }

                var line = CurvePoints(From, To, Bend);
                for (var index = 1; index < line.Count; index++)
                {
                    if (RegionMath.DistanceToSegment(point, line[index - 1], line[index]) <= width / 2 + slack)
                    {
                        return true;
                    }
                }

                return Kind == AnnotationKind.Arrow && ArrowOutlines(From, To, width, Bend, Style.Option == 1) is { Count: > 0 } outlines &&
                       outlines.Any(outline => PolygonContains(outline, point));
            }
            case AnnotationKind.Highlighter:
                return RegionMath.DistanceToSegment(point, From, To) <= Style.HighlighterHeight * unit / 2 + slack;
            case AnnotationKind.Pen:
            {
                var reach = width / 2 + slack;
                if (Points.Count == 0)
                {
                    return false;
                }

                if (Distance(point, Points[0]) <= reach)
                {
                    return true;
                }

                for (var index = 1; index < Points.Count; index++)
                {
                    if (RegionMath.DistanceToSegment(point, Points[index - 1], Points[index]) <= reach)
                    {
                        return true;
                    }
                }

                return false;
            }
            case AnnotationKind.Counter:
                return Distance(point, From) <= (Style.CounterDiameter / 2 + tolerance) * unit;
            case AnnotationKind.Magnifier:
                return LensContains(Inflate(Bounds(unit), slack), point);
            default:
                return Inflate(Bounds(unit), slack).Contains(point);
        }
    }

    /// <summary>小到看不出来的（误点）不留。</summary>
    public bool IsMeaningful(double unit) => Kind switch
    {
        AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Mosaic or AnnotationKind.Spotlight
            => Rect.Width >= 3 * unit && Rect.Height >= 3 * unit,
        AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter => Distance(From, To) >= 6 * unit,
        AnnotationKind.Pen => Points.Count >= 2 &&
                              Math.Max(Bounds(unit).Width, Bounds(unit).Height) - Style.LineWidth * unit >= 3 * unit,
        AnnotationKind.Text => !string.IsNullOrWhiteSpace(Text),
        _ => true,
    };

    /// <summary>用户拖着挪、方向键挪、复制往旁边偏：局部放大只挪镜片、放大的还是那一块；别的就是整个平移。</summary>
    public Annotation Moved(double dx, double dy)
        => Kind == AnnotationKind.Magnifier ? this with { Rect = Rect.Offset(dx, dy) } : Offset(dx, dy);

    /// <summary>坐标整个平移（裁剪、换到出图的坐标里）。</summary>
    public Annotation Offset(double dx, double dy) => this with
    {
        Rect = Rect.Offset(dx, dy),
        From = Shift(From, dx, dy),
        To = Shift(To, dx, dy),
        Points = Points.Select(point => Shift(point, dx, dy)).ToArray(),
    };

    /// <summary>复制一份（新 Id）。Ctrl+D 往右下偏 12 DIP，Alt 拖动传 0。序号的编号不变，要不要换由调用方决定。</summary>
    public Annotation Duplicated(double dx, double dy) => Moved(dx, dy) with { Id = Guid.NewGuid() };

    /// <summary>边短于这么多（DIP）不给那条边的中点手柄（mac edgeHandleMinimum）。</summary>
    public const double EdgeHandleMinimum = 24;

    /// <summary>
    /// 选中时的调整手柄：矩形类四角 + 四条边的中点（边短于 EdgeHandleMinimum 的不给那条边的，PLAN-v18 S14 / mac 29655638），
    /// 线类两端；箭头、直线还有弧线中点（直的在弦中点），弦短于 32 DIP 的不给；荧光笔不弯；文字、序号、画笔只能拖动（空）。
    /// zoom：长图标注里图缩着看的倍数，边按屏幕上的长短算（PLAN-v50，mac handles(zoom:)）。
    /// 局部放大：镜片同矩形；放大的那一块没被镜片盖着时，它的中心也有一个（Start，拖它换个地方放大）。
    /// </summary>
    public IReadOnlyList<(AnnotationHandle Handle, PointD Point)> Handles(double unit, double zoom = 1)
    {
        if (IsBox || Kind == AnnotationKind.Magnifier)
        {
            var minimum = EdgeHandleMinimum * unit / Math.Max(zoom, 0.01);
            var list = new List<(AnnotationHandle, PointD)>
            {
                (AnnotationHandle.TopLeft, new PointD(Rect.X, Rect.Y)),
                (AnnotationHandle.TopRight, new PointD(Rect.Right, Rect.Y)),
                (AnnotationHandle.BottomLeft, new PointD(Rect.X, Rect.Bottom)),
                (AnnotationHandle.BottomRight, new PointD(Rect.Right, Rect.Bottom)),
            };
            if (Rect.Width >= minimum)
            {
                list.Add((AnnotationHandle.Top, new PointD(Rect.MidX, Rect.Y)));
                list.Add((AnnotationHandle.Bottom, new PointD(Rect.MidX, Rect.Bottom)));
            }

            if (Rect.Height >= minimum)
            {
                list.Add((AnnotationHandle.Left, new PointD(Rect.X, Rect.MidY)));
                list.Add((AnnotationHandle.Right, new PointD(Rect.Right, Rect.MidY)));
            }

            if (Kind == AnnotationKind.Magnifier && !Covers(Rect, Magnified))
            {
                list.Add((AnnotationHandle.Start, From));
            }

            return list;
        }

        if (Kind is AnnotationKind.Arrow or AnnotationKind.Line)
        {
            var list = new List<(AnnotationHandle, PointD)> { (AnnotationHandle.Start, From), (AnnotationHandle.End, To) };
            if (Distance(From, To) >= 32 * unit)
            {
                list.Add((AnnotationHandle.Bend, CurveMidpoint(From, To, Bend)));
            }

            return list;
        }

        if (Kind == AnnotationKind.Counter)
        {
            // 序号：外切正方形四个角（PLAN-v18 S19，mac 2901562d），拖哪个都以圆心为准改直径
            var radius = Style.CounterDiameter * unit / 2;
            return new[]
            {
                (AnnotationHandle.TopLeft, new PointD(From.X - radius, From.Y - radius)),
                (AnnotationHandle.TopRight, new PointD(From.X + radius, From.Y - radius)),
                (AnnotationHandle.BottomLeft, new PointD(From.X - radius, From.Y + radius)),
                (AnnotationHandle.BottomRight, new PointD(From.X + radius, From.Y + radius)),
            };
        }

        return Kind == AnnotationKind.Highlighter
            ? new[] { (AnnotationHandle.Start, From), (AnnotationHandle.End, To) }
            : Array.Empty<(AnnotationHandle, PointD)>();
    }

    /// <summary>标注的框不受屏幕边界管（长图标注、拖到选区外都行）：给 RegionMath 一个足够大的边界。</summary>
    private static readonly RectD Unbounded = new(-1e7, -1e7, 2e7, 2e7);

    /// <summary>
    /// 拖手柄改大小：矩形类同选区的手柄（RegionMath.Resized，PLAN-v18 S14 / mac 29655638）——角改宽高、边中点只改那条边，对边不动
    /// （拖过头会翻过去）；Shift 拖角保持原来的长宽比（拖边时不管 Shift），fromCenter（Alt）中心不动、对边反向一起动。
    /// 线类另一端不动、Shift 吸 45°（弯度跟着弦等比变）；弯曲手柄见 CurveBend（Shift 对称的弧）。不认的手柄原样返回。
    /// within（选区；不给就不管）：拖不出去（同画的时候，见 Room）；本来就伸在外面的（选区变小了）只是不能更出去，不会一按住就跳回边上。
    /// </summary>
    public Annotation Resized(
        AnnotationHandle handle, PointD point, bool constrained, double unit, bool fromCenter = false, RectD? within = null)
    {
        var limit = Unbounded;
        if (within is { } area)
        {
            var room = Room(Kind, Style, area, unit);
            var core = Core(unit);
            limit = RectD.FromLtrb(
                Math.Min(room.X, core.X), Math.Min(room.Y, core.Y), Math.Max(room.Right, core.Right), Math.Max(room.Bottom, core.Bottom));
        }

        var target = Limited(point, limit);
        if (Kind == AnnotationKind.Magnifier && handle == AnnotationHandle.Start)
        {
            return this with { From = target };
        }

        if (IsBox || Kind == AnnotationKind.Magnifier)
        {
            SelectionHandle? box = handle switch
            {
                AnnotationHandle.TopLeft => SelectionHandle.TopLeft,
                AnnotationHandle.TopRight => SelectionHandle.TopRight,
                AnnotationHandle.BottomLeft => SelectionHandle.BottomLeft,
                AnnotationHandle.BottomRight => SelectionHandle.BottomRight,
                AnnotationHandle.Top => SelectionHandle.Top,
                AnnotationHandle.Right => SelectionHandle.Right,
                AnnotationHandle.Bottom => SelectionHandle.Bottom,
                AnnotationHandle.Left => SelectionHandle.Left,
                _ => null,
            };
            if (box is not { } grip)
            {
                return this;
            }

            var corner = grip is SelectionHandle.TopLeft or SelectionHandle.TopRight or SelectionHandle.BottomLeft or SelectionHandle.BottomRight;
            // 局部放大：正圆、正方的镜片拖角一直是正的，别的 Shift 才保持比例；倍数不变，放大的那一块跟着镜片变大变小
            var keeps = constrained || (Kind == AnnotationKind.Magnifier && Math.Abs(Rect.Width - Rect.Height) < 0.01);
            double? ratio = keeps && corner && Rect.Height > 0 ? Rect.Width / Rect.Height : null;
            return this with { Rect = RegionMath.Resized(Rect, grip, target, limit, ratio, fromCenter) };
        }

        if (Kind == AnnotationKind.Counter && handle is AnnotationHandle.TopLeft or AnnotationHandle.TopRight or AnnotationHandle.BottomLeft or AnnotationHandle.BottomRight)
        {
            // 圆心不动，直径 = 拖到的点离圆心横竖较远的那个 × 2（角跟着光标走），夹在 14–160 DIP；伸出 within 的只裁画面
            var reach = Math.Max(Math.Abs(point.X - From.X), Math.Abs(point.Y - From.Y)) / Math.Max(unit, 0.01);
            return this with
            {
                Style = Style with
                {
                    Diameter = Math.Clamp(Math.Round(reach * 2), AnnotationStyle.MinDiameter, AnnotationStyle.MaxDiameter),
                },
            };
        }

        if (!IsSegment)
        {
            return this;
        }

        return handle switch
        {
            AnnotationHandle.Bend when Kind != AnnotationKind.Highlighter
                => this with { Bend = CurveBend(From, To, target, constrained, unit) },
            AnnotationHandle.Start => this with { From = constrained ? Shortened(To, Snapped(To, point), limit) : target },
            AnnotationHandle.End => this with { To = constrained ? Shortened(From, Snapped(From, point), limit) : target },
            _ => this,
        };
    }

    /// <summary>拉直（双击弯曲手柄）：两端不动；别的工具原样返回。</summary>
    public Annotation Straightened
        => Kind is AnnotationKind.Arrow or AnnotationKind.Line ? this with { Bend = VectorD.Zero } : this;

    /// <summary>
    /// 拖动画出的标注（文字、序号是单击放置，返回 null；画笔先给起止两点，由调用方累点）。
    /// constrained（按住 Shift）：矩形类变正方形 / 正圆，线类吸附到 45° 的倍数；fromCenter（按住 Alt，PLAN-v18 S14）：矩形类以起点为中心。
    /// room（见 Room；不给就不管）：画到边上就停住，Shift 时整个等比缩；画笔照手走，只裁画面。
    /// 局部放大：start 是要放大的地方，拖到哪镜片放哪（整个在 room 里；小选区里镜片跟着小），单击就在原处。unit 只有它用。
    /// </summary>
    public static Annotation? Drawn(
        AnnotationKind kind, PointD start, PointD end, bool constrained, AnnotationStyle style, bool fromCenter = false,
        RectD? room = null, double unit = 1)
    {
        var annotation = new Annotation { Kind = kind, Style = style };
        var limit = room ?? Unbounded;
        var anchor = Limited(start, limit);
        return kind switch
        {
            AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Mosaic or AnnotationKind.Spotlight
                => annotation with
                {
                    Rect = fromCenter || room is not null
                        ? RegionMath.Drawn(anchor, end, limit, constrained ? 1 : null, fromCenter)
                        : DrawnRect(start, end, constrained),
                },
            AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter
                => annotation with
                {
                    From = anchor,
                    To = constrained ? Shortened(anchor, Snapped(anchor, end), limit) : Limited(end, limit),
                },
            AnnotationKind.Pen => annotation with { Points = new[] { start, end } },
            AnnotationKind.Magnifier => annotation with { From = anchor, Rect = DrawnLens(constrained ? Snapped(anchor, end) : end, limit, unit) },
            _ => null,
        };
    }

    private static RectD DrawnLens(PointD center, RectD room, double unit)
    {
        var side = Math.Min(LensSide * unit, Math.Min(room.Width, room.Height) * 0.6);
        return RegionMath.Moved(new RectD(center.X - side / 2, center.Y - side / 2, side, side), 0, 0, room);
    }

    /// <summary>下一个序号：现有最大的 + 1。</summary>
    public static int NextCounter(IEnumerable<Annotation> annotations)
        => annotations.Where(annotation => annotation.Kind == AnnotationKind.Counter)
            .Select(annotation => annotation.Number).DefaultIfEmpty(0).Max() + 1;

    /// <summary>画的层次：马赛克 → 聚光灯 → 其余 → 序号。</summary>
    public int Layer => Kind switch
    {
        AnnotationKind.Mosaic => 0,
        AnnotationKind.Spotlight => 1,
        AnnotationKind.Counter => 3,
        _ => 2,
    };

    /// <summary>点中的最上面那条：按画的层次倒着找（序号压在后画的标注上面，马赛克、聚光灯垫在最下面），同一层后画的在上。</summary>
    public static Annotation? Topmost(IReadOnlyList<Annotation> annotations, PointD point, double unit)
    {
        Annotation? best = null;
        for (var index = annotations.Count - 1; index >= 0; index--)
        {
            var annotation = annotations[index];
            if ((best is null || annotation.Layer > best.Layer) && annotation.Contains(point, unit))
            {
                best = annotation;
            }
        }

        return best;
    }

    // MARK: 箭头

    /// <summary>
    /// 直箭头的锥形实心多边形（7 个点）：杆从尾部半宽 0.15 × 线宽渐粗到颈 0.6 × 线宽；箭头长 4 × 线宽、半角 28°
    /// （比这还短的箭头只剩箭头）。零长度返回 null。
    /// </summary>
    public static PointD[]? ArrowPolygon(PointD from, PointD to, double width, bool taper = true)
    {
        var length = Distance(from, to);
        if (length <= 0)
        {
            return null;
        }

        var head = Math.Min(length, width * 4);
        var wing = ArrowWing(from, to, width);
        var ux = (to.X - from.X) / length;
        var uy = (to.Y - from.Y) / length;
        var baseX = to.X - ux * head;
        var baseY = to.Y - uy * head;
        // 沿法向偏出 side（正数在箭头方向的左边，原点左上时看着是右边）
        PointD Beside(double x, double y, double side) => new(x - uy * side, y + ux * side);
        var neck = Math.Min(width * 0.6, wing);
        // 双头箭头的两半杆不收细（taper = false）：中间接上时不掐出一个细腰
        var tail = taper ? width * 0.15 : neck;
        return new[]
        {
            Beside(from.X, from.Y, tail), Beside(baseX, baseY, neck), Beside(baseX, baseY, wing), to,
            Beside(baseX, baseY, -wing), Beside(baseX, baseY, -neck), Beside(from.X, from.Y, -tail),
        };
    }

    /// <summary>箭头的轮廓（画和点中共用）：直的是 ArrowPolygon，弯的是 CurvedArrowPolygon。零长度 null。</summary>
    public static PointD[]? ArrowOutline(PointD from, PointD to, double width, VectorD bend)
        => bend == VectorD.Zero ? ArrowPolygon(from, to, width) : CurvedArrowPolygon(from, to, width, bend);

    /// <summary>
    /// 箭头要填的几块（画和点中共用）：单头一块；双头（选项 1，PLAN-v18 S18 / mac 43b0248e）在弧线中点切开，两半各一支杆不收细、
    /// 尖朝外的箭头（弯的按 de Casteljau 切成两段二次贝塞尔），两头的尖都是尖的；很短时两个头合成菱形。零长度是空的。
    /// </summary>
    public static IReadOnlyList<PointD[]> ArrowOutlines(PointD from, PointD to, double width, VectorD bend, bool doubled)
    {
        if (!doubled)
        {
            return ArrowOutline(from, to, width, bend) is { } single ? new[] { single } : Array.Empty<PointD[]>();
        }

        var control = bend == VectorD.Zero ? new PointD((from.X + to.X) / 2, (from.Y + to.Y) / 2) : CurveControl(from, to, bend);
        var middle = Quad(from, control, to, 0.5);
        var halves = bend == VectorD.Zero
            ? new[] { ArrowPolygon(middle, to, width, taper: false), ArrowPolygon(middle, from, width, taper: false) }
            : new[]
            {
                CurvedArrowAlong(middle, new PointD((control.X + to.X) / 2, (control.Y + to.Y) / 2), to, width, taper: false),
                CurvedArrowAlong(middle, new PointD((from.X + control.X) / 2, (from.Y + control.Y) / 2), from, width, taper: false),
            };
        return halves.Where(half => half is not null).Select(half => half!).ToArray();
    }

    /// <summary>
    /// 弯箭头（照 mac curvedArrowPath）：同直箭头的锥形实心多边形，沿二次贝塞尔弯过去。尖端是弧线的终点，箭头底边的中点落在
    /// 弧线上离尖端一个头长（4 × 线宽）处；杆是弧线到底边中点的那一段（de Casteljau 截出来），沿弧长从尾部半宽 0.15 × 线宽
    /// 渐粗到颈 0.6 × 线宽，按每个采样点的法向往两侧偏出。底边垂直于杆在颈部的走向（不垂直于底边中点到尖端的弦：弧线贴着尖端
    /// 拐得急时按弦摆会在颈部折一下），偏角最多 30°。整条弧都离尖端不到一个头长时头缩到最远那点。零长度 null。
    /// ponytail: 按法向偏移的轮廓在弧线半径小于杆的半宽处内侧自交，那一小块可能描不满（同 mac），真碰到再改成逐段取并集。
    /// </summary>
    public static PointD[]? CurvedArrowPolygon(PointD from, PointD to, double width, VectorD bend)
        => CurvedArrowAlong(from, CurveControl(from, to, bend), to, width, taper: true);

    /// <summary>沿 from → control → to 这段二次贝塞尔的弯箭头（CurvedArrowPolygon 的本体）；taper = false 时杆不收细（双头的两半）。</summary>
    private static PointD[]? CurvedArrowAlong(PointD from, PointD control, PointD to, double width, bool taper)
    {
        var samples = Sample(from, control, to);
        var head = Math.Min(width * 4, samples.Max(point => Distance(point, to)));
        bool Far(PointD point) => Distance(point, to) >= head;
        var index = -1;
        for (var at = samples.Length - 1; at >= 0; at--)
        {
            if (Far(samples[at]))
            {
                index = at;
                break;
            }
        }

        if (head <= 0 || index < 0)
        {
            return null;
        }

        // 最后一个够远的采样点和下一个之间二分出底边中点
        var step = 1.0 / (samples.Length - 1);
        var (low, high) = (index * step, Math.Min(1, (index + 1) * step));
        for (var round = 0; round < 24; round++)
        {
            var middle = (low + high) / 2;
            if (Far(Quad(from, control, to, middle)))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        var baseCenter = Quad(from, control, to, low);
        var length = Distance(baseCenter, to);
        if (length <= 0)
        {
            return null;
        }

        var axis = new VectorD((to.X - baseCenter.X) / length, (to.Y - baseCenter.Y) / length);
        // 杆：[0, low] 那段弧的控制点是 from → control 的 low 处；它在颈部的走向是 base − bodyControl
        var bodyControl = new PointD(from.X + (control.X - from.X) * low, from.Y + (control.Y - from.Y) * low);
        var end = new VectorD(baseCenter.X - bodyControl.X, baseCenter.Y - bodyControl.Y);
        var skew = Math.Clamp(
            Math.Atan2(axis.X * end.Y - axis.Y * end.X, axis.X * end.X + axis.Y * end.Y), -Math.PI / 6, Math.PI / 6);
        var across = new VectorD(
            axis.X * Math.Cos(skew) - axis.Y * Math.Sin(skew), axis.X * Math.Sin(skew) + axis.Y * Math.Cos(skew));
        static PointD Beside(PointD point, VectorD direction, double side)
            => new(point.X - direction.Y * side, point.Y + direction.X * side);
        var body = Sample(from, bodyControl, baseCenter);
        var run = new double[body.Length];
        for (var at = 1; at < body.Length; at++)
        {
            run[at] = run[at - 1] + Distance(body[at - 1], body[at]);
        }

        var total = Math.Max(run[^1], double.Epsilon);
        var wing = head * Math.Tan(28 * Math.PI / 180);
        var neck = Math.Min(width * 0.6, wing);
        var tail = taper ? width * 0.15 : neck;
        var left = new List<PointD>();
        var right = new List<PointD>();
        for (var at = 0; at < body.Length - 1; at++)
        {
            // 切线：B'(s) ∝ (1 − s)(c − a) + s(b − c)；退化成 0 时用底边的朝向
            var s = (double)at / (body.Length - 1);
            var tangent = new VectorD(
                (1 - s) * (bodyControl.X - from.X) + s * (baseCenter.X - bodyControl.X),
                (1 - s) * (bodyControl.Y - from.Y) + s * (baseCenter.Y - bodyControl.Y));
            var size = Math.Sqrt(tangent.X * tangent.X + tangent.Y * tangent.Y);
            var direction = size > 0 ? new VectorD(tangent.X / size, tangent.Y / size) : across;
            var half = tail + (neck - tail) * run[at] / total;
            left.Add(Beside(body[at], direction, half));
            right.Add(Beside(body[at], direction, -half));
        }

        right.Reverse();
        return left
            .Concat(new[]
            {
                Beside(baseCenter, across, neck), Beside(baseCenter, across, wing), to,
                Beside(baseCenter, across, -wing), Beside(baseCenter, across, -neck),
            })
            .Concat(right)
            .ToArray();
    }

    /// <summary>二次贝塞尔上按 t 均分的点（含两端）：按控制折线长每 3 个单位一段、16–400 段。</summary>
    private static PointD[] Sample(PointD start, PointD control, PointD end)
    {
        var length = Distance(control, start) + Distance(end, control);
        var segments = Math.Min(400, Math.Max(16, (int)(length / 3)));
        var points = new PointD[segments + 1];
        for (var step = 0; step <= segments; step++)
        {
            points[step] = Quad(start, control, end, (double)step / segments);
        }

        return points;
    }

    /// <summary>箭头底边的半宽：头长 × tan 28°（弯的头长按 4 × 线宽算，外框宁大勿小）。</summary>
    public static double ArrowWing(PointD from, PointD to, double width, VectorD bend = default)
    {
        var head = bend == VectorD.Zero ? Math.Min(Distance(from, to), width * 4) : width * 4;
        return head * Math.Tan(28 * Math.PI / 180);
    }

    // MARK: 虚线（PLAN-v63，mac 14def841）

    private bool IsDashed => Style.Dash != AnnotationDash.Solid && AnnotationKinds.CanDash(Kind, Style);

    /// <summary>
    /// 一段和一段空各多长：圆头，看起来画 3 份线宽、空 2 份。按总长凑成整数段——线、箭头两头都落在一段上，矩形、椭圆绕一圈接得上。
    /// 太短、画不出两段的 null（照实线画）。点线：圆头的零长一段就是一个圆点，圆心隔两份线宽多一点。
    /// </summary>
    public static (double On, double Off)? DashLengths(double total, double width, bool closed, bool dotted = false)
    {
        if (total < width * (closed ? 10 : 6))
        {
            return null;
        }

        if (dotted)
        {
            // 开口的线最后一个点落在末端：浮点差一丝就少画它，段长收一点点
            var dots = Math.Max(1, Math.Round(total / (2.2 * width), MidpointRounding.AwayFromZero));
            return (0.001, total / dots - 0.001 - (closed ? 0 : 0.002));
        }

        var count = Math.Max(1, Math.Round((total - (closed ? 0 : 2 * width)) / (5 * width), MidpointRounding.AwayFromZero));
        var part = total / (count * 5 + (closed ? 0 : 2));
        return (part * 2, part * 3);
    }

    /// <summary>矩形（圆角 3，同画法）、椭圆（Ramanujan 近似，差不到半点）一圈多长。</summary>
    private double BoxPerimeter(double unit)
    {
        var (a, b) = (Rect.Width / 2, Rect.Height / 2);
        return Kind == AnnotationKind.Ellipse
            ? Math.PI * (3 * (a + b) - Math.Sqrt((3 * a + b) * (a + 3 * b)))
            : 2 * (Rect.Width + Rect.Height) - (8 - 2 * Math.PI) * Math.Min(3 * unit, Math.Min(a, b));
    }

    /// <summary>矩形、椭圆描边的虚线段长；实线、太小画不出两段的 null。</summary>
    public (double On, double Off)? BoxDash(double unit)
        => IsBox && IsDashed ? DashLengths(BoxPerimeter(unit), Style.LineWidth * unit, closed: true, Style.Dash == AnnotationDash.Dotted) : null;

    /// <summary>
    /// 箭头、直线的虚线（弯的沿弧线）：断开的那条折线、它的段长、几个整个的箭头（杆不收细）。实线、太短的 null（照实线画）。
    /// </summary>
    public (IReadOnlyList<PointD> Line, double On, double Off, IReadOnlyList<PointD[]> Tips)? DashedSpine(double unit)
    {
        if (!IsDashed || Kind is not (AnnotationKind.Arrow or AnnotationKind.Line))
        {
            return null;
        }

        var width = Style.LineWidth * unit;
        var line = CurvePoints(From, To, Bend).ToList();
        var tips = new List<PointD[]>();
        for (var head = 0; head < (Kind == AnnotationKind.Arrow ? Style.Option == 1 ? 2 : 1 : 0); head++)
        {
            // 从尾巴上截掉箭头那么长，下一个箭头（双头）换另一头
            var end = line[^1];
            if (Trim(line, width * 4) is not { } bottom || ArrowPolygon(bottom, end, width) is not { } tip)
            {
                return null;
            }

            tips.Add(tip);
            line.Reverse();
        }

        var total = line.Zip(line.Skip(1), Distance).Sum();
        return DashLengths(total, width, closed: false, Style.Dash == AnnotationDash.Dotted) is { } dash
            ? (line, dash.On, dash.Off, tips) : null;
    }

    /// <summary>从折线的末尾截掉 distance 那么长，给出新的末端；整条都不够长是 null（折线照样被截空了，调用方不再用）。</summary>
    private static PointD? Trim(List<PointD> line, double distance)
    {
        while (line.Count >= 2)
        {
            var end = line[^1];
            line.RemoveAt(line.Count - 1);
            var previous = line[^1];
            var step = Distance(end, previous);
            if (step > distance)
            {
                var t = distance / step;
                var cut = new PointD(end.X + (previous.X - end.X) * t, end.Y + (previous.Y - end.Y) * t);
                line.Add(cut);
                return cut;
            }

            distance -= step;
        }

        return null;
    }

    // MARK: 弯曲（箭头、直线）

    /// <summary>弧线中点（弯曲手柄）：弦中点 + bend.X · d + bend.Y · d⊥（d = to − from，d⊥ = (−d.Y, d.X)）。</summary>
    public static PointD CurveMidpoint(PointD from, PointD to, VectorD bend)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        return new PointD(
            (from.X + to.X) / 2 + bend.X * dx - bend.Y * dy,
            (from.Y + to.Y) / 2 + bend.X * dy + bend.Y * dx);
    }

    /// <summary>二次贝塞尔的控制点：t = 0.5 处要落在弧线中点上，控制点 = 2 · 中点 − 弦中点。</summary>
    public static PointD CurveControl(PointD from, PointD to, VectorD bend)
    {
        var mid = CurveMidpoint(from, to, bend);
        return new PointD(2 * mid.X - (from.X + to.X) / 2, 2 * mid.Y - (from.Y + to.Y) / 2);
    }

    /// <summary>
    /// 弯曲手柄拖到 point 时的弯度（弧线中点就在 point 上）：离弦不到 StraightSnap 拉直；constrained（Shift）只留垂直弦的
    /// 那份，弯成左右对称的弧。沿弦的那份夹在 ±MaxAlong。弦长为 0 时是直的。
    /// </summary>
    public static VectorD CurveBend(PointD from, PointD to, PointD point, bool constrained, double unit = 1)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var lengthSquared = dx * dx + dy * dy;
        var vx = point.X - (from.X + to.X) / 2;
        var vy = point.Y - (from.Y + to.Y) / 2;
        var side = vy * dx - vx * dy; // v · d⊥ = 离弦的距离 × 弦长
        if (lengthSquared <= 0 || Math.Abs(side) < StraightSnap * unit * Math.Sqrt(lengthSquared))
        {
            return VectorD.Zero;
        }

        var along = constrained ? 0 : (vx * dx + vy * dy) / lengthSquared;
        return new VectorD(Math.Clamp(along, -MaxAlong, MaxAlong), side / lengthSquared);
    }

    /// <summary>箭头、直线的骨架折线：直的是两端，弯的是弧线上的采样点（按控制折线长每 3 个单位一段、16–400 段）。</summary>
    public static IReadOnlyList<PointD> CurvePoints(PointD from, PointD to, VectorD bend)
    {
        return bend == VectorD.Zero ? new[] { from, to } : Sample(from, CurveControl(from, to, bend), to);
    }

    /// <summary>弧线的外框：两端 + 每个轴上的极值点。直的就是两端围成的框。</summary>
    public static RectD CurveBox(PointD from, PointD to, VectorD bend)
    {
        var box = Box(from, to);
        if (bend == VectorD.Zero)
        {
            return box;
        }

        var control = CurveControl(from, to, bend);
        foreach (var t in new[] { Extremum(from.X, control.X, to.X), Extremum(from.Y, control.Y, to.Y) })
        {
            if (t is { } value)
            {
                var turn = Quad(from, control, to, value);
                box = RectD.FromLtrb(
                    Math.Min(box.X, turn.X), Math.Min(box.Y, turn.Y),
                    Math.Max(box.Right, turn.X), Math.Max(box.Bottom, turn.Y));
            }
        }

        return box;
    }

    public static PointD Quad(PointD start, PointD control, PointD end, double t)
    {
        var u = 1 - t;
        return new PointD(
            u * u * start.X + 2 * u * t * control.X + t * t * end.X,
            u * u * start.Y + 2 * u * t * control.Y + t * t * end.Y);
    }

    // MARK: 小工具

    /// <summary>end 绕 start 吸到 45° 的倍数，长度不变。</summary>
    public static PointD Snapped(PointD start, PointD end)
    {
        var angle = Math.Round(Math.Atan2(end.Y - start.Y, end.X - start.X) / (Math.PI / 4)) * (Math.PI / 4);
        var length = Distance(start, end);
        return new PointD(start.X + Math.Cos(angle) * length, start.Y + Math.Sin(angle) * length);
    }

    /// <summary>从 start 拖到 end 围成的框；constrained 时取长的那边成正方形，方向跟着拖的方向。</summary>
    public static RectD DrawnRect(PointD start, PointD end, bool constrained)
    {
        if (constrained)
        {
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            var side = Math.Max(Math.Abs(dx), Math.Abs(dy));
            end = new PointD(start.X + (dx < 0 ? -side : side), start.Y + (dy < 0 ? -side : side));
        }

        return Box(start, end);
    }

    /// <summary>点在多边形里：非零环绕（同 CGPath.contains 的默认、Win2D 填充的默认），弯箭头的轮廓自交处也算在里面。</summary>
    public static bool PolygonContains(IReadOnlyList<PointD> polygon, PointD point)
    {
        var winding = 0;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[j];
            var b = polygon[i];
            var side = (b.X - a.X) * (point.Y - a.Y) - (point.X - a.X) * (b.Y - a.Y);
            if (a.Y <= point.Y)
            {
                if (b.Y > point.Y && side > 0)
                {
                    winding++;
                }
            }
            else if (b.Y <= point.Y && side < 0)
            {
                winding--;
            }
        }

        return winding != 0;
    }

    /// <summary>这一轴上 (1−t)²a + 2t(1−t)b + t²c 的极值点（在 0–1 之间才算）。</summary>
    private static double? Extremum(double a, double b, double c)
    {
        var denominator = a - 2 * b + c;
        if (denominator == 0)
        {
            return null;
        }

        var t = (a - b) / denominator;
        return t > 0 && t < 1 ? t : null;
    }

    private static RectD Box(PointD a, PointD b)
        => RectD.FromLtrb(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    private static RectD Inflate(RectD rect, double by)
        => new(rect.X - by, rect.Y - by, rect.Width + by * 2, rect.Height + by * 2);

    /// <summary>落在边线 ± reach 里：外扩 reach 的框里、内缩 reach 的框外（内缩没了就是整块）。</summary>
    private static bool OnEdge(PointD point, RectD rect, double reach)
    {
        if (!Inflate(rect, reach).Contains(point))
        {
            return false;
        }

        var inner = new RectD(rect.X + reach, rect.Y + reach, rect.Width - reach * 2, rect.Height - reach * 2);
        return inner.Width <= 0 || inner.Height <= 0 ||
               !(point.X > inner.X && point.X < inner.Right && point.Y > inner.Y && point.Y < inner.Bottom);
    }

    private static PointD Shift(PointD point, double dx, double dy) => new(point.X + dx, point.Y + dy);

    private static double Distance(PointD a, PointD b) => Math.Sqrt(Square(a.X - b.X) + Square(a.Y - b.Y));

    private static double Square(double value) => value * value;
}
