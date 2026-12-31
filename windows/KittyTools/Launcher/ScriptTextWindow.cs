// 设置 › 启动器「从剪贴板新建」脚本的全文窗口（第 8 批，mac ScriptImportSheet）：存之前看全文，看不见的字（零宽、双向控制符…）
// 换成「⟦U+200B⟧」标出来；有不放行的字时「存」是灰的、写原因（ScriptText.Revealed）。等宽字体、能选中、能滚动；跟着浅深色。
// 启动器里的看全文、全部输出 PLAN-v41 复查 MD:74 起照 mac 在面板里原地显示（ScriptPageView），不再用这扇窗口。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace KittyTools;

internal sealed class ScriptTextWindow : Window
{
    private readonly TextBox _text;
    private readonly TextBlock _status;
    private readonly StackPanel _buttons;

    /// <summary>内存探针：最后开的那一扇（弱引用，不把它留住）。</summary>
    internal static WeakReference? LastForProbe { get; private set; }

    private ScriptTextWindow(string title)
    {
        MemoryProbe.Watch(this);
        LastForProbe = new WeakReference(this);
        Title = title;
        _text = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 13,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(_text, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(_text, ScrollBarVisibility.Auto);
        _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        _buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var bottom = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottom.Children.Add(_status);
        Grid.SetColumn(_buttons, 1);
        bottom.Children.Add(_buttons);
        var root = new Grid { Padding = new Thickness(16), RequestedTheme = Theme.ElementTheme, Background = Theme.Brush("SolidBackgroundFillColorBaseBrush", Theme.CardBackground() is Microsoft.UI.Xaml.Media.SolidColorBrush card ? card.Color : Microsoft.UI.Colors.White) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(_text);
        Grid.SetRow(bottom, 1);
        root.Children.Add(bottom);
        root.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
        Content = root;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            (int)(820 * Displays.SystemScale), (int)(600 * Displays.SystemScale)));
    }

    private Button AddButton(string text, Action run, bool accent = false)
    {
        var button = new Button { Content = text, MinWidth = 88 };
        if (accent)
        {
            button.Style = Theme.Style("AccentButtonStyle");
            Motion.PressScale(button);
        }

        button.Click += (_, _) => run();
        _buttons.Children.Add(button);
        return button;
    }

    /// <summary>从剪贴板新建（第 8 批，mac ScriptImportSheet）：存之前看全文；看不见的字同样不放行。点了「存进脚本文件夹」才 save。</summary>
    public static void ReviewNew(string name, string text, string summary, Action save)
    {
        var (shown, blocked) = ScriptText.Revealed(text);
        var window = new ScriptTextWindow(T("看一眼再存：{0}", name));
        window._text.Text = shown;
        window._status.Text = blocked
            ? T("里面有看不见的字（标成 ⟦U+…⟧）：显示出来的和真会跑的不一样，不能存。让 AI 重新给一份，或者自己删掉它们")
            : T("{0}。脚本以你的身份运行、能用 Kitty Tools 已有的权限，看过、确认没问题再存", summary);
        if (blocked)
        {
            window._status.Foreground = Theme.Caution();
        }

        var saveButton = window.AddButton(T("存进脚本文件夹"), () =>
        {
            window.Close();
            save();
        }, accent: true);
        saveButton.IsEnabled = !blocked;
        window.AddButton(T("取消"), window.Close);
        AutomationProperties.SetName(window._text, T("脚本全文"));
        window.Activate();
        Log.Info($"script.review-new blocked={blocked}");
    }
}
