// 启动器路径模式的行里能点的小块（PLAN-v69，照 mac LauncherPanelView 的 PathCrumbs / PathButton，06eba2ab）：
// - LauncherPathButton：面包屑的一截、进文件夹的箭头、隐藏项的眼睛。平时次要色，悬停铺 Fill.Hover（圆角 control）、字变主色，easeOut 0.10。
//   不拿焦点（键盘一直在搜索框），点、双击都不落到后面的行上。
// - LauncherCrumbs：第一行的面包屑。点哪一截就去哪一级，截与截之间一个小箭头；最后一截（semibold、不能点）是现在这个文件夹。
//   放不下从前面一截一截地省，头上换成「…」，点它去省掉的最后一级；还放不下就截最后一截的字。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal sealed partial class LauncherPathButton : Button
{
    private readonly Border _hover;
    private readonly TextBlock? _text;
    private readonly FontIcon? _icon;

    /// <summary>一截字（面包屑）。name：悬停提示和读屏的名字。</summary>
    public LauncherPathButton(string text, string name, Action action)
        : this(new TextBlock
        {
            Text = text,
            FontSize = Theme.FontSize("Kitty.FontSize.Subtitle"),
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center,
        }, null, name, action)
    {
    }

    /// <summary>一个图标（箭头、眼睛），宽 28。</summary>
    public LauncherPathButton(string glyph, double size, bool bold, string name, Action action)
        : this(null, new FontIcon
        {
            Glyph = glyph,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Width = 28,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        }, name, action)
    {
    }

    private LauncherPathButton(TextBlock? text, FontIcon? icon, string name, Action action)
    {
        _text = text;
        _icon = icon;
        _hover = new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Fill.Hover", Color.FromArgb(10, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        ElementCompositionPreview.GetElementVisual(_hover).Opacity = 0f;
        var clear = new SolidColorBrush(Colors.Transparent);
        var host = new Grid { Height = 24, Background = clear, Children = { _hover, (FrameworkElement?)text ?? icon! } };
        Content = host;
        Padding = new Thickness(0);
        MinWidth = 0;
        MinHeight = 0;
        BorderThickness = new Thickness(0);
        Background = clear;
        VerticalAlignment = VerticalAlignment.Center;
        // 键盘一直在搜索框：点它不挪焦点，也不进 Tab 顺序
        IsTabStop = false;
        AllowFocusOnInteraction = false;
        // 系统按钮自己的悬停、按下底不要（mac plain 按钮），底由 _hover 淡
        foreach (var key in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" })
        {
            Resources[key] = clear;
        }

        Paint(hovered: false);
        SetHelp(name);
        Click += (_, _) => action();
        PointerEntered += (_, _) => Paint(hovered: true);
        PointerExited += (_, _) => Paint(hovered: false);
        PointerCanceled += (_, _) => Paint(hovered: false);
        // 点它不是点这一行：不选中、连点两下不打开（第一下可能已经换了一批结果）
        Tapped += (_, args) => args.Handled = true;
        DoubleTapped += (_, args) => args.Handled = true;
    }

    /// <summary>直接摆上一个图标（换之前先回到原来那只）。</summary>
    public void ShowGlyph(string glyph)
    {
        if (_icon is not null)
        {
            _icon.Glyph = glyph;
        }
    }

    /// <summary>换图标（眼睛睁开 / 划掉，mac contentTransition(.symbolEffect(.replace))）。</summary>
    public void SwapGlyph(string glyph)
    {
        if (_icon is not null)
        {
            Motion.SwapGlyph(_icon, glyph);
        }
    }

    public void SetHelp(string name)
    {
        ToolTipService.SetToolTip(this, name);
        AutomationProperties.SetName(this, name);
    }

    private void Paint(bool hovered)
    {
        Motion.Hover(_hover, hovered);
        var brush = hovered ? Theme.PrimaryText() : Theme.SecondaryText();
        if (_text is not null)
        {
            _text.Foreground = brush;
        }
        else
        {
            _icon!.Foreground = brush;
        }
    }
}

internal sealed partial class LauncherCrumbs : Panel
{
    /// <summary>第 0 个是省略号那一截，后面一截一个（各自带着后面的小箭头），最后一个是现在这个文件夹。</summary>
    private readonly TextBlock _current;

    private readonly LauncherPathButton _ellipsis;
    private readonly IReadOnlyList<PathBrowse.Crumb> _crumbs;

    /// <summary>从前面省掉了几截（量的时候定）。</summary>
    private int _skipped;

    public LauncherCrumbs(IReadOnlyList<PathBrowse.Crumb> crumbs, Action<string> go)
    {
        _crumbs = crumbs;
        _ellipsis = new LauncherPathButton("…", "…", () => go(crumbs[Math.Max(0, _skipped - 1)].Query));
        Children.Add(Step(_ellipsis));
        for (var index = 0; index < crumbs.Count - 1; index++)
        {
            var crumb = crumbs[index];
            Children.Add(Step(new LauncherPathButton(crumb.Name, Help(index), () => go(crumb.Query))));
        }

        _current = new TextBlock
        {
            Text = crumbs.Count > 0 ? crumbs[^1].Name : string.Empty,
            FontSize = Theme.FontSize("Kitty.FontSize.RowTitle"),
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(5, 0, 5, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetItemStatus(_current, T("当前文件夹"));
        Children.Add(_current);
        // 每一截的悬停底左右各多 5：字还是和下面各行的标题对齐（mac .padding(.leading, -5)）
        Margin = new Thickness(-5, 0, 0, 0);
        VerticalAlignment = VerticalAlignment.Center;
    }

    /// <summary>一截的悬停提示：点了去哪；上一级那一截写「返回」和它的键（mac crumb 的 help）。</summary>
    private string Help(int index)
        => index == _crumbs.Count - 2 ? T("返回「{0}」（Ctrl+↑）", _crumbs[index].Name) : _crumbs[index].Query;

    private static StackPanel Step(LauncherPathButton button) => new()
    {
        Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            button,
            new FontIcon
            {
                Glyph = Glyphs.ChevronRight,
                FontSize = 9,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TertiaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            },
        },
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        var infinite = new Size(double.PositiveInfinity, availableSize.Height);
        foreach (var child in Children)
        {
            child.Measure(infinite);
        }

        var steps = Children.Count - 2;
        var width = _current.DesiredSize.Width + Children.Skip(1).Take(steps).Sum(child => child.DesiredSize.Width);
        _skipped = 0;
        while (_skipped < steps && width + (_skipped > 0 ? Children[0].DesiredSize.Width : 0) > availableSize.Width)
        {
            width -= Children[1 + _skipped].DesiredSize.Width;
            _skipped++;
        }

        if (_skipped > 0)
        {
            width += Children[0].DesiredSize.Width;
            _ellipsis.SetHelp(Help(_skipped - 1));
        }

        if (width > availableSize.Width)
        {
            // 只剩现在这一截还放不下：截它的字
            var rest = Math.Max(0, availableSize.Width - (width - _current.DesiredSize.Width));
            _current.Measure(new Size(rest, availableSize.Height));
            width = availableSize.Width;
        }

        return new Size(width, Children.Max(child => child.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0.0;
        for (var index = 0; index < Children.Count; index++)
        {
            var child = Children[index];
            var hidden = index == 0 ? _skipped == 0 : index <= _skipped;
            var size = child.DesiredSize;
            // 省掉的摆到外面去（列表自己裁）：这里不能改 Visibility，会再排一遍
            child.Arrange(new Rect(hidden ? -10_000 : x, 0, size.Width, finalSize.Height));
            if (!hidden)
            {
                x += size.Width;
            }
        }

        return finalSize;
    }
}
