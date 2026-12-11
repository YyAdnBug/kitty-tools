// 一个翻译服务的结果卡（照 mac ProviderCardView，PLAN-v9-translate 8c）：标题行 18 = 服务方块 18 + 服务名 12 semibold（去掉「（免费）」
// 这种括号）+ 大模型的模型名 11 tertiary，右边一组图标：朗读（开关）、复制（Ctrl+N，复制后换对勾）、重新翻译、收起 / 展开（按服务记住）；
// 每格 20 × 18、间距 4、平时 0.45 透明。正文：等待是两根骨架条 + 扫光（模型在思考时上面多一行「思考中」）；生成中新字直接出现、末尾一根
// 光标；截断的照常显示、下面一行说明；出错只显示错误行（配置问题橙色钥匙 + 「打开设置」直达这个服务，网络 / 服务问题红色三角 + 「重试」，
// 只有这一家启用时再给「换一个免费服务」（PLAN-v29 T4），自建 AI 另给「打开设置」），整张卡染橙 / 红。
// 大模型生成中边框上一段强调色光绕行（2.4 s 一圈，同一条描边上叠几层虚线、合成器上动），完成时整圈闪一下；
// 复制时整卡闪一下；折叠着（= 不自动翻译，PLAN-v22）不画彗星、不闪完成那一圈。换状态时正文淡变 0.18 s；重新翻译时骨架先撑到上次正文的高。正文最多 8 行，再长在卡里滚（不做上下渐隐，见构造函数里的说明）。
// 大模型的结果有 Markdown 时按 Markdown 显示（Core 的 InlineMarkdown：行内记号 + 标题、列表、引用、代码块）。
// 单词卡（大模型单词模式、有道词典，PLAN-v14 V5 V6）：右上角的喇叭只读第一行释义；第一行整行是「美 /…/ 英 /…/」时换成一行
// 「美 /rʌn/ 🔊  英 /rʌn/ 🔊」，小喇叭放那个口音的真人发音（Speech.ToggleWord），正文从第二行起。
using System.Numerics;
using System.Text.RegularExpressions;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class TranslateCardView
{
    /// <summary>正文最多几行，再长就在卡里滚。</summary>
    public const int BodyLines = 8;

    /// <summary>彗星：描边粗细、一圈几秒；亮度曲线拆成几层、一圈取几个关键帧（Core 的 CometPath）。</summary>
    private const float CometThickness = 1.5f;
    private const double CometLap = 2.4;
    private const int CometKeyframes = 64;
    private static readonly CometPath.Layer[] CometLayers = CometPath.Layers(16);

    private const double SideInset = 12;
    private const double IconSlot = 18;

    private readonly TranslateServiceConfig _service;
    private readonly Action _retry;
    private readonly Action _copy;
    private readonly Action _toggleCollapse;
    private readonly Action _openSettings;

    /// <summary>错误卡的「换一个免费服务」（PLAN-v29 T4）：浮窗每次 Update 给，不给就是 null、不画。</summary>
    private Action? _useFree;

    private readonly Border _card;
    private readonly Grid _host;
    private readonly StackPanel _actions;
    private readonly Grid _body;
    private readonly ScrollViewer _scroll;
    private readonly RichTextBlock _text;
    private readonly Paragraph _paragraph = new();
    private readonly Border _cursor;
    private readonly StackPanel _textPanel;
    private readonly StackPanel _phonetics;
    private readonly StackPanel _truncated;
    private readonly Grid _failure;
    private readonly StackPanel _skeleton;
    private readonly TextBlock _thinking;

    /// <summary>展开着却没翻（折叠状态从别处改过来的，正常点开会马上开跑）：说一句，不画骨架（骨架会一直在，PLAN-v22 C4）。</summary>
    private readonly TextBlock _idleHint;
    private readonly List<Border> _bands = new();
    private readonly Border _copyFlash;

    private ContainerVisual? _effects;
    private ShapeVisual? _comet;
    private ShapeVisual? _doneFlash;
    private CompositionRoundedRectangleGeometry? _cometGeometry;
    private CompositionRoundedRectangleGeometry? _flashGeometry;

    /// <summary>彗星这一圈的周长（DIP）：卡片长高时变，跟着重排虚线。</summary>
    private float _cometPerimeter;

    /// <summary>光头的方向（圈，0 = 正上方）和那一刻：卡片长高要重排关键帧时从这里接着转，不跳回起点。
    /// 起始 0.17 圈 = mac 角向渐变没转时光头的方向（3 点钟起顺时针 0.92 圈）。</summary>
    private double _cometTurn = 0.17;
    private long _cometSince;

    private TranslateCard? _last;
    private string _textKey = string.Empty;
    private int _phase = -1;
    private double _fontScale = 1;
    private bool _collapsed;
    private bool _copied;
    private bool _cometOn;
    private bool _shimmering;
    private bool _blinking;
    private double _settledHeight;
    private Lang? _language;
    private bool _wordStyle;
    private string? _pronounce;
    private string _phoneticKey = string.Empty;
    private IReadOnlyList<Phonetic> _shownPhonetics = System.Array.Empty<Phonetic>();

    public TranslateCardView(
        TranslateServiceConfig service, Action retry, Action copy, Action toggleCollapse, Action openSettings)
    {
        _service = service;
        _retry = retry;
        _copy = copy;
        _toggleCollapse = toggleCollapse;
        _openSettings = openSettings;

        // ---- 标题行
        var name = new TextBlock
        {
            Text = DisplayName(service.Name),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Opacity = 0.85,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var titles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(name);
        if (ModelName(service) is { Length: > 0 } model)
        {
            titles.Children.Add(new TextBlock
            {
                Text = model,
                FontSize = 11,
                Foreground = Theme.TertiaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0),
            });
        }

        _actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Opacity = 0.45,
            Margin = new Thickness(0, 0, -2, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var header = new Grid { ColumnSpacing = 8, Height = 18, Margin = new Thickness(SideInset, 0, SideInset, 0) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var tile = ServiceTile.Create(service, 18);
        Grid.SetColumn(titles, 1);
        Grid.SetColumn(_actions, 2);
        header.Children.Add(tile);
        header.Children.Add(titles);
        header.Children.Add(_actions);

        // ---- 正文：文字（生成中末尾一根光标）、截断说明、错误行、骨架
        _text = new RichTextBlock
        {
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
        };
        _text.Blocks.Add(_paragraph);
        _cursor = new Border
        {
            Width = 2,
            CornerRadius = new CornerRadius(1),
            Background = new SolidColorBrush(Theme.AccentColor),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        var textLayer = new Grid();
        textLayer.Children.Add(_text);
        textLayer.Children.Add(_cursor);
        _truncated = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Visibility = Visibility.Collapsed };
        _truncated.Children.Add(new FontIcon { Glyph = Glyphs.Warning, FontSize = 11, Width = IconSlot, Foreground = Theme.SecondaryText() });
        _truncated.Children.Add(new TextBlock
        {
            Text = T("只翻了前一部分：超出这个服务单次输出上限"),
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        _textPanel = new StackPanel { Spacing = 6, Padding = new Thickness(SideInset, 0, SideInset, 0) };
        _phonetics = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Visibility = Visibility.Collapsed };
        _textPanel.Children.Add(_phonetics);
        _textPanel.Children.Add(textLayer);
        _textPanel.Children.Add(_truncated);
        _scroll = new ScrollViewer
        {
            Content = _textPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            IsTabStop = false,
        };
        // 不做上下渐隐（2026-10-29 用户反馈：以前盖在两头的卡底色渐变在半透明的窗口上对不上色，看着像两道阴影）。
        // mac 是透明度遮罩；WinUI 3 没有 OpacityMask，要做得把正文渲成合成表面再套 CompositionMaskBrush，先不做。

        _failure = new Grid { ColumnSpacing = 8, Padding = new Thickness(SideInset, 0, SideInset, 0), Visibility = Visibility.Collapsed };
        _failure.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(IconSlot) });
        _failure.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _failure.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _thinking = new TextBlock
        {
            Text = T("思考中"),
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Foreground = Theme.SecondaryText(),
            Visibility = Visibility.Collapsed,
        };
        _skeleton = new StackPanel { Spacing = 4, Padding = new Thickness(SideInset, 2, SideInset, 2), Visibility = Visibility.Collapsed };
        _skeleton.Children.Add(_thinking);
        var bars = new StackPanel { Spacing = 6 };
        foreach (var share in new[] { 0.94, 0.58 })
        {
            bars.Children.Add(SkeletonBar(share));
        }

        _skeleton.Children.Add(bars);
        _idleHint = new TextBlock
        {
            Text = T("折叠着时没有翻译，点右上角的重新翻译"),
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            Padding = new Thickness(SideInset, 0, SideInset, 0),
            Visibility = Visibility.Collapsed,
        };

        _body = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        _body.Children.Add(_scroll);
        _body.Children.Add(_failure);
        _body.Children.Add(_skeleton);
        _body.Children.Add(_idleHint);

        var stack = new StackPanel();
        stack.Children.Add(header);
        stack.Children.Add(_body);
        _card = new Border
        {
            Style = Theme.Style("Kitty.CardStyle"),
            Padding = new Thickness(0, 7, 0, 8),
            Child = stack,
        };
        _copyFlash = new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = new SolidColorBrush(Theme.AccentColor),
            Opacity = 0,
            IsHitTestVisible = false,
        };
        _host = new Grid();
        _host.Children.Add(_card);
        _host.Children.Add(_copyFlash);
        _host.SizeChanged += (_, args) => SizeEffects(args.NewSize);
        AutomationProperties.SetName(_host, TranslateKinds.DisplayName(service.Name));
    }

    public FrameworkElement Root => _host;

    public string ServiceId => _service.Id;

    /// <summary>
    /// 卡片标题的短名字（mac shortName）：「智谱 GLM（免费）」这类默认名去掉括号里的说明；没改过名的内置服务按界面语言翻
    /// （先去掉说明再翻：英文「Zhipu GLM」，PLAN-v37 C），改过名的是用户写的，原样去掉末尾的说明。
    /// </summary>
    public static string DisplayName(string name)
    {
        var shortName = TrailingNote().Replace(name, string.Empty);
        return TranslateKinds.DisplayName(name) == name ? shortName : T(shortName);
    }

    /// <summary>大模型的服务名后面写模型（智谱写回落后的那个）；别的服务没有。</summary>
    private static string? ModelName(TranslateServiceConfig service) => service.Kind switch
    {
        TranslateKinds.Zhipu => TranslatePresets.ZhipuModel(service.Model),
        TranslateKinds.Bilibili => BiliIndexProvider.Model(service.Model),
        TranslateKinds.Ai => service.Model?.Trim(),
        _ => null,
    };

    /// <summary>流式的服务（大模型：智谱、哔哩哔哩 Index、AI）：彗星边框、完成闪一下、Markdown、单词模式和讲解都只给它们。</summary>
    private bool IsStreaming => IsStreamingKind(_service.Kind);

    public static bool IsStreamingKind(string kind) => kind is TranslateKinds.Zhipu or TranslateKinds.Bilibili or TranslateKinds.Ai;

    private double FontSize => 15 * _fontScale;

    private double LineHeight => Math.Round(22 * _fontScale);

    private double BodyCap => BodyLines * LineHeight;

    /// <param name="wordStyle">单词卡：喇叭只读释义（V5）。</param>
    /// <param name="pronounce">单词卡第一行是读音时，小喇叭念的英文词（V6）；不是英文词时 null。</param>
    /// <param name="useFree">错误卡上的「换一个免费服务」（PLAN-v29 T4）；null = 不给。</param>
    public void Update(
        TranslateCard card, int index, double fontScale, bool collapsed, bool copied, Lang? language,
        bool wordStyle = false, string? pronounce = null, Action? useFree = null)
    {
        var previous = _last?.State;
        _last = card;
        _useFree = useFree;
        _language = language;
        _wordStyle = wordStyle;
        _pronounce = pronounce;
        var styleChanged = Math.Abs(fontScale - _fontScale) > 0.001;
        _fontScale = fontScale;
        _text.FontSize = FontSize;
        _text.LineHeight = LineHeight;
        _scroll.MaxHeight = BodyCap;
        if (styleChanged)
        {
            _textKey = string.Empty;
        }

        if (collapsed != _collapsed)
        {
            _collapsed = collapsed;
            _body.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            _card.Padding = new Thickness(0, 7, 0, collapsed ? 7 : 8);
        }

        var pending = card.State is CardState.Waiting or CardState.Running;
        var hasText = card.Text.Length > 0;
        var markdown = card.State == CardState.Done && IsStreaming && InlineMarkdown.Has(card.Text);
        var phase = card.State switch
        {
            CardState.Waiting => 0,
            CardState.Running => hasText ? 1 : 0,
            CardState.Done => markdown ? 2 : 1,
            CardState.Truncated => 1,
            CardState.Idle => 4,
            _ => 3,
        };

        var follow = IsNearBottom();
        _scroll.Visibility = phase is 1 or 2 ? Visibility.Visible : Visibility.Collapsed;
        _skeleton.Visibility = phase == 0 ? Visibility.Visible : Visibility.Collapsed;
        _failure.Visibility = phase == 3 ? Visibility.Visible : Visibility.Collapsed;
        _idleHint.Visibility = phase == 4 ? Visibility.Visible : Visibility.Collapsed;
        _truncated.Visibility = card.State == CardState.Truncated ? Visibility.Visible : Visibility.Collapsed;
        _thinking.Visibility = card.Thinking ? Visibility.Visible : Visibility.Collapsed;
        // 读音行：流式中第一行没出完照原样
        var phonetic = pronounce is not null && phase is 1 or 2 ? SpeechText.PhoneticLine(card.Text) : null;
        _shownPhonetics = phonetic?.Phonetics ?? System.Array.Empty<Phonetic>();
        BuildPhonetics();
        if (phase is 1 or 2)
        {
            SetText(phonetic?.Body ?? card.Text, markdown);
            if (follow && card.State == CardState.Running)
            {
                _scroll.UpdateLayout();
                _scroll.ChangeView(null, _scroll.ScrollableHeight, null, disableAnimation: true);
            }
        }

        if (phase == 3 && card.Error is { } error)
        {
            BuildFailure(error, appeared: previous != CardState.Failed);
        }

        // 重新翻译：骨架先撑到上次正文的高，浮窗不先缩再一行行长回来。
        _skeleton.MinHeight = phase == 0 ? Math.Min(_settledHeight, BodyCap) : 0;
        if (card.State == CardState.Done && _scroll.ActualHeight > 0)
        {
            _settledHeight = _scroll.ActualHeight;
        }

        // 换状态时正文淡变 0.18 s（生成中到完成还是同一种，不淡）。
        if (phase != _phase)
        {
            if (_phase >= 0)
            {
                Motion.FadeIn(_body, 0.18);
            }

            _phase = phase;
        }

        var generating = card.State == CardState.Running && hasText;
        _cursor.Visibility = generating ? Visibility.Visible : Visibility.Collapsed;
        if (generating)
        {
            PlaceCursor();
        }

        SetBlink(generating);
        SetShimmer(phase == 0);
        // 折叠着不画彗星、不闪完成那一圈（看不到正文，闪了像在偷偷翻，PLAN-v22 D7）；失败的底色、复制的闪照旧
        SetComet(IsStreaming && pending && !_collapsed);
        if (IsStreaming && !_collapsed && card.State == CardState.Done && previous is CardState.Waiting or CardState.Running)
        {
            FlashBorder();
        }

        ApplyTint(card);
        BuildActions(card, index, copied);
        _copied = copied;
    }

    /// <summary>朗读开始 / 结束时只换朗读按钮（Speech.Changed）。</summary>
    public void RefreshSpeaking()
    {
        if (_last is { } card)
        {
            BuildActions(card, _lastIndex, _copied);
            BuildPhonetics();
        }
    }

    /// <summary>读音行「美 /rʌn/ 🔊  英 /rʌn/ 🔊」：音标正文字号、次级颜色，小喇叭 12 号，正在读的那个填实变强调色。</summary>
    private void BuildPhonetics()
    {
        var word = _pronounce;
        var key = word is null || _shownPhonetics.Count == 0
            ? string.Empty
            : $"{word}|{FontSize}|{Speech.Speaking}|" + string.Join(",", _shownPhonetics.Select(item => $"{item.Accent}{item.Text}"));
        if (key == _phoneticKey)
        {
            return;
        }

        _phoneticKey = key;
        _phonetics.Children.Clear();
        _phonetics.Visibility = key.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (word is null)
        {
            return;
        }

        foreach (var phonetic in _shownPhonetics)
        {
            var accent = phonetic.Accent;
            var label = accent == Accent.Uk ? L10n.Id("translate.phonetic.uk", "英") : L10n.Id("translate.phonetic.us", "美");
            var speaking = Speech.Speaking == SpeechText.Key(word, accent);
            var group = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            // 读音用正文主色，小喇叭 11 号、18 × 16 的格子、平时 0.7，读着时换成实心喇叭、颜色不变（PLAN-v41 样式对齐，mac DictionaryCardView）
            group.Children.Add(new TextBlock
            {
                Text = $"{label} /{phonetic.Text}/",
                FontSize = FontSize,
                Foreground = Theme.PrimaryText(),
                IsTextSelectionEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var button = IconAction(speaking ? Glyphs.VolumeOn : Glyphs.Volume,
                accent == Accent.Uk ? T("英音朗读 {0}", word) : T("美音朗读 {0}", word), () => Speech.ToggleWord(word, accent));
            ((FontIcon)button.Content).FontSize = 11;
            button.Width = 18;
            button.Height = 16;
            button.Opacity = speaking ? 1 : 0.7;
            button.VerticalAlignment = VerticalAlignment.Center;

            group.Children.Add(button);
            _phonetics.Children.Add(group);
        }
    }

    private int _lastIndex;

    /// <summary>右上角那组图标上次按什么建的：没变就不重建。</summary>
    private string _actionsKey = string.Empty;

    /// <summary>
    /// 右上角一组图标。流式出字时每来一段都会 Update 一次（两张卡各 25 次 / 秒），每次都重建四个按钮的话
    /// 一秒要建几百个 Button（实测出字时工作集涨 100 多 MB、CPU 跟着涨），按下和松开之间按钮还可能被换掉。
    /// 所以只在显示的东西变了（有没有字、在不在朗读、刚复制、第几张、收没收起）时才重建；朗读读的是点下去那一刻的正文。
    /// </summary>
    private void BuildActions(TranslateCard card, int index, bool copied)
    {
        _lastIndex = index;
        var hasText = card.Text.Length > 0;
        // 只读译文：单词卡读第一行释义，别的去掉 Markdown 记号再读（V5）；拿读的那段比「在不在读这张」
        var speech = hasText ? SpeechText.ForCard(card.Text, _wordStyle) : string.Empty;
        var speaking = hasText && Speech.Speaking == speech;
        var key = $"{hasText}|{speaking}|{copied}|{index}|{_collapsed}|{_wordStyle}";
        if (key == _actionsKey)
        {
            return;
        }

        _actionsKey = key;
        _actions.Children.Clear();
        if (hasText)
        {
            var speak = IconAction(speaking ? Glyphs.VolumeOn : Glyphs.Volume, speaking ? T("停止朗读") : T("朗读"),
                () => Speech.Toggle(SpeechText.ForCard(_last?.Text ?? string.Empty, _wordStyle), _language?.Code()));
            if (speaking)
            {
                speak.Foreground = new SolidColorBrush(Theme.AccentColor);
            }
            else if (!Speech.HasVoice(_language?.Code()))
            {
                speak.IsEnabled = false;
                ToolTipService.SetToolTip(speak, Speech.NoVoiceHint(_language));
            }

            _actions.Children.Add(speak);
            _actions.Children.Add(IconAction(copied ? Glyphs.Check : Glyphs.Copy,
                index < 9 ? T("复制（Ctrl+{0}）", index + 1) : T("复制"), _copy));
        }

        _actions.Children.Add(IconAction(Glyphs.Refresh, T("重新翻译"), _retry));
        _actions.Children.Add(IconAction(_collapsed ? Glyphs.ChevronDown : Glyphs.ChevronUp,
            _collapsed ? T("展开：以后自动翻译") : T("收起：以后不自动翻译，点开再翻"), _toggleCollapse));
    }

    private static Button IconAction(string glyph, string name, Action run)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 13 },
            Width = 20,
            Height = 18,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
        };
        button.Click += (_, _) => run();
        ToolTipService.SetToolTip(button, name);
        AutomationProperties.SetName(button, name);
        return button;
    }

    private void SetText(string text, bool markdown)
    {
        var key = (markdown ? "m:" : "p:") + text;
        if (key == _textKey)
        {
            return;
        }

        _textKey = key;
        _paragraph.Inlines.Clear();
        if (!markdown)
        {
            _paragraph.Inlines.Add(new Run { Text = text });
            return;
        }

        foreach (var span in InlineMarkdown.Parse(text))
        {
            var run = new Run
            {
                Text = span.Text,
                FontWeight = span.Bold ? FontWeights.SemiBold : FontWeights.Normal,
                FontStyle = span.Italic ? Windows.UI.Text.FontStyle.Italic : Windows.UI.Text.FontStyle.Normal,
            };
            if (span.Code)
            {
                run.FontFamily = new FontFamily("Cascadia Mono, Consolas");
            }

            if (span.Strike)
            {
                run.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
            }

            if (span.Dim)
            {
                run.Foreground = Theme.SecondaryText();
            }

            if (span.Link is { } link && Uri.TryCreate(link, UriKind.Absolute, out var uri))
            {
                var hyperlink = new Hyperlink { NavigateUri = uri };
                hyperlink.Inlines.Add(run);
                _paragraph.Inlines.Add(hyperlink);
            }
            else
            {
                _paragraph.Inlines.Add(run);
            }
        }
    }

    /// <summary>
    /// 错误行：配置类橙色钥匙 + 只给「打开设置」；网络 / 服务类红色三角（出现时晃一下）+「重试」，只有这一家启用时再给「换一个免费服务」
    /// （PLAN-v29 T4，同 mac 的位置），自建 AI 另给「打开设置」。
    /// </summary>
    private void BuildFailure(TranslateError error, bool appeared)
    {
        _failure.Children.Clear();
        var config = error.Kind == TranslateErrorKind.Config;
        var icon = new FontIcon
        {
            Glyph = config ? Glyphs.Key : Glyphs.Warning,
            FontSize = 13,
            Foreground = config ? Theme.Caution() : Theme.Critical(),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
        };
        var message = new TextBlock
        {
            Text = error.Message,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
        };
        if (!config)
        {
            message.Foreground = Theme.Critical();
        }

        // 按钮之间 8（PLAN-v41 样式对齐，mac ProviderCardView 错误卡）
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Top };
        if (!config)
        {
            buttons.Children.Add(LinkButton(T("重试"), _retry));
        }

        if (_useFree is { } useFree)
        {
            buttons.Children.Add(new TextBlock { Text = "·", FontSize = 12, Foreground = Theme.TertiaryText() });
            buttons.Children.Add(LinkButton(T("换一个免费服务"), useFree));
        }

        if (!config && _service.Kind == TranslateKinds.Ai)
        {
            buttons.Children.Add(new TextBlock { Text = "·", FontSize = 12, Foreground = Theme.TertiaryText() });
        }

        if (config || _service.Kind == TranslateKinds.Ai)
        {
            buttons.Children.Add(LinkButton(T("打开设置"), _openSettings));
        }

        Grid.SetColumn(message, 1);
        Grid.SetColumn(buttons, 2);
        _failure.Children.Add(icon);
        _failure.Children.Add(message);
        _failure.Children.Add(buttons);
        if (appeared && !Motion.Reduced)
        {
            Wiggle(icon);
        }
    }

    private static Button LinkButton(string text, Action run)
    {
        var button = new Button
        {
            Content = text,
            FontSize = 12,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
        };
        button.Click += (_, _) => run();
        return button;
    }

    /// <summary>错误卡整张染色：配置类橙、网络 / 服务类红（0.05 底、0.18 描边）。</summary>
    private void ApplyTint(TranslateCard card)
    {
        if (card.State == CardState.Failed && card.Error is { } error)
        {
            var config = error.Kind == TranslateErrorKind.Config;
            _card.Background = Theme.Brush(config ? "Kitty.WarningFill" : "Kitty.ErrorFill", Theme.Argb(13, 196, 43, 28));
            _card.BorderBrush = Theme.Brush(config ? "Kitty.WarningStroke" : "Kitty.ErrorStroke", Theme.Argb(46, 196, 43, 28));
        }
        else
        {
            _card.ClearValue(Border.BackgroundProperty);
            _card.ClearValue(Border.BorderBrushProperty);
            // 深色下卡片顶上一道高光：描边从上往下由 white 0.12 叠在发丝线上、到 40% 处回到发丝线（PLAN-v41 样式对齐，mac Style.swift
            // 卡片 rim）。ponytail: mac 是发丝线里面另画一圈，这里并进描边，看着一样；高对比度不画
            if (Theme.EffectiveTheme == ElementTheme.Dark && !Theme.IsHighContrast)
            {
                _card.BorderBrush = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0.5, 0),
                    EndPoint = new Windows.Foundation.Point(0.5, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = Theme.Argb(56, 255, 255, 255), Offset = 0 },
                        new GradientStop { Color = Theme.Argb(26, 255, 255, 255), Offset = 0.4 },
                    },
                };
            }
        }
    }

    private bool IsNearBottom()
    {
        var remaining = _scroll.ScrollableHeight - _scroll.VerticalOffset;
        return remaining <= 8 || double.IsNaN(remaining);
    }

    /// <summary>光标贴到最后一个字后面：高 = 行高 × 0.82。</summary>
    private void PlaceCursor()
    {
        try
        {
            var rect = _text.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
            if (!rect.IsEmpty)
            {
                _cursor.Height = Math.Max(10, LineHeight * 0.82);
                // 离最后一个字 1.5（mac 生成中的光标）
                _cursor.Margin = new Thickness(rect.X + 1.5, rect.Y + (rect.Height - _cursor.Height) / 2, 0, 0);
            }
        }
        catch
        {
            _cursor.Margin = new Thickness(0);
        }
    }

    // ---- 合成器上的动效（减弱动态效果时都不动）

    /// <summary>骨架一根：圆角 4、高 8、primary 0.07 底，里面一条高光带来回扫（卡宽的 share）。</summary>
    private Grid SkeletonBar(double share)
    {
        var bar = new Grid { Height = 8, HorizontalAlignment = HorizontalAlignment.Left };
        bar.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(4),
            Background = Theme.Brush("Kitty.Fill.Control", Theme.Argb(18, 0, 0, 0)),
        });
        // 高光带和条一样宽、正中叠到 primary 0.14（PLAN-v41 样式对齐，mac ProviderCardView 骨架：浅色下是变深一点，不是发白）
        var ink = Theme.EffectiveTheme == ElementTheme.Dark ? (byte)255 : (byte)0;
        var band = new Border
        {
            Width = 80,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0, 0.5),
                EndPoint = new Windows.Foundation.Point(1, 0.5),
                GradientStops =
                {
                    new GradientStop { Color = Theme.Argb(0, ink, ink, ink), Offset = 0 },
                    new GradientStop { Color = Theme.Argb(18, ink, ink, ink), Offset = 0.5 },
                    new GradientStop { Color = Theme.Argb(0, ink, ink, ink), Offset = 1 },
                },
            },
        };
        bar.Children.Add(band);
        _bands.Add(band);
        _skeleton.SizeChanged += (_, args) =>
        {
            var width = Math.Max(0, args.NewSize.Width - 2 * SideInset) * share;
            bar.Width = width;
            band.Width = Math.Max(1, width);
            bar.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, width, 8) };
            if (_shimmering)
            {
                StartBand(band, width);
            }
        };
        return bar;
    }

    /// <summary>骨架扫光：1.3 s 一趟，前 2/3 从左扫到右，后 1/3 歇着；思考中那行字同步一明一暗。</summary>
    private void SetShimmer(bool on)
    {
        if (on == _shimmering)
        {
            return;
        }

        _shimmering = on && !Motion.Reduced;
        var thinking = ElementCompositionPreview.GetElementVisual(_thinking);
        foreach (var band in _bands)
        {
            if (_shimmering)
            {
                StartBand(band, (band.Parent as FrameworkElement)?.ActualWidth ?? 200);
            }
            else
            {
                // 减弱动态效果时这条从没扫过、Translation 没打开：直接停 "Translation.X" 会抛 ArgumentException，整个 App 闪退。
                ElementCompositionPreview.SetIsTranslationEnabled(band, true);
                ElementCompositionPreview.GetElementVisual(band).StopAnimation("Translation.X");
                band.Opacity = 0;
            }
        }

        if (_shimmering)
        {
            var pulse = thinking.Compositor.CreateScalarKeyFrameAnimation();
            pulse.InsertKeyFrame(0f, 1f);
            pulse.InsertKeyFrame(0.5f, 0.45f);
            pulse.InsertKeyFrame(1f, 1f);
            pulse.Duration = TimeSpan.FromSeconds(1.3);
            pulse.IterationBehavior = AnimationIterationBehavior.Forever;
            thinking.StartAnimation("Opacity", pulse);
        }
        else
        {
            thinking.StopAnimation("Opacity");
            thinking.Opacity = 1;
        }
    }

    private static void StartBand(Border band, double width)
    {
        band.Opacity = 1;
        var visual = ElementCompositionPreview.GetElementVisual(band);
        ElementCompositionPreview.SetIsTranslationEnabled(band, true);
        var sweep = visual.Compositor.CreateScalarKeyFrameAnimation();
        var linear = visual.Compositor.CreateLinearEasingFunction();
        sweep.InsertKeyFrame(0f, (float)-band.Width, linear);
        sweep.InsertKeyFrame(2f / 3f, (float)width, linear);
        sweep.InsertKeyFrame(1f, (float)width, linear);
        sweep.Duration = TimeSpan.FromSeconds(1.3);
        sweep.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("Translation.X", sweep);
    }

    /// <summary>生成中光标：透明度 1 ↔ 0.35，一程 0.55 s。</summary>
    private void SetBlink(bool on)
    {
        if (on == _blinking)
        {
            return;
        }

        _blinking = on;
        var visual = ElementCompositionPreview.GetElementVisual(_cursor);
        if (on && !Motion.Reduced)
        {
            var blink = visual.Compositor.CreateScalarKeyFrameAnimation();
            blink.InsertKeyFrame(0f, 1f);
            blink.InsertKeyFrame(0.5f, 0.35f);
            blink.InsertKeyFrame(1f, 1f);
            blink.Duration = TimeSpan.FromSeconds(1.1);
            blink.IterationBehavior = AnimationIterationBehavior.Forever;
            visual.StartAnimation("Opacity", blink);
        }
        else
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = 1;
        }
    }

    /// <summary>
    /// 彗星边框（mac CometBorder）：一段强调色的光沿着边框顺时针绕行，2.4 s 一圈，头亮、尾巴渐淡（约占周长三成）。
    /// mac 是绕卡片中心匀速转的角向渐变、边框当遮罩；合成层没有角向渐变，这里是同一条圆角矩形描边上叠的十几层虚线：
    /// 一层盖住亮度到某一档的那一截（CometPath.Layers），叠起来就是 mac 那条亮度曲线，没有一段一段的台阶；
    /// 光头照角度匀速换算成描边上的位置（CometPath.HeadTrack），所以扁卡片上和 mac 一样在长边中间慢、绕短边快。
    /// 合成器上动，不占 UI 线程。减弱动态效果时停在出现那一刻的位置（同 mac）。结束时 0.35 s 淡出。
    /// </summary>
    private void SetComet(bool on)
    {
        if (on == _cometOn)
        {
            return;
        }

        _cometOn = on;
        EnsureEffects();
        if (_comet is null || _cometGeometry is null)
        {
            return;
        }

        if (on)
        {
            _comet.StopAnimation("Opacity");
            _comet.Opacity = 1;
            RunComet();
        }
        else
        {
            _cometSince = 0;
            var fade = _comet.Compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(1f, 0f);
            fade.Duration = TimeSpan.FromSeconds(0.35);
            _comet.StartAnimation("Opacity", fade);
        }
    }

    /// <summary>按当前大小排好每一层（一段长 Length × 周长，其余是空），一起照光头的关键帧走一整圈。</summary>
    private void RunComet()
    {
        if (_comet is null || _cometGeometry is null || _cometPerimeter <= 0)
        {
            return;
        }

        // 减弱动态效果时光停着：卡片长高重排时不按过去的时间往前挪（不然每长一行跳一次）。
        if (_cometSince != 0 && !Motion.Reduced)
        {
            _cometTurn += System.Diagnostics.Stopwatch.GetElapsedTime(_cometSince).TotalSeconds / CometLap;
        }

        _cometTurn -= Math.Floor(_cometTurn);
        _cometSince = System.Diagnostics.Stopwatch.GetTimestamp();

        var compositor = _comet.Compositor;
        var size = _cometGeometry.Size;
        var track = CometPath.HeadTrack(size.X, size.Y, _cometGeometry.CornerRadius.X, _cometTurn, CometKeyframes);
        // 合成层的虚线长度是 DIP（实测，不是 D2D 那样按描边粗细的倍数）：按粗细除的话图样一圈只有周长的 2/3，
        // 一圈里出来一个半彗星、快慢的位置也错开。
        var perimeter = _cometPerimeter;
        var linear = compositor.CreateLinearEasingFunction();
        for (var index = 0; index < _comet.Shapes.Count && index < CometLayers.Length; index++)
        {
            if (_comet.Shapes[index] is not CompositionSpriteShape shape)
            {
                continue;
            }

            var layer = CometLayers[index];
            var length = (float)(layer.Length * perimeter);
            shape.StrokeDashArray.Clear();
            shape.StrokeDashArray.Add(length);
            shape.StrokeDashArray.Add(perimeter - length);
            // 偏移 -x：这一段从描边上 x 处起。
            if (Motion.Reduced)
            {
                shape.StopAnimation("StrokeDashOffset");
                shape.StrokeDashOffset = (float)(-(track[0] + layer.Start) * perimeter);
                continue;
            }

            var travel = compositor.CreateScalarKeyFrameAnimation();
            for (var key = 0; key < track.Length; key++)
            {
                travel.InsertKeyFrame((float)key / CometKeyframes, (float)(-(track[key] + layer.Start) * perimeter), linear);
            }

            travel.Duration = TimeSpan.FromSeconds(CometLap);
            travel.IterationBehavior = AnimationIterationBehavior.Forever;
            shape.StartAnimation("StrokeDashOffset", travel);
        }
    }

    /// <summary>完成：整圈边框闪一下强调色 0.45 → 0（0.6 s）。</summary>
    private void FlashBorder()
    {
        EnsureEffects();
        if (_doneFlash is null || Motion.Reduced)
        {
            return;
        }

        var flash = _doneFlash.Compositor.CreateScalarKeyFrameAnimation();
        flash.InsertKeyFrame(0f, 0.45f);
        flash.InsertKeyFrame(1f, 0f);
        flash.Duration = TimeSpan.FromSeconds(0.6);
        _doneFlash.StartAnimation("Opacity", flash);
    }

    /// <summary>复制：整卡闪强调色 0 → 0.12 → 0（0.4 s）；同一张卡对勾还在时再复制也再闪一次。</summary>
    public void FlashCopy()
    {
        if (Motion.Reduced)
        {
            return;
        }

        var visual = ElementCompositionPreview.GetElementVisual(_copyFlash);
        _copyFlash.Opacity = 1;
        var flash = visual.Compositor.CreateScalarKeyFrameAnimation();
        flash.InsertKeyFrame(0f, 0f);
        flash.InsertKeyFrame(0.375f, 0.12f);
        flash.InsertKeyFrame(1f, 0f);
        flash.Duration = TimeSpan.FromSeconds(0.4);
        visual.StartAnimation("Opacity", flash);
    }

    private static void Wiggle(UIElement element)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.CenterPoint = new Vector3(6.5f, 6.5f, 0);
        var wiggle = visual.Compositor.CreateScalarKeyFrameAnimation();
        wiggle.InsertKeyFrame(0.2f, -12f);
        wiggle.InsertKeyFrame(0.4f, 10f);
        wiggle.InsertKeyFrame(0.6f, -6f);
        wiggle.InsertKeyFrame(0.8f, 3f);
        wiggle.InsertKeyFrame(1f, 0f);
        wiggle.Duration = TimeSpan.FromSeconds(0.45);
        visual.StartAnimation("RotationAngleInDegrees", wiggle);
    }

    private void EnsureEffects()
    {
        if (_effects is not null || !IsStreaming)
        {
            return;
        }

        var compositor = ElementCompositionPreview.GetElementVisual(_host).Compositor;
        var accent = Theme.AccentColor;
        var radius = (float)Theme.Corner("Kitty.Corner.Card").TopLeft;

        _cometGeometry = compositor.CreateRoundedRectangleGeometry();
        _cometGeometry.CornerRadius = new Vector2(radius, radius);
        _comet = compositor.CreateShapeVisual();
        foreach (var layer in CometLayers)
        {
            var segment = compositor.CreateSpriteShape(_cometGeometry);
            segment.StrokeBrush = compositor.CreateColorBrush(Color.FromArgb((byte)Math.Round(layer.Alpha * 255), accent.R, accent.G, accent.B));
            segment.StrokeThickness = CometThickness;
            _comet.Shapes.Add(segment);
        }

        _comet.Opacity = 0;

        _flashGeometry = compositor.CreateRoundedRectangleGeometry();
        _flashGeometry.CornerRadius = new Vector2(radius, radius);
        var flashShape = compositor.CreateSpriteShape(_flashGeometry);
        flashShape.StrokeBrush = compositor.CreateColorBrush(accent);
        flashShape.StrokeThickness = 1.5f;
        _doneFlash = compositor.CreateShapeVisual();
        _doneFlash.Shapes.Add(flashShape);
        _doneFlash.Opacity = 0;

        _effects = compositor.CreateContainerVisual();
        _effects.Children.InsertAtTop(_comet);
        _effects.Children.InsertAtTop(_doneFlash);
        ElementCompositionPreview.SetElementChildVisual(_host, _effects);
        SizeEffects(new Windows.Foundation.Size(_host.ActualWidth, _host.ActualHeight));
    }

    private void SizeEffects(Windows.Foundation.Size size)
    {
        if (_effects is null || _comet is null || _doneFlash is null || _cometGeometry is null || _flashGeometry is null)
        {
            return;
        }

        var outer = new Vector2((float)size.Width, (float)size.Height);
        var inner = new Vector2(Math.Max(0, outer.X - 1.5f), Math.Max(0, outer.Y - 1.5f));
        _effects.Size = outer;
        _comet.Size = outer;
        _doneFlash.Size = outer;
        _cometGeometry.Size = inner;
        _cometGeometry.Offset = new Vector2(0.75f, 0.75f);
        _flashGeometry.Size = inner;
        _flashGeometry.Offset = new Vector2(0.75f, 0.75f);

        // 圆角矩形的周长：四条直边 + 四个四分之一圆。卡片长高时重排虚线（光头从当前方向接着走）。
        var radius = Math.Min(_cometGeometry.CornerRadius.X, Math.Min(inner.X, inner.Y) / 2);
        var perimeter = 2 * (inner.X + inner.Y) - (8 - 2 * MathF.PI) * radius;
        if (Math.Abs(perimeter - _cometPerimeter) > 0.5f)
        {
            _cometPerimeter = perimeter;
            if (_cometOn)
            {
                RunComet();
            }
        }
    }

    [GeneratedRegex("（.*）$")]
    private static partial Regex TrailingNote();
}
