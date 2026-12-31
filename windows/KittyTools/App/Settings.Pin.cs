// 钉图、截图历史、晾衣绳、出图这一族在第六十五版（PLAN-v65，mac 0.12.1）新加的设置。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 钉图不带边框和阴影（mac pinHidesFrame，默认关，跟着导出、同步）：在钉图的右键菜单里开关，所有钉图一起变，以后新钉的也照这样。
    /// 设置窗里没有这一行（mac 同）。
    /// </summary>
    public bool PinHidesFrame { get; set; }

    /// <summary>
    /// 存出去的截图叫什么（mac screenshotFileName，跟着导出、同步）：花括号里的词换成那一刻的日期、时间、程序；空 = 默认的「截图 日期 时间」。
    /// 规则在 Core 的 ShotFileName。
    /// </summary>
    public string ScreenshotFileName { get; set; } = string.Empty;
}
