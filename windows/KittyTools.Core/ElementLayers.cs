// 截图框选时悬停识别窗口里的元素（PLAN-v20 E1，照 mac Screenshot/ElementFinder.swift 的 layers / home / paragraph / step，纯函数配单测）：
// 指针下面一层套一层的元素（按钮在列表里、列表在侧栏里、侧栏在窗口里），从最小的到整扇窗口排好；滚轮往上大一层、往下小一层，
// 最大到整扇窗口。只留：在窗口里面（夹进窗口）、不太小（宽高都至少 MinSide 像素）、和上一层不是几乎一样大（差不到 Merge 像素的当一层）。
// 悬停先停在整颗按钮、整行、整段字上，不停在里面的字和图标上（Home；PLAN-v63，mac f0d56b0a）。
// 坐标是物理像素（UIA 的 BoundingRectangle 就是屏幕物理像素，本 App 是按显示器 DPI 感知的）。
namespace KittyTools.Core;

/// <summary>一层算哪一类，决定悬停先停在哪（mac ElementFinder.Kind）。小的更具体：几层一样大并成一层时留它。</summary>
public enum ElementKind
{
    /// <summary>按钮、链接、输入框、菜单项这些整个的控件。</summary>
    Control,

    /// <summary>列表、表格的一行。</summary>
    Row,

    /// <summary>整段字。</summary>
    Paragraph,

    /// <summary>字、图标、光有框的分组：是别的东西的一部分，往上找它属于谁。</summary>
    Part,

    /// <summary>滚动区、列表、网页、整块编辑区、窗口这些大容器：找到这里为止。</summary>
    Container,
}

/// <summary>
/// 窗口里的一个元素：框（物理像素、屏幕坐标）、UIA 的控件类型编号（0 = 不知道，ParagraphRole = 认出来的整段字）、
/// 系统给的种类名（「按钮」「列表项」，读屏用；没有就 null）。
/// </summary>
public readonly record struct ElementLayer(int Left, int Top, int Right, int Bottom, int Role = 0, string? Name = null)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public (int Left, int Top, int Right, int Bottom) Frame => (Left, Top, Right, Bottom);

    public ElementKind Kind => ElementLayers.KindOf(Role);
}

public static class ElementLayers
{
    /// <summary>
    /// 一层的下限（DIP，PLAN-v26 S6，同 mac 0.10.0 239243d6 A1）：宽或高不到 16、或长边不到 20 的不算——文件名框 122×18、开关 36×16 算一层，
    /// 16×16 的图标不单算。按屏幕缩放换成像素。
    /// </summary>
    public const double MinShortSide = 16;

    public const double MinLongSide = 20;

    /// <summary>四条边都差不到这么多像素的两层当一层（嵌套的容器常常一样大）。</summary>
    public const int Merge = 4;

    // UIA 控件类型编号（UIA_…ControlTypeId，系统定死的数）
    public const int Edit = 50004, Hyperlink = 50005, Image = 50006, ListItem = 50007, Text = 50020, Group = 50026, DataItem = 50029, Window = 50032;

    /// <summary>认出来的整段字：UIA 没有这一种，自己编的号。</summary>
    public const int ParagraphRole = 1;

    public static ElementKind KindOf(int role) => role switch
    {
        // 按钮、复选、组合框、输入框、链接、菜单项、单选、滑杆、步进、选项卡的一页、带箭头的按钮、表头的一格
        50000 or 50002 or 50003 or Edit or Hyperlink or 50011 or 50013 or 50015 or 50016 or 50019 or 50031 or 50035 => ElementKind.Control,
        // 列表项、树的一项、表格的一行（一格也是这个编号，见 Home）
        ListItem or 50024 or DataItem => ElementKind.Row,
        ParagraphRole => ElementKind.Paragraph,
        // 不知道的、图、进度条、字、工具提示、自定义、分组、滑块的钮、分隔线
        0 or Image or 50012 or Text or 50022 or 50025 or Group or 50027 or 50038 => ElementKind.Part,
        _ => ElementKind.Container,
    };

    /// <summary>
    /// 指针 (x, y) 下面的各层：从最小的元素到整扇窗口（window 永远是最后一层）。elements 是这扇窗口里元素的框（不用排序、可以有窗口外的）。
    /// 指针不在窗口里时只有窗口那一层。
    /// </summary>
    public static List<(int Left, int Top, int Right, int Bottom)> At(
        int x, int y, (int Left, int Top, int Right, int Bottom) window, IEnumerable<(int Left, int Top, int Right, int Bottom)> elements,
        double scale = 1)
        => Layers(x, y, window, elements.Select(rect => new ElementLayer(rect.Left, rect.Top, rect.Right, rect.Bottom)).ToList(), scale)
            .Select(layer => layer.Frame).ToList();

    /// <summary>
    /// 同 At，带种类和名字。elements 要照 UIA 读回来的先后（外层在前、里面的紧跟着）：停在一截字上时靠它认「一整段」。
    /// 几层一样大并成一层时框留外面的，种类和名字留更具体的（按钮外面套一层分组，它还是按钮）。
    /// </summary>
    public static List<ElementLayer> Layers(
        int x, int y, (int Left, int Top, int Right, int Bottom) window, IReadOnlyList<ElementLayer> elements, double scale = 1)
    {
        var whole = new ElementLayer(window.Left, window.Top, window.Right, window.Bottom, Window);
        if (!Holds(whole, x, y))
        {
            return new List<ElementLayer> { whole };
        }

        var shortest = MinShortSide * scale;
        var longest = MinLongSide * scale;
        var under = new List<ElementLayer>();
        for (var index = 0; index < elements.Count; index++)
        {
            var element = elements[index];
            if (!Holds(element, x, y))
            {
                continue;
            }

            if (element.Role == Group && Parts(elements, index) is { } parts && Paragraph(parts, scale) is { } text)
            {
                element = element with { Left = text.Left, Top = text.Top, Right = text.Right, Bottom = text.Bottom, Role = ParagraphRole };
            }

            var clipped = element with
            {
                Left = Math.Max(element.Left, window.Left), Top = Math.Max(element.Top, window.Top),
                Right = Math.Min(element.Right, window.Right), Bottom = Math.Min(element.Bottom, window.Bottom),
            };
            if (Math.Min(clipped.Width, clipped.Height) >= shortest && Math.Max(clipped.Width, clipped.Height) >= longest && Holds(clipped, x, y))
            {
                under.Add(clipped);
            }
        }

        var merged = new List<ElementLayer>();
        foreach (var layer in under.OrderBy(rect => (long)rect.Width * rect.Height).Append(whole))
        {
            if (merged.Count > 0 && Same(merged[^1], layer))
            {
                // 一样大的两层框留大的那个（窗口那层最后进来，总留下）
                var last = merged[^1];
                merged[^1] = last.Kind < ElementKind.Part && last.Kind < layer.Kind && layer != whole
                    ? layer with { Role = last.Role, Name = last.Name } : layer;
                continue;
            }

            merged.Add(layer);
        }

        return merged;
    }

    /// <summary>
    /// 悬停先停在哪一层（mac home）：从最小的往外找它属于哪个控件、哪一行，找到就停那层；没有就停里面最近的整段字；都没有停最小那层。
    /// 到大容器为止，占了窗口一半以上的不算（拿表格排版的网页，一「行」就是大半页）。
    /// 表格里一格和一行是同一种编号，套着的停外面那一行；资源管理器的详细信息把每一格都报成输入框，套在一行里的输入框也停那一行。
    /// </summary>
    public static int Home(IReadOnlyList<ElementLayer> layers)
    {
        if (layers.Count == 0)
        {
            return 0;
        }

        var window = layers[^1];
        bool Fits(ElementLayer layer) => (long)layer.Width * layer.Height * 2 < (long)window.Width * window.Height;
        int? block = null;
        for (var index = 0; index < layers.Count - 1 && Fits(layers[index]); index++)
        {
            switch (layers[index].Kind)
            {
                case ElementKind.Control or ElementKind.Row:
                    var home = index;
                    while (home + 1 < layers.Count - 1 && Fits(layers[home + 1]) &&
                           (layers[home].Role, layers[home + 1].Role) is (DataItem, DataItem) or (Edit, ListItem or DataItem))
                    {
                        home++;
                    }

                    return home;
                case ElementKind.Paragraph:
                    block ??= index;
                    break;
                case ElementKind.Container:
                    return block ?? 0;
            }
        }

        return block ?? 0;
    }

    /// <summary>
    /// 几截字、链接连起来是不是一整段（mac paragraph）：是的话给它们合起来的框。至少两截、至少一截是直接的字；一截接一截——
    /// 上下空不到一行的四分之三（空得多的是分开的两段），左右空不到两行高（一头一尾的「名称 …… 数值」不是一段）。
    /// </summary>
    public static (int Left, int Top, int Right, int Bottom)? Paragraph(IReadOnlyList<ElementLayer> parts, double scale = 1)
    {
        var frames = parts.Where(part => part.Width > 0 && part.Height > 0).ToList();
        if (frames.Count < 2 || !parts.Any(part => part.Role == Text))
        {
            return null;
        }

        // 一行多高：最矮的那一截（折了行的一截报的是几行合起来的框，都折了行时按 24 DIP）
        var line = frames.Min(frame => Math.Min(frame.Height, 24 * scale));
        return WidestGap(frames.Select(frame => (frame.Top, frame.Bottom))) <= line * 0.75 &&
               WidestGap(frames.Select(frame => (frame.Left, frame.Right))) <= line * 2
            ? (frames.Min(frame => frame.Left), frames.Min(frame => frame.Top), frames.Max(frame => frame.Right), frames.Max(frame => frame.Bottom))
            : null;
    }

    /// <summary>
    /// 一个分组里的东西，全是一段字里会有的（字、链接、图）才给；有别的、不到两个、超过 48 个时 null。
    /// ponytail: 读回来的是摊平的一串，按「紧跟在后面、框在它里面」认谁是它的；分组里又套分组的不当一段。要准就把每个元素的父级也读回来。
    /// </summary>
    private static List<ElementLayer>? Parts(IReadOnlyList<ElementLayer> elements, int group)
    {
        var box = elements[group];
        var parts = new List<ElementLayer>();
        for (var index = group + 1; index < elements.Count; index++)
        {
            var part = elements[index];
            if (part.Left < box.Left - Merge || part.Top < box.Top - Merge || part.Right > box.Right + Merge || part.Bottom > box.Bottom + Merge)
            {
                break;
            }

            if (part.Role is not (Text or Hyperlink or Image) || parts.Count == 48)
            {
                return null;
            }

            parts.Add(part);
        }

        return parts.Count >= 2 ? parts : null;
    }

    /// <summary>一条线上的几段，中间空着的最宽多少。</summary>
    private static int WidestGap(IEnumerable<(int Low, int High)> spans)
    {
        int? reach = null;
        var gap = 0;
        foreach (var (low, high) in spans.OrderBy(span => span.Low))
        {
            gap = Math.Max(gap, low - (reach ?? low));
            reach = Math.Max(reach ?? high, high);
        }

        return gap;
    }

    private static bool Holds(ElementLayer layer, int x, int y)
        => x >= layer.Left && x < layer.Right && y >= layer.Top && y < layer.Bottom;

    /// <summary>触控板攒够这么多才算一步（mac 24 点，换成滚轮的单位：一格 120 = 100 点）。</summary>
    private const int TouchpadStep = 29;

    /// <summary>
    /// 滚轮 / 触控板的一下算几步（mac ElementFinder.step）：滚轮一格（120 的倍数）一步；触控板一小点一小点来，攒够 TouchpadStep 才一步。
    /// 返回这次几步（1 往上、-1 往下、0 不动）和剩下攒着的量。
    /// </summary>
    public static (int Step, int Pending) Wheel(int delta, int pending)
    {
        if (delta % 120 == 0)
        {
            return (Math.Sign(delta), 0);
        }

        var total = pending + delta;
        return Math.Abs(total) < TouchpadStep ? (0, total) : (Math.Sign(total), 0);
    }

    /// <summary>换层（滚轮往上 delta = +1 大一层、往下 -1 小一层）：夹在 0 到最外层之间。</summary>
    public static int Step(int current, int delta, int count) => Math.Clamp(current + delta, 0, Math.Max(count - 1, 0));

    private static bool Same(ElementLayer a, ElementLayer b)
        => Math.Abs(a.Left - b.Left) < Merge && Math.Abs(a.Top - b.Top) < Merge &&
           Math.Abs(a.Right - b.Right) < Merge && Math.Abs(a.Bottom - b.Bottom) < Merge;
}
