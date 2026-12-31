// 长截图面板上长图的高度读数（照 mac ScrollCapture.swift 的 HeightReadingView）：上面 22 号半粗的高度数字，下面一行
// 11 号「像素高 · 宽 N」（mac 10），居中。数字变了整串交叉淡过去（mac contentTransition(.opacity) + Motion.snap 的 0.16 秒，
// 写明故意不逐位滚），等宽数字（位数不变时不左右晃）：两块字叠着轮流用，新的淡入、旧的同时淡出，Composition 做，不占主线程。
// 第一次显示、系统关了动画效果（同 mac 减弱动态效果）时直接换。读屏读一整句（两块字和说明那行都不进读屏树）。
using System.Globalization;
using KittyTools.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class ScrollHeightReading : StackPanel
{
    /// <summary>淡过去多久（mac Motion.snap 的时长）。</summary>
    private const double FadeSeconds = 0.16;

    private readonly TextBlock _caption = new()
    {
        FontSize = 11,
        Foreground = new SolidColorBrush(Theme.Shot.HudTertiaryLabel),
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    /// <summary>现在露着的那块字，和正在淡出（或者早淡没了）的上一块。</summary>
    private TextBlock _number = Number();
    private TextBlock _previous = Number();

    /// <summary>现在显示的高；−1 = 还没显示过。</summary>
    private int _height = -1;

    /// <summary>上一次开始淡的时刻（Environment.TickCount64）。</summary>
    private long _fadedAt;

    public ScrollHeightReading()
    {
        Orientation = Orientation.Vertical;
        HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetAccessibilityView(_caption, AccessibilityView.Raw);
        Children.Add(new Grid { Children = { _previous, _number } });
        Children.Add(_caption);
    }

    /// <summary>长图现在多宽、多高（像素）：说明那行直接换，高度数字整串淡过去。</summary>
    public void Show(int width, int height)
    {
        var widthText = width.ToString(CultureInfo.InvariantCulture);
        var heightText = height.ToString(CultureInfo.InvariantCulture);
        _caption.Text = T("像素高 · 宽 {0}", widthText);
        AutomationProperties.SetName(this, T("已拼 {0} 像素高，宽 {1}", heightText, widthText));
        if (height == _height)
        {
            return;
        }

        // 上一次还没淡完又变了（手动滚得快时几十毫秒一个数）：只换字、接着淡，次次从头淡的话一直到不了实的
        var now = Environment.TickCount64;
        var fades = _height >= 0 && !Motion.Reduced && now - _fadedAt >= FadeSeconds * 1000;
        _height = height;
        if (fades)
        {
            _fadedAt = now;
            (_number, _previous) = (_previous, _number);
            Motion.FadeIn(_number, FadeSeconds);
            Motion.Fade(_previous, 0, FadeSeconds);
        }

        _number.Text = heightText;
    }

    private static TextBlock Number()
    {
        var number = new TextBlock
        {
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(number, FontNumeralAlignment.Tabular);
        AutomationProperties.SetAccessibilityView(number, AccessibilityView.Raw);
        return number;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
