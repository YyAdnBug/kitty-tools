// 热键的默认表和 action 名字。设置里只存覆盖过的项，缺的用默认值补上。
using KittyTools.Core;

namespace KittyTools.Infrastructure;

internal static class HotKeyActions
{
    public const string Clipboard = "clipboard";
    public const string SelectionTranslate = "selectionTranslate";
    public const string InputTranslate = "inputTranslate";
    public const string ScreenshotTranslate = "screenshotTranslate";
    public const string Screenshot = "screenshot";
    public const string ScreenshotLast = "screenshotLast";
    public const string Record = "record";
    public const string Ocr = "ocr";
    public const string ShotHistory = "shotHistory";
    public const string TranslateReplace = "translateReplace";
    public const string Audio = "audioRecord";
    public const string PinClipboard = "pinClipboard";
    public const string Home = "home";
    public const string DelayedScreenshot = "delayedScreenshot";
    public const string RecordPause = "recordPause";
    public const string Clothesline = "clothesline";
    public const string PasteNext = "pasteNext";
}

internal sealed record HotKeyDefault(
    string Action,
    string DisplayName,
    HotKeyModifiers Modifiers,
    uint VirtualKey);

internal static class SettingsDefaults
{
    public static readonly HotKeyDefault[] DefaultHotKeys = new HotKeyDefault[]
    {
        new(HotKeyActions.Clipboard, "剪贴板历史", HotKeyModifiers.Alt, (uint)'C'),
        new(HotKeyActions.SelectionTranslate, "划词翻译", HotKeyModifiers.Alt, (uint)'D'),
        new(HotKeyActions.InputTranslate, "输入翻译", HotKeyModifiers.Alt, (uint)'T'),
        new(HotKeyActions.ScreenshotTranslate, "截图翻译", HotKeyModifiers.Alt, (uint)'S'),
        new(HotKeyActions.Screenshot, "截图", HotKeyModifiers.Alt, (uint)'A'),
        new(HotKeyActions.ScreenshotLast, "截取上次区域", HotKeyModifiers.Alt, (uint)'X'),
        new(HotKeyActions.Record, "录屏", HotKeyModifiers.Alt, (uint)'R'),
        new(HotKeyActions.Ocr, "识字", HotKeyModifiers.Alt, (uint)'O'),
        new(HotKeyActions.ShotHistory, "截图历史", HotKeyModifiers.None, 0),
        new(HotKeyActions.TranslateReplace, "划词翻译并替换", HotKeyModifiers.None, 0),
        new(HotKeyActions.Audio, "录音", HotKeyModifiers.None, 0),
        new(HotKeyActions.PinClipboard, "钉住剪贴板内容", HotKeyModifiers.None, 0),
        new(HotKeyActions.Home, "打开主界面", HotKeyModifiers.None, 0),
        new(HotKeyActions.DelayedScreenshot, "延时截图", HotKeyModifiers.None, 0),
        new(HotKeyActions.RecordPause, "暂停 / 继续录制", HotKeyModifiers.None, 0),
        new(HotKeyActions.Clothesline, "晾衣绳", HotKeyModifiers.None, 0),
        new(HotKeyActions.PasteNext, "粘贴下一条", HotKeyModifiers.None, 0),
    };

    public static void Apply(Settings settings)
    {
        foreach (var definition in DefaultHotKeys)
        {
            if (settings.HotKeys.All(h => h.Action != definition.Action))
            {
                settings.HotKeys.Add(new HotKeySetting
                {
                    Action = definition.Action,
                    Modifiers = (uint)definition.Modifiers,
                    VirtualKey = definition.VirtualKey,
                });
            }
        }

        settings.HotKeys.RemoveAll(h => DefaultHotKeys.All(d => d.Action != h.Action));
        settings.TranslateWindowPosition = PanelPositions.Normalize(settings.TranslateWindowPosition);
    }

    public static HotKeyDefault? Find(string action)
        => DefaultHotKeys.FirstOrDefault(d => d.Action == action);

    public static string RowTitle(string action)
        => Find(action)?.DisplayName ?? action;

    public static string RowTitleShown(string action)
        => action == HotKeyActions.Screenshot ? Core.L10n.Id("action.screenshot", "截图")
            : T(RowTitle(action));

    public static HotKeyBinding BindingFor(Settings settings, string action)
    {
        var stored = settings.HotKeys.FirstOrDefault(h => h.Action == action);
        if (stored is not null)
        {
            return new HotKeyBinding(stored.VirtualKey, (HotKeyModifiers)stored.Modifiers);
        }

        var definition = Find(action);
        return definition is null
            ? default
            : new HotKeyBinding(definition.VirtualKey, definition.Modifiers);
    }

    public static HotKeyBinding EffectiveBinding(Settings settings, string action) => BindingFor(settings, action);

    public static void SetBinding(Settings settings, string action, HotKeyBinding binding)
    {
        var stored = settings.HotKeys.FirstOrDefault(h => h.Action == action);
        if (stored is null)
        {
            stored = new HotKeySetting { Action = action };
            settings.HotKeys.Add(stored);
        }

        stored.Modifiers = (uint)binding.Modifiers;
        stored.VirtualKey = binding.VirtualKey;
    }

    public static void ResetBinding(Settings settings, string action)
    {
        settings.HotKeys.RemoveAll(h => h.Action == action);
        SettingsDefaults.Apply(settings);
    }
}

internal readonly record struct HotKeyBinding(uint VirtualKey, HotKeyModifiers Modifiers);
