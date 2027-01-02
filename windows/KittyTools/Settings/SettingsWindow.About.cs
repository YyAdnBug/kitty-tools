// 设置 › 关于 里 PLAN-v58 加的几块（照 mac AboutTab.swift）：链接第二排「查看日志」「导出诊断包…」（日志方案 C1）、最底下的「开源许可」（PLAN-v76）。
// 页的主体在 SettingsWindow.cs 的 BuildAbout。
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>链接第二排：看日志、导出诊断包（每个操作一行，出了问题导出来发给我们）。</summary>
    private static StackPanel LogLinks()
    {
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center };
        var logs = new HyperlinkButton { Content = T("查看日志") };
        ToolTipService.SetToolTip(logs, T("每个操作一行：只有发生了什么和数字，不含你的内容"));
        logs.Click += (_, _) => LogWindow.ShowWindow();
        links.Children.Add(logs);
        var export = new HyperlinkButton { Content = T("导出诊断包…") };
        ToolTipService.SetToolTip(export, T("日志、环境信息和闪退摘要打成一个 zip，存到桌面"));
        export.Click += (_, _) => _ = Diagnostics.ExportAsync();
        links.Children.Add(export);
        PressLinks(links);
        return links;
    }

    /// <summary>两排链接（mac .settingsText）：看着没有内边距，字和字之间就是那 16；按下时字底下深一块。</summary>
    private static void PressLinks(StackPanel links)
    {
        foreach (var link in links.Children.OfType<HyperlinkButton>())
        {
            SettingsUi.PressText(link);
        }
    }

    /// <summary>
    /// 页底的「开源许可」（mac AboutTab.licenses，2027-01-01：原来一行一条出处）：打开随包的 Resources\open-source-licenses.txt——用到的开源代码、
    /// 素材和组件，连同许可原文。加了新的就往那个文件里加一段（许可原文一个字不少），只借思路、没抄代码的不列。
    /// </summary>
    private static HyperlinkButton LicensesLink()
    {
        var link = new HyperlinkButton
        {
            Content = T("开源许可"),
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            HorizontalAlignment = HorizontalAlignment.Left,
            // 左边和更新日志对齐
            Margin = new Thickness(16, 4, 16, 0),
        };
        SettingsUi.PressText(link);
        link.Click += (_, _) => LauncherOpeners.Start(Path.Combine(AppContext.BaseDirectory, "Resources", "open-source-licenses.txt"));
        return link;
    }
}
