// 录屏叠加摄像头的两项设置（PLAN-v52，mac Prefs.screenRecordCamera / screenRecordCameraSize）。设置窗里没有它们的行（同 mac）：
// 开关在录制条和录制控制条上，大小在小窗的悬停控件里。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>录屏时叠加摄像头小窗（录制条上的开关，默认关、记住上次）。跟着这台电脑的摄像头和授权走：不同步，跟着导出（同 mac）。</summary>
    public bool RecordCamera { get; set; }

    /// <summary>小窗的大小：small / medium（默认）/ large。</summary>
    public string RecordCameraSize { get; set; } = "medium";
}
