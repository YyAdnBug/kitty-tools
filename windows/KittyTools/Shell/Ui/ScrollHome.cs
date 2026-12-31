// 列表回到最顶上（横着的那排卡是最左边）：收起来还留着的面板每次呼出、换一整批内容时用（2026-12-31 用户反馈「剪贴板经常打开列表不在最顶上」）。
// 只调一句 ChangeView(0) 不够，--list-top-probe 量出来两种情况会漏：
// - 收起时把列表清空了（或者内容变得比视口还矮），滚动区报的位置夹成 0，它自己却还记着原来要的 900：再填上内容、视口变矮，又露出来。
//   所以不只看现在在不在 0，上次回顶以后动过就当它不在顶上。
// - 滚轮的动画还没走完就打字 / 重新呼出：归零以后它把「原来的目标 − 那一刻的位置」接着走完，停在几十到一千多的地方。
//   CancelDirectManipulations、关掉再打开 ScrollMode 都停不住；先让它改成往 0 走，面板藏着时又会把归零吞掉；
//   每次 ViewChanged 再拉回 0 会闪几帧。
// 两种都是把内容拿下来再放回去就好了：记着的位置和那段动画一起没了，一帧都不离开顶上。
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools.Ui;

internal static class ScrollHome
{
    /// <summary>上次回顶以后动过没有；没设过 = 还没看着它。</summary>
    private static readonly DependencyProperty MovedProperty =
        DependencyProperty.RegisterAttached("Moved", typeof(object), typeof(ScrollHome), new PropertyMetadata(null));

    /// <summary>内容换好以后调：直接到位，不带动画。没动过时只多排一遍。</summary>
    public static void Reset(ScrollViewer scroll)
    {
        Motion.StopScroll(scroll);
        var moved = scroll.GetValue(MovedProperty);
        if (moved is null)
        {
            scroll.ViewChanged += OnViewChanged;
        }

        var away = moved is true || IsAway(scroll);
        scroll.UpdateLayout();
        if (away || IsAway(scroll))
        {
            var content = scroll.Content;
            scroll.Content = null;
            scroll.UpdateLayout();
            scroll.Content = content;
            scroll.UpdateLayout();
        }

        scroll.ChangeView(0, 0, null, disableAnimation: true);
        scroll.SetValue(MovedProperty, false);
    }

    private static bool IsAway(ScrollViewer scroll) => scroll.VerticalOffset > 0 || scroll.HorizontalOffset > 0;

    private static void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        if (sender is ScrollViewer scroll && IsAway(scroll))
        {
            scroll.SetValue(MovedProperty, true);
        }
    }
}
