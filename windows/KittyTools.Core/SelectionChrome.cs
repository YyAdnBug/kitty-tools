// 截图选区旁的控件放哪、选区怎么用键盘和尺寸胶囊调（纯函数，配单测；PLAN-v9-annotate §7 U5 / U7、PLAN-v9 S4）。
// 选区是物理像素（原点左上），摆放用 DIP（遮罩画布的坐标）。规则照 mac SelectionView.layoutToolbar / layoutSizeField、
// RegionSelector.pushed / sized / ratios。工具栏放到选区旁边、拖开（PLAN-v29 S2，mac c507bb96 toolbarPlacement / draggedToolbar / placeBars）。
namespace KittyTools.Core;

/// <summary>
/// 工具栏放在哪：选区下方、上方、选区里、选区旁边（后三种从栏的底边长出来，样式托盘翻到栏上方）。
/// 拖开的栏（DraggedToolbar）只用 Below / Above 说托盘往下还是往上叠。
/// </summary>
public enum ToolbarSide
{
    Below,
    Above,
    Inside,
    Beside,
}

public static class SelectionChrome
{
    /// <summary>工具栏离选区、离屏幕边的距离（DIP）。</summary>
    public const double ToolbarGap = 10;

    /// <summary>尺寸胶囊离选区的距离（DIP）。</summary>
    public const double SizeGap = 8;

    /// <summary>比例预设（尺寸胶囊的菜单）：宽 / 高，null = 自由。Title 是中文，显示时 T（「自由」，比例本身不用翻）。</summary>
    public static readonly (string Title, double? Value)[] Ratios =
    {
        ("自由", null), ("1:1", 1), ("4:3", 4.0 / 3), ("3:2", 1.5), ("16:9", 16.0 / 9), ("9:16", 9.0 / 16),
    };

    public static string RatioTitle(double? ratio)
        => T(Ratios.FirstOrDefault(item => item.Value == ratio).Title ?? "自由");

    /// <summary>
    /// 工具栏：选区下方 10，下方连栏外侧的样式托盘（tray，没有就 0）一起放不下放上方；再放不下、选区旁边放得下整条（栏宽 + 两边各 10）
    /// 就放旁边、和选区底边对齐（不低过屏幕底 10；PLAN-v29 S2，mac c507bb96：上下占满整屏的窗口，栏不再盖在选区里）——靠右先试右边，
    /// 居中先试空得多的那边；都放不下放进选区底部（离底边 10）。
    /// 水平（夹在屏内 10）：alignRight（设置 › 截图「工具栏位置」靠右，默认；PLAN-v12 N4，mac 0f83c117）时栏的右边线对齐选区右边线，
    /// 放进选区时往里收 10（不压右边那条能拖的边和角手柄）；否则以选区为中心。坐标取整到整 DIP（图标和描边不发糊）。
    /// </summary>
    public static (double X, double Y, ToolbarSide Side) Toolbar(
        RectD selection, double width, double height, double tray, double screenWidth, double screenHeight,
        bool alignRight = false)
    {
        double Left(double x) => Math.Round(Math.Clamp(x, ToolbarGap, Math.Max(ToolbarGap, screenWidth - width - ToolbarGap)));
        var x = Left(alignRight ? selection.X + selection.Width - width : selection.MidX - width / 2);
        var below = Math.Round(selection.Bottom + ToolbarGap);
        if (below + height + tray <= screenHeight - ToolbarGap)
        {
            return (x, below, ToolbarSide.Below);
        }

        var above = Math.Round(selection.Y - ToolbarGap - height);
        if (above - tray >= ToolbarGap)
        {
            return (x, above, ToolbarSide.Above);
        }

        var roomLeft = selection.X;
        var roomRight = screenWidth - selection.Right;
        var bottom = Math.Round(Math.Min(selection.Bottom, screenHeight - ToolbarGap)) - height;
        foreach (var right in alignRight || roomRight >= roomLeft ? new[] { true, false } : new[] { false, true })
        {
            if ((right ? roomRight : roomLeft) >= width + 2 * ToolbarGap)
            {
                var sideX = right ? selection.Right + ToolbarGap : selection.X - ToolbarGap - width;
                return (Math.Round(sideX), bottom, ToolbarSide.Beside);
            }
        }

        var inside = Math.Round(Math.Clamp(
            selection.Bottom - ToolbarGap - height, ToolbarGap, Math.Max(ToolbarGap, screenHeight - height - ToolbarGap)));
        var insideX = alignRight ? Left(selection.X + selection.Width - ToolbarGap - width) : x;
        return (insideX, inside, ToolbarSide.Inside);
    }

    /// <summary>
    /// 工具栏从哪一点长出来（占栏宽的比例，mac toolbarPlacement 的 anchorX）：居中的（和拖开过的）是中点；靠右的对着选区右边的角，
    /// 栏被屏幕顶住够不着时取栏上离角最近的点；在选区旁边的是挨着选区的那一头。
    /// </summary>
    public static double ToolbarAnchor(double x, double width, RectD selection, ToolbarSide side, bool alignRight)
        => side == ToolbarSide.Beside
            ? (x >= selection.Right ? 0 : 1)
            : alignRight ? Math.Clamp((selection.Right - x) / width, 0, 1) : 0.5;

    /// <summary>
    /// 拖开的工具栏（PLAN-v29 S2，mac draggedToolbar）：左上角夹在屏内 10（不压整屏选区贴着屏幕边的那条能拖的边）、取整；
    /// Side 说样式托盘往哪叠——栏的中线在选区中线下面就往下叠（Below），否则往上叠（Above）。
    /// </summary>
    public static (double X, double Y, ToolbarSide Side) DraggedToolbar(
        double x, double y, double width, double height, RectD selection, double screenWidth, double screenHeight)
    {
        var left = Math.Round(Math.Max(ToolbarGap, Math.Min(x, screenWidth - ToolbarGap - width)));
        var top = Math.Round(Math.Max(ToolbarGap, Math.Min(y, screenHeight - ToolbarGap - height)));
        return (left, top, top + height / 2 > selection.MidY ? ToolbarSide.Below : ToolbarSide.Above);
    }

    /// <summary>
    /// 样式托盘横着夹在哪（PLAN-v29 S2，mac placeBars 的 lane）：栏在选区旁边（栏的底边落在选区上下之间、整条在选区左边或右边）
    /// 就夹在那一侧、离选区和屏幕边各 10，不伸进选区；栏在选区里就夹在选区里、离左右两边 8，不压能拖的边（PLAN-v50）；
    /// 那一块放不下托盘、或栏在选区外面的上下给 null（夹在屏内）。
    /// </summary>
    public static (double Min, double Max)? TrayLane(RectD bar, RectD selection, double trayWidth, double screenWidth)
    {
        if (bar.Bottom <= selection.Y || bar.Bottom > selection.Bottom)
        {
            return null;
        }

        var lane = bar.Right <= selection.X
            ? (Min: ToolbarGap, Max: selection.X - ToolbarGap)
            : bar.X >= selection.Right
                ? (Min: selection.Right + ToolbarGap, Max: screenWidth - ToolbarGap)
                : (Min: selection.X + 8, Max: selection.Right - 8);
        return lane.Max - lane.Min >= trayWidth ? lane : null;
    }

    /// <summary>
    /// 标注一张现成的图（长图标注窗口）：图摆在哪（PLAN-v50，mac AnnotateOverlay.imageBox）。visible 是这块屏去掉任务栏，width、height 是图
    /// 原大（DIP）。最宽占 0.84、最高占 0.78，不放大；太小的图框也有 240 × 160（工具栏不会比它窄一大截）；居中往上 28，让出下面的工具栏。
    /// 很长的图只按宽适配、在框里滚（mac 按高缩，长截图会缩成 240 宽的一条，字看不清）。
    /// </summary>
    public static RectD ImageBox(double width, double height, RectD visible)
    {
        var (roomWidth, roomHeight) = (visible.Width * 0.84, visible.Height * 0.78);
        if (width <= 0 || height <= 0)
        {
            return new RectD(visible.X, visible.Y, roomWidth, roomHeight);
        }

        var byWidth = Math.Min(roomWidth / width, 1);
        var byHeight = roomHeight / height;
        var ratio = byHeight < byWidth / 2 ? byWidth : Math.Min(byWidth, byHeight);
        var boxWidth = Math.Max(Math.Round(width * ratio), 240);
        var boxHeight = Math.Max(Math.Min(Math.Round(height * ratio), Math.Round(roomHeight)), 160);
        return new RectD(
            Math.Round(visible.MidX - boxWidth / 2), Math.Round(visible.MidY - boxHeight / 2 - 28), boxWidth, boxHeight);
    }

    /// <summary>
    /// 截图里的 HUD 弹出菜单放哪（PLAN-v50，mac HUDMenu.present）：锚点（按钮）下方 6、和它左边对齐，下面离屏幕底不到 6 就翻到上方 6，
    /// 横着夹在屏内 6。Below 说从哪条边长出来。
    /// </summary>
    public static (double X, double Y, bool Below) Menu(RectD anchor, double width, double height, double screenWidth, double screenHeight)
    {
        var below = anchor.Bottom + 6 + height <= screenHeight - 6;
        return (Math.Max(6, Math.Min(anchor.X, screenWidth - width - 6)), below ? anchor.Bottom + 6 : Math.Max(6, anchor.Y - 6 - height), below);
    }

    /// <summary>
    /// 改截图时的键的那枚小胶囊放哪（PLAN-v50，mac showRebindTip）：横着对准那颗钮、夹在屏内 8；工具栏在选区中线下面就挂在它下面 8，不然
    /// 挂在上面，那一侧离屏幕边不到 8 换另一侧。样式托盘露着（tray）时连它一起让开——mac 的会被托盘盖住。
    /// </summary>
    public static (double X, double Y) KeyTip(
        RectD button, RectD bar, RectD? tray, double selectionMidY, double width, double height, double screenWidth, double screenHeight)
    {
        var under = Math.Max(bar.Bottom, tray?.Bottom ?? bar.Bottom) + 8;
        var over = Math.Min(bar.Y, tray?.Y ?? bar.Y) - 8 - height;
        var y = bar.MidY > selectionMidY
            ? under + height <= screenHeight - 8 ? under : over
            : over >= 8 ? over : under;
        return (Math.Round(Math.Clamp(button.MidX - width / 2, 8, Math.Max(8, screenWidth - 8 - width))), Math.Round(y));
    }

    /// <summary>
    /// 尺寸胶囊放哪（PLAN-v50，mac b40d8215 sizeFieldOrigin）：一律贴着选区左边那条线——左上角外 8 → 左下角外 8 → 选区里离左、上各 8
    /// （选区四周都留得出 8 才放：不盖角手柄和能拖的边）→ 左侧外 8 → 右侧外 8（又高又窄、里面也放不下时才去：和上边对齐，比胶囊矮的
    /// 选区竖直居中，夹在屏内）。用户「先下面再里面」：原来上面放不下就先去右侧，看着像乱跑。
    /// 挂着译文卡片时（sidesFirst）两侧排在选区里前面：上面被卡片占着时它进了选区、挡住译文。出屏、左右各放宽 6 以后挡到 avoid（工具栏、
    /// 样式托盘、译文卡片、顶部提示）的不要；都不行放进选区、只读（Interactive = false：不挡拖边和平移）。
    /// </summary>
    public static (double X, double Y, bool Interactive) SizeCapsule(
        RectD selection, double width, double height, double screenWidth, double screenHeight, IReadOnlyList<RectD> avoid,
        bool sidesFirst = false)
    {
        var left = Math.Max(0, Math.Min(selection.X, screenWidth - width));
        var side = Math.Max(0, Math.Min(Math.Min(selection.Y, selection.MidY - height / 2), screenHeight - height));
        var sides = new[] { (selection.X - SizeGap - width, side), (selection.Right + SizeGap, side) };
        var inside = selection.Width >= width + SizeGap * 2 && selection.Height >= height + SizeGap * 2
            ? new[] { (selection.X + SizeGap, selection.Y + SizeGap) }
            : Array.Empty<(double, double)>();
        var candidates = new List<(double X, double Y)>
        {
            (left, selection.Y - SizeGap - height),
            (left, selection.Bottom + SizeGap),
        };
        candidates.AddRange(sidesFirst ? sides : inside);
        candidates.AddRange(sidesFirst ? inside : sides);
        foreach (var candidate in candidates)
        {
            var (x, y) = (Math.Round(candidate.X), Math.Round(candidate.Y));
            var padded = new RectD(x - 6, y, width + 12, height);
            if (x >= 0 && y >= 0 && x + width <= screenWidth && y + height <= screenHeight && !avoid.Any(other => Overlaps(padded, other)))
            {
                return (x, y, true);
            }
        }

        return (Math.Round(Math.Clamp(selection.X + SizeGap, 0, Math.Max(0, screenWidth - width))),
            Math.Round(Math.Clamp(selection.Y + SizeGap, 0, Math.Max(0, screenHeight - height))), false);
    }

    /// <summary>
    /// 遮罩压多暗（黑的不透明度，mac shadeAlpha）：待选整屏 0.18，有洞（选区、悬停的窗口）时洞外 0.45；框选时保持屏幕原色时不压。
    /// </summary>
    public static double ShadeAlpha(bool hasHole, bool keepsColors) => keepsColors ? 0 : hasHole ? 0.45 : 0.18;

    /// <summary>顶部提示最宽多宽（DIP，mac hintWidthLimit）：这块屏能用的宽（任务栏在侧边时比屏窄）减两边各 32，不窄于 240。</summary>
    public static double HintWidthLimit(double screen, double? visible)
        => Math.Max(Math.Min(screen, visible ?? screen) - 64, 240);

    /// <summary>
    /// 顶部提示排成几行（mac hintRows）：一段不拆开，放不下 limit 就在段与段之间折行（一段本身就超的自己占一行）；行数定了再把各行
    /// 排得差不多宽，不剩一段孤零零挂在最后。widths 是各段的宽、separator 是「 · 」的宽；返回每行几段。
    /// </summary>
    public static List<int> HintRows(IReadOnlyList<double> widths, double separator, double limit)
    {
        List<int> Pack(double most)
        {
            var rows = new List<int>();
            var width = 0.0;
            foreach (var part in widths)
            {
                if (rows.Count > 0 && width + separator + part <= most)
                {
                    rows[^1]++;
                    width += separator + part;
                }
                else
                {
                    rows.Add(1);
                    width = part;
                }
            }

            return rows;
        }

        var count = Pack(limit).Count;
        // 行数不变，把上限往下压到刚好还是这么多行
        var (low, high) = (widths.Count == 0 ? 0 : widths.Max(), limit);
        while (high - low > 0.5)
        {
            var middle = (low + high) / 2;
            if (Pack(middle).Count <= count)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        return Pack(Math.Max(high, low));
    }

    /// <summary>
    /// Ctrl / Alt + 方向键：把 edge 那条边往外推 delta（负数往里收）；短边不小于 minimumSide（本来就更小的不再收），夹在 bounds 里。
    /// 只认四条边，角原样返回。
    /// </summary>
    public static RectD Pushed(RectD rect, SelectionHandle edge, double delta, RectD bounds, double minimumSide)
    {
        var (left, top, right, bottom) = (rect.X, rect.Y, rect.Right, rect.Bottom);
        var minWidth = Math.Min(rect.Width, minimumSide);
        var minHeight = Math.Min(rect.Height, minimumSide);
        switch (edge)
        {
            case SelectionHandle.Left:
                left = Math.Min(Math.Max(left - delta, bounds.X), right - minWidth);
                break;
            case SelectionHandle.Right:
                right = Math.Max(Math.Min(right + delta, bounds.Right), left + minWidth);
                break;
            case SelectionHandle.Top:
                top = Math.Min(Math.Max(top - delta, bounds.Y), bottom - minHeight);
                break;
            case SelectionHandle.Bottom:
                bottom = Math.Max(Math.Min(bottom + delta, bounds.Bottom), top + minHeight);
                break;
            default:
                return rect;
        }

        return RectD.FromLtrb(left, top, right, bottom);
    }

    /// <summary>
    /// 点过的那条边 / 那个角跟着方向键走（PLAN-v63，mac nudged，issue #126）：dx 往右、dy 往下；边只认和它垂直的方向，角两条边都动。
    /// 限制同 Pushed（推过头停在屏幕边、短边留 minimumSide）。
    /// </summary>
    public static RectD Nudged(RectD rect, SelectionHandle handle, double dx, double dy, RectD bounds, double minimumSide)
    {
        if (handle.MovesMinX())
        {
            rect = Pushed(rect, SelectionHandle.Left, -dx, bounds, minimumSide);
        }

        if (handle.MovesMaxX())
        {
            rect = Pushed(rect, SelectionHandle.Right, dx, bounds, minimumSide);
        }

        if (handle.MovesMinY())
        {
            rect = Pushed(rect, SelectionHandle.Top, -dy, bounds, minimumSide);
        }

        return handle.MovesMaxY() ? Pushed(rect, SelectionHandle.Bottom, dy, bounds, minimumSide) : rect;
    }

    /// <summary>
    /// 放大镜放光标的哪一侧（PLAN-v63，mac magnifierSide；gap 是离光标的 20 DIP）：平时右下，靠屏幕边翻到另一侧；正在拖的选区（avoiding）会被
    /// 压住时换到第一个放得下、压不到它的角（右下 → 左下 → 右上 → 左上）。四个角都不行（选区快占满屏）照旧只看屏幕边。
    /// </summary>
    public static (bool Left, bool Above) MagnifierSide(PointD mouse, double width, double height, RectD bounds, RectD? avoiding, double gap = 20)
    {
        if (avoiding is { } selection)
        {
            foreach (var (left, above) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                var frame = new RectD(
                    left ? mouse.X - gap - width : mouse.X + gap, above ? mouse.Y - gap - height : mouse.Y + gap, width, height);
                if (frame.X >= bounds.X && frame.Y >= bounds.Y && frame.Right <= bounds.Right && frame.Bottom <= bounds.Bottom &&
                    !Overlaps(frame, selection))
                {
                    return (left, above);
                }
            }
        }

        return (mouse.X + gap + width > bounds.Right, mouse.Y + gap + height > bounds.Bottom);
    }

    /// <summary>
    /// 尺寸胶囊输入的像素宽高 → 选区：左上角先对齐到整像素（左、上往下取整，和出图的 PixelRect 往外取整一样，不然一输入左上角就
    /// 挪一像素）、不动，往右下长、夹进 bounds（至少 1 像素）。
    /// </summary>
    public static RectD Sized(RectD rect, double width, double height, RectD bounds)
    {
        var left = Math.Floor(rect.X);
        var top = Math.Floor(rect.Y);
        return new RectD(
            left, top,
            Math.Clamp(Math.Round(width), 1, Math.Max(1, bounds.Right - left)),
            Math.Clamp(Math.Round(height), 1, Math.Max(1, bounds.Bottom - top)));
    }

    /// <summary>译文卡片的宽同选区、夹在这两个数之间（DIP，mac TranslationCard.minWidth / maxWidth）。</summary>
    public const double CardMinWidth = 240;

    public const double CardMaxWidth = 420;

    /// <summary>译文卡片的标题（也是读屏名，PLAN-v18 S7 S9）：没有放不下的段时就是「译文」。</summary>
    public static string CardTitle(int leftovers)
        => leftovers > 1 ? T("放不下的 {0} 段译文", leftovers) : leftovers == 1 ? T("放不下的译文") : T("译文");

    /// <summary>就地翻译完的顶部提示：到字号下限也放不下的段图上留着原文，译文在卡片里（mac translatedHint）。</summary>
    public static string TranslatedHint(int leftovers, bool drewAny)
        => leftovers == 0 ? T("已替换为译文") : drewAny ? T("有 {0} 段放不下，译文放在卡片里", leftovers) : T("选区太小，译文放在卡片里");

    /// <summary>
    /// 译文卡片放哪（mac cardPlacement，PLAN-v18 S7 / 拍板 B3；DIP、左上原点）：选区外、工具栏的另一侧（栏在下面挂上面、栏在上面挂下面），
    /// 离选区 10，左边和选区对齐、夹在屏内 10；那一侧放不下挂到工具栏外面（让出样式托盘 tray）；都放不下（选区差不多整屏）放进选区
    /// 左下角离边 8，压到栏（连托盘）就挪到它上面。没有工具栏（截图翻译模式）先挂上面、再挂下面。
    /// GrowsDown：卡片靠选区的是上边（从那里往下长出来）。
    /// </summary>
    public static (double X, double Y, bool GrowsDown) TranslationCard(
        double width, double height, RectD selection, RectD? toolbar, double tray, double screenWidth, double screenHeight)
    {
        const double margin = 10;
        var x = Math.Round(Math.Max(margin, Math.Min(selection.X, screenWidth - margin - width)));
        bool Fits(double y) => y >= margin && y + height <= screenHeight - margin;
        var barAbove = toolbar is { } above && above.Bottom <= selection.Y + 0.5;
        var barBelow = toolbar is { } below && below.Y >= selection.Bottom - 0.5;
        var candidates = new List<(double Y, bool GrowsDown)>
        {
            barAbove ? (selection.Bottom + margin, true) : (selection.Y - margin - height, false),
        };
        if (toolbar is { } outer && barBelow)
        {
            candidates.Add((outer.Bottom + tray + 6, true));
        }

        if (toolbar is { } upper && barAbove)
        {
            candidates.Add((upper.Y - tray - 6 - height, false));
        }

        if (toolbar is null)
        {
            candidates.Add((selection.Bottom + margin, true));
        }

        foreach (var (y, growsDown) in candidates)
        {
            if (Fits(Math.Round(y)))
            {
                return (x, Math.Round(y), growsDown);
            }
        }

        // 选区里左下角；压到栏（连托盘：栏在选区下面时托盘在栏下面，在上面 / 选区里时在栏上面）就挪到它上面；
        // 最后夹在屏内 10（贴着屏幕边的窄选区，卡片比选区宽，✕ 和拷贝不能跑到屏幕外）
        var inside = new RectD(selection.X + 8, selection.Bottom - 8 - height, width, height);
        if (toolbar is { } taken)
        {
            var occupied = new RectD(taken.X, barBelow ? taken.Y : taken.Y - tray, taken.Width, taken.Height + tray);
            if (Overlaps(inside, occupied))
            {
                inside = inside with { Y = occupied.Y - 6 - height };
            }
        }

        return (
            Math.Round(Math.Max(margin, Math.Min(inside.X, screenWidth - margin - width))),
            Math.Round(Math.Max(margin, Math.Min(inside.Y, screenHeight - margin - height))),
            false);
    }

    private static bool Overlaps(RectD a, RectD b)
        => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
}
