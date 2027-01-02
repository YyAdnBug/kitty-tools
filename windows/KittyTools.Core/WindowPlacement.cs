// 窗口布局（插件，PLAN-v55；照 mac WindowLayout/WindowPlacement.swift，2acf3a92 / 97bc73f8）的纯计算：按动作和窗口所在屏的工作区算窗口该摆在哪；
// 换屏时按比例换算；几块屏排先后、窗口算在哪块屏上；设不进去的大小怎么对齐；「还原窗口」的记账。配单测 WindowPlacementTests（期望值照 mac）。
// 坐标照 mac 用 **y 往上** 的（原点在主屏左下），公式和单测期望值原样照搬；Windows 的屏幕坐标是 y 往下的，进来、出去各过一次 Flipped
// （同一个式子来回都对，primaryHeight = 主屏的高）。单位是物理像素；两块屏缩放不同时，换屏之前先 Rescaled（mac 按点算，点在哪块屏上都一样大）。
// 算法改写自 Rectangle（github.com/rxhanson/Rectangle，MIT，许可全文随包 Resources/open-source-licenses.txt）的 WindowCalculation：
// 半屏和四分之一（比例固定一半）、三分之一和三分之二（竖着的屏换成上中下）、居中（比屏大的那一边铺满）、几乎最大化（固定 90%）、
// 换屏（贴着屏幕边的照旧贴着，没贴的按中心点的比例，四边都贴 = 到那边也铺满）、屏幕排先后（按上下分排、每排从左到右）、
// 设不进去的大小（照贴着的边对齐）。没搬：它的偏好、重复按切换尺寸 / 换屏、间隙。
namespace KittyTools.Core;

public static class WindowPlacement
{
    /// <summary>离屏幕边多近还算贴着（96 DPI 的像素，调用方乘那块屏的缩放）：程序会按自己的格子取整，很少正好贴边。</summary>
    public const double EdgeTolerance = 4;

    /// <summary>大小差多少算没设上（像素）。</summary>
    public const double SizeTolerance = 1;

    private static double MaxX(RectD rect) => rect.X + rect.Width;

    private static double MaxY(RectD rect) => rect.Y + rect.Height;

    /// <summary>四舍五入，.5 远离零（同 Swift 的 rounded()）。</summary>
    private static double Rounded(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>往下取整前加一点（Rectangle 的 floorDimension）：别让浮点误差把正好一半的宽少算一点。</summary>
    private static double Floored(double value) => Math.Floor(value + 0.0001);

    /// <summary>
    /// 目标框：action 是窗口布局的一个动作，visible 是窗口所在屏的工作区，window 是窗口现在的框。换屏、还原和别的动作不在这里算（null）。
    /// </summary>
    public static RectD? Frame(string action, RectD visible, RectD window)
    {
        // 竖着的屏上三分之一是上中下
        var landscape = visible.Width > visible.Height;
        return action switch
        {
            WindowLayoutActions.LeftHalf => Columns(visible, 1.0 / 2, right: false),
            WindowLayoutActions.RightHalf => Columns(visible, 1.0 / 2, right: true),
            WindowLayoutActions.TopHalf => Rows(visible, 1.0 / 2, top: true),
            WindowLayoutActions.BottomHalf => Rows(visible, 1.0 / 2, top: false),
            WindowLayoutActions.TopLeft => Corner(visible, right: false, top: true),
            WindowLayoutActions.TopRight => Corner(visible, right: true, top: true),
            WindowLayoutActions.BottomLeft => Corner(visible, right: false, top: false),
            WindowLayoutActions.BottomRight => Corner(visible, right: true, top: false),
            WindowLayoutActions.FirstThird => landscape ? Columns(visible, 1.0 / 3, right: false) : Rows(visible, 1.0 / 3, top: true),
            WindowLayoutActions.CenterThird => CenterThird(visible, landscape),
            WindowLayoutActions.LastThird => landscape ? Columns(visible, 1.0 / 3, right: true) : Rows(visible, 1.0 / 3, top: false),
            WindowLayoutActions.FirstTwoThirds => landscape ? Columns(visible, 2.0 / 3, right: false) : Rows(visible, 2.0 / 3, top: true),
            WindowLayoutActions.LastTwoThirds => landscape ? Columns(visible, 2.0 / 3, right: true) : Rows(visible, 2.0 / 3, top: false),
            WindowLayoutActions.Maximize => visible,
            WindowLayoutActions.AlmostMaximize => AlmostMaximized(visible),
            WindowLayoutActions.Center => Centered(window, visible),
            _ => null,
        };
    }

    /// <summary>竖着切：左边或右边占 fraction，高度铺满。</summary>
    private static RectD Columns(RectD visible, double fraction, bool right)
    {
        var width = Floored(visible.Width * fraction);
        return visible with { X = right ? MaxX(visible) - width : visible.X, Width = width };
    }

    /// <summary>横着切：上边或下边占 fraction，宽度铺满（y 往上：上边贴着最大的 y）。</summary>
    private static RectD Rows(RectD visible, double fraction, bool top)
    {
        var height = Floored(visible.Height * fraction);
        return visible with { Y = top ? MaxY(visible) - height : visible.Y, Height = height };
    }

    /// <summary>四分之一：左右取一半、上下取一半。</summary>
    private static RectD Corner(RectD visible, bool right, bool top)
    {
        var column = Columns(visible, 1.0 / 2, right);
        var row = Rows(visible, 1.0 / 2, top);
        return new RectD(column.X, row.Y, column.Width, row.Height);
    }

    /// <summary>中间三分之一：两边各让出一个取整的三分之一，余下的都给中间（宽不是 3 的倍数时中间那份多一两个像素）。</summary>
    private static RectD CenterThird(RectD visible, bool landscape)
    {
        if (landscape)
        {
            var column = Floored(visible.Width / 3);
            return visible with { X = visible.X + column, Width = visible.Width - (column * 2) };
        }

        var row = Floored(visible.Height / 3);
        return visible with { Y = visible.Y + row, Height = visible.Height - (row * 2) };
    }

    /// <summary>几乎最大化：宽高各 90%，居中。</summary>
    private static RectD AlmostMaximized(RectD visible)
    {
        var width = Rounded(visible.Width * 0.9);
        var height = Rounded(visible.Height * 0.9);
        return new RectD(Rounded((visible.Width - width) / 2) + visible.X, Rounded((visible.Height - height) / 2) + visible.Y, width, height);
    }

    /// <summary>居中、大小不变；哪一边比屏大就那一边铺满，两边都比屏大 = 最大化。</summary>
    public static RectD Centered(RectD window, RectD visible)
    {
        if (window.Width > visible.Width && window.Height > visible.Height)
        {
            return visible;
        }

        var (y, height) = window.Height > visible.Height
            ? (visible.Y, visible.Height)
            : (Rounded((visible.Height - window.Height) / 2) + visible.Y, window.Height);
        var (x, width) = window.Width > visible.Width
            ? (visible.X, visible.Width)
            : (Rounded((visible.Width - window.Width) / 2) + visible.X, window.Width);
        return new RectD(x, y, width, height);
    }

    // ---- 换屏

    /// <summary>
    /// 把一个框按 ratio 换成另一块屏的像素（绕 origin 那块屏的左下角）：mac 按点算，窗口换到缩放不同的屏上还是那么多点；Windows 按像素算，
    /// 先把窗口和原屏一起乘上「目标屏的缩放 / 原屏的缩放」再换算，换过去看着还是原来那么大、离边几点还是几点。
    /// </summary>
    public static RectD Rescaled(RectD rect, RectD origin, double ratio)
        => new(origin.X + ((rect.X - origin.X) * ratio), origin.Y + ((rect.Y - origin.Y) * ratio), rect.Width * ratio, rect.Height * ratio);

    /// <summary>
    /// 窗口从 source（那块屏的工作区）换到 destination：每一个方向上，贴着屏幕边的到那边照旧贴着（两边都贴 = 跟着拉满，原来离边几点的照留），
    /// 没贴的按中心点在屏上的比例放、太长的截到屏那么长；四边都贴（铺满了的）到那边也铺满。横屏换竖屏（或反过来）时，贴着三条边的那扇：
    /// 铺满的那个方向改成原来的长度居中（别把半屏的窗口拉成一条）。
    /// </summary>
    public static RectD Transferred(RectD window, RectD source, RectD destination, double tolerance = EdgeTolerance)
    {
        if (source.Width <= 0 || source.Height <= 0 || destination.Width <= 0 || destination.Height <= 0)
        {
            return window;
        }

        var horizontal = Transfer(new Span(window.X, window.Width), new Span(source.X, source.Width), new Span(destination.X, destination.Width), tolerance);
        var vertical = Transfer(new Span(window.Y, window.Height), new Span(source.Y, source.Height), new Span(destination.Y, destination.Height), tolerance);
        if (horizontal.Contact == Contact.Both && vertical.Contact == Contact.Both)
        {
            return destination;
        }

        var turned = (source.Width > source.Height && destination.Height > destination.Width) ||
                     (source.Height > source.Width && destination.Width > destination.Height);
        if (turned)
        {
            if (horizontal.Contact == Contact.Both && vertical.Contact is Contact.Start or Contact.End)
            {
                horizontal.Span = CenteredSpan(window.Width, horizontal.Span, new Span(destination.X, destination.Width));
            }
            else if (vertical.Contact == Contact.Both && horizontal.Contact is Contact.Start or Contact.End)
            {
                vertical.Span = CenteredSpan(window.Height, vertical.Span, new Span(destination.Y, destination.Height));
            }
        }

        return new RectD(horizontal.Span.Origin, vertical.Span.Origin, horizontal.Span.Length, vertical.Span.Length);
    }

    /// <summary>一个方向上的一段：起点和长度。</summary>
    private readonly record struct Span(double Origin, double Length);

    /// <summary>这个方向上窗口贴着屏幕的哪一头。</summary>
    private enum Contact
    {
        Neither,
        Start,
        End,
        Both,
    }

    private static (Span Span, Contact Contact) Transfer(Span window, Span source, Span destination, double tolerance)
    {
        // 伸出屏幕外的那一头 inset 是负的，也算贴着（换过去顺手拉回屏里）
        var startInset = window.Origin - source.Origin;
        var endInset = source.Origin + source.Length - (window.Origin + window.Length);
        var atStart = startInset <= tolerance;
        var atEnd = endInset <= tolerance;
        if (atStart && atEnd)
        {
            var start = Limit(startInset, 0, destination.Length / 2);
            var end = Limit(endInset, 0, destination.Length / 2);
            return (new Span(destination.Origin + start, destination.Length - start - end), Contact.Both);
        }

        var length = Math.Min(window.Length, destination.Length);
        var slack = destination.Length - length;
        if (atStart)
        {
            return (new Span(destination.Origin + Limit(startInset, 0, slack), length), Contact.Start);
        }

        if (atEnd)
        {
            return (new Span(destination.Origin + destination.Length - length - Limit(endInset, 0, slack), length), Contact.End);
        }

        var center = (window.Origin + (window.Length / 2) - source.Origin) / source.Length;
        var origin = destination.Origin + (center * destination.Length) - (length / 2);
        return (new Span(Limit(origin, destination.Origin, destination.Origin + slack), length), Contact.Neither);
    }

    /// <summary>原来的长度比拉满的短就照原来的长度居中，否则照拉满的。</summary>
    private static Span CenteredSpan(double length, Span spanned, Span destination)
        => length < spanned.Length ? new Span(destination.Origin + ((destination.Length - length) / 2), length) : spanned;

    private static double Limit(double value, double lower, double upper) => Math.Min(Math.Max(value, lower), upper);

    // ---- 几块屏

    /// <summary>
    /// 窗口算在哪块屏上（frames 是各屏的整块）：整个装得下的那块；跨着几块的看标题栏在哪块（上下摆的两块屏，标题栏在上面那块、身子大半在下面
    /// 那块时，人觉得它在上面；mac 04818b54），标题栏哪块都不在才看盖住窗口面积最多的那块；一块都不沾是 null。
    /// </summary>
    public static int? ScreenOf(RectD window, IReadOnlyList<RectD> frames)
    {
        for (var index = 0; index < frames.Count; index++)
        {
            var frame = frames[index];
            if (window.X >= frame.X && window.Y >= frame.Y && MaxX(window) <= MaxX(frame) && MaxY(window) <= MaxY(frame))
            {
                return index;
            }
        }

        return LargestShare(TitleStrip(window), frames) ?? LargestShare(window, frames);
    }

    /// <summary>盖住 rect 面积最多的那块屏；一块都不沾是 null。</summary>
    private static int? LargestShare(RectD rect, IReadOnlyList<RectD> frames)
    {
        int? best = null;
        double most = 0;
        for (var index = 0; index < frames.Count; index++)
        {
            var (width, height) = Overlap(rect, frames[index]);
            if (width > 0 && height > 0 && width * height > most)
            {
                most = width * height;
                best = index;
            }
        }

        return best;
    }

    /// <summary>两个框叠着的那一块多宽多高（不叠的那个方向是 0 或负的）。</summary>
    private static (double Width, double Height) Overlap(RectD a, RectD b)
        => (Math.Min(MaxX(a), MaxX(b)) - Math.Max(a.X, b.X), Math.Min(MaxY(a), MaxY(b)) - Math.Max(a.Y, b.Y));

    /// <summary>窗口最上面那一条，当标题栏用（同 mac 28；没有标题栏、标题栏更高的、缩放更大的屏也按这么高看，都还在标题栏里）。</summary>
    private static RectD TitleStrip(RectD window)
    {
        var height = Math.Min(28, window.Height);
        return window with { Y = MaxY(window) - height, Height = height };
    }

    /// <summary>标题栏至少露出这么宽才算够得着（同 mac 40）。</summary>
    private const double ReachableWidth = 40;

    /// <summary>
    /// 「还原」该摆到哪：before 是摆之前的框。它的标题栏在现在的哪块屏上够得着，就原样回去；够不着（那块屏拔掉了、屏的摆法换了）就大小照旧、
    /// 在 visible（窗口现在所在屏的工作区）里居中——照旧坐标写的话，窗口只剩一条边露在屏上，甚至整个看不见。
    /// </summary>
    public static RectD Restored(RectD before, IReadOnlyList<RectD> frames, RectD visible)
    {
        var strip = TitleStrip(before);
        var reachable = frames.Any(frame =>
        {
            var (width, height) = Overlap(strip, frame);
            return height > 0 && width >= Math.Min(ReachableWidth, strip.Width);
        });
        return reachable ? before : Centered(before, visible);
    }

    /// <summary>
    /// 「上一块 / 下一块屏」的先后：按上下分成几排（竖直方向上有重叠的算一排），上面那排在前，每排从左到右（Rectangle 的 yThenMinX：错落摆的
    /// 几块屏也排得出确定的先后）。交回下标。
    /// </summary>
    public static List<int> Ordered(IReadOnlyList<RectD> frames)
    {
        var byTop = Enumerable.Range(0, frames.Count)
            .OrderByDescending(index => MaxY(frames[index])).ThenBy(index => frames[index].X).ThenByDescending(index => frames[index].Y);
        var bands = new List<List<int>>();
        var bandBottom = double.MaxValue;
        foreach (var index in byTop)
        {
            if (bands.Count > 0 && MaxY(frames[index]) > bandBottom)
            {
                bands[^1].Add(index);
                bandBottom = Math.Min(bandBottom, frames[index].Y);
            }
            else
            {
                bands.Add(new List<int> { index });
                bandBottom = frames[index].Y;
            }
        }

        return bands.SelectMany(band => band.OrderBy(index => frames[index].X).ThenByDescending(index => frames[index].Y)).ToList();
    }

    /// <summary>排在 index 后面（next）或前面的那块屏，头尾相接；只有一块屏是 null。</summary>
    public static int? Neighbor(int index, IReadOnlyList<RectD> frames, bool next)
    {
        var order = Ordered(frames);
        var at = order.IndexOf(index);
        return order.Count > 1 && at >= 0 ? order[(at + (next ? 1 : order.Count - 1)) % order.Count] : null;
    }

    // ---- 坐标和对齐

    /// <summary>屏幕坐标（原点在主屏左上、y 往下）和这里的（原点在主屏左下、y 往上）互换，同一个式子来回都对。</summary>
    public static RectD Flipped(RectD rect, double primaryHeight) => rect with { Y = primaryHeight - MaxY(rect) };

    public static bool SizeMatches(RectD actual, RectD wanted)
        => Math.Abs(actual.Width - wanted.Width) <= SizeTolerance && Math.Abs(actual.Height - wanted.Height) <= SizeTolerance;

    /// <summary>
    /// 窗口没按要的大小摆上（有最小尺寸、固定大小）：哪个方向差了，目标贴着屏幕哪一头就照那一头对齐，两头都贴或都不贴的在目标里居中
    /// （左半屏放不下就靠左、右半屏靠右、居中的照样居中）；再整个挪回工作区——放不下时让左边和上边留在屏上（标题栏够得着）。
    /// </summary>
    public static RectD Settled(RectD actual, RectD target, RectD visible)
    {
        static bool Near(double a, double b) => Math.Abs(a - b) <= SizeTolerance;
        var (x, y) = (actual.X, actual.Y);
        if (!Near(actual.Width, target.Width))
        {
            var left = Near(target.X, visible.X);
            var right = Near(MaxX(target), MaxX(visible));
            x = left && !right ? target.X
                : right && !left ? MaxX(target) - actual.Width
                : Rounded((target.Width - actual.Width) / 2) + target.X;
        }

        if (!Near(actual.Height, target.Height))
        {
            var top = Near(MaxY(target), MaxY(visible));
            var bottom = Near(target.Y, visible.Y);
            y = top && !bottom ? MaxY(target) - actual.Height
                : bottom && !top ? target.Y
                : Rounded((target.Height - actual.Height) / 2) + target.Y;
        }

        x = Math.Max(Math.Min(x, MaxX(visible) - actual.Width), visible.X);
        y = Math.Min(Math.Max(y, visible.Y), MaxY(visible) - actual.Height);
        return actual with { X = x, Y = y };
    }

    /// <summary>
    /// 全屏的窗口（游戏、F11 的浏览器、放映）：盖满整块屏、没有标题栏、不是最大化的（任务栏自动隐藏时最大化的也盖满整块屏）。挪不动也不该挪。
    /// frame、screen 用哪种坐标都行，两个一样就好。
    /// </summary>
    public static bool IsFullScreen(RectD frame, RectD screen, bool maximized, bool hasCaption)
        => !maximized && !hasCaption && frame.X <= screen.X && frame.Y <= screen.Y && MaxX(frame) >= MaxX(screen) && MaxY(frame) >= MaxY(screen);
}

/// <summary>
/// 一扇窗口摆成什么样：看得见的框；最大化着的，框就是那块屏的工作区，Restored 是它取消最大化后的框（原样给系统的那个，带四周看不见的边），
/// 还原时先放回去再重新最大化，不然以后取消最大化会变成摆过的那个大小。不是最大化的 Restored 是 null。
/// </summary>
public readonly record struct WindowFrame(RectD Rect, RectD? Restored = null)
{
    public bool Maximized => Restored is not null;
}

/// <summary>
/// 「还原窗口」的记账（纯的，单测；Window 正式用窗口句柄、单测用数字；照 mac WindowRestores）：每扇窗口记摆之前的样子和上次摆完读回来的样子。
/// 左半屏再右半屏、中间没动过：还原回到两次之前；手动挪过（现在的 ≠ 上次摆完的）就从现在重记；还原成了就忘掉（没成的留着，能再按一次）；程序退了的扔掉；
/// 最多 Limit 扇，多了扔最早摆的。
/// </summary>
public sealed class WindowRestores<TWindow>
    where TWindow : IEquatable<TWindow>
{
    public const int Limit = 64;

    /// <summary>Owner：哪个进程的窗口（程序退了就扔）；Asked：上次要的框（Placed 是真给的）。</summary>
    public sealed record Entry(TWindow Window, uint Owner, WindowFrame Before, WindowFrame Placed, RectD Asked);

    private readonly List<Entry> _entries = new();

    /// <summary>按摆的先后，最近的在后面。</summary>
    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>这次摆之前：「还原」该回到哪（上次摆完没动过就接着用最早那一次之前的）。</summary>
    public WindowFrame Before(TWindow window, WindowFrame current)
        => _entries.FindLast(entry => entry.Window.Equals(window)) is { } last && last.Placed == current ? last.Before : current;

    /// <summary>摆完：记下（挪到最后），超过上限扔最早的。</summary>
    public void Record(TWindow window, uint owner, WindowFrame before, WindowFrame placed, RectD asked)
    {
        _entries.RemoveAll(entry => entry.Window.Equals(window));
        _entries.Add(new Entry(window, owner, before, placed, asked));
        if (_entries.Count > Limit)
        {
            _entries.RemoveRange(0, _entries.Count - Limit);
        }
    }

    /// <summary>
    /// 这次用不用写大小（同一块屏里）：已经是这么大就不写；上次要的也是这么大、程序只差一点没给足的（按自己的格子取整）也不写，少闪一下。
    /// 差的不止一点（最小尺寸、程序当时太忙）照写，再按一次能补上；不能光看「差不多大」：中间三分之一比两边宽一点，不写就留一条缝。
    /// </summary>
    public bool NeedsResize(TWindow window, WindowFrame current, RectD wanted)
        => (current.Rect.Width != wanted.Width || current.Rect.Height != wanted.Height) &&
           !_entries.Any(entry => entry.Window.Equals(window) && entry.Placed == current &&
                                  entry.Asked.Width == wanted.Width && entry.Asked.Height == wanted.Height && WindowPlacement.SizeMatches(current.Rect, wanted));

    /// <summary>「还原」要的摆之前的样子；没摆过是 null。只看不忘：写成了再 Forget。</summary>
    public WindowFrame? Saved(TWindow window) => _entries.FindLast(entry => entry.Window.Equals(window))?.Before;

    /// <summary>还原成了，忘掉这扇。</summary>
    public void Forget(TWindow window) => _entries.RemoveAll(entry => entry.Window.Equals(window));

    /// <summary>扔掉已经退出的程序的、已经关掉的窗口的（句柄会被系统再用给别的窗口）。</summary>
    public void Forget(Func<Entry, bool> gone) => _entries.RemoveAll(entry => gone(entry));

    public void ForgetAll() => _entries.Clear();
}
