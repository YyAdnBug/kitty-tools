// pin 块（PLAN-v65）这一轮新加的设置行：一行一个方法，由 settings 块放进页里（PLAN-v62 §3 第 6 条）。规则在 Core 的 ShotFileName。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>
    /// 放在：截图 › 高级 ›「存出去的文件」›「高缩放的屏按 100% 大小存」后面（mac ScreenshotTab.advanced「截图文件名」）。
    /// 小字是照现在的规则起的一个名字，边打边变；「插入」把那个词接在最后。交回的是重写小字：同一组「存成 JPG」拨了以后调它（扩展名跟着变）。
    /// </summary>
    private Action AddShotFileNameRow()
    {
        var settings = SettingsService.Current;
        string Sample() => ShotFileName.Name(settings.ScreenshotFileName, DateTime.Now, T("记事本")) + (settings.ScreenshotSavesJpeg ? ".jpg" : ".png");

        // 规则只认前 300 个字（ShotFileName.Name）
        var box = new TextBox
        {
            Text = settings.ScreenshotFileName,
            PlaceholderText = ShotFileName.Standard,
            Width = 210,
            MaxLength = 300,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(box, T("截图文件名"));
        var menu = new MenuFlyout();
        foreach (var token in ShotFileName.Tokens)
        {
            var text = ShotFileName.Text(token);
            var item = new MenuFlyoutItem { Text = text };
            item.Click += (_, _) =>
            {
                // 还空着时先把默认的写出来，不然一加就只剩这一个词
                var rule = string.IsNullOrWhiteSpace(box.Text) ? ShotFileName.Standard : box.Text;
                box.Text = rule + (rule.EndsWith(' ') ? string.Empty : " ") + text;
                box.SelectionStart = box.Text.Length;
            };
            menu.Items.Add(item);
        }

        var insert = new DropDownButton { Content = T("插入"), Flyout = menu, VerticalAlignment = VerticalAlignment.Center };
        var card = AddCard(SettingsUi.Card(T("截图文件名"), Sample(), SettingsUi.Beside(box, insert),
            info: T("花括号里的词会换成截图那一刻的日期、时间和正在用的 App，别的字照写；留空用默认的。同名时后面加「 2」。录屏、录音的文件名不变。")));
        Anchor("screenshot.fileName", card);
        box.TextChanged += (_, _) =>
        {
            settings.ScreenshotFileName = box.Text;
            SettingsService.Save();
            SettingsUi.SetDescription(card, Sample());
        };
        return () => SettingsUi.SetDescription(card, Sample());
    }
}
