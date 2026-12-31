// 命令行小工具 kitty-ask（PLAN-v67，mac KittyToolsAsk/main.swift），和 KittyTools.exe 放在一起：别的程序运行它、等着，刘海岛上出一张带按钮的卡片，
// 你点了哪个，它就把那个按钮的编号打出来、退出。
//
//   kitty-ask ask --title "Run this?" --body "git push" --button allow="Allow" --button deny="Deny" --timeout 60
//
// 输出（**发布后只加不改**，别人的脚本写死了它；和 mac 一样）：
//   点了第一个按钮  标准输出是它的编号，退出码 0
//   点了别的按钮    标准输出是它的编号，退出码 1
//   没有选择        标准输出是空的，退出码 3，标准错误是一个词（NotifyAsk.Refusal）
//   参数不对        标准输出是空的，退出码 64，标准错误说哪里不对
//
//   kitty-ask hook    Claude Code 的 PermissionRequest 钩子（设置里「更多例子」那段填的就是它）：从标准输入读它要跑哪条命令，岛上整条写出来问
//                     「允许 / 拒绝」，点了就按它的格式回一段 JSON；别的一律不出声、退出码 0 = 照旧在终端里问
// **退出码 0 只有「点了第一个按钮」这一种**（用法、出错都不是 0）：脚本常写 if errorlevel、if ($LASTEXITCODE -eq 0)，别的都不能走进去。
//
// 参数谁都能给，所以它不打开网址、不运行任何东西（文件只看 Claude Code 自己的会话记录和 Kitty 的界面语言，读到什么都不往外说）；只把字转给旁边那个 App，
// 两头核对 exe。App 没开着时不去打开它，当场算没有选择。报错是英文的：给写脚本的人看，不进界面。
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;

namespace KittyTools.Ask;

internal static partial class Program
{
    private const int NoChoice = 3;
    private const int Wrong = 64;

#if DEBUG
    private const string DataFolder = "KittyTools.Dev";
#else
    private const string DataFolder = "KittyTools";
#endif

    private static bool _isHook;

    private static int Main(string[] args)
    {
        _isHook = args is ["hook"];
        try
        {
            return Run(args);
        }
        catch (Exception ex)
        {
            // 出了什么错都是没有选择，不能让运行时自己挑一个退出码
            Console.Error.WriteLine(ex.GetType().Name);
            return None(NotifyAsk.Refusal.Unavailable);
        }
    }

    /// <summary>钩子没有决定时一律退 0、标准输出空着：别的退出码会在它的会话里记一条「钩子出错」。</summary>
    private static int Quit(int code, string message)
    {
        Console.Error.WriteLine(message);
        return _isHook ? 0 : code;
    }

    private static int None(NotifyAsk.Refusal refusal) => Quit(NoChoice, NotifyAsk.Line(refusal));

    private static int Run(string[] args)
    {
        NotifyAsk ask;
        IReadOnlyList<string> ids;
        Transcript? transcript = null;
        if (_isHook)
        {
            if (NotifyAskTool.Hook(ReadInput(1 << 20), IsEnglish()) is not { } hook)
            {
                return Quit(Wrong, "kitty-ask: not a command this can ask about");
            }

            (ask, ids) = (hook.Ask, NotifyAskTool.HookIds);
            transcript = Transcript.Open(hook);
        }
        else
        {
            var (request, problem) = NotifyAskTool.Parse(args, ReadInput);
            if (request is null)
            {
                return Quit(Wrong, $"kitty-ask: {problem}\n{NotifyAskTool.Usage}");
            }

            (ask, ids) = (request.Ask, request.Ids);
        }

        if (ask.Message is not { } message)
        {
            return Quit(Wrong, "kitty-ask: the text is too large\n" + NotifyAskTool.Usage);
        }

        // App 自己会按时回「timeout」；多等 1 秒兜着它卡住的时候，再晚来的回答一律不算
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(ask.Timeout + 1));
        var line = AskAsync(message, transcript, limit.Token).GetAwaiter().GetResult();
        for (var index = 0; index < ids.Count; index++)
        {
            if (line != NotifyAsk.Line(index) || limit.IsCancellationRequested)
            {
                continue;
            }

            Console.Out.WriteLine(_isHook ? NotifyAskTool.HookReply(index) : ids[index]);
            return _isHook || index == 0 ? 0 : 1;
        }

        return None(NotifyAsk.RefusalOf(line) ?? NotifyAsk.Refusal.Unavailable);
    }

    private static async Task<string> AskAsync(byte[] message, Transcript? transcript, CancellationToken limit)
    {
        int session;
        using (var self = Process.GetCurrentProcess())
        {
            session = self.SessionId;
        }

        var name = NotifyAsk.PipeName(DataFolder + Suffix(), session);
        if (!WaitNamedPipe(@"\\.\pipe\" + name, 1) && Marshal.GetLastPInvokeError() == 2 /* ERROR_FILE_NOT_FOUND */)
        {
            // Kitty Tools 没开着：不等，当场算没有选择
            return NotifyAsk.Line(NotifyAsk.Refusal.Unavailable);
        }

        await using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            // 几毫秒就连上（都连着时等一会儿）
            await pipe.ConnectAsync(1000, limit);
            // 对面真的是旁边那个 KittyTools.exe 才把问题交过去、才信它的回答
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var server) ||
                !string.Equals(ImageOf(server), Path.Combine(AppContext.BaseDirectory, NotifyAsk.AppName), StringComparison.OrdinalIgnoreCase))
            {
                return NotifyAsk.Line(NotifyAsk.Refusal.Unavailable);
            }

            await pipe.WriteAsync(message, limit);
            await pipe.FlushAsync(limit);
            var answer = new byte[64];
            var length = 0;
            while (length < answer.Length)
            {
                var reading = pipe.ReadAsync(answer.AsMemory(length), limit).AsTask();
                // 钩子每半秒看一眼终端里答了没有
                while (transcript is not null && await Task.WhenAny(reading, Task.Delay(500, limit)) != reading)
                {
                    limit.ThrowIfCancellationRequested();
                    if (transcript.IsAnswered())
                    {
                        return NotifyAsk.Line(NotifyAsk.Refusal.Closed);
                    }
                }

                var count = await reading;
                if (count == 0)
                {
                    // 没说完就断了：App 退出、关了总开关
                    return NotifyAsk.Line(NotifyAsk.Refusal.Unavailable);
                }

                length += count;
                var end = Array.IndexOf(answer, (byte)'\n', 0, length);
                if (end >= 0)
                {
                    return Encoding.ASCII.GetString(answer, 0, end);
                }
            }

            return NotifyAsk.Line(NotifyAsk.Refusal.Unavailable);
        }
        catch (OperationCanceledException)
        {
            return NotifyAsk.Line(NotifyAsk.Refusal.Timeout);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return NotifyAsk.Line(NotifyAsk.Refusal.Unavailable);
        }
    }

    /// <summary>自检那几套数据目录（App/Paths.cs 的同一个环境变量）。</summary>
    private static string Suffix()
    {
#if DEBUG
        return Environment.GetEnvironmentVariable("KITTY_DEV_SUFFIX") is { Length: > 0 } value ? "." + value : string.Empty;
#else
        return Environment.GetEnvironmentVariable("KITTY_PROBE_PROFILE") is { Length: > 0 and <= 32 } value && value.All(char.IsAsciiLetterOrDigit)
            ? ".Probe." + value
            : string.Empty;
#endif
    }

    /// <summary>从标准输入读，最多 limit 字节。</summary>
    private static byte[] ReadInput(int limit)
    {
        using var input = Console.OpenStandardInput();
        var data = new byte[limit];
        var length = 0;
        while (length < limit && input.Read(data, length, limit - length) is var count && count > 0)
        {
            length += count;
        }

        return data[..length];
    }

    /// <summary>岛上问的那一句跟 App 的界面语言（没单独选过就是系统的）。</summary>
    private static bool IsEnglish()
    {
        var system = !CultureInfo.InstalledUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) &&
                     !CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        try
        {
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataFolder + Suffix(), "settings.json");
            return NotifyAskTool.IsEnglish(File.ReadAllBytes(file), system);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return system;
        }
    }

    /// <summary>Claude Code 的会话记录，从问的那一刻起新添的整行里找（NotifyAskTool.IsAnswered）。</summary>
    private sealed class Transcript(string path, string command, long seen)
    {
        private long _seen = seen;

        public static Transcript? Open(NotifyAskTool.HookRequest hook)
        {
            try
            {
                return hook.TranscriptPath is { Length: > 0 } path && new FileInfo(path) is { Exists: true } file ? new Transcript(path, hook.Command, file.Length) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return null;
            }
        }

        public bool IsAnswered()
        {
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (file.Length <= _seen)
                {
                    return false;
                }

                file.Seek(_seen, SeekOrigin.Begin);
                var data = new byte[Math.Min(file.Length - _seen, 4 << 20)];
                var length = file.ReadAtLeast(data, data.Length, throwOnEndOfStream: false);
                var end = Array.LastIndexOf(data, (byte)'\n', Math.Max(length - 1, 0));
                if (end < 0 || length == 0)
                {
                    return false;
                }

                _seen += end + 1;
                return NotifyAskTool.IsAnswered(data.AsSpan(0, end), command);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    private static unsafe string? ImageOf(uint pid)
    {
        var process = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = stackalloc char[1024];
            var size = 1024u;
            return QueryFullProcessImageName(process, 0, buffer, ref size) ? new string(buffer, 0, (int)size) : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "WaitNamedPipeW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WaitNamedPipe(string name, uint timeout);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeServerProcessId(IntPtr pipe, out uint process);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint process);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(IntPtr process, uint flags, char* name, ref uint size);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);
}
