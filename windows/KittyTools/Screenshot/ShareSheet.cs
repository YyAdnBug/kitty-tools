// 系统的共享面板（PLAN-v29 S4，照 mac 10921d2b SharePicker.swift，换成 Windows 的做法）：截图家族右键里的「共享…」都走这里——角落的缩略图
// （截图、录屏、录音、GIF）、截图历史的单条、钉图。服务不自己列（附近共享、邮件、各家 App 由系统按文件类型给）；给的一律是文件。
// 桌面程序没有 CoreWindow：DataTransferManager 按窗口拿（IDataTransferManagerInterop.GetForWindow / ShowShareUIForWindow，Win10 起有），
// 接口走 CsWin32 生成的（NativeMethods.txt），同 WgcInterop 的 IGraphicsCaptureItemInterop，不用 [ComImport]（AOT）。
// 面板挂在点「共享…」的那扇窗口上（mac 另放一块 1 点的透明锚点窗口）。DataRequested 每次只挂一回、来了就摘（同一扇窗口拿到的是同一个管理器）。
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace KittyTools;

internal static class ShareSheet
{
    private const string ManagerClass = "Windows.ApplicationModel.DataTransfer.DataTransferManager";

    /// <summary>IDataTransferManager（GetForWindow 要的那个接口）。</summary>
    private static readonly Guid ManagerIid = new("a5caee9b-8708-49d1-8d36-67d25a8da00c");

    /// <summary>挂着还没等到 DataRequested 的那一个（再点一次共享先摘掉它，不叠两份）。</summary>
    private static (DataTransferManager Manager, TypedEventHandler<DataTransferManager, DataRequestedEventArgs> Handler)? _armed;

    /// <summary>在 hwnd 这扇窗口上弹系统的共享面板，给这几个文件。打不开时轻提示（日志只记异常类型）。</summary>
    public static void Show(IntPtr hwnd, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        try
        {
            Disarm();
            TypedEventHandler<DataTransferManager, DataRequestedEventArgs> handler = (sender, args) =>
            {
                Disarm();
                _ = FillAsync(args.Request, paths);
            };
            Open(hwnd, handler);
            Log.Info($"share.show count={paths.Count}");
        }
        catch (Exception ex)
        {
            Disarm();
            Log.Warn($"share.failed {ex.GetType().Name}");
            NoticeHost.Show(T("共享面板打不开"), string.Empty, NoticeTone.Warning);
        }
    }

    private static void Disarm()
    {
        if (_armed is { } armed)
        {
            armed.Manager.DataRequested -= armed.Handler;
            _armed = null;
        }
    }

    /// <summary>系统来要数据：把文件交给它（Title 一定要给，不给系统报「数据有问题」）。读不到的说一句、不给。</summary>
    private static async Task FillAsync(DataRequest request, IReadOnlyList<string> paths)
    {
        var deferral = request.GetDeferral();
        try
        {
            var files = new List<IStorageItem>();
            foreach (var path in paths)
            {
                // 文件暂存里可以是文件夹（PLAN-v57）；看是不是文件夹要碰盘，放后台
                files.Add(await Task.Run(() => Directory.Exists(path))
                    ? await StorageFolder.GetFolderFromPathAsync(path)
                    : await StorageFile.GetFileFromPathAsync(path));
            }

            request.Data.Properties.Title = files.Count == 1 ? files[0].Name : T("{0} 个文件", files.Count);
            request.Data.RequestedOperation = DataPackageOperation.Copy;
            request.Data.SetStorageItems(files);
        }
        catch (Exception ex)
        {
            Log.Warn($"share.fill-failed {ex.GetType().Name}");
            request.FailWithDisplayText(T("文件不在了"));
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>拿这扇窗口的 DataTransferManager、挂上 handler、弹面板（同 WgcInterop.Create 的写法）。</summary>
    private static unsafe void Open(IntPtr hwnd, TypedEventHandler<DataTransferManager, DataRequestedEventArgs> handler)
    {
        PInvoke.WindowsCreateString(ManagerClass, (uint)ManagerClass.Length, out var name).ThrowOnFailure();
        try
        {
            PInvoke.RoGetActivationFactory(name, out IDataTransferManagerInterop* interop).ThrowOnFailure();
            try
            {
                var iid = ManagerIid;
                // CsWin32 把这个接口生成成出错就抛异常、[retval] 当返回值的写法
                var result = interop->GetForWindow(new HWND(hwnd), &iid);
                DataTransferManager manager;
                try
                {
                    manager = WinRT.MarshalInspectable<DataTransferManager>.FromAbi((IntPtr)result);
                }
                finally
                {
                    Marshal.Release((IntPtr)result);
                }

                manager.DataRequested += handler;
                _armed = (manager, handler);
                interop->ShowShareUIForWindow(new HWND(hwnd));
            }
            finally
            {
                ((IUnknown*)interop)->Release();
            }
        }
        finally
        {
            name.Dispose();
        }
    }
}
