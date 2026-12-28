// 进程入口。单实例检查放在 WinUI 启动之前；第二个实例转发「打开主界面」后直接退出。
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
        if (KittyTools.Core.PublicLinkRules.IsLinkLaunch(args))
        {
            return Link(args);
        }

        if (Array.Exists(args, arg => arg.Equals("--quit", StringComparison.OrdinalIgnoreCase)))
        {
            SingleInstance.SendQuit();
            return 0;
        }

        if (UninstallCleanup.IsRequested(args))
        {
            return UninstallCleanup.Run(args);
        }

        if (!KittyTools.Core.WindowsVersions.IsSupported(Environment.OSVersion.Version))
        {
            KittyTools.Core.L10n.Start(KittyTools.Core.L10n.FollowSystem, SettingsService.SystemLanguages());
            _ = MessageBox(IntPtr.Zero, T(KittyTools.Core.WindowsVersions.TooOldMessage), "Kitty Tools", 0x40 /* MB_ICONINFORMATION */);
            return 1;
        }

        var restarted = Array.Exists(args, arg => arg.Equals("--restarted", StringComparison.OrdinalIgnoreCase));
        if (!SingleInstance.TryStart(restarted ? 8000 : 0, null))
        {
            return 0;
        }

        Run();
        return 0;
    }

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
