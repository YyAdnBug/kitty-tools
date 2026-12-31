// 录音（PLAN-v6 第 3 批，REVIEW R28 改直接 AAC）：和录屏同一套 WASAPI 采集 / 混音，
// PCM 直接交给 Media Foundation SinkWriter 编 AAC，写分段 MP4；停止时无损重封装成 .m4a。
// 支持系统声音 / 麦克风 / 两者、暂停 / 继续、电平（RMS dBFS）。采集在专用线程上轮询；
// 暂停期间不写样本，时间轴自然扣掉暂停时长。
// 麦克风用 设置 › 录制「麦克风」选的那个（PLAN-v43 R226，mac 第七轮体检 N8：原来只管录屏，录音一直是系统默认的），不在了用系统默认的（FellBack）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed class AudioRecorder : IDisposable
{
    private readonly string _temporary;
    private readonly string _final;
    private AacAudioWriter? _writer;
    private readonly bool _systemAudio;
    private readonly bool _microphone;
    private readonly string? _microphoneDevice;
    private readonly ManualResetEventSlim _stop = new(false);
    private readonly ManualResetEventSlim _ready = new(false);
    private Thread? _thread;
    private AudioCaptureSet? _audio;
    private string? _startupError;
    private string? _note;
    private bool _microphoneDenied;
    private long _start100;
    private long _paused100;
    /// <summary>界面要的暂停状态；录制线程照它停 / 开设备、记暂停了多久（PLAN-v26 V1：以前暂停时设备照采、缓冲照攒，继续后会把暂停那段录进去）。</summary>
    private volatile bool _paused;
    private long _writtenFrames;

    private AudioRecorder(string temporary, string final, bool systemAudio, bool microphone, string? microphoneDevice)
    {
        _temporary = temporary;
        _final = final;
        _systemAudio = systemAudio;
        _microphone = microphone;
        _microphoneDevice = microphoneDevice;
    }

    /// <summary>选的麦克风没连着、这次用的是系统默认的（开录前就定了）。</summary>
    public bool FellBack { get; private set; }

    /// <summary>上次取走以来最响的那一块（dB，HUD 每 50 ms 取一次，mac 每格取最大）；采集线程写、界面线程取，最坏差一块。</summary>
    private volatile float _meterPeak = -120;

    /// <summary>取走上次以来最响的那一块，重新开始攒。</summary>
    public float TakePeak()
    {
        var peak = _meterPeak;
        _meterPeak = -120;
        return peak;
    }

    /// <summary>录音线程还在跑（没人叫停却停了 = 录音意外停止，AudioHost 每秒看一次）。</summary>
    public bool Running => _thread?.IsAlive == true;

    /// <summary>还在采的几路（设备中途没了那一路就关掉）；还没开起来时当 1。</summary>
    public int SourcesLeft => _audio?.Live ?? 1;

    public long ElapsedMs { get; private set; }

    public float Level { get; private set; }

    public bool IsPaused => _paused;

    public string? Note => _note;

    /// <summary>录音中实时备注：麦克风 / 系统声音断了会在这里出现（R28）。</summary>
    public string? LiveNote => _audio?.Lost;

    /// <summary>麦克风那一路开录以来最大的振幅（0–1，采集线程写、这里只读；没开麦克风是 0）。</summary>
    public float MicrophonePeak => _audio?.MicrophonePeak ?? 0;

    public bool MicrophoneDenied => _microphoneDenied;

    public bool RecordsMicrophone => _microphone;

    public bool RecordsSystemAudio => _systemAudio;

    public string? OutputPath => File.Exists(_final) ? _final : null;

    public string TemporaryPath => _temporary;

    /// <param name="microphoneDevice">选的麦克风（WASAPI 端点 Id，设置 › 录制「麦克风」）；null = 系统默认。</param>
    public static AudioRecorder? Start(
        string folder, bool systemAudio, bool microphone, string? microphoneDevice, out string? error, out string? note)
    {
        error = null;
        note = null;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }

        var final = Path.Combine(folder, RecorderRules.FileName(DateTime.Now, audio: true));
        var temporary = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".tmp.mp4");
        var recorder = new AudioRecorder(temporary, final, systemAudio, microphone, microphoneDevice);
        recorder._thread = new Thread(recorder.Run) { IsBackground = true, Name = "kitty-audio-recorder" };
        recorder._thread.Start();
        if (!RecordWait.Awake(8, ms => recorder._ready.Wait(ms)) || recorder._startupError is not null)
        {
            error = recorder._startupError ?? T("录音线程没有启动起来");
            recorder._stop.Set();
            recorder._thread.Join(TimeSpan.FromSeconds(2));
            recorder.Dispose();
            return null;
        }

        note = recorder._note;
        return recorder;
    }

    public string? Stop()
    {
        _stop.Set();
        if (_thread is { } thread)
        {
            RecordWait.Awake(15, ms => thread.Join(ms));
        }

        _thread = null;
        return File.Exists(_final) ? _final : null;
    }

    public void Pause() => _paused = true;

    public void Resume() => _paused = false;

    public void Dispose()
    {
        _stop.Dispose();
        _ready.Dispose();
    }

    private void Run()
    {
        try
        {
            _audio = AudioCaptureSet.Open(_systemAudio, _microphone, _microphoneDevice);
            FellBack = _audio.FallbackNote is not null;
            _note = _audio.Note;
            _microphoneDenied = _audio.MicrophoneDenied;
            if (!_audio.HasSource)
            {
                _startupError = _note ?? T("没有可用的声音来源");
                return;
            }

            _writer = AacAudioWriter.TryCreate(_temporary, out var writerError);
            if (_writer is null)
            {
                _startupError = writerError ?? T("AAC 编码器没起来");
                return;
            }

            _start100 = AudioRules.Now100Ns();
            _audio.Start(_start100);
            _ready.Set();

            var pcm = new byte[AudioRules.ChunkFrames * AudioRules.PcmBlockAlign];
            var paused = false;
            var pausedAt = 0L;
            while (!_stop.IsSet)
            {
                if (_paused != paused)
                {
                    var at = AudioRules.Now100Ns();
                    if (_paused)
                    {
                        pausedAt = at;
                        _audio.Pause();
                    }
                    else
                    {
                        _paused100 += at - pausedAt;
                        _audio.Resume(_start100 + _paused100);
                    }

                    paused = _paused;
                }

                var now = (paused ? pausedAt : AudioRules.Now100Ns()) - _start100 - _paused100;
                _audio.Poll();
                if (!paused)
                {
                    var until = AudioRules.FramesAt(now - 1_500_000, 0);
                    while (true)
                    {
                        var frames = _audio.Bus.DrainPcm16(until, pcm, AudioRules.ChunkFrames);
                        if (frames <= 0)
                        {
                            break;
                        }

                        _writer.Write(pcm, frames);
                        _writtenFrames += frames;
                        Level = Rms(pcm, frames);
                        if (Level > _meterPeak)
                        {
                            _meterPeak = Level;
                        }
                        if (frames < AudioRules.ChunkFrames)
                        {
                            break;
                        }
                    }
                }

                ElapsedMs = Math.Max(0, now / 10_000);
                _stop.Wait(10);
            }

            _audio.Stop();
            _audio.Poll();
            var end = AudioRules.FramesAt(
                (paused ? pausedAt : AudioRules.Now100Ns()) - _start100 - _paused100, 0);
            while (true)
            {
                var frames = _audio.Bus.DrainPcm16(end, pcm, AudioRules.ChunkFrames);
                if (frames <= 0)
                {
                    break;
                }

                _writer.Write(pcm, frames);
                _writtenFrames += frames;
                if (frames < AudioRules.ChunkFrames)
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("audio.record-failed", ex);
            if (_startupError is null && !_ready.IsSet)
            {
                _startupError = ex.Message;
            }
        }
        finally
        {
            _ready.Set();
            try
            {
                if (_writer is not null)
                {
                    _writer.Complete(_final);
                    _writer.Dispose();
                    _writer = null;
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"audio.finish {ex.GetType().Name}");
            }

            _audio?.Dispose();
            _audio = null;
            Log.Info($"audio.done ms={ElapsedMs} size={(File.Exists(_final) ? new FileInfo(_final).Length : 0)}");
        }
    }

    private static float Rms(byte[] pcm, int frames)
    {
        double sum = 0;
        for (var index = 0; index < frames * AudioRules.PcmBlockAlign; index += 2)
        {
            var value = (short)(pcm[index] | (pcm[index + 1] << 8)) / 32768.0;
            sum += value * value;
        }

        var rms = Math.Sqrt(sum / Math.Max(1, frames * 2));
        return rms <= 0.0001 ? -90 : (float)(20 * Math.Log10(rms));
    }
}
