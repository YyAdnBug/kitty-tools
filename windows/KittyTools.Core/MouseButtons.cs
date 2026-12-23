// 鼠标中键、侧键当快捷键（PLAN-v56，照 mac Shell/MouseButtons.swift 和 TrackpadGestureTarget，issue #92）的纯函数，单测锁住（MouseButtonsTests）：
// 键和修饰键的写法、设置里那一段的读写、按下抬起成对吞、哪个程序让出哪几颗、设置页列哪几行、橙字。
// 接键在 App 的 Shell/MouseHook.cs（和平滑滚动共用的低级鼠标钩子），做那一下在 Shell/MouseButtonsHost.cs。
// - 键号照 mac 从 1 数：左键 1、右键 2（不能设）、中键 3、侧键 4 / 5（XBUTTON1 / XBUTTON2）。Windows 的鼠标消息只有这两颗侧键，
//   6 以上的号读得进来、不会响（鼠标上更多的键由厂商驱动变成键盘按键，到上面直接录）。
// - 修饰键完全对上才算；位用 HotKeyModifiers（Ctrl 1、Alt 2、Shift 4、Win 8）。mac 是 Carbon 的位，所以这一段两边不通用：不同步，导出用自己的键名。
// - 设置里一行一颗键：「4=action:clipboard」「3.2=command:system:lock」「5=keys:39.1」（虚拟键码.修饰键）「4.1=system:missionControl」；
//   「keys:」= 选了「发送快捷键」还没录。认不出的行原样留着、排在后面（更新版本加的写法，退回来不丢）。
using System.Globalization;

namespace KittyTools.Core;

/// <summary>一颗鼠标键加修饰键。用 Of / Parse 建（键号、修饰键夹过）。</summary>
public readonly record struct MouseButton(int Number, HotKeyModifiers Modifiers = HotKeyModifiers.None) : IComparable<MouseButton>
{
    public const int Middle = 3;

    /// <summary>能设的最大键号（同 mac；再大的不认）。</summary>
    public const int Last = 32;

    private const HotKeyModifiers Known = HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift | HotKeyModifiers.Win;

    /// <summary>左右键、超界的键号、不认识的修饰键位是 null。</summary>
    public static MouseButton? Of(int number, HotKeyModifiers modifiers = HotKeyModifiers.None)
        => number is >= Middle and <= Last && (modifiers & ~Known) == 0 ? new MouseButton(number, modifiers) : null;

    /// <summary>设置里一行等号前面那截：「4」「3.2」。</summary>
    public static MouseButton? Parse(string key)
    {
        var parts = key.Split('.');
        if (parts.Length > 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        uint modifiers = 0;
        return parts.Length == 2 && !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out modifiers)
            ? null
            : Of(number, (HotKeyModifiers)modifiers);
    }

    public string Key => Modifiers == HotKeyModifiers.None
        ? Number.ToString(CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{Number}.{(uint)Modifiers}");

    /// <summary>键的名字：中键、侧键 4、侧键 5、鼠标键 6……</summary>
    public string Name => Number switch
    {
        Middle => T("中键"),
        4 or 5 => T("侧键 {0}", Number),
        _ => T("鼠标键 {0}", Number),
    };

    /// <summary>例如「Alt+侧键 4」（修饰键的写法同 HotKeyRules.Format，键帽按「+」拆）。</summary>
    public string Display => HotKeyRules.ModifierPrefix(Modifiers) + Name;

    /// <summary>设置页、速查表里的先后：按键号，同一颗键不带修饰键的在前。</summary>
    public int CompareTo(MouseButton other)
        => Number != other.Number ? Number.CompareTo(other.Number) : ((uint)Modifiers).CompareTo((uint)other.Modifiers);
}

public enum MouseTargetKind
{
    /// <summary>全局动作（快捷键页的那些）。</summary>
    Action,

    /// <summary>启动器命令。</summary>
    Command,

    /// <summary>发一个快捷键给前台程序；Key 是 0 = 还没录。</summary>
    Keys,

    /// <summary>系统动作（MouseSystemActions）。</summary>
    System,
}

/// <summary>按下做什么（写法同 mac TrackpadGestureTarget）。Id 是动作 / 命令 / 系统动作的编号，发送快捷键时是空的。</summary>
public readonly record struct MouseTarget(MouseTargetKind Kind, string Id, uint Key = 0, HotKeyModifiers Modifiers = HotKeyModifiers.None)
{
    /// <summary>选了「发送快捷键」还没录。</summary>
    public static readonly MouseTarget Unrecorded = new(MouseTargetKind.Keys, string.Empty);

    public static MouseTarget ForAction(string action) => new(MouseTargetKind.Action, action);

    public static MouseTarget ForCommand(string command) => new(MouseTargetKind.Command, command);

    public static MouseTarget ForKeys(uint key, HotKeyModifiers modifiers) => new(MouseTargetKind.Keys, string.Empty, key, modifiers);

    public static MouseTarget ForSystem(string id) => new(MouseTargetKind.System, id);

    /// <summary>设置里一行等号后面那截；认不出的 null。actions 是全部全局动作的编号。</summary>
    public static MouseTarget? Parse(string stored, IReadOnlyCollection<string> actions)
    {
        var colon = stored.IndexOf(':');
        if (colon < 0)
        {
            return null;
        }

        var value = stored[(colon + 1)..];
        switch (stored[..colon])
        {
            case "action":
                return actions.Contains(value) ? ForAction(value) : null;
            case "command":
                return value.Length > 0 ? ForCommand(value) : null;
            case "keys":
                if (value.Length == 0)
                {
                    return Unrecorded;
                }

                var parts = value.Split('.');
                return parts.Length == 2 &&
                    uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var key) && key is > 0 and < 0xFF &&
                    uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var modifiers) && modifiers < 16
                    ? ForKeys(key, (HotKeyModifiers)modifiers)
                    : null;
            case "system":
                return MouseSystemActions.All.Contains(value) ? ForSystem(value) : null;
            default:
                return null;
        }
    }

    public string Stored => Kind switch
    {
        MouseTargetKind.Action => "action:" + Id,
        MouseTargetKind.Command => "command:" + Id,
        MouseTargetKind.System => "system:" + Id,
        _ => Key == 0 ? "keys:" : string.Create(CultureInfo.InvariantCulture, $"keys:{Key}.{(uint)Modifiers}"),
    };

    /// <summary>「在这些应用里停用」停了它：动作看那一条停没停它，命令、快捷键、系统动作只跟「全部」（同命令的快捷键）。</summary>
    public bool IsBlocked(HotKeyBlockRule? rule)
        => rule is not null && (Kind == MouseTargetKind.Action ? rule.Blocks(Id) : rule.BlocksCommands);
}

/// <summary>
/// 「系统」那一组（mac TrackpadSystemAction 六种换成 Windows 的，意思一样的编号照旧，另加显示桌面和左右切换桌面；PLAN-v56 §1）。
/// 都是发系统自己的快捷键；截图工具没有快捷键能打开它的窗口，由执行层启动它。
/// </summary>
public static class MouseSystemActions
{
    public const string Mute = "mute";
    public const string CaptureSelection = "captureSelection";
    public const string CaptureScreen = "captureScreen";
    public const string CaptureTool = "captureToolbar";
    public const string Fullscreen = "fullscreen";
    public const string TaskView = "missionControl";
    public const string ShowDesktop = "showDesktop";
    public const string DesktopLeft = "desktopLeft";
    public const string DesktopRight = "desktopRight";

    /// <summary>菜单里的先后。</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        Mute, CaptureSelection, CaptureScreen, CaptureTool, Fullscreen, TaskView, ShowDesktop, DesktopLeft, DesktopRight,
    };

    public static string Title(string id) => id switch
    {
        Mute => T("静音 / 取消静音"),
        CaptureSelection => T("系统截图：选区"),
        CaptureScreen => T("系统截图：整个屏幕"),
        CaptureTool => T("打开系统的截图工具"),
        Fullscreen => T("切换全屏（F11）"),
        TaskView => T("任务视图"),
        ShowDesktop => T("显示桌面"),
        DesktopLeft => T("切换到左边的桌面"),
        DesktopRight => T("切换到右边的桌面"),
        _ => id,
    };

    /// <summary>发哪个组合；null = 不是发键的（截图工具）。</summary>
    public static (HotKeyModifiers Modifiers, uint Key)? Chord(string id) => id switch
    {
        Mute => (HotKeyModifiers.None, 0xAD), // VK_VOLUME_MUTE
        CaptureSelection => (HotKeyModifiers.Win | HotKeyModifiers.Shift, 'S'),
        CaptureScreen => (HotKeyModifiers.Win, 0x2C), // Win+PrtScn：整屏存进「图片 › 屏幕截图」
        Fullscreen => (HotKeyModifiers.None, 0x7A), // F11
        TaskView => (HotKeyModifiers.Win, HotKeyRules.VkTab),
        ShowDesktop => (HotKeyModifiers.Win, 'D'),
        DesktopLeft => (HotKeyModifiers.Control | HotKeyModifiers.Win, HotKeyRules.VkLeft),
        DesktopRight => (HotKeyModifiers.Control | HotKeyModifiers.Win, HotKeyRules.VkRight),
        _ => null,
    };
}

/// <summary>设置里那一段：认得的键 → 目标，加上认不出、原样留着的行（mac MouseButtonBindings）。</summary>
public sealed class MouseButtonBindings
{
    /// <summary>最多读这么多行（导入来的再多也不看）。</summary>
    public const int MaxLines = 64;

    /// <summary>最长这么多个字（导入时超过的整段不收）。</summary>
    public const int MaxLength = 16 * 1024;

    private readonly SortedDictionary<MouseButton, MouseTarget> _targets = new();
    private readonly List<string> _unknown = new();

    private MouseButtonBindings()
    {
    }

    public static MouseButtonBindings Parse(string? text, IReadOnlyCollection<string> actions)
    {
        var bindings = new MouseButtonBindings();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(MaxLines))
        {
            var equals = line.IndexOf('=');
            if (equals <= 0 || !seen.Add(line[..equals]))
            {
                continue;
            }

            var button = MouseButton.Parse(line[..equals]);
            // 同一颗键换个写法（「4.0」和「4」）也只认第一行
            if (button is { } known && bindings._targets.ContainsKey(known))
            {
                continue;
            }

            if (button is { } key && MouseTarget.Parse(line[(equals + 1)..], actions) is { } target)
            {
                bindings._targets[key] = target;
            }
            else
            {
                bindings._unknown.Add(line);
            }
        }

        return bindings;
    }

    /// <summary>写回设置的样子：认得的按键号排，认不出的照原来的先后排在后面。</summary>
    public string Text => string.Join("\n", _targets.Select(pair => pair.Key.Key + "=" + pair.Value.Stored).Concat(_unknown));

    /// <summary>设了的键，按键号排。</summary>
    public IReadOnlyList<MouseButton> Buttons => _targets.Keys.ToList();

    /// <summary>改一颗（null = 不设）：这颗键原来写的认不出的行一起换掉。</summary>
    public MouseTarget? this[MouseButton button]
    {
        get => _targets.TryGetValue(button, out var target) ? target : null;
        set
        {
            _unknown.RemoveAll(line => line.StartsWith(button.Key + "=", StringComparison.Ordinal));
            if (value is { } target)
            {
                _targets[button] = target;
            }
            else
            {
                _targets.Remove(button);
            }
        }
    }

    /// <summary>从存着的那一段现读、改一颗、写回（录好发送的快捷键、菜单里选了一项）。</summary>
    public static string Change(string? text, MouseButton button, MouseTarget? target, IReadOnlyCollection<string> actions)
    {
        var fresh = Parse(text, actions);
        fresh[button] = target;
        return fresh.Text;
    }

    /// <summary>此刻用得上的那几颗：发送的快捷键录好了，动作的功能、命令的启动器开着（isOn 由执行层给）。</summary>
    public IReadOnlyDictionary<MouseButton, MouseTarget> Active(Func<MouseTarget, bool> isOn)
        => _targets.Where(pair => (pair.Value.Kind != MouseTargetKind.Keys || pair.Value.Key != 0) && isOn(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
}

/// <summary>
/// 一次按键吞不吞（mac MouseCapture）：按下时决定，抬起跟着按下走，不给程序一个没头或没尾的。Windows 上按着拖没有单独的消息
/// （只有指针移动，那个从来不拦），所以没有 mac 的「拖动」那一支。只在钩子线程上碰。
/// </summary>
public struct MouseCapture
{
    /// <summary>按下时吞了、还没抬起的键（一位一颗）。</summary>
    private uint _held;

    public readonly bool IsEmpty => _held == 0;

    /// <summary>按下了：takes = 归不归 Kitty。上一次的抬起没收到（钩子被系统摘掉过一阵）时这一下重新算，别把这次的抬起白吞了。</summary>
    public bool Down(int number, bool takes)
    {
        _held = takes ? _held | Bit(number) : _held & ~Bit(number);
        return takes;
    }

    /// <summary>抬起了：按下时吞了的这一下也吞。</summary>
    public bool Up(int number)
    {
        var held = (_held & Bit(number)) != 0;
        _held &= ~Bit(number);
        return held;
    }

    private static uint Bit(int number) => 1u << (number - 1);
}

public static class MouseButtonRules
{
    /// <summary>设置页一直列着的三行：中键、侧键 4、侧键 5（不带修饰键）。</summary>
    public static readonly IReadOnlyList<MouseButton> FixedRows = new[] { new MouseButton(3), new MouseButton(4), new MouseButton(5) };

    /// <summary>列哪几行：固定的三行、设了的、刚按出来还没选的，按键号排。</summary>
    public static IReadOnlyList<MouseButton> Rows(IEnumerable<MouseButton> bound, MouseButton? pending)
        => FixedRows.Concat(bound).Concat(pending is { } button ? new[] { button } : Array.Empty<MouseButton>()).Distinct().Order().ToList();

    /// <summary>
    /// 这个程序让不让出这颗键（exe 是**指针下面**那扇窗口的程序，不看前台）：自带的虚拟机、远程桌面和全屏游戏全让出；
    /// 快捷键页「在这些应用里停用」停了它的（MouseTarget.IsBlocked）。
    /// </summary>
    public static bool Yields(string? exe, MouseTarget target, IEnumerable<string>? blocked, IReadOnlyList<string> actions, bool fullScreenGame)
        => fullScreenGame ||
           (exe is { Length: > 0 } name &&
            (ScrollSmoothing.BuiltInExcluded.Contains(name) || target.IsBlocked(HotKeyBlock.RuleFor(name, blocked, actions))));

    /// <summary>设了这个动作的鼠标键（速查表和键盘组合并排写）。</summary>
    public static IEnumerable<string> KeysOf(string action, MouseButtonBindings bindings)
        => bindings.Buttons.Where(button => bindings[button] is { Kind: MouseTargetKind.Action } target && target.Id == action)
            .Select(button => button.Display);

    /// <summary>
    /// 认得出的、也会改鼠标按键的工具（进程名，不带 .exe；界面上只写它自己的名字，不写进文案）：同一颗键两边都设了只有一边生效。
    /// ponytail: 只列了进程名确定的这一个；鼠标厂商的驱动各家各版本后台进程名不一，没列（同 mac）。
    /// </summary>
    public static readonly IReadOnlyList<(string Process, string Name)> OtherTools = new[] { ("XMouseButtonControl", "X-Mouse Button Control") };

    /// <summary>这一节最上面的橙字（mac MouseButtonsSection.warning）：设了键才说；没有要说的是 null。Windows 不用授权，没有「去授权」那一句。</summary>
    public static string? Warning(bool failed, IReadOnlyList<string> others, bool bound)
    {
        if (!bound)
        {
            return null;
        }

        var lines = new List<string>();
        if (failed)
        {
            lines.Add(T("接不住鼠标键：系统没让装上鼠标钩子。退出 Kitty Tools 再打开试试。"));
        }

        if (others.Count > 0)
        {
            lines.Add(T("「{0}」也在处理鼠标按键：同一颗键两边都设了的话只有一边生效，用这里的就把那边的这颗键留空。",
                string.Join(L10n.Id("list.quoted", "」「"), others)));
        }

        return lines.Count == 0 ? null : string.Join("\n", lines);
    }
}
