// 出错时给用户看的那半句（PLAN-v69 §3.11，查漏 gap-5 第 6 条、gap-6 第 21 条）：把常见的几种异常换成人话，界面上不露「IOException」这类
// 类型名和系统的英文原文；类型和错误码照旧由调用方写进日志（Log.Error）。用法：
//     NoticeHost.Show(T("没能导出"), ErrorText.For(ex), NoticeTone.Error);
// 自己写给用户看的（TranslateError、SyncException 这类 Message 就是一句人话的）不要过它，照旧给 Message。
using System.ComponentModel;

namespace KittyTools.Core;

public static class ErrorText
{
    /// <summary>
    /// 一句原因（跟界面语言，结尾没有句号）。套着几层的从外往里找头一个认得出的；都认不出给一句笼统的，不编原因。
    /// 按 Win32 错误码认（IOException 的 HResult 是 0x8007xxxx，Win32Exception 的在 NativeErrorCode 里），没有码的按类型。
    /// </summary>
    public static string For(Exception exception)
    {
        for (var layer = exception; layer is not null; layer = layer.InnerException)
        {
            if (Known(layer) is { } text)
            {
                return text;
            }
        }

        return T("没查出原因，可以过一会儿再试");
    }

    private static string? Known(Exception exception)
    {
        var code = exception is Win32Exception native ? native.NativeErrorCode
            : ((uint)exception.HResult & 0xFFFF0000) == 0x80070000 ? exception.HResult & 0xFFFF
            : 0;
        return code switch
        {
            0x70 or 0x27 => T("磁盘空间不够了"), // DISK_FULL、HANDLE_DISK_FULL
            0x20 or 0x21 => T("它正被别的程序占着"), // SHARING_VIOLATION、LOCK_VIOLATION
            0x13 => T("这个位置是只读的"), // WRITE_PROTECT
            0x05 => T("没有权限读写这个位置"), // ACCESS_DENIED
            0x02 or 0x03 or 0x0F => T("找不到它了，可能删掉或者改了名"), // FILE_、PATH_NOT_FOUND、INVALID_DRIVE
            0x15 or 0x37 or 0x35 or 0x40 or 0x43 or 0x33 or 0x3B or 0x79 => T("那块盘或者网络上的文件夹连不上"), // NOT_READY、网络那几种
            0xCE => T("路径太长了"), // FILENAME_EXCED_RANGE
            0x16A => T("还没从云盘下载，云盘的程序也没在运行"), // CLOUD_FILE_PROVIDER_NOT_RUNNING
            0x483 => T("没有能打开它的程序"), // NO_ASSOCIATION
            0x4C7 => T("取消了"), // CANCELLED（系统的授权框点了「否」）
            _ => (uint)exception.HResult switch
            {
                0x800401D0 or 0x800401D1 => T("剪贴板被别的程序占着，稍后再试"), // CLIPBRD_E_CANT_OPEN、CANT_EMPTY
                _ => exception switch
                {
                    UnauthorizedAccessException => T("没有权限读写这个位置"),
                    FileNotFoundException or DirectoryNotFoundException or DriveNotFoundException => T("找不到它了，可能删掉或者改了名"),
                    PathTooLongException => T("路径太长了"),
                    InvalidDataException => T("文件的内容不对，可能坏了"),
                    OutOfMemoryException => T("内存不够了"),
                    TimeoutException => T("等太久了，没有回应"),
                    _ => null,
                },
            },
        };
    }
}
