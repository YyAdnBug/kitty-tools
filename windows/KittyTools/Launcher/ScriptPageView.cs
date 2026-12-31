// 启动器里脚本的一整页（PLAN-v41 复查 MD:74，照 mac LauncherPanelView 的 ScriptPageView）：列表原地换成它，高 320（不含搜索线和底栏）。
// 左右 16、上下 12，一列间距 10：标题 14 medium + 一行 12 号次要小字（看全文：脚本的路径；输出：「正在运行… 已 12 秒」「运行完了」「没有跑成」）、
// 可选的一句提示（看全文：橙色「从网上下载的…」；输出：没跑成的那一句红字）、可选的一句橙色限制（看不见的字、只显示了前 10 万字），
// 下面是等宽 12 号的正文（行距 +2、能选、能滚，底是悬停色、圆角 10、内边距 10）；输出认终端颜色，原来在底部就跟着新的底部走。
// 焦点一直在搜索框：↑↓ 一小段（48）、PageUp / PageDown 一屏（留 24 接上），由面板转进来。
using KittyTools.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class ScriptPageView : Grid
{
    /// <summary>输出页最多显示这么多字（mac outputDisplayLimit）：粘贴、复制的是全部。</summary>
    private const int DisplayLimit = 100_000;

    private readonly TextBlock _title;
    private readonly TextBlock _subtitle;
    private readonly TextBlock _note;
    private readonly TextBlock _warning;
    private readonly ScrollViewer _scroller;
    private readonly RichTextBlock _body;
    private readonly DispatcherQueueTimer _clock;
    private ScriptPage? _page;

    /// <summary>现在装着的是看全文（true）还是全部输出（false）；空着是 null。</summary>
    public bool? IsReview => _page?.IsReview;

    public ScriptPageView()
    {
        Height = LauncherListLayout.PageHeight;
        Padding = new Thickness(16, 12, 16, 12);
        RowSpacing = 10;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _title = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.RowTitle"),
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        _subtitle = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        var heading = new StackPanel { Spacing = 2 };
        heading.Children.Add(_title);
        heading.Children.Add(_subtitle);
        Children.Add(heading);

        _note = Line();
        SetRow(_note, 1);
        Children.Add(_note);
        _warning = Line();
        _warning.Foreground = Theme.Caution();
        SetRow(_warning, 2);
        Children.Add(_warning);

        _body = new RichTextBlock
        {
            IsTextSelectionEnabled = true,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            LineHeight = 16,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(10),
        };
        _scroller = new ScrollViewer
        {
            Content = _body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            IsTabStop = false,
        };
        var well = new Border
        {
            CornerRadius = new CornerRadius(LauncherListLayout.HighlightRadius),
            Background = Theme.Brush("Kitty.Fill.Hover", Color.FromArgb(10, 0, 0, 0)),
            Child = _scroller,
        };
        SetRow(well, 3);
        Children.Add(well);

        // 跑着时小字的「已 N 秒」一秒换一次；收起（Visibility 收掉）时停
        _clock = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(1);
        _clock.Tick += (_, _) => UpdateSubtitle();
    }

    /// <summary>换上这一页 / 这一页长了：正文原来在底部（差 4 以内）就跟到新的底部（输出页）。</summary>
    public void Show(ScriptPage page)
    {
        var atBottom = _scroller.ScrollableHeight - _scroller.VerticalOffset <= 4;
        var samePage = ReferenceEquals(_page, page);
        _page = page;
        _title.Text = page.Script.Title;
        UpdateSubtitle();
        if (page.IsReview)
        {
            SetLine(_note, T("这个脚本是从网上下载的（{0}）。看过、确认没问题再运行；运行后以后不再问", page.Script.FileName));
            _note.Foreground = Theme.Caution();
            SetLine(_warning, page.Problem ??
                (page.Blocked ? T("里面有看不见的字（标成 ⟦U+…⟧）：显示出来的和真会跑的不一样，不能运行。用编辑器删掉它们再试") : null));
            // 读不出来的：上面一行橙字写原因，正文空着
            var waiting = page.Problem is null ? T("正在读取…") : string.Empty;
            SetBody(page.Text, waiting, styled: false);
            AutomationProperties.SetName(_scroller, page.Text is null ? page.Problem ?? waiting : T("脚本全文"));
        }
        else
        {
            SetLine(_note, page.Failure);
            _note.Foreground = Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28));
            var raw = page.Raw.ToString();
            var cut = raw.Length > DisplayLimit;
            SetLine(_warning, cut ? T("只显示了前 10 万字；粘贴、复制的是全部。") : null);
            var placeholder = page.IsRunning ? T("正在运行…") : T("（没有输出）");
            SetBody(raw.Length == 0 ? null : cut ? raw[..DisplayLimit] : raw, placeholder, styled: true);
            AutomationProperties.SetName(_scroller, raw.Length == 0 ? placeholder : T("脚本输出"));
        }

        if (!samePage)
        {
            // 只 ChangeView(0) 会漏：先是一行「正在读取…」、正文后到，滚动区又滚回上一次停的地方（ScrollHome 文件头）
            Ui.ScrollHome.Reset(_scroller);
        }
        else if (!page.IsReview && atBottom)
        {
            _scroller.UpdateLayout();
            _scroller.ChangeView(null, _scroller.ScrollableHeight, null, disableAnimation: true);
        }

        if (page is { IsReview: false, IsRunning: true })
        {
            _clock.Start();
        }
        else
        {
            _clock.Stop();
        }
    }

    public void Hide()
    {
        _clock.Stop();
        _page = null;
    }

    /// <summary>±1 一小段（48），±2 一屏（留 24 接上）；同 mac move(_:)。</summary>
    public void Scroll(int step)
    {
        var page = Math.Max(_scroller.ViewportHeight - 24, 48);
        var delta = (Math.Abs(step) == 1 ? 48 : page) * Math.Sign(step);
        // easeOut 0.15（mac Style.Curve.scroll）；减弱动画时瞬时
        Motion.ScrollBy(_scroller, delta);
    }

    private void UpdateSubtitle()
    {
        if (_page is not { } page)
        {
            return;
        }

        if (page.IsReview)
        {
            _subtitle.Text = LauncherText.MiddleEllipsis(page.Script.Path);
            return;
        }

        if (page.IsRunning)
        {
            var seconds = (int)Math.Max(0, (Environment.TickCount64 - page.ShownAt) / 1000);
            _subtitle.Text = T("正在运行…") + " " + (seconds < 60 ? T("已 {0} 秒", seconds) : T("已 {0} 分 {1} 秒", seconds / 60, seconds % 60));
            return;
        }

        _subtitle.Text = page.Failure is null ? T("运行完了") : T("没有跑成");
    }

    private void SetBody(string? text, string placeholder, bool styled)
    {
        var paragraph = new Paragraph();
        if (text is null)
        {
            paragraph.Inlines.Add(new Run { Text = placeholder, Foreground = Theme.SecondaryText() });
        }
        else if (!styled)
        {
            paragraph.Inlines.Add(new Run { Text = text });
        }
        else
        {
            // 认终端颜色（Core ScriptTerminal）
            foreach (var span in ScriptTerminal.Spans(text))
            {
                var run = new Run { Text = span.Text };
                if (span.Pen.Foreground is { } color)
                {
                    run.Foreground = new SolidColorBrush(TerminalColor(color, span.Pen.Dim));
                }

                if (span.Pen.Bold)
                {
                    run.FontWeight = FontWeights.Bold;
                }

                if (span.Pen.Italic)
                {
                    run.FontStyle = Windows.UI.Text.FontStyle.Italic;
                }

                if (span.Pen.Underline || span.Pen.Strike)
                {
                    run.TextDecorations = (span.Pen.Underline ? Windows.UI.Text.TextDecorations.Underline : 0) |
                                          (span.Pen.Strike ? Windows.UI.Text.TextDecorations.Strikethrough : 0);
                }

                paragraph.Inlines.Add(run);
            }
        }

        _body.Blocks.Clear();
        _body.Blocks.Add(paragraph);
    }

    private static TextBlock Line() => new()
    {
        FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed,
    };

    private static void SetLine(TextBlock line, string? text)
    {
        line.Text = text ?? string.Empty;
        line.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// 终端颜色：0–15 按深浅色调过（黑、白换成文字的主次色；黄色在浅色里压暗，不然白底上看不清），16–255 照 xterm，24 位照给的。
    /// </summary>
    private static Color TerminalColor(int color, bool dim)
    {
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        int rgb;
        if ((color & TerminalPen.RgbFlag) != 0)
        {
            rgb = color & 0xFFFFFF;
        }
        else if (color < 16)
        {
            int[] lightPalette = { 0x1A1A1A, 0xC42B1C, 0x0F7B0F, 0x8A6A00, 0x0063B1, 0x881798, 0x00788A, 0x606060,
                                   0x606060, 0xE81123, 0x16C60C, 0x9D7B00, 0x3B78FF, 0xB4009E, 0x00A3B4, 0x1A1A1A };
            int[] darkPalette = { 0xFFFFFF, 0xFF6B6B, 0x6CCB5F, 0xF9F1A5, 0x6CB8FF, 0xD670D6, 0x61D6D6, 0xBEBEBE,
                                  0x9E9E9E, 0xFF8A8A, 0x8BE38B, 0xFFF59D, 0x8EC9FF, 0xE59BE5, 0x8AE6E6, 0xFFFFFF };
            rgb = (dark ? darkPalette : lightPalette)[color];
        }
        else
        {
            rgb = ScriptTerminal.PaletteRgb(color);
        }

        return Color.FromArgb(dim ? (byte)160 : (byte)255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }
}
