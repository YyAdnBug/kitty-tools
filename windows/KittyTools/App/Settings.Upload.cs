// 截图上传（PLAN-v51，mac 0.12.0 更新日志 3）的设置。逻辑在 Core ShotUpload，执行在 Screenshot/ShotUploader.cs，页面在 Settings/SettingsWindow.Upload.cs。
// 前四样是这台电脑自己的：不导出、不导入、不同步——别人给的设置文件不该能把截图改发到他的服务器、替人打开「截完自动上传」。
// Secret、密码不在这里，只进凭据管理器（ShotUpload.S3SecretKey / DavPasswordKey）。
using KittyTools.Core;

namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>传到哪（mac shotUploadService）：s3（没存过、认不出来都是它）/ webdav。两套配置各存各的，换过去不丢另一套。</summary>
    public string? ShotUploadService { get; set; }

    public ShotUploadS3? ShotUploadS3 { get; set; }

    public ShotUploadDav? ShotUploadWebDav { get; set; }

    /// <summary>截完自动上传（mac shotUploadAuto，默认关）：只跟拷贝、存储、另存为走。</summary>
    public bool ShotUploadAuto { get; set; }

    /// <summary>链接拷贝成什么样（mac shotUploadFormat，跟着导出、同步）：url（默认）/ markdown / html。</summary>
    public string ShotUploadFormat { get; set; } = "url";
}
