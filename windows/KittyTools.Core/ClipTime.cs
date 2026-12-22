// 剪贴板的行、卡片上的时间（PLAN-v48，照 mac ClipRowView.shortTime，界面做减法 A3）：越短越好。纯函数，配单测（PlanV48Tests，期望值照 mac）。
// 透镜、放大预览里的精确时间是另一个（ClipLensView.ExactTime），读屏念的长写法是 ClipRowView.Relative。
namespace KittyTools.Core;

public static class ClipTime
{
    /// <summary>
    /// 刚刚（不到 10 秒，比现在还晚的也算：别的电脑钟快）、30秒、5分钟（去掉零头，59 分 40 秒写 59分钟），今天更早的写几点（14:02），
    /// 再早写昨天、9月25日、2025年12月31日。先看隔了多久再看日子：刚过午夜时 15 分钟前的写「15分钟」，不写「昨天」。
    /// 跟着界面语言：英文是 just now、30s、5m、2:02 PM、Yesterday、Sep 25。两个时刻都给本地时间。
    /// </summary>
    public static string Short(DateTimeOffset copied, DateTimeOffset now)
    {
        var seconds = (long)Math.Max(0, (now - copied).TotalSeconds);
        if (seconds < 10)
        {
            return T("刚刚");
        }

        if (seconds < 60)
        {
            return T("{0}秒", seconds);
        }

        if (seconds < 3600)
        {
            return T("{0}分钟", seconds / 60);
        }

        if (copied.Date == now.Date)
        {
            return L10n.Id("clipboard.time", "{0:HH:mm}", copied);
        }

        if (copied.Date == now.Date.AddDays(-1))
        {
            return T("昨天");
        }

        return copied.Year == now.Year ? T("{0:M月d日}", copied) : T("{0:yyyy年M月d日}", copied);
    }
}
