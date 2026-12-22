// 设置 › 关于 里 PLAN-v58 加的几块（照 mac AboutTab.swift，日志方案 C1）：链接第二排「查看日志」「导出诊断包…」。页的主体在 SettingsWindow.cs 的 BuildAbout。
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
        return links;
    }
}
