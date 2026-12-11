// 进程入口。单实例检查放在 WinUI 启动之前；第二个实例转发「打开主界面」（右键起的转发那一样，PLAN-v33）后直接退出。
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using KittyTools.Infrastructure;

namespace KittyTools;

public static partial class Program
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf16)]
    private static partial int MessageBox(IntPtr hwnd, string text, string caption, uint type);

    [STAThread]
    public static int Main(string[] args)
    {
        // 自动更新失败路径的端到端自检（PLAN-v6 第 7 批）：不需要窗口、单实例或 COM，
        // 在真正启动 WinUI 之前跑完就退出，报告写在 --update-e2e 目录里。
        if (UpdateE2E.IsRequested(args))
        {
            return UpdateE2E.Run(args);
        }

        // 对着真 GitHub 走一遍更新的下载和校验（发版前跑，见 UpdateLive）：同样不需要窗口，跑完就退出。
        if (UpdateLive.IsRequested(args))
        {
            return UpdateLive.Run(args);
        }

        // 安装程序（Inno，PLAN-setup-inno §4.2 / §4.3）调的两个：不建窗口、不占单实例、不写数据目录，做完就退。
        if (args.Contains("--quit", StringComparer.OrdinalIgnoreCase))
        {
            SingleInstance.SendQuit();
            return 0;
        }

        if (UninstallCleanup.IsRequested(args))
        {
            return UninstallCleanup.Run(args);
        }

        // PLAN-v27 W2：太老的系统（Win10 2004 以前）说一句就退，不往下起（安装包有 MinVersion，这里管 zip 版）
        if (!KittyTools.Core.WindowsVersions.IsSupported(Environment.OSVersion.Version))
        {
            // 设置还没读：按 Windows 的首选语言挑中文 / 英文（PLAN-v37 E；进程接着就退，不影响后面正常启动时的语言）
            KittyTools.Core.L10n.Start(KittyTools.Core.L10n.FollowSystem, SettingsService.SystemLanguages());
            _ = MessageBox(IntPtr.Zero, T(KittyTools.Core.WindowsVersions.TooOldMessage), "Kitty Tools", 0x40 /* MB_ICONINFORMATION */);
            return 1;
        }

        // 自动更新换上的新版本要等旧进程退出并放掉互斥量，所以带 --updated 时多等几秒；
        // 数据库恢复完重启自己（--restarted，REVIEW R64 B）也一样。
        var updated = args.Contains("--updated", StringComparer.OrdinalIgnoreCase) ||
                      args.Contains("--restarted", StringComparer.OrdinalIgnoreCase);
        // 资源管理器右键（PLAN-v33）：KittyTools.exe --explorer 动作 "路径"。有一个在跑就把这一样转给它（选了几样时每样一个进程，
        // 在跑的那个攒成一批）；没在跑就照常起来、外壳起好后自己做（ExplorerMenuHost.Pending）
        var explorer = KittyTools.Core.ExplorerRequest.Parse(args);
        // 公开网址（PLAN-v45 R241）：KittyTools.exe --link "kittytools://notify?…"。发送方是起这个进程的那个，趁它还在、单实例之前认
        // （PublicLinks.Identify）；有一个在跑就连同来源转给它，没在跑就照常起来、外壳起好后自己做
        var link = PublicLinks.ParseArgs(args);
        var sender = link is null ? null : PublicLinks.Identify();
        if (sender is null && args.Contains(PublicLinks.CommandFlag, StringComparer.OrdinalIgnoreCase))
        {
            // 认不出的网址（太长、带换行，网页能造出来）、认不出是谁打开的（受保护的进程、系统的中转进程）：不理，也不起来——
            // 不然往下走成普通启动，在跑的那个会收到「打开设置」（同 mac「认不出的网址，没理」）
            return 0;
        }

        var message = link is not null ? PublicLinks.Encode(link, sender!) : explorer?.Encode();
        if (!SingleInstance.TryStart(updated ? 8000 : 0, message))
        {
            return 0;
        }

        ExplorerMenuHost.Pending = explorer;
        PublicLinks.Pending = link is null ? null : (link, sender!);

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }
}
