// 系统让不让录屏用麦克风、摄像头（PLAN-v52，照 mac ScreenRecorder.microphoneAllowed / cameraAllowed、AppDelegate.recorded）。
// Windows 的桌面程序没有「还没问过」这一态、系统也不弹框：设置 › 隐私和安全性 里那几个开关开着就能用，关着打开设备直接报「拒绝访问」。
// 所以开录前先看一眼开关：不让用的这一次不带、录制条上的开关写回关、两样都不行时提示并成一条（RecordCamera.PrepareAsync 出），
// 录完才打开系统设置那一页（开录前打开会盖住选区、录进画面），只开一页，麦克风在前。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Win32;

namespace KittyTools;

internal static class RecordingAccess
{
    public const string MicrophonePage = "ms-settings:privacy-microphone";

    public const string CameraPage = "ms-settings:privacy-webcam";

    /// <summary>录完要打开的那一页。</summary>
    private static string? _pendingPage;

    public static CameraAccess Microphone() => Of("microphone");

    /// <summary>自检档可以装成没授权（CameraFeed.FakeKind），不用去改这台电脑的隐私设置。</summary>
    public static CameraAccess Camera() => CameraFeed.FakeKind switch
    {
        null => Of("webcam"),
        "denied" => CameraAccess.Denied,
        "denied-desktop" => CameraAccess.DeniedForDesktopApps,
        _ => CameraAccess.Allowed,
    };

    /// <summary>
    /// 系统记的三个值（同 设置 › 通用「麦克风」那一行的读法）：整台电脑的总开关、「让应用访问」、「允许桌面应用访问」。读不到当能用。
    /// </summary>
    private static CameraAccess Of(string capability)
    {
        var store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + capability;
        try
        {
            static string? Value(RegistryKey root, string path)
            {
                using var key = root.OpenSubKey(path, writable: false);
                return key?.GetValue("Value") as string;
            }

            return RecordCameraRules.Access(
                Value(Registry.LocalMachine, store), Value(Registry.CurrentUser, store), Value(Registry.CurrentUser, store + @"\NonPackaged"));
        }
        catch (Exception ex)
        {
            Log.Warn($"record.consent {capability} {ex.GetType().Name}");
            return CameraAccess.Allowed;
        }
    }

    /// <summary>开录前：录制条上开着麦克风、系统却不让用时把开关写回关，交回 true（录成 GIF 的不录声音，不看）。</summary>
    public static bool RefusesMicrophone()
    {
        var settings = SettingsService.Current;
        if (!settings.RecordMicrophone || settings.RecordGif || Microphone() == CameraAccess.Allowed)
        {
            return false;
        }

        TurnMicrophoneOff();
        return true;
    }

    /// <summary>麦克风没授权：开关写回关，录完打开它那一页（开录那一刻设备才报「拒绝访问」的也走这里）。</summary>
    public static void TurnMicrophoneOff()
    {
        Log.Warn("record.mic-denied");
        SettingsService.Current.RecordMicrophone = false;
        SettingsService.Save();
        _pendingPage = MicrophonePage;
    }

    /// <summary>录完打开摄像头那一页；麦克风那一页也要开时只开麦克风的（再开一页会把前一个盖掉）。</summary>
    public static void OpenCameraPageLater() => _pendingPage ??= CameraPage;

    /// <summary>录完、放弃、取消、没开成之后：该打开的那一页现在打开。</summary>
    public static void OpenPendingPage()
    {
        if (_pendingPage is not { } page)
        {
            return;
        }

        _pendingPage = null;
        LauncherOpeners.Start(page);
    }
}
