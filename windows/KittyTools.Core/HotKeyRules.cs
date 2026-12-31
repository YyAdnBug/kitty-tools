// 热键录制规则（纯函数）。PLAN §5.3：
// - 至少带一个 Ctrl 或 Alt，或者单独一个 F1–F24；
// - 不收 Win 组合；
// - 拒绝通用键（Ctrl+C/V/X/Z/Y/A/S/F/W/T/N/P，带不带 Shift 都算；Alt+F4/Tab/Esc、Ctrl+Esc 等）。
//   带 Alt 的（Ctrl+Alt+A，很多截图工具的默认键）不是通用键，不拒（issue #29）。
using System.Text;

namespace KittyTools.Core;

[Flags]
public enum HotKeyModifiers : uint
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

public readonly record struct HotKeyValidation(bool Ok, string? Reason)
{
    public static HotKeyValidation Pass => new(true, null);

    public static HotKeyValidation Fail(string reason) => new(false, reason);
}

public static class HotKeyRules
{
    public const uint VkBack = 0x08;
    public const uint VkTab = 0x09;
    public const uint VkReturn = 0x0D;
    public const uint VkEscape = 0x1B;
    public const uint VkSpace = 0x20;
    public const uint VkLeft = 0x25;
    public const uint VkUp = 0x26;
    public const uint VkRight = 0x27;
    public const uint VkDown = 0x28;
    public const uint VkDelete = 0x2E;
    public const uint VkF1 = 0x70;
    public const uint VkF24 = 0x87;

    private static readonly HashSet<uint> GenericCtrlKeys = new()
    {
        'C', 'V', 'X', 'Z', 'Y', 'A', 'S', 'F', 'W', 'T', 'N', 'P',
    };

    public static HotKeyValidation Validate(uint virtualKey, HotKeyModifiers modifiers)
    {
        if (virtualKey == 0)
        {
            return HotKeyValidation.Fail(T("没有按键"));
        }

        // 连按两下 Ctrl / Alt / Shift（PLAN-v18 L9）：记成修饰键自己、不带修饰键
        if (IsDoubleTap(virtualKey, modifiers))
        {
            return HotKeyValidation.Pass;
        }

        if ((modifiers & HotKeyModifiers.Win) != 0)
        {
            return HotKeyValidation.Fail(T("不能使用 Win 键组合"));
        }

        if (IsModifierKey(virtualKey))
        {
            return HotKeyValidation.Fail(T("只能按修饰键本身"));
        }

        var hasCtrl = (modifiers & HotKeyModifiers.Control) != 0;
        var hasAlt = (modifiers & HotKeyModifiers.Alt) != 0;

        if (!hasCtrl && !hasAlt)
        {
            if (modifiers != HotKeyModifiers.None)
            {
                return HotKeyValidation.Fail(T("要带 Ctrl 或 Alt，或者单独一个 F1–F24"));
            }

            if (virtualKey is < VkF1 or > VkF24)
            {
                return HotKeyValidation.Fail(T("单独一个键只允许 F1–F24"));
            }
        }

        // Ctrl / Ctrl+Shift 加这几个字母是各应用的通用快捷键；Ctrl+Alt 加它们不是（issue #29：Ctrl+Alt+A 被挡掉了）
        if (hasCtrl && !hasAlt && IsGenericCtrlKey(virtualKey))
        {
            return HotKeyValidation.Fail(T("{0} 是应用里的通用快捷键", Format(virtualKey, modifiers)));
        }

        if (hasAlt && virtualKey is 0x73 or VkTab or VkEscape) // F4 / Tab / Esc
        {
            return HotKeyValidation.Fail(T("{0} 是系统快捷键", Format(virtualKey, modifiers)));
        }

        if (hasCtrl && virtualKey == VkEscape)
        {
            return HotKeyValidation.Fail(T("Ctrl+Esc 是系统快捷键"));
        }

        if (hasCtrl && hasAlt && virtualKey == VkDelete)
        {
            return HotKeyValidation.Fail(T("Ctrl+Alt+Delete 是系统保留组合"));
        }

        if (hasCtrl && (modifiers & HotKeyModifiers.Shift) != 0 && virtualKey == VkEscape)
        {
            return HotKeyValidation.Fail(T("Ctrl+Shift+Esc 是系统快捷键"));
        }

        return HotKeyValidation.Pass;
    }

    /// <summary>连按两下修饰键（PLAN-v18 L9 / D6）：Ctrl、Alt、Shift 自己的虚拟键、不带修饰键（Win 不认）。</summary>
    public static bool IsDoubleTap(uint virtualKey, HotKeyModifiers modifiers)
        => modifiers == HotKeyModifiers.None && virtualKey is 0x10 or 0x11 or 0x12;

    /// <summary>录上连按两下之后那一行下面的提醒（D6）；Ctrl 没有。</summary>
    public static string? DoubleTapHint(uint virtualKey) => virtualKey switch
    {
        0x12 => T("很多软件里单按 Alt 会先激活菜单栏，连按两下会开了又关"),
        0x10 => T("中文输入法里单按 Shift 切中英文，连按两下会切过去再切回来"),
        _ => null,
    };

    /// <summary>
    /// 录上之后那一行下面的提醒：连按两下 Alt / Shift 的副作用（D6），和 Ctrl+空格（issue #66：中文输入法常拿它切换输入法，
    /// 注册成全局热键后切换就到不了输入法；照样让设，只提醒）。没有要提醒的 null。
    /// </summary>
    public static string? Hint(uint virtualKey, HotKeyModifiers modifiers)
    {
        if (IsDoubleTap(virtualKey, modifiers))
        {
            return DoubleTapHint(virtualKey);
        }

        return virtualKey == VkSpace && modifiers == HotKeyModifiers.Control
            ? T("中文输入法常用 Ctrl+Space 切换输入法，设成它以后这个切换就不起作用了，代码编辑器里的 Ctrl+Space 补全也一样")
            : null;
    }

    private static string DoubleTapName(uint virtualKey) => virtualKey switch
    {
        0x11 => "Ctrl",
        0x12 => "Alt",
        _ => "Shift",
    };

    public static bool IsModifierKey(uint virtualKey)
        => virtualKey is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or >= 0xA0 and <= 0xA5;

    public static bool IsGenericCtrlKey(uint virtualKey) => GenericCtrlKeys.Contains(virtualKey);

    public static string Format(uint virtualKey, HotKeyModifiers modifiers)
    {
        if (IsDoubleTap(virtualKey, modifiers))
        {
            // 「Ctrl+Ctrl」：键帽拆成两个 Ctrl，导出导入照这个写法读回来
            return DoubleTapName(virtualKey) + "+" + DoubleTapName(virtualKey);
        }

        return ModifierPrefix(modifiers) + KeyName(virtualKey);
    }

    /// <summary>组合前面的「Ctrl+Alt+」；没有修饰键是空的（鼠标按键「Alt+侧键 4」也用它）。</summary>
    public static string ModifierPrefix(HotKeyModifiers modifiers)
    {
        var sb = new StringBuilder(24);
        if ((modifiers & HotKeyModifiers.Control) != 0) sb.Append("Ctrl+");
        if ((modifiers & HotKeyModifiers.Alt) != 0) sb.Append("Alt+");
        if ((modifiers & HotKeyModifiers.Shift) != 0) sb.Append("Shift+");
        if ((modifiers & HotKeyModifiers.Win) != 0) sb.Append("Win+");
        return sb.ToString();
    }

    /// <summary>把 <see cref="Format"/> 写出来的「Ctrl+Alt+K」读回来（导入导出的文件里用这个写法）。</summary>
    public static bool TryParse(string text, out uint virtualKey, out HotKeyModifiers modifiers)
    {
        virtualKey = 0;
        modifiers = HotKeyModifiers.None;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        foreach (var part in parts[..^1])
        {
            modifiers |= part switch
            {
                "Ctrl" or "Control" => HotKeyModifiers.Control,
                "Alt" => HotKeyModifiers.Alt,
                "Shift" => HotKeyModifiers.Shift,
                "Win" => HotKeyModifiers.Win,
                _ => 0,
            };
        }

        var key = parts[^1];
        // 「Ctrl+Ctrl」：连按两下（前面只有同一个修饰键）
        if (parts.Length == 2 && key is "Ctrl" or "Alt" or "Shift" && parts[0] == key)
        {
            virtualKey = key switch { "Ctrl" => 0x11u, "Alt" => 0x12u, _ => 0x10u };
            modifiers = HotKeyModifiers.None;
            return true;
        }

        if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0]))
        {
            virtualKey = char.ToUpperInvariant(key[0]);
            return true;
        }

        if (key.Length is 2 or 3 && (key[0] is 'F' or 'f') &&
            int.TryParse(key[1..], out var function) && function is >= 1 and <= 24)
        {
            virtualKey = (uint)(VkF1 + function - 1);
            return true;
        }

        // KeyName 写出来的「VK6B」（小键盘这些没名字的键）读回去（截图时的键能录任意键，PLAN-v18 S3）
        if (key.Length == 4 && key.StartsWith("VK", StringComparison.Ordinal) &&
            uint.TryParse(key[2..], System.Globalization.NumberStyles.HexNumber, null, out var raw) && raw is > 0 and < 0x100)
        {
            virtualKey = raw;
            return true;
        }

        virtualKey = key switch
        {
            ";" => 0xBA,
            "=" => 0xBB,
            "," => 0xBC,
            "-" => 0xBD,
            "." => 0xBE,
            "/" => 0xBF,
            "`" => 0xC0,
            "[" => 0xDB,
            "\\" => 0xDC,
            "]" => 0xDD,
            "'" => 0xDE,
            "Space" => VkSpace,
            "Tab" => VkTab,
            "Enter" => VkReturn,
            "Esc" or "Escape" => VkEscape,
            "Backspace" => VkBack,
            "Delete" => VkDelete,
            "Left" => VkLeft,
            "Up" => VkUp,
            "Right" => VkRight,
            "Down" => VkDown,
            "PageUp" => 0x21,
            "PageDown" => 0x22,
            "End" => 0x23,
            "Home" => 0x24,
            "PrtScn" => 0x2C,
            "Insert" => 0x2D,
            _ => 0,
        };
        return virtualKey != 0;
    }

    public static string KeyName(uint virtualKey) => virtualKey switch
    {
        >= 0x30 and <= 0x39 => ((char)virtualKey).ToString(),
        >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= VkF1 and <= VkF24 => $"F{virtualKey - VkF1 + 1}",
        VkSpace => "Space",
        VkTab => "Tab",
        VkReturn => "Enter",
        VkEscape => "Esc",
        VkBack => "Backspace",
        VkDelete => "Delete",
        VkLeft => "Left",
        VkUp => "Up",
        VkRight => "Right",
        VkDown => "Down",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x23 => "End",
        0x24 => "Home",
        0x2C => "PrtScn",
        0x2D => "Insert",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"VK{virtualKey:X2}",
    };

    /// <summary>
    /// 几个功能合一节的节名（快捷键页、主界面，PLAN-v29 C1，照 mac HotKeyAction.visibleSections，fe98a71c）：owners 是这一节归的功能、
    /// left 是开着的那几个（都是功能名、按先后不重复）。只剩一个时是它的名字；三个合一节的（剪贴板、片段与启动器）关掉一个时剩下两个连起来
    /// （「片段与启动器」）；别的照原来的节名。
    /// </summary>
    public static string SectionTitle(string title, IReadOnlyList<string> owners, IReadOnlyList<string> left)
        => owners.Count > 1 && left.Count == 1 ? left[0]
            : owners.Count > 2 && left.Count == 2 ? T("{0}与{1}", left[0], left[1])
            : title;

    /// <summary>
    /// 标点那几颗键在这台电脑的键盘布局上印的字（App 端接 MapVirtualKeyEx；单测和没接上时按美式键盘写）：键码是位置无关的「OEM 键」，
    /// 德语键盘上 0xBA 是 Ü 不是分号（PLAN-v73 R463，mac 按布局显示字母）。字母、数字的键码本来就跟着布局走，不用问。
    /// </summary>
    public static Func<uint, char>? PrintedKey { get; set; }

    private static string? PrintedName(uint virtualKey)
        => virtualKey is >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2 && PrintedKey?.Invoke(virtualKey) is { } printed && printed > ' '
            ? printed == '+' ? "＋" : char.ToUpperInvariant(printed).ToString()
            : null;

    /// <summary>
    /// 界面上写的组合：同 <see cref="Format"/>，方向键写成 ← ↑ → ↓（照 mac），小键盘、媒体键写名字（Format 里是「VK6B」这样）。
    /// 小键盘的加号写全角：键帽是按「+」拆开画的。只管显示：存、比、导出、同步都用 Format，读得回来的也只有它。
    /// </summary>
    public static string Display(uint virtualKey, HotKeyModifiers modifiers)
    {
        var text = Format(virtualKey, modifiers);
        var name = virtualKey switch
        {
            VkLeft => "←",
            VkUp => "↑",
            VkRight => "→",
            VkDown => "↓",
            >= 0x60 and <= 0x69 => $"Num {virtualKey - 0x60}",
            0x6A => "Num *",
            0x6B => "Num ＋",
            0x6D => "Num -",
            0x6E => "Num .",
            0x6F => "Num /",
            0x13 => "Pause",
            0x5D => "Menu",
            0xA6 => "Browser Back",
            0xA7 => "Browser Forward",
            0xA8 => "Browser Refresh",
            0xAD => "Volume Mute",
            0xAE => "Volume Down",
            0xAF => "Volume Up",
            0xB0 => "Next Track",
            0xB1 => "Previous Track",
            0xB2 => "Stop",
            0xB3 => "Play/Pause",
            0x0C => "Clear",
            0x14 => "Caps Lock",
            0x90 => "Num Lock",
            0x91 => "Scroll Lock",
            // 日文、韩文键盘多出来的几颗：照键帽上印的写，不翻（mac 的英数、かな 同，PLAN-v73 R463）
            0x15 => "한/영",
            0x19 => "한자",
            0x1C => "変換",
            0x1D => "無変換",
            0xF0 => "英数",
            0xF1 or 0xF2 => "かな",
            0xF3 or 0xF4 => "半角/全角",
            _ => PrintedName(virtualKey),
        };
        return name is null ? text : text[..^KeyName(virtualKey).Length] + name;
    }
}
