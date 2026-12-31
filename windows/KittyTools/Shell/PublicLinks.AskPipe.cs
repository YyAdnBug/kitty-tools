// 带按钮问你一句的通道，App 这一头（PLAN-v67，mac Shell/AskSocket.swift）：一条命名管道，总开关开着时才听。连上来的先核对方是谁：
// 只收和本 exe 放在同一个文件夹里的 kitty-ask.exe，别的当场断开——同一个用户的程序谁都连得上，挡人靠核对 exe，不靠权限
// （权限照样收紧到只有本人：CurrentUserOnly）。一条连接一问一答：收一行 NotifyAsk，回一行，关掉。
// 小工具断开（它被结束了、那边不等了）就收掉那一问；App 退出时管道跟着断，小工具按「没有选择」算。小工具那头同样核对管道对面是不是本 exe：
// 别的程序先占住这个名字也冒充不了。
// 起小工具的是谁（来源）在这里认：小工具一直等着，沿它的父进程往上最近的那个有界面的程序就是（终端、编辑器）；控制台程序（cmd、node、python）接着往上；
// 找不到、是系统转手的（explorer）、Kitty 自己起的，算「命令行」。
// 收发、认来源都在线程池上（认一次签名要几十毫秒），问不问、上岛回界面线程（PublicLinks.Ask.cs）。
// ponytail: 核的是 exe 的位置，不是签名（Windows 版没有签名）；能改我们安装文件夹的程序冒充得了，它本来也能直接改 KittyTools.exe。
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class PublicLinks
{
    private static class AskPipe
    {
        /// <summary>同时最多连着几个（正显示的、排着的，加上刚连上还没说话的）。</summary>
        private const int PeerLimit = 8;

        /// <summary>连上以后多久不说话就断开。</summary>
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

        private static CancellationTokenSource? _stop;

        private static string ToolPath => Path.Combine(AppContext.BaseDirectory, NotifyAsk.ToolName);

        /// <summary>开关开着就听，关了就停、连着的都断开。只在 UI 线程调，可以多调。</summary>
        public static void Apply(bool on)
        {
            if (on == (_stop is not null))
            {
                return;
            }

            if (!on)
            {
                _stop!.Cancel();
                _stop = null;
                return;
            }

            var queue = DispatcherQueue.GetForCurrentThread();
            var stop = _stop = new CancellationTokenSource();
            var name = NotifyAsk.PipeName(Paths.DataFolderName, Session());
            _ = Task.Run(() => ListenAsync(name, queue, stop.Token));
        }

        private static int Session()
        {
            using var self = Process.GetCurrentProcess();
            return self.SessionId;
        }

        private static async Task ListenAsync(string name, DispatcherQueue queue, CancellationToken stop)
        {
            // 第一条带「必须是头一个」：名字已经被别的程序占着就不听，不和它混着用
            var first = PipeOptions.FirstPipeInstance;
            // 建不起来时隔多久再试：从半秒翻倍到 5 秒（开关关了马上又开，旧的还没放手）。只记第一次，建成了再从头来
            var wait = TimeSpan.Zero;
            while (!stop.IsCancellationRequested)
            {
                NamedPipeServerStream? pipe = null;
                try
                {
                    pipe = new NamedPipeServerStream(name, PipeDirection.InOut, PeerLimit + 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | first, inBufferSize: NotifyAsk.MaxMessage, outBufferSize: 256);
                    first = PipeOptions.None;
                    wait = TimeSpan.Zero;
                    await pipe.WaitForConnectionAsync(stop);
                    var peer = pipe;
                    pipe = null;
                    _ = Task.Run(() => ServeAsync(peer, queue, stop), CancellationToken.None);
                }
                catch (OperationCanceledException)
                {
                    pipe?.Dispose();
                    return;
                }
                catch (Exception ex)
                {
                    // 满了（PeerLimit 条都连着）、名字被占着：等一会儿再试
                    pipe?.Dispose();
                    if (wait == TimeSpan.Zero)
                    {
                        Log.Warn($"links.ask-pipe-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
                    }

                    wait = TimeSpan.FromSeconds(Math.Clamp(wait.TotalSeconds * 2, 0.5, 5));
                    try
                    {
                        await Task.Delay(wait, stop);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }
        }

        private static async Task ServeAsync(NamedPipeServerStream pipe, DispatcherQueue queue, CancellationToken stop)
        {
            using var peer = new AskPeer(pipe);
            try
            {
                if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var pid) ||
                    !string.Equals(ClipboardFormats.ProcessImage(pid), ToolPath, StringComparison.OrdinalIgnoreCase))
                {
                    Log.Warn("links.ask-stranger");
                    return;
                }

                using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
                patience.CancelAfter(Patience);
                if (await ReadLineAsync(pipe, patience.Token) is not { } message)
                {
                    return;
                }

                if (NotifyAsk.Decode(message) is not { } ask)
                {
                    Log.Warn("links.ask-unreadable");
                    peer.Reply(NotifyAsk.Line(NotifyAsk.Refusal.Unavailable));
                    await peer.DrainAsync();
                    return;
                }

                var sender = SenderAbove(pid);
                queue.TryEnqueue(() => Receive(ask, sender, peer));
                // 等那一头断开：答完了它自己走；没答就走了 = 不等了
                await ReadToEndAsync(pipe, stop);
                queue.TryEnqueue(() => Abandon(peer));
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
            {
                queue.TryEnqueue(() => Abandon(peer));
            }
            catch (Exception ex)
            {
                Log.Error("links.ask-failed", ex);
                queue.TryEnqueue(() => Abandon(peer));
            }
        }

        /// <summary>读一行（不带换行）；太长、没说完就断了是 null。</summary>
        private static async Task<byte[]?> ReadLineAsync(NamedPipeServerStream pipe, CancellationToken stop)
        {
            var buffer = new byte[NotifyAsk.MaxMessage];
            var length = 0;
            while (length < buffer.Length)
            {
                var count = await pipe.ReadAsync(buffer.AsMemory(length), stop);
                if (count == 0)
                {
                    return null;
                }

                length += count;
                var end = Array.IndexOf(buffer, (byte)'\n', 0, length);
                if (end >= 0)
                {
                    return buffer[..end];
                }
            }

            return null;
        }

        private static async Task ReadToEndAsync(NamedPipeServerStream pipe, CancellationToken stop)
        {
            var rest = new byte[64];
            while (await pipe.ReadAsync(rest, stop) > 0)
            {
                // 只有第一行，后面再来的丢掉
            }
        }

        /// <summary>沿父进程往上最近的那个有界面的程序；找不到算「命令行」。</summary>
        private static LinkSender SenderAbove(uint tool)
        {
            var cli = new LinkSender(PublicLinkRules.CliKey, null, null);
            try
            {
                var processes = ClipboardFormats.SnapshotProcesses();
                var child = tool;
                // 进程树没有环，封个顶防着读的时候进程号被重用
                for (var depth = 0; depth < 64; depth++)
                {
                    if (!processes.TryGetValue(child, out var info) || info.Parent == 0 || !processes.ContainsKey(info.Parent) || !StartedBefore(info.Parent, child) ||
                        ClipboardFormats.ProcessImage(info.Parent) is not { Length: > 0 } path || PublicLinkRules.IsBroker(path) ||
                        string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return cli;
                    }

                    if (Subsystem(path) != PublicLinkRules.ConsoleSubsystem)
                    {
                        return SenderOf(path, info.Parent);
                    }

                    child = info.Parent;
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"links.ask-sender-failed {ex.GetType().Name}");
            }

            return cli;
        }
    }

    /// <summary>连上来的一个小工具：回一行，等它走了再关。</summary>
    private sealed partial class AskPeer(NamedPipeServerStream pipe) : IDisposable
    {
        private int _replied;

        /// <summary>那一头这会儿还连着没有：断开的消息可能还在路上，点下去的那一刻当场再问一次。</summary>
        public bool IsAlive
        {
            get
            {
                try
                {
                    return _replied == 0 && PeekNamedPipe(pipe.SafePipeHandle.DangerousGetHandle(), IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }
        }

        /// <summary>回一行；整行都交出去了才是 true。只交一次，再调是 false。</summary>
        public bool Reply(string line)
        {
            if (Interlocked.Exchange(ref _replied, 1) != 0)
            {
                return false;
            }

            try
            {
                pipe.Write(Encoding.ASCII.GetBytes(line + "\n"));
                return true;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                return false;
            }
        }

        /// <summary>等那一头读完走人（最多 2 秒）：这边先关，还没读的那一行就没了。</summary>
        public async Task DrainAsync()
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try
            {
                _ = await pipe.ReadAsync(new byte[1], limit.Token);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
                // 走了，或者不等了
            }
        }

        public void Dispose() => pipe.Dispose();

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, uint size, IntPtr read, IntPtr available, IntPtr left);
    }
}
