// 首次打开的欢迎引导（照 mac Settings/OnboardingView.swift）：盖在设置窗上的表单（mac 的 sheet，和「高级…」同一层：挂在工具栏下沿、
// 从工具栏底下滑出来，背后不变暗，PLAN-v44 复查外壳 15），奶油底，三屏，只有一个主按钮（继续 / 开始使用），没有跳过、页码、上一步；Esc 关。
// （mac 0.12.0 一度改成「先请他按一次 Alt + C」的两屏，2026-12-23 撤回了，PLAN-v54 跟着撤。）
// 第一屏：App 图标 + 大标题 + 全部功能两列（家族色块 + 名字 + 说明，就是 设置 › 通用 › 功能 那一份，加了功能这里自己跟上）；
//   PLAN-v16 G2（mac d80c09b5）：每个功能一个勾选框，就是功能开关、立即生效（新装只勾着剪贴板、启动器、翻译、截图、录制）；
//   PLAN-v44 复查（mac WelcomeScreen）：下面一组插件，默认不勾，勾了就是添加（便签、提醒、状态屏改成插件后只列功能的话新装的人看不到它们）；
// 第二屏：它住在托盘里（mac 这一屏是授权；Windows 上截图、粘贴回原程序都不用授权，换成托盘在哪）；
// 第三屏「按一下试试」：主要的全局快捷键一行一个（关着的功能、没设键的不列；注册失败的那一行下面橙字写原因，按了也不会响），64 宽的猫
//   趴在卡片右上角；底下「登录时自动打开」：首次默认勾，安装程序装的照安装时选的（R37），重看时跟着现在的状态；点「开始使用」时才算数
//   （OnboardingRules.LoginChange，PLAN-v44 复查 L1390）。
// - 真按下快捷键才打 ✓（热键照常执行，面板照样弹出）：面板、截图遮罩正盖在引导上，所以 ✓ 等设置窗重新拿到前台（面板收了、截完图回来）才弹，
//   猫也这时点头；按下的那一刻只让读屏念一句。按了什么都没盖上来的（只出了提示）过 0.8 秒自己弹。前两屏按过的，到第三屏已经打着。
// - 没走完（中途退出）下次启动接着开、从做到的那一屏起（Settings.OnboardingScreen，mac resume）；「开始使用」、Esc、关掉设置窗都算走完。
// 关于页「重看欢迎引导」再打开它（从第一屏、✓ 清空）。
// PLAN-v29 G2（mac 0.10.5 a200851e 产品体检 A1）：每屏标题下只留一句；第三屏底下的两行小字去掉。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>第三屏列的快捷键（同 mac TryScreen.shown：剪贴板、启动器、划词翻译、截图、截图翻译、录屏、快速记一条，REVIEW R94）。</summary>
    private static readonly string[] OnboardingHotKeys =
    {
        HotKeyActions.Clipboard, HotKeyActions.Launcher, HotKeyActions.SelectionTranslate,
        HotKeyActions.Screenshot, HotKeyActions.ScreenshotTranslate, HotKeyActions.Record, HotKeyActions.NoteCapture,
    };

    /// <summary>引导多宽、内容两边留多少（mac 580、36）。</summary>
    private const double OnboardingWidth = 580;

    private const double OnboardingInset = 36;

    private bool _onboardingOpen;

    /// <summary>开着的欢迎引导那张表单（「高级…」开着时垫在它下面）。</summary>
    private Border? _onboardingCard;

    /// <summary>关掉引导（参数 = 是不是点了「开始使用」）。</summary>
    private Action<bool>? _closeOnboarding;

    /// <summary>截图自检用：点主按钮、当成按过了一个快捷键（不等设置窗回到前台）。</summary>
    private Action? _advanceOnboarding;

    private Action<string>? _tickOnboarding;

    /// <summary>首次的欢迎引导真的弹出来过（R69：--smoke 在新档上查它）。</summary>
    public static bool FirstRunOnboardingShown { get; private set; }

    /// <summary>--smoke 查完就关掉引导，接着走设置各页。</summary>
    public void CloseOnboardingForSmoke() => _closeOnboarding?.Invoke(false);

    internal void AdvanceOnboardingForProbe() => _advanceOnboarding?.Invoke();

    internal void TickOnboardingForProbe(string action) => _tickOnboarding?.Invoke(action);

    /// <summary>设置窗排好版（有 XamlRoot）之后再弹：首次安装时 BuildPage 跑在窗口显示出来之前。</summary>
    private void ShowOnboardingWhenReady(bool firstRun)
    {
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (_shell.XamlRoot is not null)
            {
                _ = ShowOnboardingAsync(firstRun);
                return;
            }

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                _shell.Loaded -= OnLoaded;
                _ = ShowOnboardingAsync(firstRun);
            }

            _shell.Loaded += OnLoaded;
        });
    }

    private async Task ShowOnboardingAsync(bool firstRun)
    {
        if (_onboardingOpen || _shell.XamlRoot is null)
        {
            return;
        }

        _onboardingOpen = true;
        var autostart = new CheckBox
        {
            Content = T("登录时自动打开，开机后快捷键就能用"),
            FontSize = 13,
            IsChecked = SetupRecord.IsInstalled ? Autostart.IsEnabled() : firstRun || Autostart.IsEnabled(),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 16, 0, 0),
        };
        // 用户动过这个勾没有：没动就不改登录项（mac loginTouched）
        var loginTouched = false;
        autostart.Checked += (_, _) => loginTouched = true;
        autostart.Unchecked += (_, _) => loginTouched = true;

        // 做到哪一屏：没走完的接着开。只在首次记，重看不记
        void Remember(string? reached)
        {
            if (firstRun && SettingsService.Current.OnboardingScreen != reached)
            {
                SettingsService.Current.OnboardingScreen = reached;
                SaveOwn();
            }
        }

        var screen = OnboardingRules.Resume(firstRun ? SettingsService.Current.OnboardingScreen : null);
        Remember(screen);

        // 引导开着时按过、已经打上 ✓ 的；按过、✓ 还没弹的；现在这一屏怎么打 ✓（前两屏没有）
        var tried = new HashSet<string>(StringComparer.Ordinal);
        var pending = new List<string>();
        Action<string> tick = _ => { };
        FrameworkElement Build()
        {
            FrameworkElement view;
            if (screen == OnboardingRules.Try)
            {
                (view, tick) = OnboardingTry(tried, autostart);
            }
            else
            {
                view = screen == OnboardingRules.Welcome ? OnboardingWelcome() : OnboardingTray();
            }

            view.VerticalAlignment = VerticalAlignment.Center;
            return view;
        }

        var shown = Build();
        var body = new Grid { Children = { shown } };
        // 只有一个主按钮（mac BrandButtonStyle：字最窄 160 + 两边 16）；↩ 就是它
        var next = new Button
        {
            Content = screen == OnboardingRules.Try ? T("开始使用") : T("继续"),
            Style = Theme.Style("AccentButtonStyle"),
            MinWidth = 192,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 24),
        };
        Motion.PressScale(next);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // 铺满整张表单：换屏时两屏从左右两边进出，由它裁掉；设置窗拉得很矮时在里面滚
        var scroll = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        layout.Children.Add(scroll);
        Grid.SetRow(next, 1);
        layout.Children.Add(next);
        // mac OnboardingView：宽 580、至少 520 高（FitOnboarding），奶油底（Style.brandCream）
        var card = SheetCard(layout, new SolidColorBrush(Theme.EffectiveTheme == ElementTheme.Dark
            ? Windows.UI.Color.FromArgb(255, 42, 29, 34)
            : Windows.UI.Color.FromArgb(255, 255, 245, 240)));
        card.Width = OnboardingWidth;
        FitOnboarding(card);
        AutomationProperties.SetName(card, T("欢迎使用 Kitty Tools"));

        var done = new TaskCompletionSource<bool>();
        void Close(bool begin)
        {
            if (done.TrySetResult(begin))
            {
                DismissSheet(card, animate: true);
            }
        }

        void Advance()
        {
            if (screen == OnboardingRules.Try)
            {
                Close(begin: true);
                return;
            }

            screen = screen == OnboardingRules.Welcome ? OnboardingRules.Tray : OnboardingRules.Try;
            Remember(screen);
            next.Content = screen == OnboardingRules.Try ? T("开始使用") : T("继续");
            // 焦点可能还在第一屏的勾选框上：交给主按钮，别留在正滑出去的那一屏里
            next.Focus(FocusState.Programmatic);
            // 第一屏最高：表单停在这么高，不在换屏中途矮下去跳一下
            card.MinHeight = Math.Min(Math.Max(card.MinHeight, card.ActualHeight), card.MaxHeight);
            // 下一屏从右边滑进来、这一屏往左滑出去，都带淡（mac settle）；减弱动态效果时只淡
            var leaving = shown;
            leaving.IsHitTestVisible = false;
            // 第一屏比表单高（在里面滚）时只留看得见的那一截占地方：不然下一屏先照它的高居中，等它走了再往上跳
            leaving.MaxHeight = scroll.VerticalOffset + scroll.ViewportHeight;
            leaving.Margin = new Thickness(0, -scroll.VerticalOffset, 0, 0);
            if (!Motion.Reduced)
            {
                Motion.SlideTo(leaving, -OnboardingWidth, 0, MotionCurve.Settle);
            }

            Motion.Crossfade(leaving, show: false, fromZero: false, animate: true, done: () => body.Children.Remove(leaving));
            shown = Build();
            body.Children.Add(shown);
            Motion.Entrance(shown, MotionCurve.Settle, rise: 0, slide: (float)OnboardingWidth);
        }

        next.Click += (_, _) => Advance();
        card.KeyDown += (_, args) =>
        {
            // Esc 关（mac 藏着一个 cancelAction）；↩ 是主按钮（勾选框上的 ↩ 也算，同 mac .defaultAction）
            if (args.Key == Windows.System.VirtualKey.Escape)
            {
                args.Handled = true;
                Close(begin: false);
            }
            else if (args.Key == Windows.System.VirtualKey.Enter)
            {
                args.Handled = true;
                Advance();
            }
        };

        // 按过的打上 ✓（设置窗回到前台时）
        void Settle()
        {
            foreach (var action in pending.Where(tried.Add).ToList())
            {
                tick(action);
            }

            pending.Clear();
        }

        var idle = DispatcherQueue.CreateTimer();
        idle.IsRepeating = false;
        idle.Interval = TimeSpan.FromMilliseconds(800);
        idle.Tick += (_, _) =>
        {
            if (_active)
            {
                Settle();
            }
        };

        void OnPressed(string action)
        {
            if (tried.Contains(action) || pending.Contains(action))
            {
                return;
            }

            pending.Add(action);
            HudParts.Announce(next, T("按过了「{0}」", SettingsDefaults.RowTitleShown(action)));
            idle.Stop();
            idle.Start();
        }

        void OnActivated(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                Settle();
            }
        }

        var hotKeys = ShellRuntime.Instance?.HotKeys;
        if (hotKeys is not null)
        {
            hotKeys.Pressed += OnPressed;
        }

        Activated += OnActivated;
        var started = false;
        try
        {
            _onboardingCard = card;
            _closeOnboarding = Close;
            _advanceOnboarding = Advance;
            _tickOnboarding = action =>
            {
                pending.Add(action);
                Settle();
            };
            if (firstRun)
            {
                FirstRunOnboardingShown = true;
            }

            PresentSheet(card, animate: _active && AppWindow.IsVisible);
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (card.XamlRoot is not null && TopSheet() == card)
                {
                    next.Focus(FocusState.Programmatic);
                }
            });
            started = await done.Task;
        }
        finally
        {
            Activated -= OnActivated;
            if (hotKeys is not null)
            {
                hotKeys.Pressed -= OnPressed;
            }

            idle.Stop();
            _onboardingOpen = false;
            _onboardingCard = null;
            _closeOnboarding = null;
            _advanceOnboarding = null;
            _tickOnboarding = null;
        }

        if (started)
        {
            ApplyOnboardingLogin(loginTouched, autostart.IsChecked == true, firstRun);
        }

        Log.Info($"onboarding.closed started={started} tried={tried.Count}");
        Remember(null);
        SettingsService.MarkStarted();
        if (_currentPage == "general")
        {
            BuildPage("general");
        }
    }

    /// <summary>引导表单的高：至少 520，窗口矮时跟着矮、里面滚。窗口大小变了再调一次（_sheetHost.SizeChanged），底下的主按钮才一直够得着。</summary>
    private void FitOnboarding(Border card)
    {
        var available = _sheetHost.ActualHeight > 12 ? _sheetHost.ActualHeight - 12 : 520;
        card.MinHeight = Math.Min(520, available);
        card.MaxHeight = Math.Max(card.MinHeight, available);
    }

    /// <summary>「开始使用」时照勾选框改开机启动（OnboardingRules.LoginChange）；写不成照通用页那一行的提示。</summary>
    private static void ApplyOnboardingLogin(bool touched, bool checkedNow, bool firstRun)
    {
        if (OnboardingRules.LoginChange(touched, checkedNow, firstRun, Autostart.IsEnabled()) is not { } on)
        {
            return;
        }

        if (!Autostart.Set(on))
        {
            NoticeHost.Show(on ? T("没能写入开机启动") : T("没能取消开机启动"), T("注册表 Run 项写入失败"), NoticeTone.Warning);
        }
    }

    /// <summary>大标题（26）+ 一句说明，居中（mac Heading）。</summary>
    private static StackPanel OnboardingHeading(string title, string subtitle)
    {
        var headline = new TextBlock
        {
            Text = title,
            FontSize = 26,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        AutomationProperties.SetHeadingLevel(headline, AutomationHeadingLevel.Level1);
        var heading = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, Children = { headline } };
        heading.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 13,
            Foreground = Theme.SecondaryText(),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        return heading;
    }

    /// <summary>引导里的那张卡（mac RowCard、WelcomeScreen）：卡片底、发丝边。</summary>
    private static Border OnboardingCard(UIElement child, Thickness padding) => new()
    {
        CornerRadius = new CornerRadius(8),
        Padding = padding,
        Background = new SolidColorBrush(Theme.CardColor()),
        BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
        BorderThickness = new Thickness(1),
        Child = child,
    };

    /// <summary>打上的 ✓：强调色的实心圆勾，平时收着、不占位；弹出来从 0.3 放大（mac pop）。读屏由所在的那一行说。</summary>
    private static FontIcon OnboardingCheck()
    {
        var check = new FontIcon
        {
            Glyph = Glyphs.CheckCircle,
            FontSize = 16,
            Foreground = new SolidColorBrush(Theme.AccentColor),
            Visibility = Visibility.Collapsed,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(check, AccessibilityView.Raw);
        return check;
    }

    /// <summary>
    /// 第一屏：图标、标题、全部功能两列；下面一组插件（mac WelcomeScreen：便签、提醒这些成了插件，只列功能的话新装的人看不到它们），
    /// 同样两列带一句话、默认不勾、勾了就是添加，放不下的那一块自己滚（最高约两行半，看得出下面还有）。
    /// </summary>
    private FrameworkElement OnboardingWelcome()
    {
        var panel = new StackPanel { Spacing = 8, Padding = new Thickness(OnboardingInset, 12, OnboardingInset, 12) };
        // 点一下摇一摇、悬停时跟着指针倾斜（mac BrandIcon，同关于页）
        panel.Children.Add(BrandIcon(AppIconImage(64), 64));
        panel.Children.Add(OnboardingHeading(
            T("欢迎使用 Kitty Tools"),
            T("这些小工具都住在托盘里，用快捷键随叫随到")));

        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(OnboardingChoices(Features.Listed.ToArray()));
        body.Children.Add(new Border { Height = 1, Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)) });
        body.Children.Add(new TextBlock
        {
            Text = T("插件 · 用得上再勾，以后也能在 设置 › 插件 里添加"),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        // mac pluginHeight 132（一行带一句话约 44）；Windows 的字大一号，多给一点
        // 底边一段渐隐说明还能往下滚；内容底下多留同样高的一截，滚到底时最后一行完整露在它上面
        const double fade = 16;
        var plugins = OnboardingChoices(Features.Plugins.ToArray());
        plugins.Margin = new Thickness(0, 0, 0, fade);
        var card = Theme.CardColor();
        body.Children.Add(new Grid
        {
            Children =
            {
                new ScrollViewer
                {
                    Content = plugins,
                    MaxHeight = 150,
                    // 滚动条藏起来，两列和上面功能的两列对齐（mac scrollIndicators(.hidden)）
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                },
                new Border
                {
                    Height = fade,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    IsHitTestVisible = false,
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new Windows.Foundation.Point(0, 0),
                        EndPoint = new Windows.Foundation.Point(0, 1),
                        GradientStops =
                        {
                            new GradientStop { Offset = 0, Color = Theme.Argb(0, card.R, card.G, card.B) },
                            new GradientStop { Offset = 1, Color = card },
                        },
                    },
                },
            },
        });
        var choices = OnboardingCard(body, new Thickness(14));
        choices.Margin = new Thickness(0, 8, 0, 0);
        panel.Children.Add(choices);
        return panel;
    }

    /// <summary>引导第一屏的两列勾选框（功能那一组、插件那一组各一份）：勾选框就是开关，勾了立即生效（插件就是添加）。</summary>
    private static Grid OnboardingChoices(Feature[] features)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var index = 0; index < features.Length; index++)
        {
            if (index % 2 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var feature = features[index];
            // 色块和名字是勾选框的内容：点它们也算勾（mac OnboardingView 整块是 Toggle 的 label）
            var item = new Grid { ColumnSpacing = 10 };
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tile = FeatureTile(feature, 24);
            tile.VerticalAlignment = VerticalAlignment.Top;
            tile.Opacity = Features.IsOn(feature) ? 1 : SettingsUi.DisabledOpacity;
            item.Children.Add(tile);
            var text = new StackPanel { Spacing = 1 };
            text.Children.Add(new TextBlock { Text = Features.Title(feature), FontWeight = Microsoft.UI.Text.FontWeights.Medium });
            text.Children.Add(new TextBlock
            {
                Text = Features.Blurb(feature),
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                TextWrapping = TextWrapping.Wrap,
            });
            Grid.SetColumn(text, 1);
            item.Children.Add(text);
            // 勾选框就是功能开关（立即生效，热键、托盘跟着换）
            var choice = new CheckBox
            {
                IsChecked = Features.IsOn(feature),
                MinWidth = 0,
                Padding = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = item,
            };
            AutomationProperties.SetName(choice, T("{0}：{1}", Features.Title(feature), Features.Blurb(feature)));
            void Changed(bool on)
            {
                Features.Set(feature, on);
                tile.Opacity = on ? 1 : SettingsUi.DisabledOpacity;
            }

            choice.Checked += (_, _) => Changed(true);
            choice.Unchecked += (_, _) => Changed(false);
            Grid.SetRow(choice, index / 2);
            Grid.SetColumn(choice, index % 2);
            grid.Children.Add(choice);
        }

        return grid;
    }

    /// <summary>第二屏：它住在托盘里（mac 这一屏是授权）。</summary>
    private static FrameworkElement OnboardingTray()
    {
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(OnboardingInset, 12, OnboardingInset, 12) };
        var tile = KindTile.Create("general", Glyphs.ChevronUp, 48);
        tile.HorizontalAlignment = HorizontalAlignment.Center;
        panel.Children.Add(tile);
        panel.Children.Add(OnboardingHeading(
            T("它住在托盘里"),
            T("点任务栏右下角的「^」找到它，能拖到任务栏上常驻")));
        return panel;
    }

    /// <summary>
    /// 第三屏（mac TryScreen）：标题 + 一句、列着快捷键的白卡（开心的猫趴在右上角）、「登录时自动打开」。一行都列不出（一个功能都没开，
    /// 或开着的没设键）时换成「都准备好了」。返回的第二样：打 ✓、猫点一下头。
    /// </summary>
    private static (FrameworkElement View, Action<string> Tick) OnboardingTry(IReadOnlySet<string> tried, CheckBox autostart)
    {
        var rows = new StackPanel();
        var ticks = new Dictionary<string, Action>(StringComparer.Ordinal);
        foreach (var action in OnboardingHotKeys)
        {
            if (!Features.IsOnFor(action) || SettingsDefaults.BindingFor(SettingsService.Current, action).VirtualKey == 0)
            {
                continue;
            }

            if (rows.Children.Count > 0)
            {
                // 行间发丝线从文字那一列起，右端和行内容一样缩 12
                rows.Children.Add(new Border
                {
                    Height = 1,
                    Margin = new Thickness(46, 0, 12, 0),
                    Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
                });
            }

            var (row, tick) = OnboardingRow(action, tried.Contains(action));
            rows.Children.Add(row);
            ticks[action] = tick;
        }

        var any = rows.Children.Count > 0;
        var panel = new StackPanel { Padding = new Thickness(OnboardingInset, 12, OnboardingInset, 12) };
        panel.Children.Add(any
            ? OnboardingHeading(T("按一下试试"), T("在任何程序里按下这些键，对应的功能就会出来"))
            : OnboardingHeading(T("都准备好了"), Enum.GetValues<Feature>().Any(Features.IsOn)
                ? T("点托盘图标就能用；快捷键到 设置 › 快捷键 里设")
                : T("以后用得上，到 设置 › 通用 › 功能 里打开")));
        PeekingCat? cat = null;
        if (any)
        {
            // 猫趴在卡片右上角的上沿往下看（64 宽、眯着眼）。不占位置（mac overlay + offset −edge）：整块往上挪回猫冒出来的那一截，
            // 卡片离标题还是 18，猫叠进标题右边的空处
            const double catWidth = 64;
            var edge = PeekingCat.EdgeFor(catWidth);
            cat = new PeekingCat(catWidth, happy: true);
            cat.View.HorizontalAlignment = HorizontalAlignment.Right;
            cat.View.VerticalAlignment = VerticalAlignment.Top;
            cat.View.Margin = new Thickness(0, 0, 18, 0);
            var card = OnboardingCard(rows, default);
            card.Margin = new Thickness(0, edge, 0, 0);
            panel.Children.Add(new Grid { Margin = new Thickness(0, 18 - edge, 0, 0), Children = { card, cat.View } });
        }

        panel.Children.Add(autostart);
        return (panel, pressed =>
        {
            if (ticks.TryGetValue(pressed, out var show))
            {
                show();
            }

            cat?.Nod();
        });
    }

    /// <summary>
    /// 一行快捷键：24 色块、名字（注册失败的下面橙字写原因，按了也不会响）、✓、键帽贴着行的右边。✓ 平时不占位，按过之后出在键帽左边。
    /// 整行一个读屏元素：名字 + 组合，状态「已试过 / 还没按过」。
    /// </summary>
    private static (FrameworkElement Row, Action Tick) OnboardingRow(string action, bool done)
    {
        var title = SettingsDefaults.RowTitleShown(action);
        var row = new SpokenGroup { ColumnSpacing = 10, MinHeight = 40, Padding = new Thickness(12, 8, 12, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(KindTile.Create(HotKeyFamily(action), HotKeyGlyph(action), 24));

        var name = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.Medium });
        var problem = ShellRuntime.Instance?.HotKeys is { } manager && !manager.IsRegistered(action) ? manager.FailureFor(action) : null;
        if (problem is not null)
        {
            name.Children.Add(new TextBlock
            {
                Text = problem,
                FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                Foreground = Theme.Caution(),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var check = OnboardingCheck();
        Grid.SetColumn(check, 2);
        row.Children.Add(check);
        var shortcut = HotKeyManager.FormatFor(action);
        var keys = SettingsUi.KeyCaps(shortcut);
        Grid.SetColumn((FrameworkElement)keys, 3);
        row.Children.Add(keys);

        row.Combine();
        AutomationProperties.SetName(row, problem is null ? $"{title} {shortcut}" : T("{0}，{1}", $"{title} {shortcut}", problem));
        AutomationProperties.SetItemStatus(row, done ? T("已试过") : T("还没按过"));
        if (done)
        {
            check.Visibility = Visibility.Visible;
        }

        return (row, () =>
        {
            AutomationProperties.SetItemStatus(row, T("已试过"));
            check.Visibility = Visibility.Visible;
            Motion.Grow(check, 0.3f);
        });
    }
}
