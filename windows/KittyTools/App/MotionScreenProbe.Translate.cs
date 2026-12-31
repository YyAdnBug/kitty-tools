// 屏上逐帧自检（MotionScreenProbe）的翻译浮窗那几段：出现 → 等第一个字（骨架、扫光）→ 流式出字（卡片长高、彗星边框）→ 出完 →
// 收起 / 展开一张卡 → 互换语言 → 开关翻译历史 → 收起。不联网：自己在 127.0.0.1 起一个假的 OpenAI 流式接口（两个服务一快一慢），
// 测试档里只开这两个服务（只改内存里的设置，跑完放回去）。
using System.Net;
using System.Net.Sockets;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private const string TranslateSource = "The quick brown fox jumps over the lazy dog. It was the best of times, it was the worst of times.";

    private static async Task TranslateAsync()
    {
        if (TranslateServiceStore.Instance is not { } store)
        {
            Report.Append("\ntranslate：没有翻译服务，跳过。\n");
            return;
        }

        using var server = new FakeStream();
        var enabled = store.Services.ToDictionary(service => service.Id, service => service.Enabled);
        foreach (var service in store.Services)
        {
            service.Enabled = false;
        }

        var preset = TranslatePresets.Ai.First(item => item.Name == "DeepSeek");
        var fast = store.AddAi(preset);
        (fast.Name, fast.BaseUrl, fast.Model, fast.Enabled) = ("DeepSeek", server.Url, "probe-fast", true);
        var slow = store.AddAi(preset);
        (slow.Name, slow.BaseUrl, slow.Model, slow.Enabled) = ("DeepSeek 2", server.Url, "probe-slow", true);
        SettingsService.Current.TranslateCollapsedServices = null;
        // 两边都是「自动」时互换钮按不动：选定译成简体中文，05 才换得成
        var languages = (SettingsService.Current.TranslateSource, SettingsService.Current.TranslateTarget);
        (SettingsService.Current.TranslateSource, SettingsService.Current.TranslateTarget) = (null, "zh-Hans");
        try
        {
            // 先开一次量出窗口在哪、多高（出完字的高），收起再录。原文换一句：同一句 5 分钟内走短时缓存，录的那次就不流式出字了
            TranslateHost.ShowText("Warm up. " + TranslateSource);
            await Task.Delay(4500);
            if (TranslateHost.WindowForProbe is not TranslateWindow window)
            {
                Report.Append("\ntranslate：浮窗没建出来，跳过。\n");
                return;
            }

            var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
            _subject = handle;
            var rect = WindowRect(handle);
            TranslateHost.Hide();
            await Task.Delay(600);
            var area = Inflate(rect, 24, 24, 24, 0) with { Height = Math.Min(Math.Max(rect.Height + 200, 640), _work.Bottom - Math.Max(_work.Top, rect.Y - 24)) };

            await SegmentAsync("translate-01-open", area, () => TranslateHost.ShowText(TranslateSource), 900);
            await SegmentAsync("translate-02-stream", area, () => { }, 3600);
            await SegmentAsync("translate-03-collapse", area, () => window.MotionStep("collapse"), 700);
            await SegmentAsync("translate-04-expand", area, () => window.MotionStep("expand"), 700);
            await SegmentAsync("translate-05-swap", area, () => window.MotionStep("swap"), 4200);
            await SegmentAsync("translate-06-history", area, () => window.MotionStep("history"), 700);
            await SegmentAsync("translate-07-history-off", area, () => window.MotionStep("history-off"), 700);
            await SegmentAsync("translate-08-close", area, () => TranslateHost.Hide(fades: true), 400);
        }
        finally
        {
            (SettingsService.Current.TranslateSource, SettingsService.Current.TranslateTarget) = languages;
            store.Services.Remove(fast);
            store.Services.Remove(slow);
            foreach (var service in store.Services)
            {
                service.Enabled = enabled.GetValueOrDefault(service.Id, service.Enabled);
            }

            _subject = IntPtr.Zero;
        }
    }

    /// <summary>
    /// 假的 OpenAI 流式接口：model 里带 slow 的晚 900 ms 出第一个字、110 ms 一段，别的晚 500 ms、70 ms 一段；每段三个字。
    /// </summary>
    private sealed class FakeStream : IDisposable
    {
        private const string Answer = "敏捷的棕色狐狸跳过了那只懒狗。那是最好的时代，也是最坏的时代；那是智慧的年头，也是愚昧的年头。";

        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();

        public FakeStream()
        {
            _listener.Start();
            _ = Task.Run(AcceptAsync);
        }

        public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/v1";

        private async Task AcceptAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                    _ = Task.Run(() => ServeAsync(client));
                }
                catch
                {
                    return;
                }
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    var stream = client.GetStream();
                    var request = await ReadRequestAsync(stream);
                    var slow = request.Contains("probe-slow", StringComparison.Ordinal);
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(
                        "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n"), _stop.Token);
                    await Task.Delay(slow ? 900 : 500, _stop.Token);
                    for (var start = 0; start < Answer.Length; start += 3)
                    {
                        var piece = Answer.Substring(start, Math.Min(3, Answer.Length - start));
                        var line = "data: {\"choices\":[{\"delta\":{\"content\":\"" + piece + "\"}}]}\n\n";
                        await stream.WriteAsync(Encoding.UTF8.GetBytes(line), _stop.Token);
                        await stream.FlushAsync(_stop.Token);
                        await Task.Delay(slow ? 110 : 70, _stop.Token);
                    }

                    await stream.WriteAsync(Encoding.ASCII.GetBytes("data: [DONE]\n\n"), _stop.Token);
                }
                catch (Exception ex)
                {
                    Log.Warn($"motion-screen.fake-stream {ex.GetType().Name}");
                }
            }
        }

        /// <summary>读到请求头结束、再按 Content-Length 读完正文。</summary>
        private async Task<string> ReadRequestAsync(NetworkStream stream)
        {
            var buffer = new byte[64 * 1024];
            var total = 0;
            while (total < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(total), _stop.Token);
                if (read == 0)
                {
                    break;
                }

                total += read;
                var text = Encoding.UTF8.GetString(buffer, 0, total);
                var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (end < 0)
                {
                    continue;
                }

                var length = 0;
                foreach (var header in text[..end].Split("\r\n"))
                {
                    if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(header["Content-Length:".Length..].Trim(), out length);
                    }
                }

                if (Encoding.UTF8.GetByteCount(text) - Encoding.UTF8.GetByteCount(text[..(end + 4)]) >= length)
                {
                    return text;
                }
            }

            return Encoding.UTF8.GetString(buffer, 0, total);
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
        }
    }
}
