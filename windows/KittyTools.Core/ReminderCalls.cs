// 开会、通话时到点的提醒怎么出（PLAN-v45 块 7 复查，照 mac Reminders/ReminderFocus.swift 第 ③ 段、ReminderCenter.focusOutcome / audible、
// ReminderCheck.heldBack、Shell/OutputVolume.swift InputDevice.othersUsing，mac 6e454d02 N6）。纯函数，执行层在 Reminders/ReminderCenter.cs。
// Windows 认不出专注模式（PLAN-v30 §2），触发只剩「别的程序正在用麦克风」：
// - 档位存在 mac 的两个键里：RemindersDuringFocus（mac remindersDuringFocus：light 只挂在顶部胶囊上 / hold 先不提醒、开完再响 / normal 照常；
//   mac 那边开会时用的就是这一档）、RemindersDuringCalls（mac remindersDuringCalls：开会算不算）。设置页一个选单，选「照常提醒」= 关掉
//   「开会算」，不去改 mac 那边专注模式的档（Setting / Choose）。
// - 在用麦克风：系统「隐私和安全性 › 麦克风」给每个程序记的上次开始 / 停止用的时刻（注册表 ConsentStore\microphone，执行层读）；
//   停止时刻是 0 = 正在用。本 App 自己那一行（录屏开着麦克风、录音）不算（mac 按 pid 排掉本 App）。
// - 挂断后连着 25 秒没人用才算开完（mac CallDebounce.hold）：停止时刻在 25 秒以内的照样算在开会——效果同 mac 的去抖，不用一直盯着。
namespace KittyTools.Core;

public static class ReminderCalls
{
    /// <summary>只挂在顶部胶囊上：不弹出、不出声、不全屏、不催（mac ReminderFocusStyle.light，设置里的默认）。</summary>
    public const string Light = "light";

    /// <summary>什么都不显示，开完再响（mac hold）。</summary>
    public const string Hold = "hold";

    /// <summary>照常提醒（mac normal）。</summary>
    public const string Normal = "normal";

    /// <summary>设置页选单的顺序（同 mac 的 Picker）。</summary>
    public static readonly string[] Styles = { Light, Hold, Normal };

    /// <summary>挂断后连着这么多秒没人用麦克风才算开完（mac CallDebounce.hold）。</summary>
    public const double HoldSeconds = 25;

    /// <summary>
    /// 设置里那一档（mac ReminderFocus.setting + 开关）：没开「开会算」是照常；档位读不出来的按 light（mac 注册的默认值）。
    /// </summary>
    public static string Setting(bool duringCalls, string? style)
        => !duringCalls ? Normal : style is Hold or Normal ? style : Light;

    /// <summary>
    /// 设置页选了一档写回去的两个值（Setting 的反过来）：照常 = 关掉「开会算」、档位不动（那是 mac 专注模式也在用的）；另外两档 = 打开、写档位。
    /// </summary>
    public static (bool DuringCalls, string? Style) Choose(string choice, string? current)
        => choice is Light or Hold ? (true, choice) : (false, current);

    /// <summary>现在到点的提醒怎么出（mac effective 里 inCall 那一支；Windows 没有专注模式和滤镜那两支）。</summary>
    public static string Effective(bool duringCalls, string? style, bool inCall) => inCall ? Setting(duringCalls, style) : Normal;

    /// <summary>
    /// 这一档怎么算（mac ReminderCenter.focusOutcome），都只管没开「开会、通话时也照常提醒」的：Holds = 到点的先压着（不弹、不响、不升方式、
    /// 不催）；Silent = 照弹提示、不出声、不升方式、不催；Rests = 间隔类到了点的先压着、开完补一次（期间照常往下数，不从头来，PLAN-v57 R325，
    /// mac 06206deb）。canPin：顶部胶囊挂得出来（提示在顶部、胶囊上的提醒开着）——
    /// light 挂不上时不压着、改成 Silent（mac 刘海岛插件没添加时），间隔类照旧压着（不然每 N 分钟静音弹一次）。
    /// </summary>
    public static (bool Holds, bool Silent, bool Rests) Outcome(string style, bool canPin) => style switch
    {
        Light => canPin ? (true, false, true) : (false, true, true),
        Hold => (true, false, true),
        _ => (false, false, false),
    };

    /// <summary>
    /// 到点的这几条里先压着、不弹出的（mac ReminderCheck.heldBack）：没开「开会、通话时也照常提醒」的——一次 / 每周 / 每月看 holds，
    /// 间隔类看 rests。不在列表里的（刚删掉）按 holds。
    /// </summary>
    public static List<string> HeldBack(IEnumerable<string> ids, IReadOnlyList<Reminder> list, bool holds, bool rests)
        => ids.Where(id => list.FirstOrDefault(reminder => reminder.Id == id) is { } found
            ? !found.DuringFocus && (found.Schedule.Kind == ReminderSchedule.Interval ? rests : holds)
            : holds).ToList();

    /// <summary>
    /// 开完了，压着的哪几条放出来（mac ReminderCheck.released）：HeldBack 不再压着的放出来；其中间隔类此刻出了它的时段的不补响
    /// （Rested：执行层从现在数、交给下一个时段，同 ReminderCheck.Check）。
    /// </summary>
    public static (List<string> Release, List<string> Rested) Released(
        IReadOnlyList<string> held, IReadOnlyList<Reminder> list, bool holds, bool rests, DateTime nowUtc, TimeZoneInfo zone)
    {
        var release = new List<string>();
        var rested = new List<string>();
        foreach (var id in held.Except(HeldBack(held, list, holds, rests), StringComparer.Ordinal))
        {
            var isOver = list.FirstOrDefault(reminder => reminder.Id == id)?.Schedule is { Kind: ReminderSchedule.Interval } schedule &&
                         ReminderMath.WindowContaining(schedule, nowUtc, zone) is null;
            (isOver ? rested : release).Add(id);
        }

        return (release, rested);
    }

    /// <summary>这几条里照常出声、升方式、催的（mac audible）：Silent 时只有开了「开会、通话时也照常提醒」的。</summary>
    public static List<Reminder> Audible(IEnumerable<Reminder> reminders, bool silent)
        => silent ? reminders.Where(reminder => reminder.DuringFocus).ToList() : reminders.ToList();

    /// <summary>
    /// 系统隐私记录里一个程序那一行：Key 是子键名（桌面程序是 exe 路径、「\」写成「#」，商店应用是包名）、Packaged 是不是商店应用、
    /// Start / Stop 是上次开始 / 停止用麦克风的时刻（FILETIME，UTC；0 = 没有）。
    /// </summary>
    public readonly record struct MicUse(string Key, bool Packaged, long Start, long Stop);

    /// <summary>桌面程序那一行的子键名（exe 路径的「\」换成「#」）：认本 App 自己用。</summary>
    public static string NonPackagedKey(string exePath) => exePath.Replace('\\', '#');

    /// <summary>
    /// 现在算不算在开会（mac InputDevice.othersUsing + CallDebounce）：别的程序正在用（停止时刻 0、开始过；桌面程序还要它在运行——程序崩了
    /// 停止时刻会一直是 0），或者停下来不到 25 秒（停止时刻比现在晚的算刚停：电脑的钟往回调过）。own：本 App 那一行的子键名（不分大小写，不算）。
    /// running：桌面程序那一行的程序还在不在运行（只在它说正在用时问）。
    /// </summary>
    public static bool InCall(IEnumerable<MicUse> uses, string? own, DateTime nowUtc, Func<string, bool> running)
    {
        foreach (var use in uses)
        {
            if (use.Start == 0 || (own is not null && string.Equals(use.Key, own, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (use.Stop == 0)
            {
                if (use.Packaged || running(use.Key))
                {
                    return true;
                }

                continue;
            }

            if (use.Stop < use.Start)
            {
                continue;
            }

            DateTime stopped;
            try
            {
                stopped = DateTime.FromFileTimeUtc(use.Stop);
            }
            catch (ArgumentOutOfRangeException)
            {
                continue;
            }

            if ((nowUtc - stopped).TotalSeconds < HoldSeconds)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 设置 › 提醒「开会、通话时，到点的提醒」下面那句「现在：…」（mac FocusSection.status 里没有专注模式的那几支）：effective 是现在的这一档
    /// （没在开会就是照常）；挂不上顶部胶囊的 light 写「不出声」。
    /// </summary>
    public static string Status(string effective, bool canPin) => effective switch
    {
        Light when !canPin => T("现在：正在开会，到点的提醒不出声"),
        Light => T("现在：正在开会，到点的提醒只挂在顶部胶囊上"),
        Hold => T("现在：正在开会，到点的提醒等开完再响"),
        _ => T("现在照常提醒"),
    };
}
