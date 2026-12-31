// 截图里的识字、截图翻译在第六十四版（PLAN-v64，mac 0.12.1）新加的设置。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 截图翻译盖回原图先用哪家服务（服务的 id，mac translateOverlayService，跟着同步）：null = 按设置里的列表顺序。只在截图页里换
    /// （翻译旁的 ▾、译文卡片上的地球）；停用了、删掉了就当没选过。
    /// </summary>
    public string? TranslateOverlayService { get; set; }
}
