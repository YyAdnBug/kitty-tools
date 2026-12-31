// 新装第一次启动才明写进设置的几项（PLAN-v29 G4，照 mac 0.10.5 ed4e96ca 产品体检 A7 A8 C2：Prefs.seedNewInstall、Lang.seedNewInstall、
// Lang(system:)、Browsers.defaultBrowser）：剪贴板普通历史留 30 天、翻译的第一语言跟系统语言、启动器书签开系统默认浏览器和 Chrome。
// （截图翻译盖回原图原来也在这里种，PLAN-v64 起它就是默认值，没动过的老用户也跟着：FollowsNewDefault。）
// 默认值本身不改（导出、同步里按默认值省略的键不受影响），升级上来的不碰：App 只在 settings.json 不存在时调（SettingsService.Load，
// 同功能开关的新装种子 SettingsSidebar.SeedNewInstall）。录制也开在 SettingsSidebar.CoreFeatures 里。纯函数，配单测。
namespace KittyTools.Core;

public static class NewInstallDefaults
{
    /// <summary>新装剪贴板普通历史留几天（默认值 7 天不动：「上周复制的那段找不到了」是剪贴板工具最常见的失望，mac A7）。</summary>
    public const int ClipboardRetentionDays = 30;

    /// <summary>
    /// 一项开关的默认从关换成开（PLAN-v64，mac 0.12.1 的 translateScreenshotOverlay、screenshotPicksText）：没动过的跟着开，特意关过的不变。
    /// mac 看偏好里有没有存过；这里 settings.json 每一项都写着，看设置同步记的「存过的键」（stored，Settings 的属性名：和默认不一样过的都在，
    /// 改回去也还在；没开同步也记）。
    /// </summary>
    public static bool FollowsNewDefault(bool current, string field, IReadOnlyCollection<string>? stored)
        => current || stored?.Contains(field) != true;

    /// <summary>
    /// 翻译的第一 / 第二语言（mac Lang.seedNewInstall）：第一语言是系统语言列表里最靠前、支持的那一种，第二语言英语——第一语言本身是英语时
    /// 用简体中文。推出来就是默认值（简体中文 / 英语）、一种都不支持的给 null（不写，用默认值）。
    /// </summary>
    public static (string First, string Second)? TranslateLanguages(IEnumerable<string> systemLanguages)
    {
        foreach (var identifier in systemLanguages)
        {
            if (SystemLanguage(identifier) is not { } first)
            {
                continue;
            }

            return first == Lang.ZhHans ? null : (first.Code(), (first == Lang.En ? Lang.ZhHans : Lang.En).Code());
        }

        return null;
    }

    /// <summary>
    /// 系统语言列表里的一项（BCP 47：zh-Hans-CN、zh-TW、yue-Hant-HK、pt-BR、nb-NO……）是哪种翻译语言；不支持的 null（mac Lang(system:)）。
    /// 中文、粤语按书写体分简繁，没写书写体的按地区补（TW、HK、MO 是繁体；粤语没写的算繁体）；旧写法 in、iw 和 no、nn 归到 id、he、nb。
    /// </summary>
    public static Lang? SystemLanguage(string identifier)
    {
        var parts = identifier.Trim().Replace('_', '-').ToLowerInvariant().Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        if (parts[0] is "zh" or "yue")
        {
            var script = parts.Skip(1).FirstOrDefault(part => part is "hans" or "hant");
            var traditional = script is not null
                ? script == "hant"
                : parts[0] == "yue" || parts.Skip(1).Any(part => part is "tw" or "hk" or "mo");
            return traditional ? Lang.ZhHant : Lang.ZhHans;
        }

        return Langs.FromCode(parts[0]);
    }

    /// <summary>
    /// 新装书签开哪几家（mac C2）：Chrome + 系统默认浏览器那一家，按 table（设置里浏览器的先后）排。默认浏览器认不出、不在表里，或者推出来和
    /// 注册的默认（registered：Edge、Chrome）一样的给 null（不写）。Chrome 留着：同步时不会把老电脑的 Chrome 书签关掉（同 mac）。
    /// </summary>
    public static List<string>? BookmarkBrowsers(string? defaultBrowser, IReadOnlyList<string> table, IReadOnlyList<string> registered)
    {
        if (defaultBrowser is null || !table.Contains(defaultBrowser))
        {
            return null;
        }

        var seeded = table.Where(id => id == "chrome" || id == defaultBrowser).ToList();
        return seeded.SequenceEqual(registered) ? null : seeded;
    }

    /// <summary>
    /// 默认浏览器的 ProgId（注册表 UrlAssociations\https\UserChoice）是启动器书签表里的哪一家；别的（测试版、别家浏览器）null。
    /// 正式版的 ProgId：MSEdgeHTM、ChromeHTML、FirefoxURL-&lt;哈希&gt;、BraveHTML、VivaldiHTM.&lt;哈希&gt;、OperaStable。
    /// </summary>
    public static string? BrowserFromProgId(string? progId)
    {
        if (string.IsNullOrWhiteSpace(progId))
        {
            return null;
        }

        static bool Is(string id, string name) => string.Equals(id, name, StringComparison.OrdinalIgnoreCase);
        static bool Starts(string id, string prefix) => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        var id = progId.Trim();
        return Is(id, "MSEdgeHTM") ? "edge"
            : Is(id, "ChromeHTML") ? "chrome"
            : Starts(id, "FirefoxURL") || Starts(id, "FirefoxHTML") ? "firefox"
            : Is(id, "BraveHTML") ? "brave"
            : Starts(id, "VivaldiHTM") ? "vivaldi"
            : Is(id, "OperaStable") ? "opera"
            : null;
    }
}
