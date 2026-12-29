// 自检档：`--capture-probe=hdr-record`（2026-12-08 HDR 屏上录屏过曝），只写日志（grep `capture-probe hdr-record`），录下来的视频看完就删。
// shader：一张合成的浮点纹理（负值、NaN、无穷大、0–20 的亮度、随机色）过 HdrFrameConverter，读回来和 Core HdrToneMap.ConvertRow
// 逐像素比（几档 SDR 白，再带偏移画一块）：不用开 HDR 也能跑。
// record：左上角开 hdr-content 那扇色块窗（宽高故意是奇数），WGC 录选区（换算直接画进输出那条）、WGC 录窗口（奇数宽 → 缩放那条）、
// GDI 退路各录约 1.5 秒，解出中间一帧，记六块色块中心的颜色和按 HdrToneMap 算的期望值（H.264 往返有几个数的误差）。
// 录选区时第一块色块上压一扇普通的 8 位浮层（录屏用的那种分层窗口）：普通内容的颜色也要录对；录窗口再来一遍带点按圈的（圈是换算完以后画上去的）；
// 整屏「标准」清晰度（2560 → 1920，先整张换算再缩）录一遍。
// full：色块窗铺满那块屏、每帧挪一下，WGC 整屏 60 fps 录 3 秒，记这段的 CPU 和内存（录屏自己的 wgc.stats 也在日志里）——
// 和没开 HDR（不带 KITTY_HDR_FORCE）的一遍比。没开 HDR 的屏加 KITTY_HDR_FORCE=1 也走换算（SDR 白当 1）。
// `--capture-probe=hdr-record-switch`：录 12 秒一扇普通的 8 位浮层，录着时在外面把屏幕的 HDR 开 / 关一次，看录没录断、颜色变没变。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi.Common;

namespace KittyTools;

internal static class HdrRecordProbe
{
    public static async Task RunAsync()
    {
        ShaderCheck();

        var area = new PixelBounds(40, 40, 40 + 721, 40 + 161);
        var white = HdrCapture.WhiteScaleAt(area.Left + 10, area.Top + 10) ?? 1f;
        Windows.Win32.PInvoke.GetCursorPos(out var cursor);
        Log.Info($"capture-probe hdr-record white={white:F2} cursorInPatches={area.Contains(cursor.X, cursor.Y)}");
        var folder = Path.Combine(Path.GetTempPath(), "kitty-hdr-record-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (window, chain, _) = await CaptureProbe.PatchWindowAsync(area, white);
            using (chain)
            {
                await Task.Delay(700);
                var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
                var even = new PixelBounds(area.Left, area.Top, area.Left + 720, area.Top + 160);
                var layer = ShowPlain(new PixelRect(area.Left, area.Top, 60, 60));
                await Task.Delay(200);
                await RecordAsync("wgc-region", white, () => WgcRecorder.StartRegion(even, 30, folder, false, false, out _, out _), (30, 30));
                layer.Close();
                await RecordAsync("wgc-window", white, () => WgcRecorder.StartWindow(handle, 30, folder, false, false, out _, out _));
                // 点在第三块（白）的左上角，离取色的中心远
                RecordingEffects.Click(area.Left + 260, area.Top + 30, 0, down: true);
                await RecordAsync("wgc-window-click", white, () => WgcRecorder.StartWindow(handle, 30, folder, false, false, out _, out _), (260, 30));
                RecordingEffects.Clear();
                await RecordAsync("gdi", white, () => GdiMp4Recorder.StartRegion(even, 30, folder, false, false, out _, out _));
                window.Close();
            }

            await FullScreenAsync(folder, white);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch
            {
                // 没建起来
            }
        }
    }

    /// <summary>录屏时盖在屏上的那种分层窗口（8 位），涂成一块已知的颜色。</summary>
    private static LayeredLayer ShowPlain(PixelRect at)
    {
        var layer = new LayeredLayer();
        layer.Paint(at, at, "plain", ds => ds.Clear(Windows.UI.Color.FromArgb(255, 60, 130, 200)));
        return layer;
    }

    /// <summary>录着时外面开 / 关这块屏的 HDR：每半秒的画面里普通浮层还是不是 60,130,200，录没录断。</summary>
    public static async Task SwitchAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kitty-hdr-record-" + Guid.NewGuid().ToString("N"));
        var area = new PixelBounds(40, 40, 40 + 400, 40 + 200);
        var layer = ShowPlain(new PixelRect(area.Left, area.Top, area.Width, area.Height));
        try
        {
            await Task.Delay(300);
            var recorder = WgcRecorder.StartRegion(area, 30, folder, false, false, out var error, out _);
            if (recorder is null)
            {
                Log.Info($"capture-probe hdr-record-switch start-failed {error}");
                return;
            }

            var closed = 0;
            recorder.SourceClosed += () => Interlocked.Increment(ref closed);
            var whites = new List<string>();
            for (var second = 0; second < 12; second++)
            {
                whites.Add(HdrCapture.WhiteScaleAt(area.Left, area.Top)?.ToString("F2") ?? "sdr");
                await Task.Delay(1000);
            }

            var running = recorder.Running;
            var path = recorder.Stop();
            recorder.Dispose();
            var colors = new List<string>();
            var next = 0.0;
            var wrong = new List<double>();
            var count = path is null ? -1 : VideoFrames.Read(path, (seconds, bgra, w, h) =>
            {
                var offset = (h / 2 * w + w / 2) * 4;
                if (Math.Abs(bgra[offset + 2] - 60) > 4 || Math.Abs(bgra[offset + 1] - 130) > 4 || Math.Abs(bgra[offset] - 200) > 4)
                {
                    wrong.Add(seconds);
                }

                if (seconds >= next)
                {
                    next = seconds + 0.5;
                    colors.Add($"{bgra[offset + 2]},{bgra[offset + 1]},{bgra[offset]}");
                }
            });
            Log.Info($"capture-probe hdr-record-switch running={running} sourceClosed={closed} frames={count} white={string.Join(' ', whites)} " +
                     $"wrongFrames={wrong.Count}{(wrong.Count > 0 ? $" at={wrong[0]:F2}-{wrong[^1]:F2}s" : "")}");
            Log.Info($"capture-probe hdr-record-switch expected=60,130,200 got={string.Join(' ', colors)}");
        }
        finally
        {
            layer.Close();
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch
            {
                // 没建起来
            }
        }
    }

    /// <summary>录 1.5 秒、解出 0.75 秒附近那一帧，记六块色块中心和期望值；extra 是另外看一眼的一点（画面里的像素）。</summary>
    private static async Task RecordAsync(string label, float white, Func<IVideoRecorder?> start, (int X, int Y)? extra = null)
    {
        var recorder = start();
        if (recorder is null)
        {
            Log.Info($"capture-probe hdr-record {label} start-failed");
            return;
        }

        await Task.Delay(1500);
        var path = recorder.Stop();
        recorder.Dispose();
        byte[]? frame = null;
        int width = 0, height = 0, count = 0;
        if (path is not null && File.Exists(path))
        {
            count = VideoFrames.Read(path, (seconds, bgra, w, h) =>
            {
                if (frame is null && seconds >= 0.75)
                {
                    frame = bgra.ToArray();
                    (width, height) = (w, h);
                }
            });
        }

        if (frame is null)
        {
            Log.Info($"capture-probe hdr-record {label} no-frame decoded={count}");
            return;
        }

        var patches = new List<string>();
        var worst = 0;
        for (var index = 0; index < CaptureProbe.HdrPatches.Length; index++)
        {
            var x = (int)((index + 0.5) * width / CaptureProbe.HdrPatches.Length);
            var offset = (height / 2 * width + x) * 4;
            var expected = CaptureProbe.ExpectedPatch(index, white);
            for (var channel = 0; channel < 3; channel++)
            {
                worst = Math.Max(worst, Math.Abs(frame[offset + channel] - expected[channel]));
            }

            patches.Add($"{CaptureProbe.Rgb(expected, 0)}/{CaptureProbe.Rgb(frame, offset)}");
        }

        var spot = extra is { } point ? $" spot={CaptureProbe.Rgb(frame, (point.Y * width + point.X) * 4)}" : "";
        Log.Info($"capture-probe hdr-record {label} {width}x{height} frames={count} maxDelta={worst}{spot} expected/got={string.Join(" ", patches)}");
    }

    /// <summary>整块屏铺满色块、每帧挪一下，WGC 60 fps 录 3 秒：记这段的 CPU（单核百分比）和专用内存涨了多少。</summary>
    private static async Task FullScreenAsync(string folder, float white)
    {
        var bounds = ScreenCapture.Monitors().First(item => item.Bounds.Contains(50, 50)).Bounds;
        var (window, chain, _) = await CaptureProbe.PatchWindowAsync(bounds, white);
        using (chain)
        {
            await Task.Delay(500);
            SettingsService.Current.RecordSharpness = "standard"; // 只改内存里的（测试档），不存盘
            await RecordAsync("full-standard", white, () => WgcRecorder.StartRegion(bounds, 30, folder, false, false, out _, out _));
            SettingsService.Current.RecordSharpness = "original";
            var process = Process.GetCurrentProcess();
            process.Refresh();
            var memoryBefore = process.PrivateMemorySize64;
            var cpuBefore = process.TotalProcessorTime;
            var clock = Stopwatch.StartNew();
            var recorder = WgcRecorder.StartRegion(bounds, 60, folder, false, false, out var error, out _);
            if (recorder is null)
            {
                Log.Info($"capture-probe hdr-record full start-failed {error}");
            }
            else
            {
                var shift = 0f;
                var presents = 0;
                while (clock.ElapsedMilliseconds < 3000)
                {
                    shift += 7;
                    CaptureProbe.DrawPatches(chain, white, shift);
                    presents++;
                    await Task.Delay(15);
                }

                process.Refresh();
                var memoryDuring = process.PrivateMemorySize64;
                recorder.Stop();
                var cpu = (process.TotalProcessorTime - cpuBefore).TotalSeconds / clock.Elapsed.TotalSeconds * 100;
                Log.Info($"capture-probe hdr-record full {bounds.Width}x{bounds.Height} frames={recorder.Frames} presents={presents} " +
                         $"cpu={cpu:F1}%single privateDuring=+{(memoryDuring - memoryBefore) >> 20}MB");
                recorder.Dispose();
            }

            window.Close();
        }
    }

    /// <summary>合成的浮点纹理过着色器，和 HdrToneMap.ConvertRow 逐像素比。</summary>
    private static unsafe void ShaderCheck()
    {
        using var context = D3DContext.Create(out var error);
        if (context is null)
        {
            Log.Info($"capture-probe hdr-record shader no-device {error}");
            return;
        }

        const int width = 256;
        const int height = 64;
        var pixels = new Half[width * height * 4];
        var specials = new[]
        {
            float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, -0f, 0f, 6e-8f, 1e-4f,
            0.0031308f, 0.5f, 1f, 3.5f, 65504f,
        };
        var random = new Random(1208);
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            float r, g, b;
            var combos = specials.Length * specials.Length * specials.Length;
            if (pixel < combos)
            {
                // 特殊值三个通道两两组合
                r = specials[pixel % specials.Length];
                g = specials[pixel / specials.Length % specials.Length];
                b = specials[pixel / specials.Length / specials.Length];
            }
            else if (pixel < combos + 4096)
            {
                // 灰阶 0–20 扫一遍
                r = g = b = (pixel - combos) / 4096f * 20f;
            }
            else
            {
                // 随机色：亮度按指数分布（暗部多），偶尔一个通道是负的（色域外）
                float Next() => MathF.Exp(random.NextSingle() * 10f - 8f) * (random.Next(16) == 0 ? -1f : 1f);
                (r, g, b) = (Next(), Next(), Next());
            }

            pixels[pixel * 4] = (Half)r;
            pixels[pixel * 4 + 1] = (Half)g;
            pixels[pixel * 4 + 2] = (Half)b;
            pixels[pixel * 4 + 3] = (Half)1f;
        }

        ID3D11Texture2D* source = null;
        ID3D11Texture2D* target = null;
        ID3D11Texture2D* staging = null;
        var converter = HdrFrameConverter.TryCreate(context, 1f);
        try
        {
            if (converter is null)
            {
                Log.Info("capture-probe hdr-record shader no-converter");
                return;
            }

            fixed (Half* data = pixels)
            {
                var sourceDesc = new D3D11_TEXTURE2D_DESC
                {
                    Width = width,
                    Height = height,
                    MipLevels = 1,
                    ArraySize = 1,
                    Format = DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT,
                    SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
                    Usage = D3D11_USAGE.D3D11_USAGE_DEFAULT,
                    BindFlags = D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE,
                };
                var initial = new D3D11_SUBRESOURCE_DATA { pSysMem = data, SysMemPitch = width * 8 };
                context.Device->CreateTexture2D(&sourceDesc, &initial, &source);
            }

            target = context.CreateTexture(width, height, renderTarget: true);
            var stagingDesc = new D3D11_TEXTURE2D_DESC
            {
                Width = width,
                Height = height,
                MipLevels = 1,
                ArraySize = 1,
                Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
                Usage = D3D11_USAGE.D3D11_USAGE_STAGING,
                CPUAccessFlags = D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_READ,
            };
            context.Device->CreateTexture2D(&stagingDesc, null, &staging);

            foreach (var white in new[] { 1f, 2.37f, 3.5f, 6f })
            {
                converter.WhiteScale = white;
                var drawn = converter.Draw(source, 0, 0, width, height, target, 0, 0);
                // 再带偏移画一块：源 (10, 5) 起 100 × 20 → 目标 (3, 7)
                drawn &= converter.Draw(source, 10, 5, 100, 20, target, 3, 7);
                var got = ReadBack(context, target, staging, width, height);
                var expected = new byte[width * height * 4];
                for (var row = 0; row < height; row++)
                {
                    HdrToneMap.ConvertRow(
                        pixels.AsSpan(row * width * 4, width * 4), white, expected.AsSpan(row * width * 4, width * 4));
                }

                for (var row = 0; row < 20; row++)
                {
                    HdrToneMap.ConvertRow(
                        pixels.AsSpan(((5 + row) * width + 10) * 4, 100 * 4), white, expected.AsSpan(((7 + row) * width + 3) * 4, 100 * 4));
                }

                var mismatched = 0;
                var worst = 0;
                for (var offset = 0; offset < expected.Length; offset += 4)
                {
                    var delta = 0;
                    for (var channel = 0; channel < 4; channel++)
                    {
                        delta = Math.Max(delta, Math.Abs(expected[offset + channel] - got[offset + channel]));
                    }

                    mismatched += delta > 0 ? 1 : 0;
                    worst = Math.Max(worst, delta);
                }

                Log.Info($"capture-probe hdr-record shader white={white:F2} drawn={drawn} pixels={width * height} " +
                         $"mismatched={mismatched} maxDelta={worst}");
            }
        }
        catch (Exception ex)
        {
            Log.Info($"capture-probe hdr-record shader failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        }
        finally
        {
            converter?.Dispose();
            if (staging is not null)
            {
                staging->Release();
            }

            if (target is not null)
            {
                target->Release();
            }

            if (source is not null)
            {
                source->Release();
            }
        }
    }

    private static unsafe byte[] ReadBack(D3DContext context, ID3D11Texture2D* target, ID3D11Texture2D* staging, int width, int height)
    {
        context.Context->CopyResource((ID3D11Resource*)staging, (ID3D11Resource*)target);
        context.Context->Map((ID3D11Resource*)staging, 0, D3D11_MAP.D3D11_MAP_READ, 0, out var mapped);
        try
        {
            var bytes = new byte[width * height * 4];
            for (var row = 0; row < height; row++)
            {
                new ReadOnlySpan<byte>((byte*)mapped.pData + row * mapped.RowPitch, width * 4).CopyTo(bytes.AsSpan(row * width * 4));
            }

            return bytes;
        }
        finally
        {
            context.Context->Unmap((ID3D11Resource*)staging, 0);
        }
    }
}
