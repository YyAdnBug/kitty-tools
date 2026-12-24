// 开机启动：HKCU\Software\Microsoft\Windows\CurrentVersion\Run，值是当前 exe 的完整路径（带引号）。
using Microsoft.Win32;

namespace KittyTools.Infrastructure;

internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            return key?.GetValue(Paths.RunValueName) is string value &&
                   string.Equals(value.Trim('"'), Paths.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Log.Error("autostart.read-failed", ex);
            return false;
        }
    }

    /// <summary>
    /// 用户在 设置 › 应用 › 启动（或任务管理器）里把它关着：Run 项还在，登录时却不打开。系统记在 StartupApproved 里的一串字节，
    /// 头一个是奇数就是关着（没有公开文档，Windows 8 起一直这样；只读，认不出就当没关）。
    /// </summary>
    public static bool IsBlocked()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: false);
            return key?.GetValue(Paths.RunValueName) is byte[] { Length: > 0 } state && state[0] % 2 == 1;
        }
        catch (Exception ex)
        {
            Log.Error("autostart.read-failed", ex);
            return false;
        }
    }

    public static bool Set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key is null)
            {
                return false;
            }

            if (enabled)
            {
                key.SetValue(Paths.RunValueName, $"\"{Paths.ExecutablePath}\"", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(Paths.RunValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Error("autostart.write-failed", ex);
            return false;
        }
    }
}
