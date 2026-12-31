// 截图工具栏上的「贴进 App」（PLAN-v63，mac SelectionView+Toolbar.swift 的 pasteToApp / togglePasteMenu、EditorToolbar.setPasteTarget；
// 列哪些、怎么贴在 ShotPaste.cs）：没贴过时是一个「打开」的图标，点了先弹菜单选；贴过以后换成那个程序的图标，点一下拷贝、切过去、贴上。
// ▾ 里随时能换一个。键是 V（设置 › 截图能改）。
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private Button? _pasteButton;

    /// <summary>「贴进 App」那颗钮和它的 ▾：菜单开在它们下面。</summary>
    private StackPanel? _pastePair;

    /// <summary>工具栏第一次露出来时看过了一眼贴进谁（列一遍窗口几毫秒，不每次刷新工具栏都列）。</summary>
    private bool _pasteKnown;

    /// <summary>「贴进 App」和 ▾，放在「钉到屏幕」后面。</summary>
    private StackPanel PastePair()
    {
        var body = ShotButton(Glyphs.OpenInNewWindow, T("拷贝并贴进 App"), T("拷贝并贴进 App"), "paste");
        // 不走 Act：菜单开着时再点一下这颗钮是收起它（同 ▾）
        body.Click += (_, _) =>
        {
            EndSizeEditing(commit: true);
            PasteToApp();
        };
        var caret = ToolbarButton(Glyphs.ChevronDown, T("贴进哪个 App"), T("贴进哪个 App"));
        _pasteButton = body;
        _pasteKnown = false;
        _pastePair = CaretPair(body, caret, _ =>
        {
            EndSizeEditing(commit: true);
            TogglePasteMenu();
        });
        return _pastePair;
    }

    /// <summary>框好了、工具栏要露出来：钮换成上次贴的那个程序的图标和名字（mac setPasteTarget）；菜单里的图标顺手先取着。</summary>
    private void RefreshPaste()
    {
        if (_pasteButton is not { } button || _pasteKnown || !_session.HasSelection)
        {
            return;
        }

        _pasteKnown = true;
        var targets = ShotPaste.Targets();
        foreach (var target in targets)
        {
            _ = AppImage(target, 16);
        }

        if (ShotPaste.Preferred(targets) is { } preferred)
        {
            button.Content = AppImage(preferred, 20);
            RenameShotButton(button, "paste", T("拷贝并贴进 {0}", preferred.Window.AppName));
        }
    }

    /// <summary>程序的图标；还没取到时先空着，取到了自己填上。</summary>
    private Image AppImage(ShotPaste.Target target, double size)
    {
        var image = new Image { Width = size, Height = size };
        image.Source = OpenWindows.Icon(target.Window.App, _scale, size, source => image.Source = source);
        return image;
    }

    /// <summary>V、点那颗钮：贴过的那个还开着就直接贴，没贴过先弹菜单选。</summary>
    private void PasteToApp()
    {
        if (ShotPaste.Preferred(ShotPaste.Targets()) is { } target)
        {
            _ = _session.CopySelectionAsync(target);
        }
        else
        {
            TogglePasteMenu();
        }
    }

    /// <summary>▾：能贴的程序，点一个就贴进去、记住它；上次那个右边写着键。一个都没有、工具栏藏着时响一声。</summary>
    private void TogglePasteMenu()
    {
        var label = T("贴进哪个 App");
        if (ClosesMenu(label))
        {
            return;
        }

        var targets = ShotPaste.Targets();
        if (_pastePair is not { } pair || _toolbar.Visibility != Visibility.Visible || targets.Count == 0)
        {
            Beep();
            return;
        }

        var preferred = ShotPaste.Preferred(targets);
        PresentMenu(
            label,
            targets.Select(target => new HudMenu.Entry(
                target.Window.AppName,
                () =>
                {
                    ShotPaste.Remember(target);
                    _ = _session.CopySelectionAsync(target);
                },
                target == preferred ? KeyOf("paste") : string.Empty,
                Icon: AppImage(target, 16))).ToList(),
            FrameOf(pair));
    }
}
