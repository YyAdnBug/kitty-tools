// 一个翻译服务的结果卡（照 mac ProviderCardView，PLAN-v9-translate 8c）：标题行 18 = 服务方块 18 + 服务名 12 semibold（去掉「（免费）」
// 这种括号）+ 大模型的模型名 11 tertiary，右边一组图标：朗读（开关）、复制（Ctrl+N，复制后换对勾）、重新翻译、收起 / 展开（按服务记住）；
// 每格 20 × 18、间距 4、平时 0.45 透明（复制换对勾淡变、朗读中喇叭波纹轮换 SpeakerWave）。正文：等待是两根骨架条 + 扫光（模型在思考时上面多一行「思考中」，字上同一种扫光）；生成中新字直接出现、末尾一根
// 光标；截断的照常显示、下面一行说明；出错只显示错误行（词典里没有的词是一行灰字、不染色；配置问题橙色钥匙 + 「打开设置」直达这个服务，网络 / 服务问题红色三角 + 「重试」，
// 只有这一家启用时再给「换一个免费服务」（PLAN-v29 T4），自建 AI 另给「打开设置」），整张卡染橙 / 红。
// 大模型生成中边框上一段强调色光绕行（2.4 s 一圈，同一条描边上叠几层虚线、合成器上动），完成时整圈闪一下；
// 复制时整卡闪一下；折叠着（= 不自动翻译，PLAN-v22）不画彗星、不闪完成那一圈。换状态时新旧叠着淡变 0.18 s（SwapPiece，PLAN-v70 R432）；重新翻译时骨架先撑到上次正文的高。正文最多 8 行，再长在卡里滚、上下一行高渐隐（UpdateFade）。收起 / 展开时正文滑出滑进、箭头转半圈（ApplyCollapse）。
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
    private readonly Button _speakButton;
    private readonly FontIcon _speakIcon;
    private readonly Button _copyButton;
    private readonly FontIcon _copyIcon;
    private readonly Button _retryButton;
    private readonly FontIcon _retryIcon;
    private readonly Button _collapseButton;
    private readonly FontIcon _chevron;
    private readonly Grid _bodyFrame;
    private readonly Grid _body;
    private readonly Grid _thinkingHost;
    private readonly ScrollViewer _scroll;
    private readonly RichTextBlock _text;
    private readonly Paragraph _paragraph = new();
    private readonly Border _cursor;
    private readonly StackPanel _textPanel;
    private readonly StackPanel _phonetics;
    private readonly Grid _truncated;
    private readonly TextBlock _truncatedText;

    /// <summary>滚动区单放一格：上下渐隐的两块表面挂在它身上，换状态时整格淡进淡出。</summary>
    private readonly Grid _textHost;
    private readonly Grid _textLayer;

    /// <summary>正在淡出的那一块（换状态，SwapPiece）。</summary>
    private FrameworkElement? _leaving;
    private int _leavingGeneration;

    /// <summary>错误行上次照哪个错误建的：没变就不重建（别的卡在出字时每来一段都会 Update，重建会把晃动截断、按下的按钮换掉）。</summary>
    private (TranslateError? Error, bool Free, ElementTheme Theme, Color Accent) _failureKey;

    /// <summary>正文跟着末尾走（ScrollToEnd）；用户自己往上翻就不跟（NoteScrolled）。</summary>
    private bool _following;
    private bool _settling;
    private double _lastOffset;

    /// <summary>上一次画的是哪种状态。卡是原地改的（TranslateCard.State 可写），从 _last 里读到的已经是新状态，所以另记一份。</summary>
    private CardState? _shownState;
    private readonly Grid _failure;
    private readonly StackPanel _skeleton;
    private readonly TextBlock _thinking;

    /// <summary>展开着却没翻（折叠状态从别处改过来的，正常点开会马上开跑）：说一句，不画骨架（骨架会一直在，PLAN-v22 C4）。</summary>
    private readonly TextBlock _idleHint;
    private readonly List<Border> _bands = new();
    private readonly Border _copyFlash;

    /// <summary>正文上下渐隐（UpdateFade）：两块合成表面（正文那一块套遮罩、右边滚动条那一条原样）和它们的容器。</summary>
    private ContainerVisual? _fadeRoot;
    private CompositionVisualSurface? _fadeSurface;
    private CompositionVisualSurface? _stripSurface;
    private SpriteVisual? _fadeSprite;
    private SpriteVisual? _stripSprite;
    private CompositionLinearGradientBrush? _fadeMask;
    private bool _fadeOn;

    /// <summary>「思考中」的扫光：字当遮罩的一块、上面走的那条带子（RunThinkingSweep）。</summary>
    private SpriteVisual? _sweep;
    private CompositionLinearGradientBrush? _sweepBand;

    /// <summary>收起 / 展开的第几次：收起的动画走完时已经又展开了就不收布局。</summary>
    private int _revealGeneration;

    /// <summary>箭头上次摆的角度（-1 = 还没摆过：第一次直接摆，不转）。</summary>
    private float _chevronAngle = -1;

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
            VerticalAlignment = VerticalAlignment.Top,
        };
        var titles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(name);
        if (ModelName(service) is { Length: > 0 } model)
        {
            var modelText = new TextBlock
            {
                Text = model,
                FontSize = 11,
                Foreground = Theme.TertiaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Top,
            };
            // 服务名 12 和模型名 11 按基线对齐（PLAN-v41 复查 T29，mac HStack(alignment: .firstTextBaseline)；原来是居中再凑 1）：
            // 两个都贴顶，排好以后模型名往下挪两者第一行基线之差
            modelText.SizeChanged += (_, _) =>
            {
                var drop = Math.Max(0, Math.Round(name.BaselineOffset - modelText.BaselineOffset, 1));
                if (Math.Abs(modelText.Margin.Top - drop) > 0.05)
                {
                    modelText.Margin = new Thickness(0, drop, 0, 0);
                }
            };
            titles.Children.Add(modelText);
        }

        // 右上角四颗按钮一直是这四个对象（PLAN-v41 复查 T9 T26 T29：箭头要转过去、对勾要弹出来、喇叭要轮换波纹，重建就没有过渡了）
        _speakIcon = new FontIcon { Glyph = Glyphs.VolumeOutline, FontSize = 13 };
        _speakButton = IconAction(_speakIcon, T("朗读"), () => Speech.Toggle(SpeechOf(_last), _language?.Code()));
        _copyIcon = new FontIcon { Glyph = Glyphs.Copy, FontSize = 13 };
        _copyButton = IconAction(_copyIcon, T("复制"), _copy);
        _retryIcon = new FontIcon { Glyph = Glyphs.Refresh, FontSize = 13 };
        _retryButton = IconAction(_retryIcon, T("重新翻译"), _retry);
        AutomationProperties.SetName(_retryButton, T("用{0}重新翻译", DisplayName(service.Name)));
        _retryButton.Click += (_, _) => SpinRetry();
        // 一个朝下的箭头，展开着转 180°（mac chevron.down + rotationEffect，settle）
        _chevron = new FontIcon { Glyph = Glyphs.ChevronDown, FontSize = 13 };
        _collapseButton = IconAction(_chevron, T("收起：以后不自动翻译，点开再翻"), _toggleCollapse);

        _actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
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
        _textLayer = new Grid();
        _textLayer.Children.Add(_text);
        _textLayer.Children.Add(_cursor);
        // 两列而不是横排的 StackPanel：那里面的字不会折行，英文的说明会被切掉
        _truncated = new Grid { ColumnSpacing = 8, Visibility = Visibility.Collapsed };
        _truncated.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _truncated.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _truncated.Children.Add(new FontIcon { Glyph = Glyphs.Warning, FontSize = 11, Width = IconSlot, Foreground = Theme.SecondaryText() });
        // 哪一种没翻完：到了单次输出的上限，或者服务中途停下（内容审核、出错）——照错误自己的话写（Update）
        _truncatedText = new TextBlock
        {
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetColumn(_truncatedText, 1);
        _truncated.Children.Add(_truncatedText);
        _textPanel = new StackPanel { Spacing = 6, Padding = new Thickness(SideInset, 0, SideInset, 0) };
        _phonetics = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Visibility = Visibility.Collapsed };
        _textPanel.Children.Add(_phonetics);
        _textPanel.Children.Add(_textLayer);
        _textPanel.Children.Add(_truncated);
        _scroll = new ScrollViewer
        {
            Content = _textPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            IsTabStop = false,
        };
        // 超过 8 行时上下渐隐（PLAN-v41 复查 T7，mac scroller 的 mask）：是透明度遮罩、不配颜色（2026-10-29 用户反馈过以前盖在两头的
        // 卡底色渐变在半透明的窗口上对不上色）。WinUI 3 没有 OpacityMask：把滚动区渲成合成表面、套 CompositionMaskBrush，见 UpdateFade
        _scroll.ViewChanged += (_, _) =>
        {
            NoteScrolled();
            UpdateFade();
        };
        _scroll.SizeChanged += (_, _) => UpdateFade();
        _textPanel.SizeChanged += (_, _) => UpdateFade();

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
        };
        // 「思考中」的扫光是字当遮罩（mac ThinkingLabel），画在这一格的子视觉上（RunThinkingSweep）
        _thinkingHost = new Grid { HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
        _thinkingHost.Children.Add(_thinking);
        _thinking.SizeChanged += (_, _) => RunThinkingSweep();
        _skeleton = new StackPanel { Spacing = 4, Padding = new Thickness(SideInset, 2, SideInset, 2), Visibility = Visibility.Collapsed };
        _skeleton.Children.Add(_thinkingHost);
        var bars = new StackPanel { Spacing = 6 };
        foreach (var share in new[] { 0.94, 0.58 })
        {
            bars.Children.Add(SkeletonBar(share));
        }

        // 等第一个字时读屏念得到（mac Skeleton 的 accessibilityLabel）；名字挂在 Border 上，StackPanel 不一定有读屏对象
        var waiting = new Border { Child = bars };
        AutomationProperties.SetName(waiting, T("翻译中"));
        _skeleton.Children.Add(waiting);
        _idleHint = new TextBlock
        {
            Text = T("折叠着时没有翻译，点右上角的重新翻译"),
            FontSize = 11,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            Padding = new Thickness(SideInset, 0, SideInset, 0),
            Visibility = Visibility.Collapsed,
        };

        // 平时露着其中一块；增量翻译接上以后没翻成时，上一次的译文和错误行一起露着，错误行在下面一行（PLAN-v60 §1）
        _body = new Grid();
        _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_failure, 1);
        _textHost = new Grid();
        _textHost.Children.Add(_scroll);
        _body.Children.Add(_textHost);
        _body.Children.Add(_failure);
        _body.Children.Add(_skeleton);
        _body.Children.Add(_idleHint);
        // 正文放进裁剪的格子里收起 / 展开：往上收时不会滑过标题行（mac 外面那层 VStack.clipped()）
        _bodyFrame = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        _bodyFrame.Children.Add(_body);
        _bodyFrame.SizeChanged += (_, args) =>
            _bodyFrame.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, args.NewSize.Width, args.NewSize.Height) };

        var stack = new StackPanel();
        stack.Children.Add(header);
        stack.Children.Add(_bodyFrame);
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
        bool wordStyle = false, string? pronounce = null, Action? useFree = null, bool animate = true)
    {
        // 卡是原地改的，_last 里的已经是新状态：上一次是什么看 _shownState（原来看 _last，翻完闪一圈、出错晃一下从来没触发过）
        var previous = _shownState;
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
            // 第一次摆出来时直接到位；之后点了箭头才带动画
            ApplyCollapse(animate: previous is not null && _host.XamlRoot is not null);
        }

        var pending = card.State is CardState.Waiting or CardState.Running;
        var hasText = card.Text.Length > 0;
        // 整篇重翻时先摆着的上一次的译文（增量翻译）也是翻完了的：照完成的样子画，不露出星号
        var complete = card.State == CardState.Done || (hasText && card.Text == card.Earlier);
        var markdown = complete && IsStreaming && InlineMarkdown.Has(card.Text);
        var phase = card.State switch
        {
            CardState.Waiting => 0,
            CardState.Running => !hasText ? 0 : markdown ? 2 : 1,
            CardState.Done => markdown ? 2 : 1,
            CardState.Truncated => 1,
            CardState.Idle => 4,
            // 增量翻译接上以后没翻成：上一次的译文照摆，错误行在它下面
            _ => !hasText ? 3 : markdown ? 2 : 1,
        };
        var failed = card.State == CardState.Failed;

        var follow = _following || IsNearBottom();
        // 浮窗还没露面时直接换好（animate 关着）：不然露出来的头几帧里还看得见上一次的译文在化掉
        var swaps = phase != _phase && _phase >= 0 && !_collapsed && animate;
        var from = _phase;
        _phase = phase;
        if (swaps)
        {
            SwapPiece(from, phase);
        }

        Place(_textHost, phase is 1 or 2);
        Place(_skeleton, phase == 0);
        Place(_failure, failed);
        Place(_idleHint, phase == 4);
        if (failed)
        {
            _failure.Margin = new Thickness(0, hasText ? 6 : 0, 0, 0);
        }

        // 正在淡出的那一块停在原来的样子，只改露着的
        if (phase == 0)
        {
            _thinkingHost.Visibility = card.Thinking ? Visibility.Visible : Visibility.Collapsed;
        }

        if (phase is 1 or 2)
        {
            _truncated.Visibility = card.State == CardState.Truncated ? Visibility.Visible : Visibility.Collapsed;
            _truncatedText.Text = (card.Error ?? TranslateError.Truncated).Message;
            // 读音行：流式中第一行没出完照原样
            var phonetic = pronounce is not null ? SpeechText.PhoneticLine(card.Text) : null;
            _shownPhonetics = phonetic?.Phonetics ?? System.Array.Empty<Phonetic>();
            BuildPhonetics();
            SetText(phonetic?.Body ?? card.Text, markdown);
            // 只有大模型的跟着末尾走（分段出来的长文从头看）；最后一段和「完成」常在同一次更新里到，那一次也滚到底（mac follow）
            // 增量翻译接上了一段：开始时先滚到底，新的译文从那里出来；这时别的服务也跟着
            var wasRunning = _shownState == CardState.Running;
            var appending = card.Appended && (card.State == CardState.Running || wasRunning);
            var begins = appending && card.State == CardState.Running && !wasRunning;
            if (begins || (follow && (appending || (IsStreaming && (card.State == CardState.Running || wasRunning)))))
            {
                ScrollToEnd();
            }
        }

        _shownState = card.State;
        if (failed && card.Error is { } error)
        {
            BuildFailure(error, appeared: previous != CardState.Failed);
        }
        else
        {
            _failureKey = default;
        }

        // 重新翻译：骨架先撑到上次正文的高，浮窗不先缩再一行行长回来。
        _skeleton.MinHeight = phase == 0 ? Math.Min(_settledHeight, BodyCap) : 0;
        if (card.State == CardState.Done && _scroll.ActualHeight > 0)
        {
            _settledHeight = _scroll.ActualHeight;
        }

        UpdateFade();

        var generating = card.State == CardState.Running && hasText;
        _cursor.Visibility = generating ? Visibility.Visible : Visibility.Collapsed;
        if (generating)
        {
            PlaceCursor();
        }

        SetBlink(generating);
        SetShimmer(phase == 0 || _leaving == _skeleton);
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

    /// <summary>点一下「重新翻译」「重试」图标转一圈（mac symbolEffect(.rotate)）；连着点就从眼下的角度接着转。</summary>
    private void SpinRetry() => Motion.RotateTo(_retryIcon, 360f * ++_turns, MotionCurve.Settle, new SpringSpec(0.6, 0));

    private int _turns;

    // ---- 换状态：新旧叠着淡变（mac ProviderCardView.content：ZStack 里各分支的透明度转场，Curve.crossfade）

    /// <summary>这种状态露着的是哪一块。</summary>
    private FrameworkElement Piece(int phase) => phase switch
    {
        0 => _skeleton,
        1 or 2 => _textHost,
        3 => _failure,
        _ => _idleHint,
    };

    private void Place(FrameworkElement piece, bool shown)
    {
        if (shown && _leaving == piece)
        {
            EndLeaving();
        }

        if (_leaving != piece)
        {
            piece.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 新的一块淡进来，旧的那块原地淡出、0.18 s 后才拿掉。旧的不再占地方（下边距是负的自己的高），卡片当场就是新的那块的高，同 mac。
    /// 同一块字换画法（照原样 ↔ 按 Markdown）时旧的是一份影子。
    /// </summary>
    private void SwapPiece(int from, int to)
    {
        var (old, next) = (Piece(from), Piece(to));
        // 正在淡出的又要回来：从眼下的透明度接着淡回来
        var back = _leaving == next;
        EndLeaving(keepOpacity: back);
        if (old == next)
        {
            GhostText();
            return;
        }

        if (old.ActualHeight > 0)
        {
            _leaving = old;
            var generation = ++_leavingGeneration;
            var top = old.Margin.Top;
            old.IsHitTestVisible = false;
            old.VerticalAlignment = VerticalAlignment.Top;
            old.Height = old.ActualHeight;
            old.Margin = new Thickness(0, top, 0, -old.ActualHeight - top);
            Grid.SetRow(old, 0);
            Motion.Dissolve(old, false, done: () =>
            {
                if (generation == _leavingGeneration)
                {
                    EndLeaving();
                }
            });
        }

        Motion.Dissolve(next, true, fromZero: !back);
    }

    /// <summary>淡出的那一块收走、放回原来的摆法。</summary>
    private void EndLeaving(bool keepOpacity = false)
    {
        _leavingGeneration++;
        if (_leaving is not { } old)
        {
            return;
        }

        _leaving = null;
        old.Visibility = Visibility.Collapsed;
        old.IsHitTestVisible = true;
        old.ClearValue(FrameworkElement.VerticalAlignmentProperty);
        old.Height = double.NaN;
        old.Margin = new Thickness(0);
        Grid.SetRow(old, old == _failure ? 1 : 0);
        if (!keepOpacity)
        {
            Motion.Unfade(old);
        }

        SetShimmer(_phase == 0);
        UpdateFade();
    }

    /// <summary>眼下这段字的影子叠在上面淡出、新画的淡进来。ponytail: 两千字以上不做（影子要另排一遍字），直接换。</summary>
    private void GhostText()
    {
        if (_textKey.Length is <= 2 or > 2000 || _text.ActualWidth <= 0)
        {
            return;
        }

        var paragraph = new Paragraph();
        Fill(paragraph, _textKey[2..], _textKey[0] == 'm');
        var ghost = new RichTextBlock
        {
            Width = _text.ActualWidth,
            FontSize = _text.FontSize,
            LineHeight = _text.LineHeight,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = false,
        };
        ghost.Blocks.Add(paragraph);
        AutomationProperties.SetAccessibilityView(ghost, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        // 画布不给孩子量尺寸，影子多高都不撑开这一格
        var layer = new Canvas { Height = 0, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        layer.Children.Add(ghost);
        _textLayer.Children.Add(layer);
        Motion.Dissolve(ghost, false, done: () => _textLayer.Children.Remove(layer));
        Motion.Dissolve(_text, true);
    }

    /// <summary>朗读开始 / 结束时只换朗读按钮（Speech.Changed）。</summary>
    public void RefreshSpeaking()
    {
        if (_last is { } card)
        {
            // 浮窗刚把喇叭波纹的表清掉（SpeakerWave.Reset）：照眼下的样子重新登记一遍，没变的也要
            _actionsKey = string.Empty;
            _phoneticKey = string.Empty;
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
            // 读音用正文主色；小喇叭 11 号、18 × 16 的格子、平时次要色 0.7，读着时强调色字、不透明、波纹轮换
            // （PLAN-v41 复查 T26，mac PronounceButton：secondary 0.7 → brandInk + variableColor；原来写的「颜色不变」不对）
            group.Children.Add(new TextBlock
            {
                Text = $"{label} /{phonetic.Text}/",
                FontSize = FontSize,
                Foreground = Theme.PrimaryText(),
                IsTextSelectionEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var icon = new FontIcon
            {
                FontSize = 11,
                Foreground = speaking ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText(),
            };
            SpeakerWave.Set(icon, speaking);
            var button = new Button
            {
                Content = icon,
                Width = 18,
                Height = 16,
                Padding = new Thickness(0),
                MinWidth = 0,
                MinHeight = 0,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                IsTabStop = false,
                Opacity = speaking ? 1 : 0.7,
                VerticalAlignment = VerticalAlignment.Center,
            };
            // 悬停、按下不冒灰底（mac PronounceButton 是 .borderless）
            TranslateWindow.Plain(button, null);
            button.Click += (_, _) => Speech.ToggleWord(word, accent);
            var name = accent == Accent.Uk ? T("英音朗读 {0}", word) : T("美音朗读 {0}", word);
            ToolTipService.SetToolTip(button, name);
            AutomationProperties.SetName(button, name);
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
    /// 所以只在显示的东西变了（有没有字、在不在朗读、刚复制、第几张、收没收起、装了新声音）时才重建；朗读读的是点下去那一刻的正文。
    /// </summary>
    private void BuildActions(TranslateCard card, int index, bool copied)
    {
        _lastIndex = index;
        var hasText = card.Text.Length > 0;
        // 拿要读的那段比「在不在读这张」；没在朗读就不用算（出字时每来一段都到这里，去记号不便宜，mac 同）
        var speaking = hasText && Speech.Speaking is { } spoken && spoken == SpeechOf(card);
        var key = $"{hasText}|{speaking}|{copied}|{index}|{_collapsed}|{_wordStyle}|{Speech.VoicesVersion}";
        if (key == _actionsKey)
        {
            return;
        }

        _actionsKey = key;
        // 四颗按钮是同一批对象，只换样子（PLAN-v41 复查）；没有字时朗读、复制不在
        if (_actions.Children.Count == 0)
        {
            _actions.Children.Add(_speakButton);
            _actions.Children.Add(_copyButton);
            _actions.Children.Add(_retryButton);
            _actions.Children.Add(_collapseButton);
        }

        _speakButton.Visibility = _copyButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        // 朗读中：波纹轮换，颜色不变（mac 卡片的朗读按钮只有 variableColor，不换色；原来换成强调色）
        SpeakerWave.Set(_speakIcon, speaking);
        var voiced = speaking || Speech.HasVoice(_language?.Code());
        _speakButton.IsEnabled = voiced;
        var speakName = speaking ? T("停止朗读") : T("朗读");
        ToolTipService.SetToolTip(_speakButton, voiced ? speakName : Speech.NoVoiceHint(_language));
        // 读屏的名字带上服务名（mac 同）：几张卡的按钮一样，光读「复制」分不清是哪一张的
        var name = DisplayName(_service.Name);
        AutomationProperties.SetName(_speakButton, speaking ? speakName : T("朗读{0}的译文", name));
        Motion.SwapGlyph(_copyIcon, copied ? Glyphs.Check : Glyphs.Copy);
        ToolTipService.SetToolTip(_copyButton, index < 9 ? T("复制（Ctrl+{0}）", index + 1) : T("复制"));
        AutomationProperties.SetName(_copyButton, T("复制{0}的译文", name));
        ToolTipService.SetToolTip(_collapseButton, _collapsed ? T("展开：以后自动翻译") : T("收起：以后不自动翻译，点开再翻"));
        AutomationProperties.SetName(_collapseButton, _collapsed ? T("展开{0}", name) : T("收起{0}", name));
        AutomationProperties.SetHelpText(_collapseButton, _collapsed ? T("以后自动翻译") : T("以后不自动翻译，点开再翻"));
        // 箭头：收着朝下、展开着转 180° 朝上，跟着 settle 转（第一次直接摆）
        var angle = _collapsed ? 0f : 180f;
        if (Math.Abs(angle - _chevronAngle) > 0.5f)
        {
            Motion.RotateTo(_chevron, angle, _chevronAngle < 0 ? MotionCurve.Instant : MotionCurve.Settle);
            _chevronAngle = angle;
        }
    }

    /// <summary>右上角喇叭读的字：单词卡只读第一行释义，讲解卡只读第一行译文，别的去掉 Markdown 记号再读（V5）。</summary>
    private string SpeechOf(TranslateCard? card)
        => card is null ? string.Empty : SpeechText.ForCard(card.Text, _wordStyle, card.Explained);

    /// <summary>
    /// 标题行右上角的一个图标钮（mac CardActions，PLAN-v76）：20 × 18 的格子，指上去、按下去垫一块底，连同四周一圈（左右各 2、上下各 3）都能点。
    /// 淡到 0.45 的是图标，不是整颗：那块底才看得见。
    /// </summary>
    private static Button IconAction(UIElement content, string name, Action run)
    {
        // 图标外面套一层再变淡：图标自己在合成器上转、弹，XAML 的透明度别写在同一个元素上
        var slot = new Grid { Width = 20, Height = 18, Opacity = 0.45 };
        slot.Children.Add(content);
        var button = new Button { Content = slot, IsTabStop = false };
        BarButton.Dress(button, height: 24, reach: 2);
        // 标题行定高 18：上下多出来的 3 用负外边距收回去，不然会被裁掉
        button.Margin = new Thickness(-2, -3, -2, -3);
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
        Fill(_paragraph, text, markdown);
    }

    private static void Fill(Paragraph paragraph, string text, bool markdown)
    {
        if (!markdown)
        {
            paragraph.Inlines.Add(new Run { Text = text });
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
                paragraph.Inlines.Add(hyperlink);
            }
            else
            {
                paragraph.Inlines.Add(run);
            }
        }
    }

    /// <summary>
    /// 错误行：配置类橙色钥匙 + 只给「打开设置」；网络 / 服务类红色三角（出现时晃一下）+「重试」，只有这一家启用时再给「换一个免费服务」
    /// （PLAN-v29 T4，同 mac 的位置），自建 AI 另给「打开设置」；词典里没有这个词是放大镜 + 一行灰字，不晃、不给「重试」（PLAN-v70 R427）。
    /// </summary>
    private void BuildFailure(TranslateError error, bool appeared)
    {
        // 主题、强调色也算：颜色是建的时候取的
        var free = _useFree is not null;
        if (ReferenceEquals(_failureKey.Error, error) && _failureKey.Free == free && _failureKey.Theme == Theme.EffectiveTheme &&
            _failureKey.Accent.Equals(Theme.AccentTextColor))
        {
            return;
        }

        _failureKey = (error, free, Theme.EffectiveTheme, Theme.AccentTextColor);
        _failure.Children.Clear();
        var config = error.Kind == TranslateErrorKind.Config;
        var missing = error.Kind == TranslateErrorKind.NotFound;
        var tint = config ? Theme.Caution() : missing ? Theme.SecondaryText() : Theme.Critical();
        var icon = new FontIcon
        {
            Glyph = config ? Glyphs.Key : missing ? Glyphs.Search : Glyphs.WarningFilled,
            FontSize = 13,
            Foreground = tint,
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
            message.Foreground = tint;
        }

        // 按钮之间 8，离字至少 24（PLAN-v41 样式对齐，mac ProviderCardView 错误卡：一排间距 8、中间另有最少 8 的空）
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Top,
            // 上面 1：12 号字和 13 号的说明按基线对齐
            Margin = new Thickness(16, 1, 0, 0),
        };
        void Dot() => buttons.Children.Add(new TextBlock { Text = "·", FontSize = 12, Foreground = Theme.TertiaryText() });
        if (!config && !missing)
        {
            buttons.Children.Add(LinkButton(T("重试"), () =>
            {
                SpinRetry();
                _retry();
            }));
        }

        if (_useFree is not null)
        {
            if (!missing)
            {
                Dot();
            }

            buttons.Children.Add(LinkButton(T("换一个免费服务"), () => _useFree?.Invoke()));
        }

        if (!config && _service.Kind == TranslateKinds.Ai)
        {
            Dot();
        }

        if (config || _service.Kind == TranslateKinds.Ai)
        {
            buttons.Children.Add(LinkButton(T("打开设置"), _openSettings));
        }

        Grid.SetColumn(message, 1);
        Grid.SetColumn(buttons, 2);
        _failure.Children.Add(icon);
        _failure.Children.Add(message);
        if (buttons.Children.Count > 0)
        {
            _failure.Children.Add(buttons);
        }

        if (appeared && !missing && !Motion.Reduced)
        {
            Wiggle(icon);
        }
    }

    /// <summary>错误行后面的链接：强调色的字，鼠标移上去是手形（mac pointerStyle(.link)）——用正文里的超链接做，按钮换不了光标。</summary>
    private static TextBlock LinkButton(string text, Action run)
    {
        var link = new Hyperlink
        {
            UnderlineStyle = UnderlineStyle.None,
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
        };
        link.Inlines.Add(new Run { Text = text });
        link.Click += (_, _) => run();
        var block = new TextBlock { FontSize = 12 };
        block.Inlines.Add(link);
        return block;
    }

    /// <summary>错误卡整张染色：配置类橙、网络 / 服务类红（0.05 底、0.18 描边）；词典里没有这个词不是出错，不染。</summary>
    private void ApplyTint(TranslateCard card)
    {
        if (card.State == CardState.Failed && card.Error is { } error && error.Kind != TranslateErrorKind.NotFound)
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

    /// <summary>
    /// 滚到底并接着跟（PLAN-v60 §1）。ChangeView 不是当场生效的：字来得快时，下一次更新看到的还是旧位置，会当成用户往上翻过、从此不跟；
    /// 连着叫几次时偶尔还会丢掉一次。所以另记着「在跟」，排好版再看一眼，没到底就补一次。
    /// </summary>
    private void ScrollToEnd()
    {
        _following = true;
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, _scroll.ScrollableHeight, null, disableAnimation: true);
        if (_settling)
        {
            return;
        }

        _settling = true;
        _scroll.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _settling = false;
            if (_following && _textHost.Visibility == Visibility.Visible && !IsNearBottom())
            {
                _scroll.UpdateLayout();
                _scroll.ChangeView(null, _scroll.ScrollableHeight, null, disableAnimation: true);
            }
        });
    }

    /// <summary>往上走了、又不是因为内容变短：是用户翻的，不再跟；翻回底下接着跟。</summary>
    private void NoteScrolled()
    {
        var offset = _scroll.VerticalOffset;
        if (IsNearBottom())
        {
            _following = true;
        }
        else if (offset < _lastOffset - 1)
        {
            _following = false;
        }

        _lastOffset = offset;
    }

    /// <summary>自检用（TranslateAppendProbe）：离底下还有多远。</summary>
    internal double BelowForProbe => _textHost.Visibility == Visibility.Visible ? _scroll.ScrollableHeight - _scroll.VerticalOffset : 0;

    /// <summary>自检用：像用户那样往上翻到顶。</summary>
    internal void ScrollToTopForProbe() => _scroll.ChangeView(null, 0, null, disableAnimation: true);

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

    /// <summary>骨架扫光：1.3 s 一趟，前 2/3 从左扫到右，后 1/3 歇着；「思考中」那行字上同一种扫光（RunThinkingSweep）。</summary>
    private void SetShimmer(bool on)
    {
        if (on == _shimmering)
        {
            return;
        }

        _shimmering = on && !Motion.Reduced;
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
            RunThinkingSweep();
        }
        else if (_sweep is not null)
        {
            _sweepBand?.StopAnimation("Offset");
            _sweep.IsVisible = false;
        }
    }

    /// <summary>
    /// 「思考中」的扫光（PLAN-v41 复查 T6，mac ThinkingLabel：原来是整行一明一暗）：字是次要色，上面一条和字一样宽的带子
    /// （正中 primary 0.55，两头透明）1.3 s 一趟——前 2/3 从左边外面扫到右边外面、后 1/3 歇着，字当遮罩，只亮在笔画上。
    /// 带子是合成层的线性渐变，动它的 Offset；遮罩是 TextBlock.GetAlphaMask()。关了动画效果时没有扫光（_shimmering 是 false）。
    /// </summary>
    private void RunThinkingSweep()
    {
        var width = (float)_thinking.ActualWidth;
        var height = (float)_thinking.ActualHeight;
        if (!_shimmering || width <= 0 || height <= 0)
        {
            return;
        }

        try
        {
            var compositor = ElementCompositionPreview.GetElementVisual(_thinkingHost).Compositor;
            if (_sweep is null || _sweepBand is null)
            {
                _sweepBand = compositor.CreateLinearGradientBrush();
                _sweepBand.MappingMode = CompositionMappingMode.Absolute;
                var masked = compositor.CreateMaskBrush();
                masked.Source = _sweepBand;
                masked.Mask = _thinking.GetAlphaMask();
                _sweep = compositor.CreateSpriteVisual();
                _sweep.Brush = masked;
                ElementCompositionPreview.SetElementChildVisual(_thinkingHost, _sweep);
            }

            _sweep.IsVisible = true;
            _sweep.Size = new Vector2(width, height);
            var ink = Theme.EffectiveTheme == ElementTheme.Dark ? (byte)255 : (byte)0;
            _sweepBand.StartPoint = Vector2.Zero;
            _sweepBand.EndPoint = new Vector2(width, 0);
            _sweepBand.ColorStops.Clear();
            _sweepBand.ColorStops.Add(compositor.CreateColorGradientStop(0f, Theme.Argb(0, ink, ink, ink)));
            _sweepBand.ColorStops.Add(compositor.CreateColorGradientStop(0.5f, Theme.Argb(140, ink, ink, ink)));
            _sweepBand.ColorStops.Add(compositor.CreateColorGradientStop(1f, Theme.Argb(0, ink, ink, ink)));
            var linear = compositor.CreateLinearEasingFunction();
            var travel = compositor.CreateVector2KeyFrameAnimation();
            travel.InsertKeyFrame(0f, new Vector2(-width, 0), linear);
            travel.InsertKeyFrame(2f / 3f, new Vector2(width, 0), linear);
            travel.InsertKeyFrame(1f, new Vector2(width, 0), linear);
            travel.Duration = TimeSpan.FromSeconds(1.3);
            travel.IterationBehavior = AnimationIterationBehavior.Forever;
            _sweepBand.StartAnimation("Offset", travel);
        }
        catch (Exception ex)
        {
            Log.Warn($"translate.thinking-sweep-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 正文超过 8 行时上下渐隐（PLAN-v41 复查 T7，mac ProviderCardView.scroller 的 mask）：下面还有时底部一行高渐隐，滚下去以后顶部也渐隐，
    /// 程度 = 滚过的 / 剩下的 ÷ 一行高（夹在 0–1）；右边滚动条那一条（12，内边距里）不渐隐，滚动条两头不跟着淡。只动透明度、不配颜色。
    /// WinUI 3 没有 OpacityMask：滚动区的视觉渲成两块合成表面（同 Windows 社区工具包 OpacityMaskView 的做法：表面照画、原来的视觉透明度 0；
    /// 点、选字、滚轮照旧落在原来的滚动区上），正文那一块套线性渐变遮罩，挂在正文格的子视觉上。没溢出时整个拆掉、原样显示。
    /// </summary>
    private void UpdateFade()
    {
        var width = (float)_scroll.ActualWidth;
        var height = (float)_scroll.ActualHeight;
        var strip = (float)SideInset;
        var overflow = _textHost.Visibility == Visibility.Visible && _scroll.ScrollableHeight > 0.5 && width > strip && height > 0;
        try
        {
            var scrollVisual = ElementCompositionPreview.GetElementVisual(_scroll);
            if (!overflow)
            {
                if (_fadeOn)
                {
                    ElementCompositionPreview.SetElementChildVisual(_textHost, null);
                    scrollVisual.Opacity = 1;
                    _fadeOn = false;
                }

                return;
            }

            var compositor = scrollVisual.Compositor;
            if (_fadeRoot is null || _fadeSurface is null || _stripSurface is null || _fadeSprite is null || _stripSprite is null || _fadeMask is null)
            {
                _fadeSurface = compositor.CreateVisualSurface();
                _fadeSurface.SourceVisual = scrollVisual;
                _stripSurface = compositor.CreateVisualSurface();
                _stripSurface.SourceVisual = scrollVisual;
                var body = compositor.CreateSurfaceBrush(_fadeSurface);
                body.Stretch = CompositionStretch.None;
                body.HorizontalAlignmentRatio = 0;
                body.VerticalAlignmentRatio = 0;
                var side = compositor.CreateSurfaceBrush(_stripSurface);
                side.Stretch = CompositionStretch.None;
                side.HorizontalAlignmentRatio = 0;
                side.VerticalAlignmentRatio = 0;
                _fadeMask = compositor.CreateLinearGradientBrush();
                _fadeMask.MappingMode = CompositionMappingMode.Absolute;
                var masked = compositor.CreateMaskBrush();
                masked.Source = body;
                masked.Mask = _fadeMask;
                _fadeSprite = compositor.CreateSpriteVisual();
                _fadeSprite.Brush = masked;
                _stripSprite = compositor.CreateSpriteVisual();
                _stripSprite.Brush = side;
                _fadeRoot = compositor.CreateContainerVisual();
                _fadeRoot.Children.InsertAtTop(_fadeSprite);
                _fadeRoot.Children.InsertAtTop(_stripSprite);
            }

            if (!_fadeOn)
            {
                ElementCompositionPreview.SetElementChildVisual(_textHost, _fadeRoot);
                scrollVisual.Opacity = 0;
                _fadeOn = true;
            }

            var left = width - strip;
            _fadeSurface.SourceOffset = Vector2.Zero;
            _fadeSurface.SourceSize = new Vector2(left, height);
            _stripSurface.SourceOffset = new Vector2(left, 0);
            _stripSurface.SourceSize = new Vector2(strip, height);
            _fadeSprite.Size = new Vector2(left, height);
            _stripSprite.Offset = new Vector3(left, 0, 0);
            _stripSprite.Size = new Vector2(strip, height);
            _fadeRoot.Size = new Vector2(width, height);

            var line = (float)LineHeight;
            var top = (float)Math.Clamp(_scroll.VerticalOffset / line, 0, 1);
            var bottom = (float)Math.Clamp((_scroll.ScrollableHeight - _scroll.VerticalOffset) / line, 0, 1);
            var edge = Math.Min(line / height, 0.5f);
            _fadeMask.StartPoint = Vector2.Zero;
            _fadeMask.EndPoint = new Vector2(0, height);
            _fadeMask.ColorStops.Clear();
            _fadeMask.ColorStops.Add(compositor.CreateColorGradientStop(0f, Theme.Argb((byte)Math.Round(255 * (1 - top)), 0, 0, 0)));
            _fadeMask.ColorStops.Add(compositor.CreateColorGradientStop(edge, Theme.Argb(255, 0, 0, 0)));
            _fadeMask.ColorStops.Add(compositor.CreateColorGradientStop(1 - edge, Theme.Argb(255, 0, 0, 0)));
            _fadeMask.ColorStops.Add(compositor.CreateColorGradientStop(1f, Theme.Argb((byte)Math.Round(255 * (1 - bottom)), 0, 0, 0)));
        }
        catch (Exception ex)
        {
            Log.Warn($"translate.body-fade-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 收起 / 展开（PLAN-v41 复查 T9，mac ProviderCardView：正文 .move(edge: .top) + 透明度、settle，外面裁剪）：展开时正文从标题行下面滑下来淡入，
    /// 收起时滑上去淡出；正文格的高同时按同一条曲线从 0 长到正文的高 / 缩到 0，下面的卡和浮窗一路跟着走（2026-12-15 逐帧：原来收起时
    /// 正文滑完、空着的卡还撑着原来的高 0.27 s，下面那张最后一帧跳上来；mac 是整列一起走）。animate 是 false（第一次摆、不在可视树里）时直接到位。
    /// </summary>
    private void ApplyCollapse(bool animate)
    {
        var generation = ++_revealGeneration;
        _bodyHeight?.Stop();
        if (!_collapsed)
        {
            _bodyFrame.Visibility = Visibility.Visible;
            _bodyFrame.Height = double.NaN;
            _card.Padding = new Thickness(0, 7, 0, 8);
            if (animate)
            {
                // 先排一遍才知道正文多高（从往上这么高的地方滑下来）
                _bodyFrame.UpdateLayout();
                AnimateBodyHeight(0, _bodyFrame.ActualHeight, generation, () => _bodyFrame.Height = double.NaN);
                Motion.Reveal(_body, true, (float)_body.ActualHeight);
            }
            else
            {
                ResetBodyVisual();
            }

            return;
        }

        if (!animate)
        {
            _bodyFrame.Visibility = Visibility.Collapsed;
            _bodyFrame.Height = double.NaN;
            _card.Padding = new Thickness(0, 7, 0, 7);
            return;
        }

        void Collapse()
        {
            if (_collapsed && generation == _revealGeneration)
            {
                _bodyFrame.Visibility = Visibility.Collapsed;
                _bodyFrame.Height = double.NaN;
                _card.Padding = new Thickness(0, 7, 0, 7);
            }
        }

        AnimateBodyHeight(_bodyFrame.ActualHeight, 0, generation, Collapse);
        Motion.Reveal(_body, false, (float)_body.ActualHeight, Collapse);
    }

    /// <summary>正文格的高在走的那一段（又点一下时停掉，免得走完时把高设回去）。</summary>
    private Microsoft.UI.Xaml.Media.Animation.Storyboard? _bodyHeight;

    /// <summary>
    /// 正文格的高从 from 走到 to（settle 那根弹簧，同 Motion.HeightFrom），走完调 done；系统关了动画效果时直接到 to 再调 done。
    /// 只认这一次（generation 对得上）的结束。
    /// </summary>
    private void AnimateBodyHeight(double from, double to, int generation, Action done)
    {
        if (MotionCurves.Effective(MotionCurve.Settle, Motion.Reduced) is not { } spring || Math.Abs(from - to) < 0.5)
        {
            _bodyFrame.Height = to;
            done();
            return;
        }

        var animation = Motion.SpringFrames(from, to, spring);
        Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(animation, _bodyFrame);
        Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(animation, "Height");
        var storyboard = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Completed += (_, _) =>
        {
            if (generation != _revealGeneration)
            {
                return;
            }

            storyboard.Stop();
            _bodyFrame.Height = to;
            done();
        };
        _bodyHeight = storyboard;
        storyboard.Begin();
    }

    /// <summary>正文的合成视觉回到原样（收起的动画留下的透明、上移清掉）。</summary>
    private void ResetBodyVisual()
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(_body);
            ElementCompositionPreview.SetIsTranslationEnabled(_body, true);
            visual.StopAnimation("Opacity");
            visual.StopAnimation("Translation");
            visual.Opacity = 1;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
        }
        catch (Exception ex)
        {
            Log.Warn($"translate.body-reset-failed {ex.GetType().Name}");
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
            var sine = visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.37f, 0f), new Vector2(0.63f, 1f));
            blink.InsertKeyFrame(0f, 1f);
            blink.InsertKeyFrame(0.5f, 0.35f, sine);
            blink.InsertKeyFrame(1f, 1f, sine);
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
            // mac Curve.glowOut：easeOut 0.35 s
            fade.InsertKeyFrame(1f, 0f, _comet.Compositor.CreateCubicBezierEasingFunction(Vector2.Zero, new Vector2(0.58f, 1f)));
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
        flash.InsertKeyFrame(1f, 0f, _doneFlash.Compositor.CreateLinearEasingFunction());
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
        var linear = visual.Compositor.CreateLinearEasingFunction();
        flash.InsertKeyFrame(0f, 0f);
        flash.InsertKeyFrame(0.375f, 0.12f, linear);
        flash.InsertKeyFrame(1f, 0f, linear);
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

/// <summary>
/// 朗读中喇叭的波纹（PLAN-v41 复查 T26，mac symbolEffect(.variableColor.iterative.reversing)：一道一道亮起来再退回去）：字体没有能
/// 分层上色的喇叭，用 Volume1 / Volume2 / Volume3 轮换（1 → 2 → 3 → 2 → 1…），一格 0.2 s；平时是 VolumeOutline。翻译浮窗原文那一排、
/// 卡片右上角、读音行的小喇叭共用一个计时器，没有在读的就停。关了动画效果时停在三道波上。
/// ponytail: 一格多久是对着 mac 录屏估的，没量；Speech.Changed 时浮窗先 Reset，重建掉的读音小喇叭不会一直留在表里。
/// </summary>
internal static class SpeakerWave
{
    private static readonly string[] Frames = { Glyphs.VolumeWave1, Glyphs.VolumeWave2, Glyphs.VolumeWave3, Glyphs.VolumeWave2 };
    private static readonly HashSet<FontIcon> Icons = new();
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _timer;
    private static int _frame;

    public static void Set(FontIcon icon, bool speaking)
    {
        if (!speaking)
        {
            Icons.Remove(icon);
            icon.Glyph = Glyphs.VolumeOutline;
            if (Icons.Count == 0)
            {
                _timer?.Stop();
            }

            return;
        }

        if (Motion.Reduced)
        {
            icon.Glyph = Glyphs.VolumeWave3;
            return;
        }

        icon.Glyph = Frames[_frame];
        if (Icons.Add(icon) && _timer is not { IsRunning: true })
        {
            if (_timer is null)
            {
                _timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
                _timer.Interval = TimeSpan.FromMilliseconds(200);
                _timer.IsRepeating = true;
                _timer.Tick += (_, _) => Step();
            }

            _timer.Start();
        }
    }

    /// <summary>朗读开始 / 结束时（Speech.Changed）先清掉：各处接着按眼下在不在读重新 Set。</summary>
    public static void Reset()
    {
        Icons.Clear();
        _timer?.Stop();
    }

    private static void Step()
    {
        _frame = (_frame + 1) % Frames.Length;
        foreach (var icon in Icons)
        {
            icon.Glyph = Frames[_frame];
        }
    }
}
