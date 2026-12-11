// 晾衣绳的几何、时机和右键菜单（PLAN-v35 D4，照 mac Screenshot/ClotheslineLayout.swift 和 Clothesline.swift 的 ClotheslineModel.menu；
// 纯函数，配单测 ClotheslineTests）：截完的图在鼠标所在那块屏的顶上排成一排。
// 排法同 mac：第 1 张最左、第 2 张最右、第 3 张挨着第 1 张……从两边往中间挂，正中间留一段谁都不占（mac 给刘海岛，
// Windows 给顶部的提示胶囊——「提示显示在：屏幕顶部」时它就在那儿）；最多 8 张，屏幕窄时按宽度减。
// 和 mac 不一样（MAC-DIFF）：没有绳子和物理（每张卡是一扇不透明的小窗，透明的大窗在用户的机器上是白的），卡片排成一条直线、
// 不跟着绳子垂、不歪；什么时候出来按 Windows 的「屏幕最上沿」那两个像素（没有菜单栏），离开满 0.4 秒收起，同 mac。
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
    /// <summary>录屏的「修剪…」（PLAN-v43 R225，mac 第七轮体检 N5）：开修剪窗口。</summary>
    Trim,
    /// <summary>挂着的截图一起存到截图文件夹（Windows 先做了的：拍板 D4「一起存」，mac 没有）。</summary>
    SaveAll,
    Unpeg,
    Forget,
}

/// <summary>排好的样子：每张卡的框（DIP，原点 = 这一排的左上，也就是屏幕左边、工作区顶上往下 TopMargin）、它是 sizes 里的第几张。</summary>
public sealed record ClotheslinePlan(IReadOnlyList<RectD> Cards, IReadOnlyList<int> Indices);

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

    /// <summary>悬停时右上角的 ✕（同角落缩略图的圆钮）。</summary>
    public const double CloseSide = 22;

    /// <summary>鼠标停在屏幕最上沿多少个物理像素里算「要看它」。</summary>
    public const int StripPixels = 2;

    /// <summary>停多久才出来、离开多久收起、挂上之后至少亮多久（同 mac showDelay / Linger.delay / pegHold）。</summary>
    public const int ShowDelayMs = 300;

    public const int LingerMs = 400;

    public const int PegHoldMs = 2500;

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
    /// 排法（mac plan）：sizes 是挂着的那几张原图的像素尺寸，先挂上的在前。第 1 张挂最左、第 2 张挂最右、第 3 张挨着第 1 张……
    /// 该它的那一边放不下就挂另一边，两边都放不下的不挂（屏幕窄时挂得少，调用方据此把最旧的取下来）。width 是这块屏的宽（DIP）。
    /// </summary>
    public static ClotheslinePlan Plan(IReadOnlyList<(int Width, int Height)> sizes, double width)
    {
        var cards = new List<RectD>();
        var indices = new List<int>();
        var half = Math.Round((width - Gap) / 2, MidpointRounding.AwayFromZero);
        if (half <= SideInset)
        {
            return new ClotheslinePlan(cards, indices);
        }

        // 两边各一个游标：左边从左往右，右边从右往左
        var left = SideInset;
        var right = width - SideInset;
        var leftLimit = half;
        var rightLimit = width - half;
        for (var index = 0; index < Math.Min(sizes.Count, MaxCards); index++)
        {
            var box = CardWidth(sizes[index].Width, sizes[index].Height);
            var fitsLeft = left + box <= leftLimit;
            var fitsRight = right - box >= rightLimit;
            var preferLeft = index % 2 == 0;
            bool onLeft;
            if (preferLeft ? fitsLeft : !fitsRight && fitsLeft)
            {
                onLeft = true;
            }
            else if (fitsRight)
            {
                onLeft = false;
            }
            else
            {
                continue;
            }

            double x;
            if (onLeft)
            {
                x = left;
                left += box + Spacing;
            }
            else
            {
                x = right - box;
                right -= box + Spacing;
            }

            cards.Add(new RectD(x, 0, box, CardHeight));
            indices.Add(index);
        }

        return new ClotheslinePlan(cards, indices);
    }

    /// <summary>一块屏上这几张能挂下几张（挂不下的调用方把最旧的取下来）。</summary>
    public static int Fits(IReadOnlyList<(int Width, int Height)> sizes, double width) => Plan(sizes, width).Cards.Count;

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
    /// 右键菜单（mac ClotheslineModel.menu，一组一节、节间分隔线）：截图「改标注 / 拷贝 / 存储 / 共享… / 钉到屏幕 /（存过的）在资源管理器中显示 /
    /// 在历史里看 ｜（挂着两张以上截图时）全部存储 ｜ 取下 ｜ 从历史里删掉」；录制的没有图，只有「拷贝 / 共享… /（录屏）转成 GIF、压缩 / 打开 /
    /// （录屏）修剪… / 在资源管理器中显示 / 在历史里看」（mac 的转文字 Windows 没有；修剪 PLAN-v43 起有，位置同 mac）。
    /// 截图这个功能关着时绳子整个没了，这里仍按开关给钉图（同 mac）。
    /// </summary>
    public static List<List<ShelfCommand>> Menu(ShotKind kind, bool saved, bool screenshotOn, int shotsPegged)
    {
        if (ShotHistoryRules.IsRecording(kind))
        {
            var first = new List<ShelfCommand> { ShelfCommand.Copy, ShelfCommand.Share };
            if (kind == ShotKind.Video)
            {
                first.Add(ShelfCommand.Gif);
                first.Add(ShelfCommand.Compress);
            }

            first.Add(ShelfCommand.Open);
            if (kind == ShotKind.Video)
            {
                first.Add(ShelfCommand.Trim);
            }

            first.AddRange(new[] { ShelfCommand.Reveal, ShelfCommand.History });
            return new() { first, new() { ShelfCommand.Unpeg }, new() { ShelfCommand.Forget } };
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

        menu.Add(new() { ShelfCommand.Unpeg });
        menu.Add(new() { ShelfCommand.Forget });
        return menu;
    }

    /// <summary>菜单上的字（「全部存储」带着张数）。</summary>
    public static string Title(ShelfCommand command, int shotsPegged = 0) => command switch
    {
        ShelfCommand.Edit => T("改标注"),
        ShelfCommand.Copy => T("拷贝"),
        ShelfCommand.Save => T("存储"),
        ShelfCommand.Share => T("共享…"),
        ShelfCommand.Pin => T("钉到屏幕"),
        ShelfCommand.Reveal => T("在资源管理器中显示"),
        ShelfCommand.History => T("在历史里看"),
        ShelfCommand.Gif => T("转成 GIF（10 fps，长边 800）"),
        ShelfCommand.Compress => T("压缩（不超过 60%）"),
        ShelfCommand.Open => T("打开"),
        ShelfCommand.Trim => T("修剪…"),
        ShelfCommand.SaveAll => T("全部存储（{0} 张）", shotsPegged),
        ShelfCommand.Unpeg => T("取下"),
        ShelfCommand.Forget => T("从历史里删掉…"),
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
