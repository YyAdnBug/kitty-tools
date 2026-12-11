// 临时 Esc 那一摞（PLAN-v43 R229，mac 第七轮体检 E14 HotKeyCenter.EscapeStack）：录屏倒数、延时截图倒数、录音待录条都要临时抢一个
// 不带修饰键的 Esc。原来各自 RegisterHotKey(VK_ESCAPE)：同一个组合第二次注册不上，先挂的那方结束时一注销，后来的也没了 Esc。
// 改成叠起来：后挂的在上面、收 Esc；注销只拿掉自己那一个，下面那个接着收。系统的热键由 Shell/EscapeKey.cs 只注册一次，摞空了才注销。
// 纯数据，配单测 EscapeStackTests。
namespace KittyTools.Core;

public sealed class EscapeStack
{
    private readonly List<(int Token, Action Handler)> _holders = new();
    private int _lastToken;

    /// <summary>挂上，交回这一个的标识（注销时交回来）。</summary>
    public int Push(Action handler)
    {
        _lastToken++;
        _holders.Add((_lastToken, handler));
        return _lastToken;
    }

    /// <summary>只拿掉自己挂的那一个；早就拿掉了、不认识的什么都不做。</summary>
    public void Remove(int token) => _holders.RemoveAll(holder => holder.Token == token);

    /// <summary>现在收 Esc 的那个（最后挂上、还没拿掉的）；没人挂着是 null。</summary>
    public Action? Top => _holders.Count == 0 ? null : _holders[^1].Handler;

    public bool IsEmpty => _holders.Count == 0;
}
