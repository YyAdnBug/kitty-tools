// 设置窗侧栏点了哪一页、右边换到了哪一页（PLAN-v53，照 mac SettingsNavigation.pick / cancelPick / remember，纯状态配单测）：
// 点侧栏一行（↑↓ 也是）先只挪选中块，等一拍（窗口那边一个 16 ms 的计时）再换右边的页——建一页要几十到几百毫秒，一起出来的话点下去那段时间
// 什么都不动，像没点着；等着的时候又点了别的，只换到最后点的那一页。别处直接换了页（搜索、托盘、‹、直达一行）以它为准，等着的那一下作废。
// 「上次停在哪一页」不在换页时写：关窗、设置窗失去前台、App 退出时才写（ShouldRemember）。
namespace KittyTools.Core;

public sealed class SettingsPick
{
    public SettingsPick(string page) => Page = page;

    /// <summary>右边此刻是哪一页。</summary>
    public string Page { get; private set; }

    /// <summary>点了、右边还没换过去的那一页；null = 没有。</summary>
    public string? Picked { get; private set; }

    /// <summary>侧栏选中块画在哪一页上。</summary>
    public string Shown => Picked ?? Page;

    private bool _waiting;

    /// <summary>侧栏点了一页：选中块当场换。返回要不要起一个等待（已经在等着的只换成最后点的那一页，不另起）。</summary>
    public bool Pick(string page)
    {
        Picked = page;
        if (_waiting)
        {
            return false;
        }

        _waiting = true;
        return true;
    }

    /// <summary>等到了：右边要换到哪一页；作废了是 null。</summary>
    public string? Commit()
    {
        _waiting = false;
        if (Picked is not { } next)
        {
            return null;
        }

        Go(next);
        return next;
    }

    /// <summary>直接换到一页（换过去的、别处换的都走这里）：等着的那一下作废。</summary>
    public void Go(string page)
    {
        Page = page;
        Picked = null;
        _waiting = false;
    }

    /// <summary>「上次停在哪一页」要不要写（和存着的一样就不写）。</summary>
    public bool ShouldRemember(string? stored) => stored != Page;
}
