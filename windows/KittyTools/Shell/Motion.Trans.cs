// 翻译浮窗自己的动法（PLAN-v70 R432，数照 mac 0.12.1 Style.Curve）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>mac Curve.crossfade 的曲线（easeInOut）。</summary>
    private static CompositionEasingFunction InOut(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f));

    /// <summary>
    /// 新旧叠着淡变的一半（mac Curve.crossfade，easeInOut 0.18 s：结果卡的正文换状态）：show 时从 0 淡到 1（fromZero 关着时从眼下的透明度
    /// 接着），否则从眼下的透明度淡到 0；走完调 done（出了错也调）。只动透明度，系统关了动画效果时照旧（mac 同）。
    /// </summary>
    public static void Dissolve(FrameworkElement element, bool show, bool fromZero = true, Action? done = null)
        => WhenReady(element, visual =>
        {
            try
            {
                var compositor = visual.Compositor;
                var fade = compositor.CreateScalarKeyFrameAnimation();
                if (show && fromZero)
                {
                    fade.InsertKeyFrame(0f, 0f);
                }

                fade.InsertKeyFrame(1f, show ? 1f : 0f, InOut(compositor));
                fade.Duration = TimeSpan.FromSeconds(MotionCurves.CrossfadeSeconds);
                var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                visual.StartAnimation("Opacity", fade);
                batch.End();
                batch.Completed += (_, _) => done?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Warn($"motion.dissolve-failed {ex.GetType().Name}");
                done?.Invoke();
            }
        });
}
