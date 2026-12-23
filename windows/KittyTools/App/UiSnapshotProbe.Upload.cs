// UI 截图自检：设置 › 截图 › 上传的表单（PLAN-v51）。子页本身跟着每一页那一轮拍（settings-v28-screenshot-upload），这里只拍两张表单
// （对话框是弹出层，只拍真窗口）：S3 填好了、地址是 http（橙字，「存储」「测试连接」灰着：测试档没存过 Secret）；WebDAV 空的。
// 只在测试档改内存里的设置，不存，拍完换回去。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    private static async Task RenderUploadAsync(SettingsWindow settings, bool dark, string directory)
    {
        if (!Paths.IsTestProfile || !Wanted("settings-upload"))
        {
            return;
        }

        var current = SettingsService.Current;
        var (service, s3) = (current.ShotUploadService, current.ShotUploadS3);
        try
        {
            current.ShotUploadS3 = new ShotUploadS3
            {
                Endpoint = "http://192.168.1.20:9000", Bucket = "shots", AccessKeyId = "AKIAIOSFODNN7EXAMPLE", Prefix = "screenshots", PathStyle = true,
            };
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
            foreach (var kind in new[] { ShotUpload.S3Service, ShotUpload.DavService })
            {
                current.ShotUploadService = kind;
                settings.OpenSubpageForProbe("screenshot", "upload");
                await Task.Delay(400);
                settings.OpenShotUploadForProbe();
                await Task.Delay(900);
                await WindowShot.SaveAsync(
                    WinRT.Interop.WindowNative.GetWindowHandle(settings),
                    Path.Combine(directory, $"settings-upload-{kind}-{(dark ? "dark" : "light")}-window.png"));
                settings.CloseDialogsForProbe();
                await Task.Delay(400);
            }
        }
        finally
        {
            (current.ShotUploadService, current.ShotUploadS3) = (service, s3);
        }
    }
}
