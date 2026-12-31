// 「管理收藏夹」里的那张列表（mac Dialogs.swift ManageGroupsDialog 上半块）：一行 28——文件夹图标、名字、条数、行尾「−」，超过 6.5 行在里面滚。
// 焦点一直在对话框下面「新建收藏夹」那个输入框里：↑↓ 选、Enter 改名、Ctrl+Delete 删、Ctrl+Z 撤销由对话框转过来。
// 鼠标：单击选中、双击就地改名、右键有改名 / 上移 / 下移 / 删除、按住拖着排序（拖着的那行跟手，它经过的让一格）。
// 选中换了只换底色；收藏夹变了（新建、删、改名、换位置、撤销）才照仓库重摆。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;

namespace KittyTools;

/// <summary>管理收藏夹对话框要的操作（面板实现，写库、刷新列表、底栏提示）。返回 string 的是「不能用的原因」，null = 成了。</summary>
internal sealed record ClipGroupsModel(
    Func<IReadOnlyList<(string Id, string Name, int Count)>> Groups,
    Func<string, string?> Create,
    Func<string, string, string?> Rename,
    Action<string, string> Delete,
    Action<string, int> Move,
    Func<bool> CanUndo,
    Action Undo);

internal sealed partial class ClipGroupList : Grid
{
    private readonly ClipGroupsModel _model;

    /// <summary>名字不能用的原因写到输入框下面那一行（null = 收起来）。</summary>
    private readonly Action<string?> _error;

    /// <summary>做完一件事，焦点回到下面的输入框。</summary>
    private readonly Action _focusInput;

    /// <summary>列表变高变矮带不带动画：卡片样式的面板跟着卡变高，逐帧改窗口大小会抖，不带。</summary>
    private readonly bool _animatesHeight;

    private readonly StackPanel _list = new();

    /// <summary>正在淡出的那几行（垫在列表底下）。</summary>
    private readonly Canvas _gone = new() { IsHitTestVisible = false };
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _empty;
    private readonly List<Grid> _rows = new();
    private IReadOnlyList<(string Id, string Name, int Count)> _groups = Array.Empty<(string, string, int)>();
    private int _selected;

    /// <summary>正在就地改名的那个收藏夹。</summary>
    private string? _renaming;

    /// <summary>按着的那一行：从第几行起、按下时指针在列表里的高度、走了多远、动起来没有（挪过 4 才算拖）。</summary>
    private (int From, double Start, double Delta, bool Moving)? _drag;

    public ClipGroupList(ClipGroupsModel model, Action<string?> error, Action focusInput, bool animatesHeight)
    {
        _model = model;
        _error = error;
        _focusInput = focusInput;
        _animatesHeight = animatesHeight;
        _empty = new TextBlock
        {
            Text = T("还没有收藏夹。放进收藏夹的条目都算收藏，不会被清理"),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        };
        // 卡片左右内边距 14：滚动条撑到卡边上
        var content = new Grid();
        content.Children.Add(_gone);
        content.Children.Add(_list);
        _scroll = EdgeScroll.ToRightEdge(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsTabStop = false }, 14);
        Children.Add(_empty);
        Children.Add(_scroll);
        // 按下记在行上，后面几样挂在整张列表上：甩得快、指针先到了别的行也接得住
        _list.PointerMoved += (_, args) => Drag(args);
        _list.PointerReleased += (_, args) => Release(args);
        _list.PointerCanceled += (_, _) => CancelDrag();
        _list.PointerCaptureLost += (_, _) => CancelDrag();
        Refresh(animated: false);
    }

    /// <summary>↑↓：到头从另一头接着来（mac moveSelection）。</summary>
    public void MoveSelection(int offset)
    {
        if (_groups.Count == 0)
        {
            return;
        }

        Select((_selected + offset + _groups.Count) % _groups.Count);
        // 焦点在输入框里：读屏开着时说出这一行
        ScreenReader.AnnounceSettled(this, () => _selected < _groups.Count ? T("{0}，{1} 条", _groups[_selected].Name, _groups[_selected].Count) : string.Empty);
    }

    /// <summary>新建一个：成了就选中它（排在最后）、返回 true；不成把原因写在输入框下面。</summary>
    public bool Create(string name)
    {
        var problem = _model.Create(name);
        _error(problem);
        if (problem is not null)
        {
            return false;
        }

        _selected = int.MaxValue;
        Refresh(animated: true);
        if (_rows.Count > 0)
        {
            Motion.SettleIn(_rows[^1]);
        }

        return true;
    }

    public void DeleteSelected() => Delete(_selected);

    /// <summary>正在某一行里改名。</summary>
    public bool IsRenaming => _renaming is not null;

    public void Undo()
    {
        _model.Undo();
        Refresh(animated: true);
    }

    /// <summary>
    /// 收藏夹在别处变了（底栏的「撤销」、别的电脑同步来的）：照仓库重摆，选中的还是原来那个（mac 的列表直接看 store.groups）。
    /// 自己刚改的已经摆好了，不动；正在改名、按着一行时先不摆，做完那一下再看一次。
    /// </summary>
    public void Reload()
    {
        var latest = _model.Groups();
        if (_renaming is not null || _drag is not null || latest.SequenceEqual(_groups))
        {
            return;
        }

        var selected = _selected < _groups.Count ? _groups[_selected].Id : null;
        _selected = Math.Max(0, latest.ToList().FindIndex(group => group.Id == selected));
        Refresh(animated: true);
    }

    /// <summary>选中的那个就地改名：行里换成输入框（Enter 保存、Esc 取消，都不关对话框）。</summary>
    public void StartRename()
    {
        if (_selected >= _groups.Count)
        {
            return;
        }

        _error(null);
        _renaming = _groups[_selected].Id;
        Refresh(animated: false);
    }

    private void EndRename()
    {
        _renaming = null;
        Refresh(animated: false);
        _focusInput();
    }

    private void Select(int index)
    {
        _selected = index;
        // 点了别的行：没存的改名不要了（mac select）
        if (_renaming is not null && _groups[index].Id != _renaming)
        {
            _renaming = null;
            Refresh(animated: false);
            return;
        }

        Paint();
    }

    /// <summary>删掉后选中挪到同一位置的下一个（删的是最后一个就上一个），下面的行收上来。不确认，Ctrl+Z 撤销。</summary>
    private void Delete(int index)
    {
        if (index < 0 || index >= _groups.Count)
        {
            return;
        }

        var (id, name, _) = _groups[index];
        if (_renaming == id)
        {
            _renaming = null;
        }

        _model.Delete(id, name);
        _selected = index;
        var gone = _rows[index];
        Refresh(animated: true);
        // 删掉的那一行在原处淡出，下面的从它上面收过来（mac settle）
        gone.IsHitTestVisible = false;
        gone.Width = _list.ActualWidth;
        Canvas.SetTop(gone, index * ClipGroups.RowHeight);
        SpokenGroup.Silence(gone);
        _gone.Children.Add(gone);
        Motion.FadeTo(gone, 0f, MotionCurve.Settle, () => _gone.Children.Remove(gone));
        for (var at = index; at < _rows.Count; at++)
        {
            SlideRow(at, ClipGroups.RowHeight, MotionCurve.Settle);
        }

        _focusInput();
    }

    /// <summary>照仓库现在的样子重摆。</summary>
    private void Refresh(bool animated)
    {
        _drag = null;
        _groups = _model.Groups();
        _selected = Math.Clamp(_selected, 0, Math.Max(0, _groups.Count - 1));
        _list.Children.Clear();
        _rows.Clear();
        for (var index = 0; index < _groups.Count; index++)
        {
            var row = Row(index);
            _rows.Add(row);
            _list.Children.Add(row);
        }

        _empty.Visibility = _groups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _scroll.Visibility = _groups.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var height = Math.Min(_groups.Count, ClipGroups.VisibleRows) * ClipGroups.RowHeight;
        if (animated && _animatesHeight)
        {
            Motion.HeightFrom(_scroll, _scroll.Height, height, MotionCurve.Settle, keep: true);
        }
        else
        {
            _scroll.Height = height;
        }

        // 新摆的行先排一遍版，选中的那行才滚得过去
        if (XamlRoot is not null)
        {
            UpdateLayout();
        }

        Paint();
    }

    /// <summary>重摆完，第 index 行从离现在 from 远的地方滑到位（重摆时别处可能刚删了收藏夹，没有这一行就不动）。</summary>
    private void SlideRow(int index, double from, MotionCurve curve)
    {
        if (index < _rows.Count)
        {
            Motion.SlideFrom(_rows[index], 0, from, curve);
        }
    }

    /// <summary>选中的那行换底色，露出来（拖着的时候不滚）。</summary>
    private void Paint(bool reveals = true)
    {
        for (var index = 0; index < _rows.Count; index++)
        {
            var on = index == _selected;
            _rows[index].Background = on
                ? Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(18, 0, 0, 0))
                : new SolidColorBrush(Colors.Transparent);
            AutomationProperties.SetItemStatus(_rows[index], on ? T("已选中") : string.Empty);
        }

        if (reveals && XamlRoot is not null && _selected < _rows.Count)
        {
            _rows[_selected].StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        }
    }

    // ---- 一行

    private Grid Row(int index)
    {
        var (id, name, count) = _groups[index];
        var row = new Grid
        {
            Height = ClipGroups.RowHeight,
            Padding = new Thickness(8, 0, 8, 0),
            ColumnSpacing = 8,
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new FontIcon { Glyph = Glyphs.Folder, FontSize = 12, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        AutomationProperties.SetName(row, T("{0}，{1} 条", name, count));
        if (_renaming == id)
        {
            var field = RenameField(id, name);
            SetColumn(field, 1);
            row.Children.Add(field);
            return row;
        }

        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        var title = new TextBlock { Text = name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        SetColumn(title, 1);
        row.Children.Add(title);
        var total = new TextBlock { Text = count.ToString(), FontSize = 11, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(total, FontNumeralAlignment.Tabular);
        SetColumn(total, 2);
        row.Children.Add(total);
        var remove = new Button
        {
            // 颜色写在符号自己身上：按钮悬停时模板会把字色换成普通的
            Content = new FontIcon { Glyph = Glyphs.Remove, FontSize = 11, Foreground = Theme.Brush("Kitty.Danger", Theme.Value(0xFF3B30, 0xFF453A)) },
            Width = 16,
            Height = 16,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(remove, T("删除「{0}」", name));
        ToolTipService.SetToolTip(remove, T("删除（Ctrl+Delete）"));
        remove.Click += (_, _) => Delete(_rows.IndexOf(row));
        // 点「−」不算点了这一行（连点两下也不进改名）
        remove.Tapped += (_, args) => args.Handled = true;
        remove.DoubleTapped += (_, args) => args.Handled = true;
        SetColumn(remove, 3);
        row.Children.Add(remove);

        // 位置现找（_rows.IndexOf）：重摆过以后旧的那一行还会收到没走完的点按，找不到就不理
        row.Tapped += (_, _) =>
        {
            if (_rows.IndexOf(row) is var at && at >= 0)
            {
                Select(at);
                _focusInput();
            }
        };
        row.DoubleTapped += (_, args) =>
        {
            args.Handled = true;
            if (_rows.IndexOf(row) is var at && at >= 0)
            {
                _selected = at;
                StartRename();
            }
        };
        row.RightTapped += (_, args) =>
        {
            args.Handled = true;
            if (_rows.IndexOf(row) is var at && at >= 0)
            {
                RowMenu(at).ShowAt(row, new FlyoutShowOptions { Position = args.GetPosition(row) });
            }
        };
        row.PointerPressed += (_, args) =>
        {
            if (_renaming is null && args.GetCurrentPoint(row).Properties.IsLeftButtonPressed && _rows.IndexOf(row) is var at && at >= 0)
            {
                _drag = (at, args.GetCurrentPoint(_list).Position.Y, 0, false);
            }
        };
        return row;
    }

    /// <summary>行里的改名框（mac GroupNameField compact）：高 22、小圆角、强调色的细线，没有外面那圈光；占位是原来的名字。</summary>
    private FrameworkElement RenameField(string id, string name)
    {
        var box = new TextBox
        {
            Text = name,
            PlaceholderText = name,
            FontSize = 14,
            Height = 22,
            MinHeight = 22,
            Padding = new Thickness(4, 0, 4, 0),
            IsSpellCheckEnabled = false,
        };
        SearchLine.MakePlain(box);
        SearchLine.HideClearButton(box);
        AutomationProperties.SetName(box, T("改名"));
        box.KeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Enter)
            {
                args.Handled = true;
                var problem = _model.Rename(id, box.Text);
                _error(problem);
                if (problem is null)
                {
                    EndRename();
                }
            }
            else if (args.Key == VirtualKey.Escape)
            {
                args.Handled = true;
                EndRename();
            }
        };
        box.Loaded += (_, _) =>
        {
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
        };
        var accent = Theme.AccentColor;
        var frame = new Border
        {
            Child = box,
            Height = 22,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
            BorderBrush = new SolidColorBrush(Theme.Argb(140, accent.R, accent.G, accent.B)),
            BorderThickness = new Thickness(1),
        };
        return ClipDialogHost.WithNameLimit(box, frame);
    }

    /// <summary>右键（mac rowMenu，没有图标）：改名、上移、下移（到头的灰着）｜删除。</summary>
    private MenuFlyout RowMenu(int index)
    {
        void Shift(int offset)
        {
            _model.Move(_groups[index].Id, offset);
            _selected = index + offset;
            Refresh(animated: false);
            // 两行换个位置：各从原来的地方滑过来
            SlideRow(index + offset, -offset * ClipGroups.RowHeight, MotionCurve.Snap);
            SlideRow(index, offset * ClipGroups.RowHeight, MotionCurve.Snap);
            _focusInput();
        }

        var menu = ActionMenu.Build(new[]
        {
            new ActionMenuItem(string.Empty, T("改名"), null, () =>
            {
                _selected = index;
                StartRename();
            }),
            new ActionMenuItem(string.Empty, T("上移"), null, () => Shift(-1), Enabled: index > 0),
            new ActionMenuItem(string.Empty, T("下移"), null, () => Shift(1), Enabled: index < _groups.Count - 1),
        });
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(ActionMenu.Create(new ActionMenuItem(string.Empty, T("删除"), null, () => Delete(index), Danger: true)));
        return menu;
    }

    // ---- 拖动排序

    private void Drag(PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(_list);
        if (_drag is not { } drag || !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        var row = _rows[drag.From];
        var delta = point.Position.Y - drag.Start;
        if (!drag.Moving)
        {
            if (Math.Abs(delta) <= 4 || !_list.CapturePointer(args.Pointer))
            {
                return;
            }

            Canvas.SetZIndex(row, 1);
            _selected = drag.From;
            Paint(reveals: false);
        }

        var was = ClipGroups.DropIndex(drag.From, drag.Delta, _rows.Count);
        var to = ClipGroups.DropIndex(drag.From, delta, _rows.Count);
        _drag = (drag.From, drag.Start, delta, true);
        // 跟手是 track（mac）：头一下从 4 之外滑到手底下，不跳
        Motion.SlideTo(row, 0, delta, MotionCurve.Track);
        if (to != was)
        {
            MakeWay(drag.From, to);
        }
    }

    private void Release(PointerRoutedEventArgs args)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        // 先算拖完了：放开指针引来的「捕获没了」不再当成取消
        _drag = null;
        if (!drag.Moving)
        {
            Reload();
            return;
        }

        _list.ReleasePointerCapture(args.Pointer);
        args.Handled = true;
        var to = ClipGroups.DropIndex(drag.From, drag.Delta, _rows.Count);
        if (to != drag.From)
        {
            _model.Move(_groups[drag.From].Id, to - drag.From);
        }

        _selected = to;
        var at = Motion.SlidY(_rows[drag.From]);
        Refresh(animated: false);
        // 松手的那一行从它这时摆着的地方滑到落点；让位的那几行本来就在新位置上
        SlideRow(to, at - (to - drag.From) * ClipGroups.RowHeight, MotionCurve.Snap);
        _focusInput();
    }

    /// <summary>拖到一半被打断（窗口没了焦点、触屏改成滚动）：全放回原位。</summary>
    private void CancelDrag()
    {
        if (_drag is not { } drag)
        {
            return;
        }

        _drag = null;
        if (drag.Moving)
        {
            Canvas.SetZIndex(_rows[drag.From], 0);
            Motion.SlideTo(_rows[drag.From], 0, 0, MotionCurve.Snap);
            MakeWay(drag.From, drag.From);
        }

        Reload();
    }

    private void MakeWay(int from, int to)
    {
        for (var index = 0; index < _rows.Count; index++)
        {
            if (index != from)
            {
                Motion.SlideTo(_rows[index], 0, ClipGroups.MakeWay(index, from, to), MotionCurve.Snap);
            }
        }
    }
}
