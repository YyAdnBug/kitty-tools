// 截图翻译的「原位覆盖」（PLAN-v16 S1 / S1b，照 mac Translate/ScreenshotOverlay.swift，纯函数配单测）：把识字认出的一段段文字
// 从图上去掉，再把译文按原来的位置、原来的字色排回去，出一张能直接复制的图。
// 坐标：这里全程照 mac 用「像素、原点左下」（Segments 进来时从识字的左上原点翻过来），算法逐行照搬，不改方向；
// 像素是 BGRA 各 8 位（Windows 的截图），读写时按左下原点换行号。量字宽、折行要真字体，交给调用方的 ITextMeasure
// （App 里是 Win2D 的 CanvasTextLayout，单测里是按字数估的假的）。
// 排版规则（mac 2026-11-06）：正文段（行高和全图正文差不到两成）统一用一个基准字号，标题、小字按自己的行高；
// 译文行数多过原文先缩，最多缩到基准的四分之三，再多借下方的空白，借完还放不下才继续缩（宁可小也不丢字，最小 6.5）。
// 观感：只去掉字的像素，底色、渐变、边框留着；字色取原文的；每行译文的基线落在原文一行的基线上（基线、行距从像素里量）；
// 行内代码块跟着词走（原来的底框连字一起去掉，译文里还留着的代码词在新位置按原来的样子重画底框）；列表记号单独画。
// 对齐复查 R103（mac PR #25：5ef55b2f、d829b1b1）：
// - 英文正文译成中文时，识字框量到的是字面高度，按正文字体的大写字高和原文行距还原字号，先保字号、自然换行，按字形顶边对齐；
//   代码块和别的语言照旧。
// - 翻译前先按闭合容器（纯色、带边框的块，ScreenshotRegions）和字色分段（Prepare）：标签、浅色标题不并进正文；
//   按钮和标签按真实字形单行居中，正文从原来的左上角排、不出容器；去字和画字都留着容器的边框。
// PLAN-v29 T2（mac 0.10.6 PR #69：876ffa2b，修正 1911e0f3 4f18e987，总纲 363936c5）：
// - 分段前收拾行（Prepare）：横排菜单按大空隙拆开、行首被认成字的图标剥掉、行尾有胶囊底的计数角标剥出来、左右边界对到字上；
//   切段多看字色（容器外也看）、底色、横贯的分隔线、左边的图标列、上大下小的字号跳变；同一个闭合容器里并排好几段的不当按钮居中。
// - 英文译成中文的字号按原图量出的墨迹高度和原文的字形高度还原，不乘任何系数：Segoe UI 9 pt（96 DPI 下 12 像素）的界面正文
//   翻出来和 Microsoft YaHei UI 9 pt 的系统中文界面一样大（mac 写的是系统字体 13 pt）。一行的段按墨迹中线对齐。
// - 排不下时多试一步在原文框里缩字折行（Compact），字号同样不低于 10 pt，再放不下照旧进卡片。
// PLAN-v64（mac 0.12.1，2026-12-30）：
// - 平常的排法放不下的段，等别的段都排好了再来一轮（squeezes）：行挨着行、最小缩到 10 pt，还放不下才进卡片。
// - 伸出去的地方按小格看有没有图标、开关（OverlayPixels.IsBlank 的 tile），译文不盖上去。
// - 打码盖住的地方（covered）：译文不排进去，字被压着的段交给卡片，一个像素都不动；拿去识字的那张先涂掉（Masked）。
// - 代码段（MarkSourceCode）不翻，图上原样留着；翻好的每段在哪由 Blocks 给，点它看原文。
using System.Text;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

/// <summary>量字：一段字按某个宽度、字号折成几行；一段字一行的宽（列表记号让出多宽）。代码词用等宽字体量。</summary>
public interface ITextMeasure
{
    int LineCount(string text, double width, double fontSize, OverlayCode? code);

    double Width(string text, double fontSize);

    /// <summary>按 width 折好行之后最长那行有多宽（译文实际占的那块的右边界）。默认按一行的宽估。</summary>
    double Extent(string text, double width, double fontSize, OverlayCode? code) => Math.Min(width, Width(text, fontSize));

    /// <summary>折行有没有把一个拉丁词拆成两截（「Eleme / nt.」：窄栏里一个词都放不下时按字母断）。默认不拆。</summary>
    bool SplitsWord(string text, double width, double fontSize, OverlayCode? code) => false;

    /// <summary>字的上伸部（基线以上多高）。默认 0.8 个字号。</summary>
    double Ascent(double fontSize) => fontSize * 0.8;

    /// <summary>
    /// 正文字体的大写字高（H 的顶到基线；对齐复查 R103，mac 用系统字体的 capHeight 把英文识字框的高还原成字号）。
    /// 默认 0.7 个字号（Segoe UI 的值）。
    /// </summary>
    double CapHeight(double fontSize) => fontSize * 0.7;

    /// <summary>
    /// 按 width 折行、行距 pitch 排好（bold 用粗体，不带代码块）之后，字形墨迹的外接框：x 从排字框左边起，y 以第一行的基线为 0、
    /// 向上为正；还有排成几行、折行有没有拆开拉丁词（对齐复查 R103：按钮、标签按真实字形居中，汉字按字形顶边对齐）。
    /// 默认按 LineCount / Extent / Ascent 估（单测的假字体）。
    /// </summary>
    (int Lines, OverlayRect Bounds, bool SplitsWord) Ink(string text, double width, double fontSize, double pitch, bool bold)
    {
        var lines = LineCount(text, width, fontSize, null);
        var bottom = -fontSize * 0.2 - Math.Max(0, lines - 1) * pitch;
        return (lines, OverlayRect.FromEdges(0, bottom, Extent(text, width, fontSize, null), Ascent(fontSize)), SplitsWord(text, width, fontSize, null));
    }
}

public readonly record struct OverlayRgb(double Red, double Green, double Blue)
{
    /// <summary>相对亮度（Rec. 601）：深底配白字、浅底配黑字。</summary>
    public double Luminance => 0.299 * Red + 0.587 * Green + 0.114 * Blue;

    /// <summary>有多「彩」：最大通道减最小通道（灰、黑、白都接近 0）。</summary>
    public double Chroma => Math.Max(Red, Math.Max(Green, Blue)) - Math.Min(Red, Math.Min(Green, Blue));

    /// <summary>两个颜色差多少：三个通道里差得最大的那个（0–1）。</summary>
    public double Distance(OverlayRgb other)
        => Math.Max(Math.Abs(Red - other.Red), Math.Max(Math.Abs(Green - other.Green), Math.Abs(Blue - other.Blue)));

    public static readonly OverlayRgb Light = new(1, 1, 1);
}

/// <summary>矩形（像素、原点左下）：MinX / MinY 是左下角。</summary>
public readonly record struct OverlayRect(double X, double Y, double Width, double Height)
{
    public double MinX => X;
    public double MinY => Y;
    public double MaxX => X + Width;
    public double MaxY => Y + Height;
    public double MidX => X + Width / 2;
    public double MidY => Y + Height / 2;

    public static OverlayRect FromEdges(double minX, double minY, double maxX, double maxY) => new(minX, minY, maxX - minX, maxY - minY);

    public OverlayRect Offset(double dx, double dy) => this with { X = X + dx, Y = Y + dy };

    /// <summary>other 整个在里面（边可以重合；同 CGRect.contains(_: CGRect)）。</summary>
    public bool Contains(OverlayRect other)
        => other.MinX >= MinX && other.MaxX <= MaxX && other.MinY >= MinY && other.MaxY <= MaxY;

    public OverlayRect Union(OverlayRect other)
        => FromEdges(Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY), Math.Max(MaxX, other.MaxX), Math.Max(MaxY, other.MaxY));

    public OverlayRect Intersection(OverlayRect other)
    {
        var minX = Math.Max(MinX, other.MinX);
        var minY = Math.Max(MinY, other.MinY);
        var maxX = Math.Min(MaxX, other.MaxX);
        var maxY = Math.Min(MaxY, other.MaxY);
        return maxX > minX && maxY > minY ? FromEdges(minX, minY, maxX, maxY) : default;
    }

    public bool Contains(double x, double y) => x >= MinX && x < MaxX && y >= MinY && y < MaxY;
}

/// <summary>段里一个拉丁词和它的框（像素、原点左下）：认哪些词在行内代码块里。</summary>
public readonly record struct OverlayWord(string Text, OverlayRect Box);

/// <summary>行内代码块的样子，从原图量出来；译文里原样留着的代码词按它重画底框。</summary>
public sealed record OverlayCode
{
    /// <summary>每个代码块里的词（按原文顺序）：一个代码块常常不止一个词，译文里整串出现才画。</summary>
    public IReadOnlyList<IReadOnlyList<string>> Phrases { get; init; } = System.Array.Empty<IReadOnlyList<string>>();

    public OverlayRgb Fill { get; init; }

    /// <summary>描边和它多宽；没有描边时 null。</summary>
    public OverlayRgb? Border { get; init; }

    public double BorderWidth { get; init; }

    /// <summary>代码块里字的颜色；取不到 null，用正文的。</summary>
    public OverlayRgb? Text { get; init; }

    /// <summary>底框比字左右各宽出多少、顶边在基线上方多少、底边在基线下方多少（像素）。</summary>
    public double Padding { get; init; }

    public double Above { get; init; }

    public double Below { get; init; }
}

/// <summary>一段：行框并集（像素、原点左下）、接好的原文、段内的中位行高、有几行；出图时再从像素里量出基线、行距、代码块。</summary>
public sealed record OverlaySegment
{
    public OverlayRect Box { get; init; }

    public string Text { get; init; } = string.Empty;

    public double LineHeight { get; init; }

    public int LineCount { get; init; } = 1;

    /// <summary>列表项的正文列离段框左边多远（第二行起的左边界）；不是列表项或量不出来时 0。</summary>
    public double Inset { get; init; }

    public IReadOnlyList<OverlayWord> Words { get; init; } = System.Array.Empty<OverlayWord>();

    /// <summary>从像素里量出来的第一行基线、行距；没量（纯几何的单测）时按行框估。</summary>
    public double? Baseline { get; init; }

    public double? Pitch { get; init; }

    /// <summary>
    /// 从像素里量出来的单行墨迹高度（不含识字框的上下余量；mac PR #69；多行的段取最高的一行，PLAN-v49），和单行段的竖直中线；
    /// 没量、量不准时 null。
    /// </summary>
    public double? InkHeight { get; init; }

    public double? InkMidY { get; init; }

    public OverlayCode? Code { get; init; }

    /// <summary>近似纯色背景的闭合容器（像素、原点左下）；没有可靠边界时 null，照原来的文章排版。</summary>
    public OverlayRect? Container { get; init; }

    /// <summary>翻译前已经分析过（Prepare：量过基线、找过容器）；Container 是 null 也算分析过，出图时不再扫一遍整张图。</summary>
    public bool IsAnalyzed { get; init; }

    /// <summary>同一个容器里、多行正文上方左边对齐的一行标题：用粗体量和画。</summary>
    public bool IsHeading { get; init; }

    /// <summary>几行像代码（OcrCode.IsCodeLine），和这一段是不是代码（MarkSourceCode）：是的话不翻，图上原样留着。</summary>
    public int CodeLines { get; init; }

    public bool IsSourceCode { get; init; }

    /// <summary>按钮、标签：一行，容器不到三个行高、十六个行高宽。</summary>
    public bool IsControl => Container is { } container && LineCount == 1 &&
                             container.Height <= LineHeight * 3 && container.Width <= LineHeight * 16;
}

/// <summary>翻好的一段在选区图里的位置（像素、原点左下；原文和译文占的地方合在一起）和它的原文、译文：截图页里点它看原文。</summary>
public readonly record struct OverlayBlock(OverlayRect Area, string Source, string Translation);

/// <summary>一段排好之后要画的东西。</summary>
public sealed record OverlaySpan
{
    public string Text { get; init; } = string.Empty;

    /// <summary>列表记号：画在原文段框的左边、第一行的基线上。</summary>
    public string? Marker { get; init; }

    public OverlayRect Source { get; init; }

    /// <summary>要去字的范围：里面只换掉字的像素（有代码块的段连代码块的底框一起换），底色留着。</summary>
    public OverlayRect Erase { get; init; }

    /// <summary>用周围空白排的段：译文那块另外去字（和原文不一定挨着，不并进 Erase 的外接框）；照原文基线排的是 null。</summary>
    public OverlayRect? Cover { get; init; }

    /// <summary>译文实际占的地方（字、列表记号、重画的代码块）：段与段之间、和别的段的原文都不相交。</summary>
    public OverlayRect Area { get; init; }

    /// <summary>正文排在哪：左边界和宽度；顶边和原文顶边齐平，底边是最多往下长到哪。</summary>
    public OverlayRect Frame { get; init; }

    public double Baseline { get; init; }

    public double Pitch { get; init; }

    public double FontSize { get; init; }

    /// <summary>字号缩了多少（拟合后 / 基准）：重画的代码块底框跟着缩。</summary>
    public double Scale { get; init; }

    public double LineHeight { get; init; }

    public OverlayCode? Code { get; init; }

    /// <summary>容器里排的段：画字只画在这块里（容器往里收一条边框宽），去字的范围也收在里面，边框不动。</summary>
    public OverlayRect? Clip { get; init; }

    /// <summary>容器里的标题：粗体。</summary>
    public bool Bold { get; init; }
}

public static partial class ScreenshotOverlay
{
    /// <summary>字号下限（点，PLAN-v18 S7）：按 DPI 换成像素；基准本来就不到它的不缩。</summary>
    public const double MinimumPoints = 10;

    /// <summary>用周围空白居中排时的行距（字号的倍数）。</summary>
    private const double BlankLeading = 1.25;

    /// <summary>再排一轮（排紧）时上一行字的下沿到下一行字的上沿留多少（字号的倍数）。</summary>
    private const double TightGap = 0.14;

    /// <summary>字号和行高之比：0.9 时汉字的字面和原文的大写字母、上伸部差不多高（mac 对照微信）。</summary>
    public const double FontPerLineHeight = 0.9;

    /// <summary>量不到基线时按行框估：基线在行框顶边往下多少（行高的倍数）。</summary>
    private const double BaselineDrop = 0.72;

    /// <summary>代码词用等宽字体，比正文小一点。</summary>
    public const double CodeScale = 0.88;

    /// <summary>量「排成一行」时给的宽度：够长，不会折行。</summary>
    private const double LongLine = 1_000_000;

    private const double BodyTolerance = 0.2;
    private const double ShrinkFloor = 0.75;
    /// <summary>去字的范围在段框外再扩多少（行高的倍数）：盖住抗锯齿的毛边，又不抹掉紧挨着的图标（mac PR #69 从 0.3 改小）；代码块的底框另外扩。</summary>
    private const double ErasePad = 0.14;

    /// <summary>和所在那一小块的底色差过这么多才算字（0–1）。</summary>
    private const double InkThreshold = 0.16;

    /// <summary>和底色差过这么多算「不是底色」（代码块的底、描边）。</summary>
    private const double FillThreshold = 0.03;

    [GeneratedRegex(@"^[A-Za-z0-9_](?:[A-Za-z0-9_.\-]*[A-Za-z0-9_])?")]
    private static partial Regex LatinWord();

    // ---- 分段

    /// <summary>
    /// 识字的行（左上原点的像素框）→ 按段分好的块（切段规则同 OcrText.Groups）；框翻成左下原点。
    /// 词：每个识字词里拉丁字母、数字、下划线组成的那一截（`total_comments_evaluated`、`v1.2`）。
    /// mergeRows：先把同一排的碎块接回一行（MergeRowFragments）；Prepare 已经接过、又按大空隙拆开了，传 false（不然又接回去）。
    /// </summary>
    public static List<OverlaySegment> Segments(IReadOnlyList<OcrLine> lines, double imageWidth, double imageHeight, bool mergeRows = true)
    {
        var result = new List<OverlaySegment>();
        if (imageWidth <= 0 || imageHeight <= 0)
        {
            return result;
        }

        OverlayRect Flip(RectD box) => new(box.X, imageHeight - box.Y - box.Height, box.Width, box.Height);
        foreach (var group in OcrText.Groups(mergeRows ? MergeRowFragments(lines) : lines))
        {
            var text = OcrText.JoinLine(group.Select(line => line.Text));
            if (text.Length == 0)
            {
                continue;
            }

            var box = Flip(group[0].Box);
            foreach (var line in group.Skip(1))
            {
                box = box.Union(Flip(line.Box));
            }

            var heights = group.Select(line => line.Box.Height).OrderBy(value => value).ToList();
            var lineHeight = heights[heights.Count / 2];
            double inset = 0;
            if (group.Count > 1 && OcrText.ListMarker(group[0].Text) is not null)
            {
                var column = group.Skip(1).Min(line => line.Box.X);
                var measured = column - box.MinX;
                if (measured > 0 && measured < 4 * lineHeight)
                {
                    inset = measured;
                }
            }

            var words = new List<OverlayWord>();
            foreach (var word in group.SelectMany(line => line.Words ?? (IReadOnlyList<OcrWord>)System.Array.Empty<OcrWord>()))
            {
                var match = LatinWord().Match(word.Text.TrimStart('(', '（', '[', '"', '\'', '`'));
                if (match.Success)
                {
                    words.Add(new OverlayWord(match.Value, Flip(word.Box)));
                }
            }

            result.Add(new OverlaySegment
            {
                Box = box,
                Text = text,
                LineHeight = lineHeight,
                LineCount = group.Count,
                Inset = inset,
                Words = words,
                CodeLines = group.Count(line => OcrCode.IsCodeLine(line.Text)),
            });
        }

        return result;
    }

    /// <summary>
    /// Windows 的识字在行内代码块这种底色变了的地方会把一行切成几段「行」（`Use` | `max_size` | `to limit …`），mac 的 Vision 给的是整行。
    /// 同一排（纵向重叠过矮的那个的一半）、横向挨着（空隙不到 1.5 个行高）的几段先接回一行，再分段；两栏之间的空隙一般远大于这个。
    /// 中日文之间直接接，别的加一个空格（同 OcrText.JoinLine）。
    /// </summary>
    public static List<OcrLine> MergeRowFragments(IReadOnlyList<OcrLine> lines)
    {
        // 识字给的顺序不一定从左到右（实测 `to limit …` 排在 `Use max` 前面）：先按排归拢，排里按 x 排好再接
        var rows = new List<List<(OcrLine Line, int Order)>>();
        for (var order = 0; order < lines.Count; order++)
        {
            var line = lines[order];
            var row = rows.FirstOrDefault(row => row.Any(other =>
                Math.Min(other.Line.Box.Bottom, line.Box.Bottom) - Math.Max(other.Line.Box.Y, line.Box.Y) >=
                Math.Min(other.Line.Box.Height, line.Box.Height) * 0.5));
            if (row is null)
            {
                rows.Add(new List<(OcrLine, int)> { (line, order) });
            }
            else
            {
                row.Add((line, order));
            }
        }

        // 接好的行按组成它的那几段里最早出现的那段排（两栏的版面照旧一栏一栏地出，不交错）
        var result = new List<(OcrLine Line, int Order)>();
        foreach (var row in rows)
        {
            (OcrLine Line, int Order)? current = null;
            foreach (var (line, order) in row.OrderBy(item => item.Line.Box.X))
            {
                if (current is { } left)
                {
                    var gap = line.Box.X - left.Line.Box.Right;
                    if (gap <= Math.Max(left.Line.Box.Height, line.Box.Height) * 1.5)
                    {
                        var box = RectD.FromLtrb(
                            Math.Min(left.Line.Box.X, line.Box.X), Math.Min(left.Line.Box.Y, line.Box.Y),
                            Math.Max(left.Line.Box.Right, line.Box.Right), Math.Max(left.Line.Box.Bottom, line.Box.Bottom));
                        var words = (left.Line.Words ?? System.Array.Empty<OcrWord>()).Concat(line.Words ?? System.Array.Empty<OcrWord>()).ToList();
                        current = (new OcrLine(OcrText.JoinLine(new[] { left.Line.Text, line.Text }), box, words), Math.Min(left.Order, order));
                        continue;
                    }

                    result.Add(left);
                }

                current = (line, order);
            }

            if (current is { } last)
            {
                result.Add(last);
            }
        }

        return result.OrderBy(item => item.Order).Select(item => item.Line).ToList();
    }

    /// <summary>这段有没有值得翻译的内容：字母、数字、汉字都算；纯标点、分隔线、装饰符不算（mac hasTranslatableContent）。</summary>
    public static bool HasTranslatableContent(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsLetterOrDigit(text, index))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 横排菜单（`Author ▾ Label ▾ Projects`）被认成一行时按大空隙拆开（mac OCR.splitWideGaps，PR #69，只在盖回时）：相邻两个词之间
    /// 空过 1.35 个行高、或者夹着两边都有空的孤立短符号（下拉箭头被认成的 `-` `·` `▾`，这个符号丢掉），就另起一行。
    /// mac 在识字时拆；Windows 放在 MergeRowFragments 之后——接碎块的门槛 1.5 个行高比拆的大，先拆会接回去。
    /// 字照识字那样从词拼回来（OcrText.JoinWords + RemoveCjkSpaces）；词不全（接过的碎块里有没带词的）时不拆，免得丢字。
    /// </summary>
    public static List<OcrLine> SplitWideGaps(OcrLine line)
    {
        var tokens = line.Words ?? Array.Empty<OcrWord>();
        static int Content(string text) => text.Count(char.IsLetterOrDigit);
        if (tokens.Count < 2 || tokens.Sum(token => Content(token.Text)) != Content(line.Text))
        {
            return new List<OcrLine> { line };
        }

        var height = Math.Max(1, line.Box.Height);
        bool IsSeparator(int index)
        {
            var token = tokens[index];
            if (Content(token.Text) > 0 || token.Text.Length > 2 || index == 0 || index == tokens.Count - 1)
            {
                return false;
            }

            var previous = tokens[index - 1].Box;
            var next = tokens[index + 1].Box;
            return (token.Box.X - previous.Right >= 0.35 * height && next.X - token.Box.Right >= 0.35 * height) ||
                   next.X - previous.Right >= 1.45 * height;
        }

        var groups = new List<List<OcrWord>> { new() };
        var split = false;
        for (var index = 0; index < tokens.Count; index++)
        {
            if (IsSeparator(index))
            {
                if (groups[^1].Count > 0)
                {
                    groups.Add(new List<OcrWord>());
                }

                split = true;
                continue;
            }

            if (groups[^1].Count > 0 && tokens[index].Box.X - groups[^1][^1].Box.Right > 1.35 * height)
            {
                groups.Add(new List<OcrWord>());
                split = true;
            }

            groups[^1].Add(tokens[index]);
        }

        if (!split)
        {
            return new List<OcrLine> { line };
        }

        var result = new List<OcrLine>();
        foreach (var group in groups.Where(words => words.Count > 0))
        {
            var text = OcrText.RemoveCjkSpaces(
                OcrText.JoinWords(group.Select(word => (word.Text, word.Box.X, word.Box.Right, word.Box.Height)).ToList()).Trim());
            if (text.Length > 0)
            {
                var box = RectD.FromLtrb(
                    group.Min(word => word.Box.X), group.Min(word => word.Box.Y), group.Max(word => word.Box.Right), group.Max(word => word.Box.Bottom));
                result.Add(new OcrLine(text, box, group));
            }
        }

        return result.Count > 0 ? result : new List<OcrLine> { line };
    }

    /// <summary>
    /// 翻译前的分段（对齐复查 R103，mac prepareSegments；PLAN-v29 T2 跟上 PR #69）：先收拾行——接回碎块、横排菜单按大空隙拆开、
    /// 行首被认成字的图标剥掉、行尾有胶囊底的计数角标剥出来、左右边界对到字上；再一行行看，换了容器、字色、底色，中间隔着分隔线，
    /// 上下两行左边都有单独的图标，或者上大下小的字号跳变，就另起一段，每一截里照 Segments 接段——右上角的标签不混进正文，
    /// 白色标题不吞掉灰色说明，带图标的菜单项各成一段。纯符号的行（图标被单独认成 `→`）照旧当段：不翻、不擦，别的段去字时绕开它。
    /// 每段顺手量好基线、行距、墨迹高度、代码块，记下容器（IsAnalyzed），出图时不再扫一遍。只读 original；扫像素，放在后台线程调。
    /// </summary>
    public static List<OverlaySegment> Prepare(IReadOnlyList<OcrLine> lines, OverlayPixels original)
    {
        // ponytail: 收拾行的几步和下面切段的门槛（字色 0.18 / 0.24、底色 0.045、分隔线、图标列、字号跳变 1.32 / 1.25）只在
        // GitHub 深色页和官网的应用截图上调过（mac）；换了版面切错、擦错时拿那张截图回来调，样本多了再建一套带标注的截图集跑回归
        var cleaned = AlignPixelBounds(
            StripTrailingBadges(StripLeadingIcons(MergeRowFragments(lines).SelectMany(line => SplitWideGaps(line)).ToList(), original), original),
            original);
        var result = new List<OverlaySegment>();
        var detector = new ScreenshotRegions(original.Width, original.Height);
        var run = new List<OcrLine>();
        OverlayRect? previousBox = null;
        double previousHeight = 0;
        double? previousInkHeight = null;
        OverlayRect? previousContainer = null;
        OverlayRgb? previousInk = null;
        OverlayRgb? previousBackground = null;
        var previousHasIcon = false;
        void Flush()
        {
            foreach (var segment in Segments(run, original.Width, original.Height, mergeRows: false))
            {
                result.Add(Measure(segment, original) with { Container = previousContainer, IsAnalyzed = true });
            }

            run.Clear();
        }

        foreach (var line in cleaned)
        {
            var singles = Segments(new[] { line }, original.Width, original.Height, mergeRows: false);
            if (singles.Count == 0)
            {
                continue;
            }

            var single = singles[0];
            var background = original.Background(single.Box, single.Box);
            var container = detector.Container(single.Box, single.LineHeight, background, original.Color);
            var ink = original.Foreground(single.Box, background);
            var inkHeight = original.InkMetrics(single.Box, background)?.Height;
            var hasIcon = original.HasLeadingIcon(single.Box, single.LineHeight, background);
            // 字色变了：容器里 0.18；容器外（原来不看）0.24，抗锯齿的小字量出来深浅不一，门槛高一点
            var changedInk = previousInk is { } before && ink is { } now && before.Distance(now) > (container is not null ? 0.18 : 0.24);
            var changedBackground = previousBackground is { } oldBackground && oldBackground.Distance(background) > 0.045;
            var separated = previousBox is { } upper && original.HasHorizontalSeparator(upper, single.Box, background);
            var iconRows = previousHasIcon && hasIcon && previousBox is { } aboveRow &&
                           Math.Abs(aboveRow.MinX - single.Box.MinX) <= Math.Max(previousHeight, single.LineHeight) * 0.6;
            // 标题和下面一行小字说明（`Views` / `No saved views`）：上面的大、不超过 4 个词，下面的不是小写开头（段落的下一行），
            // 行高和量出来的墨迹高度同时明显跳变才断——长文章里没有下伸部的行不会被误切
            var sizeJump = run.Count > 0 && previousInkHeight is > 0 && inkHeight is > 0 &&
                           run[^1].Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= 4 &&
                           !(line.Text.Length > 0 && char.IsLower(line.Text[0])) &&
                           previousHeight > 1.32 * single.LineHeight && previousInkHeight.Value > 1.25 * inkHeight.Value;
            if (run.Count > 0 && (previousContainer != container || changedInk || changedBackground || separated || iconRows || sizeJump))
            {
                Flush();
            }

            run.Add(line);
            previousBox = single.Box;
            previousHeight = single.LineHeight;
            previousInkHeight = inkHeight;
            previousContainer = container;
            previousInk = ink;
            previousBackground = background;
            previousHasIcon = hasIcon;
        }

        Flush();
        // 同一个闭合容器里并排好几段（整条过滤栏、导航栏）：里面一行的标签不当单个按钮居中（不然排到整条栏的正中间去）
        var shared = result.Where(segment => segment.Container is not null)
            .GroupBy(segment => segment.Container!.Value)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();
        for (var index = 0; index < result.Count; index++)
        {
            if (result[index].Container is { } box && shared.Contains(box) && result[index].LineCount == 1 &&
                box.Height <= result[index].LineHeight * 3.5)
            {
                result[index] = result[index] with { Container = null };
            }
        }

        MarkHeadings(result);
        MarkSourceCode(result);
        return result;
    }

    /// <summary>
    /// 哪几段是代码（mac markSourceCode，2026-12-30：代码送去翻会把关键字译成中文、标点换成全角）：整张图里像代码的行至少 3 行时，
    /// 过半的行像代码的段；「$ 命令」一行就算。注释（多半换了颜色、自成一段）、代码外面的正文照翻。
    /// ponytail: 只有一两行、又没有提示符的代码照旧送去翻（和「2 file(s)」这种界面文字分不开）；和代码同色、切在同一段里的注释也跟着留原文。
    /// </summary>
    public static void MarkSourceCode(List<OverlaySegment> segments)
    {
        var total = segments.Sum(segment => segment.CodeLines);
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            segments[index] = segment with
            {
                IsSourceCode = total >= 3 ? segment.CodeLines * 2 > segment.LineCount : segment.LineCount == 1 && OcrCode.IsCommand(segment.Text),
            };
        }
    }

    /// <summary>行框（左上原点）翻成像素判断用的左下原点。</summary>
    private static OverlayRect Flip(RectD box, OverlayPixels original) => new(box.X, original.Height - box.Y - box.Height, box.Width, box.Height);

    /// <summary>
    /// 剥掉行首被认成字的图标（绿色 PR 图标认成 `I `、人像认成 `& `、胶囊边认成 `) `；mac stripLeadingIcons，4f18e987 修正）：
    /// 前缀不超过 3 个字。没有字母数字的（`&` `)` `→`）直接剥；有的（`We`、`40%`、`Top`）只在和正文颜色差过 0.22、彩度也差过 0.15 时才剥
    /// ——同色的多半是真字，1 倍小字的抗锯齿会把同一种黑字量成深浅不同的灰。同色的列表记号留给列表排版。
    /// 剥完按像素跳过图标和它后面的空，左边对到正文第一个字（SkipLeadingGlyph）。
    /// </summary>
    private static List<OcrLine> StripLeadingIcons(List<OcrLine> lines, OverlayPixels original)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var space = line.Text.IndexOf(' ', StringComparison.Ordinal);
            if (space <= 0)
            {
                continue;
            }

            var prefix = line.Text[..space];
            var rest = line.Text[space..].Trim();
            if (prefix.Length > 3 || rest.Length == 0 || !HasTranslatableContent(rest) || prefix.StartsWith('#'))
            {
                continue;
            }

            var box = Flip(line.Box, original);
            var height = Math.Max(1, box.Height);
            // 正文从哪起：优先用前缀后面那个词的框，没有就按前缀的字数估
            var firstWord = FirstWord().Match(rest).Value;
            var words = line.Words ?? Array.Empty<OcrWord>();
            var matched = words.Where(word => word.Box.X > box.MinX + height * 0.35 &&
                                              (firstWord.Length == 0 || string.Equals(FirstWord().Match(word.Text).Value, firstWord, StringComparison.OrdinalIgnoreCase)))
                .Select(word => (double?)word.Box.X)
                .FirstOrDefault();
            var next = matched ?? box.MinX + Math.Min(box.Width * 0.35, height * prefix.Length * 0.75);
            if (next <= box.MinX + 2 || next >= box.MaxX - 4)
            {
                continue;
            }

            var prefixRect = new OverlayRect(box.MinX, box.MinY, Math.Max(2, next - box.MinX), box.Height);
            var restRect = new OverlayRect(next, box.MinY, Math.Max(2, box.MaxX - next), box.Height);
            var background = original.Background(restRect, restRect);
            var foreign = original.Foreground(prefixRect, background) is { } prefixInk && original.Foreground(restRect, background) is { } restInk &&
                          prefixInk.Distance(restInk) > 0.22 && Math.Abs(prefixInk.Chroma - restInk.Chroma) > 0.15;
            // 同色的：列表记号留给列表排版，有字母数字的是真字
            if (!foreign && (OcrText.ListMarker(line.Text) is not null || prefix.Any(char.IsLetterOrDigit)))
            {
                continue;
            }

            var left = Math.Min(line.Box.Right - 1, original.SkipLeadingGlyph(box, box.MinX, background) ?? next);
            lines[index] = new OcrLine(
                rest, RectD.FromLtrb(left, line.Box.Y, line.Box.Right, line.Box.Bottom), words.Where(word => word.Box.MidX >= left - 2).ToList());
        }

        return lines;
    }

    /// <summary>
    /// 行尾单独的计数角标剥出来、留在图上（`Needs your review 0`；mac stripTrailingBadges，4f18e987 修正）：末尾是单个 `o` / `O`
    /// （圆形的 0 被认成字母），或者外面有填色胶囊的 1–3 位数字，和正文隔着空，就从字和行框里剥掉。光秃秃的数字
    /// （`macOS 15`、`instead of 3`、`Top 10`）是正文，不剥。
    /// </summary>
    private static List<OcrLine> StripTrailingBadges(List<OcrLine> lines, OverlayPixels original)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var match = TrailingBadge().Match(line.Text);
            if (!match.Success)
            {
                continue;
            }

            var head = line.Text[..match.Index].Trim();
            if (head.Length < 3 || !HasTranslatableContent(head))
            {
                continue;
            }

            var box = Flip(line.Box, original);
            var background = original.Background(box, box);
            // 英文句子几乎不会以单独的 o 结尾，空的门槛放宽到 0.18 个行高；数字 0.25，避开正常的词间空
            var letterO = match.Groups[1].Value is "o" or "O";
            // ponytail: 描边不填色的胶囊会被当成正文、角标数字跟着翻；真遇到再加「四周一圈都是描边色」那种判断
            if (original.TrimTrailingCluster(box, background, box.Height * (letterO ? 0.18 : 0.25)) is not { } badge ||
                badge.TextEnd <= box.MinX + box.Height ||
                (!letterO && !original.IsCapsule(badge.BadgeLeft, badge.BadgeRight, box, background)))
            {
                continue;
            }

            lines[index] = new OcrLine(
                head, RectD.FromLtrb(line.Box.X, line.Box.Y, Math.Max(line.Box.X + 2, badge.TextEnd), line.Box.Bottom),
                (line.Words ?? Array.Empty<OcrWord>()).Where(word => word.Box.MidX <= badge.TextEnd + 2).ToList());
        }

        return lines;
    }

    /// <summary>
    /// 按像素把有字的行左右边界对到字上（mac alignPixelBounds）：左边误包进一个异色的图标就收到正文起点；右边 / 左边切在同色的字上
    /// 就顺着补齐（右边最多 1.6 个行高、左边半个）。
    /// </summary>
    private static List<OcrLine> AlignPixelBounds(List<OcrLine> lines, OverlayPixels original)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (!HasTranslatableContent(line.Text))
            {
                continue;
            }

            var box = Flip(line.Box, original);
            var background = original.Background(box, box);
            if (original.Foreground(box, background) is not { } ink)
            {
                continue;
            }

            var left = Math.Max(box.MinX, original.TrimLeadingForeignColor(box, background, ink) ?? box.MinX);
            var right = original.ExtendRightThroughText(box.MaxX, box.MinY, box.MaxY, box.Height * 1.6, background, ink);
            left = original.ExtendLeftThroughText(left, box.MinY, box.MaxY, box.Height * 0.5, background, ink);
            lines[index] = line with { Box = new RectD(left, line.Box.Y, Math.Max(2, right - left), line.Box.Height) };
        }

        return lines;
    }

    [GeneratedRegex(@"[A-Za-z0-9_]+")]
    private static partial Regex FirstWord();

    [GeneratedRegex(@"\s+([0-9]{1,3}|[oO])$")]
    private static partial Regex TrailingBadge();

    /// <summary>同一个容器里、多行正文上方左边对齐的一行（mac markHeadings）：标题，粗体量和画。</summary>
    private static void MarkHeadings(List<OverlaySegment> segments)
    {
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            if (segment.Container is not { } container || segment.IsControl || segment.LineCount != 1)
            {
                continue;
            }

            segments[index] = segment with
            {
                IsHeading = segments.Any(other => other.Container == container && other.LineCount > 1 &&
                                                  other.Box.MaxY < segment.Box.MinY &&
                                                  Math.Abs(other.Box.MinX - segment.Box.MinX) < segment.LineHeight * 0.5),
            };
        }
    }

    // ---- 排版

    /// <summary>每段用多大字号、画在哪（只要排好的段；放不下的段见 Layout 的 Leftovers）。</summary>
    public static List<OverlaySpan> Spans(
        IReadOnlyList<OverlaySegment> segments, IReadOnlyList<string> translations, double imageWidth, double imageHeight,
        ITextMeasure measure, double pixelsPerPoint = 1)
        => Layout(segments, translations, imageWidth, imageHeight, measure, pixelsPerPoint).Spans;

    /// <summary>
    /// 每段用多大字号、画在哪（PLAN-v18 S7 S8，照 mac layout：96e78116 077501b7 30c71710 43931601）：只算几何，不碰像素（基线、代码块先量好
    /// 放进 Segment）。pixelsPerPoint 是图里每点几个像素（150 % 缩放 = 1.5），字号下限按点算（最多缩到基准的 3/4、且不小于 10 pt）。
    /// 先照原文的基线排（缩到下限、往下借空白），不行在原文基线上用满右边的空白，再不行整块居中用上下的空白；到下限也放不下的段不画、
    /// 不去字，下标放进 Leftovers（图上留原文，截图页把译文放进卡片）。一行的段（标题、标签）先试原字号、还是一行。
    /// isBlank(区域, 除去的框, 原文的框)：原图里这块（除去原文那块）是不是空的——译文伸出原文的地方要先问它（Compose 按像素答；
    /// 纯几何的单测不给，当处处都空）。每个排法都查译文实际占的地方（Area）：不碰别的段的原文、不碰已经排好的段的译文。
    /// 英译中最后还试一步在原文框里缩字折行（Compact，mac compactInPlace），字号同样不低于下限。
    /// 都不行的排到队尾，等别的段都排好了再来一轮（Squeezed：行挨着行、最小 10 pt），还不行才进 Leftovers（从小到大排好）。
    /// covered：被打码盖住的地方，译文不排进去（会被盖得看不清）；字被打码压着的段也交给卡片。
    /// </summary>
    public static (List<OverlaySpan> Spans, List<int> Leftovers) Layout(
        IReadOnlyList<OverlaySegment> segments, IReadOnlyList<string> translations, double imageWidth, double imageHeight,
        ITextMeasure measure, double pixelsPerPoint = 1, Func<OverlayRect, OverlayRect, OverlayRect, bool>? isBlank = null,
        IReadOnlyList<OverlayRect>? covered = null)
    {
        var body = BodyLineHeight(segments);
        var bodyInk = BodyInkHeight(segments, body);
        var bodyPitch = BodyPitch(segments, body);
        var bounds = new OverlayRect(0, 0, imageWidth, imageHeight);
        var spans = new List<OverlaySpan>();
        var leftovers = new List<int>();
        // 放不下的排到队尾、再来一轮（squeezes）：等别的段都按平常的排法排好了才缩、才排紧，不抢它们的地方
        var queue = new Queue<(int Index, bool Squeezes)>(Enumerable.Range(0, segments.Count).Select(index => (index, false)));
        while (queue.TryDequeue(out var turn))
        {
            var (index, squeezes) = turn;
            if (index >= translations.Count)
            {
                continue;
            }

            void GiveUp()
            {
                if (squeezes)
                {
                    leftovers.Add(index);
                }
                else
                {
                    queue.Enqueue((index, true));
                }
            }

            var segment = segments[index];
            var (marker, translated) = ListItem(translations[index].Trim(), segment.Text);
            // 代码词换回原文的写法（服务常把句首的 `total_…` 改成 `Total_…`）
            var text = segment.Code is { } segmentCode ? CodeSpans(translated, segmentCode.Phrases).Text : translated;
            if (text.Length == 0 || !HasTranslatableContent(segment.Text))
            {
                continue;
            }

            // 打码压着这段的字（只蹭到行框边上一点的不算）：留原文，译文进卡片
            var (coreX, coreY) = (Math.Min(segment.LineHeight * 0.2, segment.Box.Width / 4), segment.LineHeight * 0.2);
            var core = OverlayRect.FromEdges(segment.Box.MinX + coreX, segment.Box.MinY + coreY, segment.Box.MaxX - coreX, segment.Box.MaxY - coreY);
            if (covered?.Any(cover => Intersects(cover, core)) == true)
            {
                leftovers.Add(index);
                continue;
            }

            var hidden = (covered ?? Array.Empty<OverlayRect>()).Where(cover => !Intersects(cover, segment.Box)).ToList();

            // 闭合容器里的段（按钮、标签、气泡里的正文）只在容器里排（对齐复查 R103）；代码块、列表项照原来的文章排法
            if (segment.Container is not null && segment.Code is null && marker is null)
            {
                var inside = ContainerSpan(
                    segment, text,
                    segments.Where(other => other.Box != segment.Box).Select(other => other.Box).Concat(spans.Select(span => span.Area)).Concat(hidden).ToList(),
                    pixelsPerPoint, squeezes, measure, isBlank);
                if (inside is not null)
                {
                    spans.Add(inside);
                    continue;
                }

                // 按钮、标签放不下照旧交给卡片（不穿出边框）；容器里的正文段（弹窗里的长说明）退回下面的文章排法（mac PR #69）
                if (segment.IsControl)
                {
                    GiveUp();
                    continue;
                }
            }

            var box = segment.Box;
            var others = segments.Where((_, other) => other != index).Select(other => other.Box).Concat(hidden).ToList();
            var gap = Math.Max(2, segment.LineHeight * 0.3);
            var margin = Math.Max(2, segment.LineHeight * 0.2);

            var isBody = Math.Abs(segment.LineHeight - body) <= body * BodyTolerance;
            var lineHeight = isBody ? body : segment.LineHeight;
            // 英文正文译成中文：按量出来的墨迹高度和原文的字形高度还原字号（正文统一按「Agyp」和全图正文的墨迹，别的段按自己的；
            // mac PR #69）；别的语言、代码块照原来的排法
            var calibrated = ReadingFontSize(
                segment.Text, isBody ? "Agyp" : segment.Text, text, lineHeight, isBody ? bodyInk : segment.InkHeight,
                isBody ? bodyPitch : segment.Pitch ?? EstimatedPitch(segment), segment.Code, measure);
            var nominal = calibrated ?? lineHeight * FontPerLineHeight;
            // 行距至少容得下放大后的中文字面：原文行距密的，两行译文不压在一起
            var pitch = Math.Max(
                calibrated * 1.2 ?? 0,
                Math.Min(
                    Math.Max(segment.Pitch ?? EstimatedPitch(segment) ?? (isBody ? bodyPitch : null) ?? lineHeight * 1.3, lineHeight * 0.9),
                    lineHeight * 2.5));

            // 右边整个在本段右边、高度上有重叠的那一栏：放宽译文时要让出它的位置；已经排好的段按它的译文实际占的地方算
            var obstacles = others.Concat(spans.Select(span => span.Area)).ToList();
            double? column = obstacles.Where(other => other.MinX >= box.MaxX - 0.5 && Overlaps(other, box, vertically: true))
                .Select(other => (double?)other.MinX).Min();
            var rightRoom = (column ?? imageWidth) - margin - box.MinX;
            var width = Math.Max(8, Math.Min(box.Width * 1.25, rightRoom));
            var inset = segment.Inset > 0 ? segment.Inset : marker is not null ? measure.Width(marker + " ", nominal) : 0;
            var columnWidth = Math.Max(8, width - inset);
            var left = box.MinX + inset;

            double Pad(double? room) => Math.Max(1, Math.Min(segment.LineHeight * ErasePad, (room ?? double.PositiveInfinity) / 2));
            double? leftGap = others.Where(other => other.MaxX <= box.MinX + 0.5 && Overlaps(other, box, vertically: true))
                .Select(other => (double?)(box.MinX - other.MaxX)).Min();
            double? above = others.Where(other => other.MinY >= box.MaxY - 0.5 && Overlaps(other, box, vertically: false))
                .Select(other => (double?)(other.MinY - box.MaxY)).Min();
            double? under = others.Where(other => other.MaxY <= box.MinY + 0.5 && Overlaps(other, box, vertically: false))
                .Select(other => (double?)(box.MinY - other.MaxY)).Min();
            var eraseMinX = box.MinX - Pad(leftGap);
            var padRight = box.MaxX + Pad(column is { } c ? c - box.MaxX : null);

            // 往下能长到哪：这一整条（比原文宽）下面、横向有重叠的段（和已经排好的段）里最高的那个顶边，再留一点空
            double? below = obstacles.Where(other => other.MaxY < box.MaxY - 0.5 && other.MaxX > eraseMinX && other.MinX < box.MinX + width)
                .Select(other => (double?)other.MaxY).Max();
            var bottom = below is { } belowTop ? Math.Max(0, Math.Min(box.MinY, belowTop + gap)) : 0;

            // 还原了字号的中文：一行的段按字形的竖直中线对齐原文墨迹的中线（和旁边的图标齐平，mac PR #69），多行的按字形顶边对齐原文顶边
            // （沿用英文的基线会让汉字伸出段框、顶到上一段）；别的照原文的基线
            double originalBaseline;
            if (calibrated is not null)
            {
                var glyphs = measure.Ink(text, LongLine, nominal, 0, false).Bounds;
                originalBaseline = segment.LineCount == 1 ? (segment.InkMidY ?? box.MidY) - glyphs.MidY : box.MaxY - glyphs.MaxY;
            }
            else
            {
                originalBaseline = segment.Baseline ?? box.MaxY - segment.LineHeight * BaselineDrop;
            }

            var floorSize = SmallestFontSize(nominal, pixelsPerPoint);

            // 译文实际占的地方：照原文基线排的，顶边就是原文的顶边
            OverlayRect Area(double used, double areaBottom, double? areaTop = null)
            {
                var x0 = marker is null ? left : Math.Min(left, box.MinX);
                return OverlayRect.FromEdges(x0, areaBottom, left + used, areaTop ?? box.MaxY);
            }

            var own = Inflate(box, segment.LineHeight * ErasePad);
            bool Usable(OverlayRect rect)
            {
                var probe = Inflate(rect, -0.5);
                return Inflate(bounds, 0.5) is var outer && rect.MinX >= outer.MinX && rect.MinY >= outer.MinY &&
                       rect.MaxX <= outer.MaxX && rect.MaxY <= outer.MaxY &&
                       !obstacles.Any(other => Intersects(other, probe)) && (isBlank?.Invoke(rect, own, box) ?? true);
            }

            Placement? Aligned(double floor, bool borrows = true)
            {
                if (Fit(text, columnWidth, nominal, floor, pitch, segment.LineCount, originalBaseline, bottom, segment.Code, measure, borrows) is not { } fitted)
                {
                    return null;
                }

                var taken = Area(measure.Extent(text, columnWidth, fitted.FontSize, segment.Code), fitted.TextBottom);
                return Usable(taken)
                    ? new Placement(fitted.FontSize, fitted.Pitch, originalBaseline,
                        new OverlayRect(left, bottom, columnWidth, Math.Max(box.Height, box.MaxY - bottom)), taken, true)
                    : null;
            }

            // 用上这段周围的空白：右边到邻栏（或图片右边），上下到这一整条横向范围里最近的别的段、已经排好的段（没有就到图片边）
            var right = (column ?? imageWidth) - margin;
            var across = obstacles.Where(other => other.MaxX > left && other.MinX < right).ToList();
            var roof = across.Where(other => other.MinY >= box.MaxY - 0.5).Select(other => (double?)other.MinY).Min();
            var soil = across.Where(other => other.MaxY <= box.MinY + 0.5).Select(other => (double?)other.MaxY).Max();
            var ceiling = Math.Max(box.MaxY, roof - gap ?? imageHeight - margin);
            var ground = Math.Min(box.MinY, soil + gap ?? margin);
            var room = right - left;
            var frame = new OverlayRect(left, ground, room, ceiling - ground);

            Placement? Wide(double floor, bool borrows = true)
            {
                if (room <= 0 || Fit(text, room, nominal, floor, pitch, segment.LineCount, originalBaseline, ground, segment.Code, measure, borrows) is not { } fitted)
                {
                    return null;
                }

                var taken = Area(measure.Extent(text, room, fitted.FontSize, segment.Code), fitted.TextBottom);
                return Usable(taken) ? new Placement(fitted.FontSize, fitted.Pitch, originalBaseline, frame, taken, false) : null;
            }

            Placement? Blank()
            {
                if (FitInBlank(text, room, nominal, floorSize, ceiling, ground, box.MidY, segment.Code, measure) is not { } blank)
                {
                    return null;
                }

                var taken = Area(blank.Block.Width, blank.Block.MinY, blank.Block.MaxY);
                return Usable(taken) ? new Placement(blank.FontSize, blank.Pitch, blank.Baseline, frame, taken, false) : null;
            }

            // 一行的段：原字号、还是一行，往右边的空白排得下就这么排，不先在原文那一栏里缩（mac 43931601）
            var sameSize = !squeezes && segment.LineCount == 1 ? Aligned(nominal, borrows: false) ?? Wide(nominal, borrows: false) : null;
            // 英译中最后在原文那块里缩（mac compactInPlace）：① 原文那一栏里缩字折行 → ② 那一栏里用上下的空白 → ③ 原文框里缩：
            // 不问 isBlank（原文本来就长在框里，框边上一条细线、一个色点不该把它判成放不下），只避开和框不相交的段，先不许拆英文词再许。
            // 字号都不低于 floorSize（拍板 A1），再放不下照旧进卡片
            Placement? Compact()
            {
                if (calibrated is null)
                {
                    return null;
                }

                var strict = Math.Max(8, Math.Min(columnWidth, box.Width - inset));
                if (Fit(text, strict, nominal, floorSize, pitch, segment.LineCount, originalBaseline, bottom, segment.Code, measure) is { } squeezed)
                {
                    var squeezedArea = Area(measure.Extent(text, strict, squeezed.FontSize, segment.Code), squeezed.TextBottom);
                    if (Usable(squeezedArea))
                    {
                        return new Placement(squeezed.FontSize, squeezed.Pitch, originalBaseline,
                            new OverlayRect(left, bottom, strict, Math.Max(box.Height, box.MaxY - bottom)), squeezedArea, true);
                    }
                }

                if (FitInBlank(text, strict, nominal, floorSize, ceiling, ground, box.MidY, segment.Code, measure) is { } centered)
                {
                    var centeredArea = Area(centered.Block.Width, centered.Block.MinY, centered.Block.MaxY);
                    if (Usable(centeredArea))
                    {
                        return new Placement(centered.FontSize, centered.Pitch, centered.Baseline,
                            new OverlayRect(left, ground, strict, ceiling - ground), centeredArea, false);
                    }
                }

                var boxWidth = Math.Max(8, box.Width - inset);
                var lowest = Math.Min(box.MinY, bottom);
                var tall = Math.Max(box.Height, box.MaxY - lowest);
                var outside = obstacles.Where(other => !Intersects(other, box)).ToList();
                Placement? InBox(bool allowSplit)
                {
                    var size = nominal;
                    while (true)
                    {
                        var leading = size * BlankLeading;
                        var count = measure.LineCount(text, boxWidth, size, segment.Code);
                        var ascent = Math.Max(measure.Ascent(size), (segment.Code?.Above ?? 0) * size / Math.Max(1, nominal));
                        var block = ascent + Math.Max(0, count - 1) * leading + Descent(size, nominal, segment.Code);
                        if (count > 0 && block <= tall + 1 && (allowSplit || !measure.SplitsWord(text, boxWidth, size, segment.Code)))
                        {
                            var blockTop = Math.Min(box.MaxY, Math.Max(lowest + block, box.MidY + block / 2));
                            var boxed = Area(Math.Min(boxWidth, measure.Extent(text, boxWidth, size, segment.Code)), blockTop - block, blockTop);
                            var inner = Inflate(boxed, -0.5);
                            if (Inflate(bounds, 0.5).Contains(boxed) && !outside.Any(other => Intersects(other, inner)))
                            {
                                return new Placement(size, leading, blockTop - ascent, new OverlayRect(left, lowest, boxWidth, tall), boxed, true);
                            }
                        }

                        if (size <= floorSize)
                        {
                            return null;
                        }

                        size = Math.Max(floorSize, size * 0.9);
                    }
                }

                return InBox(false) ?? InBox(true);
            }

            // 第二轮：行挨着行、最小缩到 10 pt。先用满右边、上下至少用到和邻段正中间，那里有图标、开关就只用原文那块
            Placement? Squeezed()
            {
                var floor = Math.Min(nominal, MinimumPoints * pixelsPerPoint);
                var tallest = (Top: Math.Max(ceiling, (box.MaxY + roof) / 2 ?? ceiling), Bottom: Math.Min(ground, (box.MinY + soil) / 2 ?? ground));
                foreach (var span in new[] { room, Math.Max(8, box.Width - inset) })
                {
                    foreach (var (upper, lower) in new[] { tallest, (Top: box.MaxY, Bottom: box.MinY) })
                    {
                        if (FitInBlank(text, span, nominal, floor, upper, lower, box.MidY, segment.Code, measure, tight: true) is not { } tight)
                        {
                            continue;
                        }

                        var taken = Area(tight.Block.Width, tight.Block.MinY, tight.Block.MaxY);
                        if (Usable(taken))
                        {
                            return new Placement(tight.FontSize, tight.Pitch, tight.Baseline, new OverlayRect(left, lower, span, upper - lower), taken, false);
                        }
                    }
                }

                return null;
            }

            // 还原了字号的中文先按可用高度自然换行（可以比原文多几行），确实放不下才缩字
            var readable = !squeezes && calibrated is not null ? Aligned(nominal) : null;
            var found = squeezes ? Squeezed() : sameSize ?? readable ?? Aligned(floorSize) ?? Wide(floorSize) ?? Blank() ?? Compact();
            if (found is not { } placement)
            {
                GiveUp();
                continue;
            }

            // 去字的范围（原文那块）：段框四边各扩一点；有代码块的段至少盖到量出来的代码块那么高、那么宽
            var top = box.MaxY + Pad(above);
            var floorEdge = box.MinY - Pad(under);
            var minX = eraseMinX;
            var maxX = padRight;
            if (segment.Code is { } code)
            {
                var last = originalBaseline - Math.Max(0, segment.LineCount - 1) * pitch;
                top = Math.Max(top, originalBaseline + code.Above + 1);
                floorEdge = Math.Min(floorEdge, last - code.Below - 1);
                minX = Math.Min(minX, box.MinX - code.Padding - 2);
                maxX = Math.Max(maxX, box.MaxX + code.Padding + 2);
            }

            var erase = OverlayRect.FromEdges(minX, floorEdge, maxX, top);
            // 照原文基线排的：译文伸出原文的那截和原文连成一块一起去字；用周围空白排的：译文那块另外去字（Cover），不并成外接框
            OverlayRect? cover = null;
            var reach = Inflate(placement.Area, margin / 2);
            if (placement.IsAligned)
            {
                erase = erase.Union(reach);
            }
            else
            {
                cover = reach.Intersection(bounds);
            }

            erase = erase.Intersection(bounds);
            if (erase.Width <= 1 || erase.Height <= 1)
            {
                continue;
            }

            spans.Add(new OverlaySpan
            {
                Text = text,
                Marker = marker,
                Source = box,
                Erase = erase,
                Cover = cover,
                Area = placement.Area,
                Frame = placement.Frame,
                Baseline = placement.Baseline,
                Pitch = placement.Pitch,
                FontSize = placement.FontSize,
                Scale = placement.FontSize / Math.Max(1, nominal),
                LineHeight = segment.LineHeight,
                Code = segment.Code,
            });
        }

        leftovers.Sort();
        return (spans, leftovers);
    }

    /// <summary>一个排法：字号、行距、第一行基线、正文排在哪、译文实际占的地方、是不是照原文基线排的。</summary>
    private sealed record Placement(double FontSize, double Pitch, double Baseline, OverlayRect Frame, OverlayRect Area, bool IsAligned);

    /// <summary>字号最多缩到多小（mac 拍板 A1）：基准的 3/4，但不小于 10 pt；基准本来就不到 10 pt 的不缩。</summary>
    private static double SmallestFontSize(double nominal, double pixelsPerPoint)
    {
        var minimum = MinimumPoints * Math.Max(0.01, pixelsPerPoint);
        return nominal <= minimum ? nominal : Math.Max(minimum, nominal * ShrinkFloor);
    }

    /// <summary>
    /// 闭合容器里的排版（对齐复查 R103，mac containerSpan）：按钮、标签居中、不换行；正文从原来的左上角起排；只在容器里面缩字、借空白。
    /// 字号按原文实际字形的高估（不把带下伸部的英文一律当大写字母，标题和按钮才不会被额外放大）。放不下 null（按钮交给卡片，正文退回文章排法）。
    /// </summary>
    private static OverlaySpan? ContainerSpan(
        OverlaySegment segment, string text, IReadOnlyList<OverlayRect> others, double pixelsPerPoint, bool squeezes, ITextMeasure measure,
        Func<OverlayRect, OverlayRect, OverlayRect, bool>? isBlank)
    {
        if (segment.Container is not { } container)
        {
            return null;
        }

        var box = segment.Box;
        var control = segment.IsControl;
        var border = Math.Max(1, pixelsPerPoint);
        var safe = Inflate(container, -border);
        var leftRoom = Math.Max(0, box.MinX - safe.MinX);
        var rightRoom = Math.Max(0, safe.MaxX - box.MaxX);
        var padding = control ? Math.Max(border * 2, Math.Min(leftRoom, rightRoom) * 0.75) : Math.Max(border * 3, leftRoom);
        OverlayRect frame;
        if (control)
        {
            var dy = Math.Max(border, segment.LineHeight * 0.12);
            frame = OverlayRect.FromEdges(safe.MinX + padding, safe.MinY + dy, safe.MaxX - padding, safe.MaxY - dy);
        }
        else
        {
            var right = others.Where(other => other.MinX >= box.MaxX && Overlaps(other, box, vertically: true))
                .Select(other => (double?)other.MinX).Min() ?? safe.MaxX;
            var maxX = Math.Min(safe.MaxX - padding, right - border * 2);
            var below = others.Where(other => other.MaxY <= box.MinY && other.MaxX > box.MinX && other.MinX < maxX)
                .Select(other => (double?)other.MaxY).Max();
            var floorY = Math.Max(safe.MinY, below is { } top ? top + Math.Max(2, segment.LineHeight * 0.15) : safe.MinY);
            frame = OverlayRect.FromEdges(box.MinX, floorY, maxX, box.MaxY);
        }

        if (frame.Width <= 1 || frame.Height <= 1)
        {
            return null;
        }

        // 字号按原图量出的墨迹高度（没量到按 0.92 个行框）÷ 原文的字形高度（不小于大写字高；mac PR #69：按钮也按原文，行框的余量不再撑大字号）
        var reference = Math.Max(measure.CapHeight(100), measure.Ink(segment.Text, LongLine, 100, 0, segment.IsHeading).Bounds.Height);
        if (reference <= 0)
        {
            return null;
        }

        var nominal = (segment.InkHeight ?? segment.LineHeight * 0.92) * 100 / reference;
        // 缩字的下限同正文（第二轮缩到 10 pt、行挨着行），放不下交给译文卡片
        var floor = squeezes ? Math.Min(nominal, MinimumPoints * pixelsPerPoint) : SmallestFontSize(nominal, pixelsPerPoint);
        var own = Inflate(box, border);
        var size = nominal;
        while (true)
        {
            var pitch = squeezes
                ? measure.Ink(text, LongLine, size, 0, false).Bounds.Height + size * TightGap
                : Math.Max(segment.Pitch ?? EstimatedPitch(segment) ?? size * 1.3, size * 1.2);
            var ink = measure.Ink(text, frame.Width, size, pitch, segment.IsHeading);
            if (ink.Lines > 0 && !ink.SplitsWord && (!control || ink.Lines == 1))
            {
                var baseline = control ? frame.MidY - ink.Bounds.MidY : frame.MaxY - ink.Bounds.MaxY;
                var x = control ? frame.MidX - ink.Bounds.MidX : frame.MinX;
                var area = ink.Bounds.Offset(x, baseline);
                var probe = Inflate(area, -0.5);
                // 整个落在原文框里的不问 isBlank（原文本来就在那）
                if (Inflate(frame, 0.1).Contains(area) && !others.Any(other => Intersects(other, probe)) &&
                    (own.Contains(area) || (isBlank?.Invoke(area, own, box) ?? true)))
                {
                    // 画字时按同一个字体、同一个宽度再排一遍；按钮只有一行，左边挪到居中的位置不会改折行
                    return new OverlaySpan
                    {
                        Text = text,
                        Source = box,
                        Erase = own.Intersection(safe),
                        Cover = Inflate(area, border).Intersection(safe),
                        Area = area,
                        Frame = new OverlayRect(x, frame.MinY, frame.Width, frame.Height),
                        Baseline = baseline,
                        Pitch = pitch,
                        FontSize = size,
                        Scale = size / nominal,
                        LineHeight = segment.LineHeight,
                        Clip = safe,
                        Bold = segment.IsHeading,
                    };
                }
            }

            if (size <= floor)
            {
                return null;
            }

            size = Math.Max(floor, size * 0.95);
        }
    }

    /// <summary>
    /// 英文正文译成中日韩文时的字号（mac readingFontSize，PR #69 起）：原图里量出的墨迹高度（没量到按行框的 95%）÷ 参考串在正文字体里的字形高度
    /// （不小于大写字高），就是原文的字号；有墨迹时不低于它的 0.85，没有时不低于 0.88 个行框；行间至少留两成空。**不乘任何系数**：
    /// 系统中文界面的字号就是这么来的——Segoe UI 9 pt（96 DPI 下 12 像素、150 % 时 18 像素）的界面正文翻出来和 Microsoft YaHei UI 9 pt
    /// 一样大（mac 写的是系统字体 13 pt；原来乘的 0.92 会小一号）。代码块沿用量好的底框和基线，别的语言照旧——都返回 null。
    /// </summary>
    private static double? ReadingFontSize(
        string source, string sample, string translation, double lineHeight, double? inkHeight, double? pitch, OverlayCode? code,
        ITextMeasure measure)
    {
        static bool IsCjk(char ch) => ch is >= '\u3400' and <= '\u9FFF' or >= '\u3040' and <= '\u30FF' or >= '\uAC00' and <= '\uD7AF';
        static bool HasCjk(string value) => value.Any(IsCjk);

        if (code is not null || IsCjkSource(source) || !HasCjk(translation) || !source.Any(ch => ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z'))
        {
            return null;
        }

        // 英文里孤零零一个汉字是识字认错的笔画（「Sta 戊」= Start，见 IsCjkSource）：汉字比字母高，留在参考串里会把字号算小四分之一
        if (sample.Count(IsCjk) == 1)
        {
            sample = string.Concat(sample.Where(ch => !IsCjk(ch)));
        }

        var reference = Math.Max(measure.CapHeight(100), measure.Ink(sample, LongLine, 100, 0, false).Bounds.Height);
        var measured = inkHeight ?? lineHeight * 0.95;
        var size = Math.Max(inkHeight is not null ? measured * 0.85 : lineHeight * 0.88, measured * 100 / Math.Max(1, reference));
        return pitch is { } leading ? Math.Min(size, leading / 1.2) : size;
    }

    /// <summary>
    /// 原文是不是中日韩文字（不是就要把识字量到的字面高度还原成字号）。Windows 的识字用中文引擎时，常把一大段英文里的个别笔画
    /// 认成一个汉字（「生」「秆」，2026-11-26 核验 R103 时量到）：mac 的 Vision 没这个毛病。所以至少两个、而且占得上字母的四分之一
    /// 才算中文原文；混着英文单词的中文句子（「Kitty Tools 的剪贴板」）照样算。
    /// </summary>
    public static bool IsCjkSource(string source)
    {
        var cjk = source.Count(ch => ch is >= (char)0x3400 and <= (char)0x9FFF or >= (char)0x3040 and <= (char)0x30FF or >= (char)0xAC00 and <= (char)0xD7AF);
        var latin = source.Count(ch => ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z');
        return cjk >= 2 && cjk * 4 >= latin || cjk > 0 && latin == 0;
    }

    private static OverlayRect Inflate(OverlayRect rect, double by) => OverlayRect.FromEdges(rect.MinX - by, rect.MinY - by, rect.MaxX + by, rect.MaxY + by);

    private static bool Intersects(OverlayRect a, OverlayRect b)
        => a.Width > 0 && a.Height > 0 && b.Width > 0 && b.Height > 0 && a.MinX < b.MaxX && a.MaxX > b.MinX && a.MinY < b.MaxY && a.MaxY > b.MinY;

    private static double? EstimatedPitch(OverlaySegment segment)
        => segment.LineCount > 1 ? (segment.Box.Height - segment.LineHeight) / (segment.LineCount - 1) : null;

    /// <summary>全图正文的行高：各段行高按行数加权的中位数。纯符号的段不算。</summary>
    private static double BodyLineHeight(IReadOnlyList<OverlaySegment> segments)
    {
        var heights = segments.Where(segment => HasTranslatableContent(segment.Text))
            .SelectMany(segment => Enumerable.Repeat(segment.LineHeight, Math.Max(1, segment.LineCount)))
            .OrderBy(value => value)
            .ToList();
        return heights.Count == 0 ? 0 : heights[heights.Count / 2];
    }

    /// <summary>全图正文量出来的墨迹高度：取 75% 分位（带上伸部和下伸部的整行，不被没有下伸部的短词拉低）；一个都没量到 null。</summary>
    private static double? BodyInkHeight(IReadOnlyList<OverlaySegment> segments, double body)
    {
        var inks = segments.Where(segment => segment.InkHeight is not null && HasTranslatableContent(segment.Text) &&
                                             Math.Abs(segment.LineHeight - body) <= body * BodyTolerance)
            .Select(segment => segment.InkHeight!.Value)
            .OrderBy(value => value)
            .ToList();
        return inks.Count == 0 ? null : inks[(inks.Count - 1) * 3 / 4];
    }

    private static double? BodyPitch(IReadOnlyList<OverlaySegment> segments, double body)
    {
        var pitches = segments.Where(segment => segment.LineCount > 1 && HasTranslatableContent(segment.Text) &&
                                                Math.Abs(segment.LineHeight - body) <= body * BodyTolerance)
            .Select(segment => segment.Pitch ?? EstimatedPitch(segment))
            .Where(value => value is not null)
            .Select(value => value!.Value)
            .OrderBy(value => value)
            .ToList();
        return pitches.Count == 0 ? null : pitches[pitches.Count / 2];
    }

    private static bool Overlaps(OverlayRect a, OverlayRect b, bool vertically)
        => vertically ? a.MinY < b.MaxY && a.MaxY > b.MinY : a.MinX < b.MaxX && a.MaxX > b.MinX;

    /// <summary>列表项拆成记号和正文：译文里有就用译文的，服务弄丢了就用原文的。</summary>
    private static (string? Marker, string Text) ListItem(string text, string source)
    {
        if (OcrText.ListMarker(text) is { } marker)
        {
            return (marker.Trim(), text[marker.Length..].Trim());
        }

        return (OcrText.ListMarker(source)?.Trim(), text);
    }

    /// <summary>最后一行字在基线下伸出多少（重画的代码块底框还要再往下一点，跟着字号缩）。</summary>
    private static double Descent(double size, double nominal, OverlayCode? code)
        => Math.Max(size * 0.25, (code?.Below ?? 0) * size / Math.Max(1, nominal));

    /// <summary>
    /// 照原文的基线排（mac fit）：从基准字号起，① 译文行数不多于原文、也没超出可用的高度就用它，不然一档档缩，缩到 floor 为止；
    /// ② 到 floor 还多出行来，就用 floor 借下方的空白（行距不变）。借完还放不下 null；borrows 是 false 时不借、直接 null。
    /// 折行把一个英文词拆成两截（窄栏里一个词都放不下）也算这个字号放不下。
    /// </summary>
    private static (double FontSize, double Pitch, double TextBottom)? Fit(
        string text, double width, double nominal, double floor, double pitch, int lineCount, double baseline, double bottom,
        OverlayCode? code, ITextMeasure measure, bool borrows = true)
    {
        (int Lines, double Bottom, bool Splits) TextBottom(double size)
        {
            var lines = measure.LineCount(text, width, size, code);
            return (lines, baseline - Math.Max(0, lines - 1) * pitch - Descent(size, nominal, code), measure.SplitsWord(text, width, size, code));
        }

        var size = nominal;
        while (true)
        {
            var measured = TextBottom(size);
            if (measured.Lines <= Math.Max(1, lineCount) && measured.Bottom >= bottom && !measured.Splits)
            {
                return (size, pitch, measured.Bottom);
            }

            if (size <= floor)
            {
                break;
            }

            size = Math.Max(floor, size * 0.92);
        }

        if (!borrows)
        {
            return null;
        }

        var borrowed = TextBottom(size);
        return borrowed.Bottom >= bottom && !borrowed.Splits ? (size, pitch, borrowed.Bottom) : null;
    }

    /// <summary>
    /// 用周围的空白排（mac fitInBlank）：宽度给满，从基准字号起一档档缩到 floor，整块译文高度放得进 top…bottom 就用；整块以原文的竖直中线
    /// 为准居中，挤到边上就贴着边，行距是字号的 1.25 倍。tight：上下按字实际画出来的高度算、行挨着行（第二轮用），同样高的地方字能大一两成。返回字号、行距、第一行基线和字实际占的那一块（x 从 0 起）；放不下 null。
    /// </summary>
    private static (double FontSize, double Pitch, double Baseline, OverlayRect Block)? FitInBlank(
        string text, double width, double nominal, double floor, double top, double bottom, double center, OverlayCode? code, ITextMeasure measure,
        bool tight = false)
    {
        if (width <= 0 || top <= bottom)
        {
            return null;
        }

        var size = nominal;
        while (true)
        {
            var lines = measure.LineCount(text, width, size, code);
            OverlayRect? ink = tight ? measure.Ink(text, LongLine, size, 0, false).Bounds : null;
            var ascent = Math.Max(ink?.MaxY ?? measure.Ascent(size), (code?.Above ?? 0) * size / Math.Max(1, nominal));
            var descent = ink is { } glyphs ? Math.Max(-glyphs.MinY, (code?.Below ?? 0) * size / Math.Max(1, nominal)) : Descent(size, nominal, code);
            var pitch = tight ? ascent + descent + size * TightGap : size * BlankLeading;
            var height = ascent + Math.Max(0, lines - 1) * pitch + descent;
            if (lines > 0 && height <= top - bottom && !measure.SplitsWord(text, width, size, code))
            {
                var blockTop = Math.Min(top, Math.Max(bottom + height, center + height / 2));
                var used = Math.Min(width, measure.Extent(text, width, size, code));
                return (size, pitch, blockTop - ascent, new OverlayRect(0, blockTop - height, used, height));
            }

            if (size <= floor)
            {
                return null;
            }

            size = Math.Max(floor, size * 0.92);
        }
    }

    /// <summary>
    /// 译文里的代码串（mac codeSpans）：一个代码块里的词按原文顺序、中间隔着不超过三个空格或标点，前后不连着字母、数字、下划线。
    /// 不分大小写，找到后换回原文的写法（词之间的空格换成不断行空格，长度不变）。重叠的只留先出现、更长的那个。位置是 UTF-16。
    /// </summary>
    public static (string Text, List<(int Start, int Length)> Ranges) CodeSpans(string text, IReadOnlyList<IReadOnlyList<string>> phrases)
    {
        var found = new List<(int Start, int Length, string Replacement)>();
        foreach (var words in phrases)
        {
            if (words.Count == 0)
            {
                continue;
            }

            var pattern = "(?<![A-Za-z0-9_])" +
                          string.Join(@"([\s.,:/\-]{0,3})", words.Select(word => "(" + Regex.Escape(word) + ")")) +
                          "(?![A-Za-z0-9_])";
            foreach (Match match in Regex.Matches(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                var replacement = new StringBuilder();
                for (var index = 0; index < words.Count; index++)
                {
                    replacement.Append(words[index]);
                    if (index < words.Count - 1)
                    {
                        replacement.Append(match.Groups[2 * index + 2].Value.Replace(' ', '\u00A0'));
                    }
                }

                found.Add((match.Index, match.Length, replacement.ToString()));
            }
        }

        var kept = new List<(int Start, int Length, string Replacement)>();
        foreach (var item in found.OrderBy(item => item.Start).ThenByDescending(item => item.Length))
        {
            if (kept.Count == 0 || kept[^1].Start + kept[^1].Length <= item.Start)
            {
                kept.Add(item);
            }
        }

        var result = new StringBuilder(text);
        foreach (var item in kept)
        {
            if (item.Replacement.Length == item.Length)
            {
                result.Remove(item.Start, item.Length).Insert(item.Start, item.Replacement);
            }
        }

        return (result.ToString(), kept.Select(item => (item.Start, item.Length)).ToList());
    }

    /// <summary>字色：原文的字色；取不到、或者和底色太接近时按底色深浅用近黑 / 近白。</summary>
    public static OverlayRgb TextColor(OverlayRgb? ink, OverlayRgb background)
    {
        if (ink is { } color && Math.Abs(color.Luminance - background.Luminance) >= 0.3)
        {
            return color;
        }

        return background.Luminance > 0.55 ? new OverlayRgb(0.08, 0.08, 0.09) : new OverlayRgb(0.97, 0.97, 0.97);
    }

    /// <summary>
    /// 从原图量一段（mac measure）：每行的基线（第一行的、行距）、墨迹高度（一行的段连中线），哪些词在行内代码块里、代码块长什么样。
    /// </summary>
    public static OverlaySegment Measure(OverlaySegment segment, OverlayPixels original)
    {
        if (!HasTranslatableContent(segment.Text))
        {
            return segment;
        }

        var rows = original.TextRows(segment.Box, segment.LineHeight);
        var baselines = rows.Select(row => row.Baseline).ToList();
        double? pitch = null;
        if (baselines.Count > 1)
        {
            var steps = baselines.Zip(baselines.Skip(1), (a, b) => a - b).OrderBy(value => value).ToList();
            pitch = steps[steps.Count / 2];
        }

        var background = original.Ring(segment.Box) ?? OverlayRgb.Light;
        var ink = segment.LineCount == 1 ? original.InkMetrics(segment.Box, background) : null;
        // 多行的段也按像素量（PLAN-v49，mac c8e486a1）：识字给的行框忽高忽低，按「行框 × 0.95」还原的字号一段大一段小。取最高的一行：
        // 没有下伸部的行矮一截，和整段原文的字形高度对得上的是上伸、下伸都有的那行。每行都量到才用（行距紧、上下行的字连在一起时
        // 行数对不上，照旧退回行框）
        double? tallest = segment.LineCount > 1 && rows.Count == segment.LineCount ? rows.Max(row => row.Height) : null;
        return segment with
        {
            Baseline = baselines.Count > 0 ? baselines[0] : null,
            Pitch = pitch,
            InkHeight = ink?.Height ?? tallest,
            InkMidY = ink?.MidY,
            Code = original.Code(segment.Words, segment.Box, baselines, segment.LineHeight, background),
        };
    }

    /// <summary>
    /// 合成的前一半（mac render 里画字之前的那些）：先从原图量出每段的基线、行距、行内代码块和所在的容器（Prepare 分好的段不再量），
    /// 再排版（Layout，按像素回答哪儿是空的）；
    /// 然后把原文的字从 image 上去掉（只换字的像素，有代码块的段连底框一起换；用周围空白排的段译文那块另外去）。图上留原文的段（放不下的、
    /// 纯符号的）一个像素都不动；字色只在原文框里取。返回要画的段和各段的字色、放不下的段的下标；画字交给调用方。
    /// covered（打码盖住的地方，像素、原点左下）也一个像素都不动：撤掉打码还是原来的字。
    /// </summary>
    public static (List<(OverlaySpan Span, OverlayRgb Color)> Spans, List<int> Leftovers) Compose(
        OverlayPixels image, IReadOnlyList<OverlaySegment> segments, IReadOnlyList<string> translations, ITextMeasure measure,
        double pixelsPerPoint = 1, IReadOnlyList<OverlayRect>? covered = null)
    {
        var original = image.Snapshot();
        // Prepare 分好的段已经量过、找过容器；别的（单测、直接按 Segments 分的）这里补上（对齐复查 R103，mac render）
        var measured = segments.Select(segment => segment.IsAnalyzed ? segment : Measure(segment, original)).ToList();
        if (measured.Any(segment => !segment.IsAnalyzed))
        {
            var detector = new ScreenshotRegions(image.Width, image.Height);
            for (var index = 0; index < measured.Count; index++)
            {
                var unanalyzed = measured[index];
                if (!unanalyzed.IsAnalyzed)
                {
                    measured[index] = unanalyzed with
                    {
                        Container = detector.Container(
                            unanalyzed.Box, unanalyzed.LineHeight, original.Background(unanalyzed.Box, unanalyzed.Box), original.Color),
                    };
                }
            }
        }

        MarkHeadings(measured);
        var (spans, leftovers) = Layout(
            measured, translations, image.Width, image.Height, measure, pixelsPerPoint,
            (area, own, box) => original.IsBlank(area, own, original.Background(box, own), Math.Max(4, (int)(8 * pixelsPerPoint))), covered);
        var kept = measured.Select(segment => segment.Box)
            .Where(box => !spans.Any(span => span.Source == box))
            .Select(box => OverlayRect.FromEdges(box.MinX - 1, box.MinY - 1, box.MaxX + 1, box.MaxY + 1))
            .Concat(covered ?? Array.Empty<OverlayRect>())
            .ToList();
        var result = new List<(OverlaySpan, OverlayRgb)>(spans.Count);
        foreach (var span in spans)
        {
            var background = original.Background(span.Source, span.Erase);
            var outside = original.Ring(span.Erase);
            var ink = image.Inpaint(span.Erase, original, span.LineHeight, background, clearFills: span.Code is not null,
                sampling: span.Source, protecting: kept, outside: outside);
            if (span.Cover is { } cover)
            {
                image.Inpaint(cover, original, span.LineHeight, background, clearFills: false, protecting: kept, outside: outside);
            }

            result.Add((span, TextColor(ink, background)));
        }

        return (result, leftovers);
    }

    /// <summary>翻好的每一段在哪（放不下的也在里面，没有译文的不在）：画了的是原文框和译文占的地方合在一起。</summary>
    public static List<OverlayBlock> Blocks(IReadOnlyList<OverlaySegment> segments, IReadOnlyList<string> translations, IReadOnlyList<OverlaySpan> spans)
    {
        var blocks = new List<OverlayBlock>();
        for (var index = 0; index < Math.Min(segments.Count, translations.Count); index++)
        {
            var (segment, translation) = (segments[index], translations[index].Trim());
            if (translation.Length > 0)
            {
                var drawn = spans.FirstOrDefault(span => span.Source == segment.Box);
                blocks.Add(new OverlayBlock(drawn is null ? segment.Box : segment.Box.Union(drawn.Area), segment.Text, translation));
            }
        }

        return blocks;
    }

    /// <summary>
    /// 识字用的那一张（mac masked）：打码盖住的地方涂成周围的底色，引擎根本看不到底下的字。不拿打过码的图去认——弱的模糊、马赛克底下的字还认得出来；
    /// 也不涂黑，黑块会被当成和黑字连在一起的笔画。没有打码时原样交回。
    /// </summary>
    public static OverlayPixels Masked(OverlayPixels image, IReadOnlyList<OverlayRect> covered)
    {
        if (covered.Count == 0)
        {
            return image;
        }

        var masked = image.Snapshot();
        foreach (var rect in covered)
        {
            var whole = OverlayRect.FromEdges(Math.Floor(rect.MinX), Math.Floor(rect.MinY), Math.Ceiling(rect.MaxX), Math.Ceiling(rect.MaxY));
            var color = image.Ring(whole) ?? OverlayRgb.Light;
            for (var y = Math.Max(0, (int)whole.MinY); y < Math.Min(image.Height, (int)whole.MaxY); y++)
            {
                for (var x = Math.Max(0, (int)whole.MinX); x < Math.Min(image.Width, (int)whole.MaxX); x++)
                {
                    masked.Write(color, x, y);
                }
            }
        }

        return masked;
    }

    /// <summary>字色：够浓的字像素里出现最多的颜色（门槛取最浓那个的一半）。</summary>
    internal static OverlayRgb? Dominant(List<(double Distance, OverlayRgb Color)> samples)
    {
        if (samples.Count == 0)
        {
            return null;
        }

        var strongest = samples.Max(sample => sample.Distance);
        var counts = new Dictionary<int, (int Count, double Red, double Green, double Blue)>();
        foreach (var (distance, color) in samples)
        {
            if (distance < Math.Max(InkThreshold, strongest * 0.5))
            {
                continue;
            }

            var key = ((int)(color.Red * 15) << 8) | ((int)(color.Green * 15) << 4) | (int)(color.Blue * 15);
            counts.TryGetValue(key, out var old);
            counts[key] = (old.Count + 1, old.Red + color.Red, old.Green + color.Green, old.Blue + color.Blue);
        }

        if (counts.Count == 0)
        {
            return null;
        }

        var best = counts.Values.MaxBy(value => value.Count);
        return new OverlayRgb(best.Red / best.Count, best.Green / best.Count, best.Blue / best.Count);
    }

    internal static double InkLimit => InkThreshold;

    internal static double FillLimit => FillThreshold;

    internal static double Drop => BaselineDrop;
}
