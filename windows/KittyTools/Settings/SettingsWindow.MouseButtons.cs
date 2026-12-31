// 设置 › 快捷键「鼠标按键」一节（PLAN-v56，照 mac Settings/MouseButtonsSection.swift，issue #92；规则在 Core MouseButtons.cs，接键、做那一下在
// Shell/MouseHook.cs、MouseButtonsHost.cs）：一行一颗键，右边弹出菜单选做什么——快捷键页那几节动作（别处新加的全局动作自动出现）、
// 「系统」（发送快捷键和几个系统动作）、启动器命令；选了「发送快捷键」菜单左边出一个录制框。
// - 中键、侧键 4、侧键 5 三行一直在；带 Ctrl、Alt、Shift、Win 的点「添加别的键…」后在这扇窗口里按一下：按的是已经有的那一行就描一圈，
//   没有的多出一行、选了做什么才写进设置；键盘按键（鼠标驱动把那颗键改成了键盘组合）说一句去上面录。
// - 两种录都用快捷键页那一套 _recordingAction（前缀 mouse:）：全局热键和鼠标键停着，设置窗失去前台就停，这一页不重建。
// - 不带修饰键的中键设了东西，那一行下面提醒一句；钩子装不上、别的改鼠标按键的工具在运行时最上面一行橙字。
// 文件末尾 AddMouseButtonsRow：平滑滚动页上指到这一节的「鼠标按键 ›」（可发现性）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private const string MousePrefix = "mouse:";

    /// <summary>「添加别的键…」正等着按一下鼠标键。</summary>
    private const string MouseAdd = MousePrefix + "add";

    /// <summary>在录一颗键发送的快捷键（后面接键的写法「4」「3.2」）。</summary>
    private const string MouseKeysPrefix = MousePrefix + "keys:";

    private static readonly MouseButton PlainMiddle = new(MouseButton.Middle);

    /// <summary>「添加别的键…」那一行里换来换去的几样。</summary>
    private sealed record MouseAddParts(Control Add, TextBlock Prompt, Control Cancel, TextBlock Message);

    private readonly Dictionary<MouseButton, (Border Row, DropDownButton Picker)> _mouseRows = new();
    private MouseAddParts? _mouseAdd;

    /// <summary>刚按出来、还没选做什么的那颗键（选了才写进设置）。</summary>
    private MouseButton? _mousePending;

    private Border? _mouseWarning;
    private TextBlock? _mouseWarningText;
    private bool _mouseButtonsHooked;

    private static bool IsMouse(string action) => action.StartsWith(MousePrefix, StringComparison.Ordinal);

    private void BuildMouseButtons()
    {
        if (!_mouseButtonsHooked)
        {
            // 钩子装没装上、从别处切回来时别的工具开没开：橙字跟上，不重建页；脚本在后台读完了，设成脚本命令的那几行名字跟上
            _mouseButtonsHooked = true;
            MouseButtonsHost.Changed += RefreshMouseWarning;
            ScriptLibrary.Changed += LabelMousePickers;
            void Came(object sender, WindowActivatedEventArgs args)
            {
                if (args.WindowActivationState != WindowActivationState.Deactivated)
                {
                    RefreshMouseWarning();
                }
            }

            Activated += Came;
            _releases.Add(() =>
            {
                MouseButtonsHost.Changed -= RefreshMouseWarning;
                ScriptLibrary.Changed -= LabelMousePickers;
                Activated -= Came;
            });
        }

        _content.Children.Add(Anchor("hotkeys.mouse", (FrameworkElement)SettingsUi.Section(T("鼠标按键"), null,
            T("给中键、侧键设一个动作，按一下就做，键盘快捷键照样能用；也能发一个快捷键给前台的应用（比如 Ctrl+W 关掉标签页），或者做系统动作。系统自己占着的组合（比如 Win+D）录不到，用菜单里「系统」那几个。设了的键在所有应用里都归 Kitty；要在某个应用里保持原样，把它加进下面的「在这些应用里停用」。左右键不能设。以管理员身份运行的应用在前台时不响应：系统不让普通程序碰它的输入。"))));
        _mouseWarningText = new TextBlock { FontSize = 12, Foreground = Theme.Caution(), TextWrapping = TextWrapping.Wrap };
        _mouseWarning = SettingsUi.Row(_mouseWarningText);
        _content.Children.Add(_mouseWarning);
        RefreshMouseWarning();

        _mouseRows.Clear();
        var bindings = MouseButtonsHost.Bindings;
        foreach (var button in MouseButtonRules.Rows(bindings.Buttons, _mousePending))
        {
            _content.Children.Add(MouseRow(button, bindings[button]));
        }

        _content.Children.Add(MouseAddRow());
        if (Features.IsOn(Feature.Launcher) && !ScriptLibrary.IsLoaded)
        {
            // 启动器还没打开过、脚本还没读过：菜单里没有脚本命令、设着的显示「现在用不了」（同 mac）
            ScriptLibrary.Refresh();
        }
    }

    private void LabelMousePickers()
    {
        if (_currentPage != "hotkeys")
        {
            return;
        }

        var bindings = MouseButtonsHost.Bindings;
        foreach (var (button, row) in _mouseRows)
        {
            LabelMousePicker(row.Picker, button, bindings[button]);
        }
    }

    /// <summary>最上面那一行橙字（mac 出现时、设置窗当 key 时现读）；没有要说的整行收起。</summary>
    private void RefreshMouseWarning()
    {
        if (_currentPage != "hotkeys" || _mouseWarning is not { } row || _mouseWarningText is not { } label)
        {
            return;
        }

        var text = MouseButtonRules.Warning(MouseButtonsHost.Status == MouseButtonsHost.HookStatus.Failed,
            SmoothScrollHost.RunningOtherTools(MouseButtonRules.OtherTools), MouseButtonsHost.Bindings.Buttons.Count > 0);
        label.Text = text ?? string.Empty;
        row.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---- 一颗键一行

    private Border MouseRow(MouseButton button, MouseTarget? target)
    {
        var name = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(SettingsUi.KeyCaps(button.Display));
        if (button == PlainMiddle && target is not null)
        {
            name.Children.Add(new TextBlock
            {
                Text = T("中键原来在浏览器里开新标签、在一些应用里按住平移；要保留的应用加进下面的「在这些应用里停用」"),
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        if (target is { Kind: MouseTargetKind.Keys })
        {
            controls.Children.Add(MouseKeysRecorder(button));
        }

        var picker = MousePicker(button, target);
        controls.Children.Add(picker);

        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(name);
        Grid.SetColumn(controls, 1);
        row.Children.Add(controls);
        var card = SettingsUi.Row(row);
        _mouseRows[button] = (card, picker);
        return card;
    }

    /// <summary>「做什么」弹出菜单（mac TargetMenuItems）。打开时才排：几十个动作和命令，每一行都先排好这一页要多建几百项。</summary>
    private DropDownButton MousePicker(MouseButton button, MouseTarget? target)
    {
        var picker = new DropDownButton { VerticalAlignment = VerticalAlignment.Center };
        LabelMousePicker(picker, button, target);
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
        menu.Opening += (_, _) => FillMouseMenu(menu, button);
        picker.Flyout = menu;
        return picker;
    }

    private static void LabelMousePicker(DropDownButton picker, MouseButton button, MouseTarget? target)
    {
        var chosen = target is { } set ? MouseTargetText(set) : T("不设");
        picker.Content = new TextBlock { Text = chosen, MaxWidth = 240, TextTrimming = TextTrimming.CharacterEllipsis };
        AutomationProperties.SetName(picker, T("{0}：{1}", button.Display, chosen));
    }

    private void FillMouseMenu(MenuFlyout menu, MouseButton button)
    {
        menu.Items.Clear();
        var current = MouseButtonsHost.Bindings[button];

        void Add(string text, MouseTarget? target)
        {
            // 「发送快捷键」在菜单里只有一项：录好的组合在菜单左边的录制框里
            var chosen = target is { Kind: MouseTargetKind.Keys } ? current is { Kind: MouseTargetKind.Keys } : current == target;
            var item = new ToggleMenuFlyoutItem { Text = text, IsChecked = chosen };
            item.Click += (_, _) => PickMouseTarget(button, target);
            menu.Items.Add(item);
        }

        void Group(string title)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(new MenuFlyoutItem { Text = title, IsEnabled = false });
        }

        Add(T("不设"), null);
        if (current is { } bound && !MouseOffers(bound))
        {
            Add(MouseTargetText(bound), bound);
        }

        foreach (var section in VisibleHotKeySections())
        {
            Group(section.Title);
            foreach (var action in section.Actions)
            {
                Add(SettingsDefaults.RowTitleShown(action), MouseTarget.ForAction(action));
            }
        }

        Group(T("系统"));
        Add(T("发送快捷键"), MouseTarget.Unrecorded);
        foreach (var id in MouseSystemActions.All)
        {
            Add(MouseSystemActions.Title(id), MouseTarget.ForSystem(id));
        }

        if (!Features.IsOn(Feature.Launcher))
        {
            return;
        }

        var settings = LauncherCommandKeys.Settings;
        foreach (var (title, rows) in new (string Title, IEnumerable<LauncherBuiltIn> Rows)[]
                 {
                     (T("我的脚本"), LauncherCommandKeys.ScriptRows),
                     (T("自带脚本"), LauncherCommandKeys.BundledRows),
                     (T("关键词命令"), LauncherCommandTable.BuiltIns),
                     (T("系统命令"), SystemCommands.Rows()),
                 })
        {
            var usable = rows.Where(row => settings.IsOn(row.Id)).OrderBy(CommandTitle, StringComparer.CurrentCulture).ToList();
            if (usable.Count == 0)
            {
                continue;
            }

            Group(title);
            foreach (var row in usable)
            {
                Add(CommandTitle(row), MouseTarget.ForCommand(row.Id));
            }
        }
    }

    /// <summary>菜单里此刻列得出来（功能开着、命令开着、脚本这台电脑上有）。</summary>
    private static bool MouseOffers(MouseTarget target) => target.Kind switch
    {
        MouseTargetKind.Action => VisibleHotKeySections().Any(section => section.Actions.Contains(target.Id)),
        MouseTargetKind.Command => LauncherCommandKeys.CanRun(target.Id),
        _ => true,
    };

    /// <summary>按钮上写的：做什么的名字；此刻用不了的后面注一句。</summary>
    private static string MouseTargetText(MouseTarget target)
    {
        var name = target.Kind switch
        {
            MouseTargetKind.Action => SettingsDefaults.RowTitleShown(target.Id),
            // 这台电脑上没有的脚本：编号里是路径，写它的文件名（mac commandTitle）
            MouseTargetKind.Command => LauncherCommandKeys.Rows.FirstOrDefault(row => row.Id == target.Id) is { } row
                ? CommandTitle(row)
                : Path.GetFileName(target.Id),
            MouseTargetKind.Keys => T("发送快捷键"),
            _ => MouseSystemActions.Title(target.Id),
        };
        return MouseOffers(target) ? name : T("{0}（现在用不了）", name);
    }

    /// <summary>选了一项：从设置现读再改；刚按出来的那颗选了才写。</summary>
    private void PickMouseTarget(MouseButton button, MouseTarget? target)
    {
        // 再选一次「发送快捷键」不清掉录好的
        if (target == MouseTarget.Unrecorded && MouseButtonsHost.Bindings[button] is { Kind: MouseTargetKind.Keys })
        {
            return;
        }

        if (_mousePending == button)
        {
            _mousePending = null;
        }

        StoreMouseTarget(button, target);
        BuildPage("hotkeys");
        FocusMousePicker(button);
    }

    private static void StoreMouseTarget(MouseButton button, MouseTarget? target)
    {
        var settings = SettingsService.Current;
        settings.MouseButtonBindings = MouseButtonBindings.Change(settings.MouseButtonBindings, button, target, MouseButtonsHost.Actions);
        SettingsService.Save();
    }

    /// <summary>整页重建之后焦点放回这一行的菜单上。晚一拍：刚建的还拿不到焦点，收起的菜单也会先把焦点还给已经不在页上的那颗。</summary>
    private void FocusMousePicker(MouseButton button)
        => DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (_mouseRows.TryGetValue(button, out var row))
            {
                row.Picker.Focus(FocusState.Programmatic);
            }
        });

    // ---- 「发送快捷键」的录制框

    /// <summary>同快捷键那几行的录制框、窄一点；什么键都收、不查重、不认连按两下（mac KeyTarget.mouseKeys）。</summary>
    private Grid MouseKeysRecorder(MouseButton button)
    {
        var action = MouseKeysPrefix + button.Key;
        var box = new Button
        {
            MinWidth = 120,
            MinHeight = 32,
            Padding = new Thickness(10, 2, 30, 2),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _hotKeyBoxes[action] = box;
        box.Click += (_, _) =>
        {
            if (_recordingAction != action)
            {
                BeginRecording(action);
            }
        };
        box.LostFocus += (_, _) =>
        {
            if (_recordingAction == action)
            {
                StopRecording(action, null);
            }
        };
        var clearItem = new MenuFlyoutItem { Text = T("清除"), IsEnabled = MouseButtonsHost.Bindings[button] is { Key: > 0 } };
        clearItem.Click += (_, _) => ClearHotKey(action);
        box.ContextFlyout = new MenuFlyout { Items = { clearItem } };
        var clear = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 },
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 3, 0),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        AddClearButton(box, clear, action);
        return new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { box, clear } };
    }

    /// <summary>录制框里显示的（ShowBinding 问）：读屏念的名字和此刻的组合，没录是「未设置」。</summary>
    private static (string Name, string Shortcut) MouseKeys(string action)
    {
        var button = MouseButton.Parse(action[MouseKeysPrefix.Length..]) ?? PlainMiddle;
        return (button.Display, MouseButtonsHost.Bindings[button] is { Kind: MouseTargetKind.Keys, Key: > 0 } keys
            ? HotKeyRules.Display(keys.Key, keys.Modifiers)
            : "未设置");
    }

    /// <summary>录着时按了键盘（RecordKey 转过来的；单按 Esc 取消在它前面）。</summary>
    private void RecordMouseKey(string action, uint key, HotKeyModifiers modifiers)
    {
        if (HotKeyRules.IsModifierKey(key))
        {
            // 按住的修饰键在框里实时显示成键帽（等着按鼠标键时不管）
            ShowHeld(action);
        }
        else if (action == MouseAdd)
        {
            SetMouseMessage(T("这一下是键盘按键 {0}：鼠标的驱动把这颗键改成了键盘组合，到上面对应的动作那一行直接录它", HotKeyRules.Display(key, modifiers)));
        }
        else
        {
            var clears = key is HotKeyRules.VkBack or HotKeyRules.VkDelete && modifiers == HotKeyModifiers.None;
            StoreMouseKeys(action, clears ? MouseTarget.Unrecorded : MouseTarget.ForKeys(key, modifiers));
        }
    }

    /// <summary>录好了 / 清除了（清除 = 还没录，那一行仍是「发送快捷键」）。</summary>
    private void StoreMouseKeys(string action, MouseTarget target)
    {
        if (MouseButton.Parse(action[MouseKeysPrefix.Length..]) is { } button)
        {
            StoreMouseTarget(button, target);
        }

        // 停录 = 热键注册回来、鼠标键接着接
        _recordingAction = null;
        RebuildKeepingRecorder(action);
    }

    // ---- 「添加别的键…」

    private Border MouseAddRow()
    {
        var ink = new SolidColorBrush(Theme.AccentTextColor);
        // 强调色的文字按钮，没有底（mac Button(systemImage: "plus") + .plain + .pointerStyle(.link)）：HyperlinkButton 自带手形
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var add = new HyperlinkButton
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new FontIcon { Glyph = Glyphs.Add, FontSize = 12, Foreground = ink },
                    new TextBlock { Text = T("添加别的键…"), Foreground = ink },
                },
            },
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        add.Resources["HyperlinkButtonBackgroundPointerOver"] = clear;
        add.Resources["HyperlinkButtonBackgroundPressed"] = clear;
        AutomationProperties.SetName(add, T("添加别的键…"));
        var prompt = new TextBlock
        {
            Text = T("指针放在这扇窗口里，按一下要加的鼠标键（可以同时按住 Ctrl、Alt、Shift、Win）"),
            Foreground = ink,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var cancel = new Button { Content = T("取消"), VerticalAlignment = VerticalAlignment.Center };
        var message = new TextBlock { FontSize = 12, Foreground = Theme.Caution(), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        _mouseAdd = new MouseAddParts(add, prompt, cancel, message);
        // 录着时拿着焦点的是「取消」：停录、读屏播报都从它走
        _hotKeyBoxes[MouseAdd] = cancel;
        add.Click += (_, _) =>
        {
            SetMouseMessage(null);
            BeginRecording(MouseAdd);
        };
        cancel.Click += (_, _) => StopRecording(MouseAdd, null);

        var row = new Grid { ColumnSpacing = 10, MinHeight = 32 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(add);
        row.Children.Add(prompt);
        Grid.SetColumn(cancel, 1);
        row.Children.Add(cancel);
        ShowMouseAdd();
        return SettingsUi.Row(new StackPanel { Spacing = 2, Children = { row, message } });
    }

    /// <summary>「添加别的键…」和「按一下要加的鼠标键 … 取消」互换（ShowBinding 转过来的：开始、停下都走它）。</summary>
    private void ShowMouseAdd()
    {
        if (_mouseAdd is not { } parts)
        {
            return;
        }

        var waiting = _recordingAction == MouseAdd;
        var (hidden, shown) = waiting ? (parts.Add, parts.Cancel) : (parts.Cancel, parts.Add);
        var focused = hidden.FocusState != FocusState.Unfocused;
        parts.Add.Visibility = waiting ? Visibility.Collapsed : Visibility.Visible;
        parts.Prompt.Visibility = waiting ? Visibility.Visible : Visibility.Collapsed;
        parts.Cancel.Visibility = parts.Prompt.Visibility;
        if (focused)
        {
            // 藏起来的那颗拿着焦点：交给换上来的（晚一拍：刚露出来的还拿不到焦点）
            DispatcherQueue.TryEnqueue(() => shown.Focus(FocusState.Programmatic));
        }
    }

    private void SetMouseMessage(string? text)
    {
        if (_mouseAdd is { } parts)
        {
            parts.Message.Text = text ?? string.Empty;
            parts.Message.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
            Announce(MouseAdd, text);
        }
    }

    /// <summary>
    /// 等着的时候在这扇窗口里按下了鼠标（OnBackPointerPressed 先问它，不然侧键 4 是「返回」）：中键、侧键收下，true = 别再往下派；
    /// 按的是左右键就不等了、那一下照常（同录制框：点到别处就停）。
    /// </summary>
    private bool TakesMouseButton(PointerRoutedEventArgs e)
    {
        if (_recordingAction != MouseAdd)
        {
            return false;
        }

        var pressed = e.GetCurrentPoint(_shell).Properties;
        var number = pressed.IsMiddleButtonPressed ? MouseButton.Middle : pressed.IsXButton1Pressed ? 4 : pressed.IsXButton2Pressed ? 5 : 0;
        // VirtualKeyModifiers 和 HotKeyModifiers 的四个位一样（Ctrl 1、Alt 2、Shift 4、Win 8）
        var button = MouseButton.Of(number, (HotKeyModifiers)(uint)e.KeyModifiers);
        StopRecording(MouseAdd, null);
        if (button is not { } key)
        {
            return false;
        }

        SetMouseMessage(null);
        if (_mouseRows.TryGetValue(key, out var existing))
        {
            Ring(existing.Row);
        }
        else
        {
            _mousePending = key;
            BuildPage("hotkeys");
            FocusMousePicker(key);
        }

        return true;
    }

    // ---- 平滑滚动页

    /// <summary>平滑滚动页上的「鼠标按键 ›」（mac MouseButtonsLink）：行尾写设了几颗，点了跳到快捷键页这一节。设和录只在那里。</summary>
    private void AddMouseButtonsRow()
    {
        var count = MouseButtonsHost.Bindings.Buttons.Count;
        // 没有组名的一组：空一截，不和上一组连成一个框
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(SettingsUi.PushRow(T("鼠标按键"), T("给中键、侧键设个动作，按一下就做"),
            count == 0 ? T("未设置") : T("设了 {0} 颗", count), false, () => OpenItem("hotkeys.mouse"),
            leading: PushTile(FamilyForPage("hotkeys"), Glyphs.Mouse)));
    }
}
