// 窗口切换器（插件，PLAN-v55）的排法（纯函数，配单测 WindowSwitcherTests，期望值照 mac）：照 mac DockPreview/DockPreviewLayout.swift
// 的 plan（程序坞在下面那一支）和 WindowSwitcher.swift 的 plan / grid / iconPlan / titlePlan 逐行搬。单位是 DIP，和 mac 的点一一对应。
// - 缩略图：高 H、宽按窗口比例夹在 80…260（跟着 H 等比缩）；自动从 200 起、一排放不下一点点缩到 90 再换行，小中大就用 100 / 140 / 200；
//   几档都一样：排满这块屏还放不下就接着缩，最矮 60，再放不下的不列（也选不到）。
// - 有没列出来的（三种样式都是）：最底下留一行写「还有 N 扇没列出来」，N 在 SwitcherPlan.Hidden（0.9.0，mac HiddenNote）。
// - 图标：一格 = 图标 + 四周 8；自动从 96 起、一排放不下缩到 48 再换行；排满屏接着缩到 32。
// - 标题：一行 = 小图标 + 标题，一列排满另起一列。
// 和 mac 不一样的两个数：标题那一行 16 高（mac 15）、图标样式底下那一行 24（mac 19）——Windows 的 12 / 14 号字要这么高才不切。
// Arrange 是这边加的：mac 交给 SwiftUI 居中，这里自己算每一格在面板里的位置（活缩略图是另外的小窗，要和格子对得一丝不差）。
namespace KittyTools.Core;

/// <summary>一个框多大（DIP）。</summary>
public readonly record struct SwitcherBox(double Width, double Height);

/// <summary>一排（标题列表是一列）里的那几张：[Start, End)。</summary>
public readonly record struct SwitcherLine(int Start, int End)
{
    public int Count => End - Start;
}

/// <summary>
/// 排好的样子。Thumbs：列出来的每一格（缩略图样式是缩略图的框，别的是整格）；排满这块屏还放不下时比窗口少，多的不列，
/// Hidden 是少列了几扇。Content 是格子那一块，Panel 是整个面板（Hidden 不是 0 时连最底下 NoteHeight 那一行）。
/// </summary>
public sealed record SwitcherPlan(
    IReadOnlyList<SwitcherBox> Thumbs, IReadOnlyList<SwitcherLine> Lines, SwitcherBox Content, SwitcherBox Panel, int Hidden = 0);

/// <summary>摆出来：面板多大、每一格（连四周）在面板里的哪（原点 = 面板左上）。</summary>
public sealed record SwitcherArrangement(double Width, double Height, IReadOnlyList<RectD> Cells);

public static class SwitcherLayout
{
    /// <summary>缩略图宽的上下限是按这个高给的（ThumbMinWidth / ThumbMaxWidth 跟着高等比缩）。</summary>
    public const double ThumbHeight = 140;

    public const double ThumbMinWidth = 80;
    public const double ThumbMaxWidth = 260;

    /// <summary>自动：一排放不下最多缩到这么矮，再放不下就换行。</summary>
    public const double AutoFloor = 90;

    /// <summary>几档都一样：排满屏还放不下，最矮缩到这。</summary>
    public const double FixedFloor = 60;

    /// <summary>面板四周。</summary>
    public const double Padding = 10;

    /// <summary>顶上一行：选中那扇的图标 + 程序名；搜着时换成搜索框。</summary>
    public const double Header = 26;

    /// <summary>一张卡片四周（选中的底就是这么大）。</summary>
    public const double CardPadding = 6;

    public const double TitleGap = 4;
    public const double TitleHeight = 16;

    /// <summary>格子之间、排和排之间。</summary>
    public const double Spacing = 4;

    public const double IconPadding = 8;

    /// <summary>图标样式最下面写选中那扇标题的那一行（连上面的缝）。</summary>
    public const double IconFooter = TitleGap + 20;

    public const double IconFloor = 32;

    /// <summary>排不下时最底下「还有 N 扇没列出来」那一行（mac noteHeight）。</summary>
    public const double NoteHeight = 20;

    /// <summary>搜着时面板至少这么宽；一个都没对上时那一行多高。</summary>
    public const double SearchMinWidth = 360;

    public const double EmptyHeight = 28;

    /// <summary>面板最多占工作区的多宽、多高。</summary>
    public const double WidthShare = 0.9;

    public const double HeightShare = 0.8;

    private static double Rounded(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>n 个一样长的排一起多长。</summary>
    private static double Span(int count, double length) => (count * length) + (Spacing * Math.Max(count - 1, 0));

    // ---- 各档多大

    /// <summary>缩略图从多高起排。</summary>
    public static double Height(this SwitcherSize size) => size switch
    {
        SwitcherSize.Small => 100,
        SwitcherSize.Medium => 140,
        _ => 200,
    };

    public static double IconSide(this SwitcherSize size) => size switch
    {
        SwitcherSize.Small => 48,
        SwitcherSize.Medium => 64,
        _ => 96,
    };

    /// <summary>标题列表：行首图标多大（自动同中）。</summary>
    public static double TitleIcon(this SwitcherSize size) => size switch
    {
        SwitcherSize.Small => 16,
        SwitcherSize.Large => 28,
        _ => 20,
    };

    public static double RowWidth(this SwitcherSize size) => size switch
    {
        SwitcherSize.Small => 340,
        SwitcherSize.Large => 540,
        _ => 420,
    };

    // ---- 缩略图

    /// <summary>一张缩略图的框：高 height，宽按窗口比例夹在上下限里（跟着 height 等比缩）。</summary>
    public static SwitcherBox Thumb(SwitcherBox window, double height)
    {
        var scale = height / ThumbHeight;
        var ratio = window.Height > 0 ? window.Width / window.Height : 1;
        return new(Rounded(Math.Min(Math.Max(height * ratio, ThumbMinWidth * scale), ThumbMaxWidth * scale)), height);
    }

    /// <summary>一张卡片：缩略图 + 标题 + 四周。</summary>
    public static SwitcherBox Card(SwitcherBox thumb)
        => new(thumb.Width + (CardPadding * 2), thumb.Height + TitleGap + TitleHeight + (CardPadding * 2));

    /// <summary>窗口的画面按比例缩进 box 里、居中（夹过上下限的框和窗口比例不一样）；角标、圆钮都挂在它身上。</summary>
    public static RectD Fitted(SwitcherBox window, SwitcherBox box)
    {
        if (window.Width <= 0 || window.Height <= 0)
        {
            return new(0, 0, box.Width, box.Height);
        }

        var scale = Math.Min(box.Width / window.Width, box.Height / window.Height);
        var width = window.Width * scale;
        var height = window.Height * scale;
        return new((box.Width - width) / 2, (box.Height - height) / 2, width, height);
    }

    /// <summary>along、across：面板最多多宽、多高。</summary>
    public static SwitcherPlan Plan(IReadOnlyList<SwitcherBox> windows, SwitcherSize size, double along, double across)
    {
        var start = size.Height();
        // 自动：一排放不下先缩到 AutoFloor 再换行；定的：就用那个高换行
        var plan = Rows(windows, along, across, start, size == SwitcherSize.Auto ? AutoFloor : start);
        // 都一样：排满屏还放不下就接着缩，直到全列下或到 FixedFloor（自动停在 90 会比「小」列得还少）
        var height = plan.Thumbs.Count > 0 ? plan.Thumbs[0].Height : start;
        while (plan.Thumbs.Count < windows.Count && height > FixedFloor)
        {
            height = Math.Max(height - 4, FixedFloor);
            plan = Rows(windows, along, across, height, height);
        }

        return plan;
    }

    /// <summary>notes：给最底下「还有 N 扇」留一行。先不留着排，有没列出来的再留出来排一遍。</summary>
    // ponytail: 正好只差这一行高时会少列一排（同 mac）
    private static SwitcherPlan Rows(
        IReadOnlyList<SwitcherBox> windows, double along, double across, double tallest, double minimum, bool notes = false)
    {
        const double chrome = Padding * 2;
        var note = notes ? NoteHeight : 0;
        var height = tallest;
        var thumbs = windows.Select(window => Thumb(window, height)).ToList();
        // 一排：缩略图一点点缩，放得下为止（到下限就不缩了）
        while (height > minimum && Length(thumbs, 0, thumbs.Count) + chrome > along)
        {
            height -= 1;
            thumbs = windows.Select(window => Thumb(window, height)).ToList();
        }

        // 还放不下就换行（一张也放不下的也自己占一排）
        var room = Math.Max(along - chrome, 0);
        var lines = new List<SwitcherLine>();
        var start = 0;
        for (var index = 1; index < thumbs.Count; index++)
        {
            if (Length(thumbs, start, index + 1) > room)
            {
                lines.Add(new(start, index));
                start = index;
            }
        }

        if (thumbs.Count > 0)
        {
            lines.Add(new(start, thumbs.Count));
        }

        // 往下排满了：后面几排不列
        var card = Card(new(0, height)).Height;
        while (lines.Count > 1 && Span(lines.Count, card) + chrome + Header + note > across)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        var hidden = thumbs.Count - (lines.Count == 0 ? 0 : lines[^1].End);
        if (hidden > 0 && !notes)
        {
            return Rows(windows, along, across, tallest, minimum, notes: true);
        }

        var content = lines.Count == 0
            ? default
            : new SwitcherBox(lines.Max(line => Length(thumbs, line.Start, line.End)), Span(lines.Count, card));
        return new(
            thumbs.Take(lines.Count == 0 ? 0 : lines[^1].End).ToList(), lines, content,
            new(content.Width + chrome, content.Height + Header + chrome + note), hidden);
    }

    /// <summary>[start, end) 这几张卡片排一排多长。</summary>
    private static double Length(IReadOnlyList<SwitcherBox> thumbs, int start, int end)
    {
        var length = Spacing * Math.Max(end - start - 1, 0);
        for (var index = start; index < end; index++)
        {
            length += Card(thumbs[index]).Width;
        }

        return length;
    }

    // ---- 图标、标题

    /// <summary>
    /// 一样大的格子排成几排（vertical：排成几列，标题列表），一条排满了另起一条、排满这块屏还放不下的不列。
    /// cell 是一格连四周的大小，chrome 是面板上不放格子的那部分（四周、顶上那一行、底下那一行）。
    /// </summary>
    public static SwitcherPlan Grid(int count, SwitcherBox cell, double along, double across, SwitcherBox chrome, bool vertical)
    {
        static int Fit(double room, double length) => Math.Max((int)Math.Floor((room + Spacing) / (length + Spacing)), 1);

        var roomWidth = along - chrome.Width;
        var roomHeight = across - chrome.Height;
        // 一条放几格、最多几条
        var per = vertical ? Fit(roomHeight, cell.Height) : Fit(roomWidth, cell.Width);
        var most = vertical ? Fit(roomWidth, cell.Width) : Fit(roomHeight, cell.Height);
        var shown = Math.Min(count, per * most);
        var lines = new List<SwitcherLine>();
        for (var start = 0; start < shown; start += per)
        {
            lines.Add(new(start, Math.Min(start + per, shown)));
        }

        var longest = Math.Min(shown, per);
        var content = vertical
            ? new SwitcherBox(Span(lines.Count, cell.Width), Span(longest, cell.Height))
            : new SwitcherBox(Span(longest, cell.Width), Span(lines.Count, cell.Height));
        return new(
            Enumerable.Repeat(cell, shown).ToList(), lines, content,
            new(content.Width + chrome.Width, content.Height + chrome.Height), count - shown);
    }

    /// <summary>排不下时给最底下「还有 N 扇」留一行，再排一遍（缩略图那种 Rows 自己做）。plan 收的是那一行多高。</summary>
    private static SwitcherPlan NotingHidden(Func<double, SwitcherPlan> plan)
    {
        var first = plan(0);
        return first.Hidden == 0 ? first : plan(NoteHeight);
    }

    /// <summary>图标样式。</summary>
    public static SwitcherPlan IconPlan(int count, SwitcherSize size, double along, double across)
    {
        SwitcherPlan At(double side)
        {
            var cell = side + (IconPadding * 2);
            return NotingHidden(note => Grid(
                count, new(cell, cell), along, across, new(Padding * 2, (Padding * 2) + Header + IconFooter + note), vertical: false));
        }

        var side = size.IconSide();
        var plan = At(side);
        if (size == SwitcherSize.Auto)
        {
            while (side > SwitcherSize.Small.IconSide() && plan.Lines.Count > 1)
            {
                side -= 4;
                plan = At(side);
            }
        }

        while (plan.Thumbs.Count < count && side > IconFloor)
        {
            side = Math.Max(side - 4, IconFloor);
            plan = At(side);
        }

        return plan;
    }

    /// <summary>标题列表：行高 = 图标 + 10，宽不超过能用的。</summary>
    public static SwitcherPlan TitlePlan(int count, SwitcherSize size, double along, double across)
    {
        var cell = new SwitcherBox(Math.Min(size.RowWidth(), along - (Padding * 2)), size.TitleIcon() + 10);
        return NotingHidden(note => Grid(count, cell, along, across, new(Padding * 2, (Padding * 2) + note), vertical: true));
    }

    /// <summary>按样式排。</summary>
    public static SwitcherPlan Plan(IReadOnlyList<SwitcherBox> windows, SwitcherOptions options, double along, double across) => options.Look switch
    {
        SwitcherLook.Icons => IconPlan(windows.Count, options.Size, along, across),
        SwitcherLook.Titles => TitlePlan(windows.Count, options.Size, along, across),
        _ => Plan(windows, options.Size, along, across),
    };

    // ---- 摆

    /// <summary>
    /// 摆出来：一排排居中往下排（标题列表一列列往右排）。搜着时面板至少 SearchMinWidth 宽，标题列表多出搜索框那一行；
    /// 一扇都没有时多一行说明（mac relayout）。
    /// </summary>
    public static SwitcherArrangement Arrange(SwitcherPlan plan, SwitcherLook look, bool searching)
    {
        var width = plan.Panel.Width;
        var height = plan.Panel.Height;
        if (searching)
        {
            width = Math.Max(width, SearchMinWidth);
            height += look == SwitcherLook.Titles ? Header : 0;
        }

        if (plan.Thumbs.Count == 0)
        {
            height += EmptyHeight;
        }

        var top = Padding + (look == SwitcherLook.Titles && !searching ? 0 : Header);
        var cells = new List<RectD>(plan.Thumbs.Count);
        if (look == SwitcherLook.Titles)
        {
            var x = (width - plan.Content.Width) / 2;
            foreach (var line in plan.Lines)
            {
                var y = top;
                for (var index = line.Start; index < line.End; index++)
                {
                    var cell = plan.Thumbs[index];
                    cells.Add(new(x, y, cell.Width, cell.Height));
                    y += cell.Height + Spacing;
                }

                x += plan.Thumbs[line.Start].Width + Spacing;
            }

            return new(width, height, cells);
        }

        foreach (var line in plan.Lines)
        {
            var row = plan.Thumbs.Skip(line.Start).Take(line.Count).Select(thumb => look == SwitcherLook.Thumbnails ? Card(thumb) : thumb).ToList();
            var x = (width - row.Sum(cell => cell.Width) - (Spacing * (row.Count - 1))) / 2;
            foreach (var cell in row)
            {
                cells.Add(new(x, top, cell.Width, cell.Height));
                x += cell.Width + Spacing;
            }

            top += row[0].Height + Spacing;
        }

        return new(width, height, cells);
    }

    /// <summary>↑↓：挪到上一排 / 下一排同一个位置（那一排短就停在它最后一张）；到头不动。</summary>
    public static int Vertical(int index, int delta, IReadOnlyList<SwitcherLine> lines)
    {
        for (var line = 0; line < lines.Count; line++)
        {
            if (index < lines[line].Start || index >= lines[line].End)
            {
                continue;
            }

            var next = line + delta;
            return next < 0 || next >= lines.Count
                ? index
                : Math.Min(lines[next].Start + index - lines[line].Start, lines[next].End - 1);
        }

        return index;
    }
}
