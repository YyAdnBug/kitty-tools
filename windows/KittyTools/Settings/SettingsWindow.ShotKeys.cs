// 设置 › 快捷键「截图时」两组（PLAN-v18 S3 / D4，mac HotkeysTab「截图时：标注工具 / 出图和操作」）：「截图与录制」那一类的全局快捷键下面，只在截图框选和
// 标注里有效、单个键也行。录制框和全局那几行共用一套（_recordingAction 带 shot: 前缀）。
// 截图功能关着时不列，录屏那一行跟着录制功能、截图翻译那一行跟着翻译功能。键的存法、能录什么在 Core ShotKeys。
// 「全部恢复默认」管整页（PLAN-v29 G9，mac 3a78f6dd issue #67）：原来在第二组底下、只管截图时的键，删掉的全局键点了不回来；
// 现在是「面板里的按键」那一组页脚右边的链接（截图关着也在，一直能点），全局快捷键和截图时的键一起回到默认、当场重新注册，顶部提示带「撤销」。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private const string ShotPrefix = "shot:";

    private static bool IsShot(string action) => action.StartsWith(ShotPrefix, StringComparison.Ordinal);

    private static string ShotId(string action) => action[ShotPrefix.Length..];

    private void BuildShotKeys()
    {
        if (!Features.IsOn(Feature.Screenshot))
        {
            return;
        }

        Later(() =>
        {
            // 那句是组标题的第二行（mac HotkeysTab 组标题下的副标题），不是页脚
            _content.Children.Add(Anchor("hotkeys.shotTools", (FrameworkElement)SettingsUi.Section(T("截图时：标注工具"), T("只在截图框选和标注里有效，单个键也行"))));
            foreach (var entry in ShotKeys.Tools)
            {
                _content.Children.Add(ShotKeyRow(entry));
            }
        });
        Later(() =>
        {
            _content.Children.Add(Anchor("hotkeys.shotOutput", (FrameworkElement)SettingsUi.Section(T("截图时：出图和操作"))));
            foreach (var entry in ShotKeys.Others.Where(entry => entry.Id switch
                     {
                         "record" => Features.IsOn(Feature.Recording),
                         "translate" => Features.IsOn(Feature.Translate),
                         _ => true,
                     }))
            {
                _content.Children.Add(ShotKeyRow(entry));
            }

            _content.Children.Add(SettingsUi.Footnote(
                T("Enter 复制、Esc 退出、Backspace / Delete 删除标注、方向键微调、Ctrl+D 复制标注、Ctrl+= / Ctrl+- 换字号固定不改。截图工具栏上右键一颗钮也能改它的键。")));
        });
    }

    private Border ShotKeyRow(ShotKeyEntry entry)
    {
        var action = ShotPrefix + entry.Id;
        var current = ShotKeys.Current(entry.Id, SettingsService.Current.ScreenshotKeys);
        var box = new Button
        {
            MinWidth = 180,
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
        var restore = new MenuFlyoutItem { Text = T("恢复默认"), IsEnabled = current != entry.Default };
        restore.Click += (_, _) => RestoreHotKey(action);
        var clearItem = new MenuFlyoutItem { Text = T("清除"), IsEnabled = current is not null };
        clearItem.Click += (_, _) => ClearHotKey(action);
        box.ContextFlyout = new MenuFlyout { Items = { restore, clearItem } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(box, T("点一下后按新的键；右键可恢复默认"));

        var clear = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 10 },
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 3, 0),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        AddClearButton(box, clear, action);
        var recorder = new Grid { VerticalAlignment = VerticalAlignment.Center };
        recorder.Children.Add(box);
        recorder.Children.Add(clear);
        var card = SettingsUi.Card(T(entry.Title), string.Empty, recorder, leading: KindTile.Create("capture", ShotKeyGlyph(entry), 20));
        _hotKeyCards[action] = card;
        return card;
    }

    /// <summary>
    /// 快捷键页「面板里的按键」那一组的页脚（PLAN-v29 G9；mac HotkeysTab 页脚那一行）：左边是说明，右边强调色的「全部恢复默认」，一直能点。
    /// 点了全局快捷键（关着的功能、没添加的插件的也算：留着的话可能占着别的动作的默认键）和截图时的键全部回到默认、当场重新注册；
    /// 顶部提示「已恢复默认 · N 个快捷键」带「撤销」——只放回现在还是默认的（恢复之后又录的、同步落下的不盖，同 mac）。
    /// 本来就都是默认的什么都不做、不出提示（同 mac）。启动器命令的快捷键不归它（在 启动器 › 命令和别名 里，同 mac）。
    /// </summary>
    private void AddResetAllHotKeys(string footnote)
    {
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(SettingsUi.Footnote(footnote));
        var button = new HyperlinkButton
        {
            Content = T("全部恢复默认"),
            FontSize = 12,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 12, 4),
            VerticalAlignment = VerticalAlignment.Top,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, T("快捷键全部恢复默认"));
        button.Click += (_, _) => ResetAllHotKeys();
        Grid.SetColumn(button, 1);
        row.Children.Add(button);
        _content.Children.Add(row);
    }

    /// <summary>和默认不一样的全局快捷键（动作 → 现在的键，清除了的是 0）。</summary>
    private static List<(string Action, HotKeyBinding Binding)> ChangedHotKeys(Settings settings)
        => SettingsDefaults.DefaultHotKeys
            .Select(definition => (definition.Action, Binding: SettingsDefaults.BindingFor(settings, definition.Action),
                Default: new HotKeyBinding(definition.VirtualKey, definition.Modifiers)))
            .Where(entry => entry.Binding != entry.Default)
            .Select(entry => (entry.Action, entry.Binding))
            .ToList();

    private void ResetAllHotKeys()
    {
        var settings = SettingsService.Current;
        var globals = ChangedHotKeys(settings);
        var shots = settings.ScreenshotKeys is { } stored ? new Dictionary<string, string>(stored) : new Dictionary<string, string>();
        var count = globals.Count + shots.Count;
        if (count == 0)
        {
            return;
        }

        settings.HotKeys.Clear();
        SettingsDefaults.Apply(settings);
        settings.ScreenshotKeys = null;
        SaveHotKeys($"settings.hotkeys-reset keys={count}");
        NoticeHost.Show(T("已恢复默认"), T("{0} 个快捷键", count), NoticeTone.Success, new NoticeAction(T("撤销"), () =>
        {
            foreach (var (action, binding) in globals)
            {
                if (SettingsDefaults.Find(action) is { } definition &&
                    SettingsDefaults.BindingFor(settings, action) == new HotKeyBinding(definition.VirtualKey, definition.Modifiers))
                {
                    SettingsDefaults.SetBinding(settings, action, binding);
                }
            }

            foreach (var (id, text) in shots)
            {
                settings.ScreenshotKeys ??= new Dictionary<string, string>();
                settings.ScreenshotKeys.TryAdd(id, text);
            }

            SaveHotKeys($"settings.hotkeys-reset-undo keys={count}");
        }));
    }

    /// <summary>存下、按新的键重新注册，开着快捷键页就重画。</summary>
    private void SaveHotKeys(string log)
    {
        SettingsService.Save();
        ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
        Log.Info(log);
        RebuildIfShowing("hotkeys", null);
    }

    /// <summary>设置页那一行的符号（和截图工具栏上的钮一样）。</summary>
    internal static string ShotKeyGlyph(ShotKeyEntry entry) => entry.Tool is { } tool
        ? SelectionOverlayWindow.ToolGlyph(tool)
        : entry.Id switch
        {
            "copy" => Glyphs.Check,
            "save" => Glyphs.Save,
            "saveAs" => Glyphs.SaveAs,
            "pin" => Glyphs.Pin,
            "recognize" => Glyphs.Ocr,
            "translate" => Glyphs.Translate,
            "scroll" or "autoScroll" => Glyphs.LongScreenshot,
            "record" => Glyphs.Record,
            "crop" => Glyphs.Crop,
            "undo" => Glyphs.Undo,
            "redo" => Glyphs.Redo,
            "lastRegion" => Glyphs.History,
            "pickColor" => Glyphs.Eyedropper,
            "hideBars" => Glyphs.Hide,
            _ => Glyphs.Keyboard,
        };

    /// <summary>开着的功能的全局快捷键（截图时的键不能和它们一样：遮罩拿着焦点时 RegisterHotKey 仍会先把键吃掉）。</summary>
    internal static IEnumerable<(string Title, ShotKeyBinding Binding)> GlobalBindings()
        => SettingsDefaults.DefaultHotKeys
            .Where(definition => Features.IsOnFor(definition.Action))
            .Select(definition => (definition.Action, SettingsDefaults.EffectiveBinding(SettingsService.Current, definition.Action)))
            .Where(item => item.Item2.VirtualKey != 0)
            .Select(item => (SettingsDefaults.RowTitleShown(item.Action), new ShotKeyBinding(item.Item2.VirtualKey, item.Item2.Modifiers)));

    /// <summary>录下截图时的一个键：不行就在那一行下面写橙字、接着录。</summary>
    private void RecordShotKey(string action, uint key, HotKeyModifiers modifiers)
    {
        var id = ShotId(action);
        var binding = new ShotKeyBinding(key, modifiers);
        if (ShotKeys.Problem(binding, id, SettingsService.Current.ScreenshotKeys, GlobalBindings()) is { } problem)
        {
            // 截图里别的键占着：能「改给这个」；和全局快捷键撞的、固定的键只说（mac 同）
            SetHotKeyMessage(action, problem, ShotKeys.Owner(binding, id, SettingsService.Current.ScreenshotKeys) is not { } owner ? null : () =>
            {
                SettingsService.Current.ScreenshotKeys = ShotKeys.Set(SettingsService.Current.ScreenshotKeys, owner.Id, null);
                SettingsService.Save();
                RedrawBinding(ShotPrefix + owner.Id);
                Log.Info("settings.hotkey-reassign from=shot");
                RecordShotKey(action, key, modifiers);
            });
            return;
        }

        SettingsService.Current.ScreenshotKeys = ShotKeys.Set(SettingsService.Current.ScreenshotKeys, id, binding);
        SettingsService.Save();
        _recordingAction = null;
        RebuildKeepingRecorder(action);
    }
}
