// 更新装好后自己重新打开，开得顺不顺（PLAN-v73 R465，照 mac Updater.relaunchScript / Relaunch）：刚换上的 exe 正被杀毒软件扫着时
// 启动会报 5 / 32，隔半秒再试就好，原来试一次不成就停在旧版本上。旧进程把每一步记在 updates\relaunch，新开的读完就删、写一行日志。
// 每次启动写两行：「try 时刻」和「exit 错误码」（0 = 起来了）；新的起得快时旧的还没写 exit，按最后一次 try 算。纯函数，配单测。
namespace KittyTools.Core;

public enum RelaunchResult
{
    /// <summary>自己开起来的。</summary>
    Reopened,

    /// <summary>每次启动都报错。</summary>
    OpenFailed,

    /// <summary>系统说启动了，新的没起来；过了一分钟才开的，是用户自己打开的。</summary>
    NeverStarted,

    /// <summary>试到一半断了（关机、自己退出）。</summary>
    Interrupted,
}

public sealed record UpdateRelaunch(RelaunchResult Result, long? Seconds, int Failures, IReadOnlyList<int> Codes)
{
    /// <summary>最多试几次，隔 <see cref="Pause"/> 一次（mac 20 次、0.5 秒）。</summary>
    public const int Tries = 20;

    public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(500);

    public static UpdateRelaunch Read(string record, long now)
    {
        long? opened = null;
        int? last = null;
        var codes = new List<int>();
        foreach (var line in record.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith("try ", StringComparison.Ordinal) && long.TryParse(line[4..], out var at))
            {
                opened = at;
                last = null;
            }
            else if (line.StartsWith("exit ", StringComparison.Ordinal) && int.TryParse(line[5..], out var code))
            {
                last = code;
                if (code != 0)
                {
                    codes.Add(code);
                }
            }
        }

        var seconds = now - opened;
        var result = last is not (null or 0)
            ? codes.Count >= Tries ? RelaunchResult.OpenFailed : RelaunchResult.Interrupted
            : seconds is null ? RelaunchResult.Interrupted
            : seconds <= 60 ? RelaunchResult.Reopened
            : last == 0 ? RelaunchResult.NeverStarted : RelaunchResult.Interrupted;
        return new UpdateRelaunch(result, seconds, codes.Count, codes.Distinct().Order().ToList());
    }
}
