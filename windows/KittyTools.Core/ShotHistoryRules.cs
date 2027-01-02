// 截图历史的纯规则（PLAN-v8 H1–H4，照 mac ShotHistory.swift）：种类、该清掉哪些（30 天 / 2 GB，最新那条不按总量删）、
// 标注的 JSON（Windows 自己的格式：tool 名和字段名进了磁盘，以后别改）、缩略图尺寸、按天分组的标题。配单测 ShotHistoryTests。
// 历史窗口的多选（Ctrl / Shift 点、Shift + 方向键）、方向键挑图、多选时的那一行小结（照 mac 1ec2ca9a / 933c1dd9），配单测 ShotHistorySelectionTests。
// 临时文件夹里一天以前的那些（StaleTemp，PLAN-v15）；没有记录的图（Orphans，PLAN-v65）。
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace KittyTools.Core;

public enum ShotKind
{
    Shot,
    Scroll,
    Video,
    Audio,
    Gif,
}

/// <summary>
/// 一条标注存盘的样子。Tool 是 AnnotationKind 的名字（小写）；坐标是原图里的像素。Argb / Width 是第一版就有的两个字段，
/// 照旧写（颜色、线宽 DIP）；Palette、Weight、Option、Number、Bend 是 PLAN-v9 第 5a 批加的，旧数据里没有（-1 / 0），
/// 读的时候按 Argb、Width 换算。TextSize、Diameter、Custom 是 PLAN-v18 S15 S19 S18 加的可选字段（键 textSize / diameter / custom），
/// 旧数据里没有就是 null，照原来三档、预设色。Thickness、Opacity、Dash 是 PLAN-v63 加的（自调的粗细、不透明度、虚线 / 点线；键 thickness /
/// opacity / dash，「width」早被第一版的线宽占了）。
/// </summary>
public sealed record ShotAnnotationData(
    string Tool, RectD Rect, IReadOnlyList<PointD> Points, string Text, uint Argb, double Width,
    int Palette = -1, int Weight = -1, int Option = 0, int Number = 0, VectorD Bend = default,
    double? TextSize = null, double? Diameter = null, int? Custom = null,
    double? Thickness = null, double? Opacity = null, int Dash = 0);

/// <summary>算该清掉哪些时只看这三样。CreatedAt 是 Unix 毫秒。</summary>
public readonly record struct ShotStaleItem(string Id, long CreatedAt, long Bytes);

public static class ShotHistoryRules
{
    public const int DefaultDays = 30;

    public const long DefaultBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// 目录里没有记录的那几张图的文件名（启动时清，mac removeOrphans）：名字得是「编号.png」「编号-t.png」「编号-c.png」、编号不在库里、
    /// keptUtc 之后、startedUtc（这次启动）之前写的。别的名字（用户自己放进来的）、刚写的不动。known 要不分大小写地比。
    /// 回写到一半退出留下的临时名「….png.new」不管有没有记录都清：换名字之前原来那张还在。
    /// </summary>
    public static List<string> Orphans(
        IEnumerable<(string Name, DateTime CreatedUtc)> files, IReadOnlySet<string> known, DateTime keptUtc, DateTime startedUtc)
        => files.Where(file => file.CreatedUtc > keptUtc && file.CreatedUtc < startedUtc && IsOrphan(file.Name, known))
            .Select(file => file.Name).ToList();

    private static bool IsOrphan(string name, IReadOnlySet<string> known)
    {
        var unfinished = name.EndsWith(".new", StringComparison.OrdinalIgnoreCase);
        return IdOf(unfinished ? name[..^4] : name) is { } id && (unfinished || !known.Contains(id));
    }

    private static string? IdOf(string name)
    {
        if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var stem = name[..^4];
        if (stem.EndsWith("-t", StringComparison.OrdinalIgnoreCase) || stem.EndsWith("-c", StringComparison.OrdinalIgnoreCase))
        {
            stem = stem[..^2];
        }

        return Guid.TryParseExact(stem, "D", out _) ? stem : null;
    }

    /// <summary>缩略图最长边（历史窗口的网格用；本来就小的不放大）。</summary>
    public const int ThumbnailSide = 480;

    public static string StorageName(ShotKind kind) => kind switch
    {
        ShotKind.Scroll => "scroll",
        ShotKind.Video => "video",
        ShotKind.Audio => "audio",
        ShotKind.Gif => "gif",
        _ => "shot",
    };

    public static ShotKind? Parse(string? name) => name switch
    {
        "shot" => ShotKind.Shot,
        "scroll" => ShotKind.Scroll,
        "video" => ShotKind.Video,
        "audio" => ShotKind.Audio,
        "gif" => ShotKind.Gif,
        _ => null,
    };

    /// <summary>
    /// 历史窗口网格底下那一行的左边（PLAN-v29 S3，mac a42b9b3e ShotHistoryView.countLine）：整个历史共几条 · 保留几天（0 = 一直留着）。
    /// </summary>
    public static string CountLine(int count, int days)
        => days > 0 ? T("共 {0} 条 · 保留 {1} 天", count, days) : T("共 {0} 条 · 一直留着", count);

    public static string Title(ShotKind kind) => kind switch
    {
        ShotKind.Scroll => T("长截图"),
        ShotKind.Video => L10n.Id("record.noun.screen", "录屏"),
        ShotKind.Audio => L10n.Id("record.noun.audio", "录音"),
        ShotKind.Gif => "GIF",
        _ => T("截图"),
    };

    /// <summary>种类的中文原名（搜索时拼进去：英文界面里打中文也找得到，同 mac titleResource.chinese）。不显示。</summary>
    public static string ChineseTitle(ShotKind kind) => kind switch
    {
        ShotKind.Scroll => "长截图",
        ShotKind.Video => "录屏",
        ShotKind.Audio => "录音",
        ShotKind.Gif => "GIF",
        _ => "截图",
    };

    /// <summary>录制的那几种只记文件和封面，没有原图、不能标注。</summary>
    public static bool IsRecording(ShotKind kind) => kind is ShotKind.Video or ShotKind.Audio or ShotKind.Gif;

    /// <summary>
    /// 该删哪些：过期的（days > 0 时），以及从新到旧累计超过 limitBytes 之后的那些（limitBytes > 0 时）。
    /// 最新那条不按总量删——上限设得比一张图还小的话，刚截完就没了。
    /// </summary>
    public static List<string> Stale(IEnumerable<ShotStaleItem> items, long nowMs, int days, long limitBytes)
    {
        var doomed = new List<string>();
        var cutoff = days > 0 ? nowMs - days * 86_400_000L : long.MinValue;
        long total = 0;
        var index = 0;
        foreach (var item in items.OrderByDescending(item => item.CreatedAt))
        {
            if (item.CreatedAt < cutoff)
            {
                doomed.Add(item.Id);
            }
            else
            {
                total += item.Bytes;
                if (limitBytes > 0 && total > limitBytes && index > 0)
                {
                    doomed.Add(item.Id);
                }
            }

            index++;
        }

        return doomed;
    }

    /// <summary>
    /// 临时文件夹（%TEMP%\kitty-shots：拖出去的、拷成文件的那些）里哪些算一天以前的，每日维护时删（PLAN-v15，同 mac
    /// ShotShelf.stale）：改于比现在早 24 小时以上的；时间比现在还晚的（钟往回调过）不算，留给启动时清。
    /// </summary>
    public static List<string> StaleTemp(IEnumerable<(string Path, DateTime ModifiedUtc)> entries, DateTime nowUtc) =>
        entries.Where(entry => nowUtc - entry.ModifiedUtc > TimeSpan.FromHours(24)).Select(entry => entry.Path).ToList();

    /// <summary>缩略图尺寸：最长边 side，等比，至少 1；本来就小的原样。</summary>
    public static (int Width, int Height) ThumbnailSize(int width, int height, int side = ThumbnailSide)
    {
        var longest = Math.Max(width, height);
        if (longest <= side || longest <= 0)
        {
            return (Math.Max(1, width), Math.Max(1, height));
        }

        var ratio = (double)side / longest;
        return (Math.Max(1, (int)Math.Round(width * ratio)), Math.Max(1, (int)Math.Round(height * ratio)));
    }

    /// <summary>
    /// 标注 → JSON：<c>[{"tool":"rectangle","rect":[x,y,w,h],"points":[[x,y]],"text":"","color":"#AARRGGBB","width":3}]</c>。
    /// 没有标注返回 null（库里存 NULL）。
    /// </summary>
    public static string? EncodeAnnotations(IReadOnlyList<ShotAnnotationData> annotations)
    {
        if (annotations.Count == 0)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            foreach (var annotation in annotations)
            {
                writer.WriteStartObject();
                writer.WriteString("tool", annotation.Tool);
                writer.WriteStartArray("rect");
                writer.WriteNumberValue(annotation.Rect.X);
                writer.WriteNumberValue(annotation.Rect.Y);
                writer.WriteNumberValue(annotation.Rect.Width);
                writer.WriteNumberValue(annotation.Rect.Height);
                writer.WriteEndArray();
                writer.WriteStartArray("points");
                foreach (var point in annotation.Points)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(point.X);
                    writer.WriteNumberValue(point.Y);
                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
                writer.WriteString("text", annotation.Text);
                writer.WriteString("color", "#" + annotation.Argb.ToString("X8", CultureInfo.InvariantCulture));
                writer.WriteNumber("width", annotation.Width);
                if (annotation.Palette >= 0)
                {
                    writer.WriteNumber("palette", annotation.Palette);
                }

                if (annotation.Weight >= 0)
                {
                    writer.WriteNumber("weight", annotation.Weight);
                }

                if (annotation.Option != 0)
                {
                    writer.WriteNumber("option", annotation.Option);
                }

                if (annotation.Number != 0)
                {
                    writer.WriteNumber("number", annotation.Number);
                }

                if (annotation.Bend != VectorD.Zero)
                {
                    writer.WriteStartArray("bend");
                    writer.WriteNumberValue(annotation.Bend.X);
                    writer.WriteNumberValue(annotation.Bend.Y);
                    writer.WriteEndArray();
                }

                if (annotation.TextSize is { } textSize)
                {
                    writer.WriteNumber("textSize", textSize);
                }

                if (annotation.Diameter is { } diameter)
                {
                    writer.WriteNumber("diameter", diameter);
                }

                if (annotation.Custom is { } custom)
                {
                    writer.WriteNumber("custom", custom);
                }

                if (annotation.Thickness is { } thickness)
                {
                    writer.WriteNumber("thickness", thickness);
                }

                if (annotation.Opacity is { } opacity)
                {
                    writer.WriteNumber("opacity", opacity);
                }

                if (annotation.Dash != 0)
                {
                    writer.WriteNumber("dash", annotation.Dash);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>JSON → 标注；读不懂的整段返回空，单条缺字段的跳过（坏一条不连累别的）。</summary>
    public static List<ShotAnnotationData> DecodeAnnotations(string? json)
    {
        var result = new List<ShotAnnotationData>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var item in document.RootElement.EnumerateArray())
            {
                // 一条一条读：哪条读不出来只丢那一条（mac ShotHistory.decode 同日改的），以后加的字段写法变了也不连累别的
                try
                {
                    if (DecodeAnnotation(item) is { } annotation)
                    {
                        result.Add(annotation);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or FormatException)
                {
                    // 字段类型不对
                }
            }
        }
        catch (JsonException)
        {
            // 整段都不是 JSON
        }

        return result;
    }

    private static ShotAnnotationData? DecodeAnnotation(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object ||
            !item.TryGetProperty("tool", out var tool) || tool.GetString() is not { Length: > 0 } toolName ||
            !item.TryGetProperty("rect", out var rect) || rect.ValueKind != JsonValueKind.Array ||
            rect.GetArrayLength() != 4)
        {
            return null;
        }

        var points = new List<PointD>();
        if (item.TryGetProperty("points", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var point in list.EnumerateArray())
            {
                if (point.ValueKind == JsonValueKind.Array && point.GetArrayLength() == 2)
                {
                    points.Add(new PointD(point[0].GetDouble(), point[1].GetDouble()));
                }
            }
        }

        var text = item.TryGetProperty("text", out var textValue) ? textValue.GetString() ?? string.Empty : string.Empty;
        var argb = 0xFFFF2D55u;
        if (item.TryGetProperty("color", out var color) && color.GetString() is { Length: 9 } hex && hex[0] == '#' &&
            uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed))
        {
            argb = parsed;
        }

        var width = item.TryGetProperty("width", out var widthValue) && widthValue.TryGetDouble(out var w) ? w : 3;
        var bend = VectorD.Zero;
        if (item.TryGetProperty("bend", out var bendValue) && bendValue.ValueKind == JsonValueKind.Array &&
            bendValue.GetArrayLength() == 2)
        {
            bend = new VectorD(bendValue[0].GetDouble(), bendValue[1].GetDouble());
        }

        return new ShotAnnotationData(
            toolName,
            new RectD(rect[0].GetDouble(), rect[1].GetDouble(), rect[2].GetDouble(), rect[3].GetDouble()),
            points,
            text,
            argb,
            width,
            Integer(item, "palette", -1),
            Integer(item, "weight", -1),
            Integer(item, "option", 0),
            Integer(item, "number", 0),
            bend,
            item.TryGetProperty("textSize", out var sizeValue) && sizeValue.TryGetDouble(out var size) && size is >= 6 and <= 200 ? size : null,
            item.TryGetProperty("diameter", out var diameterValue) && diameterValue.TryGetDouble(out var diameter)
                ? Math.Clamp(diameter, AnnotationStyle.MinDiameter, AnnotationStyle.MaxDiameter) : null,
            item.TryGetProperty("custom", out var customValue) && customValue.TryGetInt32(out var custom) && custom is >= 0 and <= 0xFFFFFF
                ? custom : null,
            item.TryGetProperty("thickness", out var thickValue) && thickValue.TryGetDouble(out var thick) ? Math.Clamp(thick, 1, 60) : null,
            item.TryGetProperty("opacity", out var opacityValue) && opacityValue.TryGetDouble(out var opacity) ? Math.Clamp(opacity, 0.1, 1) : null,
            Integer(item, "dash", 0));
    }

    private static int Integer(JsonElement item, string name, int fallback)
        => item.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : fallback;

    /// <summary>
    /// 标注 → 存盘的样子（坐标挪到原图里：减掉选区左上角 dx、dy）。字段怎么放：矩形类 rect；箭头 / 直线 / 荧光笔
    /// points = [起点, 终点] + bend；画笔 points；文字 rect = 左上角 + 文字框大小；序号 rect 的 x、y = 圆心 + number；
    /// 局部放大 rect = 镜片、points = [放大哪里]（旧版本不认识 magnifier，只丢这一条）。
    /// </summary>
    public static ShotAnnotationData ToData(Annotation annotation, double dx, double dy)
    {
        PointD Moved(PointD point) => new(point.X - dx, point.Y - dy);
        var rect = annotation.Rect.Offset(-dx, -dy);
        var points = (IReadOnlyList<PointD>)Array.Empty<PointD>();
        switch (annotation.Kind)
        {
            case AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter:
                points = new[] { Moved(annotation.From), Moved(annotation.To) };
                rect = default;
                break;
            case AnnotationKind.Pen:
                points = annotation.Points.Select(Moved).ToArray();
                rect = default;
                break;
            case AnnotationKind.Counter:
                var center = Moved(annotation.From);
                rect = new RectD(center.X, center.Y, 0, 0);
                break;
            case AnnotationKind.Magnifier:
                points = new[] { Moved(annotation.From) };
                break;
        }

        return new ShotAnnotationData(
            AnnotationKinds.StorageName(annotation.Kind), rect, points, annotation.Text,
            AnnotationPalette.ArgbOf(annotation.Style.Color), annotation.Style.LineWidth,
            annotation.Style.Color, annotation.Style.Weight, annotation.Style.Option, annotation.Number,
            annotation.Bend, annotation.Style.TextSize, annotation.Style.Diameter, annotation.Style.Custom,
            annotation.Style.Width, annotation.Style.Opacity, (int)annotation.Style.Dash);
    }

    /// <summary>
    /// 存盘的 → 标注（坐标加回 dx、dy）；认不得的工具名、缺点的线返回 null（以后加的工具在旧版本里跳过）。
    /// 第一版的数据没有 palette / weight：颜色取最近的那个、线宽换成最近的档；箭头的点是 points 的头尾。
    /// 文字的大小（rect 的宽高）旧数据里是 0，由 App 量一遍补上。
    /// </summary>
    public static Annotation? FromData(ShotAnnotationData data, double dx, double dy)
    {
        if (AnnotationKinds.Parse(data.Tool) is not { } kind)
        {
            return null;
        }

        PointD Moved(PointD point) => new(point.X + dx, point.Y + dy);
        var style = new AnnotationStyle(
            data.Palette is >= 0 and < 8 ? data.Palette : AnnotationPalette.Nearest(data.Argb),
            data.Weight is >= 0 and <= 2 ? data.Weight : AnnotationStyle.WeightFromWidth(data.Width),
            Math.Max(0, data.Option))
        {
            TextSize = data.TextSize,
            Diameter = data.Diameter,
            Custom = data.Custom,
            Width = data.Thickness is { } thickness && AnnotationKinds.WidthRange(kind) is { } range
                ? Math.Clamp(thickness, range.Low, range.High) : null,
            Opacity = data.Opacity,
            Dash = data.Dash is 1 or 2 ? (AnnotationDash)data.Dash : AnnotationDash.Solid,
        };
        var annotation = new Annotation { Kind = kind, Style = style, Text = data.Text };
        switch (kind)
        {
            case AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter:
                if (data.Points.Count < 2)
                {
                    return null;
                }

                return annotation with
                {
                    From = Moved(data.Points[0]),
                    To = Moved(data.Points[^1]),
                    Bend = kind == AnnotationKind.Highlighter ? VectorD.Zero : data.Bend,
                };
            case AnnotationKind.Pen:
                return data.Points.Count == 0 ? null : annotation with { Points = data.Points.Select(Moved).ToArray() };
            case AnnotationKind.Magnifier:
                return data.Points.Count == 0 || data.Rect.Width < 1 || data.Rect.Height < 1
                    ? null
                    : annotation with { Rect = data.Rect.Offset(dx, dy), From = Moved(data.Points[0]) };
            case AnnotationKind.Counter:
                return annotation with
                {
                    From = new PointD(data.Rect.X + dx, data.Rect.Y + dy), Number = Math.Max(1, data.Number),
                };
            default:
                return annotation with { Rect = data.Rect.Offset(dx, dy) };
        }
    }

    /// <summary>
    /// 点了一张以后选中哪些（照 mac 1ec2ca9a，同资源管理器）：单点 = 只选它；Ctrl 点 = 加选或去掉；Shift 点 = 从锚点连到它
    /// （Ctrl 点出来的零散的不丢）；Ctrl + Shift 一起按着算 Ctrl 点（mac 先看 ⌘）。锚点：单点、Ctrl 点换成它，Shift 点不动。ids 是现在列出来的顺序。
    /// </summary>
    public static (HashSet<string> Picked, string? Anchor) Click(
        IReadOnlyList<string> ids, IReadOnlyCollection<string> picked, string? anchor, string id, bool control, bool shift)
    {
        if (control)
        {
            var result = new HashSet<string>(picked);
            if (!result.Remove(id))
            {
                result.Add(id);
            }

            return (result, id);
        }

        var from = anchor is null ? -1 : IndexOf(ids, anchor);
        var to = IndexOf(ids, id);
        if (shift && from >= 0 && to >= 0)
        {
            var result = new HashSet<string>(picked);
            result.UnionWith(Span(ids, from, to));
            return (result, anchor);
        }

        return (new HashSet<string> { id }, id);
    }

    /// <summary>第 from 张到第 to 张（含两头，哪头在前都行）。</summary>
    public static HashSet<string> Span(IReadOnlyList<string> ids, int from, int to)
    {
        var result = new HashSet<string>();
        for (var index = Math.Max(0, Math.Min(from, to)); index <= Math.Min(ids.Count - 1, Math.Max(from, to)); index++)
        {
            result.Add(ids[index]);
        }

        return result;
    }

    /// <summary>网格一行放几张（至少 1）：宽 width 里能排下几张 cell 宽的卡（cell 含卡和卡之间的空）。</summary>
    public static int Columns(double width, double cell) => Math.Max(1, (int)(width / Math.Max(1, cell)));

    /// <summary>
    /// 方向键在卡片之间挑（照 mac 933c1dd9 的 gridStepping）：按天分组、每组自己折行（groups 是各组几张），←→ 挪一张、
    /// ↑↓ 挪到上 / 下一行的同一列（那一行短就落在它最后一张），都夹在两头、不绕回。还没选中时落在第一张；一张都没有时 null。
    /// dx / dy 是 −1、0、1。
    /// </summary>
    public static int? Moved(int? current, int dx, int dy, IReadOnlyList<int> groups, int columns)
    {
        var count = groups.Sum();
        if (count == 0)
        {
            return null;
        }

        if (current is not { } index || index < 0 || index >= count)
        {
            return 0;
        }

        if (dx != 0)
        {
            return Math.Clamp(index + dx, 0, count - 1);
        }

        // 每一行的第一张和张数。
        var rows = new List<(int Start, int Length)>();
        var start = 0;
        foreach (var size in groups)
        {
            for (var offset = 0; offset < size; offset += columns)
            {
                rows.Add((start + offset, Math.Min(columns, size - offset)));
            }

            start += size;
        }

        var row = rows.FindIndex(item => index >= item.Start && index < item.Start + item.Length);
        var target = row + Math.Sign(dy);
        if (row < 0 || target < 0 || target >= rows.Count)
        {
            return index;
        }

        var column = index - rows[row].Start;
        return rows[target].Start + Math.Min(column, rows[target].Length - 1);
    }

    /// <summary>选着好几条时右边那一行：「截图 × 2 · 录屏 × 1 · 12.3 MB」（各几个、一共多大；一条的大小都问不到就不写，mac summary）。</summary>
    public static string Summary(IReadOnlyList<(ShotKind Kind, long Bytes)> items)
    {
        var parts = new List<string>();
        foreach (var kind in Enum.GetValues<ShotKind>())
        {
            var count = items.Count(item => item.Kind == kind);
            if (count > 0)
            {
                parts.Add($"{Title(kind)} × {count}");
            }
        }

        var bytes = items.Sum(item => Math.Max(0, item.Bytes));
        if (bytes > 0)
        {
            parts.Add(Sizes.Text(bytes));
        }

        return string.Join(" · ", parts);
    }

    private static int IndexOf(IReadOnlyList<string> ids, string id)
    {
        for (var index = 0; index < ids.Count; index++)
        {
            if (ids[index] == id)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>历史窗口按天分组的标题：「今天」「昨天」「10/24」，不是今年的带年份（mac 的 Md / yMd 模板）。都是本地日期。</summary>
    public static string DayTitle(DateTime day, DateTime today)
    {
        var date = day.Date;
        if (date == today.Date)
        {
            return T("今天");
        }

        if (date == today.Date.AddDays(-1))
        {
            return T("昨天");
        }

        return date.Year == today.Year
            ? T("{0:M/d}", date)
            : T("{0:yyyy/M/d}", date);
    }

    // ---- 图里的字（PLAN-v42 R216，mac 75fdf28e N2）

    /// <summary>
    /// 存进库的字最多这么多（同 mac OCR.maxCharacters）。ponytail: 长截图后面的字搜不到；要搜全就给历史另设一个大的上限，
    /// 或者按屏分段识、分段存。
    /// </summary>
    public const int MaxTextCharacters = 4096;

    /// <summary>识不识图里的字：截图、长截图识；录屏、录音、GIF 不识（封面里的字搜到了也对不上那段录像）。</summary>
    public static bool ReadsText(ShotKind kind) => kind is ShotKind.Shot or ShotKind.Scroll;

    /// <summary>
    /// 识出来的字收拾一下再存：去掉 NUL（库里按 C 字符串存）、首尾空白，截到 MaxTextCharacters 个字——按字素数（同 mac String.prefix，
    /// PLAN-v42 复查 A23：按 UTF-16 码元切会把 emoji 这类代理对切成半个）。
    /// </summary>
    public static string StoredText(string? text)
    {
        var clean = (text ?? string.Empty).Replace("\0", string.Empty).Trim();
        if (clean.Length <= MaxTextCharacters)
        {
            return clean;
        }

        var starts = ElementStarts(clean);
        return starts.Count <= MaxTextCharacters ? clean : clean[..starts[MaxTextCharacters]];
    }

    /// <summary>每个字素（用户眼里的一个字：emoji、带变音符号的字母都算一个）在字符串里的起点。</summary>
    private static List<int> ElementStarts(string text)
    {
        var starts = new List<int>(text.Length);
        for (var index = 0; index < text.Length; index += Math.Max(1, StringInfo.GetNextTextElementLength(text, index)))
        {
            starts.Add(index);
        }

        return starts;
    }

    /// <summary>
    /// 搜索（照 mac ShotHistoryModel.filtered）：按空白切词，**每个词都要命中**、各词可以落在不同的地方。fields 是来源、种类、日期、
    /// 文件名这些拼起来的（不分大小写比）；foldedText 是图里的字折叠后的字节（Search.FoldBytes，没识过 / 没字是 null），比较口径同剪贴板搜索
    /// （不分大小写、全半角、变音符号），所以识出来的字跨了行的两个词也找得到。没有词就全算命中。
    /// </summary>
    public static bool Matches(string fields, byte[]? foldedText, string query)
    {
        foreach (var token in Search.Tokens(query))
        {
            if (fields.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (foldedText is null || !Search.Contains(foldedText, Search.FoldBytes(token)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 卡片底下那一行（照 mac ShotHistoryModel.textExcerpt）：搜的词命中了图里的字时，从第一个命中的词前面 lead 个字开始的一段
    /// （换行并成空格，前面截掉的补「…」，后面交给单行截断，最多带到命中后 60 个字）；拉丁文字的起点挪到词首（不从「…mmary Invoice」
    /// 这样的半个词开始：往回退到词首，词太长退不到就往后挪到下一个词）。没在搜、图里没有哪个词是 null（只命中来源、文件名的不露）。
    /// 「几个字」按字素数（同 mac 的 Character，PLAN-v42 复查 A23）：起止不会落在 emoji 的半中间。
    /// </summary>
    public static string? TextExcerpt(string? text, string query, int lead = 6)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var flat = string.Join(' ', text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries));
        var hits = Search.HitRanges(flat, query);
        if (hits.Count == 0)
        {
            return null;
        }

        // 下面都按第几个字素算（At：第 e 个字素在字符串里的起点，过了末尾是字符串长度）
        var starts = ElementStarts(flat);
        int At(int element) => element < starts.Count ? starts[element] : flat.Length;
        int ElementOf(int offset)
        {
            var found = starts.BinarySearch(offset);
            return found >= 0 ? found : Math.Max(0, ~found - 1);
        }

        var (hitOffset, length) = hits[0];
        var hit = ElementOf(hitOffset);
        var hitEnd = ElementOf(Math.Max(hitOffset, hitOffset + length - 1)) + 1;
        var start = Math.Max(0, hit - lead);

        // 拉丁字母、数字（中日文一个字就是一个词，不挪）
        bool Latin(int element)
        {
            var character = flat[At(element)];
            return At(element + 1) - At(element) == 1 && char.IsLetterOrDigit(character) && character < 0x0250;
        }

        if (start > 0 && Latin(start) && Latin(start - 1))
        {
            var back = start;
            var steps = 0;
            while (back > 0 && Latin(back - 1) && steps < 12)
            {
                back--;
                steps++;
            }

            if (back == 0 || !Latin(back - 1))
            {
                start = back;
            }
            else
            {
                while (start < hit && Latin(start))
                {
                    start++;
                }

                while (start < hit && flat[At(start)] == ' ')
                {
                    start++;
                }
            }
        }

        var end = Math.Min(starts.Count, hitEnd + 60);
        return (start > 0 ? "…" : string.Empty) + flat[At(start)..At(end)];
    }
}
