// input 块（PLAN-v74）这一轮新加的设置行：一行一个方法，由 settings 块放进各页（PLAN-v62 §3 第 6 条、PLAN-v74 §3.9）。行为在 SmoothScroll/。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>
    /// 放在：平滑滚动 › 滚动 › 「平滑程度」上面（mac SmoothScrollTab 的「滚动模式」）。changed：选了以后把「平滑程度」的小字按 SmoothGlideHint 重写。
    /// 平滑程度是 0 时整行灰着：滑块的回调里照新值 SettingsUi.SetEnabled(这张卡, value > 0)。「恢复默认」多管这一项（默认 classic）。
    /// </summary>
    private Border AddScrollModeRow(Action changed)
    {
        var settings = SettingsService.Current;
        var card = AddCombo(T("滚动模式"), T("柔和更平缓，但没经典跟手"), new[] { T("经典"), T("柔和") },
            (int)ScrollSmoothing.ParseMode(settings.SmoothScrollMode), index =>
            {
                settings.SmoothScrollMode = ScrollSmoothing.ModeValue(index == 1 ? ScrollMode.Soft : ScrollMode.Classic);
                SettingsService.Save();
                changed();
            });
        SettingsUi.SetEnabled(card, settings.SmoothScrollStrength > 0);
        Anchor("smoothScroll.mode", card);
        return card;
    }

    /// <summary>放在：平滑滚动 › 修饰键 › 「按住 Win 时」下面（mac 的「按住 ⌘ 时」）。这一组的 ⓘ 换成 ScrollModifiersInfo()。</summary>
    private Border AddScrollZoomRow()
    {
        var settings = SettingsService.Current;
        var card = AddCombo(T("按住 Ctrl 时"), string.Empty, new[] { T("交给程序（缩放这类）"), T("平滑缩放") },
            settings.SmoothScrollCommandZooms ? 1 : 0, index =>
            {
                settings.SmoothScrollCommandZooms = index == 1;
                SettingsService.Save();
            });
        Anchor("smoothScroll.commandKey", card);
        return card;
    }

    /// <summary>「修饰键」那一组的 ⓘ：Ctrl 能选了，原来那句「这两个不能改」不对了。</summary>
    private static string ScrollModifiersInfo()
        => T("按住修饰键拨滚轮时：Shift 照样平滑，左右滚由程序自己做（浏览器、Office、资源管理器都认），这个不能改。Ctrl 选了平滑缩放之后，一格拆成几十小步发给程序，往前拨是放大：地图、设计工具、看图这类跟着连续变，浏览器的整页缩放照旧一档一档。哪个程序缩放得太快，把它加进下面停用的名单，或者换回交给程序。");

    /// <summary>「快速拨时滚得更远」的小字（mac 0.12.1 换的说法：连着快拨几下会越滚越远）。</summary>
    private static string ScrollAccelerationHint() => T("连着快拨几下会越滚越远；关掉后每一格一样远");

    /// <summary>「平滑程度」的小字：拨一格大约滑几秒，跟着模式和距离变（代替只看平滑程度的 StrengthHint）。</summary>
    private static string SmoothGlideHint(Settings settings)
        => settings.SmoothScrollStrength > 0
            ? T("拨一格约滑 {0} 秒，越往右越久", SmoothScrollHost.ReadSettings(settings).PreviewSeconds().ToString("0.0", L10n.Culture))
            : T("拉到最左：不平滑，只按下面的开关反向");
}
