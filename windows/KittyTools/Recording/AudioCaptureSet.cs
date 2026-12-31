// 录屏声音的两路（R14）：系统声音回环 + 麦克风，各自一个 WasaCapture，写进同一个 AudioMixBuffer。
// 一路打不开不影响另一路；两路都打不开就不给 MP4 加音轨，只用一句提示说明原因。
// 麦克风没打开分两种（MicrophoneOpening）：系统不让用的才把开关弹回关、指去系统设置；没插、被占着的只说一声。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

/// <summary>要录的麦克风打开了没有（没要录的是 Opened）。</summary>
internal enum MicrophoneOpening
{
    Opened,

    /// <summary>没插、被别的程序独占着、驱动出错。</summary>
    Failed,

    /// <summary>系统不让用：设置 › 隐私和安全性 › 麦克风 关着。</summary>
    Denied,
}

internal sealed class AudioCaptureSet : IDisposable
{
    private readonly List<WasaCapture> _sources = new();
    private readonly List<string> _notes = new();
    private readonly List<string> _lost = new();
    private bool _started;

    private AudioCaptureSet()
    {
        Bus = new AudioMixBuffer();
    }

    public AudioMixBuffer Bus { get; }

    public bool HasSource => _sources.Count > 0;

    /// <summary>
    /// 还在采的几路（界面线程上读）。ponytail: 采集线程上会删掉断了的那一路，这里不加锁只读个数（List.Count 是一次读，最坏晚一秒才看到）。
    /// </summary>
    public int Live => _sources.Count;

    public MicrophoneOpening MicrophoneOpening { get; private set; }

    public float LoopbackPeak => Peak(loopback: true);

    public float MicrophonePeak => Peak(loopback: false);

    public long LoopbackPackets => Packets(loopback: true);

    public long MicrophonePackets => Packets(loopback: false);

    public string? Note => _notes.Count == 0 ? null : L10n.Clauses(_notes);

    /// <summary>录到一半断了的那几路（Note 里还有一开始就没打开的）：录音条的橙字只写这个，没打开的开录时另有提示（同 mac）。</summary>
    public string? Lost => _lost.Count == 0 ? null : L10n.Clauses(_lost);

    /// <summary>条上写短的，悬停提示和读屏用整句（mac「麦克风断开了，后面没有麦克风声音」）；别的照原样。</summary>
    public static string Full(string note)
        => note.Replace(T("麦克风断开了"), T("麦克风断开了，后面没有麦克风声音"), StringComparison.Ordinal);

    /// <summary>
    /// 录屏选的麦克风不在、用了系统默认的（PLAN-v11 F12）：录制条上的橙字（声音是完整的，所以不进 Note、不弹「没有完整声音」）。
    /// </summary>
    public string? FallbackNote { get; private set; }

    /// <summary>选的麦克风不在时（mac N8 岛上的第二行）。</summary>
    public static string MicrophoneFallbackText => T("这次用系统默认的输入；设置 › 录制 里能换");

    /// <param name="microphoneDevice">录屏选的麦克风（WASAPI 端点 Id，F12）；null = 系统默认（录音一直是 null）。</param>
    /// <param name="picture">还录着画面（录屏）：一路声音都没打开也接着录，备注里说一声。</param>
    public static AudioCaptureSet Open(bool systemSound, bool microphone, string? microphoneDevice = null, bool picture = true)
    {
        var set = new AudioCaptureSet();
        if (systemSound)
        {
            var loopback = WasaCapture.Open(loopback: true, out var error, out _);
            if (loopback is null)
            {
                set._notes.Add(T("系统声音没打开（{0}）", error ?? T("未知原因")));
            }
            else
            {
                set._sources.Add(loopback);
            }
        }

        if (microphone)
        {
            var mic = WasaCapture.Open(loopback: false, out var error, out var denied, microphoneDevice);
            if (mic is null)
            {
                set.MicrophoneOpening = denied ? MicrophoneOpening.Denied : MicrophoneOpening.Failed;
                set._notes.Add(T("麦克风没打开（{0}）", error ?? T("未知原因")));
            }
            else
            {
                set._sources.Add(mic);
                if (mic.FellBack)
                {
                    set.FallbackNote = MicrophoneFallbackText;
                }
            }
        }

        if (!set.HasSource && picture)
        {
            set._notes.Add(T("这段录屏只有画面"));
        }

        return set;
    }

    public void Start(long start100Ns)
    {
        var started = new List<WasaCapture>();
        foreach (var source in _sources)
        {
            try
            {
                source.Start(start100Ns);
                started.Add(source);
            }
            catch (Exception ex)
            {
                Log.Warn($"audio.start-failed loopback={source.Loopback} hr=0x{ex.HResult:X8}");
                source.Dispose();
            }
        }

        _sources.Clear();
        _sources.AddRange(started);
        _started = true;
    }

    /// <summary>取走这一轮采到的所有包；设备中途没了就把那一路关掉，另一路照录。</summary>
    public void Poll()
    {
        if (!_started)
        {
            return;
        }

        for (var index = _sources.Count - 1; index >= 0; index--)
        {
            try
            {
                _sources[index].Poll(Bus);
            }
            catch (Exception ex)
            {
                Log.Warn($"audio.poll-failed loopback={_sources[index].Loopback} hr=0x{ex.HResult:X8}");
                Drop(index);
            }
        }
    }

    /// <summary>
    /// 暂停（PLAN-v26 V1）：停掉各路设备（不占麦克风），把停之前采到的包收进混音缓冲。在录制线程上调。
    /// </summary>
    public void Pause()
    {
        Stop();
        Poll();
    }

    /// <summary>继续：各路从新的起点接着采（start100Ns = 开录时刻 + 暂停过的总长），时间轴接着暂停那一刻往下排。</summary>
    public void Resume(long start100Ns)
    {
        for (var index = _sources.Count - 1; index >= 0; index--)
        {
            try
            {
                _sources[index].Start(start100Ns);
            }
            catch (Exception ex)
            {
                Log.Warn($"audio.resume-failed loopback={_sources[index].Loopback} hr=0x{ex.HResult:X8}");
                Drop(index);
            }
        }
    }

    /// <summary>断了的那一路：记一句、关掉，另一路照录。</summary>
    private void Drop(int index)
    {
        var note = _sources[index].Loopback ? T("系统声音断了") : T("麦克风断开了");
        _notes.Add(note);
        _lost.Add(note);
        _sources[index].Dispose();
        _sources.RemoveAt(index);
    }

    public void Stop()
    {
        // 只停设备，不关 Poll：停止后还要再收一次缓冲里剩下的包。
        foreach (var source in _sources)
        {
            try
            {
                source.Stop();
            }
            catch
            {
                // 设备已经没了就算了。
            }
        }
    }

    public void Dispose()
    {
        _started = false;
        Stop();
        foreach (var source in _sources)
        {
            source.Dispose();
        }

        _sources.Clear();
    }

    private float Peak(bool loopback)
    {
        var peak = 0f;
        foreach (var source in _sources)
        {
            if (source.Loopback == loopback && source.Peak > peak)
            {
                peak = source.Peak;
            }
        }

        return peak;
    }

    private long Packets(bool loopback)
    {
        long packets = 0;
        foreach (var source in _sources)
        {
            if (source.Loopback == loopback)
            {
                packets += source.Packets;
            }
        }

        return packets;
    }
}
