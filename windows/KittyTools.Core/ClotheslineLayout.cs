// 晾衣绳的几何、时机和右键菜单（PLAN-v35 D4，照 mac Screenshot/ClotheslineLayout.swift 和 Clothesline.swift 的 ClotheslineModel.menu；
// 纯函数，配单测 ClotheslineTests）：截完的图在鼠标所在那块屏的顶上排成一排。
// 排法同 mac：第 1 张最左、第 2 张最右、第 3 张挨着第 1 张……从两边往中间挂，正中间留一段谁都不占（mac 给刘海岛，
// Windows 给顶部的提示胶囊）；最多 8 张，屏幕窄时按宽度减。
// 每张挂哪一边第一次定下、取下一张别的不换边（PLAN-v42 R217，mac 重做第 1 批评审 sides）；固定的排最前、挂最左（第 3 批 keep）。
// 错落（PLAN-v42 R217，mac c4fc7d0a）：按编号散开——夹子夹在上沿离正中 ±22% 宽的地方，绳子穿过夹子的高低不一（hang 3–15 DIP）；同一张每次一样。
// 绳子（块 4 复查 C1，mac 的几何照搬）：两端钉在这一排上沿以上 6（藏在屏幕顶边 / 任务栏后面），中间自然下垂（一条静止的二次曲线，
// 垂多少按跨度 restSag），正中断开一段；卡片挂在夹子那一点的绳子下面（靠中间的比靠边的低）。绳子和夹子露在卡片上面那半截画在
// 卡片后面一层点穿的分层窗口里（ClotheslineLayer），卡片本身还是一扇扇不透明的小窗。
// 和 mac 不一样（MAC-DIFF）：静止时卡片不歪（不透明的小窗转不了，只在摆的那一两秒画进分层窗口里转）；什么时候出来按 Windows 的
// 「屏幕最上沿」那两个像素（没有菜单栏），离开满 0.4 秒收起，同 mac。
// 从哪一段叫出来、要停住多久（PLAN-v50，mac ff653d44 → 4e945a77）：左半边（默认）/ 右半边 / 整条 / 不用悬停；Windows 没有刘海，照 mac
// 「没有刘海的屏」按屏幕正中分左右，顶部胶囊占着的那一块归胶囊；停住 = 离开始停的那一点不超过 6 DIP。
// 单位：排法是 DIP（调用方按那块屏的缩放换成像素），鼠标和屏幕是物理像素。
namespace KittyTools.Core;

/// <summary>晾衣绳卡片上的一个动作（右键菜单、按键都走它；mac ShelfCard.Command 里绳子用得上的那几样，加 Windows 的「全部存储」）。</summary>
public enum ShelfCommand
{
    Edit,
    Copy,
    Save,
    Share,
    /// <summary>上传并拷贝链接（PLAN-v51，mac ShelfCard.Command.upload）：没配好时照样在，点了打开设置。</summary>
    Upload,
    Pin,
    Reveal,
    History,
    Gif,
    Compress,
    Open,
    /// <summary>录屏的「修剪…」（PLAN-v43 R225，mac 第七轮体检 N5）：开修剪窗口。</summary>
    Trim,
    /// <summary>挂着的截图一起存到截图文件夹（Windows 先做了的：拍板 D4「一起存」，mac 没有）。</summary>
    SaveAll,
    /// <summary>固定 / 取消固定（PLAN-v42 R217，mac 第 3 批）：固定的排最前、挤不掉。</summary>
    Keep,
    Unkeep,
    Unpeg,
    Forget,
}

/// <summary>指针停在屏幕最上沿的哪一段上叫出晾衣绳（mac Prefs.ClotheslineReveal；存的是小写的名字）。</summary>
public enum ClotheslineReveal
{
    Left,
    Right,
    Whole,
    Off,
}

/// <summary>
/// 排好的样子：每张卡静止时的框（DIP，原点 = 这一排的左上，也就是屏幕左边、工作区顶上；Y = 夹子那一点的绳子 + 挂多远）、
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

    /// <summary>
    /// 绳子两端钉在哪（这一排上沿以上 6，mac ropeTop）：两头和中间断口那四个端点藏在屏幕顶边 / 任务栏后面，看着是从顶上伸出来的一条。
    /// </summary>
    public const double RopeTop = -6;

    /// <summary>绳子动起来时最多再往下走多少（落上来砸下去 10、出来到位一沉 10，mac motionRoom）：分层窗口按这个多留地方。</summary>
    public const double MotionRoom = 24;

    /// <summary>挂点到卡片顶边（mac hangDrop）：夹子按这个距离咬住卡片；每张卡实际挂多远另加 HangLow…HangHigh（Hang(id)）。</summary>
    public const double HangDrop = 6;

    /// <summary>每张卡在绳子上卡得高低不一（mac hangSpread −3…9）：负的 = 挂得更高。夹子咬卡片的深浅不变，所以卡片跟着一高一低。</summary>
    public const double HangLow = -3;

    public const double HangHigh = 9;

    /// <summary>卡片四周给阴影留的余量（mac shadowMargin）。</summary>
    public const double ShadowMargin = 18;

    /// <summary>
    /// 绳子（mac ropeWidth / ropeInk / ropeShadow* / ropeHighlight*）：1.5 宽、墨色（浅色外观黑、深色白）0.55、圆头；底下一道线宽 +1、
    /// 往下偏 2.5、black 0.16 的影（看得出悬空）；上沿一道 0.5 宽、往上偏 0.4、white 0.35 的高光（看着是圆的）。一段取 34 个点。
    /// </summary>
    public const double RopeWidth = 1.5;

    public const double RopeInk = 0.55;

    public const double RopeShadowOffset = 2.5;

    public const double RopeShadowInk = 0.16;

    public const double RopeHighlight = 0.35;

    public const double RopeHighlightWidth = 0.5;

    public const double RopeHighlightOffset = -0.4;

    public const int RopePoints = 34;

    /// <summary>
    /// 弹簧夹的范围（mac PegArt.bounds 里夹腿 y −18…12；原点是卡片顶边上面 HangDrop、夹子那一点）：咬进卡片 PegBottom − HangDrop = 6，
    /// 露在卡片上面的那截画在分层窗口里，咬进卡片的那截画在卡片里。
    /// </summary>
    public const double PegTop = -18;

    public const double PegBottom = 12;

    public const int MaxCards = 8;

    /// <summary>悬停时右上角的 ✕（同角落缩略图的圆钮）和它离卡片边的距离（mac closeSide / closeInset）；✕ 左边隔 ButtonGap 是「固定」那颗（mac buttonGap）。</summary>
    public const double CloseSide = 22;

    public const double CloseInset = 6;

    public const double ButtonGap = 4;

    /// <summary>鼠标停在屏幕最上沿多少个物理像素里算「要看它」。</summary>
    public const int StripPixels = 2;

    /// <summary>离开多久收起、挂上之后至少亮多久（同 mac Linger.delay / pegHold）。停多久才出来见 RevealDelayMs。</summary>
    public const int LingerMs = 400;

    public const int PegHoldMs = 2500;

    /// <summary>夹子夹在上沿的哪儿（相对卡片宽度、从正中算）：按编号在 ±ClipRange 里散开（mac clipRange）。</summary>
    public const double ClipRange = 0.22;

    /// <summary>取下的卡片往下坠多少、多久（mac leaveDrop / leaveDuration）。</summary>
    public const double LeaveDrop = 60;

    public const double LeaveSeconds = 0.22;

    /// <summary>收起时往上滑多久（mac 0.2 s 缓入）。</summary>
    public const double HideSeconds = 0.2;

    /// <summary>
    /// 收起滑到一半（progress 0–1）时整排在多高（DIP）：从收起那一刻的高度（还在往下掉时不是 0）缓入滑到 height，
    /// 不先跳到底（mac hide 的 tuck：fromValue 是 motion.lifted、easeIn）。
    /// </summary>
    public static double TuckHeight(double lifted, double height, double progress)
        => lifted + (height - lifted) * ShelfCardRules.EaseIn(progress);

    /// <summary>悬停时放大多少（mac hoverLift）。</summary>
    public const double HoverLift = 1.03;

    /// <summary>
    /// 悬停抬起 amount（0–1，弹簧会冲过一点）时卡片的框：以夹子夹着的那一点为轴放大（mac scaleEffect，锚点 (0.5 + clip, 0)），
    /// 夹子、顶边不动。
    /// </summary>
    public static RectD Lifted(RectD rect, string id, double amount)
    {
        var scale = 1 + (HoverLift - 1) * amount;
        var pin = PinX(id, rect);
        return new RectD(pin - (pin - rect.X) * scale, rect.Y, rect.Width * scale, rect.Height * scale);
    }

    /// <summary>出来往下掉之前在多高（整块在屏幕顶边上面藏着，mac startFalling(from: 面板高 + 12)）。</summary>
    public static double FallHeight(double width) => PanelHeight(width) + 12;

    /// <summary>
    /// 绳子中间垂多少（mac restSag）：跨度 400 / 646 / 900 / 1292 垂 50.4 / 66.3 / 86.5 / 116.5（跨度很小时按比例封顶）。
    /// </summary>
    public static double RestSag(double span) => span <= 0 ? 0 : Math.Min(span * 0.074 + 21, span * 0.25);

    /// <summary>绳子在 x 处垂下来多少（mac drop）：两端固定、控制点在中点，y = 4 × 垂度 × t(1 − t)。</summary>
    public static double Drop(double x, double from, double to)
    {
        if (to <= from)
        {
            return 0;
        }

        var t = Math.Clamp((x - from) / (to - from), 0, 1);
        return 4 * RestSag(to - from) * t * (1 - t);
    }

    /// <summary>
    /// 这一排多高（mac panelHeight）：绳子 + 垂下去 + 动起来的余量 + 挂点到卡片顶边 + 卡片 + 阴影余量；分层窗口按它开，
    /// 「指针还在这儿」也按它算。
    /// </summary>
    public static double PanelHeight(double width)
    {
        var span = Math.Max((width - Gap) / 2, 1);
        return RopeTop + RestSag(span) + MotionRoom + HangDrop + HangHigh + CardHeight + ShadowMargin;
    }

    /// <summary>一张卡的夹子在这一排里的 x（rest 是它静止时的框）。</summary>
    public static double PinX(string id, RectD rest) => rest.X + rest.Width / 2 + Clip(id) * rest.Width;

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
    /// clips：每张的夹子在哪（Clip(id)；没给是正中）；hangs：每张挂在绳子下面多远（Hang(id)；没给是 HangDrop）。
    /// 卡片挂在夹子那一点的绳子下面，所以静止的高度按夹子那一点算（mac plan）。
    /// </summary>
    public static ClotheslinePlan Plan(
        IReadOnlyList<(int Width, int Height)> sizes, double width, IReadOnlyList<int?>? sides = null,
        IReadOnlyList<double>? clips = null, IReadOnlyList<double>? hangs = null)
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

            var hang = hangs is not null && index < hangs.Count ? hangs[index] : HangDrop;
            var clip = clips is not null && index < clips.Count ? clips[index] : 0;
            var (from, to) = Segment(side, width);
            cards.Add(new RectD(x, RopeTop + Drop(x + box / 2 + clip * box, from, to) + hang, box, CardHeight));
            indices.Add(index);
            chosen.Add(side);
            counts[side]++;
        }

        return new ClotheslinePlan(cards, indices, chosen);
    }

    /// <summary>一块屏上这几张能挂下几张（挂不下的调用方把最旧的取下来）。</summary>
    public static int Fits(IReadOnlyList<(int Width, int Height)> sizes, double width, IReadOnlyList<int?>? sides = null)
        => Plan(sizes, width, sides).Cards.Count;

    /// <summary>绳子的两段（DIP）：左边 0…half、右边 width−half…width（垂度、ClotheslineMotion 的起伏都按段算，两端钉死）。</summary>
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

    /// <summary>这张卡挂在绳子下面多远（卡片上沿到夹子那一点的绳子，DIP）：HangDrop + 按编号在 HangLow…HangHigh 里取一个（mac hang(for:)）。</summary>
    public static double Hang(string id)
        => HangDrop + HangLow + (double)(Scatter(id) / 1_000_000 % 1000) / 1000 * (HangHigh - HangLow);

    /// <summary>
    /// 空格看大图的框（mac previewFrame）：按原图的 DIP 尺寸，放不下等比缩到可见区的 PreviewShare，最小 PreviewMin*，摆在可见区正中。
    /// visible 是 DIP（绳子那一整排下面的工作区，mac 同：挂着的卡会压住大图的上沿）。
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

    /// <summary>从哪里叫出来的四个存的值，先后就是设置里那个选单的先后。</summary>
    public static readonly string[] Reveals = { "left", "right", "whole", "off" };

    /// <summary>「停多久」的三档（秒）。</summary>
    public static readonly double[] RevealDelays = { 0.3, 0.6, 1 };

    /// <summary>设置里存的那个字 → 哪一段；认不得的（mac 0.11.0 存过 middle、乱写的）按默认的左半边。</summary>
    public static ClotheslineReveal Reveal(string? stored) => stored switch
    {
        "right" => ClotheslineReveal.Right,
        "whole" => ClotheslineReveal.Whole,
        "off" => ClotheslineReveal.Off,
        _ => ClotheslineReveal.Left,
    };

    /// <summary>停多久才出来（毫秒）：导入、同步来的不信，夹在 0.1–3 秒（同 mac）。</summary>
    public static int RevealDelayMs(double seconds)
        => (int)Math.Round((double.IsFinite(seconds) ? Math.Clamp(seconds, 0.1, 3) : RevealDelays[0]) * 1000);

    /// <summary>指针在这块屏（物理像素）最上沿那 StripPixels 个像素里（整条，不看设的是哪一段：在这一条上按过鼠标，这一趟就不出）。</summary>
    public static bool OnStrip(int mouseX, int mouseY, WorkArea monitor)
        => mouseX >= monitor.Left && mouseX < monitor.Right && mouseY >= monitor.Top && mouseY < monitor.Top + StripPixels;

    /// <summary>
    /// 该出来吗（mac zone / wantsShow）：指针在最上沿设的那一段上。taken 是顶部胶囊（提示、活动）现在占着的左右，那一块归胶囊，哪一档都不算。
    /// </summary>
    public static bool WantsShow(int mouseX, int mouseY, WorkArea monitor, ClotheslineReveal reveal, (int Left, int Right)? taken = null)
    {
        if (!OnStrip(mouseX, mouseY, monitor) || (taken is { } island && mouseX >= island.Left && mouseX < island.Right))
        {
            return false;
        }

        var middle = monitor.Left + (monitor.Right - monitor.Left) / 2;
        return reveal switch
        {
            ClotheslineReveal.Left => mouseX < middle,
            ClotheslineReveal.Right => mouseX >= middle,
            ClotheslineReveal.Whole => true,
            _ => false,
        };
    }

    /// <summary>离开始停的那一点不超过这么远（DIP）算停着，挪远了换成新的一点、重新计时：划过去不会叫出来（mac stillness）。</summary>
    public const double Stillness = 6;

    /// <summary>还停着吗：两点是物理像素，scale 是那块屏的缩放。</summary>
    public static bool IsResting(int mouseX, int mouseY, int sinceX, int sinceY, double scale)
        => Math.Sqrt(Math.Pow(mouseX - sinceX, 2) + Math.Pow(mouseY - sinceY, 2)) <= Stillness * (scale <= 0 ? 1 : scale);

    /// <summary>
    /// 还算不算在这儿（出来之后按鼠标位置决定收不收，mac keepsOpen）：在这块屏的宽度里、从屏幕最上沿到卡片底下再往下 4 像素这一条里。
    /// 卡片之间、卡片和屏幕顶边之间的缝都算（mac 的面板是整块的，Windows 是一张张小窗，中间不架这座桥的话从上沿挪下来就收了）。
    /// </summary>
    public static bool KeepsOpen(int mouseX, int mouseY, WorkArea monitor, int cardsBottom)
        => mouseX >= monitor.Left && mouseX < monitor.Right && mouseY >= monitor.Top && mouseY <= cardsBottom + 4;

    /// <summary>
    /// 右键菜单（mac ClotheslineModel.menu，一组一节、节间分隔线）：截图「改标注 / 拷贝 / 存储 / 共享… / 上传并拷贝链接 / 钉图 /（存过的）在资源管理器中显示 /
    /// 在历史里看 ｜（挂着两张以上截图时）全部存储 ｜ 固定或取消固定 / 取下 ｜ 从历史里删掉」；录制的没有图，只有「拷贝 / 共享… / 上传并拷贝链接 /（录屏）转成 GIF、
    /// 压缩（压缩出来的那段不再压）/ 打开 /（录屏）修剪… / 在资源管理器中显示 / 在历史里看」（mac 的转文字 Windows 没有；修剪 PLAN-v43 起有，位置同 mac）。
    /// 截图这个功能关着时绳子整个没了，这里仍按开关给上传、钉图（同 mac）。
    /// </summary>
    public static List<List<ShelfCommand>> Menu(
        ShotKind kind, bool saved, bool screenshotOn, int shotsPegged, bool kept = false, bool compressed = false)
    {
        var line = new List<ShelfCommand> { kept ? ShelfCommand.Unkeep : ShelfCommand.Keep, ShelfCommand.Unpeg };
        if (ShotHistoryRules.IsRecording(kind))
        {
            var first = new List<ShelfCommand> { ShelfCommand.Copy, ShelfCommand.Share };
            if (screenshotOn)
            {
                first.Add(ShelfCommand.Upload);
            }

            if (kind == ShotKind.Video)
            {
                first.Add(ShelfCommand.Gif);
                if (!compressed)
                {
                    first.Add(ShelfCommand.Compress);
                }
            }

            first.Add(ShelfCommand.Open);
            if (kind == ShotKind.Video)
            {
                first.Add(ShelfCommand.Trim);
            }

            first.AddRange(new[] { ShelfCommand.Reveal, ShelfCommand.History });
            return new() { first, line, new() { ShelfCommand.Forget } };
        }

        var shot = new List<ShelfCommand> { ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share };
        if (screenshotOn)
        {
            shot.AddRange(new[] { ShelfCommand.Upload, ShelfCommand.Pin });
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
        ShelfCommand.Upload => T("上传并拷贝链接"),
        // 显式键：英文是「Pin」（同 mac shot.command.pin；「钉图」这个字在 mac 表里是页名 Pinned Screenshots）
        ShelfCommand.Pin => L10n.Id("shot.command.pin", "钉图"),
        ShelfCommand.Reveal => T("在资源管理器中显示"),
        ShelfCommand.History => T("在历史里看"),
        ShelfCommand.Gif => T("转成 GIF"),
        ShelfCommand.Compress => T("压缩"),
        ShelfCommand.Open => T("打开"),
        ShelfCommand.Trim => T("修剪…"),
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
/// 挂上来那一下右上角的结果角标（mac CardBadge：scale 0.4 + 淡入 / 淡出，都走 pop；停 badgeHold）：卡片摆着的时候画在分层窗口里，
/// 逐帧来问这一刻多大、多透。
/// </summary>
public static class ClotheslineBadge
{
    /// <summary>弹出来以后停多久开始收（秒，mac badgeHold）。</summary>
    public const double HoldSeconds = 1.3;

    /// <summary>从多大弹出来、收的时候缩回多大。</summary>
    public const double SmallScale = 0.4;

    /// <summary>露面 elapsed 秒时的大小和不透明度；收完了交回 null。</summary>
    public static (double Scale, double Opacity)? Pose(double elapsed)
    {
        var pop = MotionCurves.Of(MotionCurve.Pop)!.Value;
        if (elapsed >= HoldSeconds + pop.SettleSeconds)
        {
            return null;
        }

        var shown = elapsed < HoldSeconds ? SpringEase.At(pop, elapsed) : 1 - SpringEase.At(pop, elapsed - HoldSeconds);
        return (SmallScale + (1 - SmallScale) * shown, Math.Clamp(shown, 0, 1));
    }
}

/// <summary>
/// 刚取下的那一张（⌫、✕、右键「取下」、拖进文件夹；mac 第 3 批）：Ctrl+Z 挂回原来的位置（排在挂着的第几张）、原来那一边，
/// 固定的照旧固定、回到固定的里原来那个位置。
/// </summary>
public sealed record ClotheslineTakeDown(string Id, int PeggedIndex, int? Side, int KeptIndex);
