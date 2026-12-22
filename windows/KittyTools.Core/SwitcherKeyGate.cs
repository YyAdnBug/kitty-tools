// 窗口切换器（插件，PLAN-v55）的低级键盘钩子里「这一下吞掉还是放过去、要不要告诉界面线程」的判断（纯逻辑，配单测；钩子本身在
// WindowSwitcher/SwitcherHook.cs，照 WinVKey 的写法分开放）。两种时候要拦：
// - Capturing：面板开着、打开它的修饰键还按着——这时候系统会把 Alt+Tab、Alt+Esc、Alt+空格 抢在前面拿走，前台也可能还没换过来，
//   所以除了修饰键、音量 / 媒体 / 锁定键、PrintScreen 和本 App 别的快捷键（照旧归它们：按了面板先收起），别的键一律吞掉、交给面板认；
// - Replace（「换掉系统的 Alt+Tab」开着）：Alt+Tab、Alt+Shift+Tab 吞掉、打开面板；带 Ctrl（Ctrl+Alt+Tab 是系统「一直开着」的那种，也是
//   AltGr+Tab）、带 Win 的不管。
// 吞了按下就连它的抬起一起吞（系统没见过按下，不该冒出一个抬起）。
namespace KittyTools.Core;

public enum SwitcherKeySignal
{
    /// <summary>不关我们的事。</summary>
    None,

    /// <summary>按了 Alt+Tab：打开面板，已经开着就挑下一张。</summary>
    Open,

    /// <summary>面板开着时按的键。</summary>
    Key,

    /// <summary>松开了一个修饰键。</summary>
    Released,
}

/// <summary>Repeat：按住不放连着来的。</summary>
public readonly record struct SwitcherKeyVerdict(bool Swallow, SwitcherKeySignal Signal = SwitcherKeySignal.None, bool Repeat = false);

public sealed class SwitcherKeyGate
{
    private const uint VkTab = 0x09;

    /// <summary>按下时吞掉了、还没抬起的键。</summary>
    private readonly HashSet<uint> _swallowed = new();

    /// <summary>
    /// 一下键（按下、连着来的按下、抬起）。own：我们自己发的；pressed：这一下之前按着的修饰键；owned：这个组合是不是本 App 别的快捷键。
    /// </summary>
    public SwitcherKeyVerdict Feed(
        uint key, bool down, bool own, HotKeyModifiers pressed, bool replace, bool capturing, Func<HotKeyChord, bool> owned)
    {
        if (own)
        {
            return default;
        }

        if (ModifierOf(key) != HotKeyModifiers.None)
        {
            return new(false, !down && capturing ? SwitcherKeySignal.Released : SwitcherKeySignal.None);
        }

        if (!down)
        {
            return new(_swallowed.Remove(key));
        }

        if (capturing)
        {
            if (PassesThrough(key) || owned(new(key, pressed)))
            {
                return default;
            }

            return new(true, SwitcherKeySignal.Key, Repeat: !_swallowed.Add(key));
        }

        if (replace && key == VkTab && (pressed & ~HotKeyModifiers.Shift) == HotKeyModifiers.Alt)
        {
            return new(true, SwitcherKeySignal.Open, Repeat: !_swallowed.Add(key));
        }

        // 这一下放过去了：前面吞过它的按下、没等到抬起（钩子换过）的话，别把以后的抬起吞掉
        _swallowed.Remove(key);
        return default;
    }

    /// <summary>这个键是哪个修饰键（左右都算），不是给 None。</summary>
    public static HotKeyModifiers ModifierOf(uint key) => key switch
    {
        0x10 or 0xA0 or 0xA1 => HotKeyModifiers.Shift,
        0x11 or 0xA2 or 0xA3 => HotKeyModifiers.Control,
        0x12 or 0xA4 or 0xA5 => HotKeyModifiers.Alt,
        0x5B or 0x5C => HotKeyModifiers.Win,
        _ => HotKeyModifiers.None,
    };

    /// <summary>大写锁定、数字锁定、滚动锁定、PrintScreen、浏览器 / 音量 / 媒体键：面板开着也照常用。</summary>
    private static bool PassesThrough(uint key) => key is 0x14 or 0x2C or 0x90 or 0x91 or (>= 0xA6 and <= 0xB7);
}
