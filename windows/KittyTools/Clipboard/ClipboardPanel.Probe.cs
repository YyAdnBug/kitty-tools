// 剪贴板面板给屏上逐帧自检（MotionScreenProbe）用的一步一步的操作：直接调键盘处理用的那几个方法，不发合成按键。只在测试档用。
using KittyTools.Core;

namespace KittyTools;

public sealed partial class ClipboardPanel
{
    /// <summary>
    /// 一步：down / up（键盘挪一格，卡片样式里是 → / ←）、repeat（按住连发的一格）、extend（Shift 扩展多选）、uncheck（取消多选）、
    /// top（置顶 / 取消置顶）、menu（开 Ctrl+K）、submenu（进「转换 ›」）、back（回第一级）、close-menu、delete、undo、
    /// favorites / all（换范围）、look（开 / 关放大预览）、new-group（开新建收藏夹）、bad-name（空着名字按「创建」：报错那一行）、
    /// close-dialog。
    /// </summary>
    internal void MotionStep(string step)
    {
        switch (step)
        {
            case "down":
                MoveSelection(1, false, false, wraps: !_cards);
                break;
            case "up":
                MoveSelection(-1, false, false, wraps: !_cards);
                break;
            case "repeat":
                MoveSelection(1, false, true, wraps: !_cards);
                break;
            case "extend":
                MoveSelection(1, true, false, wraps: !_cards);
                break;
            case "uncheck":
                CancelMultiSelect();
                break;
            case "top":
                ToggleTop(SelectedEntries);
                break;
            case "menu":
                OpenActionPalette();
                break;
            case "submenu":
                if (_palette.SelectForProbe(T("转换")))
                {
                    _palette.EnterSelected();
                }

                break;
            case "back":
                _palette.Back();
                break;
            case "close-menu":
                _palette.Close();
                break;
            case "delete":
                DeleteSelected();
                break;
            case "undo":
                UndoDelete();
                break;
            case "favorites":
                ToggleScope(ClipScope.Favorites);
                break;
            case "all":
                SetScope(_mode.Home);
                break;
            case "look":
                ToggleQuickLook();
                break;
            case "new-group":
                ShowNewGroupFor(SelectedEntries);
                break;
            case "bad-name":
                _dialogs.Save();
                break;
            case "close-dialog":
                _dialogs.Close();
                break;
        }
    }

    /// <summary>自检（ListTopProbe）：这一次的样式里那张列表滚到哪了。</summary>
    internal (double Offset, double Drawn, double Viewport, double Extent) ScrollState
        => _cards && _shelf is { } shelf ? shelf.ScrollState : _list.ScrollState;

    /// <summary>自检：像滚轮那样带惯性滚过去。</summary>
    internal void WheelForProbe(double offset)
    {
        if (_cards && _shelf is { } shelf)
        {
            shelf.WheelForProbe(offset);
        }
        else
        {
            _list.WheelForProbe(offset);
        }
    }

    /// <summary>自检：选中第几条、看得见几条。</summary>
    internal (int Selected, int Count) SelectionForProbe => (_selected, _visible.Count);
}
