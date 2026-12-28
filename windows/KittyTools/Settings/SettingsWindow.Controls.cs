using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private static string SectionTitle(ArchiveSection section) => section switch
    {
        ArchiveSection.Preferences => T("设置"),
        ArchiveSection.Hotkeys => T("快捷键"),
        ArchiveSection.Services => T("翻译服务"),
        ArchiveSection.Engines => T("网页搜索与快捷链接"),
        ArchiveSection.Clips => T("片段与收藏"),
        ArchiveSection.Notes => T("便签"),
        _ => T("生词本"),
    };

    private Button AddSubpageRow(string title, string detail, Action open, SettingsSummary.RowValue? value = null, (string Family, string Glyph)? look = null)
    {
        var sub = SettingsIndex.Subpages.FirstOrDefault(subpage => subpage.Page == _currentPage && SettingsIndex.SubpageTitle(subpage.Page, subpage.Name) == title);
        var fresh = sub is not null && PlaceIsNew(_currentPage, sub.Name);
        var (family, glyph) = look ?? (sub is not null ? SubpageLook(sub.Page, sub.Name) : (FamilyForPage(_currentPage), Glyphs.ChevronRight));
        var button = SettingsUi.PushRow(title, detail, value?.Text, value?.Problem == true, open, fresh ? WhatsNew.Label : null,
            leading: PushTile(family, glyph));
        _content.Children.Add(button);
        return button;
    }

    private (Action<string> Rename, TextBlock Status) AddDetailHeader(string backTitle, string title, FrameworkElement? icon = null, FrameworkElement? trailing = null)
    {
        SetBack(backTitle, T("返回{0}", backTitle), () => GoBack());
        var line = SettingsUi.PageLine(title, string.Empty, icon: icon, trailing: trailing, maxLines: 2);
        AddHeader(line.View);
        _titleOverride = title;
        return (name =>
        {
            line.Rename(name);
            _titleOverride = name;
            UpdateTitle();
        }, line.Text);
    }

    private static Border GuideCode(string text) => new()
    {
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(10),
        Background = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)),
        Child = new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            LineHeight = 18,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        },
    };

    private ListView ReorderableList(IReadOnlyList<Border> rows, string name, Action<IReadOnlyList<int>>? moved)
    {
        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.None,
            CanDragItems = moved is not null,
            CanReorderItems = moved is not null,
            AllowDrop = moved is not null,
            Padding = new Thickness(0),
        };
        ScrollViewer.SetVerticalScrollMode(list, ScrollMode.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var clear = new SolidColorBrush(Colors.Transparent);
        foreach (var key in new[]
                 {
                     "ListViewItemBackgroundPointerOver", "ListViewItemBackgroundPressed", "ListViewItemBackgroundSelected",
                     "ListViewItemBackgroundSelectedPointerOver", "ListViewItemBackgroundSelectedPressed",
                 })
        {
            list.Resources[key] = clear;
        }

        AutomationProperties.SetName(list, name);
        var focus = _listFocus is { } wanted && wanted.Name == name ? Math.Clamp(wanted.Index, 0, Math.Max(0, rows.Count - 1)) : -1;
        if (focus >= 0)
        {
            _listFocus = null;
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var position = index;
            var item = new ListViewItem
            {
                Content = row,
                Tag = index,
                Padding = new Thickness(0),
                MinHeight = 0,
                CornerRadius = new CornerRadius(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            item.GotFocus += (_, _) => PickListRow(name, row);
            item.RightTapped += (_, _) => PickListRow(name, row);
            AutomationProperties.SetName(item, AutomationProperties.GetName(row));
            item.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, item) && _recordingAction is null &&
                    ListKey(e.Key, IsDown(VirtualKey.Menu), row, name, position))
                {
                    e.Handled = true;
                }
            }), handledEventsToo: true);
            if (index == focus)
            {
                void Focus(object sender, RoutedEventArgs args)
                {
                    item.Loaded -= Focus;
                    item.Focus(FocusState.Keyboard);
                }

                item.Loaded += Focus;
            }

            list.Items.Add(item);
        }

        SettingsUi.JoinRows(rows);
        list.DragItemsCompleted += (_, _) =>
        {
            var order = list.Items.OfType<ListViewItem>().Select(item => item.Tag is int index ? index : -1).ToList();
            if (moved is not null && order.All(index => index >= 0) && !order.SequenceEqual(Enumerable.Range(0, order.Count)))
            {
                moved(order);
            }
        };
        return list;
    }

    private Dictionary<string, Border> _listPicked => _page.ListPicked;

    private Dictionary<string, Button> _listRemove => _page.ListRemove;

    private void PickListRow(string name, Border row)
    {
        if (_listPicked.TryGetValue(name, out var old))
        {
            ShowPicked(old, false);
        }

        _listPicked[name] = row;
        ShowPicked(row, true);
        if (_listRemove.TryGetValue(name, out var minus))
        {
            minus.IsEnabled = true;
        }
    }

    private const string PickedMarkName = "KittyListPicked";

    private static void AddPickedMark(Border row)
    {
        if (row.Child is Grid grid)
        {
            grid.Children.Insert(0, new Border
            {
                Name = PickedMarkName,
                Margin = new Thickness(-8, 0, -8, 0),
                CornerRadius = new CornerRadius(5),
                Background = Theme.Brush("Kitty.Accent", Theme.AccentColor),
                Opacity = 0.2,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            });
        }
    }

    private static void ShowPicked(Border row, bool picked)
    {
        if (row.Child is Grid grid && grid.Children.OfType<Border>().FirstOrDefault(child => child.Name == PickedMarkName) is { } mark)
        {
            mark.Visibility = picked ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private FrameworkElement ListEditBar(string list, Button add, string? removeTitle = null)
    {
        _listPicked.Remove(list);
        _listRemove.Remove(list);
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        Cell(add, Glyphs.Add);
        bar.Children.Add(add);
        if (removeTitle is null)
        {
            return bar;
        }

        var minus = new Button { IsEnabled = false };
        Cell(minus, Glyphs.Remove);
        AutomationProperties.SetName(minus, removeTitle);
        ToolTipService.SetToolTip(minus, removeTitle);
        minus.Click += (_, _) =>
        {
            if (_listPicked.TryGetValue(list, out var row))
            {
                SettingsUi.RunAction(row, T("删除"));
            }
        };
        _listRemove[list] = minus;
        bar.Children.Add(new Border
        {
            Width = 1,
            Height = 14,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
        });
        bar.Children.Add(minus);
        return bar;

        static void Cell(Button button, string glyph)
        {
            button.Content = new FontIcon { Glyph = glyph, FontSize = 12 };
            button.Width = 24;
            button.Height = 20;
            button.MinWidth = 0;
            button.MinHeight = 0;
            button.Padding = new Thickness(0);
            button.BorderThickness = new Thickness(0);
            button.CornerRadius = new CornerRadius(4);
            button.VerticalAlignment = VerticalAlignment.Center;
            SettingsUi.Plain(button);
        }
    }

    private (string Name, int Index)? _listFocus;

    private bool ListKey(VirtualKey key, bool alt, Border row, string name, int position)
    {
        bool Remember(int index)
        {
            _listFocus = (name, index);
            return true;
        }

        return key switch
        {
            VirtualKey.Enter when !alt => SettingsUi.Open(row),
            VirtualKey.Delete when !alt => Remember(position) && SettingsUi.RunAction(row, T("删除")),
            VirtualKey.Up when alt => Remember(position - 1) && SettingsUi.RunAction(row, T("上移")),
            VirtualKey.Down when alt => Remember(position + 1) && SettingsUi.RunAction(row, T("下移")),
            _ => false,
        };
    }

    private void AddMicrophoneDeviceRow()
    {
        var saved = SettingsService.Current.RecordMicrophoneDevice;
        var ids = new List<string?> { null };
        var names = new List<string> { T("跟随系统输入") };
        if (!string.IsNullOrEmpty(saved))
        {
            ids.Add(saved);
            names.Add(T("选过的麦克风（没接着）"));
        }

        var combo = SettingsUi.Combo(names.ToArray(), ids.Count - 1, _ => { }, T("录屏和录音用的麦克风"));
        var filling = true;
        combo.SelectionChanged += (_, _) =>
        {
            if (filling || combo.SelectedIndex < 0 || combo.SelectedIndex >= ids.Count)
            {
                return;
            }

            SettingsService.Current.RecordMicrophoneDevice = ids[combo.SelectedIndex];
            SettingsService.Save();
        };
        _content.Children.Add(Anchor("record.microphoneDevice", SettingsUi.Card(T("录哪个麦克风"), T("录屏和录音共用"), combo,
            info: T("选的那个没接着时，这次用系统默认的输入，开录时会提示一句。录音时控制条上写着用的是哪一个。"))));
        _ = FillAsync();

        var queue = DispatcherQueue;
        var refill = queue.CreateTimer();
        refill.Interval = TimeSpan.FromMilliseconds(300);
        refill.IsRepeating = false;
        void Refill(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args) => _ = FillAsync();
        refill.Tick += Refill;
        var watcher = AudioDevices.Watch(() => queue.TryEnqueue(() =>
        {
            refill.Stop();
            refill.Start();
        }));
        _pageStops.Add(() =>
        {
            refill.Stop();
            refill.Tick -= Refill;
            AudioDevices.StopWatching(watcher);
        });

        async Task FillAsync()
        {
            filling = true;
            saved = SettingsService.Current.RecordMicrophoneDevice;
            var devices = await AudioDevices.MicrophonesAsync();
            ids.RemoveRange(1, ids.Count - 1);
            names.RemoveRange(1, names.Count - 1);
            foreach (var (id, name) in devices)
            {
                ids.Add(id);
                names.Add(name);
            }

            if (!string.IsNullOrEmpty(saved) && !AudioEndpoints.IsPresent(saved, devices.Select(device => device.Id)))
            {
                ids.Add(saved);
                names.Add(T("选过的麦克风（没接着）"));
            }

            combo.Items.Clear();
            foreach (var name in names)
            {
                combo.Items.Add(name);
            }

            combo.SelectedIndex = Math.Max(0, ids.FindIndex(id => string.Equals(id, saved, StringComparison.OrdinalIgnoreCase)));
            filling = false;
        }
    }

    private Border AddHideDesktopIconsToggle(string id)
        => Anchor(id, AddToggle(T("截图、录屏时隐藏桌面图标"), string.Empty,
            SettingsService.Current.CaptureHideDesktopIcons,
            value =>
            {
                SettingsService.Current.CaptureHideDesktopIcons = value;
                SettingsService.Save();
            }, T("截的那一下、录的整段藏起桌面上的图标，完了自己显示回来；桌面本身照常。截图的「框选与截取」和录制的「高级」里是同一个开关。")));

    private Border AddPanelPositionRow(string title, string current, Action<string> store, string? info = null)
    {
        var positions = new[] { "top", "mouse", "last" };
        var captions = new[] { T("每次都在屏幕上方正中"), T("出现在指针旁边"), T("拖到哪，下次还在哪") };
        return AddCard(Thumbnails.Row(title, index => captions[index],
            info ?? T("屏幕上方是鼠标所在屏幕的上方正中，跟随鼠标是光标旁边，上次位置是上次拖到的地方。"),
            new[] { T("屏幕上方"), T("跟随鼠标"), T("上次位置") },
            index => Thumbnails.PanelPosition(positions[index]),
            Math.Max(0, Array.IndexOf(positions, current)),
            index =>
            {
                store(positions[index]);
                SettingsService.Save();
            }));
    }

    private Border AddPanelSizeCard(Func<bool> customized, Action reset, string? subtitle = null, string? info = null)
    {
        subtitle ??= T("拖面板的边改大小");
        info ??= T("拖左右两边改宽度，拖下边改最多显示几行。");
        var button = new Button { Content = T("恢复默认大小"), IsEnabled = customized() };
        AutomationProperties.SetName(button, T("恢复默认大小"));
        button.Click += (_, _) =>
        {
            reset();
            SettingsService.Save();
            button.IsEnabled = false;
        };
        return AddCard(SettingsUi.Card(T("面板大小"), subtitle, button, info: info));
    }

    private Border AddCombo(
        string title, string subtitle, string[] items, int selected, Action<int> changed, string? info = null)
        => AddCard(SettingsUi.Card(title, subtitle, SettingsUi.Combo(items, selected, changed, title), info: info));

    private Border AddSegmented(
        string title, string subtitle, string[] items, int selected, Action<int> changed, string? info = null)
        => AddCard(SettingsUi.Card(title, subtitle, SettingsUi.Segmented(items, selected, changed, title), info: info));

    private Border AddCard(Border card)
    {
        _content.Children.Add(card);
        return card;
    }

    private static ImageSource IconSource(byte[] bytes)
    {
        var image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        _ = SetImageAsync(image, bytes);
        return image;
    }

    private static async Task SetImageAsync(Microsoft.UI.Xaml.Media.Imaging.BitmapImage image, byte[] bytes)
    {
        try
        {
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            await image.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.icon-load-failed {ex.GetType().Name}");
        }
    }
}
