// 屏幕边上拨滚轮调亮度（平滑滚动插件，PLAN-v31 S6，mac 28ba3264 issue #71 发的是系统的亮度键；Windows 没有亮度的虚拟键，自己调）：
// - 指针在哪块屏上就调哪块：先问显示器自己（DDC/CI：dxva2 的 GetMonitorBrightness / SetMonitorBrightness，外接显示器要在它自己的
//   菜单里开着 DDC/CI）；它不答（笔记本自己的屏、没开 DDC/CI 的外接屏）再走 WMI 的 WmiMonitorBrightnessMethods（笔记本自己的屏，
//   台式机上没有这个类）。两样都不行 = 这块屏调不了。
// - 都在一条自己的后台线程（MTA）上：DDC/CI 一次几十毫秒、WMI 第一次连上一两百毫秒，不能卡 UI 线程。连拨几格合成一次；
//   WMI 的连接留着复用。COM 照 OleDbFileSearch 的写法按 vtable 用函数指针调（AOT 不能用运行期 COM 互操作）。
// - Probe：插件添加、设置页打开时查一次这台电脑有没有能调亮度的屏（Supported）；查出来一块都没有时设置里「亮度」那一档不出、
//   已经选了的当关（SmoothScrollHost.Push）。换屏（WM_DISPLAYCHANGE）后重查。
// ponytail: 指针在笔记本自己的屏上、同时接着支持 DDC/CI 的外接屏时，只调指针下的那块（WMI 不分是哪块屏：有几块内屏的少见机器
// 调的是第一块）。没有系统的亮度浮窗，调完在底部轻提示上写百分比。
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.System.Com;

namespace KittyTools;

internal static unsafe partial class Brightness
{
    private static readonly Guid ClsidWbemLocator = new("4590F811-1D3A-11D0-891F-00AA004B2E24");
    private static readonly Guid IidWbemLocator = new("DC12A687-737F-11CF-884D-00AA004B2E24");

    private static readonly object Gate = new();
    private static readonly AutoResetEvent Wake = new(false);
    private static Thread? _thread;
    private static IntPtr _pendingMonitor;
    private static int _pendingSteps;
    private static IReadOnlyList<IntPtr>? _pendingProbe;
    private static TaskCompletionSource<int?>? _pendingWmiProbe;
    private static Action<int?>? _pendingDone;
    private static Microsoft.UI.Dispatching.DispatcherQueue? _queue;

    // 后台线程自己的
    private static void* _services;
    private static readonly HashSet<IntPtr> NoDdc = new();

    /// <summary>这台电脑有没有能调亮度的屏；null = 还没查完。</summary>
    public static bool? Supported { get; private set; }

    /// <summary>查完了（UI 线程上调；设置页跟着把「亮度」那一档加上或拿掉）。</summary>
    public static event Action? Probed;

    /// <summary>UI 线程上调：查一遍这几块屏（MonitorFromPoint 拿到的 HMONITOR）能不能调亮度。</summary>
    public static void Probe(IReadOnlyList<IntPtr> monitors)
    {
        lock (Gate)
        {
            _pendingProbe = monitors;
        }

        Run();
    }

    /// <summary>自检（PlatformProbe）：在后台线程上单独走一次 WMI 读亮度（DDC/CI 答了时 Probe 不会走到它），只读、不调。</summary>
    public static Task<int?> ReadWmiForProbe()
    {
        var done = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (Gate)
        {
            _pendingWmiProbe = done;
        }

        Run();
        return done.Task;
    }

    /// <summary>UI 线程上调：指针下那块屏调高（+）/ 调低（-）几档；done 在 UI 线程上调，给调完的百分比，调不了是 null。</summary>
    public static void Step(IntPtr monitor, int steps, Action<int?> done)
    {
        lock (Gate)
        {
            if (_pendingMonitor != monitor)
            {
                _pendingSteps = 0;
            }

            _pendingMonitor = monitor;
            _pendingSteps += steps;
            _pendingDone = done;
        }

        Run();
    }

    private static void Run()
    {
        _queue ??= Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (_thread is null)
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "kitty-brightness" };
            _thread.Start();
        }

        Wake.Set();
    }

    private static void Loop()
    {
        PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED);
        while (true)
        {
            Wake.WaitOne();
            IReadOnlyList<IntPtr>? probe;
            IntPtr monitor;
            int steps;
            Action<int?>? done;
            lock (Gate)
            {
                (probe, monitor, steps, done) = (_pendingProbe, _pendingMonitor, _pendingSteps, _pendingDone);
                (_pendingProbe, _pendingSteps, _pendingDone) = (null, 0, null);
            }

            TaskCompletionSource<int?>? wmiProbe;
            lock (Gate)
            {
                (wmiProbe, _pendingWmiProbe) = (_pendingWmiProbe, null);
            }

            if (wmiProbe is not null)
            {
                try
                {
                    wmiProbe.TrySetResult(ReadWmi());
                }
                catch (Exception ex)
                {
                    wmiProbe.TrySetException(ex);
                }
            }

            try
            {
                if (probe is not null)
                {
                    NoDdc.Clear();
                    var found = probe.Any(screen => ReadDdc(screen) is not null) || ReadWmi() is not null;
                    _queue?.TryEnqueue(() =>
                    {
                        Supported = found;
                        Probed?.Invoke();
                    });
                    Log.Info($"brightness.probe found={found}");
                }

                if (steps != 0 && done is not null)
                {
                    var percent = Apply(monitor, steps);
                    _queue?.TryEnqueue(() => done(percent));
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"brightness.failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            }
        }
    }

    /// <summary>调几档：先显示器自己（DDC/CI），不答再 WMI；返回调完的百分比。</summary>
    private static int? Apply(IntPtr monitor, int steps)
    {
        if (!NoDdc.Contains(monitor) && WithPhysical(monitor, handle =>
            {
                uint min, current, max;
                if (GetMonitorBrightness(handle, &min, &current, &max) == 0 || max <= min)
                {
                    return null;
                }

                var next = Core.ScrollSmoothing.NextBrightness((int)current, steps, (int)min, (int)max);
                return SetMonitorBrightness(handle, (uint)next) != 0 ? (next - (int)min) * 100 / (int)(max - min) : null;
            }) is { } ddc)
        {
            return ddc;
        }

        NoDdc.Add(monitor);
        if (ReadWmi() is not { } current)
        {
            return null;
        }

        var target = Core.ScrollSmoothing.NextBrightness(current, steps);
        return WriteWmi((byte)target) ? target : null;
    }

    private static int? ReadDdc(IntPtr monitor)
        => WithPhysical(monitor, handle =>
        {
            uint min, current, max;
            return GetMonitorBrightness(handle, &min, &current, &max) != 0 && max > min ? (int)current : null;
        });

    /// <summary>拿这块屏的第一个物理显示器的句柄做事，做完放掉。</summary>
    private static int? WithPhysical(IntPtr monitor, Func<IntPtr, int?> use)
    {
        uint count;
        if (monitor == IntPtr.Zero || GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, &count) == 0 || count == 0 || count > 8)
        {
            return null;
        }

        var physical = stackalloc PhysicalMonitor[(int)count];
        if (GetPhysicalMonitorsFromHMONITOR(monitor, count, physical) == 0)
        {
            return null;
        }

        try
        {
            return use(physical[0].Handle);
        }
        finally
        {
            DestroyPhysicalMonitors(count, physical);
        }
    }

    // ---- WMI（root\wmi：WmiMonitorBrightness 读、WmiMonitorBrightnessMethods.WmiSetBrightness 写）

    private static int? ReadWmi()
    {
        var services = Services();
        if (services == null)
        {
            return null;
        }

        var instance = First(services, "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE");
        if (instance is null)
        {
            return null;
        }

        try
        {
            var variant = stackalloc byte[24];
            if (GetProperty(instance, "CurrentBrightness", variant) < 0)
            {
                return null;
            }

            var type = *(ushort*)variant;
            return type is 17 /* VT_UI1 */ ? variant[8] : type is 3 /* VT_I4 */ ? *(int*)(variant + 8) : null;
        }
        finally
        {
            Release(instance);
        }
    }

    private static bool WriteWmi(byte level)
    {
        var services = Services();
        if (services == null)
        {
            return false;
        }

        void* methods = null, signature = null, input = null;
        var path = IntPtr.Zero;
        try
        {
            methods = First(services, "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE");
            if (methods is null)
            {
                return false;
            }

            // 实例的路径（__PATH，VT_BSTR）
            var variant = stackalloc byte[24];
            if (GetProperty(methods, "__PATH", variant) < 0 || *(ushort*)variant != 8 /* VT_BSTR */)
            {
                return false;
            }

            path = *(IntPtr*)(variant + 8);
            // 参数：类的 WmiSetBrightness 方法签名 → 一份实例，填 Timeout（uint32，VT_I4）、Brightness（uint8，VT_UI1）
            void* type = null;
            using (var className = new Bstr("WmiMonitorBrightnessMethods"))
            {
                if (VtGetObject(services, className.Value, &type) < 0 || type is null)
                {
                    return false;
                }
            }

            try
            {
                fixed (char* name = "WmiSetBrightness")
                {
                    if (((delegate* unmanaged[Stdcall]<void*, char*, int, void**, void**, int>)(*(void***)type)[19])(type, name, 0, &signature, null) < 0 ||
                        signature is null)
                    {
                        return false;
                    }
                }
            }
            finally
            {
                Release(type);
            }

            if (((delegate* unmanaged[Stdcall]<void*, int, void**, int>)(*(void***)signature)[15])(signature, 0, &input) < 0 || input is null)
            {
                return false;
            }

            var argument = stackalloc byte[24];
            *(ushort*)argument = 3; // VT_I4
            *(int*)(argument + 8) = 0;
            if (PutProperty(input, "Timeout", argument) < 0)
            {
                return false;
            }

            new Span<byte>(argument, 24).Clear();
            *(ushort*)argument = 17; // VT_UI1
            argument[8] = level;
            if (PutProperty(input, "Brightness", argument) < 0)
            {
                return false;
            }

            using var method = new Bstr("WmiSetBrightness");
            var hr = ((delegate* unmanaged[Stdcall]<void*, IntPtr, IntPtr, int, void*, void*, void**, void**, int>)(*(void***)services)[24])(
                services, path, method.Value, 0, null, input, null, null);
            if (hr < 0)
            {
                Log.Warn($"brightness.wmi-set 0x{hr:X8}");
            }

            return hr >= 0;
        }
        finally
        {
            if (path != IntPtr.Zero)
            {
                SysFreeString(path);
            }

            Release(input);
            Release(signature);
            Release(methods);
        }
    }

    /// <summary>root\wmi 的连接（第一次连上后留着；连不上是 null，下次再试）。</summary>
    private static void* Services()
    {
        if (_services is not null)
        {
            return _services;
        }

        void* locator = null;
        var clsid = ClsidWbemLocator;
        var iid = IidWbemLocator;
        if (PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &locator).Failed || locator is null)
        {
            return null;
        }

        try
        {
            void* services = null;
            using var space = new Bstr("ROOT\\WMI");
            var hr = ((delegate* unmanaged[Stdcall]<void*, IntPtr, IntPtr, IntPtr, IntPtr, int, IntPtr, void*, void**, int>)(*(void***)locator)[3])(
                locator, space.Value, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero, null, &services);
            if (hr < 0 || services is null)
            {
                Log.Warn($"brightness.wmi-connect 0x{hr:X8}");
                return null;
            }

            // 本机 WMI 要「模拟」级别才能调方法（RPC_C_AUTHN_WINNT、RPC_C_AUTHN_LEVEL_CALL、RPC_C_IMP_LEVEL_IMPERSONATE）
            CoSetProxyBlanket(services, 10, 0, IntPtr.Zero, 3, 3, IntPtr.Zero, 0);
            _services = services;
            return services;
        }
        finally
        {
            Release(locator);
        }
    }

    /// <summary>查询的第一条结果（没有是 null）。</summary>
    private static void* First(void* services, string query)
    {
        void* enumerator = null;
        using (var language = new Bstr("WQL"))
        using (var text = new Bstr(query))
        {
            // WBEM_FLAG_FORWARD_ONLY | WBEM_FLAG_RETURN_IMMEDIATELY
            var hr = ((delegate* unmanaged[Stdcall]<void*, IntPtr, IntPtr, int, void*, void**, int>)(*(void***)services)[20])(
                services, language.Value, text.Value, 0x20 | 0x10, null, &enumerator);
            if (hr < 0 || enumerator is null)
            {
                return null;
            }
        }

        try
        {
            void* item = null;
            uint returned = 0;
            var hr = ((delegate* unmanaged[Stdcall]<void*, int, uint, void**, uint*, int>)(*(void***)enumerator)[4])(enumerator, 5000, 1, &item, &returned);
            return hr >= 0 && returned == 1 ? item : null;
        }
        finally
        {
            Release(enumerator);
        }
    }

    private static int VtGetObject(void* services, IntPtr path, void** result)
        => ((delegate* unmanaged[Stdcall]<void*, IntPtr, int, void*, void**, void**, int>)(*(void***)services)[6])(services, path, 0, null, result, null);

    private static int GetProperty(void* instance, string name, byte* variant)
    {
        fixed (char* text = name)
        {
            return ((delegate* unmanaged[Stdcall]<void*, char*, int, byte*, int*, int*, int>)(*(void***)instance)[4])(instance, text, 0, variant, null, null);
        }
    }

    private static int PutProperty(void* instance, string name, byte* variant)
    {
        fixed (char* text = name)
        {
            return ((delegate* unmanaged[Stdcall]<void*, char*, int, byte*, int, int>)(*(void***)instance)[5])(instance, text, 0, variant, 0);
        }
    }

    private static void Release(void* self)
    {
        if (self is not null)
        {
            ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)self)[2])(self);
        }
    }

    /// <summary>一段 BSTR，用完放掉。</summary>
    private readonly struct Bstr : IDisposable
    {
        public readonly IntPtr Value;

        public Bstr(string text)
        {
            fixed (char* chars = text)
            {
                Value = SysAllocString(chars);
            }
        }

        public void Dispose()
        {
            if (Value != IntPtr.Zero)
            {
                SysFreeString(Value);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;
        public fixed char Description[128];
    }

    [LibraryImport("dxva2.dll")]
    private static partial int GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint* count);

    [LibraryImport("dxva2.dll")]
    private static partial int GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, PhysicalMonitor* monitors);

    [LibraryImport("dxva2.dll")]
    private static partial int DestroyPhysicalMonitors(uint count, PhysicalMonitor* monitors);

    [LibraryImport("dxva2.dll")]
    private static partial int GetMonitorBrightness(IntPtr monitor, uint* minimum, uint* current, uint* maximum);

    [LibraryImport("dxva2.dll")]
    private static partial int SetMonitorBrightness(IntPtr monitor, uint brightness);

    [LibraryImport("ole32.dll")]
    private static partial int CoSetProxyBlanket(void* proxy, uint authentication, uint authorization, IntPtr principal, uint level, uint impersonation, IntPtr identity, uint capabilities);

    [LibraryImport("oleaut32.dll")]
    private static partial IntPtr SysAllocString(char* text);

    [LibraryImport("oleaut32.dll")]
    private static partial void SysFreeString(IntPtr text);
}
