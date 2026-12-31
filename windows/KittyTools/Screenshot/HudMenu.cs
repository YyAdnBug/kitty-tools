// 截图里的 HUD 弹出菜单（PLAN-v50，mac EditorToolbar.swift 的 HUDMenu / HUDMenuRow）：存储、识字、翻译的 ▾，比例，字号，工具栏钮上右键改快捷键，
// 选字时右键，贴进哪个 App；长图标注窗口的存储 ▾、字号也用它。「更多样式」的滑杆（StylePanel）装在同一个壳里。
// 和工具栏同一套深色材质和描边：圆角 10，一行高 28，开在按钮下方 6（放不下翻到上方，
// SelectionChrome.Menu），从按钮正中那一点放大出来，收起直接没。松手才算点中，先收起再做。
// 同时只开一个、什么时候该先收它，由开它的窗口管（遮罩是 SelectionOverlayWindow.Menu.cs）。
// 不抢焦点：打着字时开它（选字号），输入框照旧拿着键盘。读屏念成一组按钮，组名是 Label，勾着的那项念「已选中」。
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class HudMenu : Grid
{
    /// <summary>一行：标题、点了做什么、右边的键（空 = 没有）、左边打没打勾、标题前面 16 见方的图标（没有就不留地方）。</summary>
    internal sealed record Entry(string Title, Action Run, string Key = "", bool Checked = false, Image? Icon = null);

    private readonly Action _dismissed;
    private readonly FrameworkElement _content;
    private Canvas? _host;

    // 行离外沿 4：外圈 0.5 + 内圈 HudStrokeWidth + 剩下的
    public HudMenu(string label, IReadOnlyList<Entry> entries, Action dismissed)
        : this(label, new StackPanel(), 3.5 - Theme.Shot.HudStrokeWidth, dismissed)
    {
        var checks = entries.Any(entry => entry.Checked);
        var rows = (StackPanel)_content;
        foreach (var entry in entries)
        {
            var row = Row(entry, checks);
            row.Click += (_, _) =>
            {
                Dismiss();
                entry.Run();
            };
            rows.Children.Add(row);
        }
    }

    /// <summary>空的一块，里面摆 content（「更多样式」的滑杆）；padding 是内圈描边里面还留多少。</summary>
    public HudMenu(string label, FrameworkElement content, double padding, Action dismissed)
    {
        Label = label;
        _content = content;
        _dismissed = dismissed;
        RequestedTheme = ElementTheme.Dark;
        CornerRadius = new CornerRadius(10);
        BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline);
        BorderThickness = new Thickness(0.5);
        Children.Add(new Border
        {
            CornerRadius = new CornerRadius(9.5),
            Background = SelectionOverlayWindow.HudMaterial(),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Padding = new Thickness(padding),
            Child = content,
        });
        AutomationProperties.SetName(this, label);
        // 工具栏 10、样式托盘 11、译文卡片都在它下面
        Canvas.SetZIndex(this, 30);
    }

    /// <summary>组名：开着的是不是同一个菜单也按它认。</summary>
    public string Label { get; }

    /// <summary>占着的地方（host 的坐标，DIP）。</summary>
    public RectD Frame { get; private set; }

    /// <summary>底下的影子（开着它的窗口画在画布上）：跟着一起长出来，收起时一起拿掉。</summary>
    public BarShade Shade { get; } = new(0.94, 0, MotionCurves.Of(MotionCurve.Snap)!.Value, 0);

    /// <summary>再按一下会自己收起它的那一块（开它的 ▾、数字钮），和认的是左键还是右键：按在这里不先收，留给那颗钮。</summary>
    public RectD Owner { get; set; }

    public bool ByRightClick { get; init; }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    /// <summary>开在 anchor（按钮，host 的坐标）旁边；width、height 是 host 的大小。</summary>
    public void Show(Canvas host, RectD anchor, double width, double height)
    {
        _host = host;
        host.Children.Add(this);
        Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = DesiredSize;
        var (x, y, below) = SelectionChrome.Menu(anchor, size.Width, size.Height, width, height);
        Canvas.SetLeft(this, x);
        Canvas.SetTop(this, y);
        Frame = new RectD(x, y, size.Width, size.Height);
        Shade.Rects.Add(Frame);
        Shade.Grow(size.Width <= 0 ? 0 : Math.Clamp(anchor.MidX - x, 0, size.Width) / size.Width, below);
        if (!Motion.Reduced)
        {
            // ponytail: 合并 calm 那一块以后换成 Motion.Grow（同样是从锚点放大 + 淡入）
            var visual = ElementCompositionPreview.GetElementVisual(this);
            visual.CenterPoint = new Vector3((float)Math.Clamp(anchor.MidX - x, 0, size.Width), below ? 0 : (float)size.Height, 0);
            visual.Scale = new Vector3(0.94f, 0.94f, 1);
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, Vector3.One, MotionCurves.Of(MotionCurve.Snap)!.Value));
            Motion.FadeIn(this, MotionCurves.FadeInSeconds);
        }

        // 系统关了动画效果：当场出现，连淡入都没有（mac 的 snap 减弱时不做动画，HUDMenu.show）
    }

    public void Dismiss()
    {
        if (_host is not { } host)
        {
            return;
        }

        _host = null;
        host.Children.Remove(this);
        _dismissed();
    }

    /// <summary>一行（mac HUDMenuRow）：左右 9，勾占 14（菜单里有勾才留），图标 16 占 22，标题 13，右边隔 18 是键帽；悬停一块圆角 6 的淡底。最窄 130。</summary>
    private static Button Row(Entry entry, bool checks)
    {
        var content = new Grid { VerticalAlignment = VerticalAlignment.Center };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(checks ? 14 : 0) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (entry.Checked)
        {
            content.Children.Add(new FontIcon
            {
                Glyph = Glyphs.Check,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Theme.Shot.Accent),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var title = new TextBlock
        {
            Text = entry.Title,
            FontSize = 13,
            Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 1);
        content.Children.Add(title);
        if (entry.Icon is { } icon)
        {
            title.Margin = new Thickness(22, 0, 0, 0);
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(icon, 1);
            content.Children.Add(icon);
        }

        if (entry.Key.Length > 0)
        {
            var cap = new Border
            {
                Height = 18,
                Padding = new Thickness(5, 0, 5, 0),
                Margin = new Thickness(18, 0, 0, 0),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Theme.Shot.ChipFill),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = entry.Key,
                    FontSize = 11,
                    FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                    Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Grid.SetColumn(cap, 2);
            content.Children.Add(cap);
        }

        var clear = new SolidColorBrush(Colors.Transparent);
        var hover = new SolidColorBrush(SelectionOverlayWindow.HoverFill);
        var button = new Button
        {
            Content = content,
            Height = 28,
            MinWidth = 130,
            MinHeight = 0,
            Padding = new Thickness(9, 0, 9, 0),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(0),
            Background = clear,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            AllowFocusOnInteraction = false,
            IsTabStop = false,
        };
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = hover;
        button.Resources["ButtonBorderBrushPointerOver"] = clear;
        button.Resources["ButtonBorderBrushPressed"] = clear;
        SelectionOverlayWindow.HoverFade(button, 0);
        AutomationProperties.SetName(button, entry.Title);
        AutomationProperties.SetHelpText(button, entry.Key);
        AutomationProperties.SetItemStatus(button, entry.Checked ? T("已选中") : string.Empty);
        return button;
    }
}
