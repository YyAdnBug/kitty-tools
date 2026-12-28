// HDR 屏截图不过曝（2026-12-08，用户反馈「截图老是 HDR 过曝」）：Windows 开着 HDR 时，BitBlt 和 WGC 的 8 位格式对普通 8 位窗口换算得对，
// 可按 HDR 画的内容（浮点交换链：HDR 视频、浏览器里的 HDR 图、游戏）不除「SDR 内容亮度」那个倍数、直接截断，截出来一片过曝
// （实测数见 Core HdrToneMap 文件头）。开着 HDR 的屏改用 Windows.Graphics.Capture 抓 RGBA16F（scRGB）帧，按这块屏的 SDR 白
// （DisplayConfig 的 SDR_WHITE_LEVEL）交给 Core HdrToneMap 换回 sRGB 8 位：普通窗口和 BitBlt 一样，HDR 内容和屏幕上看到的一样，
// 比 SDR 白亮的高光按最亮的通道等比压到白。没开 HDR 的屏（含 Windows 11 自动颜色管理那种广色域模式）、
// 这里建不起来的（WGC / D3D 失败、1 秒没帧、尺寸对不上）调用方照旧 BitBlt。
// 一个实例 = 一块屏（或一扇窗口）上开着的一路：帧来了（WGC 的线程）就拷进自己的那张纹理，Read 时从它拷出要的那一块、分条映射到内存里换算。
// 冻结帧（ScreenCapture.CaptureAll）每块屏开一路、拿到第一帧读完就关；长截图（ScrollingCapture）一轮里开着，每拍读最新的那帧；
// 窗口截图带阴影（WindowShadowShot）窗口所在的屏开着 HDR 时抓那扇窗口。
// ponytail: Windows 10 没有 IsBorderRequired，抓 HDR 屏时屏幕边上会出黄框（不进图）；长截图那一轮一直在。
// 自检开关 KITTY_HDR_FORCE=1（只认自检档）让没开 HDR 的屏也走这条路（SDR 白当 1），拿来和 BitBlt 逐像素比（--capture-probe=hdr）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi.Common;

namespace KittyTools;

internal sealed unsafe partial class HdrCapture : IDisposable
{
    /// <summary>一次映射多少行（4K 宽一条约 7.9 MB；整屏一次拷出来要 66 MB）。</summary>
    private const int BandRows = 256;

    private readonly object _gate = new();
    private readonly D3DContext _context;
    private readonly Direct3D11CaptureFramePool _pool;
    private readonly GraphicsCaptureSession _session;
    private readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>抓的这一块在 Read 用的坐标里在哪：屏是它的整块范围（全局物理像素），窗口是 (0, 0, 宽, 高)。</summary>
    private readonly PixelBounds _bounds;
    private readonly float _whiteScale;

    /// <summary>最新那帧的拷贝（整块屏，RGBA16F）；帧池的帧放回去以后还能读。</summary>
    private ID3D11Texture2D* _latest;

    /// <summary>读回内存用的那一条（宽 = 上次读的宽，高 = BandRows）。</summary>
    private ID3D11Texture2D* _staging;
    private int _stagingWidth;
    private bool _closed;

    /// <summary>开好的那一刻（Stopwatch）；第一次 Read 记一笔等了多久、换算花了多久（只记第一次，长截图每拍都读）。</summary>
    private readonly long _openedAt = Stopwatch.GetTimestamp();
    private bool _reported;

    /// <summary>WGC 的线程上正在跑的回调有几个：关的时候等它们出来再放设备（拿着帧和纹理）。</summary>
    private int _callbacks;

    private HdrCapture(D3DContext context, GraphicsCaptureItem item, PixelBounds bounds, float whiteScale, bool withCursor)
    {
        _context = context;
        _bounds = bounds;
        _whiteScale = whiteScale;
        _latest = CreateTexture(bounds.Width, bounds.Height, staging: false);
        if (_latest is null)
        {
            throw new InvalidOperationException("texture");
        }

        _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(context.WinRt, DirectXPixelFormat.R16G16B16A16Float, 2, item.Size);
        _pool.FrameArrived += OnFrameArrived;
        _session = _pool.CreateCaptureSession(item);
        try
        {
            _session.IsCursorCaptureEnabled = withCursor;
        }
        catch
        {
            // 老系统没有这个属性（默认带指针）。
        }

        try
        {
            _session.IsBorderRequired = false;
        }
        catch
        {
            // Windows 10：没有这个属性，屏幕边上出黄框（不进图）。
        }

        _session.StartCapture();
    }

    /// <summary>
    /// 这块屏开着 HDR 时 SDR 白在 scRGB 里是几（1.0 = 80 尼特）；没开 HDR、读不到返回 null。
    /// 自检档带 KITTY_HDR_FORCE=1 时没开 HDR 的屏也返回 1（让 SDR 屏走这条路，和 BitBlt 比）。
    /// </summary>
    public static float? WhiteScaleOf(IntPtr monitor)
    {
        try
        {
            if (TargetOf(monitor) is not { } target)
            {
                return Forced ? 1f : null;
            }

            if (!IsHdr(target))
            {
                return Forced ? 1f : null;
            }

            var white = new SdrWhiteLevel
            {
                Header = Request(target, SdrWhiteLevelType, sizeof(SdrWhiteLevel)),
            };
            return HdrToneMap.WhiteScale(DisplayConfigGetDeviceInfo(&white.Header) == 0 ? white.Level : 0);
        }
        catch (Exception ex)
        {
            Log.Warn($"hdr.query-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
    }

    /// <summary>(x, y) 所在那块屏的 <see cref="WhiteScaleOf"/>（自检看）。</summary>
    public static float? WhiteScaleAt(int x, int y)
    {
        var monitor = MonitorAt(x, y, out _);
        return monitor == IntPtr.Zero ? null : WhiteScaleOf(monitor);
    }

    private static bool Forced => Paths.IsTestProfile && Environment.GetEnvironmentVariable("KITTY_HDR_FORCE") == "1";

    /// <summary>在这块屏（bounds 是它的整块范围）上开一路；没开 HDR、建不起来返回 null（调用方 BitBlt）。</summary>
    public static HdrCapture? Open(IntPtr monitor, PixelBounds bounds, bool withCursor)
    {
        var started = Stopwatch.GetTimestamp();
        if (WhiteScaleOf(monitor) is not { } white)
        {
            return null;
        }

        var queried = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        D3DContext? context = null;
        try
        {
            context = D3DContext.Create(out _);
            var device = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (context is null || WgcInterop.ForMonitor(monitor) is not { } item)
            {
                return null;
            }

            // 尺寸对不上（转了方向、正在换分辨率）：拷不进同一张纹理，别冒险。
            if (item.Size.Width != bounds.Width || item.Size.Height != bounds.Height)
            {
                Log.Warn($"hdr.size-mismatch item={item.Size.Width}x{item.Size.Height} monitor={bounds.Width}x{bounds.Height}");
                return null;
            }

            var capture = new HdrCapture(context, item, bounds, white, withCursor);
            context = null;
            Log.Info($"hdr.open {bounds.Width}x{bounds.Height} white={white:F2} query={queried:F1}ms device={device:F1}ms " +
                     $"total={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1}ms");
            return capture;
        }
        catch (Exception ex)
        {
            Log.Warn($"hdr.open-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
        finally
        {
            context?.Dispose();
        }
    }

    /// <summary>
    /// 单个窗口（WindowShadowShot）：窗口所在的那块屏（跨屏时占得多的那块）开着 HDR 才开；Read 的坐标是窗口自己的 (0, 0, 宽, 高)。
    /// </summary>
    public static HdrCapture? OpenWindow(IntPtr hwnd, out int width, out int height)
    {
        width = height = 0;
        if (WhiteScaleOf(MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */)) is not { } white)
        {
            return null;
        }

        D3DContext? context = null;
        try
        {
            context = D3DContext.Create(out _);
            if (context is null || WgcInterop.ForWindow(hwnd) is not { } item || item.Size.Width <= 0 || item.Size.Height <= 0)
            {
                return null;
            }

            var capture = new HdrCapture(context, item, new PixelBounds(0, 0, item.Size.Width, item.Size.Height), white, withCursor: false);
            context = null;
            (width, height) = (item.Size.Width, item.Size.Height);
            Log.Info($"hdr.open-window {width}x{height} white={white:F2}");
            return capture;
        }
        catch (Exception ex)
        {
            Log.Warn($"hdr.open-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
        finally
        {
            context?.Dispose();
        }
    }

    /// <summary>选区（物理像素，全局坐标）整个落在的那块屏上开一路；那块屏没开 HDR、选区跨屏返回 null。</summary>
    public static HdrCapture? OpenAt(PixelBounds rect)
    {
        var monitor = MonitorAt(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2, out var bounds);
        return monitor == IntPtr.Zero || rect.Left < bounds.Left || rect.Top < bounds.Top ||
               rect.Right > bounds.Right || rect.Bottom > bounds.Bottom
            ? null
            : Open(monitor, bounds, withCursor: false);
    }

    /// <summary>
    /// 抓的那一块里的一块（屏：全局物理像素；窗口：窗口里的像素；夹进范围）→ BGRA（alpha 255）。还没有帧时最多等 timeoutMs；等不到、出错返回 null。
    /// 只在一个线程上调（UI 线程）。
    /// </summary>
    public byte[]? Read(PixelBounds rect, int timeoutMs = 1000)
    {
        var left = Math.Clamp(rect.Left - _bounds.Left, 0, _bounds.Width);
        var top = Math.Clamp(rect.Top - _bounds.Top, 0, _bounds.Height);
        var width = Math.Clamp(rect.Right - _bounds.Left, left, _bounds.Width) - left;
        var height = Math.Clamp(rect.Bottom - _bounds.Top, top, _bounds.Height) - top;
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        try
        {
            // 阻塞等：帧在 WGC 自己的线程上到，不用 UI 线程转。
            var called = Stopwatch.GetTimestamp();
            if (!_first.Task.Wait(timeoutMs))
            {
                Log.Warn($"hdr.no-frame {timeoutMs}ms");
                return null;
            }

            var waited = Stopwatch.GetElapsedTime(called).TotalMilliseconds;
            var sinceOpen = Stopwatch.GetElapsedTime(_openedAt).TotalMilliseconds;

            var output = new byte[width * height * 4];
            lock (_gate)
            {
                if (_closed)
                {
                    return null;
                }

                if (_staging is null || _stagingWidth != width)
                {
                    if (_staging is not null)
                    {
                        _staging->Release();
                    }

                    _staging = CreateTexture(width, BandRows, staging: true);
                    _stagingWidth = width;
                    if (_staging is null)
                    {
                        return null;
                    }
                }

                for (var y = 0; y < height; y += BandRows)
                {
                    var rows = Math.Min(BandRows, height - y);
                    var box = new D3D11_BOX
                    {
                        left = (uint)left,
                        top = (uint)(top + y),
                        front = 0,
                        right = (uint)(left + width),
                        bottom = (uint)(top + y + rows),
                        back = 1,
                    };
                    _context.Context->CopySubresourceRegion(
                        (ID3D11Resource*)_staging, 0, 0, 0, 0, (ID3D11Resource*)_latest, 0, &box);
                    _context.Context->Map((ID3D11Resource*)_staging, 0, D3D11_MAP.D3D11_MAP_READ, 0, out var mapped);
                    try
                    {
                        var data = (nint)mapped.pData;
                        var pitch = (int)mapped.RowPitch;
                        var white = _whiteScale;
                        var start = y;
                        Parallel.For(0, rows, row =>
                        {
                            var source = new ReadOnlySpan<Half>((void*)(data + row * pitch), width * 4);
                            HdrToneMap.ConvertRow(source, white, output.AsSpan((start + row) * width * 4, width * 4));
                        });
                    }
                    finally
                    {
                        _context.Context->Unmap((ID3D11Resource*)_staging, 0);
                    }
                }
            }

            if (!_reported)
            {
                _reported = true;
                Log.Info($"hdr.read {width}x{height} sinceOpen={sinceOpen:F1}ms waited={waited:F1}ms " +
                         $"convert={Stopwatch.GetElapsedTime(called).TotalMilliseconds - waited:F1}ms");
            }

            return output;
        }
        catch (Exception ex)
        {
            Log.Warn($"hdr.read-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
    }

    /// <summary>第一帧到了就完成：不想在 UI 线程上阻塞等的（窗口截图带阴影）先 await 它，再 Read(rect, 0)。</summary>
    public Task FirstFrame => _first.Task;

    public void Dispose()
    {
        var started = Stopwatch.GetTimestamp();
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
        }

        try
        {
            _session.Dispose();
            _pool.FrameArrived -= OnFrameArrived;
            _pool.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn($"hdr.close-failed 0x{ex.HResult:X8}");
        }

        // WGC 的线程这时可能还在回调里（拿着帧、surface）：等它出来（最多 200 ms），再拿着锁放纹理。
        var deadline = Environment.TickCount64 + 200;
        while (Volatile.Read(ref _callbacks) > 0 && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(1);
        }

        lock (_gate)
        {
            if (_staging is not null)
            {
                _staging->Release();
                _staging = null;
            }

            if (_latest is not null)
            {
                _latest->Release();
                _latest = null;
            }

            // 回调里拷进来的那几下可能还排在命令队列里、拿着纹理：清掉、交出去，设备才放得干净。
            _context.Context->ClearState();
            _context.Context->Flush();
        }

        _context.Dispose();
        if (Stopwatch.GetElapsedTime(started).TotalMilliseconds is var closing and > 15)
        {
            Log.Info($"hdr.close slow={closing:F1}ms");
        }
    }

    private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
    {
        Interlocked.Increment(ref _callbacks);
        try
        {
            using var frame = sender.TryGetNextFrame();
            if (frame is null)
            {
                return;
            }

            // 同 WgcRecorder：每取一次 Surface 是一个新包装，拿着纹理和设备，要关。
            using var surface = frame.Surface;
            lock (_gate)
            {
                if (_closed)
                {
                    return;
                }

                var texture = WgcInterop.TextureOf(surface);
                try
                {
                    texture->GetDesc(out var desc);
                    if (desc.Width != (uint)_bounds.Width || desc.Height != (uint)_bounds.Height)
                    {
                        // 分辨率中途变了（帧池是按开的时候的尺寸建的）：这帧不要，Read 读的还是上一帧。
                        return;
                    }

                    _context.Context->CopyResource((ID3D11Resource*)_latest, (ID3D11Resource*)texture);
                }
                finally
                {
                    texture->Release();
                }
            }

            _first.TrySetResult();
        }
        catch (Exception ex)
        {
            Log.Warn($"hdr.frame-failed 0x{ex.HResult:X8}");
        }
        finally
        {
            Interlocked.Decrement(ref _callbacks);
        }
    }

    private ID3D11Texture2D* CreateTexture(int width, int height, bool staging)
    {
        var desc = new D3D11_TEXTURE2D_DESC
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            Usage = staging ? D3D11_USAGE.D3D11_USAGE_STAGING : D3D11_USAGE.D3D11_USAGE_DEFAULT,
            BindFlags = staging ? 0 : D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE,
            CPUAccessFlags = staging ? D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_READ : 0,
        };
        ID3D11Texture2D* texture = null;
        _context.Device->CreateTexture2D(desc, null, &texture);
        return texture;
    }

    // ---- 这块屏是不是开着 HDR、SDR 白多亮（CCD：QueryDisplayConfig + DisplayConfigGetDeviceInfo）

    private const uint QdcOnlyActivePaths = 0x2;
    private const uint SourceNameType = 1;
    private const uint AdvancedColorInfoType = 9;
    private const uint SdrWhiteLevelType = 11;
    private const uint AdvancedColorInfo2Type = 15;

    /// <summary>DISPLAYCONFIG_ADVANCED_COLOR_MODE_HDR（ADVANCED_COLOR_INFO_2 的 activeColorMode；0 SDR、1 广色域、2 HDR）。</summary>
    private const uint ColorModeHdr = 2;

    private readonly record struct Target(Luid Adapter, uint Id);

    private static DeviceInfoHeader Request(Target target, uint type, int size)
        => new() { Type = type, Size = (uint)size, Adapter = target.Adapter, Id = target.Id };

    /// <summary>
    /// HDR 开着：Windows 11 24H2 起看 ADVANCED_COLOR_INFO_2 的当前模式（广色域那档不算）；
    /// 更早的看 ADVANCED_COLOR_INFO：advancedColorEnabled 且不是强制的广色域（wideColorEnforced）。
    /// </summary>
    private static bool IsHdr(Target target)
    {
        var second = new AdvancedColorInfo2 { Header = Request(target, AdvancedColorInfo2Type, sizeof(AdvancedColorInfo2)) };
        if (DisplayConfigGetDeviceInfo(&second.Header) == 0)
        {
            return second.ActiveColorMode == ColorModeHdr;
        }

        var first = new AdvancedColorInfo { Header = Request(target, AdvancedColorInfoType, sizeof(AdvancedColorInfo)) };
        return DisplayConfigGetDeviceInfo(&first.Header) == 0 && (first.Value & 0x2) != 0 && (first.Value & 0x4) == 0;
    }

    /// <summary>HMONITOR → 它在 CCD 里的那个目标（按 \\.\DISPLAYn 这个名字对）；复制屏时取第一个。</summary>
    private static Target? TargetOf(IntPtr monitor)
    {
        var info = new MonitorInfoEx { Size = (uint)sizeof(MonitorInfoEx) };
        if (!GetMonitorInfoW(monitor, &info))
        {
            return null;
        }

        var device = new string(info.Device, 0, 32).TrimEnd('\0');
        if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out var pathCount, out var modeCount) != 0 || pathCount == 0)
        {
            return null;
        }

        var paths = new PathInfo[pathCount];
        var modes = new ModeInfo[Math.Max(1u, modeCount)];
        fixed (PathInfo* pathPointer = paths)
        fixed (ModeInfo* modePointer = modes)
        {
            if (QueryDisplayConfig(QdcOnlyActivePaths, &pathCount, pathPointer, &modeCount, modePointer, IntPtr.Zero) != 0)
            {
                return null;
            }
        }

        for (var index = 0; index < pathCount; index++)
        {
            var name = new SourceDeviceName
            {
                Header = new DeviceInfoHeader
                {
                    Type = SourceNameType,
                    Size = (uint)sizeof(SourceDeviceName),
                    Adapter = paths[index].SourceAdapter,
                    Id = paths[index].SourceId,
                },
            };
            if (DisplayConfigGetDeviceInfo(&name.Header) == 0 &&
                string.Equals(new string(name.GdiDeviceName, 0, 32).TrimEnd('\0'), device, StringComparison.OrdinalIgnoreCase))
            {
                return new Target(paths[index].TargetAdapter, paths[index].TargetId);
            }
        }

        return null;
    }

    private static IntPtr MonitorAt(int x, int y, out PixelBounds bounds)
    {
        bounds = default;
        var monitor = MonitorFromPoint(new Point { X = x, Y = y }, 0 /* MONITOR_DEFAULTTONULL */);
        var info = new MonitorInfoEx { Size = (uint)sizeof(MonitorInfoEx) };
        if (monitor == IntPtr.Zero || !GetMonitorInfoW(monitor, &info))
        {
            return IntPtr.Zero;
        }

        bounds = new PixelBounds(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom);
        return monitor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint Low;
        public int High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfoEx
    {
        public uint Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
        public fixed char Device[32];
    }

    /// <summary>DISPLAYCONFIG_PATH_INFO（72 字节）：只用来源和目标的适配器、编号。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public Luid SourceAdapter;
        public uint SourceId;
        public uint SourceModeIndex;
        public uint SourceStatus;
        public Luid TargetAdapter;
        public uint TargetId;
        public uint TargetModeIndex;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public uint RefreshNumerator;
        public uint RefreshDenominator;
        public uint ScanLineOrdering;
        public int TargetAvailable;
        public uint TargetStatus;
        public uint Flags;
    }

    /// <summary>DISPLAYCONFIG_MODE_INFO（64 字节）：不读，只占地方。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct ModeInfo
    {
        public uint InfoType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoHeader
    {
        public uint Type;
        public uint Size;
        public Luid Adapter;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SourceDeviceName
    {
        public DeviceInfoHeader Header;
        public fixed char GdiDeviceName[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdvancedColorInfo
    {
        public DeviceInfoHeader Header;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdvancedColorInfo2
    {
        public DeviceInfoHeader Header;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
        public uint ActiveColorMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SdrWhiteLevel
    {
        public DeviceInfoHeader Header;
        public uint Level;
    }

    [LibraryImport("user32.dll")]
    private static partial int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [LibraryImport("user32.dll")]
    private static partial int QueryDisplayConfig(
        uint flags, uint* pathCount, PathInfo* paths, uint* modeCount, ModeInfo* modes, IntPtr topology);

    [LibraryImport("user32.dll")]
    private static partial int DisplayConfigGetDeviceInfo(DeviceInfoHeader* request);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(IntPtr monitor, MonitorInfoEx* info);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromPoint(Point point, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
}
