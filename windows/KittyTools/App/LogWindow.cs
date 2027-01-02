// 日志窗口（PLAN-v58，照 mac Shell/LogWindow.swift，4329292c 日志方案 C1 C2）：设置 › 关于「查看日志」、启动器「查看日志」打开的一扇普通窗口
// （外壳同截图历史窗口）。读 logs\ 里的 kitty-*.log：顶上选哪一天、哪个功能、只看问题、搜索；中间一行一条（时刻、功能、话），不对劲的标橙、
// 没做成的标红；看的是最新那天时每秒接着读新写的（新的一行出现在最底下，没选中东西时跟着滚到底）；选中几行点「拷贝」或 Ctrl+C 拷走
// （同时记进剪贴板历史）；底下「在资源管理器中显示」「导出诊断包…」。怎么读、怎么筛是 Core LogView（纯函数，单测 LogLineTests）。
// 列表是系统的 ListView：条目就是那一行原样的字，只有露出来的行才画成三列（ContainerContentChanging 里往行模板 Kitty.LogRow 的空 Grid 填）。
using System.Globalization;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.Win32;

namespace KittyTools;

internal sealed class LogWindow : Window
{
    private static LogWindow? _current;

    private readonly Grid _root;
    private readonly ComboBox _dayPicker;
    private readonly ComboBox _areaPicker;
    private readonly CheckBox _problems;
    private readonly TextBox _search;
    private readonly ListView _list;
    private readonly Border _empty;
    private readonly TextBlock _count;
    private readonly Button _copy;

    /// <summary>每秒接着读（拿着它：局部的计时器会被回收）。</summary>
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;

    /// <summary>有日志的日子，最新在前；和 _dayPicker 的选项一一对应。</summary>
    private List<DateOnly> _days = new();

    /// <summary>这一天出现过的功能；和 _areaPicker 的选项一一对应，第一个是空串 = 全部功能。</summary>
    private List<string> _areas = new();

    private DateOnly _day;
    private string _area = string.Empty;

    /// <summary>这一天读到的全部行；_shown 是筛过、正在列表里的那些（原样的字）。</summary>
    private readonly List<LogLine> _lines = new();
    private readonly List<string> _shown = new();

    /// <summary>这一天的文件读到第几个字节。</summary>
    private long _offset;

    private bool _closing;

    private LogWindow()
    {
        MemoryProbe.Watch(this);
        Title = T("日志");
        // 同截图历史窗口：不用系统背景材质，铺不透明的底（R31）
        SystemBackdrop = null;

        _dayPicker = new ComboBox { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(_dayPicker, T("日期"));
        _dayPicker.SelectionChanged += (_, _) =>
        {
            var index = _dayPicker.SelectedIndex;
            if (index >= 0 && index < _days.Count)
            {
                Open(_days[index]);
            }
        };
        _areaPicker = new ComboBox { VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_areaPicker, T("功能"));
        _areaPicker.SelectionChanged += (_, _) =>
        {
            var index = _areaPicker.SelectedIndex;
            if (index >= 0 && index < _areas.Count && _areas[index] != _area)
            {
                _area = _areas[index];
                Refill();
            }
        };
        _problems = new CheckBox { Content = T("只看问题"), MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        _problems.Click += (_, _) => Refill();
        _search = new TextBox
        {
            PlaceholderText = T("搜索"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(_search, T("搜索"));
        _search.TextChanged += (_, _) => Refill();

        var pickers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        pickers.Children.Add(_dayPicker);
        pickers.Children.Add(_areaPicker);
        pickers.Children.Add(_problems);
        var top = new Grid { Padding = new Thickness(12, 10, 12, 10), ColumnSpacing = 10 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        // 搜索框最宽 220，窗口窄了先让它变窄（mac maxWidth 220）
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Star), MaxWidth = 220 });
        top.Children.Add(pickers);
        Grid.SetColumn(_search, 2);
        top.Children.Add(_search);

        _list = new ListView { SelectionMode = ListViewSelectionMode.Extended, Padding = new Thickness(0, 4, 0, 4), ItemContainerTransitions = new() };
        _list.Resources["ListViewItemSelectionIndicatorVisualEnabled"] = false;
        _list.ItemTemplate = Theme.Template("Kitty.LogRow");
        AutomationProperties.SetName(_list, T("日志"));
        _list.ContainerContentChanging += OnContainerContentChanging;
        _list.SelectionChanged += (_, _) => OnSelectionChanged();
        // 刚打开时停在最底下（最近的几行）：列表排好之前滚不动
        _list.Loaded += (_, _) => ScrollToEnd();
        _empty = new Border();
        var middle = new Grid { BorderThickness = new Thickness(0, 1, 0, 1), BorderBrush = Hairline() };
        middle.Children.Add(_list);
        middle.Children.Add(_empty);

        _count = new TextBlock { FontSize = 13, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        _copy = Small(SettingsUi.CopyButton(CopySelection));
        _copy.IsEnabled = false;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        buttons.Children.Add(_copy);
        buttons.Children.Add(SmallButton(T("在资源管理器中显示"), Reveal));
        buttons.Children.Add(SmallButton(T("导出诊断包…"), () => _ = Diagnostics.ExportAsync()));
        var bottom = new Grid { Height = 36, Padding = new Thickness(12, 0, 12, 0), ColumnSpacing = 12 };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottom.Children.Add(_count);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);

        _root = new Grid
        {
            RequestedTheme = Theme.ElementTheme,
            Background = Theme.Brush("Kitty.PageBackground", Color.FromArgb(255, 243, 243, 243)),
        };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.Children.Add(top);
        Grid.SetRow(middle, 1);
        _root.Children.Add(middle);
        Grid.SetRow(bottom, 2);
        _root.Children.Add(bottom);
        // 收得到已处理的：能选字的那一行拿着焦点时，它自己把 Ctrl+C 标成处理过
        _root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: true);
        Content = _root;

        var hwnd = (Windows.Win32.Foundation.HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = PInvoke.GetDpiForWindow(hwnd) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)Math.Round(860 * scale), (int)Math.Round(560 * scale)));
        // 最小 640 × 360（mac contentMinSize）
        if (AppWindow.Presenter is OverlappedPresenter overlapped)
        {
            overlapped.PreferredMinimumWidth = (int)Math.Round(640 * scale);
            overlapped.PreferredMinimumHeight = (int)Math.Round(360 * scale);
        }

        AppWindow.SetIcon(Paths.AppIconFile);
        Theme.ApplyTitleBar(AppWindow);
        if (!RestoreBounds())
        {
            // 没记过、记的那块屏不在了：摆在正中（mac window.center()，同设置窗）
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            var size = AppWindow.Size;
            AppWindow.Move(new Windows.Graphics.PointInt32(
                area.X + Math.Max(0, (area.Width - size.Width) / 2),
                area.Y + Math.Max(0, (area.Height - size.Height) / 2)));
        }

        // 点 × / Alt+F4：先藏起来、等系统收完窗口（约 160 ms）再真关，不然收的是一块白底（同 ShotHistoryWindow）
        AppWindow.Closing += async (_, args) =>
        {
            if (_closing)
            {
                return;
            }

            args.Cancel = true;
            _closing = true;
            _current = null;
            _timer!.Stop();
            SaveBounds();
            AppWindow.Hide();
            await Task.Delay(300);
            Close();
        };
        WindowRelease.OnClosed(this, IdleReclaimer.Schedule);

        ListAreas();
        Refill();
        ListDays();
        _timer = WindowRelease.CreateTimer(this, OnTick);
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Start();
    }

    /// <summary>内存探针：开着的那一扇。</summary>
    internal static Window? CurrentForProbe => _current;

    /// <summary>打开（已经开着就拿到前面来）。</summary>
    public static void ShowWindow()
    {
        _current ??= new LogWindow();
        if (_current.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        _current.Activate();
        Log.Info("app.log-window");
    }

    /// <summary>--ui-snapshots：开一扇不激活的（左上角，出完图由自检关掉）；problems：勾着「只看问题」。</summary>
    internal static Window OpenForProbe(bool problems)
    {
        var window = new LogWindow();
        window._problems.IsChecked = problems;
        window.Refill();
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(8, 8, 900, 600));
        window.AppWindow.Show(activateWindow: false);
        return window;
    }

    private static Brush Hairline() => Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));

    private static Button SmallButton(string title, Action run)
    {
        var button = Small(new Button { Content = title, VerticalAlignment = VerticalAlignment.Center });
        button.Click += (_, _) => run();
        return button;
    }

    private static Button Small(Button button)
    {
        button.FontSize = 13;
        button.Padding = new Thickness(8, 1, 8, 2);
        button.MinHeight = 0;
        return button;
    }

    /// <summary>每秒：换日了把新的一天加进来；看的是最新那天就接着读。</summary>
    private void OnTick()
    {
        ListDays();
        if (_days.Count > 0 && _day == _days[0])
        {
            var before = _lines.Count;
            Read();
            if (_lines.Count > before)
            {
                ListAreas();
                Append(before);
            }
        }
    }

    /// <summary>列出有日志的日子。看着最新那天的，换了日子跟着换；看着旧的留在那一天。</summary>
    private void ListDays()
    {
        List<DateOnly> days;
        try
        {
            days = Directory.EnumerateFiles(Paths.LogsDirectory, "kitty-*.log")
                .Select(path => LogRetention.DayOf(Path.GetFileName(path)))
                .OfType<DateOnly>()
                .OrderDescending()
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (days.SequenceEqual(_days))
        {
            return;
        }

        var stays = _days.Count > 0 && _day != _days[0] && days.Contains(_day);
        _days = days;
        _dayPicker.Items.Clear();
        foreach (var day in days)
        {
            _dayPicker.Items.Add(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        _dayPicker.Visibility = days.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (days.Count > 0)
        {
            var index = stays ? days.IndexOf(_day) : 0;
            _dayPicker.SelectedIndex = index;
            Open(days[index]);
        }
    }

    private void Open(DateOnly day)
    {
        if (day == _day)
        {
            return;
        }

        _day = day;
        _lines.Clear();
        _offset = 0;
        Read();
        ListAreas();
        Refill();
    }

    private string DayFile => Path.Combine(Paths.LogsDirectory, LogRetention.FileName(_day));

    /// <summary>从上次读到的地方接着读到最后一个换行。</summary>
    private void Read()
    {
        try
        {
            // 写日志的那一头一直开着这个文件：共享要写全，不然打不开
            using var stream = new FileStream(DayFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var (lines, offset) = LogView.Read(stream, _offset);
            _lines.AddRange(lines);
            _offset = offset;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 那一天的文件刚被清掉、被占着：这一下不读，下一秒再试
        }
    }

    /// <summary>功能下拉：这一天出现过的，加上正选着的（换了一天、那天没有它也留着）。开着的时候不动它。</summary>
    private void ListAreas()
    {
        var areas = _lines.Select(line => line.Area).Append(_area).Append(string.Empty).Distinct().Order(StringComparer.Ordinal).ToList();
        if (_areaPicker.IsDropDownOpen || areas.SequenceEqual(_areas))
        {
            return;
        }

        _areas = areas;
        _areaPicker.Items.Clear();
        foreach (var area in areas)
        {
            _areaPicker.Items.Add(area.Length == 0 ? T("全部功能") : LogAreas.Title(area));
        }

        _areaPicker.SelectedIndex = areas.IndexOf(_area);
    }

    /// <summary>
    /// 换了日子、功能、「只看问题」、搜的字：整个重列。
    /// ponytail: 一条条加（几千行几十毫秒）；真有人一天写满两万行、搜起来顿，再换成自己的 IList 数据源。
    /// </summary>
    private void Refill()
    {
        _shown.Clear();
        _list.Items.Clear();
        Append(0);
    }

    /// <summary>从第 from 行起，符合筛选的加到列表后面；没选中东西就跟着滚到底。</summary>
    private void Append(int from)
    {
        foreach (var line in _lines.Skip(from))
        {
            if (LogView.Matches(line, _area, _problems.IsChecked == true, _search.Text))
            {
                var text = line.Text;
                _shown.Add(text);
                _list.Items.Add(text);
            }
        }

        _count.Text = T("{0} 行", _shown.Count);
        var hasRows = _shown.Count > 0;
        _list.Visibility = hasRows ? Visibility.Visible : Visibility.Collapsed;
        _empty.Child = hasRows ? null : EmptyState.Create(Glyphs.File, _lines.Count == 0 ? T("这一天没有日志") : T("没有符合的行"), string.Empty);
        if (_list.SelectedItems.Count == 0)
        {
            ScrollToEnd();
        }
    }

    private void ScrollToEnd()
    {
        if (_list.IsLoaded && _shown.Count > 0)
        {
            _list.UpdateLayout();
            _list.ScrollIntoView(_list.Items[_shown.Count - 1]);
        }
    }

    /// <summary>
    /// 露出来的那一行才画：条目是原样的字，拆成时刻、功能、话三列，填进行模板的根（回收来的行里已经有三块字，只换字）。
    /// 不能写 ItemContainer.Content = 三列：容器里挂着的仍是系统给字符串的那块默认字，Handled 之后它是空的，整张列表一片空白。
    /// </summary>
    private static void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not string text || LogLine.Parse(text) is not { } line ||
            args.ItemContainer.ContentTemplateRoot is not Grid row)
        {
            return;
        }

        var cell = args.ItemContainer;
        cell.MinHeight = 0;
        cell.Padding = new Thickness(12, 3, 12, 3);
        cell.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Fill(row, line);
        Message(row).IsTextSelectionEnabled = args.ItemIndex == OnlySelected(sender);
        var level = line.Level switch
        {
            LogLevel.Warn => T("警告") + " ",
            LogLevel.Error => T("错误") + " ",
            _ => string.Empty,
        };
        AutomationProperties.SetName(cell, $"{line.Clock} {LogAreas.Title(line.Area)} {level}{line.Message}");
        args.Handled = true;
    }

    /// <summary>一行：时刻（只要时分秒毫秒，日子在顶上）、功能、话；不对劲的橙、没做成的红（报错的语义色，不是危险色）。</summary>
    private static void Fill(Grid row, LogLine line)
    {
        if (row.Children.Count == 0)
        {
            row.ColumnSpacing = 10;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock
            {
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11,
                Foreground = Theme.SecondaryText(),
                Margin = new Thickness(0, 3, 0, 0), // 三列字号不同，往下让到同一条基线上（mac firstTextBaseline）
            });
            var area = new TextBlock
            {
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 0),
            };
            Grid.SetColumn(area, 1);
            row.Children.Add(area);
            var words = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(words, 2);
            row.Children.Add(words);
        }

        ((TextBlock)row.Children[0]).Text = line.Clock;
        ((TextBlock)row.Children[1]).Text = LogAreas.Title(line.Area);
        var message = Message(row);
        message.Text = line.Message;
        message.Foreground = line.Level switch
        {
            LogLevel.Warn => Theme.Caution(),
            LogLevel.Error => Theme.Critical(),
            _ => Theme.PrimaryText(),
        };
    }

    /// <summary>Fill 填的一行里的那句话。</summary>
    private static TextBlock Message(Grid row) => (TextBlock)row.Children[2];

    /// <summary>只选中了一行时是第几行；没选、选了几行是 -1。</summary>
    private static int OnlySelected(ListViewBase list) => list.SelectedRanges is [{ Length: 1 } only] ? only.FirstIndex : -1;

    /// <summary>
    /// 只选中一行时，那一行的话能再拖着选一段（mac textSelection）。别的行不开：能选字的 TextBlock 会吃掉「点一下选中这一行」，
    /// 选着几行时也不开，点其中一行照样是只选它。
    /// </summary>
    private void OnSelectionChanged()
    {
        _copy.IsEnabled = _list.SelectedRanges.Count > 0;
        if (_list.ItemsPanelRoot is not { } panel)
        {
            return;
        }

        var only = OnlySelected(_list);
        foreach (var cell in panel.Children.OfType<ListViewItem>())
        {
            if (cell.ContentTemplateRoot is Grid { Children.Count: 3 } row)
            {
                Message(row).IsTextSelectionEnabled = _list.IndexFromContainer(cell) == only;
            }
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // 光标在搜索框里、一行里拖选着一段字时，Ctrl+C 拷的是那几个字（系统自己拷）
        if (args.Key == VirtualKey.C && _search.FocusState == FocusState.Unfocused &&
            FocusManager.GetFocusedElement(_root.XamlRoot) is not TextBlock { SelectedText.Length: > 0 } &&
            InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down))
        {
            CopySelection();
            args.Handled = true;
        }
    }

    /// <summary>选中的几行原样（按时间先后）拷进剪贴板，记进剪贴板历史（mac Paster.write(record: true)）；拷成了返回 true（「拷贝」换成「已拷贝」）。</summary>
    private bool CopySelection()
    {
        // 按第几行取，不按字取：同一毫秒同一句的两行只选一行时只拷一行
        var picked = _list.SelectedRanges.OrderBy(range => range.FirstIndex)
            .SelectMany(range => _shown.GetRange(range.FirstIndex, (int)range.Length))
            .ToList();
        if (picked.Count == 0)
        {
            return false;
        }

        var text = string.Join('\n', picked);
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return false;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        return true;
    }

    /// <summary>选中这一天的文件；它不在了就打开日志文件夹。</summary>
    private void Reveal()
    {
        if (File.Exists(DayFile))
        {
            NoticeActions.RevealInExplorer(DayFile);
        }
        else
        {
            LauncherOpeners.Start(Paths.LogsDirectory);
        }
    }

    /// <summary>照上次记的位置和大小摆，同设置窗；没记过、标题栏那一条不在任何一块屏上返回 false。</summary>
    private bool RestoreBounds()
    {
        if (SettingsService.Current.LogWindowBounds is not [var x, var y, var width, var height] || width <= 0 || height <= 0)
        {
            return false;
        }

        var titleBar = new Windows.Graphics.RectInt32(x, y, width, Math.Min(height, 40));
        if (DisplayArea.GetFromRect(titleBar, DisplayAreaFallback.None) is null)
        {
            return false;
        }

        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
        return true;
    }

    /// <summary>关的时候记一次；最大化、最小化着的不记（那不是用户摆的大小）。</summary>
    private void SaveBounds()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored })
        {
            var position = AppWindow.Position;
            var size = AppWindow.Size;
            SettingsService.Current.LogWindowBounds = new List<int> { position.X, position.Y, size.Width, size.Height };
            SettingsService.Save();
        }
    }
}
