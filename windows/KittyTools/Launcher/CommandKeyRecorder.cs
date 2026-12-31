// 快捷键录制框（PLAN-v69，照 mac Shell/HotKeyRecorder.swift）：164 × 26 的输入框，平时写着现在的键（键帽）或「按下快捷键」，点一下开始录；录着时一圈
// 强调色焦点环，按住的修饰键实时变成键帽，按下组合就存下、重新注册；Esc 取消、Backspace / Delete 清除，右边 ⓧ 清除（录着时是取消）。
// 录的是全局动作（action）或启动器里的一条（commandId，编号见 LauncherCommandKeys）；全局动作还认连按两下修饰键。录着时全局热键全停
// （HotKeyManager.Hold）。撞了键说清和谁重复，另给「改给这个」（Reassign，录着时按 Enter 也行）：清掉对方的、存成这一个的，还有别的撞着就接着
// 说下一个；启动器自己的键不给换。用在启动器就地录那一页（LauncherHotKeyPage）和 设置 › 快捷键 › 通用「自己加的」。
// 提示、失败的原因由摆它的那一处写（Message / Failure）。快捷键页上别的行还是设置窗自己那套录制框（SettingsWindow.BeginRecording）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

internal sealed partial class CommandKeyRecorder : Grid
{
    private readonly string? _action;
    private readonly string? _commandId;
    private readonly string _title;
    private readonly Button _box;
    private readonly Button _clear;
    private readonly Border _rest;
    private readonly Border _ring;
    private readonly Border _glow;
    private readonly ModifierTaps _taps = new();

    public CommandKeyRecorder(string? action, string? commandId, string title, double width = 164)
    {
        _action = action;
        _commandId = commandId;
        _title = title;
        Width = width;
        Height = 26;
        VerticalAlignment = VerticalAlignment.Center;

        // 样子同 InputBox（mac InputBox(isFocused:)）：平时一圈发丝线，录着时强调色 0.55 的线 + 外面一圈强调色 0.18 的光，0.12 s 淡变
        var accent = Theme.AccentColor;
        _glow = Ring(-3, 3, new SolidColorBrush(Theme.Argb(46, accent.R, accent.G, accent.B)));
        _rest = Ring(0, 1, Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)));
        _ring = Ring(0, 1, new SolidColorBrush(Theme.Argb(140, accent.R, accent.G, accent.B)));
        _glow.Opacity = _ring.Opacity = 0;
        var clear = new SolidColorBrush(Colors.Transparent);
        _box = new Button
        {
            Background = clear,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 0, 26, 0),
            MinHeight = 0,
            MinWidth = 0,
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _clear = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10, Foreground = Theme.TertiaryText() },
            Background = clear,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(5),
            Margin = new Thickness(0, 0, 2, 0),
            MinHeight = 0,
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            // 点它不挪焦点：录着时先失焦就先停录了
            IsTabStop = false,
            AllowFocusOnInteraction = false,
        };
        foreach (var button in new[] { _box, _clear })
        {
            button.Resources["ButtonBackgroundPointerOver"] = clear;
            button.Resources["ButtonBackgroundPressed"] = clear;
        }

        Children.Add(_glow);
        Children.Add(new Border
        {
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
        });
        Children.Add(_box);
        Children.Add(_rest);
        Children.Add(_ring);
        Children.Add(_clear);

        // 录着时按空格 / Enter 也会触发 Click：只在没在录时才开始录
        _box.Click += (_, _) =>
        {
            if (!IsRecording)
            {
                Start();
            }
        };
        _clear.Click += (_, _) =>
        {
            if (IsRecording)
            {
                Stop();
            }
            else
            {
                Save(null);
            }
        };
        // 点到别处、窗口让出键盘 = 不录了：不然全局热键一直停着
        _box.LostFocus += (_, _) => Stop();
        Unloaded += (_, _) => Stop();
        _box.AddHandler(KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: true);
        _box.AddHandler(KeyUpEvent, new KeyEventHandler(OnKeyUp), handledEventsToo: true);
        // 能不能点（已经是默认键、没设过）打开时现看；先填一遍：空的菜单系统不弹
        var menu = new MenuFlyout();
        FillMenu(menu);
        menu.Opening += (_, _) => FillMenu(menu);
        _box.ContextFlyout = menu;
        Show();
    }

    /// <summary>有一个这样的录制框正在录：设置先不同步（同 SettingsWindow.RecordingHotKey，mac isBusy）。</summary>
    public static bool AnyRecording { get; private set; }

    public bool IsRecording { get; private set; }

    /// <summary>录制时的提示（要带修饰键、和谁重复），录上之后的一句提醒；没有是 null。</summary>
    public string? Message { get; private set; }

    /// <summary>撞了键时「改给这个」要做的事；没有是 null。</summary>
    public Action? Reassign { get; private set; }

    /// <summary>开始、停下、录上了、提示换了。</summary>
    public event Action? Changed;

    /// <summary>录着时按了 Esc（已经停录）：启动器那一页据此回到结果。</summary>
    public event Action? Escaped;

    /// <summary>录上了却没注册上的原因（被别的程序占着之类）；没有是 null。</summary>
    public string? Failure => ShellRuntime.Instance?.HotKeys.FailureFor(_action ?? HotKeyManager.CommandPrefix + _commandId);

    private HotKeyBinding Current => _action is { } action
        ? SettingsDefaults.EffectiveBinding(SettingsService.Current, action)
        : LauncherCommandKeys.BindingOf(_commandId!) ?? default;

    public void Start()
    {
        if (IsRecording)
        {
            return;
        }

        IsRecording = AnyRecording = true;
        Say(null, null);
        _taps.Interrupt(modifiersHeld: Held() != HotKeyModifiers.None);
        ShellRuntime.Instance?.HotKeys.Hold(true, SettingsService.Current);
        if (!_box.Focus(FocusState.Programmatic))
        {
            _ = FocusManager.TryFocusAsync(_box, FocusState.Programmatic);
        }

        Show();
        Changed?.Invoke();
    }

    /// <summary>停录、恢复热键；没在录什么都不做。</summary>
    public void Stop()
    {
        if (!IsRecording)
        {
            return;
        }

        IsRecording = AnyRecording = false;
        Say(null, null);
        ShellRuntime.Instance?.HotKeys.Hold(false, SettingsService.Current);
        Show();
        Changed?.Invoke();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!IsRecording)
        {
            return;
        }

        e.Handled = true;
        var key = (uint)e.Key;
        var modifiers = Held();
        if (HotKeyRules.IsModifierKey(key))
        {
            FeedTaps();
            ShowHeld();
            return;
        }

        _taps.Interrupt(modifiers != HotKeyModifiers.None);
        // 按住不放的自动连发不算新按的一下（启动器里用 Enter 打开录制页，那一下连发过来不该报「要带 Ctrl」）
        if (e.KeyStatus.WasKeyDown)
        {
            return;
        }

        if (modifiers == HotKeyModifiers.None)
        {
            switch (e.Key)
            {
                case VirtualKey.Escape:
                    Stop();
                    Escaped?.Invoke();
                    return;
                case VirtualKey.Enter when Reassign is { } reassign:
                    reassign();
                    return;
                case VirtualKey.Back or VirtualKey.Delete:
                    Save(null);
                    return;
            }
        }

        var binding = new HotKeyBinding(key, modifiers);
        if (HotKeyRules.Validate(key, modifiers) is { Ok: false } invalid)
        {
            Say(invalid.Reason ?? T("这个组合不能用"), null);
            Changed?.Invoke();
            return;
        }

        Save(binding);
    }

    private void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (IsRecording && HotKeyRules.IsModifierKey((uint)e.Key))
        {
            e.Handled = true;
            FeedTaps();
            ShowHeld();
        }
    }

    /// <summary>连按两下修饰键（只有全局动作认）：按下、松开各喂一次。</summary>
    private void FeedTaps()
    {
        if (_action is null || !IsRecording)
        {
            return;
        }

        var held = new List<TapKey>();
        var modifiers = Held();
        if ((modifiers & HotKeyModifiers.Control) != 0) held.Add(TapKey.Control);
        if ((modifiers & HotKeyModifiers.Alt) != 0) held.Add(TapKey.Alt);
        if ((modifiers & HotKeyModifiers.Shift) != 0) held.Add(TapKey.Shift);
        if (_taps.Handle(held, (modifiers & HotKeyModifiers.Win) != 0, Environment.TickCount64) is { } tap)
        {
            Save(new HotKeyBinding(ModifierTaps.VirtualKey(tap.Key), HotKeyModifiers.None));
        }
    }

    /// <summary>存下（null = 清除）并重新注册；存不了的说一句、接着录。</summary>
    private void Save(HotKeyBinding? binding)
    {
        if (binding is { } wanted && ConflictFor(wanted) is { } clash)
        {
            Say(clash.Text, clash.CanReassign
                ? () =>
                {
                    Release(clash);
                    Save(binding);
                }
                : null);
            Changed?.Invoke();
            return;
        }

        if (_action is { } action)
        {
            SettingsDefaults.SetBinding(SettingsService.Current, action, binding ?? new HotKeyBinding(0, HotKeyModifiers.None));
            SettingsService.Save();
        }
        else
        {
            LauncherCommandKeys.Set(_commandId!, binding);
        }

        if (IsRecording)
        {
            IsRecording = AnyRecording = false;
            ShellRuntime.Instance?.HotKeys.Hold(false, SettingsService.Current);
        }
        else
        {
            ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
        }

        Say(binding is { } saved ? HotKeyRules.Hint(saved.VirtualKey, saved.Modifiers) : null, null);
        Show();
        Changed?.Invoke();
    }

    /// <summary>和谁撞了（设置窗录键查的同一份，HotKeyConflicts）。</summary>
    private HotKeyConflict? ConflictFor(HotKeyBinding wanted)
        => _action is { } action
            ? HotKeyConflicts.ForGlobal(action, wanted.VirtualKey, wanted.Modifiers, SettingsWindow.HotKeyOwners(), LauncherCommandKeys.Owners())
            : HotKeyConflicts.ForCommand(_commandId!, wanted.VirtualKey, wanted.Modifiers, SettingsWindow.HotKeyOwners(), LauncherCommandKeys.Owners());

    /// <summary>「改给这个」：清掉占着它的那一个。</summary>
    private static void Release(HotKeyConflict clash)
    {
        if (clash.Action is { } action)
        {
            SettingsDefaults.SetBinding(SettingsService.Current, action, new HotKeyBinding(0, HotKeyModifiers.None));
            SettingsService.Save();
        }
        else if (clash.Command is { } id)
        {
            LauncherCommandKeys.Set(id, null);
        }
    }

    private void Say(string? message, Action? reassign)
    {
        Message = message;
        Reassign = reassign;
        // 录制被拒只在旁边改橙字，读屏看不到：主动播报
        if (message is { Length: > 0 } && FrameworkElementAutomationPeer.FromElement(_box) is { } peer)
        {
            peer.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, message, "kitty-hotkey-message");
        }
    }

    private void Show()
    {
        var display = Current is { VirtualKey: not 0 } current ? HotKeyRules.Display(current.VirtualKey, current.Modifiers) : null;
        _box.Content = IsRecording
            ? new TextBlock { Text = T("按下快捷键…"), FontSize = Theme.FontSize("Kitty.FontSize.Meta"), Foreground = new SolidColorBrush(Theme.AccentTextColor) }
            : display is null
                ? new TextBlock { Text = T("按下快捷键"), FontSize = Theme.FontSize("Kitty.FontSize.Meta"), Foreground = Theme.TertiaryText() }
                : Caps(display);
        _clear.Visibility = IsRecording || display is not null ? Visibility.Visible : Visibility.Collapsed;
        var tip = IsRecording ? T("取消录制（Esc）") : T("清除");
        ToolTipService.SetToolTip(_clear, tip);
        AutomationProperties.SetName(_clear, IsRecording ? T("取消录制「{0}」的快捷键", _title) : T("清除「{0}」的快捷键", _title));
        AutomationProperties.SetName(_box, IsRecording
            ? T("正在录「{0}」的快捷键：按下新组合，Esc 取消", _title)
            : T("{0}：{1}", _title, display ?? T("未设置")));
        foreach (var (ring, shown) in new[] { (_glow, IsRecording), (_ring, IsRecording), (_rest, !IsRecording) })
        {
            ring.Opacity = shown ? 1 : 0;
        }
    }

    /// <summary>按住的修饰键实时变成键帽；都松开了回到「按下快捷键…」。</summary>
    private void ShowHeld()
    {
        if (!IsRecording)
        {
            return;
        }

        var held = HotKeyRules.ModifierPrefix(Held()).TrimEnd('+');
        if (held.Length == 0)
        {
            Show();
        }
        else
        {
            _box.Content = Caps(held);
        }
    }

    private static StackPanel Caps(string display)
        => KeyCap.Combo(display.EndsWith("++", StringComparison.Ordinal)
            ? new[] { display }
            : display.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    private void FillMenu(MenuFlyout menu)
    {
        menu.Items.Clear();
        if (_action is { } action && SettingsDefaults.Find(action) is { } definition)
        {
            var restore = new MenuFlyoutItem
            {
                Text = T("恢复默认"),
                IsEnabled = Current != new HotKeyBinding(definition.VirtualKey, definition.Modifiers),
            };
            restore.Click += (_, _) => Save(definition.VirtualKey == 0 ? null : new HotKeyBinding(definition.VirtualKey, definition.Modifiers));
            menu.Items.Add(restore);
        }

        var clear = new MenuFlyoutItem { Text = T("清除"), IsEnabled = Current.VirtualKey != 0 };
        clear.Click += (_, _) => Save(null);
        menu.Items.Add(clear);
    }

    private static HotKeyModifiers Held()
    {
        static bool IsDown(VirtualKey key)
            => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        var modifiers = HotKeyModifiers.None;
        if (IsDown(VirtualKey.Control)) modifiers |= HotKeyModifiers.Control;
        if (IsDown(VirtualKey.Menu)) modifiers |= HotKeyModifiers.Alt;
        if (IsDown(VirtualKey.Shift)) modifiers |= HotKeyModifiers.Shift;
        if (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)) modifiers |= HotKeyModifiers.Win;
        return modifiers;
    }

    private static Border Ring(double inset, double thickness, Brush brush) => new()
    {
        Margin = new Thickness(inset),
        CornerRadius = new CornerRadius(Theme.Corner("Kitty.Corner.Card").TopLeft - inset),
        BorderThickness = new Thickness(thickness),
        BorderBrush = brush,
        IsHitTestVisible = false,
        OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
    };
}
