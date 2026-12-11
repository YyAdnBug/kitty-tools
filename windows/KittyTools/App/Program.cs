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
        // 公开网址（PLAN-v45 R241）：带 --link 的这一条放在最前面，只认「--link 网址」正好两个参数，别的开关一律不看（复查 A1：
        // 网址里没转义的引号会进命令行，「a" --uninstall-cleanup --remove-data "」能在认发送方之前删掉密钥和数据）
        if (KittyTools.Core.PublicLinkRules.IsLinkLaunch(args))
        {
            return Link(args);
        }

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
        var message = explorer?.Encode();
        if (!SingleInstance.TryStart(updated ? 8000 : 0, message))
        {
            return 0;
        }

        ExplorerMenuHost.Pending = explorer;
        Run();
        return 0;
    }

    /// <summary>
    /// 网址起的这一次（KittyTools.exe --link "kittytools://notify?…"）：参数不是正好那两个、认不出发送方（受保护的进程、系统的中转进程）、
    /// 浏览器发来的（分不出是哪个网站，一律不认；复查 A8：不为记一句日志把退出了的 Kitty 拉起来）：不理，也不起来——不然往下走成普通启动，
    /// 在跑的那个会收到「打开设置」（同 mac「认不出的网址，没理」）。发送方是起这个进程的那个，趁它还在、单实例之前认（PublicLinks.Identify）；
    /// 有一个在跑就连同来源转给它，没在跑就照常起来、外壳起好后自己做。资源管理器右键、更新、卸载清理这些开关这里一个都不看。
    /// </summary>
    private static int Link(string[] args)
    {
        if (PublicLinks.ParseArgs(args) is not { } url || PublicLinks.Identify() is not { Browser: false } sender ||
            !KittyTools.Core.WindowsVersions.IsSupported(Environment.OSVersion.Version))
        {
            return 0;
        }

        if (!SingleInstance.TryStart(0, PublicLinks.Encode(url, sender)))
        {
            return 0;
        }

        PublicLinks.Pending = (url, sender);
        Run();
        return 0;
    }

    private static void Run()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}
