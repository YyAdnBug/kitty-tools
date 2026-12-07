// 「用 Win+V 打开剪贴板」的按键判断（issue #66，纯函数配单测；低级钩子在 App 的 Shell/WinVHook.cs）：
// 只认 Win+V 本身（还按着 Ctrl / Alt / Shift 的放过，留给系统和别的程序）；注入的放过（Kitty 自己发的、别的工具重映射出来的）。
// 吞了那一下按下，按住不放的自动重复和松开也一起吞（不然前台程序收到一个没头的 V 松开）；没吞按下的松开照常放过。
namespace KittyTools.Core;

public sealed class WinVKey
{
    public const uint VkV = 0x56;

    private bool _swallowing;

    /// <summary>
    /// 钩子收到一下按键：返回这一下吞不吞、要不要打开剪贴板。winDown / otherModifiersDown 是这一下之前 Win、Ctrl / Alt / Shift 按没按着。
    /// </summary>
    public (bool Swallow, bool Fire) Feed(uint virtualKey, bool down, bool injected, bool winDown, bool otherModifiersDown)
    {
        if (virtualKey != VkV || injected)
        {
            return (false, false);
        }

        if (!down)
        {
            var swallowed = _swallowing;
            _swallowing = false;
            return (swallowed, false);
        }

        if (_swallowing)
        {
            return (true, false);
        }

        if (!winDown || otherModifiersDown)
        {
            return (false, false);
        }

        _swallowing = true;
        return (true, true);
    }
}
