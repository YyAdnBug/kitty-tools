// 录屏器的统一接口（PLAN-v6 第 1 批）：WGC 主路径和 GDI 退路都实现它，RecordingHost 只认这个。
namespace KittyTools;

internal interface IVideoRecorder : IDisposable
{
    int Frames { get; }

    long ElapsedMs { get; }

    /// <summary>录的那个文件：临时的名字、画面声音停了没有、存好了没有（PLAN-v66 第二轮）。</summary>
    RecordingFile Output { get; }

    /// <summary>还在录：没人叫停却停了 = 录制意外结束（RecordingHost 每秒看一次，照存已录的部分）。</summary>
    bool Running { get; }

    /// <summary>叫停，不等：录制线程自己收尾，等 <see cref="RecordingFile.Saved"/>。</summary>
    void RequestStop();

    /// <summary>叫停并等它存好（自检用，会卡住调用的线程）；没存成是 null（临时文件多半还在）。</summary>
    string? Stop();

    /// <summary>
    /// 暂停 / 继续（PLAN-v26 V1）：界面只设这个，录制线程照它停写画面和声音、停掉声音设备；继续后时间戳减掉暂停了多久，
    /// 一个文件写到底。
    /// </summary>
    bool Paused { get; set; }

    /// <summary>要录的麦克风打开了没有：系统不让用的，RecordingHost 把开关弹回关。</summary>
    MicrophoneOpening MicrophoneOpening { get; }

    /// <summary>录制中的实时备注（麦克风 / 系统声音断了会变），给 HUD 的橙字用。</summary>
    string? LiveNote { get; }
}
