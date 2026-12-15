// 快速记一条的面板（PLAN-v13 第 5 批，照 mac Notes/NoteCapture.swift + NoteCaptureView.swift；规则在 Core 的 NoteCaptureRules）：
// 和剪贴板面板、启动器同位置同宽（屏幕上方，720 DIP）、同一套外壳（亚克力、系统圆角阴影、置顶、不进 Alt+Tab），三块只开一个。
// 顶上一行「记到」+ 记成新便签时的标题框（占位「标题（可不填）」）/ 记到已有的某条时它的标题 + 右边一排目的地（新便签 + 最近的 8 条，
// 各是它的纸色圆点，选中的外面一圈强调色）；中间多行输入框（Enter 记下、Shift+Enter 换行，组字时不误提交；Tab 去标题框），3 行起、最多 8 行；
// 底栏左边是键位提示，存不了时换成原因；右边「记下 ↵」。
// 记下：收起面板，一张纸条从正文处飞进屏幕边那叠的药丸（mac 0.11.0 手感 F3，NoteFly；读屏开着照样飞、落进去时念一句；那叠没放、
// 药丸没露着、关了动画效果时照旧是提示「已记下」+「打开」）。顶上一行鼠标停在别的目的地上时先写它的名字（灰的，还没选）。
// 收起：Esc 清空草稿（提示里能「恢复」）、Ctrl+W / 再按一次快捷键 / 点别处留着草稿。草稿停手 1 秒、收起、退出前存进 notes-draft.json。
// 贴图（PLAN-v26 N2，同 mac X5）：Ctrl+V 剪贴板里只有图（没有字）时存进便签的图片目录，正文下面一排 56 的方缩略图（悬停出 ×）；记下时每张一行
// 接在正文后面；图跟着草稿走，Esc 之后「恢复」也带回来；图没存完不让记下；草稿清掉之后晚到的图不掉进下一份草稿。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed class NoteCaptureWindow : Window
{
    private const double WidthDip = 720;
    private const double LineDip = 22;

    private readonly Grid _root;
    private readonly TextBox _title;
    private readonly TextBlock _targetTitle;
    private readonly StackPanel _dots;
    private readonly TextBox _body;

    /// <summary>贴进来的图（令牌，N2）、它们那一排缩略图、正在存的几张、草稿换了几次（清掉之后晚到的图不要）。</summary>
    private readonly List<string> _images = new();
    private readonly StackPanel _strip;
    private int _storing;
    private int _generation;
    private readonly PanelFooter _footer;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _draftTimer;
    private string? _destination;
    private bool _visible;
    private bool _hiding;
    private bool _composing;
    private HWND _hwnd;
    private HWND _previousForeground;
    private double _scale = 1;

    private static NoteCaptureWindow? _instance;

    public static bool IsOpen => _instance?._visible == true;

    /// <summary>自检（NotesUiProbe）：开着的那扇。</summary>
    internal static Window? ProbeInstance => _instance;

    private static string DraftPath => System.IO.Path.Combine(Paths.DataDirectory, NoteCaptureRules.DraftName);

    private NoteCaptureWindow()
    {
        Title = T("{0} 快速记一条", Paths.ProductName);
        ExtendsContentIntoTitleBar = true;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            Hide(clear: false);
        };
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        NoteDeckUi.NoOutline(WinRT.Interop.WindowNative.GetWindowHandle(this));
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated && _visible && !_hiding)
            {
                // 点别处：收起，草稿留着（不还前台：用户点的那个窗口已经是前台了）
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (_visible && PInvoke.GetForegroundWindow() != _hwnd)
                    {
                        Hide(clear: false, restoreForeground: false);
                    }
                });
            }
        };

        _root = new Grid { RequestedTheme = Theme.ElementTheme, Padding = new Thickness(18, 0, 18, 0) };
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 顶上一行「记到哪」（mac：排法用搜索线——线头是 17 的符号 tertiary、不是色块，左右 18，后面的东西从 50 起，13 号字），
        // 下面一条通栏的发丝线
        var header = new Grid
        {
            ColumnSpacing = 6,
            Margin = new Thickness(-18, 0, -18, 0),
            Padding = new Thickness(18, 0, 18, 0),
            BorderThickness = new Thickness(0, 0, 0, 1),
            BorderBrush = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
        };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new FontIcon
        {
            Glyph = Glyphs.Edit,
            FontSize = 17,
            Width = 22,
            Margin = new Thickness(0, 0, 4, 0),
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        header.Children.Add(icon);
        var label = new TextBlock { Text = T("记到"), FontSize = 13, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(label, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        Grid.SetColumn(label, 1);
        header.Children.Add(label);
        _title = new TextBox { PlaceholderText = T("标题（可不填）"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_title, T("新便签的标题"));
        SearchLine.MakePlain(_title);
        SearchLine.HideClearButton(_title);
        // 输入框自己不留内边距：标题框的字和「记到已有的」那行标题同一条左边线
        _title.Padding = new Thickness(0);
        _title.BorderThickness = new Thickness(0);
        _title.MinHeight = 0;
        _title.TextChanged += (_, _) => DraftChanged();
        _title.KeyDown += OnTitleKeyDown;
        Grid.SetColumn(_title, 2);
        header.Children.Add(_title);
        _targetTitle = new TextBlock
        {
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Visibility = Visibility.Collapsed,
        };
        Grid.SetColumn(_targetTitle, 2);
        header.Children.Add(_targetTitle);
        // 目的地一排：每个 18 的圆点外面留 4 给选中圈、间隔 8；整排往右让 4，最后一个圆点自己的右边对着底栏「记下」的右边线（mac）
        _dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, -4, 0) };
        Grid.SetColumn(_dots, 3);
        header.Children.Add(_dots);
        _root.Children.Add(header);

        _body = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            PlaceholderText = T("记点什么…"),
            FontSize = 15,
            IsSpellCheckEnabled = false,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_body, T("便签内容"));
        SearchLine.MakePlain(_body);
        // 文字左缘 18（同上下两行的边线）、上下框外各 4 + 框内 6（mac textPadding / textInset）
        _body.Padding = new Thickness(0, 6, 0, 6);
        _body.Margin = new Thickness(0, 4, 0, 4);
        _body.BorderThickness = new Thickness(0);
        ScrollViewer.SetVerticalScrollBarVisibility(_body, ScrollBarVisibility.Auto);
        _body.TextChanged += (_, _) =>
        {
            DraftChanged();
            Resize();
        };
        _body.TextCompositionStarted += (_, _) => _composing = true;
        _body.TextCompositionEnded += (_, _) => _composing = false;
        _body.PreviewKeyDown += OnBodyKeyDown;
        _body.Paste += OnBodyPaste;
        var middle = new Grid { RowSpacing = 6 };
        middle.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        middle.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        middle.Children.Add(_body);
        _strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Visibility = Visibility.Collapsed };
        Grid.SetRow(_strip, 1);
        middle.Children.Add(_strip);
        Grid.SetRow(middle, 1);
        _root.Children.Add(middle);

        // 底栏撑满整扇窗（往外撑 18），顶上的发丝线通栏、和顶上那一行下面那条一样长；底栏自己左右 16，左右两组再各让 2，字落在 18（mac 底栏左右 18）
        _footer = new PanelFooter { Margin = new Thickness(-18, 0, -18, 0) };
        _footer.Left.Margin = new Thickness(2, 0, 0, 0);
        _footer.Right.Margin = new Thickness(0, 0, 2, 0);
        Grid.SetRow(_footer, 2);
        _root.Children.Add(_footer);
        _root.KeyDown += OnRootKeyDown;
        Content = _root;
        // 亚克力放在 Content 之后：AcrylicBackdrop 连上时按内容的 ActualTheme 定深浅、挂主题变化；先设它的话那时还没有内容，深色下也是浅的（Windows 核验 PLAN-v13）
        SystemBackdrop = new AcrylicBackdrop();

        _draftTimer = DispatcherQueue.CreateTimer();
        _draftTimer.Interval = TimeSpan.FromMilliseconds(NoteCaptureRules.DraftDelayMs);
        _draftTimer.IsRepeating = false;
        _draftTimer.Tick += (_, _) => SaveDraft();

        if (ReadDraft() is { } saved)
        {
            Put(saved);
        }
    }

    // ---- 打开、收起 ----

    /// <summary>全局快捷键：开着就收起（留着草稿），没开就打开。</summary>
    public static void Toggle()
    {
        if (IsOpen)
        {
            _instance!.Hide(clear: false);
            return;
        }

        if (NoteStore.Instance is null)
        {
            NoticeHost.Show(T("便签这次用不了"), NotesRecovery.Unavailable ?? T("便签的数据打不开"), NoticeTone.Warning);
            return;
        }

        OverlayHost.Hide(restoreForeground: false);
        _instance ??= new NoteCaptureWindow();
        _instance.Show();
    }

    public static void HideIfOpen() => _instance?.Hide(clear: false);

    /// <summary>屏上逐帧自检（--overlay-screen-test）：开着的面板填上这两行、照 Enter 那样记下（收起、纸条飞进药丸）。</summary>
    internal static void SaveForProbe(string title, string body)
    {
        if (_instance is { } panel)
        {
            panel._title.Text = title;
            panel._body.Text = body;
            panel.Save();
        }
    }

    /// <summary>退出前：草稿落盘。</summary>
    public static void Flush() => _instance?.SaveDraft();

    private void Show()
    {
        IdleReclaimer.Cancel();
        var before = Foreground.Get();
        _previousForeground = before != default && !Foreground.IsOurs(before) ? before : default;
        _root.RequestedTheme = Theme.ElementTheme;
        if (Target is null)
        {
            _destination = null;
        }

        RefreshHeader();
        _footer.HideNotice();
        RefreshFooter();
        _visible = true;
        Resize();
        Activate();
        Foreground.Restore(_hwnd);
        DispatcherQueue.TryEnqueue(() =>
        {
            _body.Focus(FocusState.Programmatic);
            _body.SelectionStart = _body.Text.Length;
        });
        if (SettingsService.Current.PanelSqueezeEntrance)
        {
            Motion.SqueezeIn(_root);
        }
        else
        {
            Motion.Entrance(_root);
        }

        Log.Info("notes.capture-show");
    }

    private void Hide(bool clear, bool restoreForeground = true)
    {
        if (!_visible)
        {
            return;
        }

        _hiding = true;
        try
        {
            _visible = false;
            if (clear)
            {
                Reset();
            }

            SaveDraft();
            AppWindow.Hide();
            IdleReclaimer.Schedule();
            if (restoreForeground && _previousForeground != default)
            {
                Foreground.Restore(_previousForeground);
            }
        }
        finally
        {
            _hiding = false;
        }
    }

    private void Resize()
    {
        if (!_visible)
        {
            return;
        }

        var display = Displays.AtCursor();
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        var lines = Math.Clamp(_body.Text.Count(ch => ch == '\r' || ch == '\n') + 1, 3, 8);
        var height = 44 + lines * LineDip + 24 + 36 + (_images.Count > 0 ? StripDip + 6 : 0);
        var rect = MonitorLayout.Overlay(display.Work, _scale, WidthDip, height, MonitorLayout.ClipboardTopFraction);
        AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    // ---- 目的地 ----

    private List<Note> Destinations => NoteStore.Instance is { } store
        ? NoteCaptureRules.Destinations(store.Book.Active)
        : new List<Note>();

    private Note? Target => _destination is { } id ? Destinations.FirstOrDefault(note => note.Id == id) : null;

    private void Select(int index)
    {
        var list = Destinations;
        if (index != 0 && index > list.Count)
        {
            SystemSound.Beep();
            return;
        }

        _destination = index == 0 ? null : list[index - 1].Id;
        DraftChanged();
        RefreshHeader();
        RefreshFooter();
        _body.Focus(FocusState.Programmatic);
        Announce(index == 0 ? T("记成新便签") : T("记到「{0}」", list[index - 1].DisplayTitle));
    }

    private void RefreshHeader()
    {
        var target = Target;
        _hovered = null;
        ShowPeek();
        _dots.Children.Clear();
        var selected = target is null ? 0 : Destinations.FindIndex(note => note.Id == target.Id) + 1;
        _dots.Children.Add(Dot(null, 0, selected == 0));
        var list = Destinations;
        for (var index = 0; index < list.Count; index++)
        {
            _dots.Children.Add(Dot(list[index], index + 1, selected == index + 1));
        }
    }

    /// <summary>
    /// 一个目的地（mac NoteCaptureView.destination）：新便签是 18 的圆（控件底 + 发丝线）里一个加号，已有的是它 18 的纸色圆点
    /// （纸色的底 + 2 的色条色圈）；外面留 4，选中的外面隔 2 一圈 2 的强调色（生效的范围）。停着不垫底。
    /// </summary>
    private FrameworkElement Dot(Note? note, int index, bool selected)
    {
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        FrameworkElement face;
        if (note is null)
        {
            face = new Grid
            {
                Width = 18,
                Height = 18,
                Children =
                {
                    new Ellipse
                    {
                        Fill = Theme.Brush("Kitty.Fill.Control", Windows.UI.Color.FromArgb(15, 0, 0, 0)),
                        Stroke = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
                        StrokeThickness = 1,
                    },
                    new FontIcon
                    {
                        Glyph = Glyphs.Add,
                        FontSize = 10,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = Theme.SecondaryText(),
                    },
                },
            };
        }
        else
        {
            var tone = NotePaper.Of(note).Tone(dark);
            face = new Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = new SolidColorBrush(Theme.ToColor((uint)tone.Paper)),
                Stroke = new SolidColorBrush(Theme.ToColor((uint)tone.Strip)),
                StrokeThickness = 2,
            };
        }

        var ring = selected ? new SolidColorBrush(Theme.AccentColor) : new SolidColorBrush(Colors.Transparent);
        var clear = new SolidColorBrush(Colors.Transparent);
        var button = new Button
        {
            Content = face,
            Width = 26,
            Height = 26,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(2),
            BorderBrush = ring,
            Background = clear,
            IsTabStop = false,
        };
        // 停着、按着时系统按钮会垫灰底、换边框色：都不要（圈只表示选中）
        button.Resources["ButtonBackgroundPointerOver"] = clear;
        button.Resources["ButtonBackgroundPressed"] = clear;
        button.Resources["ButtonBorderBrushPointerOver"] = ring;
        button.Resources["ButtonBorderBrushPressed"] = ring;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, note is null ? T("新便签") : T("记到「{0}」", note.DisplayTitle));
        ToolTipService.SetToolTip(button, note is null ? T("新便签（Ctrl+1）") : T("{0}（Ctrl+{1}）", note.DisplayTitle, index + 1));
        button.Click += (_, _) => Select(index);
        // 鼠标停在别的目的地上：先在标题那里写它的名字（secondary：还没选，mac header 的 peeks）
        button.PointerEntered += (_, _) =>
        {
            _hovered = index;
            ShowPeek();
        };
        button.PointerExited += (_, _) =>
        {
            if (_hovered == index)
            {
                _hovered = null;
                ShowPeek();
            }
        };
        return button;
    }

    /// <summary>
    /// 顶上一行偷看停着的那个目的地（mac NoteCaptureView.header）：停在没选的那个上时，标题框留在原处、只是先看不见（拆掉它正拿着的焦点就掉了），
    /// 换成它的名字（新便签 /那条便签的标题，secondary）；移开回到选中的那个。
    /// </summary>
    private void ShowPeek()
    {
        var list = Destinations;
        var target = Target;
        var selected = target is null ? 0 : list.FindIndex(note => note.Id == target.Id) + 1;
        var shown = _hovered is { } hovered && hovered <= list.Count ? hovered : selected;
        var peeks = shown != selected;
        _title.Visibility = target is null ? Visibility.Visible : Visibility.Collapsed;
        _title.Opacity = peeks ? 0 : 1;
        _targetTitle.Visibility = peeks || target is not null ? Visibility.Visible : Visibility.Collapsed;
        _targetTitle.Text = shown == 0 ? T("新便签") : list[shown - 1].DisplayTitle;
        _targetTitle.Foreground = peeks ? Theme.SecondaryText() : Theme.PrimaryText();
    }

    /// <summary>鼠标停着的那个目的地（0 = 新便签）；没停在上面是 null。</summary>
    private int? _hovered;

    // ---- 按键 ----

    private static bool Down(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = Down(VirtualKey.Control);
        if (e.Key == VirtualKey.Escape)
        {
            Cancel();
            e.Handled = true;
        }
        else if (control && e.Key == VirtualKey.W)
        {
            Hide(clear: false);
            e.Handled = true;
        }
        else if (control && e.Key is >= VirtualKey.Number1 and <= VirtualKey.Number9)
        {
            Select(e.Key - VirtualKey.Number1);
            e.Handled = true;
        }
    }

    private void OnBodyKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_composing)
        {
            return;
        }

        if (e.Key == VirtualKey.Enter && !Down(VirtualKey.Shift) && !Down(VirtualKey.Control))
        {
            Save();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Tab && !Down(VirtualKey.Shift) && Target is null)
        {
            _title.Focus(FocusState.Keyboard);
            e.Handled = true;
        }
    }

    private void OnTitleKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Enter or VirtualKey.Tab)
        {
            // Enter 不保存，回正文
            _body.Focus(FocusState.Keyboard);
            e.Handled = true;
        }
    }

    // ---- 存 ----

    private void Save()
    {
        if (NoteStore.Instance is not { } store)
        {
            return;
        }

        if (_storing > 0)
        {
            _footer.ShowNotice(T("图片还没存好，稍等一下"), success: false);
            return;
        }

        var target = Target;
        var typed = NoteCaptureRules.WithImages(_body.Text.Replace("\r\n", "\n").Replace('\r', '\n'), _images);
        var (outcome, body, notice) = NoteCaptureRules.Check(typed, _title.Text, target);
        if (outcome == NoteCaptureRules.Outcome.Empty)
        {
            SystemSound.Beep();
            return;
        }

        if (outcome == NoteCaptureRules.Outcome.TooLong)
        {
            _footer.ShowNotice(notice ?? string.Empty, success: false);
            Announce(notice ?? string.Empty);
            return;
        }

        string id;
        if (target is not null)
        {
            store.SetBody(target.Id, body);
            store.Flush();
            id = target.Id;
        }
        else
        {
            id = store.Create(body, NoteText.TrimSpacesAndNewlines(_title.Text)).Id;
        }

        Reset();
        // 收起之前记下面板在哪（收起只是藏起来，位置还在；纸条从这里的正文处起飞）
        var panel = new RectInt32(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        Hide(clear: false);
        if (store.SaveProblem is { } problem)
        {
            NoticeHost.Show(T("记下了，但还没存上"), problem, NoticeTone.Warning);
        }
        else if (!FlyAway(id, panel, _scale))
        {
            NoticeHost.Show(T("已记下"), store.Book.Find(id)?.DisplayTitle ?? string.Empty, NoticeTone.Normal,
                new NoticeAction(T("打开"), () => NotesHost.Open(id), Opens: true));
        }
    }

    /// <summary>
    /// 存好后一张纸条从正文处飞进屏幕边那叠的药丸（mac 0.11.0 手感 F3，NoteFly）：看得见记到哪了，飞了就不再出「已记下」的提示（返回 true），
    /// 落进去时药丸给读屏念一句「已记下，在屏幕边缘的便签里」（mac Island.announce；读屏开着照样飞，PLAN-v45 复查定的）。
    /// 系统关了动画效果、面板所在的屏上没放那叠、药丸没露着（不显示药丸、一直展开、扇着、被全屏程序盖住）、这条归档了时不飞，
    /// 照旧出提示。panel：面板收起前的框（物理像素）。
    /// </summary>
    private static bool FlyAway(string id, RectInt32 panel, double scale)
    {
        if (Motion.Reduced || NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note
            || NoteDeck.Landing(id, panel.X + panel.Width / 2, panel.Y + panel.Height / 2) is not { } target)
        {
            return false;
        }

        // 正文那一块：去掉顶上「记到」那一行（44）和底栏（36）
        var top = 44 * scale;
        var body = new RectD(panel.X, panel.Y + top, panel.Width, Math.Max(panel.Height - top - 36 * scale, 40 * scale));
        var end = new RectD(target.Rect.X, target.Rect.Y, target.Rect.Width, target.Rect.Height);
        var summary = store.Book.SummaryOf(note);
        NoteFly.Fly(summary.Title, summary.Preview, note.Color, body, end, scale, target.Land);
        return true;
    }

    /// <summary>Esc：清空并收起；清掉的不是空的，提示里能「恢复」。</summary>
    private void Cancel()
    {
        var cleared = CurrentDraft;
        Reset();
        Hide(clear: false);
        if (!cleared.IsEmpty)
        {
            NoticeHost.Show(T("已清空草稿"), T("几秒内点「恢复」能放回来"), NoticeTone.Normal,
                new NoticeAction(T("恢复"), () => Restore(cleared)));
        }
    }

    private void Restore(NoteCaptureRules.Draft cleared)
    {
        Put(NoteCaptureRules.Restored(CurrentDraft, cleared));
        Show();
    }

    // ---- 草稿 ----

    private NoteCaptureRules.Draft CurrentDraft
        => new(_title.Text, _body.Text.Replace("\r\n", "\n").Replace('\r', '\n'), _destination, _images.Count == 0 ? null : _images.ToList());

    private void Put(NoteCaptureRules.Draft draft)
    {
        _title.Text = draft.Title;
        _body.Text = draft.Body;
        _destination = draft.Destination;
        _images.Clear();
        _images.AddRange(draft.Images ?? Array.Empty<string>());
        RenderStrip();
    }

    private void Reset()
    {
        _title.Text = string.Empty;
        _body.Text = string.Empty;
        _destination = null;
        _images.Clear();
        _generation++;
        RenderStrip();
        _footer.HideNotice();
    }

    // ---- 贴图（N2）----

    private const double StripDip = 56;

    /// <summary>草稿里的图（30 天清理时算有人引用）：开着的那份，没开过就读存着的草稿。</summary>
    public static IEnumerable<Guid> DraftImages()
    {
        var tokens = _instance is { } window ? window._images.ToList() : (IReadOnlyList<string>?)ReadDraft()?.Images ?? Array.Empty<string>();
        return tokens.Select(token => NoteImages.Match(token, 0)?.Image.Id).OfType<Guid>().ToList();
    }

    /// <summary>Ctrl+V：剪贴板里只有图（没有字）时存成便签的图、排在正文下面；有字照常粘字。</summary>
    private void OnBodyPaste(object sender, TextControlPasteEventArgs e)
    {
        var content = Clipboard.GetContent();
        if (content.Contains(StandardDataFormats.Text) ||
            !(content.Contains(StandardDataFormats.StorageItems) || content.Contains(StandardDataFormats.Bitmap)))
        {
            return;
        }

        e.Handled = true;
        _ = AddImagesAsync(content);
    }

    private async Task AddImagesAsync(DataPackageView content)
    {
        if (NoteStore.Instance?.Images is not { } store)
        {
            return;
        }

        var generation = _generation;
        var results = new List<NoteImageStore.StoreResult>();
        _storing++;
        try
        {
            if (content.Contains(StandardDataFormats.StorageItems))
            {
                foreach (var item in await content.GetStorageItemsAsync())
                {
                    if (item is StorageFile file && NoteEditor.IsImageFile(file.Path))
                    {
                        results.Add(await NoteImageStore.StoreFileAsync(file.Path, store.Directory));
                    }
                }
            }
            else
            {
                var reference = await content.GetBitmapAsync();
                using var stream = await reference.OpenReadAsync();
                var bytes = new byte[stream.Size];
                await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
                results.Add(await NoteImageStore.StoreBytesAsync(bytes, store.Directory));
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.capture-image-failed {ex.GetType().Name}");
        }
        finally
        {
            _storing--;
        }

        // 存的时候草稿被清掉 / 记下了：晚到的图不掉进下一份草稿（文件没人引用，30 天后清理）
        if (generation != _generation)
        {
            return;
        }

        if (results.FirstOrDefault(result => result.Rejection is not null) is { Rejection: { } rejection })
        {
            _footer.ShowNotice(NoteImageRules.NoticeTitle(rejection), success: false);
        }

        foreach (var stored in results.Select(result => result.Stored).OfType<NoteImageStore.Stored>())
        {
            store.Remember(stored);
            _images.Add(NoteImages.Token(stored.Image));
        }

        RenderStrip();
        DraftChanged();
        Resize();
    }

    /// <summary>正文下面那一排缩略图（56 的方块，悬停出 ×）。</summary>
    private void RenderStrip()
    {
        _strip.Children.Clear();
        _strip.Visibility = _images.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (NoteStore.Instance?.Images is not { } store)
        {
            return;
        }

        foreach (var token in _images.ToList())
        {
            if (NoteImages.Match(token, 0) is not { } match)
            {
                continue;
            }

            // 56 的方缩略图（铺满、裁掉多的，control 圆角、发丝线），悬停才出 ×（mac CaptureThumbnail：14 的白叉黑底圆，四周 3）
            var picture = new Border
            {
                Width = StripDip,
                Height = StripDip,
                CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                BorderBrush = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
                BorderThickness = new Thickness(1),
                Background = new ImageBrush
                {
                    ImageSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage
                    {
                        UriSource = new Uri(store.PathFor(match.Image.Id, match.Image.Ext)),
                        DecodePixelHeight = (int)(StripDip * 2),
                    },
                    Stretch = Stretch.UniformToFill,
                },
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(picture, T("图片"));
            var remove = new Button
            {
                Content = new Grid
                {
                    Width = 14,
                    Height = 14,
                    Children =
                    {
                        new Ellipse { Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(153, 0, 0, 0)) },
                        new FontIcon { Glyph = Glyphs.Close, FontSize = 7, Foreground = new SolidColorBrush(Colors.White) },
                    },
                },
                Width = 20,
                Height = 20,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Opacity = 0,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, T("去掉这张图"));
            ToolTipService.SetToolTip(remove, T("去掉这张图"));
            remove.Click += (_, _) =>
            {
                _images.Remove(token);
                RenderStrip();
                DraftChanged();
                Resize();
            };
            // 键盘走到 × 上时也露出来（不然 Tab 过去看不见在哪）
            remove.GotFocus += (_, _) => remove.Opacity = 1;
            remove.LostFocus += (_, _) => remove.Opacity = 0;
            var cell = new Grid { Children = { picture, remove } };
            cell.PointerEntered += (_, _) => remove.Opacity = 1;
            cell.PointerExited += (_, _) => remove.Opacity = remove.FocusState == FocusState.Unfocused ? 0 : 1;
            _strip.Children.Add(cell);
        }
    }

    private void DraftChanged()
    {
        _footer.HideNotice();
        _draftTimer.Stop();
        _draftTimer.Start();
    }

    private void SaveDraft()
    {
        _draftTimer.Stop();
        var draft = CurrentDraft;
        try
        {
            if (draft.IsEmpty)
            {
                if (File.Exists(DraftPath))
                {
                    File.Delete(DraftPath);
                }

                return;
            }

            Directory.CreateDirectory(Paths.DataDirectory);
            File.WriteAllText(DraftPath + ".tmp", draft.Json());
            File.Move(DraftPath + ".tmp", DraftPath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.capture-draft-failed {ex.GetType().Name}");
        }
    }

    private static NoteCaptureRules.Draft? ReadDraft()
    {
        try
        {
            return File.Exists(DraftPath) ? NoteCaptureRules.Draft.Read(File.ReadAllText(DraftPath)) : null;
        }
        catch
        {
            return null;
        }
    }

    // ---- 底栏 ----

    private void RefreshFooter()
    {
        _footer.ClearActions();
        // 键位提示之间 12、字和键帽之间 6（mac 底栏）
        var hints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        void Hint(string text, string key)
        {
            var item = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            item.Children.Add(new TextBlock { Text = text, FontSize = 12, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
            item.Children.Add(KeyCap.Create(key));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item, T("{0}：{1}", text, key));
            hints.Children.Add(item);
        }

        Hint(T("换行"), "Shift+Enter");
        if (Target is null)
        {
            Hint(T("标题"), "Tab");
        }

        Hint(T("新便签"), "Ctrl+1");
        var count = Destinations.Count;
        if (count > 0)
        {
            Hint(T("记到已有的"), count == 1 ? "Ctrl+2" : $"Ctrl+2–{count + 1}");
        }

        Hint(T("取消"), "Esc");
        _footer.SetLeading(hints);
        _footer.AddVerb(T("记下"), "Enter", primary: true, Save);
    }

    private void Announce(string text)
    {
        if (Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(_root) is { } peer)
        {
            peer.RaiseNotificationEvent(
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent, text, "notes.capture");
        }
    }
}
