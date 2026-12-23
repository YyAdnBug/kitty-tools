// 翻译浮窗（照 mac TranslatePanelView，PLAN-v9-translate 8b–8d）：三层、没有分割线（内边距 12、层间距 10）——
// 顶栏：两个 28 高的语言胶囊（显示实际语言，自动时带「自动」标签）+ 圆形互换钮（转半圈、两个胶囊滑着换位），右边是复制即译开着时的
// 状态胶囊（点一下关掉）、图钉、「⋯」菜单（翻译历史 Ctrl+H、清空历史…、导出、条数、复制即译、设置… Ctrl+,）；
// 原文框（一行起步、跟着字数长到四行，再多在框里滚，PLAN-v49；Enter 翻译，Shift+Enter / Ctrl+Enter 换行；只在出乎所选时写一行方向说明）
// + 有字才出来的一行操作（朗读原文、复制原文、记成便签（PLAN-v29 N1，便签开着时）、清空 ｜
// 收藏 Ctrl+D、划词来的「替换原文」），原文改过还没重译时右下角才出「翻译 ↩」；下面是各服务的结果卡（TranslateCardView，折叠按服务记住）。
// 翻译历史（TranslateHistoryView）整块替换结果区，原文区不动。宽 420 起（只能往宽里拖，记住），高度随内容（TranslateSession.PanelHeight：
// 最矮 220，结果卡不超过三张时全放下、多于三张时至少放下前三张）。字号可调（Ctrl+= / Ctrl+- / Ctrl+0）。
// 位置：输入翻译总在上次的位置；划词、复制即译、截图翻译照「浮窗位置」（跟随鼠标 / 上次位置）。复制即译只露出、不激活。
// 按键在根上统一分发（PreviewKeyDown，焦点在卡片正文、按钮上也灵；历史开着时先给它）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using Windows.System;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using Color = Windows.UI.Color;

namespace KittyTools;

internal sealed partial class TranslateWindow : Window
{
    /// <summary>最窄 360（默认 420，TranslateSession.DefaultWidth；PLAN-v41 样式对齐，mac minSize 360）。</summary>
    private const int MinWidthDip = 360;
    private const double EmptyHeight = 200;

    /// <summary>带符号的空状态四周留白（mac emptyStateInset）；还没翻译时是猫趴在底边，底下不留（EmptyState.WithCat 自己留左右和上）。</summary>
    private const double EmptyInset = 20;

    /// <summary>结果区底下留的那一点（卡片、空状态）。</summary>
    private const double ResultsBottom = 2;

    /// <summary>窗口边框（量出来的内容高再加它才是外框）。</summary>
    private const double FrameDip = 8;

    /// <summary>原文框：上下各留 8，输入区、方向说明、那排按钮之间 6，按钮排定高 24（mac sourceArea）。</summary>
    private const double SourcePadding = 8;
    private const double SourceSpacing = 6;
    private const double SourceBarHeight = 24;

    /// <summary>主键盘上的 , = -（VirtualKey 里没有名字）。</summary>
    private const VirtualKey OemComma = (VirtualKey)188;
    private const VirtualKey OemPlus = (VirtualKey)187;
    private const VirtualKey OemMinus = (VirtualKey)189;

    private static string SourcePlaceholder => T("输入或粘贴文字，Enter 翻译，Shift+Enter 换行");
    private static string MissedPlaceholder => T("没取到选中的文字，可以直接输入或粘贴");

    private readonly TranslateCoordinator _coordinator = new();
    private readonly Dictionary<string, TranslateCardView> _cardViews = new();

    private readonly Grid _root;
    private readonly StackPanel _chrome;
    private readonly Grid _topBar;
    private readonly StackPanel _languages;
    private readonly Button _sourcePill;
    private readonly Button _targetPill;
    private readonly Button _swap;
    private readonly FontIcon _swapIcon;
    private readonly Button _copyBadge;
    private readonly StackPanel _tools;
    private readonly Button _pin;
    private readonly FontIcon _pinIcon;
    private readonly Border _sourceBox;
    private readonly StackPanel _sourceStack;
    private readonly Grid _sourceBar;
    private readonly Border _sourceRestRing;
    private readonly Border _sourceFocusRing;
    private readonly Grid _sourceGlow;
    private readonly TextBox _source;
    private readonly TextBlock _note;
    private readonly Button _speakSource;
    private readonly FontIcon _speakIcon;
    private readonly Button _copySource;
    private readonly Button _noteSource;
    private readonly Button _clearSource;
    private readonly Button _star;
    private readonly FontIcon _starIcon;
    private readonly Button _replace;
    private readonly Button _overlay;
    private readonly Button _translateCapsule;
    private readonly ScrollViewer _cardsScroll;
    private readonly StackPanel _cardsPanel;
    private readonly Grid _emptyHost;
    private readonly TranslateHistoryView _history;

    private HWND _hwnd;
    private HWND _previousForeground;
    /// <summary>这一次拿键盘的呼出（输入翻译、划词）：呼出前点开的慢程序启动完抢走前台时拿回来（PLAN-v41 复查 C3，mac LaunchSteal）；收起就放掉。</summary>
    private LaunchSteal? _launchSteal;
    private bool _visible;
    private bool _hiding;
    private bool _noActivate;
    private bool _resizing;
    private readonly PanelResize _resize;
    private bool _quietSource;
    private bool _composing;
    /// <summary>原文框底下那排按钮该不该在（正在淡出的那一会儿已经是 false）。</summary>
    private bool _barShown;
    /// <summary>原文框（连框）走完动画多高。</summary>
    private double _sourceHeight;
    private Storyboard? _sourceGrow;
    private bool _historyVisible;
    private int _holdOpen;
    private int _swaps;
    private string _emptyKey = string.Empty;
    private string _autoTagsKey = string.Empty;
    private bool _autoTagsFit = true;
    private int _widthDip = (int)TranslateSession.DefaultWidth;
    private (int X, int Y)? _dragStartCursor;
    private (int X, int Y)? _dragStartWindow;

    public TranslateWindow()
    {
        Title = T("{0} 翻译", Paths.ProductName);
        _root = new Grid { RequestedTheme = Theme.ElementTheme };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // ---- 顶栏
        _sourcePill = LanguagePill(T("源语言"));
        _sourcePill.Click += (_, _) => ShowLanguageMenu(_sourcePill, target: false);
        _targetPill = LanguagePill(T("目标语言"));
        _targetPill.Click += (_, _) => ShowLanguageMenu(_targetPill, target: true);
        _swapIcon = new FontIcon { Glyph = Glyphs.Swap, FontSize = 11, FontWeight = FontWeights.SemiBold };
        _swap = new Button
        {
            Content = _swapIcon,
            Width = 24,
            Height = 24,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(0),
            Background = Theme.Brush("Kitty.Fill.Control", Theme.Argb(15, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Plain(_swap, Theme.PrimaryText());
        // 按下缩到 0.97（PLAN-v41 复查 T1，mac PressScale：互换钮、复制即译胶囊、「翻译 ↩」、空状态的主按钮）
        Motion.PressScale(_swap);
        _swap.Click += (_, _) => SwapLanguages();
        ToolTipService.SetToolTip(_swap, T("交换语言"));
        AutomationProperties.SetName(_swap, T("交换语言"));
        _languages = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        _languages.Children.Add(_sourcePill);
        _languages.Children.Add(_swap);
        _languages.Children.Add(_targetPill);

        _copyBadge = new Button
        {
            Content = L10n.Id("translate.copyBadge", "复制即译"),
            Height = 22,
            MinHeight = 0,
            MinWidth = 0,
            Padding = new Thickness(10, 0, 10, 0),
            FontSize = Theme.Size.Caption,
            FontWeight = FontWeights.Medium,
            CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Motion.PressScale(_copyBadge);
        _copyBadge.Click += (_, _) => SetCopyTranslate(false);
        ToolTipService.SetToolTip(_copyBadge, T("复制即译已开启：复制文字后自动翻译。点一下关闭"));
        AutomationProperties.SetName(_copyBadge, T("复制即译已开启，点一下关闭"));

        _pinIcon = new FontIcon { Glyph = Glyphs.Pin, FontSize = 13 };
        _pin = IconButton(_pinIcon, T("固定浮窗"));
        _pin.Click += (_, _) => TogglePin();
        // 「⋯」的字形贴着点击框的右边（PLAN-v41 复查 T29，mac MoreMenu：frame(alignment: .trailing) + padding(.trailing, -1.5)）：顶栏最右的东西
        // 贴外缘（离窗口 12），和左边贴着外缘的语言胶囊对称；-1.5 让掉字形右边的留白
        var more = IconButton(
            new FontIcon { Glyph = Glyphs.More, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -1.5, 0) },
            T("更多：翻译历史、导出、复制即译、设置"));
        more.HorizontalContentAlignment = HorizontalAlignment.Right;
        var moreMenu = new MenuFlyout();
        moreMenu.Opening += (_, _) => BuildMoreMenu(moreMenu);
        more.Flyout = moreMenu;
        _tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _tools.Children.Add(_pin);
        _tools.Children.Add(more);

        _topBar = new Grid { ColumnSpacing = 8, Height = 28, Background = new SolidColorBrush(Colors.Transparent) };
        _topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_copyBadge, 1);
        Grid.SetColumn(_tools, 2);
        _topBar.Children.Add(_languages);
        _topBar.Children.Add(_copyBadge);
        _topBar.Children.Add(_tools);
        _topBar.PointerPressed += OnTopBarPointerPressed;
        _topBar.PointerMoved += OnTopBarPointerMoved;
        _topBar.PointerReleased += (_, _) => EndDrag();
        _topBar.PointerCaptureLost += (_, _) => EndDrag();

        // ---- 原文框：输入框 + 方向说明 + 一行操作，外面一层画底和焦点环
        _source = new TextBox
        {
            PlaceholderText = SourcePlaceholder,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            // 第一行字离框顶 8 + 6（PLAN-v41 样式对齐，mac 原文框 padding(.top, 6)）；多高跟着字数，一行到四行（ApplyFontScale）
            Padding = new Thickness(12, TranslateSession.SourceInset, 12, TranslateSession.SourceInset),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Top,
        };
        SearchLine.MakePlain(_source);
        // 占位字是 tertiary（mac；WinUI 默认是 secondary）
        foreach (var key in new[] { "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused" })
        {
            _source.Resources[key] = Theme.TertiaryText();
        }
        ScrollViewer.SetVerticalScrollBarVisibility(_source, ScrollBarVisibility.Auto);
        AutomationProperties.SetName(_source, T("原文"));
        _source.TextChanged += (_, _) =>
        {
            if (!_quietSource)
            {
                _coordinator.SetSource(_source.Text);
            }
        };
        _source.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnSourceKeyDown), handledEventsToo: true);
        _source.TextCompositionStarted += (_, _) =>
        {
            _composing = true;
            SourceRing(true);
        };
        _source.TextCompositionEnded += (_, _) => _composing = false;
        // 原文框平时是中性的细线（PLAN-v26 T5，同 mac 0.10.3 5a937500）：呼出后在框里点过、改过字、在组字才亮强调色焦点环
        // （键盘焦点照旧在框里）；带进来的原文、按 Enter 翻、焦点离开都回到中性
        _source.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => SourceRing(true)), handledEventsToo: true);
        _source.LostFocus += (_, _) => SourceRing(false);
        _source.Loaded += (_, _) =>
        {
            // 占位只占一行（空框一行高）：窄的时候末尾省略，不折行
            if (Placeholder(_source) is { } placeholder)
            {
                placeholder.TextWrapping = TextWrapping.NoWrap;
                placeholder.TextTrimming = TextTrimming.CharacterEllipsis;
            }

            if (_visible && !_noActivate)
            {
                FocusSource();
            }
        };

        _note = new TextBlock
        {
            FontSize = Theme.Size.Caption,
            Foreground = Theme.SecondaryText(),
            Margin = new Thickness(12, 0, 12, 0),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };

        _speakIcon = new FontIcon { Glyph = Glyphs.Volume, FontSize = 13 };
        _speakSource = IconButton(_speakIcon, T("朗读原文"));
        // 原文是一个英文词时放真人发音（设置里的口音，PLAN-v14 V7），别的用系统声音
        _speakSource.Click += (_, _) =>
        {
            if (SpeechText.EnglishWord(_coordinator.SourceText, _coordinator.SourceLanguage) is { } word)
            {
                Speech.ToggleWord(word);
                return;
            }

            Speech.Toggle(
                _coordinator.SourceText, _coordinator.SourceLanguage?.Code() ?? SettingsService.Current.TranslateSource);
        };
        _copySource = IconButton(new FontIcon { Glyph = Glyphs.Copy, FontSize = 13 }, T("复制原文"));
        _copySource.Click += (_, _) => CopySource();
        // 记成便签（PLAN-v29 N1，mac 原文那一排）：把原文记成一条新便签；跟着便签的开关（RefreshSourceArea）
        _noteSource = IconButton(new FontIcon { Glyph = Glyphs.NoteFromSelection, FontSize = 13 }, T("记成便签"));
        _noteSource.Click += (_, _) => NotesHost.RecordAsNote(_coordinator.SourceText);
        _clearSource = IconButton(new FontIcon { Glyph = Glyphs.ClearInput, FontSize = 13 }, T("清空"));
        _clearSource.Click += (_, _) =>
        {
            // 先把框里的字拿掉：下面那一句会重新量框高
            SetSourceQuietly(string.Empty);
            _coordinator.BeginInput();
            FocusSource();
        };
        _starIcon = new FontIcon { Glyph = Glyphs.Star, FontSize = 13 };
        _star = IconButton(_starIcon, T("收藏这次翻译（Ctrl+D），在历史里可以只看收藏"));
        _star.Click += (_, _) => _coordinator.ToggleFavorite();
        _replace = TextActionButton(Glyphs.ReplaceBack, T("替换原文"));
        _replace.Click += (_, _) => ReplaceOriginal();
        ToolTipService.SetToolTip(_replace, T("用第一个翻译成功的服务的译文替换原文"));
        AutomationProperties.SetName(_replace, T("替换原文"));
        // 截图翻译来的：「盖回原图」（PLAN-v41 R210，mac bbf72a35；显式键：设置里的选单项也叫「盖回原图」，英文那边是选项，这里是动作）
        _overlay = TextActionButton(Glyphs.Image, L10n.Id("translate.overlayButton", "盖回原图"));
        _overlay.Click += (_, _) =>
        {
            if (_coordinator.OverlayShot is { } shot)
            {
                TranslateHost.OverlayInPlace(shot);
            }
        };
        ToolTipService.SetToolTip(_overlay, T("把译文按原来的位置盖回刚才截的图上，钉在框选的原处"));
        _translateCapsule = TranslateCapsule();
        Motion.PressScale(_translateCapsule);
        _translateCapsule.Click += (_, _) => _coordinator.Start();

        // 原文那一排（PLAN-v41 样式对齐，mac 一排 spacing 12、左 10 右 12、无边框图标）：Windows 的图标钮是 24 宽、字形 13 居中，
        // 所以图标之间 4（字形之间约 12），左边 6（朗读的字形左缘落在 12，和原文同一条线），右边 6（星标的字形右缘落在 12）
        var leftActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        leftActions.Children.Add(_speakSource);
        leftActions.Children.Add(_copySource);
        leftActions.Children.Add(_noteSource);
        leftActions.Children.Add(_clearSource);
        var rightActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        rightActions.Children.Add(_star);
        rightActions.Children.Add(_replace);
        rightActions.Children.Add(_overlay);
        rightActions.Children.Add(_translateCapsule);
        // 实心胶囊按形状对角：离原文框右边 8（比图标那条线往外 4，mac padding(.trailing, -4)）
        _translateCapsule.Margin = new Thickness(0, 0, -4, 0);
        _sourceBar = new Grid { Height = SourceBarHeight, Margin = new Thickness(6, 0, 6, 0), Visibility = Visibility.Collapsed };
        _sourceBar.Children.Add(leftActions);
        _sourceBar.Children.Add(rightActions);

        // 靠上放：框的高走在半路时，放不下的那一截从下边裁掉
        _sourceStack = new StackPanel { Spacing = SourceSpacing, VerticalAlignment = VerticalAlignment.Top };
        _sourceStack.Children.Add(_source);
        _sourceStack.Children.Add(_note);
        _sourceStack.Children.Add(_sourceBar);
        // 窗口拖宽拖窄、第一次真排出来：折几行变了，跟着重新量
        _sourceStack.SizeChanged += (_, _) =>
        {
            FitSource(barStays: _barShown);
            ResizeToContent();
        };
        var corner = Theme.Corner("Kitty.Corner.Card").TopLeft;
        _sourceBox = new Border
        {
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
            CornerRadius = new CornerRadius(corner),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Colors.Transparent),
            Padding = new Thickness(0, SourcePadding, 0, SourcePadding),
            Child = _sourceStack,
        };
        // 平时那圈中性的线、焦点环、外面一圈光各是一层，换的时候 0.12 s 淡变（PLAN-v41 复查 T2，mac InputBox：1 pt 强调色 0.55 描边 +
        // 强调色 0.18 外发光，easeOut 0.12）。光画在框底下（框底是半透明的，里面那一半也透出来），线叠在框上
        _sourceRestRing = SourceRingLayer(corner, 0, SourceRest(), 1);
        _sourceFocusRing = SourceRingLayer(corner, 0, null, 0);
        _sourceGlow = new Grid { IsHitTestVisible = false, Opacity = 0 };
        foreach (var (inset, _) in GlowRings)
        {
            _sourceGlow.Children.Add(SourceRingLayer(corner, inset, null, 1));
        }

        _sourceGlow.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) };
        var sourceFrame = new Grid();
        sourceFrame.Children.Add(_sourceGlow);
        sourceFrame.Children.Add(_sourceBox);
        sourceFrame.Children.Add(_sourceRestRing);
        sourceFrame.Children.Add(_sourceFocusRing);

        _chrome = new StackPanel { Spacing = 10, Padding = new Thickness(12, 12, 12, 0) };
        _chrome.Children.Add(_topBar);
        _chrome.Children.Add(sourceFrame);
        _root.Children.Add(_chrome);

        // ---- 结果区：卡片 / 空状态 / 历史
        _cardsPanel = new StackPanel { Spacing = 10, Padding = new Thickness(12, 0, 12, 10) };
        // 卡片收起的动画走完才收布局（TranslateCardView.ApplyCollapse）：卡片堆变矮时浮窗跟着改高度
        _cardsPanel.SizeChanged += (_, _) => ResizeToContent();
        _cardsScroll = new ScrollViewer
        {
            Content = _cardsPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            IsTabStop = false,
        };
        // 铺满结果区：猫趴在浮窗的底边（浮窗的高按 EmptyHeight 算，MeasureHeights）
        _emptyHost = new Grid();
        _history = new TranslateHistoryView(
            entry =>
            {
                SetSourceQuietly(entry.Source);
                ShowHistory(false);
                _coordinator.Translate(entry.Source);
            },
            () => ShowHistory(false),
            () => AppWindow.Id,
            hold => _holdOpen += hold ? 1 : -1)
        {
            Visibility = Visibility.Collapsed,
            // 历史一直铺到浮窗底边：底下那一点只给卡片和空状态留（mac .padding(.bottom, showsHistory ? 0 : 2)）
            Margin = new Thickness(0, 0, 0, -ResultsBottom),
        };
        var results = new Grid { Margin = new Thickness(0, 10, 0, ResultsBottom) };
        results.Children.Add(_cardsScroll);
        results.Children.Add(_emptyHost);
        results.Children.Add(_history);
        Grid.SetRow(results, 1);
        _root.Children.Add(results);
        _root.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnRootPreviewKeyDown), handledEventsToo: true);

        Content = _root;
        SystemBackdrop = new AcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = true;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        // REVIEW R64 A：Alt+F4 当成收起（真关了 TranslateHost 还指着这扇窗，之后的翻译热键都失灵到重启）。
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            Hide(restoreForeground: true);
        };

        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        Activated += OnActivated;
        AppWindow.Changed += OnWindowChanged;
        // 拖边改大小（PLAN-v14 V9 V10）：左右改宽（420 起）、下边定「最高多高」，顶边不动；拖的时候不按内容改高度
        _resize = new PanelResize(_hwnd, () =>
        {
            var display = Displays.AtWindow(_hwnd);
            var visible = display.Work.Height / display.Scale;
            return new PanelSizeLimits(MinWidthDip, double.MaxValue, TranslateSession.MinHeight, visible - 24);
        });
        _resize.Ended += (_, heightChanged) =>
        {
            if (heightChanged)
            {
                var scale = Displays.AtWindow(_hwnd).Scale;
                SettingsService.Current.TranslateWindowMaxHeight = Math.Round(AppWindow.Size.Height / (scale <= 0 ? 1 : scale));
                SettingsService.Save();
                Log.Info("translate.resized height=True");
            }

            SaveGeometry();
            ResizeToContent();
        };
        _coordinator.Changed += OnCoordinatorChanged;
        _coordinator.Copied += id =>
        {
            if (_cardViews.TryGetValue(id, out var view))
            {
                view.FlashCopy();
            }
        };
        _coordinator.Announce += Announce;
        Speech.Changed += OnSpeechChanged;
        _widthDip = Math.Max(MinWidthDip, (int)Math.Round(SettingsService.Current.TranslateWindowWidth));
        ApplyFontScale();
        RefreshAll();
    }

    public bool IsVisible => _visible;

    /// <summary>最近一次翻译的原文（复制即译拿它去重）。</summary>
    public string? TranslatedSource => _coordinator.TranslatedSource;

    public void MarkLanguagesChanged()
    {
        if (_visible)
        {
            if (_coordinator.SourceText.Trim().Length > 0)
            {
                _coordinator.Start();
            }
        }
        else
        {
            _coordinator.LanguageChanged = true;
        }
    }

    public void AuditAccessibility() => AccessibilityAudit.Run(_root, "translate");

    // ---- 入口

    /// <summary>输入翻译：保留上次的原文和结果、原文全选（直接打字就替换），上次收起时中断的卡重跑；总在上次的位置。划词没取到字时清空。</summary>
    public void ShowInput(bool missedSelection)
    {
        _noActivate = false;
        RemoveNoActivateStyle();
        if (missedSelection)
        {
            _coordinator.BeginInput(missedSelection: true);
        }
        else
        {
            _coordinator.ResumeInput();
        }

        SetSourceQuietly(_coordinator.SourceText);
        ShowCore(activate: true, Placement.Last);
        ActivateWindow();
        FocusSource();
        _source.SelectAll();
    }

    public void ShowSelection(string text, ReplaceTarget? replace)
    {
        _noActivate = false;
        RemoveNoActivateStyle();
        SetSourceQuietly(text);
        _coordinator.Translate(text, replace);
        ShowCore(activate: true, ConfiguredPlacement);
        ActivateWindow();
        FocusSource();
    }

    public void ShowText(string text, bool fromCopy)
    {
        _noActivate = fromCopy;
        SetSourceQuietly(text);
        _coordinator.Translate(text, fromCopy: fromCopy);
        if (fromCopy)
        {
            ApplyNoActivateStyle();
            ShowCore(activate: false, ConfiguredPlacement);
            PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)4); // SW_SHOWNOACTIVATE
            OutsideClickHook.Install(_hwnd, OnOutsideClick);
            ResizeToContent();
            return;
        }

        RemoveNoActivateStyle();
        ShowCore(activate: true, ConfiguredPlacement);
        ActivateWindow();
        FocusSource();
    }

    /// <summary>剪贴板里的「翻译」（Ctrl+T）：浮窗只露出、不抢焦点，剪贴板面板留着（PLAN §7.4）；点浮窗外面自己收起。</summary>
    public void ShowTextPassive(string text)
    {
        _noActivate = true;
        ApplyNoActivateStyle();
        SetSourceQuietly(text);
        _coordinator.Translate(text);
        ShowCore(activate: false, ConfiguredPlacement);
        PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)4); // SW_SHOWNOACTIVATE
        OutsideClickHook.Install(_hwnd, OnOutsideClick);
        ResizeToContent();
    }

    /// <summary>
    /// 划词翻译并替换为了取词收起的、固定着的浮窗，替换完原样露回来（PLAN-v11 C5，同 mac）：不抢焦点（前台留在刚替换完的程序）、
    /// 不重新翻译，回到上次的位置。
    /// </summary>
    public void Reappear()
    {
        if (_visible)
        {
            return;
        }

        _noActivate = true;
        ShowCore(activate: false, Placement.Last);
        OutsideClickHook.Install(_hwnd, OnOutsideClick);
        ResizeToContent();
    }

    /// <summary>不激活露出的浮窗（复制即译、剪贴板里的翻译）点到外面：固定着就不收（同 mac OverlayPanel.clickedOutside）。</summary>
    private void OnOutsideClick()
    {
        if (!SettingsService.Current.TranslatePinned)
        {
            Hide(restoreForeground: false);
        }
    }

    public void ToggleInput()
    {
        if (_visible && !_noActivate)
        {
            Hide(restoreForeground: true);
            return;
        }

        ShowInput(missedSelection: false);
    }

    public void Hide(bool restoreForeground)
    {
        if (!_visible)
        {
            return;
        }

        // 翻译历史里 ↑↓ 排着要念的那一行不念了（PLAN-v30 §3）
        ScreenReader.Cancel();

        _hiding = true;
        try
        {
            _visible = false;
            _launchSteal?.End();
            _launchSteal = null;
            OutsideClickHook.Uninstall();
            Speech.Stop();
            if (_historyVisible)
            {
                ShowHistory(false);
            }

            _heightTimer?.Stop();
            SaveGeometry();
            _coordinator.Cancel();
            // 截图翻译交过来的那块图不留着（点了「盖回原图」的那一次自己拿着它，PLAN-v41 R210）
            _coordinator.OverlayShot = null;
            // 收起前整块先透明（PLAN-v41 复查 C2，mac a9426e4b）：上面 Cancel 把卡片标成「已中断」，不透明的话 DWM 留着的最后一帧就是红字，
            // 再打开时先露出它；ShowCore 里的入场从 0 淡回来
            var root = ElementCompositionPreview.GetElementVisual(_root);
            root.StopAnimation("Opacity");
            root.Opacity = 0;
            AppWindow.Hide();
            IdleReclaimer.Schedule();
            Log.Info($"translate.hide restore={restoreForeground}");
            if (restoreForeground && _previousForeground != default && !_noActivate)
            {
                Foreground.Restore(_previousForeground);
            }
        }
        finally
        {
            _hiding = false;
        }
    }

    /// <summary>宽和位置不管哪种「浮窗位置」都记（输入翻译总在上次的位置）。</summary>
    public void SaveGeometry()
    {
        var settings = SettingsService.Current;
        var position = AppWindow.Position;
        if (Math.Abs(settings.TranslateWindowWidth - _widthDip) < 1 &&
            (int)settings.TranslateWindowX == position.X && (int)settings.TranslateWindowY == position.Y)
        {
            return;
        }

        settings.TranslateWindowWidth = _widthDip;
        settings.TranslateWindowX = position.X;
        settings.TranslateWindowY = position.Y;
        SettingsService.Save();
    }

    /// <summary>浮窗出现在哪：屏幕上方（默认）/ 跟随鼠标 / 上次的位置。</summary>
    private enum Placement
    {
        Top,
        Pointer,
        Last,
    }

    /// <summary>「浮窗位置」（top / mouse / last，同 mac；旧的 pointer 也认，认不出的按默认的屏幕上方）：划词、复制即译、截图翻译、剪贴板「翻译」用它。</summary>
    private static Placement ConfiguredPlacement => PanelPositions.Normalize(SettingsService.Current.TranslateWindowPosition) switch
    {
        PanelPositions.Mouse => Placement.Pointer,
        PanelPositions.Last => Placement.Last,
        _ => Placement.Top,
    };

    private void ShowCore(bool activate, Placement placement)
    {
        IdleReclaimer.Cancel();
        // 收起前改高度的弹簧没走完：停掉，不然露出来以后被拖回上一次的位置和高度（同 mac 3bc57bae）
        _heightTimer?.Stop();
        _root.RequestedTheme = Theme.ElementTheme;
        var before = Foreground.Get();
        _previousForeground = before != default && !Foreground.IsOurs(before) ? before : default;
        // 拿键盘的呼出才记（复制即译不激活）；开着时再按快捷键也算一次呼出
        if (activate)
        {
            if (_visible && _launchSteal is not null)
            {
                _launchSteal.Summoned();
            }
            else
            {
                _launchSteal?.End();
                _launchSteal = new LaunchSteal();
            }
        }

        ApplyFontScale();
        // 收着时可能在设置里「恢复默认大小」过：宽照设置里的
        if (!_visible)
        {
            _widthDip = Math.Max(MinWidthDip, (int)Math.Round(SettingsService.Current.TranslateWindowWidth));
        }

        RefreshAll();
        Place(placement);
        if (!_visible)
        {
            _visible = true;
            // 内容刚刷新过，直接露面的第一帧偶尔是窗口的底色（浅色一块白、深色一块黑，--overlay-screen-test 量到）：
            // 隐身着露面、画上之后再显形，入场从显形开始（WindowReveal）
            ElementCompositionPreview.GetElementVisual(_root).Opacity = 0;
            WindowReveal.WhenDrawn(this, () =>
            {
                if (activate)
                {
                    AppWindow.Show();
                }
                else
                {
                    ApplyNoActivateStyle();
                    PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)4);
                }
            }, Enter);
        }
        else
        {
            Enter();
        }

        Log.Info($"translate.show activate={activate}");
    }

    /// <summary>
    /// 入场：透明度 0→1 + 内容从上方 6 落下，settle 带 0.12 的回弹（同剪贴板、启动器，mac OverlayPanel.animateIn；2026-12-15 前是 glide 0.26 / 0.10）；
    /// 减弱动画时只淡入；开了「呼出面板时挤压弹开」时挤压弹开。收起时整块置了透明（Hide），
    /// 入场自己从 0 淡回 1；这里先放回 1 兜底（入场出错时不至于一直看不见）——和入场在同一拍里，露出来的第一帧还是收起时的透明
    /// </summary>
    private void Enter()
    {
        if (!_visible)
        {
            return;
        }

        ElementCompositionPreview.GetElementVisual(_root).Opacity = 1;
        if (SettingsService.Current.PanelSqueezeEntrance)
        {
            Motion.SqueezeIn(_root);
        }
        else
        {
            // 原地淡入（同 OverlayWindow.Enter）
            Motion.Appear(_root);
        }
    }

    /// <summary>
    /// 慢程序启动时抢走前台的那一下（PLAN-v41 复查 C3，同 OverlayWindow.Reclaim）：前台先还给呼出前的程序（慢程序开在它后面，
    /// 替换原文照旧落回它），再把浮窗拿回来、焦点回原文框。这一会儿鼠标键按下了（点了别处）、浮窗收了就不拿。
    /// </summary>
    private bool Reclaim()
    {
        if (_previousForeground != default && PInvoke.IsWindow(_previousForeground))
        {
            Foreground.Restore(_previousForeground);
        }

        if (!_visible || _hiding || LaunchSteal.MouseButtonDown())
        {
            return false;
        }

        ActivateWindow();
        return PInvoke.GetForegroundWindow() == _hwnd;
    }

    private void ActivateWindow()
    {
        Activate();
        Foreground.Restore(_hwnd);
        DispatcherQueue.TryEnqueue(FocusSource);
    }

    private void FocusSource()
    {
        if (_historyVisible)
        {
            _history.FocusSearch();
            return;
        }

        if (!_source.Focus(FocusState.Programmatic))
        {
            _ = FocusManager.TryFocusAsync(_source, FocusState.Programmatic);
        }
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated && _visible && !_hiding &&
            !SettingsService.Current.TranslatePinned && !_noActivate && _holdOpen <= 0)
        {
            // 呼出前点开的慢程序启动完抢走前台的那一下（PLAN-v41 复查 C3）不收、拿回来；鼠标键按没按着要在这一刻读。
            // 等这一轮激活换完再看前台是谁（同 OverlayWindow），所以别的失焦晚一拍收
            var click = LaunchSteal.MouseButtonDown();
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_visible || _hiding)
                {
                    return;
                }

                var foreground = PInvoke.GetForegroundWindow();
                if (foreground == _hwnd || (_launchSteal?.Steals(foreground, click) == true && Reclaim()))
                {
                    return;
                }

                Hide(restoreForeground: false);
            });
            return;
        }

        if (args.WindowActivationState == WindowActivationState.CodeActivated && _visible && !_noActivate)
        {
            DispatcherQueue.TryEnqueue(FocusSource);
        }
    }

    /// <summary>拖边改宽：记住；比 420 窄就弹回 420（B16）。</summary>
    private void OnWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidSizeChange || _resizing || sender.Size.Width <= 0)
        {
            return;
        }

        var scale = Displays.AtWindow(_hwnd).Scale;
        var width = (int)Math.Round(sender.Size.Width / scale);
        var changed = Math.Max(MinWidthDip, width) != _widthDip;
        _widthDip = Math.Max(MinWidthDip, width);
        if (changed)
        {
            // 拖宽拖窄：「自动」小字放不放得下要重新量（C5）
            UpdateHeader();
        }

        if (width < MinWidthDip)
        {
            DispatcherQueue.TryEnqueue(ResizeToContent);
        }
    }

    // ---- 按键

    private void OnRootPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Handled || _composing || e.Key == (VirtualKey)0xE5)
        {
            return;
        }

        var control = IsDown(VirtualKey.Control) && !IsDown(VirtualKey.Menu);
        var shift = IsDown(VirtualKey.Shift);
        if (_historyVisible && _history.HandleKey(e, control, shift))
        {
            e.Handled = true;
            return;
        }

        var handled = true;
        switch (e.Key)
        {
            case VirtualKey.Escape:
                Hide(restoreForeground: true);
                break;
            case VirtualKey.H when control:
                ShowHistory(!_historyVisible);
                break;
            case OemComma when control:
                TranslateHost.OpenSettings();
                break;
            case VirtualKey.R when control:
                if (_coordinator.SourceText.Trim().Length == 0)
                {
                    SystemSound.Beep();
                }
                else
                {
                    // 绕过短时缓存、用新结果覆盖（PLAN-v29 T1）
                    _coordinator.Start(fresh: true);
                }

                break;
            case VirtualKey.D when control && !_historyVisible:
                if (!_coordinator.ToggleFavorite())
                {
                    SystemSound.Beep();
                }

                break;
            case VirtualKey.P when control:
                TogglePin();
                break;
            case VirtualKey.W when control:
                Hide(restoreForeground: true);
                break;
            case OemPlus or VirtualKey.Add when control: // Ctrl+= / 小键盘 +
                SetFontScale(SettingsService.Current.TranslateFontScale + 0.1);
                break;
            case OemMinus or VirtualKey.Subtract when control: // Ctrl+- / 小键盘 -
                SetFontScale(SettingsService.Current.TranslateFontScale - 0.1);
                break;
            case VirtualKey.Number0 or VirtualKey.NumberPad0 when control:
                SetFontScale(1.0);
                break;
            case >= VirtualKey.Number1 and <= VirtualKey.Number9 when control:
                var index = (int)e.Key - (int)VirtualKey.Number1;
                if (index >= _coordinator.Cards.Count || !_coordinator.CopyCard(_coordinator.Cards[index].Service.Id))
                {
                    SystemSound.Beep();
                }

                break;
            default:
                handled = false;
                break;
        }

        e.Handled = handled;
    }

    /// <summary>原文框：Enter 翻译，Shift+Enter / Ctrl+Enter 换行（组字时的 Enter 是上屏，不管）。</summary>
    private void OnSourceKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // 在框里打字、粘贴才亮焦点环（TextChanged 在 WinUI 里是异步发的，程序填进去的原文也会触发它，不能拿它认）
        if (e.Key is not (VirtualKey.Enter or VirtualKey.Escape or VirtualKey.Tab))
        {
            SourceRing(true);
        }

        if (e.Key != VirtualKey.Enter || _composing || IsDown(VirtualKey.Menu))
        {
            return;
        }

        e.Handled = true;
        if (IsDown(VirtualKey.Shift) || IsDown(VirtualKey.Control))
        {
            InsertNewline();
        }
        else if (_source.Text.Trim().Length > 0)
        {
            SourceRing(false);
            _coordinator.Start();
        }
    }

    private void InsertNewline()
    {
        var caret = _source.SelectionStart;
        var text = _source.Text;
        _source.Text = text.Remove(caret, _source.SelectionLength).Insert(caret, "\r");
        _source.SelectionStart = caret + 1;
    }

    // ---- 顶栏

    private void TogglePin()
    {
        SettingsService.Current.TranslatePinned = !SettingsService.Current.TranslatePinned;
        SettingsService.Save();
        UpdatePin();
    }

    private void UpdatePin()
    {
        var pinned = SettingsService.Current.TranslatePinned;
        _pinIcon.Glyph = pinned ? Glyphs.Pinned : Glyphs.Pin;
        _pinIcon.Foreground = pinned ? new SolidColorBrush(Theme.AccentColor) : Theme.SecondaryText();
        ToolTipService.SetToolTip(_pin, pinned ? T("已固定：点别处不收起（Ctrl+P）") : T("固定浮窗（Ctrl+P）"));
        AutomationProperties.SetItemStatus(_pin, pinned ? T("已固定") : T("未固定"));
    }

    private void SetCopyTranslate(bool on)
    {
        SettingsService.Current.CopyTranslate = on;
        SettingsService.Save();
        TranslateHost.ApplyCopyTranslate();
        UpdateCopyBadge();
        // 复制即译胶囊占了顶栏：「自动」小字放不放得下重新量（C5）
        UpdateHeader();
    }

    private void UpdateCopyBadge()
    {
        var on = SettingsService.Current.CopyTranslate;
        _copyBadge.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        var accent = Theme.AccentColor;
        _copyBadge.Background = new SolidColorBrush(Theme.Argb(41, accent.R, accent.G, accent.B));
        _copyBadge.Foreground = new SolidColorBrush(Theme.AccentTextColor);
    }

    /// <summary>「⋯」菜单（F8）：翻译历史、清空历史…、导出（4 种）、条数、复制即译、设置…；键位写在菜单项右边（按键在根上已经处理）。</summary>
    private void BuildMoreMenu(MenuFlyout menu)
    {
        menu.Items.Clear();
        var (total, favorites) = TranslationHistory.Instance?.Counts() ?? (0, 0);
        var history = new ToggleMenuFlyoutItem { Text = T("翻译历史"), IsChecked = _historyVisible, KeyboardAcceleratorTextOverride = "Ctrl+H" };
        history.Click += (_, _) => ShowHistory(!_historyVisible);
        var clear = new MenuFlyoutItem { Text = T("清空历史…"), IsEnabled = total > favorites, Foreground = Theme.Critical() };
        clear.Click += (_, _) => _ = HistoryMenu.ConfirmClearAsync(_root.XamlRoot);
        var export = new MenuFlyoutSubItem { Text = T("导出"), IsEnabled = total > 0 };
        foreach (var (favoritesOnly, anki, title) in HistoryMenu.Exports)
        {
            var item = new MenuFlyoutItem { Text = title };
            item.Click += (_, _) => _ = ExportAsync(favoritesOnly, anki);
            export.Items.Add(item);
        }

        var counts = new MenuFlyoutItem { Text = T("共 {0} 条 · 收藏 {1}", total, favorites), IsEnabled = false };
        var copyTranslate = new ToggleMenuFlyoutItem { Text = T("复制即译"), IsChecked = SettingsService.Current.CopyTranslate };
        copyTranslate.Click += (_, _) => SetCopyTranslate(copyTranslate.IsChecked);
        // 和 设置 › 翻译「截图翻译：在浮窗里看 / 盖回原图」是同一个设置（PLAN-v41 R210，mac 可发现性 H1）
        var overlay = new ToggleMenuFlyoutItem { Text = T("截图翻译盖回原图"), IsChecked = SettingsService.Current.TranslateScreenshotOverlay };
        overlay.Click += (_, _) =>
        {
            SettingsService.Current.TranslateScreenshotOverlay = overlay.IsChecked;
            SettingsService.Save();
        };
        var settings = new MenuFlyoutItem { Text = T("设置…"), KeyboardAcceleratorTextOverride = "Ctrl+," };
        settings.Click += (_, _) => TranslateHost.OpenSettings();
        // 顺序同 mac MoreMenu：「清空历史…」单独一组放在最后（危险命令放最后，找导出时不擦到它）
        menu.Items.Add(history);
        menu.Items.Add(export);
        menu.Items.Add(counts);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(copyTranslate);
        menu.Items.Add(overlay);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(settings);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(clear);
    }

    private async Task ExportAsync(bool favoritesOnly, bool anki)
    {
        // 文件对话框是另一扇窗：开着时浮窗别因为失去激活收起来。
        _holdOpen++;
        try
        {
            await HistoryMenu.ExportAsync(AppWindow.Id, favoritesOnly, anki);
        }
        finally
        {
            _holdOpen--;
        }
    }

    // ---- 语言

    /// <summary>源胶囊：固定的写语言名；自动时写检测到的（还没翻译时「自动检测」）。目标同理（还没翻译时「自动」）。</summary>
    private void UpdateHeader()
    {
        var settings = SettingsService.Current;
        var source = Langs.FromCode(settings.TranslateSource);
        var target = Langs.FromCode(settings.TranslateTarget);
        // 按语言认「自动」（PLAN-v37 C：以前拿显示的字比）
        var shownSource = source ?? _coordinator.FixedSource ?? _coordinator.Detected;
        var shownTarget = target ?? _coordinator.Target;
        // 窄的时候两个胶囊一起收掉「自动」小字（PLAN-v41 复查 C5，mac ViewThatFits：先摆带「自动」的那一排、量一下放不放得下，
        // 放不下才换不带的；只收一个会让它看着像固定语言）。原来是按宽度估（不到 400 就不带）
        var sourceTitle = shownSource?.ShortTitle() ?? T("自动检测");
        var targetTitle = shownTarget?.ShortTitle() ?? T("自动");
        var sourceAuto = source is null && shownSource is not null;
        var targetAuto = target is null && shownTarget is not null;
        // 流式时每来一段字都走到这里：语言、宽、复制即译胶囊都没变就用上次量的结果，不来回重建胶囊
        var fitKey = $"{sourceTitle}|{targetTitle}|{sourceAuto}|{targetAuto}|{_widthDip}|{_copyBadge.Visibility}";
        if (fitKey != _autoTagsKey)
        {
            _autoTagsKey = fitKey;
            SetPill(_sourcePill, sourceTitle, sourceAuto);
            SetPill(_targetPill, targetTitle, targetAuto);
            _autoTagsFit = !(sourceAuto || targetAuto) || LanguagesFit();
        }

        SetPill(_sourcePill, sourceTitle, sourceAuto && _autoTagsFit);
        SetPill(_targetPill, targetTitle, targetAuto && _autoTagsFit);
        var bothAuto = source is null && target is null;
        _swap.IsEnabled = !bothAuto;
        _swap.Opacity = bothAuto ? 0.35 : 1;
    }

    /// <summary>
    /// 顶栏左边那一格放不放得下语言那一排（按眼下的胶囊量）：顶栏宽 = 窗口里面的宽 − 左右 12，减掉复制即译胶囊（露着时）、图钉和「⋯」、两道列间距。
    /// </summary>
    private bool LanguagesFit()
    {
        var unbounded = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        _languages.Measure(unbounded);
        _tools.Measure(unbounded);
        var badge = 0.0;
        if (_copyBadge.Visibility == Visibility.Visible)
        {
            _copyBadge.Measure(unbounded);
            badge = _copyBadge.DesiredSize.Width;
        }

        var room = ContentWidth - 24 - badge - _tools.DesiredSize.Width - 2 * _topBar.ColumnSpacing;
        return _languages.DesiredSize.Width <= room;
    }

    private void ShowLanguageMenu(Button anchor, bool target)
    {
        var settings = SettingsService.Current;
        var current = target ? settings.TranslateTarget : settings.TranslateSource;
        var menu = new MenuFlyout();
        var (first, second) = Langs.Pair(settings.TranslateFirstLanguage, settings.TranslateSecondLanguage);
        var auto = new ToggleMenuFlyoutItem
        {
            Text = target ? T("自动（{0} ⇄ {1}）", first.DisplayTitle(), second.DisplayTitle()) : T("自动检测"),
            IsChecked = current is null,
        };
        auto.Click += (_, _) => Choose(target, null);
        menu.Items.Add(auto);
        menu.Items.Add(new MenuFlyoutSeparator());
        foreach (var lang in Enum.GetValues<Lang>())
        {
            var code = lang.Code();
            var item = new ToggleMenuFlyoutItem { Text = lang.DisplayTitle(), IsChecked = current == code };
            item.Click += (_, _) => Choose(target, code);
            menu.Items.Add(item);
        }

        menu.ShowAt(anchor);
    }

    /// <summary>选成和另一边相同的固定语言时，另一边换成这边原来的值（像交换一样），不会出现「英 → 英」（B3）。</summary>
    private void Choose(bool target, string? code)
    {
        var settings = SettingsService.Current;
        var mine = target ? settings.TranslateTarget : settings.TranslateSource;
        var other = target ? settings.TranslateSource : settings.TranslateTarget;
        if (code is not null && code == other)
        {
            other = mine;
        }

        (settings.TranslateSource, settings.TranslateTarget) = target ? (other, code) : (code, other);
        SettingsService.Save();
        Retranslate();
    }

    /// <summary>原样互换，「自动」也照换（B2）；箭头转半圈、两个胶囊滑着换位（Glide）。</summary>
    private void SwapLanguages()
    {
        var settings = SettingsService.Current;
        if (settings.TranslateSource is null && settings.TranslateTarget is null)
        {
            return;
        }

        var oldTargetX = _targetPill.TransformToVisual(_languages).TransformPoint(default).X;
        (settings.TranslateSource, settings.TranslateTarget) = (settings.TranslateTarget, settings.TranslateSource);
        SettingsService.Save();
        _swaps++;
        UpdateHeader();
        if (!Motion.Reduced)
        {
            var icon = ElementCompositionPreview.GetElementVisual(_swapIcon);
            icon.CenterPoint = new System.Numerics.Vector3((float)_swapIcon.ActualWidth / 2, (float)_swapIcon.ActualHeight / 2, 0);
            // 转半圈走 glide 弹簧（PLAN-v41 样式对齐，mac 互换钮 Style.Motion.glide），连按几下接着转
            icon.StartAnimation("RotationAngleInDegrees", Motion.CurveTo(icon.Compositor, _swaps * 180f, new SpringSpec(0.26, 0.10)));

            // 新的源胶囊是原来右边那个、新的目标胶囊是原来左边那个：各从原来的位置滑过来。
            _languages.UpdateLayout();
            var newTargetX = _targetPill.TransformToVisual(_languages).TransformPoint(default).X;
            Motion.SlideTo(_sourcePill, oldTargetX, 0, MotionCurve.Instant);
            Motion.SlideTo(_sourcePill, 0, 0, MotionCurve.Glide);
            Motion.SlideTo(_targetPill, -newTargetX, 0, MotionCurve.Instant);
            Motion.SlideTo(_targetPill, 0, 0, MotionCurve.Glide);
        }

        Retranslate();
    }

    /// <summary>换了源 / 目标：浮窗开着、有原文才重译。</summary>
    private void Retranslate()
    {
        UpdateHeader();
        if (_coordinator.SourceText.Trim().Length > 0)
        {
            _coordinator.Start();
        }
    }

    // ---- 原文区

    /// <summary>原文框平时那条线（中性）。</summary>
    private static Brush SourceRest() => Theme.Brush("Kitty.Hairline", Theme.Argb(20, 128, 128, 128));

    /// <summary>
    /// 原文框外面那圈光：mac 是强调色 0.18、4 pt 宽、跨在边上的线再模糊 2。WinUI 没有现成的模糊，按那条线模糊后的样子拆成 1 DIP 一圈的
    /// 几层（往外 1–4、往里 1–2，越远越淡）：inset 负数是往外。
    /// ponytail: 透明度是按高斯模糊算出来的近似，没和 mac 逐像素比；要更像就换成合成层的 DropShadow（遮罩用一圈形状）。
    /// </summary>
    private static readonly (double Inset, byte Alpha)[] GlowRings =
    {
        (-4, 8), (-3, 17), (-2, 28), (-1, 38), (1, 31), (2, 18),
    };

    /// <summary>原文框上的一层 1 DIP 的圈：inset 往里缩（负数往外放），圆角跟着；brush 是 null 时由 SourceRing 上色。</summary>
    private static Border SourceRingLayer(double corner, double inset, Brush? brush, double opacity)
    {
        var ring = new Border
        {
            Margin = new Thickness(inset),
            CornerRadius = new CornerRadius(Math.Max(0, corner - inset)),
            BorderThickness = new Thickness(1),
            BorderBrush = brush ?? new SolidColorBrush(Colors.Transparent),
            IsHitTestVisible = false,
            Opacity = opacity,
        };
        if (inset == 0)
        {
            ring.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) };
        }

        return ring;
    }

    /// <summary>
    /// 原文框的焦点环：on = 强调色 0.55 的线 + 外面一圈强调色的光（PLAN-v7 写好的、PLAN-v41 照 mac InputBox 改：原来是不透明的强调色、没有光），
    /// 否则中性的细线；换的时候 0.12 s 淡变（关了动画效果也淡变：只是透明度）。强调色每次亮的时候现取（设置里换过强调色）。
    /// </summary>
    private void SourceRing(bool on)
    {
        if (_sourceFocusRing is null || _sourceGlow is null || _sourceRestRing is null)
        {
            return;
        }

        if (on)
        {
            var accent = Theme.AccentColor;
            _sourceFocusRing.BorderBrush = new SolidColorBrush(Theme.Argb(140, accent.R, accent.G, accent.B));
            for (var index = 0; index < GlowRings.Length && index < _sourceGlow.Children.Count; index++)
            {
                if (_sourceGlow.Children[index] is Border ring)
                {
                    ring.BorderBrush = new SolidColorBrush(Theme.Argb(GlowRings[index].Alpha, accent.R, accent.G, accent.B));
                }
            }
        }

        _sourceFocusRing.Opacity = on ? 1 : 0;
        _sourceGlow.Opacity = on ? 1 : 0;
        _sourceRestRing.Opacity = on ? 0 : 1;
    }

    private void SetSourceQuietly(string text)
    {
        SourceRing(false);
        _quietSource = true;
        _source.Text = text;
        _source.SelectionStart = text.Length;
        _quietSource = false;
    }

    private void RefreshSourceArea()
    {
        _source.PlaceholderText = _coordinator.MissedSelection ? MissedPlaceholder : SourcePlaceholder;
        var note = DirectionNote();
        var noteAppears = note is not null && _note.Visibility == Visibility.Collapsed;
        _note.Text = note ?? string.Empty;
        _note.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        if (noteAppears)
        {
            Motion.Crossfade(_note, show: true, fromZero: true, animate: _visible);
        }

        var hasSource = _coordinator.SourceText.Length > 0;
        // 那排按钮有字才出来（组字时的拼音也算：已经在框里了）；字删光了、译文还在时留着——收藏、替换原文、盖回原图说的是译文
        var bar = hasSource || _coordinator.Primary is not null;
        var barStays = bar && _barShown;
        ShowSourceBar(bar);
        FitSource(barStays);
        _speakSource.IsEnabled = _copySource.IsEnabled = _noteSource.IsEnabled = _clearSource.IsEnabled = hasSource;
        _noteSource.Visibility = Features.IsOn(Feature.Notes) ? Visibility.Visible : Visibility.Collapsed;
        var voiced = Speech.HasVoice(_coordinator.SourceLanguage?.Code());
        _speakSource.IsEnabled = hasSource && voiced;
        ToolTipService.SetToolTip(_speakSource, voiced ? T("朗读原文") : Speech.NoVoiceHint(_coordinator.SourceLanguage));
        var sourceKey = SpeechText.EnglishWord(_coordinator.SourceText, _coordinator.SourceLanguage) is { } sourceWord
            ? SpeechText.Key(sourceWord, Speech.PreferredAccent)
            : _coordinator.SourceText;
        var speaking = hasSource && Speech.Speaking == sourceKey;
        // 朗读中喇叭波纹轮换、颜色不变（PLAN-v41 复查 T26，mac 原文那一排的朗读：secondary + variableColor；原来换成强调色）
        SpeakerWave.Set(_speakIcon, speaking);
        var favorite = _coordinator.IsFavorite;
        _star.IsEnabled = _coordinator.Primary is not null;
        _starIcon.Glyph = favorite ? Glyphs.StarFilled : Glyphs.Star;
        _starIcon.Foreground = favorite ? Theme.Brush("Kitty.Favorite", Theme.Argb(255, 0xFF, 0xCC, 0x00)) : Theme.SecondaryText();
        AutomationProperties.SetName(_star, favorite ? T("取消收藏") : T("收藏"));
        // 查单个词时结果是一段释义，不能拿去替换。
        _replace.Visibility = _coordinator.Replace is not null && !_coordinator.IsWordLookup ? Visibility.Visible : Visibility.Collapsed;
        _replace.IsEnabled = _coordinator.CanReplace;
        // 钉图归截图这个功能：截图关着时不给（mac 同）
        _overlay.Visibility = _coordinator.OverlayShot is not null && Features.IsOn(Feature.Screenshot) ? Visibility.Visible : Visibility.Collapsed;
        var needs = _coordinator.NeedsTranslate;
        if (needs != (_translateCapsule.Visibility == Visibility.Visible))
        {
            _translateCapsule.Visibility = needs ? Visibility.Visible : Visibility.Collapsed;
            if (needs)
            {
                Motion.Appear(_translateCapsule);
            }
        }
    }

    /// <summary>原文框底下那排按钮淡入 / 淡出（mac 界面做减法 A5）；淡完才真的收起，框的高不等它（FitSource 不算它）。</summary>
    private void ShowSourceBar(bool show)
    {
        if (show == _barShown)
        {
            return;
        }

        _barShown = show;
        var hidden = _sourceBar.Visibility == Visibility.Collapsed;
        _sourceBar.Visibility = Visibility.Visible;
        _sourceBar.IsHitTestVisible = show;
        Motion.Crossfade(_sourceBar, show, fromZero: hidden, animate: _visible, () =>
        {
            if (!_barShown)
            {
                _sourceBar.Visibility = Visibility.Collapsed;
            }
        });
    }

    /// <summary>
    /// 原文框跟着字数长（mac 界面做减法 A5）：输入区一行起步、最多四行，再多在框里滚（TextBox 自己随内容长高，ApplyFontScale 定上下限）；
    /// 折行、那排按钮和方向说明出来收起时，框的下沿 settle 滑过去，下面的卡片跟着让开。浮窗收着时直接到位：划一大段字呼出，一出来就是四行高。
    /// barStays：那排按钮原来就在、现在还在，跟着框的下沿一起走。
    /// </summary>
    private void FitSource(bool barStays)
    {
        // 排过的照排好的宽量；还没露过面的先按窗口的宽算，排出来差一点的话 SizeChanged 再来一次
        var width = _visible && _sourceStack.ActualWidth > 0 ? _sourceStack.ActualWidth : ContentWidth - 2 * 12 - 2;
        _sourceStack.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
        // 框上下的边各 1
        var height = _sourceStack.DesiredSize.Height + 2 * SourcePadding + 2;
        if (!_barShown && _sourceBar.Visibility == Visibility.Visible)
        {
            height -= SourceBarHeight + SourceSpacing;
        }

        if (Math.Abs(height - _sourceHeight) < 0.5)
        {
            return;
        }

        var from = _sourceBox.ActualHeight;
        _sourceHeight = height;
        // 动画压着本地值；先停掉上一段（收起时停在半路的也算），本地值设成终点，走完就停在这
        _sourceGrow?.Stop();
        _sourceGrow = null;
        _sourceBox.Height = height;
        if (!_visible || from <= 0 || MotionCurves.Effective(MotionCurve.Settle, Motion.Reduced) is not { } spring)
        {
            return;
        }

        // settle 没有回弹，Motion.CurveTo 采样的就是三次缓出：框的高和按钮排的位移走同一条线
        var grow = new DoubleAnimation
        {
            From = from,
            To = height,
            Duration = new Duration(spring.Period),
            EnableDependentAnimation = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(grow, _sourceBox);
        Storyboard.SetTargetProperty(grow, "Height");
        _sourceGrow = new Storyboard();
        _sourceGrow.Children.Add(grow);
        _sourceGrow.Begin();
        if (barStays)
        {
            // 按钮排已经排在新位置上：从原来的地方跟着框的下沿滑过去
            Motion.SlideFrom(_sourceBar, 0, from - height, MotionCurve.Settle);
        }
    }

    /// <summary>输入框模板里画占位的那块字（WinUI TextBox 的 PlaceholderTextContentPresenter）；模板换了名字就是 null，占位照旧折行。</summary>
    private static TextBlock? Placeholder(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is TextBlock { Name: "PlaceholderTextContentPresenter" } text)
            {
                return text;
            }

            if (Placeholder(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>窗口里面多宽：外框（_widthDip）减掉左右看不见的拖动边。那两条是窗口样式定的，收着时读也准。</summary>
    private double ContentWidth
        => _widthDip - Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width) / Displays.AtWindow(_hwnd).Scale;

    /// <summary>只在出乎所选时写一行：固定目标正好是原文语言而改译了另一端；固定源和检测结果对不上（照所选发出，只提示）。</summary>
    private string? DirectionNote()
    {
        if (_coordinator.AbandonedTarget is { } abandoned && _coordinator.Target is { } to)
        {
            return T("原文已是{0}，改译成{1}", abandoned.DisplayTitle(), to.DisplayTitle());
        }

        if (_coordinator.FixedSource is { } fixedSource && _coordinator.Detected is { } detected && !detected.SameLanguage(fixedSource))
        {
            return T("检测到{0}，仍按{1}翻译", detected.DisplayTitle(), fixedSource.DisplayTitle());
        }

        return null;
    }

    private void CopySource()
    {
        var text = _coordinator.SourceText;
        if (text.Length == 0 || !ClipboardWriter.WriteText(text))
        {
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        NoticeHost.Show(T("已复制原文"), TranslateSession.Excerpt(text), NoticeTone.Normal);
    }

    /// <summary>
    /// 替换原文（B7）：用主结果、照原选区补回首尾的空白；先收起浮窗再粘回取词时的窗口。那扇窗已经不是取词的那个程序了就只复制。
    /// </summary>
    private void ReplaceOriginal()
    {
        if (_coordinator.Replace is not { } target || _coordinator.Primary is not { } primary || _coordinator.IsWordLookup)
        {
            return;
        }

        var result = TranslateSession.Rewrap(primary.Text, target.Text);
        Hide(restoreForeground: false);
        if (target.Window == default || Foreground.PidOf(target.Window) != target.ProcessId)
        {
            if (ClipboardWriter.WriteText(result))
            {
                ClipboardService.Instance?.MarkOwnWrite();
                ClipboardService.Instance?.Store.RecordOwnText(result);
            }

            NoticeHost.Show(T("已复制译文"), T("取词的窗口已经关了，没有替换"), NoticeTone.Normal);
            return;
        }

        // REVIEW R60：失败时 Paster 已经弹了具体原因（没能切回原窗口 / 管理员窗口 / 剪贴板被占），这里不再另报。
        if (Paster.Paste(target.Window, () => ClipboardWriter.WriteText(result), ClipboardService.Instance))
        {
            ClipboardService.Instance?.Store.RecordOwnText(result);
            NoticeHost.Show(T("已替换原文"), TranslateSession.Excerpt(result), NoticeTone.Normal);
        }
    }

    // ---- 字号

    private void SetFontScale(double scale)
    {
        var clamped = Math.Round(Math.Clamp(scale, 0.8, 1.6), 1);
        if (Math.Abs(clamped - SettingsService.Current.TranslateFontScale) < 0.001)
        {
            return;
        }

        SettingsService.Current.TranslateFontScale = clamped;
        SettingsService.Save();
        ApplyFontScale();
        FitSource(barStays: _barShown);
        RefreshResults();
        ResizeToContent();
    }

    private void ApplyFontScale()
    {
        _source.FontSize = Theme.Size.Title * SettingsService.Current.TranslateFontScale;
        // 一行按中文字的高算（"字"）：空框、第一个字打中文还是英文，都不跳
        var line = new TextBlock { Text = "\u5B57", FontSize = _source.FontSize };
        line.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        (_source.MinHeight, _source.MaxHeight) = TranslateSession.SourceHeights(line.DesiredSize.Height);
    }

    // ---- 结果区

    private void OnCoordinatorChanged()
    {
        RefreshSourceArea();
        UpdateHeader();
        RefreshResults();
        ResizeToContent();
    }

    private void RefreshAll()
    {
        UpdatePin();
        UpdateCopyBadge();
        UpdateHeader();
        RefreshSourceArea();
        RefreshResults();
    }

    /// <summary>结果区：有提示 → 提示；没有启用的服务 → 去设置；还没翻译 → 三个入口和它们的快捷键；否则是卡片。历史开着时整块是历史。</summary>
    private void RefreshResults()
    {
        var mode = _coordinator.Notice is { } notice
            ? "notice:" + notice
            : TranslateServiceStore.Instance?.Enabled.Any() != true
                ? "none"
                : _coordinator.Cards.Count == 0
                    ? _coordinator.OnlyDictionaries ? "dictionaries" : "empty"
                    : "cards";
        var showsCards = mode == "cards";
        var pane = _historyVisible ? ResultsPane.History : showsCards ? ResultsPane.Cards : ResultsPane.Empty;
        // 换一种时 settle 交叉淡变（PLAN-v41 复查 T10，mac TranslatePanelView：resultsPhase、showsHistory 两处 .animation(settle)）：
        // 新的淡入、旧的淡出完才收起；收着时直接换（mac a9426e4b：收着时的变化不带动画）
        var animate = _visible;
        if (!showsCards && mode != _emptyKey)
        {
            _emptyKey = mode;
            var old = _emptyHost.Children.OfType<FrameworkElement>().ToList();
            var content = EmptyContent(mode);
            _emptyHost.Children.Add(content);
            // 空白 ↔ 提示 ↔ 没有服务 ↔ 只能查词之间：新旧两块叠在一起淡变
            var crossfade = animate && pane == ResultsPane.Empty && _pane == ResultsPane.Empty && old.Count > 0;
            foreach (var element in old)
            {
                element.IsHitTestVisible = false;
                Motion.Crossfade(element, show: false, fromZero: false, animate: crossfade, () => _emptyHost.Children.Remove(element));
            }

            Motion.Crossfade(content, show: true, fromZero: true, animate: crossfade);
        }

        ShowPane(pane, animate);
        if (showsCards)
        {
            _emptyKey = string.Empty;
            SyncCards();
        }
    }

    /// <summary>结果区眼下露着哪一块（卡片 / 空状态 / 历史）；None = 还没摆过。</summary>
    private enum ResultsPane
    {
        None,
        Cards,
        Empty,
        History,
    }

    private ResultsPane _pane = ResultsPane.None;

    /// <summary>
    /// 换露着的那一块：新的显出来淡入（原来就露着、正在淡出的从眼下的透明度接着淡回来），旧的淡出、完了才收起（这期间点不到它）。
    /// animate 是 false 或第一次摆时直接到位。
    /// </summary>
    private void ShowPane(ResultsPane pane, bool animate)
    {
        if (pane == _pane)
        {
            return;
        }

        var previous = _pane;
        _pane = pane;
        foreach (var (name, element) in new (ResultsPane, FrameworkElement)[]
                 {
                     (ResultsPane.Cards, _cardsScroll), (ResultsPane.Empty, _emptyHost), (ResultsPane.History, _history),
                 })
        {
            if (name == pane)
            {
                var hidden = element.Visibility == Visibility.Collapsed;
                element.Visibility = Visibility.Visible;
                element.IsHitTestVisible = true;
                Motion.Crossfade(element, show: true, fromZero: hidden, animate: animate && previous != ResultsPane.None);
            }
            else if (element.Visibility == Visibility.Visible)
            {
                element.IsHitTestVisible = false;
                Motion.Crossfade(element, show: false, fromZero: false, animate: animate && name == previous, () =>
                {
                    if (_pane != name)
                    {
                        element.Visibility = Visibility.Collapsed;
                    }
                });
            }
        }
    }

    private FrameworkElement EmptyContent(string mode)
    {
        if (mode.StartsWith("notice:", StringComparison.Ordinal))
        {
            var notice = EmptyState.Create(Glyphs.Info, mode["notice:".Length..], string.Empty);
            notice.Padding = new Thickness(EmptyInset);
            return notice;
        }

        if (mode is "none" or "dictionaries")
        {
            // 「只能查单词」（PLAN-v41，mac 第五轮体检 U8）：原文不是单词、启用的服务都只能查词，下面一句说明再给同一颗按钮
            // 「只能查单词」是一本书（PLAN-v41 复查 A5，mac character.book.closed → Segoe Dictionary）
            var panel = mode == "none"
                ? EmptyState.Create(Glyphs.Translate, T("没有启用的翻译服务"), string.Empty)
                : EmptyState.Create(Glyphs.Dictionary, T("启用的服务只能查单词"), T("翻译句子要再启用一个翻译服务"));
            panel.Padding = new Thickness(EmptyInset);
            // 主按钮是强调色胶囊（PLAN-v41 样式对齐，mac BrandButtonStyle），不是系统的方角强调色按钮
            var open = new Button
            {
                Content = T("打开翻译设置"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Height = 28,
                MinHeight = 0,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Theme.AccentColor),
                Foreground = new SolidColorBrush(Theme.OnAccentColor),
            };
            Plain(open, new SolidColorBrush(Theme.OnAccentColor));
            Motion.PressScale(open);
            // 说明和按钮之间 12（mac VStack(spacing: 12)；空状态自己的间距是 8）
            if (mode == "dictionaries")
            {
                open.Margin = new Thickness(0, 4, 0, 0);
            }

            open.Click += (_, _) => TranslateHost.OpenSettings();
            panel.Children.Add(open);
            return panel;
        }

        // 还没翻译：不画符号，猫趴在浮窗底边（mac 界面做减法 C2）；三行快捷键之间 6
        var rows = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var action in new[] { HotKeyActions.SelectionTranslate, HotKeyActions.ScreenshotTranslate, HotKeyActions.InputTranslate })
        {
            var row = new Grid { Width = 200 };
            row.Children.Add(new TextBlock
            {
                Text = T(SettingsDefaults.Find(action)?.DisplayName ?? action),
                FontSize = Theme.Size.Body,
                Foreground = Theme.SecondaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            });
            var shortcut = HotKeyManager.FormatFor(action);
            FrameworkElement keys = shortcut == "未设置" || shortcut == T("未设置")
                ? new TextBlock { Text = T("未设置"), FontSize = Theme.Size.Body, Foreground = Theme.TertiaryText() }
                : (FrameworkElement)KeyCap.Combo(shortcut.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
            keys.HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(keys);
            rows.Children.Add(row);
        }

        return EmptyState.WithCat(T("划词、截图或输入后开始翻译"), rows);
    }

    /// <summary>卡片和会话里的卡对上（按服务 id；没变就原地更新，不重建）。</summary>
    private void SyncCards()
    {
        var cards = _coordinator.Cards;
        var ids = cards.Select(card => card.Service.Id).ToList();
        if (ids.Count != _cardViews.Count ||
            !ids.SequenceEqual(_cardsPanel.Children.Select(child => (child as FrameworkElement)?.Tag as string ?? string.Empty)))
        {
            var keep = _cardViews.Where(pair => ids.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
            _cardViews.Clear();
            _cardsPanel.Children.Clear();
            foreach (var card in cards)
            {
                var id = card.Service.Id;
                if (!keep.TryGetValue(id, out var view))
                {
                    view = new TranslateCardView(
                        card.Service,
                        () => RetryCard(id),
                        () =>
                        {
                            if (!_coordinator.CopyCard(id))
                            {
                                SystemSound.Beep();
                            }
                        },
                        () => ToggleCollapse(id),
                        () => TranslateHost.OpenSettings(id));
                    view.Root.Tag = id;
                }

                _cardViews[id] = view;
                _cardsPanel.Children.Add(view.Root);
            }
        }

        var collapsed = SettingsService.Current.TranslateCollapsedServices ?? new List<string>();
        for (var index = 0; index < cards.Count; index++)
        {
            var card = cards[index];
            if (_cardViews.TryGetValue(card.Service.Id, out var view))
            {
                // 单词卡：大模型的单词模式、词典类服务（有道词典）
                var wordStyle = TranslateKinds.IsDictionary(card.Service.Kind) ||
                                (_coordinator.IsWordLookup && TranslateCardView.IsStreamingKind(card.Service.Kind));
                // 「换一个免费服务」（PLAN-v29 T4）：只有一家启用、它出了能换的错时才给
                var useFree = TranslateCoordinator.FreeFallback(card) is { } freeKind
                    ? () => _coordinator.UseFreeService(freeKind)
                    : (Action?)null;
                // 讲解卡同单词卡（喇叭只读第一行），但第一行是译文、不是读音
                view.Update(card, index, SettingsService.Current.TranslateFontScale, collapsed.Contains(card.Service.Id),
                    _coordinator.CopiedCard == card.Service.Id, _coordinator.Target, wordStyle || card.Explained,
                    wordStyle ? SpeechText.EnglishWord(_coordinator.TranslatedSource, _coordinator.SourceLanguage) : null, useFree);
            }
        }
    }

    /// <summary>
    /// 折叠按服务记住（跨重启），不再因为出结果自动展开（F3）。折叠 = 以后不自动翻译：展开一张没翻的卡时现在才翻（PLAN-v22 C3）。
    /// </summary>
    private void ToggleCollapse(string id)
    {
        var collapsed = SettingsService.Current.TranslateCollapsedServices ?? new List<string>();
        var expanding = collapsed.Remove(id);
        if (!expanding)
        {
            collapsed.Add(id);
        }

        SettingsService.Current.TranslateCollapsedServices = collapsed;
        SettingsService.Save();
        if (expanding)
        {
            _coordinator.Expand(id);
        }

        RefreshResults();
        ResizeToContent();
    }

    /// <summary>
    /// 卡上的「重新翻译」：折叠着点 = 展开并翻译（没翻的由展开去跑，翻过的再重跑）；展开着却没翻的（折叠状态从别处改过来的，
    /// 比如同步）也是现在才翻（PLAN-v22 C3，同 mac）。
    /// </summary>
    private void RetryCard(string id)
    {
        if (_coordinator.Cards.FirstOrDefault(card => card.Service.Id == id) is not { } card)
        {
            return;
        }

        var idle = card.State == CardState.Idle;
        if (SettingsService.Current.TranslateCollapsedServices?.Contains(id) == true)
        {
            ToggleCollapse(id);
        }
        else if (idle)
        {
            _coordinator.Expand(id);
        }

        if (!idle)
        {
            _coordinator.Retry(id);
        }
    }

    private void OnSpeechChanged()
    {
        // 喇叭波纹的表清掉，下面各处按眼下在读哪一段重新登记（重建掉的读音小喇叭不留在表里）
        SpeakerWave.Reset();
        RefreshSourceArea();
        foreach (var view in _cardViews.Values)
        {
            view.RefreshSpeaking();
        }
    }

    // ---- 历史

    private void ShowHistory(bool show)
    {
        if (show == _historyVisible)
        {
            return;
        }

        _historyVisible = show;
        _history.Reset();
        // 露出 / 收起和结果区一起 settle 交叉淡变（RefreshResults → ShowPane，PLAN-v41 复查 T10）
        RefreshResults();
        if (show)
        {
            _history.FocusSearch();
        }
        else
        {
            // 关上时焦点立刻还给原文框（不等淡出：淡出期间按的键会落进看不见的搜索框）。
            FocusSource();
        }

        ResizeToContent();
    }

    // ---- 截图自检

    /// <summary>
    /// UI 截图自检（--ui-snapshots）：摆出一种状态，不激活地露在左上角 (8, 8)（RenderTargetBitmap 只画它自己的内容）。
    /// translate-empty / -running / -done / -truncated / -collapsed / -history / -history-menu / -history-none / -history-nofavorites /
    /// -source-N（原文 N 行）。卡片是摆出来的，不发请求。正常入口不碰。
    /// 摆的译文、服务名是样例数据（服务名存中文默认名，显示时照样翻；译文是内容），不进英文表（PLAN-v37 C）。
    /// </summary>
    internal void ShowProbe(string state)
    {
        var source = state.StartsWith("translate-source-", StringComparison.Ordinal)
            ? string.Join('\n', Enumerable.Repeat("The quick brown fox", int.Parse(state["translate-source-".Length..], System.Globalization.CultureInfo.InvariantCulture)))
            : "The quick brown fox jumps over the lazy dog. It was the best of times, it was the worst of times.";
        var zhipu = new TranslateServiceConfig { Id = "probe-zhipu", Kind = TranslateKinds.Zhipu, Name = "智谱 GLM（免费）", Model = "glm-4-flash" };
        var deepseek = new TranslateServiceConfig
        {
            Id = "probe-deepseek",
            Kind = TranslateKinds.Ai,
            Name = "DeepSeek",
            BaseUrl = "https://api.deepseek.com/v1",
            Model = "deepseek-chat",
        };
        const string done = "敏捷的棕色狐狸跳过了那只懒狗。那是最好的时代，也是最坏的时代。";
        ShowHistory(false);
        SetSourceQuietly(state == "translate-empty" ? string.Empty : state == "translate-word" ? "stuff" : source);
        // 折叠状态是全局记住的：摆出来的服务（probe-*）只在 translate-collapsed 里折叠，别的状态不带着
        var collapsed = (SettingsService.Current.TranslateCollapsedServices ?? new List<string>())
            .Where(id => !id.StartsWith("probe-", StringComparison.Ordinal)).ToList();
        if (state == "translate-collapsed")
        {
            collapsed.AddRange(new[] { "probe-deepseek", "probe-ms" });
        }

        SettingsService.Current.TranslateCollapsedServices = collapsed.Count > 0 ? collapsed : null;
        switch (state)
        {
            case "translate-collapsed":
                // PLAN-v22：折叠着没翻的只剩标题行（右边只有重新翻译和展开）、折叠着翻过的、展开着却没翻的（偏好从别处改了）写一行说明
                var microsoft = new TranslateServiceConfig { Id = "probe-ms", Kind = TranslateKinds.Microsoft, Name = "微软翻译" };
                var google = new TranslateServiceConfig { Id = "probe-google", Kind = TranslateKinds.Google, Name = "Google 翻译" };
                _coordinator.ShowProbe(source, Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard { Service = deepseek, State = CardState.Idle },
                    new TranslateCard { Service = zhipu, State = CardState.Done, Text = done },
                    new TranslateCard { Service = microsoft, State = CardState.Done, Text = done },
                    new TranslateCard { Service = google, State = CardState.Idle },
                });
                break;
            case "translate-explain":
                // PLAN-v26 T3：打开了讲解的智谱讲一句英文（示例那一条），同单词卡的样子
                var (sentence, entry) = SentenceExplain.Example(Lang.ZhHans);
                SetSourceQuietly(sentence);
                _coordinator.ShowProbe(sentence, Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard { Service = zhipu, State = CardState.Done, Text = entry, Explained = true },
                });
                break;
            case "translate-word":
                // PLAN-v14：有道词典卡 + 大模型单词卡，第一行换成带小喇叭的读音行
                var dict = new TranslateServiceConfig { Id = "probe-dict", Kind = TranslateKinds.YoudaoDict, Name = "有道词典" };
                _coordinator.ShowProbe("stuff", Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard
                    {
                        Service = dict,
                        State = CardState.Done,
                        Text = "美 /stʌf/  英 /stʌf/\nn. 东西，物品；基本特征，特质\nv. 塞进，填进；填满，装满\n变形：现在分词 stuffing；过去式 stuffed\n" +
                               "例：It's amazing how people collect so much stuff over the years. 人们这些年下来竟能收集到这么多东西，真令人惊奇。",
                    },
                    new TranslateCard
                    {
                        Service = zhipu,
                        State = CardState.Done,
                        Text = "美 /stʌf/  英 /stʌf/\nn. 东西；材料；填充物\nv. 塞满；填塞\n例：Put your stuff in the car. 把你的东西放进车里。",
                    },
                }, isWord: true);
                break;
            case "translate-empty":
                _coordinator.BeginInput();
                break;
            case "translate-running":
                _coordinator.ShowProbe(source, Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard { Service = zhipu, State = CardState.Running },
                    new TranslateCard { Service = deepseek, State = CardState.Running, Text = "敏捷的棕色狐狸跳过了那只懒狗。那是最好的时代，" },
                });
                break;
            case "translate-done":
                _coordinator.ShowProbe(source, Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard { Service = zhipu, State = CardState.Done, Text = "敏捷的**棕色狐狸**跳过了那只懒狗。那是最好的时代，也是最坏的时代（`best of times`）。" },
                    new TranslateCard
                    {
                        Service = deepseek,
                        State = CardState.Failed,
                        Error = TranslateError.Config(T("请先在设置里填写服务地址和模型")),
                    },
                });
                break;
            case "translate-truncated":
                _coordinator.ShowProbe(source, Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard
                    {
                        Service = deepseek,
                        State = CardState.Truncated,
                        Text = string.Join("\n", Enumerable.Repeat(done, 6)),
                        Error = TranslateError.Truncated,
                    },
                });
                break;
            default:
                _coordinator.ShowProbe(source, Lang.En, Lang.ZhHans, new[]
                {
                    new TranslateCard { Service = zhipu, State = CardState.Done, Text = done },
                });
                break;
        }

        if (!_visible)
        {
            _noActivate = true;
            ShowCore(activate: false, Placement.Last);
        }

        if (state.StartsWith("translate-history", StringComparison.Ordinal))
        {
            ShowHistory(true);
            if (state is "translate-history-none" or "translate-history-nofavorites")
            {
                _history.ShowEmptyForProbe(favorites: state == "translate-history-nofavorites");
            }
            else
            {
                _history.ApplyProbeState(menu: state == "translate-history-menu");
            }
        }

        AppWindow.Move(new PointInt32(8, 8));
        ResizeToContent();
    }

    // ---- 尺寸和位置

    /// <summary>内容要的高、至少要放得下的高（结果卡多于三张时到第三张的下沿）。都是 DIP，含窗口边框。</summary>
    private (double Desired, double MustFit) MeasureHeights()
    {
        var width = ContentWidth;
        _chrome.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
        // 原文框还在往新的高走：按走完的高算（浮窗的高有自己的弹簧）
        var chrome = _chrome.DesiredSize.Height + _sourceHeight - _sourceBox.DesiredSize.Height;
        double body;
        double? third = null;
        if (_historyVisible)
        {
            body = TranslateHistoryView.PanelHeight;
        }
        else if (_pane == ResultsPane.Cards)
        {
            _cardsPanel.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
            body = _cardsPanel.DesiredSize.Height;
            if (_cardsPanel.Children.Count > 3)
            {
                third = _cardsPanel.Children.Take(3).Sum(child => child.DesiredSize.Height) + 2 * _cardsPanel.Spacing + _cardsPanel.Padding.Bottom;
            }
        }
        else
        {
            body = EmptyHeight;
        }

        var desired = chrome + 10 + body + ResultsBottom + FrameDip;
        var mustFit = third is { } bottom ? chrome + 10 + bottom + ResultsBottom + FrameDip : desired;
        return (desired, mustFit);
    }

    /// <summary>浮窗改高度的那段弹簧（PLAN-v41 样式对齐，mac 浮窗高度：变高 0.18 s、变矮 0.14 s，不回弹）：起点、终点、开始的时刻。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _heightTimer;
    private RectInt32 _heightFrom;
    private RectInt32 _heightTo;
    private WorkArea _heightWork;
    private long _heightStarted;

    /// <summary>出字时（有卡片在生成中、而且已经有字）浮窗跟着字一行行长，不带动画（mac：出字时和变化不到 8 pt 时直接到位）。</summary>
    private bool Streaming => _coordinator.Cards.Any(card => card.State == CardState.Running && card.Text.Length > 0);

    private void StepHeight()
    {
        var duration = _heightTo.Height >= _heightFrom.Height ? 0.18 : 0.14;
        var t = (Environment.TickCount64 - _heightStarted) / 1000.0 / duration;
        var p = t >= 1 ? 1 : SpringEase.Progress(t, 0);
        if (t >= 1)
        {
            _heightTimer?.Stop();
        }

        // 只插高度；位置每帧读眼下的（PLAN-v41 复查 B2，同 OverlayWindow.ApplyHeight）：弹簧走着时拖顶栏挪了窗口不被拽回开始那一刻的位置，
        // 长出工作区底边就整块往上挪
        var height = (int)Math.Round(_heightFrom.Height + (_heightTo.Height - _heightFrom.Height) * p);
        _resizing = true;
        try
        {
            var position = AppWindow.Position;
            var rect = MonitorLayout.Clamp(new PixelRect(position.X, position.Y, _heightTo.Width, height), _heightWork);
            AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
        }
        catch (Exception ex)
        {
            _heightTimer?.Stop();
            Log.Warn($"translate.resize-step-failed {ex.GetType().Name}");
        }
        finally
        {
            _resizing = false;
        }
    }

    private void ResizeToContent()
    {
        if (!_visible || _resize.IsSizing)
        {
            _heightTimer?.Stop();
            return;
        }

        try
        {
            var display = Displays.AtWindow(_hwnd);
            var (desired, mustFit) = MeasureHeights();
            var heightDip = TranslateSession.PanelHeight(desired, mustFit, display.Work.Height / display.Scale, SettingsService.Current.TranslateWindowMaxHeight);
            if (_historyVisible)
            {
                // 浮窗限了高（拖矮过、屏幕小）：历史跟着矮，不然列表最后几行（空着时是猫）落在窗口外面
                _history.Height = ResultsBottom + TranslateHistoryView.PanelHeight - Math.Clamp(desired - heightDip, 0, TranslateHistoryView.PanelHeight);
            }

            var widthPx = MonitorLayout.Pixels(_widthDip, display.Scale);
            var heightPx = MonitorLayout.Pixels(heightDip, display.Scale);
            // 弹簧还在走时按它的终点比（眼下的帧是半路上的；按眼下的比，往高里刚起步又要回原来的高度会被跳过，停在高的那头，同 mac 17c8252b）
            var current = _heightTimer?.IsRunning == true ? (_heightTo.Width, _heightTo.Height) : (AppWindow.Size.Width, AppWindow.Size.Height);
            if (Math.Abs(current.Item2 - heightPx) < 2 && Math.Abs(current.Item1 - widthPx) < 2)
            {
                return;
            }

            // 往下长出了工作区就整块往上挪（屏幕上方出现的浮窗翻长文时最容易碰到；同 mac setContentHeight）。
            var position = AppWindow.Position;
            var rect = MonitorLayout.Clamp(new PixelRect(position.X, position.Y, widthPx, heightPx), display.Work);
            var target = new RectInt32(rect.X, rect.Y, rect.Width, rect.Height);
            var from = new RectInt32(position.X, position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
            // 高度变了 8 以上、宽没变、没在出字、没关动画：走弹簧（PLAN-v41，mac 0.18 / 0.14）；别的直接到位
            if (!Motion.Reduced && !Streaming && Math.Abs(from.Width - target.Width) < 2 &&
                Math.Abs(from.Height - target.Height) >= MonitorLayout.Pixels(8, display.Scale))
            {
                // 正在走的那段：从眼下的帧接着走到新的终点
                _heightFrom = from;
                _heightTo = target;
                _heightWork = display.Work;
                _heightStarted = Environment.TickCount64;
                if (_heightTimer is null)
                {
                    _heightTimer = DispatcherQueue.CreateTimer();
                    _heightTimer.Interval = TimeSpan.FromMilliseconds(16);
                    _heightTimer.IsRepeating = true;
                    _heightTimer.Tick += (_, _) => StepHeight();
                }

                _heightTimer.Start();
                return;
            }

            _heightTimer?.Stop();
            _resizing = true;
            AppWindow.MoveAndResize(target);
        }
        catch (Exception ex)
        {
            Log.Warn($"translate.resize-failed {ex.GetType().Name}");
        }
        finally
        {
            _resizing = false;
        }
    }

    /// <summary>
    /// Top：鼠标所在屏的上方正中（同启动器 / 剪贴板：顶边在工作区往下 20%，2026-10-29 用户要求的默认）；Pointer：光标右下 12
    /// （放不下翻到左边 / 上边）；Last：上次的位置（输入翻译总用它；第一次没有记过时按「浮窗位置」放，「上次位置」也一样就跟着鼠标）。
    /// </summary>
    private void Place(Placement placement)
    {
        var settings = SettingsService.Current;
        var (desired, mustFit) = MeasureHeights();
        var saved = settings.TranslateWindowX != 0 || settings.TranslateWindowY != 0;
        if (placement == Placement.Last && saved)
        {
            // 上次的位置：按那块屏（存的是像素坐标）的缩放比例换算尺寸。
            var x = (int)settings.TranslateWindowX;
            var y = (int)settings.TranslateWindowY;
            var display = Displays.AtPoint(x, y);
            var height = TranslateSession.PanelHeight(desired, mustFit, display.Work.Height / display.Scale, SettingsService.Current.TranslateWindowMaxHeight);
            var rect = MonitorLayout.Clamp(
                new PixelRect(x, y, MonitorLayout.Pixels(_widthDip, display.Scale), MonitorLayout.Pixels(height, display.Scale)),
                display.Work);
            AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
            return;
        }

        if (placement == Placement.Top || (placement == Placement.Last && ConfiguredPlacement == Placement.Top))
        {
            var screen = Displays.AtCursor();
            var topHeight = TranslateSession.PanelHeight(desired, mustFit, screen.Work.Height / screen.Scale, SettingsService.Current.TranslateWindowMaxHeight);
            var top = MonitorLayout.Overlay(screen.Work, screen.Scale, _widthDip, topHeight, MonitorLayout.ClipboardTopFraction);
            AppWindow.MoveAndResize(new RectInt32(top.X, top.Y, top.Width, top.Height));
            return;
        }

        var pointer = Displays.AtCursor();
        var pointerHeight = TranslateSession.PanelHeight(desired, mustFit, pointer.Work.Height / pointer.Scale, SettingsService.Current.TranslateWindowMaxHeight);
        PInvoke.GetCursorPos(out var cursor);
        var placed = MonitorLayout.NearPointer(cursor.X, cursor.Y, pointer.Work, pointer.Scale, _widthDip, pointerHeight);
        AppWindow.MoveAndResize(new RectInt32(placed.X, placed.Y, placed.Width, placed.Height));
    }

    // ---- 拖动顶栏挪窗口

    private void OnTopBarPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (InsideButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        _topBar.CapturePointer(e.Pointer);
        PInvoke.GetCursorPos(out var cursor);
        _dragStartCursor = (cursor.X, cursor.Y);
        var position = AppWindow.Position;
        _dragStartWindow = (position.X, position.Y);
    }

    private static bool InsideButton(DependencyObject? element)
    {
        while (element is not null)
        {
            if (element is ButtonBase)
            {
                return true;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return false;
    }

    private void OnTopBarPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragStartCursor is not { } start || _dragStartWindow is not { } origin)
        {
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        AppWindow.Move(new PointInt32(origin.X + cursor.X - start.X, origin.Y + cursor.Y - start.Y));
    }

    private void EndDrag()
    {
        if (_dragStartCursor is null)
        {
            return;
        }

        _dragStartCursor = null;
        _dragStartWindow = null;
        _topBar.ReleasePointerCaptures();
        SaveGeometry();
    }

    // ---- 小零件

    private void Announce(string text)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(_source) ?? FrameworkElementAutomationPeer.CreatePeerForElement(_source);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, text, "translate");
    }

    /// <summary>28 高的语言胶囊：语言名（正文号 medium）+（自动且已知实际语言时）「自动」标签 + 10 的下拉箭头，左 12 右 10。</summary>
    private static Button LanguagePill(string name)
    {
        var button = new Button
        {
            Height = 28,
            MinHeight = 0,
            Padding = new Thickness(12, 0, 10, 0),
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(0),
            Background = Theme.Brush("Kitty.Fill.Control", Theme.Argb(15, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Plain(button, Theme.PrimaryText());
        ToolTipService.SetToolTip(button, name);
        AutomationProperties.SetName(button, name);
        return button;
    }

    /// <summary>
    /// 翻译浮窗上的按钮照 mac 的无边框 / plain 按钮：悬停、按下时不冒 WinUI 默认的灰底、不换字色（PLAN-v41 样式对齐；
    /// 轻量样式要在按钮进树之前设，同 ScreenshotCard.ApplyHudSkin）。底色、字色就是平时那一份；禁用时照旧用系统的禁用色。
    /// </summary>
    private static void Plain(Button button, Brush foreground)
    {
        var fill = button.Background ?? new SolidColorBrush(Colors.Transparent);
        var clear = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = fill;
        button.Resources["ButtonBackgroundPressed"] = fill;
        button.Resources["ButtonBorderBrushPointerOver"] = clear;
        button.Resources["ButtonBorderBrushPressed"] = clear;
        button.Resources["ButtonForegroundPointerOver"] = foreground;
        button.Resources["ButtonForegroundPressed"] = foreground;
    }

    private static void SetPill(Button pill, string title, bool autoTag)
    {
        // 流式时每个字都会走到这里：没变就不重建。
        var key = title + (autoTag ? "|auto" : string.Empty);
        if (pill.Tag as string == key)
        {
            return;
        }

        pill.Tag = key;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.Size.Body,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (autoTag)
        {
            var accent = Theme.AccentColor;
            row.Children.Add(new Border
            {
                // 「自动」灰字、没有底（PLAN-v26 T5；PLAN-v41 样式对齐：mac 是次要灰字、左右留 4，不垫底色）
                Padding = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = T("自动"),
                    FontSize = Theme.Size.Caption,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.SecondaryText(),
                },
            });
        }

        row.Children.Add(new FontIcon
        {
            Glyph = Glyphs.ChevronDown,
            FontSize = 10,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        pill.Content = row;
        AutomationProperties.SetItemStatus(pill, title);
    }

    private static Button IconButton(FontIcon icon, string name)
    {
        icon.Foreground ??= Theme.SecondaryText();
        var button = new Button
        {
            Content = icon,
            Width = 24,
            Height = 24,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Plain(button, Theme.SecondaryText());
        ToolTipService.SetToolTip(button, name);
        AutomationProperties.SetName(button, name);
        return button;
    }

    /// <summary>
    /// 原文那一排右边带字的动作（「替换原文」「盖回原图」，mac .labelStyle(.titleAndIcon)、正文号 medium、无边框）：图标 + 字，次要色，
    /// 平时收着，RefreshSourceArea 按这次的来源露出来。
    /// </summary>
    private static Button TextActionButton(string glyph, string title)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(new TextBlock { Text = title, FontSize = Theme.Size.Body, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
        var button = new Button
        {
            Content = content,
            Height = 24,
            MinHeight = 0,
            MinWidth = 0,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            Foreground = Theme.SecondaryText(),
            Visibility = Visibility.Collapsed,
        };
        Plain(button, Theme.SecondaryText());
        AutomationProperties.SetName(button, title);
        return button;
    }

    /// <summary>截图翻译交过来的那块图（TranslateHost.ShowRecognized，PLAN-v41 R210）：原文那一排露出「盖回原图」。</summary>
    public void SetOverlayShot(TranslateOverlayShot? shot)
    {
        _coordinator.OverlayShot = shot;
        RefreshSourceArea();
    }

    /// <summary>原文框右下角的「翻译 ↩」：强调色实心胶囊（24 高、左右 12、正文号 semibold），只在原文改过、还没重译时出现。</summary>
    private static Button TranslateCapsule()
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        content.Children.Add(new TextBlock { Text = T("翻译"), FontSize = Theme.Size.Body, FontWeight = FontWeights.SemiBold });
        content.Children.Add(new TextBlock { Text = "↩", FontSize = Theme.Size.Body, FontWeight = FontWeights.SemiBold, Opacity = 0.75 });
        var button = new Button
        {
            Content = content,
            Height = 24,
            MinHeight = 0,
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Theme.AccentColor),
            Foreground = new SolidColorBrush(Theme.OnAccentColor),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        // 悬停时照旧是强调色实心、白字（WinUI 默认会换成灰底黑字）
        Plain(button, new SolidColorBrush(Theme.OnAccentColor));
        ToolTipService.SetToolTip(button, T("翻译改过的原文（Enter）"));
        AutomationProperties.SetName(button, T("翻译"));
        return button;
    }

    private unsafe void ApplyNoActivateStyle()
    {
        var style = GetWindowLong((IntPtr)_hwnd.Value, -20);
        SetWindowLong((IntPtr)_hwnd.Value, -20, style | 0x08000000); // WS_EX_NOACTIVATE
    }

    private unsafe void RemoveNoActivateStyle()
    {
        var style = GetWindowLong((IntPtr)_hwnd.Value, -20);
        SetWindowLong((IntPtr)_hwnd.Value, -20, style & ~0x08000000);
    }

    private static bool IsDown(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);
}
