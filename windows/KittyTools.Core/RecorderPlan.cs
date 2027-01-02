// 录屏的纯规则（PLAN-v6 第 3 批起）：宽高偶数、帧率范围、文件名、临时文件、剩余空间；
// 帧率只给 30 / 60、默认 30，录音的来源（PLAN-v9 V3、V5，同 mac）。
// 录屏输出 H.264 MP4；录音输出 M4A。
using System.Globalization;

namespace KittyTools.Core;

public readonly record struct RecordSize(int Width, int Height);

/// <summary>控制条上的 ✕ 点了一下算什么（RecorderRules.PressDiscard）。</summary>
public enum DiscardPress
{
    /// <summary>上膛：变红，说再点一次才放弃。</summary>
    Arm,

    /// <summary>双击的第二下：不算，还上着膛。</summary>
    Ignore,

    /// <summary>放弃。</summary>
    Discard,
}

public static class RecorderRules
{
    /// <summary>录屏帧率默认 30（PLAN-v9 V3，同 mac；以前是 15 / 30、默认 15）。</summary>
    public const int DefaultFps = 30;

    public const int MaxFps = 60;

    public const int MinFps = 5;

    public static RecordSize Even(int width, int height)
        => new(Math.Max(2, width & ~1), Math.Max(2, height & ~1));

    /// <summary>
    /// 默认文件名「录屏 2026-10-25 18.15.46.mp4」：前缀跟着录的那一刻的界面语言（mac record.fileName.screen / .audio：
    /// Screen Recording / Audio Recording）；存下来就是用户的文件名，之后不拿它认东西（认压缩版靠「 压缩版」后缀，那个不翻）。
    /// </summary>
    public static string FileName(DateTime now, bool audio = false)
        => (audio ? L10n.Id("record.fileName.audio", "录音") : L10n.Id("record.fileName.screen", "录屏")) + " "
           + now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture)
           + (audio ? ".m4a" : ".mp4");

    /// <summary>临时文件放在同一个卷上，录完再改名；扩展名必须是 .mp4。</summary>
    public static string TemporaryPath(string folder)
    {
        var full = Path.GetFullPath(folder);
        var root = Path.GetPathRoot(full) ?? folder;
        return Path.Combine(root, "." + Guid.NewGuid().ToString("N") + ".kitty.tmp.mp4");
    }

    /// <summary>✕ 点第一下以后红着多久（毫秒）：这段时间里再点才放弃，过了恢复。</summary>
    public const int DiscardWindowMs = 2000;

    /// <summary>
    /// 放弃录制要点两下（mac RecordingHUD.Discard.press）：第一下上膛；双击间隔（系统设的，最多 1 秒）里的第二下不算——
    /// 手快双击一下 ✕ 不会把这一段放弃了；过了双击间隔、还红着时再点才放弃。armedAt：什么时候上的膛，没上膛是 null。
    /// </summary>
    public static DiscardPress PressDiscard(long? armedAt, long now, uint doubleClickMs)
        => armedAt is not { } armed || now - armed > DiscardWindowMs ? DiscardPress.Arm
            : now - armed < Math.Min(1000, doubleClickMs) ? DiscardPress.Ignore
            : DiscardPress.Discard;

    public static bool HasRoom(long freeBytes) => freeBytes >= 1L << 30;

    /// <summary>
    /// 存录像的那块盘够不够写（PLAN-v66，mac isLowOnDisk 的两个口径）：available 是这个用户还能写多少，total 是整块盘还剩多少。
    /// 外接盘、网络盘有的只报得出一个，报 0 的那个不作数；两个都是 0 当不知道、照录（真满了写入会出错，录制自己会停）。
    /// 有配额的盘上 available 比 total 小，写得进多少看的是它，所以不像 mac 那样取大的。
    /// </summary>
    public static bool HasRoom(long available, long total)
    {
        var free = available > 0 ? available : total;
        return free <= 0 || HasRoom(free);
    }

    /// <summary>设置里只有 30 / 60：存着的别的值（以前的 15）读成 30。</summary>
    public static int NormalizeFps(int fps) => fps >= 60 ? 60 : 30;

    /// <summary>录音录什么（PLAN-v9 V5，同 mac AudioRecorder.Source）：microphone（默认）/ system / both，认不出的按麦克风。</summary>
    public static (bool SystemAudio, bool Microphone) AudioSource(string? source) => source switch
    {
        "system" => (true, false),
        "both" => (true, true),
        _ => (false, true),
    };

    /// <summary>
    /// 录音电平的一根竖条多高（PLAN-v43 R230，mac AudioRecorder.meterHeight）：−50 dB 及以下 2、0 dB 到最高（控制条上 20），中间按 dB 线性。
    /// </summary>
    public static double MeterHeight(float decibels, double tallest = 20)
    {
        var level = float.IsFinite(decibels) ? Math.Clamp(decibels, -50f, 0f) : -50f;
        return 2 + (tallest - 2) * ((level + 50) / 50);
    }

    /// <summary>
    /// 录屏 / 录音存好之后那条提示（PLAN-v43，mac ScreenRecorder.resultIsland）：正常停「已保存录屏 · 文件名 · 时长」；
    /// 麦克风中途断过（正常停）「已保存录屏 · 后半段没有麦克风声音 · 时长」（警告，卡片上就有文件，省掉文件名）；
    /// 中途出事「已保存已录的部分 · 原因（· 后半段没有麦克风声音）· 时长」（警告）。
    /// </summary>
    public static (string Title, string Detail, bool Warning) ResultText(bool screen, string fileName, string? reason, bool microphoneLost, string clock)
    {
        var notes = microphoneLost ? new List<string> { T("后半段没有麦克风声音") } : new List<string>();
        if (reason is not null)
        {
            return (T("已保存已录的部分"), string.Join(" · ", new[] { reason }.Concat(notes).Append(clock)), true);
        }

        var saved = screen ? T("已保存录屏") : T("已保存录音");
        return notes.Count == 0
            ? (saved, $"{fileName} · {clock}", false)
            : (saved, string.Join(" · ", notes.Append(clock)), true);
    }

    /// <summary>录到一半写不进去了，怎么说（mac Reason.note）：盘满了让人去看磁盘空间，别的说写入失败。</summary>
    public static string WriteFailure(int hresult) => UpdateFailure.Classify(string.Empty, hresult) == UpdateFailure.Kind.DiskFull
        ? T("系统停止了录制，看看磁盘空间")
        : T("写入失败：{0}", Cause(hresult));

    /// <summary>存文件的错误码换成给用户看的（系统的原文是系统语言的、还可能带着路径，不拿来用）；认不出的写错误码。</summary>
    public static string Cause(int hresult) => UpdateFailure.Classify(string.Empty, hresult) switch
    {
        UpdateFailure.Kind.DiskFull => T("磁盘剩余空间不够"),
        UpdateFailure.Kind.Permission => T("没有权限"),
        // 路径没了、盘没准备好、盘拔了（ERROR_PATH_NOT_FOUND / NOT_READY / NO_SUCH_DEVICE / DEVICE_NOT_CONNECTED）
        _ => (uint)hresult is 0x80070003 or 0x80070015 or 0x800701B1 or 0x8007048F ? T("文件夹不在了") : $"0x{hresult:X8}",
    };

    public static string Duration(long milliseconds)
    {
        var span = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return $"{(int)span.TotalMinutes}:{span.Seconds:00}";
    }
}
