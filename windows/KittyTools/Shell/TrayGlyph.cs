// 单色的托盘图标（PLAN-v54，mac 的 StatusIcon：角色趴在卡片边上的剪影）：一段路径数据，托盘图标（MenuBitmaps.TrayIcon）和
// 设置 › 通用 › 托盘 的两排缩略图画的是同一份。数据由 tools/tray-icon.swift 在 Mac 上从 mac 的几何算出来，别手改。
// mac 是模板图、菜单栏自己反色；Windows 的托盘不管，要自己按任务栏的深浅取白或黑（Ink），任务栏换了深浅时 Tray.Refresh 重画。
using System.Runtime.InteropServices;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static partial class TrayGlyph
{
    /// <summary>路径数据的坐标是几格（22 × 22，剪影 22 × 16 摆在正中）。</summary>
    public const double Grid = 22;

    public const string Data =
        "F1 M17.3,15.9C17.3,16.31 17.12,16.7 16.82,17L20.5,17C21.02,17 21.44,17.39 21.49,17.9L21.5,18C21.5,18.55 21.05,19 20.5,19L1.5,19" +
        "C0.98,19 0.56,18.61 0.51,18.1L0.5,18C0.5,17.45 0.95,17 1.5,17L5.18,17C4.88,16.7 4.7,16.31 4.7,15.9C4.7,14.91 5.73,14.1 7,14.1" +
        "C8.27,14.1 9.3,14.91 9.3,15.9C9.3,16.31 9.12,16.7 8.82,17L13.18,17C12.88,16.7 12.7,16.31 12.7,15.9C12.7,14.91 13.73,14.1 15,14.1" +
        "C16.27,14.1 17.3,14.91 17.3,15.9ZM17.5,3.95L18,9.3C18.26,9.93 18.4,10.6 18.4,11.3C18.4,12.27 18.13,13.19 17.65,14L16.69,14" +
        "C16.21,13.75 15.63,13.6 15,13.6C14.37,13.6 13.79,13.75 13.31,14L8.69,14C8.21,13.75 7.63,13.6 7,13.6C6.37,13.6 5.79,13.75 5.31,14" +
        "L4.35,14C3.87,13.19 3.6,12.27 3.6,11.3C3.6,10.6 3.74,9.93 4,9.3L4.5,3.95C4.54,3.57 4.98,3.37 5.29,3.6L8.07,5.61" +
        "C8.97,5.28 9.96,5.1 11,5.1C12.04,5.1 13.03,5.28 13.93,5.61L16.71,3.6C17.02,3.37 17.46,3.57 17.5,3.95Z" +
        "M6.65,10C6.65,10.8 7.25,11.45 8,11.45C8.75,11.45 9.35,10.8 9.35,10C9.35,9.2 8.75,8.55 8,8.55C7.25,8.55 6.65,9.2 6.65,10Z" +
        "M12.65,10C12.65,10.8 13.25,11.45 14,11.45C14.75,11.45 15.35,10.8 15.35,10C15.35,9.2 14.75,8.55 14,8.55" +
        "C13.25,8.55 12.65,9.2 12.65,10Z";

    private const int ColorWindowText = 8;

    /// <summary>
    /// 剪影此刻用什么颜色：任务栏是浅的用黑、深的用白。看的是系统的「Windows 模式」（SystemUsesLightTheme），和应用的深浅是两回事
    /// （浅色应用 + 深色任务栏是 Windows 10 的默认）；没有这一项的老系统任务栏一直是深的。高对比度用系统的窗口文字色。
    /// </summary>
    public static Windows.UI.Color Ink
    {
        get
        {
            if (Theme.IsHighContrast)
            {
                // COLORREF 是 0x00BBGGRR
                var text = GetSysColor(ColorWindowText);
                return Windows.UI.Color.FromArgb(255, (byte)text, (byte)(text >> 8), (byte)(text >> 16));
            }

            var light = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", null) is int value && value != 0;
            return light ? Windows.UI.Color.FromArgb(255, 26, 26, 26) : Windows.UI.Color.FromArgb(255, 255, 255, 255);
        }
    }

    /// <summary>设置里画在缩略图上的（宽 width，高按格子是正方形）。</summary>
    public static Viewbox Element(double width, Windows.UI.Color ink) => new()
    {
        Width = width,
        Height = width,
        Child = new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = KindTile.Geometry(Data),
            Fill = new SolidColorBrush(ink),
            Width = Grid,
            Height = Grid,
            Stretch = Stretch.None,
        },
    };

    [LibraryImport("user32.dll")]
    private static partial uint GetSysColor(int index);
}
