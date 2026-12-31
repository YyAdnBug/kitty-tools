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
    private MicrophoneOpening _microphoneOpening;
    private long _start100;
    private long _paused100;
    /// <summary>界面要的暂停状态；录制线程照它停 / 开设备、记暂停了多久（PLAN-v26 V1：以前暂停时设备照采、缓冲照攒，继续后会把暂停那段录进去）。</summary>
    private volatile bool _paused;
    private long _writtenFrames;

    private AudioRecorder(RecordingFile output, bool systemAudio, bool microphone, string? microphoneDevice)
    {
        Output = output;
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

    /// <summary>录的那个文件：停了没有、存好了没有（PLAN-v66 第二轮）。</summary>
    public RecordingFile Output { get; }

    /// <summary>还在录（没人叫停却停了 = 录音意外停止，AudioHost 每秒看一次）。</summary>
    public bool Running => _thread?.IsAlive == true && !Output.Halted.IsCompleted;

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

    public MicrophoneOpening MicrophoneOpening => _microphoneOpening;

    public bool RecordsMicrophone => _microphone;

    public bool RecordsSystemAudio => _systemAudio;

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
            error = RecorderRules.Cause(ex.HResult);
            return null;
        }

        var recorder = new AudioRecorder(
            RecordingFile.In(folder, audio: true, fragmented: true), systemAudio, microphone, microphoneDevice);
        recorder._thread = new Thread(recorder.Run) { IsBackground = true, Name = "kitty-audio-recorder" };
        recorder._thread.Start();
        if (!RecordWait.Awake(8, ms => recorder._ready.Wait(ms)) || recorder._startupError is not null)
        {
            error = recorder._startupError ?? T("录音线程没有启动起来");
            recorder.Output.Discard();
            recorder._stop.Set();
            recorder._thread.Join(TimeSpan.FromSeconds(2));
            recorder.Dispose();
            return null;
        }

        note = recorder._note;
        return recorder;
    }

    /// <summary>叫停，不等：录音线程自己收尾，等 Output.Saved。</summary>
    public void RequestStop() => _stop.Set();

    /// <summary>叫停并等它存好（自检用，会卡住调用的线程）。</summary>
    public string? Stop()
    {
        RequestStop();
        return Output.Wait(60);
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
            _audio = AudioCaptureSet.Open(_systemAudio, _microphone, _microphoneDevice, picture: false);
            FellBack = _audio.FallbackNote is not null;
            _note = _audio.Note;
            _microphoneOpening = _audio.MicrophoneOpening;
            if (!_audio.HasSource)
            {
                _startupError = _note ?? T("没有可用的声音来源");
                return;
            }

            _writer = AacAudioWriter.TryCreate(Output.Temporary, out var writerError);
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
            // 写不进去了（盘拔了、满了、编码器出错）：停下来收尾，界面每秒看一次、把原因说出来，已经写进去的照存。
            // 以前不看写没写成：计时照走、电平照跳，后面的一点都没录上
            var broken = false;
            while (!_stop.IsSet && !broken)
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

                        if (!_writer.Write(pcm, frames))
                        {
                            Output.Fail(_writer.Error is { } hr ? RecorderRules.WriteFailure(hr) : T("录音意外停止"));
                            broken = true;
                            break;
                        }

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
                _stop.Wait(broken ? 0 : 10);
            }

            _audio.Stop();
            _audio.Poll();
            var end = AudioRules.FramesAt(
                (paused ? pausedAt : AudioRules.Now100Ns()) - _start100 - _paused100, 0);
            while (!broken)
            {
                var frames = _audio.Bus.DrainPcm16(end, pcm, AudioRules.ChunkFrames);
                if (frames <= 0 || !_writer.Write(pcm, frames))
                {
                    break;
                }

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
            if (_ready.IsSet)
            {
                Output.Fail(RecorderRules.WriteFailure(ex.HResult));
            }
            else
            {
                _startupError ??= RecorderRules.Cause(ex.HResult);
            }
        }
        finally
        {
            _ready.Set();
            Output.Halt();
            try
            {
                // 先放掉设备：存的那一会儿不占着麦克风
                _audio?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn($"audio.finish {ex.GetType().Name}");
            }

            _audio = null;
            _writer?.Dispose();
            if (_writer?.Error is { } error && _writtenFrames > 0)
            {
                Output.Fail(RecorderRules.WriteFailure(error));
            }

            _writer = null;
            Output.Settle(empty: _writtenFrames == 0);
            Log.Info($"audio.done ms={ElapsedMs} size={Output.Bytes}");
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
