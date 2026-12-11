// 临时 Esc（PLAN-v43 R229，mac 第七轮体检 E14 HotKeyCenter.registerEscape / unregisterEscape）：录屏倒数、延时截图倒数、录音待录条都要
// 临时抢一个不带修饰键的 Esc（它们的界面不拿键盘）。原来各自 RegisterHotKey(VK_ESCAPE)，同一个组合第二次注册不上——延时截图倒数时
// 打开录音条、或者反过来，后来的那个没有 Esc；先挂的那方结束时一注销，剩下的也没了。
// 现在只注册一次（摞里有人就挂着、摞空了才注销），按下时交给最上面那个（Core/EscapeStack.cs）；注销只拿掉自己的。
// 挂着时别的程序都收不到 Esc：只在倒数那几秒、待录条开着且前台没换时挂。
// 角落缩略图、晾衣绳悬停时的 Esc 也挂在这里（并 PLAN-v38 时改的，PLAN-v43 R229）；它们的 Ctrl+C / Ctrl+S 等别的键还是自己注册。
// 按住不放的自动重复只认第一下（MOD_NOREPEAT）：晾衣绳的 Esc 先收大图、再按才收绳子，按住不该一下子两步都做了。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;

namespace KittyTools;

internal static class EscapeKey
{
    /// <summary>热键编号：不和动作、截图、卡片的那些撞（930 / 931 原来是倒数和延时截图各自的）。</summary>
    public const int HotKeyId = 929;

    private static readonly EscapeStack Stack = new();
    private static bool _registered;

    /// <summary>挂上，交回标识（注销时交回来）；null = 没注册上（别的程序占着 Esc），只能点界面上的 ✕。</summary>
    public static int? Push(Action onEscape)
    {
        if (!_registered)
        {
            if (!PInvoke.RegisterHotKey(HiddenWindow.Hwnd, HotKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_NOREPEAT,
                    (uint)Windows.Win32.UI.Input.KeyboardAndMouse.VIRTUAL_KEY.VK_ESCAPE))
            {
                Log.Warn("escape.register-failed");
                return null;
            }

            _registered = true;
        }

        return Stack.Push(onEscape);
    }

    /// <summary>只拿掉自己挂的那一个；token 是 null（当初没注册上）什么都不做。摞空了注销热键。</summary>
    public static void Pop(int? token)
    {
        if (token is not { } mine)
        {
            return;
        }

        Stack.Remove(mine);
        if (Stack.IsEmpty && _registered)
        {
            PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, HotKeyId);
            _registered = false;
        }
    }

    /// <summary>
    /// WM_HOTKEY：是临时 Esc 就交给最上面那个，返回 true。长截图开着时 Esc 归它（mac：长截图那组键里的 Esc 在摞的最上面）：
    /// 长截图的 Esc 走只听不吞的钩子（EscapeKeyWatch），这里什么都不做，免得同一下把录音条也关了。
    /// </summary>
    public static bool Handle(int id)
    {
        if (id != HotKeyId)
        {
            return false;
        }

        if (!ScrollingCapture.Active && Stack.Top is { } top)
        {
            top();
        }

        return true;
    }
}
