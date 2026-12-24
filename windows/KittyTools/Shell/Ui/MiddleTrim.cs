// 放不下时从中间截（mac truncationMode(.middle)）：文件名、路径、色值、网址两头都留着，扩展名看得见。WinUI 的 TextTrimming 只会截末尾，
// 所以排好版以后按那一格实际多宽，挑放得下的最长一截（Core LauncherText.MiddleEllipsis）；宽度变了再挑一次。
using KittyTools.Core;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace KittyTools.Ui;

internal static class MiddleTrim
{
    /// <summary>
    /// 这段字放不下就从中间截；几行看 MaxLines（没设 = 一行）。它得撑满那一格（HorizontalAlignment 是默认的 Stretch），宽度才不跟着字变；
    /// TextTrimming 留着当退路。读屏照旧念全。
    /// </summary>
    public static TextBlock Attach(TextBlock block)
    {
        var text = block.Text;
        AutomationProperties.SetName(block, text);
        block.SizeChanged += (_, args) =>
        {
            if (args.NewSize.Width > 0 && args.NewSize.Width != args.PreviousSize.Width)
            {
                block.Text = Fit(block, text, args.NewSize.Width);
            }
        };
        return block;
    }

    internal static string Fit(TextBlock block, string text, double width)
    {
        // 另拿一个不在界面上的来量，字体照抄；量不出来（0）当放得下
        var probe = new TextBlock
        {
            FontFamily = block.FontFamily,
            FontSize = block.FontSize,
            FontWeight = block.FontWeight,
            TextWrapping = block.TextWrapping,
        };
        return LauncherText.MiddleEllipsis(text, candidate =>
        {
            probe.Text = candidate;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var line = probe.DesiredSize;
            if (line.Width <= width || block.MaxLines < 2)
            {
                return line.Width <= width;
            }

            probe.Measure(new Size(width, double.PositiveInfinity));
            return probe.DesiredSize.Height <= block.MaxLines * line.Height + 1;
        });
    }
}
