// 单实例：命名互斥量 Local\KittyTools（Debug 版 .Dev）。
// 第二个实例把「打开设置」转给第一个，然后自己退出。
// 管道还认 explorer（PLAN-v33）：资源管理器右键起的 KittyTools.exe --explorer 动作 "路径" 把这一样转过来（第一行 explorer、第二行动作、
// 每行一个路径，Core ExplorerRequest），在 UI 线程上交给 ExplorerMenuHost.Receive；转之前先 AllowSetForegroundWindow，在跑的那个弹的选文件夹框才到得了最前。
// 管道还认 link（PLAN-v45）：公开网址起的 KittyTools.exe --link 网址 认好发送方后转过来（PublicLinks.Encode），只认管道那头是本 exe 的。
// 管道还认 quit：KittyTools.exe --quit 发来（Inno 安装 / 卸载时调，PLAN-setup-inno I8），走和托盘「退出」一样的 ShellRuntime.Exit（只是不装后台下好的更新：安装程序马上要覆盖或删掉这些文件）。
using System.IO.Pipes;
using System.Text;
using Microsoft.UI.Dispatching;

namespace KittyTools.Infrastructure;

internal static partial class SingleInstance
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);

    private const string ShowSettingsCommand = "show-settings";
    private const string QuitCommand = "quit";

    private static Mutex? _mutex;
    private static volatile bool _stopping;

    /// <summary>
    /// waitMs &gt; 0 时反复试：自动更新会先启动新版本、自己再退出，
    /// 新进程要等旧进程把互斥量放掉（第二版 §5）。
    /// </summary>
    public static bool TryStart(int waitMs = 0, string? message = null)
    {
        var deadline = Environment.TickCount64 + waitMs;
        while (true)
        {
            var mutex = new Mutex(initiallyOwned: true, Paths.MutexName, out var createdNew);
            if (createdNew)
            {
                _mutex = mutex;
                _stopping = false;
                return true;
            }

            mutex.Dispose();
            if (Environment.TickCount64 >= deadline)
            {
                NotifyFirstInstance(message ?? ShowSettingsCommand);
                return false;
            }

            Thread.Sleep(150);
        }
    }

    /// <summary>自动更新替换完文件、要启动新版本之前：把互斥量和转发服务都让出来。</summary>
    public static void Release()
    {
        _stopping = true;
        try
        {
            _mutex?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // 不是自己持有的（已经放过）就算了。
        }

        _mutex?.Dispose();
        _mutex = null;
    }

    /// <summary>在界面线程上调：quit 要回到这个线程的 DispatcherQueue 上退出。</summary>
    public static void StartServer(Action showSettings)
    {
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        Action quit = () => dispatcher?.TryEnqueue(() => ShellRuntime.Instance?.Exit());
        Action<KittyTools.Core.ExplorerRequest> explorer = request => dispatcher?.TryEnqueue(() => ExplorerMenuHost.Receive(request));
        Action<string, LinkSender> link = (url, sender) => dispatcher?.TryEnqueue(() => PublicLinks.Receive(url, sender));
        var thread = new Thread(() => ServerLoop(showSettings, quit, explorer, link))
        {
            IsBackground = true,
            Name = "KittyTools.InstanceServer",
        };
        thread.Start();
    }

    /// <summary>--quit：有一个在跑就叫它退出（不等它退完，安装程序自己看互斥量）；连不上管道 = 没有在跑的，什么都不做。</summary>
    public static void SendQuit()
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", Paths.InstancePipeName, PipeDirection.Out);
            pipe.Connect(1500);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            writer.WriteLine(QuitCommand);
        }
        catch (Exception)
        {
            // 没有在跑的：本来就不用退。
        }
    }

    private static void NotifyFirstInstance(string message)
    {
        // 这个进程是用户点了才起的（右键、开始菜单）：把「能到最前」让给在跑的那个（它要弹选文件夹框、主界面）。
        // 公开网址转来的不让（PLAN-v45，mac 收到网址时把前台还回去）：提示不激活，别的程序发一条不该换掉前台
        if (!message.StartsWith(PublicLinks.PipeCommand + "\n", StringComparison.Ordinal))
        {
            _ = AllowSetForegroundWindow(-1 /* ASFW_ANY */);
        }
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", Paths.InstancePipeName, PipeDirection.Out);
                pipe.Connect(800);
                using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                writer.WriteLine(message);
                return;
            }
            catch (Exception) when (attempt < 9)
            {
                Thread.Sleep(100);
            }
            catch (Exception ex)
            {
                Log.Error("instance.notify-failed", ex);
                return;
            }
        }
    }

    private static void ServerLoop(Action showSettings, Action quit, Action<KittyTools.Core.ExplorerRequest> explorer, Action<string, LinkSender> link)
    {
        while (!_stopping)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(
                    Paths.InstancePipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte);
                pipe.WaitForConnection();
                // 公开网址转来的（PLAN-v45）：管道那头得是本 exe（连着的时候就认，读完它就退了）
                var ours = PublicLinks.FromOurselves(pipe.SafePipeHandle);
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                var command = reader.ReadLine();
                if (command == ShowSettingsCommand)
                {
                    showSettings();
                }
                else if (command == QuitCommand)
                {
                    Log.Info("instance.quit");
                    quit();
                }
                else if (command == KittyTools.Core.ExplorerRequest.PipeCommand)
                {
                    // 余下几行：动作、路径（最多 MaxItems + 2 行，再多的不读）
                    var lines = new List<string>();
                    while (lines.Count < KittyTools.Core.ExplorerMenuRules.MaxItems + 1 && reader.ReadLine() is { } line)
                    {
                        lines.Add(line);
                    }

                    if (KittyTools.Core.ExplorerRequest.Decode(lines) is { } request)
                    {
                        explorer(request);
                    }
                }
                else if (command == PublicLinks.PipeCommand && ours)
                {
                    // 余下几行：网址、来源编号、名字、位置、是不是浏览器、进程号、什么时候打开的（PublicLinks.Encode）
                    var lines = new List<string>();
                    while (lines.Count < PublicLinks.PipeLines && reader.ReadLine() is { } line)
                    {
                        lines.Add(line);
                    }

                    if (PublicLinks.Decode(lines) is { } received)
                    {
                        link(received.Url, received.Sender);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("instance.server-failed", ex);
                Thread.Sleep(500);
            }
        }
    }
}
