// 录制的设置（PLAN-v76 起新加的写在这里，原来的在 Settings.cs）。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>录成 GIF、「转成 GIF」做多大（mac screenRecordGIFSize，和 mac 互认）："small" / "medium"（默认）/ "large"，认不出来当中（GifRules.Size）。右键换了一档也记在这里。</summary>
    public string RecordGifSize { get; set; } = "medium";
}
