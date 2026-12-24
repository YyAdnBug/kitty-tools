// 浮起的菜单（Ctrl+K 操作、Tab 筛选、收藏夹列表，App 的 ClipPalette）滚动区的高（纯函数 + 单测，照 mac ActionMenu.height）。
namespace KittyTools.Core;

public static class PaletteLayout
{
    public const double RowHeight = 28;

    /// <summary>节和节之间那条发丝线，连上下各 4 的空。</summary>
    public const double LineHeight = 9;

    /// <summary>最多露出 8.5 行（看得出下面还有）。</summary>
    public const double MaxHeight = RowHeight * 8.5;

    /// <summary>
    /// 行和分节线一行行累加（空菜单一行）；放不下时截在某一行的一半——直接按 8.5 行截的话，有分节线时可能正好截在行缝上，看不出能滚。
    /// sections：每一行是第几节。header：在子列表里，顶上的「‹ 标题」和它下面的线另占地方，滚动区少给 1.5 行，整个菜单不比第一级高。
    /// </summary>
    public static double Height(IReadOnlyList<int> sections, bool header = false)
    {
        var limit = header ? MaxHeight - RowHeight * 1.5 : MaxHeight;
        double y = 0;
        double previousTop = 0;
        for (var index = 0; index < sections.Count; index++)
        {
            if (index > 0 && sections[index - 1] != sections[index])
            {
                y += LineHeight;
            }

            if (y + RowHeight > limit)
            {
                return y + RowHeight / 2 <= limit ? y + RowHeight / 2 : previousTop + RowHeight / 2;
            }

            previousTop = y;
            y += RowHeight;
        }

        return Math.Max(y, RowHeight);
    }
}
