// 提醒的全屏（PLAN-v12 N6，照 mac Reminders/ReminderScreen.swift）：每块屏借状态屏的「透出」画面——分层压暗窗（后面的窗口看得见）+
// 中间一块 HUD 底板：表情、标题（几条合在一起）、说明、「10:00 · 20 秒后自己收起」，下面一排按钮：稍后 5 分钟 / 15 分钟 / 1 小时、知道了。
// 和状态屏的根本区别：不拦键盘鼠标，按钮直接点。鼠标所在那块屏的底板拿前台，Enter / Esc = 知道了；稍后只能点。
// 出现后 1 秒内的按键、点击都不算，按钮这 1 秒里藏着、过了再 0.12 秒淡入（正在打字时弹出来，下一下回车不会把它关掉）。
// 设了时长的到点自己收 = 知道了。
// 怎么动（PLAN-v72 照 mac）：压暗层和底板整扇 0.12 秒淡进来，里面**没有出场**（表情不落、标题不逐字——那是状态屏的）；收掉时键盘当场还给
// 前台程序、画面 0.15 秒淡掉；减弱动态效果时直接出现、直接没。那行小字里几点几分直接换，只有秒数往下滚。
// 底板里的排法照 mac ReminderScreenView（PLAN-v38 块 7 样式对齐）：表情 → 标题 → 说明 → 小字（max(13, 标题 × 0.22) medium、离上面 标题 × 0.4）
// → 进不去状态屏的橙字（max(13, 标题 × 0.2)）→ 一排按钮（离上面 标题 × 0.55）：次要色的「稍后」+ 几颗 HUD 胶囊（white 0.16、白字、高 30、
// 左右 14，按下 0.24、缩到 0.96）、空 12、强调色胶囊的「知道了」（高 30，按下 0.10 秒缩到 0.97）；14 号 medium，间距 10。
// 底板连内边距不超过屏宽 80%（左右各留 10%）。
// 又有一条合进来时原地换内容（同 mac）：压暗层和窗口都不动，底板里换成新的一列，时长和那 1 秒从这一刻重新数。
// 换屏时没变的那几块屏一点不动，变了的重摆、不重新淡入，倒数、按钮出没出来都接着（mac screensChanged，E13）。
// 进入状态屏没进去时，底板上多一行橙字说为什么。正在录屏 / 录音时不出全屏（ReminderCenter 降成轻提醒）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;

namespace KittyTools;

internal static class ReminderScreen
{
    /// <summary>底板上写什么。Seconds：多久自己收（0 = 点了才收）；Snoozes：「稍后」的几个选项（分钟）；Note：进入状态屏没进去的原因。</summary>
    internal sealed record Content(string Title, string? Detail, string Symbol, int Seconds, IReadOnlyList<int> Snoozes, string? Note);

    /// <summary>出现后多久之内的按键、点击不算。</summary>
    private const int SettleMs = 1000;

    /// <summary>一块屏：压暗层、底板窗口和里面换得掉的那一列。</summary>
    private sealed class Screen
    {
        public required IntPtr Scrim { get; init; }

        public required WindowFade ScrimFade { get; init; }

        public required Window Plate { get; init; }

        public required WindowFade PlateFade { get; init; }

        public required UserControl Root { get; init; }

        public required Border Board { get; init; }

        public required PixelBounds Bounds { get; init; }

        public required double Scale { get; init; }

        public required bool Key { get; init; }

        /// <summary>小字里的几点几分、「18 秒后自己收起」（点了才收的没有）。</summary>
        public TextBlock? Clock { get; set; }

        public TickerText? Countdown { get; set; }

        public StackPanel? Buttons { get; set; }

        public IntPtr PlateHandle => WinRT.Interop.WindowNative.GetWindowHandle(Plate);
    }

    private static readonly List<Screen> Screens = new();
    private static Content? _content;
    private static Action? _onDone;
    private static Action<int>? _onSnooze;
    private static Action<double>? _onExpired;
    private static long _shownAt;
    private static int _remaining;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _countdown;

    /// <summary>过了出现后的那 1 秒：按钮能点、按键算数。</summary>
    private static bool _settled = true;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _settle;

    /// <summary>出来之前的前台窗口：收掉时键盘还给它。</summary>
    private static Windows.Win32.Foundation.HWND _previous;

    /// <summary>自己在关（Close）：只有这时底板才让关。</summary>
    private static bool _closing;

    /// <summary>按内容算（mac 同），不按窗口数：显示器全断开的那一会儿一扇都没有，屏回来还要再摆出来。</summary>
    public static bool IsShowing => _content is not null;

    /// <summary>出来；已经在了就原地换内容（时长和那 1 秒都从这一刻重新数）。建不出来返回 false（已建的都撤掉，调用方退回底部的轻提醒）。</summary>
    /// <param name="onExpired">倒数到 0 自己收起时调（传出来了几秒），由 ReminderCenter 看有没有人碰过再定算不算「知道了」（E7）；没给就当「知道了」。</param>
    public static bool Show(Content content, Action onDone, Action<int> onSnooze, Action<double>? onExpired = null)
    {
        _onDone = onDone;
        _onSnooze = onSnooze;
        _onExpired = onExpired;
        // 内容一样就不重来（mac 的 == 按值比；record 比 Snoozes 比的是引用，每次新建的列表永远不等）。
        if (IsShowing && _content is { } shown && shown with { Snoozes = content.Snoozes } == content &&
            shown.Snoozes.SequenceEqual(content.Snoozes))
        {
            return true;
        }

        var replacing = Screens.Count > 0;
        _content = content;
        _shownAt = Environment.TickCount64;
        _remaining = content.Seconds;
        _settled = false;
        try
        {
            if (replacing)
            {
                foreach (var screen in Screens)
                {
                    Fill(screen, content);
                }
            }
            else
            {
                var front = Foreground.Get();
                _previous = front != default && !Foreground.IsOurs(front) ? front : default;
                Arrange(content);
            }
        }
        catch (Exception ex)
        {
            // R78：建到一半失败，先建好的压暗层留在屏上吃点击，「点了才收」的提醒没人收得掉：都撤掉，退回轻提醒。
            Log.Error("reminder.screen-failed", ex);
            Close(fades: false);
            return false;
        }

        Announce(content);
        WaitToSettle();
        _countdown?.Stop();
        _countdown = Timer(1000, repeating: true, Tick);
        Log.Info($"reminder.screen-show screens={Screens.Count} seconds={content.Seconds} replaced={replacing}");
        return true;
    }

    /// <summary>
    /// 每块屏一张（mac arrangePanels）：位置、大小、缩放都没变的不动；变了的在新地方重摆、不重新淡入；多出来的屏补一张（淡入）；少了的收掉。
    /// 鼠标所在那块拿前台（Enter / Esc 才有人收）；鼠标不在任何一块上时第一块拿。拿着前台的那块屏拔掉了，由留下的那几块里该拿的拿回来（mac 同）。
    /// </summary>
    private static void Arrange(Content content)
    {
        var old = Screens.ToList();
        var before = old.Count;
        Screens.Clear();
        var front = (IntPtr)Foreground.Get();
        var held = old.Any(item => item.PlateHandle == front);
        Windows.Win32.PInvoke.GetCursorPos(out var cursor);
        var monitors = ScreenCapture.Monitors();
        var keyIndex = Math.Max(0, monitors.FindIndex(monitor =>
            cursor.X >= monitor.Bounds.Left && cursor.X < monitor.Bounds.Right &&
            cursor.Y >= monitor.Bounds.Top && cursor.Y < monitor.Bounds.Bottom));
        try
        {
            for (var index = 0; index < monitors.Count; index++)
            {
                var (bounds, scale) = monitors[index];
                if (old.FirstOrDefault(item => item.Bounds == bounds && Math.Abs(item.Scale - scale) < 0.001) is { } kept)
                {
                    old.Remove(kept);
                    Screens.Add(kept);
                    continue;
                }

                var key = index == keyIndex;
                var fades = index >= before && !Motion.Reduced;
                var screen = Build(bounds, scale, key, fades);
                Screens.Add(screen);
                Fill(screen, content);
                // 先隐身露面、画上几帧再显形（同状态屏透出的底板）：不然先白一块半屏大的空窗，等排好才缩成底板。
                // 压暗也等这一刻一起淡（mac 在同一扇窗里）：建窗口占着界面线程，早开始的话开头几帧画不出来，桌面是一下子暗下去的。
                var began = System.Diagnostics.Stopwatch.GetTimestamp();
                StatusScreenPanel.RevealWhenDrawn(screen.Plate, screen.PlateHandle, key, () => !Screens.Contains(screen), () =>
                {
                    screen.ScrimFade.In();
                    screen.PlateFade.In();
                    Log.Info($"reminder.screen-shown wait={System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:F0}ms");
                });
            }
        }
        finally
        {
            Drop(old, fades: false);
        }

        // 新摆的那块会自己拿前台；轮到留下来的那块拿、原来又是我们拿着的，补这一下——不然回车进了底下的程序
        front = (IntPtr)Foreground.Get();
        if (held && Screens.ElementAtOrDefault(keyIndex) is { } next && !Screens.Any(item => item.PlateHandle == front) && next.Root.IsLoaded)
        {
            Foreground.Restore(new Windows.Win32.Foundation.HWND(next.PlateHandle));
            next.Root.Focus(FocusState.Programmatic);
        }
    }

    public static void Dismiss() => Close();

    /// <summary>显示器插拔、改分辨率（WM_DISPLAYCHANGE，PLAN-v26 E1，同 mac 0.10.1 E13）：显示着就按现在的屏重摆，倒数接着数、按钮的事照旧。</summary>
    public static void DisplaysChanged()
    {
        if (!IsShowing || _content is not { } content)
        {
            return;
        }

        try
        {
            Arrange(content);
            Log.Info($"reminder.screen-relaid screens={Screens.Count}");
        }
        catch (Exception ex)
        {
            // 重摆失败（R78 同款）：当成知道了，免得「点了才收」的那几条没人收得掉
            Log.Error("reminder.screen-relay-failed", ex);
            Done();
        }
    }

    /// <summary>收掉（mac dismiss）：键盘当场还给前台程序，画面再淡 0.15 秒。</summary>
    private static void Close(bool fades = true)
    {
        _countdown?.Stop();
        _countdown = null;
        _settle?.Stop();
        _settle = null;
        _settled = true;
        var closing = Screens.ToList();
        Screens.Clear();
        _content = null;
        var front = (IntPtr)Foreground.Get();
        if (_previous != default && closing.Any(screen => screen.PlateHandle == front))
        {
            Foreground.Restore(_previous);
        }

        _previous = default;
        Drop(closing, fades);
    }

    /// <summary>关掉这几块屏的窗口；fades：先整扇淡掉。</summary>
    private static void Drop(List<Screen> screens, bool fades)
    {
        if (screens.Count == 0)
        {
            return;
        }

        void Shut()
        {
            _closing = true;
            try
            {
                foreach (var screen in screens)
                {
                    try
                    {
                        WindowReveal.HideNow(screen.Plate);
                        screen.Plate.Close();
                    }
                    catch
                    {
                        // 已经关了。
                    }

                    StatusScreenPanel.DestroyScrim(screen.Scrim);
                }
            }
            finally
            {
                _closing = false;
            }
        }

        if (fades && !Motion.Reduced)
        {
            WindowFade.Vanish(screens.SelectMany(screen => new[] { screen.PlateFade, screen.ScrimFade }).ToList(), Shut);
        }
        else
        {
            Shut();
        }
    }

    private static string ClockText() => Core.L10n.Id("time.hourMinute", "{0:H:mm}", DateTime.Now);

    private static string CountdownText() => T("{0} 秒后自己收起", Math.Max(0, _remaining));

    /// <summary>每秒：小字换一下（秒数滚过去）、再提到最上面；设了时长的数到 0 = 知道了。</summary>
    private static void Tick()
    {
        if (!IsShowing)
        {
            return;
        }

        // 用户自己进了状态屏（快捷键、托盘）：先收着，退出后 ReminderCenter.Recheck 再摆出来——不然这边和状态屏每秒都往最上面提，来回抢。
        if (StatusScreenHost.Active)
        {
            Close(fades: false);
            return;
        }

        if (_content is { Seconds: > 0 } && --_remaining <= 0)
        {
            if (_onExpired is { } expired)
            {
                var shown = (Environment.TickCount64 - _shownAt) / 1000.0;
                Close();
                expired(shown);
            }
            else
            {
                Done();
            }

            return;
        }

        foreach (var screen in Screens)
        {
            if (screen.Clock is { } clock && clock.Text != ClockText())
            {
                clock.Text = ClockText();
            }

            if (screen.Countdown is { } countdown)
            {
                countdown.Text = CountdownText();
            }

            StatusScreenPanel.RaiseStack(screen.PlateHandle, screen.Scrim);
        }
    }

    /// <summary>按钮先藏着，1 秒后淡入（mac settle，C7）；换了内容重新等。</summary>
    private static void WaitToSettle()
    {
        _settle?.Stop();
        _settle = Timer(SettleMs, repeating: false, () =>
        {
            _settled = true;
            foreach (var screen in Screens)
            {
                if (screen.Buttons is { } buttons)
                {
                    buttons.IsHitTestVisible = true;
                    Motion.Fade(buttons, 1f, MotionCurves.FadeInSeconds);
                }
            }
        });
    }

    private static Microsoft.UI.Dispatching.DispatcherQueueTimer Timer(int milliseconds, bool repeating, Action action)
    {
        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = repeating;
        timer.Tick += (_, _) => action();
        timer.Start();
        return timer;
    }

    private static void Done()
    {
        var done = _onDone;
        Close();
        done?.Invoke();
    }

    private static void Snooze(int minutes)
    {
        var snooze = _onSnooze;
        Close();
        snooze?.Invoke(minutes);
    }

    /// <summary>一块屏的压暗层和底板窗口（还没内容、还没显示）。收按键的那一层：Enter / Esc = 知道了。fades：淡进来。</summary>
    private static Screen Build(PixelBounds bounds, double scale, bool key, bool fades)
    {
        scale = scale <= 0 ? 1 : scale;
        var board = new Border { Background = new SolidColorBrush(StatusScreenView.HudFill) };
        var root = new UserControl
        {
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            RequestedTheme = ElementTheme.Dark,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Content = board,
        };
        root.KeyDown += (_, args) =>
        {
            if (args.Key is VirtualKey.Enter or VirtualKey.Escape && _settled)
            {
                args.Handled = true;
                Done();
            }
        };

        var plate = new Window { Title = T("提醒") };
        plate.AppWindow.IsShownInSwitchers = false;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        plate.AppWindow.SetPresenter(presenter);
        plate.ExtendsContentIntoTitleBar = true;
        // Alt+F4、系统菜单关不掉底板（同状态屏的窗）：关掉的话压暗层留在屏幕上、点了才收的那种再也收不掉，那块屏的鼠标一直被挡着。
        plate.AppWindow.Closing += (_, args) => args.Cancel = !_closing;
        plate.Content = root;
        plate.AppWindow.MoveAndResize(new RectInt32(bounds.Left, bounds.Top, bounds.Width, bounds.Height / 2));
        var plateFade = new WindowFade(WinRT.Interop.WindowNative.GetWindowHandle(plate));
        if (fades)
        {
            plateFade.Set(0);
        }

        // 压暗层最后建：前面哪一步抛了都不会在屏上留一层收不掉、挡着鼠标的黑。底板露面时再提到它上面
        var alpha = StatusScreenView.ScrimAlpha(StatusScreenPanel.HighContrast());
        var scrim = StatusScreenPanel.CreateScrim(bounds, fades ? (byte)0 : alpha);
        return new Screen
        {
            Scrim = scrim, ScrimFade = new WindowFade(scrim, alpha / 255.0, layered: true, shown: !fades),
            Plate = plate, PlateFade = plateFade, Root = root, Board = board, Bounds = bounds, Scale = scale, Key = key,
        };
    }

    /// <summary>底板里放这一次的一列（表情、标题、说明、小字、橙字、按钮），摆到屏幕正中。</summary>
    private static void Fill(Screen screen, Content content)
    {
        var (bounds, scale) = (screen.Bounds, screen.Scale);
        var screenWidth = bounds.Width / scale;
        // 底板上的标题比状态屏的小一档（mac ReminderScreenView：titleSize × 0.8）。
        var title = StatusScreenRules.TitleSize(bounds.Height / scale) * 0.8;
        var preset = new StatusPreset { Title = content.Title, Detail = content.Detail, Symbol = content.Symbol, Style = StatusPresets.Dim };
        var column = StatusScreenView.BuildColumn(preset, title, screenWidth * 0.8 - title * 1.4, animated: !Motion.Reduced, footer: null);
        column.Root.Children.Add(Footer(screen, content, title));

        // 进入状态屏没进去：橙字在小字下面、按钮上面（mac note；Windows 进状态屏不要授权，没有 mac 的「去授权」）
        if (content.Note is { } note)
        {
            var size = Math.Max(13, title * 0.2);
            column.Root.Children.Add(new TextBlock
            {
                Text = note,
                Foreground = new SolidColorBrush(Theme.Argb(255, 255, 159, 10)),
                FontSize = size,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, title * 0.25, 0, 0),
            });
        }

        var buttons = Buttons(content, title);
        column.Root.Children.Add(buttons);
        screen.Buttons = buttons;
        // 那 1 秒里按钮藏着、点不了（mac C7）；换屏补的那几块要是已经过了就直接露着
        buttons.IsHitTestVisible = _settled;
        ElementCompositionPreview.GetElementVisual(buttons).Opacity = _settled ? 1f : 0f;

        screen.Board.Padding = StatusScreenView.PlatePadding(title);
        screen.Board.Child = column.Root;
        AutomationProperties.SetName(screen.Root, T("提醒：{0}", content.Title));

        void Present()
        {
            var root = screen.Root;
            root.Measure(new Windows.Foundation.Size(bounds.Width / scale * 0.8, double.PositiveInfinity));
            // 多留两像素：排的时候四周的内边距要取整，和量的差一点就多折一行、沿边裁一刀（同 StatusScreenPanel.PlacePlate）
            var width = (int)Math.Ceiling(root.DesiredSize.Width * scale) + 2;
            var height = (int)Math.Ceiling(root.DesiredSize.Height * scale) + 2;
            screen.Plate.AppWindow.MoveAndResize(HudFrame.WithFrame(screen.Plate, new RectInt32(
                bounds.Left + (bounds.Width - width) / 2, bounds.Top + (bounds.Height - height) / 2, width, height)));
            if (screen.Key)
            {
                root.Focus(FocusState.Programmatic);
            }
        }

        if (screen.Root.IsLoaded)
        {
            // 原地换：新的一列排好之后再量、再摆（同一帧里 Measure 拿得到新内容）。
            Present();
        }
        else
        {
            void OnLoaded(object sender, RoutedEventArgs args)
            {
                screen.Root.Loaded -= OnLoaded;
                Present();
            }

            screen.Root.Loaded += OnLoaded;
        }
    }

    /// <summary>
    /// 小字那一行（mac footer）：几点几分（每分钟换一次、直接换）·「18 秒后自己收起」（秒数往下滚；点了才收的没有这半句），medium，间距 6。
    /// </summary>
    private static StackPanel Footer(Screen screen, Content content, double title)
    {
        var size = Math.Max(13, title * 0.22);
        var ink = new SolidColorBrush(StatusScreenPanel.HighContrast() ? StatusScreenView.HudText : StatusScreenView.HudSecondary);
        TextBlock Plain(string text) => new()
        {
            Text = text,
            FontSize = size,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, title * 0.4, 0, 0),
        };
        var clock = Plain(ClockText());
        row.Children.Add(clock);
        screen.Clock = clock;
        screen.Countdown = null;
        if (content.Seconds > 0)
        {
            row.Children.Add(Plain("·"));
            var countdown = new TickerText(size, ink, animated: !Motion.Reduced, direction: -1, Microsoft.UI.Text.FontWeights.Medium)
            {
                VerticalAlignment = VerticalAlignment.Center,
                Text = CountdownText(),
            };
            row.Children.Add(countdown);
            screen.Countdown = countdown;
        }

        return row;
    }

    private static StackPanel Buttons(Content content, double title)
    {
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, title * 0.55, 0, 0),
        };
        if (content.Snoozes.Count > 0)
        {
            buttons.Children.Add(new TextBlock
            {
                Text = T("稍后"),
                FontSize = 14,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                Foreground = new SolidColorBrush(StatusScreenView.HudSecondary),
                VerticalAlignment = VerticalAlignment.Center,
            });
            foreach (var minutes in content.Snoozes)
            {
                var later = CapsuleButton(minutes % 60 == 0 ? T("{0} 小时", minutes / 60) : T("{0} 分钟", minutes));
                AutomationProperties.SetName(later, T("稍后 {0} 分钟", minutes));
                later.Click += (_, _) =>
                {
                    if (_settled)
                    {
                        Snooze(minutes);
                    }
                };
                buttons.Children.Add(later);
            }

            // 「稍后」那一组和「知道了」之间多空 12（mac Spacer 12）
            buttons.Children.Add(new Border { Width = 12 });
        }

        var done = new Button
        {
            Content = T("知道了"),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Height = 30,
            MinHeight = 0,
            Padding = new Thickness(26, 0, 26, 0),
            CornerRadius = new CornerRadius(15),
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (Theme.Style("AccentButtonStyle") is { } accent)
        {
            done.Style = accent;
        }

        // mac BrandButtonStyle：0.10 秒缩到 0.97（那几颗胶囊是当场缩）
        Motion.PressScale(done);
        AutomationProperties.SetName(done, T("知道了"));
        AutomationProperties.SetHelpText(done, T("回车或 Esc 也是知道了"));
        done.Click += (_, _) =>
        {
            if (_settled)
            {
                Done();
            }
        };
        buttons.Children.Add(done);
        return buttons;
    }

    /// <summary>读屏念一遍：「标题，说明。回车表示知道了」（几块屏只念一次，拿前台的那块说）。</summary>
    private static void Announce(Content content)
    {
        if ((Screens.FirstOrDefault(screen => screen.Key) ?? Screens.FirstOrDefault())?.Root is not { } root)
        {
            return;
        }

        void Speak()
        {
            var peer = FrameworkElementAutomationPeer.FromElement(root) ?? FrameworkElementAutomationPeer.CreatePeerForElement(root);
            var spoken = string.Join(Core.L10n.Id("list.separator", "，"), new[] { content.Title, content.Detail }.Where(part => !string.IsNullOrEmpty(part)));
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent,
                T("{0}。回车表示知道了", spoken), "kitty-reminder");
        }

        if (root.IsLoaded)
        {
            Speak();
            return;
        }

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            root.Loaded -= OnLoaded;
            Speak();
        }

        root.Loaded += OnLoaded;
    }

    /// <summary>
    /// 底板上的次要按钮（「5 分钟」这几颗，mac HUDCapsuleButtonStyle）：white 0.16 的胶囊、白字、高 30、左右 14，按下 0.24、缩到 0.96；
    /// 不跟系统按钮的悬停 / 主题底色（mac 没有悬停态）。
    /// </summary>
    private static Button CapsuleButton(string text)
    {
        var fill = new SolidColorBrush(Theme.Argb(41, 255, 255, 255));
        var pressed = new SolidColorBrush(Theme.Argb(61, 255, 255, 255));
        var white = new SolidColorBrush(StatusScreenView.HudText);
        var none = new SolidColorBrush(Colors.Transparent);
        var button = new Button
        {
            Content = text,
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Height = 30,
            MinHeight = 0,
            Padding = new Thickness(14, 0, 14, 0),
            CornerRadius = new CornerRadius(15),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = fill,
            Foreground = white,
            BorderBrush = none,
        };
        button.Resources["ButtonBackground"] = fill;
        button.Resources["ButtonBackgroundPointerOver"] = fill;
        button.Resources["ButtonBackgroundPressed"] = pressed;
        button.Resources["ButtonForeground"] = white;
        button.Resources["ButtonForegroundPointerOver"] = white;
        button.Resources["ButtonForegroundPressed"] = white;
        button.Resources["ButtonBorderBrush"] = none;
        button.Resources["ButtonBorderBrushPointerOver"] = none;
        button.Resources["ButtonBorderBrushPressed"] = none;
        PressScale(button, 0.96f);
        return button;
    }

    /// <summary>按下时当场缩一点、松开 / 移开回原样（mac HUDCapsuleButtonStyle 没有动画；按钮自己吃掉按下，所以连已处理的也听）。</summary>
    private static void PressScale(Button button, float scale)
    {
        button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Motion.Zoom(button, scale, MotionCurve.Instant)), true);
        void Release(object sender, PointerRoutedEventArgs args) => Motion.Zoom(button, 1f, MotionCurve.Instant);
        button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(Release), true);
    }
}
