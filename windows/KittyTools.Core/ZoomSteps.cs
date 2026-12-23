// 长图标注的缩放（PLAN-v11 C1，PLAN-v50 照 mac AnnotateOverlay 的 Ctrl+= / Ctrl+-、fitMagnification）：一档 1.25 倍，夹在 0.1–4。
// 1 = 实际大小（长图的 1 像素 = 屏幕 1 物理像素）。
namespace KittyTools.Core;

public static class ZoomSteps
{
    public const double Smallest = 0.1;

    public const double Largest = 4;

    /// <summary>放大 / 缩小一档；到头了停在头上。</summary>
    public static double Next(double current, bool up)
        => Math.Clamp(up ? current * 1.25 : current / 1.25, Smallest, Largest);

    /// <summary>按宽适配：图比看得见的那块窄就不放大（最大 1），也不小过最小那一档。</summary>
    public static double Fit(double width, double viewport)
        => width > 0 && viewport > 0 ? Math.Min(1, Math.Max(Smallest, viewport / width)) : 1;
}
