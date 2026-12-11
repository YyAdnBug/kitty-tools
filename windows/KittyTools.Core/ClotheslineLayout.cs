// 晾衣绳的几何、时机和右键菜单（PLAN-v35 D4，照 mac Screenshot/ClotheslineLayout.swift 和 Clothesline.swift 的 ClotheslineModel.menu；
// 纯函数，配单测 ClotheslineTests）：截完的图在鼠标所在那块屏的顶上排成一排。
// 排法同 mac：第 1 张最左、第 2 张最右、第 3 张挨着第 1 张……从两边往中间挂，正中间留一段谁都不占（mac 给刘海岛，
// Windows 给顶部的提示胶囊——「提示显示在：屏幕顶部」时它就在那儿）；最多 8 张，屏幕窄时按宽度减。
// 每张挂哪一边第一次定下、取下一张别的不换边（PLAN-v42 R217，mac 重做第 1 批评审 sides）；固定的排最前、挂最左（第 3 批 keep）。
// 错落（PLAN-v42 R217，mac c4fc7d0a）：按编号散开——夹子夹在上沿离正中 ±22% 宽的地方，卡片挂得高低不一（0–12 DIP）；同一张每次一样。
// 和 mac 不一样（MAC-DIFF）：没有绳子、卡片不歪（每张卡是一扇不透明的小窗，转不了；透明的大窗在用户的机器上是白的），
// 卡片沿一条看不见的线排、上下错落；什么时候出来按 Windows 的「屏幕最上沿」那两个像素（没有菜单栏），离开满 0.4 秒收起，同 mac。
// 单位：排法是 DIP（调用方按那块屏的缩放换成像素），鼠标和屏幕是物理像素。
namespace KittyTools.Core;

/// <summary>晾衣绳卡片上的一个动作（右键菜单、按键都走它；mac ShelfCard.Command 里绳子用得上的那几样，加 Windows 的「全部存储」）。</summary>
public enum ShelfCommand
{
    Edit,
    Copy,
    Save,
    Share,
    Pin,
    Reveal,
    History,
    Gif,
    Compress,
    Open,
    /// <summary>挂着的截图一起存到截图文件夹（Windows 先做了的：拍板 D4「一起存」，mac 没有）。</summary>
    SaveAll,
    /// <summary>固定 / 取消固定（PLAN-v42 R217，mac 第 3 批）：固定的排最前、挤不掉。</summary>
    Keep,
    Unkeep,
    Unpeg,
    Forget,
}

/// <summary>
/// 排好的样子：每张卡的框（DIP，原点 = 这一排的左上，也就是屏幕左边、工作区顶上往下 TopMargin；Y 是这张卡错落下去多少）、
/// 它是 sizes 里的第几张、挂在哪一边（0 左、1 右：调用方记下来，下次排时照它）。
/// </summary>
public sealed record ClotheslinePlan(IReadOnlyList<RectD> Cards, IReadOnlyList<int> Indices, IReadOnlyList<int> Sides);

public static class ClotheslineLayout
{
    /// <summary>卡片的高（宽按原图的比例算、夹在 MinCardWidth…MaxCardWidth 里）：同 mac，一排挂得下 8 张。</summary>
    public const double CardHeight = 92;

    public const double MinCardWidth = 64;

    public const double MaxCardWidth = 180;

    /// <summary>卡片之间、离屏幕两边。</summary>
    public const double Spacing = 10;

    public const double SideInset = 44;

    /// <summary>中间留出来的那一段（mac minimumGap；Windows 没有刘海，按它给顶部的提示胶囊让位）。</summary>
    public const double Gap = 220;

    /// <summary>卡片离工作区顶边多远（mac 的卡片挂在菜单栏下面的绳子上，Windows 贴着工作区顶上）。</summary>
    public const double TopMargin = 8;

    public const int MaxCards = 8;

    /// <summary>悬停时右上角的 ✕（同角落缩略图的圆钮）和它离卡片边的距离（mac closeSide / closeInset）。</summary>
    public const double CloseSide = 22;

    public const double CloseInset = 6;

    /// <summary>鼠标停在屏幕最上沿多少个物理像素里算「要看它」。</summary>
    public const int StripPixels = 2;

    /// <summary>停多久才出来、离开多久收起、挂上之后至少亮多久（同 mac showDelay / Linger.delay / pegHold）。</summary>
    public const int ShowDelayMs = 300;

    public const int LingerMs = 400;

    public const int PegHoldMs = 2500;

    /// <summary>夹子夹在上沿的哪儿（相对卡片宽度、从正中算）：按编号在 ±ClipRange 里散开（mac clipRange）。</summary>
    public const double ClipRange = 0.22;

    /// <summary>卡片挂得高低不一（mac hangSpread −3…9，一共 12 点）：Windows 没有绳子，就是卡片上沿往下错落 0…HangSpread。</summary>
    public const double HangSpread = 12;

    /// <summary>取下的卡片往下坠多少、多久（mac leaveDrop / leaveDuration）。</summary>
    public const double LeaveDrop = 60;

    public const double LeaveSeconds = 0.22;

    /// <summary>出来往下掉之前在多高（卡片在屏幕顶边上面藏着，mac 从菜单栏后面掉下来）、收起时往上滑多久（mac 0.2 s 缓入）。</summary>
    public const double FallHeight = CardHeight + TopMargin + HangSpread + 8;

    public const double HideSeconds = 0.2;

    /// <summary>固定住的那几张的夹子：深灰（mac keptPeg，一眼看得出哪几张不会被挤掉）。</summary>
    public static readonly (byte R, byte G, byte B) KeptPeg = (0x54, 0x57, 0x5E);

    /// <summary>空格看大图：最大占可见区多少、最小多大（DIP，mac previewShare / previewMinimum）。</summary>
    public const double PreviewShare = 0.8;

    public const double PreviewMinWidth = 360;

    public const double PreviewMinHeight = 240;

    /// <summary>一张卡多宽：按原图的比例，夹在 MinCardWidth…MaxCardWidth 里（长截图这种细长的不会把一排占满）；没有尺寸的是正方形。</summary>
    public static double CardWidth(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0)
        {
            return CardHeight;
        }

        var ideal = Math.Round(CardHeight * pixelWidth / pixelHeight, MidpointRounding.AwayFromZero);
        return Math.Clamp(ideal, MinCardWidth, MaxCardWidth);
    }

    /// <summary>
    /// 排法（mac plan）：sizes 是挂着的那几张原图的像素尺寸，排在前面的先挂（固定的在最前，见 Hangable）。width 是这块屏的宽（DIP）。
    /// sides：已经定了挂哪一边的照它（取下一张别的不换边、不横穿整块屏）；没定的（新挂上的）挂到这时候张数少的那一边，一样多挂左边——
    /// 都没取下过时就是一左一右。该它的那一边放不下就挂另一边，两边都放不下的不挂（屏幕窄时挂得少，调用方据此把最旧的取下来）。
    /// hangs：每张往下错落多少（Hang(id)；没给是 0，排成一条直线）。
    /// </summary>
    public static ClotheslinePlan Plan(
        IReadOnlyList<(int Width, int Height)> sizes, double width, IReadOnlyList<int?>? sides = null, IReadOnlyList<double>? hangs = null)
    {
        var cards = new List<RectD>();
        var indices = new List<int>();
        var chosen = new List<int>();
        var half = Math.Round((width - Gap) / 2, MidpointRounding.AwayFromZero);
        if (half <= SideInset)
        {
            return new ClotheslinePlan(cards, indices, chosen);
        }

        // 两边各一个游标：左边从左往右，右边从右往左
        var left = SideInset;
        var right = width - SideInset;
        var counts = new[] { 0, 0 };
        for (var index = 0; index < Math.Min(sizes.Count, MaxCards); index++)
        {
            var box = CardWidth(sizes[index].Width, sizes[index].Height);
            var fitsLeft = left + box <= half;
            var fitsRight = right - box >= width - half;
            var wanted = (sides is not null && index < sides.Count ? sides[index] : null) ?? (counts[0] <= counts[1] ? 0 : 1);
            int side;
            if (wanted == 0 ? fitsLeft : !fitsRight && fitsLeft)
            {
                side = 0;
            }
            else if (fitsRight)
            {
                side = 1;
            }
            else
            {
                continue;
            }

            double x;
            if (side == 0)
            {
                x = left;
                left += box + Spacing;
            }
            else
            {
                x = right - box;
                right -= box + Spacing;
            }

            var hang = hangs is not null && index < hangs.Count ? hangs[index] : 0;
            cards.Add(new RectD(x, hang, box, CardHeight));
            indices.Add(index);
            chosen.Add(side);
            counts[side]++;
        }

        return new ClotheslinePlan(cards, indices, chosen);
    }

    /// <summary>一块屏上这几张能挂下几张（挂不下的调用方把最旧的取下来）。</summary>
    public static int Fits(IReadOnlyList<(int Width, int Height)> sizes, double width, IReadOnlyList<int?>? sides = null)
        => Plan(sizes, width, sides).Cards.Count;

    /// <summary>这一排正中那一段两边的两截（DIP）：左边 0…half、右边 width−half…width（ClotheslineMotion 的起伏按段算，两端钉死）。</summary>
    public static (double From, double To) Segment(int side, double width)
    {
        var half = Math.Round((width - Gap) / 2, MidpointRounding.AwayFromZero);
        return side == 0 ? (0, half) : (width - half, width);
    }

    /// <summary>
    /// 挂着的几张怎么排（mac ClotheslineModel.hangable）：固定的在最前（按固定的先后，挂在最左），其余按挂上的先后。
    /// 固定了但已经不挂着的不算。
    /// </summary>
    public static List<string> Hangable(IReadOnlyList<string> pegged, IReadOnlyList<string> kept)
        => kept.Where(pegged.Contains).Concat(pegged.Where(id => !kept.Contains(id))).ToList();

    // ---- 错落（按编号散开，mac scatter / clip / hang）

    /// <summary>
    /// 编号打散成一个数（FNV-1a，种子同 mac）：夹子的左右、高低各取一段，互不相关。编号是 GUID 时按 RFC 的字节序（同 mac uuid），
    /// 同一张在两边散得一样；认不出的按 UTF-8 字节。
    /// </summary>
    public static ulong Scatter(string id)
    {
        Span<byte> bytes = stackalloc byte[16];
        ReadOnlySpan<byte> source = Guid.TryParse(id, out var guid) && guid.TryWriteBytes(bytes, bigEndian: true, out _)
            ? bytes
            : System.Text.Encoding.UTF8.GetBytes(id);
        var hash = 0x9E3779B97F4A7C15UL;
        foreach (var value in source)
        {
            hash = unchecked((hash ^ value) * 0x00000100000001B3UL);
        }

        return hash;
    }

    /// <summary>这张卡的夹子在哪（相对宽度，−ClipRange…ClipRange；0 = 正中）。</summary>
    public static double Clip(string id) => ((double)(Scatter(id) / 1000 % 1000) / 1000 - 0.5) * 2 * ClipRange;

    /// <summary>这张卡往下错落多少（DIP，0…HangSpread）。</summary>
    public static double Hang(string id) => (double)(Scatter(id) / 1_000_000 % 1000) / 1000 * HangSpread;

    /// <summary>
    /// 空格看大图的框（mac previewFrame）：按原图的 DIP 尺寸，放不下等比缩到可见区的 PreviewShare，最小 PreviewMin*，摆在可见区正中。
    /// visible 是 DIP（Windows 传卡片下面那一块工作区，大图不压卡片）。
    /// </summary>
    public static RectD PreviewFrame(int pixelWidth, int pixelHeight, double scale, RectD visible)
    {
        var naturalWidth = Math.Max(pixelWidth, 1) / Math.Max(scale, 1);
        var naturalHeight = Math.Max(pixelHeight, 1) / Math.Max(scale, 1);
        var fit = Math.Min(1, Math.Min(visible.Width * PreviewShare / naturalWidth, visible.Height * PreviewShare / naturalHeight));
        var width = Math.Max(naturalWidth * fit, PreviewMinWidth);
        var height = Math.Max(naturalHeight * fit, PreviewMinHeight);
        return new RectD(visible.X + (visible.Width - width) / 2, visible.Y + (visible.Height - height) / 2, width, height);
    }

    /// <summary>该出来吗：鼠标在这块屏（物理像素）最上沿那 StripPixels 个像素里。</summary>
    public static bool WantsShow(int mouseX, int mouseY, WorkArea monitor)
        => mouseX >= monitor.Left && mouseX < monitor.Right && mouseY >= monitor.Top && mouseY < monitor.Top + StripPixels;

    /// <summary>
    /// 还算不算在这儿（出来之后按鼠标位置决定收不收，mac keepsOpen）：在这块屏的宽度里、从屏幕最上沿到卡片底下再往下 4 像素这一条里。
    /// 卡片之间、卡片和屏幕顶边之间的缝都算（mac 的面板是整块的，Windows 是一张张小窗，中间不架这座桥的话从上沿挪下来就收了）。
    /// </summary>
    public static bool KeepsOpen(int mouseX, int mouseY, WorkArea monitor, int cardsBottom)
        => mouseX >= monitor.Left && mouseX < monitor.Right && mouseY >= monitor.Top && mouseY <= cardsBottom + 4;

    /// <summary>
    /// 右键菜单（mac ClotheslineModel.menu，一组一节、节间分隔线）：截图「改标注 / 拷贝 / 存储 / 共享… / 钉图 /（存过的）在资源管理器中显示 /
    /// 在历史里看 ｜（挂着两张以上截图时）全部存储 ｜ 固定或取消固定 / 取下 ｜ 从历史里删掉」；录制的没有图，只有「拷贝 / 共享… /（录屏）转成 GIF、
    /// 压缩（压缩出来的那段不再压）/ 打开 / 在资源管理器中显示 / 在历史里看」（mac 的修剪、转文字 Windows 没有）。
    /// 截图这个功能关着时绳子整个没了，这里仍按开关给钉图（同 mac）。
    /// </summary>
    public static List<List<ShelfCommand>> Menu(
        ShotKind kind, bool saved, bool screenshotOn, int shotsPegged, bool kept = false, bool compressed = false)
    {
        var line = new List<ShelfCommand> { kept ? ShelfCommand.Unkeep : ShelfCommand.Keep, ShelfCommand.Unpeg };
        if (ShotHistoryRules.IsRecording(kind))
        {
            var first = new List<ShelfCommand> { ShelfCommand.Copy, ShelfCommand.Share };
            if (kind == ShotKind.Video)
            {
                first.Add(ShelfCommand.Gif);
                if (!compressed)
                {
                    first.Add(ShelfCommand.Compress);
                }
            }

            first.AddRange(new[] { ShelfCommand.Open, ShelfCommand.Reveal, ShelfCommand.History });
            return new() { first, line, new() { ShelfCommand.Forget } };
        }

        var shot = new List<ShelfCommand> { ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share };
        if (screenshotOn)
        {
            shot.Add(ShelfCommand.Pin);
        }

        if (saved)
        {
            shot.Add(ShelfCommand.Reveal);
        }

        shot.Add(ShelfCommand.History);
        var menu = new List<List<ShelfCommand>> { shot };
        if (shotsPegged >= 2)
        {
            menu.Add(new() { ShelfCommand.SaveAll });
        }

        menu.Add(line);
        menu.Add(new() { ShelfCommand.Forget });
        return menu;
    }

    /// <summary>菜单上的字（同一个动作全 App 一个叫法，照 mac 的名字；「全部存储」带着张数）。固定 / 取消固定用显式键，英文和「钉图」分开。</summary>
    public static string Title(ShelfCommand command, int shotsPegged = 0) => command switch
    {
        ShelfCommand.Edit => T("改标注"),
        ShelfCommand.Copy => T("拷贝"),
        ShelfCommand.Save => T("存储"),
        ShelfCommand.Share => T("共享…"),
        // 显式键：英文是「Pin」（同 mac shot.command.pin；「钉图」这个字在 mac 表里是页名 Pinned Screenshots）
        ShelfCommand.Pin => L10n.Id("shot.command.pin", "钉图"),
        ShelfCommand.Reveal => T("在资源管理器中显示"),
        ShelfCommand.History => T("在历史里看"),
        ShelfCommand.Gif => T("转成 GIF"),
        ShelfCommand.Compress => T("压缩"),
        ShelfCommand.Open => T("打开"),
        ShelfCommand.SaveAll => T("全部存储（{0} 张）", shotsPegged),
        ShelfCommand.Keep => L10n.Id("clothesline.keep", "固定"),
        ShelfCommand.Unkeep => L10n.Id("clothesline.unkeep", "取消固定"),
        ShelfCommand.Unpeg => T("取下"),
        ShelfCommand.Forget => T("从历史里删掉"),
        _ => command.ToString(),
    };
}

/// <summary>鼠标离开之后的倒计时（mac ClotheslineLayout.Linger）：离开满 LingerMs 才收，回来就重新算。</summary>
public struct ClotheslineLinger
{
    private long? _leftAt;

    /// <summary>这一刻在不在这儿；返回 true = 该收了。</summary>
    public bool Update(bool inside, long nowMs)
    {
        if (inside)
        {
            _leftAt = null;
            return false;
        }

        if (_leftAt is not { } left)
        {
            _leftAt = nowMs;
            return false;
        }

        return nowMs - left >= ClotheslineLayout.LingerMs;
    }
}

/// <summary>
/// 刚取下的那一张（⌫、✕、右键「取下」、拖进文件夹；mac 第 3 批）：Ctrl+Z 挂回原来的位置（排在挂着的第几张）、原来那一边，
/// 固定的照旧固定、回到固定的里原来那个位置。
/// </summary>
public sealed record ClotheslineTakeDown(string Id, int PeggedIndex, int? Side, int KeptIndex);
