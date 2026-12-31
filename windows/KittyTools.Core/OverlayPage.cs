// 截图页里就地翻译的几条小规则（PLAN-v64，mac SelectionView+Output.swift / SelectionView+Toolbar.swift / RegionSelector.cropRect，2026-12-30；
// 纯函数配单测）：打码框在交出去的那块图里是哪、翻好的一段在屏幕上是哪、点中了哪一段、翻完顶上说什么、语言菜单头一屏列哪几种。
// 屏幕那边是物理像素、左上原点（标注、选区都是），图那边是像素、左下原点（盖回那一套的几何）。
namespace KittyTools.Core;

public static class OverlayPage
{
    /// <summary>译文卡片最窄多少（DIP，mac TranslationCard.minWidth：多了一颗「语言和服务」，240 放不下五颗钮和标题）。</summary>
    public const double CardMinWidth = 280;

    /// <summary>这条标注把底下的字整个盖住的地方（打码、不透明的矩形和椭圆）：截图翻译不认、不发出去、不往里排译文（mac Annotation.cover）。</summary>
    public static RectD? Cover(Annotation annotation) => annotation.Kind switch
    {
        AnnotationKind.Mosaic => annotation.Rect,
        AnnotationKind.Rectangle or AnnotationKind.Ellipse when annotation.Style.Option == 2 => annotation.Rect,
        _ => null,
    };

    /// <summary>屏幕上盖着字的一块 → 截下来那块图里的像素；不在选区里的没有，跨出去的截到图里。</summary>
    public static OverlayRect? Covered(RectD cover, RectD selection)
    {
        var inside = RectD.FromLtrb(
            Math.Max(cover.X, selection.X), Math.Max(cover.Y, selection.Y),
            Math.Min(cover.Right, selection.Right), Math.Min(cover.Bottom, selection.Bottom));
        return inside.Width > 0 && inside.Height > 0
            ? new OverlayRect(inside.X - selection.X, selection.Bottom - inside.Bottom, inside.Width, inside.Height)
            : null;
    }

    /// <summary>上面那个倒过来：图里的一段在屏幕上是哪一块。</summary>
    public static RectD OnScreen(OverlayRect area, RectD selection)
        => new(selection.X + area.MinX, selection.Bottom - area.MaxY, area.Width, area.Height);

    /// <summary>点在翻好的哪一段上：叠着的取小的那块；一段都没点中是 null。</summary>
    public static int? BlockAt(IReadOnlyList<RectD> areas, PointD point)
    {
        int? hit = null;
        for (var index = 0; index < areas.Count; index++)
        {
            if (areas[index].Contains(point) &&
                (hit is not { } old || areas[index].Width * areas[index].Height < areas[old].Width * areas[old].Height))
            {
                hit = index;
            }
        }

        return hit;
    }

    /// <summary>就地翻译完的顶部提示：到字号下限也放不下的段图上留着原文、译文在卡片里；没翻成的几段也留着原文，再点一次能重翻。</summary>
    public static List<string> Hints(int leftovers, int failed, bool drewAny)
    {
        var hints = new List<string>();
        if (failed > 0)
        {
            hints.Add(T("有 {0} 段没翻成，点「翻译」再试一次", failed));
        }

        if (leftovers > 0)
        {
            hints.Add(drewAny ? T("有 {0} 段放不下，译文放在卡片里", leftovers) : T("选区太小，译文放在卡片里"));
        }

        return hints.Count > 0 ? hints : new List<string> { T("已替换为译文"), T("点一段看原文") };
    }

    /// <summary>语言菜单头一屏列哪几种：第一、第二语言，常用的几种，和现在选着的；别的在「更多…」里。</summary>
    public static List<Lang> Languages(Lang? current, Lang first, Lang second)
    {
        var listed = new List<Lang> { first, second, Lang.ZhHans, Lang.En, Lang.Ja, Lang.Ko, Lang.Fr, Lang.De, Lang.Es, Lang.Ru };
        if (current is { } chosen)
        {
            listed.Add(chosen);
        }

        return listed.Distinct().ToList();
    }
}
