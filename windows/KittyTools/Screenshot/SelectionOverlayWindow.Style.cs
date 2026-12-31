// 样式托盘上点了之后做什么（PLAN-v18 S15 S18 S19，照 mac 79deab8c / 43b0248e / 2901562d；托盘长什么样在 StyleTray.cs，和长图标注共用）：
// - 文字：「小 中 大」换成「A− 20 A+」，点数字弹 12–72 的档位菜单；打字或选中文字时 Ctrl+= / Ctrl+- 换一档；
// - 选中的标注上滚轮换一档（文字换字号，拖角改过大小的序号按 1.25 倍，别的换粗细 / 格子 / 深浅）；
// - 选中序号时托盘多「− n +」改编号（1–99），之后新放的照旧是最大 + 1；
// - 有颜色的工具：色点后面一个「更多样式」（PLAN-v63：任意颜色、不透明度、粗细，面板在 StylePanel.cs）和一个吸管，点了再单击截图上一点取它的颜色（Esc、换工具就不取了），取过色时托盘多一个那个颜色的点。
using KittyTools.Core;
using Microsoft.UI.Xaml;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>吸管取色中：下一次单击取截图上那一点的颜色。</summary>
    private bool _picking;

    /// <summary>点了托盘上字号的数字：弹出档位（勾着现在的）；再点一下收起。</summary>
    private void ShowFontMenu(FrameworkElement number)
    {
        if (!ClosesMenu(T("字号")))
        {
            PresentMenu(
                T("字号"), StyleTray.FontEntries(ShownStyle.FontSize, size => Restyle(style => style with { TextSize = size })), FrameOf(number));
        }
    }

    /// <summary>「更多样式」：任意颜色、不透明度、粗细（StylePanel）；再点一下收起（mac toggleStylePanel）。</summary>
    private void ShowStylePanel(FrameworkElement button)
    {
        AnnotationKind? kind = _textEditor is not null ? AnnotationKind.Text : _document.Selected?.Kind ?? _tool;
        if (ClosesMenu(T("更多样式")) || kind is not { } owner)
        {
            return;
        }

        var panel = new StylePanel(owner, ShownStyle, ApplyStyle);
        PresentMenu(
            new HudMenu(T("更多样式"), panel, 0, () =>
            {
                MenuClosed();
                panel.Finish(); // 滑杆还拖着就被收掉了：当松手，照样记一步撤销
            })
            {
                Owner = FrameOf(button),
            },
            FrameOf(button));
    }

    /// <summary>荧光笔：point 落在哪行字上（mac TextRow.at）。</summary>
    private TextRow? TextRowAt(PointD point) => TextRow.At(point, _screen.Bgra, _screen.Width, _screen.Height, _scale);

    /// <summary>滚轮换一档：连着滚的几档合成一步撤销（mac wheelRestyle）。</summary>
    private void WheelStyle(int step)
    {
        var depth = _document.UndoDepth;
        StepStyle(step);
        _document.MergeWheelStep(depth, Environment.TickCount64);
    }

    /// <summary>往大 / 往小换一档（A− / A+、Ctrl+= / Ctrl+-、滚轮）：作用于打着的字、选中的标注或当前工具。</summary>
    private void StepStyle(int step)
    {
        AnnotationKind? kind = _textEditor is not null ? AnnotationKind.Text : _document.Selected?.Kind ?? _tool;
        if (step == 0 || kind is not { } owner || IsDraggingAnnotation)
        {
            return;
        }

        Restyle(style => style.Stepped(step, owner));
    }

    /// <summary>选中的序号改编号（1–99），记一步撤销。</summary>
    private void Renumber(int delta)
    {
        if (_document.Selected is not { Kind: AnnotationKind.Counter } counter || IsDraggingAnnotation)
        {
            return;
        }

        var next = Math.Clamp(counter.Number + delta, 1, 99);
        if (next == counter.Number)
        {
            return;
        }

        _document.Commit(_document.Items.Select(item => item.Id == counter.Id ? item with { Number = next } : item));
        UpdateToolbarChrome();
        _canvas.Invalidate();
        Announce(T("编号 {0}", next));
    }

    /// <summary>吸管：先收下打着的字，放大镜跟着鼠标出来（中心像素的色值在信息卡上），单击取色（mac beginPickingColor）。</summary>
    private void BeginPicking()
    {
        if (!_session.HasSelection || IsDraggingAnnotation)
        {
            return;
        }

        CommitText();
        _picking = true;
        Flash(T("单击取色") + HintDot + T("Esc 取消"), 1500);
        Announce(T("单击取色"));
        UpdateCursor();
    }

    /// <summary>吸管：取截图上 point（这块屏的像素）的颜色给样式（取的是冻结帧本身，不含标注）。</summary>
    private void PickColor(PointD point)
    {
        var x = Math.Clamp((int)point.X, 0, _screen.Width - 1);
        var y = Math.Clamp((int)point.Y, 0, _screen.Height - 1);
        if (_session.PicksColor)
        {
            // 「取色」快捷键开的：复制色值就结束；没拷成的接着取
            _session.CopyColor(_screen.HexAt(x, y));
            return;
        }

        _picking = false;
        var index = (y * _screen.Width + x) * 4;
        var rgb = (_screen.Bgra[index + 2] << 16) | (_screen.Bgra[index + 1] << 8) | _screen.Bgra[index];
        Restyle(style => style with { Custom = rgb });
        Announce(T("已取色 {0}", $"#{rgb:X6}"));
        _canvas.Invalidate();
    }

    /// <summary>不取色了（Esc、换工具）。</summary>
    private bool CancelPicking()
    {
        if (!_picking)
        {
            return false;
        }

        _picking = false;
        if (_session.PicksColor)
        {
            _session.Cancel();
            return true;
        }

        _canvas.Invalidate();
        return true;
    }
}
