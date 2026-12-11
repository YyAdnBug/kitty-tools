// 首次打开的欢迎引导（MAC-DIFF「三屏欢迎引导」，照 mac Settings/OnboardingView.swift，N14）：盖在设置窗上的表单（mac 的 sheet，
// 和「高级…」同一层：挂在工具栏下沿、从工具栏底下滑出来，背后不变暗，PLAN-v44 复查外壳 15），三屏，
// 只有一个主按钮（继续 / 开始使用），Esc 关。
// 第一屏：App 图标 + 大标题 + 全部功能两列（家族色块 + 名字 + 说明，就是 设置 › 通用 › 功能 那一份，加了功能这里自己跟上）；
//   PLAN-v16 G2（mac d80c09b5）：每个功能一个勾选框，就是功能开关、立即生效（新装只勾着剪贴板、片段、启动器、翻译、截图、录制）；
//   PLAN-v44 复查（mac WelcomeScreen）：下面一组插件，默认不勾，勾了就是添加（便签、提醒、状态屏改成插件后只列功能的话新装的人看不到它们）；
// 第二屏：它住在托盘里（mac 这一屏是两项授权；Windows 上截图、粘贴回原程序都不用授权，换成托盘在哪）；
// 第三屏「按一下试试」：主要的全局快捷键一行一个（关着的功能、没设键的不列），真按下的那一行打勾（热键照常执行，面板照样弹出）；
// 底下「登录时自动打开」：首次默认勾，安装程序装的照安装时选的（R37），重看时跟着现在的状态；点「开始使用」时用户动过这个勾
// 才照它改（勾上去开、勾掉已开着的去关），没动过只有首次勾着、还没开的去开（mac OnboardingView.loginChange，PLAN-v44 复查 L1390）。
// 注册失败的快捷键那一行下面橙字写原因（按了也不会响，mac TryScreen）。关于页「重看欢迎引导」再打开它。
// PLAN-v29 G2（mac 0.10.5 a200851e 产品体检 A1）：每屏标题下只留一句；第三屏底下的两行小字去掉。
// PLAN-v44 照 mac：奶油底、品牌粉主按钮、换屏从右边滑进来、第三屏卡片右上角趴着一只眯眼的猫（打勾时点头）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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

    private bool _onboardingOpen;

    /// <summary>开着的欢迎引导那张表单（「高级…」开着时垫在它下面）。</summary>
    private Border? _onboardingCard;

    /// <summary>关掉引导（参数 = 是不是点了「开始使用」）。</summary>
    private Action<bool>? _closeOnboarding;

    /// <summary>首次的欢迎引导真的弹出来过（R69：--smoke 在新档上查它）。</summary>
    public static bool FirstRunOnboardingShown { get; private set; }

    /// <summary>--smoke 查完就关掉引导，接着走设置七页。</summary>
    public void CloseOnboardingForSmoke() => _closeOnboarding?.Invoke(false);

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
        };
        // 用户动过这个勾没有：没动就不改登录项（mac loginTouched）
        var loginTouched = false;
        autostart.Checked += (_, _) => loginTouched = true;
        autostart.Unchecked += (_, _) => loginTouched = true;
        var checks = new Dictionary<string, FontIcon>();
        var screen = 0;
        var body = new Border { Child = OnboardingWelcome() };
        // 只有一个品牌粉的主按钮（mac BrandButtonStyle，最宽 160 起）；↩ 就是它
        var next = new Button
        {
            Content = T("继续"),
            Style = Theme.Style("AccentButtonStyle"),
            MinWidth = 160,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 24),
        };
        var layout = new Grid { Padding = new Thickness(24, 20, 24, 0) };
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });
        Grid.SetRow(next, 1);
        layout.Children.Add(next);
        // mac OnboardingView：宽 580、至少 520 高（窗口矮时跟着矮、里面滚），奶油底（Style.brandCream）
        var available = _sheetHost.ActualHeight > 0 ? _sheetHost.ActualHeight - 12 : 520;
        var card = SheetCard(layout);
        card.Width = 580;
        card.MinHeight = Math.Min(520, available);
        card.MaxHeight = Math.Max(card.MinHeight, available);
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
            if (screen >= 2)
            {
                Close(begin: true);
                return;
            }

            // 前两屏的主按钮是翻到下一屏（换屏从右边滑进来，mac settle 滑动）
            screen++;
            body.Child = screen == 1 ? OnboardingTray() : OnboardingTry(checks, autostart);
            if (body.Child is FrameworkElement shown)
            {
                Motion.Entrance(shown, MotionCurve.Settle, rise: 0, slide: 24);
            }

            next.Content = screen == 2 ? T("开始使用") : T("继续");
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

        void OnPressed(string action)
        {
            if (checks.TryGetValue(action, out var check) && check.Visibility != Visibility.Visible)
            {
                check.Visibility = Visibility.Visible;
                Motion.Appear(check);
                _onboardingCat?.Nod();
            }
        }

        var hotKeys = ShellRuntime.Instance?.HotKeys;
        if (hotKeys is not null)
        {
            hotKeys.Pressed += OnPressed;
        }

        var started = false;
        try
        {
            _onboardingCard = card;
            _closeOnboarding = Close;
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
            if (hotKeys is not null)
            {
                hotKeys.Pressed -= OnPressed;
            }

            _onboardingOpen = false;
            _onboardingCard = null;
            _closeOnboarding = null;
        }

        if (started)
        {
            ApplyOnboardingLogin(loginTouched, autostart.IsChecked == true, firstRun);
        }

        SettingsService.MarkStarted();
        if (_currentPage == "general")
        {
            BuildPage("general");
        }
    }

    /// <summary>
    /// 「开始使用」时改不改开机启动（mac OnboardingView.loginChange）：动过勾就照它（勾上且没开的去开、勾掉且开着的去关）；
    /// 没动过只有首次勾着、还没开的去开。写不成照通用页那一行的提示。
    /// </summary>
    private static void ApplyOnboardingLogin(bool touched, bool checkedNow, bool firstRun)
    {
        var enabled = Autostart.IsEnabled();
        bool? wants = null;
        if (touched)
        {
            if (checkedNow != enabled)
            {
                wants = checkedNow;
            }
        }
        else if (firstRun && checkedNow && !enabled)
        {
            wants = true;
        }

        if (wants is not { } on)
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

    /// <summary>大标题（26）+ 一句说明，居中（mac Heading）。</summary>
    private static StackPanel OnboardingHeading(string title, string subtitle)
    {
        var heading = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        heading.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 26,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        heading.Children.Add(new TextBlock
        {
            Text = subtitle,
            Foreground = Theme.SecondaryText(),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        return heading;
    }

    /// <summary>白卡（mac 引导里那张卡：圆角、卡片底）。</summary>
    private static Border OnboardingCard(UIElement child) => new()
    {
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(16, 12, 16, 12),
        Background = Theme.CardBackground(),
        Child = child,
    };

    /// <summary>
    /// 第一屏：图标、标题、全部功能两列；下面一组插件（mac WelcomeScreen：便签、提醒这些成了插件，只列功能的话新装的人看不到它们），
    /// 同样两列带一句话、默认不勾、勾了就是添加，放不下的那一块自己滚（最高约两行半，看得出下面还有）。
    /// </summary>
    private UIElement OnboardingWelcome()
    {
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(0, 8, 0, 0) };
        var icon = AppIconImage(64);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        panel.Children.Add(icon);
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
        body.Children.Add(new ScrollViewer
        {
            Content = OnboardingChoices(Features.Plugins.ToArray()),
            MaxHeight = 150,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });
        panel.Children.Add(OnboardingCard(body));
        return panel;
    }

    /// <summary>引导第一屏的两列勾选框（功能那一组、插件那一组各一份）：勾选框就是开关，勾了立即生效（插件就是添加）。</summary>
    private static Grid OnboardingChoices(Feature[] features)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 12 };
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
    private static UIElement OnboardingTray()
    {
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(0, 40, 0, 0) };
        var tile = KindTile.Create("general", Glyphs.ChevronUp, 48);
        tile.HorizontalAlignment = HorizontalAlignment.Center;
        panel.Children.Add(tile);
        panel.Children.Add(OnboardingHeading(
            T("它住在托盘里"),
            T("点任务栏右下角的「^」找到它，能拖到任务栏上常驻")));
        return panel;
    }

    /// <summary>第三屏：按一下试试 + 登录时自动打开。</summary>
    /// <summary>第三屏卡片右上角趴着的那只猫（设置焕新 A6，mac OnboardingView：眯着眼，每打上一个勾点一下头）。</summary>
    private PeekingCat? _onboardingCat;

    private UIElement OnboardingTry(Dictionary<string, FontIcon> checks, CheckBox autostart)
    {
        var panel = new StackPanel { Spacing = 14, Padding = new Thickness(0, 8, 0, 0) };
        var heading = OnboardingHeading(T("按一下试试"), T("在任何程序里按下这些键，对应的功能就会出来"));
        panel.Children.Add(heading);

        // 照 mac：24 色块、名字中粗、✓ 在键帽左边、键帽贴右、行间发丝线（GroupCards 同一套分隔）
        var rows = new StackPanel { Spacing = 0 };
        checks.Clear();
        foreach (var action in OnboardingHotKeys)
        {
            if (!Features.IsOnFor(action) ||
                SettingsDefaults.BindingFor(SettingsService.Current, action).VirtualKey == 0 ||
                SettingsDefaults.Find(action) is not { } definition)
            {
                continue;
            }

            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(0, 7, 0, 7) };
            if (rows.Children.Count > 0)
            {
                row.BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
                row.BorderThickness = new Thickness(0, 1, 0, 0);
            }

            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(KindTile.Create(HotKeyFamily(action), HotKeyGlyph(action), 24));
            // 动作名是快捷键表里的中文、显示时 T；同字不同义的「截图」用 mac 的显式键（同托盘菜单）
            var title = action == HotKeyActions.Screenshot ? Core.L10n.Id("action.screenshot", "截图") : T(definition.DisplayName);
            var name = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.Medium });
            // 注册失败的（被别的程序占了、组合无效）：名字下面橙字写原因，按了也不会响（mac TryScreen，PLAN-v44 复查 L1385）
            if (ShellRuntime.Instance?.HotKeys is { } manager && !manager.IsRegistered(action) && manager.FailureFor(action) is { } problem)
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
            var keys = SettingsUi.KeyCaps(HotKeyManager.FormatFor(action));
            Grid.SetColumn((FrameworkElement)keys, 3);
            row.Children.Add(keys);
            var check = new FontIcon
            {
                Glyph = Glyphs.Check,
                FontSize = 16,
                Foreground = new SolidColorBrush(Theme.AccentColor),
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(check, T("按过了「{0}」", title));
            Grid.SetColumn(check, 2);
            row.Children.Add(check);
            checks[action] = check;
            rows.Children.Add(row);
        }

        if (rows.Children.Count > 0)
        {
            // 猫趴在卡片右上角的上沿往下看（64 宽、眯着眼）：卡片往下让出猫冒出来的那一截
            const double catWidth = 64;
            var cat = _onboardingCat = new PeekingCat(catWidth, happy: true);
            var card = OnboardingCard(rows);
            card.Margin = new Thickness(0, PeekingCat.EdgeFor(catWidth), 0, 0);
            cat.View.HorizontalAlignment = HorizontalAlignment.Right;
            cat.View.VerticalAlignment = VerticalAlignment.Top;
            cat.View.Margin = new Thickness(0, 0, 18, 0);
            // 猫不占位置（mac overlay + offset −edge）：整块往上挪回猫冒出来的那一截，卡片离标题还是 18（StackPanel 间距 14 + 4），猫叠进标题右边的空处
            var stage = new Grid { Margin = new Thickness(0, 4 - PeekingCat.EdgeFor(catWidth), 0, 0) };
            stage.Children.Add(card);
            stage.Children.Add(cat.View);
            panel.Children.Add(stage);
        }
        else
        {
            _onboardingCat = null;
            // 一行都列不出（一个功能都没勾，或勾的功能没有默认键）：换成「都准备好了」（同 mac TryScreen，REVIEW R94）
            panel.Children[panel.Children.IndexOf(heading)] = OnboardingHeading(T("都准备好了"), Features.Listed.Any(Features.IsOn)
                ? T("点托盘图标就能用；快捷键到 设置 › 快捷键 里设")
                : T("以后用得上，到 设置 › 通用 › 功能 里打开"));
        }

        autostart.HorizontalAlignment = HorizontalAlignment.Center;
        panel.Children.Add(autostart);
        return panel;
    }
}
