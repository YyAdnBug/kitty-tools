// 取摄像头画面（PLAN-v52；mac 是 AVCaptureSession + 系统的预览图层，这里 MediaCapture + MediaFrameReader 一帧帧取来交给 CameraBubble 画）：
// 挑一路彩色的（RecordCameraRules.Pick）→ 开 → 第一帧到了才算开起来 → 每来一帧交给小窗。开一次常要半秒到一秒多，开、停、放开全在线程池上，
// 不碰 UI 线程；相机灯只在它开着的时候亮。
// 先用共享的方式（SharedReadOnly）：开会软件正用着摄像头也收得到画面、不抢它的；共享的收不到画面（有的驱动没人开着时不出）再独占开一次。
// 让系统边取边缩、转成 BGRA（短边最多 540），格式缩不了就要原大小的、画的时候再缩。上一帧还没画完就丢掉新的，不会越积越多。
// 拔掉、驱动出错（MediaCapture.Failed）、开着却 5 秒没有新画面，都当断开（lost，后台线程上来，只来一次）。
// 日志只记毫秒数、错误码、多大的画面，不记设备名。
// ponytail: 用这一路现在的格式，不挑分辨率（共享的方式改不了格式）；平板竖着拿时不转画面，真机上看见倒了再按 Rotation 转。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;

namespace KittyTools;

internal sealed class CameraFeed
{
    /// <summary>开起来之后等第一帧最多多久。</summary>
    private const int FirstFrameMs = 4000;

    /// <summary>自检的假画面没有这两样。</summary>
    private readonly MediaCapture? _capture;
    private readonly MediaFrameReader? _reader;
    private readonly Action<CameraFeed> _lost;
    private readonly TaskCompletionSource<(int Width, int Height)> _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Timer _watchdog;
    private byte[] _bytes = Array.Empty<byte>();
    private long _lastFrameAt;
    private int _busy;
    private int _ended;
    private int _stopped;
    private bool _warned;

    private CameraFeed(MediaCapture capture, MediaFrameReader reader, Action<CameraFeed> lost)
    {
        _capture = capture;
        _reader = reader;
        _lost = lost;
        _watchdog = new Timer(_ => CheckStalled(), null, Timeout.Infinite, Timeout.Infinite);
        reader.FrameArrived += OnFrame;
        capture.Failed += OnFailed;
    }

    /// <summary>自检的假画面（没有摄像头的电脑、虚拟机）：每 33 ms 画一张走着的图案，drop 是 5 秒后当拔掉了。</summary>
    private CameraFeed(bool drop, Action<CameraFeed> lost)
    {
        _lost = lost;
        var (width, height) = (640, 480);
        var bytes = new byte[width * height * 4];
        var started = Environment.TickCount64;
        _first.TrySetResult((width, height));
        _watchdog = new Timer(_ =>
        {
            var elapsed = Environment.TickCount64 - started;
            // 左半粉、右半蓝（小窗里应当反过来：左蓝右粉），中间一条白线两秒走一个来回
            var bar = (int)(Math.Abs(elapsed % 2000 - 1000) * (width - 8) / 1000);
            for (var index = 0; index < bytes.Length; index += 4)
            {
                var x = index / 4 % width;
                var (b, g, r) = x >= bar && x < bar + 8 ? (255, 255, 255) : x < width / 2 ? (126, 77, 255) : (255, 144, 74);
                (bytes[index], bytes[index + 1], bytes[index + 2], bytes[index + 3]) = ((byte)b, (byte)g, (byte)r, 255);
            }

            CameraBubble.Push(bytes, width, height);
            if (drop && elapsed > 5000)
            {
                End("fake");
            }
        }, null, 0, 33);
    }

    /// <summary>
    /// 自检档的 KITTY_FAKE_CAMERA：denied / denied-desktop 当成没授权，none 没有摄像头，busy 这会儿开不了，pattern 假画面，drop 假画面播 5 秒断开。
    /// </summary>
    internal static string? FakeKind
        => Paths.IsTestProfile && Environment.GetEnvironmentVariable("KITTY_FAKE_CAMERA") is { Length: > 0 } fake ? fake : null;

    /// <summary>开摄像头（线程池上）。开起来了交回这一路画面；开不起来交回是哪一种。lost：开着的断开了、出错了。</summary>
    public static Task<(CameraStart Start, CameraFeed? Feed)> OpenAsync(Action<CameraFeed> lost) => Task.Run(() => OpenCoreAsync(lost));

    private static async Task<(CameraStart Start, CameraFeed? Feed)> OpenCoreAsync(Action<CameraFeed> lost)
    {
        var began = Environment.TickCount64;
        try
        {
            if (RecordingAccess.Camera() != CameraAccess.Allowed)
            {
                Log.Warn("record.camera-no-access");
                return (CameraStart.NoAccess, null);
            }

            if (FakeKind is { } fake)
            {
                return fake switch
                {
                    "none" => (CameraStart.NoCamera, null),
                    "busy" => (CameraStart.Unavailable, null),
                    _ => (CameraStart.Live, new CameraFeed(fake == "drop", lost)),
                };
            }

            var groups = await MediaFrameSourceGroup.FindAllAsync();
            if (RecordCameraRules.Pick(Sources(groups)) is not { } pick)
            {
                Log.Warn($"record.camera-none groups={groups.Count}");
                return (CameraStart.NoCamera, null);
            }

            var group = groups[pick.Group];
            var id = group.SourceInfos[pick.Index].Id;
            CameraFeed feed;
            try
            {
                feed = await OpenAsync(group, id, MediaCaptureSharingMode.SharedReadOnly, lost);
            }
            catch (Exception ex) when (RecordCameraRules.Failure(ex.HResult) != CameraStart.NoAccess)
            {
                Log.Info($"record.camera-shared-failed {ex.GetType().Name} 0x{ex.HResult:X8} ms={Environment.TickCount64 - began}");
                feed = await OpenAsync(group, id, MediaCaptureSharingMode.ExclusiveControl, lost);
            }

            var (width, height) = await feed._first.Task;
            Log.Info($"record.camera-opened ms={Environment.TickCount64 - began} {width}x{height}");
            return (CameraStart.Live, feed);
        }
        catch (Exception ex)
        {
            var start = RecordCameraRules.Failure(ex.HResult);
            Log.Warn($"record.camera-failed {start} {ex.GetType().Name} 0x{ex.HResult:X8} ms={Environment.TickCount64 - began}");
            return (start, null);
        }
    }

    /// <summary>系统列出来的每一路（红外、深度、只拍照片的那几路标成不是彩色的，不用）。</summary>
    private static IEnumerable<CameraSource> Sources(IReadOnlyList<MediaFrameSourceGroup> groups)
    {
        for (var group = 0; group < groups.Count; group++)
        {
            var infos = groups[group].SourceInfos;
            for (var index = 0; index < infos.Count; index++)
            {
                var info = infos[index];
                var panel = info.DeviceInformation?.EnclosureLocation?.Panel;
                yield return new CameraSource(
                    group, index,
                    Color: info.SourceKind == MediaFrameSourceKind.Color &&
                           info.MediaStreamType is MediaStreamType.VideoPreview or MediaStreamType.VideoRecord,
                    Preview: info.MediaStreamType == MediaStreamType.VideoPreview,
                    Front: panel == Windows.Devices.Enumeration.Panel.Front,
                    Back: panel == Windows.Devices.Enumeration.Panel.Back);
            }
        }
    }

    private static async Task<CameraFeed> OpenAsync(
        MediaFrameSourceGroup group, string id, MediaCaptureSharingMode mode, Action<CameraFeed> lost)
    {
        var capture = new MediaCapture();
        CameraFeed? feed = null;
        try
        {
            await capture.InitializeAsync(new MediaCaptureInitializationSettings
            {
                SourceGroup = group,
                SharingMode = mode,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                StreamingCaptureMode = StreamingCaptureMode.Video,
            });
            var reader = await ReaderAsync(capture, capture.FrameSources[id]);
            feed = new CameraFeed(capture, reader, lost);
            var status = await reader.StartAsync();
            if (status != MediaFrameReaderStartStatus.Success)
            {
                throw new InvalidOperationException($"reader {status}");
            }

            if (await Task.WhenAny(feed._first.Task, Task.Delay(FirstFrameMs)) != feed._first.Task)
            {
                throw new TimeoutException("no first frame");
            }

            feed._watchdog.Change(1000, 1000);
            return feed;
        }
        catch
        {
            if (feed is not null)
            {
                await feed.StopAsync();
            }
            else
            {
                capture.Dispose();
            }

            throw;
        }
    }

    private static async Task<MediaFrameReader> ReaderAsync(MediaCapture capture, MediaFrameSource source)
    {
        var format = source.CurrentFormat?.VideoFormat;
        var (width, height) = RecordCameraRules.ReadSize((int)(format?.Width ?? 1280), (int)(format?.Height ?? 720));
        try
        {
            return await capture.CreateFrameReaderAsync(
                source, MediaEncodingSubtypes.Argb32, new BitmapSize { Width = (uint)width, Height = (uint)height });
        }
        catch (Exception ex)
        {
            Log.Info($"record.camera-unscaled {ex.GetType().Name} 0x{ex.HResult:X8}");
            return await capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Argb32);
        }
    }

    private void OnFrame(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            using var bitmap = frame?.VideoMediaFrame?.SoftwareBitmap;
            if (bitmap is null)
            {
                return;
            }

            using var converted = bitmap.BitmapPixelFormat == BitmapPixelFormat.Bgra8
                ? null
                : SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
            var picture = converted ?? bitmap;
            var (width, height) = (picture.PixelWidth, picture.PixelHeight);
            var length = width * height * 4;
            if (_bytes.Length != length)
            {
                _bytes = new byte[length];
            }

            picture.CopyToBuffer(_bytes.AsBuffer());
            Interlocked.Exchange(ref _lastFrameAt, Environment.TickCount64);
            CameraBubble.Push(_bytes, width, height);
            _first.TrySetResult((width, height));
        }
        catch (Exception ex)
        {
            // 停下的那一刻还有一帧在路上；别的错只记第一次，一直这样的由「没有新画面」收掉
            if (!_warned && Volatile.Read(ref _stopped) == 0)
            {
                _warned = true;
                Log.Warn($"record.camera-frame-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            }
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private void OnFailed(MediaCapture sender, MediaCaptureFailedEventArgs errorEventArgs) => End($"failed 0x{errorEventArgs.Code:X8}");

    private void CheckStalled()
    {
        if (Environment.TickCount64 - Interlocked.Read(ref _lastFrameAt) > RecordCameraRules.StalledMs)
        {
            End("stalled");
        }
    }

    /// <summary>断开了 / 出错了：告诉 RecordCamera 一次（还没开起来的不算，那时由 OpenAsync 报）。</summary>
    private void End(string what)
    {
        if (Interlocked.Exchange(ref _ended, 1) == 1)
        {
            return;
        }

        Log.Warn($"record.camera-lost {what}");
        if (_first.Task.IsCompleted)
        {
            _lost(this);
        }
    }

    /// <summary>停下、放开摄像头（线程池上，灯跟着灭）；调几次都行，出了错只记日志、不往外抛。</summary>
    public Task StopAsync() => Task.Run(StopCoreAsync);

    private async Task StopCoreAsync()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 1)
        {
            return;
        }

        Interlocked.Exchange(ref _ended, 1);
        var began = Environment.TickCount64;
        _watchdog.Dispose();
        if (_capture is null || _reader is null)
        {
            return;
        }

        try
        {
            using (_capture)
            using (_reader)
            {
                _reader.FrameArrived -= OnFrame;
                _capture.Failed -= OnFailed;
                await _reader.StopAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"record.camera-stop-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        }

        Log.Info($"record.camera-stopped ms={Environment.TickCount64 - began}");
    }
}
