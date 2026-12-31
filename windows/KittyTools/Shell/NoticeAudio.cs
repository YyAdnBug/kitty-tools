// 跳动条听声音的那一头（PLAN-v67，mac Shell/AudioLevels.swift；设置 › 刘海岛 › 正在播放「跳动条跟着声音跳」，默认开）：
// 用系统的进程回环（WASAPI「VAD\Process_Loopback」，Win10 2004 起能用、微软写的是 20348 起）只听正在放歌的那个程序和它的子进程，
// 算出五根条的高低（Core SoundBands、BarLevels）就扔：不存、不发、不进日志。
// - 什么时候听：正在放（NowPlayingHost 给 Play）、屏上真有条在画（NoticeBars 自己登记；全屏藏着、换成别的、系统关了动画效果时没有）、没锁屏没熄屏。缺一样就停。
// - 一份听一次开一条后台线程：找进程、开采集、每 50 毫秒取一次（静了一阵改成一秒 4 次），全在那条线程上；只把五个高低投回界面线程。
// - 和 mac 不一样的：Windows 不要授权、没有录音标记，也就没有「没授权」这种静；进程回环不挂在哪个输出设备上，换耳机不用重开。
// - 换歌、听着听着哑了重开一份（放歌的程序重启过、出声的换了一棵进程树）。这台系统开不了进程回环：这次运行不再试，条摆着不动。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32.Media.Audio;

namespace KittyTools;

internal static unsafe partial class NoticeAudio
{
    private static readonly HashSet<NoticeBars> Viewers = new();

    /// <summary>正在放歌的应用编号、第几首（换一首算换了一个：上一首听不到的再试一次）；没在放、设置里关着是 null。</summary>
    private static (string App, int Track)? _source;
    private static Listener? _listener;
    private static DispatcherQueueTimer? _closing;

    /// <summary>这一首找不到放歌的进程、听到一半断了：换歌、暂停再放时再试。</summary>
    private static (string App, int Track)? _gaveUp;

    /// <summary>这次运行里听到过声音。</summary>
    private static bool _heard;

    /// <summary>这台电脑的系统开不了进程回环。</summary>
    public static bool Unsupported { get; private set; }

    /// <summary>听了又听全是零、这次打开以来一声都没听到过：设置里那一行橙字。</summary>
    public static bool HearsNothing { get; private set; }

    /// <summary>这一拍五根的高低；没在听、还没听到是 null，条摆静止的样子。</summary>
    public static double[]? Current { get; private set; }

    /// <summary>NowPlayingHost 给：在放的是谁、第几首。</summary>
    public static void Play((string App, int Track)? source)
    {
        if (_source == source)
        {
            return;
        }

        var changed = _source is { } was && source is { } now && was != now;
        _source = source;
        _gaveUp = null;
        if (changed && _listener is { Quiet: true } quiet)
        {
            // 静着听了一阵的换歌时重开一份
            quiet.Stale = true;
        }

        Sync();
    }

    /// <summary>条自己登记 / 撤（露出来、收走、开始放、停下时各叫一次，可以多叫）。</summary>
    public static void Viewer(NoticeBars bars)
    {
        if (bars.WantsSound ? Viewers.Add(bars) : Viewers.Remove(bars))
        {
            Sync();
        }
    }

    /// <summary>「没听到声音」「开不了」变了没有（设置里那一行橙字跟着出、跟着没）。只在界面线程上来。</summary>
    public static event Action? HearingChanged;

    private static (bool Nothing, bool Unsupported) _told;

    private static void TellHearing()
    {
        if (_told != (HearsNothing, Unsupported))
        {
            _told = (HearsNothing, Unsupported);
            HearingChanged?.Invoke();
        }
    }

    /// <summary>锁屏、熄屏了没有（岛每秒那一跳叫）。</summary>
    public static void Refresh() => Sync();

    private static int _threads;

    /// <summary>自检：这会儿有几条线程在听。</summary>
    internal static int ThreadsForProbe => Volatile.Read(ref _threads);

    private static bool Wanted => _source is not null && _source != _gaveUp && !Unsupported && Viewers.Count > 0 && ScreenWake.IsAwake;

    private static void Sync()
    {
        if (!Wanted)
        {
            if (_listener is null)
            {
                return;
            }

            // 两边换成卡片、岛换屏的那一下，旧的条先没了、新的才来：等一秒再关
            if (_closing is null)
            {
                _closing = DispatcherQueue.GetForCurrentThread().CreateTimer();
                _closing.IsRepeating = false;
                _closing.Interval = TimeSpan.FromSeconds(1);
                _closing.Tick += (_, _) =>
                {
                    if (!Wanted)
                    {
                        Close();
                        Show(null);
                    }
                };
            }

            if (!_closing.IsRunning)
            {
                _closing.Start();
            }

            return;
        }

        _closing?.Stop();
        var app = _source!.Value.App;
        if (_listener is { Stale: false } listening && listening.App == app)
        {
            return;
        }

        // 换一份接着听的那一下条停在原处，不先弹回静止的样子
        Close();
        _listener = new Listener(app, DispatcherQueue.GetForCurrentThread());
        _listener.Start();
    }

    private static void Close()
    {
        _listener?.Stop();
        _listener = null;
    }

    private static void Show(double[]? levels)
    {
        Current = levels;
        foreach (var bars in Viewers)
        {
            bars.Levels(levels);
        }
    }

    /// <summary>一拍（界面线程上）：高低、下一步怎么办。</summary>
    private static void Beat(Listener from, double[] levels, bool silent, BarSilence.Next next)
    {
        if (!ReferenceEquals(from, _listener))
        {
            return;
        }

        if (!silent && !_heard)
        {
            _heard = true;
            HearsNothing = false;
        }

        // 这次打开以来听到过的：现在的静是真的静，条落到底；还没听到过的摆静止的样子
        if (_heard)
        {
            Show(levels);
        }

        if (next == BarSilence.Next.Wait)
        {
            HearsNothing = !_heard;
        }
        else if (next == BarSilence.Next.Rebuild)
        {
            from.Stale = true;
            Sync();
        }

        TellHearing();
    }

    private static void Failed(Listener from, bool unsupported)
    {
        if (ReferenceEquals(from, _listener))
        {
            _listener = null;
            Unsupported |= unsupported;
            HearsNothing = !_heard;
            _gaveUp = _source;
            TellHearing();
            Show(null);
        }
    }

    /// <summary>听一个程序的一份：从开到关一条线程。</summary>
    private sealed class Listener(string app, DispatcherQueue queue)
    {
        // 文档里进程回环给的例子就是这一种格式；GetMixFormat 在它上面用不了
        private const int Rate = 44100;
        private const int Channels = 2;

        private readonly ManualResetEventSlim _stop = new();

        /// <summary>一直没声音，慢点看。</summary>
        private volatile bool _quiet;

        public string App => app;

        public bool Quiet => _quiet;

        /// <summary>不能接着用了（只在界面线程上读写）。</summary>
        public bool Stale { get; set; }

        public void Start() => new Thread(Run) { IsBackground = true, Name = "island-bars", Priority = ThreadPriority.BelowNormal }.Start();

        public void Stop() => _stop.Set();

        private void Run()
        {
            var tracks = new List<Tap>();
            Interlocked.Increment(ref _threads);
            try
            {
                var roots = NowPlayingApp.Processes(app);
                foreach (var pid in roots)
                {
                    if (!_stop.IsSet && Tap.Open(pid, Rate, Channels) is { } tap)
                    {
                        tracks.Add(tap);
                    }
                }

                if (tracks.Count == 0)
                {
                    Log.Warn($"island.bars-failed processes={roots.Count}");
                    // 微软写的是 20348 起才有：更早的系统上开不了多半就是没有；新的系统上是那一刻没开成（音频服务在重启、程序刚退），换首歌再试
                    var old = roots.Count > 0 && Environment.OSVersion.Version.Build < 20348;
                    queue.TryEnqueue(() => Failed(this, unsupported: old && !_heard));
                    return;
                }

                Log.Info($"island.bars-listening processes={tracks.Count}");
                Listen(tracks);
            }
            catch (Exception ex)
            {
                // 听到一半那个程序退了、音频服务重启了
                Log.Warn($"island.bars-stopped {ex.GetType().Name} hr=0x{ex.HResult:X8}");
                queue.TryEnqueue(() => Failed(this, unsupported: false));
            }
            finally
            {
                foreach (var tap in tracks)
                {
                    tap.Dispose();
                }

                Interlocked.Decrement(ref _threads);
            }
        }

        private void Listen(List<Tap> taps)
        {
            var bars = new BarLevels();
            var silence = new BarSilence();
            while (!_stop.Wait(_quiet ? BarLevels.BeatMilliseconds * 5 : BarLevels.BeatMilliseconds))
            {
                var loudness = new float[SoundBands.Count];
                foreach (var tap in taps)
                {
                    var one = tap.Take();
                    for (var band = 0; band < loudness.Length; band++)
                    {
                        loudness[band] = Math.Max(loudness[band], one[band]);
                    }
                }

                var silent = loudness.Max() <= BarSilence.Threshold;
                // 不要授权：静就是真静，一直没声音也只是慢点看，不停手
                var next = silence.Step(silent, wasHeard: true);
                _quiet = !silent ? false : _quiet || next == BarSilence.Next.Wait;
                var levels = bars.Step(loudness);
                queue.TryEnqueue(() => Beat(this, levels, silent, next));
                if (next == BarSilence.Next.Rebuild)
                {
                    return;
                }
            }
        }
    }

    /// <summary>一棵进程树的回环采集：只在 Listener 的线程上用。</summary>
    private sealed class Tap : IDisposable
    {
        private const uint StreamFlagsLoopback = 0x00020000;
        private const uint StreamFlagsEventCallback = 0x00040000;
        private const uint BufferFlagsSilent = 0x2;

        private readonly SoundBands _bands;
        private readonly int _channels;
        private readonly AutoResetEvent _ready = new(false);
        private IAudioClient* _client;
        private IAudioCaptureClient* _capture;
        private float[] _mono = new float[4096];

        private Tap(IAudioClient* client, int rate, int channels)
        {
            // 指针不能进元组
            _client = client;
            _channels = channels;
            _bands = new SoundBands(rate);
        }

        public static Tap? Open(uint pid, int rate, int channels)
        {
            var client = Activate(pid);
            if (client is null)
            {
                return null;
            }

            var tap = new Tap(client, rate, channels);
            try
            {
                var format = new WAVEFORMATEX
                {
                    wFormatTag = 1, // WAVE_FORMAT_PCM
                    nChannels = (ushort)channels,
                    nSamplesPerSec = (uint)rate,
                    wBitsPerSample = 16,
                    nBlockAlign = (ushort)(channels * 2),
                    nAvgBytesPerSec = (uint)(rate * channels * 2),
                };
                // 缓冲半秒：我们 50 毫秒（静着时 250）来取一次，不等它的事件；事件只是这种采集一定要给
                client->Initialize(
                    AUDCLNT_SHAREMODE.AUDCLNT_SHAREMODE_SHARED, StreamFlagsLoopback | StreamFlagsEventCallback,
                    5_000_000, 0, &format, null);
                client->SetEventHandle(new Windows.Win32.Foundation.HANDLE(tap._ready.SafeWaitHandle.DangerousGetHandle()));
                IAudioCaptureClient* capture = null;
                var iid = typeof(IAudioCaptureClient).GUID;
                client->GetService(&iid, (void**)&capture);
                tap._capture = capture;
                client->Start();
                return tap;
            }
            catch (Exception ex)
            {
                Log.Warn($"island.bars-open-failed hr=0x{ex.HResult:X8}");
                tap.Dispose();
                return null;
            }
        }

        /// <summary>这一拍攒下的都取走，数五段各有多响。</summary>
        public float[] Take()
        {
            uint next;
            _capture->GetNextPacketSize(&next);
            while (next > 0)
            {
                byte* data = null;
                uint frames = 0;
                uint flags = 0;
                ulong position = 0;
                ulong time = 0;
                _capture->GetBuffer(&data, &frames, &flags, &position, &time);
                try
                {
                    Feed((short*)data, (int)frames, silent: (flags & BufferFlagsSilent) != 0 || data is null);
                }
                finally
                {
                    _capture->ReleaseBuffer(frames);
                }

                _capture->GetNextPacketSize(&next);
            }

            return _bands.Take();
        }

        private void Feed(short* samples, int frames, bool silent)
        {
            if (_mono.Length < frames)
            {
                _mono = new float[frames];
            }

            var mono = _mono.AsSpan(0, frames);
            if (silent)
            {
                mono.Clear();
            }
            else
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var sum = 0;
                    for (var channel = 0; channel < _channels; channel++)
                    {
                        sum += samples[frame * _channels + channel];
                    }

                    mono[frame] = sum / (32768f * _channels);
                }
            }

            _bands.Feed(mono);
        }

        public void Dispose()
        {
            if (_capture is not null)
            {
                _capture->Release();
                _capture = null;
            }

            if (_client is not null)
            {
                try
                {
                    _client->Stop();
                }
                catch (Exception ex)
                {
                    // 没开始成、设备已经没了
                    Log.Info($"island.bars-stop hr=0x{ex.HResult:X8}");
                }

                _client->Release();
                _client = null;
            }

            _ready.Dispose();
        }
    }

    // ---- 开一份进程回环：ActivateAudioInterfaceAsync 在别的线程上回话，等它一下

    private static readonly Guid IidUnknown = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid IidAgile = new("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90");
    private static readonly Guid IidHandler = new("41D949AB-9862-444A-80F6-C261334DA5EB"); // IActivateAudioInterfaceCompletionHandler
    private static readonly AutoResetEvent Activated = new(false);

    /// <summary>开是一个一个来的（回话的对象、事件只有一份）。</summary>
    private static readonly Lock Gate = new();
    private static void* _handler;

    private static IAudioClient* Activate(uint pid)
    {
        lock (Gate)
        {
            if (_handler is null)
            {
                _handler = CreateHandler();
            }

            Activated.Reset();
            var what = new LoopbackParams { Type = 1 /* PROCESS_LOOPBACK */, Pid = pid, Mode = 0 /* 连它的子进程一起 */ };
            var value = new BlobVariant { Type = 65 /* VT_BLOB */, Size = (uint)sizeof(LoopbackParams), Data = &what };
            var iid = typeof(IAudioClient).GUID;
            void* operation = null;
            int result;
            fixed (char* path = @"VAD\Process_Loopback")
            {
                result = ActivateAudioInterfaceAsync(path, &iid, &value, _handler, &operation);
            }

            if (result < 0 || operation is null)
            {
                Log.Warn($"island.bars-activate-failed hr=0x{result:X8}");
                return null;
            }

            try
            {
                if (!Activated.WaitOne(3000))
                {
                    Log.Warn("island.bars-activate-timeout");
                    return null;
                }

                var opened = 0;
                void* client = null;
                // IActivateAudioInterfaceAsyncOperation::GetActivateResult（虚表第 4 格）
                result = ((delegate* unmanaged[Stdcall]<void*, int*, void**, int>)(*(void***)operation)[3])(operation, &opened, &client);
                if (result < 0 || opened < 0 || client is null)
                {
                    Log.Warn($"island.bars-activate-failed hr=0x{(result < 0 ? result : opened):X8}");
                    return null;
                }

                return (IAudioClient*)client;
            }
            finally
            {
                ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)operation)[2])(operation);
            }
        }
    }

    /// <summary>没有状态的回调对象，跟着进程走、不放（写法同 ShelfCatcher.CreateTarget）；一定要认 IAgileObject，不然系统不收。</summary>
    private static void* CreateHandler()
    {
        var table = (void**)NativeMemory.Alloc(5, (nuint)sizeof(void*));
        table[0] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[1] = (delegate* unmanaged[Stdcall]<void*, uint>)&Count;
        table[2] = (delegate* unmanaged[Stdcall]<void*, uint>)&Count;
        table[3] = (delegate* unmanaged[Stdcall]<void*, void*, int>)&Completed;
        table[4] = table;
        return &table[4];
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int QueryInterface(void* self, Guid* iid, void** result)
    {
        if (iid is null || result is null)
        {
            return unchecked((int)0x80004003); // E_POINTER
        }

        var known = *iid == IidUnknown || *iid == IidAgile || *iid == IidHandler;
        *result = known ? self : null;
        return known ? 0 : unchecked((int)0x80004002); // E_NOINTERFACE
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static uint Count(void* self) => 1;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int Completed(void* self, void* operation)
    {
        Activated.Set();
        return 0;
    }

    /// <summary>AUDIOCLIENT_ACTIVATION_PARAMS。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct LoopbackParams
    {
        public int Type;
        public uint Pid;
        public int Mode;
    }

    /// <summary>PROPVARIANT 装一块数据（64 位的排法）。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct BlobVariant
    {
        [FieldOffset(0)]
        public ushort Type;

        [FieldOffset(8)]
        public uint Size;

        [FieldOffset(16)]
        public void* Data;
    }

    [LibraryImport("mmdevapi.dll")]
    private static partial int ActivateAudioInterfaceAsync(char* path, Guid* iid, BlobVariant* parameters, void* handler, void** operation);
}
