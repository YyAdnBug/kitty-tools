// 第一次打开的引导（PLAN-v54，照 mac 0.12.0 Settings/OnboardingView.swift，2026-12-22 界面做减法 B2）：盖在设置窗上的表单（和「高级…」同一层：
// 挂在工具栏下沿、从工具栏底下滑出来，背后不变暗），奶油底，两屏，先成功一次——推翻原来的三屏（挑功能 → 它住在托盘里 → 按一下试试）：
// 第一屏：几个大键帽 + 趴在上面的探头猫，只请他按一次 Alt + C，剪贴板真的弹出来（ShellRuntime 先让剪贴板里现有的那一条进历史，
//   ClipboardService.RecordCurrent，不会是空的）；剪贴板这个键用不了（关了、没设键、没注册上）时换启动器、截图，都用不了就直接第二屏。
// 第二屏「还有这几个」：主要的全局快捷键一行一个（关着的功能、没设键的不列；注册失败的那一行下面橙字写原因），64 宽的猫趴在卡片右上角；
//   底下「登录时自动打开」：首次默认勾，安装程序装的照安装时选的（R37），重看时跟着现在的状态；点「开始使用」时才算数（OnboardingRules.LoginChange）。
// - 真按下快捷键才打 ✓（热键照常执行，面板照样弹出）：面板、截图遮罩正盖在引导上，所以 ✓ 等设置窗重新拿到前台（面板收了、截完图回来）才弹，
//   猫也这时点头；按下的那一刻只让读屏念一句。按了什么都没盖上来的（只出了提示）过 0.8 秒自己弹。
// - 只有一个主按钮（继续 / 开始使用），没有跳过、页码、上一步；Esc 关。不要授权、不列功能和插件：用得上时在原处提。
// - 没走完（中途退出）下次启动接着开、从做到的那一屏起（Settings.OnboardingScreen）；「开始使用」、Esc、关掉设置窗都算走完。
// 关于页「重看欢迎引导」再打开它（从第一屏、✓ 清空）。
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
    /// <summary>第二屏列的快捷键（同 mac TryScreen.shown：剪贴板、启动器、划词翻译、截图、截图翻译、录屏、快速记一条，REVIEW R94）。</summary>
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
        // R37：安装程序装的，安装时已经问过开机启动：设置里记的照注册表实际的值（通用页那个开关显示得对）。
        if (SetupRecord.IsInstalled)
        {
            SettingsService.Current.StartWithWindows = Autostart.IsEnabled();
        }

        var autostart = new CheckBox
        {
            Content = T("登录时自动打开，开机后快捷键就能用"),
            IsChecked = SetupRecord.IsInstalled ? Autostart.IsEnabled() : firstRun || Autostart.IsEnabled(),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 16, 0, 0),
        };
        // 用户动过这个勾没有：没动就不改登录项（mac loginTouched）
        var loginTouched = false;
        autostart.Checked += (_, _) => loginTouched = true;
        autostart.Unchecked += (_, _) => loginTouched = true;

        // 做到哪一屏：没走完的接着开；一个键都按不了时没有第一屏。只在首次记，重看不记
        void Remember(string? screen)
        {
            if (firstRun && SettingsService.Current.OnboardingScreen != screen)
            {
                SettingsService.Current.OnboardingScreen = screen;
                SaveOwn();
            }
        }

        var reached = OnboardingRules.Resume(firstRun ? SettingsService.Current.OnboardingScreen : null);
        Remember(reached);
        var ask = reached == OnboardingRules.First ? OnboardingRules.Asks(OnboardingUsable) : null;

        // 引导开着时按过、已经打上 ✓ 的；按过、✓ 还没弹的；现在这一屏怎么打 ✓
        var tried = new HashSet<string>(StringComparer.Ordinal);
        var pending = new List<string>();
        Action<string> tick = _ => { };
        FrameworkElement Build()
        {
            var (view, mark) = ask is { } action ? OnboardingFirst(action) : OnboardingTry(tried, autostart);
            tick = mark;
            view.VerticalAlignment = VerticalAlignment.Center;
            return view;
        }

        var shown = Build();
        var body = new Grid { Children = { shown } };
        // 只有一个主按钮（mac BrandButtonStyle：字最窄 160 + 两边 16）；↩ 就是它
        var next = new Button
        {
            Content = ask is null ? T("开始使用") : T("继续"),
            Style = Theme.Style("AccentButtonStyle"),
            MinWidth = 192,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 24),
        };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // 铺满整张表单：换屏时两屏从左右两边进出，由它裁掉；设置窗拉得很矮时在里面滚
        layout.Children.Add(new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });
        Grid.SetRow(next, 1);
        layout.Children.Add(next);
        // mac OnboardingView：宽 580、至少 520 高（FitOnboarding），奶油底（Style.brandCream）
        var card = SheetCard(layout);
        card.Width = OnboardingWidth;
        FitOnboarding(card);
        card.Background = new SolidColorBrush(Theme.EffectiveTheme == ElementTheme.Dark
            ? Windows.UI.Color.FromArgb(255, 42, 29, 34)
            : Windows.UI.Color.FromArgb(255, 255, 245, 240));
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
            if (ask is null)
            {
                Close(begin: true);
                return;
            }

            ask = null;
            Remember(OnboardingRules.Try);
            next.Content = T("开始使用");
            // 第二屏从右边滑进来、第一屏往左滑出去，都带淡（mac settle）；减弱动态效果时只淡
            var leaving = shown;
            leaving.IsHitTestVisible = false;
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

        if (Autostart.Set(on))
        {
            SettingsService.Current.StartWithWindows = on;
            SettingsService.Save();
        }
        else
        {
            NoticeHost.Show(on ? T("没能写入开机启动") : T("没能取消开机启动"), T("注册表 Run 项写入失败"), NoticeTone.Warning);
        }
    }

    /// <summary>这个动作此刻按得响吗：功能开着、设了键、没有注册失败。</summary>
    private static bool OnboardingUsable(string action) =>
        Features.IsOnFor(action) &&
        SettingsDefaults.BindingFor(SettingsService.Current, action).VirtualKey != 0 &&
        ShellRuntime.Instance?.HotKeys.FailureFor(action) is null;

    /// <summary>大标题（28 粗，mac figure）。</summary>
    private static TextBlock OnboardingHeadline(string title)
    {
        var headline = new TextBlock
        {
            Text = title,
            FontSize = Theme.Size.Figure,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        AutomationProperties.SetHeadingLevel(headline, AutomationHeadingLevel.Level1);
        return headline;
    }

    /// <summary>打上的 ✓：强调色的实心圆勾，平时收着、不占位；弹出来从 0.3 放大（mac pop）。读屏由所在的那一行说。</summary>
    private static FontIcon OnboardingCheck(Thickness margin)
    {
        var check = new FontIcon
        {
            Glyph = Glyphs.CheckCircle,
            FontSize = 16,
            Margin = margin,
            Foreground = new SolidColorBrush(Theme.AccentColor),
            Visibility = Visibility.Collapsed,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(check, AccessibilityView.Raw);
        return check;
    }

    private static void PopCheck(FontIcon check)
    {
        check.Visibility = Visibility.Visible;
        Motion.Grow(check, 0.3f);
    }

    /// <summary>
    /// 第一屏（mac FirstScreen）：标题、趴着猫的大键帽、一句请他按；按过之后猫换成开心的、点一下头，那一句换成接下来能做什么。
    /// 返回的第二样：打 ✓（按的不是这一个时什么都不做，到第二屏那一行已经打着）。
    /// </summary>
    private static (FrameworkElement View, Action<string> Tick) OnboardingFirst(string action)
    {
        var clipboard = action == HotKeyActions.Clipboard;
        var shortcut = HotKeyManager.FormatFor(action);

        const double catWidth = 96;
        var cat = new PeekingCat(catWidth);
        cat.View.HorizontalAlignment = HorizontalAlignment.Center;
        cat.View.VerticalAlignment = VerticalAlignment.Top;
        var keys = BigKey.Row(shortcut);
        keys.Margin = new Thickness(0, PeekingCat.EdgeFor(catWidth), 0, 0);
        var stage = new SpokenGroup { HorizontalAlignment = HorizontalAlignment.Center, Children = { keys, cat.View } };
        AutomationProperties.SetName(stage, shortcut);

        var check = OnboardingCheck(new Thickness(0, 0, 6, 0));
        var line = new TextBlock
        {
            Text = clipboard ? T("按一下，看看你复制过什么") : T("按一下试试：{0}", SettingsDefaults.RowTitleShown(action)),
            FontSize = Theme.Size.Title,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        var caption = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        caption.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        caption.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        caption.Children.Add(check);
        Grid.SetColumn(line, 1);
        caption.Children.Add(line);

        var panel = new StackPanel { Spacing = 28, Padding = new Thickness(OnboardingInset, 12, OnboardingInset, 12) };
        panel.Children.Add(OnboardingHeadline(T("欢迎使用 Kitty Tools")));
        panel.Children.Add(stage);
        panel.Children.Add(caption);
        return (panel, pressed =>
        {
            if (pressed != action)
            {
                return;
            }

            line.Text = clipboard ? T("就是这样。以后选一条按回车，就粘贴到正在打字的地方") : T("就是这样，在任何程序里都能按");
            PopCheck(check);
            cat.Cheer();
            cat.Nod();
        });
    }

    /// <summary>
    /// 第二屏（mac TryScreen）：标题 + 一句、列着快捷键的白卡（开心的猫趴在右上角）、「登录时自动打开」。一行都列不出（一个功能都没开，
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
        var heading = new StackPanel { Spacing = 4 };
        heading.Children.Add(OnboardingHeadline(any ? T("还有这几个") : T("都准备好了")));
        heading.Children.Add(new TextBlock
        {
            Text = any
                ? T("在任何程序里按下这些键，对应的功能就会出来")
                : Enum.GetValues<Feature>().Any(Features.IsOn)
                    ? T("点托盘图标就能用；快捷键到 设置 › 快捷键 里设")
                    : T("以后用得上，到 设置 › 通用 › 功能 里打开"),
            Foreground = Theme.SecondaryText(),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var panel = new StackPanel { Padding = new Thickness(OnboardingInset, 12, OnboardingInset, 12) };
        panel.Children.Add(heading);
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
            var card = new Border
            {
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, edge, 0, 0),
                Background = new SolidColorBrush(Theme.CardColor()),
                BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
                BorderThickness = new Thickness(1),
                Child = rows,
            };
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
                FontSize = Theme.Size.Caption,
                Foreground = Theme.Caution(),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var check = OnboardingCheck(default);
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
            PopCheck(check);
        });
    }
}
