// 大键帽（mac OnboardingView 的 BigKey）：引导第一屏请他按的那几个键、插件介绍页的图（PluginPicture）共用。
// 白底、发丝边，底下再垫一块往下 3 的发丝线色，像真的键有厚度。只是画，读屏由外面那一块念整个组合。
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class BigKey
{
    /// <summary>字 28、左右 16、最小 72 × 72、圆角 16（mac 同）。</summary>
    public static FrameworkElement Create(string text)
    {
        var hairline = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        var key = new Grid();
        key.Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = hairline, Margin = new Thickness(0, 3, 0, -3) });
        var label = new TextBlock
        {
            Text = text,
            FontSize = Theme.Size.Figure,
            FontWeight = FontWeights.Medium,
            Foreground = Theme.PrimaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(label, AccessibilityView.Raw);
        key.Children.Add(new Border
        {
            MinWidth = 72,
            MinHeight = 72,
            Padding = new Thickness(16, 0, 16, 0),
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Theme.CardColor()),
            BorderBrush = hairline,
            BorderThickness = new Thickness(1),
            Child = label,
        });
        return key;
    }

    /// <summary>「Ctrl+Alt+K」拆成一排大键帽，间距 10（连按两下的是两个一样的）。</summary>
    public static StackPanel Row(string shortcut)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var key in shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            row.Children.Add(Create(key));
        }

        return row;
    }
}
