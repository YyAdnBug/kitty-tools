// 复制即译「连按两下 Ctrl+C」（PLAN-v29 T3，照 mac 0.10.5 003b3778 N1 的 CopyTwice；认法换成 Windows 的）：
// mac 在剪贴板轮询里看 changeCount 跳了几次、核对两轮复制的是不是同一段字；Windows 直接听真键盘（ModifierTapListener 那一份 Raw Input，
// 只听不拦），按下 / 松开喂进来（Key）：MaxGap 内两次 Ctrl+C（只按着 Ctrl，没有 Shift / Alt / Win；按住不放的自动重复不算；
// 中间按了别的键作废；成了就从头数）→ 之后 Settle 内来的那一次复制（Copied）才翻。纯状态机，时间由调用方给（毫秒），单测 PlanV29TranslateTests。
// ponytail: 不核对两次复制的是不是同一段字（mac 核）；Settle 1 s——写剪贴板慢的程序（Excel 复制一大块）超过了就不翻，量出来再放宽。
namespace KittyTools.Core;

public sealed class CopyTwice
{
    /// <summary>两次 Ctrl+C 最多隔多久（毫秒，PLAN-v29 定的 0.4 s）。</summary>
    public const long MaxGap = 400;

    /// <summary>第二次 Ctrl+C 之后多久之内来的复制才算（毫秒）。</summary>
    public const long Settle = 1000;

    private const uint C = 0x43;

    private readonly HashSet<uint> _held = new();
    private bool _c;
    private long? _first;
    private long? _armed;

    /// <summary>真键盘的一下按下 / 松开（虚拟键码，左右 Ctrl / Shift / Alt 各自的码也认）。</summary>
    public void Key(uint key, bool up, long now)
    {
        if (IsModifier(key))
        {
            if (up)
            {
                _held.Remove(key);
            }
            else if (_held.Add(key) && !IsControl(key))
            {
                // 两下之间按了 Shift / Alt / Win：作废（Ctrl 再按一次不算，两次都完整按 Ctrl+C 也认）
                _first = null;
            }

            return;
        }

        if (key != C)
        {
            if (!up)
            {
                _first = null;
            }

            return;
        }

        if (up)
        {
            _c = false;
            return;
        }

        if (_c)
        {
            // 按住不放的自动重复
            return;
        }

        _c = true;
        if (!_held.Any(IsControl) || _held.Any(held => !IsControl(held)))
        {
            _first = null;
            return;
        }

        if (_first is { } first && now - first <= MaxGap)
        {
            _first = null;
            _armed = now;
        }
        else
        {
            _first = now;
        }
    }

    /// <summary>来了一次复制：是不是刚连按两下 Ctrl+C 的那一次（问过就消掉）。</summary>
    public bool Copied(long now)
    {
        var armed = _armed is { } at && now - at <= Settle;
        _armed = null;
        return armed;
    }

    private static bool IsControl(uint key) => key is 0x11 or 0xA2 or 0xA3;

    private static bool IsModifier(uint key) => IsControl(key) || key is 0x10 or 0xA0 or 0xA1 or 0x12 or 0xA4 or 0xA5 or 0x5B or 0x5C;
}
