// 精简版功能定义：仅保留剪贴板、翻译、截图、录制四项核心功能（不含插件）。
using KittyTools.Infrastructure;

namespace KittyTools;

internal enum Feature
{
    Clipboard,
    Translate,
    Screenshot,
    Recording,
}

internal static class Features
{
    public static string Key(Feature feature) => feature switch
    {
        Feature.Clipboard => "clipboard",
        Feature.Translate => "translate",
        Feature.Recording => "recording",
        _ => "screenshot",
    };

    public static bool IsPlugin(Feature feature) => false;

    public static bool DefaultOn(Feature feature) => true;

    public static bool IsAvailable(Feature feature) => true;

    public static IEnumerable<Feature> Listed => Enum.GetValues<Feature>();

    public static IEnumerable<Feature> Plugins => Array.Empty<Feature>();

    public static (string Title, string Reason)? PluginPermission(Feature feature) => null;

    public static IReadOnlyList<string> PluginWords(Feature feature) => Array.Empty<string>();

    public static IEnumerable<KittyTools.Core.PluginInfo> PluginInfos => Array.Empty<KittyTools.Core.PluginInfo>();

    public static string Title(Feature feature) => feature switch
    {
        Feature.Clipboard => T("剪贴板"),
        Feature.Translate => T("翻译"),
        Feature.Recording => T("录制"),
        _ => T("截图"),
    };

    public static string Blurb(Feature feature) => feature switch
    {
        Feature.Clipboard => T("记下复制过的文字、图片和文件，随时找回来粘贴"),
        Feature.Translate => T("划词、输入、截图翻译，复制即译"),
        Feature.Recording => T("录屏和录音"),
        _ => T("框选截图、识别图中文字、钉在屏幕上"),
    };

    public static IEnumerable<string> AllKeys => Enum.GetValues<Feature>().Select(Key);

    public static HashSet<string> EnabledKeys => Enum.GetValues<Feature>().Where(IsOn).Select(Key).ToHashSet();

    public static Feature? ForPage(string page) => page switch
    {
        "clipboard" => Feature.Clipboard,
        "translate" => Feature.Translate,
        "screenshot" => Feature.Screenshot,
        "record" => Feature.Recording,
        _ => null,
    };

    public static bool IsOn(Feature feature)
        => SettingsService.Current.Features is { } map && map.TryGetValue(Key(feature), out var on) ? on : DefaultOn(feature);

    public static void Set(Feature feature, bool on)
    {
        SettingsService.Current.Features ??= new Dictionary<string, bool>();
        SettingsService.Current.Features[Key(feature)] = on;
        SettingsService.Save();
    }

    public static bool IsOnFor(string action) => action == HotKeyActions.Home || IsOn(ForHotKey(action));

    public static Feature ForHotKey(string action) => action switch
    {
        HotKeyActions.Clipboard or HotKeyActions.PasteNext => Feature.Clipboard,
        HotKeyActions.SelectionTranslate or HotKeyActions.InputTranslate or HotKeyActions.ScreenshotTranslate
            or HotKeyActions.TranslateReplace => Feature.Translate,
        HotKeyActions.Record or HotKeyActions.Audio or HotKeyActions.RecordPause => Feature.Recording,
        _ => Feature.Screenshot,
    };
}
