// 说明里写到的「设置 › …」下面排的一行小按钮（PLAN-v73 R457，照 mac SettingsPaths.swift 的 PathButtons）：ⓘ 点开的说明下面、行里的橙字下面。
// 认路径在 Core SettingsPaths；点了去哪在 SettingsWindow.OpenPath。横着排、间距 6，放不下就竖着排、间距 4。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal static partial class SettingsUi
{
    /// <summary>这段字里写到的地方，一处一颗小按钮；没写到的是 null。flyout：在 ⓘ 的说明里，先收起它再过去。</summary>
    public static FrameworkElement? PathButtons(string? text, Flyout? flyout = null)
    {
        var links = SettingsPaths.Links(text, SettingsWindow.Shown);
        if (links.Count == 0)
        {
            return null;
        }

        var row = new PathRow { HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var link in links)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            content.Children.Add(new TextBlock { Text = link.Name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            // 系统设置的带「去外面」的箭头，自己的是 ›（mac arrow.up.forward / chevron.right，次要色）
            var glyph = new FontIcon
            {
                Glyph = link.IsSystem ? Glyphs.OpenInNewWindow : Glyphs.ChevronRight,
                FontSize = 9,
                Foreground = Theme.SecondaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetAccessibilityView(glyph, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            content.Children.Add(glyph);
            var button = new Button { Content = content, Padding = new Thickness(8, 2, 8, 3), MinWidth = 0, MinHeight = 0 };
            AutomationProperties.SetName(button, link.Name);
            if (link.IsSystem)
            {
                ToolTipService.SetToolTip(button, T("打开 Windows 设置"));
                AutomationProperties.SetHelpText(button, T("打开 Windows 设置"));
            }

            button.Click += (_, _) =>
            {
                void Go() => ShellRuntime.Instance?.SettingsWindowForProbe?.OpenPath(link);
                if (flyout is null)
                {
                    Go();
                    return;
                }

                // 等它收完：开着浮层时设置窗不换页（HasOpenPopups）
                void Closed(object? sender, object args)
                {
                    flyout.Closed -= Closed;
                    Go();
                }

                flyout.Closed += Closed;
                flyout.Hide();
            };
            row.Children.Add(button);
        }

        return row;
    }

    /// <summary>ⓘ 浮层里的：说明 + 下面的按钮（mac VStack(spacing: 8)，宽 280）。</summary>
    private static StackPanel InfoBody(string text, Flyout flyout)
    {
        var body = new StackPanel { Spacing = 8, Width = 280 };
        body.Children.Add(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            FontSize = 13,
        });
        if (PathButtons(text, flyout) is { } paths)
        {
            body.Children.Add(paths);
        }

        return body;
    }

    /// <summary>一行名字那一列里，橙字下面的那排按钮跟着橙字换（没写到地方、不是橙字就收掉）。</summary>
    private static void SyncPaths(StackPanel text, string? problem)
    {
        if (text.Children.OfType<PathRow>().FirstOrDefault() is { } old)
        {
            text.Children.Remove(old);
        }

        if (PathButtons(problem) is { } paths)
        {
            // 橙字和按钮之间 4（这一列本来就隔 2）
            paths.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(paths);
        }
    }

    /// <summary>橙字下面（命令那一行是后面）的「改给这个」（PLAN-v73 R462，mac HotKeyNoteText）；null = 收掉。</summary>
    public static void SetReassign(Border card, Action? take)
    {
        if (card.Child is Grid row && row.Children.OfType<StackPanel>().FirstOrDefault(panel => panel.Name == CardTextName) is { } text)
        {
            SetReassign(text, take);
        }
    }

    public static void SetReassign(Panel text, Action? take)
    {
        if (text.Children.OfType<HyperlinkButton>().FirstOrDefault(button => button.Name == ReassignName) is { } old)
        {
            text.Children.Remove(old);
        }

        if (take is null)
        {
            return;
        }

        var button = new HyperlinkButton
        {
            Name = ReassignName,
            Content = T("改给这个"),
            FontSize = 12,
            Padding = new Thickness(0),
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            // 不拿焦点：录制框一失焦就不录了，这颗也跟着收掉（同录制框里的 ⓧ）；键盘按 Enter
            IsTabStop = false,
            AllowFocusOnInteraction = false,
        };
        ToolTipService.SetToolTip(button, T("清掉原来的，把这个组合设给这一个（Enter）"));
        button.Click += (_, _) => take();
        if (text is Grid)
        {
            Grid.SetColumn(button, 1);
            button.Margin = new Thickness(8, 0, 0, 0);
        }

        text.Children.Add(button);
    }

    private const string ReassignName = "Reassign";
}

/// <summary>横着排得下就一行（间距 6），排不下整个竖着排（间距 4）——mac 的 ViewThatFits。</summary>
internal sealed partial class PathRow : Panel
{
    private const double Across = 6;
    private const double Down = 4;

    private bool _stacked;

    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size available)
    {
        double across = 0, tallest = 0, down = 0, widest = 0;
        foreach (var child in Children)
        {
            child.Measure(available);
            var size = child.DesiredSize;
            across += size.Width + Across;
            down += size.Height + Down;
            tallest = Math.Max(tallest, size.Height);
            widest = Math.Max(widest, size.Width);
        }

        across = Math.Max(0, across - Across);
        _stacked = across > available.Width;
        return _stacked ? new Windows.Foundation.Size(widest, Math.Max(0, down - Down)) : new Windows.Foundation.Size(across, tallest);
    }

    protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size final)
    {
        double at = 0;
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            child.Arrange(_stacked ? new Windows.Foundation.Rect(0, at, size.Width, size.Height) : new Windows.Foundation.Rect(at, 0, size.Width, size.Height));
            at += _stacked ? size.Height + Down : size.Width + Across;
        }

        return final;
    }
}
