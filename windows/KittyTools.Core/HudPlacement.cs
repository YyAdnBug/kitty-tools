// 录屏控制条的位置（纯函数，配单测；REVIEW R22）：
// 尺寸按目标显示器缩放换算成物理像素，位置放在选区下方；下方放不下放上方；上方也放不下、选区旁边放得下整条（条宽 + 两边各一个间距）
// 就放旁边、和选区底边对齐（PLAN-v29 S2，同截图工具栏 SelectionChrome.Toolbar，mac c507bb96：录制 HUD 一起吃）；都不行就贴选区里面下边。
// 水平同截图工具栏的「工具栏位置」（PLAN-v12 N4）：靠右时右边线对齐选区右边线（贴在选区里面时往里收一个间距），居中时以选区为中心。
// 工作区坐标是物理像素（Windows 的 GetMonitorInfo）。
namespace KittyTools.Core;

/// <summary>录制控制条接在哪（<see cref="HudPlacement.Anchor"/>）。</summary>
public enum HudAnchor
{
    /// <summary>录制条原来的位置：右边线对着它的右边线。</summary>
    RecordBar,
    /// <summary>这块屏上这次运行里拖到的地方。</summary>
    Dragged,
    /// <summary>工作区底部居中、离底 24。</summary>
    BottomCenter,
    /// <summary>选区旁边（没有录制条可接：自检、调试直接开录）。</summary>
    Region,
}

public static class HudPlacement
{
    public const int WidthDip = 268;

    public const int HeightDip = 46;

    public const int GapDip = 8;

    public readonly record struct Rect(int X, int Y, int Width, int Height);

    /// <summary>widthDip：控制条的宽（录屏那条多了两个声音图标，PLAN-v9 R7，传 300）；alignRight：设置 › 截图「工具栏位置」靠右。</summary>
    public static Rect Compute(
        int regionLeft, int regionTop, int regionRight, int regionBottom,
        int workLeft, int workTop, int workRight, int workBottom,
        double scale, double widthDip = WidthDip, bool alignRight = false)
    {
        scale = scale <= 0 ? 1 : scale;
        var width = (int)Math.Round(widthDip * scale);
        var height = (int)Math.Round(HeightDip * scale);
        var gap = (int)Math.Round(GapDip * scale);

        var x = alignRight ? regionRight - width : regionLeft + (regionRight - regionLeft - width) / 2;
        var y = regionBottom + gap;
        if (y + height > workBottom)
        {
            y = regionTop - height - gap;
        }

        if (y < workTop)
        {
            // 旁边：靠右先试右边，居中先试空得多的那边；不低过工作区底一个间距
            var roomLeft = regionLeft - workLeft;
            var roomRight = workRight - regionRight;
            foreach (var right in alignRight || roomRight >= roomLeft ? new[] { true, false } : new[] { false, true })
            {
                if ((right ? roomRight : roomLeft) >= width + 2 * gap)
                {
                    var sideY = Math.Max(workTop, Math.Min(regionBottom, workBottom - gap) - height);
                    return new Rect(right ? regionRight + gap : regionLeft - gap - width, sideY, width, height);
                }
            }

            y = regionBottom - height - gap;
            if (alignRight)
            {
                x -= gap;
            }
        }

        x = Math.Clamp(x, workLeft, Math.Max(workLeft, workRight - width));

        y = Math.Clamp(y, workTop, Math.Max(workTop, workBottom - height));
        return new Rect(x, y, width, height);
    }

    /// <summary>
    /// 控制条接在哪（mac RecordingHUD.arrange / origin 的先后，d15b4933）：这一次拖过录制条就接在录制条那里（压过这块屏记着的位置，
    /// 不记成这块屏的）→ 这块屏上拖过控制条就放回拖到的地方 → 整屏录制在底部居中（不跟录制条）→ 接在录制条原来的位置。
    /// </summary>
    public static HudAnchor Anchor(bool hasBar, bool barDragged, bool remembered, bool fullScreen)
        => hasBar && barDragged ? HudAnchor.RecordBar
            : remembered ? HudAnchor.Dragged
            : fullScreen ? HudAnchor.BottomCenter
            : hasBar ? HudAnchor.RecordBar : HudAnchor.Region;

    /// <summary>
    /// 控制条换了宽（宽度跟着内容走：倒数 → 录制、多了一行备注、「再点一次放弃」）时左边摆在哪：右边线 <paramref name="right"/> 不动，
    /// 左右夹进工作区（同 mac RecordingHUD.x(width:maxX:in:)：右边的按钮留在原地，不从指针底下挪走）。都是物理像素。
    /// </summary>
    public static int RightAnchoredX(int right, int width, int workLeft, int workRight)
        => Math.Clamp(right - width, workLeft, Math.Max(workLeft, workRight - width));
}
