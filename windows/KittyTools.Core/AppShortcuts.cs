// App 快捷键（插件，PLAN-v32，照 mac AppShortcuts/ 里的纯函数：AppShortcuts.swift、ModifierHold.swift、MenuShortcuts.swift，
// 0e7badb0 / 35ec00ac / 88231297；面板改版 ef706e0c / 82cd340f）：
// - 按住哪个键（HoldKey：Ctrl / Alt / Shift / Win，默认 Ctrl；mac 默认 ⌘、能换 ⌥ ⌃ ⇧）、多久（0.6 / 1 / 2 秒，默认 1 秒）；
// - 「单独按住一个修饰键」的状态机（ModifierHold，同 mac）：只按着那一个时开始算；又按了别的修饰键、普通键就作废，全松开才重新算；
// - 读到的菜单项（MenuShortcut）和菜单文字怎么拆（MenuText）：经典菜单是「&Save\tCtrl+S」（Tab 后面就是快捷键），
//   UI Automation 给的是名字和 AcceleratorKey；快捷键统一写成「Ctrl+Shift+S」（修饰键的先后同 HotKeyRules.Format：Ctrl、Alt、Shift、Win）。
// - 菜单读不到的程序（Windows 11 自带的记事本、画图、资源管理器，浏览器）Windows 另加两路（0.6.0 真机反馈「每个应用都读不到」）：
//   窗口里带快捷键的按钮（MenuText.Control：AcceleratorKey、名字或提示末尾的「(Ctrl+X)」）、自带的常用快捷键表（AppShortcutsCatalog），
//   三路按 MenuText.Combine 合起来。
// 纯函数，配单测 AppShortcutsTests。
using System.Text;

namespace KittyTools.Core;

/// <summary>按住哪个键叫出 App 快捷键。</summary>
public enum HoldKey
{
    Control,
    Alt,
    Shift,
    Win,
}

public static class HoldKeys
{
    /// <summary>按住多久（毫秒）的几档（同 mac delayChoices）。</summary>
    public static readonly IReadOnlyList<int> DelayChoices = new[] { 600, 1000, 2000 };

    public const int DefaultDelay = 1000;

    /// <summary>四个键，设置页下拉的先后。</summary>
    public static readonly IReadOnlyList<HoldKey> All = new[] { HoldKey.Control, HoldKey.Alt, HoldKey.Shift, HoldKey.Win };

    /// <summary>存的「按住多久」认不出（导入的文件写了别的数）时按 1 秒（mac AppShortcuts.delay）。</summary>
    public static int Delay(int stored) => DelayChoices.Contains(stored) ? stored : DefaultDelay;

    /// <summary>存的「按住哪个键」认不出时按 Ctrl（mac holdKey 认不出按 ⌘）。</summary>
    public static HoldKey Parse(string? stored) => stored switch
    {
        "alt" => HoldKey.Alt,
        "shift" => HoldKey.Shift,
        "win" => HoldKey.Win,
        _ => HoldKey.Control,
    };

    /// <summary>存进设置的写法。</summary>
    public static string Key(HoldKey key) => key switch
    {
        HoldKey.Alt => "alt",
        HoldKey.Shift => "shift",
        HoldKey.Win => "win",
        _ => "control",
    };

    /// <summary>键上印的名字（也是快捷键写法里的那一段）。</summary>
    public static string Name(HoldKey key) => key switch
    {
        HoldKey.Alt => "Alt",
        HoldKey.Shift => "Shift",
        HoldKey.Win => "Win",
        _ => "Ctrl",
    };

    /// <summary>Raw Input 给的虚拟键 → 修饰键（不分左右）；不是修饰键 null。</summary>
    public static HoldKey? FromVirtualKey(uint virtualKey) => virtualKey switch
    {
        0x11 or 0xA2 or 0xA3 => HoldKey.Control,
        0x12 or 0xA4 or 0xA5 => HoldKey.Alt,
        0x10 or 0xA0 or 0xA1 => HoldKey.Shift,
        0x5B or 0x5C => HoldKey.Win,
        _ => null,
    };
}

/// <summary>状态机的一次变化：开始单独按住（At = 按下的时刻）或者这一次不算了。</summary>
public readonly record struct HoldChange(bool Began, long At);

/// <summary>
/// 「单独按住一个修饰键」（mac ModifierHold）：只看修饰键的变化，不分左右。只按着那一个时开始算（Began）；按着时又按了别的修饰键
/// 或普通键（Interrupt），这一次作废（Ended），要全部松开才重新算；全松开：Ended。按着时点了鼠标、滚了滚轮、前台换了，由调用方查。
/// </summary>
public sealed class ModifierHold
{
    private bool _spoiled;

    /// <summary>正按着的那一次的开始时刻（毫秒）。</summary>
    public long? Since { get; private set; }

    /// <summary>修饰键变了一次（held：变化之后按着的；key：认哪个键，每次现给——设置里换了键，下一次按下就按新的认）。</summary>
    public HoldChange? Handle(IReadOnlyCollection<HoldKey> held, HoldKey key, long time)
    {
        if (held.Count == 0)
        {
            _spoiled = false;
            return End(time);
        }

        if (_spoiled || held.Count != 1 || !held.Contains(key))
        {
            _spoiled = true;
            return End(time);
        }

        // 两边的同一个键换着按、按住的自动重复：还是同一次
        if (Since is not null)
        {
            return null;
        }

        Since = time;
        return new HoldChange(true, time);
    }

    /// <summary>按下了一个普通键（Ctrl+C 这种）：还按着修饰键时这一次作废、全松开之前都不算。</summary>
    public HoldChange? Interrupt(bool modifiersHeld, long time)
    {
        if (!modifiersHeld)
        {
            return null;
        }

        _spoiled = true;
        return End(time);
    }

    private HoldChange? End(long time)
    {
        if (Since is null)
        {
            return null;
        }

        Since = null;
        return new HoldChange(false, time);
    }
}

/// <summary>
/// 从哪一路读到的：经典菜单（GetMenu）、UI Automation 的菜单栏；窗口里带快捷键的按钮（UI Automation 的 AcceleratorKey、
/// 名字或提示里的「(Ctrl+X)」，Windows 11 自带的程序多是这样）；自带的常用快捷键表（AppShortcutsCatalog：菜单读不到的几个 Windows 自带程序和浏览器）。
/// </summary>
public enum MenuSource
{
    Classic,
    Automation,
    Control,
    Catalog,
}

/// <summary>
/// 菜单里的一项（mac MenuShortcut）。Menu：顶层菜单（文件、编辑……）；Path：顶层菜单和这一项之间的子菜单；Title：去掉了助记符
/// 和末尾「…」的标题；Keys：「Ctrl+S」，两段式的「Ctrl+K Ctrl+S」中间一个空格，没有快捷键的是空的（启动器搜菜单项时才收）；
/// Location：怎么找回它（菜单栏第几个，再一级级是菜单里第几项；执行时按它重新找、标题对得上才执行）。
/// CommandId：经典菜单项的命令号（执行时发 WM_COMMAND）。
/// </summary>
public sealed record MenuShortcut(string Menu, IReadOnlyList<string> Path, string Title, string Keys, IReadOnlyList<int> Location)
{
    /// <summary>标题末尾原来有「…」（读的时候去掉了，好搜）：面板里照菜单画回来（mac 改版 B3）。</summary>
    public bool HasEllipsis { get; init; }

    public MenuSource Source { get; init; }

    public uint CommandId { get; init; }

    /// <summary>面板里显示的标题。</summary>
    public string DisplayTitle => HasEllipsis ? Title + "…" : Title;

    /// <summary>认它的编号（选中项、搜索缓存按它认）。</summary>
    public string Id => Source switch
    {
        MenuSource.Classic => "c:",
        MenuSource.Control => "b:",
        MenuSource.Catalog => "k:",
        _ => "a:",
    } + string.Join(".", Location);
}

/// <summary>读一次的结果：Finished = false 是到点没读完或程序没响应（列的是读到的那些）；Unreadable：连菜单都没有。</summary>
public sealed record MenuReading(IReadOnlyList<MenuShortcut> Shortcuts, bool Finished = true, bool Unreadable = false)
{
    public static readonly MenuReading Empty = new(Array.Empty<MenuShortcut>());
}

public static class MenuText
{
    /// <summary>
    /// 经典菜单项的文字 → 标题、快捷键、末尾有没有「…」：「&amp;Save\tCtrl+S」→ (Save, Ctrl+S)；「另存为(&amp;A)...\tCtrl+Shift+S」→
    /// (另存为, Ctrl+Shift+S, …)。没有 Tab 的没有快捷键（""）；Tab 后面读不出的也算没有。
    /// </summary>
    public static (string Title, string Keys, bool Ellipsis) Classic(string raw)
    {
        var tab = raw.IndexOf('\t');
        var title = StripMnemonic(tab < 0 ? raw : raw[..tab]);
        var keys = tab < 0 ? string.Empty : Accelerator(raw[(tab + 1)..]) ?? string.Empty;
        return (Cleaned(title), keys, EndsWithEllipsis(title));
    }

    /// <summary>
    /// 去掉助记符：「&amp;Save」→ Save，「&amp;&amp;」是一个 &amp;；中日韩菜单常见的「文件(&amp;F)」整段「(&amp;F)」去掉。
    /// </summary>
    public static string StripMnemonic(string title)
    {
        var builder = new StringBuilder(title.Length);
        for (var index = 0; index < title.Length; index++)
        {
            var character = title[index];
            // 「(&F)」：左括号、&、一个字母或数字、右括号（前面的空白一起去掉）
            if (character == '(' && index + 3 < title.Length && title[index + 1] == '&' &&
                char.IsLetterOrDigit(title[index + 2]) && title[index + 3] == ')')
            {
                while (builder.Length > 0 && char.IsWhiteSpace(builder[^1]))
                {
                    builder.Length--;
                }

                index += 3;
                continue;
            }

            if (character == '&')
            {
                if (index + 1 < title.Length && title[index + 1] == '&')
                {
                    builder.Append('&');
                    index++;
                }

                continue;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    /// <summary>标题末尾有「…」「...」（mac endsWithEllipsis）。</summary>
    public static bool EndsWithEllipsis(string title)
    {
        var trimmed = title.Trim();
        return trimmed.EndsWith('…') || trimmed.EndsWith("...", StringComparison.Ordinal);
    }

    /// <summary>标题去掉两头空白和末尾的「…」「...」（mac cleaned）；零宽字符、方向标记一起去掉（资源管理器的按钮名后面带两个零宽空格）。</summary>
    public static string Cleaned(string title)
    {
        var result = title.Trim();
        if (result.AsSpan().IndexOfAny(Invisible) >= 0)
        {
            result = string.Concat(result.Where(character => !Invisible.Contains(character))).Trim();
        }

        foreach (var suffix in new[] { "…", "..." })
        {
            if (result.EndsWith(suffix, StringComparison.Ordinal))
            {
                result = result[..^suffix.Length].Trim();
            }
        }

        return result;
    }

    /// <summary>
    /// 快捷键的写法统一成「Ctrl+Shift+S」（经典菜单 Tab 后面那一段、UI Automation 的 AcceleratorKey 都走它）：修饰键认 Ctrl / Control /
    /// Ctl / Strg、Alt、Shift / Umschalt / Maj、Win（不分大小写，前后可以有空格），先后排成 Ctrl、Alt、Shift、Win；主键一个字母的大写，
    /// 几个常见的缩写换成全称（Del → Delete），别的照原样（F5、Num +）。「Ctrl+K, Ctrl+S」这种两段的（后一段也带修饰键才算；
    /// 「Ctrl+,」里的逗号是主键）中间一个空格。读不出主键的给 null。
    /// </summary>
    public static string? Accelerator(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        // ponytail: 逗号隔开的当两段式（VS 的写法）；有的程序用它列两个可选的组合，那时会画成两段，要细得按程序认
        var comma = trimmed.IndexOf(", ", StringComparison.Ordinal);
        if (comma > 0 && Chord(trimmed[..comma]) is { } first &&
            Chord(trimmed[(comma + 2)..]) is { } second && second.Contains('+'))
        {
            return first + " " + second;
        }

        return Chord(trimmed);
    }

    /// <summary>一段组合：前面的修饰键 + 主键。</summary>
    private static string? Chord(string text)
    {
        var modifiers = HotKeyModifiers.None;
        var rest = text.Trim();
        while (true)
        {
            var plus = rest.IndexOf('+');
            if (plus <= 0 || Modifier(rest[..plus].Trim()) is not { } modifier)
            {
                break;
            }

            modifiers |= modifier;
            rest = rest[(plus + 1)..].Trim();
        }

        if (rest.Length == 0 || (modifiers == HotKeyModifiers.None && Modifier(rest) is not null))
        {
            return null;
        }

        return Prefix(modifiers) + KeyName(rest);
    }

    private static HotKeyModifiers? Modifier(string word) => word.ToLowerInvariant() switch
    {
        "ctrl" or "control" or "ctl" or "strg" => HotKeyModifiers.Control,
        "alt" => HotKeyModifiers.Alt,
        "shift" or "umschalt" or "maj" or "shft" => HotKeyModifiers.Shift,
        "win" or "windows" => HotKeyModifiers.Win,
        _ => null,
    };

    /// <summary>修饰键的那一串（「Ctrl+Shift+」），先后同 HotKeyRules.Format。</summary>
    public static string Prefix(HotKeyModifiers modifiers)
    {
        var builder = new StringBuilder();
        if ((modifiers & HotKeyModifiers.Control) != 0)
        {
            builder.Append("Ctrl+");
        }

        if ((modifiers & HotKeyModifiers.Alt) != 0)
        {
            builder.Append("Alt+");
        }

        if ((modifiers & HotKeyModifiers.Shift) != 0)
        {
            builder.Append("Shift+");
        }

        if ((modifiers & HotKeyModifiers.Win) != 0)
        {
            builder.Append("Win+");
        }

        return builder.ToString();
    }

    /// <summary>主键的名字：一个字母的大写，F 键大写，几个缩写换成全称（和 HotKeyRules.KeyName 同一套叫法）。</summary>
    private static string KeyName(string key)
    {
        if (key.Length == 1)
        {
            return key.ToUpperInvariant();
        }

        var lower = key.ToLowerInvariant();
        if (lower.Length is 2 or 3 && lower[0] == 'f' && int.TryParse(lower[1..], out var number) && number is >= 1 and <= 24)
        {
            return "F" + number;
        }

        return lower switch
        {
            "del" or "delete" or "entf" => "Delete",
            "ins" or "insert" or "einfg" => "Insert",
            "esc" or "escape" => "Esc",
            "enter" or "return" => "Enter",
            "bksp" or "backspace" or "back" => "Backspace",
            "space" or "spacebar" => "Space",
            "tab" => "Tab",
            "home" => "Home",
            "end" => "End",
            "pgup" or "pageup" or "page up" => "PageUp",
            "pgdn" or "pgdown" or "pagedown" or "page down" => "PageDown",
            "left" => "Left",
            "right" => "Right",
            "up" => "Up",
            "down" => "Down",
            "plus" => "Plus",
            "minus" => "Minus",
            // 中文系统上 UI Automation 的 AcceleratorKey 把键名也翻了（资源管理器的「后退」是「Alt+向左键」）
            "向左键" or "左箭头" or "左方向键" => "Left",
            "向右键" or "右箭头" or "右方向键" => "Right",
            "向上键" or "上箭头" or "上方向键" => "Up",
            "向下键" or "下箭头" or "下方向键" => "Down",
            "空格键" or "空格" => "Space",
            "回车键" or "回车" => "Enter",
            "退格键" => "Backspace",
            "删除键" => "Delete",
            _ => key,
        };
    }

    /// <summary>零宽字符、方向标记（Cleaned 去掉的）。</summary>
    private const string Invisible = "​‌‍‎‏‪‫‬‭‮⁦⁧⁨⁩﻿";

    /// <summary>
    /// 名字、提示里末尾括着的快捷键（Windows 11 的按钮常这样写：资源管理器「刷新“下载”(F5)」、「…相关信息。(Ctrl+Alt+6)」、英文「Cut (Ctrl+X)」）
    /// → 前面那截和快捷键。只认像快捷键的：带修饰键的组合，或者 F1–F24（「(2)」「(beta)」不算）。多行的逐行看，第一行对上的算。
    /// </summary>
    public static (string Title, string Keys)? Hint(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length < 3 || line[^1] is not (')' or '）'))
            {
                continue;
            }

            var open = line.LastIndexOfAny(new[] { '(', '（' });
            if (open < 0 || Accelerator(line[(open + 1)..^1]) is not { } keys || !LooksLikeShortcut(keys))
            {
                continue;
            }

            return (line[..open].Trim(), keys);
        }

        return null;
    }

    /// <summary>像不像一个快捷键：第一段带修饰键，或者是 F1–F24。</summary>
    public static bool LooksLikeShortcut(string keys)
    {
        var (modifiers, key) = Split(keys.Split(' ')[0]);
        return modifiers.Count > 0 ||
               (key.Length is 2 or 3 && key[0] == 'F' && int.TryParse(key[1..], out var number) && number is >= 1 and <= 24);
    }

    /// <summary>
    /// 窗口里的一个按钮（UI Automation 的名字、AcceleratorKey、提示）→ 标题和快捷键：AcceleratorKey 有就用它，没有看名字、再看提示末尾括着的
    /// （Hint）；标题是名字去掉末尾那截快捷键、助记符和零宽字符，名字是空的用提示的前半截。没有快捷键、没有标题的给 null。
    /// </summary>
    public static (string Title, string Keys)? Control(string? name, string? accelerator, string? help)
    {
        var fromName = Hint(name);
        var fromHelp = Hint(help);
        var keys = (string.IsNullOrWhiteSpace(accelerator) ? null : Accelerator(accelerator!)) ?? fromName?.Keys ?? fromHelp?.Keys;
        var title = Cleaned(StripMnemonic(fromName?.Title ?? name ?? string.Empty));
        if (title.Length == 0)
        {
            title = Cleaned(StripMnemonic(fromHelp?.Title ?? string.Empty));
        }

        return keys is null || title.Length == 0 ? null : (title, keys);
    }

    /// <summary>
    /// 三路合成面板里的一份（菜单读不到的程序，Windows 自己加的两路）：程序自己的菜单在前（已经过 Merge）；自带的表里和菜单同一个组合的不要
    /// （程序自己菜单里写的为准）；窗口里的按钮排最后，和前面同一个组合的不要、按钮之间同一个组合的只留第一个。
    /// </summary>
    public static List<MenuShortcut> Combine(IEnumerable<MenuShortcut> menus, IEnumerable<MenuShortcut> catalog, IEnumerable<MenuShortcut> controls)
    {
        var result = menus.ToList();
        var taken = result.Select(item => item.Keys).Where(keys => keys.Length > 0).ToHashSet(StringComparer.Ordinal);
        result.AddRange(catalog.Where(item => item.Keys.Length == 0 || !taken.Contains(item.Keys)));
        taken.UnionWith(result.Select(item => item.Keys));
        result.AddRange(controls.Where(item => item.Keys.Length > 0 && taken.Add(item.Keys)));
        return result;
    }

    /// <summary>
    /// 「Ctrl+Shift+N」→ 要按的修饰键和虚拟键（自带的表那几行执行时照着按一遍）；两段式的「Ctrl+K Ctrl+S」给两段。读不出的给 null。
    /// HotKeyRules.TryParse 认的之外，再认 Plus / Minus（主键盘上的 = 和 -）、PageUp / PageDown / Home / End / Insert。
    /// </summary>
    public static IReadOnlyList<(HotKeyModifiers Modifiers, uint Key)>? Chords(string keys)
    {
        var result = new List<(HotKeyModifiers, uint)>();
        foreach (var part in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var (names, key) = Split(part);
            var modifiers = HotKeyModifiers.None;
            foreach (var name in names)
            {
                modifiers |= Modifier(name) ?? HotKeyModifiers.None;
            }

            uint virtualKey = key switch
            {
                "Plus" => 0xBB,
                "Minus" => 0xBD,
                "PageUp" => 0x21,
                "PageDown" => 0x22,
                "End" => 0x23,
                "Home" => 0x24,
                "Insert" => 0x2D,
                _ => HotKeyRules.TryParse(key, out var parsed, out _) ? parsed : 0,
            };
            if (virtualKey == 0)
            {
                return null;
            }

            result.Add((modifiers, virtualKey));
        }

        return result.Count == 0 ? null : result;
    }

    /// <summary>「Ctrl+Shift+S」→ ([Ctrl, Shift], S)；没有修饰键的整个当主键（mac MenuKeys.split）。两段式的只拆传进来的那一段。</summary>
    public static (IReadOnlyList<string> Modifiers, string Key) Split(string combo)
    {
        var modifiers = new List<string>();
        var rest = combo;
        foreach (var name in new[] { "Ctrl", "Alt", "Shift", "Win" })
        {
            if (rest.StartsWith(name + "+", StringComparison.Ordinal) && rest.Length > name.Length + 1)
            {
                modifiers.Add(name);
                rest = rest[(name.Length + 1)..];
            }
        }

        return (modifiers, rest);
    }

    /// <summary>
    /// 两路读到的合起来（mac 读的时候「同一处同名同组合的只留一条」）：经典菜单的在前；UI Automation 读到的和经典菜单里
    /// 同一个菜单、同一条路径、同名同组合的去掉。
    /// </summary>
    public static List<MenuShortcut> Merge(IEnumerable<MenuShortcut> classic, IEnumerable<MenuShortcut> automation)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<MenuShortcut>();
        foreach (var item in classic.Concat(automation))
        {
            var key = string.Join('\u001F', new[] { item.Menu }.Concat(item.Path).Append(item.Title).Append(item.Keys));
            if (seen.Add(key))
            {
                result.Add(item);
            }
        }

        return result;
    }
}
