// 快速记一条的面板（PLAN-v13 第 5 批，照 mac Notes/NoteCapture.swift + NoteCaptureView.swift；规则在 Core 的 NoteCaptureRules）：
// 和剪贴板面板、启动器同位置同宽（屏幕上方，720 DIP）、同一套外壳（亚克力、系统圆角阴影、置顶、不进 Alt+Tab），三块只开一个。
// 顶上一行「记到」+ 记成新便签时的标题框（占位「标题（可不填）」）/ 记到已有的某条时它的标题 + 右边一排目的地（新便签 + 最近的 8 条，
// 各是它的纸色圆点，选中的外面一圈强调色）；中间多行输入框（Enter 记下、Shift+Enter 换行，组字时不误提交；Tab 去标题框），3 行起、最多 8 行
// （折行也算）；打字引起的变高直接到位，贴图、拿掉图的变高带动画（mac isTyping，PLAN-v57 R327）；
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
    private const double MarginDip = 18;

    private readonly Grid _root;
    private readonly TextBox _title;
    private readonly TextBlock _targetTitle;
    private readonly StackPanel _dots;

    /// <summary>各目的地外面那圈选中的强调色（0 = 新便签），和那一排列着的是哪几条。</summary>
    private readonly List<Ellipse> _rings = new();
    private List<string> _listed = new();
    private readonly TextBox _body;

    /// <summary>贴进来的图（令牌，N2）、它们那一排缩略图、正在存的几张、草稿换了几次（清掉之后晚到的图不要）。</summary>
    private readonly List<string> _images = new();
    private readonly StackPanel _strip;
    private readonly ScrollViewer _stripRow;
    private readonly RowDefinition _bodyRow = new() { Height = new GridLength(1, GridUnitType.Star) };
    private int _storing;
    private int _generation;
    private readonly PanelFooter _footer;

    /// <summary>底栏右边的「记下」：没东西可记、图还在存时变灰（mac canSave）。</summary>
    private Button? _save;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _draftTimer;
    private readonly FrameSpring _heightSpring;
    private readonly PanelEntrance _entrance;
    private double _height;
    private long _typedAt;
    private string? _destination;
    private bool _visible;
    private bool _hiding;
    private bool _composing;
    private HWND _hwnd;
    private HWND _previousForeground;

    /// <summary>这一次开在哪块屏（呼出时取一次：打字时鼠标可能在别的屏上，每打一个字重取一次面板就跟着跳过去了）。</summary>
    private WorkArea _work;
    private double _scale = 1;

    private static NoteCaptureWindow? _instance;

    public static bool IsOpen => _instance?._visible == true;

    /// <summary>自检（NotesUiProbe）：开着的那扇。</summary>
    internal static Window? ProbeInstance => _instance;

    private static string DraftPath => System.IO.Path.Combine(Paths.DataDirectory, NoteCaptureRules.DraftName);

    private NoteCaptureWindow()
    {
        MemoryProbe.Watch(this);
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
            Hide(clear: false, fades: true);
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
                        Hide(clear: false, restoreForeground: false, fades: true);
                    }
                });
            }
        };

        _root = new Grid { RequestedTheme = Theme.ElementTheme, Padding = new Thickness(18, 0, 18, 0) };
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 顶上一行「记到哪」（mac：排法用搜索线——线头是 17 的符号 tertiary、不是色块，左右 18，后面的东西从 50 起，正文字号），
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
            Glyph = Glyphs.Compose,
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
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_dots, T("记到哪"));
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
            _typedAt = Environment.TickCount64;
            DraftChanged();
            Resize();
        };
        _body.TextCompositionStarted += (_, _) => _composing = true;
        _body.TextCompositionEnded += (_, _) => _composing = false;
        _body.PreviewKeyDown += OnBodyKeyDown;
        _body.Paste += OnPaste;
        // 光标在标题框里贴图也收（mac 的 ⌘V 是整个面板接的）
        _title.Paste += OnPaste;
        var middle = new Grid();
        middle.RowDefinitions.Add(_bodyRow);
        middle.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        middle.Children.Add(_body);
        // 贴的图那一排：56 的缩略图上下各空 6，放不下横着滚，滚动区铺满面板的宽（mac pictures）
        _strip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(MarginDip, 0, MarginDip, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _stripRow = new ScrollViewer
        {
            Content = _strip,
            Height = StripRowDip,
            Margin = new Thickness(-MarginDip, 0, -MarginDip, 0),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled,
            IsTabStop = false,
            Visibility = Visibility.Collapsed,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_stripRow, T("贴的图片"));
        Grid.SetRow(_stripRow, 1);
        middle.Children.Add(_stripRow);
        Grid.SetRow(middle, 1);
        _root.Children.Add(middle);

        // 底栏撑满整扇窗（往外撑 18），顶上的发丝线通栏、和顶上那一行下面那条一样长；底栏自己左右 16，左右两组再各让 2，字落在 18（mac 底栏左右 18）
        _footer = new PanelFooter { Margin = new Thickness(-18, 0, -18, 0) };
        _footer.Left.Margin = new Thickness(2, 0, 0, 0);
        _footer.Right.Margin = new Thickness(0, 0, 2, 0);
        Grid.SetRow(_footer, 2);
        _root.Children.Add(_footer);
        _root.KeyDown += OnRootKeyDown;
        // 背景哪里都拖得动（mac isMovableByWindowBackground）：只收没被控件处理掉的按下，挪动、松手连处理过的也收（同 OverlayWindow、翻译浮窗）
        _root.Background = new SolidColorBrush(Colors.Transparent);
        _root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnBackgroundPressed), handledEventsToo: false);
        _root.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnBackgroundMoved), handledEventsToo: true);
        _root.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => EndDrag()), handledEventsToo: true);
        _root.PointerCaptureLost += (_, e) =>
        {
            // 里面的控件丢了捕获也冒泡到这里，不算
            if (ReferenceEquals(e.OriginalSource, _root))
            {
                EndDrag();
            }
        };
        Content = _root;
        // 亚克力放在 Content 之后：AcrylicBackdrop 连上时按内容的 ActualTheme 定深浅、挂主题变化；先设它的话那时还没有内容，深色下也是浅的（Windows 核验 PLAN-v13）
        SystemBackdrop = new AcrylicBackdrop();

        _draftTimer = DispatcherQueue.CreateTimer();
        _draftTimer.Interval = TimeSpan.FromMilliseconds(NoteCaptureRules.DraftDelayMs);
        _draftTimer.IsRepeating = false;
        _draftTimer.Tick += (_, _) => SaveDraft();
        _heightSpring = new FrameSpring(ApplyHeight);
        _entrance = new PanelEntrance(this);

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
            _instance!.Hide(clear: false, fades: true);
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
        FillForProbe(title, body);
        _instance?.Save();
    }

    /// <summary>自检（NotesUiProbe）：开着的面板填上这两行，看它长到多高。</summary>
    internal static void FillForProbe(string title, string body)
    {
        if (_instance is { } panel)
        {
            panel._title.Text = title;
            panel._body.Text = body;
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

        RefreshHeader(rebuild: true);
        _footer.HideNotice();
        RefreshFooter();
        _visible = true;
        var display = Displays.AtCursor();
        _work = display.Work;
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        _entrance.Stop();
        Resize(snap: true);
        // 隐身着拿前台、画上几帧再显形，整扇（连亚克力、阴影）淡进来；开了「呼出面板时挤压弹开」时整扇挤压弹开（同 OverlayWindow.Enter）
        // （刚淡出的替身还在时直接盖住它，不再淡一遍、不再入场，mac present）
        var appears = !PanelStandIn.JustDismissed(this);
        WindowReveal.WhenDrawn(this, () =>
        {
            Activate();
            Foreground.Restore(_hwnd);
        }, () =>
        {
            if (_visible && appears && SettingsService.Current.PanelSqueezeEntrance)
            {
                _entrance.Squeeze();
            }
        }, fades: appears);
        DispatcherQueue.TryEnqueue(() =>
        {
            _body.Focus(FocusState.Programmatic);
            _body.SelectionStart = _body.Text.Length;
        });
        Log.Info("notes.capture-show");
    }

    /// <summary>收起。fades：用户关掉的（Esc、Ctrl+W、点别处、再按一次快捷键），原地盖一张替身淡掉（PanelStandIn，mac OverlayPanel.dismiss）；
    /// 记下的、别的面板要出来让开的当场没（mac hide：纸条马上从这里飞走）。</summary>
    private void Hide(bool clear, bool restoreForeground = true, bool fades = false)
    {
        if (!_visible)
        {
            return;
        }

        _hiding = true;
        try
        {
            _visible = false;
            _heightSpring.Stop();
            _entrance.Stop();
            // 先照下来再清：淡掉的是关之前的样子
            PanelStandIn.Hide(this, fades);
            if (clear)
            {
                Reset();
            }

            SaveDraft();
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

    // ---- 拖动挪面板 ----

    /// <summary>用户拖到哪（左上角，物理像素）；null = 没拖过，在屏幕上方正中。只记在这次运行里（mac OverlayPanel.userFrame，这块面板没起存盘的名字）。</summary>
    private PointInt32? _moved;

    /// <summary>正按着准备拖 / 在拖：按下那一刻的光标和面板左上角。</summary>
    private (System.Drawing.Point Cursor, PointInt32 Window)? _drag;
    private bool _dragging;

    private void OnBackgroundPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!_visible || !e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed || OverlayWindow.IsControl(e.OriginalSource as DependencyObject))
        {
            return;
        }

        _entrance.Finish();
        PInvoke.GetCursorPos(out var cursor);
        _drag = (cursor, AppWindow.Position);
    }

    private void OnBackgroundMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_drag is not { } start)
        {
            return;
        }

        if (!e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
        {
            EndDrag();
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        var (dx, dy) = (cursor.X - start.Cursor.X, cursor.Y - start.Cursor.Y);
        if (!_dragging)
        {
            // 挪够 4 才算拖：点一下手抖不挪窗口
            if (Math.Abs(dx) < 4 * _scale && Math.Abs(dy) < 4 * _scale)
            {
                return;
            }

            _dragging = true;
            _root.CapturePointer(e.Pointer);
        }

        AppWindow.Move(new PointInt32(start.Window.X + dx, start.Window.Y + dy));
    }

    /// <summary>松手：拖过就记下，之后长高从这里往下长、按挪到的那块屏夹。</summary>
    private void EndDrag()
    {
        var dragged = _dragging;
        _drag = null;
        _dragging = false;
        if (!dragged)
        {
            return;
        }

        _root.ReleasePointerCaptures();
        _moved = AppWindow.Position;
        var display = Displays.AtWindow(_hwnd);
        _work = display.Work;
        _scale = display.Scale <= 0 ? 1 : display.Scale;
        ApplyHeight(_height);
        Log.Info("notes.capture-moved");
    }

    // ---- 高度 ----

    /// <summary>
    /// 内容要的高变了。打字引起的直接到位（mac NoteCapture.isTyping，c0771178）：一段高度动画的每一帧都把整块面板重排一遍，后面打的字要等它；
    /// 贴图、存图、拿掉图的变高 0.18 s、变矮 0.14 s，不回弹（同启动器、剪贴板，OverlayWindow.RequestHeight）。snap：刚呼出，直接就是这么高。
    /// </summary>
    private void Resize(bool snap = false)
    {
        if (!_visible)
        {
            return;
        }

        var text = TextHeight() + 24;
        // 变高走到一半时正文照样占够，贴图那一排从底栏后面露出来（不然输入框先被挤扁，光标那一行跟着滚走）
        _bodyRow.MinHeight = text;
        var height = 44 + text + 36 + (_images.Count + _storing > 0 ? StripRowDip : 0);
        if (snap || Motion.Reduced || LauncherListLayout.IsTyping(_typedAt, Environment.TickCount64))
        {
            _heightSpring.Stop();
            ApplyHeight(height);
            return;
        }

        // 动画还在走时眼下的高是半路上的，和这次要的一样也照改（同 OverlayWindow.RequestHeight）
        if (Math.Abs(height - _height) < 1 && !_heightSpring.IsRunning)
        {
            return;
        }

        var lead = WindowStage.Hold(this, 0, MonitorLayout.Pixels(height, _scale) * 1.05);
        _heightSpring.Start(_height, height, MotionCurves.PanelHeight(_height, height), lead);
    }

    /// <summary>按这么高摆好：顶边不动，放不下就整体往上挪。</summary>
    private void ApplyHeight(double dip)
    {
        _height = dip;
        // 拖过的回到拖到的地方，这次开在别的屏上就换算到那块屏的同一相对位置；那块屏拔掉了回到上方正中（同 OverlayWindow.Position）
        var rect = _moved is { } at && Displays.IsOnScreen(at.X, at.Y)
            ? MonitorLayout.Relocate(at.X, at.Y, Displays.AtPoint(at.X, at.Y).Work, _work, MonitorLayout.Pixels(WidthDip, _scale), MonitorLayout.Pixels(dip, _scale))
            : MonitorLayout.Overlay(_work, _scale, WidthDip, dip, MonitorLayout.ClipboardTopFraction);
        var target = new RectInt32(rect.X, rect.Y, rect.Width, rect.Height);
        if (_entrance.IsRunning)
        {
            // 还在挤压弹开：改它的终点，不另起一段和它抢
            _entrance.End = target;
            return;
        }

        WindowStage.Place(this, target, frame =>
        {
            AppWindow.MoveAndResize(frame);
            // 挪到缩放不同的屏上，第一次会碰上 WM_DPICHANGED，大小被按两块屏的缩放比改掉：再摆一次（同 NoticeHost.Place，R324）
            if (AppWindow.Size.Width != frame.Width || AppWindow.Size.Height != frame.Height)
            {
                AppWindow.MoveAndResize(frame);
            }
        });
    }

    /// <summary>
    /// 正文那几行多高（mac NoteCaptureModel.textHeight）：按面板的宽排一遍，折下来的行也算，夹在 3 行和 8 行之间。只排前 4000 个字：
    /// 再窄的字这么多也早过了 8 行，贴进来一大段时不用每按一个键把整段重排一遍。
    /// ponytail: 是估的——输入框自己可能早折一行，差的那一行在框里滚得到。
    /// </summary>
    private double TextHeight()
    {
        static double Measured(string words)
        {
            var ruler = new TextBlock { Text = words, FontSize = 15, TextWrapping = TextWrapping.Wrap };
            ruler.Measure(new Windows.Foundation.Size(WidthDip - 2 * MarginDip, double.PositiveInfinity));
            return ruler.DesiredSize.Height;
        }

        var text = NoteText.SafePrefix(_body.Text, 4000).Replace("\r\n", "\n").Replace('\r', '\n');
        // 一行多高拿一个字母量（系统界面字体和中文补的那种行高差不到 1，四舍五入够用）；末尾的换行后面还有光标那一行
        var line = Math.Max(Measured("x"), 1);
        var lines = Math.Round(Measured(text.EndsWith('\n') ? text + "x" : text) / line);
        return Math.Clamp(lines, 3, 8) * Math.Max(LineDip, line);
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
        RefreshHeader(rebuild: false);
        RefreshFooter();
        _body.Focus(FocusState.Programmatic);
        Announce(index == 0 ? T("记成新便签") : T("记到「{0}」", list[index - 1].DisplayTitle));
    }

    /// <summary>右边那排目的地和左边的标题。rebuild 是 false（换了选中的）时那几条没变就只换圈，圈淡进淡出（mac snap）。</summary>
    private void RefreshHeader(bool rebuild)
    {
        var list = Destinations;
        var selected = Target is { } target ? list.FindIndex(note => note.Id == target.Id) + 1 : 0;
        var rebuilt = rebuild || !_listed.SequenceEqual(list.Select(note => note.Id));
        if (rebuilt)
        {
            _hovered = null;
            _listed = list.Select(note => note.Id).ToList();
            _rings.Clear();
            _dots.Children.Clear();
            _dots.Children.Add(Dot(null, 0));
            for (var index = 0; index < list.Count; index++)
            {
                _dots.Children.Add(Dot(list[index], index + 1));
            }
        }

        for (var index = 0; index < _rings.Count; index++)
        {
            // 选中圈淡进淡出跟着 snap（mac .transition(.opacity) + snap）；整排刚建的直接就位
            if (rebuilt)
            {
                NoteMotion.SetOpacity(_rings[index], index == selected ? 1 : 0);
            }
            else
            {
                NoteMotion.FadeAlong(_rings[index], index == selected ? 1 : 0, MotionCurve.Snap);
            }

            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(
                _dots.Children[index], index == selected ? T("已选中") : string.Empty);
        }

        ShowPeek();
    }

    /// <summary>
    /// 一个目的地（mac NoteCaptureView.destination）：新便签是 18 的圆（控件底 + 发丝线）里一个加号，已有的是它 18 的纸色圆点
    /// （纸色的底 + 2 的色条色圈）；外面留 4，选中的外面隔 2 一圈 2 的强调色（生效的范围）。停着不垫底。
    /// </summary>
    private FrameworkElement Dot(Note? note, int index)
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

        // 露不露由 RefreshHeader 定（合成器的透明度，不用 XAML 的 OpacityTransition：它是系统的缓动、不是 snap）
        var ring = new Ellipse
        {
            Width = 26,
            Height = 26,
            Stroke = new SolidColorBrush(Theme.AccentColor),
            StrokeThickness = 2,
        };
        _rings.Add(ring);
        var clear = new SolidColorBrush(Colors.Transparent);
        var button = new Button
        {
            Content = new Grid { Width = 26, Height = 26, Children = { face, ring } },
            Width = 26,
            Height = 26,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(0),
            Background = clear,
            IsTabStop = false,
        };
        // 停着、按着时系统按钮会垫灰底：不要（圈只表示选中）
        button.Resources["ButtonBackgroundPointerOver"] = clear;
        button.Resources["ButtonBackgroundPressed"] = clear;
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
            Hide(clear: false, fades: true);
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

        if (e.Key == VirtualKey.Enter && Down(VirtualKey.Control))
        {
            // Ctrl+Enter 也是换行（mac ⌘↩）：系统的输入框收不收说不准，自己插
            _body.SelectedText = "\r";
            _body.Select(_body.SelectionStart + _body.SelectionLength, 0);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter && !Down(VirtualKey.Shift))
        {
            Save();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Tab && !Down(VirtualKey.Shift))
        {
            if (Target is null)
            {
                _title.Focus(FocusState.Keyboard);
            }
            else
            {
                // 记到已有的便签时没有标题框可去：打一个制表符（mac 同；Shift+Tab 照样走得出去）
                _body.SelectedText = "\t";
                _body.Select(_body.SelectionStart + _body.SelectionLength, 0);
            }

            e.Handled = true;
        }
    }

    private void OnTitleKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Enter or VirtualKey.Tab or VirtualKey.Down)
        {
            // Enter 不保存，回正文（↓ 也是，同 mac）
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
            SystemSound.Beep();
            _footer.ShowNotice(T("图片还没存好，稍等一下"), success: false);
            return;
        }

        var target = Target;
        var typed = NoteCaptureRules.WithImages(_body.Text.Replace("\r\n", "\n").Replace('\r', '\n'), _images);
        var (outcome, body, notice) = NoteCaptureRules.Check(typed, _title.Text, target);
        if (outcome == NoteCaptureRules.Outcome.Empty)
        {
            // 什么都没写就按了 Enter：不动，也不响（同 mac）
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
        _entrance.Finish();
        // 收起之前记下面板在哪（收起只是藏起来，位置还在；纸条从这里的正文处起飞）
        var panel = new RectInt32(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        // 样子先留着，纸条显形的那一刻才拿掉：舞台要画上两帧，中间不能空
        var drop = PanelStandIn.Hold(this);
        Hide(clear: false);
        if (store.SaveProblem is { } problem)
        {
            drop();
            NoticeHost.Show(T("记下了，但还没存上"), problem, NoticeTone.Warning);
        }
        else if (!FlyAway(id, panel, _scale, drop))
        {
            drop();
            NoticeHost.Show(T("已记下"), store.Book.Find(id)?.DisplayTitle ?? string.Empty, NoticeTone.Success,
                new NoticeAction(T("打开"), () => NotesHost.Open(id), Opens: true));
        }
    }

    /// <summary>
    /// 存好后一张纸条从正文处飞进屏幕边那叠的药丸（mac 0.11.0 手感 F3，NoteFly）：看得见记到哪了，飞了就不再出「已记下」的提示（返回 true），
    /// 落进去时药丸给读屏念一句「已记下，在屏幕边缘的便签里」（mac Island.announce；读屏开着照样飞，PLAN-v45 复查定的）。
    /// 系统关了动画效果、面板所在的屏上没放那叠、药丸没露着（不显示药丸、一直展开、扇着、被全屏程序盖住）、这条归档了时不飞，
    /// 照旧出提示。panel：面板收起前的框（物理像素）。begun：纸条露出来的那一刻做什么。
    /// </summary>
    private static bool FlyAway(string id, RectInt32 panel, double scale, Action begun)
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
        NoteFly.Fly(summary.Title, summary.Preview, note.Color, body, end, scale, begun, target.Land);
        return true;
    }

    /// <summary>Esc：清空并收起；清掉的不是空的，提示里能「恢复」。</summary>
    private void Cancel()
    {
        var cleared = CurrentDraft;
        Hide(clear: true, fades: true);
        if (!cleared.IsEmpty)
        {
            NoticeHost.ShowWith(T("已清空草稿"), T("几秒内点「恢复」能放回来"), NoticeTone.Success, Glyphs.Delete, null,
                new NoticeAction(T("恢复"), () => Restore(cleared)));
        }
    }

    private void Restore(NoteCaptureRules.Draft cleared)
    {
        Put(NoteCaptureRules.Restored(CurrentDraft, cleared));
        if (_visible)
        {
            // 已经又呼出来了：只把草稿放回去，不再出现一遍
            RefreshHeader(rebuild: true);
            RefreshFooter();
            Resize();
            return;
        }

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
        // 还在存的那几张跟着旧草稿走：晚到的不要（_generation），也不再占位、不挡下一份草稿「记下」
        _storing = 0;
        _generation++;
        RenderStrip();
        _footer.HideNotice();
    }

    // ---- 贴图（N2）----

    private const double StripDip = 56;

    /// <summary>那一排：缩略图上下各空 6（mac imageRow 68）。</summary>
    private const double StripRowDip = StripDip + 12;

    /// <summary>草稿里的图（30 天清理时算有人引用）：开着的那份，没开过就读存着的草稿。</summary>
    public static IEnumerable<Guid> DraftImages()
    {
        var tokens = _instance is { } window ? window._images.ToList() : (IReadOnlyList<string>?)ReadDraft()?.Images ?? Array.Empty<string>();
        return tokens.Select(token => NoteImages.Match(token, 0)?.Image.Id).OfType<Guid>().ToList();
    }

    /// <summary>看过了、剪贴板里那段字不是图的网址：这一下照系统的粘。</summary>
    private bool _pastesText;

    /// <summary>Ctrl+V：剪贴板里只有图（没有字，或者字只是这张图的网址）时存成便签的图、排在正文下面；有字照常粘字。
    /// 便签里拷的一段照存的形式：图还是原来那几张、一样排在正文下面，字里的颜色标记留着（这里看得见，记下以后变成颜色）。</summary>
    private void OnPaste(object sender, TextControlPasteEventArgs e)
    {
        if (!_pastesText && ReferenceEquals(sender, _body) && NoteClipboard.Stored is { } stored)
        {
            e.Handled = true;
            var text = NoteImages.Stripping(stored);
            if (!string.IsNullOrWhiteSpace(text))
            {
                _body.SelectedText = text.Replace('\n', '\r');
                _body.Select(_body.SelectionStart + _body.SelectionLength, 0);
            }

            _images.AddRange(NoteImages.Matches(stored).Select(match => NoteImages.Token(match.Image)));
            RenderStrip();
            DraftChanged();
            Resize();
            return;
        }

        var content = Clipboard.GetContent();
        if (_pastesText || !(content.Contains(StandardDataFormats.StorageItems) || content.Contains(StandardDataFormats.Bitmap)))
        {
            return;
        }

        if (!content.Contains(StandardDataFormats.Text))
        {
            e.Handled = true;
            _ = AddImagesAsync(content);
        }
        else if (content.Contains(StandardDataFormats.Bitmap) &&
                 (content.Contains(StandardDataFormats.WebLink) || content.Contains(StandardDataFormats.Html)))
        {
            // 「复制图片」顺带的网址不算字：要读了才知道，先拦下
            e.Handled = true;
            _ = PasteImageOrTextAsync(content, (TextBox)sender);
        }
    }

    private async Task PasteImageOrTextAsync(DataPackageView content, TextBox box)
    {
        if (await NoteEditor.IsImageWithAddressAsync(content))
        {
            await AddImagesAsync(content);
            return;
        }

        _pastesText = true;
        try
        {
            box.PasteFromClipboard();
        }
        finally
        {
            _pastesText = false;
        }
    }

    private async Task AddImagesAsync(DataPackageView content)
    {
        if (NoteStore.Instance?.Images is not { } store)
        {
            return;
        }

        var generation = _generation;
        var results = new List<NoteImageStore.StoreResult>();
        // 正在存的一张占一个位置、没存完不让记下（mac storing）；文件有几张要等列出来，先按一张算、不画
        var pending = 1;
        _storing++;
        RefreshSave();
        try
        {
            if (content.Contains(StandardDataFormats.StorageItems))
            {
                var files = new List<string>();
                foreach (var item in await content.GetStorageItemsAsync())
                {
                    if (item is StorageFile file && NoteEditor.IsImageFile(file.Path))
                    {
                        files.Add(file.Path);
                    }
                }

                if (generation == _generation)
                {
                    _storing += files.Count - pending;
                    pending = files.Count;
                    RenderStrip();
                    Resize();
                }

                foreach (var file in files)
                {
                    results.Add(await NoteImageStore.StoreFileAsync(file, store.Directory));
                }
            }
            else
            {
                RenderStrip();
                Resize();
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

        // 存的时候草稿被清掉 / 记下了：晚到的图不掉进下一份草稿（文件没人引用，30 天后清理）
        if (generation != _generation)
        {
            return;
        }

        _storing -= pending;
        foreach (var stored in results.Select(result => result.Stored).OfType<NoteImageStore.Stored>())
        {
            store.Remember(stored);
            _images.Add(NoteImages.Token(stored.Image));
        }

        RenderStrip();
        DraftChanged();
        Resize();
        // 放在最后：草稿一变底栏的提示就收掉
        if (results.FirstOrDefault(result => result.Rejection is not null) is { Rejection: { } rejection })
        {
            SystemSound.Beep();
            _footer.ShowNotice(NoteImageRules.NoticeTitle(rejection), success: false);
        }
    }

    /// <summary>正文下面那一排缩略图（56 的方块，悬停出 ×；还在存的先占一个灰块、转圈）。</summary>
    private void RenderStrip()
    {
        _strip.Children.Clear();
        _stripRow.Visibility = _images.Count + _storing > 0 ? Visibility.Visible : Visibility.Collapsed;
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
                // 能点的 24 见方，符号 14、离角 3（mac，PLAN-v76 R525）
                Width = 24,
                Height = 24,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0, 3, 3, 0),
                HorizontalContentAlignment = HorizontalAlignment.Right,
                VerticalContentAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Opacity = 0,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, T("拿掉这张图"));
            ToolTipService.SetToolTip(remove, T("拿掉这张图"));
            Motion.PressScale(remove, whole: () => (FrameworkElement)remove.Content);
            remove.Click += (_, _) =>
            {
                _images.Remove(token);
                RenderStrip();
                DraftChanged();
                Resize();
                _body.Focus(FocusState.Programmatic);
            };
            // 键盘走到 × 上时也露出来（不然 Tab 过去看不见在哪）
            remove.GotFocus += (_, _) => remove.Opacity = 1;
            remove.LostFocus += (_, _) => remove.Opacity = 0;
            var cell = new Grid { Children = { picture, remove } };
            cell.PointerEntered += (_, _) => remove.Opacity = 1;
            cell.PointerExited += (_, _) => remove.Opacity = remove.FocusState == FocusState.Unfocused ? 0 : 1;
            _strip.Children.Add(cell);
        }

        for (var index = 0; index < _storing; index++)
        {
            _strip.Children.Add(new Border
            {
                Width = StripDip,
                Height = StripDip,
                CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                Background = Theme.Brush("Kitty.Fill.Control", Windows.UI.Color.FromArgb(15, 0, 0, 0)),
                Child = new ProgressRing { Width = 16, Height = 16, IsActive = true },
            });
        }
    }

    /// <summary>「记下」能不能点（mac canSave）：图都存好了，正文有字、或者有图、或者记成新便签时填了标题。</summary>
    private void RefreshSave()
    {
        if (_save is not { } save)
        {
            return;
        }

        save.IsEnabled = _storing == 0 &&
            (_images.Count > 0 || !string.IsNullOrWhiteSpace(_body.Text) || (Target is null && !string.IsNullOrWhiteSpace(_title.Text)));
        save.Opacity = save.IsEnabled ? 1 : 0.35;
    }

    private void DraftChanged()
    {
        RefreshSave();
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
            Log.Error("notes.capture-draft-failed", ex);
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
        _save = _footer.AddVerb(T("记下"), "Enter", primary: true, Save);
        // 变灰只靠透明度（mac disabledOpacity 0.35），不垫系统那块灰底
        _save.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(Colors.Transparent);
        RefreshSave();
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
