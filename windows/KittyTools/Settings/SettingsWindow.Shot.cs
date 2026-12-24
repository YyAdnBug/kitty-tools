// 设置 › 截图里第五十版新加的三行（PLAN-v50，照 mac Settings/ScreenshotTab.swift 0.12.0）：
// 识字（拷贝全部文字 / 在图上选字，两张缩略图，和工具栏识字按钮右边的 ▾ 是同一个设置）、叫出晾衣绳（只在「截完图放哪」选了晾衣绳时露出，
// 四档）、「高级」里的叫出晾衣绳前停多久（没用晾衣绳、或者选了不用悬停时变灰）。
// 这里只出行；页面怎么排在 BuildScreenshot / BuildScreenshotAdvanced。Windows 没有菜单栏和刘海：说的都是「屏幕最上沿」。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>「识字」：左边那句随选项换（mac picksTextCaption）。</summary>
    private void AddPicksTextRow()
        => Anchor("screenshot.picksText", AddCard(Thumbnails.Row(T("识字"),
            index => index == 1 ? T("工具栏的「识字」在图上挑着拷") : T("工具栏的「识字」认出来整段拷走"),
            T("拷贝全部文字：认出来就整段拷走，有二维码时拷它的内容。在图上选字：把认出的字标在截图上，拖动挑要的几句，Ctrl+C 或 Enter 拷贝；没选就拷全部。识字按钮右边的 ▾ 里也能切换。"),
            new[] { T("拷贝全部文字"), T("在图上选字") },
            index => PicksTextThumbnail(picks: index == 1),
            SettingsService.Current.ScreenshotPicksText ? 1 : 0,
            index =>
            {
                SettingsService.Current.ScreenshotPicksText = index == 1;
                SettingsService.Save();
            })));

    /// <summary>
    /// 「叫出晾衣绳」（mac 2026-12-14 拍板：用户嫌整条顶边都是触发器）：四档的下拉，副标题随选项换；返回那一行，
    /// 「截完图放哪」换了时由调用方收起 / 露出（ShowClotheslineReveal）。
    /// </summary>
    private Border AddClotheslineRevealRow()
    {
        var titles = new[] { T("停在屏幕顶边左半边"), T("停在屏幕顶边右半边"), T("停在屏幕顶边任意处"), T("不用悬停") };
        Border? row = null;
        row = Anchor("screenshot.clotheslineReveal", AddCombo(T("叫出晾衣绳"),
            RevealNote(ClotheslineLayout.Reveal(SettingsService.Current.ClotheslineReveal)), titles,
            (int)ClotheslineLayout.Reveal(SettingsService.Current.ClotheslineReveal),
            index =>
            {
                SettingsService.Current.ClotheslineReveal = ClotheslineLayout.Reveals[index];
                SettingsService.Save();
                if (row is not null)
                {
                    SettingsUi.SetDescription(row, RevealNote((ClotheslineReveal)index));
                }
            },
            T("指针在那一段上停住一会儿，绳子就从屏幕顶上滑下来；停多久在「高级」里改。在最上沿按过鼠标、菜单开着时不出来，顶部胶囊占着的那一块归胶囊。也能在快捷键页设一个快捷键，或者从主界面叫出来。")));
        return row;
    }

    private static string RevealNote(ClotheslineReveal reveal) => reveal switch
    {
        ClotheslineReveal.Right => T("屏幕最上沿从正中到右边，最大化窗口的关闭按钮在这边，容易误触"),
        ClotheslineReveal.Whole => T("屏幕最上沿哪儿都行，顶部胶囊除外"),
        ClotheslineReveal.Off => T("只用快捷键或主界面叫出来"),
        _ => T("屏幕最上沿从左边到正中"),
    };

    /// <summary>选了晾衣绳才有「叫出晾衣绳」那一行（mac 同：别的去处用不上它）。</summary>
    private static void ShowClotheslineReveal(Border row, string placement)
        => row.Visibility = placement == "clothesline" ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>「高级」里的「叫出晾衣绳前停多久」（mac 一年改一次的放这里）：0.3 / 0.6 / 1 秒。</summary>
    private void AddClotheslineDelayRow()
    {
        var settings = SettingsService.Current;
        var row = Anchor("screenshot.clotheslineDelay", AddCombo(T("叫出晾衣绳前停多久"), T("指针在屏幕最上沿停住这么久，晾衣绳才滑下来"),
            new[] { T("0.3 秒"), T("0.6 秒"), T("1 秒") },
            Math.Max(0, Array.IndexOf(ClotheslineLayout.RevealDelays, settings.ClotheslineRevealDelay)),
            index =>
            {
                settings.ClotheslineRevealDelay = ClotheslineLayout.RevealDelays[index];
                SettingsService.Save();
            },
            T("挪动了就重新计时，所以沿着屏幕顶边划过去不会叫出来。")));
        SettingsUi.SetEnabled(row, settings.ShotPlacement == "clothesline" && ClotheslineLayout.Reveal(settings.ClotheslineReveal) != ClotheslineReveal.Off);
    }

    /// <summary>「识字」的两张缩略图（mac PicksTextThumbnail）：三行字全垫上强调色 / 只垫中间那行，旁边一个指针。</summary>
    private static Canvas PicksTextThumbnail(bool picks)
    {
        var desk = Thumbnails.Desk();
        Thumbnails.Place(desk, Thumbnails.ShadowBlock(46, 30), 13, 10);
        var accent = Theme.AccentColor;
        var wash = new SolidColorBrush(Theme.Argb(102, accent.R, accent.G, accent.B));
        var ink = new SolidColorBrush(Theme.Argb(255, 77, 77, 77));
        var widths = new double[] { 30, 36, 22 };
        for (var index = 0; index < widths.Length; index++)
        {
            // 一行字 2.5 高，垫的那块左右多 1.5、上下多 1，块和块之间 4
            var y = 14 + index * 8.5;
            if (!picks || index == 1)
            {
                Thumbnails.Place(desk, new Rectangle { Width = widths[index] + 3, Height = 4.5, RadiusX = 1, RadiusY = 1, Fill = wash }, 17, y);
            }

            Thumbnails.Place(desk, new Rectangle { Width = widths[index], Height = 2.5, RadiusX = 1.25, RadiusY = 1.25, Fill = ink }, 18.5, y + 1);
        }

        if (picks)
        {
            Thumbnails.Place(desk, Thumbnails.Cursor(), 54, 24);
        }

        return desk;
    }
}
