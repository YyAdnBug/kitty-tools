// 主界面里原地展开的端口、IP 两页（PLAN-v29 M3，照 mac Shell/HomeDetail.swift 8504141f 30a6a31c 72567538；纯函数和「结束」的状态在
// Core 的 HomeDetail / PortEnding）。放到主界面的「查看端口占用」「IP 地址」两格点了不跳启动器：面板原地换成一页列表，顶上「‹ 端口」，
// ‹ / Esc / ← 回到格子；面板收起就回到格子、停掉刷新。不做悬停展开（主界面是网格，划过去会一个个弹开，同 mac）。
// 端口那一页：一个进程一行（名字、PID · 内存，项目目录（命令行起的才有，PLAN-v45 复查 §8.3），下面一排端口胶囊，点胶囊拷贝
// 「localhost:端口」）；行尾「结束」点一下上膛成危险色底的「再点一次结束」，3 秒不点退回去；结束过、1.5 秒后刷新时还在的换成「强制结束」。有应用窗口的叫「退出」：先发 WM_CLOSE（有没存的它自己会问），
// 强制是结束进程；别的直接结束进程（Windows 没有 SIGTERM 那一档）。系统服务（服务进程、PID 4 的 System、会话 0 的）只列、写「系统服务」。
// 只在这一页开着时每 2 秒在线程池里读一遍（RunningProcesses.PortListeners：端口表 + 进程快照，同启动器 port 那一份），不卡面板。
// IP 那一页：本机的几个 + 外网（同启动器 ip，外网打开时问一次），点一行拷贝。拷贝的同时记进剪贴板历史（同启动器）。
// 键盘：↑↓ 选行、Enter 拷贝、Delete 结束（上膛同点按钮，按住不连发）、Esc / ← 回去。
// 选中的高亮是整列底下单独一块（mac 5b C1：行和高亮拆开），换选中时从上一次的位置滑过去（Snap），第一次选中淡入。
// ponytail: 每次读回来、选中一变整页重画（行不多，最多几十行），高亮靠记着上一次在哪一行接着滑；闪了再改成按 PID 原地更新。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

internal sealed partial class HomePanel
{
    /// <summary>外网两家还没回来时的那一行（「正在查询…」）。</summary>
    private static readonly IReadOnlyDictionary<IpService, IpLookup> PendingLookups = new Dictionary<IpService, IpLookup>
    {
        [IpService.Domestic] = new(IpLookupState.Pending),
        [IpService.Overseas] = new(IpLookupState.Pending),
    };

    private readonly PortEnding _ending = new();

    /// <summary>正展开着的那一页；null = 格子。</summary>
    private HomeDetailKind? _detail;

    private List<PortListener> _listeners = new();
    private List<LauncherItem> _addresses = new();

    /// <summary>端口第一次读回来之前（「正在读取…」）。</summary>
    private bool _loading;

    /// <summary>键盘 / 点选中的那一行。</summary>
    private int? _detailSelection;

    /// <summary>列表滚到哪了（整页重画后滚回去）。</summary>
    private double _detailOffset;

    /// <summary>上一次画的高亮在哪一行（整页重画时高亮从那里滑到新选中的那一行）；没选中是 null。</summary>
    private int? _highlightedRow;

    /// <summary>上了膛的进程，这一次画的和上一次画的：每 2 秒整页重画，红胶囊只在换了的那一次弹出来、退回去。</summary>
    private int? _armedShown;
    private int? _armedBefore;

    /// <summary>这一次重画之前的那几行：选中跟着动了才有，行从原来的位置滑过来（SlideRows）；没有就当场换。</summary>
    private List<PortListener>? _rowsBefore;

    /// <summary>此刻画着的各行「PID · 内存」那几个字（按 PID）：行没变时每 2 秒只换它们（HomeDetail.SameRows）。</summary>
    private readonly Dictionary<int, TextBlock> _pidLines = new();

    /// <summary>底栏左边的就地提示（「已复制」）和此刻画着的那一块。</summary>
    private string? _detailNotice;
    private FrameworkElement? _detailNoticeView;

    private CancellationTokenSource? _detailRun;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _armTimer;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _noticeTimer;

    private int DetailRowCount => _detail == HomeDetailKind.Ports ? _listeners.Count : _addresses.Count;

    /// <summary>展开一页：端口那一页开着时每 2 秒读一遍；IP 那一页本机的当场列、外网问一次。</summary>
    private void OpenDetail(HomeDetailKind kind)
    {
        StopDetail();
        _detail = kind;
        _detailSelection = null;
        _detailOffset = 0;
        _loading = true;
        var run = new CancellationTokenSource();
        _detailRun = run;
        Log.Info($"home.detail {kind}");
        if (kind == HomeDetailKind.Ports)
        {
            _ = RefreshPortsAsync(run.Token);
        }
        else
        {
            var local = IpAddresses.LocalItems();
            _addresses = local.Concat(LauncherIp.PublicItems(PendingLookups)).ToList();
            _loading = false;
            _ = LookUpPublicAsync(local, run.Token);
        }

        SwapSide();
        _keys.Focus(FocusState.Programmatic);
    }

    /// <summary>回到格子（‹、Esc、←）。</summary>
    private void CloseDetail()
    {
        if (_detail is null)
        {
            return;
        }

        StopDetail();
        SwapSide();
        RefocusSelection();
    }

    /// <summary>停掉刷新、清掉那一页的状态（面板收起时也走这里）。</summary>
    private void StopDetail()
    {
        // ponytail: CTS 只取消不 Dispose（没挂计时器，丢给 GC；还在等的 Task.Delay 收到取消就退出）
        _detailRun?.Cancel();
        _detailRun = null;
        _armTimer?.Stop();
        _noticeTimer?.Stop();
        _detail = null;
        _highlightedRow = null;
        _armedShown = null;
        _detailNotice = null;
        _listeners = new List<PortListener>();
        _addresses = new List<LauncherItem>();
        _ending.Reset();
    }

    private async Task RefreshPortsAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            // 「过了一会儿还在」按开始读的那一刻算
            var started = DateTime.UtcNow;
            List<PortListener>? rows;
            try
            {
                rows = await Task.Run(() => RunningProcesses.PortListeners(), token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Log.Warn($"home.ports-failed {ex.GetType().Name}");
                rows = null;
            }

            if (token.IsCancellationRequested || _detail != HomeDetailKind.Ports)
            {
                return;
            }

            if (rows is not null)
            {
                ApplyPorts(rows, started);
            }
            else if (_loading)
            {
                _loading = false;
                Render();
            }

            try
            {
                await Task.Delay(HomeDetail.RefreshMs, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>读回来一遍：「结束」的状态跟上（PortEnding.Apply）；选中跟着那个进程走（按 PID），它不在了就不选；行数变了面板跟着改高。</summary>
    private void ApplyPorts(List<PortListener> rows, DateTime started)
    {
        var first = _loading;
        var resizes = first || rows.Count != _listeners.Count;
        var (armed, stubborn) = (_ending.Armed, _ending.Stubborn.ToList());
        _ending.Apply(rows, started);
        // 行和「结束」都没变（多半是这样）：只换内存。整页重画会把指针下的悬停底、按到一半的「结束」冲掉
        if (!first && armed == _ending.Armed && _ending.Stubborn.SetEquals(stubborn) && HomeDetail.SameRows(_listeners, rows))
        {
            _listeners = rows;
            foreach (var row in rows)
            {
                if (_pidLines.TryGetValue(row.Pid, out var line))
                {
                    line.Text = PidLine(row.Owner);
                }
            }

            return;
        }

        var (selected, before) = (_detailSelection, _listeners);
        _detailSelection = HomeDetail.Follow(selected, before.Select(row => row.Pid).ToList(), rows.Select(row => row.Pid).ToList());
        _listeners = rows;
        _loading = false;
        _rowsBefore = _detailSelection != selected && !Motion.Reduced ? before : null;
        Render();
        _rowsBefore = null;
        // 「正在读取…」→ 行：第一次读到时淡入，之后每 2 秒刷新照旧瞬时（mac hasRows）。_content 里依次是页头、行、底栏
        if (first && _content.Children.Count > 1 && _content.Children[1] is FrameworkElement list)
        {
            Motion.FadeUp(list, MotionCurve.Settle);
        }

        if (resizes)
        {
            Resize();
        }
    }

    /// <summary>外网两家一起问（各 5 秒），回来换掉占位那一行；选中跟着那一行走（按 Target）。</summary>
    private async Task LookUpPublicAsync(List<LauncherItem> local, CancellationToken token)
    {
        try
        {
            var domestic = IpAddresses.LookUpAsync(IpService.Domestic, token);
            var overseas = IpAddresses.LookUpAsync(IpService.Overseas, token);
            var inside = await domestic;
            var outside = await overseas;
            if (token.IsCancellationRequested || _detail != HomeDetailKind.Ip)
            {
                return;
            }

            var lookups = new Dictionary<IpService, IpLookup>
            {
                [IpService.Domestic] = inside is null ? new IpLookup(IpLookupState.Failed) : new IpLookup(IpLookupState.Found, inside),
                [IpService.Overseas] = outside is null ? new IpLookup(IpLookupState.Failed) : new IpLookup(IpLookupState.Found, outside),
            };
            var next = local.Concat(LauncherIp.PublicItems(lookups)).ToList();
            _detailSelection = HomeDetail.Follow(_detailSelection, _addresses.Select(item => item.Target).ToList(), next.Select(item => item.Target).ToList());
            _addresses = next;
            Render();
            Resize();
        }
        catch (OperationCanceledException)
        {
            // 回到格子、面板收起了
        }
    }

    /// <summary>端口 / IP 那一页的按键（OnKeyDown 在带 Ctrl / Alt 的之后转过来）：处理了返回 true。</summary>
    private bool DetailKey(KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Up or VirtualKey.Down:
                SelectDetail(HomeDetail.Moved(_detailSelection, DetailRowCount, down: e.Key == VirtualKey.Down));
                return true;
            case VirtualKey.Enter:
                CopySelected();
                return true;
            case VirtualKey.Delete:
                // 按住不连发：连发的第二下不算「再点一次」（mac LauncherModel.isContinuation）
                if (!e.KeyStatus.WasKeyDown && _detail == HomeDetailKind.Ports && _detailSelection is { } index && index < _listeners.Count)
                {
                    End(_listeners[index]);
                }

                return true;
            case VirtualKey.Escape or VirtualKey.Left:
                CloseDetail();
                return true;
            default:
                return false;
        }
    }

    /// <summary>选中一行：重画，键盘选到看不见的行时滚过去（不然 Delete 结束的是一个看不见的进程）。</summary>
    private void SelectDetail(int? index)
    {
        _detailSelection = index;
        if (index is { } row && _detail is { } kind)
        {
            var height = HomeDetail.RowHeight(kind);
            var viewport = HomeDetail.MaxRows * height;
            if (row * height < _detailOffset)
            {
                _detailOffset = row * height;
            }
            else if ((row + 1) * height > _detailOffset + viewport)
            {
                _detailOffset = (row + 1) * height - viewport;
            }
        }

        Render();
    }

    private void CopySelected()
    {
        if (_detailSelection is not { } index)
        {
            return;
        }

        if (_detail == HomeDetailKind.Ports && index < _listeners.Count)
        {
            Copy(HomeDetail.Address(_listeners[index].Ports[0]));
        }
        else if (_detail == HomeDetailKind.Ip && index < _addresses.Count && _addresses[index].Payload is { } payload)
        {
            Copy(payload);
        }
    }

    /// <summary>拷贝（本 App 给出的新文字，同时记进剪贴板历史，同启动器）；底栏左边「已复制」1.5 秒。日志里不写拷了什么。</summary>
    private void Copy(string text)
    {
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        var appears = _detailNotice is null;
        _detailNotice = T("已复制");
        _noticeTimer?.Stop();
        _noticeTimer = OneShot(HomeDetail.NoticeMs, () =>
        {
            _detailNotice = null;
            if (_detail is not null && _detailNoticeView is { } leaving)
            {
                BarNotice.Leave(leaving, () =>
                {
                    if (_detail is not null)
                    {
                        Render();
                    }
                }, MotionCurve.Snap);
            }
        });
        Render();
        // 底栏每次重画都是新的一块：只在刚出来的那一下淡入，每 2 秒的刷新不再淡
        if (appears && _detailNoticeView is { } view)
        {
            BarNotice.Arrive(view, MotionCurve.Snap);
        }
    }

    /// <summary>「结束」：第一下上膛（3 秒不点退回去），第二下才做；过了一会儿还在的这一下是强制。系统服务什么都不做。</summary>
    private void End(PortListener listener)
    {
        if (_ending.End(listener, DateTime.UtcNow) is not { } end)
        {
            if (_ending.Armed == listener.Pid)
            {
                var pid = listener.Pid;
                _armTimer?.Stop();
                _armTimer = OneShot(HomeDetail.ArmMs, () =>
                {
                    _ending.Disarm(pid);
                    if (_detail == HomeDetailKind.Ports)
                    {
                        Render();
                    }
                });
            }

            Render();
            return;
        }

        _armTimer?.Stop();
        var owner = listener.Owner;
        var error = owner.HasWindow && !end.Force ? RunningProcesses.Quit(end.Pid) : RunningProcesses.Kill(end.Pid);
        Log.Info($"home.port-end window={owner.HasWindow} force={end.Force} ok={error is null}");
        if (error is not null)
        {
            NoticeHost.Show(T("没能结束「{0}」", owner.Label), error, NoticeTone.Error);
        }

        Render();
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer OneShot(int milliseconds, Action tick)
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => tick();
        timer.Start();
        return timer;
    }

    // ---- 画面

    /// <summary>展开的那一页：顶上「‹ 端口」，中间行（多了在里面滚），底栏。</summary>
    private void RenderDetail(HomeDetailKind kind)
    {
        (_armedBefore, _armedShown) = (_armedShown, _ending.Armed);
        _pidLines.Clear();
        _content.Children.Add(DetailHeader(kind));
        var count = DetailRowCount;
        var height = Math.Max(1, Math.Min(count, HomeDetail.MaxRows)) * HomeDetail.RowHeight(kind);
        var body = new Border { Padding = new Thickness(HomeLayout.Inset, HomeLayout.Top, HomeLayout.Inset, HomeLayout.Bottom) };
        if (count == 0)
        {
            body.Child = new Grid
            {
                Height = height,
                Children =
                {
                    new TextBlock
                    {
                        Text = _loading ? HomeDetail.LoadingText : HomeDetail.EmptyText(kind),
                        FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                        Foreground = Theme.SecondaryText(),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
        }
        else
        {
            var rows = new StackPanel();
            for (var index = 0; index < count; index++)
            {
                rows.Children.Add(kind == HomeDetailKind.Ports ? PortRow(_listeners[index], index) : AddressRow(_addresses[index], index));
            }

            var list = new Grid();
            if (Highlight(kind, count, list) is { } highlight)
            {
                list.Children.Add(highlight);
            }

            list.Children.Add(rows);
            if (_rowsBefore is { } before)
            {
                SlideRows(before, rows, list);
            }

            var scroll = new ScrollViewer
            {
                Content = list,
                Height = height,
                VerticalScrollBarVisibility = count > HomeDetail.MaxRows ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                VerticalScrollMode = count > HomeDetail.MaxRows ? ScrollMode.Enabled : ScrollMode.Disabled,
                IsTabStop = false,
            };
            var offset = _detailOffset;
            scroll.Loaded += (_, _) => scroll.ChangeView(null, offset, null, disableAnimation: true);
            scroll.ViewChanged += (_, _) => _detailOffset = scroll.VerticalOffset;
            body.Child = scroll;
        }

        if (count == 0)
        {
            _highlightedRow = null;
        }

        _content.Children.Add(body);
        _content.Children.Add(DetailBar(kind));
    }

    /// <summary>
    /// 选中的高亮（mac 5b C1：整列底下一块，card 圆角——mac 10，刻度 8）：摆在选中那一行；上一次画在别的行就从那里滑过来（Snap，
    /// 关了动画效果直接到），刚选中就淡入，选中的那个进程没了就在原处淡掉、淡完从 list 里拿走。没选中、也没有要淡掉的给 null。
    /// </summary>
    private Border? Highlight(HomeDetailKind kind, int count, Grid list)
    {
        var previous = _highlightedRow;
        _highlightedRow = _detailSelection is { } index && index < count ? index : null;
        // 排在最后的那一行没了：原处已经在列表外面，不画（画了会把滚动的长度撑出来）
        if ((_highlightedRow ?? (previous < count ? previous : null)) is not { } row)
        {
            return null;
        }

        var rowHeight = HomeDetail.RowHeight(kind);
        var highlight = new Border
        {
            Height = rowHeight,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, row * rowHeight, 0, 0),
            CornerRadius = new CornerRadius(8),
            Background = RowBackground(true),
            IsHitTestVisible = false,
        };
        if (_highlightedRow is null)
        {
            Motion.FadeTo(highlight, 0f, MotionCurve.Snap, () => list.Children.Remove(highlight));
        }
        else if (previous is null)
        {
            Motion.FadeUp(highlight, MotionCurve.Snap);
        }
        else if (previous != row)
        {
            Motion.SlideFrom(highlight, 0, (previous.Value - row) * rowHeight, MotionCurve.Snap);
        }

        return highlight;
    }

    /// <summary>
    /// 选中的那一行挪了、没了：别的行跟着高亮一起滑过去，新来的淡进来，没了的在原处淡掉（mac 那一列的动画绑在选中上，snap）。
    /// </summary>
    private void SlideRows(List<PortListener> before, StackPanel rows, Grid list)
    {
        var height = HomeDetail.RowHeight(HomeDetailKind.Ports);
        for (var index = 0; index < _listeners.Count; index++)
        {
            var row = (FrameworkElement)rows.Children[index];
            var was = before.FindIndex(item => item.Pid == _listeners[index].Pid);
            if (was < 0)
            {
                Motion.FadeUp(row, MotionCurve.Snap);
            }
            else if (was != index)
            {
                Motion.SlideFrom(row, 0, (was - index) * height, MotionCurve.Snap);
            }
        }

        // 原处已经在列表外面的不画，同高亮
        for (var index = 0; index < Math.Min(before.Count, _listeners.Count); index++)
        {
            if (_listeners.Any(item => item.Pid == before[index].Pid))
            {
                continue;
            }

            var gone = PortRow(before[index], index);
            gone.IsHitTestVisible = false;
            gone.VerticalAlignment = VerticalAlignment.Top;
            gone.Margin = new Thickness(0, index * height, 0, 0);
            AutomationProperties.SetAccessibilityView(gone, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            list.Children.Add(gone);
            Motion.FadeTo(gone, 0f, MotionCurve.Snap, () => list.Children.Remove(gone));
        }
    }

    private Grid DetailHeader(HomeDetailKind kind)
    {
        var header = new Grid
        {
            Height = HomeDetail.HeaderHeight,
            Padding = new Thickness(10, 0, 10, 0),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 128, 128, 128)),
            BorderThickness = new Thickness(0, 0, 0, 1),
        };
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var back = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.ChevronLeft, FontSize = 12, Foreground = Theme.SecondaryText() },
            // mac 22 × 22 的「‹」
            Width = 22,
            Height = 22,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
            AllowFocusOnInteraction = false,
            IsTabStop = false,
        };
        Flatten(back);
        back.Click += (_, _) => CloseDetail();
        ToolTipService.SetToolTip(back, T("返回（Esc）"));
        AutomationProperties.SetName(back, T("返回"));
        line.Children.Add(back);
        var title = new TextBlock
        {
            Text = HomeDetail.Title(kind),
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetHeadingLevel(title, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        line.Children.Add(title);
        header.Children.Add(line);
        return header;
    }

    /// <summary>选中的高亮的底（同格子的选中底）；行自己是透明底（点得到）。</summary>
    private static Brush RowBackground(bool selected)
        => selected ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 128, 128, 128)) : new SolidColorBrush(Colors.Transparent);

    /// <summary>行上点到的是按钮（端口胶囊、结束）：那是按钮自己的事，不算点这一行（同 SettingsUi.Card）。</summary>
    private static bool FromControl(TappedRoutedEventArgs e, DependencyObject row)
    {
        for (var node = e.OriginalSource as DependencyObject; node is not null && !ReferenceEquals(node, row); node = VisualTreeHelper.GetParent(node))
        {
            if (node is Control)
            {
                return true;
            }
        }

        return false;
    }

    private static string PidLine(PortOwner owner)
        => owner.MemoryBytes > 0 ? $"PID {owner.Pid} · {LauncherText.Memory(owner.MemoryBytes)}" : $"PID {owner.Pid}";

    /// <summary>端口那一页的一行：名字、PID · 内存，一排端口胶囊（点了拷贝），行尾「结束」或「系统服务」。点一行选中它。</summary>
    private Grid PortRow(PortListener listener, int index)
    {
        var owner = listener.Owner;
        var row = new Grid
        {
            Height = HomeDetail.PortRowHeight,
            Padding = new Thickness(6, 0, 6, 0),
            ColumnSpacing = 10,
            // 选中的底是整列底下那一块（Highlight），行自己透明（点得到）
            Background = RowBackground(false),
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        name.Children.Add(new TextBlock
        {
            Text = owner.Label,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            MaxWidth = 300,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        name.Children.Add(_pidLines[owner.Pid] = new TextBlock
        {
            Text = PidLine(owner),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        text.Children.Add(name);
        if (owner.Directory is { } directory)
        {
            // 项目目录（mac 10 号 secondary、中间截断；TextBlock 只能截尾巴，先按字数从中间截一刀）
            var folder = new TextBlock
            {
                Text = LauncherText.MiddleEllipsis(directory, 56),
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            ToolTipService.SetToolTip(folder, directory);
            text.Children.Add(folder);
        }

        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        // ponytail: 一行放 8 个胶囊（一个进程听十几个端口的少见），多的在悬停提示里
        foreach (var port in listener.Ports.Take(8))
        {
            chips.Children.Add(PortChip(port));
        }

        text.Children.Add(chips);
        row.Children.Add(text);
        FrameworkElement trailing = owner.Service
            ? new TextBlock
            {
                Text = T("系统服务"),
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Foreground = Theme.TertiaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            }
            : EndButton(listener);
        Grid.SetColumn(trailing, 1);
        row.Children.Add(trailing);
        row.Tapped += (_, e) =>
        {
            if (!FromControl(e, row))
            {
                SelectDetail(index);
            }
        };
        ToolTipService.SetToolTip(row, string.Join("  ", listener.Ports.Select(port => ":" + port)));
        AutomationProperties.SetName(row, owner.Label);
        return row;
    }

    /// <summary>一个端口胶囊：「:3000」等宽字、浅底，点了拷贝「localhost:3000」。</summary>
    private Button PortChip(int port)
    {
        var address = HomeDetail.Address(port);
        var chip = new Button
        {
            Content = new TextBlock
            {
                Text = ":" + port,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = Theme.FontSize("Kitty.FontSize.Code"),
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            },
            Padding = new Thickness(6, 0, 6, 1),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(0),
            AllowFocusOnInteraction = false,
            IsTabStop = false,
        };
        Flatten(chip);
        var fill = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 128, 128, 128));
        chip.Resources["ButtonBackground"] = fill;
        chip.Background = fill;
        chip.Click += (_, _) => Copy(address);
        ToolTipService.SetToolTip(chip, T("拷贝 {0}", address));
        AutomationProperties.SetName(chip, T("拷贝 {0}", address));
        return chip;
    }

    /// <summary>行尾「结束」：平时次要色字；强制的是危险色字；上了膛是危险色底的「再点一次…」（危险色只给强制和上了膛的那一下，同 mac）。</summary>
    private Button EndButton(PortListener listener)
    {
        var pid = listener.Pid;
        var armed = _ending.Armed == pid;
        var force = _ending.Stubborn.Contains(pid);
        var title = HomeDetail.EndTitle(listener.Owner.HasWindow, force, armed);
        var danger = Theme.Brush("Kitty.Danger", Theme.Argb(255, 196, 43, 28));
        var face = new Grid();
        if (armed || _armedBefore == pid)
        {
            // 红胶囊单独一块，垫在字下面：上膛弹出来，退膛（3 秒没点、点了第二下）缩回去淡掉，字不跟着缩
            // （mac EndButton 的 .scale(0.8) + .opacity，pop）
            var capsule = new Border { CornerRadius = new CornerRadius(11), Background = danger };
            face.Children.Add(capsule);
            if (!armed)
            {
                capsule.Loaded += (_, _) => Motion.ShrinkOut(
                    capsule, 0.8f, () => face.Children.Remove(capsule), anchorX: 0.5, spring: MotionCurves.Of(MotionCurve.Pop));
            }
            else if (_armedBefore != pid)
            {
                Motion.Grow(capsule, 0.8f);
            }
        }

        face.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            FontWeight = armed ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
            Foreground = armed ? Theme.Brush("Kitty.OnDanger", Theme.Argb(255, 255, 255, 255)) : force ? danger : Theme.SecondaryText(),
            Margin = new Thickness(armed ? 8 : 4, 3, armed ? 8 : 4, 3),
        });
        var button = new Button
        {
            Content = face,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            AllowFocusOnInteraction = false,
            IsTabStop = false,
        };
        Flatten(button);
        button.Click += (_, _) => End(listener);
        AutomationProperties.SetName(button, title);
        return button;
    }

    /// <summary>IP 那一页的一行：地址（能拷贝的用等宽字）、哪块网卡 / 外网，行尾一个拷贝符号；点一下选中并拷贝。</summary>
    private Grid AddressRow(LauncherItem address, int index)
    {
        var copyable = address.Payload is not null;
        var row = new Grid
        {
            Height = HomeDetail.AddressRowHeight,
            Padding = new Thickness(6, 0, 6, 0),
            ColumnSpacing = 10,
            // 选中的底是整列底下那一块（Highlight），行自己透明（点得到）
            Background = RowBackground(false),
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock
        {
            Text = address.Title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        if (copyable)
        {
            title.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        }

        text.Children.Add(title);
        text.Children.Add(new TextBlock
        {
            Text = address.Subtitle,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        row.Children.Add(text);
        if (copyable)
        {
            var icon = new FontIcon
            {
                Glyph = Glyphs.Copy,
                FontSize = 12,
                Foreground = Theme.TertiaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(icon, 1);
            row.Children.Add(icon);
        }

        row.Tapped += (_, _) =>
        {
            _detailSelection = index;
            if (address.Payload is { } payload)
            {
                Copy(payload);
            }
            else
            {
                Render();
            }
        };
        AutomationProperties.SetName(row, $"{address.Title}，{address.Subtitle}");
        return row;
    }

    /// <summary>底栏（留白、间距同格子页的 Bar）：左边「已复制」，右边能点的「拷贝 Enter」「结束 Delete」（端口那一页、选中的不是系统服务）、「返回 Esc」。</summary>
    private Grid DetailBar(HomeDetailKind kind)
    {
        var bar = new Grid
        {
            Height = HomeLayout.BarHeight,
            Padding = new Thickness(16, 0, 12, 0),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 128, 128, 128)),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (_detailNotice is { } notice)
        {
            _detailNoticeView = BarNotice.Create(notice);
            bar.Children.Add(_detailNoticeView);
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        if (_detailSelection is { } index && index < DetailRowCount)
        {
            actions.Children.Add(DetailBarButton(T("拷贝"), "Enter", CopySelected));
            if (kind == HomeDetailKind.Ports && _listeners[index] is { Owner.Service: false } listener)
            {
                var armed = _ending.Armed == listener.Pid;
                actions.Children.Add(DetailBarButton(T("结束"), "Delete", () => End(listener),
                    danger: armed || _ending.Stubborn.Contains(listener.Pid), filled: armed));
            }
        }

        actions.Children.Add(DetailBarButton(T("返回"), "Esc", CloseDetail));
        Grid.SetColumn(actions, 1);
        bar.Children.Add(actions);
        return bar;
    }

    /// <summary>底栏一个能点的动作（同格子页底栏的样子，点了不收面板）：字 + 键帽；danger 字用危险色，filled 键帽是危险色底。</summary>
    private Button DetailBarButton(string title, string key, Action run, bool danger = false, bool filled = false)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var text = new TextBlock
        {
            Text = title,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (danger)
        {
            text.Foreground = Theme.Brush("Kitty.Danger", Theme.Argb(255, 196, 43, 28));
        }

        content.Children.Add(text);
        var cap = KeyCap.Create(key, danger: filled);
        AutomationProperties.SetAccessibilityView(cap, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        content.Children.Add(cap);
        var button = new Button
        {
            Padding = new Thickness(4, 2, 4, 2),
            MinHeight = 0,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
            AllowFocusOnInteraction = false,
            IsTabStop = false,
        };
        Flatten(button);
        button.Content = content;
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => run();
        return button;
    }
}
