// 截图框选时悬停识别窗口里的元素（PLAN-v20 E1，照 mac Screenshot/ElementFinder.swift；D4：冻结时后台取、悬停只查取到的那份）：
// 指针第一次停进一扇窗口时，在后台线程上用 UI Automation 读这扇窗口里控件视图的元素、它们的框和是哪一种（ElementFromHandle +
// FindAllBuildCache，只缓存四样属性，一次跨进程调用拿回全部）；读完之前、读不出来时照旧只认整扇窗口。
// - ElementFromPoint 会命中自家的框选遮罩，所以按冻结时记下的窗口句柄问（同 mac「只问冻结时那扇窗口的主人」）；
// - 一扇窗口最多问一次（这次框选里）；连接 / 一次调用都设了时限（IUIAutomation2 的 ConnectionTimeout / TransactionTimeout），
//   超时、出错的那扇窗口这次只认整扇；本 App 自己的窗口不问；最多留 MaxElements 个框（再多是网页里的一个个字）。
// - UIA 要 MTA：每次在线程池线程上 CoInitializeEx(MTA)、用完 CoUninitialize。
using System.Collections.Concurrent;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;

namespace KittyTools;

internal static class ElementFinder
{
    /// <summary>一扇窗口最多留这么多个框（读回来的元素按出现顺序，外层的先来）。</summary>
    public const int MaxElements = 3000;

    /// <summary>跨进程问一次最多等这么久（毫秒）。</summary>
    public const uint TimeoutMs = 600;

    /// <summary>窗口句柄 → 读到的元素（框是物理像素、屏幕坐标）；null = 读不出 / 超时（只认整扇窗口）。</summary>
    private static readonly ConcurrentDictionary<IntPtr, Task<List<ElementLayer>?>> Asked = new();

    /// <summary>自检（--element-probe）：自己开的测试窗口也问。</summary>
    public static bool AllowOwnForProbe { get; set; }

    /// <summary>是本 App 自己的窗口（不问）。</summary>
    public static bool IsOwn(IntPtr hwnd) => OwnerOf(hwnd) == (uint)Environment.ProcessId;

    /// <summary>窗口归哪个进程；已经关了是 0。</summary>
    public static unsafe uint OwnerOf(IntPtr hwnd)
    {
        uint process = 0;
        PInvoke.GetWindowThreadProcessId(new HWND((void*)hwnd), &process);
        return process;
    }

    /// <summary>新的一次框选：之前问到的全扔掉（窗口里的东西会变）。</summary>
    public static void Reset()
    {
        Asked.Clear();
        Woken.Clear();
    }

    /// <summary>
    /// 也认网页里的元素（PLAN-v26 S6，同 mac 0.10.0 8eaf90b0：设置 › 截图「也认网页里的元素」，默认关）：浏览器内核的窗口（Chromium、
    /// Edge、WebView2、Electron）要有 UIA 客户端来问才建网页里的那棵树，第一次读只有很粗的几块。开着时这种窗口读回来不到 40 个框就在
    /// Settles 那几个时刻各重读一次，读到新的才换掉旧的；关着不重读（不让它为我们一直开着辅助功能）。窗口句柄 → 重读过几次。
    /// </summary>
    private static readonly ConcurrentDictionary<IntPtr, int> Woken = new();

    /// <summary>第一次读完以后 0.4、1.2、2.5、5 秒（mac settles：大网页要 2 秒多才建好那棵树），写成离上一次多久（毫秒）。</summary>
    private static readonly int[] Settles = { 400, 800, 1300, 2500 };

    private static readonly string[] BrowserClasses = { "Chrome_WidgetWin_1", "Chrome_WidgetWin_0", "MozillaWindowClass" };

    private static unsafe bool IsBrowser(IntPtr hwnd)
    {
        var buffer = stackalloc char[64];
        var length = PInvoke.GetClassName(new HWND((void*)hwnd), buffer, 64);
        var name = new string(buffer, 0, Math.Max(0, length));
        return BrowserClasses.Contains(name);
    }

    private static void MaybeWake(IntPtr hwnd, int found)
    {
        if (!SettingsService.Current.ScreenshotFindsWebElements || found >= 40 || !IsBrowser(hwnd))
        {
            return;
        }

        var round = Woken.AddOrUpdate(hwnd, 1, (_, count) => count + 1);
        if (round > Settles.Length)
        {
            return;
        }

        _ = Task.Delay(Settles[round - 1]).ContinueWith(_ =>
        {
            // 这次框选已经收了（Reset）就算了
            if (!Asked.ContainsKey(hwnd))
            {
                return;
            }

            var read = Read(hwnd);
            if (read is not null && Asked.ContainsKey(hwnd))
            {
                Asked[hwnd] = Task.FromResult<List<ElementLayer>?>(read);
            }

            MaybeWake(hwnd, read?.Count ?? 0);
        }, TaskScheduler.Default);
    }

    /// <summary>这扇窗口读好了的元素；还在读、没问过的给 null（第一次问会在后台开始读，读完 ready 回调一次，在线程池上）。</summary>
    public static List<ElementLayer>? Elements(IntPtr hwnd, Action ready)
    {
        var task = Asked.GetOrAdd(hwnd, handle =>
        {
            var started = Task.Run(() =>
            {
                var read = Read(handle);
                MaybeWake(handle, read?.Count ?? 0);
                return read;
            });
            started.ContinueWith(_ => ready(), TaskScheduler.Default);
            return started;
        });
        return task.IsCompletedSuccessfully ? task.Result : null;
    }

    private static unsafe string? Text(BSTR value)
    {
        try
        {
            return value.ToString() is { Length: > 0 } text ? text : null;
        }
        finally
        {
            PInvoke.SysFreeString(value);
        }
    }

    /// <summary>
    /// 读一扇窗口（线程池线程上，同步）：控件视图里的全部后代元素（框、哪一种、系统给的种类名），外层在前。滚出去看不见的不要：
    /// 它们的框会叠在别的东西上面。读不出、超时给 null。
    /// </summary>
    public static unsafe List<ElementLayer>? Read(IntPtr hwnd)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        IUIAutomation* automation = null;
        IUIAutomationElement* root = null;
        IUIAutomationCacheRequest* request = null;
        IUIAutomationCondition* condition = null;
        IUIAutomationElementArray* found = null;
        try
        {
            if (CUIAutomation.CreateInstance<IUIAutomation>(out automation).Failed || automation is null)
            {
                return null;
            }

            if (((IUnknown*)automation)->QueryInterface(out IUIAutomation2* second).Succeeded && second is not null)
            {
                second->ConnectionTimeout = TimeoutMs;
                second->TransactionTimeout = TimeoutMs;
                second->Release();
            }

            root = automation->ElementFromHandle(new HWND((void*)hwnd));
            condition = automation->ControlViewCondition;
            request = automation->CreateCacheRequest();
            if (root is null || condition is null || request is null)
            {
                return null;
            }

            request->AddProperty(UIA_PROPERTY_ID.UIA_BoundingRectanglePropertyId);
            request->AddProperty(UIA_PROPERTY_ID.UIA_ControlTypePropertyId);
            request->AddProperty(UIA_PROPERTY_ID.UIA_LocalizedControlTypePropertyId);
            request->AddProperty(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId);
            request->TreeFilter = condition;
            found = root->FindAllBuildCache(TreeScope.TreeScope_Descendants, condition, request);
            if (found is null)
            {
                return null;
            }

            var count = Math.Min(found->Length, MaxElements);
            var result = new List<ElementLayer>(count);
            for (var index = 0; index < count; index++)
            {
                var element = found->GetElement(index);
                if (element is null)
                {
                    continue;
                }

                try
                {
                    var rect = element->CachedBoundingRectangle;
                    if (rect.right > rect.left && rect.bottom > rect.top && !element->CachedIsOffscreen)
                    {
                        result.Add(new ElementLayer(
                            rect.left, rect.top, rect.right, rect.bottom, (int)element->CachedControlType, Text(element->CachedLocalizedControlType)));
                    }
                }
                finally
                {
                    element->Release();
                }
            }

            Log.Info($"screenshot.elements count={result.Count} total={found->Length} ms={watch.ElapsedMilliseconds}");
            return result;
        }
        catch (Exception ex)
        {
            // UIA 超时、对方进程没响应、窗口已经关了：这扇窗口只认整扇
            Log.Info($"screenshot.elements-failed {ex.GetType().Name} ms={watch.ElapsedMilliseconds}");
            return null;
        }
        finally
        {
            if (found is not null)
            {
                found->Release();
            }

            if (request is not null)
            {
                request->Release();
            }

            if (condition is not null)
            {
                condition->Release();
            }

            if (root is not null)
            {
                root->Release();
            }

            if (automation is not null)
            {
                automation->Release();
            }

            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }
}
