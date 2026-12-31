// 截图页里的翻译、识字要跟着这一次截图走的东西（PLAN-v64，mac RegionSelector.translateTarget）：几块屏的遮罩共用一份。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class ScreenshotSession
{
    /// <summary>截图翻译译成什么语言（null = 自动）：开始时照翻译浮窗上选的，在截图页里换了只管这一次截图，不改设置。</summary>
    internal Lang? TranslateTarget { get; set; } = Langs.FromCode(SettingsService.Current.TranslateTarget);
}
