// 启动器 kill / port / quit / hide / forcequit 列的进程（PLAN-v9-launcher R11，照 mac Processes / SystemCommands.targets）：
// 在线程池里拍一次快照——Toolhelp 拿全部进程（PID、父进程、exe 名），只留这个会话里的；有没有看得见的窗口按 Alt+Tab 的规矩数
// （看得见、没有所有者、不是工具窗口、没被藏起来、有标题；任务栏、桌面那几扇不算）；在监听的 TCP 端口从 PortTable；内存是工作集。
// 不列本 App 和它起的子进程。kill 不列有窗口的程序（它们在 quit 里，同 mac 不列程序坞里的 App）；
// quit / forcequit 不列资源管理器（关掉它 = 任务栏、桌面一起没了，同 mac 的访达只能隐藏）。
// ponytail: 商店应用的窗口挂在 ApplicationFrameHost 名下，一个进程装着好几个应用，先不列；要列得按窗口拆行。
// 应用那一行的 Ctrl+K（退出 / 最小化 / 强制退出，PLAN-v29 L2）按 exe 路径找它在不在运行（RunningApp）。
// 主界面端口那一页、启动器 port 那几行的项目目录（PLAN-v45 复查 §8.3，mac lsof -d cwd）：没窗口、不是服务的在听端口的进程读它的工作目录（WorkingDirectory：
// PEB 里 ProcessParameters.CurrentDirectory，只读、同用户的进程打得开；读不了的不写）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed record ProcessSnapshot(List<LauncherProcess> Processes, Dictionary<int, int> Parents, int ForegroundPid);

internal static unsafe partial class RunningProcesses
{
    private const int WmClose = 0x0010;
    private const int SwMinimize = 6;
    private const int GwOwner = 4;
    private const int GwlExStyle = -20;
    private const long WsExTopmost = 0x00000008;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExAppWindow = 0x00040000;

    /// <summary>不算「应用窗口」的类名：任务栏、桌面、开始菜单那几扇。</summary>
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "Windows.UI.Core.CoreWindow",
        // 托盘的「^」溢出区（Windows 10 / 11 两种）。
        "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
    };

    private static Dictionary<int, List<IntPtr>>? _collecting;

    /// <summary>TopAppWindow 用：找到第一扇就停。</summary>
    private static bool _firstOnly;

    /// <summary>是不是任务栏、桌面、托盘溢出区这些「壳」的窗口（点托盘时前台是它们，不算用户在用的程序）。</summary>
    public static bool IsShellWindow(IntPtr hwnd)
    {
        char* buffer = stackalloc char[64];
        var length = hwnd == IntPtr.Zero ? 0 : GetClassNameW(hwnd, buffer, 64);
        return length > 0 && ShellClasses.Contains(new string(buffer, 0, length));
    }

    /// <summary>这扇窗口在屏上（看得见、没最小化、没被藏到别的虚拟桌面）：前台能还给它（还给别的桌面上的会把桌面切走）。</summary>
    public static bool IsOnScreen(IntPtr hwnd)
        => IsWindowVisible(hwnd) && !IsIconic(hwnd) &&
           (DwmGetWindowAttribute(hwnd, 14, out var cloaked, sizeof(int)) != 0 || cloaked == 0);

    /// <summary>
    /// 本 App 的一扇窗口是不是浮层：面板、提示、钉图、录制条（置顶、或者不上任务栏），还有菜单、下拉框弹出来的那扇——WinUI 把它们放在单独的
    /// 顶层窗口里，开着时它是前台，扩展样式却和普通窗口一样（--platform-probe-only=popups）。设置、全部便签、截图历史这些普通窗口不是。
    /// </summary>
    public static bool IsPanel(IntPtr hwnd)
        => ((long)GetWindowLongPtrW(hwnd, GwlExStyle) & (WsExToolWindow | WsExTopmost)) != 0 || IsClass(hwnd, "Microsoft.UI.Content.PopupWindowSiteBridge");

    /// <summary>系统的对话框（选文件、存储这类，在本进程里开的）。</summary>
    public static bool IsDialog(IntPtr hwnd) => IsClass(hwnd, "#32770");

    private static bool IsClass(IntPtr hwnd, string name)
    {
        char* buffer = stackalloc char[64];
        return new ReadOnlySpan<char>(buffer, GetClassNameW(hwnd, buffer, 64)).SequenceEqual(name);
    }

    /// <summary>
    /// z 序里最上面那扇应用窗口（同 Collect 的筛法：看得见、不是本 App、不是工具窗、没被藏、有标题、不是壳），没有返回 0。
    /// 主界面从托盘打开时前台是任务栏，拿它当「原来的那个程序」（划词翻译要从它取选中的字，PLAN-v10 §5）。UI 线程上调。
    /// </summary>
    public static IntPtr TopAppWindow()
    {
        var result = new Dictionary<int, List<IntPtr>>();
        lock (ShellClasses)
        {
            _collecting = result;
            _firstOnly = true;
            var callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Collect;
            EnumWindows(callback, IntPtr.Zero);
            _firstOnly = false;
            _collecting = null;
        }

        return result.Values.FirstOrDefault()?.FirstOrDefault() ?? IntPtr.Zero;
    }

    /// <summary>拍一次快照（线程池里调；几十毫秒）。foregroundPid：呼出启动器之前在前台的那个程序（UI 线程上取好传进来）。</summary>
    public static ProcessSnapshot Take(int foregroundPid)
    {
        var own = Environment.ProcessId;
        var session = Process.GetCurrentProcess().SessionId;
        var parents = new Dictionary<int, int>();
        foreach (var (pid, entry) in ClipboardFormats.SnapshotProcesses())
        {
            parents[(int)pid] = (int)entry.Parent;
        }

        var windows = AppWindows();
        var ports = new Dictionary<int, List<int>>();
        try
        {
            foreach (var row in PortTable.Read().Where(row => row.Protocol == "TCP"))
            {
                if (!ports.TryGetValue(row.Pid, out var list))
                {
                    ports[row.Pid] = list = new List<int>();
                }

                if (!list.Contains(row.Port))
                {
                    list.Add(row.Port);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.ports-failed {ex.GetType().Name}");
        }

        var processes = new List<LauncherProcess>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                var pid = process.Id;
                if (pid == own || pid <= 4 || process.SessionId != session ||
                    (parents.TryGetValue(pid, out var parent) && parent == own))
                {
                    continue;
                }

                var path = ClipboardFormats.ProcessImage((uint)pid);
                var name = process.ProcessName;
                var hasWindow = windows.ContainsKey(pid) &&
                                !name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase);
                var label = hasWindow && path is not null ? ClipboardFormats.DisplayName(path) : name;
                long memory = 0;
                try
                {
                    memory = process.WorkingSet64;
                }
                catch
                {
                    // 别的用户的进程读不到，记 0。
                }

                processes.Add(new LauncherProcess(
                    pid,
                    name,
                    string.IsNullOrWhiteSpace(label) ? name : label,
                    memory,
                    ports.TryGetValue(pid, out var listening)
                        ? listening.OrderBy(port => port).ToList()
                        : (IReadOnlyList<int>)Array.Empty<int>(),
                    hasWindow,
                    path));
            }
            catch
            {
                // 进程刚好退出。
            }
            finally
            {
                process.Dispose();
            }
        }

        return new ProcessSnapshot(processes, parents, foregroundPid);
    }

    /// <summary>kill 的行：没有窗口的进程，监听端口的在前、再是不在系统目录里的、再按内存（mac Processes.targets）。</summary>
    public static List<LauncherItem> KillTargets(ProcessSnapshot snapshot)
        => LauncherCommands.SortProcesses(
                snapshot.Processes.Where(process => !process.HasWindow), WindowsDirectory)
            .Select(LauncherCommands.ProcessItem)
            .ToList();

    /// <summary>
    /// port 的行：一个在监听的 TCP 端口一行（有窗口的程序也列，同 mac 程序坞里的 App）；没有窗口的写上项目目录，分清几个 node（同主界面端口那一页）。
    /// </summary>
    public static List<LauncherItem> PortTargets(ProcessSnapshot snapshot)
    {
        var listening = snapshot.Processes.Where(process => process.Ports.Count > 0).ToList();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var directories = new Dictionary<int, string>();
        foreach (var process in listening.Where(process => !process.HasWindow))
        {
            if (HomeDetail.ProjectDirectory(WorkingDirectory(process.Pid), home, WindowsDirectory) is { } directory)
            {
                directories[process.Pid] = directory;
            }
        }

        return LauncherCommands.PortItems(listening, snapshot.Parents, directories);
    }

    /// <summary>
    /// 主界面端口那一页（PLAN-v29 M3，mac Processes.portSnapshot + listeners）：在监听的 TCP 端口按进程分好（Core HomeDetail.Listeners：
    /// 父进程也在听的不算、本 App 和它的子进程不列）。和启动器 port 的行不同，别的会话、服务、PID 4 的 System 也列（「谁占了 445」常常就是它们），
    /// 标成系统服务、只列不结束（HomeDetail.IsService）。线程池里调（端口表 + 一次进程快照，几十毫秒）。
    /// </summary>
    public static List<PortListener> PortListeners()
    {
        var ports = new Dictionary<int, List<int>>();
        foreach (var row in PortTable.Read().Where(row => row.Protocol == "TCP"))
        {
            if (!ports.TryGetValue(row.Pid, out var list))
            {
                ports[row.Pid] = list = new List<int>();
            }

            if (!list.Contains(row.Port))
            {
                list.Add(row.Port);
            }
        }

        if (ports.Count == 0)
        {
            return new List<PortListener>();
        }

        var snapshot = ClipboardFormats.SnapshotProcesses();
        var windows = AppWindows();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var owners = new List<PortOwner>();
        foreach (var (pid, list) in ports)
        {
            snapshot.TryGetValue((uint)pid, out var entry);
            var exe = entry.Name ?? string.Empty;
            var label = Path.GetFileNameWithoutExtension(exe);
            var session = -1;
            long memory = 0;
            try
            {
                using var process = Process.GetProcessById(pid);
                session = process.SessionId;
                if (label.Length == 0)
                {
                    label = process.ProcessName;
                }

                try
                {
                    memory = process.WorkingSet64;
                }
                catch
                {
                    // 别的用户、受保护的进程读不到内存，记 0（行上不写）。
                }
            }
            catch
            {
                // 进程刚好退出，或者连会话都读不到：当系统服务（不给结束）。
            }

            var hasWindow = windows.ContainsKey(pid) && !exe.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
            if (hasWindow && ClipboardFormats.ProcessImage((uint)pid) is { } path)
            {
                label = ClipboardFormats.DisplayName(path);
            }

            var service = HomeDetail.IsService(pid, session, exe);
            // 项目目录只给命令行起的那种（开发服务器之类）：有窗口的应用不写（mac 程序坞里的 App 不写），服务读不了也没意思
            var directory = hasWindow || service ? null : HomeDetail.ProjectDirectory(WorkingDirectory(pid), home, WindowsDirectory);
            owners.Add(new PortOwner(pid, (int)entry.Parent, string.IsNullOrWhiteSpace(label) ? $"PID {pid}" : label, memory, list,
                hasWindow, service, directory));
        }

        return HomeDetail.Listeners(owners, Environment.ProcessId);
    }

    /// <summary>quit / hide / forcequit 的行：有窗口的程序，前台那个排第一；quit / forcequit 不列资源管理器。</summary>
    public static List<LauncherItem> AppTargets(ProcessSnapshot snapshot, LauncherMode mode, string keyword)
        => LauncherCommands.AppTargets(
            snapshot.Processes
                .Where(process => process.HasWindow)
                .Where(process => mode == LauncherMode.Hide || !process.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase)),
            snapshot.ForegroundPid,
            keyword);

    private static string WindowsDirectory => Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    /// <summary>
    /// 别的进程的工作目录（mac lsof -d cwd）：NtQueryInformationProcess 拿 PEB 的地址，ReadProcessMemory 一路读到
    /// ProcessParameters.CurrentDirectory.DosPath（只读进程内存，不要别的权限；同用户、没提权的进程打得开）。偏移是 64 位的 PEB
    /// （x64、ARM64、ARM64 上模拟的 x64 一样）；32 位程序（WOW64）的那份 64 位 PEB 不是它真在用的，不读。打不开、读不出来给 null。
    /// 读的时候它可能正好在换目录：最坏读到半截的字，只是显示，不拿它做事。线程池里调。
    /// </summary>
    private static string? WorkingDirectory(int pid)
    {
        if (!Environment.Is64BitProcess)
        {
            return null;
        }

        var process = OpenProcess(ProcessQueryLimitedInformation | ProcessVmRead, false, (uint)pid);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            if (!IsWow64Process(process, out var wow64) || wow64)
            {
                return null;
            }

            ProcessBasicInformation basic;
            if (NtQueryInformationProcess(process, 0, &basic, (uint)sizeof(ProcessBasicInformation), out _) != 0 ||
                basic.PebBaseAddress == IntPtr.Zero)
            {
                return null;
            }

            IntPtr parameters;
            if (!ReadProcessMemory(process, basic.PebBaseAddress + PebProcessParameters, &parameters, (nuint)IntPtr.Size, out _) ||
                parameters == IntPtr.Zero)
            {
                return null;
            }

            UnicodeString path;
            if (!ReadProcessMemory(process, parameters + ParametersCurrentDirectory, &path, (nuint)sizeof(UnicodeString), out _) ||
                path.Length == 0 || path.Length % 2 != 0 || path.Buffer == IntPtr.Zero)
            {
                return null;
            }

            var text = new char[path.Length / 2];
            fixed (char* buffer = text)
            {
                return ReadProcessMemory(process, path.Buffer, buffer, path.Length, out var read) && read == path.Length
                    ? new string(text)
                    : null;
            }
        }
        catch (Exception ex)
        {
            Log.Info($"launcher.cwd-unreadable {ex.GetType().Name}");
            return null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint ProcessVmRead = 0x0010;

    /// <summary>64 位 PEB 里 ProcessParameters 的偏移；RTL_USER_PROCESS_PARAMETERS 里 CurrentDirectory（CURDIR 的 DosPath）的偏移。</summary>
    private const int PebProcessParameters = 0x20;
    private const int ParametersCurrentDirectory = 0x38;

    /// <summary>PROCESS_BASIC_INFORMATION（64 位：ExitStatus 补齐到 8 字节）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr ExitStatus;
        public IntPtr PebBaseAddress;
        public IntPtr AffinityMask;
        public IntPtr BasePriority;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    /// <summary>UNICODE_STRING：Length / MaximumLength 是字节数，Buffer 是对方进程里的地址。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }

    /// <summary>
    /// 启动器应用那一行的 Ctrl+K（PLAN-v29 L2，mac SystemCommands.running(at:)）：这个 exe 正在运行、有应用窗口时是那个进程，没有给 null。
    /// 本 App 自己、商店应用（不是 .exe 的目标；窗口挂在 ApplicationFrameHost 名下）不算。开着几份（几个进程各有窗口）也给 null：分不清说的是哪一份，
    /// 去 quit / forcequit 里挑，那里一份一行（mac running(at:)，PLAN-v69）。UI 线程上调：只枚举窗口、查有窗口的那几个进程的路径。
    /// </summary>
    public static LauncherProcess? RunningApp(string? exe)
    {
        if (string.IsNullOrEmpty(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        LauncherProcess? running = null;
        foreach (var (pid, _) in AppWindows())
        {
            if (ClipboardFormats.ProcessImage((uint)pid) is { } path && string.Equals(path, exe, StringComparison.OrdinalIgnoreCase))
            {
                if (running is not null)
                {
                    return null;
                }

                var name = Path.GetFileNameWithoutExtension(path);
                var label = ClipboardFormats.DisplayName(path);
                running = new LauncherProcess(pid, name, string.IsNullOrWhiteSpace(label) ? name : label, 0, Array.Empty<int>(), true, path);
            }
        }

        return running;
    }

    /// <summary>退出：给它每一扇应用窗口发 WM_CLOSE（有没存的内容它自己会问）。成功返回 null，否则给用户看的原因。</summary>
    public static string? Quit(int pid)
    {
        var windows = AppWindows();
        if (!windows.TryGetValue(pid, out var list) || list.Count == 0)
        {
            return T("它已经没有打开的窗口了");
        }

        foreach (var hwnd in list)
        {
            PostMessageW(hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
        }

        return null;
    }

    /// <summary>最小化它的每一扇应用窗口（mac 的「隐藏」）。用 ShowWindowAsync：别的进程的窗口用 ShowWindow 要等对方处理完，对方没响应时 UI 线程跟着卡住。</summary>
    public static string? Minimize(int pid)
    {
        var windows = AppWindows();
        if (!windows.TryGetValue(pid, out var list) || list.Count == 0)
        {
            return T("它已经没有打开的窗口了");
        }

        foreach (var hwnd in list)
        {
            ShowWindowAsync(hwnd, SwMinimize);
        }

        return null;
    }

    /// <summary>结束进程（TerminateProcess，硬结束）；成功返回 null，失败返回原因。</summary>
    public static string? Kill(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            process.Kill(entireProcessTree: false);
            return null;
        }
        catch (Exception ex)
        {
            return ex switch
            {
                System.ComponentModel.Win32Exception => T("没有权限（它属于别的用户，或是用管理员身份运行的）"),
                UnauthorizedAccessException => T("没有权限（它属于别的用户，或是用管理员身份运行的）"),
                InvalidOperationException => T("它已经不在运行了"),
                ArgumentException => T("它已经不在运行了"),
                _ => ErrorText.For(ex),
            };
        }
    }

    /// <summary>PID → 它的应用窗口（Alt+Tab 能切到的那种）。</summary>
    private static Dictionary<int, List<IntPtr>> AppWindows()
    {
        var result = new Dictionary<int, List<IntPtr>>();
        lock (ShellClasses)
        {
            _collecting = result;
            var callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Collect;
            EnumWindows(callback, IntPtr.Zero);
            _collecting = null;
        }

        return result;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static int Collect(IntPtr hwnd, IntPtr data)
    {
        try
        {
            if (_collecting is null || !IsWindowVisible(hwnd) || GetWindow(hwnd, GwOwner) != IntPtr.Zero)
            {
                return 1;
            }

            // 先认进程、跳过本 App 自己的窗口（本来也不列自己）：对自己进程的窗口 GetWindowTextLength 会同步发
            // WM_GETTEXTLENGTH 给 UI 线程，快照在线程池里拍时 UI 线程要是正等着这把锁（Quit / Minimize），两边就互相等死。
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == (uint)Environment.ProcessId)
            {
                return 1;
            }

            var style = (long)GetWindowLongPtrW(hwnd, GwlExStyle);
            if ((style & WsExToolWindow) != 0 && (style & WsExAppWindow) == 0)
            {
                return 1;
            }

            if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            {
                return 1;
            }

            if (GetWindowTextLengthW(hwnd) == 0)
            {
                return 1;
            }

            char* buffer = stackalloc char[64];
            var length = GetClassNameW(hwnd, buffer, 64);
            if (length > 0 && ShellClasses.Contains(new string(buffer, 0, length)))
            {
                return 1;
            }

            if (!_collecting.TryGetValue((int)pid, out var list))
            {
                _collecting[(int)pid] = list = new List<IntPtr>();
            }

            list.Add(hwnd);
            if (_firstOnly)
            {
                return 0;
            }
        }
        catch
        {
            // 枚举回调里不能抛。
        }

        return 1;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int EnumWindows(IntPtr callback, IntPtr data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindowLongPtrW(IntPtr hwnd, int index);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextLengthW(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial int GetClassNameW(IntPtr hwnd, char* name, int capacity);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(IntPtr hwnd, int command);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWow64Process(IntPtr process, [MarshalAs(UnmanagedType.Bool)] out bool wow64);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(IntPtr process, IntPtr address, void* buffer, nuint size, out nuint read);

    [LibraryImport("ntdll.dll")]
    private static partial int NtQueryInformationProcess(IntPtr process, int infoClass, void* info, uint length, out uint returned);
}
