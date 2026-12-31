// 截图这一族在第五十版（PLAN-v50，mac 0.12.0）新加的设置。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 识字的方式（mac screenshotPicksText，ceee2ff9，跟着导出、同步）：true = 把字标在截图上、拖着挑（PLAN-v64 起默认，mac 0.12.1）/
    /// false = 认出来整段拷走（设置里那一行只给特意选过它的人留着）。只管截图框选工具栏的「识字」和它的键；识字快捷键、钉图、截图历史、长图标注照旧整段拷。
    /// </summary>
    public bool ScreenshotPicksText { get; set; } = true;

    /// <summary>
    /// 晾衣绳从哪里叫出来（mac clotheslineReveal，ff653d44 → 4e945a77，跟着导出、同步）：left = 屏幕最上沿的左半边（默认）/ right = 右半边 /
    /// whole = 整条 / off = 不用悬停（只用快捷键、主界面）。认不得的一律按 left（Core ClotheslineLayout.Reveal）。
    /// </summary>
    public string ClotheslineReveal { get; set; } = "left";

    /// <summary>叫出晾衣绳前停多久（秒，mac clotheslineRevealDelay，跟着导出、同步）：0.3（默认）/ 0.6 / 1；用的时候夹在 0.1–3。</summary>
    public double ClotheslineRevealDelay { get; set; } = 0.3;

    /// <summary>
    /// 截完贴进过哪几个程序（PLAN-v63，mac screenshotPasteApps）：exe 名或商店应用的编号，最近的在前，最多 5 个。这台电脑自己的，不导出、不同步。
    /// </summary>
    public List<string>? ScreenshotPasteApps { get; set; }

    /// <summary>
    /// 录屏上次框的区域（PLAN-v63，mac recordingLastRegion）：物理像素的 x、y、宽、高；截图的另记在 ScreenshotLast*，两边不互相顶掉。
    /// 没录过是 null（这时录屏里按「上次区域」用截图的那一块）。这台电脑自己的，不导出、不同步。
    /// </summary>
    public List<int>? RecordingLastRegion { get; set; }

    /// <summary>截图历史窗口上次的位置和大小：物理像素的 x、y、宽、高（同 mac setFrameAutosaveName；这台电脑自己的）。</summary>
    public List<int>? ShotHistoryWindowBounds { get; set; }
}
