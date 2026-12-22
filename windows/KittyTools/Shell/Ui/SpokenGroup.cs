// 只给读屏念的一组（mac 的 accessibilityElement(children:) + accessibilityLabel）：主界面的「常用」和每一组的组名、引导里的大键帽和
// 每一行快捷键、插件介绍页「已授权」那个勾。Grid、Border 自己不进读屏树，名字设在它们上面念不到（设置 › 资源管理器右键 的菜单预览
// 踩过，ExplorerPreviewBox）；这一层有自己的读屏对象，名字、状态挂在它上面。
// 里面的照样一个个念（mac .contain）；要整块合成一个念的（mac .combine），东西放好之后调一次 Combine。
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SpokenGroup : Grid
{
    /// <summary>里面的都不单独念，只念这一层的名字和状态。</summary>
    public void Combine()
    {
        foreach (var child in Children)
        {
            Silence(child);
        }
    }

    /// <summary>这一块（连里面的）读屏都跳过：Raw 不往下传，每个元素各自标。</summary>
    public static void Silence(UIElement element)
    {
        AutomationProperties.SetAccessibilityView(element, AccessibilityView.Raw);
        switch (element)
        {
            case Panel panel:
                foreach (var child in panel.Children)
                {
                    Silence(child);
                }

                break;
            case Border { Child: { } inner }:
                Silence(inner);
                break;
            case Viewbox { Child: { } scaled }:
                Silence(scaled);
                break;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SpokenGroupPeer(this);
}

/// <summary>SpokenGroup 的读屏对象：「组」，焦点进到里面时念一次它的名字。</summary>
internal sealed partial class SpokenGroupPeer(SpokenGroup owner) : FrameworkElementAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
}
