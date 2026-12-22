// 空状态（PLAN-v7 §2.2；PLAN-v47 照 mac EmptyState 改了字号）：符号 28、标题 16 semibold、说明 14，间距 8。
// 两种：Create 带符号（搜不到、出错、关着、没授权）；WithCat 是「这里还没有东西」——不画符号，探头猫静静趴在这块地方的底边
// （mac 界面做减法 C2：剪贴板、收藏夹、翻译、翻译历史、截图历史、便签）。启动器的空结果是一行字（有意的紧凑写法），不用它。
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools.Ui;

internal static class EmptyState
{
    public static StackPanel Create(string glyph, string title, string detail)
    {
        var panel = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(24),
        };
        panel.Children.Add(new FontIcon
        {
            Glyph = glyph,
            FontSize = 28,
            Foreground = Theme.TertiaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.Size.Title,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        });
        if (!string.IsNullOrWhiteSpace(detail))
        {
            panel.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = Theme.Size.Body,
                Foreground = Theme.SecondaryText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        AutomationProperties.SetName(panel, $"{title}，{detail}");
        return panel;
    }

    /// <summary>猫的宽（mac EmptyState.catWidth）。</summary>
    private const double CatWidth = 72;

    /// <summary>
    /// 「这里还没有东西」：字在猫上面剩下的地方里居中，72 宽的猫静静趴在底边——框沿对着这块地方的底（底栏的发丝线），爪子搭到线下面。
    /// 所以给它的地方要铺满、底边不能留白，外面也别裁（爪子露出去约 4）。content 是标题下面的东西（一句说明、键帽、文字按钮），没有给 null；
    /// 字号自己按 Theme.Size.Body 给。返回的整块要让它撑满（默认就是 Stretch）。
    /// </summary>
    public static Grid WithCat(string title, UIElement? content)
    {
        var edge = PeekingCat.EdgeFor(CatWidth);
        var texts = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24, 24, 24, edge),
        };
        texts.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.Size.Title,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        if (content is not null)
        {
            texts.Children.Add(content);
        }

        var cat = new PeekingCat(CatWidth, still: true).View;
        cat.HorizontalAlignment = HorizontalAlignment.Center;
        cat.VerticalAlignment = VerticalAlignment.Bottom;
        // 整只猫往下挪出爪子那一截：框沿正好落在底边上
        cat.Margin = new Thickness(0, 0, 0, edge - PeekingCat.HeightFor(CatWidth));
        var host = new Grid();
        host.Children.Add(texts);
        host.Children.Add(cat);
        return host;
    }

    /// <summary>同上，标题下面一句说明（空串就不写）。</summary>
    public static Grid WithCat(string title, string detail)
    {
        TextBlock? line = string.IsNullOrWhiteSpace(detail) ? null : new TextBlock
        {
            Text = detail,
            FontSize = Theme.Size.Body,
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        var host = WithCat(title, line);
        AutomationProperties.SetName(host, line is null ? title : $"{title}，{detail}");
        return host;
    }
}
